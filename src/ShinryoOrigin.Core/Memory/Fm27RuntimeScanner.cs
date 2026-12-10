using System.Buffers.Binary;
using System.Numerics;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Core.Storage;

namespace ShinryoOrigin.Core.Memory;

public sealed record PeSectionInfo(string Name, uint VirtualAddress, uint VirtualSize, uint Characteristics = 0);

public sealed record RttiDescriptorMatch(string MangledName, ulong DescriptorAddress, uint DescriptorRva);

public sealed record VtableResolutionMatch(
    string MangledName,
    ulong CompleteObjectLocatorAddr,
    ulong VtableAddress,
    uint VtableRva,
    uint SubobjectOffset = 0);

public sealed record StaticVectorRootMatch(uint RootRva, int ElementCount, ulong FirstObjectVtableRva);

public sealed record CalibrationAnchors(DateOnly? KnownGameDate = null, short? SamplePlayerCa = null, short? SamplePlayerPa = null);

public sealed record CalibrationReport(
    string ModuleName,
    uint PeTimestamp,
    uint ImageSize,
    IReadOnlyList<PeSectionInfo> Sections,
    IReadOnlyList<RttiDescriptorMatch> TypeDescriptors,
    IReadOnlyList<VtableResolutionMatch> Vtables,
    IReadOnlyList<StaticVectorRootMatch> StaticVectors,
    IReadOnlyList<uint> DateCandidateRvas,
    string GeneratedProfileJson);

/// <summary>
/// Clean-room PE32+ section parser, MSVC x64 RTTI -> Vtable -> Static Root auto-discovery,
/// and runtime self-calibration engine. Zero external offset tables bundled.
/// </summary>
public static class Fm27RuntimeScanner
{
    public static string UserProfilePath => OriginPaths.File("user-memory-profile.json");
    public static string TouchAndroidUserProfilePath => OriginPaths.File("touch-android-profile.json");
    public static string TouchIosUserProfilePath => OriginPaths.File("touch-ios-profile.json");
    public static string TouchUserProfilePath => OriginPaths.File("touch-memory-profile.json");

    /// <summary>
    /// Isolates FM Touch USB calibrations from Desktop PC/Mac AND separates Android ELF64 vs iOS Mach-O64
    /// so differing struct offsets can never overwrite each other's <c>win64Abi</c>.
    /// </summary>
    public static string ResolveProfilePath(IMemoryChannel? mem)
    {
        if (mem is null) return UserProfilePath;
        IMemoryChannel unwrapped = mem is PagedMemoryChannel paged ? paged.Inner : mem;
        if (unwrapped is AdbRootMemoryChannel)
            return TouchAndroidUserProfilePath;
        if (unwrapped is GdbRspMemoryChannel)
        {
            if (unwrapped.ModuleName.EndsWith(".so", StringComparison.OrdinalIgnoreCase)
                || unwrapped.ModuleName.EndsWith(".apk", StringComparison.OrdinalIgnoreCase))
                return TouchAndroidUserProfilePath;
            return TouchIosUserProfilePath;
        }
        if (mem is PagedMemoryChannel)
        {
            if (unwrapped.ModuleName.EndsWith(".so", StringComparison.OrdinalIgnoreCase)
                || unwrapped.ModuleName.EndsWith(".apk", StringComparison.OrdinalIgnoreCase))
                return TouchAndroidUserProfilePath;
            return TouchIosUserProfilePath;
        }
        return UserProfilePath;
    }

    internal static bool IsReadableDataSection(PeSectionInfo s) =>
        s.Characteristics == 0
            ? s.Name is ".rdata" or ".data"
            : (s.Characteristics & 0x40000000u) != 0 && (s.Characteristics & 0x20000000u) == 0;

    internal static bool IsReadOnlyDataSection(PeSectionInfo s) =>
        s.Characteristics == 0
            ? s.Name == ".rdata"
            : (s.Characteristics & 0x40000000u) != 0 && (s.Characteristics & 0xA0000000u) == 0;

    internal static bool IsWritableDataSection(PeSectionInfo s) =>
        s.Characteristics == 0
            ? s.Name == ".data"
            : (s.Characteristics & 0xC0000000u) == 0xC0000000u && (s.Characteristics & 0x20000000u) == 0;

    const uint MachO64Magic = 0xFEEDFACFu;
    const uint MachOLcSegment64 = 0x19u;
    const uint MachOLcUuid = 0x1Bu;
    const uint ElfMagic = 0x464C457Fu; // "\x7FELF" LE
    const uint ElfPtLoad = 1u;
    const uint ElfPtNote = 4u;

    public static IReadOnlyList<PeSectionInfo> ReadPeSections(IMemoryChannel mem)
    {
        if (mem.ModuleBase == 0) return [];
        byte[] probe = new byte[0x1000];
        if (!mem.TryReadBytes(mem.ModuleBase, probe)) return [];

        if (probe[0] == (byte)'M' && probe[1] == (byte)'Z')
            return ReadPe32PlusSections(probe);

        uint magic = BinaryPrimitives.ReadUInt32LittleEndian(probe.AsSpan(0, 4));
        if (magic == MachO64Magic)
        {
            byte[]? fullHdr = ReadMachOHeaderBytes(mem, probe);
            return fullHdr is null ? [] : ReadMachO64Sections(fullHdr);
        }

        if (magic == ElfMagic && probe[4] == 2 && probe[5] == 1)
            return ReadElf64Sections(mem, probe);

        return [];
    }

    internal static bool IsMachO64Module(IMemoryChannel mem)
    {
        if (mem.ModuleBase == 0) return false;
        Span<byte> magic = stackalloc byte[4];
        return mem.TryReadBytes(mem.ModuleBase, magic)
            && BinaryPrimitives.ReadUInt32LittleEndian(magic) == MachO64Magic;
    }

    internal static bool IsElf64Module(IMemoryChannel mem)
    {
        if (mem.ModuleBase == 0) return false;
        Span<byte> hdr = stackalloc byte[6];
        return mem.TryReadBytes(mem.ModuleBase, hdr)
            && BinaryPrimitives.ReadUInt32LittleEndian(hdr[..4]) == ElfMagic
            && hdr[4] == 2
            && hdr[5] == 1;
    }

    internal static bool IsItaniumAbiModule(IMemoryChannel mem) =>
        IsMachO64Module(mem) || IsElf64Module(mem);

    static IReadOnlyList<PeSectionInfo> ReadElf64Sections(IMemoryChannel mem, byte[] initialProbe)
    {
        if (initialProbe.Length < 64) return [];
        ulong phoff = BinaryPrimitives.ReadUInt64LittleEndian(initialProbe.AsSpan(32, 8));
        ushort phentsize = BinaryPrimitives.ReadUInt16LittleEndian(initialProbe.AsSpan(54, 2));
        ushort phnum = BinaryPrimitives.ReadUInt16LittleEndian(initialProbe.AsSpan(56, 2));
        if (phentsize < 56 || phnum == 0 || phnum > 128 || phoff > 0x20000UL) return [];

        int phBytesLen = phentsize * phnum;
        byte[] phBuf = new byte[phBytesLen];
        if (phoff + (ulong)phBytesLen <= (ulong)initialProbe.Length)
        {
            Array.Copy(initialProbe, (int)phoff, phBuf, 0, phBytesLen);
        }
        else if (!mem.TryReadBytes(mem.ModuleBase + phoff, phBuf))
        {
            return [];
        }

        var rawLoads = new List<(ulong Vaddr, ulong Memsz, uint Flags)>();
        for (int i = 0; i < phnum; i++)
        {
            int off = i * phentsize;
            uint pType = BinaryPrimitives.ReadUInt32LittleEndian(phBuf.AsSpan(off, 4));
            if (pType != ElfPtLoad) continue;
            uint pFlags = BinaryPrimitives.ReadUInt32LittleEndian(phBuf.AsSpan(off + 4, 4));
            ulong pVaddr = BinaryPrimitives.ReadUInt64LittleEndian(phBuf.AsSpan(off + 16, 8));
            ulong pMemsz = BinaryPrimitives.ReadUInt64LittleEndian(phBuf.AsSpan(off + 40, 8));
            if (pMemsz == 0) continue;
            rawLoads.Add((pVaddr, pMemsz, pFlags));
        }
        if (rawLoads.Count == 0) return [];

        ulong minVaddr = rawLoads.Min(x => x.Vaddr);
        bool hasDedicatedRo = rawLoads.Any(x => (x.Flags & 0x4u) != 0 && (x.Flags & 0x2u) == 0 && (x.Flags & 0x1u) == 0);
        var list = new List<PeSectionInfo>(rawLoads.Count);
        int idx = 0;
        foreach (var (vaddr, memsz, flags) in rawLoads)
        {
            ulong rel = vaddr - minVaddr;
            if (rel > uint.MaxValue) continue;
            uint rva = (uint)rel;
            uint vsize = memsz > uint.MaxValue ? uint.MaxValue : (uint)memsz;
            uint peChars = 0;
            if ((flags & 0x4u) != 0) peChars |= 0x40000000u; // PF_R -> READ
            if ((flags & 0x2u) != 0) peChars |= 0x80000000u; // PF_W -> WRITE
            if ((flags & 0x1u) != 0) peChars |= 0x20000000u; // PF_X -> EXEC

            string name = (flags & 0x7u) switch
            {
                0x4u => ".rodata",
                0x5u => hasDedicatedRo ? ".text" : ".rodata.rx",
                0x6u => ".data",
                _ => $".elf_seg{idx}",
            };
            list.Add(new PeSectionInfo(name, rva, vsize, peChars));
            idx++;
        }
        return list;
    }

    public static uint ReadElfBuildIdFingerprint(IMemoryChannel mem)
    {
        if (mem.ModuleBase == 0) return 0;
        byte[] probe = new byte[0x1000];
        if (!mem.TryReadBytes(mem.ModuleBase, probe)) return 0;
        if (BinaryPrimitives.ReadUInt32LittleEndian(probe.AsSpan(0, 4)) != ElfMagic || probe[4] != 2 || probe[5] != 1)
            return 0;

        ulong phoff = BinaryPrimitives.ReadUInt64LittleEndian(probe.AsSpan(32, 8));
        ushort phentsize = BinaryPrimitives.ReadUInt16LittleEndian(probe.AsSpan(54, 2));
        ushort phnum = BinaryPrimitives.ReadUInt16LittleEndian(probe.AsSpan(56, 2));
        if (phentsize < 56 || phnum == 0 || phnum > 128 || phoff > 0x20000UL) return 0;

        byte[] phBuf = new byte[phentsize * phnum];
        if (phoff + (ulong)phBuf.Length <= (ulong)probe.Length)
            Array.Copy(probe, (int)phoff, phBuf, 0, phBuf.Length);
        else if (!mem.TryReadBytes(mem.ModuleBase + phoff, phBuf))
            return 0;

        ulong minVaddr = ulong.MaxValue;
        for (int i = 0; i < phnum; i++)
        {
            int off = i * phentsize;
            if (BinaryPrimitives.ReadUInt32LittleEndian(phBuf.AsSpan(off, 4)) == ElfPtLoad &&
                BinaryPrimitives.ReadUInt64LittleEndian(phBuf.AsSpan(off + 40, 8)) > 0)
                minVaddr = Math.Min(minVaddr, BinaryPrimitives.ReadUInt64LittleEndian(phBuf.AsSpan(off + 16, 8)));
        }
        if (minVaddr == ulong.MaxValue) minVaddr = 0;

        for (int i = 0; i < phnum; i++)
        {
            int off = i * phentsize;
            if (BinaryPrimitives.ReadUInt32LittleEndian(phBuf.AsSpan(off, 4)) != ElfPtNote) continue;
            ulong noteVaddr = BinaryPrimitives.ReadUInt64LittleEndian(phBuf.AsSpan(off + 16, 8));
            ulong noteSize = BinaryPrimitives.ReadUInt64LittleEndian(phBuf.AsSpan(off + 40, 8));
            if (noteSize < 16 || noteSize > 0x4000 || noteVaddr < minVaddr) continue;

            byte[] noteBuf = new byte[(int)noteSize];
            if (!mem.TryReadBytes(mem.ModuleBase + (noteVaddr - minVaddr), noteBuf)) continue;
            ulong cursor = 0;
            ulong bufLen = (ulong)noteBuf.Length;
            while (cursor + 12UL <= bufLen)
            {
                uint namesz = BinaryPrimitives.ReadUInt32LittleEndian(noteBuf.AsSpan((int)cursor, 4));
                uint descsz = BinaryPrimitives.ReadUInt32LittleEndian(noteBuf.AsSpan((int)cursor + 4, 4));
                uint ntype = BinaryPrimitives.ReadUInt32LittleEndian(noteBuf.AsSpan((int)cursor + 8, 4));
                ulong nameAligned = ((ulong)namesz + 3UL) & ~3UL;
                ulong descAligned = ((ulong)descsz + 3UL) & ~3UL;
                ulong descOff = cursor + 12UL + nameAligned;
                if (descOff > bufLen) break;
                if (ntype == 3u && descsz >= 4u && descsz <= bufLen - descOff)
                {
                    uint acc = 0;
                    int descOffInt = (int)descOff;
                    for (int k = 0; k + 4 <= (int)descsz; k += 4)
                        acc ^= BinaryPrimitives.ReadUInt32LittleEndian(noteBuf.AsSpan(descOffInt + k, 4));
                    if (acc != 0) return acc;
                }
                ulong step = 12UL + nameAligned + descAligned;
                if (step < 12UL || step > bufLen - cursor) break;
                cursor += step;
            }
        }
        return 0;
    }

    static byte[]? ReadMachOHeaderBytes(IMemoryChannel mem, byte[]? initialProbe = null)
    {
        byte[] machHdr = new byte[32];
        if (initialProbe is { Length: >= 32 })
            Array.Copy(initialProbe, machHdr, 32);
        else if (!mem.TryReadBytes(mem.ModuleBase, machHdr))
            return null;

        if (BinaryPrimitives.ReadUInt32LittleEndian(machHdr.AsSpan(0, 4)) != MachO64Magic)
            return null;

        uint sizeofcmds = BinaryPrimitives.ReadUInt32LittleEndian(machHdr.AsSpan(20, 4));
        uint totalNeeded = (uint)Math.Min(0x40000UL, 32UL + sizeofcmds);
        byte[] hdr = new byte[totalNeeded];
        Array.Copy(machHdr, hdr, 32);

        int offset = 32;
        while (offset < hdr.Length)
        {
            int slice = Math.Min(0x1000, hdr.Length - offset);
            if (!mem.TryReadBytes(mem.ModuleBase + (uint)offset, hdr.AsSpan(offset, slice)))
                break;
            offset += slice;
        }
        return hdr;
    }

