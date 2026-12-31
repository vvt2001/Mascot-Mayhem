using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;

/// <summary>MASCOT in soft round letters, MAYHEM in sharp ones with claw marks, and mascots all over the place.</summary>
public static class Title
{
    private const int Ink = 0x150f2b;

    /// <summary>A letter in a box one unit high. Either strokes with round ends (Thick: half their width) or outlines with sharp corners, where a second one is a hole.</summary>
    private sealed record Letter(float Width, Vector2[][] Lines, float Thick)
    {
        /// <summary>Distance to the edge, negative inside, in units of the letter.</summary>
        public float Distance(Vector2 p)
        {
            float d = float.MaxValue;
            bool inside = false;
            foreach (Vector2[] line in Lines)
                for (int i = Thick > 0 ? 1 : 0, j = Thick > 0 ? 0 : line.Length - 1; i < line.Length; j = i++)
                {
                    Vector2 a = line[j], b = line[i], ab = b - a;
                    float t = Math.Clamp(Vector2.Dot(p - a, ab) / Math.Max(1e-6f, ab.LengthSquared()), 0, 1);
                    d = Math.Min(d, Vector2.Distance(p, a + ab * t));
                    if (Thick == 0 && a.Y > p.Y != b.Y > p.Y && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X) inside = !inside;
                }
            return Thick > 0 ? d - Thick : inside ? -d : d;
        }
    }

    private static Vector2[] Path(params float[] v) => [.. Enumerable.Range(0, v.Length / 2).Select(i => new Vector2(v[i * 2], v[i * 2 + 1]))];
    private static Vector2[] Arc(float cx, float cy, float rx, float ry, float from, float to) =>
        [.. Enumerable.Range(0, 17).Select(i => (from + (to - from) * i / 16) * MathF.PI / 180).Select(a => new Vector2(cx + rx * MathF.Cos(a), cy + ry * MathF.Sin(a)))];

    private const float R = 0.155f;
    private static Letter Soft(char c) => c switch
    {
        'M' => new(1.10f, [Path(.16f, .84f, .20f, .17f, .55f, .60f, .90f, .17f, .94f, .84f)], R),
        'A' => new(0.98f, [Path(.15f, .84f, .49f, .17f, .83f, .84f), Path(.32f, .62f, .66f, .62f)], R),
        'S' => new(0.90f, [[.. Arc(.46f, .315f, .30f, .19f, -32, -262), .. Arc(.43f, .685f, .31f, .19f, -82, 148)]], 0.125f),
        'C' => new(0.88f, [Arc(.50f, .5f, .335f, .335f, -48, -312)], R),
        'O' => new(1.00f, [Arc(.50f, .5f, .335f, .335f, 0, 360)], R),
        _ => new(0.88f, [Path(.16f, .17f, .72f, .17f), Path(.44f, .17f, .44f, .84f)], R),   // T
    };

    /// <summary>The first and the last letter of the word have horns.</summary>
    private static Letter Sharp(char c, int place) => (c, place) switch
    {
        ('M', < 0) => new(1.12f, [Path(-.10f, 1.12f, .10f, .52f, .02f, -.16f, .34f, .04f, .56f, .42f, .80f, .0f, 1.06f, .03f, 1.10f, 1, .82f, 1, .80f, .50f, .64f, .80f, .50f, .80f, .34f, .50f, .30f, 1)], 0),
        ('M', _) => new(1.12f, [Path(.02f, 1, .06f, .03f, .32f, 0, .56f, .42f, .78f, .04f, 1.12f, -.16f, 1.03f, .52f, 1.24f, 1.12f, .82f, 1, .78f, .50f, .62f, .80f, .48f, .80f, .32f, .50f, .30f, 1)], 0),
        ('A', _) => new(1.02f, [Path(0, 1, .30f, .02f, .70f, 0, 1.02f, 1, .72f, 1, .66f, .80f, .36f, .80f, .30f, 1), Path(.42f, .57f, .51f, .24f, .60f, .57f)], 0),
        ('Y', _) => new(0.96f, [Path(-.06f, -.06f, .30f, .02f, .49f, .36f, .66f, 0, 1.02f, .04f, .64f, .62f, .67f, 1, .50f, 1.10f, .34f, 1, .35f, .62f)], 0),
        ('H', _) => new(0.94f, [Path(.02f, .02f, .30f, 0, .30f, .36f, .63f, .33f, .63f, .02f, .91f, 0, .93f, 1, .64f, 1, .64f, .60f, .30f, .63f, .31f, 1, 0, 1)], 0),
        _ => new(0.84f, [Path(.02f, .02f, .84f, -.03f, .76f, .25f, .30f, .26f, .30f, .38f, .68f, .36f, .62f, .61f, .30f, .61f, .30f, .75f, .80f, .74f, .85f, 1.02f, 0, 1)], 0),   // E
    };

