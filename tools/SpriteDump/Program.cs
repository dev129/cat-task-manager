// Dev tool: dumps the pixel cat grids as JSON (for previews) and writes the app icon (.ico).
//   dotnet run --project tools/SpriteDump -- json out.json
//   dotnet run --project tools/SpriteDump -- ico  src/CatTaskManager/Assets/cat.ico
using System.Text.Json;
using CatTaskManager.Core;
using CatTaskManager.Core.Sprites;

var breed = Grid.Breeds[0]; // Orange Tabby
var pal = Grid.Palette(breed);

if (args.Length == 2 && args[0] == "json")
{
    var frames = Enum.GetValues<Fr>().ToDictionary(f => f.ToString(), f => ToRows(Grid.Frame(f, breed.Pattern)));
    var faces = Enum.GetValues<Mood>().ToDictionary(m => m.ToString(), m => ToRows(Grid.Face(m, breed.Pattern)));
    File.WriteAllText(args[1], JsonSerializer.Serialize(new { palette = pal, frames, faces }));
    return 0;
}
if (args.Length == 2 && args[0] == "ico")
{
    var face = Grid.Face(Mood.Normal, breed.Pattern);
    var sizes = new[] { 16, 24, 32, 48, 64, 128 };
    var images = sizes.Select(s => Dib(face, pal, s)).ToList();
    using var fs = File.Create(args[1]);
    using var w = new BinaryWriter(fs);
    w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
    int offset = 6 + 16 * sizes.Length;
    for (int i = 0; i < sizes.Length; i++)
    {
        int s = sizes[i];
        w.Write((byte)(s >= 256 ? 0 : s)); w.Write((byte)(s >= 256 ? 0 : s)); w.Write((byte)0); w.Write((byte)0);
        w.Write((short)1); w.Write((short)32); w.Write(images[i].Length); w.Write(offset);
        offset += images[i].Length;
    }
    foreach (var img in images) w.Write(img);
    return 0;
}
Console.Error.WriteLine("usage: json <file> | ico <file>");
return 1;

static int[][] ToRows(byte[,] g) =>
    Enumerable.Range(0, g.GetLength(0)).Select(y => Enumerable.Range(0, g.GetLength(1)).Select(x => (int)g[y, x]).ToArray()).ToArray();

// 32-bit BMP (DIB) icon image, nearest-neighbour scaled, bottom-up rows + 1-bit AND mask.
static byte[] Dib(byte[,] g, int[] pal, int size)
{
    int n = g.GetLength(0);
    using var ms = new MemoryStream();
    using var w = new BinaryWriter(ms);
    w.Write(40); w.Write(size); w.Write(size * 2); w.Write((short)1); w.Write((short)32);
    w.Write(0); w.Write(size * size * 4); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
    for (int y = size - 1; y >= 0; y--)
        for (int x = 0; x < size; x++)
        {
            byte v = g[y * n / size, x * n / size];
            if (v == Grid.T) { w.Write(0); continue; }
            int rgb = pal[v];
            w.Write((byte)(rgb & 255)); w.Write((byte)((rgb >> 8) & 255)); w.Write((byte)((rgb >> 16) & 255)); w.Write((byte)255);
        }
    int maskRow = ((size + 31) / 32) * 4;
    w.Write(new byte[maskRow * size]);
    return ms.ToArray();
}
