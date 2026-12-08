using System.Buffers.Binary;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace ShinryoOrigin.Core.Memory;

/// <summary>100% original Windows Toolhelp + ReadProcessMemory/WriteProcessMemory channel targeting FM27.</summary>
public sealed partial class Win32MemoryChannel : IMemoryChannel
{
    const uint Th32csSnapProcess = 0x00000002;
    const uint Th32csSnapModule = 0x00000008;
    const uint Th32csSnapModule32 = 0x00000010;
    const uint ProcessVmRead = 0x0010;
    const uint ProcessVmWrite = 0x0020;
    const uint ProcessVmOperation = 0x0008;
    const uint ProcessQueryInformation = 0x0400;
    static readonly nint InvalidHandle = new(-1);

    readonly nint _processHandle;
    readonly object _handleGate = new();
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
            lock (_handleGate)
            {
                return !_disposed
                    && _processHandle != 0
                    && _processHandle != InvalidHandle
                    && GetExitCodeProcess(_processHandle, out uint exitCode)
                    && exitCode == 259u; // STILL_ACTIVE
            }
        }
    }

    Win32MemoryChannel(int pid, string processName, nint processHandle, ulong moduleBase, uint moduleSize, uint peTimestamp, string moduleName)
    {
        ProcessId = pid;
        ProcessName = processName;
        _processHandle = processHandle;
        ModuleBase = moduleBase;
        ModuleSize = moduleSize;
        PeTimestamp = peTimestamp;
        ModuleName = moduleName;
    }

    public static bool IsFootballManagerProcessName(string exeName)
    {
        string name = Path.GetFileNameWithoutExtension(exeName).ToLowerInvariant();
        return name is "fm" or "fm27" or "footballmanager27" or "football manager 27";
    }

    public static bool IsGameProcessRunning()
    {
        if (!OperatingSystem.IsWindows()) return false;
        nint snap = 0;
        try
        {
            snap = CreateToolhelp32Snapshot(Th32csSnapProcess, 0);
            if (snap == InvalidHandle || snap == 0)
                return false;

            var entry = new ProcessEntry32W { dwSize = (uint)Marshal.SizeOf<ProcessEntry32W>() };
            if (!Process32FirstW(snap, ref entry))
                return false;
            do
            {
                if (IsFootballManagerProcessName(entry.GetExeName()))
                    return true;
            }
            while (Process32NextW(snap, ref entry));
            return false;
        }
        catch
        {
            return false;
        }
        finally
        {
            if (snap != 0 && snap != InvalidHandle)
                CloseHandle(snap);
        }
    }

    public static Win32MemoryChannel Attach(string targetModuleName = "game_plugin.dll")
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Live Windows memory attachment is only available on Windows.");

        var candidates = FindGameProcesses();
        Exception? lastErr = null;
        foreach (var (pid, procName) in candidates)
        {
            nint handle = OpenProcess(ProcessVmRead | ProcessVmWrite | ProcessVmOperation | ProcessQueryInformation, false, pid);
            if (handle == 0 || handle == InvalidHandle)
            {
                lastErr = new Win32Exception(Marshal.GetLastWin32Error(), $"Failed to open {procName} (PID {pid}). Run as Administrator if protected.");
                continue;
            }

            try
            {
                if (TryFindModule(pid, targetModuleName, out ulong modBase, out uint modSize, out string modName))
                {
                    uint timestamp = ReadPeTimestamp(handle, modBase);
                    return new Win32MemoryChannel(pid, procName, handle, modBase, modSize, timestamp, modName);
                }
                CloseHandle(handle);
                lastErr = new InvalidOperationException($"Module {targetModuleName} was not found in FM27 process {pid}.");
            }
            catch (Exception ex)
            {
                CloseHandle(handle);
                lastErr = ex;
            }
        }
        throw lastErr ?? new InvalidOperationException($"Football Manager 27 process ({targetModuleName}) was not found.");
    }

    static List<(int Pid, string Name)> FindGameProcesses()
    {
        nint snap = CreateToolhelp32Snapshot(Th32csSnapProcess, 0);
        if (snap == InvalidHandle || snap == 0)
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Unable to enumerate Windows processes.");
        try
        {
            var found = new List<(int Pid, string Name)>();
            var entry = new ProcessEntry32W { dwSize = (uint)Marshal.SizeOf<ProcessEntry32W>() };
            if (!Process32FirstW(snap, ref entry))
                throw new InvalidOperationException("Football Manager 27 process is not running.");
            do
            {
                string exe = entry.GetExeName();
                if (IsFootballManagerProcessName(exe))
                    found.Add(((int)entry.th32ProcessID, exe));
            }
            while (Process32NextW(snap, ref entry));

            if (found.Count == 0)
                throw new InvalidOperationException("Football Manager 27 process (fm.exe / fm27.exe) was not found.");
            return found;
        }
        finally
        {
            CloseHandle(snap);
        }
    }

    static bool TryFindModule(int pid, string targetModuleName, out ulong baseAddr, out uint modSize, out string modName)
    {
        baseAddr = 0;
        modSize = 0;
        modName = "";
        nint snap = CreateToolhelp32Snapshot(Th32csSnapModule | Th32csSnapModule32, (uint)pid);
        if (snap == InvalidHandle || snap == 0)
            return false;
        try
        {
            var mod = new ModuleEntry32W { dwSize = (uint)Marshal.SizeOf<ModuleEntry32W>() };
            if (!Module32FirstW(snap, ref mod))
                return false;
            do
            {
                string name = mod.GetModuleName();
                if (name.Equals(targetModuleName, StringComparison.OrdinalIgnoreCase))
                {
                    unsafe { baseAddr = (ulong)mod.modBaseAddr; }
                    modSize = mod.modBaseSize;
                    modName = name;
                    return true;
                }
            }
            while (Module32NextW(snap, ref mod));
            return false;
        }
        finally
        {
            CloseHandle(snap);
        }
    }

    static uint ReadPeTimestamp(nint handle, ulong moduleBase)
    {
        byte[] header = new byte[0x400];
        if (!ReadProcessMemory(handle, (nint)moduleBase, header, header.Length, out _))
            return 0;
        if (header[0] != (byte)'M' || header[1] != (byte)'Z') return 0;
        int lfanew = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(0x3C, 4));
        if (lfanew < 0 || lfanew + 0x10 > header.Length) return 0;
        if (header[lfanew] != (byte)'P' || header[lfanew + 1] != (byte)'E') return 0;
        return BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(lfanew + 8, 4));
    }

    public bool TryReadBytes(ulong address, Span<byte> buffer)
    {
        if (address < 0x10000 || buffer.IsEmpty) return false;
        lock (_handleGate)
        {
            if (_disposed) return false;
            unsafe
            {
                fixed (byte* ptr = buffer)
                {
                    return ReadProcessMemory(_processHandle, (nint)address, ptr, buffer.Length, out nint read)
                        && read == buffer.Length;
                }
            }
        }
    }

    public bool TryWriteBytes(ulong address, ReadOnlySpan<byte> data)
    {
        if (address < 0x10000 || data.IsEmpty) return false;
        lock (_handleGate)
        {
            if (_disposed) return false;
            unsafe
            {
                fixed (byte* ptr = data)
                {
                    return WriteProcessMemory(_processHandle, (nint)address, ptr, data.Length, out nint written)
                        && written == data.Length;
                }
            }
        }
    }

    public IReadOnlyList<MemoryRegionInfo> EnumerateReadableRegions()
    {
        lock (_handleGate)
        {
            if (_disposed) return [];
            const uint MemCommit = 0x1000;
            const uint PageNoAccess = 0x01;
            const uint PageGuard = 0x100;
            const uint PageReadWrite = 0x04;
            const uint PageWriteCopy = 0x08;
            const uint PageExecuteReadWrite = 0x40;
            const uint PageExecuteWriteCopy = 0x80;

            var list = new List<MemoryRegionInfo>();
            ulong cursor = 0x10000;
            const ulong MaxUserAddr = 0x7FFF_FFFF_0000UL;
            nuint structSize = (nuint)Marshal.SizeOf<MemoryBasicInformation64>();

            while (cursor < MaxUserAddr)
            {
                if (VirtualQueryEx(_processHandle, (nint)cursor, out var mbi, structSize) == 0)
                    break;

                ulong regionSize = mbi.RegionSize;
                if (regionSize == 0) break;

                bool readable = mbi.State == MemCommit
                    && (mbi.Protect & PageNoAccess) == 0
                    && (mbi.Protect & PageGuard) == 0;
                if (readable)
                {
                    bool writable = (mbi.Protect & (PageReadWrite | PageWriteCopy | PageExecuteReadWrite | PageExecuteWriteCopy)) != 0;
                    list.Add(new MemoryRegionInfo(mbi.BaseAddress, regionSize, writable));
                }

                ulong next = mbi.BaseAddress + regionSize;
                if (next <= cursor) break;
                cursor = next;
            }
            return list;
        }
    }

    public void Dispose()
    {
        lock (_handleGate)
        {
            if (_disposed) return;
            _disposed = true;
            if (_processHandle != 0 && _processHandle != InvalidHandle)
                CloseHandle(_processHandle);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    unsafe struct ProcessEntry32W
    {
        public uint dwSize;
        public uint cntUsage;
        public uint th32ProcessID;
        public nuint th32DefaultHeapID;
        public uint th32ModuleID;
        public uint cntThreads;
        public uint th32ParentProcessID;
        public int pcPriClassBase;
        public uint dwFlags;
        public fixed char szExeFile[260];

        public readonly string GetExeName()
        {
            fixed (char* p = szExeFile) return new string(p);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    unsafe struct ModuleEntry32W
    {
        public uint dwSize;
        public uint th32ModuleID;
        public uint th32ProcessID;
        public uint GlblcntUsage;
        public uint ProccntUsage;
        public byte* modBaseAddr;
        public uint modBaseSize;
        public nint hModule;
        public fixed char szModule[256];
        public fixed char szExePath[260];

        public readonly string GetModuleName()
        {
            fixed (char* p = szModule) return new string(p);
        }
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial nint CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool Process32FirstW(nint hSnapshot, ref ProcessEntry32W lppe);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool Process32NextW(nint hSnapshot, ref ProcessEntry32W lppe);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool Module32FirstW(nint hSnapshot, ref ModuleEntry32W lpme);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool Module32NextW(nint hSnapshot, ref ModuleEntry32W lpme);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial nint OpenProcess(uint dwDesiredAccess, [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, int dwProcessId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ReadProcessMemory(nint hProcess, nint lpBaseAddress, [Out] byte[] lpBuffer, int nSize, out nint lpNumberOfBytesRead);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool ReadProcessMemory(nint hProcess, nint lpBaseAddress, byte* lpBuffer, int nSize, out nint lpNumberOfBytesRead);

    [StructLayout(LayoutKind.Sequential)]
    struct MemoryBasicInformation64
    {
        public ulong BaseAddress;
        public ulong AllocationBase;
        public uint AllocationProtect;
        public uint PartitionId;
        public ulong RegionSize;
        public uint State;
        public uint Protect;
        public uint Type;
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial nuint VirtualQueryEx(nint hProcess, nint lpAddress, out MemoryBasicInformation64 lpBuffer, nuint dwLength);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool WriteProcessMemory(nint hProcess, nint lpBaseAddress, byte* lpBuffer, int nSize, out nint lpNumberOfBytesWritten);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetExitCodeProcess(nint hProcess, out uint lpExitCode);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint hObject);
}
