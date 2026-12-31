using System;
using System.Numerics;
using static Shape;

// What only appears through abilities and upgrades: summoned, corrupted and dug-in units, and the two add-ons of the Hall.
public static partial class Mascots
{
    /// <summary>A page torn out of a cursed book. It runs on its ink and bites with its margins.</summary>
    private static void LivingPage(Shape s, Pose p, int _)
    {
        Mat paper = M(0xf4ead2), ink = Ink(0x2a2638);
        float hop = p.Step >= 0 ? (p.Step % 2 == 0 ? 0.16f : 0.02f) : p.Breath ? 0.04f : 0, bite = p.Fire ? 18 : p.Windup ? -14 : 0;
        for (int i = 0; i < 4; i++)
        {
            float side = i % 2 == 0 ? 1 : -1, x = i < 2 ? 0.22f : -0.20f, step = p.Swing * (i is 0 or 3 ? 1 : -1) * 0.16f;
            s.Rope([V(x, 0.34f + hop, side * 0.18f), V(x + 0.05f, 0.30f + hop, side * 0.42f), V(x + 0.08f + step, 0.03f, side * 0.50f)], 0.075f, 0.035f, _ => ink);
        }
        s.In(Turn(0, 0, bite) * Move(0, 0.42f + hop, 0), () =>
        {
            // An open spread with a spine; the front edge is a row of teeth
            for (int side = -1; side <= 1; side += 2)
                s.In(Turn(side * (p.Fire ? 40 : 24), 0, 0) * Move(0, 0.04f, 0), () =>
                {
                    s.Box(0, 0.05f, side * 0.28f, 0.42f, 0.05f, 0.28f, 0.02f, q => q.Y > 0.02f && MathF.Abs(q.Z) < 0.19f && MathF.Abs(q.X) < 0.32f && (q.X + 5) % 0.16f < 0.07f ? M(0x6b5a72) : paper);
                    for (int k = 0; k < 3; k++) s.Tube(V(0.40f, 0.05f, side * (0.10f + k * 0.17f)), V(0.58f, 0.02f, side * (0.10f + k * 0.17f)), 0.07f, 0.01f, White);
                });
            s.Limb(V(-0.42f, 0.02f, 0), V(0.40f, 0.02f, 0), 0.08f, 0.08f, M(0x8a2f55));
            s.Egg(0.10f, 0.28f, 0, 0.17f, 0.19f, 0.17f, ink);
            for (int side = -1; side <= 1; side += 2) s.Ball(0.22f, 0.32f, side * 0.09f, 0.06f, Glow(0xffcf62));
        });
        s.Muzzle = V(0.7f, 0.5f, 0);
    }

    /// <summary>Lies half in the ground on three claws and blinks.</summary>
    private static void GremMine(Shape s, Pose p, int _)
    {
        Mat shell = Metal(0x46607e);
        float lift = p.Step >= 0 ? 0.16f + p.Bob : 0.04f;
        for (int i = 0; i < 4; i++)
        {
            (float sn, float c) = MathF.SinCos((i + 0.5f) * MathF.Tau / 4 + (p.Step >= 0 ? p.Step * 0.3f : 0));
            s.Rope([V(c * 0.24f, 0.14f + lift, sn * 0.24f), V(c * 0.46f, 0.28f + lift, sn * 0.46f), V(c * 0.56f, 0.02f, sn * 0.56f)], 0.07f, 0.03f, _ => DarkSteel);
        }
        s.Dome(0, 0.06f + lift, 0, 0.40f, 0.32f, 0.40f, n => n.Y > 0.75f ? M(0xffcb62) : MathF.Abs(n.Y - 0.35f) < 0.12f ? M(0xff8a2a) : shell);
        for (int side = -1; side <= 1; side += 2) s.Tube(V(-0.05f, 0.30f + lift, side * 0.20f), V(-0.10f, 0.58f + lift, side * 0.30f), 0.11f, 0.02f, M(0xffcb62));   // the ears of a Grem
        s.Ball(0.10f, 0.40f + lift, 0, 0.09f, Glow(p.Breath || p.Fire || p.Step % 2 == 1 ? 0xffffff : 0xff5146));
    }

