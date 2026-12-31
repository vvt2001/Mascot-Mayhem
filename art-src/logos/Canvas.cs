using System;
using System.IO;
using System.IO.Compression;
using System.Linq;

/// <summary>A picture with colours as 0xRRGGBB and separate alpha, 0 to 1.</summary>
public sealed class Canvas(int w, int h)
{
    public readonly int W = w, H = h;
    public readonly int[] Rgb = new int[w * h];
    public readonly float[] A = new float[w * h];

    public bool In(int x, int y) => (uint)x < W && (uint)y < H;
    public void Set(int x, int y, int c, float a = 1) { if (In(x, y)) { Rgb[y * W + x] = c; A[y * W + x] = a; } }
    public bool Solid(int x, int y) => In(x, y) && A[y * W + x] > 0;

    /// <summary>Puts part of another picture on this one, larger by a whole number.</summary>
    public void Stamp(Canvas from, int sx, int sy, int w, int h, int x, int y, bool flip = false, int size = 1)
    {
        for (int v = 0; v < h * size; v++)
            for (int u = 0; u < w * size; u++)
            {
                int px = sx + (flip ? w - 1 - u / size : u / size), py = sy + v / size;
                if (from.Solid(px, py)) Set(x + u, y + v, from.Rgb[py * from.W + px]);
            }
    }

    /// <summary>A ring of this colour around everything there is so far.</summary>
    public void Outline(int c, bool corners = false)
    {
        bool[] was = [.. A.Select(a => a > 0)];
        bool At(int x, int y) => In(x, y) && was[y * W + x];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                if (!At(x, y) && (At(x - 1, y) || At(x + 1, y) || At(x, y - 1) || At(x, y + 1) || corners && (At(x - 1, y - 1) || At(x + 1, y - 1) || At(x - 1, y + 1) || At(x + 1, y + 1)))) Set(x, y, c);
    }

    /// <summary>Without the empty rows and columns around it.</summary>
    public Canvas Trim(int border = 0)
    {
        int x0 = W, y0 = H, x1 = -1, y1 = -1;
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (Solid(x, y)) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
        var t = new Canvas(x1 - x0 + 1 + border * 2, y1 - y0 + 1 + border * 2);
        for (int y = 0; y < t.H; y++) for (int x = 0; x < t.W; x++) { int px = x + x0 - border, py = y + y0 - border; if (Solid(px, py)) t.Set(x, y, Rgb[py * W + px], A[py * W + px]); }
        return t;
    }

    // ---- Files ----

    public void Save(string path)
    {
        using FileStream f = File.Create(path);
        f.Write([137, 80, 78, 71, 13, 10, 26, 10]);
        Chunk(f, "IHDR", [.. Big(W), .. Big(H), 8, 6, 0, 0, 0]);
        using var data = new MemoryStream();
        using (var z = new ZLibStream(data, CompressionLevel.SmallestSize, true))
            for (int y = 0; y < H; y++)
            {
                z.WriteByte(0);
                for (int x = 0; x < W; x++) { int c = Rgb[y * W + x]; z.Write([(byte)(c >> 16), (byte)(c >> 8), (byte)c, (byte)Math.Clamp(A[y * W + x] * 255, 0, 255)]); }
            }
        Chunk(f, "IDAT", data.ToArray());
        Chunk(f, "IEND", []);

        static byte[] Big(int v) => [(byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v];
        static void Chunk(Stream s, string type, byte[] data)
        {
            byte[] body = [.. type.Select(c => (byte)c), .. data];
            uint crc = 0xffffffff;
            foreach (byte b in body) { crc ^= b; for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? 0xedb88320 ^ (crc >> 1) : crc >> 1; }
            s.Write(Big(data.Length)); s.Write(body); s.Write(Big((int)~crc));
        }
    }

    /// <summary>Eight bits a channel, with or without alpha, not interlaced: what Godot and these tools write.</summary>
    public static Canvas Load(string path)
    {
        byte[] f = File.ReadAllBytes(path);
        int Num(int at) => f[at] << 24 | f[at + 1] << 16 | f[at + 2] << 8 | f[at + 3];
        int w = Num(16), h = Num(20), n = f[25] switch { 6 => 4, 2 => 3, _ => 0 };
        if (f[24] != 8 || n == 0 || f[28] != 0) throw new NotSupportedException(path);
        using var packed = new MemoryStream();
        for (int at = 8; at < f.Length; at += 12 + Num(at)) if (f[at + 4] == 'I' && f[at + 5] == 'D') packed.Write(f, at + 8, Num(at));
        packed.Position = 0;
        using var z = new ZLibStream(packed, CompressionMode.Decompress);
        var c = new Canvas(w, h);
        byte[] row = new byte[w * n + 1], last = new byte[w * n + 1];
        for (int y = 0; y < h; y++)
        {
            z.ReadExactly(row);
            for (int i = 1; i < row.Length; i++)
            {
                int left = i > n ? row[i - n] : 0, up = last[i], corner = i > n ? last[i - n] : 0;
                int p = left + up - corner, a = Math.Abs(p - left), b = Math.Abs(p - up), d = Math.Abs(p - corner);
                row[i] += (byte)(row[0] switch { 1 => left, 2 => up, 3 => (left + up) / 2, 4 => a <= b && a <= d ? left : b <= d ? up : corner, _ => 0 });
            }
            for (int x = 0; x < w; x++) c.Set(x, y, row[x * n + 1] << 16 | row[x * n + 2] << 8 | row[x * n + 3], n == 4 ? row[x * n + 4] / 255f : 1);
            (row, last) = (last, row);
        }
        return c;
    }
}
