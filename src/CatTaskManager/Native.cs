using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace CatTaskManager;

/// <summary>Windows calls for whole-system CPU/RAM, the foreground app and full-screen detection. No admin needed.</summary>
static class Native
{
    [StructLayout(LayoutKind.Sequential)] struct FILETIME { public uint Low, High; public ulong Value => ((ulong)High << 32) | Low; }
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetSystemTimes(out FILETIME idle, out FILETIME kernel, out FILETIME user);

    [StructLayout(LayoutKind.Sequential)]
    struct MEMORYSTATUSEX
    {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd, out RECT r);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hWnd, StringBuilder sb, int max);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr hMon, ref MONITORINFO mi);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int index);
    const int GWL_STYLE = -16; const long WS_CAPTION = 0x00C00000;

    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }

    static ulong lastIdle, lastTotal;

    /// <summary>Whole-machine CPU % since the previous call (first call returns 0).</summary>
    public static double CpuPercent()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user)) return 0;
        ulong total = kernel.Value + user.Value;   // kernel time includes idle time
        ulong dIdle = idle.Value - lastIdle, dTotal = total - lastTotal;
        bool first = lastTotal == 0;
        lastIdle = idle.Value; lastTotal = total;
        if (first || dTotal == 0) return 0;
        return Math.Clamp((1.0 - dIdle / (double)dTotal) * 100.0, 0, 100);
    }

    public static (double percent, ulong usedBytes, ulong totalBytes) Ram()
    {
        var m = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (!GlobalMemoryStatusEx(ref m) || m.ullTotalPhys == 0) return (0, 0, 0);
        ulong used = m.ullTotalPhys - m.ullAvailPhys;
        return (used * 100.0 / m.ullTotalPhys, used, m.ullTotalPhys);
    }

    public static (string? name, int pid) ForegroundProcess()
    {
        var h = GetForegroundWindow();
        if (h == IntPtr.Zero) return (null, 0);
        GetWindowThreadProcessId(h, out uint pid);
        try { using var p = Process.GetProcessById((int)pid); return (p.ProcessName, (int)pid); }
        catch { return (null, (int)pid); }
    }

    static readonly string[] shellClasses = { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd" };

    /// <summary>
    /// True when a game or other app covers the whole monitor: Windows says a full-screen D3D app or
    /// presentation is running, or the foreground window has no title bar and covers its whole monitor.
    /// </summary>
    public static bool FullScreenAppInFront(bool ignoreOwnWindows = true)
    {
        var h = GetForegroundWindow();
        if (h == IntPtr.Zero || !IsWindowVisible(h)) return false;
        GetWindowThreadProcessId(h, out uint pid);
        if (ignoreOwnWindows && pid == Environment.ProcessId) return false;

        var cls = new StringBuilder(64);
        GetClassName(h, cls, cls.Capacity);
        if (Array.IndexOf(shellClasses, cls.ToString()) >= 0) return false;

        if (SHQueryUserNotificationState(out int state) == 0 && (state == 3 /* D3D full screen */ || state == 4 /* presentation */))
            return true;

        // A normal maximised window still has a title bar; games and F11 full screen do not.
        if ((GetWindowLongPtr(h, GWL_STYLE).ToInt64() & WS_CAPTION) == WS_CAPTION) return false;
        if (!GetWindowRect(h, out var r)) return false;
        var mon = MonitorFromWindow(h, 2 /* nearest */);
        var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(mon, ref mi)) return false;
        var m = mi.rcMonitor;
        return r.Left <= m.Left && r.Top <= m.Top && r.Right >= m.Right && r.Bottom >= m.Bottom;
    }
}
