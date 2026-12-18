namespace MeowMeter.Models;

/// <summary>Resource snapshot for one running process (one refresh sample).</summary>
public readonly record struct ProcessUsage(
    int Pid,
    string Name,
    double CpuPercent,
    ulong WorkingSetBytes,
    ulong PrivateBytes);
