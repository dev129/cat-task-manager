using System;
using System.Collections.Generic;

namespace CatTaskManager.Core.Sprites
{
    public enum Fr { Sit, Blink, Meow, Walk0, Walk1, Walk2, Walk3, Run0, Run1, Run2, Run3, Sleep0, Sleep1, Held, Fall, Type0, Type1, Cover, Alert0, Alert1,
        Sweat0, Sweat1, Puff0, Puff1, Eat0, Eat1, Watch0, Watch1, Phones0, Phones1 }
    public enum Pattern { Plain, Tabby, Calico, Siamese }

    public sealed class Breed
    {
        public string Name; public Pattern Pattern;
        /// fur, light parts, markings, eyes, points, patches as 0xRRGGBB
        public int[] Rgb;
        public Breed(string n, Pattern p, params int[] rgb) { Name = n; Pattern = p; Rgb = rgb; }
    }

    /// Ported from CatPet (Feline UI, same author). Original procedural pixel cats, drawn into an indexed grid (no graphics library needed),
    /// so recolouring a stock breed or the user's own cat is only a palette swap.
    public static class Grid
    {
        public const int W = 40, H = 32;
        public const byte T = 0, INK = 1, FUR = 2, LIGHT = 3, MARK = 4, EYE = 5, PINK = 6, SHINE = 7, KEY = 8, KEYCAP = 9, POINT = 10, PATCH = 11,
            SWEAT = 12, FISH = 13, RED = 14, SCREEN = 15;
        public const int InkRgb = 0x2A1F26, PinkRgb = 0xFF8FAB, ShineRgb = 0xFFFFFF, KeyRgb = 0x464652, KeyCapRgb = 0xC8C8D4,
            SweatRgb = 0x7FD3FF, FishRgb = 0x8FB8DE, RedRgb = 0xE8475F, ScreenRgb = 0x9FE3FF;

        public static readonly Breed[] Breeds =
        {
            new Breed("Orange Tabby", Pattern.Tabby, 0xF28C38, 0xFFE3C4, 0xC9651E, 0x7BC96F, 0xF28C38, 0xC9651E),
            new Breed("Black", Pattern.Plain, 0x35303B, 0x413B47, 0x2A2630, 0xF2C14E, 0x35303B, 0x35303B),
            new Breed("White", Pattern.Plain, 0xF7F3EE, 0xFFFFFF, 0xE6E0D8, 0x6FB7E8, 0xF7F3EE, 0xF7F3EE),
            new Breed("Grey Tabby", Pattern.Tabby, 0x9C96A6, 0xD9D4DE, 0x6C6676, 0x8BC34A, 0x9C96A6, 0x6C6676),
            new Breed("Calico", Pattern.Calico, 0xFBF6EF, 0xFFFFFF, 0xE8913A, 0x5B8C5A, 0xFBF6EF, 0x3A3036),
            new Breed("Siamese", Pattern.Siamese, 0xF3E6D3, 0xF7EEE2, 0xD9C3A5, 0x5DA9E9, 0x5A4036, 0x5A4036),
            new Breed("Tuxedo", Pattern.Plain, 0x35303B, 0xFFFFFF, 0x2A2630, 0x9ED36A, 0x35303B, 0x35303B),
            new Breed("Indian Street Cat", Pattern.Tabby, 0xC8A27A, 0xF1E3CF, 0x9A7652, 0xC9A227, 0xC8A27A, 0x8A6A4C),
        };

        /// RGB for every grid index for a breed.
        public static int[] Palette(Breed b) => new[] { 0, InkRgb, b.Rgb[0], b.Rgb[1], b.Rgb[2], b.Rgb[3], PinkRgb, ShineRgb, KeyRgb, KeyCapRgb, b.Rgb[4], b.Rgb[5], SweatRgb, FishRgb, RedRgb, ScreenRgb };

        public static byte[,] Frame(Fr f, Pattern p)
        {
            var g = new byte[H, W];
            Draw(g, f);
            ApplyPattern(g, f, p);
            Outline(g);
            return g;
        }

