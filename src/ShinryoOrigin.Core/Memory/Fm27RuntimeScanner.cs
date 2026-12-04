using System.Buffers.Binary;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using ShinryoOrigin.Core.Storage;

namespace ShinryoOrigin.Core.Memory;

public sealed record PeSectionInfo(string Name, uint VirtualAddress, uint VirtualSize);

public sealed record RttiDescriptorMatch(string MangledName, ulong DescriptorAddress, uint DescriptorRva);

public sealed record VtableResolutionMatch(string MangledName, ulong CompleteObjectLocatorAddr, ulong VtableAddress, uint VtableRva);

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

    public static IReadOnlyList<PeSectionInfo> ReadPeSections(IMemoryChannel mem)
    {
        if (mem.ModuleBase == 0) return [];
        byte[] hdr = new byte[0x1000];
        if (!mem.TryReadBytes(mem.ModuleBase, hdr)) return [];
        if (hdr[0] != (byte)'M' || hdr[1] != (byte)'Z') return [];

        int lfanew = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(0x3C, 4));
        if (lfanew < 0 || lfanew + 24 > hdr.Length) return [];
        if (hdr[lfanew] != (byte)'P' || hdr[lfanew + 1] != (byte)'E') return [];

        ushort sectionCount = BinaryPrimitives.ReadUInt16LittleEndian(hdr.AsSpan(lfanew + 6, 2));
        ushort optSize = BinaryPrimitives.ReadUInt16LittleEndian(hdr.AsSpan(lfanew + 20, 2));
        int sectionTableOff = lfanew + 24 + optSize;

        var list = new List<PeSectionInfo>();
        for (int i = 0; i < sectionCount; i++)
        {
            int entryOff = sectionTableOff + i * 40;
            if (entryOff + 40 > hdr.Length) break;

            string name = Encoding.ASCII.GetString(hdr, entryOff, 8).TrimEnd('\0');
            uint vsize = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(entryOff + 8, 4));
            uint va = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(entryOff + 12, 4));
            list.Add(new PeSectionInfo(name, va, vsize));
        }
        return list;
    }

    public static IReadOnlyList<RttiDescriptorMatch> DiscoverRttiTypeDescriptors(
        IMemoryChannel mem,
        IReadOnlyList<PeSectionInfo> sections,
        IEnumerable<string>? nameFilters = null)
    {
        var filters = nameFilters?.Where(s => !string.IsNullOrWhiteSpace(s)).ToArray() ?? [];
        var matches = new List<RttiDescriptorMatch>();
        byte[] prefix = ".?AV"u8.ToArray();

        foreach (var sec in sections.Where(s => s.Name is ".data" or ".rdata"))
        {
            const int chunkSize = 0x10000;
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
                            if (filters.Length == 0 || filters.Any(f => mangled.Contains(f, StringComparison.OrdinalIgnoreCase)))
                            {
                                uint nameRva = sec.VirtualAddress + cursor + (uint)absIdx;
                                uint tdRva = nameRva >= 0x10 ? nameRva - 0x10 : nameRva;
                                matches.Add(new RttiDescriptorMatch(mangled, mem.ModuleBase + tdRva, tdRva));
                            }
                        }
                        idx = absIdx + 4;
                    }
                }
                cursor += (uint)toRead;
            }
        }
        return matches;
    }

    /// <summary>
    /// Standard MSVC x64 RTTI layout in .rdata:
    /// CompleteObjectLocator { signature=1 (4B), offset (4B), cdOffset (4B), pTypeDescriptor RVA (4B), pClassDescriptor RVA (4B), pSelf RVA (4B) }.
    /// Any vtable[-1] (the QWORD directly preceding a class's vtable) stores the absolute pointer (ModuleBase + pSelf).
    /// </summary>
    public static IReadOnlyList<VtableResolutionMatch> ResolveVtablesFromRtti(
        IMemoryChannel mem,
        IReadOnlyList<PeSectionInfo> sections,
        IReadOnlyList<RttiDescriptorMatch> descriptors)
    {
        if (descriptors.Count == 0) return [];
        var tdByRva = descriptors.GroupBy(d => d.DescriptorRva).ToDictionary(g => g.Key, g => g.First());
        var colToDesc = new Dictionary<ulong, RttiDescriptorMatch>();

        // Pass 1: find CompleteObjectLocator structs in .rdata pointing to any target TypeDescriptor RVA
        foreach (var sec in sections.Where(s => s.Name == ".rdata"))
        {
            byte[] data = ReadSectionBytes(mem, sec, 0x0200_0000u);
            for (int off = 0; off + 24 <= data.Length; off += 4)
            {
                uint sig = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(off, 4));
                if (sig != 1) continue;

                uint tdRva = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(off + 12, 4));
                if (!tdByRva.TryGetValue(tdRva, out var desc)) continue;

                uint colRva = sec.VirtualAddress + (uint)off;
                uint selfRva = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(off + 20, 4));
                if (selfRva == colRva)
                    colToDesc[mem.ModuleBase + colRva] = desc;
            }
        }

        if (colToDesc.Count == 0) return [];

        // Pass 2: find vtable[-1] pointer slots in .rdata holding colAddr; vtable starts at ptrAddr + 8
        var results = new List<VtableResolutionMatch>();
        foreach (var sec in sections.Where(s => s.Name == ".rdata"))
        {
            byte[] data = ReadSectionBytes(mem, sec, 0x0200_0000u);
            for (int off = 0; off + 16 <= data.Length; off += 8)
            {
                ulong ptr = BinaryPrimitives.ReadUInt64LittleEndian(data.AsSpan(off, 8));
                if (colToDesc.TryGetValue(ptr, out var desc))
                {
                    uint vtableRva = sec.VirtualAddress + (uint)off + 8;
                    results.Add(new VtableResolutionMatch(desc.MangledName, ptr, mem.ModuleBase + vtableRva, vtableRva));
                }
            }
        }
        return results;
    }

    /// <summary>
    /// Scans .data for static pointer slots holding vector { begin, end } arrays of heap object pointers whose first QWORD is a resolved vtable.
    /// </summary>
    public static IReadOnlyList<StaticVectorRootMatch> DiscoverStaticPointerVectors(
        IMemoryChannel mem,
        IReadOnlyList<PeSectionInfo> sections,
        IReadOnlySet<ulong> targetVtables,
        int minElements = 1)
    {
        if (targetVtables.Count == 0) return [];
        var matches = new List<StaticVectorRootMatch>();
        Span<byte> vecHdr = stackalloc byte[16];

        foreach (var sec in sections.Where(s => s.Name == ".data"))
        {
            byte[] data = ReadSectionBytes(mem, sec, 0x0200_0000u);
            for (int off = 0; off + 8 <= data.Length; off += 8)
            {
                ulong vecPtr = BinaryPrimitives.ReadUInt64LittleEndian(data.AsSpan(off, 8));
                if (vecPtr < 0x10000 || !mem.TryReadBytes(vecPtr, vecHdr)) continue;

                ulong begin = BinaryPrimitives.ReadUInt64LittleEndian(vecHdr[..8]);
                ulong end = BinaryPrimitives.ReadUInt64LittleEndian(vecHdr[8..16]);
                if (begin < 0x10000 || end <= begin || end - begin > 8UL * 200_000UL || (end - begin) % 8 != 0)
                    continue;

                int count = (int)((end - begin) / 8UL);
                if (count < minElements) continue;

                ulong firstObj = mem.ReadUInt64(begin);
                if (firstObj < 0x10000) continue;
                ulong objVtable = mem.ReadUInt64(firstObj);
                if (targetVtables.Contains(objVtable))
                {
                    uint vtableRva = objVtable >= mem.ModuleBase ? (uint)(objVtable - mem.ModuleBase) : 0;
                    matches.Add(new StaticVectorRootMatch(sec.VirtualAddress + (uint)off, count, vtableRva));
                }
            }
        }
        return matches;
    }

    static byte[] ReadSectionBytes(IMemoryChannel mem, PeSectionInfo sec, uint maxBytes)
    {
        int len = (int)Math.Min(sec.VirtualSize, maxBytes);
        if (len <= 0) return [];
        byte[] buf = new byte[len];
        int chunk = 0x10000;
        for (int cursor = 0; cursor < len; cursor += chunk)
        {
            int slice = Math.Min(chunk, len - cursor);
            mem.TryReadBytes(mem.ModuleBase + sec.VirtualAddress + (uint)cursor, buf.AsSpan(cursor, slice));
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
    public static CalibrationReport CalibrateFromChannel(IMemoryChannel mem, CalibrationAnchors? anchors = null)
    {
        var sections = Fm27RuntimeScanner.ReadPeSections(mem);
        var descriptors = Fm27RuntimeScanner.DiscoverRttiTypeDescriptors(
            mem, sections, ["PLAYER", "CLUB", "TEAM", "NATION", "COMP", "STADIUM", "STAFF"]);
        var vtables = Fm27RuntimeScanner.ResolveVtablesFromRtti(mem, sections, descriptors);

        var targetSet = vtables.Select(v => v.VtableAddress).ToHashSet();
        var staticVectors = Fm27RuntimeScanner.DiscoverStaticPointerVectors(mem, sections, targetSet);

        var dateCandidates = new List<uint>();
        if (anchors?.KnownGameDate is { } knownDate)
        {
            uint encoded = SiBinaryCodec.EncodePackedDate(knownDate);
            byte[] fullProbe = new byte[0x900];
            byte[] smallProbe = new byte[0x100];
            foreach (var sec in sections.Where(s => s.Name == ".data"))
            {
                int len = (int)Math.Min(sec.VirtualSize, 0x0100_0000u);
                byte[] ptrBuf = new byte[len];
                if (mem.TryReadBytes(mem.ModuleBase + sec.VirtualAddress, ptrBuf))
                {
                    for (int off = 0; off + 8 <= len; off += 8)
                    {
                        ulong ptr = BinaryPrimitives.ReadUInt64LittleEndian(ptrBuf.AsSpan(off, 8));
                        if (ptr < 0x10000) continue;
                        Span<byte> activeProbe = mem.TryReadBytes(ptr, fullProbe)
                            ? fullProbe
                            : (mem.TryReadBytes(ptr, smallProbe) ? smallProbe : Span<byte>.Empty);
                        if (activeProbe.IsEmpty) continue;
                        for (int pOff = 0; pOff + 4 <= activeProbe.Length; pOff += 4)
                        {
                            if (BinaryPrimitives.ReadUInt32LittleEndian(activeProbe.Slice(pOff, 4)) == encoded)
                            {
                                dateCandidates.Add(sec.VirtualAddress + (uint)off);
                                break;
                            }
                        }
                    }
                }
            }
        }

        string profileJson = BuildProfileJson(mem, vtables, staticVectors, dateCandidates);
        return new CalibrationReport(
            mem.ModuleName, mem.PeTimestamp, mem.ModuleSize,
            sections, descriptors, vtables, staticVectors, dateCandidates, profileJson);
    }

    static string BuildProfileJson(
        IMemoryChannel mem,
        IReadOnlyList<VtableResolutionMatch> vtables,
        IReadOnlyList<StaticVectorRootMatch> staticVectors,
        IReadOnlyList<uint> dateCandidates)
    {
        string asmJson;
        var asm = Assembly.GetExecutingAssembly();
        using (var s = asm.GetManifestResourceStream("ShinryoOrigin.Core.data.profile-schema.example.json")!)
        using (var r = new StreamReader(s))
            asmJson = r.ReadToEnd();

        var root = JsonNode.Parse(asmJson)!.AsObject();
        var vtableArr = new JsonArray();
        foreach (var v in vtables.Where(x => x.MangledName.Contains("PLAYER", StringComparison.OrdinalIgnoreCase)).Take(4))
            vtableArr.Add((JsonNode)JsonValue.Create($"0x{v.VtableRva:X}")!);

        var primaryVec = staticVectors.OrderByDescending(v => v.ElementCount).FirstOrDefault();
        var buildObj = new JsonObject
        {
            ["build"] = $"calibrated-{DateTime.UtcNow:yyyyMMdd}",
            ["store"] = "Local",
            ["moduleName"] = mem.ModuleName,
            ["peTimestamp"] = $"0x{mem.PeTimestamp:X}",
            ["imageSize"] = $"0x{mem.ImageSizeString()}",
            ["gameDateRva"] = dateCandidates.Count > 0 ? $"0x{dateCandidates[0]:X}" : "0x0",
            ["playerListRva"] = primaryVec is not null ? $"0x{primaryVec.RootRva:X}" : "0x0",
            ["playerListBegin"] = "0x0",
            ["playerListEnd"] = "0x8",
            ["playerVtables"] = vtableArr,
        };
        var builds = new JsonArray { (JsonNode)buildObj };
        root["builds"] = builds;
        return root.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
    }

    static string ImageSizeString(this IMemoryChannel mem) => mem.ModuleSize.ToString("X");
}
