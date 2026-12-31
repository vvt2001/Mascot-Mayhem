using System;
using System.Numerics;
using static Shape;

/// <summary>
/// Promise, after the reference pictures in "ref images/mascots/Promise".
/// Every unit is the mascot as it is drawn there. It may carry or ride something, but its own shape stays.
/// </summary>
public static partial class Mascots
{
    private static Unit[] Promise =>
    [
        new("sapling", 1, Sapling, InCrowds),
        new("brat", 1, Brat, InCrowds),
        new("kronie", 1, Kronie),
        new("irystocrat", 1, IRyStocrat),
        new("hooman", 1, Hooman, InCrowds),
        new("irystocrat_seraph", 1, Seraph),
        new("hooman_nightmare", 1, Nightmare),
        new("sapling_lift", 1, SaplingLift),
        new("sanallite", 1, Sanallite),
        new("hooman_lookout", 1, HoomanLookout),
        new("brat_pilot", 1, BratPilot),
        new("brat_dicer", 1, BratDicer),
        new("sanallite_big", 1, BigSanallite),
        new("kronie_timekeeper", 1, KronieTimekeeper),
        new("bun", 1, Bun),
        new("sanallite_pup", 1, SanallitePup),
    ];

    private static float Frac(float x) => x - MathF.Floor(x);

    // ---- Sapling: a round sprout with two leaves ----

    private static readonly Mat Sprout = M(0xcfe487), SproutLow = M(0xe9e8a4), Leaf = M(0x3fa06c), LeafLight = M(0x7ccf8e);

    /// <summary>Its eyes are always closed; squeezed shut when it works hard.</summary>
    private static Mat SaplingSkin(Vector3 n, bool strain)
    {
        float z = MathF.Abs(n.Z);
        if (n.X > 0.2f)
        {
            if (z is > 0.20f and < 0.54f && (strain ? MathF.Abs(MathF.Abs(n.Y - 0.36f) - (z - 0.20f) * 0.55f) < 0.07f : MathF.Abs(n.Y - 0.36f - (z - 0.20f) * 0.25f) < 0.075f)) return Black;
            if (z < 0.18f && MathF.Abs(n.Y - 0.10f - z * z * 4) < 0.06f) return Black;
            if (z is > 0.48f and < 0.78f && MathF.Abs(n.Y - 0.12f) < 0.10f) return M(0xffa08e);
        }
        return n.Y > -0.40f ? Sprout : SproutLow;
    }

    /// <summary>Two leaves on a stem. raise in degrees: 0 is flat.</summary>
    private static void Leaves(Shape s, float x, float y, float raise, float size, float spin = 0) => s.In(Turn(0, spin, 0) * Move(x, y, 0), () =>
    {
        s.Limb(V(0, -0.20f * size, 0), V(0, 0.04f, 0), 0.07f * size, 0.06f * size, Leaf);
        for (int side = -1; side <= 1; side += 2)
            s.In(Turn(-side * raise, 0, 0), () => s.Egg(0, 0.02f, side * 0.42f * size, 0.24f * size, 0.07f * size, 0.44f * size, n => MathF.Abs(n.X) < 0.16f || MathF.Abs(MathF.Abs(n.X) - 0.5f) < 0.10f && Frac(n.Z * 1.5f) < 0.3f ? LeafLight : Leaf));
    });

    /// <summary>It has no legs, so it hops.</summary>
    private static void Sapling(Shape s, Pose p, int _)
    {
        bool air = p.Step is 1 or 3;
        float squash = p.Step is 0 or 2 ? 0.93f : p.Windup ? 0.90f : p.Breath ? 0.97f : 1, high = 0.48f * squash;
        s.In(Turn(0, 0, p.Windup ? 10 : p.Fire ? -12 : air ? 5 : 0) * Move(p.Fire ? 0.20f : p.Windup ? -0.06f : 0, high + 0.02f + (air ? 0.20f : p.Fire ? 0.12f : 0), 0), () =>
        {
            s.Egg(0, 0, 0, 0.52f / squash, high, 0.58f / squash, n => SaplingSkin(n, p.Windup || p.Fire));
            Leaves(s, -0.02f, high + 0.05f, p.Fire ? 34 : p.Windup ? 44 : air ? 2 : p.Step >= 0 ? 30 : p.Breath ? 24 : 18, 1);
        });
        if (p.Fire) { s.Gem(0.90f, 0.50f, 0, 0.17f, 0.17f, 0.17f, _ => Glow(0xf4ffc0)); s.Gem(1.02f, 0.76f, 0.22f, 0.09f, 0.09f, 0.09f, _ => Glow(0x9ff0a0)); }
        s.Muzzle = V(0.8f, 0.6f, 0);
    }

