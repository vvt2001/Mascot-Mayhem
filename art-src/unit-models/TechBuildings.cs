using System;
using System.Numerics;
using static Shape;

/// <summary>The rest of the tech tree: defences, add-ons and everything past the first few buildings.</summary>
public static partial class Buildings
{
    // ================ Advent ================

    /// <summary>What comes out of The Cell: a baby book worm.</summary>
    private static void Larva(Shape s, int f, int _)
    {
        s.In(Size(1.4f), () =>
        {
            float crawl = MathF.Sin(f * MathF.PI / 2) * 0.05f;
            for (int i = 0; i < 4; i++)
                s.Ball(-0.26f + i * 0.18f, 0.14f + (i + f) % 2 * 0.05f, MathF.Sin(i * 1.3f + f * 1.57f) * 0.04f, 0.15f - (3 - i) * 0.015f, new Mat(i % 2 == 0 ? 0x4a3d6e : 0x5b4c86, Kind.Ink));
            s.Ball(0.34f + crawl, 0.22f, 0.02f, 0.17f, White);
            for (int side = -1; side <= 1; side += 2) s.Egg(0.37f + crawl + side * 0.06f, 0.24f, 0.17f, 0.035f, 0.05f, 0.03f, Dark);
            s.Tube(V(0.32f + crawl, 0.34f, 0), V(0.26f + crawl, 0.48f, 0), 0.04f, 0.01f, Glow(0xffcf62));
        });
    }

    /// <summary>Everything Advent grows waits in one of these: a crystal cocoon with a heartbeat.</summary>
    private static void Egg(Shape s, int f, int _)
    {
        float beat = f switch { 1 => 1.06f, 2 => 1.02f, _ => 1 };
        s.Egg(0, 0.42f * beat, 0, 0.40f * beat, 0.50f * beat, 0.38f * beat, p =>
            MathF.Abs(MathF.Sin(p.X * 5 + p.Y * 3) * MathF.Sin(p.Y * 6 - p.X * 2)) > 0.72f ? Glow(f == 1 ? 0xffd6f2 : 0xff8fdc) : p.Y > 0.45f ? M(0xc3b2ee) : M(0x8a74c6));
        s.Egg(0.05f, 0.44f, 0.30f, 0.20f, 0.24f, 0.12f, Glow(f is 1 or 2 ? 0xf0d0ff : 0xb978ff));
        for (int i = 0; i < 5; i++)
        {
            float a = i * MathF.Tau / 5 + 0.3f;
            s.Tube(V(MathF.Cos(a) * 0.30f, 0, MathF.Sin(a) * 0.28f), V(MathF.Cos(a) * 0.50f, 0.42f, MathF.Sin(a) * 0.44f), 0.11f, 0.02f, t => t > 0.7f ? Glow(0xe0b0ff) : M(0x5f5292));
        }
    }

    private static void CrystalSprout(Shape s, int f, int _)
    {
        const float hz = 0.9f * Deep;
        s.Egg(0, 0.02f, 0, 0.92f, 0.10f, hz, p => MathF.Sin(p.X * 11) * MathF.Sin(p.Z * 9) > 0.45f ? M(0x8a6fd0) : M(0x5a4590));
        for (int i = 0; i < 6; i++)   // roots
        {
            float a = i * MathF.Tau / 6 + 0.3f;
            s.Rope([V(MathF.Cos(a) * 0.20f, 0.30f, MathF.Sin(a) * 0.20f), V(MathF.Cos(a) * 0.52f, 0.20f, MathF.Sin(a) * 0.55f), V(MathF.Cos(a) * 0.88f, 0.04f, MathF.Sin(a) * 0.92f)], 0.14f, 0.05f, t => (t * 6) % 1 < 0.3f ? M(0x4d4378) : M(0x7164a6));
        }
        float beat = f == 1 ? 1.06f : 1;
        s.Blend(0.12f, () => { s.Dome(0, 0.05f, 0, 0.46f * beat, 0.52f * beat, 0.46f * beat, n => n.Y > 0.62f ? Moss : M(0x7164a6)); s.Egg(0.12f, 0.30f, 0.30f, 0.24f, 0.22f, 0.20f, M(0x8577b8)); });
        Crystal(s, 0, 0.38f, 0, 0.22f, 0.72f, 0, 25, 0xa04df0, 0xeab8ff, f is 0 or 1);
        Crystal(s, -0.26f, 0.30f, 0.08f, 0.14f, 0.45f, 30, 0, 0xf04fb8, 0xffc4ea, f == 2);
        Crystal(s, 0.28f, 0.30f, 0.05f, 0.14f, 0.45f, -30, 0, 0x4f9bf5, 0xbfe6ff, f == 3);
        Meadow(s, 0.94f, hz + 0.02f, 151, 8);
    }

    private static void AbyssTentacle(Shape s, int f, int _)
    {
        const float hz = 0.9f * Deep;
        // A hole in the ground lined with stone teeth
        s.Egg(0, 0.02f, 0, 0.92f, 0.12f, hz, p => MathF.Sin(p.X * 11) * MathF.Sin(p.Z * 9) > 0.45f ? M(0x6a5d99) : M(0x4d4378));
        s.Egg(0, 0.12f, 0.05f, 0.60f, 0.06f, 0.56f, new Mat(0x120c1e));
        for (int i = 0; i < 9; i++) { float a = i * MathF.Tau / 9; s.Tube(V(MathF.Cos(a) * 0.70f, 0.05f, 0.05f + MathF.Sin(a) * 0.68f), V(MathF.Cos(a) * 0.55f, 0.46f, 0.05f + MathF.Sin(a) * 0.52f), 0.12f, 0.015f, M(i % 2 == 0 ? 0xd8cdf0 : 0xb9aadc)); }
        float w = f * MathF.Tau / 8;
        int k = f - 8;   // the attack: rears up, dives into the ground, comes back out of the pit
        Vector3[]? arm = k switch
        {
            < 0 => [V(0, 0.05f, 0), V(0.12f * MathF.Sin(w), 0.70f, -0.05f), V(-0.20f + 0.16f * MathF.Sin(w + 0.8f), 1.35f, 0), V(0.05f + 0.22f * MathF.Sin(w + 1.6f), 1.95f, 0.08f), V(0.50f + 0.20f * MathF.Sin(w + 2.2f), 2.25f, 0.20f), V(0.80f + 0.16f * MathF.Sin(w + 2.8f), 1.98f, 0.30f)],
            0 => [V(0, 0.05f, 0), V(-0.14f, 0.70f, -0.05f), V(-0.42f, 1.35f, 0), V(-0.40f, 2.05f, 0.05f), V(0.02f, 2.45f, 0.12f), V(0.40f, 2.30f, 0.22f)],
            1 => [V(-0.10f, 0.05f, 0), V(-0.18f, 0.70f, 0), V(-0.05f, 1.32f, 0.10f), V(0.28f, 1.55f, 0.30f), V(0.55f, 1.15f, 0.50f), V(0.62f, 0.62f, 0.58f)],
            2 => [V(-0.22f, 0.02f, 0), V(-0.20f, 0.50f, 0.05f), V(0, 0.92f, 0.18f), V(0.28f, 0.90f, 0.34f), V(0.48f, 0.45f, 0.46f), V(0.54f, -0.15f, 0.50f)],
            3 => [V(-0.20f, -0.10f, 0.05f), V(-0.14f, 0.18f, 0.10f), V(0, 0.42f, 0.18f), V(0.18f, 0.40f, 0.28f), V(0.32f, 0.12f, 0.36f), V(0.36f, -0.30f, 0.40f)],
            5 => [V(0, 0, 0), V(0.02f, 0.25f, 0), V(-0.04f, 0.50f, 0.03f), V(-0.02f, 0.74f, 0.05f), V(0.06f, 0.95f, 0.08f), V(0.18f, 1.10f, 0.12f)],
            6 => [V(0, 0.05f, 0), V(0.05f, 0.50f, -0.02f), V(-0.12f, 0.98f, 0), V(-0.05f, 1.45f, 0.06f), V(0.24f, 1.76f, 0.14f), V(0.52f, 1.66f, 0.22f)],
            _ => null,   // all of it is under the ground
        };
        if (arm != null)
        {
            Tentacle(s, arm, 0.36f);
            if (k is not (2 or 3)) s.Tube(arm[5], arm[5] + (k == 5 ? V(0.10f, 0.38f, 0.05f) : k == 1 ? V(0.04f, -0.44f, 0.06f) : V(0.22f, -0.42f, 0.10f)), 0.13f, 0.01f, White);
        }
        if (k is 2 or 3 or 4) Clods(s, 0.50f, 0.48f, k - 2, 0.8f);
        for (int side = -1; side <= 1; side += 2)
        {
            float low = k is 2 or 3 or 4 ? 0.72f : 1;   // the little ones duck
            s.Rope([V(side * 0.35f, 0.10f, 0.25f), V(side * 0.62f, 0.50f * low, 0.42f), V(side * (0.72f + 0.05f * MathF.Sin(w + side)), 0.85f * low, 0.48f), V(side * 0.52f, 1.02f * low, 0.50f)], 0.14f, 0.04f, _ => M(0x7a3fb4));
        }
        Meadow(s, 0.94f, hz + 0.02f, 163, 8);
    }

