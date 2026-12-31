using System;
using System.IO;
using System.Linq;
using System.Numerics;

/// <summary>The icon of the game: a Pebble in front of the burst of the title. Every size is drawn on its own grid, so the small ones stay crisp.</summary>
public static class IconArt
{
    private const uint Ink = 0xff2b0f15, Pink = 0xffc45ee6, Violet = 0xffdd4f86, Deep = 0xff992c49;   // 0xAABBGGRR
    private static readonly View Front = new(68, 18);   // both eyes, the gem and the spikes on the back

    /// <summary>Grid: pixels of the drawing. Scale: how often each is repeated. Width: how much of the grid the Pebble fills.</summary>
    private static readonly (int Grid, int Scale, float Width)[] Sizes = [(64, 4, 0.82f), (64, 2, 0.82f), (64, 1, 0.82f), (48, 1, 0.84f), (32, 1, 0.88f), (24, 1, 1f), (16, 1, 1f)];

    public static void Draw(string folder, string[] only)
    {
        if (only.Length > 0 && !only.Contains("icon")) return;
        Picture[] all = [.. Sizes.Select(s => Enlarge(One(s.Grid, s.Width), s.Scale))];
        all[0].SavePng(Path.Combine(folder, "icon.png"));
        SaveIco(Path.Combine(folder, "icon.ico"), all);
        Console.WriteLine("icon: " + string.Join(" ", all.Select(p => p.W)));
    }

    private static Picture One(int n, float width)
    {
        var shape = new Shape();
        Mascots.All.First(u => u.Id == "pebble").Build(shape, new Pose(-1, false, false, false), 0);
        // The model is measured first and then drawn so that it is as wide as asked for.
        (int left, int right, _, _) = Edges(Render.Draw(shape, Front, 200));
        Picture big = Render.Draw(shape, Front, n * 3, Render.PixelsPerCell * (width * n - 2) / (right - left - 1));
        (left, right, int top, int bottom) = Edges(big);
        int w = right - left + 1, h = bottom - top + 1, dx = (n - w) / 2, dy = n >= 32 ? n - h - n / 16 : (n - h) / 2;

        var p = new Picture(n, n);
        if (n >= 32) Burst(p, dy + h * 3 / 4);   // nothing sticks out under its belly
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (big[left + x, top + y] is not 0 and uint c && (uint)(x + dx) < n && (uint)(y + dy) < n) p[x + dx, y + dy] = c | 0xff000000;
        return p;
    }

    /// <summary>A star with uneven rays: dark edge, pink, violet, and deep violet behind the mascot.</summary>
    private static void Burst(Picture p, int bottom)
    {
        float[] rays = [1f, 0.88f, 1f, 0.90f, 1f, 0.88f, 1f, 0.90f, 1f, 0.88f, 1f, 0.90f];
        int n = p.W;
        for (int y = 0; y < bottom; y++)
            for (int x = 0; x < n; x++)
            {
                var at = new Vector2(x + 0.5f - n / 2f, y + 0.5f - n * 0.52f);
                float turn = (MathF.Atan2(at.Y, at.X) / MathF.Tau + 1.02f) % 1 * rays.Length, along = turn % 1;
                int ray = (int)turn % rays.Length;
                // A ray is a straight-edged spike between two notches
                float tip = rays[ray] * n / 2f, notch = 0.72f * n / 2f, side = MathF.Abs(along - 0.5f) * 2;
                float edge = notch * tip / (notch + (tip - notch) * side), d = at.Length() / edge;
                float ink = 1 - 1.3f / (n / 2f);
                if (d < 1) p[x, y] = d > ink ? Ink : d > 0.87f ? Pink : d > 0.74f ? Violet : Deep;
            }
    }

    private static (int Left, int Right, int Top, int Bottom) Edges(Picture p)
    {
        (int l, int r, int t, int b) = (p.W, 0, p.H, 0);
        for (int y = 0; y < p.H; y++)
            for (int x = 0; x < p.W; x++)
                if (p[x, y] != 0) (l, r, t, b) = (Math.Min(l, x), Math.Max(r, x), Math.Min(t, y), Math.Max(b, y));
        return (l, r, t, b);
    }

    private static Picture Enlarge(Picture p, int k)
    {
        var big = new Picture(p.W * k, p.H * k);
        for (int y = 0; y < big.H; y++) for (int x = 0; x < big.W; x++) big[x, y] = p[x / k, y / k];
        return big;
    }

    /// <summary>The big picture is stored as PNG and the others as plain bitmaps, the way Windows itself does it.</summary>
    private static void SaveIco(string path, Picture[] all)
    {
        byte[][] data = [.. all.Select(p => p.W >= 256 ? Png(p) : Bitmap(p))];
        using var w = new BinaryWriter(File.Create(path));
        w.Write((short)0); w.Write((short)1); w.Write((short)all.Length);
        int at = 6 + 16 * all.Length;
        for (int i = 0; i < all.Length; i++)
        {
            w.Write((byte)all[i].W); w.Write((byte)all[i].H); w.Write((short)0);   // 256 is written as 0
            w.Write((short)1); w.Write((short)32); w.Write(data[i].Length); w.Write(at);
            at += data[i].Length;
        }
        foreach (byte[] d in data) w.Write(d);
    }

    private static byte[] Png(Picture p)
    {
        string file = Path.GetTempFileName();
        p.SavePng(file);
        byte[] b = File.ReadAllBytes(file);
        File.Delete(file);
        return b;
    }

    private static byte[] Bitmap(Picture p)
    {
        using var s = new MemoryStream();
        using var w = new BinaryWriter(s);
        int row = (p.W + 31) / 32 * 4;   // of the mask that old programs use: one bit a pixel
        w.Write(40); w.Write(p.W); w.Write(p.H * 2); w.Write((short)1); w.Write((short)32); w.Write(0);
        w.Write((p.W * 4 + row) * p.H); w.Write(0L); w.Write(0L);
        for (int y = p.H - 1; y >= 0; y--)
            for (int x = 0; x < p.W; x++) { uint c = p[x, y]; w.Write((byte)(c >> 16)); w.Write((byte)(c >> 8)); w.Write((byte)c); w.Write((byte)(c >> 24)); }
        for (int y = p.H - 1; y >= 0; y--)
        {
            var bits = new byte[row];
            for (int x = 0; x < p.W; x++) if (p[x, y] >> 24 == 0) bits[x / 8] |= (byte)(0x80 >> x % 8);
            w.Write(bits);
        }
        return s.ToArray();
    }
}
