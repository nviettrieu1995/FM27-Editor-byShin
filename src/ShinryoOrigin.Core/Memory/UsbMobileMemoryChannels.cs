using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace ShinryoOrigin.Core.Memory;

public enum UsbDevicePlatform { Android, Ios }

public enum UsbTransportKind
{
    AdbRootProcMem,
    AdbForwardGdbRsp,
    IosUsbmuxdGdbRsp,
    TcpGdbRsp,
}

public sealed record UsbMobileDevice(
    string Id,
    string DisplayName,
    UsbDevicePlatform Platform,
    string OsVersion,
    string State,
    bool IsAuthorized,
    bool HasRootOrDebugBridge,
    string? DetectedGamePackage,
    int? DetectedGamePid,
    string TransportHint,
    int UsbmuxDeviceId = 0);

public sealed record UsbEnvironmentDiagnostics(
    bool AdbAvailable,
    string? AdbPath,
    bool UsbmuxdReachable,
    bool LocalGdbPortOpen,
    int ProbedPort,
    IReadOnlyList<UsbMobileDevice> Devices);

/// <summary>
/// Bounded 4KB page-cached write-through decorator over slow USB/network <see cref="IMemoryChannel"/> transports.
/// Every write passes straight through to the device and invalidates overlapping cached pages so read-back verification is always authoritative.
/// </summary>
public sealed class PagedMemoryChannel : IMemoryChannel
{
    const int PageShift = 12;
    const int PageSize = 1 << PageShift; // 4096 bytes
    const ulong PageMask = ~((ulong)PageSize - 1UL);

    readonly record struct CachedPage(byte[] Data, long CachedAtMs, LinkedListNode<ulong> Node);

    readonly IMemoryChannel _inner;
    readonly int _maxPages;
    readonly long _ttlMs;
    readonly object _gate = new();
    readonly Dictionary<ulong, CachedPage> _pages = new();
    readonly LinkedList<ulong> _order = new();
    long _writeEpoch;

    public PagedMemoryChannel(IMemoryChannel inner, int maxPages = 2048, int ttlMs = 2000)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _maxPages = Math.Clamp(maxPages, 32, 16384);
        _ttlMs = Math.Clamp(ttlMs, 50, 60_000);
    }

    public ulong ModuleBase => _inner.ModuleBase;
    public uint ModuleSize => _inner.ModuleSize;
    public uint PeTimestamp => _inner.PeTimestamp;
    public string ModuleName => _inner.ModuleName;
    public bool IsAlive => _inner.IsAlive;
    internal IMemoryChannel Inner => _inner;

    public void InvalidateCache()
    {
        lock (_gate)
        {
            _writeEpoch++;
            _pages.Clear();
            _order.Clear();
        }
    }

    /// <summary>
    /// Reads directly from the underlying USB/network device, bypassing the 4KB page cache.
    /// Used by live-date polling, guard verification, and auto-freeze validation so stale pages are never trusted.
    /// </summary>
    public bool TryReadUncached(ulong address, Span<byte> buffer)
    {
        if (buffer.Length == 0) return true;
        if (!IsAlive) return false;
        return _inner.TryReadBytes(address, buffer);
    }

    public bool TryReadBytes(ulong address, Span<byte> buffer)
    {
        if (buffer.Length == 0) return true;
        if (!IsAlive) return false;
        if (address > ulong.MaxValue - (ulong)buffer.Length) return false;

        // Large scans (>= 16KB) bypass page cache to avoid evicting hot pointer tables
        if (buffer.Length >= PageSize * 4)
            return _inner.TryReadBytes(address, buffer);

        int written = 0;
        ulong cur = address;
        long nowMs = Environment.TickCount64;
        while (written < buffer.Length)
        {
            ulong pageBase = cur & PageMask;
            int pageOff = (int)(cur - pageBase);
            int take = Math.Min(PageSize - pageOff, buffer.Length - written);

            byte[]? page = null;
            long epochBefore;
            lock (_gate)
            {
                epochBefore = _writeEpoch;
                if (_pages.TryGetValue(pageBase, out var cached))
                {
                    if (nowMs - cached.CachedAtMs <= _ttlMs)
                    {
                        page = cached.Data;
                    }
                    else
                    {
                        _pages.Remove(pageBase);
                        _order.Remove(cached.Node);
                    }
                }
            }

            if (page is null)
            {
                var fetched = new byte[PageSize];
                if (_inner.TryReadBytes(pageBase, fetched))
                {
                    long insertTime = Environment.TickCount64;
                    lock (_gate)
                    {
                        // Only cache if no write/invalidation raced while we were reading from the USB channel
                        if (_writeEpoch == epochBefore)
                        {
                            if (_pages.TryGetValue(pageBase, out var existing))
                            {
                                _order.Remove(existing.Node);
                                _pages.Remove(pageBase);
                            }
                            while (_pages.Count >= _maxPages && _order.First is { } oldest)
                            {
                                _pages.Remove(oldest.Value);
                                _order.RemoveFirst();
                            }
                            var node = _order.AddLast(pageBase);
                            _pages[pageBase] = new CachedPage(fetched, insertTime, node);
                        }
                    }
                    page = fetched;
                }
                else
                {
                    // Page boundary may cross into an unmapped page; fall back to exact uncached range read
                    return _inner.TryReadBytes(cur, buffer.Slice(written));
                }
            }

            page.AsSpan(pageOff, take).CopyTo(buffer.Slice(written, take));
            written += take;
            cur += (ulong)take;
        }
        return true;
    }

    public bool TryWriteBytes(ulong address, ReadOnlySpan<byte> data)
    {
        if (data.Length == 0) return true;
        if (address > ulong.MaxValue - (ulong)data.Length) return false;
        bool ok = _inner.TryWriteBytes(address, data);
        InvalidateRange(address, (ulong)data.Length);
        return ok;
    }

    void InvalidateRange(ulong address, ulong length)
    {
        if (length == 0) return;
        ulong firstPage = address & PageMask;
        ulong endAddr = address > ulong.MaxValue - (length - 1UL) ? ulong.MaxValue : address + (length - 1UL);
        ulong lastPage = endAddr & PageMask;
        lock (_gate)
        {
            _writeEpoch++;
            for (ulong p = firstPage; ; p += PageSize)
            {
                if (_pages.Remove(p, out var removed))
                    _order.Remove(removed.Node);
                if (p == lastPage || p > ulong.MaxValue - PageSize) break;
            }
        }
    }

    public IReadOnlyList<MemoryRegionInfo> EnumerateReadableRegions() => _inner.EnumerateReadableRegions();

    public void Dispose()
    {
        InvalidateCache();
        _inner.Dispose();
    }
}

/// <summary>
/// Clean-room Apple <c>usbmuxd</c> v1 XML plist client supporting native USB iPhone/iPad discovery
/// and direct USB TCP tunneling on Windows (<c>127.0.0.1:27015</c>) and macOS (<c>/var/run/usbmuxd</c>).
/// Zero external binary dependencies required.
/// </summary>
public static class UsbmuxdClient
{
    const uint ProtocolVersionPlist = 1u;
    const uint MessageTypePlist = 8u;

    public sealed record UsbmuxDeviceEntry(int DeviceId, string SerialNumber, int ProductId, string ConnectionType);