    private static void Tentacle(Shape s, Vector3[] arm, float thick)
    {
        s.Blend(0.12f, () => s.Rope(arm, thick, 0.10f, t => (t * 11) % 1 < 0.22f ? M(0x5a2c8a) : M(0x8a4cc4)));
        for (int i = 1; i < 5; i++) for (int k = 0; k < 2; k++)   // suckers
        {
            Vector3 at = Vector3.Lerp(arm[i], arm[i + 1], k * 0.5f);
            if (at.Y > 0.15f) s.Ball(at.X + 0.04f, at.Y - 0.02f, at.Z + (0.30f - i * 0.045f) * thick / 0.36f, 0.10f - i * 0.010f, Glow(0xff9fe0));
        }
    }

    /// <summary>Earth thrown up around a hole, higher and wider with every step.</summary>
    private static void Clods(Shape s, float x, float z, int step, float size)
    {
        for (int i = 0; i < 7; i++)
        {
            float a = i * MathF.Tau / 7 + 0.4f, far = (0.24f + step * 0.13f) * size, up = (0.14f + MathF.Sin(i * 2.7f) * 0.05f + (step == 1 ? 0.24f : step == 0 ? 0.10f : 0.02f)) * size;
            s.In(Turn(i * 50, i * 35, i * 20) * Move(x + MathF.Cos(a) * far, up, z + MathF.Sin(a) * far), () => s.Box(0, 0, 0, 0.09f * size, 0.08f * size, 0.08f * size, 0.02f, M(i % 3 == 0 ? 0x8a6a4a : i % 3 == 1 ? 0x6d4f38 : 0x7d739f)));
        }
    }

    /// <summary>What the Abyss Tentacle does at the other end: its claw bursts out of the ground under the target.</summary>
    private static void TentacleStrike(Shape s, int f, int _)
    {
        s.Egg(0, 0.0f, 0, f is 0 or 6 ? 0.30f : 0.44f, 0.07f, f is 0 or 6 ? 0.26f : 0.40f, p => p.LengthSquared() < 0.45f && f > 0 ? new Mat(0x120c1e) : M(0x6d4f38));
        Vector3[]? arm = f switch
        {
            1 => [V(-0.06f, 0.22f, -0.10f), V(-0.05f, 0.36f, -0.08f), V(-0.02f, 0.50f, -0.05f), V(0.01f, 0.65f, -0.02f), V(0.02f, 0.82f, 0.02f), V(0.03f, 1.0f, 0.04f)],
            2 => [V(-0.14f, 0.20f, -0.06f), V(-0.16f, 0.35f, 0), V(-0.06f, 0.85f, 0), V(0.06f, 1.30f, 0.02f), V(0.08f, 1.70f, 0.05f), V(0.03f, 2.02f, 0.08f)],
            3 => [V(-0.12f, 0.20f, -0.06f), V(-0.20f, 0.35f, 0), V(-0.18f, 0.85f, 0), V(0.02f, 1.28f, 0.03f), V(0.30f, 1.50f, 0.08f), V(0.56f, 1.38f, 0.14f)],
            4 => [V(-0.08f, 0.20f, -0.06f), V(-0.12f, 0.32f, -0.03f), V(-0.10f, 0.50f, 0), V(0.04f, 0.82f, 0.03f), V(0.24f, 0.94f, 0.08f), V(0.42f, 0.80f, 0.12f)],
            5 => [V(0, 0.16f, -0.08f), V(-0.02f, 0.20f, -0.06f), V(-0.02f, 0.25f, -0.04f), V(0.02f, 0.31f, 0), V(0.05f, 0.38f, 0.02f), V(0.10f, 0.45f, 0.04f)],
            _ => null,
        };
        if (arm != null)
        {
            Tentacle(s, arm, f == 5 ? 0.17f : f == 1 ? 0.22f : 0.27f);
            s.Tube(arm[5], arm[5] + (f is 1 or 2 ? V(0.02f, 0.46f, 0.03f) : f == 5 ? V(0.08f, 0.2f, 0.02f) : V(0.24f, -0.34f, 0.08f)), 0.14f, 0.01f, White);
        }
        if (f < 5) Clods(s, 0, 0, Math.Min(f, 2), f is 1 or 2 ? 1.5f : 1.2f);
    }

    /// <summary>The way out: a hole under the bars of a cell, and the Ruffian who is still at it.</summary>
    private static void EscapeTunnel(Shape s, int f, int _)
    {
        const float hz = 0.9f * Deep;
        Func<Vector3, Mat> earth = p => MathF.Sin(p.X * 9 + p.Y * 5) * MathF.Sin(p.Z * 8 - p.Y * 7) > 0.42f ? M(0xa87a50) : MathF.Sin(p.X * 13) * MathF.Sin(p.Z * 11 + 2) > 0.62f ? M(0x5f4530) : M(0x7d5a3c);
        s.Egg(0, 0.02f, 0, 0.94f, 0.14f, hz, earth);
        // What came out of the hole lies around it, high at the back and low in front
        s.Blend(0.16f, () =>
        {
            for (int i = 0; i < 9; i++)
            {
                (float sn, float c) = MathF.SinCos(i * MathF.Tau / 9 + 0.35f);
                float high = 0.24f - sn * 0.14f;
                s.Egg(c * 0.66f, high * 0.5f, 0.06f + sn * 0.62f, 0.27f, high + 0.06f, 0.24f, earth);
            }
        });
        s.Egg(0, 0.17f, 0.10f, 0.50f, 0.07f, 0.44f, new Mat(0x120c1e));
        // The cell above it: two stubs of wall and bars that somebody has bent apart
        Func<Vector3, Mat> wall = Bricks(0x7d739f, 0x40376a, 0x8d83b4, 0.34f, 0.22f);
        s.Box(-0.74f, 0.62f, -0.50f, 0.20f, 0.62f, 0.18f, 0.04f, wall);
        s.Box(0.76f, 0.46f, -0.50f, 0.18f, 0.46f, 0.18f, 0.04f, wall);
        Rock(s, 0.70f, 1.00f, -0.48f, 0.14f, 5, 0x7d739f);
        s.Limb(V(-0.60f, 1.14f, -0.48f), V(0.30f, 1.20f, -0.48f), 0.065f, 0.065f, Iron);
        for (int i = 0; i < 4; i++)
        {
            float x = -0.42f + i * 0.28f, bend = i < 2 ? -0.17f + i * 0.02f : 0.17f;
            bool broken = i == 3;
            s.Rope([V(x, 0.20f, -0.46f), V(x + bend, 0.62f, -0.40f), V(x + (broken ? bend * 1.5f : bend * 0.4f), broken ? 0.98f : 0.92f, -0.44f), V(x + (broken ? bend * 1.9f : 0), broken ? 1.10f : 1.18f, -0.48f)], 0.055f, 0.055f, _ => Steel);
        }
        // A chain nobody wears any more, and the spoon that did it all
        s.Ring(V(0.62f, 0.32f, 0.70f), V(0.1f, 1, 0.5f), 0.13f, 0.045f, Steel);
        for (int i = 0; i < 4; i++) s.Ring(V(0.46f - i * 0.12f, 0.24f - i * 0.03f, 0.80f + (i % 2) * 0.05f), i % 2 == 0 ? V(0, 1, 0.3f) : V(0, 0.3f, 1), 0.065f, 0.028f, Iron);
        s.In(Turn(0, 0, 16) * Move(-0.80f, 0.16f, 0.36f), () => { s.Limb(V(0, 0, 0), V(0, 0.62f, 0), 0.04f, 0.045f, Steel); s.Egg(0, 0.76f, 0, 0.13f, 0.19f, 0.06f, n => n.Z > 0.3f ? Metal(0xd5dcec) : Steel); });
        // Digging with both paws in turn, and what flies out behind
        float w = f * MathF.Tau / 8, bob = MathF.Sin(w * 2) * 0.05f;
        s.In(Size(0.95f) * Turn(MathF.Sin(w) * 9, -74, 0) * Move(0.02f + MathF.Sin(w) * 0.05f, 0.62f + bob, 0.04f), () => { Mascots.RuffianHead(s, true, false); s.Ring(V(-0.10f, -0.34f, 0), V(0.3f, 1, 0), 0.25f, 0.075f, M(0x3f6be0)); });
        for (int side = -1; side <= 1; side += 2)
        {
            float reach = MathF.Sin(w + (side > 0 ? MathF.PI : 0)), x = side * 0.30f;
            s.Limb(V(x * 0.8f, 0.16f, 0.22f), V(x * (1 + MathF.Max(0, reach) * 0.35f), 0.24f + MathF.Max(0, reach) * 0.42f, 0.54f + reach * 0.08f), 0.11f, 0.14f, M(0xf6e7cc));
        }
        for (int i = 0; i < 4; i++)
        {
            float t = ((f + i * 2.7f) / 8) % 1, side = i % 2 == 0 ? 1 : -1, size = 0.11f - i % 3 * 0.018f;
            s.In(Turn(t * 300, i * 60, 20) * Move(side * (0.34f + t * 0.60f), 0.36f + 3.6f * t * (1 - t), 0.50f + i * 0.03f), () => s.Box(0, 0, 0, size, size, size, 0.02f, M(i % 2 == 0 ? 0xc08d5c : 0x93683f)));
        }
        Meadow(s, 0.94f, hz + 0.02f, 211, 8);
    }

