using System.Buffers.Binary;
using System.Text;

namespace ShinryoOrigin.Core.Memory;

public readonly record struct MemoryRegionInfo(ulong BaseAddress, ulong Size, bool IsWritable);

/// <summary>Abstract byte-level memory channel to either a live Windows process or a deterministic synthetic RAM test image.</summary>
public interface IMemoryChannel : IDisposable
{
    ulong ModuleBase { get; }
    uint ModuleSize { get; }
    uint PeTimestamp { get; }
    string ModuleName { get; }

    bool TryReadBytes(ulong address, Span<byte> buffer);
    bool TryWriteBytes(ulong address, ReadOnlySpan<byte> data);
    IReadOnlyList<MemoryRegionInfo> EnumerateReadableRegions();
}

public static class MemoryChannelExtensions
{
    public static byte ReadByte(this IMemoryChannel m, ulong address)
    {
        Span<byte> buf = stackalloc byte[1];
        return m.TryReadBytes(address, buf) ? buf[0] : (byte)0;
    }

    public static short ReadInt16(this IMemoryChannel m, ulong address)
    {
        Span<byte> buf = stackalloc byte[2];
        return m.TryReadBytes(address, buf) ? BinaryPrimitives.ReadInt16LittleEndian(buf) : (short)0;
    }

    public static ushort ReadUInt16(this IMemoryChannel m, ulong address)
    {
        Span<byte> buf = stackalloc byte[2];
        return m.TryReadBytes(address, buf) ? BinaryPrimitives.ReadUInt16LittleEndian(buf) : (ushort)0;
    }

    public static int ReadInt32(this IMemoryChannel m, ulong address)
    {
        Span<byte> buf = stackalloc byte[4];
        return m.TryReadBytes(address, buf) ? BinaryPrimitives.ReadInt32LittleEndian(buf) : 0;
    }

    public static uint ReadUInt32(this IMemoryChannel m, ulong address)
    {
        Span<byte> buf = stackalloc byte[4];
        return m.TryReadBytes(address, buf) ? BinaryPrimitives.ReadUInt32LittleEndian(buf) : 0u;
    }

    public static long ReadInt64(this IMemoryChannel m, ulong address)
    {
        Span<byte> buf = stackalloc byte[8];
        return m.TryReadBytes(address, buf) ? BinaryPrimitives.ReadInt64LittleEndian(buf) : 0L;
    }

    public static ulong ReadUInt64(this IMemoryChannel m, ulong address)
    {
        Span<byte> buf = stackalloc byte[8];
        return m.TryReadBytes(address, buf) ? BinaryPrimitives.ReadUInt64LittleEndian(buf) : 0UL;
    }

    public static float ReadSingle(this IMemoryChannel m, ulong address)
    {
        Span<byte> buf = stackalloc byte[4];
        return m.TryReadBytes(address, buf) ? BinaryPrimitives.ReadSingleLittleEndian(buf) : 0f;
    }

    public static bool WriteByte(this IMemoryChannel m, ulong address, byte value)
    {
        Span<byte> buf = [value];
        return m.TryWriteBytes(address, buf);
    }

    public static bool WriteInt16(this IMemoryChannel m, ulong address, short value)
    {
        Span<byte> buf = stackalloc byte[2];
        BinaryPrimitives.WriteInt16LittleEndian(buf, value);
        return m.TryWriteBytes(address, buf);
    }

    public static bool WriteUInt16(this IMemoryChannel m, ulong address, ushort value)
    {
        Span<byte> buf = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16LittleEndian(buf, value);
        return m.TryWriteBytes(address, buf);
    }

    public static bool WriteInt32(this IMemoryChannel m, ulong address, int value)
    {
        Span<byte> buf = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(buf, value);
        return m.TryWriteBytes(address, buf);
    }

    public static bool WriteUInt32(this IMemoryChannel m, ulong address, uint value)
    {
        Span<byte> buf = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(buf, value);
        return m.TryWriteBytes(address, buf);
    }

    public static bool WriteUInt64(this IMemoryChannel m, ulong address, ulong value)
    {
        Span<byte> buf = stackalloc byte[8];
        BinaryPrimitives.WriteUInt64LittleEndian(buf, value);
        return m.TryWriteBytes(address, buf);
    }
}

/// <summary>Sports Interactive binary string and date codecs used by FM27 x64 objects.</summary>
public static class SiBinaryCodec
{
    public static DateOnly DecodePackedDate(uint raw)
    {
        ushort day = (ushort)(raw & 0xFFFF);
        short year = (short)((raw >> 16) & 0xFFFF);
        if (year is < 1900 or > 2200 || day is < 1 or > 366)
            return new DateOnly(2026, 1, 1);
        int maxDays = DateTime.IsLeapYear(year) ? 366 : 365;
        return new DateOnly(year, 1, 1).AddDays(Math.Min((int)day, maxDays) - 1);
    }

