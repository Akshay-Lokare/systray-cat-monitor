namespace CatTaskRunner.Services;

/// <summary>Turns raw byte counts and durations into human-readable strings.</summary>
public static class ByteFormatter
{
    public static string Format(ulong bytes)
    {
        const double gb = 1024 * 1024 * 1024;
        const double mb = 1024 * 1024;

        if (bytes >= gb)
        {
            return $"{bytes / gb:F1} GB";
        }

        return $"{bytes / mb:F0} MB";
    }

    /// <summary>Formats a duration as "2d 4h", "3h 12m", or "45m".</summary>
    public static string FormatDuration(TimeSpan duration)
    {
        if (duration.TotalDays >= 1)
        {
            return $"{(int)duration.TotalDays}d {duration.Hours}h";
        }

        if (duration.TotalHours >= 1)
        {
            return $"{(int)duration.TotalHours}h {duration.Minutes}m";
        }

        return $"{Math.Max(1, duration.Minutes)}m";
    }

    /// <summary>Formats a bytes-per-second rate as "1.2 MB/s" or "340 KB/s".</summary>
    public static string FormatRate(double bytesPerSecond)
    {
        const double mb = 1024 * 1024;
        const double kb = 1024;

        if (bytesPerSecond >= mb)
        {
            return $"{bytesPerSecond / mb:F1} MB/s";
        }

        if (bytesPerSecond >= kb)
        {
            return $"{bytesPerSecond / kb:F0} KB/s";
        }

        return "0 KB/s";
    }
}
