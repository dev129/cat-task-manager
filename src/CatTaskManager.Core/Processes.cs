using System.Diagnostics;

namespace CatTaskManager.Core;

public sealed record ProcessSample(int Pid, string Name, double CpuPercent, long MemoryBytes, bool Protected);

public enum EndTaskResult { Ended, Protected, NotFound, NameChanged, AccessDenied, Failed }

/// <summary>Processes that Windows needs to run. The cat refuses to end them.</summary>
public static class ProtectedProcesses
{
    static readonly HashSet<string> names = new(StringComparer.OrdinalIgnoreCase)
    {
        "System", "Idle", "Registry", "Memory Compression", "Secure System", "smss", "csrss", "wininit",
        "winlogon", "services", "lsass", "lsaiso", "svchost", "dwm", "fontdrvhost", "sihost", "ctfmon",
        "MsMpEng", "NisSrv", "SecurityHealthService", "spoolsv", "audiodg", "conhost", "dllhost",
        "WUDFHost", "LsaIso", "explorer",
    };

    public static bool IsProtected(int pid, string name) =>
        pid <= 4 || names.Contains(name) || pid == Environment.ProcessId;
}

/// <summary>Samples running processes; CPU % comes from the change in processor time between two samples.</summary>
public sealed class ProcessTracker
{
    readonly Dictionary<int, (TimeSpan cpu, long ticks)> last = new();
    readonly Func<long> clock;

    public ProcessTracker(Func<long>? clockTicks = null) => clock = clockTicks ?? Stopwatch.GetTimestamp;

    public IReadOnlyList<ProcessSample> Sample()
    {
        long now = clock();
        var result = new List<ProcessSample>();
        var seen = new HashSet<int>();
        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                int pid; string name; long mem;
                try { pid = p.Id; name = p.ProcessName; mem = p.WorkingSet64; }
                catch { continue; }   // exited while we looked

                double cpu = 0;
                bool readable = true;
                try
                {
                    var t = p.TotalProcessorTime;
                    if (last.TryGetValue(pid, out var prev))
                    {
                        double wall = (now - prev.ticks) / (double)Stopwatch.Frequency;
                        if (wall > 0)
                            cpu = Math.Clamp((t - prev.cpu).TotalSeconds / wall / Environment.ProcessorCount * 100, 0, 100);
                    }
                    last[pid] = (t, now);
                }
                catch { readable = false; }

                seen.Add(pid);
                result.Add(new ProcessSample(pid, name, cpu, mem, !readable || ProtectedProcesses.IsProtected(pid, name)));
            }
        }
        foreach (var gone in last.Keys.Where(k => !seen.Contains(k)).ToList()) last.Remove(gone);
        return result;
    }

    /// <summary>Ends one process, after checking it is still the same one the user picked.</summary>
    public static EndTaskResult EndTask(int pid, string expectedName, int waitMs = 3000)
    {
        if (ProtectedProcesses.IsProtected(pid, expectedName)) return EndTaskResult.Protected;
        Process p;
        try { p = Process.GetProcessById(pid); }
        catch (ArgumentException) { return EndTaskResult.NotFound; }
        using (p)
        {
            try
            {
                if (!string.Equals(p.ProcessName, expectedName, StringComparison.OrdinalIgnoreCase)) return EndTaskResult.NameChanged;
                p.Kill(entireProcessTree: false);
                return p.WaitForExit(waitMs) ? EndTaskResult.Ended : EndTaskResult.Failed;
            }
            catch (System.ComponentModel.Win32Exception) { return EndTaskResult.AccessDenied; }
            catch (InvalidOperationException) { return EndTaskResult.NotFound; }
            catch (UnauthorizedAccessException) { return EndTaskResult.AccessDenied; }
        }
    }
}