    /// <summary>A gavel as big as a house, coming down on its own flames.</summary>
    private static void Verdict(Shape s, Pose p, int _)
    {
        Mat wood = M(0x8a4a2c), dark = M(0x5e2f1c), red = M(0xe5344a);
        // Lies along X for the icon and the sheet; in the game it falls head first
        s.Tube(V(0, 0.55f, 0), V(0, 1.75f, 0), 0.10f, 0.12f, t => t is > 0.10f and < 0.18f or > 0.82f ? Gold : dark);
        s.In(Turn(0, 90, 0) * Move(0, 0.42f, 0), () =>
        {
            s.Tube(V(-0.62f, 0, 0), V(0.62f, 0, 0), 0.36f, 0.36f, t => t is < 0.10f or > 0.90f ? White : t is < 0.24f or > 0.76f ? Gold : MathF.Abs(t - 0.5f) < 0.09f ? red : wood);
            for (int side = -1; side <= 1; side += 2) s.Tube(V(side * 0.60f, 0, 0), V(side * 0.72f, 0, 0), 0.30f, 0.30f, Gold);
        });
        for (int i = 0; i < 4; i++)   // fins
        {
            (float sn, float c) = MathF.SinCos(i * MathF.Tau / 4 + 0.4f);
            s.Limb(V(c * 0.14f, 1.50f, sn * 0.14f), V(c * 0.42f, 1.86f, sn * 0.42f), 0.07f, 0.04f, red);
        }
        float flame = p.Step % 2 == 1 || p.Breath ? 0.34f : 0.20f;
        s.Tube(V(0, 1.75f, 0), V(0, 2.15f + flame, 0), 0.17f, 0.02f, t => Glow(t < 0.4f ? 0xffe98a : 0xff8a2a));
    }

    /// <summary>Four steel feet in the ground and the barrel up high.</summary>
    private static void RosarianSiege(Shape s, Pose p, int variant)
    {
        for (int i = 0; i < 4; i++)
        {
            float x = i < 2 ? 0.62f : -0.72f, side = i % 2 == 0 ? 1 : -1;
            s.Limb(V(x * 0.7f, 0.72f, side * 0.42f), V(x * 1.35f, 0.46f, side * 0.98f), 0.10f, 0.09f, Metal(0x5d6b8e));
            s.Limb(V(x * 1.35f, 0.46f, side * 0.98f), V(x * 1.45f, 0.10f, side * 1.10f), 0.09f, 0.09f, Steel);
            s.Box(x * 1.45f, 0.06f, side * 1.10f, 0.22f, 0.07f, 0.20f, 0.03f, q => q.Y > 0.03f ? M(0xc81e2e) : DarkSteel);
        }
        s.In(Move(0, -0.10f, 0), () => Rosarian(s, p with { Step = -1 }, true));
    }
}

public static partial class Buildings
{
    /// <summary>What a burrowed unit leaves to be seen, for those who can.</summary>
    private static void Mound(Shape s, int f, int _)
    {
        s.Blend(0.10f, () =>
        {
            s.Dome(0, 0, 0, 0.62f, 0.30f + (f == 1 ? 0.03f : 0), 0.52f, p => MathF.Sin(p.X * 11) * MathF.Sin(p.Z * 9 + p.Y * 6) > 0.4f ? M(0x9a6b42) : M(0x7d5232));
            s.Dome(0.34f, 0, 0.22f, 0.32f, 0.18f, 0.28f, _ => M(0x8a5d39));
            s.Dome(-0.38f, 0, 0.16f, 0.30f, 0.20f, 0.30f, _ => M(0x6e472b));
        });
        for (int i = 0; i < 6; i++) { float a = i * 1.05f + 0.3f; Rock(s, MathF.Cos(a) * 0.62f, 0.05f, MathF.Sin(a) * 0.50f, 0.09f + Rnd(i) * 0.05f, i + 3, 0x9a7a5c); }
        s.Egg(0.02f, 0.24f, 0.32f, 0.27f, 0.11f, 0.10f, new Mat(0x1c1218));
        if (f != 3) for (int side = -1; side <= 1; side += 2) s.Egg(0.02f + side * 0.11f, 0.25f, 0.41f, 0.05f, 0.055f, 0.03f, Glow(0xfff0a0));   // eyes in the dark
        Tuft(s, -0.5f, 0.35f, 3, 0.8f); Tuft(s, 0.55f, 0.30f, 7, 0.7f);
    }