    public static Stream? TryOpenTransport(int timeoutMs = 800, int tcpPortOverride = 0)
    {
        if (tcpPortOverride > 0 || OperatingSystem.IsWindows())
        {
            int port = tcpPortOverride > 0 ? tcpPortOverride : 27015;
            var client = new TcpClient { NoDelay = true };
            try
            {
                if (!client.ConnectAsync("127.0.0.1", port).Wait(timeoutMs))
                {
                    client.Dispose();
                    return null;
                }
                client.ReceiveTimeout = 2500;
                client.SendTimeout = 2500;
                return client.GetStream();
            }
            catch
            {
                client.Dispose();
                return null;
            }
        }

        const string unixPath = "/var/run/usbmuxd";
        var sock = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            sock.ReceiveTimeout = 2500;
            sock.SendTimeout = 2500;
            if (!sock.ConnectAsync(new UnixDomainSocketEndPoint(unixPath)).Wait(timeoutMs))
            {
                sock.Dispose();
                return null;
            }
            return new NetworkStream(sock, ownsSocket: true);
        }
        catch
        {
            sock.Dispose();
            return null;
        }
    }

    public static bool IsDaemonReachable(int timeoutMs = 450, int tcpPortOverride = 0)
    {
        using var stream = TryOpenTransport(timeoutMs, tcpPortOverride);
        return stream is not null;
    }

    public static IReadOnlyList<UsbmuxDeviceEntry> ListDevices(int timeoutMs = 900, int tcpPortOverride = 0)
    {
        using var stream = TryOpenTransport(timeoutMs, tcpPortOverride);
        if (stream is null) return [];

        const string reqXml = """
            <?xml version="1.0" encoding="UTF-8"?>
            <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
            <plist version="1.0">
            <dict>
                <key>ClientVersionString</key><string>ShinryoFM27-Origin</string>
                <key>MessageType</key><string>ListDevices</string>
                <key>ProgName</key><string>ShinryoFM27-Origin</string>
            </dict>
            </plist>
            """;

        if (!TrySendPlist(stream, reqXml, tag: 1)) return [];
        string? resp = TryReadPlist(stream);
        return string.IsNullOrWhiteSpace(resp) ? [] : ParseDeviceListPlist(resp);
    }

    public static Stream? OpenUsbTunnel(int deviceId, ushort devicePort, int timeoutMs = 2000, int tcpPortOverride = 0)
    {
        var stream = TryOpenTransport(timeoutMs, tcpPortOverride);
        if (stream is null) return null;

        int netOrderPort = ((devicePort & 0xFF) << 8) | ((devicePort >> 8) & 0xFF);
        string reqXml = $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
            <plist version="1.0">
            <dict>
                <key>ClientVersionString</key><string>ShinryoFM27-Origin</string>
                <key>DeviceID</key><integer>{deviceId}</integer>
                <key>MessageType</key><string>Connect</string>
                <key>PortNumber</key><integer>{netOrderPort}</integer>
                <key>ProgName</key><string>ShinryoFM27-Origin</string>
            </dict>
            </plist>
            """;

        if (!TrySendPlist(stream, reqXml, tag: 2))
        {
            stream.Dispose();
            return null;
        }
        string? resp = TryReadPlist(stream);
        if (string.IsNullOrWhiteSpace(resp) || ParseResultNumber(resp) != 0)
        {
            stream.Dispose();
            return null;
        }
        // Upgrade stream timeouts for bulk GDB-RSP memory/qXfer traffic after plist Connect succeeds
        try
        {
            stream.ReadTimeout = 8000;
            stream.WriteTimeout = 8000;
        }
        catch { }
        return stream;
    }

    public static bool TrySendPlist(Stream stream, string xml, uint tag)
    {
        try
        {
            byte[] payload = Encoding.UTF8.GetBytes(xml);
            byte[] frame = new byte[16 + payload.Length];
            BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(0, 4), (uint)frame.Length);
            BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(4, 4), ProtocolVersionPlist);
            BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(8, 4), MessageTypePlist);
            BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(12, 4), tag);
            payload.CopyTo(frame, 16);
            stream.Write(frame, 0, frame.Length);
            stream.Flush();
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static string? TryReadPlist(Stream stream)
    {
        try
        {
            byte[] hdr = new byte[16];
            if (!ReadExact(stream, hdr)) return null;
            uint totalLen = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(0, 4));
            if (totalLen < 16 || totalLen > 4 * 1024 * 1024) return null;
            int payloadLen = (int)(totalLen - 16);
            byte[] payload = new byte[payloadLen];
            if (!ReadExact(stream, payload)) return null;
            return Encoding.UTF8.GetString(payload);
        }
        catch
        {
            return null;
        }
    }

    static XDocument ParsePlistDocument(string xml)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Ignore,
            XmlResolver = null,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true,
        };
        using var sr = new StringReader(xml);
        using var reader = XmlReader.Create(sr, settings);
        return XDocument.Load(reader, LoadOptions.None);
    }

    public static IReadOnlyList<UsbmuxDeviceEntry> ParseDeviceListPlist(string xml)
    {
        var results = new List<UsbmuxDeviceEntry>();
        try
        {
            var doc = ParsePlistDocument(xml);
            var rootDict = doc.Root?.Element("dict");
            if (rootDict is null) return results;

            var devArr = FindPlistValue(rootDict, "DeviceList");
            if (devArr is null) return results;

            foreach (var entryDict in devArr.Elements("dict"))
            {
                int devId = int.TryParse(FindPlistValue(entryDict, "DeviceID")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) ? id : 0;
                var props = FindPlistValue(entryDict, "Properties");
                if (props is null) continue;
                string serial = FindPlistValue(props, "SerialNumber")?.Value?.Trim() ?? "";
                string connType = FindPlistValue(props, "ConnectionType")?.Value?.Trim() ?? "USB";
                int pid = int.TryParse(FindPlistValue(props, "ProductID")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int p) ? p : 0;
                if (devId > 0 || !string.IsNullOrEmpty(serial))
                    results.Add(new UsbmuxDeviceEntry(devId, serial, pid, connType));
            }
        }
        catch
        {
            // Ignore malformed plist
        }
        return results;
    }

    public static int ParseResultNumber(string xml)
    {
        try
        {
            var doc = ParsePlistDocument(xml);
            var rootDict = doc.Root?.Element("dict");
            if (rootDict is null) return -1;
            return int.TryParse(FindPlistValue(rootDict, "Number")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : -1;
        }
        catch
        {
            return -1;
        }
    }

    public static string FriendlyAppleProductName(int productId) => productId switch
    {
        0x129A or 0x129F or 0x12A2 or 0x12A3 or 0x12A4 or 0x12A5 or 0x12A6 or 0x12A9 or 0x12AB => "iPad (USB)",
        0x1290 or 0x1292 or 0x1294 or 0x1297 or 0x129C or 0x12A0 or 0x12A8 => "iPhone (USB)",
        _ => "Apple iOS / iPadOS (USB)",
    };

    static XElement? FindPlistValue(XElement dict, string keyName)
    {
        var elems = dict.Elements().ToArray();
        for (int i = 0; i + 1 < elems.Length; i++)
        {
            if (elems[i].Name.LocalName == "key" && string.Equals(elems[i].Value, keyName, StringComparison.Ordinal))
                return elems[i + 1];
        }
        return null;
    }

    static bool ReadExact(Stream s, byte[] buf)
    {
        int read = 0;
        while (read < buf.Length)
        {
            int n = s.Read(buf, read, buf.Length - read);
            if (n <= 0) return false;
            read += n;
        }
        return true;
    }
}

/// <summary>
/// Clean-room GDB Remote Serial Protocol (RSP) <see cref="IMemoryChannel"/> over TCP / USB stream.
/// Works seamlessly with Apple <c>debugserver</c> / <c>pymobiledevice3</c> over iOS USB <c>usbmuxd</c> tunnels
/// as well as Android <c>gdbserver</c> over <c>adb forward</c> USB tunnels.
/// </summary>
public sealed class GdbRspMemoryChannel : IMemoryChannel
{
    readonly Stream _stream;
    readonly BufferedStream _readStream;
    readonly TcpClient? _ownedTcp;
    readonly object _ioGate = new();
    bool _noAckMode;
    int _negotiatedPacketSize;
    bool _disposed;
    volatile bool _alive = true;

    public ulong ModuleBase { get; private set; }
    public uint ModuleSize { get; private set; }
    public uint PeTimestamp { get; private set; }
    public string ModuleName { get; private set; }
    public bool IsAlive => _alive && !_disposed;

    public GdbRspMemoryChannel(
        Stream stream,
        ulong moduleBase = 0,
        uint moduleSize = 0,
        string moduleName = "game_plugin",
        uint peTimestamp = 0,
        TcpClient? ownedTcp = null)
    {
        _stream = stream ?? throw new ArgumentNullException(nameof(stream));
        _readStream = new BufferedStream(_stream, 8192);
        _ownedTcp = ownedTcp;
        ModuleBase = moduleBase;
        ModuleSize = moduleSize;
        ModuleName = string.IsNullOrWhiteSpace(moduleName) ? "game_plugin" : moduleName;
        PeTimestamp = peTimestamp;

        NegotiateSession();
    }

    /// <summary>
    /// Passive local listener check (zero TCP handshake) so single-session <c>gdbserver</c> / <c>debugserver</c>
    /// tunnels on loopback are NEVER dropped or killed by readiness probes.
    /// </summary>
    public static bool ProbePort(string host, int port, int timeoutMs = 450)
    {
        if (string.IsNullOrWhiteSpace(host) || port is < 1 or > 65535) return false;
        string trimmed = host.Trim();
        bool isLoopback = string.Equals(trimmed, "127.0.0.1", StringComparison.Ordinal)
            || string.Equals(trimmed, "localhost", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "::1", StringComparison.Ordinal);
        if (!isLoopback) return false;

        try
        {
            var listeners = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();
            foreach (var ep in listeners)
            {
                if (ep.Port != port) continue;
                bool addrMatch = trimmed switch
                {
                    "127.0.0.1" => ep.Address.Equals(IPAddress.Loopback)
                        || ep.Address.Equals(IPAddress.Any)
                        || ep.Address.Equals(IPAddress.IPv6Any)
                        || (ep.Address.IsIPv4MappedToIPv6 && (ep.Address.MapToIPv4().Equals(IPAddress.Loopback) || ep.Address.MapToIPv4().Equals(IPAddress.Any))),
                    "::1" => ep.Address.Equals(IPAddress.IPv6Loopback) || ep.Address.Equals(IPAddress.IPv6Any),
                    _ => IPAddress.IsLoopback(ep.Address)
                        || ep.Address.Equals(IPAddress.Any)
                        || ep.Address.Equals(IPAddress.IPv6Any)
                        || (ep.Address.IsIPv4MappedToIPv6 && (ep.Address.MapToIPv4().Equals(IPAddress.Loopback) || ep.Address.MapToIPv4().Equals(IPAddress.Any))),
                };
                if (addrMatch)
                    return true;
            }
            return false;
        }
        catch
        {
            return false;
        }
    }

    public static GdbRspMemoryChannel ConnectTcp(
        string host,
        int port,
        ulong moduleBase = 0,
        uint moduleSize = 0,
        string moduleName = "game_plugin",
        int timeoutMs = 2500)
    {
        var tcp = new TcpClient { NoDelay = true };
        try
        {
            if (!tcp.ConnectAsync(host, port).Wait(timeoutMs))
                throw new TimeoutException($"Timed out connecting to GDB-RSP USB tunnel at {host}:{port}.");
            tcp.ReceiveTimeout = 5000;
            tcp.SendTimeout = 5000;
            return new GdbRspMemoryChannel(tcp.GetStream(), moduleBase, moduleSize, moduleName, ownedTcp: tcp);
        }
        catch
        {
            tcp.Dispose();
            throw;
        }
    }

    public static GdbRspMemoryChannel ConnectIosUsbmux(
        int usbmuxDeviceId,
        ushort devicePort,
        ulong moduleBase = 0,
        uint moduleSize = 0,
        string moduleName = "game_plugin",
        int tcpPortOverride = 0)
    {
        var tunnel = UsbmuxdClient.OpenUsbTunnel(usbmuxDeviceId, devicePort, timeoutMs: 2500, tcpPortOverride: tcpPortOverride)
            ?? throw new IOException($"Could not open iOS USB tunnel to device #{usbmuxDeviceId} port {devicePort}. Make sure the device is trusted and debugserver/bridge is listening.");
        try
        {
            return new GdbRspMemoryChannel(tunnel, moduleBase, moduleSize, moduleName);
        }
        catch
        {
            tunnel.Dispose();
            throw;
        }
    }

    void NegotiateSession()
    {
        lock (_ioGate)
        {
            string? ackResp = ExchangeLocked("QStartNoAckMode");
            if (string.Equals(ackResp, "OK", StringComparison.Ordinal))
                _noAckMode = true;

            string? supported = _alive ? ExchangeLocked("qSupported:PacketSize=4000") : null;
            if (!_alive || (ackResp is null && supported is null))
            {
                _alive = false;
                throw new IOException("GDB-RSP handshake timed out or target is not a valid debugserver/gdbserver.");
            }
            if (!string.IsNullOrWhiteSpace(supported))
            {
                foreach (string token in supported.Split(';', StringSplitOptions.RemoveEmptyEntries))
                {
                    if (token.StartsWith("PacketSize=", StringComparison.OrdinalIgnoreCase)
                        && int.TryParse(token["PacketSize=".Length..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int pkt)
                        && pkt >= 128)
                    {
                        _negotiatedPacketSize = Math.Clamp(pkt, 128, 65536);
                        break;
                    }
                }
            }

            if (ModuleBase == 0)
                TryDiscoverMainModuleLocked();

            if (!_alive)
                throw new IOException("GDB-RSP session disconnected or timed out during module discovery.");

            if (ModuleBase != 0 && ModuleSize == 0)
                TryInferModuleSizeLocked();

            if (ModuleBase != 0 && PeTimestamp == 0)
            {
                uint uuid = Fm27RuntimeScanner.ReadMachOUuidFingerprint(this);
                if (uuid == 0) uuid = Fm27RuntimeScanner.ReadElfBuildIdFingerprint(this);
                if (uuid != 0) PeTimestamp = uuid;
            }
        }
    }

    void TryInferModuleSizeLocked()
    {
        var secs = Fm27RuntimeScanner.ReadPeSections(this);
        ulong maxEnd = 0;
        foreach (var s in secs)
        {
            ulong end = (ulong)s.VirtualAddress + s.VirtualSize;
            if (end > maxEnd) maxEnd = end;
        }
        if (maxEnd > 0)
        {
            ModuleSize = maxEnd > uint.MaxValue ? uint.MaxValue : (uint)maxEnd;
            return;
        }

        // Fallback: measure contiguous readable span starting at ModuleBase via qMemoryRegionInfo
        var regs = EnumerateReadableRegions();
        ulong spanEnd = ModuleBase;
        foreach (var r in regs.OrderBy(x => x.BaseAddress))
        {
            if (r.BaseAddress <= spanEnd && r.BaseAddress + r.Size > spanEnd)
                spanEnd = r.BaseAddress + r.Size;
            else if (spanEnd > ModuleBase && r.BaseAddress > spanEnd + 0x10_0000UL)
                break;
        }
        if (spanEnd > ModuleBase)
        {
            ulong diff = spanEnd - ModuleBase;
            ModuleSize = diff > uint.MaxValue ? uint.MaxValue : (uint)diff;
        }
    }

    string? ReadXferAllLocked(string objectName)
    {
        var full = new StringBuilder(4096);
        int offset = 0;
        const int maxBytes = 4 * 1024 * 1024;
        for (int chunk = 0; chunk < 1024 && full.Length < maxBytes; chunk++)
        {
            string? resp = ExchangeLocked($"qXfer:{objectName}:read::{offset:x},4000");
            if (string.IsNullOrEmpty(resp) || resp.StartsWith('E'))
                return full.Length > 0 ? full.ToString() : null;
            char kind = resp[0];
            if (kind != 'l' && kind != 'm')
                return full.Length > 0 ? full.ToString() : null;
            string piece = resp[1..];
            full.Append(piece);
            if (kind == 'l' || piece.Length == 0)
                break;
            offset += piece.Length;
        }
        return full.Length > 0 ? full.ToString() : null;
    }

    void TryDiscoverMainModuleLocked()
    {
        // 1. Apple debugserver / pymobiledevice3 fast JSON query (omit load_commands to keep payload small & fast over USB)
        string? appleJson = ExchangeLocked("jGetLoadedDynamicLibrariesInfos:{\"fetch_all_solibs\":true,\"report_load_commands\":false}");
        if (_alive && (string.IsNullOrWhiteSpace(appleJson) || !appleJson.StartsWith('{')))
            appleJson = ExchangeLocked("jGetLoadedDynamicLibrariesInfos:{\"fetch_all_solibs\":true}");
        if (!string.IsNullOrWhiteSpace(appleJson) && appleJson.StartsWith('{'))
        {
            var (jsonBase, jsonName) = ParseMainModuleFromAppleImagesJson(appleJson, ModuleName);
            if (jsonBase >= 0x10000)
            {
                ModuleBase = jsonBase;
                if (!string.IsNullOrWhiteSpace(jsonName))
                    ModuleName = jsonName;
                return;
            }
        }
        if (!_alive) return;

        // 2. Fallback: XML library lists (libraries-macho / Android gdbserver libraries-svr4) with full chunked 'm' pagination
        string? payload = ReadXferAllLocked("libraries-macho");
        if (string.IsNullOrWhiteSpace(payload))
            payload = ReadXferAllLocked("libraries-svr4");
        if (string.IsNullOrWhiteSpace(payload))
            return;

        ulong discoveredBase = ParseMainModuleBaseFromLibraryXml(payload, ModuleName);
        if (discoveredBase >= 0x10000)
            ModuleBase = discoveredBase;
    }

    public static (ulong BaseAddress, string? ModuleName) ParseMainModuleFromAppleImagesJson(string json, string moduleName)
    {
        if (string.IsNullOrWhiteSpace(json))
            return (0, null);
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("images", out var images) || images.ValueKind != JsonValueKind.Array)
                return (0, null);

            var candidates = new List<(string BaseName, ulong LoadAddr)>();
            foreach (var img in images.EnumerateArray())
            {
                string? pathname = img.TryGetProperty("pathname", out var pEl) && pEl.ValueKind == JsonValueKind.String
                    ? pEl.GetString()
                    : null;
                if (string.IsNullOrWhiteSpace(pathname)) continue;
                string baseName = Path.GetFileName(pathname.Replace('\\', '/'));
                if (string.IsNullOrWhiteSpace(baseName)) continue;

                ulong addr = 0;
                if (img.TryGetProperty("load_address", out var addrEl))
                {
                    if (addrEl.ValueKind == JsonValueKind.Number)
                        addrEl.TryGetUInt64(out addr);
                    else if (addrEl.ValueKind == JsonValueKind.String)
                    {
                        string s = addrEl.GetString() ?? "";
                        if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                            ulong.TryParse(s[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out addr);
                        else
                            ulong.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out addr);
                    }
                }
                if (addr < 0x10000 && img.TryGetProperty("segments", out var segs) && segs.ValueKind == JsonValueKind.Array)
                {
                    foreach (var seg in segs.EnumerateArray())
                    {
                        if (seg.TryGetProperty("name", out var sn) && string.Equals(sn.GetString(), "__TEXT", StringComparison.Ordinal)
                            && seg.TryGetProperty("vmaddr", out var vm) && vm.ValueKind == JsonValueKind.Number
                            && vm.TryGetUInt64(out ulong vmAddr) && vmAddr >= 0x10000)
                        {
                            addr = vmAddr;
                            break;
                        }
                    }
                }
                if (addr >= 0x10000)
                    candidates.Add((baseName, addr & 0x0000_FFFF_FFFF_FFFFUL));
            }

            string escapedMod = Regex.Escape(string.IsNullOrWhiteSpace(moduleName) ? "game_plugin" : moduleName);
            string[] tiers =
            [
                $@"(?:{escapedMod}|game_plugin|libgame_plugin|libfm(?!od)\w*)",
                @"(?:UnityFramework|libil2cpp|libunity)",
                @"(?:Football\s*Manager|FM27|FMTouch)",
            ];
            foreach (string tier in tiers)
            {
                foreach (var (baseName, addr) in candidates)
                {
                    if (baseName.Contains("fmod", StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (Regex.IsMatch(baseName, tier, RegexOptions.IgnoreCase))
                        return (addr, baseName);
                }
            }
        }
        catch
        {
            // Ignore malformed JSON; caller will fall back to qXfer
        }
        return (0, null);
    }

    public static ulong ParseMainModuleBaseFromLibraryXml(string payload, string moduleName)
    {
        if (string.IsNullOrWhiteSpace(payload))
            return 0;

        string escapedMod = Regex.Escape(string.IsNullOrWhiteSpace(moduleName) ? "game_plugin" : moduleName);
        // Priority tiers: match ONLY within the final path segment (basename) and exclude FMOD audio libs (libfmod*)
        // so neither parent bundle directories nor FMOD shadow the game binary.
        string[] tiers =
        [
            $"{escapedMod}|game_plugin|libgame_plugin|libfm(?!od)\\w*",
            "UnityFramework|libil2cpp|libunity",
            "Football\\s*Manager|FM27|FMTouch",
        ];

        foreach (string tier in tiers)
        {
            string basenameAttr = $@"name=[""'](?:[^""']*[\\/])?[^/""'\\]*(?:{tier})[^/""'\\]*[""']";

            // 1a. Same-tag attribute order: name before address
            var match = Regex.Match(
                payload,
                basenameAttr + @"[^>]*?(?:lm|addr|address|base|load-address)=[""'](?:0x)?([0-9a-fA-F]+)[""']",
                RegexOptions.IgnoreCase);

            // 1b. Same-tag attribute order: address before name
            if (!match.Success)
            {
                match = Regex.Match(
                    payload,
                    @"(?:lm|addr|address|base|load-address)=[""'](?:0x)?([0-9a-fA-F]+)[""'][^>]*?" + basenameAttr,
                    RegexOptions.IgnoreCase);
            }

            // 2. Apple debugserver child element format: <library name="..."><mach-header address="0x..."/>
            if (!match.Success)
            {
                match = Regex.Match(
                    payload,
                    basenameAttr + @"[^>]*>[\s\S]{0,256}?<(?:mach-header|segment)[^>]*?address=[""'](?:0x)?([0-9a-fA-F]+)[""']",
                    RegexOptions.IgnoreCase);
            }

            if (match.Success
                && ulong.TryParse(match.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ulong discoveredBase)
                && discoveredBase >= 0x10000)
            {
                return discoveredBase;
            }
        }

        return 0;
    }

    public bool TryReadBytes(ulong address, Span<byte> buffer)
    {
        if (buffer.Length == 0) return true;
        if (!IsAlive || address < 0x1000) return false;
        address &= 0x0000_FFFF_FFFF_FFFFUL; // Strip ARM64e PAC / Android Scudo TBI tag bits
        if (address < 0x1000 || address > ulong.MaxValue - (ulong)buffer.Length) return false;

        lock (_ioGate)
        {
            int maxChunk = _negotiatedPacketSize > 0
                ? Math.Clamp((_negotiatedPacketSize - 32) / 2, 64, 4096)
                : 4096;
            int offset = 0;
            while (offset < buffer.Length)
            {
                int chunk = Math.Min(maxChunk, buffer.Length - offset);
                string? resp = ExchangeLocked($"m{address + (ulong)offset:x},{chunk:x}");
                if (resp is null) return false;
                if (resp.Length == 0 || resp[0] == 'E') return false;

                string expanded = DecodeRspRle(resp);
                int gotBytes = Math.Min(chunk, expanded.Length / 2);
                if (gotBytes <= 0) return false;
                if (!TryDecodeHex(expanded.AsSpan(0, gotBytes * 2), buffer.Slice(offset, gotBytes)))
                    return false;
                offset += gotBytes;
            }
            return true;
        }
    }

    public bool TryWriteBytes(ulong address, ReadOnlySpan<byte> data)
    {
        if (data.Length == 0) return true;
        if (!IsAlive || address < 0x1000) return false;
        address &= 0x0000_FFFF_FFFF_FFFFUL; // Strip ARM64e PAC / Android Scudo TBI tag bits
        if (address < 0x1000 || address > ulong.MaxValue - (ulong)data.Length) return false;

        lock (_ioGate)
        {
            // Conservative 256-byte default when stub did not report PacketSize so writes never exceed 1KB packets
            int maxChunk = _negotiatedPacketSize > 0
                ? Math.Clamp((_negotiatedPacketSize - 64) / 2, 64, 2048)
                : 256;
            int offset = 0;
            while (offset < data.Length)
            {
                int chunk = Math.Min(maxChunk, data.Length - offset);
                var sb = new StringBuilder(32 + chunk * 2);
                sb.Append('M');
                sb.Append((address + (ulong)offset).ToString("x", CultureInfo.InvariantCulture));
                sb.Append(',');
                sb.Append(chunk.ToString("x", CultureInfo.InvariantCulture));
                sb.Append(':');
                AppendHex(sb, data.Slice(offset, chunk));

                string? resp = ExchangeLocked(sb.ToString());
                if (!string.Equals(resp, "OK", StringComparison.Ordinal))
                    return false;
                offset += chunk;
            }
            return true;
        }
    }

    public IReadOnlyList<MemoryRegionInfo> EnumerateReadableRegions()
    {
        var regions = new List<MemoryRegionInfo>();
        if (!IsAlive) return regions;

        lock (_ioGate)
        {
            ulong cursor = 0;
            for (int i = 0; i < 65536; i++)
            {
                string? resp = ExchangeLocked($"qMemoryRegionInfo:{cursor:x}");
                if (string.IsNullOrEmpty(resp) || resp.StartsWith('E')) break;

                ulong start = 0, size = 0;
                string perms = "";
                foreach (string kv in resp.Split(';', StringSplitOptions.RemoveEmptyEntries))
                {
                    int colon = kv.IndexOf(':');
                    if (colon <= 0) continue;
                    string k = kv[..colon];
                    string v = kv[(colon + 1)..];
                    if (k == "start") ulong.TryParse(v, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out start);
                    else if (k == "size") ulong.TryParse(v, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out size);
                    else if (k == "permissions") perms = v;
                }
                if (size == 0) break;
                if (perms.Contains('r', StringComparison.OrdinalIgnoreCase))
                    regions.Add(new MemoryRegionInfo(start, size, perms.Contains('w', StringComparison.OrdinalIgnoreCase)));

                if (ulong.MaxValue - start <= size) break;
                ulong next = start + size;
                if (next <= cursor) break;
                cursor = next;
            }
        }
        return regions;
    }

    string? ExchangeLocked(string payload)
    {
        if (!_alive || _disposed) return null;
        string packet = FramePacket(EscapeRspBinary(payload));
        byte[] packetBytes = Encoding.ASCII.GetBytes(packet);

        try
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                _stream.Write(packetBytes, 0, packetBytes.Length);
                _stream.Flush();

                if (!_noAckMode)
                {
                    int ack = _readStream.ReadByte();
                    if (ack < 0) { _alive = false; return null; }
                    if (ack == '-') continue;
                    if (ack == '$')
                    {
                        string? directBody = ReadPacketBodyAfterDollarLocked();
                        if (directBody is not null || !_alive) return directBody;
                        // Checksum mismatch: we sent '-', read the stub's retransmitted packet before retrying
                        if (TryReadRetransmittedPacketLocked(out string? retransDirect))
                            return retransDirect;
                        continue;
                    }
                }

                // Read until '$'
                int ch;
                do
                {
                    ch = _readStream.ReadByte();
                    if (ch < 0) { _alive = false; return null; }
                } while (ch != '$');

                string? body = ReadPacketBodyAfterDollarLocked();
                if (body is not null || !_alive) return body;
                if (TryReadRetransmittedPacketLocked(out string? retrans))
                    return retrans;
            }
            return null;
        }
        catch
        {
            _alive = false;
            return null;
        }
    }

    bool TryReadRetransmittedPacketLocked(out string? result)
    {
        result = null;
        if (!_alive || _noAckMode) return false;
        for (int retry = 0; retry < 2 && _alive; retry++)
        {
            int ch;
            do
            {
                ch = _readStream.ReadByte();
                if (ch < 0) { _alive = false; return false; }
            } while (ch != '$');
            result = ReadPacketBodyAfterDollarLocked();
            if (result is not null) return true;
        }
        return false;
    }

    string? ReadPacketBodyAfterDollarLocked()
    {
        var sb = new StringBuilder(256);
        int sum = 0;
        while (true)
        {
            int b = _readStream.ReadByte();
            if (b < 0) { _alive = false; return null; }
            if (b == '#') break;
            sum = (sum + b) & 0xFF;
            if (b == 0x7D) // GDB-RSP binary escape '}'
            {
                int esc = _readStream.ReadByte();
                if (esc < 0) { _alive = false; return null; }
                sum = (sum + esc) & 0xFF;
                sb.Append((char)(esc ^ 0x20));
            }
            else
            {
                sb.Append((char)b);
            }
        }

        int hi = _readStream.ReadByte();
        int lo = _readStream.ReadByte();
        if (hi < 0 || lo < 0) { _alive = false; return null; }

        int expected = (HexVal((char)hi) << 4) | HexVal((char)lo);
        if (!_noAckMode)
        {
            _stream.WriteByte(expected == sum ? (byte)'+' : (byte)'-');
            _stream.Flush();
        }
        return expected == sum ? sb.ToString() : null;
    }

    public static string EscapeRspBinary(string payload)
    {
        if (payload.IndexOfAny(['$', '#', '}', '*']) < 0)
            return payload;
        var sb = new StringBuilder(payload.Length + 8);
        foreach (char c in payload)
        {
            if (c is '$' or '#' or '}' or '*')
            {
                sb.Append('}');
                sb.Append((char)(c ^ 0x20));
            }
            else
            {
                sb.Append(c);
            }
        }
        return sb.ToString();
    }

    public static string FramePacket(string payload)
    {
        int sum = 0;
        foreach (char c in payload) sum = (sum + (byte)c) & 0xFF;
        return $"${payload}#{sum:x2}";
    }

    public static string DecodeRspRle(string raw)
    {
        if (!raw.Contains('*')) return raw;
        var sb = new StringBuilder(raw.Length * 2);
        for (int i = 0; i < raw.Length; i++)
        {
            char c = raw[i];
            if (c == '*')
            {
                // Fail closed on malformed RLE (leading '*', trailing '*', or invalid repeat count)
                if (i == 0 || i + 1 >= raw.Length)
                    return "";
                int repeat = raw[i + 1] - 29;
                if (repeat <= 0 || repeat > 128)
                    return "";
                sb.Append(raw[i - 1], repeat);
                i++;
            }
            else
            {
                sb.Append(c);
            }
        }
        return sb.ToString();
    }

    static bool TryDecodeHex(ReadOnlySpan<char> hex, Span<byte> dest)
    {
        for (int i = 0; i < dest.Length; i++)
        {
            int hi = HexVal(hex[i * 2]);
            int lo = HexVal(hex[i * 2 + 1]);
            if (hi < 0 || lo < 0) return false;
            dest[i] = (byte)((hi << 4) | lo);
        }
        return true;
    }

    static void AppendHex(StringBuilder sb, ReadOnlySpan<byte> bytes)
    {
        const string Hex = "0123456789abcdef";
        foreach (byte b in bytes)
        {
            sb.Append(Hex[b >> 4]);
            sb.Append(Hex[b & 0xF]);
        }
    }

    static int HexVal(char c) => c switch
    {
        >= '0' and <= '9' => c - '0',
        >= 'a' and <= 'f' => c - 'a' + 10,
        >= 'A' and <= 'F' => c - 'A' + 10,
        _ => -1,
    };

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _alive = false;
        try { _stream.Dispose(); } catch { }
        try { _ownedTcp?.Dispose(); } catch { }
    }
}

public enum AdbRootMode { None, DirectRoot, SuDashC, SuZero }

/// <summary>
/// Clean-room Android USB <c>adb</c> live RAM channel using authorized root (<c>adb root</c> / <c>su -c</c> / <c>su 0</c>)
/// <c>/proc/&lt;pid&gt;/mem</c> + <c>/proc/&lt;pid&gt;/maps</c>. Always wrap in <see cref="PagedMemoryChannel"/> for fast 4KB-aligned snapshot reads.
/// </summary>
public sealed class AdbRootMemoryChannel : IMemoryChannel
{
    static readonly byte[] WriteOkMarker = Encoding.ASCII.GetBytes("__OK__");

    readonly string _adbPath;
    readonly string _serial;
    readonly int _pid;
    readonly AdbRootMode _rootMode;
    readonly List<MemoryRegionInfo> _regions;
    readonly object _ioGate = new();
    volatile bool _alive = true;
    bool _disposed;

    public ulong ModuleBase { get; }
    public uint ModuleSize { get; }
    public uint PeTimestamp { get; }
    public string ModuleName { get; }
    public bool IsAlive => _alive && !_disposed;

    AdbRootMemoryChannel(
        string adbPath,
        string serial,
        int pid,
        AdbRootMode rootMode,
        ulong modBase,
        uint modSize,
        string modName,
        List<MemoryRegionInfo> regions,
        bool skipBuildId = false)
    {
        _adbPath = adbPath;
        _serial = serial;
        _pid = pid;
        _rootMode = rootMode;
        ModuleBase = modBase;
        ModuleSize = modSize;
        ModuleName = modName;
        _regions = regions;
        PeTimestamp = skipBuildId ? 0u : Fm27RuntimeScanner.ReadElfBuildIdFingerprint(this);
    }

    public static AdbRootMemoryChannel Attach(string adbPath, string serial, int pid, string? preferredModule = null)
    {
        if (pid <= 0) throw new ArgumentOutOfRangeException(nameof(pid));
        AdbRootMode rootMode = UsbMobileDiscovery.ProbeAndroidRootMode(adbPath, serial);
        if (rootMode == AdbRootMode.None)
            throw new UnauthorizedAccessException($"Root (adb root / su) is not available on Android device '{serial}'. Use ADB Forward + gdbserver or grant ADB root.");

        string maps = UsbMobileDiscovery.RunAdbText(adbPath, serial, 4000, "shell", UsbMobileDiscovery.BuildRootShellCommand(rootMode, $"cat /proc/{pid}/maps"));
        if (string.IsNullOrWhiteSpace(maps) || !maps.Contains('-', StringComparison.Ordinal))
            throw new UnauthorizedAccessException($"Cannot read /proc/{pid}/maps on Android device '{serial}'. Make sure root (su) is granted to ADB shell and PID {pid} is still running.");

        ParseProcMaps(maps, preferredModule, out ulong modBase, out uint modSize, out string modName, out var regions);
        if (regions.Count == 0)
            throw new UnauthorizedAccessException($"Access denied or empty /proc/{pid}/maps on Android device '{serial}'.");

        if (modBase == 0)
        {
            // Android 10-15 APKs with android:extractNativeLibs="false" mmap .so directly from split_config.arm64_v8a.apk / base.apk
            var apkCandidates = ExtractApkMappingCandidates(maps);
            if (apkCandidates.Count > 0)
            {
                using var probe = new AdbRootMemoryChannel(adbPath, serial, pid, rootMode, 0, 0, "probe", regions, skipBuildId: true);
                if (TryDiscoverModuleFromApkMappings(probe, apkCandidates, preferredModule, out ulong apkModBase, out uint apkModSize, out string apkModName))
                {
                    modBase = apkModBase;
                    modSize = apkModSize;
                    modName = apkModName;
                }
            }
        }
        if (modBase == 0)
            throw new InvalidOperationException($"FM Touch / Mobile engine module (.so) was not found inside /proc/{pid}/maps.");

        return new AdbRootMemoryChannel(adbPath, serial, pid, rootMode, modBase, modSize, modName, regions);
    }

    public static IReadOnlyList<(ulong BaseAddress, ulong SpanSize, string ApkName)> ExtractApkMappingCandidates(string mapsText)
    {
        var rawApkMaps = new List<(ulong Start, ulong End, bool IsExec, string Path)>();
        using var reader = new StringReader(mapsText);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (line.Length < 10) continue;
            int dash = line.IndexOf('-');
            if (dash <= 0) continue;
            int sp1 = line.IndexOf(' ', dash + 1);
            if (sp1 <= dash + 1) continue;
            if (!ulong.TryParse(line.AsSpan(0, dash), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ulong start)) continue;
            if (!ulong.TryParse(line.AsSpan(dash + 1, sp1 - dash - 1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ulong end)) continue;
            if (end <= start) continue;
            string perms = line.Length >= sp1 + 5 ? line.Substring(sp1 + 1, 4) : "";
            if (!perms.StartsWith('r')) continue;
            int pathIdx = line.IndexOf('/');
            if (pathIdx <= 0) continue;
            string fullPath = line[pathIdx..].Trim();
            if (!fullPath.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)) continue;
            if (fullPath.StartsWith("/system/", StringComparison.OrdinalIgnoreCase)
                || fullPath.StartsWith("/vendor/", StringComparison.OrdinalIgnoreCase)
                || fullPath.StartsWith("/apex/", StringComparison.OrdinalIgnoreCase)
                || fullPath.StartsWith("/product/", StringComparison.OrdinalIgnoreCase)
                || fullPath.Contains("/oat/", StringComparison.OrdinalIgnoreCase))
                continue;
            rawApkMaps.Add((start, end, perms.Contains('x'), fullPath));
        }

        // Collect potential ELF64 start addresses (r--p segment immediately preceding r-xp, or standalone r-xp)
        var candidates = new List<(ulong BaseAddress, ulong SpanSize, string ApkName, int Priority)>();
        var seenStarts = new HashSet<ulong>();
        for (int i = 0; i < rawApkMaps.Count; i++)
        {
            var cur = rawApkMaps[i];
            if (!cur.IsExec) continue;
            ulong elfStart = cur.Start;
            ulong span = cur.End - cur.Start;
            if (i > 0 && !rawApkMaps[i - 1].IsExec
                && string.Equals(rawApkMaps[i - 1].Path, cur.Path, StringComparison.OrdinalIgnoreCase)
                && rawApkMaps[i - 1].End == cur.Start)
            {
                elfStart = rawApkMaps[i - 1].Start;
                span = cur.End - elfStart;
            }
            if (!seenStarts.Add(elfStart)) continue;
            string apkName = Path.GetFileName(cur.Path);
            int prio = apkName.Contains("arm64", StringComparison.OrdinalIgnoreCase) ? 2
                : (apkName.Equals("base.apk", StringComparison.OrdinalIgnoreCase) ? 1 : 0);
            candidates.Add((elfStart, span, apkName, prio));
        }

        return candidates
            .OrderByDescending(c => c.Priority)
            .ThenByDescending(c => c.SpanSize)
            .Take(16)
            .Select(c => (c.BaseAddress, c.SpanSize, c.ApkName))
            .ToArray();
    }

    public static bool TryProbeElf64Soname(IMemoryChannel mem, ulong baseAddr, out uint modSize, out string soname)
    {
        modSize = 0;
        soname = "";
        byte[] hdr = new byte[4096];
        if (!mem.TryReadBytes(baseAddr, hdr)) return false;
        if (hdr[0] != 0x7F || hdr[1] != (byte)'E' || hdr[2] != (byte)'L' || hdr[3] != (byte)'F') return false;
        if (hdr[4] != 2 || hdr[5] != 1) return false; // ELF64 Little-Endian

        ulong phoff = BinaryPrimitives.ReadUInt64LittleEndian(hdr.AsSpan(32, 8));
        ushort phentsize = BinaryPrimitives.ReadUInt16LittleEndian(hdr.AsSpan(54, 2));
        ushort phnum = BinaryPrimitives.ReadUInt16LittleEndian(hdr.AsSpan(56, 2));
        if (phentsize < 56 || phnum == 0 || phnum > 128) return false;

        ulong minLoad = ulong.MaxValue;
        ulong maxLoad = 0;
        ulong dynVaddr = 0;
        ulong dynMemsz = 0;

        for (int i = 0; i < phnum; i++)
        {
            ulong off = phoff + (ulong)i * phentsize;
            if (off + 56 > (ulong)hdr.Length) break;
            int ioff = (int)off;
            uint pType = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(ioff, 4));
            ulong pVaddr = BinaryPrimitives.ReadUInt64LittleEndian(hdr.AsSpan(ioff + 16, 8));
            ulong pMemsz = BinaryPrimitives.ReadUInt64LittleEndian(hdr.AsSpan(ioff + 40, 8));
            if (pType == 1 && pMemsz > 0) // PT_LOAD
            {
                if (pVaddr < minLoad) minLoad = pVaddr;
                if (pVaddr + pMemsz > maxLoad) maxLoad = pVaddr + pMemsz;
            }
            else if (pType == 2 && pMemsz > 0) // PT_DYNAMIC
            {
                dynVaddr = pVaddr;
                dynMemsz = pMemsz;
            }
        }

        if (minLoad == ulong.MaxValue || maxLoad <= minLoad) return false;
        ulong totalSize = maxLoad - minLoad;
        modSize = totalSize > uint.MaxValue ? uint.MaxValue : (uint)totalSize;

        if (dynVaddr > 0 && dynMemsz >= 16)
        {
            ulong dynAddr = baseAddr + (dynVaddr - minLoad);
            int dynRead = (int)Math.Min(4096UL, dynMemsz);
            byte[] dynBuf = new byte[dynRead];
            if (mem.TryReadBytes(dynAddr, dynBuf))
            {
                ulong strtab = 0;
                ulong sonameOff = ulong.MaxValue;
                for (int o = 0; o + 16 <= dynBuf.Length; o += 16)
                {
                    long tag = BinaryPrimitives.ReadInt64LittleEndian(dynBuf.AsSpan(o, 8));
                    ulong val = BinaryPrimitives.ReadUInt64LittleEndian(dynBuf.AsSpan(o + 8, 8));
                    if (tag == 0) break; // DT_NULL
                    if (tag == 5) strtab = val; // DT_STRTAB
                    else if (tag == 14) sonameOff = val; // DT_SONAME
                }
                if (strtab > 0 && sonameOff != ulong.MaxValue && sonameOff < 0x100_0000UL)
                {
                    // On Android dynamic linker, DT_STRTAB can be either already relocated (>= baseAddr) or relative to load bias
                    ulong strBase = strtab >= baseAddr ? strtab : baseAddr + (strtab - minLoad);
                    byte[] nameBuf = new byte[128];
                    if (mem.TryReadBytes(strBase + sonameOff, nameBuf))
                    {
                        int nul = Array.IndexOf(nameBuf, (byte)0);
                        int len = nul >= 0 ? nul : nameBuf.Length;
                        if (len > 0)
                            soname = Encoding.ASCII.GetString(nameBuf, 0, len).Trim();
                    }
                }
            }
        }
        return true;
    }

    public static bool TryDiscoverModuleFromApkMappings(
        IMemoryChannel mem,
        IReadOnlyList<(ulong BaseAddress, ulong SpanSize, string ApkName)> candidates,
        string? preferredModule,
        out ulong modBase,
        out uint modSize,
        out string modName)
    {
        modBase = 0;
        modSize = 0;
        modName = "libgame_plugin.so";

        var probed = new List<(ulong Base, uint Size, string Name, int Tier)>();
        foreach (var (baseAddr, _, apkName) in candidates)
        {
            if (!TryProbeElf64Soname(mem, baseAddr, out uint elfSize, out string soname))
                continue;
            string effectiveName = string.IsNullOrWhiteSpace(soname) ? apkName : soname;
            if (effectiveName.Contains("fmod", StringComparison.OrdinalIgnoreCase))
                continue;

            int tier = 0;
            if (!string.IsNullOrWhiteSpace(preferredModule) && effectiveName.Equals(preferredModule, StringComparison.OrdinalIgnoreCase))
                tier = 4;
            else if (effectiveName.Contains("game_plugin", StringComparison.OrdinalIgnoreCase)
                     || Regex.IsMatch(effectiveName, @"libfm(?!od)\w*", RegexOptions.IgnoreCase))
                tier = 3;
            else if (effectiveName.Contains("libil2cpp", StringComparison.OrdinalIgnoreCase)
                     || effectiveName.Contains("libunity", StringComparison.OrdinalIgnoreCase))
                tier = 2;
            else if (elfSize >= 0x400_000u) // Large (>= 4MB) native game engine library fallback if DT_SONAME stripped
                tier = 1;

            if (tier > 0)
                probed.Add((baseAddr, elfSize, effectiveName, tier));
        }

        var best = probed.OrderByDescending(p => p.Tier).ThenByDescending(p => p.Size).FirstOrDefault();
        if (best.Base >= 0x10000)
        {
            modBase = best.Base;
            modSize = best.Size;
            modName = best.Name;
            return true;
        }
        return false;
    }

    public static void ParseProcMaps(
        string mapsText,
        string? preferredModule,
        out ulong modBase,
        out uint modSize,
        out string modName,
        out List<MemoryRegionInfo> regions)
    {
        modBase = 0;
        modSize = 0;
        modName = "libgame_plugin.so";
        regions = new List<MemoryRegionInfo>();

        var moduleSpans = new Dictionary<string, (ulong Min, ulong Max)>(StringComparer.OrdinalIgnoreCase);
        using var reader = new StringReader(mapsText);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (line.Length < 10) continue;
            int dash = line.IndexOf('-');
            if (dash <= 0) continue;
            int sp1 = line.IndexOf(' ', dash + 1);
            if (sp1 <= dash + 1) continue;

            if (!ulong.TryParse(line.AsSpan(0, dash), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ulong start)) continue;
            if (!ulong.TryParse(line.AsSpan(dash + 1, sp1 - dash - 1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ulong end)) continue;
            if (end <= start) continue;

            int sp2 = line.IndexOf(' ', sp1 + 1);
            string perms = sp2 > sp1 ? line[(sp1 + 1)..sp2] : "";
            if (perms.Contains('r'))
                regions.Add(new MemoryRegionInfo(start, end - start, perms.Contains('w')));

            int pathIdx = line.IndexOf('/');
            if (pathIdx > 0)
            {
                string fullPath = line[pathIdx..].Trim();
                if (fullPath.EndsWith(" (deleted)", StringComparison.OrdinalIgnoreCase))
                    fullPath = fullPath[..^" (deleted)".Length].TrimEnd();
                string fileName = Path.GetFileName(fullPath);
                if (fileName.EndsWith(".so", StringComparison.OrdinalIgnoreCase))
                {
                    if (moduleSpans.TryGetValue(fileName, out var span))
                        moduleSpans[fileName] = (Math.Min(span.Min, start), Math.Max(span.Max, end));
                    else
                        moduleSpans[fileName] = (start, end);
                }
            }
        }

        string? chosen = null;
        string[] priorities = !string.IsNullOrWhiteSpace(preferredModule)
            ? [preferredModule, "libgame_plugin.so", "libfm.so", "libil2cpp.so"]
            : ["libgame_plugin.so", "libfm.so", "libil2cpp.so"];

        foreach (string cand in priorities)
        {
            string stem = cand.Replace(".so", "", StringComparison.OrdinalIgnoreCase);
            chosen = moduleSpans.Keys.FirstOrDefault(k => string.Equals(k, cand, StringComparison.OrdinalIgnoreCase))
                  ?? moduleSpans.Keys.FirstOrDefault(k =>
                      !k.Contains("fmod", StringComparison.OrdinalIgnoreCase) &&
                      k.Contains(stem, StringComparison.OrdinalIgnoreCase));
            if (chosen is not null) break;
        }
        chosen ??= moduleSpans
            .Where(kv => !kv.Key.Contains("fmod", StringComparison.OrdinalIgnoreCase) &&
                         (kv.Key.Contains("game", StringComparison.OrdinalIgnoreCase) || kv.Key.Contains("fm", StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(kv => kv.Value.Max - kv.Value.Min)
            .Select(kv => kv.Key)
            .FirstOrDefault();

        if (chosen is not null && moduleSpans.TryGetValue(chosen, out var best))
        {
            modBase = best.Min;
            ulong total = best.Max - best.Min;
            modSize = total > uint.MaxValue ? uint.MaxValue : (uint)total;
            modName = chosen;
        }
    }

    public bool TryReadBytes(ulong address, Span<byte> buffer)
    {
        if (buffer.Length == 0) return true;
        if (!IsAlive || address < 0x1000) return false;
        address &= 0x0000_FFFF_FFFF_FFFFUL; // Strip ARM64 Scudo/TBI tag before Linux lseek
        if (address < 0x1000 || address > ulong.MaxValue - (ulong)buffer.Length) return false;

        lock (_ioGate)
        {
            // For large unaligned reads (>= 4KB), align to 4KB blocks so we avoid 250k+ bs=1 syscalls
            if (buffer.Length >= 4096 && (address % 4096 != 0 || buffer.Length % 4096 != 0))
            {
                ulong alignedStart = address & ~4095UL;
                int lead = (int)(address - alignedStart);
                int totalAligned = ((lead + buffer.Length + 4095) / 4096) * 4096;
                byte[] tmp = new byte[totalAligned];
                if (TryReadExactLocked(alignedStart, tmp))
                {
                    tmp.AsSpan(lead, buffer.Length).CopyTo(buffer);
                    return true;
                }
                // Fallback: split into unaligned head (<4KB), 4KB-aligned middle pages (bs=4096), and unaligned tail (<4KB)
                int pos = 0;
                int headRem = (int)(4096 - (address % 4096));
                if (headRem is > 0 and < 4096)
                {
                    int headTake = Math.Min(headRem, buffer.Length);
                    if (!TryReadExactLocked(address, buffer.Slice(0, headTake)))
                        return false;
                    pos += headTake;
                }
                while (buffer.Length - pos >= 4096)
                {
                    if (!TryReadExactLocked(address + (ulong)pos, buffer.Slice(pos, 4096)))
                        return false;
                    pos += 4096;
                }
                if (pos < buffer.Length)
                {
                    if (!TryReadExactLocked(address + (ulong)pos, buffer.Slice(pos, buffer.Length - pos)))
                        return false;
                }
                return true;
            }

            return TryReadExactLocked(address, buffer);
        }
    }

    bool TryReadExactLocked(ulong address, Span<byte> buffer)
    {
        string innerDd = (address % 4096 == 0 && buffer.Length % 4096 == 0)
            ? $"dd if=/proc/{_pid}/mem bs=4096 skip={address / 4096} count={buffer.Length / 4096} 2>/dev/null"
            : $"dd if=/proc/{_pid}/mem bs=1 skip={address} count={buffer.Length} 2>/dev/null";
        // adb exec-out runs /system/bin/sh -c "<args>" on Android; pass shellCmd directly so exec 2>/dev/null applies to su/dd
        string shellCmd = $"exec 2>/dev/null; {UsbMobileDiscovery.BuildRootShellCommand(_rootMode, innerDd)}";

        var (raw, transportLost, _) = UsbMobileDiscovery.RunAdbBinary(_adbPath, _serial, null, 4500, "exec-out", shellCmd);
        if (transportLost)
        {
            _alive = false;
            return false;
        }
        if (raw is null || raw.Length < buffer.Length) return false;
        raw.AsSpan(0, buffer.Length).CopyTo(buffer);
        return true;
    }

    public bool TryWriteBytes(ulong address, ReadOnlySpan<byte> data)
    {
        if (data.Length == 0) return true;
        if (!IsAlive || address < 0x1000) return false;
        address &= 0x0000_FFFF_FFFF_FFFFUL; // Strip ARM64 Scudo/TBI tag before Linux lseek
        if (address < 0x1000 || address > ulong.MaxValue - (ulong)data.Length) return false;

        lock (_ioGate)
        {
            // AOSP `adb exec-out` is stdout-only and never forwards host stdin to Android.
            // Encode write bytes inline via toybox `base64 -d` (chunked <= 2KB for safe CLI length) and verify `__OK__` on stdout.
            const int maxChunk = 2048;
            int offset = 0;
            while (offset < data.Length)
            {
                int take = Math.Min(maxChunk, data.Length - offset);
                string b64 = Convert.ToBase64String(data.Slice(offset, take));
                // Verify both exit status (pipefail when supported) AND dd's "{take}+0 records out" so a failing base64 -d
                // can never cause dd to exit 0 with 0 bytes written and print a false __OK__.
                string innerDd = $"set -o pipefail 2>/dev/null; printf '%s' '{b64}' | base64 -d | dd of=/proc/{_pid}/mem bs=1 seek={address + (ulong)offset} count={take} conv=notrunc 2>&1 && printf __OK__";
                string shellCmd = UsbMobileDiscovery.BuildRootShellCommand(_rootMode, innerDd);
                var (res, transportLost, _) = UsbMobileDiscovery.RunAdbBinary(_adbPath, _serial, null, 4500, "exec-out", shellCmd);
                if (transportLost)
                {
                    _alive = false;
                    return false;
                }
                if (res is null || res.AsSpan().IndexOf(WriteOkMarker) < 0)
                    return false;
                byte[] expectedCount = Encoding.ASCII.GetBytes($"{take}+0 records out");
                if (res.AsSpan().IndexOf(expectedCount) < 0)
                    return false;
                offset += take;
            }
            return true;
        }
    }

    public IReadOnlyList<MemoryRegionInfo> EnumerateReadableRegions() => _regions;

    public void Dispose()
    {
        _disposed = true;
        _alive = false;
    }
}

/// <summary>
/// Cross-platform USB device discovery &amp; ADB/usbmuxd helper for FM Touch on Android and iOS / iPadOS.
/// </summary>
public static class UsbMobileDiscovery
{
    static readonly ConcurrentDictionary<string, bool> CachedAndroidRootBySerial = new(StringComparer.OrdinalIgnoreCase);

    static readonly string[] KnownAndroidFmPackages =
    [
        "com.sega.score.touch",
        "com.sega.score",
        "com.netflix.NGP.FootballManagerMobile",
        "com.netflix.NGP.FootballManager",
        "com.sigames.fm27touch",
        "com.sigames.fm26touch",
        "com.sigames.fm24touch",
        "com.sigames.fm",
    ];

    public static string? ResolveAdbPath(string? overridePath = null)
    {
        if (!string.IsNullOrWhiteSpace(overridePath) && File.Exists(overridePath))
            return overridePath;

        string exeName = OperatingSystem.IsWindows() ? "adb.exe" : "adb";
        var candidates = new List<string>();
        string? envHome = Environment.GetEnvironmentVariable("ANDROID_HOME");
        if (!string.IsNullOrWhiteSpace(envHome)) candidates.Add(Path.Combine(envHome, "platform-tools", exeName));
        string? envSdk = Environment.GetEnvironmentVariable("ANDROID_SDK_ROOT");
        if (!string.IsNullOrWhiteSpace(envSdk)) candidates.Add(Path.Combine(envSdk, "platform-tools", exeName));

        if (OperatingSystem.IsWindows())
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            candidates.Add(Path.Combine(localApp, "Android", "Sdk", "platform-tools", "adb.exe"));
            candidates.Add(Path.Combine(AppContext.BaseDirectory, "adb.exe"));
        }
        else if (OperatingSystem.IsMacOS())
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            candidates.Add(Path.Combine(home, "Library", "Android", "sdk", "platform-tools", "adb"));
            candidates.Add("/opt/homebrew/bin/adb");
            candidates.Add("/usr/local/bin/adb");
        }

        foreach (string c in candidates)
        {
            if (File.Exists(c)) return c;
        }

        string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (string dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                string full = Path.Combine(dir.Trim(), exeName);
                if (File.Exists(full)) return full;
            }
            catch { }
        }
        return null;
    }

    public static IReadOnlyList<UsbMobileDevice> DiscoverAll(string? adbOverridePath = null, int usbmuxPortOverride = 0)
    {
        var list = new List<UsbMobileDevice>();
        list.AddRange(DiscoverAndroidDevices(adbOverridePath));
        list.AddRange(DiscoverIosDevices(usbmuxPortOverride));
        return list;
    }

    public static UsbEnvironmentDiagnostics DiagnoseEnvironment(
        string? adbOverridePath = null,
        int probePort = 12345,
        string probeHost = "127.0.0.1",
        int usbmuxPortOverride = 0,
        bool allowCachedRoot = false)
    {
        string? adb = ResolveAdbPath(adbOverridePath);
        var android = adb is not null ? DiscoverAndroidDevices(adb, allowCachedRoot) : [];
        bool usbmuxdOk = UsbmuxdClient.IsDaemonReachable(timeoutMs: 450, tcpPortOverride: usbmuxPortOverride);
        var ios = usbmuxdOk ? DiscoverIosDevices(usbmuxPortOverride) : [];
        bool localPortOpen = probePort is >= 1 and <= 65535 && GdbRspMemoryChannel.ProbePort(probeHost, probePort, timeoutMs: 300);

        var all = new List<UsbMobileDevice>(android.Count + ios.Count);
        all.AddRange(android);
        foreach (var d in ios)
        {
            all.Add(localPortOpen
                ? d with
                {
                    HasRootOrDebugBridge = true,
                    TransportHint = $"USB Connected · Local GDB-RSP :{probePort} Ready",
                }
                : d);
        }
        return new UsbEnvironmentDiagnostics(adb is not null, adb, usbmuxdOk, localPortOpen, probePort, all);
    }

    public static IReadOnlyList<UsbMobileDevice> DiscoverAndroidDevices(string? adbOverridePath = null, bool allowCachedRoot = false)
    {
        string? adb = ResolveAdbPath(adbOverridePath);
        if (adb is null) return [];

        // 4500ms accommodates cold adb daemon startup on first scan
        string output = RunProcessText(adb, 4500, "devices", "-l");
        var parsed = ParseAdbDevicesOutput(output);
        var enriched = new List<UsbMobileDevice>(parsed.Count);

        // Prune cached root flags for devices that were unplugged or had USB debugging revoked
        var activeAuthorized = new HashSet<string>(
            parsed.Where(d => d.IsAuthorized).Select(d => d.Id),
            StringComparer.OrdinalIgnoreCase);
        foreach (string key in CachedAndroidRootBySerial.Keys.ToArray())
        {
            if (!activeAuthorized.Contains(key))
                CachedAndroidRootBySerial.TryRemove(key, out _);
        }

        // Non-root probe runs OS + pidof (with ps fallback for older toolbox/restricted shells) + uid first
        // (never triggers Magisk/KernelSU prompt spam on 2.5s watcher ticks)
        const string fastProbeCmd =
            "echo __OS__:$(getprop ro.build.version.release); " +
            "echo __ID__:$(id 2>/dev/null); " +
            "found=0; " +
            "for p in com.sega.score.touch com.sega.score com.netflix.NGP.FootballManagerMobile com.netflix.NGP.FootballManager com.sigames.fm27touch com.sigames.fm26touch com.sigames.fm24touch com.sigames.fm; do " +
            "  pid=$(pidof $p 2>/dev/null); if [ -n \"$pid\" ]; then echo __FM__:$p:$pid; found=1; fi; " +
            "done; " +
            "if [ \"$found\" = \"0\" ]; then echo __PS__; (ps -A -o PID,NAME 2>/dev/null || ps 2>/dev/null) | grep -E \"com\\.sega\\.score|FootballManager|com\\.sigames\\.fm\" 2>/dev/null; fi";

        foreach (var dev in parsed)
        {
            if (!dev.IsAuthorized)
            {
                enriched.Add(dev);
                continue;
            }

            string probeOut = RunAdbText(adb, dev.Id, 2500, "shell", fastProbeCmd);
            var item = ParseAndroidDeviceProbe(dev, probeOut);

            bool hasRoot = item.HasRootOrDebugBridge;
            if (!hasRoot)
            {
                if (allowCachedRoot && CachedAndroidRootBySerial.TryGetValue(dev.Id, out bool cachedRoot))
                {
                    hasRoot = cachedRoot;
                }
                else
                {
                    // Probe su separately so interactive Magisk prompts cannot discard OS/PID output
                    string suOut = RunAdbText(adb, dev.Id, 1800, "shell", "echo __SUC__:$(su -c id 2>/dev/null); echo __SU0__:$(su 0 id 2>/dev/null)");
                    bool probeRan = suOut.Contains("__SUC__:", StringComparison.Ordinal) || suOut.Contains("__SU0__:", StringComparison.Ordinal);
                    if (probeRan)
                    {
                        hasRoot = suOut.Contains("uid=0", StringComparison.OrdinalIgnoreCase);
                        CachedAndroidRootBySerial[dev.Id] = hasRoot;
                    }
                    else if (CachedAndroidRootBySerial.TryGetValue(dev.Id, out bool prevRoot))
                    {
                        // Do not poison cache with false on a transient adb timeout/drop
                        hasRoot = prevRoot;
                    }
                }
            }
            else
            {
                CachedAndroidRootBySerial[dev.Id] = true;
            }

            if (hasRoot != item.HasRootOrDebugBridge)
            {
                string updatedHint = hasRoot
                    ? (item.DetectedGamePid is > 0 ? "USB Root + FM Touch Ready" : "USB Root Ready — open FM Touch & load save")
                    : item.TransportHint;
                item = item with { HasRootOrDebugBridge = hasRoot, TransportHint = updatedHint };
            }
            enriched.Add(item);
        }
        return enriched;
    }

    public static UsbMobileDevice ParseAndroidDeviceProbe(UsbMobileDevice baseDevice, string probeOut)
    {
        string osVer = "";
        bool hasRoot = false;
        string? fmPkg = null;
        int? fmPid = null;

        if (!string.IsNullOrWhiteSpace(probeOut))
        {
            bool inPsFallback = false;
            using var sr = new StringReader(probeOut);
            string? line;
            while ((line = sr.ReadLine()) is not null)
            {
                string t = line.Trim();
                if (t.StartsWith("__OS__:", StringComparison.Ordinal))
                {
                    osVer = t["__OS__:".Length..].Trim();
                }
                else if (t.StartsWith("__ID__:", StringComparison.Ordinal) ||
                         t.StartsWith("__SUC__:", StringComparison.Ordinal) ||
                         t.StartsWith("__SU0__:", StringComparison.Ordinal))
                {
                    if (t.Contains("uid=0", StringComparison.OrdinalIgnoreCase))
                        hasRoot = true;
                }
                else if (t.Equals("__PS__", StringComparison.Ordinal))
                {
                    inPsFallback = true;
                }
                else if (fmPid is null && t.StartsWith("__FM__:", StringComparison.Ordinal))
                {
                    string rest = t["__FM__:".Length..];
                    int sep = rest.IndexOf(':');
                    if (sep > 0)
                    {
                        string pkg = rest[..sep].Trim();
                        int bestPid = int.MaxValue;
                        foreach (string tok in rest[(sep + 1)..].Split(' ', StringSplitOptions.RemoveEmptyEntries))
                        {
                            if (int.TryParse(tok, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedPid) && parsedPid > 0 && parsedPid < bestPid)
                                bestPid = parsedPid;
                        }
                        if (bestPid != int.MaxValue)
                        {
                            fmPkg = pkg;
                            fmPid = bestPid;
                        }
                    }
                }
                else if (inPsFallback && !string.IsNullOrWhiteSpace(t))
                {
                    string[] cols = t.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (cols.Length < 2) continue;
                    string procName = cols[^1];
                    string? matchedPkg = KnownAndroidFmPackages.FirstOrDefault(p =>
                        string.Equals(procName, p, StringComparison.OrdinalIgnoreCase));
                    if (matchedPkg is null) continue;

                    // ps -A -o PID,NAME puts PID in col[0]; legacy toolbox ps puts USER in col[0] and PID in col[1]
                    int candidatePid = 0;
                    if (!int.TryParse(cols[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out candidatePid) || candidatePid <= 0)
                        int.TryParse(cols[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out candidatePid);

                    if (candidatePid > 0 && (fmPid is null || candidatePid < fmPid.Value))
                    {
                        fmPkg = matchedPkg;
                        fmPid = candidatePid;
                    }
                }
            }
        }

        string hint = hasRoot
            ? (fmPid is > 0 ? "USB Root + FM Touch Ready" : "USB Root Ready — open FM Touch & load save")
            : (fmPid is > 0 ? "USB Connected — use ADB Bridge (gdbserver) or Root" : "USB Connected — open FM Touch on device");

        return baseDevice with
        {
            OsVersion = string.IsNullOrWhiteSpace(osVer) ? "Android" : $"Android {osVer}",
            HasRootOrDebugBridge = hasRoot,
            DetectedGamePackage = fmPkg,
            DetectedGamePid = fmPid,
            TransportHint = hint,
        };
    }

    public static string BuildAndroidForwardCommand(UsbMobileDevice? dev, int port)
    {
        int p = port is >= 1 and <= 65535 ? port : 12345;
        string target = dev is { Platform: UsbDevicePlatform.Android, Id.Length: > 0 } ? $"-s {dev.Id} " : "";
        return $"adb {target}forward tcp:{p} tcp:{p}";
    }

    public static string BuildAndroidGdbServerCommand(UsbMobileDevice? dev, int port)
    {
        int p = port is >= 1 and <= 65535 ? port : 12345;
        string target = dev is { Platform: UsbDevicePlatform.Android, Id.Length: > 0 } ? $"-s {dev.Id} " : "";
        string pidText = dev?.DetectedGamePid is { } pid ? pid.ToString(CultureInfo.InvariantCulture) : "<FM_PID>";
        return $"adb {target}shell su -c \"gdbserver :{p} --attach {pidText}\"";
    }

    public static string BuildIosPymobileCommand(UsbMobileDevice? dev, int port)
    {
        int p = port is >= 1 and <= 65535 ? port : 12345;
        string udidArg = dev is { Platform: UsbDevicePlatform.Ios, Id.Length: > 0 } && !dev.Id.StartsWith("usbmux-", StringComparison.Ordinal)
            ? $"--udid {dev.Id} "
            : "";
        return $"pymobiledevice3 developer debugserver start-server {udidArg}--port {p}";
    }

    public static string BuildIosIproxyCommand(UsbMobileDevice? dev, int port)
    {
        int p = port is >= 1 and <= 65535 ? port : 12345;
        string udidArg = dev is { Platform: UsbDevicePlatform.Ios, Id.Length: > 0 } && !dev.Id.StartsWith("usbmux-", StringComparison.Ordinal)
            ? $" -u {dev.Id}"
            : "";
        return $"iproxy {p} {p}{udidArg}";
    }

    public static IReadOnlyList<UsbMobileDevice> ParseAdbDevicesOutput(string stdout)
    {
        var list = new List<UsbMobileDevice>();
        if (string.IsNullOrWhiteSpace(stdout)) return list;

        using var reader = new StringReader(stdout);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            string trimmed = line.Trim();
            if (string.IsNullOrEmpty(trimmed) || trimmed.StartsWith("List of devices", StringComparison.OrdinalIgnoreCase) || trimmed.StartsWith('*'))
                continue;

            string[] parts = trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) continue;

            string serial = parts[0];
            string state = parts[1];
            string model = serial;
            foreach (string tok in parts.Skip(2))
            {
                if (tok.StartsWith("model:", StringComparison.OrdinalIgnoreCase))
                    model = tok[6..].Replace('_', ' ');
            }

            bool authorized = string.Equals(state, "device", StringComparison.OrdinalIgnoreCase);
            string hint = authorized
                ? "ADB USB Connected"
                : string.Equals(state, "unauthorized", StringComparison.OrdinalIgnoreCase)
                    ? "Tap 'Allow USB Debugging' on your Android screen"
                    : $"Device state: {state}";

            list.Add(new UsbMobileDevice(
                Id: serial,
                DisplayName: model,
                Platform: UsbDevicePlatform.Android,
                OsVersion: "Android",
                State: state,
                IsAuthorized: authorized,
                HasRootOrDebugBridge: false,
                DetectedGamePackage: null,
                DetectedGamePid: null,
                TransportHint: hint));
        }
        return list;
    }

    public static IReadOnlyList<UsbMobileDevice> DiscoverIosDevices(int usbmuxPortOverride = 0)
    {
        var list = new List<UsbMobileDevice>();
        var muxDevs = UsbmuxdClient.ListDevices(timeoutMs: 800, tcpPortOverride: usbmuxPortOverride);
        foreach (var d in muxDevs)
        {
            if (!string.Equals(d.ConnectionType, "USB", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(d.ConnectionType))
                continue;
            string name = UsbmuxdClient.FriendlyAppleProductName(d.ProductId);
            string shortUdid = d.SerialNumber.Length > 10 ? $"{d.SerialNumber[..6]}…{d.SerialNumber[^4..]}" : d.SerialNumber;
            list.Add(new UsbmuxDeviceBridge(d, name, shortUdid).ToDevice());
        }
        return list;
    }

    readonly record struct UsbmuxDeviceBridge(UsbmuxdClient.UsbmuxDeviceEntry Entry, string Name, string ShortUdid)
    {
        public UsbMobileDevice ToDevice() => new(
            Id: string.IsNullOrWhiteSpace(Entry.SerialNumber) ? $"usbmux-{Entry.DeviceId}" : Entry.SerialNumber,
            DisplayName: $"{Name} ({ShortUdid})",
            Platform: UsbDevicePlatform.Ios,
            OsVersion: "iOS / iPadOS",
            State: "usb",
            IsAuthorized: true,
            HasRootOrDebugBridge: false,
            DetectedGamePackage: "FM27 Touch",
            DetectedGamePid: null,
            TransportHint: "USB Connected — start debugserver / pymobiledevice3 tunnel to edit live",
            UsbmuxDeviceId: Entry.DeviceId);
    }

    public static AdbRootMode ProbeAndroidRootMode(string adbPath, string serial)
    {
        if (RunAdbText(adbPath, serial, 1200, "shell", "id").Contains("uid=0", StringComparison.OrdinalIgnoreCase))
            return AdbRootMode.DirectRoot;
        if (RunAdbText(adbPath, serial, 1500, "shell", "su -c id").Contains("uid=0", StringComparison.OrdinalIgnoreCase))
            return AdbRootMode.SuDashC;
        if (RunAdbText(adbPath, serial, 1500, "shell", "su 0 id").Contains("uid=0", StringComparison.OrdinalIgnoreCase))
            return AdbRootMode.SuZero;
        return AdbRootMode.None;
    }

    public static string BuildRootShellCommand(AdbRootMode mode, string innerCommand)
    {
        string escaped = innerCommand.Replace("\"", "\\\"", StringComparison.Ordinal);
        return mode switch
        {
            AdbRootMode.DirectRoot => innerCommand,
            AdbRootMode.SuDashC => $"su -c \"{escaped}\"",
            AdbRootMode.SuZero => $"su 0 sh -c \"{escaped}\"",
            _ => innerCommand,
        };
    }

    public static bool SetupAdbForward(string adbPath, string serial, int localPort, int remotePort)
    {
        if (localPort is < 1 or > 65535 || remotePort is < 1 or > 65535) return false;
        var (ok, outText) = RunProcessTextWithExit(adbPath, 2500, "-s", serial, "forward", $"tcp:{localPort}", $"tcp:{remotePort}");
        return ok && !outText.Contains("error:", StringComparison.OrdinalIgnoreCase);
    }

    internal static string RunAdbText(string adbPath, string serial, int timeoutMs, params string[] args)
    {
        var all = new string[args.Length + 2];
        all[0] = "-s";
        all[1] = serial;
        Array.Copy(args, 0, all, 2, args.Length);
        return RunProcessText(adbPath, timeoutMs, all);
    }

    internal static string RunProcessText(string exePath, int timeoutMs, params string[] args) =>
        RunProcessTextWithExit(exePath, timeoutMs, args).Output;

    internal static (bool Success, string Output) RunProcessTextWithExit(string exePath, int timeoutMs, params string[] args)
    {
        try
        {
            using var proc = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = exePath,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                },
            };
            foreach (string a in args) proc.StartInfo.ArgumentList.Add(a);
            if (!proc.Start()) return (false, "");
            var outTask = proc.StandardOutput.ReadToEndAsync();
            var errTask = proc.StandardError.ReadToEndAsync();
            if (!proc.WaitForExit(timeoutMs))
            {
                try { proc.Kill(entireProcessTree: true); } catch { }
                return (false, "");
            }
            string merged = (outTask.Result + "\n" + errTask.Result).Trim();
            return (proc.ExitCode == 0, merged);
        }
        catch
        {
            return (false, "");
        }
    }

    internal static (byte[]? Data, bool TransportLost, bool TimedOut) RunAdbBinary(string adbPath, string serial, byte[]? stdinData, int timeoutMs, params string[] args)
    {
        try
        {
            using var proc = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = adbPath,
                    RedirectStandardInput = stdinData is not null,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                },
            };
            proc.StartInfo.ArgumentList.Add("-s");
            proc.StartInfo.ArgumentList.Add(serial);
            foreach (string a in args) proc.StartInfo.ArgumentList.Add(a);
            if (!proc.Start()) return (null, true, false);

            if (stdinData is not null)
            {
                proc.StandardInput.BaseStream.Write(stdinData, 0, stdinData.Length);
                proc.StandardInput.BaseStream.Flush();
                proc.StandardInput.Close();
            }

            using var cts = new CancellationTokenSource();
            var ms = new MemoryStream();
            var copyTask = proc.StandardOutput.BaseStream.CopyToAsync(ms, cts.Token);
            var errTask = proc.StandardError.ReadToEndAsync(cts.Token);
            if (!proc.WaitForExit(timeoutMs))
            {
                try { proc.Kill(entireProcessTree: true); } catch { }
                try { cts.Cancel(); } catch { }
                try { copyTask.Wait(300); } catch { }
                try { errTask.Wait(150); } catch { }
                if (copyTask.IsCompleted)
                    ms.Dispose();
                // A single slow read timeout must NOT permanently kill the live USB session
                return (null, false, true);
            }

            int drainTimeoutMs = Math.Max(1500, timeoutMs);
            bool copyDone = false;
            try
            {
                copyDone = copyTask.Wait(drainTimeoutMs) && copyTask.IsCompletedSuccessfully;
            }
            catch
            {
                copyDone = false;
            }
            if (!copyDone)
            {
                try { cts.Cancel(); } catch { }
                try { copyTask.Wait(200); } catch { }
                if (copyTask.IsCompleted)
                    ms.Dispose();
                return (null, false, true);
            }

            string err = "";
            try
            {
                if (errTask.Wait(300) && errTask.IsCompletedSuccessfully)
                    err = errTask.Result;
            }
            catch { }

            byte[] outputBytes = ms.ToArray();
            ms.Dispose();

            if (proc.ExitCode == 0)
                return (outputBytes, false, false);

            bool transportLost = err.Contains("not found", StringComparison.OrdinalIgnoreCase)
                || err.Contains("offline", StringComparison.OrdinalIgnoreCase)
                || err.Contains("closed", StringComparison.OrdinalIgnoreCase)
                || err.Contains("protocol fault", StringComparison.OrdinalIgnoreCase)
                || err.Contains("no devices", StringComparison.OrdinalIgnoreCase);
            return (null, transportLost, false);
        }
        catch
        {
            return (null, true, false);
        }
    }
}
