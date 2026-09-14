namespace CatTaskRunner.Models;

/// <summary>
/// A full snapshot of system usage for the stats bubble and tray tooltip.
/// Percentages are always 0-100; byte counts are raw so the UI can format
/// them however it likes.
/// </summary>
public readonly record struct SystemStats(
    double CpuPercent,
    double RamPercent,
    ulong TotalPhysicalBytes,
    ulong AvailablePhysicalBytes,
    ulong TotalPageFileBytes,
    ulong AvailablePageFileBytes,
    double DiskPercent,
    ulong DiskTotalBytes,
    ulong DiskFreeBytes,
    double NetworkDownBytesPerSec,
    double NetworkUpBytesPerSec,
    int ProcessCount,
    TimeSpan Uptime,
    byte? BatteryPercent,
    bool IsOnBattery,
    TimeSpan? BatteryTimeRemaining)
{
    /// <summary>Physical RAM currently in use.</summary>
    public ulong UsedPhysicalBytes => TotalPhysicalBytes - AvailablePhysicalBytes;

    /// <summary>Committed virtual memory currently in use.</summary>
    public ulong UsedPageFileBytes => TotalPageFileBytes - AvailablePageFileBytes;

    /// <summary>Committed virtual memory as a 0-100 percentage (matches Task Manager "Committed").</summary>
    public double CommitPercent =>
        TotalPageFileBytes == 0 ? 0 : UsedPageFileBytes * 100.0 / TotalPageFileBytes;

    /// <summary>Disk space currently in use on the system drive.</summary>
    public ulong UsedDiskBytes => DiskTotalBytes - DiskFreeBytes;

    /// <summary>The worse of CPU/RAM % — used to pick the cat's gait.</summary>
    public double Combined => Math.Max(CpuPercent, RamPercent);
}
