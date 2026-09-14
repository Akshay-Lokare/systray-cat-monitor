using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using CatTaskRunner.Models;

namespace CatTaskRunner.Services;

/// <summary>
/// Reads live system metrics straight from the Win32 API (plus a couple of
/// BCL helpers for network/process info). No extra NuGet packages needed.
/// </summary>
public sealed class SystemMonitor
{
    // CPU: cumulative idle/kernel/user time from the previous reading, used
    // to compute the delta between two points in time.
    private ulong _prevIdle;
    private ulong _prevKernel;
    private ulong _prevUser;
    private bool _hasCpuBaseline;

    // Network: cumulative bytes sent/received from the previous reading,
    // plus when that reading was taken, so we can turn "total bytes ever"
    // into "bytes per second right now".
    private long _prevBytesReceived;
    private long _prevBytesSent;
    private long _prevNetworkTimestamp;
    private bool _hasNetworkBaseline;

    /// <summary>Takes one fresh reading of all tracked system metrics.</summary>
    public SystemStats GetCurrentStats()
    {
        double cpu = ReadCpuPercent();
        var memory = ReadMemoryStatus();
        var disk = ReadDiskUsage();
        var network = ReadNetworkThroughput();
        var power = ReadPowerStatus();
        int processCount = ReadProcessCount();

        return new SystemStats(
            cpu,
            CalculateRamPercent(memory.ullTotalPhys, memory.ullAvailPhys),
            memory.ullTotalPhys,
            memory.ullAvailPhys,
            memory.ullTotalPageFile,
            memory.ullAvailPageFile,
            disk.PercentUsed,
            disk.TotalBytes,
            disk.FreeBytes,
            network.DownBytesPerSec,
            network.UpBytesPerSec,
            processCount,
            TimeSpan.FromMilliseconds(GetTickCount64()),
            power.BatteryPercent,
            power.IsOnBattery,
            power.TimeRemaining);
    }

    /// <summary>
    /// Windows doesn't hand you a "CPU usage" number directly - you sample
    /// the cumulative idle/kernel/user time twice and compare. The fraction
    /// of the elapsed time that wasn't idle is the usage percentage. This
    /// matches what Task Manager's CPU graph shows.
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

        if (!_hasCpuBaseline)
        {
            // First call ever: nothing to compare against yet, so just
            // remember these values and report "idle" for now.
            (_prevIdle, _prevKernel, _prevUser) = (idle, kernel, user);
            _hasCpuBaseline = true;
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

    /// <summary>
    /// Same formula Task Manager uses for the Memory ring: physical RAM
    /// currently in use divided by total installed RAM. "Available" includes
    /// memory Windows can reclaim from cache, so this is lower than counting
    /// only truly free pages.
    /// </summary>
    private static double CalculateRamPercent(ulong totalPhys, ulong availPhys)
    {
        if (totalPhys == 0)
        {
            return 0;
        }

        return Math.Clamp((totalPhys - availPhys) * 100.0 / totalPhys, 0, 100);
    }

    private static MEMORYSTATUSEX ReadMemoryStatus()
    {
        var status = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        return GlobalMemoryStatusEx(ref status) ? status : default;
    }

    /// <summary>Reads used/free space on the Windows system drive (usually C:).</summary>
    private static (double PercentUsed, ulong TotalBytes, ulong FreeBytes) ReadDiskUsage()
    {
        string drive = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";

        if (!GetDiskFreeSpaceEx(drive, out _, out ulong total, out ulong free))
        {
            return (0, 0, 0);
        }

        double used = total == 0 ? 0 : (total - free) * 100.0 / total;
        return (used, total, free);
    }

    /// <summary>
    /// Sums bytes sent/received across all "real" active network adapters
    /// (skipping loopback and OS tunnel interfaces) and turns the running
    /// total into a bytes-per-second rate, the same way the CPU reading
    /// turns cumulative time into a percentage.
    /// </summary>
    private (double DownBytesPerSec, double UpBytesPerSec) ReadNetworkThroughput()
    {
        long totalReceived = 0;
        long totalSent = 0;

        try
        {
            foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up
                    || nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                {
                    continue;
                }

                IPInterfaceStatistics stats = nic.GetIPStatistics();
                totalReceived += stats.BytesReceived;
                totalSent += stats.BytesSent;
            }
        }
        catch
        {
            // Network adapter enumeration can throw on some systems/drivers -
            // treat that as "no data" rather than crashing the whole refresh.
            return (0, 0);
        }

        long now = Environment.TickCount64;

        if (!_hasNetworkBaseline)
        {
            (_prevBytesReceived, _prevBytesSent, _prevNetworkTimestamp) = (totalReceived, totalSent, now);
            _hasNetworkBaseline = true;
            return (0, 0);
        }

        double elapsedSeconds = (now - _prevNetworkTimestamp) / 1000.0;
        if (elapsedSeconds <= 0)
        {
            return (0, 0);
        }

        // Counters can reset (adapter reconnects, sleep/wake) - a negative
        // delta means "start over" rather than a real negative speed.
        long receivedDelta = totalReceived - _prevBytesReceived;
        long sentDelta = totalSent - _prevBytesSent;

        (_prevBytesReceived, _prevBytesSent, _prevNetworkTimestamp) = (totalReceived, totalSent, now);

        double down = receivedDelta < 0 ? 0 : receivedDelta / elapsedSeconds;
        double up = sentDelta < 0 ? 0 : sentDelta / elapsedSeconds;
        return (down, up);
    }

    /// <summary>Number of processes currently running on the system.</summary>
    private static int ReadProcessCount()
    {
        Process[] processes = Process.GetProcesses();
        try
        {
            return processes.Length;
        }
        finally
        {
            foreach (Process process in processes)
            {
                process.Dispose();
            }
        }
    }

    /// <summary>Reads battery level and estimated time remaining, if the machine has a battery.</summary>
    private static (byte? BatteryPercent, bool IsOnBattery, TimeSpan? TimeRemaining) ReadPowerStatus()
    {
        if (!GetSystemPowerStatus(out SYSTEM_POWER_STATUS status))
        {
            return (null, false, null);
        }

        bool onBattery = status.ACLineStatus == 0;
        byte? percent = status.BatteryLifePercent <= 100 ? status.BatteryLifePercent : null;

        // 0xFFFFFFFF means "Windows doesn't know" - only trust real values.
        TimeSpan? timeRemaining = status.BatteryLifeTime != 0xFFFFFFFF
            ? TimeSpan.FromSeconds(status.BatteryLifeTime)
            : null;

        return (percent, onBattery, timeRemaining);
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

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public uint BatteryLifeTime;
        public uint BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemTimes(out FILETIME lpIdleTime, out FILETIME lpKernelTime, out FILETIME lpUserTime);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetDiskFreeSpaceEx(
        string lpDirectoryName,
        out ulong lpFreeBytesAvailable,
        out ulong lpTotalNumberOfBytes,
        out ulong lpTotalNumberOfFreeBytes);

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);

    [DllImport("kernel32.dll")]
    private static extern ulong GetTickCount64();
}