    /// <summary>A big one whose leaves turn fast enough to fly. The passengers sit in the basket.</summary>
    private static void SaplingLift(Shape s, Pose p, int _)
    {
        Mat wicker = M(0xb98a52), weave = M(0x94683a);
        s.In(Turn(p.Swing * 2, 0, p.Step >= 0 ? -5 : 0) * Move(0, 0.06f + p.Bob * 0.6f, 0), () =>
        {
            s.Box(0, 0.26f, 0, 0.50f, 0.24f, 0.44f, 0.08f, l => l.Y > 0.15f ? Gold : l.Y < -0.18f ? weave : Frac(l.Y * 5) < 0.5f == Frac((l.X + l.Z) * 3.5f) < 0.5f ? weave : wicker);
            for (int fx = -1; fx <= 1; fx += 2)
                for (int side = -1; side <= 1; side += 2)
                    s.Limb(V(fx * 0.44f, 0.46f, side * 0.40f), V(fx * 0.50f, 1.00f, side * 0.52f), 0.03f, 0.03f, M(0xe9dcc0));
            s.In(Size(1.42f) * Move(0, 1.32f, 0), () =>
            {
                s.Egg(0, 0, 0, 0.52f, 0.48f, 0.58f, n => SaplingSkin(n, false));
                Leaves(s, 0, 0.55f, 3, 1.18f, p.Step >= 0 ? p.Step * 45 + 20 : p.Breath ? 65 : 20);
            });
        });
        s.Muzzle = V(0.9f, 1.2f, 0);
    }

    // ---- Brat: a red mouse, mint from the back like a flame ----

    private static readonly Mat Red = M(0xe0383c), RedDark = M(0xa82430), Mint = M(0x8fe3d6), Pink = M(0xffbcb4);

    private static Mat BratSkin(Vector3 n)
    {
        float flame = -0.18f + MathF.Abs(Frac(n.Y * 1.7f + 0.2f) - 0.5f) * 0.72f;
        if (n.X < flame - 0.10f) return Mint;
        if (n.X < flame) return M(0xffd9c8);
        float x = n.X - 0.36f, y = n.Y - 0.16f;
        if (MathF.Abs(n.Z) > 0.5f && MathF.Abs(x) < 0.21f && MathF.Abs(y) < 0.21f && MathF.Abs(MathF.Abs(x) - MathF.Abs(y)) < 0.10f) return M(0xffd84a);
        return n.Y < -0.62f ? RedDark : Red;
    }