    /// <summary>A searchlight on a white tower. It turns, and its beam shows any place on the map.</summary>
    private static void SearchlightTower(Shape s, int f, int _)
    {
        const float hz = 0.9f * Deep;
        Pad(s, 0.92f, hz, 0xd9cfc4, 0xaea295, 73);
        Plug(s, M(0xffd873));
        s.Box(0.05f, 0.34f, -0.10f, 0.56f, 0.30f, 0.54f, 0.04f, Marble);
        s.Box(0.05f, 0.66f, -0.10f, 0.64f, 0.06f, 0.62f, 0.02f, M(0xe5484d));
        for (int i = 0; i < 4; i++)
        {
            float x = i % 2 * 2 - 1, z = i / 2 * 2 - 1;
            s.Limb(V(0.05f + x * 0.42f, 0.70f, -0.10f + z * 0.40f), V(0.05f + x * 0.24f, 1.62f, -0.10f + z * 0.22f), 0.055f, 0.05f, White);
        }
        for (int i = 0; i < 2; i++) s.Box(0.05f, 1.00f + i * 0.32f, -0.10f, 0.36f - i * 0.06f, 0.035f, 0.34f - i * 0.06f, 0.01f, Gold);
        s.Box(0.05f, 1.66f, -0.10f, 0.40f, 0.07f, 0.38f, 0.02f, M(0xe5484d));
        s.In(Turn(0, -90 + MathF.Sin(f * MathF.Tau / 8) * 55, 12) * Move(0.05f, 2.02f, -0.10f), () =>
        {
            s.Tube(V(-0.34f, 0, 0), V(0.26f, 0, 0), 0.22f, 0.36f, t => t is > 0.30f and < 0.40f or > 0.85f ? Gold : Metal(0x5d6b8e));
            s.Tube(V(0.24f, 0, 0), V(0.31f, 0, 0), 0.30f, 0.30f, Glow(0xfff6b8));
            s.Tube(V(0.32f, 0, 0), V(0.42f, 0, 0), 0.20f, 0.20f, Glow(0xffffff));
        });
        s.Box(0.05f, 0.30f, 0.45f, 0.14f, 0.24f, 0.04f, 0.02f, M(0x8a4a2c));
        Hedge(s, 0.70f, 0.55f, 0.14f, 0.20f, 0.28f, 151);
        Meadow(s, 0.94f, hz + 0.02f, 283, 7);
    }

    /// <summary>A shaft with two red doors, from which the head of the great gavel looks out.</summary>
    private static void VerdictSilo(Shape s, int f, int _)
    {
        const float hz = 0.9f * Deep;
        Pad(s, 0.92f, hz, 0xb9b4c2, 0x8c8799, 79);
        Plug(s, M(0xe5344a));
        s.Tube(V(0.05f, 0.05f, -0.05f), V(0.05f, 0.62f, -0.05f), 0.80f, 0.70f, t => { float y = t * 3; return y % 1 < 0.2f ? DarkSteelPlate : Metal(0x8593b0); });
        for (int i = 0; i < 10; i++) { (float sn, float c) = MathF.SinCos(i * MathF.Tau / 10); s.Box(0.05f + c * 0.70f, 0.64f, -0.05f + sn * 0.70f, 0.10f, 0.05f, 0.10f, 0.02f, M(i % 2 == 0 ? 0xffc23a : 0x231d2e)); }
        s.Tube(V(0.05f, 0.60f, -0.05f), V(0.05f, 0.66f, -0.05f), 0.56f, 0.56f, new Mat(0x15121c));
        float rise = MathF.Sin(f * MathF.Tau / 8) * 0.04f;
        s.In(Move(0.05f, 0.92f + rise, -0.05f), () =>
        {
            s.Tube(V(-0.44f, 0, 0), V(0.44f, 0, 0), 0.27f, 0.27f, t => t is < 0.10f or > 0.90f ? White : t is < 0.24f or > 0.76f ? Gold : MathF.Abs(t - 0.5f) < 0.10f ? M(0xe5344a) : M(0x8a4a2c));
            s.Tube(V(0, 0, 0), V(0, 0.52f, 0), 0.08f, 0.09f, t => t > 0.8f ? Gold : M(0x5e2f1c));
        });
        for (int side = -1; side <= 1; side += 2)
        {
            s.In(Turn(0, 0, -side * 62) * Move(0.05f + side * 0.72f, 0.70f, -0.05f), () => s.Box(side * -0.02f, 0.26f, 0, 0.05f, 0.30f, 0.46f, 0.02f, q => MathF.Abs(q.Z) < 0.06f || MathF.Abs(q.Y) > 0.24f ? Gold : M(0xe5344a)));
            s.Tube(V(0.05f + side * 0.62f, 0.1f, 0.62f), V(0.05f + side * 0.62f, 1.05f, 0.62f), 0.05f, 0.05f, Steel);
            s.Ball(0.05f + side * 0.62f, 1.14f, 0.62f, 0.10f, Glow((f / 2 + (side + 1) / 2) % 2 == 0 ? 0xff3a3a : 0xffb0a0));
        }
        Steam(s, 0.45f, 0.75f, 0.45f, f, 8, 0.6f, 0.14f, M(0xe9e6f2), M(0xf8f6ff), 2);
        Meadow(s, 0.94f, hz + 0.02f, 287, 7);
    }