    public static uint EncodePackedDate(DateOnly date)
    {
        ushort day = (ushort)date.DayOfYear;
        ushort year = (ushort)date.Year;
        return day | ((uint)year << 16);
    }

    /// <summary>Reads an SI string object (pointer -> struct with UTF-16LE pointer/buffer or inline length+UTF-16LE).</summary>
    public static string ReadSiString(IMemoryChannel mem, ulong stringObjAddress, int maxChars = 96)
    {
        if (stringObjAddress < 0x10000) return "";
        // SI StringRecord: +0x00 vtable/flags or length, +0x08/+0x10 char16_t* buffer or inline buffer
        // Probe common SI Win64 layout: +0x08 length(int32) +0x00 ptr, or +0x00 ptr (UTF-16LE) with fallback +0x08 ptr
        ulong firstQword = mem.ReadUInt64(stringObjAddress);
        if (firstQword >= 0x10000 && mem.ReadByte(firstQword + 1) == 0 && mem.ReadByte(firstQword) >= 0x20)
            return ReadNullTerminatedUtf16(mem, firstQword, maxChars);

        ulong secondQword = mem.ReadUInt64(stringObjAddress + 8);
        if (secondQword >= 0x10000 && mem.ReadByte(secondQword + 1) == 0 && mem.ReadByte(secondQword) >= 0x20)
            return ReadNullTerminatedUtf16(mem, secondQword, maxChars);

        return ReadNullTerminatedUtf16(mem, stringObjAddress + 0x10, maxChars);
    }

    public static string ReadNullTerminatedUtf16(IMemoryChannel mem, ulong address, int maxChars = 96)
    {
        if (address < 0x10000) return "";
        Span<byte> word = stackalloc byte[2];
        var sb = new StringBuilder(32);
        for (int i = 0; i < maxChars; i++)
        {
            if (!mem.TryReadBytes(address + (ulong)(i * 2), word))
                break;
            ushort ch = BinaryPrimitives.ReadUInt16LittleEndian(word);
            if (ch == 0) break;
            sb.Append((char)ch);
        }
        return sb.ToString();
    }
}

/// <summary>Sparse byte-addressable RAM image used for clean-room unit testing without attaching to a game process.</summary>
public sealed class SyntheticMemoryChannel(ulong moduleBase, uint moduleSize, uint peTimestamp, string moduleName = "game_plugin.dll")
    : IMemoryChannel
{
    readonly SortedDictionary<ulong, byte[]> _blocks = [];

    public ulong ModuleBase { get; } = moduleBase;
    public uint ModuleSize { get; } = moduleSize;
    public uint PeTimestamp { get; } = peTimestamp;
    public string ModuleName { get; } = moduleName;

    public void AllocateRegion(ulong baseAddress, int size)
    {
        _blocks[baseAddress] = new byte[size];
    }

    public bool TryReadBytes(ulong address, Span<byte> buffer)
    {
        foreach (var (regionStart, data) in _blocks)
        {
            ulong regionEnd = regionStart + (ulong)data.Length;
            if (address >= regionStart && address + (ulong)buffer.Length <= regionEnd)
            {
                int offset = (int)(address - regionStart);
                data.AsSpan(offset, buffer.Length).CopyTo(buffer);
                return true;
            }
        }
        return false;
    }

    public bool TryWriteBytes(ulong address, ReadOnlySpan<byte> data)
    {
        foreach (var (regionStart, region) in _blocks)
        {
            ulong regionEnd = regionStart + (ulong)region.Length;
            if (address >= regionStart && address + (ulong)data.Length <= regionEnd)
            {
                int offset = (int)(address - regionStart);
                data.CopyTo(region.AsSpan(offset, data.Length));
                return true;
            }
        }
        return false;
    }

    public void WriteSiUtf16String(ulong pointerSlotAddress, ulong bufferAddress, string text)
    {
        AllocateRegion(bufferAddress, Math.Max(64, (text.Length + 2) * 2));
        byte[] encoded = Encoding.Unicode.GetBytes(text + "\0");
        TryWriteBytes(bufferAddress, encoded);
        ulong structAddr = bufferAddress + 0x200;
        AllocateRegion(structAddr, 32);
        ((IMemoryChannel)this).WriteUInt64(structAddr, bufferAddress);
        ((IMemoryChannel)this).WriteUInt64(pointerSlotAddress, structAddr);
    }

    public IReadOnlyList<MemoryRegionInfo> EnumerateReadableRegions() =>
        _blocks.Select(kv => new MemoryRegionInfo(kv.Key, (ulong)kv.Value.Length, true)).ToArray();

    public void Dispose() => _blocks.Clear();
}
