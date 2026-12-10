using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Core.Storage;

namespace ShinryoOrigin.Core.Memory;

/// <summary>Thrown when game_plugin.dll is detected in RAM but no local calibrated profile matches its PE build yet.</summary>
public sealed class Fm27ProfileMissingException : InvalidOperationException
{
    public uint PeTimestamp { get; }
    public uint ModuleSize { get; }
    public string SectionSummary { get; }
    public string UserProfilePath { get; }

    public Fm27ProfileMissingException(uint peTimestamp, uint moduleSize, string sectionSummary, string userProfilePath)
        : base($"Detected FM27 module (PE 0x{peTimestamp:X8}, Size 0x{moduleSize:X}). No local calibrated profile found at {userProfilePath}.")
    {
        PeTimestamp = peTimestamp;
        ModuleSize = moduleSize;
        SectionSummary = sectionSummary;
        UserProfilePath = userProfilePath;
    }
}

/// <summary>Clean-room reader & live patcher for FM27 Win64 process memory using <see cref="Fm27BuildCatalog"/>.</summary>
public sealed class Fm27LiveSession : IDisposable
{
    uint _resolvedDirectGameDateRva;
    readonly bool _isItanium;

    public IMemoryChannel Memory { get; }
    public Fm27BuildCatalog Catalog { get; }
    public Fm27BuildProfile Build { get; }
    public Fm27Win64Abi Abi => Catalog.Abi;

    public Fm27LiveSession(IMemoryChannel memory, Fm27BuildCatalog catalog, Fm27BuildProfile build)
    {
        Memory = memory;
        Catalog = catalog;
        Build = build;
        _resolvedDirectGameDateRva = build.DirectGameDateRva;
        _isItanium = Fm27RuntimeScanner.IsItaniumAbiModule(memory);
    }

    ulong NormalizePtr(ulong ptr) => _isItanium ? (ptr & 0x0000_FFFF_FFFF_FFFFUL) : ptr;
    bool IsValidPtr(ulong ptr) => ptr >= (_isItanium ? 0x10000UL : 0x1_0000_0000UL) && ptr <= (_isItanium ? 0xFFFF_FFFF_FFFFUL : 0x7FFF_FFFF_FFFFUL);
    ulong ReadSafePtr(byte[] buf, uint off) => NormalizePtr(ReadSafeUInt64(buf, off));
    ulong ReadMemPtr(ulong addr) => NormalizePtr(Memory.ReadUInt64(addr));

    public static bool IsDesktopGameProcessRunning()
    {
        if (OperatingSystem.IsWindows())
            return Win32MemoryChannel.IsGameProcessRunning();
        if (OperatingSystem.IsMacOS())
            return MacOsMemoryChannel.IsGameProcessRunning();
        return false;
    }

    public static IMemoryChannel AttachPlatformChannel()
    {
        if (OperatingSystem.IsWindows())
            return Win32MemoryChannel.Attach("game_plugin.dll");
        if (OperatingSystem.IsMacOS())
            return MacOsMemoryChannel.Attach("game_plugin");
        throw new PlatformNotSupportedException("Live FM27 memory attachment is supported on Windows and macOS only.");
    }

    public static Fm27LiveSession ConnectWindowsLive(bool autoCalibrate = true) =>
        ConnectLive(autoCalibrate);

    public static Fm27LiveSession ConnectLive(bool autoCalibrate = true) =>
        ConnectFromChannel(AttachPlatformChannel(), autoCalibrate);

    /// <summary>
    /// Connects a live session over an arbitrary <see cref="IMemoryChannel"/> (Windows, macOS,
    /// Android USB ADB Root, iOS USB usbmuxd, or TCP GDB-RSP tunnel), running build-profile match
    /// and optional Itanium/MSVC auto-calibration.
    /// </summary>
    public static Fm27LiveSession ConnectFromChannel(IMemoryChannel channel, bool autoCalibrate = true)
    {
        try
        {
            string profilePath = Fm27RuntimeScanner.ResolveProfilePath(channel);
            bool isTouchChannel = channel is PagedMemoryChannel or GdbRspMemoryChannel or AdbRootMemoryChannel;
            var catalog = Fm27BuildCatalog.LoadDefault(profilePath);
            var matched = catalog.Match(channel.PeTimestamp, channel.ModuleSize, channel.ModuleName);
            bool needsCalibration = matched is null ||
                                    (matched.PersonTableRva == 0 && matched.PlayerListRva == 0) ||
                                    (matched.PersonTableRva != 0 && catalog.Abi.PlayerCa == 0) ||
                                    (!isTouchChannel && matched.PersonTableRva != 0 && catalog.Abi.PlayerPreferredMoves == 0) ||
                                    (!isTouchChannel && matched.PersonTableRva != 0 && (matched.TacticsManagerRva == 0 || matched.PlayFixtureManagerRva == 0)) ||
                                    (!isTouchChannel && matched is not null && !AreCachedEntityNameOffsetsHealthy(channel, matched, catalog.Abi));

            if (needsCalibration && autoCalibrate)
            {
                var (calCatalog, calProfile, _) = Fm27AutoCalibrator.AutoCalibrateAndSave(channel, savePath: profilePath);
                if (calProfile.PersonTableRva != 0 && calCatalog.Abi.PlayerCa > 0)
                {
                    catalog = calCatalog;
                    matched = calProfile;
                }
                else
                {
                    matched = null;
                }
            }

            if (matched is null)
            {
                var sections = Fm27RuntimeScanner.ReadPeSections(channel);
                string secList = string.Join(", ", sections.Select(s => $"{s.Name}@0x{s.VirtualAddress:X}"));
                throw new Fm27ProfileMissingException(channel.PeTimestamp, channel.ModuleSize, secList, profilePath);
            }

            return new Fm27LiveSession(channel, catalog, matched);
        }
        catch
        {
            channel.Dispose();
            throw;
        }
    }

    public static Fm27LiveSession ConnectAndroidUsbRoot(
        string serial,
        int pid,
        string? adbPath = null,
        bool autoCalibrate = true)
    {
        string resolvedAdb = UsbMobileDiscovery.ResolveAdbPath(adbPath)
            ?? throw new FileNotFoundException("Android Platform-Tools (adb) not found in PATH or ANDROID_HOME.");
        var raw = AdbRootMemoryChannel.Attach(resolvedAdb, serial, pid);
        var paged = new PagedMemoryChannel(raw, ttlMs: 30_000);
        return ConnectFromChannel(paged, autoCalibrate);
    }

    public static Fm27LiveSession ConnectIosUsb(
        int usbmuxDeviceId,
        ushort devicePort,
        ulong moduleBase = 0,
        int usbmuxPortOverride = 0,
        bool autoCalibrate = true)
    {
        var raw = GdbRspMemoryChannel.ConnectIosUsbmux(usbmuxDeviceId, devicePort, moduleBase, tcpPortOverride: usbmuxPortOverride);
        var paged = new PagedMemoryChannel(raw, ttlMs: 30_000);
        return ConnectFromChannel(paged, autoCalibrate);
    }

    /// <summary>
    /// Dual-probe iOS connector: tries Apple <c>usbmuxd</c> USB tunnel first (device-side debugserver),
    /// then automatically falls back to host TCP GDB-RSP (<c>host:port</c>, e.g. iOS 17+ <c>pymobiledevice3</c> / <c>iproxy</c>).
    /// </summary>
    public static (Fm27LiveSession Session, string UsedTransport) ConnectIosUsbOrLocalTunnel(
        int usbmuxDeviceId,
        ushort port,
        string host = "127.0.0.1",
        ulong moduleBase = 0,
        int usbmuxPortOverride = 0,
        bool autoCalibrate = true)
    {
        Exception? muxErr = null;
        if (usbmuxDeviceId > 0)
        {
            try
            {
                return (ConnectIosUsb(usbmuxDeviceId, port, moduleBase, usbmuxPortOverride, autoCalibrate), $"iOS USB usbmuxd :{port}");
            }
            catch (Fm27ProfileMissingException)
            {
                throw;
            }
            catch (Exception ex)
            {
                muxErr = ex;
            }
        }

        try
        {
            return (ConnectUsbGdbRsp(host, port, moduleBase, "game_plugin", autoCalibrate), $"iOS Local Tunnel {host}:{port}");
        }
        catch (Fm27ProfileMissingException)
        {
            throw;
        }
        catch (Exception tcpErr)
        {
            throw new IOException(
                muxErr is not null
                    ? $"Could not attach to iOS GDB-RSP on port {port} via usbmuxd ({muxErr.Message}) or local tunnel {host}:{port} ({tcpErr.Message}). Start debugserver / pymobiledevice3 / iproxy first."
                    : tcpErr.Message,
                tcpErr);
        }
    }

    public static Fm27LiveSession ConnectUsbGdbRsp(
        string host,
        int port,
        ulong moduleBase = 0,
        string moduleName = "game_plugin",
        bool autoCalibrate = true)
    {
        var raw = GdbRspMemoryChannel.ConnectTcp(host, port, moduleBase, moduleName: moduleName);
        var paged = new PagedMemoryChannel(raw, ttlMs: 30_000);
        return ConnectFromChannel(paged, autoCalibrate);
    }

    public WorldSnapshot ReadWorldSnapshot(int maxPlayers = 50000)
    {
        if (Memory is PagedMemoryChannel paged)
            paged.InvalidateCache();

        if (Build.PersonTableRva != 0 && Build.PlayerSubobjectOffsets is { Count: > 0 })
            return ReadDatabaseTableWorldSnapshot(maxPlayers);

        return ReadLegacyVectorWorldSnapshot(maxPlayers);
    }

    WorldSnapshot ReadDatabaseTableWorldSnapshot(int maxPlayers)
    {
        string labelPrefix = Memory is PagedMemoryChannel ? $"FM Touch USB ({Memory.ModuleName})" : $"Live FM27 {Build.Build}";
        var snapshot = new WorldSnapshot
        {
            GameDate = ReadGameDate(),
            SourceLabel = $"{labelPrefix} (0x{Build.PeTimestamp:X8})",
            IsLiveProcess = true,
        };

        var directStrCache = new Dictionary<ulong, string>(16384);
        var nameEntryCache = new Dictionary<ulong, string>(32768);
        string ReadStrAt(ulong rawPtr)
        {
            ulong ptr = NormalizePtr(rawPtr);
            if (!IsValidPtr(ptr)) return "";
            if (directStrCache.TryGetValue(ptr, out string? cached)) return cached;
            string s = SiBinaryCodec.ReadSiString(Memory, ptr);
            directStrCache[ptr] = s;
            return s;
        }
        string ReadNameAt(ulong rawPtr)
        {
            ulong ptr = NormalizePtr(rawPtr);
            if (!IsValidPtr(ptr)) return "";
            if (nameEntryCache.TryGetValue(ptr, out string? cached)) return cached;
            string s = SiBinaryCodec.ReadSiNameField(Memory, ptr);
            nameEntryCache[ptr] = s;
            return s;
        }

        uint vecOff = Build.TableVectorPtrOffset > 0 ? Build.TableVectorPtrOffset : 0x80u;
        var nationMap = ReadNationsTable(vecOff, ReadStrAt, snapshot.Nations);
        var compMap = ReadCompetitionsTable(vecOff, nationMap, ReadStrAt, snapshot.Competitions);
        var stadiumMap = ReadStadiumsTable(vecOff, ReadStrAt);
        var clubMap = ReadClubsTable(vecOff, nationMap, stadiumMap, ReadStrAt);
        var teamMap = ReadTeamsTable(vecOff, clubMap, compMap, stadiumMap);

        var playerSubOffs = Build.PlayerSubobjectOffsets!;
        uint basePlayerSubOff = playerSubOffs.Values.Where(v => v > 0).DefaultIfEmpty(0x288u).Min();
        uint relId = Abi.PersonSubobjectIdOffset > 0 ? Abi.PersonSubobjectIdOffset : SafeRel(Abi.PlayerId, basePlayerSubOff, 0x0Cu);
        uint relFn = SafeRel(Abi.PlayerFirstName, basePlayerSubOff, 0x50u);
        uint relLn = SafeRel(Abi.PlayerLastName, basePlayerSubOff, 0x58u);
        uint relCn = SafeRel(Abi.PlayerCommonName, basePlayerSubOff, 0x60u);
        uint relNat = SafeRel(Abi.PlayerNationPtr, basePlayerSubOff, 0x68u);
        uint relDob = SafeRel(Abi.PlayerDob, basePlayerSubOff, 0x88u);
        uint relContract = SafeRel(Abi.PlayerContractPtr, basePlayerSubOff, 0xA8u);
        uint relClub = SafeRel(Abi.PlayerClubPtr, basePlayerSubOff, 0x108u);

        int scale = Math.Max(1, Abi.PlayerAttributeScale);
        var rawPersons = ReadDatabaseTablePointers(Build.PersonTableRva, vecOff, 250000);
        var contractWageTotals = new Dictionary<int, long>(4096);
        var clubWageTotals = contractWageTotals;
        var clubPlayerCounts = new Dictionary<int, int>(4096);
        var contractStartCounts = new Dictionary<DateOnly, int>();
        var contractBuf = new byte[0x80];
        var vtableBuf = new byte[8];
        var nonPlayerEntries = new List<(ulong PersonSubAddr, uint SubOff)>(12000);
        ulong userFirstTeamAddr = 0;

        foreach (ulong rawPersonSubAddr in rawPersons)
        {
            ulong personSubAddr = NormalizePtr(rawPersonSubAddr);
            if (!IsValidPtr(personSubAddr)) continue;
            if (!Memory.TryReadBytes(personSubAddr, vtableBuf)) continue;
            ulong vt = NormalizePtr(BinaryPrimitives.ReadUInt64LittleEndian(vtableBuf));
            if (vt < Memory.ModuleBase || vt >= Memory.ModuleBase + Memory.ModuleSize) continue;
            uint vtRva = (uint)(vt - Memory.ModuleBase);

            // Detect user-controlled human manager club
            if (Build.HumanVtableRva != 0 && vtRva == Build.HumanVtableRva)
            {
                ulong ht = MarkUserControlledClub(personSubAddr, relContract, relClub, clubMap, teamMap);
                if (userFirstTeamAddr == 0 && IsValidPtr(ht))
                    userFirstTeamAddr = ht;
                continue;
            }

            if (playerSubOffs.TryGetValue(vtRva, out uint itemSubOff) && itemSubOff > 0)
            {
                if (snapshot.Players.Count >= maxPlayers) continue;
                ulong playerBase = personSubAddr - itemSubOff;
                uint maxRel = Math.Max(0x160u, Math.Max(Math.Max(relClub, relContract), Math.Max(relNat, relDob)) + 16u);
                byte[] buf = new byte[itemSubOff + maxRel];
                if (!Memory.TryReadBytes(playerBase, buf)) continue;

                int subStart = (int)itemSubOff;
                if (subStart + (int)relId + 4 > buf.Length) continue;
                int id = BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan(subStart + (int)relId, 4));
                if (id <= 0) continue;

                ulong ReadSubPtr(uint rel) => subStart + (int)rel + 8 <= buf.Length
                    ? BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(subStart + (int)rel, 8))
                    : 0UL;

                string fn = ReadNameAt(ReadSubPtr(relFn));
                string ln = ReadNameAt(ReadSubPtr(relLn));
                string cn = ReadNameAt(ReadSubPtr(relCn));
                if (string.IsNullOrWhiteSpace(fn) && string.IsNullOrWhiteSpace(ln) && string.IsNullOrWhiteSpace(cn))
                    continue;

                ulong natAddr = NormalizePtr(ReadSubPtr(relNat));
                nationMap.TryGetValue(natAddr, out var nation);

                ulong contractAddr = NormalizePtr(ReadSubPtr(relContract));
                int wage = 0;
                DateOnly expiry = new(2028, 6, 30);
                DateOnly? started = null;
                DateOnly? joined = null;
                byte contractType = 1;
                ushort playingTime = 3;
                byte squadNum = 0;
                var clauses = new List<ContractClause>();
                ClubEntity? club = null;
                string compName = "";

                if (IsValidPtr(contractAddr) && Memory.TryReadBytes(contractAddr, contractBuf))
                {
                    uint wageOff = Abi.ContractWage;
                    uint expOff = Abi.ContractExpiryDate;
                    uint squadOff = Abi.ContractSquadNumber > 0
                        ? Abi.ContractSquadNumber
                        : (expOff >= 0x40 ? expOff + 0x15u : 0u);

                    if (wageOff > 0 && wageOff + 4 <= (uint)contractBuf.Length)
                    {
                        wage = Math.Max(0, BinaryPrimitives.ReadInt32LittleEndian(contractBuf.AsSpan((int)wageOff, 4)));
                        if (wageOff + 6 < (uint)contractBuf.Length)
                        {
                            byte rawType = contractBuf[wageOff + 6];
                            contractType = rawType is >= 1 and <= 6 ? rawType : (byte)1;
                        }
                    }

                    if (expOff > 0 && expOff + 4 <= (uint)contractBuf.Length)
                    {
                        uint rawExp = BinaryPrimitives.ReadUInt32LittleEndian(contractBuf.AsSpan((int)expOff, 4));
                        if (SiBinaryCodec.TryDecodePackedDate(rawExp, out var dExp))
                            expiry = dExp;
                        if (expOff >= 4)
                        {
                            uint rawStart = BinaryPrimitives.ReadUInt32LittleEndian(contractBuf.AsSpan((int)expOff - 4, 4));
                            if (SiBinaryCodec.TryDecodePackedDate(rawStart, out var dStart) && dStart.Year is >= 1990 and <= 2060)
                            {
                                started = dStart;
                                if (dStart.Year is >= 2025 and <= 2100)
                                    contractStartCounts[dStart] = contractStartCounts.GetValueOrDefault(dStart) + 1;
                            }
                        }
                        if (expOff + 8 <= (uint)contractBuf.Length)
                        {
                            uint rawJoined = BinaryPrimitives.ReadUInt32LittleEndian(contractBuf.AsSpan((int)expOff + 4, 4));
                            if (SiBinaryCodec.TryDecodePackedDate(rawJoined, out var dJoined) && dJoined.Year is >= 1990 and <= 2060)
                                joined = dJoined;
                        }
                        if (expOff + 0x0E <= (uint)contractBuf.Length)
                        {
                            ushort rawPt = BinaryPrimitives.ReadUInt16LittleEndian(contractBuf.AsSpan((int)expOff + 0x0C, 2));
                            if (rawPt is >= 1 and <= 0x20)
                                playingTime = rawPt;
                        }
                        if (expOff + 0x28 <= (uint)contractBuf.Length)
                        {
                            ulong vecBegin = NormalizePtr(BinaryPrimitives.ReadUInt64LittleEndian(contractBuf.AsSpan((int)expOff + 0x20, 8)));
                            ulong vecEnd = NormalizePtr(BinaryPrimitives.ReadUInt64LittleEndian(contractBuf.AsSpan((int)expOff + 0x28, 8)));
                            if (IsValidPtr(vecBegin)
                                && vecEnd > vecBegin && (vecEnd - vecBegin) % 8 == 0 && (vecEnd - vecBegin) <= 8 * 24)
                            {
                                byte[] rawClauses = new byte[vecEnd - vecBegin];
                                if (Memory.TryReadBytes(vecBegin, rawClauses))
                                {
                                    int count = rawClauses.Length / 8;
                                    for (int ci = 0; ci < count; ci++)
                                    {
                                        int amt = BinaryPrimitives.ReadInt32LittleEndian(rawClauses.AsSpan(ci * 8, 4));
                                        short param = BinaryPrimitives.ReadInt16LittleEndian(rawClauses.AsSpan(ci * 8 + 4, 2));
                                        byte typeCode = rawClauses[ci * 8 + 6];
                                        byte flags = rawClauses[ci * 8 + 7];
                                        if (typeCode == 0 && amt == 0 && param == 0) continue;
                                        clauses.Add(new ContractClause
                                        {
                                            Address = vecBegin + (ulong)(ci * 8),
                                            TypeCode = typeCode,
                                            AmountEur = Math.Max(0, amt),
                                            Param = param,
                                            Flags = flags,
                                        });
                                    }
                                }
                            }
                        }
                    }

                    if (squadOff > 0 && squadOff < (uint)contractBuf.Length)
                    {
                        byte rawNum = contractBuf[squadOff];
                        squadNum = rawNum is >= 1 and <= 99 ? rawNum : (byte)0;
                    }

                    if (Abi.ContractTeam > 0 && Abi.ContractTeam + 8 <= (uint)contractBuf.Length)
                    {
                        ulong teamAddr = NormalizePtr(BinaryPrimitives.ReadUInt64LittleEndian(contractBuf.AsSpan((int)Abi.ContractTeam, 8)));
                        if (teamMap.TryGetValue(teamAddr, out var tInfo))
                        {
                            club = tInfo.Club;
                            compName = tInfo.CompName;
                        }
                    }
                }

                if (club is null && relClub > 0 && subStart + (int)relClub + 8 <= buf.Length)
                {
                    ulong directClubAddr = NormalizePtr(BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(subStart + (int)relClub, 8)));
                    if (clubMap.TryGetValue(directClubAddr, out var dc))
                    {
                        club = dc;
                        compName = dc.CompetitionName;
                    }
                }