    /// <summary>The Hall of Justice after a Page got hold of it: the same house, drowned in ink.</summary>
    private static void CorruptedHall(Shape s, int f, int v)
    {
        // Every colour of the marble hall sinks towards violet; its lights turn pink.
        s.Repaint = m => m.Kind == Kind.Glow ? Glow(f % 4 == 1 ? 0xffb0ec : 0xff6fd0) : new Mat(Blend(m.Rgb, 0x4b3a78, 0.55f), m.Kind);
        Courthouse(s, f, v);
        s.Repaint = null;
        Mat ink = new(0x2a2638, Kind.Ink);
        const float hz = 1.88f * Deep;
        float w = f * MathF.Tau / 4;
        (float X, float Z, float High, float Lean)[] arms = [(-1.55f, 0.7f, 2.3f, 0.5f), (1.60f, 0.8f, 2.1f, -0.5f), (-0.95f, -1.2f, 3.3f, -0.4f), (1.15f, -1.1f, 3.1f, 0.5f), (0.45f, 1.75f, 1.2f, 0.4f)];
        for (int i = 0; i < arms.Length; i++)
        {
            (float x, float z, float high, float lean) = arms[i];
            float sway = MathF.Sin(w + i * 1.7f) * 0.14f;
            s.Rope([V(x, 0, z), V(x - lean * 0.3f, high * 0.35f, z + 0.1f), V(x + lean * 0.2f + sway, high * 0.7f, z + 0.12f), V(x + lean + sway, high, z + 0.15f), V(x + lean * 1.5f + sway, high * 0.88f, z + 0.18f)], 0.28f, 0.07f, _ => ink);
            for (int k = 1; k < 4; k++) s.Ball(x + (k - 1.5f) * lean * 0.25f, high * (0.12f + k * 0.17f), z + 0.30f, 0.075f, Glow(0xff9fe0));
        }
        // Puddles, a drip from the roof and an eye where the clock was
        s.Egg(-0.2f, 0.10f, 1.45f, 1.35f, 0.10f, 0.42f, Metal(0x3b2f63));
        s.Egg(-1.2f, 1.62f, 0.05f, 0.62f, 0.14f, 0.50f, ink); s.Egg(1.0f, 1.62f, 0.10f, 0.55f, 0.13f, 0.45f, ink);
        for (int i = 0; i < 4; i++) s.Limb(V(-1.55f + i * 0.24f, 1.60f, 0.44f), V(-1.55f + i * 0.24f, 1.15f - Rnd(i + f) * 0.25f, 0.46f), 0.07f, 0.04f, ink);
        s.Egg(0, 1.36f, 0.86f, 0.34f, 0.28f, 0.10f, p => p.X * p.X + p.Y * p.Y < 0.10f ? new Mat(0x15121c) : p.X * p.X + p.Y * p.Y < 0.34f ? Glow(0xff6fd0) : White);
        for (int i = 0; i < 5; i++) Crystal(s, -1.7f + i * 0.86f, 0.05f, hz - 0.15f, 0.13f, 0.5f + Rnd(i * 5) * 0.4f, 18 * (i % 2 * 2 - 1), i * 50, 0x7a3fb4, 0xe0a0ff, true);
    }
}