    /// <summary>Body, face, ears and tail around the origin, looking along X.</summary>
    private static void BratBody(Shape s, Pose p, float earBack, bool bite)
    {
        s.Blend(0.10f, () => { s.Egg(0, 0, 0, 0.58f, 0.49f, 0.51f, BratSkin); s.Egg(0.47f, -0.06f, 0, 0.27f, 0.21f, 0.24f, Red); });
        s.Ball(0.73f, -0.02f, 0, 0.075f, M(0x7a1420));
        if (bite)
        {
            // Wide open, with the two front teeth of a mouse
            s.Egg(0.52f, -0.27f, 0, 0.19f, 0.16f, 0.18f, M(0x5a1020));
            s.In(Turn(0, 0, -24) * Move(0.40f, -0.40f, 0), () => s.Egg(0.10f, 0, 0, 0.23f, 0.08f, 0.17f, Red));
            for (int side = -1; side <= 1; side += 2) s.Box(0.69f, -0.21f, side * 0.055f, 0.035f, 0.095f, 0.05f, 0.015f, White);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            s.Egg(0.47f, 0.16f, side * 0.24f, 0.08f, 0.115f, 0.085f, Black);
            s.Ball(0.535f, 0.21f, side * 0.235f, 0.034f, White);
            s.In(Turn(-side * 16, side * 22, earBack) * Move(-0.06f, 0.36f, side * 0.34f), () =>
            {
                s.Egg(0, 0.24f, 0, 0.09f, 0.33f, 0.30f, Red);
                s.Egg(0.055f, 0.23f, 0, 0.06f, 0.24f, 0.21f, Pink);
            });
        }
        // Tail with a mint bow
        float w = p.Swing * 0.10f;
        s.Rope([V(-0.52f, -0.06f, 0), V(-0.80f, 0.02f, w), V(-0.92f, 0.30f, w * 1.6f), V(-0.84f, 0.56f, w * 1.8f)], 0.06f, 0.04f, _ => RedDark);
        for (int side = -1; side <= 1; side += 2) s.Tube(V(-0.90f, 0.30f, w * 1.6f), V(-0.93f, 0.38f, w * 1.6f + side * 0.24f), 0.03f, 0.13f, Mint);
        s.Ball(-0.90f, 0.31f, w * 1.6f, 0.075f, M(0x54b8ac));
    }

    /// <summary>Four small paws under the body, red in front and mint behind. spread: 1 when it leaps.</summary>
    private static void BratPaws(Shape s, float swing, float spread)
    {
        for (int fx = -1; fx <= 1; fx += 2)
            for (int side = -1; side <= 1; side += 2)
            {
                float x = fx * (0.24f + spread * 0.20f) + swing * fx * 0.16f, y = -0.45f + spread * 0.12f;
                s.Limb(V(fx * 0.24f, -0.30f, side * 0.23f), V(x, y, side * 0.26f), 0.11f, 0.09f, fx > 0 ? Red : Mint);
                s.Egg(x + 0.04f, y - 0.04f, side * 0.26f, 0.12f, 0.075f, 0.10f, fx > 0 ? RedDark : M(0x54b8ac));
            }
    }

    /// <summary>Runs on its four paws, leaps and bites.</summary>
    private static void Brat(Shape s, Pose p, int _)
    {
        float leap = p.Fire ? 1 : p.Step is 1 or 3 ? 0.6f : 0;
        s.In(Turn(0, 0, p.Windup ? -14 : p.Fire ? 20 : p.Step >= 0 ? p.Swing * 5 : 4) * Move(p.Windup ? -0.16f : p.Fire ? 0.34f : 0, 0.57f + leap * 0.16f + p.Bob * 0.6f - (p.Windup ? 0.05f : 0), 0), () =>
        {
            BratBody(s, p, p.Fire || p.Windup ? 34 : p.Step >= 0 ? 26 : 6, p.Fire);
            BratPaws(s, p.Swing, leap);
        });
        s.Muzzle = V(1.0f, 0.6f, 0);
    }

    private static void Goggles(Shape s)
    {
        s.Ring(V(0.10f, 0.26f, 0), V(0.62f, 0.78f, 0), 0.44f, 0.045f, M(0x4a3440));
        for (int side = -1; side <= 1; side += 2) s.In(Turn(0, 0, 55) * Move(0.33f, 0.42f, side * 0.15f), () => { s.Ball(0, 0, 0, 0.12f, Gold); s.Ball(0.05f, 0, 0, 0.095f, Glow(0xc8f6ff)); });
    }

