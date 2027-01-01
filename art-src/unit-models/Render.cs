using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;

public sealed class Picture(int w, int h)
{
    public readonly int W = w, H = h;
    public readonly uint[] Pixels = new uint[w * h];   // 0xAABBGGRR
    public uint this[int x, int y] { get => Pixels[y * W + x]; set => Pixels[y * W + x] = value; }

    public void SavePng(string path)
    {
        using FileStream f = File.Create(path);
        f.Write([137, 80, 78, 71, 13, 10, 26, 10]);
        byte[] head = [.. Big(W), .. Big(H), 8, 6, 0, 0, 0];
        Chunk(f, "IHDR", head);
        using var data = new MemoryStream();
        using (var z = new ZLibStream(data, CompressionLevel.SmallestSize, true))
            for (int y = 0; y < H; y++)
            {
                z.WriteByte(0);
                for (int x = 0; x < W; x++) z.Write(BitConverter.GetBytes(this[x, y]));
            }
        Chunk(f, "IDAT", data.ToArray());
        Chunk(f, "IEND", []);
    }

    private static byte[] Big(int v) => [(byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v];

    private static void Chunk(Stream s, string type, byte[] data)
    {
        byte[] body = [.. type.Select(c => (byte)c), .. data];
        uint crc = 0xffffffff;
        foreach (byte b in body) { crc ^= b; for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? 0xedb88320 ^ (crc >> 1) : crc >> 1; }
        s.Write(Big(data.Length)); s.Write(body); s.Write(Big((int)~crc));
    }
}

/// <summary>Where a model is looked at from, in degrees. Angle turns the model, clockwise as seen on screen.</summary>
public readonly record struct View(float Angle, float Pitch)
{
    /// <summary>Right and left are turned a little towards the viewer, or the faces would never be seen from the side.</summary>
    private static readonly float[] Angles = [24, 52, 90, 128, 156, 222, 270, 318];

    /// <summary>Direction 0 faces right, then clockwise. Seen from lower than the game camera (55), so faces stay
    /// visible. Sprites in this genre always cheat like this.</summary>
    public static View Unit(int direction) => new(Angles[direction], 32);
    /// <summary>Buildings are not turned: X = right, Z = towards the viewer.</summary>
    public static readonly View Building = new(0, 45);

    public Vector3 Up => new(0, MathF.Cos(Pitch * MathF.PI / 180), -MathF.Sin(Pitch * MathF.PI / 180));
    public Vector3 ToCamera => new(0, MathF.Sin(Pitch * MathF.PI / 180), MathF.Cos(Pitch * MathF.PI / 180));

    public Vector3 ToWorld(Vector3 m)
    {
        (float s, float c) = MathF.SinCos(Angle * MathF.PI / 180);
        return new Vector3(m.X * c - m.Z * s, m.Y, m.X * s + m.Z * c);
    }

    public Vector3 ToModel(Vector3 w)
    {
        (float s, float c) = MathF.SinCos(Angle * MathF.PI / 180);
        return new Vector3(w.X * c + w.Z * s, w.Y, -w.X * s + w.Z * c);
    }
}

/// <summary>Turns a Shape into pixel art: flat light bands, dark outline, clean edges between body parts.</summary>
public static class Render
{
    public const int PixelsPerCell = 16;
    private const int Samples = 4;
    private static readonly Vector3 Light = Vector3.Normalize(new Vector3(-0.55f, 0.8f, 0.45f));

    /// <summary>Position on the picture, in pixels right of and above the spot the model stands on.</summary>
    public static Vector2 Project(Vector3 model, View view)
    {
        Vector3 w = view.ToWorld(model);
        return new Vector2(w.X, Vector3.Dot(w, view.Up)) * PixelsPerCell;
    }

    private struct Hit { public Mat Mat; public float Tone, Depth; public int Group; }

