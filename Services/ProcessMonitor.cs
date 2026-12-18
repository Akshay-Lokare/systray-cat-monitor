using System.Diagnostics;
using MeowMeter.Models;

namespace MeowMeter.Services;

/// <summary>
/// Estimates per-process CPU % and reads memory usage by sampling
/// <see cref="Process.TotalProcessorTime"/> between two points in time.
/// Same idea as Task Manager's process list (no extra dependencies).
/// </summary>
public sealed class ProcessMonitor
{
    private readonly Dictionary<int, (TimeSpan CpuTime, DateTime SampledAt)> _previous = new();

    /// <summary>Returns the top processes by CPU, then memory. First sample may show 0% CPU.</summary>
    public IReadOnlyList<ProcessUsage> SampleTopProcesses(int maxCount = 20)
    {
        var now = DateTime.UtcNow;
        int processorCount = Math.Max(1, Environment.ProcessorCount);
        var current = new List<ProcessUsage>();

        foreach (Process process in Process.GetProcesses())
        {
            try
            {
                int pid = process.Id;
                TimeSpan cpuTime = process.TotalProcessorTime;
                string name = process.ProcessName;
                ulong workingSet = (ulong)Math.Max(0, process.WorkingSet64);
                ulong privateBytes = (ulong)Math.Max(0, process.PrivateMemorySize64);

                double cpuPercent = 0;
                if (_previous.TryGetValue(pid, out var prev))
                {
                    double elapsedMs = (now - prev.SampledAt).TotalMilliseconds;
                    if (elapsedMs >= 100)
                    {
                        double busyMs = (cpuTime - prev.CpuTime).TotalMilliseconds;
                        if (busyMs >= 0)
                        {
                            cpuPercent = busyMs / (elapsedMs * processorCount) * 100.0;
                            cpuPercent = Math.Clamp(cpuPercent, 0, 100);
                        }
                    }
                }

                _previous[pid] = (cpuTime, now);
                current.Add(new ProcessUsage(pid, name, cpuPercent, workingSet, privateBytes));
            }
            catch
            {
                // Exited process or access denied — skip.
            }
            finally
            {
                process.Dispose();
            }
        }

        PruneStaleEntries(current);

        return current
            .OrderByDescending(p => p.CpuPercent)
            .ThenByDescending(p => p.WorkingSetBytes)
            .Take(maxCount)
            .ToList();
    }

    private void PruneStaleEntries(List<ProcessUsage> alive)
    {
        var ids = alive.Select(p => p.Pid).ToHashSet();
        foreach (int pid in _previous.Keys.Where(id => !ids.Contains(id)).ToList())
        {
            _previous.Remove(pid);
        }
    }
}
