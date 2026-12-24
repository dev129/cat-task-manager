using System.Diagnostics;
using CatTaskManager.Core;
using Xunit;

namespace CatTaskManager.Tests;

public class ProcessTests
{
    static Process StartIdleChild()
    {
        var psi = OperatingSystem.IsWindows()
            ? new ProcessStartInfo("ping", "-n 60 127.0.0.1")
            : new ProcessStartInfo("sleep", "60");
        psi.CreateNoWindow = true; psi.UseShellExecute = false; psi.RedirectStandardOutput = true;
        return Process.Start(psi)!;
    }

    [Fact]
    public void Sample_lists_this_process()
    {
        var tr = new ProcessTracker();
        tr.Sample();
        var list = tr.Sample();
        Assert.True(list.Count > 3);
        var me = Assert.Single(list, p => p.Pid == Environment.ProcessId);
        Assert.True(me.Protected);        // never let the app end itself
        Assert.True(me.MemoryBytes > 0);
        Assert.All(list, p => Assert.InRange(p.CpuPercent, 0, 100));
    }

    [Fact]
    public void Cpu_percent_sees_a_busy_thread()
    {
        var tr = new ProcessTracker();
        tr.Sample();
        var end = Stopwatch.StartNew();
        while (end.ElapsedMilliseconds < 600) { }   // burn ~0.6 s on one core
        var me = tr.Sample().Single(p => p.Pid == Environment.ProcessId);
        Assert.True(me.CpuPercent > 100.0 / Environment.ProcessorCount * 0.3, $"cpu {me.CpuPercent}");
    }

    [Fact]
    public void End_task_ends_a_real_child_process()
    {
        using var child = StartIdleChild();
        var r = ProcessTracker.EndTask(child.Id, child.ProcessName);
        Assert.Equal(EndTaskResult.Ended, r);
        Assert.True(child.HasExited);
    }

    [Fact]
    public void End_task_refuses_when_name_does_not_match()
    {
        using var child = StartIdleChild();
        try { Assert.Equal(EndTaskResult.NameChanged, ProcessTracker.EndTask(child.Id, "notthisone")); }
        finally { child.Kill(); }
    }

    [Fact]
    public void End_task_refuses_protected_and_self()
    {
        Assert.Equal(EndTaskResult.Protected, ProcessTracker.EndTask(1234567, "csrss"));
        Assert.Equal(EndTaskResult.Protected, ProcessTracker.EndTask(Environment.ProcessId, "whatever"));
    }

    [Fact]
    public void End_task_reports_missing_process()
    {
        Assert.Equal(EndTaskResult.NotFound, ProcessTracker.EndTask(int.MaxValue - 7, "ghost"));
    }
}
