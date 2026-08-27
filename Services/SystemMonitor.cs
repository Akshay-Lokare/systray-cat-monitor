using System.Runtime.InteropServices;

namespace CatTaskRunner.Services;

/// <summary>
/// One reading of how busy the machine is right now, as plain percentages
/// (0-100) so the rest of the app doesn't need to know how they were measured.
/// </summary>
public readonly record struct SystemLoad(double CpuPercent, double RamPercent)
{
    /// <summary>
    /// The single number we use to decide how the cat should move. We take
    /// the worse of CPU/RAM rather than averaging, so a spike in either one
    /// is enough to make the cat react.
    /// </summary>
    public double Combined => Math.Max(CpuPercent, RamPercent);
}

/// <summary>
/// Reads live CPU and RAM usage straight from the Win32 API. Using raw
/// P/Invoke calls (instead of the PerformanceCounter NuGet package) keeps
/// the project dependency-free.
/// </summary>
public sealed class SystemMonitor
{
    // Cumulative CPU time from the previous reading, used to compute the
    // delta between two points in time (CPU "usage" only makes sense as a
    // rate, not an instantaneous value).
    private ulong _prevIdle;
    private ulong _prevKernel;
    private ulong _prevUser;
    private bool _hasBaseline;

    /// <summary>Takes one fresh reading of CPU% and RAM%.</summary>
    public SystemLoad GetCurrentLoad()
    {
        return new SystemLoad(ReadCpuPercent(), ReadRamPercent());
    }

    /// <summary>
    /// Windows doesn't hand you a "CPU usage" number directly - you sample
    /// the cumulative idle/kernel/user time twice and compare. The fraction
    /// of the elapsed time that wasn't idle is the usage percentage.
    /// </summary>
    private double ReadCpuPercent()
    {
        if (!GetSystemTimes(out var idleTime, out var kernelTime, out var userTime))
        {
            return 0;
        }

        ulong idle = ToUInt64(idleTime);
        ulong kernel = ToUInt64(kernelTime);
        ulong user = ToUInt64(userTime);

        if (!_hasBaseline)
        {
            // First call ever: nothing to compare against yet, so just
            // remember these values and report "idle" for now.
            (_prevIdle, _prevKernel, _prevUser) = (idle, kernel, user);
            _hasBaseline = true;
            return 0;
        }

        ulong idleDelta = idle - _prevIdle;
        // Windows' "kernel time" already includes idle time, so total busy
        // time is (kernel + user) - idle.
        ulong totalDelta = (kernel - _prevKernel) + (user - _prevUser);

        (_prevIdle, _prevKernel, _prevUser) = (idle, kernel, user);

        if (totalDelta == 0)
        {
            return 0;
        }

        double busyFraction = (double)(totalDelta - idleDelta) / totalDelta;
        return Math.Clamp(busyFraction * 100.0, 0, 100);
    }

    /// <summary>Windows already computes a 0-100 "memory load" percentage for us.</summary>
    private static double ReadRamPercent()
    {
        var status = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        return GlobalMemoryStatusEx(ref status) ? status.dwMemoryLoad : 0;
    }

    private static ulong ToUInt64(FILETIME time) =>
        ((ulong)(uint)time.dwHighDateTime << 32) | (uint)time.dwLowDateTime;

    [StructLayout(LayoutKind.Sequential)]
    private struct FILETIME
    {
        public uint dwLowDateTime;
        public uint dwHighDateTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemTimes(out FILETIME lpIdleTime, out FILETIME lpKernelTime, out FILETIME lpUserTime);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);
}