    static IReadOnlyList<PeSectionInfo> ReadPe32PlusSections(byte[] hdr)
    {
        int lfanew = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(0x3C, 4));
        if (lfanew < 0 || lfanew + 24 > 0x1000) return [];
        if (hdr[lfanew] != (byte)'P' || hdr[lfanew + 1] != (byte)'E') return [];

        ushort sectionCount = BinaryPrimitives.ReadUInt16LittleEndian(hdr.AsSpan(lfanew + 6, 2));
        ushort optSize = BinaryPrimitives.ReadUInt16LittleEndian(hdr.AsSpan(lfanew + 20, 2));
        int sectionTableOff = lfanew + 24 + optSize;

        var list = new List<PeSectionInfo>();
        for (int i = 0; i < sectionCount; i++)
        {
            int entryOff = sectionTableOff + i * 40;
            if (entryOff + 40 > 0x1000) break;

            string name = Encoding.ASCII.GetString(hdr, entryOff, 8).TrimEnd('\0');
            uint vsize = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(entryOff + 8, 4));
            uint va = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(entryOff + 12, 4));
            uint chars = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(entryOff + 36, 4));
            list.Add(new PeSectionInfo(name, va, vsize, chars));
        }
        return list;
    }

    static IReadOnlyList<PeSectionInfo> ReadMachO64Sections(byte[] hdr)
    {
        uint ncmds = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(16, 4));
        uint sizeofcmds = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(20, 4));
        int limit = (int)Math.Min((ulong)hdr.Length, 32UL + sizeofcmds);

        ulong textVmAddr = ulong.MaxValue;
        int cursor = 32;
        for (uint i = 0; i < ncmds && cursor + 8 <= limit; i++)
        {
            uint cmd = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(cursor, 4));
            uint cmdsize = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(cursor + 4, 4));
            if (cmdsize < 8 || cursor + cmdsize > limit) break;
            if (cmd == MachOLcSegment64 && cmdsize >= 72)
            {
                string segName = Encoding.ASCII.GetString(hdr, cursor + 8, 16).TrimEnd('\0');
                if (segName == "__TEXT")
                {
                    textVmAddr = BinaryPrimitives.ReadUInt64LittleEndian(hdr.AsSpan(cursor + 24, 8));
                    break;
                }
            }
            cursor += (int)cmdsize;
        }
        if (textVmAddr == ulong.MaxValue) textVmAddr = 0;

        var list = new List<PeSectionInfo>();
        cursor = 32;
        for (uint i = 0; i < ncmds && cursor + 8 <= limit; i++)
        {
            uint cmd = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(cursor, 4));
            uint cmdsize = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(cursor + 4, 4));
            if (cmdsize < 8 || cursor + cmdsize > limit) break;

            if (cmd == MachOLcSegment64 && cmdsize >= 72)
            {
                string segName = Encoding.ASCII.GetString(hdr, cursor + 8, 16).TrimEnd('\0');
                int initprot = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(cursor + 60, 4));
                uint nsects = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(cursor + 64, 4));
                bool segIsConst = segName == "__DATA_CONST";

                uint peChars = 0;
                if ((initprot & 0x01) != 0) peChars |= 0x40000000u; // READ
                if ((initprot & 0x02) != 0 && !segIsConst) peChars |= 0x80000000u; // WRITE
                if ((initprot & 0x04) != 0) peChars |= 0x20000000u; // EXEC

                int sectOff = cursor + 72;
                for (uint s = 0; s < nsects && sectOff + 80 <= cursor + cmdsize; s++)
                {
                    string sectName = Encoding.ASCII.GetString(hdr, sectOff, 16).TrimEnd('\0');
                    ulong sectAddr = BinaryPrimitives.ReadUInt64LittleEndian(hdr.AsSpan(sectOff + 32, 8));
                    ulong sectSize = BinaryPrimitives.ReadUInt64LittleEndian(hdr.AsSpan(sectOff + 40, 8));

                    if (sectSize > 0 && sectAddr >= textVmAddr && sectAddr - textVmAddr <= uint.MaxValue)
                    {
                        uint rva = (uint)(sectAddr - textVmAddr);
                        uint vsize = sectSize > uint.MaxValue ? uint.MaxValue : (uint)sectSize;
                        uint sectChars = peChars;
                        if (sectName is "__cstring" or "__const")
                            sectChars = 0x40000000u; // Treat const/cstring inside __TEXT/__DATA_CONST as non-exec read-only data
                        else if (sectName == "__gcc_except_tab")
                            sectChars = 0u; // Never treat exception unwind LSDA tables as RTTI/vtable data

                        list.Add(new PeSectionInfo(sectName, rva, vsize, sectChars));
                    }
                    sectOff += 80;
                }
            }
            cursor += (int)cmdsize;
        }
        return list;
    }

    public static uint ReadMachOUuidFingerprint(IMemoryChannel mem)
    {
        if (mem.ModuleBase == 0) return 0;
        byte[]? hdr = ReadMachOHeaderBytes(mem);
        if (hdr is null) return 0;

        uint ncmds = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(16, 4));
        uint sizeofcmds = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(20, 4));
        int limit = (int)Math.Min((ulong)hdr.Length, 32UL + sizeofcmds);
        int cursor = 32;

        for (uint i = 0; i < ncmds && cursor + 8 <= limit; i++)
        {
            uint cmd = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(cursor, 4));
            uint cmdsize = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(cursor + 4, 4));
            if (cmdsize < 8 || cursor + cmdsize > limit) break;
            if (cmd == MachOLcUuid && cmdsize >= 24)
            {
                return BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(cursor + 8, 4))
                     ^ BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(cursor + 12, 4))
                     ^ BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(cursor + 16, 4))
                     ^ BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(cursor + 20, 4));
            }
            cursor += (int)cmdsize;
        }
        return 0;
    }

    public static IReadOnlyList<RttiDescriptorMatch> DiscoverRttiTypeDescriptors(
        IMemoryChannel mem,
        IReadOnlyList<PeSectionInfo> sections,
        IEnumerable<string>? nameFilters = null)
    {
        var filters = nameFilters?.Where(s => !string.IsNullOrWhiteSpace(s)).ToArray() ?? [];
        if (IsItaniumAbiModule(mem))
            return DiscoverItaniumRttiTypeDescriptors(mem, sections, filters);

        var matches = new List<RttiDescriptorMatch>();
        var seenRvas = new HashSet<uint>();
        byte[] prefix = ".?AV"u8.ToArray();

        foreach (var sec in sections.Where(IsReadableDataSection))
        {
            const int chunkSize = 0x40000;
            const int overlap = 256;
            uint remaining = Math.Min(sec.VirtualSize, 0x0400_0000u);
            uint cursor = 0;
            while (cursor < remaining)
            {
                int toRead = (int)Math.Min(chunkSize, remaining - cursor);
                byte[] buf = new byte[toRead];
                ulong addr = mem.ModuleBase + sec.VirtualAddress + cursor;
                if (mem.TryReadBytes(addr, buf))
                {
                    int idx = 0;
                    while (idx <= buf.Length - 6)
                    {
                        int hit = buf.AsSpan(idx).IndexOf(prefix);
                        if (hit < 0) break;
                        int absIdx = idx + hit;
                        int end = absIdx + 4;
                        while (end < buf.Length && buf[end] is >= 32 and <= 126) end++;
                        if (end < buf.Length && buf[end] == 0 && end - absIdx >= 6)
                        {
                            string mangled = Encoding.ASCII.GetString(buf, absIdx, end - absIdx);
                            if (mangled.EndsWith("@@", StringComparison.Ordinal)
                                && (filters.Length == 0 || filters.Any(f => mangled.Contains(f, StringComparison.OrdinalIgnoreCase))))
                            {
                                uint nameRva = sec.VirtualAddress + cursor + (uint)absIdx;
                                uint tdRva = nameRva >= 0x10 ? nameRva - 0x10 : nameRva;
                                if (seenRvas.Add(tdRva))
                                    matches.Add(new RttiDescriptorMatch(mangled, mem.ModuleBase + tdRva, tdRva));
                            }
                        }
                        idx = absIdx + 4;
                    }
                }
                if (toRead < chunkSize || cursor + (uint)toRead >= remaining) break;
                cursor += (uint)(toRead - overlap);
            }
        }
        if (matches.Count > 0)
            return matches;

        return DiscoverItaniumRttiTypeDescriptors(mem, sections, filters);
    }

    static List<RttiDescriptorMatch> DiscoverItaniumRttiTypeDescriptors(
        IMemoryChannel mem,
        IReadOnlyList<PeSectionInfo> sections,
        string[] filters)
    {
        var nameAddrToMangled = new Dictionary<ulong, string>();
        foreach (var sec in sections.Where(s => s.Name != "__gcc_except_tab"
                                                && (s.Name is "__cstring" or "__const" or ".rdata" or ".rodata" or ".rodata.rx" || IsReadOnlyDataSection(s))))
        {
            byte[] data = ReadSectionBytes(mem, sec, 0x0400_0000u);
            int idx = 0;
            while (idx < data.Length)
            {
                while (idx < data.Length && data[idx] == 0) idx++;
                if (idx >= data.Length) break;
                int end = Array.IndexOf(data, (byte)0, idx);
                if (end < 0) break;

                int matchedOffset = -1;
                string? matchedMangled = null;
                int len = end - idx;
                if (len is >= 4 and <= 512 && TryValidateItaniumClassName(data.AsSpan(idx, len), out string fullMangled))
                {
                    matchedOffset = idx;
                    matchedMangled = fullMangled;
                }
                else
                {
                    // If non-null binary bytes precede an aligned/adjacent C-string in __const, probe suffixes at valid Itanium starts
                    int scanFrom = Math.Max(idx + 1, end - 512);
                    for (int p = scanFrom; p <= end - 4; p++)
                    {
                        byte b = data[p];
                        bool candidate = b == (byte)'N'
                            || (b == (byte)'S' && data[p + 1] == (byte)'t')
                            || b is >= (byte)'1' and <= (byte)'9';
                        if (!candidate) continue;
                        if (TryValidateItaniumClassName(data.AsSpan(p, end - p), out string suffixMangled))
                        {
                            matchedOffset = p;
                            matchedMangled = suffixMangled;
                            break;
                        }
                    }
                }

                if (matchedMangled is not null && (filters.Length == 0 || filters.Any(f => matchedMangled.Contains(f, StringComparison.OrdinalIgnoreCase))))
                    nameAddrToMangled[mem.ModuleBase + sec.VirtualAddress + (uint)matchedOffset] = matchedMangled;

                idx = end + 1;
            }
        }

        if (nameAddrToMangled.Count == 0) return [];

        var matches = new List<RttiDescriptorMatch>();
        var seenTi = new HashSet<uint>();
        foreach (var sec in sections.Where(s => s.Name != "__gcc_except_tab" && IsReadableDataSection(s)))
        {
            byte[] data = ReadSectionBytes(mem, sec, 0x0400_0000u);
            for (int off = 8; off + 8 <= data.Length; off += 8)
            {
                ulong namePtr = BinaryPrimitives.ReadUInt64LittleEndian(data.AsSpan(off, 8));
                ulong cleanNamePtr = namePtr & 0x0000_FFFF_FFFF_FFFFUL; // Mask Apple ARM64 non-unique RTTI bit 63 & Android TBI/PAC top bits
                if (!nameAddrToMangled.TryGetValue(cleanNamePtr, out string? mangled)) continue;

                uint tiRva = sec.VirtualAddress + (uint)(off - 8);
                if (seenTi.Add(tiRva))
                    matches.Add(new RttiDescriptorMatch(mangled, mem.ModuleBase + tiRva, tiRva));
            }
        }
        return matches;
    }

    static bool TryValidateItaniumClassName(ReadOnlySpan<byte> bytes, out string mangled)
    {
        mangled = "";
        if (bytes.Length < 4 || bytes.Length > 512) return false;
        int pos = 0;
        if (!TryParseItaniumNameOrSimpleClass(bytes, ref pos, depth: 0) || pos != bytes.Length)
            return false;
        mangled = Encoding.ASCII.GetString(bytes);
        return true;
    }

    static bool TryParseItaniumNameOrSimpleClass(ReadOnlySpan<byte> bytes, ref int pos, int depth)
    {
        if (depth > 16 || pos >= bytes.Length) return false;
        if (bytes[pos] == (byte)'N')
        {
            pos++;
            while (pos < bytes.Length && bytes[pos] is (byte)'r' or (byte)'V' or (byte)'K' or (byte)'O' or (byte)'R')
                pos++;

            int parts = 0;
            while (pos < bytes.Length && bytes[pos] != (byte)'E')
            {
                if (bytes[pos] == (byte)'S')
                {
                    if (!TrySkipItaniumSubstitution(bytes, ref pos)) return false;
                    parts++;
                }
                else if (bytes[pos] == (byte)'I')
                {
                    if (parts == 0 || !TryParseItaniumTemplateArgs(bytes, ref pos, depth + 1)) return false;
                }
                else if (bytes[pos] is >= (byte)'1' and <= (byte)'9')
                {
                    if (!TryReadLengthPrefixedIdent(bytes, ref pos)) return false;
                    parts++;
                }
                else
                {
                    return false;
                }
            }

            if (parts == 0 || pos >= bytes.Length || bytes[pos] != (byte)'E') return false;
            pos++;
            return true;
        }

        if (bytes[pos] == (byte)'S' && pos + 1 < bytes.Length && bytes[pos + 1] == (byte)'t')
        {
            pos += 2;
            if (!TryReadLengthPrefixedIdent(bytes, ref pos)) return false;
            if (pos < bytes.Length && bytes[pos] == (byte)'I')
                return TryParseItaniumTemplateArgs(bytes, ref pos, depth + 1);
            return true;
        }

        if (bytes[pos] is >= (byte)'1' and <= (byte)'9')
        {
            if (!TryReadLengthPrefixedIdent(bytes, ref pos)) return false;
            if (pos < bytes.Length && bytes[pos] == (byte)'I')
                return TryParseItaniumTemplateArgs(bytes, ref pos, depth + 1);
            return true;
        }
        return false;
    }

    static bool TryParseItaniumTemplateArgs(ReadOnlySpan<byte> bytes, ref int pos, int depth)
    {
        if (depth > 16 || pos >= bytes.Length || bytes[pos] != (byte)'I') return false;
        pos++;
        int argCount = 0;
        while (pos < bytes.Length && bytes[pos] != (byte)'E')
        {
            if (!TryParseItaniumTemplateArgType(bytes, ref pos, depth + 1)) return false;
            argCount++;
        }
        if (argCount == 0 || pos >= bytes.Length || bytes[pos] != (byte)'E') return false;
        pos++;
        return true;
    }

    static bool TryParseItaniumTemplateArgType(ReadOnlySpan<byte> bytes, ref int pos, int depth)
    {
        if (depth > 16 || pos >= bytes.Length) return false;

        // Strip pointer/reference/CV-qualifiers
        while (pos < bytes.Length && bytes[pos] is (byte)'P' or (byte)'R' or (byte)'O' or (byte)'K' or (byte)'V' or (byte)'r')
            pos++;
        if (pos >= bytes.Length) return false;

        byte c = bytes[pos];
        if (c is (byte)'N' or (>= (byte)'1' and <= (byte)'9'))
            return TryParseItaniumNameOrSimpleClass(bytes, ref pos, depth + 1);
        if (c == (byte)'S')
        {
            if (pos + 1 < bytes.Length && bytes[pos + 1] == (byte)'t')
            {
                pos += 2;
                if (!TryReadLengthPrefixedIdent(bytes, ref pos)) return false;
                if (pos < bytes.Length && bytes[pos] == (byte)'I')
                    return TryParseItaniumTemplateArgs(bytes, ref pos, depth + 1);
                return true;
            }
            if (!TrySkipItaniumSubstitution(bytes, ref pos)) return false;
            if (pos < bytes.Length && bytes[pos] == (byte)'I')
                return TryParseItaniumTemplateArgs(bytes, ref pos, depth + 1);
            return true;
        }
        if (c == (byte)'J')
        {
            pos++;
            while (pos < bytes.Length && bytes[pos] != (byte)'E')
            {
                if (!TryParseItaniumTemplateArgType(bytes, ref pos, depth + 1)) return false;
            }
            if (pos >= bytes.Length || bytes[pos] != (byte)'E') return false;
            pos++;
            return true;
        }
        if (c == (byte)'L')
        {
            pos++;
            if (pos >= bytes.Length) return false;
            // Literal type + optional negative sign / value terminated by 'E'
            if (!TryParseItaniumTemplateArgType(bytes, ref pos, depth + 1)) return false;
            while (pos < bytes.Length && bytes[pos] != (byte)'E') pos++;
            if (pos >= bytes.Length) return false;
            pos++;
            return true;
        }
        if (c == (byte)'D')
        {
            if (pos + 1 >= bytes.Length) return false;
            byte d2 = bytes[pos + 1];
            if (d2 is (byte)'n' or (byte)'s' or (byte)'i' or (byte)'u' or (byte)'a' or (byte)'c'
                or (byte)'d' or (byte)'e' or (byte)'f' or (byte)'g' or (byte)'h' or (byte)'o')
            {
                pos += 2;
                return true;
            }
            return false;
        }
        // Standard Itanium builtin type single-letter codes
        if (c is (byte)'v' or (byte)'w' or (byte)'b' or (byte)'c' or (byte)'a' or (byte)'h'
            or (byte)'s' or (byte)'t' or (byte)'i' or (byte)'j' or (byte)'l' or (byte)'m'
            or (byte)'x' or (byte)'y' or (byte)'n' or (byte)'o' or (byte)'f' or (byte)'d'
            or (byte)'e' or (byte)'g' or (byte)'z')
        {
            pos++;
            return true;
        }
        return false;
    }

    static bool TrySkipItaniumSubstitution(ReadOnlySpan<byte> bytes, ref int pos)
    {
        if (pos + 1 >= bytes.Length || bytes[pos] != (byte)'S') return false;
        pos++;
        byte next = bytes[pos];
        if (next == (byte)'_')
        {
            pos++;
            return true;
        }
        if (next is (byte)'t' or (byte)'a' or (byte)'b' or (byte)'s' or (byte)'i' or (byte)'o' or (byte)'d')
        {
            pos++;
            return true;
        }
        while (pos < bytes.Length && ((bytes[pos] is >= (byte)'0' and <= (byte)'9') || (bytes[pos] is >= (byte)'A' and <= (byte)'Z')))
            pos++;
        if (pos >= bytes.Length || bytes[pos] != (byte)'_') return false;
        pos++;
        return true;
    }

    static bool TryReadLengthPrefixedIdent(ReadOnlySpan<byte> bytes, ref int pos)
    {
        if (!TryReadRawLengthPrefixedToken(bytes, ref pos)) return false;
        // Consume optional Apple Clang / libc++ ABI tags (B<len><tag>)
        while (pos < bytes.Length && bytes[pos] == (byte)'B')
        {
            pos++;
            if (!TryReadRawLengthPrefixedToken(bytes, ref pos)) return false;
        }
        return true;
    }

    static bool TryReadRawLengthPrefixedToken(ReadOnlySpan<byte> bytes, ref int pos)
    {
        if (pos >= bytes.Length || bytes[pos] is < (byte)'1' or > (byte)'9') return false;
        int segLen = 0;
        while (pos < bytes.Length && bytes[pos] is >= (byte)'0' and <= (byte)'9')
        {
            segLen = segLen * 10 + (bytes[pos] - '0');
            if (segLen > bytes.Length) return false;
            pos++;
        }
        if (segLen <= 0 || pos + segLen > bytes.Length) return false;
        byte first = bytes[pos];
        if (!((first is >= (byte)'A' and <= (byte)'Z') || (first is >= (byte)'a' and <= (byte)'z') || first == (byte)'_'))
            return false;
        for (int i = 1; i < segLen; i++)
        {
            byte c = bytes[pos + i];
            bool ok = (c is >= (byte)'A' and <= (byte)'Z')
                   || (c is >= (byte)'a' and <= (byte)'z')
                   || (c is >= (byte)'0' and <= (byte)'9')
                   || c == (byte)'_';
            if (!ok) return false;
        }
        pos += segLen;
        return true;
    }

    /// <summary>
    /// Resolves vtable addresses for either MSVC x64 RTTI (CompleteObjectLocator) or Itanium C++ ABI RTTI (macOS Clang).
    /// </summary>
    public static IReadOnlyList<VtableResolutionMatch> ResolveVtablesFromRtti(
        IMemoryChannel mem,
        IReadOnlyList<PeSectionInfo> sections,
        IReadOnlyList<RttiDescriptorMatch> descriptors)
    {
        if (descriptors.Count == 0) return [];
        if (!descriptors[0].MangledName.StartsWith(".?AV", StringComparison.Ordinal))
            return ResolveItaniumVtables(mem, sections, descriptors);

        var tdByRva = descriptors.GroupBy(d => d.DescriptorRva).ToDictionary(g => g.Key, g => g.First());
        var colToDesc = new Dictionary<ulong, (RttiDescriptorMatch Desc, uint SubOff)>();

        foreach (var sec in sections.Where(IsReadableDataSection))
        {
            byte[] data = ReadSectionBytes(mem, sec, 0x0400_0000u);
            for (int off = 0; off + 24 <= data.Length; off += 4)
            {
                uint sig = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(off, 4));
                if (sig != 1) continue;

                uint tdRva = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(off + 12, 4));
                if (!tdByRva.TryGetValue(tdRva, out var desc)) continue;

                uint colRva = sec.VirtualAddress + (uint)off;
                uint selfRva = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(off + 20, 4));
                if (selfRva == colRva)
                {
                    uint subOff = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(off + 4, 4));
                    colToDesc[mem.ModuleBase + colRva] = (desc, subOff);
                }
            }
        }

        if (colToDesc.Count == 0) return [];

        var results = new List<VtableResolutionMatch>();
        foreach (var sec in sections.Where(IsReadableDataSection))
        {
            byte[] data = ReadSectionBytes(mem, sec, 0x0400_0000u);
            for (int off = 0; off + 16 <= data.Length; off += 8)
            {
                ulong ptr = BinaryPrimitives.ReadUInt64LittleEndian(data.AsSpan(off, 8));
                if (colToDesc.TryGetValue(ptr, out var entry))
                {
                    uint vtableRva = sec.VirtualAddress + (uint)off + 8;
                    results.Add(new VtableResolutionMatch(entry.Desc.MangledName, ptr, mem.ModuleBase + vtableRva, vtableRva, entry.SubOff));
                }
            }
        }
        return results;
    }

    static List<VtableResolutionMatch> ResolveItaniumVtables(
        IMemoryChannel mem,
        IReadOnlyList<PeSectionInfo> sections,
        IReadOnlyList<RttiDescriptorMatch> descriptors)
    {
        var tdByAddr = descriptors.GroupBy(d => d.DescriptorAddress).ToDictionary(g => g.Key, g => g.First());
        var execRanges = sections
            .Where(s => (s.Characteristics & 0x20000000u) != 0)
            .Select(s => (Start: mem.ModuleBase + s.VirtualAddress, End: mem.ModuleBase + s.VirtualAddress + s.VirtualSize))
            .ToArray();

        static bool IsCodePtr(ulong ptr, (ulong Start, ulong End)[] ranges)
        {
            if (ptr == 0 || ranges.Length == 0) return true;
            ulong stripped = ptr & 0x0000_FFFF_FFFF_FFFFUL; // Strip upper PAC/TBI bits on ARM64e if present
            foreach (var (start, end) in ranges)
            {
                if ((ptr >= start && ptr < end) || (stripped >= start && stripped < end))
                    return true;
            }
            return false;
        }

        var results = new List<VtableResolutionMatch>();
        foreach (var sec in sections.Where(s => s.Name != "__gcc_except_tab" && IsReadableDataSection(s)))
        {
            byte[] data = ReadSectionBytes(mem, sec, 0x0400_0000u);
            for (int off = 8; off + 16 <= data.Length; off += 8)
            {
                ulong tiPtr = BinaryPrimitives.ReadUInt64LittleEndian(data.AsSpan(off, 8)) & 0x0000_FFFF_FFFF_FFFFUL;
                if (!tdByAddr.TryGetValue(tiPtr, out var desc)) continue;

                long offsetToTop = BinaryPrimitives.ReadInt64LittleEndian(data.AsSpan(off - 8, 8));
                if (offsetToTop > 0 || offsetToTop < -0x10000) continue;

                ulong slot0 = BinaryPrimitives.ReadUInt64LittleEndian(data.AsSpan(off + 8, 8));
                if (!IsCodePtr(slot0, execRanges)) continue;

                uint vtableRva = sec.VirtualAddress + (uint)off + 8;
                results.Add(new VtableResolutionMatch(desc.MangledName, tiPtr, mem.ModuleBase + vtableRva, vtableRva, (uint)(-offsetToTop)));
            }
        }
        return results;
    }

    /// <summary>
    /// Scans writable data for static pointer slots holding vector { begin, end } arrays of heap object pointers whose first QWORD is a resolved vtable.
    /// </summary>
    public static IReadOnlyList<StaticVectorRootMatch> DiscoverStaticPointerVectors(
        IMemoryChannel mem,
        IReadOnlyList<PeSectionInfo> sections,
        IReadOnlySet<ulong> targetVtables,
        int minElements = 1)
    {
        if (targetVtables.Count == 0) return [];
        bool isItanium = IsItaniumAbiModule(mem);
        static ulong CleanPtr(ulong p, bool strip) => strip ? (p & 0x0000_FFFF_FFFF_FFFFUL) : p;
        var matches = new List<StaticVectorRootMatch>();
        Span<byte> vecHdr = stackalloc byte[16];

        foreach (var sec in sections.Where(IsWritableDataSection))
        {
            byte[] data = ReadSectionBytes(mem, sec, 0x0400_0000u);
            for (int off = 0; off + 8 <= data.Length; off += 8)
            {
                ulong vecPtr = CleanPtr(BinaryPrimitives.ReadUInt64LittleEndian(data.AsSpan(off, 8)), isItanium);
                if (vecPtr < 0x10000 || !mem.TryReadBytes(vecPtr, vecHdr)) continue;

                ulong begin = CleanPtr(BinaryPrimitives.ReadUInt64LittleEndian(vecHdr[..8]), isItanium);
                ulong end = CleanPtr(BinaryPrimitives.ReadUInt64LittleEndian(vecHdr[8..16]), isItanium);
                if (begin < 0x10000 || end <= begin || end - begin > 8UL * 200_000UL || (end - begin) % 8 != 0)
                    continue;

                int count = (int)((end - begin) / 8UL);
                if (count < minElements) continue;

                ulong firstObj = CleanPtr(mem.ReadUInt64(begin), isItanium);
                if (firstObj < 0x10000) continue;
                ulong objVtable = CleanPtr(mem.ReadUInt64(firstObj), isItanium);
                if (targetVtables.Contains(objVtable))
                {
                    uint vtableRva = objVtable >= mem.ModuleBase ? (uint)(objVtable - mem.ModuleBase) : 0;
                    matches.Add(new StaticVectorRootMatch(sec.VirtualAddress + (uint)off, count, vtableRva));
                }
            }
        }
        return matches;
    }

    internal static byte[] ReadSectionBytes(IMemoryChannel mem, PeSectionInfo sec, uint maxBytes)
    {
        int len = (int)Math.Min(sec.VirtualSize, maxBytes);
        if (len <= 0) return [];
        byte[] buf = new byte[len];
        int chunk = 0x40000;
        for (int cursor = 0; cursor < len; cursor += chunk)
        {
            int slice = Math.Min(chunk, len - cursor);
            if (!mem.TryReadBytes(mem.ModuleBase + sec.VirtualAddress + (uint)cursor, buf.AsSpan(cursor, slice)))
            {
                // Fall back to 4KB page slices so one unmapped/guard page never discards an entire 256KB block.
                for (int pOff = 0; pOff < slice; pOff += 0x1000)
                {
                    int pSlice = Math.Min(0x1000, slice - pOff);
                    mem.TryReadBytes(mem.ModuleBase + sec.VirtualAddress + (uint)(cursor + pOff), buf.AsSpan(cursor + pOff, pSlice));
                }
            }
        }
        return buf;
    }

    public static void ExportUserProfileTemplate(string? destinationPath = null)
    {
        string target = destinationPath ?? UserProfilePath;
        if (Path.GetDirectoryName(target) is { Length: > 0 } dir) Directory.CreateDirectory(dir);
        var asm = Assembly.GetExecutingAssembly();
        using var stream = asm.GetManifestResourceStream("ShinryoOrigin.Core.data.profile-schema.example.json")
            ?? throw new FileNotFoundException("Clean-room schema template missing.");
        using var reader = new StreamReader(stream);
        File.WriteAllText(target, reader.ReadToEnd(), Encoding.UTF8);
    }
}

