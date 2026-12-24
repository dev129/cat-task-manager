namespace CatTaskManager.Core;

/// <summary>What the cat is feeling right now. Higher in the list wins when several apply.</summary>
public enum Mood
{
    Normal,
    Sleep,
    Sweat,
    Puffed,
    Eat,
    RunAway,
}

/// <summary>Little extra act the cat does for the app you are using (only while it is in a Normal mood).</summary>
public enum Reaction
{
    None,
    Watch,       // browsers: cat watches a screen
    Keyboard,    // code editors and terminals: cat sits on a keyboard
    Headphones,  // music and video players
    Wave,        // chat apps
}

/// <summary>One reading of the machine.</summary>
public readonly record struct Snapshot(double CpuPercent, double RamPercent, bool FullScreenApp, string? ForegroundProcess);

/// <summary>
/// Turns CPU/RAM readings into a mood. Pure logic with an injected clock, so it is fully unit tested.
/// Priority: RunAway (full-screen app) &gt; Eat (you just ended a task) &gt; Puffed (RAM) &gt; Sweat (CPU) &gt; Sleep (idle) &gt; Normal.
/// </summary>
public sealed class MoodEngine
{
    public double SweatCpu { get; init; } = 80;
    public double PuffedRam { get; init; } = 85;
    public double SleepCpu { get; init; } = 10;
    /// <summary>A mood ends only once the value is this far back on the safe side, so the cat does not flicker.</summary>
    public double Hysteresis { get; init; } = 5;
    public TimeSpan SweatAfter { get; init; } = TimeSpan.FromSeconds(5);
    public TimeSpan SleepAfter { get; init; } = TimeSpan.FromSeconds(60);
    public TimeSpan EatFor { get; init; } = TimeSpan.FromSeconds(3);

    DateTime? highCpuSince, lowCpuSince, eatUntil;
    bool sweating, puffed, sleeping;

    public Mood Current { get; private set; } = Mood.Normal;
    public Reaction CurrentReaction { get; private set; } = Reaction.None;

    /// <summary>Call after a task was ended: the cat gets a snack.</summary>
    public void NotifyEndTask(DateTime now) => eatUntil = now + EatFor;

    public Mood Update(Snapshot s, DateTime now)
    {
        // CPU high -> sweat after it stays high for SweatAfter
        if (s.CpuPercent > SweatCpu)
        {
            highCpuSince ??= now;
            if (now - highCpuSince.Value >= SweatAfter) sweating = true;
        }
        else if (s.CpuPercent < SweatCpu - Hysteresis || !sweating)
        {
            highCpuSince = null;
            if (s.CpuPercent < SweatCpu - Hysteresis) sweating = false;
        }

        // RAM full -> puffed straight away
        if (s.RamPercent > PuffedRam) puffed = true;
        else if (s.RamPercent < PuffedRam - Hysteresis) puffed = false;

        // CPU idle -> sleep after SleepAfter
        if (s.CpuPercent < SleepCpu)
        {
            lowCpuSince ??= now;
            if (now - lowCpuSince.Value >= SleepAfter) sleeping = true;
        }
        else if (s.CpuPercent > SleepCpu + Hysteresis || !sleeping)
        {
            lowCpuSince = null;
            if (s.CpuPercent > SleepCpu + Hysteresis) sleeping = false;
        }

        Current =
            s.FullScreenApp ? Mood.RunAway :
            eatUntil is { } e && now < e ? Mood.Eat :
            puffed ? Mood.Puffed :
            sweating ? Mood.Sweat :
            sleeping ? Mood.Sleep :
            Mood.Normal;

        CurrentReaction = Current == Mood.Normal ? ReactionMap.For(s.ForegroundProcess) : Reaction.None;
        return Current;
    }
}

public static class ReactionMap
{
    static readonly Dictionary<string, Reaction> map = new(StringComparer.OrdinalIgnoreCase)
    {
        ["chrome"] = Reaction.Watch, ["msedge"] = Reaction.Watch, ["firefox"] = Reaction.Watch,
        ["brave"] = Reaction.Watch, ["opera"] = Reaction.Watch, ["vivaldi"] = Reaction.Watch, ["arc"] = Reaction.Watch,

        ["code"] = Reaction.Keyboard, ["devenv"] = Reaction.Keyboard, ["windowsterminal"] = Reaction.Keyboard,
        ["wt"] = Reaction.Keyboard, ["powershell"] = Reaction.Keyboard, ["pwsh"] = Reaction.Keyboard,
        ["cmd"] = Reaction.Keyboard, ["idea64"] = Reaction.Keyboard, ["pycharm64"] = Reaction.Keyboard,
        ["notepad"] = Reaction.Keyboard, ["notepad++"] = Reaction.Keyboard, ["cursor"] = Reaction.Keyboard,

        ["spotify"] = Reaction.Headphones, ["vlc"] = Reaction.Headphones, ["wmplayer"] = Reaction.Headphones,
        ["music.ui"] = Reaction.Headphones, ["applemusic"] = Reaction.Headphones,

        ["discord"] = Reaction.Wave, ["slack"] = Reaction.Wave, ["telegram"] = Reaction.Wave,
        ["whatsapp"] = Reaction.Wave, ["ms-teams"] = Reaction.Wave, ["teams"] = Reaction.Wave,
    };

    public static Reaction For(string? processName)
    {
        if (string.IsNullOrWhiteSpace(processName)) return Reaction.None;
        var n = processName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? processName[..^4] : processName;
        return map.TryGetValue(n, out var r) ? r : Reaction.None;
    }
}
