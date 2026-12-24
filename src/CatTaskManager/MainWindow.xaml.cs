using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CatTaskManager.Core;
using CatTaskManager.Core.Sprites;

namespace CatTaskManager;

public partial class MainWindow : Window
{
    const double CatW = 160, Speed = 4, RunSpeed = 20;

    readonly MoodEngine engine = new();
    readonly ProcessTracker tracker = new();
    readonly ObservableCollection<ProcRow> rows = new();
    readonly Dictionary<int, ProcRow> byPid = new();
    readonly ListCollectionView view;
    readonly DispatcherTimer statsTimer, animTimer;
    readonly Random rnd = new();
    readonly string ownName = System.Diagnostics.Process.GetCurrentProcess().ProcessName;

    Fr[] frames = { Fr.Sit };
    int frameIdx, dir = 1;
    double catX = 40, zzzPhase;
    bool walking, offStage, returning;
    DateTime nextToggle = DateTime.UtcNow.AddSeconds(3);
    string? lastOtherApp;
    Mood? forcedMood; Reaction forcedReaction;

    public Snapshot LastSnapshot { get; private set; }
    public Mood CurrentMood { get; private set; } = Mood.Normal;
    public Reaction CurrentReaction { get; private set; } = Reaction.None;
    public int RowCount => rows.Count;
    public bool IsCatOffStage => offStage;
    public event Action<Mood>? MoodChanged;
    public event Action<double, double>? StatsChanged;
    public Func<bool> FullScreenCheck { get; set; } = () => Native.FullScreenAppInFront();

