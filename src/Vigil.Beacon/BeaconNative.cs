using System;
using System.Runtime.InteropServices;

namespace Vigil.Beacon;

/// <summary>P/Invoke for walking the process ancestry and reading a process creation time.</summary>
internal static class BeaconNative
{
    private const uint TH32CS_SNAPPROCESS = 0x00000002;
    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PROCESSENTRY32W
    {
        public uint dwSize;
        public uint cntUsage;
        public uint th32ProcessID;
        public IntPtr th32DefaultHeapID;
        public uint th32ModuleID;
        public uint cntThreads;
        public uint th32ParentProcessID;
        public int pcPriClassBase;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szExeFile;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool Process32FirstW(IntPtr hSnapshot, ref PROCESSENTRY32W lppe);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool Process32NextW(IntPtr hSnapshot, ref PROCESSENTRY32W lppe);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetProcessTimes(IntPtr hProcess, out long creation, out long exit, out long kernel, out long user);

    /// <summary>
    /// Walks up from the current process to the nearest ancestor named <c>claude.exe</c>
    /// (hooks run shell-wrapped, so the direct parent is never claude). Returns its PID and
    /// creation FILETIME, or (0, 0) if none is found.
    /// </summary>
    public static (int Pid, long CreatedFileTime) FindClaudeAncestor()
    {
        var parent = new System.Collections.Generic.Dictionary<int, int>();
        var name = new System.Collections.Generic.Dictionary<int, string>();

        IntPtr snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
        if (snap == IntPtr.Zero || snap == new IntPtr(-1)) return (0, 0);
        try
        {
            var e = new PROCESSENTRY32W { dwSize = (uint)Marshal.SizeOf<PROCESSENTRY32W>() };
            if (!Process32FirstW(snap, ref e)) return (0, 0);
            do
            {
                parent[(int)e.th32ProcessID] = (int)e.th32ParentProcessID;
                name[(int)e.th32ProcessID] = e.szExeFile;
            }
            while (Process32NextW(snap, ref e));
        }
        finally { CloseHandle(snap); }

        int pid = Environment.ProcessId;
        for (int i = 0; i < 24 && pid > 0; i++)
        {
            if (name.TryGetValue(pid, out var n) &&
                string.Equals(n, "claude.exe", StringComparison.OrdinalIgnoreCase))
            {
                return (pid, CreationTime(pid));
            }
            if (!parent.TryGetValue(pid, out var p) || p == pid) break;
            pid = p;
        }
        return (0, 0);
    }

    private static long CreationTime(int pid)
    {
        IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
        if (h == IntPtr.Zero) return 0;
        try { return GetProcessTimes(h, out long c, out _, out _, out _) ? c : 0; }
        finally { CloseHandle(h); }
    }
}