public static class Fm27AutoCalibrator
{
    static readonly string[] CalibrationKeywords =
    [
        "PLAYER", "PERSON", "CLUB", "TEAM", "NATION", "COMP", "STADIUM", "STAFF", "CONTRACT", "FINANCE", "HUMAN", "DATABASE_TABLE", "TACTIC", "FIXTURE"
    ];

    public static CalibrationReport CalibrateFromChannel(IMemoryChannel mem, CalibrationAnchors? anchors = null)
    {
        var sections = Fm27RuntimeScanner.ReadPeSections(mem);
        var descriptors = Fm27RuntimeScanner.DiscoverRttiTypeDescriptors(mem, sections, CalibrationKeywords);
        var vtables = Fm27RuntimeScanner.ResolveVtablesFromRtti(mem, sections, descriptors);

        var targetSet = vtables.Select(v => v.VtableAddress).ToHashSet();
        var staticVectors = Fm27RuntimeScanner.DiscoverStaticPointerVectors(mem, sections, targetSet);

        var dateCandidates = DiscoverDateCandidates(mem, sections, anchors?.KnownGameDate);

        string profileJson = BuildCompleteProfileJson(mem, sections, vtables, staticVectors, dateCandidates, anchors?.KnownGameDate);
        return new CalibrationReport(
            mem.ModuleName, mem.PeTimestamp, mem.ModuleSize,
            sections, descriptors, vtables, staticVectors, dateCandidates, profileJson);
    }

