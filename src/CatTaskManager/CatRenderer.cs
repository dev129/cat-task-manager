using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CatTaskManager.Core;
using CatTaskManager.Core.Sprites;

namespace CatTaskManager;

/// <summary>Turns the pixel grids from Core into WPF bitmaps and tray icons.</summary>
static class CatRenderer
{
    public static readonly Breed Breed = Grid.Breeds[0];   // Orange Tabby, same as Feline UI's default cat
    static readonly int[] pal = Grid.Palette(Breed);
    static readonly Dictionary<(Fr, bool), BitmapSource> cache = new();

    public static BitmapSource Frame(Fr f, bool mirror)
    {
        if (cache.TryGetValue((f, mirror), out var hit)) return hit;
        var bmp = ToBitmap(Grid.Frame(f, Breed.Pattern), mirror);
        cache[(f, mirror)] = bmp;
        return bmp;
    }

    static int[] Pixels(byte[,] g, bool mirror)
    {
        int h = g.GetLength(0), w = g.GetLength(1);
        var px = new int[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                byte v = g[y, mirror ? w - 1 - x : x];
                if (v != Grid.T) px[y * w + x] = unchecked((int)0xFF000000) | pal[v];
            }
        return px;
    }

    static BitmapSource ToBitmap(byte[,] g, bool mirror)
    {
        int h = g.GetLength(0), w = g.GetLength(1);
        var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, Pixels(g, mirror), w * 4);
        bmp.Freeze();
        return bmp;
    }

    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

    /// <summary>Tray icon for a mood, drawn crisp at 32x32. Caller disposes the previous icon with <see cref="FreeIcon"/>.</summary>
    public static System.Drawing.Icon TrayIcon(Mood mood)
    {
        var face = Grid.Face(mood, Breed.Pattern);
        int n = face.GetLength(0), size = 32;
        using var bmp = new System.Drawing.Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                byte v = face[y * n / size, x * n / size];
                bmp.SetPixel(x, y, v == Grid.T ? System.Drawing.Color.Transparent : System.Drawing.Color.FromArgb(unchecked((int)0xFF000000) | pal[v]));
            }
        return System.Drawing.Icon.FromHandle(bmp.GetHicon());
    }

    public static void FreeIcon(System.Drawing.Icon? icon)
    {
        if (icon == null) return;
        var h = icon.Handle;
        icon.Dispose();
        DestroyIcon(h);
    }
}