    /// <summary>Flies a light propeller plane whose wings curve forward like a crescent, and throws the dice from their tips.</summary>
    private static void BratDicer(Shape s, Pose p, int _)
    {
        Mat body = M(0xf0ac3c), bright = M(0xffde80);
        s.In(Turn(p.Swing * 6, 0, p.Windup ? 8 : 2) * Move(p.Fire ? -0.06f : 0, 0.32f + p.Bob * 0.7f, 0), () =>
        {
            s.Limb(V(-0.92f, 0.32f, 0), V(0.42f, 0.24f, 0), 0.11f, 0.36f, t => Frac(t * 3.2f + 0.1f) < 0.22f ? bright : body);
            s.Tube(V(0.60f, 0.24f, 0), V(0.80f, 0.24f, 0), 0.33f, 0.27f, DarkSteel);
            s.Ring(V(-0.08f, 0.44f, 0), V(0.06f, 1, 0), 0.48f, 0.08f, bright);   // edge of the open cockpit
            // Propeller
            s.In(Turn(p.Step >= 0 ? p.Step * 45 + 20 : p.Breath ? 65 : p.Fire ? 110 : 20, 0, 0) * Move(0.88f, 0.24f, 0), () => s.Box(0, 0, 0, 0.025f, 0.48f, 0.075f, 0.02f, l => MathF.Abs(l.Y) > 0.36f ? Red : White));
            s.Egg(0.90f, 0.24f, 0, 0.14f, 0.12f, 0.12f, Red);
            for (int side = -1; side <= 1; side += 2)
            {
                s.In(Turn(-side * 4, side * -8, 0) * Move(0.04f, 0.16f, side * 0.26f), () => s.Box(0, 0, side * 0.32f, 0.23f, 0.045f, 0.34f, 0.03f, l => l.X > 0.15f ? bright : body));
                s.In(Turn(-side * 8, side * 38, 0) * Move(0.10f, 0.19f, side * 0.80f), () => s.Box(0, 0, side * 0.22f, 0.17f, 0.045f, 0.26f, 0.03f, l => l.X > 0.09f ? bright : l.Z * side > 0.08f ? Red : body));
                float gone = p.Fire ? 0.40f : 0;
                s.In(Turn(p.Fire ? 30 : 0, p.Fire ? 40 : side * 10, p.Fire ? 25 : 0) * Move(0.34f + gone, 0.24f, side * 1.06f), () => Dice(s, 0.15f));
                s.In(Turn(-side * 10, side * -20, 0) * Move(-0.84f, 0.36f, side * 0.08f), () => s.Box(0, 0, side * 0.20f, 0.12f, 0.035f, 0.22f, 0.02f, l => l.Z * side > 0.10f ? Red : body));
            }
            s.Tube(V(-0.78f, 0.40f, 0), V(-1.00f, 0.80f, 0), 0.15f, 0.07f, t => t > 0.6f ? Red : body);
            s.In(Size(0.92f) * Move(-0.06f, 0.78f, 0), () => { BratBody(s, p, 34, false); Goggles(s); });
        });
        s.Muzzle = V(0.9f, 0.6f, 0);
    }