    /// <summary>Runs clean-room runtime auto-calibration and persists the discovered build profile to AppData when live tables are found.</summary>
    public static (Fm27BuildCatalog Catalog, Fm27BuildProfile Profile, CalibrationReport Report) AutoCalibrateAndSave(
        IMemoryChannel mem,
        CalibrationAnchors? anchors = null,
        string? savePath = null)
    {
        var report = CalibrateFromChannel(mem, anchors);
        var catalog = Fm27BuildCatalog.Parse(report.GeneratedProfileJson);
        var profile = catalog.Match(mem.PeTimestamp, mem.ModuleSize)
            ?? catalog.LatestSteamOrDefault()
            ?? throw new InvalidOperationException("Calibration produced no build entry.");

        bool hasCompleteLiveAbi = profile.PersonTableRva != 0 && catalog.Abi.PlayerCa > 0 && catalog.Abi.PlayerAttributeOffsets.Count >= 50;
        if (hasCompleteLiveAbi || profile.PlayerListRva != 0)
        {
            string target = savePath ?? Fm27RuntimeScanner.ResolveProfilePath(mem);
            string mergedJson = MergeProfileJsonIfPresent(target, report.GeneratedProfileJson, mem.PeTimestamp, mem.ModuleSize);
            OriginPaths.WriteTextAtomic(target, mergedJson, Encoding.UTF8);
            catalog = Fm27BuildCatalog.Parse(mergedJson);
            profile = catalog.Match(mem.PeTimestamp, mem.ModuleSize) ?? profile;
        }

        return (catalog, profile, report);
    }

    public static string MergeProfileJsonIfPresent(string targetPath, string generatedJson, uint currentPe, uint currentSize = 0)
    {
        try
        {
            if (!File.Exists(targetPath)) return generatedJson;
            var existingRoot = JsonNode.Parse(File.ReadAllText(targetPath, Encoding.UTF8))?.AsObject();
            var genRoot = JsonNode.Parse(generatedJson)?.AsObject();
            if (existingRoot is null || genRoot is null) return generatedJson;

            // Preserve any custom/manual win64Abi overrides (including keys absent from default schema such as nation.youthRating)
            if (existingRoot["win64Abi"] is JsonObject exAbi && genRoot["win64Abi"] is JsonObject genAbi)
                MergeCustomNonZeroAbi(exAbi, genAbi);

            // Preserve other builds while upserting the current (PE, ImageSize) build
            if (existingRoot["builds"] is JsonArray exBuilds && genRoot["builds"] is JsonArray genBuilds && genBuilds.Count > 0)
            {
                var mergedBuilds = new JsonArray();
                foreach (var b in exBuilds.OfType<JsonObject>())
                {
                    string peStr = b["peTimestamp"]?.GetValue<string>() ?? "";
                    string szStr = b["imageSize"]?.GetValue<string>() ?? "";
                    bool samePe = Fm27BuildCatalog.TryParseHex(peStr, out uint pe) && pe == currentPe;
                    bool sameSize = currentSize == 0 || !Fm27BuildCatalog.TryParseHex(szStr, out uint sz) || sz == 0 || sz == currentSize;
                    bool shouldReplace = (currentPe != 0 && samePe) || (samePe && sameSize);
                    if (!shouldReplace)
                        mergedBuilds.Add((JsonNode)b.DeepClone());
                }
                foreach (var gb in genBuilds.OfType<JsonObject>())
                    mergedBuilds.Add((JsonNode)gb.DeepClone());
                genRoot["builds"] = mergedBuilds;
            }
            return genRoot.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
        }
        catch
        {
            return generatedJson;
        }
    }

    static void MergeCustomNonZeroAbi(JsonObject existing, JsonObject generated)
    {
        foreach (var kv in existing)
        {
            if (kv.Value is JsonObject exSub && generated[kv.Key] is JsonObject genSub)
            {
                MergeCustomNonZeroAbi(exSub, genSub);
            }
            else if (kv.Value is JsonObject exSubMissing && generated[kv.Key] is null)
            {
                generated[kv.Key] = exSubMissing.DeepClone();
            }
            else if (kv.Value is JsonValue val)
            {
                string s = val.ToString();
                string gs = generated[kv.Key] is JsonValue gVal ? gVal.ToString() : "";
                if ((gs is "0x0" or "0" or "") && s is not ("0x0" or "0" or ""))
                    generated[kv.Key] = kv.Value.DeepClone();
            }
        }
    }

