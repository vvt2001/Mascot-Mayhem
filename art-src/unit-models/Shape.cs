using System;
using System.Collections.Generic;
using System.Numerics;

/// <summary>Glow ignores light, and so does Veil, which is see-through in the game. Ink is for near-black mascots: its lit side and inner edges get lighter, so the volume stays readable.</summary>
public enum Kind { Normal, Glow, Ink, Metal, Veil }

public readonly record struct Mat(int Rgb, Kind Kind = Kind.Normal);

/// <summary>A see-through bubble around something small: half as wide and high as given, with water in it up to a height that is
/// counted from its middle in parts of its size. It is laid over the finished picture. Phase, in turns, moves the water and the air in it.</summary>
public readonly record struct Bubble(Vector3 Center, float Wide, float High, float Water, float Phase);

public sealed class Part
{
    public required Func<Vector3, float> Distance;
    public required Func<Vector3, Mat> Paint;
    public Matrix4x4 Inverse;
    public Vector3 Center;
    public float Bound, Scale;
}

/// <summary>
/// A 3D model made of simple solids. X = forward, Y = up, Z = the character's right. One unit = one map cell.
/// Parts inside Blend() melt into each other; everything else stays separate.
/// </summary>
public sealed class Shape
{
    public readonly List<(float K, List<Part> Parts)> Groups = [];
    public readonly List<Bubble> Bubbles = [];
    /// <summary>Where shots leave the model.</summary>
    public Vector3 Muzzle = new(0.6f, 0.8f, 0);
    /// <summary>Half-built: everything added so far is cut off above this height and looks hollow, with walls around the
    /// edge. Parts added later (scaffolding) stay whole.</summary>
    public void CutAbove(float height, Mat wall, Func<Vector3, Mat> floor) { _cut = height; _cutGroups = Groups.Count; _wall = wall; _floor = floor; }
    private float _cut = 1e9f;
    private int _cutGroups;
    private Mat _wall;
    private Func<Vector3, Mat> _floor = _ => default;
    private Matrix4x4 _now = Matrix4x4.Identity;
    private List<Part>? _blend;
    /// <summary>Changes the colours of everything added while it is set.</summary>
    public Func<Mat, Mat>? Repaint;

    // ---- Placing ----

    public static Matrix4x4 Move(float x, float y, float z) => Matrix4x4.CreateTranslation(x, y, z);
    /// <summary>The same size change in all directions.</summary>
    public static Matrix4x4 Size(float scale) => Matrix4x4.CreateScale(scale);
    /// <summary>Degrees. X = roll sideways, Y = turn, Z = tip the nose up.</summary>
    public static Matrix4x4 Turn(float x, float y, float z) =>
        Matrix4x4.CreateRotationX(x * MathF.PI / 180) * Matrix4x4.CreateRotationZ(z * MathF.PI / 180) * Matrix4x4.CreateRotationY(y * MathF.PI / 180);

    public void In(Matrix4x4 m, Action body)
    {
        Matrix4x4 old = _now;
        _now = m * old;
        body();
        _now = old;
    }

    public Vector3 Point(float x, float y, float z) => Vector3.Transform(new Vector3(x, y, z), _now);

    public void Blend(float k, Action body)
    {
        _blend = [];
        Groups.Add((k, _blend));
        body();
        _blend = null;
    }

    private void Add(Vector3 center, float bound, Func<Vector3, float> distance, Func<Vector3, Mat> paint)
    {
        if (Repaint is { } repaint) { Func<Vector3, Mat> plain = paint; paint = p => repaint(plain(p)); }
        Matrix4x4.Invert(_now, out Matrix4x4 inverse);
        float scale = MathF.Cbrt(_now.GetDeterminant());
        var p = new Part { Distance = distance, Paint = paint, Inverse = inverse, Center = Vector3.Transform(center, _now), Bound = bound * scale, Scale = scale };
        if (_blend != null) _blend.Add(p);
        else Groups.Add((0, [p]));
    }

    // ---- Solids. Paint functions get the position relative to the solid. ----

    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    public void Ball(float x, float y, float z, float r, Mat m) => Egg(x, y, z, r, r, r, m);
    public void Egg(float x, float y, float z, float rx, float ry, float rz, Mat m) => Egg(x, y, z, rx, ry, rz, _ => m);