                short ca = Abi.PlayerCa > 0 && Abi.PlayerCa + 2 <= (uint)subStart
                    ? Math.Clamp(BinaryPrimitives.ReadInt16LittleEndian(buf.AsSpan((int)Abi.PlayerCa, 2)), (short)1, (short)200)
                    : (short)100;
                short pa = Abi.PlayerPa > 0 && Abi.PlayerPa + 2 <= (uint)subStart
                    ? Math.Clamp(BinaryPrimitives.ReadInt16LittleEndian(buf.AsSpan((int)Abi.PlayerPa, 2)), (short)1, (short)200)
                    : ca;

                uint rawDob = subStart + (int)relDob + 4 <= buf.Length
                    ? BinaryPrimitives.ReadUInt32LittleEndian(buf.AsSpan(subStart + (int)relDob, 4))
                    : 0u;

                var player = new PlayerEntity
                {
                    Address = playerBase,
                    PersonSubobjectAddress = personSubAddr,
                    ContractAddress = IsValidPtr(contractAddr) ? contractAddr : 0,
                    Id = id,
                    FirstName = fn,
                    LastName = ln,
                    CommonName = string.IsNullOrWhiteSpace(cn) ? null : cn,
                    DateOfBirth = SiBinaryCodec.DecodePackedDate(rawDob),
                    HeightCm = Abi.PlayerHeight > 0 && Abi.PlayerHeight + 2 <= (uint)subStart
                        ? Math.Clamp((int)BinaryPrimitives.ReadUInt16LittleEndian(buf.AsSpan((int)Abi.PlayerHeight, 2)), 140, 225)
                        : 180,
                    NationalityId = nation?.Id ?? 0,
                    NationalityName = nation?.Name ?? "",
                    ClubId = club?.Id ?? 0,
                    ClubName = club?.Name ?? "Free Agent",
                    CompetitionName = string.IsNullOrWhiteSpace(compName) ? club?.CompetitionName ?? "" : compName,
                    Ca = ca,
                    Pa = pa,
                    HomeRep = Abi.PlayerHomeRep > 0 && Abi.PlayerHomeRep + 2 <= (uint)subStart
                        ? BinaryPrimitives.ReadInt16LittleEndian(buf.AsSpan((int)Abi.PlayerHomeRep, 2))
                        : (short)0,
                    CurrentRep = Abi.PlayerCurRep > 0 && Abi.PlayerCurRep + 2 <= (uint)subStart
                        ? BinaryPrimitives.ReadInt16LittleEndian(buf.AsSpan((int)Abi.PlayerCurRep, 2))
                        : (short)0,
                    WorldRep = Abi.PlayerWorldRep > 0 && Abi.PlayerWorldRep + 2 <= (uint)subStart
                        ? BinaryPrimitives.ReadInt16LittleEndian(buf.AsSpan((int)Abi.PlayerWorldRep, 2))
                        : (short)0,
                    Condition = Abi.PlayerCondition > 0 && Abi.PlayerCondition + 2 <= (uint)subStart
                        ? Math.Clamp(BinaryPrimitives.ReadInt16LittleEndian(buf.AsSpan((int)Abi.PlayerCondition, 2)), (short)0, (short)10000)
                        : (short)9500,
                    MatchSharpness = Abi.PlayerSharpness > 0 && Abi.PlayerSharpness + 2 <= (uint)subStart
                        ? Math.Clamp(BinaryPrimitives.ReadInt16LittleEndian(buf.AsSpan((int)Abi.PlayerSharpness, 2)), (short)0, (short)10000)
                        : (short)9000,
                    Jadedness = Abi.PlayerJadedness > 0 && Abi.PlayerJadedness + 2 <= (uint)subStart
                        ? Math.Clamp(BinaryPrimitives.ReadInt16LittleEndian(buf.AsSpan((int)Abi.PlayerJadedness, 2)), (short)0, (short)10000)
                        : (short)0,
                    Morale = Abi.PlayerMorale > 0 && Abi.PlayerMorale < (uint)subStart
                        ? Math.Clamp(buf[Abi.PlayerMorale], (byte)1, (byte)20)
                        : (byte)15,
                    AskingPriceEur = Abi.PlayerAskingPrice > 0 && Abi.PlayerAskingPrice + 4 <= (uint)subStart
                        ? Math.Max(0, BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan((int)Abi.PlayerAskingPrice, 4)))
                        : 0,
                    Traits = ReadTraitsFromBuffer(buf, subStart, basePlayerSubOff, Abi.PlayerPreferredMoves),
                    WageWeeklyEur = wage,
                    ContractStarted = started,
                    ContractExpiry = expiry,
                    DateJoinedClub = joined,
                    ContractTypeCode = contractType,
                    PlayingTimeCode = playingTime,
                    SquadNumber = squadNum,
                    ContractClauses = clauses,
                };

                foreach (var (attr, off) in Abi.PlayerAttributeOffsets)
                {
                    if (off == 0 || off >= (uint)subStart) continue;
                    byte raw = buf[off];
                    player.Attributes[(int)attr] = (byte)Math.Clamp((raw + scale / 2) / scale, 1, 20);
                }

                foreach (var (pos, off) in Abi.PlayerPositionOffsets)
                {
                    if (off == 0 || off >= (uint)subStart) continue;
                    player.Positions[(int)pos] = Math.Clamp(buf[off], (byte)1, (byte)20);
                }

                foreach (var (pt, off) in Abi.PlayerPersonalityOffsets)
                {
                    if (off == 0) continue;
                    uint pRel = off >= basePlayerSubOff ? off - basePlayerSubOff : off;
                    int idx = subStart + (int)pRel;
                    if (idx >= subStart && idx < buf.Length)
                        player.Personality[(int)pt] = Math.Clamp(buf[idx], (byte)1, (byte)20);
                }

                snapshot.Players.Add(player);

                if (club is not null)
                {
                    clubPlayerCounts[club.Id] = clubPlayerCounts.GetValueOrDefault(club.Id) + 1;
                    clubWageTotals[club.Id] = clubWageTotals.GetValueOrDefault(club.Id) + wage;
                }
                if (itemSubOff != basePlayerSubOff && itemSubOff >= 0x280u)
                {
                    nonPlayerEntries.Add((personSubAddr, itemSubOff));
                }
            }
            else if (Build.NonPlayerVtableRva != 0 && vtRva == Build.NonPlayerVtableRva)
            {
                nonPlayerEntries.Add((personSubAddr, Build.NonPlayerSubobjectOffset));
            }
        }

        // Now that all HumanVtableRva objects have flagged user clubs, read non-player staff cleanly
        foreach (var (npAddr, npSubOff) in nonPlayerEntries)
        {
            ReadStaffEntry(npAddr, npSubOff, relId, relFn, relLn, relCn, relNat, relDob, relContract, relClub, nationMap, clubMap, teamMap, ReadNameAt, snapshot.Staff);
        }
        if (snapshot.Staff.Count > 4000)
        {
            var userClubNames = clubMap.Values.Where(c => c.IsUserControlled).Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var trimmed = snapshot.Staff
                .OrderByDescending(s => userClubNames.Contains(s.ClubName))
                .ThenByDescending(s => s.Ca)
                .Take(4000)
                .ToList();
            snapshot.Staff.Clear();
            snapshot.Staff.AddRange(trimmed);
        }

        // Compute empirical league reputation separately for Men's & Women's clubs when CompReputation offset isn't mapped
        var compRepSums = new Dictionary<int, (long Sum, int Count)>();
        foreach (var club in clubMap.Values)
        {
            if (club.HasFullFinances && club.WageUsedWeeklyEur == 0 && clubWageTotals.TryGetValue(club.Id, out long used))
                club.WageUsedWeeklyEur = used;
            if (club.CompetitionId > 0 && club.Reputation > 0)
            {
                compRepSums.TryGetValue(club.CompetitionId, out var acc);
                compRepSums[club.CompetitionId] = (acc.Sum + club.Reputation, acc.Count + 1);
            }
        }
        foreach (var comp in snapshot.Competitions)
        {
            if (comp.Reputation <= 0)
            {
                if (compRepSums.TryGetValue(comp.Id, out var acc) && acc.Count > 0)
                    comp.Reputation = (short)Math.Clamp(acc.Sum / acc.Count, 500L, 10000L);
                else
                    comp.Reputation = 5000;
            }
        }

        snapshot.Clubs.AddRange(clubMap.Values
            .Where(c => c.IsUserControlled || clubPlayerCounts.ContainsKey(c.Id) || !string.IsNullOrWhiteSpace(c.CompetitionName))
            .OrderByDescending(c => c.IsUserControlled)
            .ThenByDescending(c => c.Reputation));

        var usedStadiumNames = new HashSet<string>(snapshot.Clubs.Where(c => !string.IsNullOrWhiteSpace(c.StadiumName)).Select(c => c.StadiumName), StringComparer.OrdinalIgnoreCase);
        snapshot.Stadiums.AddRange(stadiumMap.Values
            .Where(s => !string.IsNullOrWhiteSpace(s.Name) && (usedStadiumNames.Contains(s.Name) || s.Capacity >= 5000))
            .OrderByDescending(s => s.Capacity)
            .Take(2500));

        if (userFirstTeamAddr == 0)
        {
            userFirstTeamAddr = teamMap
                .Where(kv => kv.Value.Club.IsUserControlled)
                .Select(kv => kv.Key)
                .FirstOrDefault();
        }
        if (IsValidPtr(userFirstTeamAddr))
        {
            ReadUserActiveTactic(userFirstTeamAddr, snapshot);
            ReadNextUserFixture(userFirstTeamAddr, teamMap, snapshot);
        }

        // Cross-validate & self-heal live GameDate against active contract start timeline
        DateOnly? latestActiveDate = ComputeClusteredLatestDate(contractStartCounts);
        DateOnly? liveDate = TryReadLiveGameDate();
        if (latestActiveDate is { } anchor && (liveDate is null || liveDate < anchor.AddDays(-7) || liveDate.Value.Year > 2100))
        {
            var sections = Fm27RuntimeScanner.ReadPeSections(Memory);
            var (healedRva, healedDate) = Fm27AutoCalibrator.FindBestDirectGameDateRva(Memory, sections, Build.PersonTableRva, anchor);
            if (healedRva != 0 && healedDate >= anchor.AddDays(-7))
            {
                _resolvedDirectGameDateRva = healedRva;
                snapshot.GameDate = healedDate;
                TryPersistHealedDirectGameDateRva(healedRva);
            }
            else if (liveDate is { } validLiveFallback && validLiveFallback.Year is >= 2020 and <= 2100)
            {
                snapshot.GameDate = validLiveFallback;
            }
            else
            {
                snapshot.GameDate = anchor;
            }
        }
        else if (liveDate is { } validLive)
        {
            snapshot.GameDate = validLive;
        }

        return snapshot;
    }

    static TraitFlag ReadTraitsFromBuffer(byte[] buf, int subStart, uint basePlayerSubOff, uint ppmOff)
    {
        if (ppmOff == 0) return TraitFlag.None;
        int idx = basePlayerSubOff > 0 && ppmOff >= basePlayerSubOff
            ? subStart + (int)(ppmOff - basePlayerSubOff)
            : (int)ppmOff;
        if (idx < 0 || idx + 8 > buf.Length) return TraitFlag.None;
        return (TraitFlag)BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(idx, 8));
    }

    static uint SafeRel(uint fullOff, uint baseSubOff, uint fallback) =>
        fullOff > baseSubOff ? fullOff - baseSubOff : fallback;

    static bool IsWomensCompetitionName(string name) =>
        name.Contains("Women", StringComparison.OrdinalIgnoreCase)
        || name.Contains("WSL", StringComparison.OrdinalIgnoreCase)
        || name.Contains("NWSL", StringComparison.OrdinalIgnoreCase)
        || name.Contains("Liga F", StringComparison.OrdinalIgnoreCase)
        || name.Contains("Arkema Première", StringComparison.OrdinalIgnoreCase)
        || name.Contains("Frauen", StringComparison.OrdinalIgnoreCase)
        || name.Contains("Femminile", StringComparison.OrdinalIgnoreCase)
        || name.Contains("Femenina", StringComparison.OrdinalIgnoreCase)
        || name.Contains("Damallsvenskan", StringComparison.OrdinalIgnoreCase)
        || name.Contains("Vrouwen", StringComparison.OrdinalIgnoreCase)
        || name.Contains("WE League", StringComparison.OrdinalIgnoreCase);

    static int ReadSafeInt32(byte[] buf, uint off, int fallback = 0) =>
        off + 4 <= (uint)buf.Length ? BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan((int)off, 4)) : fallback;

    static short ReadSafeInt16(byte[] buf, uint off, short fallback = 0) =>
        off + 2 <= (uint)buf.Length ? BinaryPrimitives.ReadInt16LittleEndian(buf.AsSpan((int)off, 2)) : fallback;

    static ulong ReadSafeUInt64(byte[] buf, uint off, ulong fallback = 0UL) =>
        off + 8 <= (uint)buf.Length ? BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan((int)off, 8)) : fallback;

    Dictionary<ulong, NationEntity> ReadNationsTable(uint vecOff, Func<ulong, string> readStrAt, List<NationEntity> dest)
    {
        var map = new Dictionary<ulong, NationEntity>();
        if (Build.NationTableRva == 0) return map;
        var ptrs = ReadDatabaseTablePointers(Build.NationTableRva, vecOff, 1000);
        uint idOff = Abi.NationId > 0 ? Abi.NationId : 0x0Cu;
        uint nameOff = Abi.NationName > 0 ? Abi.NationName : 0x18u;
        uint shortOff = Abi.NationShortName > 0 ? Abi.NationShortName : 0x20u;
        uint yrOff = Abi.NationYouthRating;
        int bufLen = Math.Max(0x80, (int)Math.Max(yrOff + 4, Math.Max(nameOff, shortOff) + 8));
        var buf = new byte[bufLen];

        foreach (ulong addr in ptrs)
        {
            if (!IsValidPtr(addr) || !Memory.TryReadBytes(addr, buf)) continue;
            int id = ReadSafeInt32(buf, idOff);
            if (id <= 0) continue;
            string name = readStrAt(ReadSafePtr(buf, nameOff));
            string shortName = readStrAt(ReadSafePtr(buf, shortOff));
            if (string.IsNullOrWhiteSpace(name)) name = shortName;
            if (string.IsNullOrWhiteSpace(name)) continue;

            short youthRating = yrOff > 0 ? Math.Clamp(ReadSafeInt16(buf, yrOff), (short)0, (short)200) : (short)0;

            var entity = new NationEntity
            {
                Address = addr,
                Id = id,
                Name = name,
                ShortName = shortName,
                YouthRating = youthRating,
            };
            map[addr] = entity;
            dest.Add(entity);
        }
        dest.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        return map;
    }

    Dictionary<ulong, CompetitionEntity> ReadCompetitionsTable(uint vecOff, Dictionary<ulong, NationEntity> nations, Func<ulong, string> readStrAt, List<CompetitionEntity> dest)
    {
        var map = new Dictionary<ulong, CompetitionEntity>();
        if (Build.CompTableRva == 0) return map;
        var ptrs = ReadDatabaseTablePointers(Build.CompTableRva, vecOff, 25000);
        uint idOff = Abi.CompetitionId > 0 ? Abi.CompetitionId : 0x0Cu;
        uint nameOff = Abi.CompetitionName > 0 ? Abi.CompetitionName : 0x40u;
        uint shortOff = Abi.CompetitionShortName > 0 ? Abi.CompetitionShortName : 0x50u;
        uint natOff = Abi.CompNationPtr > 0 ? Abi.CompNationPtr : 0x60u;
        uint repOff = Abi.CompetitionReputation;
        int bufLen = Math.Max(0x90, (int)Math.Max(repOff + 4, Math.Max(natOff, Math.Max(nameOff, shortOff)) + 8));
        var buf = new byte[bufLen];

        foreach (ulong addr in ptrs)
        {
            if (!IsValidPtr(addr) || !Memory.TryReadBytes(addr, buf)) continue;
            int id = ReadSafeInt32(buf, idOff);
            if (id <= 0) continue;
            string name = readStrAt(ReadSafePtr(buf, nameOff));
            string shortName = readStrAt(ReadSafePtr(buf, shortOff));
            if (string.IsNullOrWhiteSpace(name)) name = shortName;
            if (string.IsNullOrWhiteSpace(name)) continue;

            ulong natPtr = ReadSafePtr(buf, natOff);
            nations.TryGetValue(natPtr, out var nat);

            short rep = repOff > 0 ? Math.Clamp(ReadSafeInt16(buf, repOff), (short)0, (short)10000) : (short)0;

            var comp = new CompetitionEntity
            {
                Address = addr,
                Id = id,
                Name = name,
                ShortName = shortName,
                NationName = nat?.Name ?? "",
                Reputation = rep,
                TierLevel = 1,
                IsWomensCompetition = IsWomensCompetitionName(name) || IsWomensCompetitionName(shortName),
            };
            map[addr] = comp;
            dest.Add(comp);
        }
        return map;
    }

    Dictionary<ulong, StadiumEntity> ReadStadiumsTable(uint vecOff, Func<ulong, string> readStrAt)
    {
        var map = new Dictionary<ulong, StadiumEntity>(16384);
        if (Build.StadiumTableRva == 0) return map;
        var ptrs = ReadDatabaseTablePointers(Build.StadiumTableRva, vecOff, 60000);
        uint idOff = Abi.StadiumId > 0 ? Abi.StadiumId : 0x0Cu;
        uint nameOff = Abi.StadiumName > 0 ? Abi.StadiumName : 0x40u;
        uint capOff = Abi.StadiumCapacity > 0 ? Abi.StadiumCapacity : 0x7Cu;
        uint seatOff = Abi.StadiumSeatingCapacity > 0 ? Abi.StadiumSeatingCapacity : 0x80u;
        uint expOff = Abi.StadiumExpansionCapacity > 0 ? Abi.StadiumExpansionCapacity : 0x8Cu;
        int bufLen = Math.Max(0xB0, (int)Math.Max(Math.Max(capOff, seatOff), Math.Max(expOff, nameOff)) + 8);
        var buf = new byte[bufLen];

        foreach (ulong addr in ptrs)
        {
            if (!IsValidPtr(addr) || !Memory.TryReadBytes(addr, buf)) continue;
            int id = ReadSafeInt32(buf, idOff);
            if (id <= 0) continue;
            string name = readStrAt(ReadSafePtr(buf, nameOff));
            if (string.IsNullOrWhiteSpace(name)) continue;

            int cap = ReadSafeInt32(buf, capOff);
            int seat = ReadSafeInt32(buf, seatOff);
            int exp = ReadSafeInt32(buf, expOff);

            map[addr] = new StadiumEntity
            {
                Address = addr,
                Id = id,
                Name = name,
                Capacity = Math.Clamp(cap, 0, 250000),
                SeatingCapacity = Math.Clamp(seat, 0, 250000),
                ExpansionCapacity = Math.Clamp(exp, 0, 250000),
            };
        }
        return map;
    }

    Dictionary<ulong, ClubEntity> ReadClubsTable(
        uint vecOff,
        Dictionary<ulong, NationEntity> nations,
        Dictionary<ulong, StadiumEntity> stadiums,
        Func<ulong, string> readStrAt)
    {
        var map = new Dictionary<ulong, ClubEntity>(32768);
        if (Build.ClubTableRva == 0) return map;
        var ptrs = ReadDatabaseTablePointers(Build.ClubTableRva, vecOff, 60000);
        uint idOff = Abi.ClubId > 0 ? Abi.ClubId : 0x0Cu;
        uint nameOff = Abi.ClubName > 0 ? Abi.ClubName : 0xC0u;
        uint shortOff = Abi.ClubShortName > 0 ? Abi.ClubShortName : 0xC8u;
        uint natOff = Abi.ClubNationPtr > 0 ? Abi.ClubNationPtr : 0xD8u;
        uint stadOff = Abi.ClubStadiumPtr > 0 ? Abi.ClubStadiumPtr : 0x140u;
        uint finOff = Abi.ClubFinancePtr > 0 ? Abi.ClubFinancePtr : 0x150u;
        uint repOff = Abi.ClubReputation > 0 ? Abi.ClubReputation : 0x168u;
        uint balOff = Abi.ClubBalance > 0 ? Abi.ClubBalance : 0x0Cu;
        uint tbOff = Abi.ClubTransferBudget > 0 ? Abi.ClubTransferBudget : 0x7C4u;
        uint wbOff = Abi.ClubWageBudget > 0 ? Abi.ClubWageBudget : 0x808u;
        uint wuOff = Abi.ClubWageUsed > 0 ? Abi.ClubWageUsed : 0x810u;
        uint moraleOff = Abi.ClubMorale > 0 ? Abi.ClubMorale : 0x163u;
        var buf = new byte[Math.Max(0x180, (int)Math.Max(repOff + 4, Math.Max(finOff, Math.Max(stadOff, Math.Max(natOff, shortOff))) + 8))];
        var finBuf = new byte[Math.Max(0x820, (int)Math.Max(balOff, Math.Max(tbOff, Math.Max(wbOff, wuOff))) + 8)];
        var detBuf = new byte[0x138];
        var attBuf = new byte[0x80];

        foreach (ulong addr in ptrs)
        {
            if (!IsValidPtr(addr) || !Memory.TryReadBytes(addr, buf)) continue;
            int id = ReadSafeInt32(buf, idOff);
            if (id <= 0) continue;

            string name = readStrAt(ReadSafePtr(buf, nameOff));
            string shortName = readStrAt(ReadSafePtr(buf, shortOff));
            if (string.IsNullOrWhiteSpace(name)) name = shortName;
            if (string.IsNullOrWhiteSpace(name)) continue;

            ulong natAddr = ReadSafePtr(buf, natOff);
            nations.TryGetValue(natAddr, out var nat);

            ulong stadAddr = ReadSafePtr(buf, stadOff);
            stadiums.TryGetValue(stadAddr, out var stadium);
            if (stadium is not null && string.IsNullOrWhiteSpace(stadium.ClubName))
                stadium.ClubName = string.IsNullOrWhiteSpace(shortName) ? name : shortName;

            long balance = 0, transferBudget = 0, seasonTb = 0, nextSeasonTb = 0;
            long wageBudget = 0, wageUsed = 0, committedWage = 0;
            byte revPct = 100;
            float matchdayTicket = 0, seasonTicket = 0;
            ulong finAddr = ReadSafePtr(buf, finOff);
            bool hasFin = IsValidPtr(finAddr) && Memory.TryReadBytes(finAddr, finBuf);
            // Critical safety check: CLUB_FINANCE_BASE (~0x1C bytes) only holds balance/ticket prices; reading/writing budgets at +0x7C4+ overflows heap!
            ulong finVt = hasFin ? ReadSafePtr(finBuf, 0) : 0UL;
            bool hasFullFinances = hasFin && (Build.ClubFinanceVtableRva == 0 || finVt == Memory.ModuleBase + Build.ClubFinanceVtableRva);
            if (hasFin)
            {
                balance = ReadSafeInt32(finBuf, balOff);
                float rawMt = BitConverter.ToSingle(finBuf, 0x10);
                if (!float.IsNaN(rawMt) && rawMt is >= 0 and <= 500) matchdayTicket = rawMt;
                float rawSt = BitConverter.ToSingle(finBuf, 0x14);
                if (!float.IsNaN(rawSt) && rawSt is >= 0 and <= 5000) seasonTicket = rawSt;

                if (hasFullFinances)
                {
                    int tb = ReadSafeInt32(finBuf, tbOff, -1);
                    if (tb is >= 0 and <= 2_000_000_000) transferBudget = tb;
                    int stb = ReadSafeInt32(finBuf, 0x7C8u, -1);
                    if (stb is >= 0 and <= 2_000_000_000) seasonTb = stb;
                    int ntb = ReadSafeInt32(finBuf, 0x7CCu, -1);
                    if (ntb is >= 0 and <= 2_000_000_000) nextSeasonTb = ntb;
                    int rawPct = ReadSafeInt32(finBuf, 0x7D0u, 100);
                    revPct = (byte)(rawPct is >= 0 and <= 100 ? rawPct : 100);

                    wageBudget = Math.Max(0, ReadSafeInt32(finBuf, wbOff));
                    wageUsed = Math.Max(0, ReadSafeInt32(finBuf, wuOff));
                    committedWage = Math.Max(0, ReadSafeInt32(finBuf, 0x814u));
                }
            }

            short yearFounded = 1900;
            byte trnFac = 10, youthFac = 10, junCoach = 10, youthRec = 10, corpFac = 10, youthImp = 10, clubStatus = 1;
            ulong detAddr = ReadSafePtr(buf, 0x100u);
            bool hasDet = IsValidPtr(detAddr) && Memory.TryReadBytes(detAddr, detBuf);
            if (hasDet)
            {
                short rawYr = BinaryPrimitives.ReadInt16LittleEndian(detBuf.AsSpan(0xD8, 2));
                if (rawYr is >= 1840 and <= 2035) yearFounded = rawYr;
                trnFac = detBuf[0x120] is >= 1 and <= 20 ? detBuf[0x120] : (byte)10;
                youthImp = detBuf[0x121] is >= 1 and <= 20 ? detBuf[0x121] : (byte)10;
                corpFac = detBuf[0x126] is >= 1 and <= 20 ? detBuf[0x126] : (byte)10;
                clubStatus = detBuf[0x128] is >= 1 and <= 4 ? detBuf[0x128] : (byte)1;
                youthFac = detBuf[0x12B] is >= 1 and <= 20 ? detBuf[0x12B] : (byte)10;
                junCoach = detBuf[0x12C] is >= 1 and <= 20 ? detBuf[0x12C] : (byte)10;
                youthRec = detBuf[0x12D] is >= 1 and <= 20 ? detBuf[0x12D] : (byte)10;
            }

            int avgAtt = 0, stHolders = 0;
            ulong attAddr = ReadSafePtr(buf, 0xB0u);
            bool hasAtt = IsValidPtr(attAddr) && Memory.TryReadBytes(attAddr, attBuf);
            if (hasAtt)
            {
                int rawAtt = BinaryPrimitives.ReadInt32LittleEndian(attBuf.AsSpan(0x68, 4));
                if (rawAtt is >= 0 and <= 250000) avgAtt = rawAtt;
                int rawHolders = BinaryPrimitives.ReadInt32LittleEndian(attBuf.AsSpan(0x6C, 4));
                if (rawHolders is >= 0 and <= 200000) stHolders = rawHolders;
            }

            byte morale = moraleOff < (uint)buf.Length && buf[moraleOff] is >= 1 and <= 20 ? buf[moraleOff] : (byte)15;
            short rep = Math.Clamp(ReadSafeInt16(buf, repOff, 5000), (short)1, (short)10000);
            map[addr] = new ClubEntity
            {
                Address = addr,
                FinanceAddress = hasFin ? finAddr : 0,
                DetailsAddress = hasDet ? detAddr : 0,
                AttendanceAddress = hasAtt ? attAddr : 0,
                StadiumAddress = stadium?.Address ?? 0,
                Id = id,
                Name = string.IsNullOrWhiteSpace(shortName) ? name : shortName,
                ShortName = string.IsNullOrWhiteSpace(shortName) ? name : shortName,
                NationId = nat?.Id ?? 0,
                NationName = nat?.Name ?? "",
                Reputation = rep,
                BalanceEur = balance,
                TransferBudgetEur = transferBudget,
                SeasonTransferBudgetEur = seasonTb,
                NextSeasonTransferBudgetEur = nextSeasonTb,
                TransferRevenueRetainedPct = revPct,
                WageBudgetWeeklyEur = wageBudget,
                WageUsedWeeklyEur = wageUsed,
                CommittedWageWeeklyEur = committedWage,
                MatchdayTicketPriceEur = matchdayTicket,
                SeasonTicketPriceEur = seasonTicket,
                AverageAttendance = avgAtt,
                SeasonTicketHolders = stHolders,
                TrainingFacilities = trnFac,
                YouthFacilities = youthFac,
                JuniorCoaching = junCoach,
                YouthRecruitment = youthRec,
                CorporateFacilities = corpFac,
                YouthImportance = youthImp,
                ClubStatusCode = clubStatus,
                YearFounded = yearFounded,
                Morale = morale,
                StadiumId = stadium?.Id ?? 0,
                StadiumName = stadium?.Name ?? "",
                StadiumCapacity = stadium?.Capacity ?? 0,
                StadiumSeating = stadium?.SeatingCapacity ?? 0,
                HasFullFinances = hasFullFinances,
            };
        }
        return map;
    }

    Dictionary<ulong, (ClubEntity Club, string CompName)> ReadTeamsTable(
        uint vecOff,
        Dictionary<ulong, ClubEntity> clubs,
        Dictionary<ulong, CompetitionEntity> comps,
        Dictionary<ulong, StadiumEntity> stadiums)
    {
        var map = new Dictionary<ulong, (ClubEntity Club, string CompName)>(65536);
        if (Build.TeamTableRva == 0) return map;
        var ptrs = ReadDatabaseTablePointers(Build.TeamTableRva, vecOff, 120000);
        uint tClubOff = Abi.TeamClubOffset > 0 ? Abi.TeamClubOffset : 0x30u;
        uint tCompOff = Abi.TeamCompOffset > 0 ? Abi.TeamCompOffset : 0x50u;
        var buf = new byte[Math.Max(0x80, (int)Math.Max(0x78u, Math.Max(tClubOff, tCompOff)) + 8)];
        var stadiumById = new Dictionary<int, int>(stadiums.Count);
        foreach (var s in stadiums.Values) stadiumById[s.Id] = s.Capacity;

        foreach (ulong teamAddr in ptrs)
        {
            if (!IsValidPtr(teamAddr) || !Memory.TryReadBytes(teamAddr, buf)) continue;
            ulong clubAddr = ReadSafePtr(buf, tClubOff);
            if (!clubs.TryGetValue(clubAddr, out var club)) continue;

            ulong compAddr = ReadSafePtr(buf, tCompOff);
            string compName = "";
            if (comps.TryGetValue(compAddr, out var comp))
            {
                compName = comp.Name;
                if (string.IsNullOrWhiteSpace(club.CompetitionName) || (club.IsWomensClub && !comp.IsWomensCompetition))
                {
                    club.CompetitionId = comp.Id;
                    club.CompetitionName = comp.Name;
                    club.IsWomensClub = comp.IsWomensCompetition;
                }
            }

            ulong stadAddr = ReadSafePtr(buf, 0x78u);
            if (stadiums.TryGetValue(stadAddr, out var matchStadium))
            {
                int currentCap = club.StadiumId > 0 && stadiumById.TryGetValue(club.StadiumId, out int cc) ? cc : -1;
                if (matchStadium.Capacity > currentCap)
                {
                    club.StadiumAddress = matchStadium.Address;
                    club.StadiumId = matchStadium.Id;
                    club.StadiumName = matchStadium.Name;
                    club.StadiumCapacity = matchStadium.Capacity;
                    club.StadiumSeating = matchStadium.SeatingCapacity;
                    if (string.IsNullOrWhiteSpace(matchStadium.ClubName))
                        matchStadium.ClubName = club.Name;
                }
            }
            map[teamAddr] = (club, compName);
        }
        return map;
    }

    ulong MarkUserControlledClub(
        ulong humanSubAddr,
        uint relContract,
        uint relClub,
        Dictionary<ulong, ClubEntity> clubMap,
        Dictionary<ulong, (ClubEntity Club, string CompName)> teamMap)
    {
        ulong contractAddr = ReadMemPtr(humanSubAddr + relContract);
        if (IsValidPtr(contractAddr) && Abi.ContractTeam > 0)
        {
            ulong teamAddr = ReadMemPtr(contractAddr + Abi.ContractTeam);
            if (teamMap.TryGetValue(teamAddr, out var tInfo))
            {
                tInfo.Club.IsUserControlled = true;
                return teamAddr;
            }
        }
        ulong directClub = relClub > 0 ? ReadMemPtr(humanSubAddr + relClub) : 0;
        if (IsValidPtr(directClub) && clubMap.TryGetValue(directClub, out var club))
            club.IsUserControlled = true;
        return 0;
    }

    void ReadUserActiveTactic(ulong userFirstTeamAddr, WorldSnapshot snapshot)
    {
        if (Build.TacticsManagerRva == 0) return;
        ulong tmAddr = ReadMemPtr(Memory.ModuleBase + Build.TacticsManagerRva);
        if (!IsValidPtr(tmAddr)) return;

        uint teamRowKey = Memory.ReadUInt32(userFirstTeamAddr + 8);
        ulong vecBegin = ReadMemPtr(tmAddr + 0x20);
        ulong vecEnd = ReadMemPtr(tmAddr + 0x28);
        if (!IsValidPtr(vecBegin) || vecEnd <= vecBegin || (vecEnd - vecBegin) % 8 != 0) return;

        int itemCount = (int)Math.Min(16UL, (vecEnd - vecBegin) / 8UL);
        byte[] nodeBuf = new byte[0x1200];
        byte[] tacBuf = new byte[0x7D0];
        ulong expectedPtcaVt = Build.PreparedTacticsVtableRva != 0
            ? Memory.ModuleBase + Build.PreparedTacticsVtableRva
            : 0UL;

        for (int i = 0; i < itemCount; i++)
        {
            ulong item20 = ReadMemPtr(vecBegin + (ulong)i * 8UL);
            if (!IsValidPtr(item20)) continue;

            ulong teamNode = NormalizePtr(FindRbTreeNodeByKey(item20, teamRowKey));
            if (!IsValidPtr(teamNode) || !Memory.TryReadBytes(teamNode, nodeBuf)) continue;

            int ptcaOff = -1;
            if (expectedPtcaVt != 0)
            {
                for (int o = 0x400; o <= nodeBuf.Length - 0x40; o += 8)
                {
                    if (ReadSafePtr(nodeBuf, (uint)o) == expectedPtcaVt)
                    {
                        ptcaOff = o;
                        break;
                    }
                }
            }
            if (ptcaOff < 0) ptcaOff = 0x1038;
            if (ptcaOff + 0x28 > nodeBuf.Length) continue;

            ulong tVecBegin = ReadSafePtr(nodeBuf, (uint)(ptcaOff + 0x08));
            ulong tVecEnd = ReadSafePtr(nodeBuf, (uint)(ptcaOff + 0x10));
            if (!IsValidPtr(tVecBegin) || tVecEnd <= tVecBegin || (tVecEnd - tVecBegin) % 8 != 0 || tVecEnd - tVecBegin > 8UL * 8UL)
                continue;

            int tacCount = (int)((tVecEnd - tVecBegin) / 8UL);
            byte activeIdx = nodeBuf[ptcaOff + 0x20];
            int slot = activeIdx < tacCount ? activeIdx : 0;
            ulong tacticAddr = ReadMemPtr(tVecBegin + (ulong)slot * 8UL);
            if (!IsValidPtr(tacticAddr) || !Memory.TryReadBytes(tacticAddr, tacBuf))
                continue;

            ulong namePtr = ReadSafePtr(tacBuf, 0x778u);
            string rawName = IsValidPtr(namePtr)
                ? SiBinaryCodec.ReadSiString(Memory, namePtr).Trim()
                : "";
            if (!string.IsNullOrWhiteSpace(rawName))
                snapshot.UserActiveTacticName = rawName;

            if (tacBuf[0x100] is >= (byte)'A' and <= (byte)'Z'
                && tacBuf[0x101] is >= (byte)'A' and <= (byte)'Z'
                && tacBuf[0x102] is >= (byte)'A' and <= (byte)'Z'
                && tacBuf[0x103] is >= (byte)'A' and <= (byte)'Z')
            {
                snapshot.UserActivePresetFourCc = Encoding.ASCII.GetString(tacBuf, 0x100, 4);
            }

            byte mentalityRaw = tacBuf[0x105];
            if (mentalityRaw is >= 1 and <= 7)
                snapshot.UserActiveMentalityIndex = mentalityRaw - 1;

            Span<ushort> masks = stackalloc ushort[11];
            Span<ushort> sides = stackalloc ushort[11];
            for (int s = 0; s < 11; s++)
            {
                masks[s] = BinaryPrimitives.ReadUInt16LittleEndian(tacBuf.AsSpan(0x110 + s * 0x48 + 8, 2));
                sides[s] = BinaryPrimitives.ReadUInt16LittleEndian(tacBuf.AsSpan(0x110 + s * 0x48 + 10, 2));
            }

            snapshot.UserActiveFormation = ClassifyFormationFromMasks(masks, rawName) ?? snapshot.UserActiveFormation;
            ReadUserActiveStartingXi(userFirstTeamAddr, masks, sides, snapshot);
            return;
        }
    }

    void ReadUserActiveStartingXi(ulong userFirstTeamAddr, ReadOnlySpan<ushort> masks, ReadOnlySpan<ushort> sides, WorldSnapshot snapshot)
    {
        try
        {
            userFirstTeamAddr = NormalizePtr(userFirstTeamAddr);
            if (userFirstTeamAddr < 0x10000UL || userFirstTeamAddr > 0x7FFF_FFFF_FFFFUL) return;
            ulong pA0 = ReadMemPtr(userFirstTeamAddr + 0xA0);
            if (pA0 < 0x10000UL || pA0 > 0x7FFF_FFFF_FFFFUL) return;
            ulong pD0 = ReadMemPtr(pA0 + 0xD0);
            if (pD0 < 0x10000UL || pD0 > 0x7FFF_FFFF_FFFFUL) return;
            if (ReadMemPtr(pD0 + 0xA0) != userFirstTeamAddr) return;

            byte[] selBuf = new byte[0x60];
            if (!Memory.TryReadBytes(pD0, selBuf)) return;

            Span<uint> rks = stackalloc uint[11];
            var needed = new HashSet<uint>(11);
            for (int s = 0; s < 11; s++)
            {
                uint rk = BinaryPrimitives.ReadUInt32LittleEndian(selBuf.AsSpan(0x30 + s * 4, 4));
                rks[s] = rk;
                if (rk > 0 && rk != uint.MaxValue)
                    needed.Add(rk);
            }
            if (needed.Count == 0) return;

            var rkToPlayerId = new Dictionary<uint, int>(needed.Count);
            int userClubId = snapshot.Clubs.FirstOrDefault(c => c.IsUserControlled)?.Id ?? 0;

            void IndexFromPool(IEnumerable<PlayerEntity> pool)
            {
                foreach (var p in pool)
                {
                    if (rkToPlayerId.Count >= needed.Count) break;
                    if (!IsValidPtr(p.PersonSubobjectAddress)) continue;
                    uint rk = Memory.ReadUInt32(p.PersonSubobjectAddress + 8);
                    if (rk > 0 && needed.Contains(rk))
                        rkToPlayerId[rk] = p.Id;
                }
            }

            if (userClubId > 0)
                IndexFromPool(snapshot.Players.Where(p => p.ClubId == userClubId));
            if (rkToPlayerId.Count < needed.Count)
                IndexFromPool(snapshot.Players.Where(p => p.ClubId != userClubId));

            snapshot.UserActiveLineup.Clear();
            for (int s = 0; s < 11; s++)
            {
                uint rk = rks[s];
                if (rk > 0 && rk != uint.MaxValue && rkToPlayerId.TryGetValue(rk, out int pid))
                    snapshot.UserActiveLineup.Add(new LiveTacticSlotPick(s, masks[s], sides[s], pid));
            }
        }
        catch
        {
            // Keep WorldSnapshot load resilient if team selection pointers differ on an unsupported build.
        }
    }

    internal ulong FindRbTreeNodeByKey(ulong mapAddr, uint targetKey)
    {
        bool isLibcpp = Fm27RuntimeScanner.IsItaniumAbiModule(Memory) || (Memory.ModuleBase == 0 && OperatingSystem.IsMacOS());
        if (isLibcpp)
            return FindLibcppTreeNodeByKey(mapAddr, targetKey);

        ulong head = Memory.ReadUInt64(mapAddr);
        if (head < 0x1_0000_0000UL || head > 0x7FFF_FFFF_FFFFUL) return 0;
        ulong root = Memory.ReadUInt64(head + 8);
        if (root < 0x1_0000_0000UL || root == head) return 0;

        // Fast O(log N) binary search across std::map<uint32_t, ...>
        ulong cur = root;
        int steps = 0;
        var bstVisited = new HashSet<ulong>();
        while (cur >= 0x1_0000_0000UL && cur <= 0x7FFF_FFFF_FFFFUL && cur != head && steps++ < 128 && bstVisited.Add(cur))
        {
            if (Memory.ReadByte(cur + 0x19) != 0)
                break;

            uint key = Memory.ReadUInt32(cur + 0x20);
            if (key == targetKey) return cur;
            cur = targetKey < key ? Memory.ReadUInt64(cur) : Memory.ReadUInt64(cur + 0x10);
        }

        // Bounded fallback DFS for non-standard comparators / small corrupted trees
        var visited = new HashSet<ulong>();
        var stack = new Stack<ulong>(32);
        stack.Push(root);
        while (stack.Count > 0 && visited.Count < 1024)
        {
            ulong node = stack.Pop();
            if (node < 0x1_0000_0000UL || node > 0x7FFF_FFFF_FFFFUL || node == head || !visited.Add(node))
                continue;
            if (Memory.ReadByte(node + 0x19) != 0)
                continue;

            uint key = Memory.ReadUInt32(node + 0x20);
            if (key == targetKey) return node;

            ulong left = Memory.ReadUInt64(node);
            ulong right = Memory.ReadUInt64(node + 0x10);
            if (right >= 0x1_0000_0000UL && right != head) stack.Push(right);
            if (left >= 0x1_0000_0000UL && left != head) stack.Push(left);
        }
        return 0;
    }

    ulong FindLibcppTreeNodeByKey(ulong mapAddr, uint targetKey)
    {
        // Clang libc++ std::__tree: +0x00 __begin_node_, +0x08 __end_node_ (__left_ holds root)
        ulong endNode = NormalizePtr(mapAddr) + 8;
        ulong root = ReadMemPtr(endNode);
        if (root < 0x10000 || root == endNode) return 0;

        // Fast O(log N) binary search across std::map<uint32_t, ...>
        ulong cur = root;
        int steps = 0;
        var bstVisited = new HashSet<ulong>();
        while (cur >= 0x10000 && cur <= 0x7FFF_FFFF_FFFFUL && cur != endNode && steps++ < 128 && bstVisited.Add(cur))
        {
            uint key = Memory.ReadUInt32(cur + 0x20);
            if (key == targetKey) return cur;
            cur = targetKey < key ? ReadMemPtr(cur) : ReadMemPtr(cur + 0x08);
        }

        // Bounded fallback DFS for non-standard comparators / small corrupted trees
        var visited = new HashSet<ulong>();
        var stack = new Stack<ulong>(32);
        stack.Push(root);
        while (stack.Count > 0 && visited.Count < 1024)
        {
            ulong node = stack.Pop();
            if (node < 0x10000 || node > 0x7FFF_FFFF_FFFFUL || node == endNode || !visited.Add(node))
                continue;

            uint key = Memory.ReadUInt32(node + 0x20);
            if (key == targetKey) return node;

            ulong left = ReadMemPtr(node);
            ulong right = ReadMemPtr(node + 0x08);
            if (right >= 0x10000 && right != endNode) stack.Push(right);
            if (left >= 0x10000 && left != endNode) stack.Push(left);
        }
        return 0;
    }

    /// <summary>Maps 11 FM27 tactical slot position bitmasks to the canonical formation name.</summary>
    public static string? ClassifyFormationFromMasks(ReadOnlySpan<ushort> masks, string? nameHint = null)
    {
        if (masks.Length >= 11)
        {
            int gk = 0, dc = 0, fb = 0, wb = 0, dm = 0, mc = 0, wm = 0, amWide = 0, amc = 0, st = 0;
            for (int i = 0; i < 11; i++)
            {
                switch (masks[i])
                {
                    case 0x0001: gk++; break;
                    case 0x0002:
                    case 0x0010: dc++; break;
                    case 0x0004:
                    case 0x0008: fb++; break;
                    case 0x0020:
                    case 0x0040: wb++; break;
                    case 0x0080: dm++; break;
                    case 0x0100:
                    case 0x0200: wm++; break;
                    case 0x0400: mc++; break;
                    case 0x0800:
                    case 0x1000: amWide++; break;
                    case 0x2000: amc++; break;
                    case 0x4000: st++; break;
                }
            }

            int outfield = dc + fb + wb + dm + mc + wm + amWide + amc + st;
            if (gk == 1 && outfield == 10)
            {
                if (dc == 2 && fb == 2 && dm + mc == 2 && amWide + amc == 3 && st == 1) return "4-2-3-1";
                if (dc == 2 && fb == 2 && dm + mc == 3 && amWide == 2 && amc == 0 && st == 1) return "4-3-3";
                if (dc == 2 && fb == 2 && dm + mc == 3 && amc == 2 && st == 1) return "4-3-2-1";
                if (dc == 2 && fb == 2 && dm == 1 && mc + wm == 4 && st == 1) return "4-1-4-1";
                if (dc == 2 && fb == 2 && wm == 2 && mc + dm == 2 && st == 2) return "4-4-2";
                if (dc == 2 && fb == 2 && dm == 1 && mc == 2 && amc == 1 && st == 2) return "4-1-2-1-2 Narrow";
                if (dc == 2 && fb == 2 && dm + mc == 2 && amWide + amc == 2 && st == 2) return "4-2-2-2";
                if (dc == 3 && wb + fb == 2 && dm + mc == 2 && amWide + amc + st == 3) return fb == 2 ? "5-2-3" : "3-4-3";
                if (dc == 3 && wb + fb == 2 && dm + mc + amc == 3 && st == 2) return fb == 2 ? "5-3-2" : "3-5-2";
            }
        }

        if (!string.IsNullOrWhiteSpace(nameHint))
        {
            string h = nameHint;
            if (h.Contains("4-2-3-1", StringComparison.OrdinalIgnoreCase) || h.Contains("4231", StringComparison.OrdinalIgnoreCase)) return "4-2-3-1";
            if (h.Contains("4-3-3", StringComparison.OrdinalIgnoreCase) || h.Contains("433", StringComparison.OrdinalIgnoreCase)) return "4-3-3";
            if (h.Contains("3-4-3", StringComparison.OrdinalIgnoreCase) || h.Contains("343", StringComparison.OrdinalIgnoreCase)) return "3-4-3";
            if (h.Contains("4-4-2", StringComparison.OrdinalIgnoreCase) || h.Contains("442", StringComparison.OrdinalIgnoreCase)) return "4-4-2";
            if (h.Contains("3-5-2", StringComparison.OrdinalIgnoreCase) || h.Contains("352", StringComparison.OrdinalIgnoreCase)) return "3-5-2";
            if (h.Contains("5-3-2", StringComparison.OrdinalIgnoreCase) || h.Contains("532", StringComparison.OrdinalIgnoreCase)) return "5-3-2";
            if (h.Contains("5-2-3", StringComparison.OrdinalIgnoreCase) || h.Contains("523", StringComparison.OrdinalIgnoreCase)) return "5-2-3";
        }
        return null;
    }

    void ReadNextUserFixture(
        ulong userFirstTeamAddr,
        Dictionary<ulong, (ClubEntity Club, string CompName)> teamMap,
        WorldSnapshot snapshot)
    {
        if (Build.PlayFixtureManagerRva == 0) return;
        ulong pfmAddr = ReadMemPtr(Memory.ModuleBase + Build.PlayFixtureManagerRva);
        if (!IsValidPtr(pfmAddr)) return;

        ulong fixVt = Build.FixtureVtableRva != 0 ? Memory.ModuleBase + Build.FixtureVtableRva : 0UL;
        int userClubId = teamMap.TryGetValue(userFirstTeamAddr, out var userInfo) ? userInfo.Club.Id : 0;
        uint[] vecOffs = [0x08u, 0x20u, 0x38u, 0x40u];

        (uint DateKey, int Priority, int OppClubId, bool IsHome)? best = null;
        var fixBuf = new byte[0x58];

        for (int pIdx = 0; pIdx < vecOffs.Length; pIdx++)
        {
            uint off = vecOffs[pIdx];
            ulong b = ReadMemPtr(pfmAddr + off);
            ulong e = ReadMemPtr(pfmAddr + off + 8);
            if (!IsValidPtr(b) || e <= b || (e - b) % 8 != 0 || e - b > 8UL * 50_000UL)
                continue;

            int cnt = (int)((e - b) / 8UL);
            byte[] ptrRaw = new byte[cnt * 8];
            if (!Memory.TryReadBytes(b, ptrRaw)) continue;

            for (int i = 0; i < cnt; i++)
            {
                ulong quickPtr = NormalizePtr(BinaryPrimitives.ReadUInt64LittleEndian(ptrRaw.AsSpan(i * 8, 8)));
                if (!IsValidPtr(quickPtr)) continue;

                ulong fp = ReadMemPtr(quickPtr + 8);
                if (!IsValidPtr(fp) || !Memory.TryReadBytes(fp, fixBuf))
                    continue;
                if (fixVt != 0 && ReadSafePtr(fixBuf, 0) != fixVt)
                    continue;

                ulong home = ReadSafePtr(fixBuf, 0x08u);
                ulong away = ReadSafePtr(fixBuf, 0x10u);
                if (home != userFirstTeamAddr && away != userFirstTeamAddr) continue;

                bool isHome = home == userFirstTeamAddr;
                ulong oppTeam = isHome ? away : home;
                if (!teamMap.TryGetValue(oppTeam, out var oppInfo)) continue;
                if (oppInfo.Club.Id == userClubId) continue;

                uint rawDate = BinaryPrimitives.ReadUInt32LittleEndian(fixBuf.AsSpan(0x4C, 4));
                uint year = rawDate >> 16;
                uint dateKey = year is >= 2020 and <= 2100 ? rawDate : uint.MaxValue;

                if (best is null
                    || dateKey < best.Value.DateKey
                    || (dateKey == best.Value.DateKey && pIdx < best.Value.Priority))
                {
                    best = (dateKey, pIdx, oppInfo.Club.Id, isHome);
                }
            }
        }

        if (best is { } hit)
        {
            snapshot.NextOpponentClubId = hit.OppClubId;
            snapshot.NextMatchIsHome = hit.IsHome;
        }
    }

    void ReadStaffEntry(
        ulong personSubAddr,
        uint npSubOff,
        uint relId,
        uint relFn,
        uint relLn,
        uint relCn,
        uint relNat,
        uint relDob,
        uint relContract,
        uint relClub,
        Dictionary<ulong, NationEntity> nations,
        Dictionary<ulong, ClubEntity> clubs,
        Dictionary<ulong, (ClubEntity Club, string CompName)> teams,
        Func<ulong, string> readNameAt,
        List<StaffEntity> dest)
    {
        if (npSubOff == 0) npSubOff = 0x100u;
        ulong fullAddr = personSubAddr - npSubOff;
        uint tail = Math.Max(0x160u, Math.Max(Math.Max(relClub, relContract), Math.Max(relNat, relDob)) + 16u);
        byte[] buf = new byte[npSubOff + tail];
        if (!Memory.TryReadBytes(fullAddr, buf)) return;

        int sub = (int)npSubOff;
        if (sub + (int)relId + 4 > buf.Length) return;
        int id = BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan(sub + (int)relId, 4));
        if (id <= 0) return;

        bool hasDirectNonPlayerLayout = Build.NonPlayerSubobjectOffset == 0 || npSubOff == Build.NonPlayerSubobjectOffset;
        short ca = hasDirectNonPlayerLayout && Abi.StaffCaOffset > 0 && Abi.StaffCaOffset + 2 <= npSubOff
            ? Math.Clamp(BinaryPrimitives.ReadInt16LittleEndian(buf.AsSpan((int)Abi.StaffCaOffset, 2)), (short)1, (short)200)
            : (short)100;
        short pa = hasDirectNonPlayerLayout && Abi.StaffPaOffset > 0 && Abi.StaffPaOffset + 2 <= npSubOff
            ? Math.Clamp(BinaryPrimitives.ReadInt16LittleEndian(buf.AsSpan((int)Abi.StaffPaOffset, 2)), (short)1, (short)200)
            : ca;

        ulong ReadSubPtr(uint rel) => sub + (int)rel + 8 <= buf.Length
            ? NormalizePtr(BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(sub + (int)rel, 8)))
            : 0UL;

        ClubEntity? club = null;
        ulong contractAddr = relContract > 0 ? ReadSubPtr(relContract) : 0UL;
        if (IsValidPtr(contractAddr) && Abi.ContractTeam > 0)
        {
            ulong teamAddr = ReadMemPtr(contractAddr + Abi.ContractTeam);
            if (teams.TryGetValue(teamAddr, out var tInfo))
                club = tInfo.Club;
        }
        if (club is null && relClub > 0)
        {
            ulong clubAddr = ReadSubPtr(relClub);
            clubs.TryGetValue(clubAddr, out club);
        }
        if (ca < 110 && club is not { IsUserControlled: true }) return;

        string fn = readNameAt(ReadSubPtr(relFn));
        string ln = readNameAt(ReadSubPtr(relLn));
        string cn = readNameAt(ReadSubPtr(relCn));
        if (string.IsNullOrWhiteSpace(fn) && string.IsNullOrWhiteSpace(ln) && string.IsNullOrWhiteSpace(cn))
            return;

        ulong natAddr = ReadSubPtr(relNat);
        nations.TryGetValue(natAddr, out var nat);
        uint rawDob = sub + (int)relDob + 4 <= buf.Length
            ? BinaryPrimitives.ReadUInt32LittleEndian(buf.AsSpan(sub + (int)relDob, 4))
            : 0u;

        dest.Add(new StaffEntity
        {
            Address = fullAddr,
            Id = id,
            FirstName = fn,
            LastName = ln,
            CommonName = string.IsNullOrWhiteSpace(cn) ? null : cn,
            RoleTitle = club is null ? "Free Agent" : "Staff / Coach",
            ClubName = club?.Name ?? "Free Agent",
            NationalityName = nat?.Name ?? "",
            Ca = ca,
            Pa = pa,
            DateOfBirth = SiBinaryCodec.DecodePackedDate(rawDob),
            CoachingAttacking = hasDirectNonPlayerLayout && npSubOff >= 0x20 ? (byte)Math.Clamp((int)buf[0x10], 1, 20) : (byte)10,
            CoachingDefending = hasDirectNonPlayerLayout && npSubOff >= 0x20 ? (byte)Math.Clamp((int)buf[0x11], 1, 20) : (byte)10,
            CoachingTactical = hasDirectNonPlayerLayout && npSubOff >= 0x20 ? (byte)Math.Clamp((int)buf[0x14], 1, 20) : (byte)10,
            CoachingTechnical = hasDirectNonPlayerLayout && npSubOff >= 0x20 ? (byte)Math.Clamp((int)buf[0x15], 1, 20) : (byte)10,
            WorkingWithYoungsters = hasDirectNonPlayerLayout && npSubOff >= 0x20 ? (byte)Math.Clamp((int)buf[0x19], 1, 20) : (byte)10,
            JudgingPlayerAbility = hasDirectNonPlayerLayout && npSubOff >= 0x20 ? (byte)Math.Clamp((int)buf[0x1E], 1, 20) : (byte)10,
            JudgingPlayerPotential = hasDirectNonPlayerLayout && npSubOff >= 0x20 ? (byte)Math.Clamp((int)buf[0x1F], 1, 20) : (byte)10,
        });
    }

    internal static bool AreCachedEntityNameOffsetsHealthy(IMemoryChannel channel, Fm27BuildProfile profile, Fm27Win64Abi abi)
    {
        bool isItanium = Fm27RuntimeScanner.IsItaniumAbiModule(channel);
        uint vecOff = profile.TableVectorPtrOffset > 0 ? profile.TableVectorPtrOffset : 0x80u;

        bool CheckTable(uint tableRva, uint idOff, uint nameOff)
        {
            if (tableRva == 0) return true;
            var ptrs = ReadDatabaseTablePointers(channel, tableRva, vecOff, 16, isItanium);
            if (ptrs.Count == 0) return true;
            byte[] buf = new byte[Math.Max(0x140, (int)Math.Max(idOff + 4, nameOff + 8))];
            int validIds = 0;
            int validNames = 0;
            foreach (ulong addr in ptrs)
            {
                if (!channel.TryReadBytes(addr, buf)) continue;
                int id = BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan((int)idOff, 4));
                if (id <= 0) continue;
                validIds++;
                ulong namePtr = BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan((int)nameOff, 8));
                if (isItanium) namePtr &= 0x0000_FFFF_FFFF_FFFFUL;
                string decoded = namePtr >= 0x10000 ? SiBinaryCodec.ReadSiString(channel, namePtr, 64) : "";
                if (SiBinaryCodec.IsPlausibleEntityName(decoded))
                    validNames++;
            }
            if (validIds < 4) return true;
            return validNames >= Math.Max(2, validIds / 3);
        }

        uint clubIdOff = abi.ClubId > 0 ? abi.ClubId : 0x0Cu;
        uint clubNameOff = abi.ClubName > 0 ? abi.ClubName : 0xC0u;
        if (!CheckTable(profile.ClubTableRva, clubIdOff, clubNameOff))
            return false;

        uint natIdOff = abi.NationId > 0 ? abi.NationId : 0x0Cu;
        uint natNameOff = abi.NationName > 0 ? abi.NationName : 0x18u;
        if (!CheckTable(profile.NationTableRva, natIdOff, natNameOff))
            return false;

        return true;
    }

    static IReadOnlyList<ulong> ReadDatabaseTablePointers(IMemoryChannel mem, uint tableRva, uint vecOff, int maxCount, bool isItanium)
    {
        if (tableRva == 0) return [];
        ulong CleanPtr(ulong p) => isItanium ? (p & 0x0000_FFFF_FFFF_FFFFUL) : p;
        static bool ValidAddr(ulong p) => p >= 0x10000UL && p <= 0x7FFF_FFFF_FFFFUL;

        ulong tbl = CleanPtr(mem.ReadUInt64(mem.ModuleBase + tableRva));
        if (!ValidAddr(tbl)) return [];
        ulong vec = CleanPtr(mem.ReadUInt64(tbl + vecOff));
        if (!ValidAddr(vec)) return [];
        ulong begin = CleanPtr(mem.ReadUInt64(vec));
        ulong end = CleanPtr(mem.ReadUInt64(vec + 8));
        if (!ValidAddr(begin) || end <= begin) return [];
        int count = (int)Math.Min((ulong)maxCount, (end - begin) / 8UL);
        byte[] raw = new byte[count * 8];
        if (!mem.TryReadBytes(begin, raw)) return [];
        var list = new ulong[count];
        for (int i = 0; i < count; i++)
            list[i] = CleanPtr(BinaryPrimitives.ReadUInt64LittleEndian(raw.AsSpan(i * 8, 8)));
        return list;
    }

    IReadOnlyList<ulong> ReadDatabaseTablePointers(uint tableRva, uint vecOff, int maxCount) =>
        ReadDatabaseTablePointers(Memory, tableRva, vecOff, maxCount, _isItanium);

    WorldSnapshot ReadLegacyVectorWorldSnapshot(int maxPlayers)
    {
        var snapshot = new WorldSnapshot
        {
            GameDate = ReadGameDate(),
            SourceLabel = $"Live FM27 {Build.Build} ({Build.Store})",
            IsLiveProcess = true,
        };

        var clubsByAddr = new Dictionary<ulong, ClubEntity>();
        var rawPlayers = ReadPointerVector(
            Memory.ModuleBase + Build.PlayerListRva,
            Build.PlayerListBeginOffset,
            Build.PlayerListEndOffset,
            maxPlayers);

        int scale = Math.Max(1, Abi.PlayerAttributeScale);
        var nationNames = new Dictionary<ulong, string>();

        foreach (ulong playerAddr in rawPlayers)
        {
            if (playerAddr < 0x10000) continue;
            ulong vtable = ReadMemPtr(playerAddr);
            if (Build.PlayerVtableRvas.Count > 0 && vtable >= Memory.ModuleBase)
            {
                uint vtableRva = (uint)(vtable - Memory.ModuleBase);
                if (!Build.PlayerVtableRvas.Contains(vtableRva))
                    continue;
            }

            int id = Memory.ReadInt32(playerAddr + Abi.PlayerId);
            if (id <= 0) continue;

            string first = ReadNameField(playerAddr + Abi.PlayerFirstName);
            string last = ReadNameField(playerAddr + Abi.PlayerLastName);
            string common = Abi.PlayerCommonName > 0 ? ReadNameField(playerAddr + Abi.PlayerCommonName) : "";
            if (string.IsNullOrWhiteSpace(first) && string.IsNullOrWhiteSpace(last) && string.IsNullOrWhiteSpace(common))
                continue;

            ulong nationAddr = Abi.PlayerNationPtr > 0 ? ReadMemPtr(playerAddr + Abi.PlayerNationPtr) : 0;
            string nationName = "";
            int nationId = 0;
            if (nationAddr >= 0x10000)
            {
                nationId = Memory.ReadInt32(nationAddr + Abi.NationId);
                if (!nationNames.TryGetValue(nationAddr, out nationName!))
                {
                    nationName = ReadNameField(nationAddr + Abi.NationName);
                    if (string.IsNullOrWhiteSpace(nationName) && Abi.NationShortName > 0)
                        nationName = ReadNameField(nationAddr + Abi.NationShortName);
                    nationNames[nationAddr] = nationName;
                }
            }

            ClubEntity? club = ReadPlayerClub(playerAddr, clubsByAddr, nationNames);

            var player = new PlayerEntity
            {
                Address = playerAddr,
                Id = id,
                FirstName = first,
                LastName = last,
                CommonName = string.IsNullOrWhiteSpace(common) ? null : common,
                DateOfBirth = Abi.PlayerDob > 0 ? SiBinaryCodec.DecodePackedDate(Memory.ReadUInt32(playerAddr + Abi.PlayerDob)) : new DateOnly(2000, 1, 1),
                HeightCm = Abi.PlayerHeight > 0 ? Math.Clamp((int)Memory.ReadUInt16(playerAddr + Abi.PlayerHeight), 140, 225) : 180,
                NationalityId = nationId,
                NationalityName = nationName,
                ClubId = club?.Id ?? 0,
                ClubName = club?.Name ?? "Free Agent",
                CompetitionName = club?.CompetitionName ?? "",
                Ca = Abi.PlayerCa > 0 ? Math.Clamp(Memory.ReadInt16(playerAddr + Abi.PlayerCa), (short)1, (short)200) : (short)100,
                Pa = Abi.PlayerPa > 0 ? Math.Clamp(Memory.ReadInt16(playerAddr + Abi.PlayerPa), (short)1, (short)200) : (short)100,
                HomeRep = Abi.PlayerHomeRep > 0 ? Memory.ReadInt16(playerAddr + Abi.PlayerHomeRep) : (short)0,
                CurrentRep = Abi.PlayerCurRep > 0 ? Memory.ReadInt16(playerAddr + Abi.PlayerCurRep) : (short)0,
                WorldRep = Abi.PlayerWorldRep > 0 ? Memory.ReadInt16(playerAddr + Abi.PlayerWorldRep) : (short)0,
                Condition = Abi.PlayerCondition > 0 ? Math.Clamp(Memory.ReadInt16(playerAddr + Abi.PlayerCondition), (short)0, (short)10000) : (short)9500,
                MatchSharpness = Abi.PlayerSharpness > 0 ? Math.Clamp(Memory.ReadInt16(playerAddr + Abi.PlayerSharpness), (short)0, (short)10000) : (short)9000,
                Jadedness = Abi.PlayerJadedness > 0 ? Math.Clamp(Memory.ReadInt16(playerAddr + Abi.PlayerJadedness), (short)0, (short)10000) : (short)0,
                Morale = Abi.PlayerMorale > 0 ? Math.Clamp(Memory.ReadByte(playerAddr + Abi.PlayerMorale), (byte)1, (byte)20) : (byte)15,
                AskingPriceEur = Abi.PlayerAskingPrice > 0 ? Math.Max(0, Memory.ReadInt32(playerAddr + Abi.PlayerAskingPrice)) : 0,
                Traits = Abi.PlayerPreferredMoves > 0 ? (TraitFlag)Memory.ReadUInt64(playerAddr + Abi.PlayerPreferredMoves) : TraitFlag.None,
            };

            foreach (var (attr, off) in Abi.PlayerAttributeOffsets)
            {
                if (off == 0) continue;
                byte raw = Memory.ReadByte(playerAddr + off);
                byte scaled = (byte)Math.Clamp((raw + scale / 2) / scale, 1, 20);
                player.Attributes[(int)attr] = scaled;
            }

            foreach (var (pos, off) in Abi.PlayerPositionOffsets)
            {
                if (off == 0) continue;
                player.Positions[(int)pos] = Math.Clamp(Memory.ReadByte(playerAddr + off), (byte)1, (byte)20);
            }

            foreach (var (pt, off) in Abi.PlayerPersonalityOffsets)
            {
                if (off == 0) continue;
                player.Personality[(int)pt] = Math.Clamp(Memory.ReadByte(playerAddr + off), (byte)1, (byte)20);
            }

            ulong contractAddr = Abi.PlayerContractPtr > 0 ? ReadMemPtr(playerAddr + Abi.PlayerContractPtr) : 0;
            if (contractAddr >= 0x10000)
            {
                player.ContractAddress = contractAddr;
                player.WageWeeklyEur = Abi.ContractWage > 0 ? Math.Max(0, Memory.ReadInt32(contractAddr + Abi.ContractWage)) : 0;
                player.ContractExpiry = Abi.ContractExpiryDate > 0 ? SiBinaryCodec.DecodePackedDate(Memory.ReadUInt32(contractAddr + Abi.ContractExpiryDate)) : new DateOnly(2028, 6, 30);
                player.SquadNumber = Abi.ContractSquadNumber > 0 ? Memory.ReadByte(contractAddr + Abi.ContractSquadNumber) : (byte)0;
            }

            snapshot.Players.Add(player);
        }

        snapshot.Clubs.AddRange(clubsByAddr.Values.OrderByDescending(c => c.Reputation));
        return snapshot;
    }

    public static DateOnly? ComputeClusteredLatestDate(IReadOnlyDictionary<DateOnly, int> dateCounts)
    {
        if (dateCounts.Count == 0) return null;
        var ordered = dateCounts
            .Where(kv => kv.Key.Year is >= 2025 and <= 2100 && kv.Value > 0)
            .OrderByDescending(kv => kv.Key)
            .ToArray();
        if (ordered.Length == 0) return null;

        int total = ordered.Sum(kv => kv.Value);
        if (total < 3) return ordered[0].Key;

        foreach (var cand in ordered)
        {
            var minWin = cand.Key.AddDays(-21);
            int windowCount = ordered.Where(x => x.Key >= minWin && x.Key <= cand.Key).Sum(x => x.Value);
            if (windowCount >= 3)
                return cand.Key;
        }
        return ordered[0].Key;
    }

    void TryPersistHealedDirectGameDateRva(uint healedRva)
    {
        try
        {
            string path = Fm27RuntimeScanner.ResolveProfilePath(Memory);
            if (!File.Exists(path)) return;
            var root = JsonNode.Parse(File.ReadAllText(path, Encoding.UTF8))?.AsObject();
            if (root?["builds"] is not JsonArray builds) return;
            bool updated = false;
            foreach (var b in builds.OfType<JsonObject>())
            {
                string peStr = b["peTimestamp"]?.GetValue<string>() ?? "";
                string szStr = b["imageSize"]?.GetValue<string>() ?? "";
                bool samePe = Fm27BuildCatalog.TryParseHex(peStr, out uint pe) && pe == Memory.PeTimestamp;
                bool sameSz = Memory.ModuleSize == 0 || !Fm27BuildCatalog.TryParseHex(szStr, out uint sz) || sz == 0 || sz == Memory.ModuleSize;
                if (samePe && sameSz)
                {
                    b["directGameDateRva"] = $"0x{healedRva:X}";
                    updated = true;
                }
            }
            if (updated)
                OriginPaths.WriteTextAtomic(path, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
        }
        catch
        {
            // Never fail snapshot load due to profile persistence error
        }
    }

    public DateOnly? TryReadLiveGameDate()
    {
        try
        {
            uint ReadUncachedU32(ulong addr)
            {
                Span<byte> b = stackalloc byte[4];
                bool ok = Memory is PagedMemoryChannel paged
                    ? paged.TryReadUncached(addr, b)
                    : Memory.TryReadBytes(addr, b);
                return ok ? BinaryPrimitives.ReadUInt32LittleEndian(b) : 0u;
            }
            ulong ReadUncachedPtr(ulong addr)
            {
                Span<byte> b = stackalloc byte[8];
                bool ok = Memory is PagedMemoryChannel paged
                    ? paged.TryReadUncached(addr, b)
                    : Memory.TryReadBytes(addr, b);
                return ok ? NormalizePtr(BinaryPrimitives.ReadUInt64LittleEndian(b)) : 0UL;
            }

            uint directRva = _resolvedDirectGameDateRva != 0 ? _resolvedDirectGameDateRva : Build.DirectGameDateRva;
            if (directRva != 0)
            {
                uint rawDirect = ReadUncachedU32(Memory.ModuleBase + directRva);
                if (SiBinaryCodec.TryDecodePackedDate(rawDirect, out var decodedDirect) && decodedDirect.Year is >= 2024 and <= 2100)
                    return decodedDirect;
            }
            if (Build.GameDateRva != 0)
            {
                ulong mgr = ReadUncachedPtr(Memory.ModuleBase + Build.GameDateRva);
                if (mgr >= 0x10000)
                {
                    uint rawMgr = ReadUncachedU32(mgr + Abi.GameDateOffset);
                    if (SiBinaryCodec.TryDecodePackedDate(rawMgr, out var decoded) && decoded.Year is >= 2024 and <= 2100)
                        return decoded;
                }
            }
        }
        catch
        {
            // Process may have closed or transitioned mid-save; ignore silently
        }
        return null;
    }

    public DateOnly ReadGameDate() => TryReadLiveGameDate() ?? new DateOnly(2026, 8, 15);

    uint PersonRelIdOffset()
    {
        uint baseOff = Build.PlayerSubobjectOffsets?.Values.Where(v => v > 0).DefaultIfEmpty(0x288u).Min() ?? 0x288u;
        return Abi.PersonSubobjectIdOffset > 0 ? Abi.PersonSubobjectIdOffset : SafeRel(Abi.PlayerId, baseOff, 0x0Cu);
    }

    MemoryTargetGuard? PlayerGuard(PlayerEntity player)
    {
        if (player.PersonSubobjectAddress >= 0x10000)
            return new MemoryTargetGuard(player.PersonSubobjectAddress, PersonRelIdOffset(), player.Id);

        if (player.Address >= 0x10000 && Abi.PlayerId > 0)
            return new MemoryTargetGuard(player.Address, Abi.PlayerId, player.Id);

        return null;
    }

    MemoryTargetGuard? ClubGuard(ClubEntity club)
    {
        if (club.Address < 0x10000) return null;
        uint idOff = Abi.ClubId > 0 ? Abi.ClubId : 0x0Cu;
        return new MemoryTargetGuard(club.Address, idOff, club.Id);
    }

    MemoryTargetGuard? NationGuard(NationEntity nation)
    {
        if (nation.Address < 0x10000) return null;
        uint idOff = Abi.NationId > 0 ? Abi.NationId : 0x0Cu;
        return new MemoryTargetGuard(nation.Address, idOff, nation.Id);
    }

    public bool WritePlayerField(PlayerEntity player, TransactionLedger ledger, Attr attr, byte newValue)
    {
        byte clamped = Math.Clamp(newValue, (byte)1, (byte)20);
        byte oldDisplay = (byte)player.GetAttr(attr);
        if (clamped == oldDisplay) return true;
        if (player.Address < 0x10000 || !Abi.PlayerAttributeOffsets.TryGetValue(attr, out uint off) || off == 0)
            return false;

        player.SetAttr(attr, clamped);
        byte scale = (byte)Math.Max(1, Abi.PlayerAttributeScale);
        ledger.Record(
            player.Address + off,
            [(byte)Math.Clamp(oldDisplay * scale, 1, 100)],
            [(byte)Math.Clamp(clamped * scale, 1, 100)],
            $"{player.DisplayName}: {attr} -> {clamped}",
            onUndo: () => player.SetAttr(attr, oldDisplay),
            onRedo: () => player.SetAttr(attr, clamped),
            guard: PlayerGuard(player));
        return true;
    }

    public bool WritePlayerAbilities(PlayerEntity player, TransactionLedger ledger, short newCa, short newPa)
    {
        short oldCa = player.Ca;
        short oldPa = player.Pa;
        short ca = Math.Clamp(newCa, (short)1, (short)200);
        short pa = Math.Clamp(newPa, (short)1, (short)200);
        if (ca == oldCa && pa == oldPa) return true;
        if (player.Address < 0x10000 || (ca != oldCa && Abi.PlayerCa == 0) || (pa != oldPa && Abi.PlayerPa == 0))
            return false;

        var guard = PlayerGuard(player);
        if (ca != oldCa)
            ledger.Record(player.Address + Abi.PlayerCa, TransactionLedger.Int16Bytes(oldCa), TransactionLedger.Int16Bytes(ca), $"{player.DisplayName}: CA -> {ca}",
                onUndo: () => player.Ca = oldCa, onRedo: () => player.Ca = ca, guard: guard);
        if (pa != oldPa)
            ledger.Record(player.Address + Abi.PlayerPa, TransactionLedger.Int16Bytes(oldPa), TransactionLedger.Int16Bytes(pa), $"{player.DisplayName}: PA -> {pa}",
                onUndo: () => player.Pa = oldPa, onRedo: () => player.Pa = pa, guard: guard);
        player.Ca = ca;
        player.Pa = pa;
        return true;
    }

    public bool WritePlayerReputation(
        PlayerEntity player,
        TransactionLedger ledger,
        short? homeRep = null,
        short? currentRep = null,
        short? worldRep = null)
    {
        if (player.Address < 0x10000) return false;
        var guard = PlayerGuard(player);
        bool allOk = true;
        ledger.BeginBatch();
        try
        {
            if (homeRep is short nextHome)
            {
                short clamped = Math.Clamp(nextHome, (short)0, (short)10000);
                short oldVal = player.HomeRep;
                if (clamped != oldVal)
                {
                    if (Abi.PlayerHomeRep > 0)
                    {
                        ledger.Record(player.Address + Abi.PlayerHomeRep, TransactionLedger.Int16Bytes(oldVal), TransactionLedger.Int16Bytes(clamped), $"{player.DisplayName}: Home Rep -> {clamped}",
                            onUndo: () => player.HomeRep = oldVal, onRedo: () => player.HomeRep = clamped, guard: guard);
                        player.HomeRep = clamped;
                    }
                    else allOk = false;
                }
            }
            if (currentRep is short nextCur)
            {
                short clamped = Math.Clamp(nextCur, (short)0, (short)10000);
                short oldVal = player.CurrentRep;
                if (clamped != oldVal)
                {
                    if (Abi.PlayerCurRep > 0)
                    {
                        ledger.Record(player.Address + Abi.PlayerCurRep, TransactionLedger.Int16Bytes(oldVal), TransactionLedger.Int16Bytes(clamped), $"{player.DisplayName}: Current Rep -> {clamped}",
                            onUndo: () => player.CurrentRep = oldVal, onRedo: () => player.CurrentRep = clamped, guard: guard);
                        player.CurrentRep = clamped;
                    }
                    else allOk = false;
                }
            }
            if (worldRep is short nextWorld)
            {
                short clamped = Math.Clamp(nextWorld, (short)0, (short)10000);
                short oldVal = player.WorldRep;
                if (clamped != oldVal)
                {
                    if (Abi.PlayerWorldRep > 0)
                    {
                        ledger.Record(player.Address + Abi.PlayerWorldRep, TransactionLedger.Int16Bytes(oldVal), TransactionLedger.Int16Bytes(clamped), $"{player.DisplayName}: World Rep -> {clamped}",
                            onUndo: () => player.WorldRep = oldVal, onRedo: () => player.WorldRep = clamped, guard: guard);
                        player.WorldRep = clamped;
                    }
                    else allOk = false;
                }
            }
        }
        finally
        {
            ledger.EndBatch();
        }
        return allOk;
    }

    public bool WritePlayerTraits(PlayerEntity player, TransactionLedger ledger, TraitFlag newTraits)
    {
        TraitFlag oldTraits = player.Traits;
        if (newTraits == oldTraits) return true;
        if (Abi.PlayerPreferredMoves == 0) return false;

        uint basePlayerSubOff = Build.PlayerSubobjectOffsets?.Values.Where(v => v > 0).DefaultIfEmpty(0u).Min() ?? 0u;
        ulong addr = player.PersonSubobjectAddress >= 0x10000 && basePlayerSubOff > 0 && Abi.PlayerPreferredMoves >= basePlayerSubOff
            ? player.PersonSubobjectAddress + (Abi.PlayerPreferredMoves - basePlayerSubOff)
            : (player.Address >= 0x10000 ? player.Address + Abi.PlayerPreferredMoves : 0);
        if (addr < 0x10000) return false;

        player.Traits = newTraits;
        ledger.Record(addr, TransactionLedger.UInt64Bytes((ulong)oldTraits), TransactionLedger.UInt64Bytes((ulong)newTraits), $"{player.DisplayName}: Traits updated",
            onUndo: () => player.Traits = oldTraits, onRedo: () => player.Traits = newTraits, guard: PlayerGuard(player));
        return true;
    }

    public bool WritePlayerPersonality(PlayerEntity player, TransactionLedger ledger, PersonalityTrait trait, byte newValue)
    {
        byte clamped = Math.Clamp(newValue, (byte)1, (byte)20);
        byte oldVal = player.Personality[(int)trait];
        if (oldVal == clamped) return true;
        if (!Abi.PlayerPersonalityOffsets.TryGetValue(trait, out uint off) || off == 0) return false;

        uint basePlayerSubOff = Build.PlayerSubobjectOffsets?.Values.Where(v => v > 0).DefaultIfEmpty(0u).Min() ?? 0u;
        ulong addr = player.PersonSubobjectAddress >= 0x10000
            ? (basePlayerSubOff > 0 && off >= basePlayerSubOff
                ? player.PersonSubobjectAddress + (off - basePlayerSubOff)
                : player.PersonSubobjectAddress + off)
            : (player.Address >= 0x10000 ? player.Address + off : 0);
        if (addr < 0x10000) return false;

        player.Personality[(int)trait] = clamped;
        ledger.Record(addr, [oldVal], [clamped], $"{player.DisplayName}: {trait} -> {clamped}",
            onUndo: () => player.Personality[(int)trait] = oldVal,
            onRedo: () => player.Personality[(int)trait] = clamped,
            guard: PlayerGuard(player));
        return true;
    }

    public bool WritePlayerPosition(PlayerEntity player, TransactionLedger ledger, PositionSlot slot, byte newValue)
    {
        byte clamped = Math.Clamp(newValue, (byte)1, (byte)20);
        byte oldVal = player.Positions[(int)slot];
        if (oldVal == clamped) return true;
        if (player.Address < 0x10000 || !Abi.PlayerPositionOffsets.TryGetValue(slot, out uint off) || off == 0) return false;

        player.Positions[(int)slot] = clamped;
        ledger.Record(player.Address + off, [oldVal], [clamped], $"{player.DisplayName}: {slot} -> {clamped}",
            onUndo: () => player.Positions[(int)slot] = oldVal,
            onRedo: () => player.Positions[(int)slot] = clamped,
            guard: PlayerGuard(player));
        return true;
    }

    public bool WritePlayerStatus(
        PlayerEntity player,
        TransactionLedger ledger,
        short? condition = null,
        short? sharpness = null,
        byte? morale = null,
        int? askingPriceEur = null)
    {
        bool anyFailed = false;
        var guard = PlayerGuard(player);
        ledger.BeginBatch();
        try
        {
            if (condition is short nextCond)
            {
                short oldCond = player.Condition;
                short clamped = Math.Clamp(nextCond, (short)0, (short)10000);
                if (clamped != oldCond)
                {
                    if (player.Address >= 0x10000 && Abi.PlayerCondition > 0)
                    {
                        ledger.Record(player.Address + Abi.PlayerCondition, TransactionLedger.Int16Bytes(oldCond), TransactionLedger.Int16Bytes(clamped), $"{player.DisplayName}: Condition -> {clamped / 100.0:0.0}%",
                            onUndo: () => player.Condition = oldCond, onRedo: () => player.Condition = clamped, guard: guard);
                        player.Condition = clamped;
                    }
                    else anyFailed = true;
                }
            }
            if (sharpness is short nextSharp)
            {
                short oldSharp = player.MatchSharpness;
                short clamped = Math.Clamp(nextSharp, (short)0, (short)10000);
                if (clamped != oldSharp)
                {
                    if (player.Address >= 0x10000 && Abi.PlayerSharpness > 0)
                    {
                        ledger.Record(player.Address + Abi.PlayerSharpness, TransactionLedger.Int16Bytes(oldSharp), TransactionLedger.Int16Bytes(clamped), $"{player.DisplayName}: Sharpness -> {clamped / 100.0:0.0}%",
                            onUndo: () => player.MatchSharpness = oldSharp, onRedo: () => player.MatchSharpness = clamped, guard: guard);
                        player.MatchSharpness = clamped;
                    }
                    else anyFailed = true;
                }
            }
            if (morale is byte nextMorale)
            {
                byte oldMorale = player.Morale;
                byte clamped = Math.Clamp(nextMorale, (byte)1, (byte)20);
                if (clamped != oldMorale)
                {
                    if (player.Address >= 0x10000 && Abi.PlayerMorale > 0)
                    {
                        ledger.Record(player.Address + Abi.PlayerMorale, [oldMorale], [clamped], $"{player.DisplayName}: Morale -> {clamped}",
                            onUndo: () => player.Morale = oldMorale, onRedo: () => player.Morale = clamped, guard: guard);
                        player.Morale = clamped;
                    }
                    else anyFailed = true;
                }
            }
            if (askingPriceEur is int nextPrice)
            {
                int oldPrice = player.AskingPriceEur;
                int clamped = Math.Max(0, nextPrice);
                if (clamped != oldPrice)
                {
                    if (player.Address >= 0x10000 && Abi.PlayerAskingPrice > 0)
                    {
                        ledger.Record(player.Address + Abi.PlayerAskingPrice, TransactionLedger.Int32Bytes(oldPrice), TransactionLedger.Int32Bytes(clamped), $"{player.DisplayName}: Asking Price -> €{clamped:N0}",
                            onUndo: () => player.AskingPriceEur = oldPrice, onRedo: () => player.AskingPriceEur = clamped, guard: guard);
                        player.AskingPriceEur = clamped;
                    }
                    else anyFailed = true;
                }
            }
        }
        finally
        {
            ledger.EndBatch();
        }
        return !anyFailed;
    }

    public bool WritePlayerContract(
        PlayerEntity player,
        TransactionLedger ledger,
        int? wageWeeklyEur = null,
        DateOnly? expiryDate = null,
        byte? squadNumber = null,
        byte? contractTypeCode = null,
        ushort? playingTimeCode = null)
    {
        ulong cAddr = player.ContractAddress;
        if (cAddr < 0x10000) return false;
        var guard = PlayerGuard(player);
        bool anyWritten = true;
        ledger.BeginBatch();
        try
        {
            if (wageWeeklyEur is int nextWage)
            {
                int oldWage = player.WageWeeklyEur;
                int clamped = Math.Max(0, nextWage);
                if (clamped != oldWage)
                {
                    if (Abi.ContractWage > 0)
                    {
                        ledger.Record(cAddr + Abi.ContractWage, TransactionLedger.Int32Bytes(oldWage), TransactionLedger.Int32Bytes(clamped), $"{player.DisplayName}: Wage -> €{clamped:N0}/w",
                            onUndo: () => player.WageWeeklyEur = oldWage, onRedo: () => player.WageWeeklyEur = clamped, guard: guard);
                        player.WageWeeklyEur = clamped;
                    }
                    else anyWritten = false;
                }
            }
            if (contractTypeCode is byte nextType)
            {
                byte oldType = player.ContractTypeCode;
                byte clamped = Math.Clamp(nextType, (byte)1, (byte)6);
                if (clamped != oldType)
                {
                    if (Abi.ContractWage > 0)
                    {
                        ledger.Record(cAddr + Abi.ContractWage + 0x06, [oldType], [clamped], $"{player.DisplayName}: Contract Type -> {clamped}",
                            onUndo: () => player.ContractTypeCode = oldType, onRedo: () => player.ContractTypeCode = clamped, guard: guard);
                        player.ContractTypeCode = clamped;
                    }
                    else anyWritten = false;
                }
            }
            if (expiryDate is DateOnly nextExp)
            {
                DateOnly oldExp = player.ContractExpiry;
                if (nextExp != oldExp)
                {
                    if (Abi.ContractExpiryDate > 0)
                    {
                        ledger.Record(
                            cAddr + Abi.ContractExpiryDate,
                            TransactionLedger.UInt32Bytes(SiBinaryCodec.EncodePackedDate(oldExp)),
                            TransactionLedger.UInt32Bytes(SiBinaryCodec.EncodePackedDate(nextExp)),
                            $"{player.DisplayName}: Contract Expiry -> {nextExp:dd/MM/yyyy}",
                            onUndo: () => player.ContractExpiry = oldExp,
                            onRedo: () => player.ContractExpiry = nextExp,
                            guard: guard);
                        player.ContractExpiry = nextExp;
                    }
                    else anyWritten = false;
                }
            }
            if (squadNumber is byte nextNum)
            {
                byte oldNum = player.SquadNumber;
                byte clamped = nextNum is >= 1 and <= 99 ? nextNum : (byte)0;
                uint squadOff = Abi.ContractSquadNumber > 0 ? Abi.ContractSquadNumber : (Abi.ContractExpiryDate >= 0x40 ? Abi.ContractExpiryDate + 0x15u : 0u);
                if (clamped != oldNum)
                {
                    if (squadOff > 0 && Memory.IsAlive)
                    {
                        byte[] sqBuf = new byte[1];
                        if (oldNum != 0 || Memory.TryReadBytes(cAddr + squadOff, sqBuf))
                        {
                            byte beforeByte = oldNum == 0 ? sqBuf[0] : oldNum;
                            byte afterByte = clamped == 0 ? (byte)255 : clamped;
                            ledger.Record(cAddr + squadOff, [beforeByte], [afterByte], $"{player.DisplayName}: Squad # -> {clamped}",
                                onUndo: () => player.SquadNumber = oldNum, onRedo: () => player.SquadNumber = clamped, guard: guard);
                            player.SquadNumber = clamped;
                        }
                        else anyWritten = false;
                    }
                    else anyWritten = false;
                }
            }
            if (playingTimeCode is ushort nextPt)
            {
                ushort oldPt = player.PlayingTimeCode;
                ushort clamped = Math.Clamp(nextPt, (ushort)1, (ushort)0x20);
                if (clamped != oldPt)
                {
                    if (Abi.ContractExpiryDate >= 0x40 && Memory.IsAlive)
                    {
                        ulong ptAddr = cAddr + Abi.ContractExpiryDate + 0x0C;
                        byte[] pt2Buf = new byte[2];
                        ushort liveSecond = Memory.TryReadBytes(ptAddr + 2, pt2Buf)
                            ? System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(pt2Buf)
                            : ushort.MaxValue;
                        ledger.Record(ptAddr, TransactionLedger.UInt16Bytes(oldPt), TransactionLedger.UInt16Bytes(clamped), $"{player.DisplayName}: Playing Time -> 0x{clamped:X}",
                            onUndo: () => player.PlayingTimeCode = oldPt, onRedo: () => player.PlayingTimeCode = clamped, guard: guard);
                        if (liveSecond == oldPt)
                            ledger.Record(ptAddr + 2, TransactionLedger.UInt16Bytes(liveSecond), TransactionLedger.UInt16Bytes(clamped), $"{player.DisplayName}: Current Playing Time -> 0x{clamped:X}", guard: guard);
                        player.PlayingTimeCode = clamped;
                    }
                    else anyWritten = false;
                }
            }
        }
        finally
        {
            ledger.EndBatch();
        }
        return anyWritten;
    }

    public bool WriteContractClauseAmount(PlayerEntity player, TransactionLedger ledger, ContractClause clause, int newAmountEur)
    {
        int clamped = Math.Max(0, newAmountEur);
        int oldAmt = clause.AmountEur;
        if (oldAmt == clamped) return true;
        if (clause.Address < 0x10000) return false;
        clause.AmountEur = clamped;
        ledger.Record(clause.Address, TransactionLedger.Int32Bytes(oldAmt), TransactionLedger.Int32Bytes(clamped), $"{player.DisplayName}: {ContractCatalog.ClauseTypeLabel(clause.TypeCode, false)} -> €{clamped:N0}",
            onUndo: () => clause.AmountEur = oldAmt, onRedo: () => clause.AmountEur = clamped, guard: PlayerGuard(player));
        return true;
    }

    public bool WriteClubFinances(
        ClubEntity club,
        TransactionLedger ledger,
        long? balanceEur = null,
        long? transferBudgetEur = null,
        long? seasonTransferBudgetEur = null,
        long? wageBudgetWeeklyEur = null,
        byte? transferRevenuePct = null,
        float? matchdayTicketEur = null,
        float? seasonTicketEur = null)
    {
        ulong fAddr = club.FinanceAddress;
        if (fAddr < 0x10000) return false;
        var guard = ClubGuard(club);
        bool anyWritten = true;
        ledger.BeginBatch();
        try
        {
            if (balanceEur is long nextBal)
            {
                long oldBal = club.BalanceEur;
                long clamped = Math.Clamp(nextBal, -1_500_000_000L, 2_000_000_000L);
                if (clamped != oldBal)
                {
                    uint balOff = Abi.ClubBalance > 0 ? Abi.ClubBalance : 0x0Cu;
                    ledger.Record(fAddr + balOff, TransactionLedger.Int32Bytes((int)oldBal), TransactionLedger.Int32Bytes((int)clamped), $"{club.Name}: Balance -> €{clamped:N0}",
                        onUndo: () => club.BalanceEur = oldBal, onRedo: () => club.BalanceEur = clamped, guard: guard);
                    club.BalanceEur = clamped;
                }
            }
            if (transferBudgetEur is long nextTb)
            {
                long oldTb = club.TransferBudgetEur;
                long clamped = Math.Clamp(nextTb, 0L, 2_000_000_000L);
                if (clamped != oldTb)
                {
                    if (club.HasFullFinances)
                    {
                        uint tbOff = Abi.ClubTransferBudget > 0 ? Abi.ClubTransferBudget : 0x7C4u;
                        ledger.Record(fAddr + tbOff, TransactionLedger.Int32Bytes((int)oldTb), TransactionLedger.Int32Bytes((int)clamped), $"{club.Name}: Transfer Budget -> €{clamped:N0}",
                            onUndo: () => club.TransferBudgetEur = oldTb, onRedo: () => club.TransferBudgetEur = clamped, guard: guard);
                        club.TransferBudgetEur = clamped;
                    }
                    else anyWritten = false;
                }
            }
            if (seasonTransferBudgetEur is long nextStb)
            {
                long oldStb = club.SeasonTransferBudgetEur;
                long clamped = Math.Clamp(nextStb, 0L, 2_000_000_000L);
                if (clamped != oldStb)
                {
                    if (club.HasFullFinances)
                    {
                        ledger.Record(fAddr + 0x7C8u, TransactionLedger.Int32Bytes((int)oldStb), TransactionLedger.Int32Bytes((int)clamped), $"{club.Name}: Season Transfer Budget -> €{clamped:N0}",
                            onUndo: () => club.SeasonTransferBudgetEur = oldStb, onRedo: () => club.SeasonTransferBudgetEur = clamped, guard: guard);
                        club.SeasonTransferBudgetEur = clamped;
                    }
                    else anyWritten = false;
                }
            }
            if (wageBudgetWeeklyEur is long nextWb)
            {
                long oldWb = club.WageBudgetWeeklyEur;
                long clamped = Math.Clamp(nextWb, 0L, 1_500_000_000L);
                if (clamped != oldWb)
                {
                    if (club.HasFullFinances)
                    {
                        uint wbOff = Abi.ClubWageBudget > 0 ? Abi.ClubWageBudget : 0x808u;
                        ledger.Record(fAddr + wbOff, TransactionLedger.Int32Bytes((int)oldWb), TransactionLedger.Int32Bytes((int)clamped), $"{club.Name}: Wage Budget -> €{clamped:N0}/w",
                            onUndo: () => club.WageBudgetWeeklyEur = oldWb, onRedo: () => club.WageBudgetWeeklyEur = clamped, guard: guard);
                        club.WageBudgetWeeklyEur = clamped;
                    }
                    else anyWritten = false;
                }
            }
            if (transferRevenuePct is byte nextPct)
            {
                byte oldPct = club.TransferRevenueRetainedPct;
                byte clamped = Math.Clamp(nextPct, (byte)0, (byte)100);
                if (clamped != oldPct)
                {
                    if (club.HasFullFinances)
                    {
                        ledger.Record(fAddr + 0x7D0u, TransactionLedger.Int32Bytes(oldPct), TransactionLedger.Int32Bytes(clamped), $"{club.Name}: Revenue Retained -> {clamped}%",
                            onUndo: () => club.TransferRevenueRetainedPct = oldPct, onRedo: () => club.TransferRevenueRetainedPct = clamped, guard: guard);
                        club.TransferRevenueRetainedPct = clamped;
                    }
                    else anyWritten = false;
                }
            }
            if (matchdayTicketEur is float nextMt)
            {
                float oldMt = club.MatchdayTicketPriceEur;
                float clamped = Math.Clamp(nextMt, 0f, 500f);
                if (Math.Abs(clamped - oldMt) > 0.01f)
                {
                    if (Abi.ClubWageBudget != 0x10u && Abi.ClubBalance != 0x10u)
                    {
                        ledger.Record(fAddr + 0x10u, TransactionLedger.SingleBytes(oldMt), TransactionLedger.SingleBytes(clamped), $"{club.Name}: Ticket Price -> €{clamped:0.00}",
                            onUndo: () => club.MatchdayTicketPriceEur = oldMt, onRedo: () => club.MatchdayTicketPriceEur = clamped, guard: guard);
                        club.MatchdayTicketPriceEur = clamped;
                    }
                    else anyWritten = false;
                }
            }
            if (seasonTicketEur is float nextSt)
            {
                float oldSt = club.SeasonTicketPriceEur;
                float clamped = Math.Clamp(nextSt, 0f, 5000f);
                if (Math.Abs(clamped - oldSt) > 0.01f)
                {
                    if (Abi.ClubWageUsed != 0x14u && Abi.ClubBalance != 0x14u)
                    {
                        ledger.Record(fAddr + 0x14u, TransactionLedger.SingleBytes(oldSt), TransactionLedger.SingleBytes(clamped), $"{club.Name}: Season Ticket -> €{clamped:0.00}",
                            onUndo: () => club.SeasonTicketPriceEur = oldSt, onRedo: () => club.SeasonTicketPriceEur = clamped, guard: guard);
                        club.SeasonTicketPriceEur = clamped;
                    }
                    else anyWritten = false;
                }
            }
        }
        finally
        {
            ledger.EndBatch();
        }
        return anyWritten;
    }

    public bool WriteNationYouthRating(NationEntity nation, TransactionLedger ledger, short newValue)
    {
        short clamped = Math.Clamp(newValue, (short)1, (short)200);
        short oldVal = nation.YouthRating;
        if (clamped == oldVal) return true;
        if (nation.Address < 0x10000 || Abi.NationYouthRating == 0) return false;
        nation.YouthRating = clamped;
        ledger.Record(
            nation.Address + Abi.NationYouthRating,
            TransactionLedger.Int16Bytes(oldVal),
            TransactionLedger.Int16Bytes(clamped),
            $"{nation.Name}: Youth Rating -> {clamped}",
            onUndo: () => nation.YouthRating = oldVal,
            onRedo: () => nation.YouthRating = clamped,
            guard: NationGuard(nation));
        return true;
    }

    public bool WriteClubFacilitiesAndProfile(
        ClubEntity club,
        TransactionLedger ledger,
        short? reputation = null,
        byte? morale = null,
        byte? training = null,
        byte? youthFacilities = null,
        byte? juniorCoaching = null,
        byte? youthRecruitment = null,
        byte? corporate = null,
        byte? youthImportance = null,
        short? yearFounded = null,
        int? avgAttendance = null,
        int? seasonTicketHolders = null,
        int? stadiumCapacity = null)
    {
        var guard = ClubGuard(club);
        bool anyWritten = true;
        ledger.BeginBatch();
        try
        {
            if (reputation is short nextRep)
            {
                short oldRep = club.Reputation;
                short clamped = Math.Clamp(nextRep, (short)1, (short)10000);
                if (clamped != oldRep)
                {
                    if (club.Address >= 0x10000)
                    {
                        uint repOff = Abi.ClubReputation > 0 ? Abi.ClubReputation : 0x168u;
                        ledger.Record(club.Address + repOff, TransactionLedger.Int16Bytes(oldRep), TransactionLedger.Int16Bytes(clamped), $"{club.Name}: Reputation -> {clamped}",
                            onUndo: () => club.Reputation = oldRep,
                            onRedo: () => club.Reputation = clamped,
                            guard: guard);
                        club.Reputation = clamped;
                    }
                    else anyWritten = false;
                }
            }
            if (morale is byte nextMorale)
            {
                byte oldMorale = club.Morale;
                byte clamped = Math.Clamp(nextMorale, (byte)1, (byte)20);
                if (clamped != oldMorale)
                {
                    if (club.Address >= 0x10000)
                    {
                        uint moraleOff = Abi.ClubMorale > 0 ? Abi.ClubMorale : 0x163u;
                        ledger.Record(club.Address + moraleOff, [oldMorale], [clamped], $"{club.Name}: Morale -> {clamped}",
                            onUndo: () => club.Morale = oldMorale,
                            onRedo: () => club.Morale = clamped,
                            guard: guard);
                        club.Morale = clamped;
                    }
                    else anyWritten = false;
                }
            }

            ulong detAddr = club.DetailsAddress;
            void WriteDetByte(byte? nextVal, byte currentVal, Action<byte> setter, uint off, string label)
            {
                if (nextVal is not byte v) return;
                byte oldVal = currentVal;
                byte clamped = Math.Clamp(v, (byte)1, (byte)20);
                if (clamped == oldVal) return;
                if (detAddr >= 0x10000)
                {
                    ledger.Record(detAddr + off, [oldVal], [clamped], $"{club.Name}: {label} -> {clamped}",
                        onUndo: () => setter(oldVal),
                        onRedo: () => setter(clamped),
                        guard: guard);
                    setter(clamped);
                }
                else anyWritten = false;
            }
            WriteDetByte(training, club.TrainingFacilities, v => club.TrainingFacilities = v, 0x120u, "Training Facilities");
            WriteDetByte(youthImportance, club.YouthImportance, v => club.YouthImportance = v, 0x121u, "Youth Importance");
            WriteDetByte(corporate, club.CorporateFacilities, v => club.CorporateFacilities = v, 0x126u, "Corporate Facilities");
            WriteDetByte(youthFacilities, club.YouthFacilities, v => club.YouthFacilities = v, 0x12Bu, "Youth Facilities");
            WriteDetByte(juniorCoaching, club.JuniorCoaching, v => club.JuniorCoaching = v, 0x12Cu, "Junior Coaching");
            WriteDetByte(youthRecruitment, club.YouthRecruitment, v => club.YouthRecruitment = v, 0x12Du, "Youth Recruitment");

            if (yearFounded is short nextYr)
            {
                short oldYr = club.YearFounded;
                short clamped = Math.Clamp(nextYr, (short)1840, (short)2035);
                if (clamped != oldYr)
                {
                    if (detAddr >= 0x10000)
                    {
                        ledger.Record(detAddr + 0xD8u, TransactionLedger.Int16Bytes(oldYr), TransactionLedger.Int16Bytes(clamped), $"{club.Name}: Founded -> {clamped}",
                            onUndo: () => club.YearFounded = oldYr,
                            onRedo: () => club.YearFounded = clamped,
                            guard: guard);
                        club.YearFounded = clamped;
                    }
                    else anyWritten = false;
                }
            }

            ulong attAddr = club.AttendanceAddress;
            if (avgAttendance is int nextAtt)
            {
                int oldAtt = club.AverageAttendance;
                int clamped = Math.Clamp(nextAtt, 0, 250000);
                if (clamped != oldAtt)
                {
                    if (attAddr >= 0x10000)
                    {
                        ledger.Record(attAddr + 0x68u, TransactionLedger.Int32Bytes(oldAtt), TransactionLedger.Int32Bytes(clamped), $"{club.Name}: Avg Attendance -> {clamped:N0}",
                            onUndo: () => club.AverageAttendance = oldAtt,
                            onRedo: () => club.AverageAttendance = clamped,
                            guard: guard);
                        club.AverageAttendance = clamped;
                    }
                    else anyWritten = false;
                }
            }
            if (seasonTicketHolders is int nextHolders)
            {
                int oldHolders = club.SeasonTicketHolders;
                int clamped = Math.Clamp(nextHolders, 0, 200000);
                if (clamped != oldHolders)
                {
                    if (attAddr >= 0x10000)
                    {
                        ledger.Record(attAddr + 0x6Cu, TransactionLedger.Int32Bytes(oldHolders), TransactionLedger.Int32Bytes(clamped), $"{club.Name}: Season Ticket Holders -> {clamped:N0}",
                            onUndo: () => club.SeasonTicketHolders = oldHolders,
                            onRedo: () => club.SeasonTicketHolders = clamped,
                            guard: guard);
                        club.SeasonTicketHolders = clamped;
                    }
                    else anyWritten = false;
                }
            }
            if (stadiumCapacity is int nextCap)
            {
                int oldCap = club.StadiumCapacity;
                int clamped = Math.Clamp(nextCap, 500, 250000);
                if (clamped != oldCap)
                {
                    if (club.StadiumAddress >= 0x10000)
                    {
                        uint capOff = Abi.StadiumCapacity > 0 ? Abi.StadiumCapacity : 0x7Cu;
                        ledger.Record(club.StadiumAddress + capOff, TransactionLedger.Int32Bytes(oldCap), TransactionLedger.Int32Bytes(clamped), $"{club.Name}: Stadium Capacity -> {clamped:N0}",
                            onUndo: () => club.StadiumCapacity = oldCap,
                            onRedo: () => club.StadiumCapacity = clamped,
                            guard: guard);
                        club.StadiumCapacity = clamped;
                    }
                    else anyWritten = false;
                }
            }
        }
        finally
        {
            ledger.EndBatch();
        }
        return anyWritten;
    }

    ClubEntity? ReadPlayerClub(ulong playerAddr, Dictionary<ulong, ClubEntity> cache, Dictionary<ulong, string> nationNames)
    {
        ulong contractAddr = Abi.PlayerContractPtr > 0 ? ReadMemPtr(playerAddr + Abi.PlayerContractPtr) : 0;
        ulong clubAddr = 0;
        ulong teamAddr = Abi.PlayerTeamPtr > 0 ? ReadMemPtr(playerAddr + Abi.PlayerTeamPtr) : 0;
        if (contractAddr >= 0x10000)
        {
            ulong cTeam = Abi.ContractTeam > 0 ? ReadMemPtr(contractAddr + Abi.ContractTeam) : 0;
            if (cTeam >= 0x10000)
            {
                teamAddr = cTeam;
                clubAddr = Abi.ContractTeamClub > 0 ? ReadMemPtr(cTeam + Abi.ContractTeamClub) : 0;
            }
        }
        if (clubAddr < 0x10000 && teamAddr >= 0x10000 && Abi.ContractTeamClub > 0)
            clubAddr = ReadMemPtr(teamAddr + Abi.ContractTeamClub);
        if (clubAddr < 0x10000) return null;

        if (cache.TryGetValue(clubAddr, out var existing))
            return existing;

        int id = Memory.ReadInt32(clubAddr + Abi.ClubId);
        if (id <= 0) return null;

        string name = ReadNameField(clubAddr + Abi.ClubName);
        if (string.IsNullOrWhiteSpace(name) && Abi.ClubShortName > 0)
            name = ReadNameField(clubAddr + Abi.ClubShortName);
        if (string.IsNullOrWhiteSpace(name))
            return null;

        ulong nationAddr = Abi.ClubNationPtr > 0 ? ReadMemPtr(clubAddr + Abi.ClubNationPtr) : 0;
        string nationName = "";
        if (nationAddr >= 0x10000 && !nationNames.TryGetValue(nationAddr, out nationName!))
        {
            nationName = ReadNameField(nationAddr + Abi.NationName);
            nationNames[nationAddr] = nationName;
        }

        ulong financePtr = Abi.ClubFinancePtr > 0 ? ReadMemPtr(clubAddr + Abi.ClubFinancePtr) : 0;
        short rep = teamAddr >= 0x10000 && Abi.TeamReputation > 0 ? Memory.ReadInt16(teamAddr + Abi.TeamReputation) : (short)5000;

        var club = new ClubEntity
        {
            Address = clubAddr,
            Id = id,
            Name = name,
            ShortName = Abi.ClubShortName > 0 ? ReadNameField(clubAddr + Abi.ClubShortName) : name,
            NationName = nationName,
            Reputation = Math.Clamp(rep, (short)1, (short)10000),
            BalanceEur = financePtr >= 0x10000 && Abi.ClubBalance > 0 ? Memory.ReadInt32(financePtr + Abi.ClubBalance) : 0,
            TransferBudgetEur = financePtr >= 0x10000 && Abi.ClubTransferBudget > 0 ? Memory.ReadInt32(financePtr + Abi.ClubTransferBudget) : 0,
            WageBudgetWeeklyEur = financePtr >= 0x10000 && Abi.ClubWageBudget > 0 ? Memory.ReadInt32(financePtr + Abi.ClubWageBudget) : 0,
            WageUsedWeeklyEur = financePtr >= 0x10000 && Abi.ClubWageUsed > 0 ? Memory.ReadInt32(financePtr + Abi.ClubWageUsed) : 0,
        };
        cache[clubAddr] = club;
        return club;
    }

    string ReadNameField(ulong slotAddress)
    {
        ulong ptr = ReadMemPtr(slotAddress);
        return ptr >= 0x10000 ? SiBinaryCodec.ReadSiNameField(Memory, ptr) : "";
    }

    IReadOnlyList<ulong> ReadPointerVector(ulong rootSlotAddress, uint beginOffset, uint endOffset, int maxCount)
    {
        ulong vecBase = ReadMemPtr(rootSlotAddress);
        if (vecBase < 0x10000) return [];
        ulong begin = ReadMemPtr(vecBase + beginOffset);
        ulong end = ReadMemPtr(vecBase + endOffset);
        if (begin < 0x10000 || end <= begin) return [];
        ulong byteSpan = end - begin;
        int count = (int)Math.Min((ulong)maxCount, byteSpan / 8UL);
        byte[] raw = new byte[count * 8];
        if (!Memory.TryReadBytes(begin, raw)) return [];
        var list = new ulong[count];
        for (int i = 0; i < count; i++)
            list[i] = NormalizePtr(BitConverter.ToUInt64(raw, i * 8));
        return list;
    }

    public void Dispose() => Memory.Dispose();
}
