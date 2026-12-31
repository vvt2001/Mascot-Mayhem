using System;
using System.Collections.Generic;

/// <summary>The logos of the generations, drawn anew in big pixels after the pictures in "ref images/faction title logo".</summary>
public static class Factions
{
    private const int Ink = 0x150f2b;

    /// <summary>What a pixel of the small picture covers: how much of it is drawn at all, how bright that is, and how red.</summary>
    private struct Cover { public float Area, Light, Red; }

    private static Cover[] Shrink(Canvas c, int w, int h, Func<int, int, bool> drawn)
    {
        var to = new Cover[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int x0 = x * c.W / w, x1 = Math.Max(x0 + 1, (x + 1) * c.W / w), y0 = y * c.H / h, y1 = Math.Max(y0 + 1, (y + 1) * c.H / h);
                float n = 0, light = 0, red = 0;
                for (int v = y0; v < y1; v++)
                    for (int u = x0; u < x1; u++)
                    {
                        if (!drawn(u, v)) continue;
                        int p = c.Rgb[v * c.W + u], r = p >> 16, g = p >> 8 & 255, b = p & 255;
                        n++;
                        if (r > 150 && r > g * 2 && r > b * 1.6f) red++;
                        else light += (r * 0.3f + g * 0.55f + b * 0.15f) / 255;
                    }
                float all = (x1 - x0) * (y1 - y0);
                to[y * w + x] = new Cover { Area = n / all, Red = n > 0 ? red / n : 0, Light = n > red ? light / (n - red) : 0 };
            }
        return to;
    }

    private static Canvas Cut(Canvas c, int x0, int y0, int w, int h)
    {
        var to = new Canvas(w, h);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (c.In(x + x0, y + y0)) to.Set(x, y, c.Rgb[(y + y0) * c.W + x + x0], c.A[(y + y0) * c.W + x + x0]);
        return to;
    }

    /// <summary>White paper that can be reached from the edge is not part of the drawing.</summary>
    private static bool[] Paper(Canvas c, float white)
    {
        var paper = new bool[c.W * c.H];
        var open = new Stack<int>();
        void Try(int x, int y)
        {
            if (!c.In(x, y) || paper[y * c.W + x]) return;
            int p = c.Rgb[y * c.W + x];
            if (Math.Min(p >> 16, Math.Min(p >> 8 & 255, p & 255)) < white * 255) return;
            paper[y * c.W + x] = true;
            open.Push(y * c.W + x);
        }
        for (int x = 0; x < c.W; x++) { Try(x, 0); Try(x, c.H - 1); }
        for (int y = 0; y < c.H; y++) { Try(0, y); Try(c.W - 1, y); }
        while (open.TryPop(out int i)) { int x = i % c.W, y = i / c.W; Try(x - 1, y); Try(x + 1, y); Try(x, y - 1); Try(x, y + 1); }
        return paper;
    }

    private static int Tone(int[] ramp, float light, int x, int y, float dither)
    {
        float f = Math.Clamp(light, 0, 0.999f) * ramp.Length - 0.5f + ((x + y) % 2 == 0 ? dither : -dither);
        return ramp[Math.Clamp((int)MathF.Round(f), 0, ramp.Length - 1)];
    }

    private static readonly int[] Steel = [0x1a1a3a, 0x2b3056, 0x4d5f8c, 0x7590b8, 0xa3bad6, 0xcfdcec, 0xffffff];

    public static Canvas Advent(Canvas c, int width)
    {
        bool[] paper = Paper(c, 0.86f);
        bool Drawn(int x, int y) => !paper[y * c.W + x] && !(y > 313 && x is > 170 and < 425);   // the line of small print goes
        int h = (int)MathF.Round((float)c.H * width / c.W);
        Cover[] small = Shrink(c, width, h, Drawn);
        var to = new Canvas(width + 6, h + 6);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < width; x++)
            {
                Cover s = small[y * width + x];
                if (s.Area < 0.5f) continue;
                // More contrast than the original: cracks must survive the shrinking.
                to.Set(x + 3, y + 3, Tone(Steel, (s.Light - 0.12f) * 1.18f, x, y, 0.12f));
            }
        to.Outline(Ink);
        to.Outline(0x6a4bc4);
        return to.Trim();
    }

    public static Canvas Justice(Canvas c, int width)
    {
        // Half size of the original. The small print goes, the spike between its two words stays.
        bool Drawn(int x, int y) => c.A[y * c.W + x] > 0.5f && !(y > 712 && x is > 390 and < 880 && x is not (> 618 and < 668));
        c = Cut(c, 191, 51, 939, 690);
        bool Inner(int x, int y) => c.A[y * c.W + x] > 0.5f && !(y + 51 > 712 && x + 191 is > 390 and < 880 && x + 191 is not (> 618 and < 668));
        int h = (int)MathF.Round((float)c.H * width / c.W);
        Cover[] small = Shrink(c, width, h, Inner);
        var to = new Canvas(width + 6, h + 6);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < width; x++)
            {
                Cover s = small[y * width + x];
                bool red = s.Red * s.Area > 0.30f;
                if (s.Area < 0.5f && !red) continue;
                to.Set(x + 3, y + 3, red ? s.Red > 0.62f ? 0xf0164a : 0xb01040 : Tone(Steel, (s.Light - 0.1f) * 1.15f, x, y, 0.1f));
            }
        to.Outline(Ink);
        to.Outline(0xa03a52);
        return to.Trim();
    }

    public static Canvas Promise(Canvas c, int width)
    {
        const int x0 = 150, y0 = 72, w = 992, tall = 660;
        c = Cut(c, x0, y0, w, tall);
        bool Black(int x, int y) => (c.Rgb[y * c.W + x] & 255) < 128 && !(y + y0 is > 645 and < 690 && x + x0 < 812);
        int h = (int)MathF.Round((float)c.H * width / c.W);
        Cover[] small = Shrink(c, width, h, Black);
        var to = new Canvas(width + 8, h + 8);
        int[] gold = [0xfffbe0, 0xffeeb0, 0xffd873, 0xf5b84a];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < width; x++)
            {
                float a = small[y * width + x].Area;
                if (a < 0.2f) continue;
                int c1 = gold[Math.Clamp((int)((float)y / h * gold.Length + ((x + y) % 2 == 0 ? 0.2f : -0.2f)), 0, gold.Length - 1)];
                to.Set(x + 3, y + 3, a > 0.45f ? c1 : Mix(c1, 0x7a4b86, 0.45f));
            }
        to.Outline(Ink, true);
        to.Outline(0x6a4a86);
        return to.Trim();
    }

    public static int Mix(int a, int b, float t)
    {
        int M(int s) => (int)MathF.Round((a >> s & 255) * (1 - t) + (b >> s & 255) * t) << s;
        return M(16) | M(8) | M(0);
    }
}