    /// <summary>Square picture with the standing point in the middle. Sparse: most of it is empty, so look roughly first where anything is.</summary>
    public static Picture Draw(Shape shape, View view, int size, float pixelsPerCell = PixelsPerCell, bool sparse = false)
    {
        var tone = new int[size * size];
        var hits = new Hit[size * size];
        var solid = new bool[size * size];
        Vector3 toCamera = view.ToModel(view.ToCamera), light = view.ToModel(Light), upward = view.Up;
        // One ray for every 2 x 2 pixels; whatever is within 8 pixels of a hit is drawn with care
        bool[]? near = sparse ? new bool[size * size] : null;
        if (near != null)
            Parallel.For(0, size / 2, row =>
            {
                for (int x = 1, y = row * 2 + 1; x < size; x += 2)
                    if (Trace(shape, view.ToModel(Vector3.UnitX * ((x - size / 2f) / pixelsPerCell) + upward * ((size / 2f - y) / pixelsPerCell)), toCamera, light, out _))
                        for (int ny = Math.Max(0, y - 8); ny < Math.Min(size, y + 8); ny++) for (int nx = Math.Max(0, x - 8); nx < Math.Min(size, x + 8); nx++) near[ny * size + nx] = true;
            });
        Parallel.For(0, size, y =>
        {
            var found = new Hit[Samples * Samples];
            for (int x = 0; x < size; x++)
            {
                if (near != null && !near[y * size + x]) continue;
                int n = 0;
                for (int s = 0; s < Samples * Samples; s++)
                {
                    float u = (x + (s % Samples + 0.5f) / Samples - size / 2f) / pixelsPerCell;
                    float v = (size / 2f - y - (s / Samples + 0.5f) / Samples) / pixelsPerCell;
                    if (Trace(shape, view.ToModel(Vector3.UnitX * u + upward * v), toCamera, light, out Hit h)) found[n++] = h;
                }
                if (n * 2 < Samples * Samples) continue;
                int i = y * size + x;
                solid[i] = true;
                // The most common colour wins, so small details stay crisp instead of turning into a blur.
                Mat best = found.Take(n).GroupBy(h => h.Mat).MaxBy(g => g.Sum(h => h.Mat.Kind == Kind.Glow ? 1.3f : 1f))!.Key;
                Hit[] same = [.. found.Take(n).Where(h => h.Mat == best)];
                hits[i] = same[0] with { Tone = same.Average(h => h.Tone), Depth = same.Average(h => h.Depth) };
                tone[i] = hits[i].Tone switch { < 0.30f => 0, < 0.60f => 1, < 0.97f => 2, _ => 3 };
            }
        });

        var picture = new Picture(size, size);
        int[] dx = [1, -1, 0, 0], dy = [0, 0, 1, -1];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int i = y * size + x;
                if (solid[i])
                {
                    bool behind = false;
                    for (int k = 0; k < 4; k++)
                    {
                        int nx = x + dx[k], ny = y + dy[k];
                        if ((uint)nx >= size || (uint)ny >= size || !solid[ny * size + nx]) continue;
                        behind |= hits[ny * size + nx].Depth - hits[i].Depth > 0.22f && hits[ny * size + nx].Group != hits[i].Group;
                    }
                    picture[x, y] = Pack(Shade(hits[i].Mat, tone[i], behind), hits[i].Mat.Kind == Kind.Glow);
                    if (hits[i].Mat.Kind == Kind.Veil) picture[x, y] = picture[x, y] & 0xffffff | 0xb4000000;
                }
                else
                {
                    Vector3 sum = default;
                    int n = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        int nx = x + dx[k], ny = y + dy[k];
                        if ((uint)nx < size && (uint)ny < size && solid[ny * size + nx]) { sum += Rgb(hits[ny * size + nx].Mat.Rgb); n++; }
                    }
                    if (n > 0) picture[x, y] = Pack(sum / n * 0.22f + new Vector3(0.05f, 0.03f, 0.10f));
                }
            }
        foreach (Bubble b in shape.Bubbles) Glaze(picture, b, view, pixelsPerCell, i => solid[i] ? hits[i].Depth : null);
        return picture;
    }

    /// <summary>Lays a bubble over the picture. Its glass and its water are see-through, so the ground shows behind them in the game.</summary>
    private static void Glaze(Picture picture, Bubble b, View view, float pixelsPerCell, Func<int, float?> depth)
    {
        int size = picture.W;
        Vector3 toCamera = view.ToModel(view.ToCamera);
        float cosine = view.Up.Y, sine = -view.Up.Z;
        Vector3 middle = view.ToWorld(b.Center);
        float cx = size / 2f + middle.X * pixelsPerCell, cy = size / 2f - Vector3.Dot(middle, view.Up) * pixelsPerCell;
        float rx = b.Wide * pixelsPerCell, ry = MathF.Sqrt(b.High * b.High * cosine * cosine + b.Wide * b.Wide * sine * sine) * pixelsPerCell;
        // The face of the water: a circle that is seen from the side, so an ellipse
        float wide = rx * MathF.Sqrt(MathF.Max(0, 1 - b.Water * b.Water)), flat = wide * sine, level = cy - b.Water * b.High * cosine * pixelsPerCell;
        Vector3 rim = Rgb(0xdff6ff), low = Rgb(0x6fb4ea), air = Rgb(0xbfe6ff), water = Rgb(0x4aa6ee), face = Rgb(0xa9e4ff), white = new(1, 1, 1), rose = Rgb(0xffc6ea), dark = Rgb(0x1c3560);
        void Over(int x, int y, Vector3 c, float a)
        {
            uint old = picture[x, y];
            float under = (old >> 24) / 255f;
            if (under > 0.9f) under = 1;
            Vector3 was = new Vector3(old & 255, old >> 8 & 255, old >> 16 & 255) / 255;
            float sum = a + under * (1 - a);
            Vector3 now = (c * a + was * under * (1 - a)) / sum;
            static uint B(float f) => (uint)Math.Clamp(MathF.Round(f * 255), 0, 255);
            picture[x, y] = B(sum) << 24 | B(now.Z) << 16 | B(now.Y) << 8 | B(now.X);
        }
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float qx = (x + 0.5f - cx) / rx, qy = (cy - y - 0.5f) / ry, d = MathF.Sqrt(qx * qx + qy * qy), edge = (1 - d) * rx;
                if (edge < -1) continue;
                bool wet = false;
                if (depth(y * size + x) is { } far)
                {
                    Vector3 p = view.ToModel(Vector3.UnitX * ((x + 0.5f - size / 2f) / pixelsPerCell) + view.Up * ((size / 2f - y - 0.5f) / pixelsPerCell)) + toCamera * far, off = p - b.Center;
                    if (Vector3.Dot(off, toCamera) > 0 && off.Length() > MathF.Max(b.Wide, b.High) * 1.03f) continue;   // in front of the bubble
                    wet = off.Y < b.Water * b.High;
                }
                float turn = MathF.Atan2(qy, qx) * 180 / MathF.PI;
                if (edge < 0) { Over(x, y, dark, 0.55f); continue; }
                // Water first, then the glass in front of it
                float ripple = MathF.Sin(qx * 9 + b.Phase * MathF.Tau) * 0.9f, across = (x + 0.5f - cx) / wide, bow = MathF.Abs(across) < 1 ? flat * MathF.Sqrt(1 - across * across) : -1;
                float below = y + 0.5f - level - ripple;
                if (wet || bow >= 0 && below > bow || bow < 0 && y + 0.5f > level) Over(x, y, water, 0.40f);
                else if (bow >= 0 && below > -bow) Over(x, y, face, 0.42f);
                if (bow >= 0 && MathF.Abs(below - bow) < 0.7f) Over(x, y, white, 0.75f);
                else if (bow >= 0 && !wet && MathF.Abs(below + bow) < 0.6f) Over(x, y, white, 0.35f);
                Over(x, y, air, 0.08f + 0.26f * d * d * d * d);
                if (edge < 1.5f) Over(x, y, turn is > 20 and < 200 ? rim : low, 0.95f);
                else if (edge is > 2.6f and < 5.2f && turn is > 104 and < 166) Over(x, y, white, 0.90f);
                else if (edge is > 2.6f and < 4.2f && turn is > -62 and < -18) Over(x, y, rose, 0.70f);
                else if (edge is > 2.6f and < 5.2f && turn is > 86 and < 96) Over(x, y, white, 0.80f);
            }
        // Little bubbles of air climb to the face of the water
        for (int k = 0; k < 5; k++)
        {
            float rise = (b.Phase + k * 0.41f) % 1, r = 1.2f + k % 3 * 0.55f, y0 = -0.82f + rise * (b.Water + 0.78f), x0 = (k - 2) * 0.24f + MathF.Sin(rise * 6 + k) * 0.03f;
            float px = cx + x0 * rx, py = cy - y0 * ry;
            for (int y = (int)(py - 4); y <= py + 4; y++) for (int x = (int)(px - 4); x <= px + 4; x++) { float o = MathF.Sqrt((x + 0.5f - px) * (x + 0.5f - px) + (y + 0.5f - py) * (y + 0.5f - py)); if (o <= r + 0.35f && o > r - 0.75f) Over(x, y, rim, 0.85f); }
        }
    }

    private static bool Trace(Shape shape, Vector3 from, Vector3 toCamera, Vector3 light, out Hit hit)
    {
        hit = default;
        const float far = 7;
        // Most rays miss everything; the bounding spheres tell that quickly.
        float t = far * 2;
        foreach ((_, var parts) in shape.Groups)
            foreach (Part part in parts)
            {
                Vector3 v = part.Center - from;
                float along = Vector3.Dot(v, toCamera), r = part.Bound + 0.05f, off = r * r - (v.LengthSquared() - along * along);
                if (off > 0) t = MathF.Min(t, far - along - MathF.Sqrt(off));
            }
        if (t >= far * 2) return false;
        Vector3 p = default;
        for (int i = 0; ; i++)
        {
            p = from + toCamera * (far - t);
            float d = shape.Distance(p);
            if (d < 0.004f) break;
            t += d * 0.85f;
            if (t > far * 2 || i > 140) return false;
        }
        const float e = 0.006f;
        Vector3 n = Vector3.Normalize(new Vector3(
            shape.Distance(p + new Vector3(e, 0, 0)) - shape.Distance(p - new Vector3(e, 0, 0)),
            shape.Distance(p + new Vector3(0, e, 0)) - shape.Distance(p - new Vector3(0, e, 0)),
            shape.Distance(p + new Vector3(0, 0, e)) - shape.Distance(p - new Vector3(0, 0, e))));
        hit.Mat = shape.MatAt(p, out hit.Group);
        hit.Depth = far - t;
        if (hit.Mat.Kind is Kind.Glow or Kind.Veil) { hit.Tone = 1; return true; }

        float lit = Vector3.Dot(n, light);
        if (lit > 0)
            for (float s = 0.06f; s < 2.5f;)
            {
                float d = shape.Distance(p + n * 0.02f + light * s);
                if (d < 0.01f) { lit = 0; break; }
                s += MathF.Max(0.04f, d);
            }
        float open = Math.Clamp(shape.Distance(p + n * 0.15f) / 0.15f, 0, 1);
        hit.Tone = (0.42f + 0.20f * n.Y) * open + MathF.Max(0, lit) * 0.62f;
        if (hit.Mat.Kind == Kind.Metal && Vector3.Dot(n, Vector3.Normalize(light + toCamera)) > 0.95f && lit > 0) hit.Tone = 1.2f;
        return true;
    }

    private static Vector3 Rgb(int c) => new Vector3(c >> 16 & 255, c >> 8 & 255, c & 255) / 255;

    private static Vector3 Shade(Mat m, int tone, bool edge)
    {
        Vector3 c = Rgb(m.Rgb);
        if (m.Kind is Kind.Glow or Kind.Veil) return c;
        if (m.Kind == Kind.Ink)
        {
            Vector3 lift = new(0.52f, 0.47f, 0.78f);
            if (edge) return Vector3.Lerp(c, lift, 0.55f);
            return tone switch { 0 => c * 0.6f, 1 => c, 2 => Vector3.Lerp(c, lift, 0.13f), _ => Vector3.Lerp(c, lift, 0.34f) };
        }
        // Shadows lean to blue-violet and light to warm yellow, which keeps the colours lively.
        Vector3 r = tone switch
        {
            0 => c * new Vector3(0.50f, 0.46f, 0.64f),
            1 => c * new Vector3(0.76f, 0.73f, 0.86f),
            2 => c,
            _ => Vector3.Lerp(c * 1.06f, new Vector3(1, 1, 0.92f), 0.22f),
        };
        return edge ? r * new Vector3(0.55f, 0.52f, 0.66f) : r;
    }

    /// <summary>Glowing pixels get a slightly lower alpha; the building shader uses it to make them shine.</summary>
    private static uint Pack(Vector3 c, bool glow = false)
    {
        static uint B(float f) => (uint)Math.Clamp(MathF.Round(f * 255), 0, 255);
        return (glow ? 0xf0000000 : 0xff000000) | B(c.Z) << 16 | B(c.Y) << 8 | B(c.X);
    }
}