    /// <summary>Paint gets the position divided by the radii, so the surface is always at length 1.</summary>
    public void Egg(float x, float y, float z, float rx, float ry, float rz, Func<Vector3, Mat> paint)
    {
        Vector3 c = V(x, y, z), r = V(rx, ry, rz);
        Add(c, MathF.Max(rx, MathF.Max(ry, rz)), p =>
        {
            Vector3 q = (p - c) / r;
            float k0 = q.Length(), k1 = (q / r).Length();
            return k1 < 1e-5f ? -MathF.Min(rx, MathF.Min(ry, rz)) : k0 * (k0 - 1) / k1;
        }, p => paint((p - c) / r));
    }

    /// <summary>Egg cut flat at the bottom.</summary>
    public void Dome(float x, float y, float z, float rx, float ry, float rz, Func<Vector3, Mat> paint)
    {
        Vector3 c = V(x, y, z), r = V(rx, ry, rz);
        Add(c, MathF.Max(rx, MathF.Max(ry, rz)), p =>
        {
            Vector3 q = (p - c) / r;
            float k0 = q.Length(), k1 = (q / r).Length();
            return MathF.Max(k1 < 1e-5f ? -0.1f : k0 * (k0 - 1) / k1, c.Y - p.Y);
        }, p => paint((p - c) / r));
    }

    /// <summary>Limb with round ends and a radius that can change along the way.</summary>
    public void Limb(Vector3 a, Vector3 b, float ra, float rb, Mat m) => Limb(a, b, ra, rb, _ => m);

    /// <summary>Paint gets how far along the limb the point is, 0 to 1.</summary>
    public void Limb(Vector3 a, Vector3 b, float ra, float rb, Func<float, Mat> paint)
    {
        Vector3 ab = b - a;
        float len2 = MathF.Max(1e-6f, ab.LengthSquared());
        float Along(Vector3 p) => Math.Clamp(Vector3.Dot(p - a, ab) / len2, 0, 1);
        Add((a + b) / 2, MathF.Sqrt(len2) / 2 + MathF.Max(ra, rb), p => { float t = Along(p); return Vector3.Distance(p, a + ab * t) - (ra + (rb - ra) * t); }, p => paint(Along(p)));
    }

    /// <summary>A limb through several points; radius goes from ra to rb.</summary>
    public void Rope(Vector3[] points, float ra, float rb, Func<float, Mat> paint)
    {
        int n = points.Length - 1;
        for (int i = 0; i < n; i++)
        {
            float t0 = (float)i / n, t1 = (i + 1f) / n;
            Limb(points[i], points[i + 1], ra + (rb - ra) * t0, ra + (rb - ra) * t1, t => paint(t0 + (t1 - t0) * t));
        }
    }

    /// <summary>Cylinder or cone with flat ends.</summary>
    public void Tube(Vector3 a, Vector3 b, float ra, float rb, Mat m) => Tube(a, b, ra, rb, _ => m);

    public void Tube(Vector3 a, Vector3 b, float ra, float rb, Func<float, Mat> paint)
    {
        Vector3 ab = b - a;
        float len = ab.Length(), h = len / 2;
        Vector3 axis = ab / len;
        Add((a + b) / 2, MathF.Sqrt(h * h + MathF.Max(ra, rb) * MathF.Max(ra, rb)), p =>
        {
            Vector3 d = p - a;
            float along = Vector3.Dot(d, axis), y = along - h, x = (d - axis * along).Length();
            float cax = x - MathF.Min(x, y < 0 ? ra : rb), cay = MathF.Abs(y) - h;
            float k2x = rb - ra, k2y = 2 * h, t = Math.Clamp(((rb - x) * k2x + (h - y) * k2y) / (k2x * k2x + k2y * k2y), 0, 1);
            float cbx = x - rb + k2x * t, cby = y - h + k2y * t;
            float s = cbx < 0 && cay < 0 ? -1 : 1;
            return s * MathF.Sqrt(MathF.Min(cax * cax + cay * cay, cbx * cbx + cby * cby));
        }, p => paint(Vector3.Dot(p - a, axis) / len));
    }

    /// <summary>A flat round plate that faces up. Paint gets the position divided by the radius, so the edge is at length 1.</summary>
    public void Plate(float x, float y, float z, float r, float half, Func<Vector3, Mat> paint)
    {
        Vector3 c = V(x, y, z);
        Add(c, MathF.Sqrt(r * r + half * half), p =>
        {
            Vector3 q = p - c;
            float out_ = MathF.Sqrt(q.X * q.X + q.Z * q.Z) - r, high = MathF.Abs(q.Y) - half, a = MathF.Max(out_, 0), b = MathF.Max(high, 0);
            return MathF.Min(MathF.Max(out_, high), 0) + MathF.Sqrt(a * a + b * b);
        }, p => paint((p - c) / r));
    }

