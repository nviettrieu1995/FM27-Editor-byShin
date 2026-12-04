using System.Buffers.Binary;
using System.Reflection;
using System.Text;
using ShinryoOrigin.Core.Storage;

namespace ShinryoOrigin.Core.Memory;

public sealed record PeSectionInfo(string Name, uint VirtualAddress, uint VirtualSize);

public sealed record RttiDescriptorMatch(string MangledName, ulong DescriptorAddress, uint Rva);

/// <summary>
/// Clean-room PE32+ section parser and MSVC x64 RTTI TypeDescriptor scanner.
/// Operates purely at runtime on the user's own game process without shipping external offset tables.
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
