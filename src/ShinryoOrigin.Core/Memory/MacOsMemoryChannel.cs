using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;

namespace ShinryoOrigin.Core.Memory;

/// <summary>100% original macOS Mach VM (task_for_pid / mach_vm_read_overwrite / mach_vm_write) channel targeting FM27.</summary>
public sealed partial class MacOsMemoryChannel : IMemoryChannel
{
    const int TaskDyldInfoFlavor = 17;
    const int TaskDyldInfoCount = 5; // 20 bytes / 4
    const int TaskDyldAllImageInfo64 = 1;
    const int VmRegionBasicInfo64Flavor = 9;
    const int VmRegionBasicInfoCount64 = 9; // 36 bytes / 4
    const int VmProtRead = 0x01;
    const int VmProtWrite = 0x02;
    const int VmProtCopy = 0x10;
    const int KernProtectionFailure = 2;
    const int MaxProcPathBytes = 4096;
    const int Eperm = 1;

    const uint MachO64Magic = 0xFEEDFACFu;
    const uint LcSegment64 = 0x19u;
    const uint LcUuid = 0x1Bu;

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    internal struct VmRegionBasicInfoData64
    {
        public int Protection;
        public int MaxProtection;
        public uint Inheritance;
        public uint Shared;
        public uint Reserved;
        public ulong Offset;
        public int Behavior;
        public ushort UserWiredCount;
        public ushort Padding;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    internal struct TaskDyldInfo
    {
        public ulong AllImageInfoAddr;
        public ulong AllImageInfoSize;
        public int AllImageInfoFormat;
    }

    readonly uint _taskPort;
    readonly object _portGate = new();
    volatile bool _disposed;

    public int ProcessId { get; }
    public string ProcessName { get; }
    public ulong ModuleBase { get; }
    public uint ModuleSize { get; }
    public uint PeTimestamp { get; }
    public string ModuleName { get; }

    public bool IsAlive
    {
        get
        {
            lock (_portGate)
            {
                if (_disposed || _taskPort == 0) return false;
                int rc = KillProcess(ProcessId, 0);
                if (!(rc == 0 || Marshal.GetLastPInvokeError() == Eperm))
                    return false;
                uint infoCount = TaskDyldInfoCount;
                return TaskInfoDyld(_taskPort, TaskDyldInfoFlavor, out _, ref infoCount) == 0;
            }
        }
    }

    MacOsMemoryChannel(int pid, string processName, uint taskPort, ulong moduleBase, uint moduleSize, uint moduleStamp, string moduleName)
    {
        ProcessId = pid;
        ProcessName = processName;
        _taskPort = taskPort;
        ModuleBase = moduleBase;
        ModuleSize = moduleSize;
        PeTimestamp = moduleStamp;
        ModuleName = moduleName;
    }

    public static bool IsMacFootballManagerProcessPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        string normalized = path.Replace('\\', '/');
        string exe = Path.GetFileNameWithoutExtension(normalized).ToLowerInvariant();
        if (exe is "fm" or "fm27" or "footballmanager27" or "football manager 27" or "football manager 27 touch" or "fm27 touch")
            return true;

        return normalized.Contains("/fm.app/Contents/MacOS/", StringComparison.OrdinalIgnoreCase)
            || normalized.Contains("/Football Manager 27.app/Contents/MacOS/", StringComparison.OrdinalIgnoreCase)
            || normalized.Contains("/Football Manager 27 Touch.app/Contents/MacOS/", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsGameProcessRunning()
    {
        if (!OperatingSystem.IsMacOS()) return false;
        try
        {
            return FindGameProcesses().Count > 0;
        }
        catch
        {
            return false;
        }
    }

    public static int GetTargetModulePriority(string imagePath, string targetModuleName)
    {
        if (string.IsNullOrWhiteSpace(imagePath)) return 0;
        string norm = imagePath.Replace('\\', '/');
        string file = Path.GetFileName(norm);
        string targetStem = Path.GetFileNameWithoutExtension(targetModuleName);

        bool targetIsGameAssembly = string.Equals(targetStem, "GameAssembly", StringComparison.OrdinalIgnoreCase);
        if (!targetIsGameAssembly
            && (string.Equals(file, targetModuleName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(file, targetStem, StringComparison.OrdinalIgnoreCase)))
        {
            return 3;
        }

        if (file.Equals("game_plugin", StringComparison.OrdinalIgnoreCase)
            || file.Equals("libgame_plugin.dylib", StringComparison.OrdinalIgnoreCase)
            || norm.Contains("/game_plugin.bundle/Contents/MacOS/", StringComparison.OrdinalIgnoreCase))
        {
            return 2;
        }

        if (file.Equals("GameAssembly.dylib", StringComparison.OrdinalIgnoreCase))
            return targetIsGameAssembly ? 3 : 1;

        return 0;
    }

    public static bool IsTargetModuleMatch(string imagePath, string targetModuleName) =>
        GetTargetModulePriority(imagePath, targetModuleName) > 0;

    public static MacOsMemoryChannel Attach(string targetModuleName = "game_plugin")
    {
        if (!OperatingSystem.IsMacOS())
            throw new PlatformNotSupportedException("Live macOS Mach VM memory attachment is only available on macOS.");

        var candidates = FindGameProcesses();
        Exception? lastErr = null;
        uint selfTask = MachTaskSelf();

        foreach (var (pid, procPath) in candidates)
        {
            int kr = TaskForPid(selfTask, pid, out uint taskPort);
            if (kr != 0 || taskPort == 0)
            {
                lastErr = new InvalidOperationException(
                    $"macOS refused task_for_pid on {Path.GetFileName(procPath)} (PID {pid}, kern_return={kr}). " +
                    "On Apple Silicon / macOS, Steam/desktop builds require debugger entitlement or elevated rights, " +
                    "and Apple Arcade Touch is sandboxed by macOS.");
                continue;
            }

            try
            {
                if (TryFindModule(taskPort, targetModuleName, out ulong modBase, out uint modSize, out uint stamp, out string modName))
                {
                    return new MacOsMemoryChannel(pid, Path.GetFileName(procPath), taskPort, modBase, modSize, stamp, modName);
                }

                MachPortDeallocate(selfTask, taskPort);
                lastErr = new InvalidOperationException($"Module {targetModuleName} was not loaded in FM27 process {pid}.");
            }
            catch (Exception ex)
            {
                MachPortDeallocate(selfTask, taskPort);
                lastErr = ex;
            }
        }

        throw lastErr ?? new InvalidOperationException("Football Manager 27 macOS process was not found.");
    }

    static List<(int Pid, string Path)> FindGameProcesses()
    {
        int bytesNeeded = ProcListAllPids(nint.Zero, 0);
        if (bytesNeeded <= 0)
            return [];

        int capacity = bytesNeeded / sizeof(int) + 64;
        int[] pids = new int[capacity];
        int actualBytes = ProcListAllPids(pids, capacity * sizeof(int));
        if (actualBytes <= 0)
            return [];

        int count = actualBytes / sizeof(int);
        var list = new List<(int Pid, string Path)>();
        byte[] pathBuf = new byte[MaxProcPathBytes];

        for (int i = 0; i < count; i++)
        {
            int pid = pids[i];
            if (pid <= 0) continue;
            int len = ProcPidPath(pid, pathBuf, (uint)pathBuf.Length);
            if (len <= 0) continue;

            string fullPath = Encoding.UTF8.GetString(pathBuf, 0, len);
            if (IsMacFootballManagerProcessPath(fullPath))
                list.Add((pid, fullPath));
        }
        return list;
    }

    static bool TryFindModule(uint taskPort, string targetModuleName, out ulong modBase, out uint modSize, out uint stamp, out string modName)
    {
        modBase = 0;
        modSize = 0;
        stamp = 0;
        modName = targetModuleName;

        uint infoCount = TaskDyldInfoCount;
        int kr = TaskInfoDyld(taskPort, TaskDyldInfoFlavor, out var dyldInfo, ref infoCount);
        if (kr != 0 || dyldInfo.AllImageInfoFormat != TaskDyldAllImageInfo64 || dyldInfo.AllImageInfoAddr < 0x10000)
            return false;

        Span<byte> hdr = stackalloc byte[16];
        if (!TryReadTaskBytes(taskPort, dyldInfo.AllImageInfoAddr, hdr))
            return false;

        uint infoArrayCount = BinaryPrimitives.ReadUInt32LittleEndian(hdr[4..8]);
        ulong infoArrayPtr = BinaryPrimitives.ReadUInt64LittleEndian(hdr[8..16]);
        if (infoArrayPtr < 0x10000 || infoArrayCount == 0 || infoArrayCount > 16384)
            return false;

        int arrayBytes = checked((int)infoArrayCount * 24);
        byte[] entries = new byte[arrayBytes];
        if (!TryReadTaskBytesPageSafe(taskPort, infoArrayPtr, entries))
            return false;

        int bestPrio = 0;
        ulong bestAddr = 0;
        string bestName = "";
        for (int i = 0; i < infoArrayCount; i++)
        {
            int off = i * 24;
            ulong loadAddr = BinaryPrimitives.ReadUInt64LittleEndian(entries.AsSpan(off, 8));
            ulong filePathPtr = BinaryPrimitives.ReadUInt64LittleEndian(entries.AsSpan(off + 8, 8));
            if (loadAddr < 0x10000 || filePathPtr < 0x10000) continue;

            string imgPath = ReadCStringFromTask(taskPort, filePathPtr);
            int prio = GetTargetModulePriority(imgPath, targetModuleName);
            if (prio <= bestPrio) continue;

            bestPrio = prio;
            bestAddr = loadAddr;
            bestName = Path.GetFileName(imgPath);
            if (bestPrio == 3) break;
        }

        if (bestPrio == 0) return false;
        modBase = bestAddr;
        modName = bestName;
        ReadMachOModuleMetadata(taskPort, bestAddr, out modSize, out stamp);
        return true;
    }

    static string ReadCStringFromTask(uint taskPort, ulong addr, int maxLen = 1024)
    {
        if (addr < 0x10000 || maxLen <= 0) return "";
        byte[] result = new byte[maxLen];
        int collected = 0;
        byte[] tmp = new byte[256];

        while (collected < maxLen)
        {
            ulong cur = addr + (ulong)collected;
            int pageAvail = (int)(0x1000UL - (cur & 0xFFFUL));
            int toRead = Math.Min(maxLen - collected, Math.Min(tmp.Length, pageAvail));
            if (toRead <= 0) toRead = 1;
            if (!TryReadTaskBytes(taskPort, cur, tmp.AsSpan(0, toRead)))
                break;

            int nul = Array.IndexOf(tmp, (byte)0, 0, toRead);
            if (nul >= 0)
            {
                Buffer.BlockCopy(tmp, 0, result, collected, nul);
                collected += nul;
                break;
            }
            Buffer.BlockCopy(tmp, 0, result, collected, toRead);
            collected += toRead;
        }

        return collected > 0 ? Encoding.UTF8.GetString(result, 0, collected) : "";
    }

    static bool TryReadTaskBytesPageSafe(uint taskPort, ulong address, Span<byte> buffer)
    {
        int offset = 0;
        while (offset < buffer.Length)
        {
            ulong cur = address + (ulong)offset;
            int pageAvail = (int)(0x1000UL - (cur & 0xFFFUL));
            int slice = Math.Min(buffer.Length - offset, pageAvail > 0 ? pageAvail : 0x1000);
            if (!TryReadTaskBytes(taskPort, cur, buffer.Slice(offset, slice)))
                return false;
            offset += slice;
        }
        return true;
    }

    static void ReadMachOModuleMetadata(uint taskPort, ulong moduleBase, out uint moduleSize, out uint uuidStamp)
    {
        moduleSize = 0;
        uuidStamp = 0;
        byte[] machHdr = new byte[32];
        if (!TryReadTaskBytes(taskPort, moduleBase, machHdr)) return;
        if (BinaryPrimitives.ReadUInt32LittleEndian(machHdr.AsSpan(0, 4)) != MachO64Magic) return;

        uint ncmds = BinaryPrimitives.ReadUInt32LittleEndian(machHdr.AsSpan(16, 4));
        uint sizeofcmds = BinaryPrimitives.ReadUInt32LittleEndian(machHdr.AsSpan(20, 4));
        uint totalNeeded = (uint)Math.Min(0x40000UL, 32UL + sizeofcmds);
        if (totalNeeded <= 32) return;

        byte[] hdr = new byte[totalNeeded];
        Array.Copy(machHdr, hdr, 32);
        if (!TryReadTaskBytesPageSafe(taskPort, moduleBase + 32, hdr.AsSpan(32))) return;

        int limit = hdr.Length;
        int cursor = 32;
        ulong maxEnd = 0;
        ulong textVmAddr = ulong.MaxValue;

        for (uint i = 0; i < ncmds && cursor + 8 <= limit; i++)
        {
            uint cmd = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(cursor, 4));
            uint cmdsize = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(cursor + 4, 4));
            if (cmdsize < 8 || cursor + cmdsize > limit) break;

            if (cmd == LcSegment64 && cmdsize >= 72)
            {
                string segName = Encoding.ASCII.GetString(hdr, cursor + 8, 16).TrimEnd('\0');
                ulong vmaddr = BinaryPrimitives.ReadUInt64LittleEndian(hdr.AsSpan(cursor + 24, 8));
                ulong vmsize = BinaryPrimitives.ReadUInt64LittleEndian(hdr.AsSpan(cursor + 32, 8));
                if (segName == "__TEXT") textVmAddr = vmaddr;
                if (segName != "__PAGEZERO" && vmsize > 0)
                {
                    ulong end = vmaddr + vmsize;
                    if (end > maxEnd) maxEnd = end;
                }
            }
            else if (cmd == LcUuid && cmdsize >= 24)
            {
                uint p0 = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(cursor + 8, 4));
                uint p1 = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(cursor + 12, 4));
                uint p2 = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(cursor + 16, 4));
                uint p3 = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(cursor + 20, 4));
                uuidStamp = p0 ^ p1 ^ p2 ^ p3;
            }

            cursor += (int)cmdsize;
        }

        if (textVmAddr != ulong.MaxValue && maxEnd > textVmAddr)
        {
            ulong span = maxEnd - textVmAddr;
            moduleSize = span > uint.MaxValue ? uint.MaxValue : (uint)span;
        }
    }

    static unsafe bool TryReadTaskBytes(uint taskPort, ulong address, Span<byte> buffer)
    {
        if (buffer.IsEmpty) return true;
        fixed (byte* ptr = buffer)
        {
            int kr = MachVmReadOverwrite(taskPort, address, (ulong)buffer.Length, (ulong)(nint)ptr, out ulong outSize);
            return kr == 0 && outSize == (ulong)buffer.Length;
        }
    }

    public unsafe bool TryReadBytes(ulong address, Span<byte> buffer)
    {
        if (_disposed || address < 0x10000 || buffer.IsEmpty) return false;
        lock (_portGate)
        {
            if (_disposed || _taskPort == 0) return false;
            fixed (byte* ptr = buffer)
            {
                int kr = MachVmReadOverwrite(_taskPort, address, (ulong)buffer.Length, (ulong)(nint)ptr, out ulong outSize);
                return kr == 0 && outSize == (ulong)buffer.Length;
            }
        }
    }

    public unsafe bool TryWriteBytes(ulong address, ReadOnlySpan<byte> data)
    {
        if (_disposed || address < 0x10000 || data.IsEmpty) return false;
        lock (_portGate)
        {
            if (_disposed || _taskPort == 0) return false;
            fixed (byte* ptr = data)
            {
                int kr = MachVmWrite(_taskPort, address, (ulong)(nint)ptr, (uint)data.Length);
                if (kr == 0) return true;
                if (kr == KernProtectionFailure)
                {
                    ulong pageBase = address & ~0xFFFUL;
                    ulong endAddr = address + (ulong)data.Length;
                    ulong protectLen = ((endAddr - pageBase + 0xFFFUL) & ~0xFFFUL);
                    int pkr = MachVmProtect(_taskPort, pageBase, protectLen, 0, VmProtRead | VmProtWrite | VmProtCopy);
                    if (pkr == 0)
                        return MachVmWrite(_taskPort, address, (ulong)(nint)ptr, (uint)data.Length) == 0;
                }
                return false;
            }
        }
    }

    public IReadOnlyList<MemoryRegionInfo> EnumerateReadableRegions()
    {
        var regions = new List<MemoryRegionInfo>();
        if (_disposed) return regions;

        ulong addr = 0x10000;
        const ulong MaxUserAddr = 0x0000_7FFF_FFFF_FFFFUL;

        lock (_portGate)
        {
            while (addr < MaxUserAddr && !_disposed && _taskPort != 0)
            {
                ulong regionAddr = addr;
                uint count = VmRegionBasicInfoCount64;
                int kr = MachVmRegion64(_taskPort, ref regionAddr, out ulong regionSize, VmRegionBasicInfo64Flavor, out var info, ref count, out uint objName);
                if (objName != 0)
                    MachPortDeallocate(MachTaskSelf(), objName);
                if (kr != 0 || regionSize == 0) break;

                if ((info.Protection & VmProtRead) != 0)
                    regions.Add(new MemoryRegionInfo(regionAddr, regionSize, (info.Protection & VmProtWrite) != 0));

                ulong next = regionAddr + regionSize;
                if (next <= addr) break;
                addr = next;
            }
        }
        return regions;
    }

    public void Dispose()
    {
        lock (_portGate)
        {
            if (_disposed) return;
            _disposed = true;
            if (_taskPort != 0)
                MachPortDeallocate(MachTaskSelf(), _taskPort);
        }
    }

    [LibraryImport("/usr/lib/libSystem.B.dylib", EntryPoint = "task_self_trap")]
    private static partial uint MachTaskSelf();

    [LibraryImport("/usr/lib/libSystem.B.dylib", EntryPoint = "task_for_pid")]
    private static partial int TaskForPid(uint targetTport, int pid, out uint t);

    [LibraryImport("/usr/lib/libSystem.B.dylib", EntryPoint = "mach_port_deallocate")]
    private static partial int MachPortDeallocate(uint task, uint name);

    [LibraryImport("/usr/lib/libSystem.B.dylib", EntryPoint = "mach_vm_read_overwrite")]
    private static partial int MachVmReadOverwrite(uint targetTask, ulong address, ulong size, ulong data, out ulong outSize);

    [LibraryImport("/usr/lib/libSystem.B.dylib", EntryPoint = "mach_vm_write")]
    private static partial int MachVmWrite(uint targetTask, ulong address, ulong data, uint dataCnt);

    [LibraryImport("/usr/lib/libSystem.B.dylib", EntryPoint = "mach_vm_protect")]
    private static partial int MachVmProtect(uint targetTask, ulong address, ulong size, int setMaximum, int newProtection);

    [LibraryImport("/usr/lib/libSystem.B.dylib", EntryPoint = "mach_vm_region")]
    private static partial int MachVmRegion64(
        uint targetTask,
        ref ulong address,
        out ulong size,
        int flavor,
        out VmRegionBasicInfoData64 info,
        ref uint infoCnt,
        out uint objectName);

    [LibraryImport("/usr/lib/libSystem.B.dylib", EntryPoint = "task_info")]
    private static partial int TaskInfoDyld(
        uint targetTask,
        int flavor,
        out TaskDyldInfo taskInfoOut,
        ref uint taskInfoOutCnt);

    [LibraryImport("/usr/lib/libSystem.B.dylib", EntryPoint = "proc_listallpids")]
    private static partial int ProcListAllPids(nint buffer, int bufferSize);

    [LibraryImport("/usr/lib/libSystem.B.dylib", EntryPoint = "proc_listallpids")]
    private static partial int ProcListAllPids([Out] int[] buffer, int bufferSize);

    [LibraryImport("/usr/lib/libSystem.B.dylib", EntryPoint = "proc_pidpath")]
    private static partial int ProcPidPath(int pid, [Out] byte[] buffer, uint bufferSize);

    [LibraryImport("/usr/lib/libSystem.B.dylib", EntryPoint = "kill", SetLastError = true)]
    private static partial int KillProcess(int pid, int sig);
}