    private static void EyeTower(Shape s, int f, int _)
    {
        const float hz = 0.9f * Deep;
        Pad(s, 0.92f, hz, 0x7d739f, 0x4f4672, 12);
        s.Tube(V(0, 0.08f, 0), V(0, 1.05f, 0), 0.62f, 0.36f, t => { float y = t * 4.2f; return y - (int)y < 0.26f ? M(0x382f5c) : M((int)y % 2 == 0 ? 0x5f5292 : 0x7164a6); });
        // Three claws hold the eye
        for (int i = 0; i < 4; i++)
        {
            (float sn, float c) = MathF.SinCos((i + 0.5f) * MathF.Tau / 4);
            s.Rope([V(c * 0.32f, 0.95f, sn * 0.32f), V(c * 0.66f, 1.35f, sn * 0.62f), V(c * 0.60f, 1.85f, sn * 0.56f)], 0.13f, 0.03f, t => t > 0.7f ? Gold : M(0x5f5292));
        }
        float look = MathF.Sin(f * MathF.Tau / 8) * 0.30f, bob = MathF.Cos(f * MathF.Tau / 8) * 0.04f;
        s.Egg(0, 1.62f + bob, 0, 0.50f, 0.48f, 0.48f, p =>
        {
            float x = p.X - look, y = p.Y - 0.22f;
            if (p.Z < 0) return M(0xd9c9ee);
            float d = x * x + y * y;
            if (f == 6 && p.Y is > 0.45f or < -0.05f) return M(0x7a3fb4);
            return d < 0.05f ? new Mat(0x15121c) : d < 0.17f ? Glow(0x5fe0ff) : d < 0.22f ? Glow(0xc8f8ff) : MathF.Sin(p.X * 14) * MathF.Sin(p.Y * 13) > 0.72f ? M(0xff9fc0) : White;
        });
        s.Ring(V(0, 1.62f + bob, 0), V(0.3f, 1, 0.2f), 0.74f, 0.035f, Gold);
        for (int i = 0; i < 3; i++) { float a = (f / 8f + i) * MathF.Tau / 3; s.Gem(MathF.Cos(a) * 0.76f, 1.62f - MathF.Cos(a) * 0.22f, MathF.Sin(a) * 0.72f, 0.08f, 0.15f, 0.08f, _ => Glow(0x9fe8ff)); }
        Vine(s, [V(-0.55f, 0.15f, 0.30f), V(-0.40f, 0.6f, 0.30f)], 4);
        Meadow(s, 0.94f, hz + 0.02f, 171, 8);
    }

