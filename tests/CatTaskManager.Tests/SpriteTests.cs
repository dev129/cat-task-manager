using CatTaskManager.Core;
using CatTaskManager.Core.Sprites;
using Xunit;

namespace CatTaskManager.Tests;

public class SpriteTests
{
    public static IEnumerable<object[]> AllFrames() => Enum.GetValues<Fr>().Select(f => new object[] { f });

    [Theory]
    [MemberData(nameof(AllFrames))]
    public void Every_frame_draws_a_cat(Fr f)
    {
        var g = Grid.Frame(f, Pattern.Tabby);
        int filled = 0, ink = 0;
        foreach (var v in g) { if (v != Grid.T) filled++; if (v == Grid.INK) ink++; Assert.True(v <= Grid.SCREEN); }
        Assert.True(filled > 120, $"{f}: {filled} pixels");
        Assert.True(ink > 30, $"{f}: outline {ink}");
    }

    [Fact]
    public void Mood_frames_differ_from_plain_sitting()
    {
        var sit = Grid.Frame(Fr.Sit, Pattern.Plain);
        foreach (var f in new[] { Fr.Sweat0, Fr.Puff0, Fr.Eat0, Fr.Watch0, Fr.Phones0 })
        {
            var g = Grid.Frame(f, Pattern.Plain);
            int diff = 0;
            for (int y = 0; y < Grid.H; y++) for (int x = 0; x < Grid.W; x++) if (g[y, x] != sit[y, x]) diff++;
            Assert.True(diff > 15, $"{f} only differs by {diff} pixels");
        }
    }

    [Fact]
    public void Every_mood_and_reaction_has_frames_and_caption()
    {
        foreach (var m in Enum.GetValues<Mood>())
            foreach (var r in Enum.GetValues<Reaction>())
                foreach (var walking in new[] { true, false })
                {
                    Assert.NotEmpty(Animations.For(m, r, walking));
                    Assert.False(string.IsNullOrWhiteSpace(Animations.Caption(m, r, 50, 50)));
                }
    }

    [Fact]
    public void Faces_are_distinct_per_mood()
    {
        var faces = Enum.GetValues<Mood>().Select(m => Grid.Face(m, Pattern.Tabby)).ToList();
        foreach (var f in faces) Assert.Equal(Grid.FaceSize, f.GetLength(0));
        for (int i = 0; i < faces.Count; i++)
            for (int j = i + 1; j < faces.Count; j++)
                Assert.False(faces[i].Cast<byte>().SequenceEqual(faces[j].Cast<byte>()), $"face {i} == face {j}");
    }
}