    public void Box(float x, float y, float z, float hx, float hy, float hz, float round, Mat m) => Box(x, y, z, hx, hy, hz, round, _ => m);

    public void Box(float x, float y, float z, float hx, float hy, float hz, float round, Func<Vector3, Mat> paint)
    {
        Vector3 c = V(x, y, z), h = V(hx - round, hy - round, hz - round);
        Add(c, V(hx, hy, hz).Length(), p =>
        {
            Vector3 q = Vector3.Abs(p - c) - h;
            return Vector3.Max(q, Vector3.Zero).Length() + MathF.Min(MathF.Max(q.X, MathF.Max(q.Y, q.Z)), 0) - round;
        }, p => paint(p - c));
    }

    /// <summary>Ring around the given axis.</summary>
    public void Ring(Vector3 c, Vector3 axis, float radius, float thick, Mat m)
    {
        axis = Vector3.Normalize(axis);
        Add(c, radius + thick, p =>
        {
            Vector3 d = p - c;
            float y = Vector3.Dot(d, axis), x = (d - axis * y).Length() - radius;
            return MathF.Sqrt(x * x + y * y) - thick;
        }, _ => m);
    }

    /// <summary>Eight-sided crystal.</summary>
    public void Gem(float x, float y, float z, float rx, float ry, float rz, Func<Vector3, Mat> paint)
    {
        Vector3 c = V(x, y, z), r = V(rx, ry, rz);
        float scale = 1 / (V(1, 1, 1) / r).Length();
        Add(c, MathF.Max(rx, MathF.Max(ry, rz)), p => { Vector3 q = Vector3.Abs(p - c) / r; return (q.X + q.Y + q.Z - 1) * scale; }, p => paint((p - c) / r));
    }

    /// <summary>Gable roof: a triangle in X, extended along Z. y is the bottom, h the height of the ridge.</summary>
    public void Roof(float x, float y, float z, float hx, float h, float hz, Func<Vector3, Mat> paint)
    {
        Vector3 c = V(x, y, z);
        float len = MathF.Sqrt(hx * hx + h * h);
        Add(c, MathF.Sqrt(hx * hx + h * h + hz * hz), p =>
        {
            Vector3 q = p - c;
            return MathF.Max(MathF.Max(MathF.Abs(q.Z) - hz, -q.Y), (MathF.Abs(q.X) * h + q.Y * hx - hx * h) / len);
        }, p => paint(p - c));
    }

    // ---- Queries ----

    public float Distance(Vector3 p)
    {
        float best = 1e9f;
        for (int g = 0; g < Groups.Count; g++)
        {
            if (g == _cutGroups) best = MathF.Max(best, p.Y - _cut);
            (float k, List<Part> parts) = Groups[g];
            float d = 1e9f;
            foreach (Part part in parts)
            {
                float near = Vector3.Distance(p, part.Center) - part.Bound;
                if (near > d + k || near > best + k) continue;
                float e = part.Distance(Vector3.Transform(p, part.Inverse)) * part.Scale;
                float h = k > 0 ? MathF.Max(k - MathF.Abs(d - e), 0) / k : 0;
                d = MathF.Min(d, e) - h * h * k * 0.25f;
            }
            best = MathF.Min(best, d);
        }
        return _cutGroups == Groups.Count ? MathF.Max(best, p.Y - _cut) : best;
    }

    public Mat MatAt(Vector3 p, out int group)
    {
        float best = 1e9f;
        Mat m = default;
        group = 0;
        for (int g = 0; g < Groups.Count; g++)
            foreach (Part part in Groups[g].Parts)
            {
                if (g < _cutGroups && p.Y > _cut + 0.02f) continue;
                if (Vector3.Distance(p, part.Center) - part.Bound > best) continue;
                Vector3 local = Vector3.Transform(p, part.Inverse);
                float d = part.Distance(local) * part.Scale - Groups[g].K * 0.12f;
                if (d < best) { best = d; m = part.Paint(local); group = g; }
            }
        return group < _cutGroups && p.Y > _cut - 0.012f ? best > -0.13f ? _wall : _floor(p) : m;
    }
}
