using CatTaskManager.Core;
using Xunit;

namespace CatTaskManager.Tests;

public class MoodEngineTests
{
    static readonly DateTime T0 = new(2026, 12, 24, 12, 0, 0, DateTimeKind.Utc);
    static Snapshot S(double cpu, double ram = 50, bool fs = false, string? fg = null) => new(cpu, ram, fs, fg);

    /// Feeds the same reading every second for n seconds, returns the last mood.
    static Mood Feed(MoodEngine e, ref DateTime t, Snapshot s, int seconds)
    {
        Mood m = e.Current;
        for (int i = 0; i < seconds; i++) { m = e.Update(s, t); t = t.AddSeconds(1); }
        return m;
    }

    [Fact]
    public void Starts_normal()
    {
        var e = new MoodEngine();
        Assert.Equal(Mood.Normal, e.Update(S(40), T0));
    }

    [Fact]
    public void Sweats_only_after_cpu_stays_high_for_5_seconds()
    {
        var e = new MoodEngine(); var t = T0;
        Assert.Equal(Mood.Normal, Feed(e, ref t, S(95), 5));   // t = 0..4 s
        Assert.Equal(Mood.Sweat, Feed(e, ref t, S(95), 1));    // t = 5 s
    }

    [Fact]
    public void Short_cpu_spike_does_not_sweat()
    {
        var e = new MoodEngine(); var t = T0;
        Feed(e, ref t, S(95), 3);
        Feed(e, ref t, S(30), 1);
        Assert.Equal(Mood.Normal, Feed(e, ref t, S(95), 4));
    }

    [Fact]
    public void Sweat_has_hysteresis()
    {
        var e = new MoodEngine(); var t = T0;
        Feed(e, ref t, S(95), 6);
        Assert.Equal(Mood.Sweat, Feed(e, ref t, S(77), 3));    // between 75 and 80: keeps sweating
        Assert.Equal(Mood.Normal, Feed(e, ref t, S(60), 1));   // clearly below: stops
    }

    [Fact]
    public void Puffs_when_ram_over_85_and_recovers_below_80()
    {
        var e = new MoodEngine(); var t = T0;
        Assert.Equal(Mood.Puffed, Feed(e, ref t, S(30, 90), 1));
        Assert.Equal(Mood.Puffed, Feed(e, ref t, S(30, 82), 1));
        Assert.Equal(Mood.Normal, Feed(e, ref t, S(30, 70), 1));
    }

    [Fact]
    public void Sleeps_after_a_minute_idle_and_wakes_on_activity()
    {
        var e = new MoodEngine(); var t = T0;
        Assert.Equal(Mood.Normal, Feed(e, ref t, S(3), 60));
        Assert.Equal(Mood.Sleep, Feed(e, ref t, S(3), 1));
        Assert.Equal(Mood.Sleep, Feed(e, ref t, S(13), 1));    // within hysteresis
        Assert.Equal(Mood.Normal, Feed(e, ref t, S(40), 1));
    }

    [Fact]
    public void Eats_for_3_seconds_after_end_task()
    {
        var e = new MoodEngine(); var t = T0;
        e.NotifyEndTask(t);
        Assert.Equal(Mood.Eat, Feed(e, ref t, S(40), 3));
        Assert.Equal(Mood.Normal, Feed(e, ref t, S(40), 1));
    }

    [Fact]
    public void Full_screen_app_beats_everything()
    {
        var e = new MoodEngine(); var t = T0;
        Feed(e, ref t, S(95, 95), 6);
        e.NotifyEndTask(t);
        Assert.Equal(Mood.RunAway, e.Update(S(95, 95, fs: true), t));
    }

    [Fact]
    public void Priority_is_puffed_over_sweat()
    {
        var e = new MoodEngine(); var t = T0;
        Assert.Equal(Mood.Puffed, Feed(e, ref t, S(95, 95), 6));
    }

    [Theory]
    [InlineData("chrome", Reaction.Watch)]
    [InlineData("Code.exe", Reaction.Keyboard)]
    [InlineData("Spotify", Reaction.Headphones)]
    [InlineData("Discord", Reaction.Wave)]
    [InlineData("calc", Reaction.None)]
    [InlineData(null, Reaction.None)]
    public void Reaction_map(string? name, Reaction expected) => Assert.Equal(expected, ReactionMap.For(name));

    [Fact]
    public void Reaction_only_in_normal_mood()
    {
        var e = new MoodEngine(); var t = T0;
        e.Update(S(40, fg: "chrome"), t);
        Assert.Equal(Reaction.Watch, e.CurrentReaction);
        Feed(e, ref t, S(95, fg: "chrome"), 6);
        Assert.Equal(Reaction.None, e.CurrentReaction);
    }
}