    /// <summary>The same mouse at the controls of a small fighter.</summary>
    private static void BratPilot(Shape s, Pose p, int _)
    {
        Mat hull = Metal(0xe9edf8);
        float burn = p.Step >= 0 ? (p.Step % 2 == 0 ? 0.62f : 0.46f) : p.Breath ? 0.34f : 0.26f;
        s.In(Turn(p.Swing * 4, 0, p.Windup ? 6 : 2) * Move(p.Fire ? -0.08f : 0, 0.34f + p.Bob * 0.6f, 0), () =>
        {
            s.Limb(V(-0.98f, 0.26f, 0), V(0.62f, 0.22f, 0), 0.22f, 0.36f, t => t < 0.16f ? DarkSteel : t < 0.44f ? Mint : hull);
            s.Tube(V(0.90f, 0.22f, 0), V(1.22f, 0.20f, 0), 0.25f, 0.09f, t => t < 0.25f ? Gold : Red);
            s.Ring(V(-0.06f, 0.44f, 0), V(0.06f, 1, 0), 0.52f, 0.085f, Gold);   // edge of the open cockpit
            for (int side = -1; side <= 1; side += 2)
            {
                s.In(Turn(-side * 5, side * -22, 0) * Move(-0.10f, 0.20f, side * 0.30f), () => s.Box(0, 0, side * 0.52f, 0.28f, 0.05f, 0.54f, 0.03f, l =>
                {
                    float x = l.X + 0.02f, z = l.Z - side * 0.14f;
                    if (MathF.Abs(x) < 0.17f && MathF.Abs(z) < 0.17f && MathF.Abs(MathF.Abs(x) - MathF.Abs(z)) < 0.06f) return M(0xffd84a);
                    return l.X > 0.20f ? White : l.Z * side > 0.36f ? Mint : Red;
                }));
                float gone = p.Fire ? 0.36f : 0;
                s.Limb(V(-0.24f, 0.06f, side * 0.80f), V(0.16f, 0.06f, side * 0.80f), 0.11f, 0.11f, DarkSteel);
                s.Limb(V(0.02f + gone, 0.06f, side * 0.80f), V(0.42f + gone, 0.06f, side * 0.80f), 0.08f, 0.03f, t => t > 0.55f ? Red : White);
                if (p.Fire) s.Gem(0.18f, 0.06f, side * 0.80f, 0.20f, 0.12f, 0.12f, _ => Glow(0xffe27a));
                s.Tube(V(-0.78f, 0.34f, side * 0.12f), V(-1.04f, 0.76f, side * 0.34f), 0.14f, 0.05f, t => t > 0.6f ? Gold : Red);
            }
            s.Limb(V(-1.18f, 0.26f, 0), V(-1.22f - burn, 0.24f, 0), 0.18f, 0.03f, t => Glow(t < 0.3f ? 0xf2fffb : 0x5fe8d2));
            s.In(Size(0.92f) * Move(-0.06f, 0.78f, 0), () => { BratBody(s, p, 26, false); Goggles(s); });
        });
        s.Muzzle = V(1.2f, 0.5f, 0);
    }

    private static void Dice(Shape s, float r) => s.Box(0, 0, 0, r, r, r, r * 0.2f, l =>
    {
        Vector3 a = Vector3.Abs(l) / r;
        (float u, float v) = a.X > a.Y && a.X > a.Z ? (a.Y, a.Z) : a.Y > a.Z ? (a.X, a.Z) : (a.X, a.Y);
        return u * u + v * v < 0.10f ? M(0xe0383c) : White;
    });

    // ---- Kronie: a clock with a top hat ----

    private static readonly Mat Case = M(0xaed3ff), CaseDark = M(0x7ba4e0), HatBlack = Ink(0x25222f), Ribbon = M(0x5fb0ff), Sole = M(0x64779a);

    /// <summary>Clock face on a surface that looks along X; hands as turns of a circle.</summary>
    private static Mat? Dial(float y, float z, float hour, float minute, bool lit)
    {
        float r = MathF.Sqrt(y * y + z * z);
        if (r > 0.86f) return null;
        bool Hand(float turn, float length, float width)
        {
            (float sn, float c) = MathF.SinCos(turn * MathF.Tau);
            float along = y * c - z * sn, across = MathF.Abs(z * c + y * sn);
            return along > 0 && along < length && across < width;
        }
        if (r < 0.13f || Hand(hour, 0.50f, 0.085f) || Hand(minute, 0.72f, 0.075f)) return lit ? Glow(0x2f7bff) : new Mat(0x15121c);
        return lit ? Glow(0xe8f6ff) : White;
    }