        // ---------------- drawing primitives ----------------
        static void Px(byte[,] g, int x, int y, byte v) { if (x >= 0 && x < W && y >= 0 && y < H) g[y, x] = v; }
        static void Ell(byte[,] g, double cx, double cy, double rx, double ry, byte v)
        {
            for (int y = (int)Math.Floor(cy - ry); y <= (int)Math.Ceiling(cy + ry); y++)
                for (int x = (int)Math.Floor(cx - rx); x <= (int)Math.Ceiling(cx + rx); x++)
                {
                    double dx = (x - cx) / (rx + 0.3), dy = (y - cy) / (ry + 0.3);
                    if (dx * dx + dy * dy <= 1.0) Px(g, x, y, v);
                }
        }
        static void Rect(byte[,] g, int x0, int y0, int x1, int y1, byte v) { for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) Px(g, x, y, v); }
        static void Line(byte[,] g, double x0, double y0, double x1, double y1, double r, byte v)
        {
            int steps = (int)(Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0)) * 2) + 1;
            for (int i = 0; i <= steps; i++) { double t = i / (double)steps; Ell(g, x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, r, r, v); }
        }
        static void Curve(byte[,] g, double x0, double y0, double cx, double cy, double x1, double y1, double r, byte v, byte tip)
        {
            for (int i = 0; i <= 30; i++)
            {
                double t = i / 30.0, a = (1 - t) * (1 - t), b = 2 * (1 - t) * t, c = t * t;
                Ell(g, a * x0 + b * cx + c * x1, a * y0 + b * cy + c * y1, r, r, t > 0.8 ? tip : v);
            }
        }
        static void Tri(byte[,] g, double ax, double ay, double bx, double by, double cx, double cy, byte v)
        {
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                {
                    double d1 = (x - bx) * (ay - by) - (ax - bx) * (y - by), d2 = (x - cx) * (by - cy) - (bx - cx) * (y - cy), d3 = (x - ax) * (cy - ay) - (cx - ax) * (y - ay);
                    bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
                    if (!(neg && pos)) g[y, x] = v;
                }
        }

        // front-facing head
        static void Head(byte[,] g, int cx, int cy, int r, string eyes)
        {
            Tri(g, cx - r, cy - 1, cx - r + 1, cy - r - 3, cx - 1, cy - r + 1, FUR);
            Tri(g, cx + r, cy - 1, cx + r - 1, cy - r - 3, cx + 1, cy - r + 1, FUR);
            Px(g, cx - r + 1, cy - r - 1, POINT); Px(g, cx + r - 1, cy - r - 1, POINT);
            Px(g, cx - r + 1, cy - r, PINK); Px(g, cx + r - 1, cy - r, PINK);
            Ell(g, cx, cy, r, r - 1, FUR);
            Ell(g, cx, cy + 2, 2.2, 1.3, LIGHT);
            Px(g, cx, cy + 1, PINK);
            Eyes(g, cx - 2, cy - 1, cx + 2, cy - 1, eyes);
        }
        static void Eyes(byte[,] g, int lx, int ly, int rx, int ry, string mode)
        {
            foreach (var (x, y) in new[] { (lx, ly), (rx, ry) })
            {
                if (mode == "closed") { Px(g, x - 1, y + 1, INK); Px(g, x, y + 1, INK); }
                else if (mode == "wide") { Rect(g, x - 1, y - 1, x, y + 1, EYE); Px(g, x, y, INK); Px(g, x - 1, y - 1, SHINE); }
                else { Rect(g, x - 1, y, x, y + 1, EYE); Px(g, x, y + 1, INK); Px(g, x - 1, y, SHINE); }
            }
        }
        // side head looking right
        static void SideHead(byte[,] g, int cx, int cy, int r)
        {
            Tri(g, cx - 3, cy - r + 1, cx - 2, cy - r - 3, cx + 1, cy - r + 1, FUR);
            Tri(g, cx, cy - r + 1, cx + 2, cy - r - 3, cx + 3, cy - r + 2, FUR);
            Px(g, cx - 2, cy - r - 1, POINT); Px(g, cx + 2, cy - r - 1, POINT);
            Ell(g, cx, cy, r, r - 1, FUR);
            Ell(g, cx + r - 1, cy + 1, 2, 1.5, LIGHT);
            Px(g, cx + r + 1, cy, PINK);
            Rect(g, cx + 1, cy - 2, cx + 2, cy - 1, EYE); Px(g, cx + 2, cy - 1, INK); Px(g, cx + 1, cy - 2, SHINE);
        }
        static void Paw(byte[,] g, int x, int y) { Rect(g, x, y, x + 1, y, LIGHT); }

        static void SitBody(byte[,] g, bool frontLegs = true)
        {
            Curve(g, 12, 29, 4, 30, 5, 21, 1.2, FUR, POINT);         // tail curling up behind
            Ell(g, 15, 26, 6, 4, FUR);                               // haunch
            Ell(g, 19, 22, 7, 7, FUR);                               // body
            Ell(g, 22, 22, 3.5, 5, LIGHT);                           // chest
            if (frontLegs) { Rect(g, 19, 24, 20, 30, FUR); Rect(g, 22, 24, 23, 30, FUR); Paw(g, 19, 30); Paw(g, 22, 30); }
            Rect(g, 11, 29, 16, 30, FUR); Paw(g, 11, 30);
        }

        static void Draw(byte[,] g, Fr f)
        {
            switch (f)
            {
                case Fr.Sit: SitBody(g); Head(g, 22, 10, 6, "open"); break;
                case Fr.Blink: SitBody(g); Head(g, 22, 10, 6, "closed"); break;
                case Fr.Meow: SitBody(g); Head(g, 22, 9, 6, "closed"); Rect(g, 21, 12, 23, 13, PINK); Px(g, 22, 13, INK); break;
                case Fr.Walk0: case Fr.Walk1: case Fr.Walk2: case Fr.Walk3:
                    {
                        int k = f - Fr.Walk0;
                        int[] a = { 1, 0, -1, 0 }, b = { -1, 0, 1, 0 };
                        int sway = new[] { 0, 1, 0, -1 }[k];
                        Curve(g, 9, 20, 3, 18, 4 + sway, 11, 1.2, FUR, POINT);
                        Leg(g, 11 + a[k], 25, k == 1); Leg(g, 14 + b[k], 25, k == 3);
                        Ell(g, 18, 22, 10, 5, FUR); Ell(g, 19, 25, 7, 1.8, LIGHT);
                        Leg(g, 22 + b[k], 25, k == 3); Leg(g, 25 + a[k], 25, k == 1);
                        SideHead(g, 29, 15, 5);
                        break;
                    }
                case Fr.Run0: case Fr.Run1: case Fr.Run2: case Fr.Run3:
                    {
                        int k = f - Fr.Run0; bool open = k % 2 == 0; int up = open ? 0 : -1;
                        Line(g, 8, 19 + up, 1, 15 + up, 1.2, FUR); Px(g, 1, 15 + up, POINT);
                        if (open)
                        {
                            Line(g, 11, 22, k == 0 ? 4 : 5, 28, 1, FUR); Line(g, 13, 22, k == 0 ? 6 : 8, 29, 1, FUR);
                            Line(g, 24, 22, k == 0 ? 32 : 31, 27, 1, FUR); Line(g, 26, 22, k == 0 ? 34 : 33, 29, 1, FUR);
                        }
                        else
                        {
                            Line(g, 13, 22, 17, 29, 1, FUR); Line(g, 15, 22, 19, 29, 1, FUR);
                            Line(g, 22, 22, 20, 29, 1, FUR); Line(g, 24, 22, 22, 29, 1, FUR);
                        }
                        Ell(g, 18, 20 + up, 11, 4, FUR); Ell(g, 19, 23 + up, 7, 1.3, LIGHT);
                        SideHead(g, 30, 16 + up, 5);
                        break;
                    }
                case Fr.Sleep0: case Fr.Sleep1:
                    {
                        bool inh = f == Fr.Sleep1;
                        Ell(g, 19, 26, 12, 5, FUR);
                        Ell(g, 23, 25, 4, inh ? 3 : 2, FUR);
                        Curve(g, 8, 29, 14, 32, 27, 30, 1.2, FUR, POINT);
                        Head(g, 29, 24, 5, "closed");
                        break;
                    }
                case Fr.Held: case Fr.Fall:
                    {
                        bool fall = f == Fr.Fall;
                        Line(g, 21, 27, 25, 31, 1.2, FUR); Px(g, 25, 31, POINT);
                        if (fall)
                        {
                            Line(g, 17, 18, 11, 15, 1, FUR); Line(g, 23, 18, 29, 15, 1, FUR); Paw(g, 10, 15); Paw(g, 28, 15);
                            Line(g, 17, 25, 12, 29, 1, FUR); Line(g, 23, 25, 28, 29, 1, FUR); Paw(g, 11, 29); Paw(g, 28, 29);
                        }
                        else
                        {
                            Rect(g, 17, 22, 18, 27, FUR); Rect(g, 21, 22, 22, 27, FUR); Paw(g, 17, 27); Paw(g, 21, 27);
                            Rect(g, 15, 25, 16, 30, FUR); Rect(g, 23, 25, 24, 30, FUR); Paw(g, 15, 30); Paw(g, 23, 30);
                        }
                        Ell(g, 20, 20, 5, 8, FUR); Ell(g, 20, 21, 3, 5, LIGHT);
                        Head(g, 20, 9, 6, fall ? "wide" : "open");
                        break;
                    }
                case Fr.Type0: case Fr.Type1:
                    {
                        bool left = f == Fr.Type0;
                        SitBody(g, false);
                        Rect(g, 25, 28, 37, 30, KEY); for (int x = 26; x <= 36; x += 2) Px(g, x, 29, KEYCAP);
                        Line(g, 20, 22, 27, left ? 25 : 27, 1, FUR); Paw(g, 27, left ? 25 : 27);
                        Line(g, 22, 22, 31, left ? 27 : 25, 1, FUR); Paw(g, 31, left ? 27 : 25);
                        Head(g, 22, 11, 6, "open");
                        break;
                    }
                case Fr.Cover:
                    SitBody(g, false); Head(g, 22, 10, 6, "open");
                    Line(g, 19, 21, 20, 12, 1, FUR); Line(g, 25, 21, 24, 12, 1, FUR);
                    Ell(g, 20, 10, 2, 1.6, LIGHT); Ell(g, 24, 10, 2, 1.6, LIGHT);
                    break;
                case Fr.Alert0: case Fr.Alert1:
                    {
                        bool up = f == Fr.Alert0;
                        SitBody(g, false); Rect(g, 19, 24, 20, 30, FUR); Paw(g, 19, 30);
                        Line(g, 23, 21, up ? 29 : 30, up ? 12 : 15, 1, FUR); Paw(g, up ? 29 : 30, up ? 11 : 14);
                        Head(g, 22, 9, 6, "wide");
                        break;
                    }
                case Fr.Sweat0: case Fr.Sweat1:
                    {
                        bool a = f == Fr.Sweat0;
                        SitBody(g); Head(g, 22, 10, 6, "wide");
                        Rect(g, 22, 13, 23, 14, PINK);                                  // tongue out, panting
                        if (a) { Rect(g, 14, 6, 14, 7, SWEAT); Rect(g, 31, 9, 31, 10, SWEAT); Rect(g, 33, 4, 33, 5, SWEAT); }
                        else { Rect(g, 13, 9, 13, 10, SWEAT); Rect(g, 32, 5, 32, 6, SWEAT); Rect(g, 34, 11, 34, 12, SWEAT); }
                        break;
                    }
                case Fr.Puff0: case Fr.Puff1:
                    {
                        double grow = f == Fr.Puff1 ? 1 : 0;
                        Curve(g, 10, 29, 3, 30, 4, 21, 1.2, FUR, POINT);
                        Rect(g, 14, 28, 15, 30, FUR); Rect(g, 24, 28, 25, 30, FUR); Paw(g, 14, 30); Paw(g, 24, 30);
                        Ell(g, 20, 21, 10 + grow, 8 + grow, FUR);                       // round, overstuffed body
                        Ell(g, 21, 22, 6 + grow, 5 + grow, LIGHT);
                        Head(g, 21, 9, 6, "closed");
                        Ell(g, 15, 11, 1.6 + grow, 1.6, FUR); Ell(g, 27, 11, 1.6 + grow, 1.6, FUR);  // puffed cheeks
                        break;
                    }
                case Fr.Eat0: case Fr.Eat1:
                    {
                        bool up = f == Fr.Eat0;
                        Curve(g, 8, 25, 2, 22, 4, 15, 1.2, FUR, POINT);
                        Ell(g, 15, 25, 8, 4, FUR); Ell(g, 16, 27, 6, 1.5, LIGHT);
                        Rect(g, 10, 27, 11, 30, FUR); Rect(g, 19, 27, 20, 30, FUR); Paw(g, 10, 30); Paw(g, 19, 30);
                        SideHead(g, 26, up ? 21 : 23, 5);
                        Rect(g, 27, 27, 37, 30, RED); Rect(g, 28, 30, 36, 30, RED);    // bowl in front of the face
                        Ell(g, 32, 26, 3, 1.2, FISH); Tri(g, 35, 26, 37, 24, 37, 28, FISH); Px(g, 30, 26, INK);
                        break;
                    }
                case Fr.Watch0: case Fr.Watch1:
                    {
                        bool a = f == Fr.Watch0;
                        SitBody(g); Head(g, 22, 10, 6, a ? "open" : "wide");
                        Rect(g, 29, 19, 38, 27, KEY); Rect(g, 30, 20, 37, 26, SCREEN);  // little monitor
                        Rect(g, 31, a ? 22 : 24, 35, a ? 22 : 24, SHINE);
                        Rect(g, 33, 28, 34, 30, KEY);
                        break;
                    }
                case Fr.Phones0: case Fr.Phones1:
                    {
                        bool a = f == Fr.Phones0;
                        SitBody(g); Head(g, 22, a ? 10 : 9, 6, a ? "closed" : "open");
                        int hy = a ? 10 : 9;
                        Curve(g, 16, hy - 2, 22, hy - 13, 28, hy - 2, 0.7, KEY, KEY);   // headband
                        Ell(g, 15.5, hy, 1.5, 2.5, RED); Ell(g, 28.5, hy, 1.5, 2.5, RED);
                        int ny = a ? 6 : 3;                                              // bobbing music note
                        Rect(g, 35, ny, 35, ny + 4, INK); Rect(g, 33, ny + 4, 34, ny + 5, INK); Px(g, 36, ny, INK); Px(g, 37, ny + 1, INK);
                        break;
                    }
            }
        }
        /// Head-only grid (24x24) for tray icons, one look per mood.
        public const int FaceSize = 24;
        public static byte[,] Face(Mood mood, Pattern p)
        {
            var g = new byte[H, W];
            int cx = 20, cy = 16;
            switch (mood)
            {
                case Mood.Sleep: Head(g, cx, cy, 7, "closed"); Rect(g, 27, 4, 30, 4, INK); Px(g, 29, 5, INK); Px(g, 28, 6, INK); Rect(g, 27, 7, 30, 7, INK); break;
                case Mood.Sweat: Head(g, cx, cy, 7, "wide"); Rect(g, cx, cy + 3, cx + 1, cy + 4, PINK); Rect(g, 11, 12, 11, 14, SWEAT); Rect(g, 29, 9, 29, 11, SWEAT); break;
                case Mood.Puffed: Head(g, cx, cy, 8, "closed"); Ell(g, 13, 18, 2.5, 2.5, FUR); Ell(g, 27, 18, 2.5, 2.5, FUR); break;
                case Mood.Eat: Head(g, cx, cy, 7, "closed"); Ell(g, cx, cy + 6, 3, 1.2, FISH); break;
                case Mood.RunAway: Head(g, cx, cy, 7, "wide"); Rect(g, 9, 14, 11, 14, INK); Rect(g, 8, 18, 11, 18, INK); break;
                default: Head(g, cx, cy, 7, "open"); break;
            }
            ApplyPattern(g, Fr.Sit, p);
            Outline(g);
            var face = new byte[FaceSize, FaceSize];
            for (int y = 0; y < FaceSize; y++) for (int x = 0; x < FaceSize; x++) face[y, x] = g[y + 4, x + 8];
            return face;
        }

        static void Leg(byte[,] g, int x, int y, bool lifted) { Rect(g, x, y, x + 1, lifted ? 28 : 30, FUR); Paw(g, x, lifted ? 28 : 30); }

        static void ApplyPattern(byte[,] g, Fr f, Pattern p)
        {
            if (p == Pattern.Tabby)
            {
                for (int y = 0; y < H - 3; y++) for (int x = 0; x < W; x++)
                        if (g[y, x] == FUR && (x + y / 2) % 4 == 0) g[y, x] = MARK;
            }
            else if (p == Pattern.Calico)
            {
                var spots = f >= Fr.Walk0 && f <= Fr.Run3 ? new[] { (14, 20, 4, MARK), (22, 21, 3, PATCH), (29, 12, 3, MARK) }
                                                          : new[] { (17, 19, 4, MARK), (14, 26, 3, PATCH), (19, 6, 3, PATCH) };
                foreach (var (cx, cy, r, v) in spots)
                    for (int y = cy - r; y <= cy + r; y++) for (int x = cx - r; x <= cx + r; x++)
                            if (x >= 0 && y >= 0 && x < W && y < H && g[y, x] == FUR && (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r) g[y, x] = v;
            }
            else if (p == Pattern.Siamese)
            {
                for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                        if (g[y, x] == LIGHT && y >= H - 4) g[y, x] = POINT;   // dark socks
            }
        }

        static void Outline(byte[,] g)
        {
            var add = new List<(int, int)>();
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                {
                    if (g[y, x] != T) continue;
                    bool edge = (x > 0 && g[y, x - 1] > INK) || (x < W - 1 && g[y, x + 1] > INK) || (y > 0 && g[y - 1, x] > INK) || (y < H - 1 && g[y + 1, x] > INK);
                    if (edge) add.Add((x, y));
                }
            foreach (var (x, y) in add) g[y, x] = INK;
        }

    }
}