    private sealed record Look(int[] Face, int Rim, int Shade, int[] Side, int Deep);

    private static readonly Look Sweet = new([0xffffff, 0xd9fbff, 0x9beeff, 0x55cdfb, 0x2f9df0], 0xffffff, 0x2a78d8, [0x2359b4, 0x1b3f88], 6);
    private static readonly Look Wild = new([0xfff9c4, 0xffe45e, 0xffb93a, 0xff7f35, 0xf2453d], 0xfffbe0, 0xc42a4a, [0x9c1f4c, 0x6a1645], 8);

    /// <summary>One letter with its middle at (cx, cy). Around it goes a dark line that also parts it from the letter behind.</summary>
    private static void Draw(Canvas to, Letter l, Look look, float cx, float cy, float size, float turn, Func<Vector2, bool>? scratch = null)
    {
        (float s, float c) = MathF.SinCos(turn * MathF.PI / 180);
        int reach = (int)(size * 1.1f) + 12, x0 = (int)cx - reach, y0 = (int)cy - reach, n = reach * 2 + look.Deep + 4;
        var on = new bool[n * n];
        Vector2 Local(float x, float y) { float dx = x - cx, dy = y - cy; return new Vector2((dx * c + dy * s) / size + l.Width / 2, (-dx * s + dy * c) / size + 0.5f); }
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                on[y * n + x] = l.Distance(Local(x + x0 + 0.5f, y + y0 + 0.5f)) < 0;
            }
        bool On(int x, int y) => (uint)x < n && (uint)y < n && on[y * n + x];
        bool Body(int x, int y) { for (int k = 0; k <= look.Deep; k++) if (On(x, y - k)) return true; return false; }
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                if (Body(x, y)) continue;
                bool near = false;
                for (int v = -2; v <= 2 && !near; v++) for (int u = -2; u <= 2 && !near; u++) near = u * u + v * v <= 5 && Body(x + u, y + v);
                if (near) to.Set(x + x0, y + y0, Ink);
            }
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                if (On(x, y))
                {
                    float high = Math.Clamp(Local(x + x0 + 0.5f, y + y0 + 0.5f).Y, 0, 0.999f), step = high * look.Face.Length - 0.5f + ((x + y) % 2 == 0 ? 0.22f : -0.22f);
                    int col = look.Face[Math.Clamp((int)MathF.Round(step), 0, look.Face.Length - 1)];
                    bool top = !On(x, y - 1) || !On(x - 1, y) && !On(x - 1, y - 1), low = !On(x, y + 1) || !On(x + 1, y) && !On(x + 1, y + 1);
                    if (top) col = look.Rim;
                    else if (low) col = look.Shade;
                    else if (!On(x + 2, y) || !On(x, y + 2)) col = Factions.Mix(col, look.Shade, 0.35f);
                    bool Torn(int u, int v) => scratch?.Invoke(new Vector2(x + u + x0 + 0.5f, y + v + y0 + 0.5f)) == true;
                    if (Torn(0, 0)) col = Torn(-1, 0) ? 0x7a1745 : 0x4a0f38;
                    else if (Torn(-1, 0)) col = look.Rim;
                    to.Set(x + x0, y + y0, col);
                }
                else if (Body(x, y))
                {
                    int k = 1;
                    while (!On(x, y - k)) k++;
                    to.Set(x + x0, y + y0, k == 1 ? Factions.Mix(look.Side[0], look.Shade, 0.5f) : look.Side[k * look.Side.Length / (look.Deep + 1)]);
                }
            }
    }

    /// <summary>The scratch of a paw: three long cuts, wide in the middle.</summary>
    private static bool Claws(Vector2 p, Vector2 at, float length, float gap, float wide)
    {
        Vector2 along = Vector2.Normalize(new Vector2(-0.42f, 1)), across = new(along.Y, -along.X);
        for (int i = -1; i <= 1; i++)
        {
            Vector2 d = p - at - across * (i * gap) - along * (i * -3);
            float t = Vector2.Dot(d, along) / (length * (i == 0 ? 0.56f : 0.46f)), off = Math.Abs(Vector2.Dot(d, across));
            if (Math.Abs(t) < 1 && off < wide * (1 - t * t)) return true;
        }
        return false;
    }

    private static void Star(Canvas to, int x, int y, int r, int c)
    {
        for (int k = -r; k <= r; k++) { to.Set(x + k, y, c); to.Set(x, y + k, c); }
        for (int v = -1; v <= 1; v++) for (int u = -1; u <= 1; u++) if (r > 2) to.Set(x + u, y + v, 0xffffff);
        to.Set(x, y, 0xffffff);
    }

    public static Canvas Draw(string units)
    {
        const int W = 264, H = 172;
        var back = new Canvas(W, H);
        var front = new Canvas(W, H);

        // An explosion behind it all
        var middle = new Vector2(W / 2f, H / 2f + 8);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                Vector2 d = new Vector2(x + 0.5f, y + 0.5f) - middle;
                float a = MathF.Atan2(d.Y * 1.7f, d.X) / MathF.Tau * 15, saw = Math.Abs(a - MathF.Floor(a) - 0.5f) * 2, far = new Vector2(d.X / 122, d.Y / 78).Length();
                float edge = 0.76f + saw * (((int)MathF.Floor(a) + 30) % 2 == 0 ? 0.24f : 0.15f);
                if (far < edge) back.Set(x, y, far < edge - 0.17f ? (x + y) % 2 == 0 && far > edge - 0.24f ? 0x5a37ae : 0x4a2c98 : far < edge - 0.08f ? 0x7a4fd6 : 0xe05fc0);
            }
        back.Outline(Ink, true);

        Canvas Sheet(string id) => Canvas.Load(System.IO.Path.Combine(units, id + ".png"));
        void Mascot(Canvas on, string id, int variants, int direction, int row, int cx, int bottom, bool flip = false)
        {
            Canvas s = Sheet(id);
            int w = s.W / 8, h = s.H / (8 * variants);
            var one = new Canvas(w, h);
            one.Stamp(s, direction * w, row * h, w, h, 0, 0, flip);
            one = one.Trim();
            on.Stamp(one, 0, 0, one.W, one.H, cx - one.W / 2, bottom - one.H);
        }

        foreach ((string id, int variants, int direction, int row, int cx, int bottom, bool flip, bool ahead) in Cast) if (!ahead) Mascot(back, id, variants, direction, row, cx, bottom, flip);

        // Each letter stands its own way.
        (float Y, float Turn, float Size)[] top = [(2, -9, 40), (-3, 5, 38), (1, -4, 39), (-2, 6, 38), (1, -5, 39), (-1, 8, 40)];
        (float Y, float Turn, float Size)[] low = [(0, -5, 48), (1, 4, 43), (4, -3, 42), (1, 3, 42), (4, -4, 42), (-1, 5, 48)];
        Word("MASCOT", top, c => Soft(c), Sweet, 132, 57, 0.80f, null);
        Word("MAYHEM", low, null, Wild, 130, 109, 0.93f, p => Claws(p, new Vector2(40, 111), 44, 6.5f, 1.7f));

        void Word(string text, (float Y, float Turn, float Size)[] stand, Func<char, Letter>? soft, Look look, float cx, float cy, float tight, Func<Vector2, bool>? scratch)
        {
            Letter[] letters = [.. text.Select((c, i) => soft?.Invoke(c) ?? Sharp(c, i == 0 ? -1 : 1))];
            float wide = letters.Select((l, i) => l.Width * stand[i].Size * tight).Sum(), x = cx - wide / 2;
            // From the outside to the middle, so that the middle ones lie in front.
            var at = new float[letters.Length];
            for (int i = 0; i < letters.Length; i++) { float w = letters[i].Width * stand[i].Size * tight; at[i] = x + w / 2; x += w; }
            foreach (int i in Enumerable.Range(0, letters.Length).OrderByDescending(i => Math.Abs(i - (letters.Length - 1) / 2f)))
                Draw(front, letters[i], look, at[i], cy + stand[i].Y, stand[i].Size, stand[i].Turn, scratch);
        }

        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (front.Solid(x, y)) back.Set(x, y, front.Rgb[y * W + x]);
        foreach ((string id, int variants, int direction, int row, int cx, int bottom, bool flip, bool ahead) in Cast) if (ahead) Mascot(back, id, variants, direction, row, cx, bottom, flip);
        foreach ((int x, int y, int r, int c) in new[] { (33, 34, 3, 0xffe45e), (241, 58, 3, 0xffe45e), (95, 18, 2, 0xff9ae0), (43, 150, 2, 0x9beeff), (217, 150, 3, 0xffe45e), (239, 22, 2, 0x9beeff) }) Star(back, x, y, r, c);
        return back.Trim();
    }

    /// <summary>Who climbs around on the letters. Rows of the sheets: 0-1 standing, 2-5 moving, 6 taking aim, 7 firing.</summary>
    private static readonly (string Id, int Variants, int Direction, int Row, int X, int Bottom, bool Flip, bool Ahead)[] Cast =
    [
        ("pebble", 1, 1, 0, 65, 41, false, false),
        ("chattini_wraith", 1, 3, 3, 213, 48, false, false),
        ("ruffian", 2, 1, 7, 33, 78, false, true),
        ("sapling", 1, 2, 0, 129, 38, false, false),
        ("brat", 1, 3, 7, 229, 92, false, true),
        ("otomo_marine", 1, 3, 7, 171, 38, false, false),
        ("kronie", 1, 2, 0, 129, 162, false, true),
    ];
}
