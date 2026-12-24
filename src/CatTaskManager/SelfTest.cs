using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CatTaskManager.Core;

namespace CatTaskManager;

/// <summary>
/// Checks that run the real app on a real Windows machine (GitHub Actions), plus the demo renderer for screenshots and the reel GIF.
/// Each mode writes log.txt and result-&lt;mode&gt;.json into the output folder and exits 0 on pass.
/// </summary>
static class SelfTest
{
    static readonly string[] modes = { "--selftest", "--stress-check", "--endtask-check", "--fullscreen-check", "--render-demo", "--fake-game" };
    public static bool Active;
    static string outDir = ".";
    static StreamWriter? log;
    static readonly Dictionary<string, object?> result = new();

    public static bool IsTestMode(string a) => modes.Contains(a);

    public static async Task<int> RunAsync(string[] args)
    {
        Active = true;
        string mode = args[0];
        outDir = Path.GetFullPath(args.Length > 1 ? args[1] : ".");
        Directory.CreateDirectory(outDir);
        if (mode == "--fake-game") return await FakeGame(args.Length > 1 && int.TryParse(args[1], out var s) ? s : 20);
        log = new StreamWriter(Path.Combine(outDir, $"log{mode[1..]}.txt")) { AutoFlush = true };
        bool ok;
        try
        {
            ok = mode switch
            {
                "--selftest" => await Basic(),
                "--stress-check" => await Stress(),
                "--endtask-check" => await EndTaskCheck(),
                "--fullscreen-check" => await FullScreen(),
                "--render-demo" => await RenderDemo(),
                _ => false,
            };
        }
        catch (Exception ex) { Log("EXCEPTION " + ex); ok = false; }
        result["ok"] = ok;
        File.WriteAllText(Path.Combine(outDir, $"result{mode[1..]}.json"), JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
        Log(ok ? "PASS" : "FAIL");
        log.Dispose();
        return ok ? 0 : 1;
    }

    static void Log(string s) => log?.WriteLine($"{DateTime.Now:HH:mm:ss.fff} {s}");

    static bool Check(bool cond, string what)
    {
        Log((cond ? "ok   " : "FAIL ") + what);
        return cond;
    }

    static void Save(BitmapSource bmp, string name)
    {
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = File.Create(Path.Combine(outDir, name));
        enc.Save(fs);
        Log("saved " + name);
    }

    static async Task<MainWindow> OpenMain()
    {
        var w = new MainWindow { WindowStartupLocation = WindowStartupLocation.CenterScreen };
        w.Show();
        w.Activate();
        await Task.Delay(800);
        return w;
    }

    // 1. Basic: the window opens, reads real CPU/RAM/processes, tray icon works, picture of the window.
    static async Task<bool> Basic()
    {
        var w = await OpenMain();
        using var tray = new Tray(() => { }, () => { });
        w.MoodChanged += tray.SetMood;
        await Task.Delay(7000);   // ~4 stat ticks
        var s = w.LastSnapshot;
        result["cpu"] = s.CpuPercent; result["ram"] = s.RamPercent; result["processes"] = w.RowCount; result["mood"] = w.CurrentMood.ToString();
        bool ok = Check(s.RamPercent > 1 && s.RamPercent < 100, $"RAM reading {s.RamPercent:0.0}%")
                & Check(s.CpuPercent >= 0 && s.CpuPercent <= 100, $"CPU reading {s.CpuPercent:0.0}%")
                & Check(w.RowCount > 10, $"process list has {w.RowCount} apps")
                & Check(w.FindRow(Environment.ProcessId)?.Protected == true, "own process is listed and protected")
                & Check(tray.HasIcon, "tray icon created");
        foreach (Mood m in Enum.GetValues<Mood>()) tray.SetMood(m);
        ok &= Check(tray.HasIcon, "tray icon survives all 6 moods");
        Save(w.Render(), "window.png");
        App.Quitting = true; w.Close();
        return ok;
    }

    // 2. Stress: burn all CPU cores for real; the cat must start sweating, then calm down after.
    static async Task<bool> Stress()
    {
        var w = await OpenMain();
        var trace = new List<double>();
        using var cts = new CancellationTokenSource();
        var burners = Enumerable.Range(0, Environment.ProcessorCount)
            .Select(_ => new Thread(() => { double x = 1; while (!cts.IsCancellationRequested) x = Math.Sqrt(x + 1.0001); }) { IsBackground = true, Priority = ThreadPriority.BelowNormal })
            .ToList();
        burners.ForEach(t => t.Start());
        Log($"burning {burners.Count} cores");
        bool sweated = false;
        for (int i = 0; i < 90 && !sweated; i++)
        {
            await Task.Delay(1000);
            trace.Add(Math.Round(w.LastSnapshot.CpuPercent, 1));
            sweated = w.CurrentMood == Mood.Sweat;
        }
        result["secondsToSweat"] = trace.Count;
        if (sweated) { await Task.Delay(600); Save(w.Render(w.HeroElement), "sweat.png"); }
        cts.Cancel();
        bool calmed = false;
        for (int i = 0; i < 40 && sweated && !calmed; i++)
        {
            await Task.Delay(1000);
            trace.Add(Math.Round(w.LastSnapshot.CpuPercent, 1));
            calmed = w.CurrentMood != Mood.Sweat;
        }
        result["cpuTrace"] = trace;
        bool ok = Check(sweated, $"cat sweated under full CPU load (after {result["secondsToSweat"]} s)")
                & Check(calmed, "cat stopped sweating once the load ended");
        App.Quitting = true; w.Close();
        return ok;
    }

    // 3. End task: start a real child app, end it from the app, the cat eats; Windows processes are refused.
    static async Task<bool> EndTaskCheck()
    {
        var w = await OpenMain();
        var child = Process.Start(new ProcessStartInfo("ping", "-n 120 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false })!;
        await Task.Delay(3500);
        bool listed = Check(w.FindRow(child.Id) != null, $"child app {child.ProcessName} (PID {child.Id}) shows in the list");
        var res = w.EndTaskAndFeed(child.Id, child.ProcessName);
        bool ended = Check(res == EndTaskResult.Ended && child.WaitForExit(2000), $"End task result: {res}");
        bool eating = Check(w.CurrentMood == Mood.Eat, $"cat mood right after: {w.CurrentMood}");
        await Task.Delay(500);
        Save(w.Render(w.HeroElement), "eat.png");
        bool gone = Check(w.FindRow(child.Id) == null, "ended app removed from the list");

        var csrss = Process.GetProcessesByName("csrss").FirstOrDefault();
        bool refused = csrss == null || Check(ProcessTracker.EndTask(csrss.Id, "csrss") == EndTaskResult.Protected, "csrss (Windows) is refused");
        bool protectedRow = csrss == null || Check(w.FindRow(csrss.Id)?.Protected == true, "csrss row is greyed out");
        await Task.Delay(4500);
        bool backToNormal = Check(w.CurrentMood != Mood.Eat, $"snack over after 3 s, mood now {w.CurrentMood}");
        App.Quitting = true; w.Close();
        if (!child.HasExited) child.Kill();
        return listed & ended & eating & gone & refused & protectedRow & backToNormal;
    }

    // 4. Full screen: a separate "fake game" process covers the screen; the cat must run away and come back after.
    static async Task<bool> FullScreen()
    {
        var w = await OpenMain();
        await Task.Delay(2000);
        bool calmBefore = Check(w.CurrentMood != Mood.RunAway, $"no full-screen app at start (mood {w.CurrentMood})");

        var game = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--fake-game 25") { UseShellExecute = false })!;
        bool ran = false;
        for (int i = 0; i < 20 && !ran; i++) { await Task.Delay(1000); ran = w.CurrentMood == Mood.RunAway; }
        Check(ran, "cat ran away while the fake game was full screen");
        bool left = false;
        for (int i = 0; i < 20 && !left; i++) { await Task.Delay(500); left = w.IsCatOffStage; }
        bool off = Check(left, "cat ran all the way off the stage");

        game.Kill(); game.WaitForExit(3000);
        w.Activate();
        bool back = false;
        for (int i = 0; i < 10 && !back; i++) { await Task.Delay(1000); back = w.CurrentMood != Mood.RunAway && !w.IsCatOffStage; }
        Check(back, $"cat came back after the game closed (mood {w.CurrentMood})");
        App.Quitting = true; w.Close();
        return calmBefore & ran & off & back;
    }

    static async Task<int> FakeGame(int seconds)
    {
        var win = new Window
        {
            WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, WindowState = WindowState.Maximized,
            Topmost = true, Background = Brushes.Black, Title = "Fake game",
            Content = new TextBlock { Text = "FAKE GAME (test)", Foreground = Brushes.White, FontSize = 48, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        win.Show(); win.Activate();
        await Task.Delay(seconds * 1000);
        win.Close();
        return 0;
    }

    // 5. Demo: frames of every mood (for the reel GIF) and light/dark screenshots.
    static async Task<bool> RenderDemo()
    {
        var w = await OpenMain();
        w.StopTimers();
        var frameDir = Path.Combine(outDir, "frames");
        Directory.CreateDirectory(frameDir);
        int n = 0;
        var scenes = new (Mood m, Reaction r, double cpu, double ram, bool walk, double x, int count)[]
        {
            (Mood.Normal, Reaction.None, 18, 46, true, 40, 22),
            (Mood.Normal, Reaction.Keyboard, 31, 52, false, 230, 14),
            (Mood.Normal, Reaction.Watch, 27, 55, false, 230, 14),
            (Mood.Normal, Reaction.Headphones, 22, 50, false, 230, 14),
            (Mood.Sweat, Reaction.None, 97, 61, false, 230, 18),
            (Mood.Puffed, Reaction.None, 44, 91, false, 230, 18),
            (Mood.Eat, Reaction.None, 35, 58, false, 230, 14),
            (Mood.RunAway, Reaction.None, 64, 70, false, 230, 26),
            (Mood.Sleep, Reaction.None, 3, 40, false, 230, 20),
        };
        Theme.ForcedLight = false; Theme.Apply(false);
        foreach (var sc in scenes)
        {
            w.DemoSet(sc.m, sc.r, sc.cpu, sc.ram, sc.walk, sc.x);
            for (int i = 0; i < sc.count; i++)
            {
                w.Step();
                await Task.Delay(10);
                Save(w.Render(w.HeroElement), $"frames/{++n:0000}.png");
            }
        }
        foreach (var light in new[] { true, false })
        {
            Theme.ForcedLight = light; Theme.Apply(light);
            w.DemoSet(Mood.Normal, Reaction.None, 24, 52, false, 300);
            w.Step(); await Task.Delay(100);
            Save(w.Render(), light ? "screenshot-light.png" : "screenshot-dark.png");
        }
        result["frames"] = n;
        App.Quitting = true; w.Close();
        return Check(n > 100, $"{n} demo frames rendered");
    }
}