    public MainWindow()
    {
        InitializeComponent();
        view = (ListCollectionView)CollectionViewSource.GetDefaultView(rows);
        view.SortDescriptions.Add(new SortDescription(nameof(ProcRow.Cpu), ListSortDirection.Descending));
        view.IsLiveSorting = true;
        foreach (var p in new[] { nameof(ProcRow.Cpu), nameof(ProcRow.MemoryBytes), nameof(ProcRow.Name) }) view.LiveSortingProperties.Add(p);
        view.Filter = o => SearchBox.Text.Length == 0 || ((ProcRow)o).Name.Contains(SearchBox.Text, StringComparison.OrdinalIgnoreCase);
        ProcGrid.ItemsSource = view;

        statsTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
        statsTimer.Tick += (_, _) => Tick();
        animTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Animations.FrameMs) };
        animTimer.Tick += (_, _) => Animate();

        Native.CpuPercent();   // prime the CPU counter
        Tick();
        SetMood(Mood.Normal, Reaction.None, force: true);
        statsTimer.Start();
        animTimer.Start();
    }

    // ---------------- stats ----------------

    public void Tick()
    {
        if (forcedMood == null)
        {
            var (ram, _, _) = Native.Ram();
            var (fg, _) = Native.ForegroundProcess();
            if (fg != null && !string.Equals(fg, ownName, StringComparison.OrdinalIgnoreCase)) lastOtherApp = fg;
            LastSnapshot = new Snapshot(Native.CpuPercent(), ram, FullScreenCheck(), lastOtherApp);
            UpdateProcesses();
        }

        var mood = forcedMood ?? engine.Update(LastSnapshot, DateTime.UtcNow);
        var reaction = forcedMood != null ? forcedReaction : engine.CurrentReaction;
        UpdateMeters();
        if (mood != CurrentMood || reaction != CurrentReaction) SetMood(mood, reaction);
        CaptionText.Text = Animations.Caption(mood, reaction, LastSnapshot.CpuPercent, LastSnapshot.RamPercent);
        Theme.Apply(Theme.SystemIsLight());
        StatusText.Text = $"{rows.Count} apps running  ·  cat mood: {MoodName(mood)}  ·  no internet, no tracking";
    }

    void UpdateMeters()
    {
        var (_, used, total) = forcedMood == null ? Native.Ram() : (0d, 0UL, 0UL);
        CpuBar.Value = LastSnapshot.CpuPercent;
        RamBar.Value = LastSnapshot.RamPercent;
        CpuText.Text = $"{LastSnapshot.CpuPercent:0}%";
        RamText.Text = total > 0 ? $"{LastSnapshot.RamPercent:0}%  ({used / 1073741824.0:0.0} / {total / 1073741824.0:0.0} GB)" : $"{LastSnapshot.RamPercent:0}%";
        StatsChanged?.Invoke(LastSnapshot.CpuPercent, LastSnapshot.RamPercent);
    }

    void UpdateProcesses()
    {
        var samples = tracker.Sample();
        var seen = new HashSet<int>();
        foreach (var s in samples)
        {
            seen.Add(s.Pid);
            if (byPid.TryGetValue(s.Pid, out var row) && row.Name == s.Name)
            {
                row.Cpu = Math.Round(s.CpuPercent, 1);
                row.MemoryBytes = s.MemoryBytes;
            }
            else
            {
                if (row != null) rows.Remove(row);
                row = new ProcRow { Pid = s.Pid, Name = s.Name, Protected = s.Protected, Cpu = Math.Round(s.CpuPercent, 1), MemoryBytes = s.MemoryBytes };
                byPid[s.Pid] = row;
                rows.Add(row);
            }
        }
        foreach (var gone in byPid.Keys.Where(k => !seen.Contains(k)).ToList())
        {
            rows.Remove(byPid[gone]);
            byPid.Remove(gone);
        }
    }

    public ProcRow? FindRow(int pid) => byPid.TryGetValue(pid, out var r) ? r : null;

    static string MoodName(Mood m) => m switch
    {
        Mood.Sleep => "sleeping",
        Mood.Sweat => "sweating",
        Mood.Puffed => "too full",
        Mood.Eat => "eating",
        Mood.RunAway => "away (game time)",
        _ => "happy",
    };

    // ---------------- cat ----------------

    void SetMood(Mood m, Reaction r, bool force = false)
    {
        var before = CurrentMood;
        CurrentMood = m; CurrentReaction = r;
        if (before == Mood.RunAway && m != Mood.RunAway && offStage)
        {
            // come back running in from the right edge
            offStage = false; returning = true; dir = -1;
            catX = Math.Max(Stage.ActualWidth, 400) + 10;
            frames = Animations.For(Mood.RunAway, Reaction.None, true);
        }
        else if (!returning)
        {
            if (m == Mood.RunAway) dir = 1;
            frames = Animations.For(m, r, walking);
        }
        frameIdx = 0;
        ZzzText.Visibility = m == Mood.Sleep ? Visibility.Visible : Visibility.Collapsed;
        if (!force || before != m) MoodChanged?.Invoke(m);
        DrawCat();
    }

    public void Step() => Animate();

    void Animate()
    {
        double w = Stage.ActualWidth > 0 ? Stage.ActualWidth : 700;
        double maxX = Math.Max(10, w - CatW - 10);
        frameIdx = (frameIdx + 1) % frames.Length;

        if (returning)
        {
            catX -= RunSpeed;
            if (catX <= maxX * 0.6) { returning = false; dir = 1; frames = Animations.For(CurrentMood, CurrentReaction, walking); frameIdx = 0; }
        }
        else if (CurrentMood == Mood.RunAway)
        {
            if (!offStage) { catX += RunSpeed; if (catX > w + 10) offStage = true; }
        }
        else if (CurrentMood == Mood.Normal && CurrentReaction == Reaction.None)
        {
            if (DateTime.UtcNow >= nextToggle && forcedMood == null)
            {
                walking = !walking;
                nextToggle = DateTime.UtcNow.AddSeconds(walking ? rnd.Next(4, 9) : rnd.Next(3, 6));
                frames = Animations.For(Mood.Normal, Reaction.None, walking); frameIdx = 0;
            }
            if (walking)
            {
                catX += Speed * dir;
                if (catX >= maxX) { catX = maxX; dir = -1; }
                if (catX <= 10) { catX = 10; dir = 1; }
            }
        }
        if (CurrentMood != Mood.RunAway && !returning) catX = Math.Clamp(catX, 10, maxX);
        DrawCat();
    }

    void DrawCat()
    {
        CatImage.Visibility = offStage ? Visibility.Hidden : Visibility.Visible;
        CatImage.Source = CatRenderer.Frame(frames[frameIdx % frames.Length], mirror: dir < 0);
        Canvas.SetLeft(CatImage, catX);
        zzzPhase += 0.35;
        Canvas.SetLeft(ZzzText, catX + (dir < 0 ? 0 : CatW - 50));
        Canvas.SetTop(ZzzText, 64 + Math.Sin(zzzPhase) * 6);
    }

    // ---------------- end task ----------------

    void ProcGrid_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        EndTaskButton.IsEnabled = ProcGrid.SelectedItem is ProcRow r && !r.Protected;

    void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        SearchHint.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        view.Refresh();
    }

    void EndTask_Click(object sender, RoutedEventArgs e)
    {
        if (ProcGrid.SelectedItem is not ProcRow r || r.Protected) return;
        var ok = MessageBox.Show(this, $"End {r.Name} (PID {r.Pid})?\n\nAnything unsaved in it will be lost.", "End task",
            MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel);
        if (ok != MessageBoxResult.OK) return;
        var res = EndTaskAndFeed(r.Pid, r.Name);
        string msg = res switch
        {
            EndTaskResult.Ended => $"Ended {r.Name}. The cat got a snack!",
            EndTaskResult.AccessDenied => $"Windows needs admin rights to end {r.Name}. Run Cat Task Manager as administrator for that one.",
            EndTaskResult.Protected => $"{r.Name} is part of Windows, so the cat won't end it.",
            EndTaskResult.NotFound => $"{r.Name} had already closed.",
            EndTaskResult.NameChanged => "That app already closed and something else took its place, so nothing was ended.",
            _ => $"{r.Name} didn't close in time. Try again.",
        };
        if (res == EndTaskResult.Ended || res == EndTaskResult.NotFound) StatusText.Text = msg;
        else MessageBox.Show(this, msg, "End task", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    public EndTaskResult EndTaskAndFeed(int pid, string name)
    {
        var res = ProcessTracker.EndTask(pid, name);
        if (res == EndTaskResult.Ended)
        {
            engine.NotifyEndTask(DateTime.UtcNow);
            if (byPid.Remove(pid, out var row)) rows.Remove(row);
            Tick();
        }
        return res;
    }

    // ---------------- tray and closing ----------------

    public event Action? HiddenToTray;

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!App.Quitting) { e.Cancel = true; Hide(); HiddenToTray?.Invoke(); }
        base.OnClosing(e);
    }

    public void ShowFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    // ---------------- demo / self test helpers ----------------

    public void StopTimers() { statsTimer.Stop(); animTimer.Stop(); }

    /// <summary>Shows a mood with given numbers, without reading the real machine (for screenshots and the reel GIF).</summary>
    public void DemoSet(Mood m, Reaction r, double cpu, double ram, bool walk = false, double? x = null)
    {
        forcedMood = m; forcedReaction = r;
        walking = walk; offStage = false; returning = false; dir = 1;
        if (x is double px) catX = px;
        LastSnapshot = new Snapshot(cpu, ram, m == Mood.RunAway, null);
        CurrentMood = (Mood)(-1);   // make SetMood refresh even for the same mood
        Tick();
    }

    public BitmapSource Render(FrameworkElement? element = null, double scale = 2)
    {
        var el = element ?? (FrameworkElement)Content;
        el.UpdateLayout();
        var bmp = new RenderTargetBitmap((int)Math.Ceiling(el.ActualWidth * scale), (int)Math.Ceiling(el.ActualHeight * scale),
            96 * scale, 96 * scale, PixelFormats.Pbgra32);
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle((Brush)Application.Current.Resources["Bg"], null, new Rect(0, 0, el.ActualWidth, el.ActualHeight));
            dc.DrawRectangle(new VisualBrush(el), null, new Rect(0, 0, el.ActualWidth, el.ActualHeight));
        }
        bmp.Render(dv);
        bmp.Freeze();
        return bmp;
    }

    public FrameworkElement HeroElement => Hero;
}