    static List<uint> DiscoverDateCandidates(IMemoryChannel mem, IReadOnlyList<PeSectionInfo> sections, DateOnly? knownDate)
    {
        var dateCandidates = new List<uint>();
        if (knownDate is not { } d) return dateCandidates;

        bool isItanium = Fm27RuntimeScanner.IsItaniumAbiModule(mem);
        var directHits = new List<uint>();
        var pointerHits = new List<uint>();
        uint encoded = SiBinaryCodec.EncodePackedDate(d);
        byte[] fullProbe = new byte[0x900];
        byte[] smallProbe = new byte[0x100];
        foreach (var sec in sections.Where(Fm27RuntimeScanner.IsWritableDataSection))
        {
            byte[] buf = Fm27RuntimeScanner.ReadSectionBytes(mem, sec, 0x0400_0000u);
            for (int off = 0; off + 4 <= buf.Length; off += 4)
            {
                if (BinaryPrimitives.ReadUInt32LittleEndian(buf.AsSpan(off, 4)) == encoded)
                    directHits.Add(sec.VirtualAddress + (uint)off);
            }

            for (int off = 0; off + 8 <= buf.Length; off += 8)
            {
                ulong ptr = CleanCalPtr(BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(off, 8)), isItanium);
                if (ptr < 0x10000 || ptr > 0x7FFF_FFFF_FFFFUL) continue;
                Span<byte> activeProbe = mem.TryReadBytes(ptr, fullProbe)
                    ? fullProbe
                    : (mem.TryReadBytes(ptr, smallProbe) ? smallProbe : Span<byte>.Empty);
                if (activeProbe.IsEmpty) continue;
                for (int pOff = 0; pOff + 4 <= activeProbe.Length; pOff += 4)
                {
                    if (BinaryPrimitives.ReadUInt32LittleEndian(activeProbe.Slice(pOff, 4)) == encoded)
                    {
                        pointerHits.Add(sec.VirtualAddress + (uint)off);
                        break;
                    }
                }
            }
        }
        dateCandidates.AddRange(directHits);
        foreach (uint rva in pointerHits)
            if (!dateCandidates.Contains(rva)) dateCandidates.Add(rva);
        return dateCandidates;
    }

    static string BuildCompleteProfileJson(
        IMemoryChannel mem,
        IReadOnlyList<PeSectionInfo> sections,
        IReadOnlyList<VtableResolutionMatch> vtables,
        IReadOnlyList<StaticVectorRootMatch> staticVectors,
        IReadOnlyList<uint> dateCandidates,
        DateOnly? knownGameDate = null)
    {
        string asmJson;
        var asm = Assembly.GetExecutingAssembly();
        using (var s = asm.GetManifestResourceStream("ShinryoOrigin.Core.data.profile-schema.example.json")!)
        using (var r = new StreamReader(s))
            asmJson = r.ReadToEnd();

        var root = JsonNode.Parse(asmJson)!.AsObject();
        var win64 = root["win64Abi"]!.AsObject();

        static string ItaniumToken(string ident) => $"{ident.Length}{ident}";

        static bool MatchesClass(string mangled, string msvcExact, string className, string? ns = null)
        {
            if (mangled.StartsWith(".?AV", StringComparison.Ordinal))
                return mangled.Equals(msvcExact, StringComparison.Ordinal);

            string tok = ItaniumToken(className);
            if (mangled.Equals(tok, StringComparison.Ordinal)) return true;
            if (!string.IsNullOrEmpty(ns))
                return mangled.Equals($"N{ItaniumToken(ns)}{tok}E", StringComparison.Ordinal);
            return mangled.EndsWith($"{tok}E", StringComparison.Ordinal)
                && !mangled.Contains("DATABASE_TABLE", StringComparison.Ordinal);
        }

        static bool MatchesDatabaseTable(string mangled, string msvcExact, string elemClass)
        {
            if (mangled.StartsWith(".?AV", StringComparison.Ordinal))
                return mangled.Equals(msvcExact, StringComparison.Ordinal) || mangled.Contains(msvcExact, StringComparison.Ordinal);

            string? rest = mangled.StartsWith("N2db14DATABASE_TABLEI", StringComparison.Ordinal)
                ? mangled["N2db14DATABASE_TABLEI".Length..]
                : mangled.StartsWith("14DATABASE_TABLEI", StringComparison.Ordinal)
                    ? mangled["14DATABASE_TABLEI".Length..]
                    : null;
            if (rest is null) return false;

            string tok = ItaniumToken(elemClass);
            return rest.StartsWith($"NS_{tok}E", StringComparison.Ordinal)
                || rest.StartsWith($"N2db{tok}E", StringComparison.Ordinal)
                || rest.StartsWith($"{tok}E", StringComparison.Ordinal)
                || rest.StartsWith($"{tok}I", StringComparison.Ordinal);
        }

        VtableResolutionMatch? FindPrimaryClass(string msvcExact, string className, string? ns = null) =>
            vtables.FirstOrDefault(v => v.SubobjectOffset == 0 && MatchesClass(v.MangledName, msvcExact, className, ns))
            ?? vtables.FirstOrDefault(v => MatchesClass(v.MangledName, msvcExact, className, ns));

        VtableResolutionMatch? FindTableClass(string msvcExact, string elemClass) =>
            vtables.FirstOrDefault(v => v.SubobjectOffset == 0 && MatchesDatabaseTable(v.MangledName, msvcExact, elemClass))
            ?? vtables.FirstOrDefault(v => MatchesDatabaseTable(v.MangledName, msvcExact, elemClass));

        var personTblVt = FindTableClass(".?AV?$DATABASE_TABLE@VPERSON@db@@@db@@", "PERSON");
        var clubTblVt = FindTableClass(".?AV?$DATABASE_TABLE@VCLUB@db@@@db@@", "CLUB");
        var compTblVt = FindTableClass(".?AV?$DATABASE_TABLE@VCOMP@db@@@db@@", "COMP");
        var nationTblVt = FindTableClass(".?AV?$DATABASE_TABLE@VNATION@db@@@db@@", "NATION");
        var stadiumTblVt = FindTableClass(".?AV?$DATABASE_TABLE@VSTADIUM@db@@@db@@", "STADIUM");
        var teamTblVt = FindTableClass(".?AV?$DATABASE_TABLE@VTEAM_BASE@db@@@db@@", "TEAM_BASE");
        var tacticsMgrVt = FindPrimaryClass(".?AVTACTICS_MANAGER@@", "TACTICS_MANAGER");
        var preparedTacticsVt = FindPrimaryClass(".?AVPREPARED_TACTICS_CREATOR_ARRAY@simatch@@", "PREPARED_TACTICS_CREATOR_ARRAY", "simatch");
        var playFixtureMgrVt = FindPrimaryClass(".?AVPLAY_FIXTURE_MANAGER@@", "PLAY_FIXTURE_MANAGER");
        var fixtureVt = FindPrimaryClass(".?AVFIXTURE@sicomps@@", "FIXTURE", "sicomps");

        var tableVts = new Dictionary<ulong, string>();
        if (personTblVt is not null) tableVts[personTblVt.VtableAddress] = "PERSON";
        if (clubTblVt is not null) tableVts[clubTblVt.VtableAddress] = "CLUB";
        if (compTblVt is not null) tableVts[compTblVt.VtableAddress] = "COMP";
        if (nationTblVt is not null) tableVts[nationTblVt.VtableAddress] = "NATION";
        if (stadiumTblVt is not null) tableVts[stadiumTblVt.VtableAddress] = "STADIUM";
        if (teamTblVt is not null) tableVts[teamTblVt.VtableAddress] = "TEAM";
        if (tacticsMgrVt is not null) tableVts[tacticsMgrVt.VtableAddress] = "TACTICS_MANAGER";
        if (playFixtureMgrVt is not null) tableVts[playFixtureMgrVt.VtableAddress] = "PLAY_FIXTURE_MANAGER";

        var discoveredTables = DiscoverDatabaseTables(mem, sections, tableVts);

        var allPlayerCands = vtables.Where(v => MatchesClass(v.MangledName, ".?AVACTUAL_PLAYER@db@@", "ACTUAL_PLAYER", "db") && v.SubobjectOffset > 0).OrderBy(v => v.SubobjectOffset).ToArray();
        var allPnpCands = vtables.Where(v => MatchesClass(v.MangledName, ".?AVACTUAL_PLAYER_AND_NON_PLAYER@db@@", "ACTUAL_PLAYER_AND_NON_PLAYER", "db") && v.SubobjectOffset > 0).OrderBy(v => v.SubobjectOffset).ToArray();
        var allNpCands = vtables.Where(v => MatchesClass(v.MangledName, ".?AVACTUAL_NON_PLAYER@db@@", "ACTUAL_NON_PLAYER", "db") && v.SubobjectOffset > 0).OrderBy(v => v.SubobjectOffset).ToArray();
        var allHumanCands = vtables.Where(v => MatchesClass(v.MangledName, ".?AVHUMAN_NON_PLAYER@db@@", "HUMAN_NON_PLAYER", "db") && v.SubobjectOffset > 0).OrderBy(v => v.SubobjectOffset).ToArray();

        VtableResolutionMatch? actualPlayerVt = allPlayerCands.FirstOrDefault();
        VtableResolutionMatch? playerNonPlayerVt = allPnpCands.FirstOrDefault();
        VtableResolutionMatch? actualNonPlayerVt = allNpCands.FirstOrDefault();
        VtableResolutionMatch? humanVt = allHumanCands.FirstOrDefault();

        var clubVt = FindPrimaryClass(".?AVCLUB@db@@", "CLUB", "db");
        var teamVt = FindPrimaryClass(".?AVTEAM@db@@", "TEAM", "db");
        var nationVt = FindPrimaryClass(".?AVNATION@db@@", "NATION", "db");
        var compVt = FindPrimaryClass(".?AVCOMP@db@@", "COMP", "db");
        var stadiumVt = FindPrimaryClass(".?AVSTADIUM@db@@", "STADIUM", "db");
        var contractVt = FindPrimaryClass(".?AVFULL_CONTRACT@db@@", "FULL_CONTRACT", "db");
        var financeVt = FindPrimaryClass(".?AVCLUB_FINANCE@db@@", "CLUB_FINANCE", "db");
        var financeBaseVt = FindPrimaryClass(".?AVCLUB_FINANCE_BASE@db@@", "CLUB_FINANCE_BASE", "db");

        uint directDateRva = 0;
        uint vecOffVal = 0x80;
        if (discoveredTables.TryGetValue("PERSON", out var personTblInfo) && allPlayerCands.Length > 0)
        {
            var expectedPersonVts = allPlayerCands.Concat(allPnpCands).Concat(allNpCands).Select(v => v.VtableAddress).ToHashSet();
            uint tblVecOff = ProbeVectorOffsetInTable(mem, personTblInfo.TableInstanceAddr, expectedPersonVts);
            if (tblVecOff > 0)
            {
                vecOffVal = tblVecOff;
                var observedVts = CollectSampleElementVtables(mem, personTblInfo.TableInstanceAddr, tblVecOff, 10000);
                actualPlayerVt = allPlayerCands.FirstOrDefault(v => observedVts.Contains(v.VtableAddress)) ?? actualPlayerVt;
                playerNonPlayerVt = allPnpCands.FirstOrDefault(v => observedVts.Contains(v.VtableAddress)) ?? playerNonPlayerVt;
                actualNonPlayerVt = allNpCands.FirstOrDefault(v => observedVts.Contains(v.VtableAddress)) ?? actualNonPlayerVt;
                humanVt = allHumanCands.FirstOrDefault(v => observedVts.Contains(v.VtableAddress)) ?? humanVt;

                if (actualPlayerVt is { SubobjectOffset: > 0 })
                {
                    directDateRva = ProbeAndPopulateWin64Abi(
                        mem, sections, win64, discoveredTables, tblVecOff,
                        actualPlayerVt, actualNonPlayerVt, clubVt, teamVt, nationVt, compVt, stadiumVt, contractVt, financeVt, financeBaseVt, knownGameDate);
                }
            }
        }

        if (directDateRva == 0 && dateCandidates.Count > 0 && knownGameDate is { } kDate)
        {
            Span<byte> dBuf = stackalloc byte[4];
            if (mem.TryReadBytes(mem.ModuleBase + dateCandidates[0], dBuf)
                && SiBinaryCodec.TryDecodePackedDate(BinaryPrimitives.ReadUInt32LittleEndian(dBuf), out var decoded)
                && decoded == kDate)
            {
                directDateRva = dateCandidates[0];
            }
        }

        var vtableArr = new JsonArray();
        var subOffObj = new JsonObject();
        var playerVtsToRecord = new[] { actualPlayerVt, playerNonPlayerVt }
            .Where(v => v is not null)
            .Cast<VtableResolutionMatch>()
            .ToArray();
        if (playerVtsToRecord.Length == 0)
        {
            playerVtsToRecord = vtables
                .Where(x => x.MangledName.Contains("PLAYER", StringComparison.OrdinalIgnoreCase)
                            && !x.MangledName.Contains("NON_PLAYER")
                            && !x.MangledName.Contains("TABLE"))
                .Take(4)
                .ToArray();
        }
        foreach (var v in playerVtsToRecord)
        {
            vtableArr.Add((JsonNode)JsonValue.Create($"0x{v.VtableRva:X}")!);
            if (v.SubobjectOffset > 0)
                subOffObj[$"0x{v.VtableRva:X}"] = $"0x{v.SubobjectOffset:X}";
        }

        var primaryVec = staticVectors.OrderByDescending(v => v.ElementCount).FirstOrDefault();
        var buildObj = new JsonObject
        {
            ["build"] = $"calibrated-{DateTime.UtcNow:yyyyMMdd}",
            ["store"] = "Local",
            ["moduleName"] = mem.ModuleName,
            ["peTimestamp"] = $"0x{mem.PeTimestamp:X}",
            ["imageSize"] = $"0x{mem.ModuleSize:X}",
            ["gameDateRva"] = dateCandidates.Count > 0 ? $"0x{dateCandidates[0]:X}" : "0x0",
            ["directGameDateRva"] = $"0x{directDateRva:X}",
            ["playerListRva"] = primaryVec is not null ? $"0x{primaryVec.RootRva:X}" : "0x0",
            ["playerListBegin"] = "0x0",
            ["playerListEnd"] = "0x8",
            ["playerVtables"] = vtableArr,
            ["playerSubobjectOffsets"] = subOffObj,
            ["personTableRva"] = $"0x{(discoveredTables.TryGetValue("PERSON", out var pt) ? pt.RootRva : 0u):X}",
            ["clubTableRva"] = $"0x{(discoveredTables.TryGetValue("CLUB", out var ct) ? ct.RootRva : 0u):X}",
            ["compTableRva"] = $"0x{(discoveredTables.TryGetValue("COMP", out var cpt) ? cpt.RootRva : 0u):X}",
            ["nationTableRva"] = $"0x{(discoveredTables.TryGetValue("NATION", out var nt) ? nt.RootRva : 0u):X}",
            ["stadiumTableRva"] = $"0x{(discoveredTables.TryGetValue("STADIUM", out var st) ? st.RootRva : 0u):X}",
            ["teamTableRva"] = $"0x{(discoveredTables.TryGetValue("TEAM", out var tt) ? tt.RootRva : 0u):X}",
            ["tableVectorPtrOffset"] = $"0x{vecOffVal:X}",
            ["nonPlayerVtableRva"] = $"0x{(actualNonPlayerVt?.VtableRva ?? 0u):X}",
            ["nonPlayerSubobjectOffset"] = $"0x{(actualNonPlayerVt?.SubobjectOffset ?? 0u):X}",
            ["humanVtableRva"] = $"0x{(humanVt?.VtableRva ?? 0u):X}",
            ["clubVtableRva"] = $"0x{(clubVt?.VtableRva ?? 0u):X}",
            ["clubFinanceVtableRva"] = $"0x{(financeVt?.VtableRva ?? 0u):X}",
            ["teamVtableRva"] = $"0x{(teamVt?.VtableRva ?? 0u):X}",
            ["nationVtableRva"] = $"0x{(nationVt?.VtableRva ?? 0u):X}",
            ["compVtableRva"] = $"0x{(compVt?.VtableRva ?? 0u):X}",
            ["stadiumVtableRva"] = $"0x{(stadiumVt?.VtableRva ?? 0u):X}",
            ["contractVtableRva"] = $"0x{(contractVt?.VtableRva ?? 0u):X}",
            ["tacticsManagerRva"] = $"0x{(discoveredTables.TryGetValue("TACTICS_MANAGER", out var tmt) ? tmt.RootRva : 0u):X}",
            ["preparedTacticsVtableRva"] = $"0x{(preparedTacticsVt?.VtableRva ?? 0u):X}",
            ["playFixtureManagerRva"] = $"0x{(discoveredTables.TryGetValue("PLAY_FIXTURE_MANAGER", out var pft) ? pft.RootRva : 0u):X}",
            ["fixtureVtableRva"] = $"0x{(fixtureVt?.VtableRva ?? 0u):X}",
        };
        root["builds"] = new JsonArray { (JsonNode)buildObj };
        return root.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
    }

    static ulong CleanCalPtr(ulong ptr, bool isItanium) =>
        isItanium ? (ptr & 0x0000_FFFF_FFFF_FFFFUL) : ptr;

    static bool IsValidCalPtr(ulong ptr, bool isItanium) =>
        ptr >= (isItanium ? 0x10000UL : 0x1_0000_0000UL) && ptr <= 0x7FFF_FFFF_FFFFUL;

    static Dictionary<string, (uint RootRva, ulong TableInstanceAddr)> DiscoverDatabaseTables(
        IMemoryChannel mem,
        IReadOnlyList<PeSectionInfo> sections,
        Dictionary<ulong, string> tableVtables)
    {
        var found = new Dictionary<string, (uint RootRva, ulong TableInstanceAddr)>(StringComparer.Ordinal);
        if (tableVtables.Count == 0) return found;
        bool isItanium = Fm27RuntimeScanner.IsItaniumAbiModule(mem);

        foreach (var sec in sections.Where(Fm27RuntimeScanner.IsWritableDataSection))
        {
            byte[] buf = Fm27RuntimeScanner.ReadSectionBytes(mem, sec, 0x0400_0000u);
            for (int off = 0; off + 8 <= buf.Length; off += 8)
            {
                ulong ptr = CleanCalPtr(BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(off, 8)), isItanium);
                if (!IsValidCalPtr(ptr, isItanium)) continue;
                ulong vt = CleanCalPtr(mem.ReadUInt64(ptr), isItanium);
                if (tableVtables.TryGetValue(vt, out string? kind) && !found.ContainsKey(kind))
                {
                    found[kind] = (sec.VirtualAddress + (uint)off, ptr);
                    if (found.Count == tableVtables.Count) return found;
                }
            }
        }
        return found;
    }

    static uint ProbeVectorOffsetInTable(IMemoryChannel mem, ulong tableAddr, IReadOnlySet<ulong> expectedElemVtables)
    {
        bool isItanium = Fm27RuntimeScanner.IsItaniumAbiModule(mem);
        byte[] tblBuf = new byte[0xC0];
        if (!mem.TryReadBytes(tableAddr, tblBuf)) return 0;
        Span<byte> vecHdr = stackalloc byte[16];
        for (int off = 8; off <= 0xB0; off += 8)
        {
            ulong vecPtr = CleanCalPtr(BinaryPrimitives.ReadUInt64LittleEndian(tblBuf.AsSpan(off, 8)), isItanium);
            if (!IsValidCalPtr(vecPtr, isItanium)) continue;
            if (!mem.TryReadBytes(vecPtr, vecHdr)) continue;
            ulong b = CleanCalPtr(BinaryPrimitives.ReadUInt64LittleEndian(vecHdr[..8]), isItanium);
            ulong e = CleanCalPtr(BinaryPrimitives.ReadUInt64LittleEndian(vecHdr[8..16]), isItanium);
            if (!IsValidCalPtr(b, isItanium) || e <= b || (e - b) % 8 != 0) continue;
            ulong count = (e - b) / 8;
            if (count < 50 || count > 1_000_000) continue;

            byte[] sample = new byte[Math.Min((int)count, 2048) * 8];
            if (!mem.TryReadBytes(b, sample)) continue;
            for (int i = 0; i < sample.Length / 8; i++)
            {
                ulong elem = CleanCalPtr(BinaryPrimitives.ReadUInt64LittleEndian(sample.AsSpan(i * 8, 8)), isItanium);
                if (!IsValidCalPtr(elem, isItanium)) continue;
                if (expectedElemVtables.Contains(CleanCalPtr(mem.ReadUInt64(elem), isItanium)))
                    return (uint)off;
            }
        }
        return 0;
    }

    static HashSet<ulong> CollectSampleElementVtables(IMemoryChannel mem, ulong tableAddr, uint vecOff, int maxSamples)
    {
        bool isItanium = Fm27RuntimeScanner.IsItaniumAbiModule(mem);
        var set = new HashSet<ulong>();
        var ptrs = ReadSampleTablePointers(mem, tableAddr, vecOff, maxSamples);
        Span<byte> vtBuf = stackalloc byte[8];
        foreach (ulong p in ptrs)
        {
            if (mem.TryReadBytes(p, vtBuf))
                set.Add(CleanCalPtr(BinaryPrimitives.ReadUInt64LittleEndian(vtBuf), isItanium));
        }
        return set;
    }

    static IReadOnlyList<ulong> ReadSampleTablePointers(IMemoryChannel mem, ulong tableAddr, uint vecOff, int maxCount)
    {
        bool isItanium = Fm27RuntimeScanner.IsItaniumAbiModule(mem);
        ulong vecPtr = CleanCalPtr(mem.ReadUInt64(tableAddr + vecOff), isItanium);
        if (vecPtr < 0x10000) return [];
        ulong b = CleanCalPtr(mem.ReadUInt64(vecPtr), isItanium);
        ulong e = CleanCalPtr(mem.ReadUInt64(vecPtr + 8), isItanium);
        if (b < 0x10000 || e <= b) return [];
        int count = (int)Math.Min((ulong)maxCount, (e - b) / 8UL);
        byte[] raw = new byte[count * 8];
        if (!mem.TryReadBytes(b, raw)) return [];
        var res = new List<ulong>(count);
        for (int i = 0; i < count; i++)
        {
            ulong p = CleanCalPtr(BinaryPrimitives.ReadUInt64LittleEndian(raw.AsSpan(i * 8, 8)), isItanium);
            if (IsValidCalPtr(p, isItanium)) res.Add(p);
        }
        return res;
    }

    static uint ProbeAndPopulateWin64Abi(
        IMemoryChannel mem,
        IReadOnlyList<PeSectionInfo> sections,
        JsonObject win64,
        Dictionary<string, (uint RootRva, ulong TableInstanceAddr)> tables,
        uint vecOff,
        VtableResolutionMatch actualPlayerVt,
        VtableResolutionMatch? actualNonPlayerVt,
        VtableResolutionMatch? clubVt,
        VtableResolutionMatch? teamVt,
        VtableResolutionMatch? nationVt,
        VtableResolutionMatch? compVt,
        VtableResolutionMatch? stadiumVt,
        VtableResolutionMatch? contractVt,
        VtableResolutionMatch? financeVt,
        VtableResolutionMatch? financeBaseVt,
        DateOnly? knownGameDate = null)
    {
        bool isItanium = Fm27RuntimeScanner.IsItaniumAbiModule(mem);
        uint subOff = actualPlayerVt.SubobjectOffset;
        ulong playerVtAddr = actualPlayerVt.VtableAddress;
        var personSamples = ReadSampleTablePointers(mem, tables["PERSON"].TableInstanceAddr, vecOff, 12000);

        var playerSubs = new List<(ulong SubAddr, ulong FullAddr, byte[] FullBuf)>();
        foreach (ulong sub in personSamples)
        {
            if (CleanCalPtr(mem.ReadUInt64(sub), isItanium) != playerVtAddr) continue;
            ulong full = sub - subOff;
            byte[] buf = new byte[subOff + 0x140];
            if (mem.TryReadBytes(full, buf))
                playerSubs.Add((sub, full, buf));
            if (playerSubs.Count >= 120) break;
        }
        if (playerSubs.Count < 10) return 0;

        var pNode = win64["player"]!.AsObject();
        var cNode = win64["contract"]!.AsObject();
        var tNode = win64["team"]!.AsObject();
        var clNode = win64["club"]!.AsObject();
        var nNode = win64["nation"]!.AsObject();
        var cpNode = win64["competition"]!.AsObject();
        var stNode = win64["stadium"]!.AsObject();
        var sfNode = win64["staff"]!.AsObject();

        // 1. PERSON subobject fields: UID, First/Last/CommonName, NationPtr, ContractPtr, ClubPtr, Personality (8x 1..20), DOB
        uint subIdOff = FindUidOffset(playerSubs.Select(x => (ReadOnlyMemory<byte>)x.FullBuf.AsMemory((int)subOff, 0x30)).ToArray());
        pNode["subobjectId"] = $"0x{subIdOff:X}";
        pNode["id"] = $"0x{subOff + subIdOff:X}";

        var namePtrOffs = new List<uint>();
        for (uint off = 0x38; off <= 0x78; off += 8)
        {
            int hits = 0;
            foreach (var x in playerSubs.Take(40))
            {
                ulong p = CleanCalPtr(BinaryPrimitives.ReadUInt64LittleEndian(x.FullBuf.AsSpan((int)(subOff + off), 8)), isItanium);
                if (IsValidCalPtr(p, isItanium) && SiBinaryCodec.TryReadStrictUtf8NameField(mem, p, 48, out string s) && SiBinaryCodec.IsPlausibleEntityName(s))
                    hits++;
            }
            if (hits >= 30) namePtrOffs.Add(off);
        }
        if (namePtrOffs.Count < 2)
        {
            namePtrOffs.Clear();
            for (uint off = 0x38; off <= 0x78; off += 8)
            {
                int hits = 0;
                foreach (var x in playerSubs.Take(40))
                {
                    ulong p = CleanCalPtr(BinaryPrimitives.ReadUInt64LittleEndian(x.FullBuf.AsSpan((int)(subOff + off), 8)), isItanium);
                    string s = IsValidCalPtr(p, isItanium) ? SiBinaryCodec.ReadSiNameField(mem, p, 48) : "";
                    if (SiBinaryCodec.IsPlausibleEntityName(s)) hits++;
                }
                if (hits >= 30) namePtrOffs.Add(off);
            }
        }
        if (namePtrOffs.Count >= 2)
        {
            uint fnOff = namePtrOffs[0];
            uint lnOff = namePtrOffs[1];
            uint cnOff = fnOff == 0x50 && lnOff == 0x58 ? 0x60u : lnOff + 8;
            pNode["firstName"] = $"0x{subOff + fnOff:X}";
            pNode["lastName"] = $"0x{subOff + lnOff:X}";
            pNode["commonName"] = $"0x{subOff + cnOff:X}";
        }

        uint nationPtrSubOff = FindPointerToVtable(mem, playerSubs, (int)subOff, 0x50, 0x130, nationVt?.VtableAddress);
        uint contractPtrSubOff = FindPointerToVtable(mem, playerSubs, (int)subOff, 0x50, 0x130, contractVt?.VtableAddress);
        uint clubPtrSubOff = FindPointerToVtable(mem, playerSubs, (int)subOff, 0x50, 0x130, clubVt?.VtableAddress);
        pNode["nationPtr"] = $"0x{subOff + nationPtrSubOff:X}";
        pNode["contractPtr"] = $"0x{subOff + contractPtrSubOff:X}";
        pNode["clubPtr"] = $"0x{subOff + clubPtrSubOff:X}";

        // Personality (8 consecutive bytes 1..20 with variance)
        uint persSubOff = FindPersonalityOffset(playerSubs, (int)subOff);
        var persObj = new JsonObject();
        var traits = Enum.GetValues<PersonalityTrait>();
        for (int i = 0; i < traits.Length; i++)
            persObj[traits[i].ToString()] = $"0x{subOff + persSubOff + (uint)i:X}";
        pNode["personality"] = persObj;

        // DOB in PERSON subobject (year 1965..2085, supporting long-term 2035+ saves)
        uint dobSubOff = FindPackedDateOffset(playerSubs.Select(x => x.FullBuf).ToArray(), (int)subOff + 0x50, (int)subOff + 0x120, 1965, 2085);
        if (dobSubOff > 0) pNode["dateOfBirth"] = $"0x{dobSubOff:X}";

        // Preferred Moves (sparse 64-bit bitmask in PERSON subobject)
        var skipSubOffs = new HashSet<uint> { nationPtrSubOff, contractPtrSubOff, clubPtrSubOff, persSubOff };
        if (dobSubOff >= subOff) skipSubOffs.Add(dobSubOff - subOff);
        var personSlices = playerSubs.Select(x => (ReadOnlyMemory<byte>)x.FullBuf.AsMemory((int)subOff, 0x130)).ToArray();
        uint ppmSubOff = FindPreferredMovesOffset(mem, personSlices, skipSubOffs);
        if (ppmSubOff > 0) pNode["preferredMoves"] = $"0x{subOff + ppmSubOff:X}";

        // 2. PLAYER base fields: Positions (15 bytes 1..20) + 54 Attributes (1..100 scale 5)
        uint posBase = FindPositionsAndAttributesBlock(playerSubs, subOff);
        if (posBase > 0)
        {
            var posObj = new JsonObject
            {
                [nameof(PositionSlot.Goalkeeper)] = $"0x{posBase + 0:X}",
                [nameof(PositionSlot.DefenderLeft)] = $"0x{posBase + 2:X}",
                [nameof(PositionSlot.DefenderCentral)] = $"0x{posBase + 3:X}",
                [nameof(PositionSlot.DefenderRight)] = $"0x{posBase + 4:X}",
                [nameof(PositionSlot.DefensiveMidfielder)] = $"0x{posBase + 5:X}",
                [nameof(PositionSlot.MidfielderLeft)] = $"0x{posBase + 6:X}",
                [nameof(PositionSlot.MidfielderCentral)] = $"0x{posBase + 7:X}",
                [nameof(PositionSlot.MidfielderRight)] = $"0x{posBase + 8:X}",
                [nameof(PositionSlot.AttackingMidLeft)] = $"0x{posBase + 9:X}",
                [nameof(PositionSlot.AttackingMidCentral)] = $"0x{posBase + 10:X}",
                [nameof(PositionSlot.AttackingMidRight)] = $"0x{posBase + 11:X}",
                [nameof(PositionSlot.Striker)] = $"0x{posBase + 12:X}",
                [nameof(PositionSlot.WingBackLeft)] = $"0x{posBase + 13:X}",
                [nameof(PositionSlot.WingBackRight)] = $"0x{posBase + 14:X}",
            };
            pNode["positions"] = posObj;

            uint attrBase = posBase + 15;
            var attrObj = new JsonObject();
            var allAttrs = Enum.GetValues<Attr>();
            for (int i = 0; i < allAttrs.Length && i < 54; i++)
                attrObj[allAttrs[i].ToString()] = $"0x{attrBase + (uint)i:X}";
            pNode["attributes"] = attrObj;
            pNode["attributeScale"] = 5;

            uint scanStart = attrBase + 54;
            ProbePlayerScalars(playerSubs, scanStart, subOff, pNode);
        }

        // 3. CONTRACT & TEAM
        uint contractTeamOff = 0;
        uint contractExpOff = 0;
        if (contractPtrSubOff > 0 && contractVt is not null && teamVt is not null)
        {
            var contracts = new List<byte[]>();
            foreach (var x in playerSubs)
            {
                ulong cp = CleanCalPtr(BinaryPrimitives.ReadUInt64LittleEndian(x.FullBuf.AsSpan((int)(subOff + contractPtrSubOff), 8)), isItanium);
                if (!IsValidCalPtr(cp, isItanium) || CleanCalPtr(mem.ReadUInt64(cp), isItanium) != contractVt.VtableAddress) continue;
                byte[] cb = new byte[0x90];
                if (mem.TryReadBytes(cp, cb)) contracts.Add(cb);
                if (contracts.Count >= 60) break;
            }
            if (contracts.Count >= 5)
            {
                contractTeamOff = FindPointerToVtableInBufs(mem, contracts, 0x08, 0x40, teamVt.VtableAddress);
                uint wageOff = FindWageOffset(contracts);
                uint expOff = FindContractExpiryDateOffset(contracts, 0x20, 0x70);
                contractExpOff = expOff;
                uint squadNumOff = FindContractSquadNumberOffset(contracts, expOff);
                cNode["owner"] = "0x8";
                cNode["team"] = $"0x{contractTeamOff:X}";
                cNode["wage"] = $"0x{wageOff:X}";
                cNode["expiryDate"] = $"0x{expOff:X}";
                cNode["squadNumber"] = $"0x{squadNumOff:X}";

                if (contractTeamOff > 0 && clubVt is not null)
                {
                    var teams = new List<byte[]>();
                    foreach (var cb in contracts)
                    {
                        ulong tp = CleanCalPtr(BinaryPrimitives.ReadUInt64LittleEndian(cb.AsSpan((int)contractTeamOff, 8)), isItanium);
                        if (!IsValidCalPtr(tp, isItanium)) continue;
                        byte[] tb = new byte[0x120];
                        if (mem.TryReadBytes(tp, tb)) teams.Add(tb);
                        if (teams.Count >= 40) break;
                    }
                    uint teamClubOff = FindPointerToVtableInBufs(mem, teams, 0x10, 0x80, clubVt.VtableAddress);
                    uint teamCompOff = compVt is not null ? FindPointerToVtableInBufs(mem, teams, 0x20, 0xA0, compVt.VtableAddress) : 0;
                    cNode["teamClub"] = $"0x{teamClubOff:X}";
                    tNode["clubPtr"] = $"0x{teamClubOff:X}";
                    tNode["compPtr"] = $"0x{teamCompOff:X}";
                }
            }
        }

        // 4. CLUB & FINANCE
        if (tables.TryGetValue("CLUB", out var clubTbl))
        {
            var clubPtrs = ReadSampleTablePointers(mem, clubTbl.TableInstanceAddr, vecOff, 500);
            var clubBufs = new List<byte[]>();
            foreach (ulong cp in clubPtrs)
            {
                byte[] cb = new byte[0x180];
                if (mem.TryReadBytes(cp, cb)) clubBufs.Add(cb);
                if (clubBufs.Count >= 80) break;
            }
            if (clubBufs.Count >= 10)
            {
                uint cUidOff = FindUidOffset(clubBufs.Select(b => (ReadOnlyMemory<byte>)b.AsMemory(0, 0x28)).ToArray());
                var cStrOffs = FindDirectStringOffsets(mem, clubBufs, 0x18, 0x140);
                clNode["id"] = $"0x{cUidOff:X}";
                if (cStrOffs.Count >= 1) clNode["name"] = $"0x{cStrOffs[0]:X}";
                if (cStrOffs.Count >= 2) clNode["shortName"] = $"0x{cStrOffs[1]:X}";
                uint cNat = FindPointerToVtableInBufs(mem, clubBufs, 0x40, 0x160, nationVt?.VtableAddress ?? 0);
                uint cStad = FindPointerToVtableInBufs(mem, clubBufs, 0x80, 0x168, stadiumVt?.VtableAddress ?? 0);
                uint cFin = FindPointerToVtableInBufsAny(mem, clubBufs, 0x80, 0x170, financeVt?.VtableAddress ?? 0, financeBaseVt?.VtableAddress ?? 0);
                clNode["nationPtr"] = $"0x{cNat:X}";
                clNode["stadiumPtr"] = $"0x{cStad:X}";
                clNode["financePtr"] = $"0x{cFin:X}";
                uint cRep = FindRep16After(clubBufs, (int)cFin + 8, 0x178);
                clNode["reputation"] = $"0x{cRep:X}";
                clNode["balance"] = "0xC";
            }
        }

        // 5. NATION
        if (tables.TryGetValue("NATION", out var natTbl))
        {
            var natPtrs = ReadSampleTablePointers(mem, natTbl.TableInstanceAddr, vecOff, 100);
            var natBufs = new List<byte[]>();
            foreach (ulong np in natPtrs)
            {
                byte[] nb = new byte[0x80];
                if (mem.TryReadBytes(np, nb)) natBufs.Add(nb);
            }
            if (natBufs.Count >= 5)
            {
                uint nUidOff = FindUidOffset(natBufs.Select(b => (ReadOnlyMemory<byte>)b.AsMemory(0, 0x20)).ToArray());
                var nStrOffs = FindDirectStringOffsets(mem, natBufs, 0x10, 0x60);
                nNode["id"] = $"0x{nUidOff:X}";
                if (nStrOffs.Count >= 1) nNode["name"] = $"0x{nStrOffs[0]:X}";
                if (nStrOffs.Count >= 2) nNode["shortName"] = $"0x{nStrOffs[1]:X}";
            }
        }

        // 6. COMPETITION
        if (tables.TryGetValue("COMP", out var compTbl))
        {
            var compPtrs = ReadSampleTablePointers(mem, compTbl.TableInstanceAddr, vecOff, 180);
            var compBufs = new List<byte[]>();
            foreach (ulong cpp in compPtrs)
            {
                byte[] cpb = new byte[0x180];
                if (mem.TryReadBytes(cpp, cpb)) compBufs.Add(cpb);
            }
            if (compBufs.Count >= 5)
            {
                uint cpUidOff = FindUidOffset(compBufs.Select(b => (ReadOnlyMemory<byte>)b.AsMemory(0, 0x20)).ToArray());
                var cpStrOffs = FindDirectStringOffsets(mem, compBufs, 0x18, 0x80);
                cpNode["id"] = $"0x{cpUidOff:X}";
                if (cpStrOffs.Count >= 1) cpNode["name"] = $"0x{cpStrOffs[0]:X}";
                if (cpStrOffs.Count >= 2) cpNode["shortName"] = $"0x{cpStrOffs[^1]:X}";
                uint cpNat = FindPointerToVtableInBufs(mem, compBufs, 0x30, 0x88, nationVt?.VtableAddress ?? 0);
                cpNode["nationPtr"] = $"0x{cpNat:X}";
                uint cpRep = ProbeCompetitionReputationOffset(compBufs);
                if (cpRep > 0) cpNode["reputation"] = $"0x{cpRep:X}";
            }
        }

        // 7. STADIUM
        if (tables.TryGetValue("STADIUM", out var stadTbl))
        {
            var sPtrs = ReadSampleTablePointers(mem, stadTbl.TableInstanceAddr, vecOff, 150);
            var sBufs = new List<byte[]>();
            foreach (ulong sp in sPtrs)
            {
                byte[] sb = new byte[0xB0];
                if (mem.TryReadBytes(sp, sb)) sBufs.Add(sb);
            }
            if (sBufs.Count >= 5)
            {
                uint sUidOff = FindUidOffset(sBufs.Select(b => (ReadOnlyMemory<byte>)b.AsMemory(0, 0x20)).ToArray());
                var sStrOffs = FindDirectStringOffsets(mem, sBufs, 0x18, 0x78);
                stNode["id"] = $"0x{sUidOff:X}";
                if (sStrOffs.Count >= 1) stNode["name"] = $"0x{sStrOffs[0]:X}";
                uint capOff = FindStadiumCapacityOffset(sBufs);
                stNode["capacity"] = $"0x{capOff:X}";
                stNode["seatingCapacity"] = $"0x{capOff + 4:X}";
                uint expOff = FindStadiumCapacityOffset(sBufs, (int)capOff + 12);
                stNode["expansionCapacity"] = $"0x{expOff:X}";
                uint sClub = FindPointerToVtableInBufs(mem, sBufs, 0x60, 0xA8, clubVt?.VtableAddress ?? 0);
                stNode["clubPtr"] = $"0x{sClub:X}";
            }
        }

        // 8. STAFF (ACTUAL_NON_PLAYER)
        if (actualNonPlayerVt is { SubobjectOffset: > 0 } npVt)
        {
            sfNode["id"] = $"0x{subIdOff:X}";
            if (namePtrOffs.Count >= 2)
            {
                sfNode["firstName"] = $"0x{namePtrOffs[0]:X}";
                sfNode["lastName"] = $"0x{namePtrOffs[1]:X}";
                sfNode["commonName"] = $"0x{namePtrOffs[1] + 8:X}";
            }
            if (dobSubOff > subOff)
                sfNode["dateOfBirth"] = $"0x{dobSubOff - subOff:X}";

            var staffFulls = new List<byte[]>();
            foreach (ulong sub in personSamples)
            {
                if (CleanCalPtr(mem.ReadUInt64(sub), isItanium) != npVt.VtableAddress) continue;
                byte[] buf = new byte[npVt.SubobjectOffset];
                if (mem.TryReadBytes(sub - npVt.SubobjectOffset, buf))
                    staffFulls.Add(buf);
                if (staffFulls.Count >= 60) break;
            }
            uint npCaOff = FindCaPaPairOffset(staffFulls, 0x40, (int)npVt.SubobjectOffset - 4);
            if (npCaOff > 0)
            {
                sfNode["caOffset"] = $"0x{npCaOff:X}";
                sfNode["paOffset"] = $"0x{npCaOff + 2:X}";
            }
        }

        // 9. Direct GameDate in the writable data section anchored by active contract start dates
        DateOnly? contractAnchor = null;
        if (contractPtrSubOff > 0 && contractVt is not null && contractExpOff >= 4)
        {
            var startCounts = new Dictionary<DateOnly, int>();
            int checkedContracts = 0;
            byte[] cSmall = new byte[contractExpOff];
            foreach (ulong sub in personSamples.Take(3000))
            {
                ulong cPtr = CleanCalPtr(mem.ReadUInt64(sub + contractPtrSubOff), isItanium);
                if (!IsValidCalPtr(cPtr, isItanium)) continue;
                if (CleanCalPtr(mem.ReadUInt64(cPtr), isItanium) != contractVt.VtableAddress) continue;
                if (!mem.TryReadBytes(cPtr, cSmall)) continue;
                uint rawStart = BinaryPrimitives.ReadUInt32LittleEndian(cSmall.AsSpan((int)contractExpOff - 4, 4));
                if (SiBinaryCodec.TryDecodePackedDate(rawStart, out var ds) && ds.Year is >= 2025 and <= 2060)
                    startCounts[ds] = startCounts.GetValueOrDefault(ds) + 1;
                if (++checkedContracts >= 1500) break;
            }
            contractAnchor = Fm27LiveSession.ComputeClusteredLatestDate(startCounts);
        }

        uint personTblRva = tables["PERSON"].RootRva;
        var (bestDateRva, _) = FindBestDirectGameDateRva(mem, sections, personTblRva, knownGameDate ?? contractAnchor);
        return bestDateRva;
    }

    /// <summary>Clean-room search for the live packed GameDate static field inside writable PE data sections.</summary>
    public static (uint Rva, DateOnly Date) FindBestDirectGameDateRva(
        IMemoryChannel mem,
        IReadOnlyList<PeSectionInfo> sections,
        uint personTableRva,
        DateOnly? anchorDate)
    {
        bool isItanium = Fm27RuntimeScanner.IsItaniumAbiModule(mem);
        var targetSecs = isItanium
            ? sections.Where(Fm27RuntimeScanner.IsWritableDataSection).ToArray()
            : sections
                .Where(s => Fm27RuntimeScanner.IsWritableDataSection(s)
                            && (personTableRva == 0 || (personTableRva >= s.VirtualAddress && personTableRva < s.VirtualAddress + s.VirtualSize)))
                .ToArray();
        if (targetSecs.Length == 0)
            targetSecs = sections.Where(Fm27RuntimeScanner.IsWritableDataSection).ToArray();

        uint bestRva = 0;
        DateOnly bestDate = default;
        double bestScore = double.NegativeInfinity;

        foreach (var sec in targetSecs)
        {
            byte[] buf = Fm27RuntimeScanner.ReadSectionBytes(mem, sec, 0x0400_0000u);
            for (int off = 0; off + 4 <= buf.Length; off += 4)
            {
                uint raw = BinaryPrimitives.ReadUInt32LittleEndian(buf.AsSpan(off, 4));
                if (!SiBinaryCodec.TryDecodePackedDate(raw, out var cand) || cand.Year is < 2020 or > 2100)
                    continue;

                bool has1900Sentinel = off >= 4 && BinaryPrimitives.ReadUInt32LittleEndian(buf.AsSpan(off - 4, 4)) == 0x076C0001u;
                double score;
                if (anchorDate is { } anchor)
                {
                    int deltaDays = cand.DayNumber - anchor.DayNumber;
                    if (deltaDays < -7 || deltaDays > 300) continue;
                    score = 200.0 - Math.Abs(deltaDays) * 0.8 + (deltaDays >= 0 ? 50.0 : -40.0);
                    if (has1900Sentinel) score += 35.0;
                    if (cand.Month == 1 && cand.Day == 1 && Math.Abs(deltaDays) > 2) score -= 20.0;
                }
                else
                {
                    score = (cand.Year - 2020) * 20.0 + cand.DayOfYear * 0.05;
                    if (has1900Sentinel) score += 35.0;
                    if (cand.Month == 1 && cand.Day == 1) score -= 25.0;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestRva = sec.VirtualAddress + (uint)off;
                    bestDate = cand;
                }
            }
        }

        return (bestRva, bestDate);
    }

    static uint FindUidOffset(IReadOnlyList<ReadOnlyMemory<byte>> slices)
    {
        // Primary invariant: FM DATABASE_RECORD stores UniqueId identically at two adjacent int32 fields (+0x0C and +0x10).
        for (int off = 8; off <= 0x1C; off += 4)
        {
            var seen = new HashSet<int>();
            int paired = 0;
            for (int i = 0; i < slices.Count; i++)
            {
                var s = slices[i];
                if (off + 8 > s.Length) continue;
                int v = BinaryPrimitives.ReadInt32LittleEndian(s.Span.Slice(off, 4));
                int vNext = BinaryPrimitives.ReadInt32LittleEndian(s.Span.Slice(off + 4, 4));
                if (v > 0 && v < 2_000_000_000 && v == vNext) { paired++; seen.Add(v); }
            }
            if (paired >= slices.Count * 7 / 10 && seen.Count >= slices.Count * 6 / 10)
                return (uint)off;
        }
        return 0x0C;
    }

    static uint FindPointerToVtableInBufsAny(IMemoryChannel mem, IReadOnlyList<byte[]> bufs, int minOff, int maxOff, ulong vtA, ulong vtB)
    {
        if (vtA == 0 && vtB == 0) return 0;
        bool isItanium = Fm27RuntimeScanner.IsItaniumAbiModule(mem);
        for (int off = minOff; off <= maxOff; off += 8)
        {
            int hits = 0;
            foreach (var b in bufs.Take(60))
            {
                if (off + 8 > b.Length) continue;
                ulong ptr = CleanCalPtr(BinaryPrimitives.ReadUInt64LittleEndian(b.AsSpan(off, 8)), isItanium);
                if (!IsValidCalPtr(ptr, isItanium)) continue;
                ulong vt = CleanCalPtr(mem.ReadUInt64(ptr), isItanium);
                if ((vtA != 0 && vt == vtA) || (vtB != 0 && vt == vtB))
                    hits++;
            }
            if (hits >= Math.Max(3, bufs.Count / 10)) return (uint)off;
        }
        return 0;
    }

    static uint FindPointerToVtable(IMemoryChannel mem, List<(ulong SubAddr, ulong FullAddr, byte[] FullBuf)> samples, int baseOff, int minOff, int maxOff, ulong? targetVt)
    {
        if (targetVt is null or 0) return 0;
        bool isItanium = Fm27RuntimeScanner.IsItaniumAbiModule(mem);
        for (int off = minOff; off <= maxOff; off += 8)
        {
            int hits = 0;
            foreach (var x in samples.Take(50))
            {
                ulong ptr = CleanCalPtr(BinaryPrimitives.ReadUInt64LittleEndian(x.FullBuf.AsSpan(baseOff + off, 8)), isItanium);
                if (IsValidCalPtr(ptr, isItanium) && CleanCalPtr(mem.ReadUInt64(ptr), isItanium) == targetVt.Value)
                    hits++;
            }
            if (hits >= 5) return (uint)off;
        }
        return 0;
    }

    static uint FindPointerToVtableInBufs(IMemoryChannel mem, IReadOnlyList<byte[]> bufs, int minOff, int maxOff, ulong targetVt)
    {
        if (targetVt == 0) return 0;
        bool isItanium = Fm27RuntimeScanner.IsItaniumAbiModule(mem);
        for (int off = minOff; off <= maxOff; off += 8)
        {
            int hits = 0;
            foreach (var b in bufs.Take(50))
            {
                if (off + 8 > b.Length) continue;
                ulong ptr = CleanCalPtr(BinaryPrimitives.ReadUInt64LittleEndian(b.AsSpan(off, 8)), isItanium);
                if (IsValidCalPtr(ptr, isItanium) && CleanCalPtr(mem.ReadUInt64(ptr), isItanium) == targetVt)
                    hits++;
            }
            if (hits >= Math.Max(3, bufs.Count / 10)) return (uint)off;
        }
        return 0;
    }

    static List<uint> FindDirectStringOffsets(IMemoryChannel mem, IReadOnlyList<byte[]> bufs, int minOff, int maxOff)
    {
        bool isItanium = Fm27RuntimeScanner.IsItaniumAbiModule(mem);
        int sampleCount = Math.Min(40, bufs.Count);
        int minHits = sampleCount >= 35 ? 25 : Math.Max(3, (sampleCount * 6) / 10);

        // Pass 1: strictly match SI length-prefixed UTF-8 strings to prevent internal heap-pointer sub-objects from posing as UTF-16 strings
        var utf8List = new List<uint>();
        for (int off = minOff; off <= maxOff; off += 8)
        {
            int hits = 0;
            var distinct = new HashSet<string>(StringComparer.Ordinal);
            foreach (var b in bufs.Take(40))
            {
                if (off + 8 > b.Length) continue;
                ulong ptr = CleanCalPtr(BinaryPrimitives.ReadUInt64LittleEndian(b.AsSpan(off, 8)), isItanium);
                if (!IsValidCalPtr(ptr, isItanium)) continue;
                if (SiBinaryCodec.TryReadStrictUtf8String(mem, ptr, 64, out string s) && SiBinaryCodec.IsPlausibleEntityName(s))
                {
                    hits++;
                    distinct.Add(s);
                }
            }
            if (hits >= minHits && distinct.Count >= Math.Min(5, hits))
                utf8List.Add((uint)off);
        }
        if (utf8List.Count > 0)
            return utf8List;

        // Pass 2: UTF-16 fallback (rejecting x64-pointer-mojibake batches where most entries are 3-char strings sharing the same trailing ASLR high word)
        var fallbackList = new List<uint>();
        for (int off = minOff; off <= maxOff; off += 8)
        {
            int hits = 0;
            var distinct = new HashSet<string>(StringComparer.Ordinal);
            var matched = new List<string>(40);
            foreach (var b in bufs.Take(40))
            {
                if (off + 8 > b.Length) continue;
                ulong ptr = CleanCalPtr(BinaryPrimitives.ReadUInt64LittleEndian(b.AsSpan(off, 8)), isItanium);
                if (!IsValidCalPtr(ptr, isItanium)) continue;
                string s = SiBinaryCodec.ReadSiString(mem, ptr, 64);
                if (SiBinaryCodec.IsPlausibleEntityName(s))
                {
                    hits++;
                    distinct.Add(s);
                    matched.Add(s);
                }
            }
            if (hits < minHits || distinct.Count < Math.Min(5, hits))
                continue;

            int len3SameNonAsciiTail = 0;
            var len3TailCounts = new Dictionary<char, int>();
            foreach (string m in matched)
            {
                if (m.Length == 3 && m[2] > 0x7F)
                {
                    len3TailCounts[m[2]] = len3TailCounts.TryGetValue(m[2], out int cur) ? cur + 1 : 1;
                    len3SameNonAsciiTail = Math.Max(len3SameNonAsciiTail, len3TailCounts[m[2]]);
                }
            }
            if (len3SameNonAsciiTail * 10 >= matched.Count * 8)
                continue;

            fallbackList.Add((uint)off);
        }
        return fallbackList;
    }

    static uint FindPersonalityOffset(List<(ulong SubAddr, ulong FullAddr, byte[] FullBuf)> samples, int baseOff)
    {
        for (int off = 0x58; off <= 0xA0; off += 8)
        {
            int ok = 0;
            foreach (var x in samples.Take(40))
            {
                bool rowOk = true;
                int nonOne = 0;
                for (int k = 0; k < 8; k++)
                {
                    byte b = x.FullBuf[baseOff + off + k];
                    if (b < 1 || b > 20) { rowOk = false; break; }
                    if (b > 1) nonOne++;
                }
                if (rowOk && nonOne >= 4) ok++;
            }
            if (ok >= 32) return (uint)off;
        }
        return 0x70;
    }

    internal static uint FindPreferredMovesOffset(
        IMemoryChannel mem,
        IReadOnlyList<ReadOnlyMemory<byte>> personSlices,
        IReadOnlySet<uint>? skipSubOffs = null)
    {
        if (personSlices.Count < 8) return 0;

        int bestOff = 0;
        double bestScore = -1;
        Span<byte> probe8 = stackalloc byte[8];
        int sliceLen = personSlices[0].Length;

        for (int off = 0x80; off + 8 <= 0x128 && off + 8 <= sliceLen; off += 8)
        {
            if (skipSubOffs is not null && skipSubOffs.Contains((uint)off)) continue;

            var nz = new List<ulong>(personSlices.Count);
            foreach (var slice in personSlices)
            {
                if (off + 8 > slice.Length) continue;
                ulong v = BinaryPrimitives.ReadUInt64LittleEndian(slice.Span.Slice(off, 8));
                if (v != 0) nz.Add(v);
            }

            if (nz.Count < Math.Max(4, personSlices.Count / 12)) continue;
            if (nz.Count > personSlices.Count * 95 / 100) continue;

            double avgPop = nz.Average(BitOperations.PopCount);
            int maxPop = nz.Max(BitOperations.PopCount);
            if (avgPop is < 1.0 or > 7.5 || maxPop > 16) continue;

            int distinct = nz.Distinct().Count();
            if (distinct < Math.Max(6, nz.Count / 4)) continue;

            bool isItanium = Fm27RuntimeScanner.IsItaniumAbiModule(mem);
            int checkedPtrs = 0;
            int readablePtrs = 0;
            foreach (ulong v in nz)
            {
                if (checkedPtrs >= 24) break;
                checkedPtrs++;
                ulong cleanV = CleanCalPtr(v, isItanium);
                if (IsValidCalPtr(cleanV, isItanium) && mem.TryReadBytes(cleanV, probe8))
                    readablePtrs++;
            }
            if (readablePtrs > Math.Max(1, checkedPtrs / 10)) continue;

            bool hasHighBits = nz.Any(v => (v & 0xFFFF_0000_0000_0000UL) != 0);
            double score = distinct * 10.0 + (hasHighBits ? 50.0 : 0.0) - Math.Abs(avgPop - 2.8) * 10.0;
            if (score > bestScore)
            {
                bestScore = score;
                bestOff = off;
            }
        }

        return (uint)bestOff;
    }

    static uint FindPackedDateOffset(IReadOnlyList<byte[]> bufs, int minOff, int maxOff, int minYear, int maxYear)
    {
        int bestOff = 0;
        int bestHits = 0;
        for (int off = minOff; off + 4 <= maxOff; off += 4)
        {
            int hits = 0;
            foreach (var b in bufs)
            {
                if (off + 4 > b.Length) continue;
                ushort d = BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(off, 2));
                ushort y = BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(off + 2, 2));
                if (y >= minYear && y <= maxYear && d >= 1 && d <= 366) hits++;
            }
            if (hits > bestHits) { bestHits = hits; bestOff = off; }
        }
        return bestHits >= Math.Max(3, bufs.Count / 4) ? (uint)bestOff : 0;
    }

    static uint FindContractExpiryDateOffset(IReadOnlyList<byte[]> bufs, int minOff, int maxOff)
    {
        int bestOff = 0;
        double bestScore = double.NegativeInfinity;
        int minHits = Math.Max(3, bufs.Count / 4);
        for (int off = minOff; off + 4 <= maxOff; off += 4)
        {
            var years = new List<int>(bufs.Count);
            int endOfMonthHits = 0;
            foreach (var b in bufs)
            {
                if (off + 4 > b.Length) continue;
                uint raw = BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(off, 4));
                if (!SiBinaryCodec.TryDecodePackedDate(raw, out var dt) || dt.Year < 2025 || dt.Year > 2075)
                    continue;
                years.Add(dt.Year);
                if ((dt.Month == 6 && dt.Day >= 28) || (dt.Month == 12 && dt.Day >= 28))
                    endOfMonthHits++;
            }
            if (years.Count < minHits) continue;
            years.Sort();
            double medianYear = years[years.Count / 2];
            double juneDecShare = (double)endOfMonthHits / years.Count;
            double score = years.Count * 2.0 + medianYear * 20.0 + juneDecShare * 80.0;
            if (score > bestScore)
            {
                bestScore = score;
                bestOff = off;
            }
        }
        return (uint)bestOff;
    }

    static uint FindPositionsAndAttributesBlock(List<(ulong SubAddr, ulong FullAddr, byte[] FullBuf)> samples, uint subOff)
    {
        int limit = (int)subOff - 72;
        var slice = samples.Take(80).ToArray();
        if (slice.Length == 0) return 0;
        int needed = Math.Max(5, slice.Length * 85 / 100);
        for (int off = 0x80; off <= limit; off++)
        {
            int posAttrOk = 0;
            foreach (var x in slice)
            {
                bool has20 = false, posOk = true;
                for (int i = 0; i < 15; i++)
                {
                    byte p = x.FullBuf[off + i];
                    if (p < 1 || p > 20) { posOk = false; break; }
                    if (p == 20) has20 = true;
                }
                if (!posOk || !has20) continue;

                bool attrOk = true;
                for (int i = 0; i < 54; i++)
                {
                    byte a = x.FullBuf[off + 15 + i];
                    if (a > 100) { attrOk = false; break; }
                }
                if (attrOk) posAttrOk++;
            }
            if (posAttrOk >= needed) return (uint)off;
        }
        return 0;
    }

    static void ProbePlayerScalars(List<(ulong SubAddr, ulong FullAddr, byte[] FullBuf)> samples, uint startOff, uint subOff, JsonObject pNode)
    {
        int alignedStart = ((int)startOff + 1) & ~1;
        // Height (155..215 cm)
        for (int off = alignedStart; off + 2 <= (int)subOff; off += 2)
        {
            int hits = 0;
            var distinct = new HashSet<ushort>();
            foreach (var x in samples)
            {
                ushort v = BinaryPrimitives.ReadUInt16LittleEndian(x.FullBuf.AsSpan(off, 2));
                if (v is >= 155 and <= 215) { hits++; distinct.Add(v); }
            }
            if (hits >= samples.Count * 85 / 100 && distinct.Count >= 8)
            {
                pNode["height"] = $"0x{off:X}";
                break;
            }
        }

        // CA & PA adjacent short pair (1..200, CA <= PA)
        uint caOff = FindCaPaPairOffset(samples.Select(s => s.FullBuf).ToList(), alignedStart, (int)subOff - 4);
        if (caOff > 0)
        {
            pNode["ca"] = $"0x{caOff:X}";
            pNode["pa"] = $"0x{caOff + 2:X}";

            // Reps right before CA: [caOff-6]=HomeRep, [caOff-4]=CurRep, [caOff-2]=WorldRep
            if (caOff >= (uint)alignedStart + 6)
            {
                pNode["homeRep"] = $"0x{caOff - 6:X}";
                pNode["curRep"] = $"0x{caOff - 4:X}";
                pNode["worldRep"] = $"0x{caOff - 2:X}";
            }

            // Condition/Jadedness/Sharpness right before Reps
            if (caOff >= (uint)alignedStart + 12)
            {
                pNode["condition"] = $"0x{caOff - 12:X}";
                pNode["jadedness"] = $"0x{caOff - 10:X}";
                pNode["sharpness"] = $"0x{caOff - 8:X}";
            }

            // Morale (1..20) shortly after PA — require distinctness so constant enum bytes are ignored
            int minDistinct = samples.Count >= 15 ? 4 : 2;
            for (uint mo = caOff + 4; mo < Math.Min(subOff, caOff + 16); mo++)
            {
                int hits = 0;
                var distinct = new HashSet<byte>();
                foreach (var x in samples)
                {
                    byte v = x.FullBuf[mo];
                    if (v is >= 1 and <= 20)
                    {
                        hits++;
                        distinct.Add(v);
                    }
                }
                if (hits >= samples.Count * 85 / 100 && distinct.Count >= minDistinct)
                {
                    pNode["morale"] = $"0x{mo:X}";
                    break;
                }
            }
        }
    }

    static uint FindCaPaPairOffset(IReadOnlyList<byte[]> bufs, int minOff, int maxOff)
    {
        int bestOff = 0;
        double bestScore = -1;
        int start = (minOff + 1) & ~1;
        for (int off = start; off + 4 <= maxOff; off += 2)
        {
            int ok = 0;
            short maxPa = 0;
            var distinct = new HashSet<short>();
            foreach (var b in bufs)
            {
                short ca = BinaryPrimitives.ReadInt16LittleEndian(b.AsSpan(off, 2));
                short pa = BinaryPrimitives.ReadInt16LittleEndian(b.AsSpan(off + 2, 2));
                if (ca is >= 10 and <= 200 && pa is >= 10 and <= 200 && ca <= pa)
                {
                    ok++;
                    distinct.Add(ca);
                    if (pa > maxPa) maxPa = pa;
                }
            }
            if (ok >= bufs.Count * 85 / 100 && distinct.Count >= 6 && maxPa >= 120)
            {
                double score = ok * 10.0 + distinct.Count;
                if (score > bestScore) { bestScore = score; bestOff = off; }
            }
        }
        return (uint)bestOff;
    }

    static uint FindContractSquadNumberOffset(IReadOnlyList<byte[]> contracts, uint expOff)
    {
        if (expOff == 0) return 0;
        int start = (int)expOff + 0x10;
        int end = (int)expOff + 0x1A;
        int bestOff = 0;
        int bestDistinct = 0;
        for (int off = start; off <= end; off++)
        {
            if (contracts.Any(cb => off >= cb.Length)) continue;
            int valid = 0;
            var distinct = new HashSet<byte>();
            foreach (var cb in contracts)
            {
                byte v = cb[off];
                if (v == 0 || v == 255) { valid++; continue; }
                if (v is >= 1 and <= 99) { valid++; distinct.Add(v); }
            }
            if (valid >= contracts.Count * 8 / 10 && distinct.Count >= 8 && distinct.Count > bestDistinct)
            {
                bestDistinct = distinct.Count;
                bestOff = off;
            }
        }
        return (uint)bestOff;
    }

    static uint FindWageOffset(IReadOnlyList<byte[]> contracts)
    {
        uint bestOff = 0x20;
        double bestScore = 0;
        for (int off = 0x14; off <= 0x60; off += 4)
        {
            int hits = 0;
            int nonTrivial = 0;
            var vals = new HashSet<int>();
            foreach (var cb in contracts)
            {
                if (off + 4 > cb.Length) continue;
                int v = BinaryPrimitives.ReadInt32LittleEndian(cb.AsSpan(off, 4));
                if (v is >= 10 and <= 2_500_000)
                {
                    hits++;
                    vals.Add(v);
                    if (v >= 100) nonTrivial++;
                }
            }
            if (hits >= Math.Max(4, contracts.Count * 3 / 10) && vals.Count >= Math.Max(3, contracts.Count / 5))
            {
                double score = hits + nonTrivial * 0.5 + vals.Count * 0.25;
                if (score > bestScore) { bestScore = score; bestOff = (uint)off; }
            }
        }
        return bestOff;
    }

    static uint ProbeCompetitionReputationOffset(IReadOnlyList<byte[]> bufs)
    {
        uint bestOff = 0;
        double bestScore = 0;
        for (int off = 0x30; off + 4 <= 0x17E; off += 2)
        {
            int inRep = 0;
            int eliteBand = 0;
            int highWordNonZero = 0;
            var vals = new HashSet<short>();
            foreach (var b in bufs)
            {
                if (off + 4 > b.Length) continue;
                short v = BinaryPrimitives.ReadInt16LittleEndian(b.AsSpan(off, 2));
                short hi = BinaryPrimitives.ReadInt16LittleEndian(b.AsSpan(off + 2, 2));
                if (v is >= 500 and <= 9999)
                {
                    inRep++;
                    vals.Add(v);
                    if (v is >= 4500 and <= 9999) eliteBand++;
                    if (hi != 0) highWordNonZero++;
                }
            }
            if (inRep >= bufs.Count * 5 / 10 && vals.Count >= 12)
            {
                double score = inRep * 2.0 + eliteBand * 3.0 + vals.Count * 1.5 - (highWordNonZero == 0 ? 10.0 : 0);
                if (score > bestScore) { bestScore = score; bestOff = (uint)off; }
            }
        }
        return bestOff;
    }

    static uint FindRep16After(IReadOnlyList<byte[]> bufs, int minOff, int maxOff)
    {
        for (int off = Math.Max(0x20, minOff); off + 2 <= maxOff; off += 2)
        {
            int hits = 0;
            var vals = new HashSet<short>();
            foreach (var b in bufs)
            {
                short v = BinaryPrimitives.ReadInt16LittleEndian(b.AsSpan(off, 2));
                if (v is >= 100 and <= 10000) { hits++; vals.Add(v); }
            }
            if (hits >= bufs.Count * 6 / 10 && vals.Count >= 10)
                return (uint)off;
        }
        return 0;
    }

    static uint FindStadiumCapacityOffset(IReadOnlyList<byte[]> bufs, int minOff = 0x48)
    {
        for (int off = minOff; off + 4 <= 0x98; off += 4)
        {
            int hits = 0;
            var vals = new HashSet<int>();
            foreach (var b in bufs)
            {
                int v = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(off, 4));
                if (v is >= 500 and <= 150000) { hits++; vals.Add(v); }
            }
            if (hits >= bufs.Count * 5 / 10 && vals.Count >= 10)
                return (uint)off;
        }
        return 0x7C;
    }
}