    /// <summary>Case, bells, hat, arms and feet around the middle of the dial. arms in degrees.</summary>
    private static void KronieBody(Shape s, Pose p, float r, bool lit, float arms, bool walks, Mat ribbon)
    {
        float hour = lit ? 0 : 0.22f + Math.Max(0, p.Step) * 0.02f, minute = lit ? 0 : 0.95f + Math.Max(0, p.Step) * 0.25f;
        s.Egg(0, 0, 0, r * 0.72f, r, r, n => n.X > 0.3f && Dial(n.Y, n.Z, hour, minute, lit) is { } face ? face : Case);
        s.Ring(V(r * 0.36f, 0, 0), Vector3.UnitX, r * 0.88f, r * 0.09f, Case);
        for (int side = -1; side <= 1; side += 2)
        {
            s.Egg(0, r * 0.80f, side * r * 0.70f, r * 0.20f, r * 0.28f, r * 0.28f, Case);
            s.In(Turn(-side * arms, 0, 0) * Move(0, -r * 0.06f, side * r * 0.90f), () => s.Egg(r * 0.10f, -r * 0.10f, side * r * 0.12f, r * 0.20f, r * 0.32f, r * 0.17f, Case));
            float step = walks ? p.Swing * side : 0, lift = walks && p.Step >= 0 ? MathF.Max(0, step) * r * 0.16f : 0;
            s.Egg(r * 0.18f + step * r * 0.24f, -r * 0.94f + lift, side * r * 0.42f, r * 0.28f, r * 0.24f, r * 0.26f, n => n.X > 0.45f ? Sole : Case);
        }
        s.In(Turn(12, 0, 6) * Move(-r * 0.02f, r * 0.93f, -r * 0.10f), () =>
        {
            s.Tube(V(0, 0, 0), V(0, r * 0.09f, 0), r * 0.62f, r * 0.62f, HatBlack);
            s.Tube(V(0, r * 0.08f, 0), V(0, r * 0.76f, 0), r * 0.39f, r * 0.45f, t => t < 0.30f ? ribbon : HatBlack);
        });
    }

    /// <summary>Walks on its own two feet. At twelve sharp the dial shoots.</summary>
    private static void Kronie(Shape s, Pose p, int _)
    {
        bool lit = p.Windup || p.Fire;
        const float r = 0.76f;
        s.In(Turn(p.Step >= 0 ? p.Swing * 7 : 0, 0, p.Windup ? 10 : p.Fire ? 14 : 4) * Move(p.Fire ? -0.14f : 0, r * 1.18f + p.Bob * 0.8f, 0), () =>
        {
            KronieBody(s, p, r, lit, p.Fire ? 95 : p.Windup ? 60 : p.Swing * 14 + 8, true, Ribbon);
            if (p.Fire) { s.Ball(0.92f, 0, 0, 0.25f, Glow(0x7fc4ff)); s.Ball(1.06f, 0.02f, 0, 0.15f, Glow(0xffffff)); }
            else if (p.Windup) s.Ball(0.62f, 0, 0, 0.15f, Glow(0x7fc4ff));
        });
        s.Muzzle = V(1.0f, 0.95f, 0);
    }

    /// <summary>A big one on a flying cog.</summary>
    private static void KronieTimekeeper(Shape s, Pose p, int _)
    {
        bool lit = p.Windup || p.Fire;
        const float r = 0.80f;
        s.In(Turn(p.Swing * 2, 0, p.Step >= 0 ? -3 : 0) * Move(0, 0.30f + p.Bob * 0.7f, 0), () =>
        {
            s.Tube(V(0, 0, 0), V(0, 0.15f, 0), 0.92f, 0.92f, t => t > 0.6f ? Gold : M(0xb98a35));
            for (int i = 0; i < 10; i++)
                s.In(Turn(0, i * 36 + Math.Max(0, p.Step) * 9, 0) * Move(0, 0.075f, 0), () => s.Box(1.00f, 0, 0, 0.13f, 0.075f, 0.13f, 0.02f, l => l.Y > 0.03f ? Gold : M(0xb98a35)));
            s.Ring(V(0, 0.16f, 0), Vector3.UnitY, 0.76f, 0.05f, Glow(lit ? 0xffffff : 0x7fc4ff));
            s.Tube(V(0, -0.02f, 0), V(0, p.Step % 2 == 0 || p.Breath ? -0.24f : -0.18f, 0), 0.52f, 0.20f, t => Glow(t < 0.4f ? 0xd8f0ff : 0x7fc4ff));
            s.In(Turn(0, 0, 4) * Move(0, 0.14f + r * 1.18f, 0), () =>
            {
                KronieBody(s, p, r, lit, p.Fire ? 105 : p.Windup ? 80 : 14 + p.Swing * 6, false, Gold);
                if (p.Fire) { s.Ball(1.02f, 0, 0, 0.25f, Glow(0x7fc4ff)); s.Ball(1.16f, 0.02f, 0, 0.15f, Glow(0xffffff)); }
            });
        });
        s.Muzzle = V(1.2f, 1.4f, 0);
    }
}
