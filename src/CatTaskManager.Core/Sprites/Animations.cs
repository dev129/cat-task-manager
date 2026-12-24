namespace CatTaskManager.Core.Sprites;

/// <summary>Which frames to loop for a mood or reaction. Each frame is shown for <see cref="FrameMs"/>.</summary>
public static class Animations
{
    public const int FrameMs = 160;

    public static Fr[] For(Mood mood, Reaction reaction, bool walking) => mood switch
    {
        Mood.Sleep => Hold(5, Fr.Sleep0, Fr.Sleep1),
        Mood.Sweat => new[] { Fr.Sweat0, Fr.Sweat0, Fr.Sweat1, Fr.Sweat1 },
        Mood.Puffed => Hold(3, Fr.Puff0, Fr.Puff1),
        Mood.Eat => new[] { Fr.Eat0, Fr.Eat1 },
        Mood.RunAway => new[] { Fr.Run0, Fr.Run1, Fr.Run2, Fr.Run3 },
        _ => reaction switch
        {
            Reaction.Watch => Hold(4, Fr.Watch0, Fr.Watch1),
            Reaction.Keyboard => new[] { Fr.Type0, Fr.Type1 },
            Reaction.Headphones => Hold(3, Fr.Phones0, Fr.Phones1),
            Reaction.Wave => new[] { Fr.Alert0, Fr.Alert0, Fr.Alert1, Fr.Alert1 },
            _ => walking ? new[] { Fr.Walk0, Fr.Walk1, Fr.Walk2, Fr.Walk3 }
                         : new[] { Fr.Sit, Fr.Sit, Fr.Sit, Fr.Sit, Fr.Sit, Fr.Sit, Fr.Blink, Fr.Sit, Fr.Sit, Fr.Sit },
        },
    };

    /// <summary>Short caption shown on the stage.</summary>
    public static string Caption(Mood mood, Reaction reaction, double cpu, double ram) => mood switch
    {
        Mood.Sleep => "Zzz... your PC is chilling, so am I",
        Mood.Sweat => $"So hot in here! CPU at {cpu:0}%",
        Mood.Puffed => $"I ate too much RAM ({ram:0}%)",
        Mood.Eat => "Yum! Thanks for the snack",
        Mood.RunAway => "Game time! I'll be back when you're done",
        _ => reaction switch
        {
            Reaction.Watch => "Ooh, what are we watching?",
            Reaction.Keyboard => "Let me help you type",
            Reaction.Headphones => "Nice tune!",
            Reaction.Wave => "Say hi from me!",
            _ => "All good, just patrolling",
        },
    };

    /// <summary>Each frame repeated n times in a row (slower animation).</summary>
    static Fr[] Hold(int n, params Fr[] frames) => frames.SelectMany(f => Enumerable.Repeat(f, n)).ToArray();
}