    /// <summary>A birdcage on a twisted tower; the greater one is taller, with wings and a storm inside.</summary>
    private static void BirdcageTower(Shape s, int f, bool great)
    {
        const float hz = 0.9f * Deep;
        float up = great ? 0.75f : 0;
        Pad(s, 0.92f, hz, 0x7d739f, 0x4f4672, 15);
        s.Tube(V(0, 0.05f, 0), V(0, 0.45f, 0), 0.72f, 0.56f, t => (t * 3) % 1 < 0.25f ? M(0x382f5c) : M(0x7164a6));
        s.Tube(V(0, 0.45f, 0), V(0, 1.30f + up, 0), 0.46f, 0.32f, t => { float y = t * (3.4f + up * 4); return y - (int)y < 0.26f ? M(0x382f5c) : M((int)y % 3 == 1 ? 0x9488c6 : 0x8577b8); });
        for (int i = 0; i < 3; i++) { float a = i * 2.1f + 0.7f; s.Box(MathF.Cos(a) * 0.36f, 0.75f + i * 0.28f, MathF.Sin(a) * 0.36f, 0.09f, 0.13f, 0.09f, 0.02f, Glow(0xffd873)); }
        float y0 = 1.32f + up;
        s.Tube(V(0, y0, 0), V(0, y0 + 0.12f, 0), 0.60f, 0.62f, great ? M(0x701c38) : M(0x55497f));
        Mat bars = great ? M(0xffb070) : Gold;
        for (int i = 0; i < 10; i++)
        {
            (float sn, float c) = MathF.SinCos((i + 0.5f) * MathF.Tau / 10);
            s.Rope([V(c * 0.52f, y0 + 0.1f, sn * 0.52f), V(c * 0.55f, y0 + 0.75f, sn * 0.55f), V(c * 0.34f, y0 + 1.10f, sn * 0.34f), V(0, y0 + 1.25f, 0)], 0.04f, 0.04f, _ => bars);
        }
        s.Ring(V(0, y0 + 0.62f, 0), Vector3.UnitY, 0.55f, 0.035f, bars);
        s.Tube(V(0, y0 + 1.22f, 0), V(0, y0 + 1.80f, 0), 0.30f, 0.02f, t => (t * 3) % 1 < 0.3f ? M(great ? 0x701c38 : 0x2c3f86) : M(great ? 0xb0344e : 0x4668c8));
        // The bird inside hops and beats its wings
        float hop = f % 4 == 1 ? 0.08f : 0, flap = f % 2 == 0 ? 0.16f : -0.05f;
        Mat bird = great ? new Mat(0x55308a, Kind.Ink) : new Mat(0x2f4c96, Kind.Ink);
        s.In(Move(0, y0 + 0.42f + hop, 0), () =>
        {
            s.Egg(0, 0, 0, 0.26f, 0.27f, 0.24f, bird);
            for (int side = -1; side <= 1; side += 2)
            {
                s.Egg(side * 0.10f, 0.07f, 0.22f, 0.05f, 0.075f, 0.04f, Glow(great ? 0xfff07a : 0xf2f8ff));
                s.Limb(V(side * 0.20f, 0.02f, 0), V(side * 0.42f, 0.04f + flap, 0), 0.09f, 0.05f, t => t > 0.6f ? White : bird);
                s.Tube(V(side * 0.12f, 0.20f, 0), V(side * 0.16f, 0.38f, 0), 0.06f, 0.01f, bird);
            }
            s.Tube(V(0, 0, 0.24f), V(0, -0.02f, 0.34f), 0.05f, 0.01f, Glow(0xffc23a));
        });
        if (great)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                // Stone wings spread behind the cage
                for (int i = 0; i < 4; i++)
                    s.Limb(V(side * 0.35f, y0 - 0.15f, -0.25f), V(side * (0.95f - i * 0.06f), y0 + 0.95f - i * 0.34f, -0.32f), 0.13f, 0.05f, t => t > 0.72f ? Glow(0xffb070) : M(i % 2 == 0 ? 0x7a3fb4 : 0x5a2c8a));
                s.Rope([V(side * 0.72f, 0.05f, 0.45f), V(side * 0.86f, 0.65f, 0.42f), V(side * 0.62f, 1.15f, 0.36f)], 0.16f, 0.03f, t => t > 0.7f ? Glow(0xff6a5a) : M(0x5f5292));
            }
            if (f % 4 < 2) { s.Limb(V(-0.42f, y0 + 1.72f, 0.05f), V(-0.22f, y0 + 1.42f, 0.10f), 0.035f, 0.035f, Glow(0xfff07a)); s.Limb(V(-0.22f, y0 + 1.42f, 0.10f), V(-0.40f, y0 + 1.30f, 0.10f), 0.035f, 0.03f, Glow(0xffffff)); }
        }
        for (int i = 0; i < 2; i++) { float t = (f / 8f + i * 0.5f) % 1; s.In(Turn(20, t * 300, 40) * Move(0.62f - i * 1.2f, 1.2f - t * 1.0f, 0.62f), () => s.Egg(0, 0, 0, 0.05f, 0.13f, 0.02f, M(0x86b9f7))); }   // falling feathers
        Meadow(s, 0.94f, hz + 0.02f, 181, 8);
    }

    private static void BookNest(Shape s, int f, int _)
    {
        const float hz = 1.36f * Deep;
        Pad(s, 1.4f, hz, 0x7d739f, 0x4f4672, 19);
        // Walls of stacked books in a ring, higher at the back
        int[] covers = [0xa93a55, 0x3f62bf, 0x3f9a68, 0xb9812f, 0x7a4fb0];
        for (int i = 0; i < 11; i++)
        {
            float a = i * MathF.Tau / 11 + 0.28f, x = MathF.Cos(a) * 1.02f, z = MathF.Sin(a) * 1.05f - 0.10f;
            if (z > 0.75f && MathF.Abs(x) < 0.45f) continue;   // way in
            int high = z < -0.4f ? 5 : z < 0.3f ? 4 : 2;
            for (int k = 0; k < high; k++) Book(s, 0.24f + k * 0.24f, 0.32f, 0.12f, 0.27f, -a * 57 + 90 + (Rnd(i * 7 + k) - 0.5f) * 40, covers[Hash(i * 5 + k) % 5], x + (Rnd(i + k * 3) - 0.5f) * 0.10f, z);
        }
        // Nest of torn pages with three ink eggs
        s.Egg(0, 0.18f, 0.05f, 0.78f, 0.18f, 0.74f, p => MathF.Sin(p.X * 13) * MathF.Sin(p.Z * 12) > 0.2f ? White : M(0xe2d6bd));
        for (int i = 0; i < 9; i++) s.In(Turn(Rnd(i) * 60 - 30, i * 47, Rnd(i * 3) * 50 - 25) * Move(MathF.Cos(i * 0.7f) * 0.72f, 0.32f, MathF.Sin(i * 0.7f) * 0.68f + 0.05f), () => s.Box(0, 0, 0, 0.17f, 0.02f, 0.12f, 0.005f, i % 3 == 0 ? M(0xe2d6bd) : White));
        (float X, float Z)[] eggs = [(-0.30f, 0.10f), (0.28f, 0.02f), (0.02f, 0.40f)];
        for (int i = 0; i < 3; i++)
        {
            float shake = f == i + 1 ? 0.03f : 0;
            s.Egg(eggs[i].X + shake, 0.52f, eggs[i].Z, 0.23f, 0.30f, 0.23f, p => MathF.Abs(p.Y - 0.1f + MathF.Abs((p.X * 2 + 10) % 0.8f - 0.4f) * 0.8f) < 0.10f ? Glow(f == i + 1 ? 0xffffff : 0xffcf62) : new Mat(0x3a3352, Kind.Ink));
        }
        // The mother's masked head looks over the wall
        float bob = MathF.Sin(f * MathF.PI / 2) * 0.04f;
        s.Rope([V(0.15f, 0.7f, -1.15f), V(0.05f, 1.55f, -1.15f), V(0, 1.95f + bob, -0.85f)], 0.34f, 0.30f, _ => new Mat(0x2a2638, Kind.Ink));
        s.In(Turn(-32, 0, 0) * Move(0, 2.05f + bob, -0.62f), () => s.Egg(0, 0, 0, 0.56f, 0.50f, 0.48f, p => p.Z < 0.1f || p.Y < -0.35f + MathF.Abs((p.X * 2.1f + 10.5f) % 1 - 0.5f) * 0.42f ? new Mat(0x2a2638, Kind.Ink) : MathF.Abs(p.X) is > 0.22f and < 0.66f && MathF.Abs(p.Y - 0.10f + (MathF.Abs(p.X) - 0.44f) * 0.3f) < 0.12f ? new Mat(0x15121c) : White));
        for (int side = -1; side <= 1; side += 2)
        {
            s.Ring(V(side * 0.56f, 2.02f + bob, -0.70f), V(1, 0, 0.3f * side), 0.15f, 0.05f, Glow(0xffcf62));
            s.Tube(V(side * 0.28f, 2.40f + bob, -0.70f), V(side * 0.42f, 2.66f + bob, -0.72f), 0.13f, 0.02f, new Mat(0x2a2638, Kind.Ink));
            s.Tube(V(side * 1.20f, 0.1f, 1.38f), V(side * 1.20f, 0.45f, 1.38f), 0.08f, 0.08f, White);
            s.Limb(V(side * 1.20f, 0.54f, 1.38f), V(side * 1.20f, 0.66f + (f + side + 1) % 2 * 0.05f, 1.38f), 0.06f, 0.02f, Glow(0xffc95a));
        }
        Meadow(s, 1.42f, hz + 0.02f, 193, 12);
    }

    private static void KnightHall(Shape s, int f, int _)
    {
        const float hz = 1.36f * Deep;
        Mat iron = Metal(0xa3a1ab), ironDark = Metal(0x655b72), blade = M(0x2f6be0), bladeLight = M(0x6ea4ff);
        Pad(s, 1.4f, hz, 0x7d739f, 0x4f4672, 23);
        // A giant helmet lies half buried and serves as the hall; the visor is the gate
        s.Dome(0, 0.05f, -0.15f, 1.22f, 1.85f, 1.18f, p =>
        {
            if (p.Z > 0.25f && MathF.Abs(p.X) < 0.62f && p.Y < 0.62f)
            {
                float zigzag = MathF.Abs((p.X * 2.6f + 10.5f) % 1 - 0.5f);
                return p.Y > 0.40f + zigzag * 0.24f ? ironDark : MathF.Abs(MathF.Abs(p.X) - 0.62f) < 0.06f ? ironDark : new Mat(0x15121c);
            }
            return MathF.Abs(p.X) < 0.09f ? Gold : MathF.Sin(p.Y * 16) > 0.86f ? ironDark : iron;
        });
        for (int side = -1; side <= 1; side += 2) s.In(Turn(0, 0, side * 14) * Move(side * 0.30f, 1.02f, 1.02f), () => s.Egg(0, 0, 0, 0.17f, f == 2 ? 0.05f : 0.09f, 0.08f, Glow(0xffcf62)));
        s.Ring(V(0, 0.50f, 1.05f), Vector3.UnitZ, 0.26f, 0.07f, Glow(f % 2 == 0 ? 0xffcf62 : 0xffe9a8));
        for (int side = -1; side <= 1; side += 2)
        {
            foreach ((float y, float z) in new[] { (0.55f, 0.35f), (1.10f, 0.10f), (0.45f, -0.55f) }) s.Tube(V(side * 1.05f, y, z), V(side * 1.42f, y + 0.18f, z), 0.17f, 0.02f, iron);
            // Quill swords stand guard
            s.In(Turn(0, 0, -side * 5) * Move(side * 1.10f, 0.0f, 1.22f), () =>
            {
                s.Box(0, 0.74f, 0, 0.13f, 0.66f, 0.05f, 0.02f, l => MathF.Abs(l.X) < 0.04f ? bladeLight : blade);
                s.Box(0, 1.42f, 0, 0.24f, 0.06f, 0.08f, 0.02f, iron);
                s.Limb(V(0, 1.46f, 0), V(0, 1.72f, 0), 0.05f, 0.05f, ironDark);
                s.Ball(0, 1.80f, 0, 0.09f, Gold);
            });
        }
        // Blue plume streaming in the wind
        for (int i = 0; i < 5; i++)
        {
            float wave = MathF.Sin((f + i) * MathF.PI / 2) * 0.05f;
            s.Limb(V(-i * 0.05f, 1.85f + i * 0.13f, -0.15f - i * 0.10f), V(0.16f + i * 0.12f + wave, 2.25f + i * 0.12f, -0.20f - i * 0.12f), 0.15f, 0.04f, i % 2 == 0 ? blade : bladeLight);
        }
        s.Box(0, 0.08f, 1.42f, 0.50f, 0.07f, 0.18f, 0.03f, M(0x9d92cf));
        s.Egg(0.85f, 0.10f, 1.52f, 0.30f, 0.05f, 0.14f, new Mat(0x2a2536, Kind.Ink));
        Vine(s, [V(-1.15f, 0.2f, 0.45f), V(-1.0f, 0.95f, 0.45f), V(-0.75f, 1.45f, 0.35f)], 13);
        Rock(s, -1.28f, 0.12f, 0.70f, 0.20f, 14, 0x6a5d99);
        Meadow(s, 1.42f, hz + 0.02f, 211, 12);
    }

    private static void InkPool(Shape s, int f, int _)
    {
        const float hz = 0.86f * Deep;
        Pad(s, 1.4f, hz, 0x7d739f, 0x4f4672, 27);
        Mat ink = Metal(0x1f5a63), glow = Glow(0x5ff5d0);
        s.Egg(-0.15f, 0.20f, 0.05f, 1.05f, 0.24f, 0.72f, M(0x5f5292));
        for (int i = 0; i < 14; i++) { float a = i * MathF.Tau / 14; Rock(s, -0.15f + MathF.Cos(a) * 1.02f, 0.30f, 0.05f + MathF.Sin(a) * 0.70f, 0.16f + Rnd(i) * 0.05f, 40 + i, 0x7164a6); }
        s.Egg(-0.15f, 0.40f, 0.05f, 0.90f, 0.06f, 0.58f, p => MathF.Sin(p.X * 8 + f * MathF.PI / 4) * MathF.Sin(p.Z * 6 - f * MathF.PI / 4) > 0.5f ? glow : ink);
        for (int i = 0; i < 3; i++) { float t = (f / 8f + i / 3f) % 1; s.Ball(-0.15f + MathF.Cos(i * 2.2f) * 0.5f, 0.44f + t * 0.10f, 0.05f + MathF.Sin(i * 2.2f) * 0.3f, 0.06f + t * 0.10f, t > 0.75f ? glow : ink); }
        // An ink bottle tips over and never runs empty
        s.In(Turn(0, 0, 52) * Move(0.95f, 0.98f, -0.35f), () =>
        {
            s.Tube(V(0, -0.45f, 0), V(0, 0.22f, 0), 0.42f, 0.42f, t => t is > 0.35f and < 0.75f ? White : M(0x2c6f7c));
            s.Tube(V(0, 0.22f, 0), V(0, 0.36f, 0), 0.40f, 0.20f, M(0x2c6f7c));
            s.Tube(V(0, 0.36f, 0), V(0, 0.55f, 0), 0.23f, 0.23f, Gold);
        });
        s.Rope([V(0.42f, 1.20f, -0.32f), V(0.28f, 0.95f, -0.25f), V(0.22f, 0.42f, -0.18f)], 0.13f, 0.17f, t => (t * 3 + 8 - f * 0.25f) % 1 < 0.35f ? glow : ink);
        // Quill
        s.In(Turn(-8, 0, 24) * Move(-0.55f, 0.42f, -0.10f), () => { s.Limb(V(0, 0, 0), V(0, 1.45f, 0), 0.045f, 0.03f, Gold); s.Egg(0.02f, 1.10f, 0, 0.20f, 0.62f, 0.05f, n => MathF.Abs(n.X) < 0.18f ? M(0xbfeee4) : M(0xf2fffb)); });
        s.Rope([V(-0.75f, 0.40f, 0.35f), V(-0.98f, 0.72f, 0.42f), V(-1.05f, 0.98f + 0.05f * MathF.Sin(f * 0.785f), 0.42f), V(-0.88f, 1.10f, 0.42f)], 0.10f, 0.04f, _ => ink);
        Meadow(s, 1.42f, hz + 0.02f, 223, 11);
    }

    // ================ Justice ================

    private static void Propeller(Shape s, float x, float y, float z, float r, float turn, Mat m)
    {
        s.Tube(V(x, y - 0.22f, z), V(x, y, z), 0.07f, 0.05f, M(0xc97228));
        s.In(Turn(0, turn, 0) * Move(x, y + 0.02f, z), () => s.Blend(0.12f, () => { s.Egg(r * 0.5f, 0, 0, r * 0.48f, 0.075f, r * 0.27f, m); s.Egg(-r * 0.5f, 0, 0, r * 0.48f, 0.075f, r * 0.27f, m); }));
    }

    private static Func<Vector3, Mat> CrossOn(Mat cross, Mat rest, float r) => p => MathF.Abs(p.X) < r && MathF.Abs(p.Y) < r && (MathF.Abs(p.X) < r * 0.36f || MathF.Abs(p.Y) < r * 0.36f) ? cross : rest;

    private static void DesignOffice(Shape s, int f, int _)
    {
        const float hz = 1.38f * Deep;
        Pad(s, 1.4f, hz, 0xd9cfc4, 0xaea295, 31);
        s.Box(-0.25f, 0.72f, -0.55f, 1.02f, 0.66f, 0.82f, 0.03f, Marble);
        s.Box(-0.25f, 1.42f, -0.55f, 1.12f, 0.08f, 0.92f, 0.02f, White);
        // Saw-tooth studio roof with glass
        for (int i = 0; i < 3; i++)
            s.In(Move(-0.94f + i * 0.69f, 1.48f, -0.55f), () => { s.Roof(0, 0, 0, 0.35f, 0.52f, 0.86f, p => p.X > 0.02f ? Glow((i + f) % 4 == 0 ? 0xd8f4ff : 0x8fdcff) : RedTiles(p)); });
        for (int i = 0; i < 2; i++) { s.Box(-0.85f + i * 1.15f, 0.82f, 0.29f, 0.22f, 0.26f, 0.05f, 0.02f, p => MathF.Abs(p.X) < 0.03f || MathF.Abs(p.Y) < 0.03f ? White : Glow(0x8fdcff)); }
        s.Box(-0.28f, 0.52f, 0.30f, 0.22f, 0.44f, 0.05f, 0.02f, Planks(0x3f6fd8, 0x2a4d9e, 0.14f));
        // Drawing board with a blueprint of a mech
        s.In(Turn(-28, 0, 0) * Move(-0.55f, 0.66f, 1.10f), () => s.Box(0, 0, 0, 0.52f, 0.38f, 0.04f, 0.02f, p => MathF.Abs(p.X) > 0.46f || MathF.Abs(p.Y) > 0.32f ? Wood : MathF.Abs(p.X * p.X + (p.Y - 0.08f) * (p.Y - 0.08f) - 0.020f) < 0.007f || MathF.Abs(MathF.Abs(p.X) - 0.10f) < 0.022f && p.Y < -0.05f || (p.X + 5) % 0.24f < 0.02f ? Glow(0xe6f4ff) : Glow(0x2f6be0)));
        for (int side = -1; side <= 1; side += 2) s.Tube(V(-0.55f + side * 0.42f, 0.05f, 1.22f), V(-0.55f + side * 0.42f, 0.55f, 1.08f), 0.04f, 0.04f, WoodDark);
        // Giant pencil and set square lean on the wall
        s.In(Turn(-6, 0, -16) * Move(0.98f, 0.06f, 0.30f), () => s.Tube(V(0, 0, 0), V(0, 1.75f, 0), 0.03f, 0.14f, t => t < 0.05f ? Dark : t < 0.16f ? M(0xf2d9ae) : t > 0.92f ? M(0xff8fa6) : t > 0.86f ? Steel : M(0xffc23a)));
        s.In(Turn(0, 0, f % 2 * 4) * Move(0.95f, 0.05f, 1.12f), () => { s.Limb(V(0, 0, -0.02f), V(0.18f, 0.72f, 0), 0.045f, 0.04f, Steel); s.Limb(V(0.40f, 0, 0), V(0.18f, 0.72f, 0), 0.045f, 0.04f, Steel); s.Ball(0.18f, 0.76f, 0, 0.09f, Gold); });   // compasses
        for (int i = 0; i < 4; i++) s.Tube(V(0.28f + i * 0.09f, 0.08f, 1.30f), V(0.26f + i * 0.11f, 0.58f + (i % 2) * 0.10f, 1.26f), 0.055f, 0.055f, i % 2 == 0 ? White : M(0x7fb4ff));
        s.Tube(V(0.32f + 0.10f, 0.05f, 1.29f), V(0.32f + 0.10f, 0.30f, 1.29f), 0.22f, 0.24f, Wood);
        Flag(s, -1.22f, 1.4f, 0.20f, 1.0f, f, M(0x3f6fd8), White);
        Hedge(s, -1.22f, 0.62f, 0.14f, 0.14f, 0.34f, 107);
        Meadow(s, 1.42f, hz + 0.02f, 227, 12);
    }

    private static void FireworkTower(Shape s, int f, int _)
    {
        const float hz = 0.9f * Deep;
        Pad(s, 0.92f, hz, 0xd9cfc4, 0xaea295, 35);
        s.Tube(V(0, 0.05f, 0), V(0, 0.75f, 0), 0.60f, 0.48f, t => t > 0.86f ? Gold : (t * 3.4f) % 1 < 0.2f ? M(0xcfc2b4) : M(0xf7f0e2));
        s.Box(0, 0.36f, 0.52f, 0.15f, 0.24f, 0.08f, 0.03f, M(0x8a4a2c));
        s.Tube(V(0, 0.75f, 0), V(0, 0.92f, 0), 0.40f, 0.40f, DarkSteelPlate);
        // The launcher sweeps the sky: six rockets
        s.In(Turn(0, -25 + MathF.Sin(f * MathF.Tau / 8) * 28, 0) * Move(0, 1.12f, 0), () => s.In(Turn(0, 0, 0), () =>
        {
            s.Ball(0, 0, 0, 0.30f, Steel);
            for (int side = -1; side <= 1; side += 2)
                s.In(Turn(38, 0, 0) * Move(side * 0.46f, 0.18f, 0), () =>
                {
                    s.Box(0, 0.05f, 0, 0.21f, 0.36f, 0.30f, 0.04f, p => MathF.Abs(p.Y) > 0.28f ? Gold : M(0xe5484d));
                    for (int i = 0; i < 4; i++)
                    {
                        float x = (i % 2 - 0.5f) * 0.20f, z = (i / 2 - 0.5f) * 0.28f;
                        int color = Petals[(i + side + 1) % 5];
                        s.Tube(V(x, 0.38f, z), V(x, 0.62f, z), 0.075f, 0.075f, M(i % 2 == 0 ? 0xffffff : color));
                        s.Tube(V(x, 0.62f, z), V(x, 0.82f, z), 0.095f, 0.01f, M(color));
                    }
                });
            s.Limb(V(-0.4f, 0, 0), V(0.4f, 0, 0), 0.09f, 0.09f, DarkSteelPlate);
        }));
        s.Ball(0, 0.92f, 0.42f, 0.09f, Glow(f % 4 < 2 ? 0xff6a7a : 0xffc4cc));
        if (f % 4 == 1) Star(s, -0.62f, 2.05f, 0, 0.20f, Glow(0xfff3a8));
        if (f % 4 == 3) Star(s, 0.70f, 2.15f, 0, 0.20f, Glow(0xffb0e0));
        Rose(s, -0.70f, 0.24f, 0.70f, 0.12f, 1); Rose(s, 0.72f, 0.24f, 0.72f, 0.12f, 6);
        Meadow(s, 0.94f, hz + 0.02f, 233, 8);
    }

    private static void Academy(Shape s, int f, int _)
    {
        const float hz = 0.86f * Deep;
        Pad(s, 1.4f, hz, 0xd9cfc4, 0xaea295, 39);
        s.Box(0, 0.66f, -0.22f, 1.24f, 0.60f, 0.62f, 0.03f, p => p.Y < -0.36f ? M(0xff9fb4) : Marble(p));
        s.In(Turn(0, 90, 0) * Move(0, 1.26f, -0.22f), () => s.Roof(0, 0, 0, 0.78f, 0.55f, 1.34f, Tiles(0x62bd78, 0x2a8a66)));
        // Clock tower with an Otomo face for a dial
        s.Box(0, 1.25f, 0.18f, 0.42f, 1.15f, 0.36f, 0.04f, Marble);
        s.Box(0, 2.42f, 0.18f, 0.50f, 0.07f, 0.44f, 0.02f, White);
        s.Tube(V(0, 1.86f, 0.50f), V(0, 1.86f, 0.60f), 0.32f, 0.32f, Gold);
        s.Egg(0, 1.86f, 0.60f, 0.27f, 0.27f, 0.05f, p =>
        {
            float ex = MathF.Abs(p.X) - 0.40f, ey = p.Y - 0.18f;
            return ex * ex + ey * ey < 0.035f && f != 5 ? Dark : MathF.Abs(p.X) < 0.22f && p.Y is < -0.22f and > -0.48f ? M(0xe05a5a) : White;
        });
        s.Dome(0, 2.48f, 0.18f, 0.40f, 0.36f, 0.38f, _ => M(0x62bd78));
        Propeller(s, 0, 3.02f, 0.18f, 0.62f, f * 22.5f, M(0xffbd62));
        s.Box(0, 0.50f, 0.56f, 0.22f, 0.42f, 0.05f, 0.02f, p => MathF.Abs(p.X) < 0.03f ? Gold : M(0x8a4a2c));
        for (int side = -1; side <= 1; side += 2)
        {
            s.Box(side * 0.82f, 0.86f, 0.41f, 0.20f, 0.24f, 0.05f, 0.02f, p => MathF.Abs(p.X) < 0.03f || MathF.Abs(p.Y) < 0.03f ? White : Glow(0xffe08a));
            s.Box(side * 0.82f, 1.62f, 0.26f, 0.22f, 0.22f, 0.06f, 0.03f, CrossOn(M(0xe8304a), White, 0.15f));   // half the pupils are medics
            Hedge(s, side * 0.98f, 0.76f, 0.30f, 0.12f, 0.28f, 119 + side);
        }
        s.Box(-0.42f, 0.17f, 0.88f, 0.17f, 0.045f, 0.12f, 0.01f, M(0x3f62bf)); s.Box(-0.40f, 0.26f, 0.88f, 0.15f, 0.045f, 0.11f, 0.01f, M(0xe5344a));
        Meadow(s, 1.42f, hz + 0.02f, 239, 11);
    }

    private static void RoseBunker(Shape s, int f, int _)
    {
        const float hz = 0.86f * Deep;
        Pad(s, 1.4f, hz, 0xb9b4c2, 0x8c8799, 43);
        s.Blend(0.10f, () =>
        {
            s.Box(0, 0.42f, -0.08f, 1.18f, 0.40f, 0.72f, 0.16f, p => p.Y > 0.02f && p.Y < 0.20f && p.Z > 0.62f && (p.X + 9) % 0.52f < 0.34f ? new Mat(0x15121c) : p.Y > 0.24f ? Metal(0x98a3bd) : Metal(0x6f7b96));
            s.Dome(0, 0.72f, -0.10f, 0.98f, 0.46f, 0.60f, p => MathF.Abs(p.X) < 0.05f || MathF.Abs(MathF.Abs(p.X) - 0.55f) < 0.03f ? Metal(0x4a5268) : MathF.Abs(p.Y - 0.35f) < 0.05f ? Metal(0x4a5268) : Metal(0x98a3bd));
        });
        // Something inside looks out through the slits
        for (int i = 0; i < 3; i++) if ((f + i) % 4 != 3) { s.Ball(-0.60f + i * 0.52f, 0.55f, 0.60f, 0.045f, Glow(0xffe08a)); s.Ball(-0.48f + i * 0.52f, 0.55f, 0.60f, 0.045f, Glow(0xffe08a)); }
        // Shield with a rose on the roof, thorny vines all over
        s.In(Turn(-35, 0, 0) * Move(0, 1.16f, 0.28f), () => { s.Egg(0, 0, 0, 0.30f, 0.34f, 0.07f, n => n.X * n.X + n.Y * n.Y > 0.68f ? Gold : White); Rose(s, 0, 0.02f, 0.10f, 0.16f, 3); });
        Vine(s, [V(-1.15f, 0.1f, 0.55f), V(-1.05f, 0.65f, 0.45f), V(-0.70f, 1.00f, 0.25f), V(-0.35f, 1.15f, 0.05f)], 7);
        Vine(s, [V(1.15f, 0.1f, 0.50f), V(1.05f, 0.70f, 0.35f), V(0.65f, 1.02f, 0.18f)], 15);
        for (int i = 0; i < 9; i++) Rose(s, i < 5 ? -1.12f + i * 0.18f : 1.12f - (i - 5) * 0.16f, 0.45f + (i % 5) * 0.16f, 0.66f - (i % 5) * 0.09f, 0.10f, 130 + i);
        // Sandbags
        for (int i = 0; i < 7; i++) if (i != 3) s.Egg(-1.05f + i * 0.35f, 0.14f, 0.88f, 0.20f, 0.11f, 0.13f, M(i % 2 == 0 ? 0xdcc18c : 0xc9aa72));
        for (int i = 0; i < 4; i++) s.Egg((i < 2 ? -0.88f : 0.52f) + i % 2 * 0.35f, 0.32f, 0.88f, 0.19f, 0.10f, 0.12f, M(0xe6cf9f));
        Meadow(s, 1.42f, hz + 0.02f, 241, 10);
    }

    private static void Starport(Shape s, int f, int _)
    {
        const float hz = 1.38f * Deep;
        Pad(s, 1.4f, hz, 0xb9b4c2, 0x8c8799, 47);
        // Landing pad with a Chattini paw as the mark, lights running around it
        s.Tube(V(0.30f, 0.05f, 0.62f), V(0.30f, 0.28f, 0.62f), 1.02f, 0.96f, t => t > 0.9f ? M(0x5d6b8e) : t > 0.6f ? M(0xffc23a) : DarkSteelPlate);
        s.Tube(V(0.30f, 0.26f, 0.62f), V(0.30f, 0.30f, 0.62f), 0.84f, 0.84f, Metal(0x59658c));
        s.Egg(0.30f, 0.30f, 0.78f, 0.27f, 0.03f, 0.23f, M(0x7be6fd));
        for (int i = 0; i < 4; i++) { float a = MathF.PI * (1.18f + i * 0.21f); s.Egg(0.30f + MathF.Cos(a) * 0.46f, 0.30f, 0.80f + MathF.Sin(a) * 0.46f, 0.11f, 0.03f, 0.12f, M(0x7be6fd)); }
        for (int i = 0; i < 10; i++) { (float sn, float c) = MathF.SinCos(i * MathF.Tau / 10); s.Ball(0.30f + c * 0.92f, 0.32f, 0.62f + sn * 0.92f, 0.07f, Glow((i + f) % 5 == 0 ? 0xffffff : 0xff8a5a)); }
        // Hangar with the big round ears
        s.Blend(0.05f, () =>
        {
            s.Dome(-0.15f, 0.05f, -0.75f, 1.12f, 1.42f, 0.78f, p => p.Z > 0.62f && MathF.Abs(p.X) < 0.45f && p.Y < 0.50f ? new Mat(0x23304a) : MathF.Abs(MathF.Sin(p.X * 6)) < 0.12f ? M(0x4db8de) : p.Y < 0.14f ? White : M(0x7be6fd));
        });
        for (int side = -1; side <= 1; side += 2)
        {
            s.In(Turn(0, 0, -side * 24) * Move(-0.15f + side * 0.70f, 1.35f, -0.80f), () => { s.Egg(0, 0.32f, 0, 0.40f, 0.46f, 0.13f, M(0x1d5268)); s.Egg(0, 0.24f, 0.10f, 0.22f, 0.27f, 0.07f, M(0xff8fa0)); });
            s.Egg(-0.15f + side * 0.40f, 1.05f, -0.10f, 0.10f, f == 6 ? 0.03f : 0.16f, 0.06f, p => p.X * p.X + p.Y * p.Y < 0.55f ? new Mat(0x16303f) : White);
        }
        s.Box(-0.15f, 0.82f, -0.02f, 0.56f, 0.07f, 0.06f, 0.02f, p => (p.X * 2.4f + p.Y * 2 + 9) % 0.5f < 0.25f ? Dark : M(0xffd23f));
        // Fuel tank, windsock and beacon
        s.Limb(V(-1.12f, 0.34f, 0.15f), V(-1.12f, 0.34f, 0.72f), 0.24f, 0.24f, t => t is > 0.4f and < 0.6f ? M(0xff5a4a) : White);
        s.Tube(V(-1.18f, 0, 1.30f), V(-1.18f, 1.35f, 1.30f), 0.045f, 0.04f, White);
        for (int i = 0; i < 4; i++) s.Tube(V(-1.12f + i * 0.17f, 1.28f + MathF.Sin(f * 0.785f + i) * 0.03f * i, 1.30f), V(-0.95f + i * 0.17f, 1.27f + MathF.Sin(f * 0.785f + i + 1) * 0.03f * i, 1.30f), 0.13f - i * 0.02f, 0.11f - i * 0.02f, i % 2 == 0 ? M(0xff6a3a) : White);
        s.Tube(V(1.12f, 0, -0.75f), V(1.12f, 1.55f, -0.75f), 0.06f, 0.05f, Steel);
        s.Ball(1.12f, 1.64f, -0.75f, 0.12f, Glow(f % 4 < 2 ? 0xff5a5a : 0xffc4c4));
        // A jetpack trainee hovers over the pad
        float hover = MathF.Sin(f * MathF.Tau / 8) * 0.07f;
        s.In(Move(0.30f, 0.85f + hover, 0.62f), () =>
        {
            for (int side = -1; side <= 1; side += 2)
            {
                s.Tube(V(side * 0.15f, -0.18f, 0), V(side * 0.15f, 0.22f, 0), 0.13f, 0.13f, t => t is > 0.5f and < 0.72f ? M(0xff5a4a) : Metal(0xd5dcec));
                s.Tube(V(side * 0.15f, 0.22f, 0), V(side * 0.15f, 0.40f, 0), 0.13f, 0.02f, M(0xff5a4a));
                s.Limb(V(side * 0.15f, -0.24f, 0), V(side * 0.15f, -0.38f - f % 2 * 0.08f, 0), 0.11f, 0.03f, t => Glow(t < 0.4f ? 0xffffff : 0xffb03a));
            }
        });
        Meadow(s, 1.42f, hz + 0.02f, 251, 11);
    }

    private static void ScienceHall(Shape s, int f, int _)
    {
        const float hz = 1.38f * Deep;
        Pad(s, 1.4f, hz, 0xd9cfc4, 0xaea295, 51);
        s.Tube(V(0, 0.05f, -0.30f), V(0, 0.85f, -0.30f), 1.18f, 1.10f, t => Marble(V(t * 3, t * 0.85f, 0)));
        s.Tube(V(0, 0.85f, -0.30f), V(0, 0.98f, -0.30f), 1.20f, 1.20f, M(0x7a5cd0));
        for (int i = 0; i < 7; i++) { float a = MathF.PI * (0.14f + i * 0.12f); s.Box(MathF.Cos(a) * 1.12f, 0.55f, -0.30f + MathF.Sin(a) * 1.12f, 0.10f, 0.18f, 0.10f, 0.03f, i == 3 ? M(0x8a4a2c) : Glow(0x8fdcff)); }
        // Observatory: the slit is open and the telescope looks out
        s.Dome(0, 0.96f, -0.30f, 1.02f, 0.92f, 1.02f, p => MathF.Abs(p.X) < 0.20f && p.Z > -0.2f && p.Y > 0.12f ? new Mat(0x23204a) : MathF.Abs(MathF.Sin(MathF.Atan2(p.Z, p.X) * 5)) < 0.13f ? M(0x9a86e0) : Metal(0xe2e0fa));
        s.In(Turn(0, 0, 0) * Move(0, 1.42f, 0.10f), () =>
        {
            Vector3 up = Vector3.Normalize(V(0.05f, 0.75f, 0.75f));
            s.Tube(V(0, 0, 0), up * 1.05f, 0.18f, 0.22f, t => t > 0.90f ? Gold : t is > 0.45f and < 0.55f ? Gold : M(0x5a45a8));
            s.Tube(up * 1.04f, up * 1.08f, 0.17f, 0.17f, Glow(f % 8 == 2 ? 0xffffff : 0x9fe8ff));
        });
        // Ringed planet model circling above
        float a0 = f * MathF.Tau / 8;
        s.Tube(V(0, 1.8f, -0.55f), V(0, 2.35f, -0.55f), 0.05f, 0.04f, Gold);
        s.Ball(0, 2.48f, -0.55f, 0.24f, Glow(0xffd873));
        s.Ring(V(0, 2.48f, -0.55f), V(0.15f, 1, 0.1f), 0.72f, 0.025f, Gold);
        s.Ball(MathF.Cos(a0) * 0.72f, 2.48f - MathF.Cos(a0) * 0.10f, -0.55f + MathF.Sin(a0) * 0.70f, 0.14f, M(0x4a9ee0));
        s.Ball(-MathF.Cos(a0) * 0.72f, 2.48f + MathF.Cos(a0) * 0.10f, -0.55f - MathF.Sin(a0) * 0.70f, 0.11f, M(0xff7a8a));
        // Lab bench: flasks that bubble
        s.Box(0.92f, 0.30f, 1.12f, 0.38f, 0.05f, 0.20f, 0.02f, White);
        for (int side = -1; side <= 1; side += 2) s.Box(0.92f + side * 0.30f, 0.15f, 1.12f, 0.04f, 0.15f, 0.16f, 0.01f, Steel);
        int[] liquids = [0x7dffd0, 0xff8fdc, 0xffe07a];
        for (int i = 0; i < 3; i++)
        {
            float x = 0.68f + i * 0.24f;
            s.Ball(x, 0.45f, 1.12f, 0.11f, Glow(liquids[i])); s.Tube(V(x, 0.50f, 1.12f), V(x, 0.70f, 1.12f), 0.045f, 0.05f, White);
            float t = (f / 8f + i / 3f) % 1; if (t < 0.8f) s.Ball(x, 0.75f + t * 0.45f, 1.12f, 0.05f, Glow(liquids[i]));
        }
        Hedge(s, -1.0f, 1.18f, 0.32f, 0.14f, 0.32f, 137);
        s.Box(0, 0.10f, 1.15f, 0.36f, 0.06f, 0.30f, 0.02f, White);
        Meadow(s, 1.42f, hz + 0.02f, 257, 11);
    }

    private static void Armory(Shape s, int f, int _)
    {
        const float hz = 0.86f * Deep;
        Pad(s, 1.4f, hz, 0xb9b4c2, 0x8c8799, 55);
        s.Box(-0.15f, 0.60f, -0.28f, 1.10f, 0.55f, 0.58f, 0.03f, Bricks(0xc9574a, 0x8c3a30, 0xe07a62));
        s.In(Turn(0, 90, 0) * Move(-0.15f, 1.14f, -0.28f), () => s.Roof(0, 0, 0, 0.74f, 0.50f, 1.20f, Tiles(0x5d6b8e, 0x3a4560)));
        // Great shield over the open forge
        s.In(Move(-0.15f, 1.30f, 0.36f), () =>
        {
            for (int side = -1; side <= 1; side += 2) s.In(Turn(0, 0, side * 48), () => { s.Box(0, 0.12f, -0.03f, 0.06f, 0.62f, 0.03f, 0.01f, Metal(0xe4ecfb)); s.Box(0, -0.42f, 0, 0.16f, 0.05f, 0.05f, 0.01f, Gold); });
            s.Egg(0, 0, 0.07f, 0.36f, 0.42f, 0.10f, n => n.X * n.X + n.Y * n.Y > 0.72f ? Gold : MathF.Abs(n.X) < 0.12f || MathF.Abs(n.Y) < 0.12f ? White : M(n.X * n.Y > 0 ? 0xe5344a : 0x3f6fd8));
        });
        s.Box(-0.15f, 0.42f, 0.30f, 0.40f, 0.34f, 0.05f, 0.02f, _ => new Mat(0x2a1a20));
        s.Egg(-0.15f, 0.22f, 0.34f, 0.30f, 0.14f + f % 2 * 0.03f, 0.06f, p => Glow(p.Y > 0.3f ? 0xffe98a : 0xff7a2a));
        // Anvil with a hammer that strikes
        s.Box(0.62f, 0.18f, 0.72f, 0.13f, 0.14f, 0.12f, 0.03f, DarkSteelPlate);
        s.Box(0.62f, 0.38f, 0.72f, 0.30f, 0.08f, 0.14f, 0.03f, Steel);
        s.Box(0.62f, 0.47f, 0.72f, 0.20f, 0.02f, 0.06f, 0.01f, Glow(0xff9a3a));
        float swing = f switch { 0 => 10, 1 => 40, 2 => 62, 3 => 66, 4 => 40, 5 => 0, 6 => 2, _ => 6 };
        s.In(Turn(0, 0, -swing) * Move(1.10f, 0.42f, 0.72f), () => { s.Limb(V(0, 0, 0), V(-0.42f, 0.14f, 0), 0.04f, 0.04f, Wood); s.Box(-0.44f, 0.15f, 0, 0.09f, 0.14f, 0.09f, 0.02f, Metal(0xe4ecfb)); });
        if (f == 5) { Star(s, 0.62f, 0.60f, 0.78f, 0.26f, Glow(0xfff3a8)); }
        // Racks: helmet on a stand, shields
        s.Tube(V(-0.98f, 0.05f, 0.72f), V(-0.98f, 0.46f, 0.72f), 0.05f, 0.05f, WoodDark);
        s.Dome(-0.98f, 0.46f, 0.72f, 0.22f, 0.24f, 0.21f, n => n.Z > 0.7f && MathF.Abs(n.X) < 0.22f ? M(0xff5146) : Metal(0x7d8aa6));
        s.In(Turn(-12, 0, 0) * Move(-0.62f, 0.30f, 0.80f), () => s.Egg(0, 0, 0, 0.17f, 0.22f, 0.05f, n => MathF.Abs(n.X) < 0.2f ? White : M(0x3f6fd8)));
        s.Tube(V(1.12f, 0.1f, -0.42f), V(1.12f, 1.75f, -0.42f), 0.20f, 0.16f, t => (t * 5) % 1 < 0.2f ? M(0x8c3a30) : M(0xc9574a));
        Steam(s, 1.12f, 1.90f, -0.42f, f, 8, 0.8f, 0.20f, M(0xd6d0e0), M(0xf0eef8), 3);
        Meadow(s, 1.42f, hz + 0.02f, 263, 10);
    }

    /// <summary>All add-ons plug into the building on their left.</summary>
    private static void Plug(Shape s, Mat m)
    {
        s.Tube(V(-1.15f, 0.42f, 0.25f), V(-0.55f, 0.42f, 0.25f), 0.17f, 0.17f, t => (t * 5) % 1 < 0.3f ? DarkSteelPlate : m);
        s.Tube(V(-1.12f, 0.42f, 0.25f), V(-1.0f, 0.42f, 0.25f), 0.24f, 0.24f, Gold);
    }

    private static void MachineShop(Shape s, int f, int _)
    {
        const float hz = 0.9f * Deep;
        Pad(s, 0.92f, hz, 0xb9b4c2, 0x8c8799, 59);
        Plug(s, M(0xff8a2a));
        s.Box(0.05f, 0.45f, -0.25f, 0.72f, 0.42f, 0.55f, 0.03f, Planks(0xffa53c, 0xd97a26, 0.24f));
        s.Tube(V(0.05f, 0.80f, -0.82f), V(0.05f, 0.80f, 0.34f), 0.70f, 0.70f, t => (t * 5) % 1 < 0.22f ? Metal(0x5d6b8e) : Metal(0x9fb0d2));
        s.In(Turn(0, 0, f * 5.6f) * Move(0.05f, 0.82f, 0.42f), () => Gear(s, 0.36f, 0.08f, 8, Metal(0xf6c651), M(0xff5a4a)));
        s.Box(0.05f, 0.24f, 0.62f, 0.55f, 0.05f, 0.20f, 0.02f, Wood);
        s.Box(-0.20f, 0.36f, 0.62f, 0.14f, 0.09f, 0.12f, 0.03f, Steel); s.In(Turn(0, 0, 60) * Move(0.32f, 0.33f, 0.66f), () => s.Limb(V(0, -0.16f, 0), V(0, 0.16f, 0), 0.05f, 0.05f, Metal(0xe4ecfb)));
        if (f % 4 == 2) Star(s, -0.05f, 0.45f, 0.72f, 0.20f, Glow(0xfff3a8));
        s.Tube(V(0.58f, 1.0f, -0.55f), V(0.58f, 1.70f, -0.55f), 0.12f, 0.10f, DarkSteelPlate);
        Steam(s, 0.58f, 1.80f, -0.55f, f, 8, 0.6f, 0.15f, M(0xe9e6f2), M(0xf8f6ff), 2);
        Meadow(s, 0.94f, hz + 0.02f, 269, 7);
    }

    private static void ControlTower(Shape s, int f, int _)
    {
        const float hz = 0.9f * Deep;
        Pad(s, 0.92f, hz, 0xd9cfc4, 0xaea295, 63);
        Plug(s, M(0x7be6fd));
        s.Tube(V(0.05f, 0.05f, -0.10f), V(0.05f, 1.45f, -0.10f), 0.46f, 0.30f, t => t is > 0.30f and < 0.40f or > 0.62f and < 0.72f ? M(0xe5484d) : White);
        s.Tube(V(0.05f, 1.42f, -0.10f), V(0.05f, 1.58f, -0.10f), 0.40f, 0.62f, M(0x4db8de));
        s.Tube(V(0.05f, 1.58f, -0.10f), V(0.05f, 1.95f, -0.10f), 0.60f, 0.66f, t => t is > 0.15f and < 0.85f ? Glow(0x9fe8ff) : White);
        for (int i = 0; i < 8; i++) { (float sn, float c) = MathF.SinCos((i + 0.5f) * MathF.Tau / 8); s.Tube(V(0.05f + c * 0.61f, 1.58f, sn * 0.61f - 0.1f), V(0.05f + c * 0.67f, 1.95f, sn * 0.67f - 0.1f), 0.04f, 0.04f, White); }
        s.Tube(V(0.05f, 1.95f, -0.10f), V(0.05f, 2.12f, -0.10f), 0.70f, 0.44f, M(0xe5484d));
        s.In(Turn(0, f * 45, 0) * Move(0.05f, 2.30f, -0.10f), () => { s.Tube(V(0, -0.2f, 0), V(0, 0.05f, 0), 0.05f, 0.05f, Steel); s.Box(0, 0.12f, 0, 0.42f, 0.11f, 0.05f, 0.03f, p => (p.X + 5) % 0.2f < 0.06f ? Steel : White); });
        s.Ball(0.05f, 2.62f, -0.10f, 0.07f, Glow(f % 4 < 2 ? 0xff5a5a : 0xffc4c4));
        s.Box(0.05f, 0.38f, 0.38f, 0.15f, 0.28f, 0.05f, 0.02f, M(0x3f6fd8));
        Hedge(s, 0.68f, 0.55f, 0.15f, 0.22f, 0.30f, 141);
        Meadow(s, 0.94f, hz + 0.02f, 271, 7);
    }

    private static void PhysicsLab(Shape s, int f, int _)
    {
        const float hz = 0.9f * Deep;
        Pad(s, 0.92f, hz, 0xd9cfc4, 0xaea295, 67);
        Plug(s, M(0x9a86e0));
        s.Box(0.05f, 0.36f, -0.05f, 0.70f, 0.32f, 0.62f, 0.05f, p => p.Y > 0.18f ? M(0x7a5cd0) : Metal(0xe2e0fa));
        s.Box(0.05f, 0.40f, 0.58f, 0.40f, 0.17f, 0.04f, 0.02f, p => MathF.Abs(p.Y - MathF.Sin(p.X * 14 + f * MathF.PI / 4) * 0.08f) < 0.035f ? Glow(0x9dffe4) : new Mat(0x1c2a3a));   // oscilloscope
        // Two coils and a particle ring
        for (int side = -1; side <= 1; side += 2)
        {
            float x = 0.05f + side * 0.42f;
            for (int i = 0; i < 4; i++) s.Ring(V(x, 0.80f + i * 0.17f, -0.10f), Vector3.UnitY, 0.17f - i * 0.02f, 0.065f, M(i % 2 == 0 ? 0xffb03a : 0xc97228));
            s.Tube(V(x, 0.66f, -0.10f), V(x, 1.50f, -0.10f), 0.09f, 0.07f, White);
            s.Ball(x, 1.62f, -0.10f, 0.18f, Metal(0xe4ecfb));
        }
        Vector3 at = V(-0.22f, 1.64f, -0.05f);
        for (int i = 1; i <= 4; i++)   // the spark between them jumps about
        {
            Vector3 next = i == 4 ? V(0.32f, 1.64f, -0.05f) : V(-0.22f + i * 0.135f, 1.64f + (Rnd(f * 5 + i) - 0.4f) * 0.40f, -0.05f);
            if (f % 4 != 3) s.Limb(at, next, 0.04f, 0.04f, Glow(i % 2 == 0 ? 0xffffff : 0xb9a0ff));
            at = next;
        }
        s.In(Turn(f * 22.5f, 0, 25) * Move(0.05f, 2.15f, -0.10f), () => s.Ring(V(0, 0, 0), Vector3.UnitX, 0.30f, 0.035f, Gold));
        s.In(Turn(0, f * 22.5f, 70) * Move(0.05f, 2.15f, -0.10f), () => s.Ring(V(0, 0, 0), Vector3.UnitX, 0.30f, 0.035f, M(0x7a5cd0)));
        s.Ball(0.05f, 2.15f, -0.10f, 0.12f, Glow(f % 2 == 0 ? 0xffffff : 0x9dffe4));
        Meadow(s, 0.94f, hz + 0.02f, 277, 7);
    }

    private static void CovertOffice(Shape s, int f, int _)
    {
        const float hz = 0.9f * Deep;
        Mat night = M(0x35357c), neon = Glow(f % 4 == 3 ? 0xc8fffa : 0x7be8e0);
        Pad(s, 0.92f, hz, 0x8f93b8, 0x666a92, 71);
        Plug(s, M(0x4a4f9e));
        s.Box(0.05f, 0.55f, -0.10f, 0.66f, 0.50f, 0.60f, 0.04f, Bricks(0x4a4f9e, 0x2c2c68, 0x5a60b4));
        s.Box(0.05f, 1.08f, -0.10f, 0.74f, 0.07f, 0.68f, 0.02f, p => MathF.Abs(p.X) > 0.67f || MathF.Abs(p.Z) > 0.60f ? neon : M(0x2c2c68));
        // The roof is a hood with a visor: the house pretends to be asleep
        s.Dome(0.05f, 1.12f, -0.10f, 0.66f, 0.72f, 0.62f, p => p.Z > 0.35f && p.Y is > 0.18f and < 0.55f ? MathF.Abs(MathF.Abs(p.X) - 0.24f) < 0.11f && f != 3 ? Glow(0xffffff) : Glow(0x35d6d0) : night);
        s.Tube(V(0.05f, 1.80f, -0.10f), V(0.05f, 2.18f, -0.22f), 0.14f, 0.02f, night);
        s.Box(0.05f, 0.42f, 0.52f, 0.18f, 0.36f, 0.04f, 0.02f, p => p.Y is > 0.12f and < 0.20f && MathF.Abs(p.X) < 0.10f ? neon : new Mat(0x1c1a26));
        for (int side = -1; side <= 1; side += 2) s.Box(0.05f + side * 0.44f, 0.62f, 0.51f, 0.12f, 0.12f, 0.04f, 0.02f, p => (p.Y + 5) % 0.08f < 0.035f ? Dark : Glow(0xffe08a));   // blinds
        // Listening dish and a scarf on the line
        s.Tube(V(0.62f, 1.1f, -0.50f), V(0.62f, 1.55f, -0.50f), 0.04f, 0.04f, Steel);
        s.In(Turn(0, -30 + f * 20, 50) * Move(0.62f, 1.60f, -0.50f), () => { s.Tube(V(0, 0, 0), V(0, 0.12f, 0), 0.07f, 0.24f, Metal(0xb9c4f0)); s.Ball(0, 0.22f, 0, 0.05f, Glow(0xff5a5a)); });
        for (int i = 0; i < 3; i++) s.Ball(-0.60f + i * 0.10f, 0.95f - i * 0.17f, 0.52f + MathF.Sin(f + i) * 0.03f, 0.10f, M(0xff5146));
        Meadow(s, 0.94f, hz + 0.02f, 281, 7);
    }
}
