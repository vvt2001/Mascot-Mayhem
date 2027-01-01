using System;
using System.Collections.Generic;
using System.Numerics;
using static Shape;

/// <summary>One animation frame. Step runs 0 to 3 while moving or hovering, -1 otherwise.</summary>
public readonly record struct Pose(int Step, bool Breath, bool Windup, bool Fire)
{
    /// <summary>-1 to 1, for legs and wings.</summary>
    public float Swing => Step < 0 ? 0 : MathF.Sin((Step + 0.5f) * MathF.PI / 2) * 1.2f;
    public float Bob => Step < 0 ? (Breath ? 0.03f : 0) : Step % 2 == 0 ? 0.09f : 0;
}

/// <summary>The models, drawn after the reference sheets in "ref images/mascots".</summary>
public static partial class Mascots
{
    /// <summary>Size: below 1 for the ones that walk in crowds. Their pictures are much wider than their feet, so at full size they hide each other.</summary>
    public sealed record Unit(string Id, int Variants, Action<Shape, Pose, int> Build, float Size = 1);

    private const float InCrowds = 0.8f;

    public static readonly Unit[] All =
    [
        new("novelite", 1, Novelite, InCrowds),
        new("ruffian", 2, Ruffian, InCrowds),
        new("pebble", 1, Pebble, InCrowds),
        new("novelknight", 1, Novelknight),
        new("jailbird", 1, Jailbird),
        new("page", 1, Page),
        new("novelite_balloon", 1, NoveliteBalloon),
        new("pebble_spike", 1, PebbleSpike),
        new("jailbird_chick", 1, JailbirdChick),
        new("jailbird_warden", 1, JailbirdWarden),
        new("jailbird_storm", 1, JailbirdStorm),
        new("bookwyrm", 1, Bookwyrm),
        new("otomo_worker", 1, (s, p, _) => Otomo(s, p, Job.Worker), InCrowds),
        new("otomo_marine", 1, (s, p, _) => Otomo(s, p, Job.Marine), InCrowds),
        new("otomo_hellbat", 1, (s, p, _) => Otomo(s, p, Job.Hellbat), InCrowds),
        new("otomo_medic", 1, (s, p, _) => Otomo(s, p, Job.Medic), InCrowds),
        new("otomo_ghost", 1, (s, p, _) => Otomo(s, p, Job.Ghost), InCrowds),
        new("grem", 1, Grem),
        new("rosarian", 1, (s, p, _) => Rosarian(s, p, false)),
        new("chattini_wraith", 1, ChattiniWraith),
        new("chattini_vessel", 1, ChattiniVessel),
        new("chattini_porter", 1, ChattiniPorter),
        new("grem_mech", 1, GremMech),
        new("chattini_dropship", 1, ChattiniDropship),
        new("chattini_valkyrie", 1, ChattiniValkyrie),
        new("chattini_cruiser", 1, ChattiniCruiser),
        new("living_page", 1, LivingPage),
        new("otomo_corrupt", 1, (s, p, _) => Otomo(s, p, Job.Corrupt), InCrowds),
        new("grem_mine", 1, GremMine),
        new("ancient_arm", 1, AncientTentacle, 1.5f),
        new("rosarian_siege", 1, RosarianSiege),
        new("verdict", 1, Verdict),
        .. Promise,
    ];

    private static Vector3 V(float x, float y, float z) => new(x, y, z);
    private static Mat M(int rgb) => new(rgb);
    private static Mat Glow(int rgb) => new(rgb, Kind.Glow);
    private static Mat Ink(int rgb) => new(rgb, Kind.Ink);
    private static Mat Metal(int rgb) => new(rgb, Kind.Metal);
    private static readonly Mat White = M(0xfdfbf6), Black = M(0x1c1a26), Gold = M(0xf7c95c), Steel = Metal(0x8f9bb3), DarkSteel = Metal(0x4a5268);

    // ================ Advent ================

    private static void Novelite(Shape s, Pose p, int _)
    {
        Mat ink = Ink(0x2c2838), leaf = Ink(0x3a3350);
        float up = p.Fire ? 0.05f : p.Bob * 1.6f, lean = p.Windup ? 12 : p.Fire ? -22 : 0;
        s.In(Move(0, -1.05f, 0) * Turn(0, 0, 18 + lean) * Move(p.Fire ? 0.15f : 0, 1.05f + up, 0), () =>
        {
            s.Egg(0, 1.05f, 0, 0.55f, 0.55f, 0.55f, n =>
            {
                float side = n.Z / 0.78f, high = (n.Y - 0.02f) / 0.46f;
                if (n.X < 0.2f || MathF.Abs(high) > 1 - side * side) return ink;
                return n.Z * n.Z + (n.Y - 0.02f) * (n.Y - 0.02f) < 0.10f ? new Mat(0x08070c) : Glow(0xffffff);
            });
            // The scalloped rim: one ring of beads around the face, one over the top and back
            for (int i = 0; i < 16; i++)
            {
                (float sn, float c) = MathF.SinCos(i * MathF.Tau / 16);
                s.Ball(0.08f, 1.05f + c * 0.55f, sn * 0.55f, 0.12f, ink);
            }
        });
        for (int side = -1; side <= 1; side += 2)
        {
            float flap = p.Swing * 0.07f * side;
            s.Blend(0.08f, () => s.Rope([V(0.05f, 0.22f, 0), V(0.12f, 0.40f, side * 0.38f), V(0.12f, 0.58f + flap, side * 0.74f), V(0.10f, 0.54f + flap, side * 0.98f)], 0.20f, 0.07f, _ => leaf));
            s.Rope([V(0.10f, 0.54f + flap, side * 0.98f), V(0.10f, 0.36f + flap, side * 1.02f), V(0.10f, 0.33f + flap, side * 0.86f)], 0.055f, 0.045f, _ => leaf);
            s.Rope([V(0.28f, 0.22f, side * 0.06f), V(0.28f, 0.45f, side * 0.38f), V(0.20f, 0.68f + flap, side * 0.74f)], 0.03f, 0.03f, _ => Glow(0xe9e4f5));
            s.Rope([V(0.1f, 0.16f, 0), V(0.22f, 0.20f - flap, side * 0.42f), V(0.22f, 0.27f - flap, side * 0.66f)], 0.13f, 0.04f, _ => leaf);
            s.Rope([V(0, 0.16f, 0), V(-0.30f, 0.20f + flap, side * 0.32f), V(-0.42f, 0.32f + flap, side * 0.5f)], 0.13f, 0.04f, _ => leaf);
        }
        s.Tube(V(0, 0, 0), V(0, 0.2f, 0), 0.24f, 0.08f, leaf);
        s.Muzzle = V(0.6f, 1.05f, 0);
    }

    private static void Ruffian(Shape s, Pose p, int variant)
    {
        bool blue = variant == 0;
        Mat fur = M(0xf6e7cc), cloth = blue ? M(0x3f6be0) : M(0xf062a6);
        Legs(s, p, fur, fur, 0.27f, -0.33f, 0.19f, 0.135f, 0.34f);
        s.In(Move(p.Windup ? -0.12f : p.Fire ? 0.22f : 0, p.Bob + (p.Fire ? 0.08f : 0), 0), () =>
        {
            s.Egg(-0.08f, 0.52f, 0, 0.46f, 0.31f, 0.31f, fur);
            s.In(Turn(0, 0, p.Windup ? 14 : p.Fire ? -16 : 0) * Move(0.34f, 0.92f, 0), () => RuffianHead(s, blue, p.Fire));
            // Bandana
            s.Ring(V(0.20f, 0.66f, 0), V(0.5f, 1, 0), 0.25f, 0.075f, cloth);
            s.Tube(V(0.42f, 0.66f, 0), V(0.46f, 0.36f, 0), 0.17f, 0.02f, cloth);
            // Tail: feathery on the blue one, a curl on the pink one.
            if (blue) for (int i = 0; i < 3; i++) s.Tube(V(-0.46f, 0.62f, 0), V(-0.78f - i * 0.04f, 0.98f - i * 0.17f, p.Swing * 0.1f), 0.09f, 0.02f, White);
            else s.Rope([V(-0.46f, 0.62f, 0), V(-0.62f, 0.80f, p.Swing * 0.08f), V(-0.50f, 0.94f, p.Swing * 0.12f)], 0.10f, 0.09f, _ => fur);
        });
        s.Muzzle = V(0.8f, 0.8f, 0);
    }

    /// <summary>Looks along X. The origin is the middle of the head.</summary>
    internal static void RuffianHead(Shape s, bool blue, bool bite)
    {
        Mat fur = M(0xf6e7cc), hair = blue ? M(0x5f8df2) : M(0xff8cc0), ear = blue ? M(0xe2cda8) : fur;
        s.Blend(0.08f, () => { s.Egg(0, 0, 0, 0.41f, 0.38f, 0.43f, fur); s.Egg(0.27f, -0.12f, 0, 0.20f, 0.17f, 0.23f, fur); });
        s.Ball(0.48f, -0.04f, 0, 0.065f, Black);
        if (bite) s.Egg(0.40f, -0.22f, 0, 0.09f, 0.07f, 0.12f, M(0xc83c50));
        for (int side = -1; side <= 1; side += 2)
        {
            if (blue)
            {
                s.Egg(0.36f, 0.07f, side * 0.18f, 0.06f, 0.09f, 0.07f, Black);
                s.In(Turn(side * 25, 0, 0) * Move(-0.02f, 0.10f, side * 0.42f), () => s.Egg(0, -0.08f, 0, 0.17f, 0.26f, 0.09f, ear));   // floppy
            }
            else
            {
                s.Box(0.385f, 0.07f, side * 0.17f, 0.05f, 0.095f, 0.145f, 0.03f, l => l.Y + l.Z * side * 0.4f > 0.055f ? White : Black);   // sunglasses
                s.Tube(V(-0.04f, 0.26f, side * 0.25f), V(-0.04f, 0.56f, side * 0.35f), 0.15f, 0.02f, t => t > 0.62f ? hair : fur);   // pointed
                s.Ball(0.45f, -0.18f, side * 0.10f, 0.035f, White);
            }
        }
        if (!blue) s.Box(0.40f, 0.09f, 0, 0.04f, 0.03f, 0.10f, 0.01f, Black);
        // Mohawk
        for (int i = 0; i < 5; i++)
        {
            float a = (0.35f - i * 0.33f) * 1.2f;
            Vector3 root = V(MathF.Sin(a) * 0.30f, MathF.Cos(a) * 0.30f, 0), tip = V(MathF.Sin(a - 0.15f) * (0.72f - MathF.Abs(i - 1.6f) * 0.06f), MathF.Cos(a - 0.15f) * (0.74f - MathF.Abs(i - 1.6f) * 0.06f), 0);
            s.Tube(root, tip, 0.16f, 0.02f, hair);
        }
        if (blue) { s.Box(0.16f, 0.27f, 0.27f, 0.10f, 0.03f, 0.03f, 0.01f, hair); s.Box(0.16f, 0.27f, 0.27f, 0.03f, 0.03f, 0.10f, 0.01f, hair); }
    }

    private static void Legs(Shape s, Pose p, Mat leg, Mat paw, float front, float back, float wide, float r, float high)
    {
        for (int i = 0; i < 4; i++)
        {
            float side = i % 2 == 0 ? 1 : -1, x = i < 2 ? front : back, step = p.Swing * (i is 0 or 3 ? 1 : -1);
            float dx = step * 0.15f, lift = p.Step >= 0 ? MathF.Max(0, step) * 0.09f : 0;
            s.Limb(V(x, high, side * wide), V(x + dx, r + lift, side * wide), r, r, leg);
            s.Egg(x + dx + 0.05f, r * 0.75f + lift, side * wide, r * 1.25f, r * 0.8f, r * 1.05f, paw);
        }
    }

    private static void Pebble(Shape s, Pose p, int _)
    {
        Mat stone = M(0xbcaed0), shade = M(0xa294bb);
        // It has no legs, so it moves and spits by squashing.
        float squash = p.Windup ? 0.82f : p.Fire ? 1.10f : p.Step >= 0 ? 1 + (p.Step % 2 == 0 ? 0.09f : -0.09f) : p.Breath ? 1.03f : 1;
        float wide = 1 / MathF.Sqrt(squash), hop = p.Step is 0 or 2 ? 0.14f : 0;
        s.In(Move(0, hop, 0), () =>
        {
            s.Dome(0, 0.02f, 0, 0.78f * wide, 0.92f * squash, 0.82f * wide, n => n.Y < 0.16f ? shade : stone);
            float hx = 0.78f * wide, hy = 0.92f * squash;
            for (int side = -1; side <= 1; side += 2)
            {
                s.Egg(hx * 0.86f, hy * 0.42f, side * 0.28f, 0.10f, 0.15f, 0.14f, n => n.X > 0 && (n.Z + side * 0.25f) * (n.Z + side * 0.25f) + (n.Y + 0.15f) * (n.Y + 0.15f) < 0.36f ? Black : White);
                s.Egg(hx * 0.83f, hy * 0.22f, side * 0.44f, 0.07f, 0.07f, 0.11f, M(0xffb0b8));
            }
            s.Egg(hx * 0.97f, hy * 0.22f, 0, 0.04f, 0.045f, 0.06f, Black);
            // Forehead gem, in the colours of the reference
            s.In(Turn(0, 0, 38) * Move(hx * 0.66f, hy * 0.80f, 0), () => s.Gem(0, 0, 0, 0.13f, 0.30f, 0.19f, n =>
                Glow(p.Windup || p.Fire ? (n.Y > 0.1f ? 0xffffff : 0xffb8ff) : n.Y > 0.30f ? (n.Z > 0 ? 0xb9ecff : 0xffc4ea) : n.Y > -0.15f ? 0x6a5cff : 0xff5fd0)));
            // Spines along the back: this one shoots like a hydralisk
            (float X, float Y, float Z, float Size, int Color)[] spines = [(-0.18f, 0.86f, 0, 0.36f, 0x8f7bff), (-0.52f, 0.64f, 0.18f, 0.30f, 0xff7fd8), (-0.50f, 0.62f, -0.26f, 0.27f, 0x7fd4ff)];
            foreach ((float x, float y, float z, float size, int color) in spines)
                s.In(Turn(z * 60, 0, 28) * Move(x * wide, y * squash, z * wide), () => s.Gem(0, 0.08f, 0, size * 0.42f, size, size * 0.42f, n => n.Z + n.X > 0.1f ? M(color) : M(color - 0x202020)));
        });
        s.Muzzle = V(0.75f, 0.95f, 0);
    }

    private static void Novelknight(Shape s, Pose p, int _)
    {
        Mat iron = Metal(0xa3a1ab), visor = Metal(0x655b72), ink = Ink(0x2a2536), cloak = M(0x6a4b9a), blade = M(0x2f6be0), bladeLight = M(0x6ea4ff);
        for (int side = -1; side <= 1; side += 2)
        {
            float step = p.Swing * side;
            s.Limb(V(0, 0.75f, side * 0.26f), V(step * 0.30f, 0.12f + MathF.Max(0, step) * 0.12f, side * 0.28f), 0.18f, 0.09f, ink);
            s.Egg(step * 0.30f + 0.08f, 0.09f + MathF.Max(0, step) * 0.12f, side * 0.28f, 0.19f, 0.09f, 0.12f, ink);
        }
        float lean = p.Windup ? 10 : p.Fire ? -14 : 0;
        s.In(Turn(0, 0, lean) * Move(0, p.Bob, 0), () =>
        {
            // Cloak with a dripping hem
            s.Tube(V(0, 1.42f, 0), V(-0.05f, 0.62f, 0), 0.46f, 0.86f, t => t > 0.72f ? ink : t > 0.42f ? M(0x4a3476) : cloak);
            for (int i = 0; i < 12; i++)
            {
                (float sn, float c) = MathF.SinCos(i * MathF.Tau / 12);
                float len = 0.16f + (i * 7 % 5) * 0.05f;
                s.Limb(V(-0.05f + c * 0.78f, 0.64f, sn * 0.78f), V(-0.05f + c * 0.80f, 0.64f - len, sn * 0.80f), 0.085f, 0.035f, ink);
            }
            for (int side = -1; side <= 1; side += 2) s.Rope([V(0, 1.30f, side * 0.40f), V(0, 1.28f, side * 0.80f), V(0.02f, 1.08f, side * 0.98f)], 0.13f, 0.05f, _ => cloak);
            s.Ring(V(0, 1.42f, 0), Vector3.UnitY, 0.52f, 0.10f, iron);

            s.In(Move(0.04f, 2.20f, 0), () =>
            {
                const float r = 0.86f;
                s.Egg(0, 0, 0, r, r, r, n =>
                {
                    bool open = n.X > 0.40f && n.Y > -0.62f && n.Y < 0.72f;
                    if (!open) return iron;
                    float zigzag = MathF.Abs((n.Z * 2.6f + 10.5f) % 1 - 0.5f);
                    if (n.Y > 0.24f + zigzag * 0.34f)
                        return MathF.Abs(n.Z) is > 0.24f and < 0.62f && MathF.Abs(n.Y - 0.50f + MathF.Abs(n.Z) * 0.22f) < 0.075f ? new Mat(0x15121c) : visor;
                    if (n.Y < -0.42f - zigzag * 0.2f) return iron;
                    return new Mat(0x15121c);
                });
                s.Ring(V(r * 0.93f, -0.10f, 0), V(1, -0.05f, 0), 0.215f, 0.075f, Glow(p.Fire || p.Windup ? 0xfff2b0 : 0xffcf62));
                s.Ring(V(0.36f, 0, 0), Vector3.UnitX, 0.80f, 0.07f, iron);
                (float Y, float Z)[] spikes = [(0.72f, 0.62f), (0, 0.95f), (-0.62f, 0.72f)];
                foreach ((float y, float z) in spikes)
                    for (int side = -1; side <= 1; side += 2)
                        s.Tube(V(0, y, z * side) * 0.82f, V(0, y, z * side) * 1.17f, 0.15f, 0.02f, iron);
                s.Tube(V(-0.78f, 0.1f, 0), V(-1.06f, 0.14f, 0), 0.16f, 0.02f, iron);
                // Plume
                float wave = p.Swing * 0.06f;
                s.Limb(V(-0.02f, 0.82f, 0), V(-0.24f, 1.18f, wave), 0.08f, 0.17f, t => t < 0.25f ? M(0x1c3f9c) : blade);
                s.Limb(V(-0.24f, 1.18f, wave), V(-0.60f, 1.36f, wave * 2), 0.17f, 0.03f, bladeLight);
            });
            // Tail
            s.Rope([V(-0.70f, 0.62f, 0), V(-1.05f, 0.48f, p.Swing * 0.12f), V(-1.32f, 0.66f, p.Swing * 0.2f), V(-1.22f, 0.86f, p.Swing * 0.2f), V(-1.08f, 0.76f, p.Swing * 0.2f)], 0.06f, 0.045f, _ => ink);

            // Quill blade in the right hand, pointing up; it swings down across the front
            float swing = p.Windup ? 32 : p.Fire ? -78 : -8 + p.Swing * 4;
            s.In(Turn(p.Fire ? -20 : 14, 0, swing) * Move(0.46f, 1.12f, 0.86f), () =>
            {
                s.Ball(0, 0, 0, 0.15f, ink);
                s.Limb(V(0, -0.34f, 0), V(0, 0.18f, 0), 0.06f, 0.06f, Metal(0x6d6a78));
                s.Box(0, 0.24f, 0, 0.27f, 0.07f, 0.09f, 0.03f, iron);
                s.Box(0, 1.08f, 0, 0.20f, 0.80f, 0.06f, 0.02f, l => MathF.Abs(l.X) < 0.05f ? bladeLight : blade);
                s.In(Move(0, 1.86f, 0), () => s.Gem(0, 0, 0, 0.21f, 0.36f, 0.08f, n => MathF.Abs(n.X) < 0.22f ? bladeLight : blade));
            });
            s.Limb(V(0.05f, 1.20f, 0.55f), V(0.46f, 1.12f, 0.86f), 0.13f, 0.11f, ink);
        });
        s.Muzzle = V(1.6f, 1.3f, 0.4f);
    }

    private static void Jailbird(Shape s, Pose p, int _) => Jailbird(s, p, Ink(0x27377e), Ink(0x2f4c96), Ink(0x3d69b4), White, Glow(0xf2f8ff), Glow(0xe4eefb), null, 0.6f);

    /// <summary>extra adds things that tilt with the body. wing: with short wings it does not really fly. It beats them hard, sinks, and pulls itself up again.</summary>
    private static void Jailbird(Shape s, Pose p, Mat top, Mat mid, Mat low, Mat tips, Mat eyes, Mat beak, Action? extra, float wing = 1)
    {
        float flap = p.Step switch { 0 => 38, 1 => 8, 2 => -26, 3 => 4, _ => p.Windup ? 44 : p.Fire ? -30 : 10 };
        float lift = 0;
        if (wing < 1 && p.Step >= 0) (flap, lift) = p.Step switch { 0 => (56, -0.07f), 1 => (6, -0.10f), 2 => (-42, 0.05f), _ => (10, 0.09f) };
        s.In(Turn(0, 0, p.Windup ? 28 : p.Fire ? 2 : wing < 1 ? 10 : 18) * Move(p.Fire ? 0.22f : 0.1f, lift, 0), () =>
        {
            Mat Body(float y) => y > 0.95f ? top : y > 0.62f ? mid : low;
            s.Blend(0.16f, () =>
            {
                s.Egg(0, 0.78f, 0, 0.60f, 0.56f, 0.62f, n => Body(0.78f + n.Y * 0.56f));
                // Fluff
                for (int side = -1; side <= 1; side += 2)
                {
                    s.Ball(0, 1.10f, side * 0.36f, 0.24f, top);
                    s.Ball(-0.30f, 0.55f, side * 0.30f, 0.27f, low);
                    s.Ball(0.18f, 0.48f, side * 0.30f, 0.24f, low);
                }
                s.Ball(-0.45f, 0.85f, 0, 0.25f, mid);
            });
            for (int side = -1; side <= 1; side += 2)
            {
                s.Rope([V(0.02f, 1.18f, side * 0.30f), V(0.06f, 1.42f, side * 0.42f), V(0.12f, 1.62f, side * 0.34f)], 0.13f, 0.02f, _ => top);   // horns
                s.Egg(0.53f, 0.88f, side * 0.23f, 0.09f, 0.16f, 0.105f, eyes);
                s.In(Size(wing) * Turn(-side * flap, 0, 0) * Move(-0.05f, 0.84f, side * 0.50f), () =>
                {
                    s.Blend(0.06f, () =>
                    {
                        s.Egg(0, 0, side * 0.34f, 0.32f, 0.10f, 0.46f, _ => mid);
                        for (int i = 0; i < 3; i++) s.Limb(V(0.12f - i * 0.19f, 0, side * 0.50f), V(0.10f - i * 0.25f, -0.03f, side * (0.92f - i * 0.12f)), 0.12f, 0.075f, t => t > 0.45f ? tips : mid);
                    });
                });
                s.Limb(V(0.02f, 0.28f, side * 0.18f), V(-0.10f, 0.10f, side * 0.18f), 0.05f, 0.05f, top);   // feet tucked back
            }
            s.Tube(V(0.54f, 0.76f, 0), V(0.74f, 0.70f, 0), 0.10f, 0.01f, beak);
            for (int i = -1; i <= 1; i++) s.Limb(V(-0.52f, 0.72f, i * 0.08f), V(-0.88f, 0.80f, i * 0.20f), 0.11f, 0.05f, t => t > 0.7f ? tips : mid);
            extra?.Invoke();
        });
        s.Muzzle = V(0.75f, 0.75f, 0);
    }

    private static readonly Mat PageInk = Ink(0x2a2638), Paper = M(0xe9e4ee), PaperTile = M(0xd3cbdf), PaperSeam = M(0x9d93b0);

    /// <summary>A flat strip of paper from a to b that faces along normal; paint gets the side, above 0 in front.</summary>
    private static void Strip(Shape s, Vector3 a, Vector3 b, Vector3 normal, float width, Func<float, Mat> paint)
    {
        Vector3 x = Vector3.Normalize(b - a), z = Vector3.Normalize(normal - x * Vector3.Dot(normal, x)), y = Vector3.Cross(z, x), c = (a + b) / 2;
        float len = Vector3.Distance(a, b) / 2 + 0.07f;
        s.In(new Matrix4x4(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, c.X, c.Y, c.Z, 1), () => s.Box(0, 0, 0, len, width, 0.055f, 0.01f, l => paint(l.Z)));
    }

    /// <summary>The head of a Page: a ball of pasted scraps with one eye that burns through a crack. It looks along X.</summary>
    internal static void PageHead(Shape s, float r, bool bright)
    {
        s.Egg(0, 0, 0, r, r * 0.96f, r, n =>
        {
            if (n.X > 0.15f)
            {
                float z = n.Z + 0.22f, y = n.Y - 0.04f, u = z * 0.80f + y * 0.60f, v = y * 0.80f - z * 0.60f, d = z * z + y * y;
                if (d is > 0.045f and < 0.155f) return Glow(bright ? 0xffffff : 0xffcf62);
                if (d < 0.05f || MathF.Abs(u) / 0.86f + MathF.Abs(v) / 0.56f < 1) return new Mat(0x15121c);
            }
            float seamY = (n.Y * 2.4f + 9.3f) % 1, seamZ = ((MathF.Abs(n.X) < 0.5f ? n.X : n.Z) * 2.2f + MathF.Floor(n.Y * 2.4f + 9.3f) * 0.37f + 9) % 1;
            return seamY < 0.16f || seamZ < 0.13f ? PaperSeam : ((int)MathF.Floor(n.Y * 2.4f + 9.3f) & 1) == 0 ? Paper : PaperTile;
        });
        // One scrap that hangs loose on the cheek
        s.In(Turn(0, 0, -6) * Move(r * 0.80f, -r * 0.20f, r * 0.52f), () => s.Box(0, 0, 0, 0.035f, r * 0.36f, r * 0.24f, 0.01f, l => MathF.Abs(l.Z) < r * 0.13f && (l.Y + 5) % 0.12f < 0.05f ? new Mat(0x4a4260) : White));
    }

    /// <summary>Paper wrapped around living ink. It floats. Three pairs of paper bands grow from its back, curl around it and end upright: they are its wings.</summary>
    private static void Page(Shape s, Pose p, int _)
    {
        float up = p.Bob * 1.4f, flap = p.Swing * 0.5f + (p.Windup ? -0.7f : p.Fire ? 1.1f : p.Breath ? 0.12f : 0);
        s.In(Move(0, up, 0), () =>
        {
            s.In(Turn(0, 0, p.Windup ? 8 : p.Fire ? -14 : 0) * Move(0.06f, 1.66f, 0), () => PageHead(s, 0.58f, p.Fire));
            // Chest: folded pages around the ink, open in front, where a second, small eye sits
            s.Egg(0, 0.92f, 0, 0.36f, 0.36f, 0.42f, n => n.X > 0.30f && MathF.Abs(n.Z) < 0.36f + n.Y * 0.2f ? PageInk : (n.Y * 2.2f + 6) % 1 < 0.2f ? PaperSeam : Paper);
            s.Ball(0.33f, 0.98f, 0, 0.09f, Glow(0xffffff));
            // Skirt of ink, dripping
            s.Tube(V(-0.10f, 0.95f, 0), V(-0.10f, 0.22f, 0), 0.12f, 0.52f, PageInk);
            for (int i = 0; i < 8; i++)
            {
                (float sn, float c) = MathF.SinCos(i * MathF.Tau / 8 + 0.3f);
                float low = 0.10f - (i * 5 + Math.Max(0, p.Step)) % 4 * 0.10f;
                s.Limb(V(-0.10f + c * 0.42f, 0.25f, sn * 0.42f), V(-0.12f + c * 0.46f, low, sn * 0.46f), 0.105f, 0.04f, PageInk);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                Band(side, 0.25f, 1.12f, 1.12f, 2.20f, 96);
                Band(side, 0.21f, 0.98f, 0.84f, 1.52f, 122);
                Band(side, 0.18f, 0.80f, 0.58f, 1.02f, 146);
            }
            if (p.Fire) for (int i = 0; i < 3; i++) s.In(Turn(i * 40 - 40, i * 50, 20 * i) * Move(0.98f + i * 0.10f, 1.18f + i * 0.20f, (i - 1) * 0.34f), () => s.Box(0, 0, 0, 0.14f, 0.02f, 0.11f, 0.005f, White));
        });
        s.Muzzle = V(0.9f, 1.3f, 0);

        // Runs around the body from the back (0 degrees) to the given angle and rises at the end. Width is half of what is seen.
        void Band(int side, float width, float radius, float low, float high, float end)
        {
            const int folds = 6;
            Vector3 At(float t)
            {
                float a = (12 + (end - 12 - flap * 9) * t) * MathF.PI / 180, r = radius * (0.45f + 0.55f * MathF.Min(1, t * 2.2f)) * (1 + 0.10f * flap * t);
                return V(-0.05f - MathF.Cos(a) * r, low + (high - low) * t * t * (1 + 0.16f * flap), side * MathF.Sin(a) * r);
            }
            for (int i = 0; i < folds; i++)
            {
                Vector3 a = At((float)i / folds), b = At((i + 1f) / folds), out_ = ((a + b) / 2) with { Y = 0 };
                int fold = i;
                Strip(s, a, b, out_, width, l => l < 0 ? fold < 2 ? M(0x6a6474) : fold < 3 ? M(0x8d80a3) : fold % 2 == 0 ? M(0xc4b4d6) : M(0xb3a2c9) : fold < 2 ? fold % 2 == 0 ? M(0xdcd8e2) : M(0xcdc7d6) : fold % 2 == 0 ? M(0xcfc0dc) : M(0xbcaad0));
            }
        }
    }

    /// <summary>Slithers like a short, fat snake: its body winds from side to side behind a raised head, no legs. What looks like arms are the tails of its coat, three layers that end in curls and drip ink.</summary>
    private static void Bookwyrm(Shape s, Pose p, int _)
    {
        const int glow = 0xffcf62;
        Mat ink = PageInk, rim = M(0x4a4260), spot = M(0xb9b2c8), page = M(0xc9c6c2);
        bool crawls = p.Step >= 0;
        float beat = crawls ? p.Step * MathF.PI / 2 : 0, rear = p.Windup ? 14 : p.Fire ? -10 : 0, high = p.Windup ? 0.12f : p.Breath ? 0.02f : 0;
        // A wave runs from the chest to the tail and gets wider on its way. Standing still, it lies in the same bends
        float Wind(float back, float wide) => MathF.Sin((crawls ? beat : 0.7f) - back * 2.6f) * wide;
        float chest = crawls ? Wind(0, 0.07f) : 0, sway = Wind(1.22f, 0.34f), tip = Wind(1.6f, 0.38f);
        s.Blend(0.16f, () =>
        {
            s.Egg(0.16f, 0.40f, chest, 0.50f, 0.41f, 0.46f, ink);
            s.Rope([V(0.18f, 0.55f, chest), V(0.30f, 1.00f + high, 0)], 0.42f, 0.36f, _ => ink);
            s.Rope([V(0.05f, 0.44f, chest), V(-0.30f, 0.38f, Wind(0.30f, 0.16f)), V(-0.62f, 0.30f, Wind(0.62f, 0.27f)), V(-0.94f, 0.24f, Wind(0.94f, 0.33f)), V(-1.22f, 0.19f, sway)], 0.38f, 0.19f, _ => ink);
        });
        // The tail: along the ground, then up in a wide hook
        s.Rope([V(-1.22f, 0.19f, sway), V(-1.55f, 0.28f, tip), V(-1.70f, 0.60f, tip), V(-1.55f, 0.92f, tip), V(-1.27f, 0.90f, tip), V(-1.19f, 0.66f, tip)], 0.19f, 0.06f, _ => ink);
        // The coat: three layers, and at both sides each one runs out into a curl
        (float X, float Y, float Wide, float Ahead, float Out, float Up)[] coat = [(0.14f, 0.50f, 0.56f, 0.16f, 1.02f, 0.30f), (0.20f, 0.76f, 0.52f, 0.30f, 1.14f, 0.36f), (0.24f, 1.00f, 0.50f, -0.34f, 0.98f, 0.32f)];
        for (int c = 0; c < 3; c++)
        {
            (float x, float y, float wide, float ahead, float out_, float up) = coat[c];
            y += high * (c + 1) / 3;
            float wave = crawls ? MathF.Sin(beat - c * 1.1f) * 0.07f : 0;
            s.Blend(0.10f, () =>
            {
                s.Egg(x, y, 0, wide * 0.94f, 0.10f, wide, n => n.Y < 0.35f ? rim : ink);
                for (int side = -1; side <= 1; side += 2)
                {
                    float z = side * out_;
                    s.Rope([V(x, y, side * wide * 0.6f), V(x + ahead * 0.55f, y - 0.07f + wave * 0.5f, z * 0.76f), V(x + ahead, y + 0.02f + wave, z), V(x + ahead * 1.15f, y + up * 0.7f + wave, z * 1.05f), V(x + ahead * 1.05f, y + up + wave, z * 0.90f), V(x + ahead, y + up * 0.84f + wave, z * 0.79f)], 0.12f, 0.045f, l => l < 0.45f ? rim : ink);
                }
            });
            for (int side = -1; side <= 1; side += 2) s.Egg(x + ahead * 0.8f, y - 0.20f + wave, side * out_ * 0.86f, 0.045f, 0.10f, 0.045f, ink);   // a drop
        }
        // Rings on its body, between the layers
        for (int side = -1; side <= 1; side += 2)
        {
            s.Ring(V(-0.36f, 0.64f, side * 0.22f + Wind(0.36f, 0.18f)), V(-0.3f, 0.9f, side), 0.075f, 0.03f, spot);
            s.Ring(V(-0.74f, 0.50f, side * 0.18f + Wind(0.74f, 0.29f)), V(-0.3f, 0.9f, side), 0.06f, 0.028f, spot);
        }
        s.In(Turn(0, 0, rear) * Move(0.48f, 1.22f + high, -chest * 0.6f), () =>
        {
            s.Blend(0.10f, () => { s.Egg(0, 0, 0, 0.58f, 0.54f, 0.56f, ink); s.Egg(-0.26f, -0.16f, 0, 0.40f, 0.40f, 0.46f, ink); });
            // Mask: cracked white shell over the face, zigzag lower edge, ink runs from the eyes
            s.Egg(0.05f, 0.04f, 0, 0.61f, 0.55f, 0.55f, n =>
            {
                float zigzag = MathF.Abs((n.Z * 2.1f + 10.5f) % 1 - 0.5f), az = MathF.Abs(n.Z);
                if (n.X < 0.12f || n.Y < -0.34f + zigzag * 0.42f) return ink;
                if (az < 0.035f && n.Y > 0.1f) return M(0xa9a4b8);
                if (az is > 0.26f and < 0.72f && MathF.Abs(n.Y - 0.12f + (az - 0.5f) * 0.30f) < 0.09f) return new Mat(0x15121c);
                return az is > 0.42f and < 0.52f && n.Y < 0.12f ? M(0x8d879c) : White;
            });
            for (int side = -1; side <= 1; side += 2)
            {
                s.Ring(V(-0.14f, -0.02f, side * 0.54f), V(0.12f, 0, side), 0.19f, 0.07f, Glow(glow));
                s.Tube(V(-0.16f, 0.38f, side * 0.28f), V(-0.30f, 0.66f, side * 0.42f), 0.15f, 0.02f, ink);
                s.Tube(V(-0.46f, 0.02f, side * 0.24f), V(-0.76f, 0.16f, side * 0.34f), 0.13f, 0.02f, ink);
            }
            // The book it is always chewing on; it opens to cast
            float open = p.Fire ? 0.10f : p.Windup ? 0.05f : 0;
            s.In(Turn(0, 0, -22) * Move(0.62f, -0.42f, 0), () =>
            {
                s.Box(0.02f, -0.12f - open, 0, 0.36f, 0.035f, 0.38f, 0.01f, M(0x56607a));
                s.Box(0, 0, 0, 0.32f, 0.10f, 0.34f, 0.01f, l => l.Y > 0.085f ? (l.X * l.X / 0.030f + l.Z * l.Z / 0.05f < 1 ? (l.X * l.X + l.Z * l.Z < 0.006f ? Glow(glow) : new Mat(0x2a2638)) : page) : MathF.Abs(l.Y) < 0.03f ? M(0x9c98a0) : page);
                if (p.Fire) s.Ball(0.05f, 0.24f, 0, 0.13f, Glow(0xffe79a));
            });
        });
        s.Muzzle = V(1.2f, 0.85f, 0);
    }

    // ================ Justice ================

    private enum Job { Worker, Marine, Hellbat, Ghost, Medic, Corrupt }

    private static void Otomo(Shape s, Pose p, Job job)
    {
        (Mat body, Mat low, Mat prop, Mat foot) = job switch
        {
            Job.Worker => (M(0xffd04a), M(0xe89a24), M(0x5dbb72), M(0x3f9a62)),
            Job.Marine => (M(0x62bd78), M(0x2a8a66), M(0xffbd62), M(0x2a8a66)),
            Job.Hellbat => (M(0xf0533c), M(0xa92338), M(0xffb03a), M(0x8c1c30)),
            Job.Medic => (M(0xffb3c6), White, M(0xff6f8f), M(0xf2f2f8)),
            Job.Corrupt => (M(0x8a63c4), Ink(0x2a2638), M(0xff6fd0), Ink(0x2a2638)),
            _ => (M(0x4a4f9e), M(0x2c2c68), M(0x7be8e0), M(0x262558)),
        };
        for (int side = -1; side <= 1; side += 2)
        {
            float step = p.Swing * side, lift = p.Step >= 0 ? MathF.Max(0, step) * 0.12f : 0;
            s.Limb(V(0, 0.42f, side * 0.24f), V(step * 0.16f, 0.18f + lift, side * 0.26f), 0.07f, 0.07f, Black);
            s.Egg(0.08f + step * 0.20f, 0.12f + lift, side * 0.28f, 0.26f, 0.13f, 0.17f, foot);
        }
        s.In(Turn(0, 0, p.Fire && job != Job.Worker ? 7 : p.Windup && job == Job.Worker ? 8 : 0) * Move(0, p.Bob, 0), () =>
        {
            s.Blend(0.10f, () =>
            {
                Mat Skin(float y) => job == Job.Hellbat && y is > 0.60f and < 0.70f ? M(0xffc23a) : y < 0.68f ? low : body;
                s.Egg(0, 0.84f, 0, 0.58f, 0.52f, 0.60f, n =>
                {
                    float fy = (n.Y - 0.30f) / 0.44f, fz = n.Z / (0.80f - 0.35f * fy);
                    if (n.X > 0.25f && fy * fy + fz * fz < 1) return Face(n, job);
                    if (n.X > 0.4f && n.Y is > -0.52f and < -0.20f && MathF.Abs(n.Z) < (-0.20f - n.Y) * 0.62f + 0.02f && job != Job.Hellbat && job != Job.Medic) return M(0xff5146);   // the red triangle
                    if (job == Job.Medic && n.X > 0.2f && Cross(n.Z, n.Y + 0.44f, 0.24f)) return M(0xe8304a);
                    if (job == Job.Ghost && MathF.Abs(MathF.Abs(n.Z) - 0.62f) < 0.07f && n.Y < 0.15f) return Glow(0x7be8e0);
                    if (job == Job.Worker && n.Y is > -0.62f and < -0.38f && (n.Z * 3 + n.Y * 3 + 12) % 1 < 0.5f && n.X < 0.3f) return Black;   // hazard stripes
                    return Skin(0.84f + n.Y * 0.52f);
                });
                s.Egg(-0.02f, 1.14f, 0, 0.42f, 0.34f, 0.43f, n => n.X > 0.35f && n.Y < 0.22f && MathF.Abs(n.Z) < 0.72f ? Face(V(0.9f, 1.14f / 0.52f - 0.84f / 0.52f + n.Y * 0.34f / 0.52f, n.Z * 0.43f / 0.60f), job) : body);
            });

            float top = 1.46f;
            switch (job)
            {
                case Job.Worker:   // hard hat
                    s.Dome(-0.06f, 1.27f, 0, 0.41f, 0.31f, 0.43f, _ => M(0xff7d2e));
                    s.Tube(V(-0.03f, 1.25f, 0), V(-0.03f, 1.31f, 0), 0.47f, 0.44f, M(0xe0601c));
                    s.Box(-0.06f, 1.55f, 0, 0.28f, 0.05f, 0.08f, 0.04f, White);
                    top = 1.54f;
                    break;
                case Job.Marine:   // steel helmet
                    s.Dome(-0.08f, 1.25f, 0, 0.45f, 0.32f, 0.47f, n => n.X > 0.72f && MathF.Abs(n.Z) < 0.22f && n.Y < 0.62f ? M(0xff5146) : Metal(0x7d8aa6));
                    s.Ring(V(-0.08f, 1.26f, 0), Vector3.UnitY, 0.45f, 0.045f, DarkSteel);
                    top = 1.54f;
                    break;
                case Job.Hellbat:   // goggles pushed up, fuel tanks
                    s.Ring(V(-0.02f, 1.27f, 0), Vector3.UnitY, 0.38f, 0.06f, Black);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        s.Tube(V(0.30f, 1.28f, side * 0.15f), V(0.44f, 1.28f, side * 0.15f), 0.13f, 0.13f, t => t > 0.9f ? Glow(0xffe07a) : Black);
                        s.Limb(V(-0.60f, 0.62f, side * 0.21f), V(-0.60f, 1.14f, side * 0.21f), 0.19f, 0.19f, t => t is > 0.38f and < 0.62f ? M(0xffc23a) : Metal(0x9aa3b8));
                    }
                    break;
                case Job.Medic:   // nurse cap and a first aid pack
                    s.Box(0.06f, 1.44f, 0, 0.24f, 0.17f, 0.36f, 0.06f, q => q.X > 0.1f && Cross(q.Z, q.Y - 0.02f, 0.12f) ? M(0xe8304a) : White);
                    s.Box(-0.58f, 0.84f, 0, 0.15f, 0.26f, 0.30f, 0.06f, q => q.X < -0.05f && Cross(q.Z, q.Y, 0.16f) ? White : M(0xe8304a));
                    top = 1.60f;
                    break;
                case Job.Corrupt:   // the hard hat is still on, but something grows through it
                    s.Dome(-0.06f, 1.27f, 0, 0.41f, 0.31f, 0.43f, n => n.X > 0.1f && n.Z > 0.2f ? Ink(0x2a2638) : M(0x9a5a4a));
                    for (int k = 0; k < 3; k++) s.Rope([V(-0.15f + k * 0.14f, 1.45f, (k - 1) * 0.22f), V(-0.22f + k * 0.16f, 1.78f, (k - 1) * 0.36f), V(-0.05f + k * 0.16f, 1.92f, (k - 1) * 0.48f)], 0.08f, 0.03f, _ => Ink(0x2a2638));
                    top = 1.54f;
                    break;
                default:   // ghost: hood ridge and pack
                    s.Dome(-0.10f, 1.12f, 0, 0.46f, 0.42f, 0.49f, _ => M(0x35357c));
                    s.Box(-0.56f, 0.88f, 0, 0.13f, 0.25f, 0.24f, 0.05f, l => l.Z is > -0.05f and < 0.05f ? Glow(0x7be8e0) : DarkSteel);
                    top = 1.54f;
                    break;
            }
            // Propeller, always turning a little
            s.Dome(0, top - 0.04f, 0, 0.17f, 0.11f, 0.17f, _ => job is Job.Worker ? M(0x2f8a52) : M(0xc97228));
            s.Tube(V(0, top, 0), V(0, top + 0.18f, 0), 0.055f, 0.05f, job is Job.Worker ? M(0x2f8a52) : M(0xc97228));
            float spin = p.Step >= 0 ? p.Step * 45 : p.Breath ? 45 : 20;
            s.In(Turn(0, spin + 45, 0) * Move(0, top + 0.21f, 0), () => s.Blend(0.12f, () =>
            {
                s.Egg(0.27f, 0, 0, 0.25f, 0.075f, 0.15f, prop);
                s.Egg(-0.27f, 0, 0, 0.25f, 0.075f, 0.15f, prop);
            }));

            Mat glove = job switch { Job.Hellbat => M(0xffe2b8), Job.Ghost => M(0xb9c4f0), Job.Medic => M(0xe8304a), Job.Corrupt => Ink(0x2a2638), _ => White };
            float back = p.Fire ? -0.09f : 0;
            switch (job)
            {
                case Job.Worker:
                {
                    float raise = p.Windup ? 0.38f : p.Fire ? -0.16f : p.Swing * 0.08f, reach = p.Fire ? 0.22f : 0;
                    Hand(0.30f + reach, 0.84f + raise, 0.64f);
                    Hand(0.16f, 0.82f - p.Swing * 0.08f, -0.68f);
                    // Wrench
                    s.In(Turn(0, 0, p.Windup ? 25 : p.Fire ? -70 : -18) * Move(0.30f + reach, 0.84f + raise, 0.66f), () =>
                    {
                        s.Limb(V(0, -0.12f, 0), V(0, 0.44f, 0), 0.065f, 0.065f, Steel);
                        s.Box(-0.10f, 0.60f, 0, 0.055f, 0.15f, 0.08f, 0.02f, Steel);
                        s.Box(0.10f, 0.60f, 0, 0.055f, 0.15f, 0.08f, 0.02f, Steel);
                        s.Box(0, 0.48f, 0, 0.155f, 0.065f, 0.08f, 0.02f, Steel);
                    });
                    if (p.Fire) Star(0.95f, 0.70f, 0.60f, 0.20f, 0xffe98a);
                    s.Muzzle = V(0.9f, 0.7f, 0.6f);
                    break;
                }
                case Job.Marine:
                    for (int side = -1; side <= 1; side += 2) s.Egg(-0.02f, 0.98f, side * 0.56f, 0.24f, 0.19f, 0.17f, n => n.Y > 0.55f ? White : Metal(0x7d8aa6));   // shoulder pads
                    s.In(Move(back, 0, 0), () =>
                    {
                        s.Box(0.50f, 0.70f, 0.40f, 0.34f, 0.12f, 0.09f, 0.03f, DarkSteel);
                        s.Box(0.18f, 0.62f, 0.40f, 0.14f, 0.13f, 0.07f, 0.03f, M(0xb8683a));
                        s.Tube(V(0.80f, 0.73f, 0.40f), V(1.14f, 0.73f, 0.40f), 0.055f, 0.055f, Steel);
                        s.Box(0.55f, 0.50f, 0.40f, 0.07f, 0.13f, 0.06f, 0.02f, Steel);
                        Hand(0.30f, 0.60f, 0.50f); Hand(0.68f, 0.62f, 0.24f);
                        if (p.Fire) Star(1.28f, 0.73f, 0.40f, 0.24f, 0xffe98a);
                    });
                    s.Muzzle = V(1.3f, 0.73f, 0.40f);
                    break;
                case Job.Medic:
                    // Shield on the left arm, a big key in the right hand: Otomos are clockwork, so she winds them up
                    s.In(Turn(0, 14, 0) * Move(0.44f, 0.66f, -0.52f), () =>
                    {
                        s.Box(0, 0, 0, 0.07f, 0.44f, 0.31f, 0.05f, q => Cross(q.Z, q.Y - 0.04f, 0.17f) ? M(0xe8304a) : MathF.Abs(q.Y) > 0.36f || MathF.Abs(q.Z) > 0.24f ? Steel : White);
                        s.Box(0.02f, 0.32f, 0, 0.07f, 0.06f, 0.18f, 0.02f, Glow(0x9ff0ff));
                    });
                    Hand(0.32f, 0.68f, -0.60f);
                    bool winding = p.Windup || p.Fire;
                    s.In(Turn(0, p.Fire ? 90 : 0, winding ? 82 : 30) * Move(winding ? 0.66f : 0.24f, winding ? 0.92f : 0.86f, winding ? 0.62f : 0.74f), () =>
                    {
                        // The bow is up while she walks; while she winds, the bit points at the patient and the bow turns
                        s.Limb(V(0, 0.42f, 0), V(0, -0.56f, 0), 0.075f, 0.075f, Gold);
                        s.Box(0, -0.44f, 0.13f, 0.055f, 0.12f, 0.12f, 0.02f, Gold);
                        s.Blend(0.12f, () =>
                        {
                            s.Ring(V(0, 0.62f, 0.27f), Vector3.UnitX, 0.21f, 0.095f, M(0xffbd62));
                            s.Ring(V(0, 0.62f, -0.27f), Vector3.UnitX, 0.21f, 0.095f, M(0xffbd62));
                        });
                    });
                    Hand(winding ? 0.44f : 0.32f, winding ? 0.90f : 0.72f, winding ? 0.64f : 0.74f);
                    s.Muzzle = V(1.2f, 1.1f, 0.60f);
                    break;
                case Job.Hellbat:
                    for (int side = -1; side <= 1; side += 2)
                    {
                        s.Rope([V(-0.60f, 0.62f, side * 0.24f), V(-0.20f, 0.42f, side * 0.66f), V(0.26f, 0.60f, side * 0.60f)], 0.05f, 0.05f, _ => Black);
                        Hand(0.24f, 0.70f, side * 0.62f);
                        s.Tube(V(0.10f, 0.72f, side * 0.62f), V(0.62f, 0.72f, side * 0.62f), 0.13f, 0.10f, DarkSteel);
                        s.Tube(V(0.60f, 0.72f, side * 0.62f), V(0.80f, 0.72f, side * 0.62f), 0.09f, 0.15f, M(0xffc23a));
                        if (p.Fire)
                        {
                            s.Limb(V(0.84f, 0.72f, side * 0.62f), V(1.30f, 0.80f, side * 0.56f), 0.13f, 0.22f, t => Glow(t > 0.45f ? 0xff8a2a : 0xffe98a));
                        }
                        else s.Limb(V(0.84f, 0.72f, side * 0.62f), V(0.94f, p.Breath || p.Step % 2 == 1 ? 0.84f : 0.80f, side * 0.62f), 0.07f, 0.03f, Glow(p.Windup ? 0xffe98a : 0xffa23a));
                    }
                    s.Muzzle = V(1.3f, 0.75f, 0);
                    break;
                case Job.Corrupt:   // hugs a barrel of ink with a burning fuse
                    s.In(Turn(0, 0, p.Fire ? 25 : 0) * Move(0.66f, 0.40f + (p.Windup ? 0.12f : 0), 0), () =>
                    {
                        s.Tube(V(0, -0.32f, 0), V(0, 0.32f, 0), 0.30f, 0.30f, t => t is < 0.12f or > 0.88f or (> 0.44f and < 0.56f) ? DarkSteel : M(0x8a2f55));
                        s.Limb(V(0, 0.32f, 0), V(0.08f, 0.52f, 0), 0.035f, 0.03f, White);
                        s.Gem(0.09f, 0.60f, 0, 0.14f, 0.18f, 0.14f, _ => Glow(p.Breath || p.Step % 2 == 1 ? 0xffffff : 0xff9fe0));
                    });
                    Hand(0.58f, 0.44f, 0.36f); Hand(0.58f, 0.44f, -0.36f);
                    s.Muzzle = V(0.8f, 0.8f, 0);
                    break;
                default:
                    s.Limb(V(-0.30f, 0.62f, -0.3f), V(-0.72f, 0.40f - p.Bob, p.Swing * 0.15f), 0.12f, 0.16f, M(0xff5146));   // scarf end
                    s.In(Turn(0, 0, 3) * Move(back, 0, 0), () =>
                    {
                        s.Box(0.40f, 0.72f, 0.42f, 0.42f, 0.085f, 0.07f, 0.03f, M(0xe8ecf8));
                        s.Box(0.46f, 0.72f, 0.42f, 0.30f, 0.03f, 0.085f, 0.01f, Glow(0x7be8e0));
                        s.Tube(V(0.80f, 0.74f, 0.42f), V(1.58f, 0.74f, 0.42f), 0.05f, 0.04f, DarkSteel);
                        s.Box(1.58f, 0.74f, 0.42f, 0.08f, 0.07f, 0.07f, 0.02f, DarkSteel);
                        s.Tube(V(0.36f, 0.91f, 0.42f), V(0.70f, 0.91f, 0.42f), 0.07f, 0.09f, t => t > 0.92f ? Glow(0xff5a5a) : DarkSteel);
                        Hand(0.14f, 0.62f, 0.52f); Hand(0.72f, 0.63f, 0.30f);
                        if (p.Fire) Star(1.75f, 0.74f, 0.42f, 0.20f, 0xb8fff8);
                    });
                    s.Muzzle = V(1.75f, 0.83f, 0.42f);
                    break;
            }
            void Hand(float x, float y, float z) => s.Ball(x, y, z, 0.175f, glove);
        });

        static Mat Face(Vector3 n, Job job)
        {
            if (job == Job.Ghost && n.Y is > 0.28f and < 0.56f) return MathF.Abs(MathF.Abs(n.Z) - 0.24f) < 0.11f && n.Y is > 0.33f and < 0.51f ? Glow(0xffffff) : Glow(0x35d6d0);   // visor
            float ex = MathF.Abs(n.Z) - 0.36f, ey = n.Y - 0.42f;
            if (job == Job.Corrupt) { if (ex * ex + ey * ey < 0.020f) return Glow(0xff6fd0); if (MathF.Abs(n.Y - 0.14f) < 0.05f && MathF.Abs(n.Z) < 0.3f) return Black; return M(0xc9b6e6); }
            if (job != Job.Ghost && ex * ex + ey * ey < 0.0115f) return new Mat(0x15121c);
            float my = n.Y - 0.18f, mz = n.Z / 0.26f;
            if (my < 0.04f && my > -0.15f * (1 - mz * mz)) return M(0xe05a5a);
            return White;
        }

        void Star(float x, float y, float z, float r, int color)
        {
            s.Gem(x, y, z, r * 1.5f, r * 0.5f, r * 0.5f, _ => Glow(color));
            s.Gem(x, y, z, r * 0.5f, r * 1.1f, r * 1.1f, _ => Glow(0xffffff));
        }
    }

    private static bool Cross(float x, float y, float r) => MathF.Abs(x) < r && MathF.Abs(y) < r && (MathF.Abs(x) < r * 0.38f || MathF.Abs(y) < r * 0.38f);

    private static void Grem(Shape s, Pose p, int _)
    {
        Mat dark = M(0x5a4a52), hull = Metal(0x46607e), trim = M(0xff8a2a);
        float hover = p.Step >= 0 ? (p.Step % 2 == 0 ? 0.05f : 0) : p.Breath ? 0.04f : 0, back = p.Fire ? -0.10f : 0;
        s.In(Turn(0, 0, p.Step >= 0 ? -4 : p.Fire ? 5 : 0) * Move(back, 0.12f + hover, 0), () =>
        {
            // Hover bike
            s.Blend(0.10f, () =>
            {
                s.Limb(V(-0.72f, 0.24f, 0), V(0.86f, 0.24f, 0), 0.24f, 0.16f, hull);
                s.Egg(0.70f, 0.32f, 0, 0.42f, 0.20f, 0.30f, n => n.Y > 0.35f ? trim : hull);
            });
            for (int side = -1; side <= 1; side += 2)
            {
                s.Tube(V(0.30f, 0.20f, side * 0.42f), V(1.16f, 0.22f, side * 0.42f), 0.10f, 0.08f, t => t > 0.86f ? trim : DarkSteel);
                s.Box(-0.10f, 0.20f, side * 0.38f, 0.42f, 0.07f, 0.13f, 0.04f, l => l.X < -0.2f ? trim : hull);
                s.Egg(-0.05f, 0.06f, side * 0.30f, 0.44f, 0.06f, 0.10f, Glow(p.Step % 2 == 0 ? 0x9ff4ff : 0x58d6ff));
                s.Tube(V(-0.60f, 0.26f, side * 0.24f), V(-0.98f, 0.26f, side * 0.24f), 0.13f, 0.16f, DarkSteel);
                float jet = p.Step < 0 ? 0.10f : p.Step % 2 == 0 ? 0.34f : 0.24f;
                s.Limb(V(-0.98f, 0.26f, side * 0.24f), V(-1.0f - jet, 0.26f, side * 0.24f), 0.10f, 0.03f, t => Glow(t < 0.4f ? 0xfff0a0 : 0xff9a3a));
                if (p.Fire) s.Gem(1.30f, 0.22f, side * 0.42f, 0.28f, 0.14f, 0.14f, _ => Glow(0xffe98a));
            }
            // Long body with the paw-shaped tail
            Mat Fur(Vector3 n) => n.Y < -0.18f ? White : M(0xffcb62);
            float wag = p.Swing * 0.10f;
            s.Blend(0.16f, () =>
            {
                s.Egg(0.42f, 0.86f, 0, 0.47f, 0.44f, 0.46f, n => n.X < 0.1f && n.Y > 0.72f ? dark : Fur(n));
                s.Egg(-0.10f, 0.66f, 0, 0.55f, 0.31f, 0.34f, n => n.X is > -0.62f and < -0.20f && n.Y > 0.25f && MathF.Abs(n.Z) < 0.75f ? dark : Fur(n));
                s.Rope([V(-0.50f, 0.62f, 0), V(-0.86f, 0.74f, wag * 0.5f), V(-1.02f, 1.04f, wag)], 0.24f, 0.15f, t => t > 0.42f ? dark : M(0xffcb62));
            });
            s.In(Turn(0, 0, 24) * Move(-1.06f, 1.34f, wag), () =>
            {
                s.Egg(0, 0, 0, 0.17f, 0.32f, 0.28f, dark);
                for (int i = -1; i <= 1; i++) s.Ball(0, 0.30f - MathF.Abs(i) * 0.09f, i * 0.20f, 0.115f, dark);
                for (int side = -1; side <= 1; side += 2)
                    s.Egg(side * 0.10f, -0.02f, 0, 0.10f, 0.20f, 0.19f, n => { float r = n.Y * n.Y + n.Z * n.Z; return r < 0.10f ? M(0xff8a2a) : r < 0.42f ? White : M(0xffa63a); });
            });
            // Face: a dot for one eye, a cross for the other
            s.Egg(0.84f, 0.98f, 0.17f, 0.05f, 0.085f, 0.065f, Black);
            for (int k = -1; k <= 1; k += 2)
                s.In(Turn(k * 45, 0, 0) * Move(0.85f, 0.98f, -0.18f), () => s.Box(0, 0, 0, 0.035f, 0.12f, 0.028f, 0.01f, M(0x4a2a28)));
            s.Egg(0.87f, 0.78f, 0, 0.05f, p.Fire || p.Windup ? 0.11f : 0.06f, 0.09f, M(0xd8606a));
            for (int side = -1; side <= 1; side += 2)
            {
                s.Egg(0.74f, 0.80f, side * 0.33f, 0.06f, 0.07f, 0.09f, M(0xffa0a0));
                s.Limb(V(0.42f, 0.56f, side * 0.26f), V(0.56f, 0.44f, side * 0.26f), 0.09f, 0.09f, White);
            }
        });
        s.Muzzle = V(1.3f, 0.36f, 0);
    }

    private static void Rosarian(Shape s, Pose p, bool siege)
    {
        Mat fur = White, red = M(0xe9776c), blue = M(0x4a86ea), light = M(0x8fd4ff), collar = M(0xc81e2e), plate = Metal(0x5d6b8e);
        Legs(s, p, fur, red, 0.44f, -0.56f, 0.31f, 0.20f, 0.52f);
        s.In(Move(p.Fire ? -0.12f : 0, p.Bob * 0.8f, 0), () =>
        {
            s.Blend(0.14f, () =>
            {
                s.Egg(-0.08f, 0.86f, 0, 0.84f, 0.46f, 0.48f, n => n.X < -0.52f && n.Y > -0.35f || n.X < 0.35f && n.Y > 0.35f ? red : fur);
                s.Egg(0.42f, 0.98f, 0, 0.42f, 0.46f, 0.42f, fur);
            });
            // Tail: a blue flame
            float w = p.Swing * 0.10f;
            s.Blend(0.08f, () =>
            {
                s.Ball(-1.00f, 1.10f, w * 0.5f, 0.20f, blue);
                s.Tube(V(-1.02f, 1.16f, w * 0.5f), V(-1.30f, 1.60f, w), 0.18f, 0.02f, blue);
                s.Tube(V(-1.06f, 1.10f, w * 0.5f), V(-1.42f, 1.22f, w), 0.14f, 0.02f, blue);
            });
            s.Ball(-0.98f, 1.12f, w * 0.5f + 0.13f, 0.10f, light); s.Ball(-0.98f, 1.12f, w * 0.5f - 0.13f, 0.10f, light);

            // Armour and the siege cannon
            for (int side = -1; side <= 1; side += 2)
            {
                s.Box(-0.16f, 0.92f, side * 0.47f, 0.48f, 0.27f, 0.08f, 0.05f, l => MathF.Abs(l.X) + MathF.Abs(l.Y) * 1.2f < 0.15f ? collar : l.Y > 0.18f ? Gold : plate);
            }
            s.Box(-0.18f, 1.30f, 0, 0.42f, 0.07f, 0.40f, 0.04f, plate);
            s.In(Size(siege ? 1.25f : 1) * Turn(0, 0, siege ? 40 : 14) * Move(-0.30f, siege ? 1.72f : 1.62f, 0), () =>
            {
                s.Tube(V(0, -0.24f, 0), V(0, 0.10f, 0), 0.32f, 0.26f, DarkSteel);
                s.Box(0.02f, 0.10f, 0, 0.36f, 0.22f, 0.29f, 0.08f, l => l.X < -0.24f ? Gold : plate);
                float recoil = p.Fire ? -0.26f : 0;
                s.Tube(V(0.30f + recoil, 0.12f, 0), V(1.42f + recoil, 0.12f, 0), 0.15f, 0.125f, Steel);
                s.Tube(V(0.62f + recoil, 0.12f, 0), V(0.80f + recoil, 0.12f, 0), 0.19f, 0.19f, collar);
                s.Tube(V(1.32f + recoil, 0.12f, 0), V(1.62f + recoil, 0.12f, 0), 0.20f, 0.20f, t => t > 0.96f ? new Mat(0x15121c) : DarkSteel);
                if (p.Fire)
                {
                    s.Gem(1.72f, 0.12f, 0, 0.60f, 0.30f, 0.30f, _ => Glow(0xffb040));
                    s.Gem(1.66f, 0.12f, 0, 0.26f, 0.52f, 0.52f, _ => Glow(0xffe98a));
                }
                s.Muzzle = s.Point(1.75f, 0.12f, 0);
            });

            // Head, low enough for the barrel to pass between the ears
            s.In(Turn(0, 0, p.Fire ? 6 : 0) * Move(0.86f, 1.22f, 0), () =>
            {
                s.Egg(0, 0, 0, 0.44f, 0.41f, 0.47f, n => MathF.Abs(n.Z) < 0.20f && n.X > 0.1f || n.Y < -0.30f || n.X < -0.45f ? fur : red);
                s.Egg(0.36f, -0.13f, 0, 0.25f, 0.18f, 0.25f, fur);
                s.Egg(0.58f, -0.03f, 0, 0.08f, 0.065f, 0.10f, M(0x6e3b42));
                for (int side = -1; side <= 1; side += 2)
                {
                    s.Egg(0.38f, 0.06f, side * 0.23f, 0.07f, 0.12f, 0.09f, n => n.Y > 0.3f && n.X > 0.3f ? White : Black);
                    s.In(Turn(side * 20, 0, 0) * Move(0.34f, 0.25f, side * 0.25f), () => s.Egg(0, 0, 0, 0.07f, 0.05f, 0.11f, blue));   // brows
                    s.In(Turn(side * 24, 0, -6) * Move(-0.10f, 0.30f, side * 0.33f), () =>
                    {
                        s.Blend(0.05f, () => { s.Egg(0, 0.26f, 0, 0.12f, 0.36f, 0.19f, red); s.Egg(0, 0.50f, 0, 0.08f, 0.18f, 0.10f, red); });
                        s.Egg(0.085f, 0.22f, 0, 0.06f, 0.27f, 0.12f, n => n.Y < -0.1f ? light : blue);
                    });
                }
            });
            s.Ring(V(0.62f, 0.98f, 0), V(1, 0.85f, 0), 0.38f, 0.075f, collar);
            s.In(Move(0.98f, 0.72f, 0), () =>   // shield tag with a heart
            {
                s.Gem(0, -0.02f, 0, 0.08f, 0.24f, 0.21f, n => n.Y * n.Y + n.Z * n.Z < 0.16f ? collar : n.Z > 0 ? M(0x2450a8) : White);
            });
        });
    }

    private static void Chattini(Shape s, Pose p, Mat fur, Mat dark, Mat pale, float headTilt, Action? hat)
    {
        // Head on a small body. The origin is the neck.
        s.In(Turn(0, 0, headTilt) * Move(0.03f, 0.40f, 0), () =>
        {
            s.Blend(0.08f, () =>
            {
                Mat Skin(Vector3 n)
                {
                    float az = MathF.Abs(n.Z);
                    if (n.X > 0.15f && n.Y < 0.40f - az * 0.95f + 0.30f * MathF.Max(0, 0.5f - az)) return n.Y < -0.62f ? M(0xd3d8ea) : White;
                    return n.Y < -0.55f ? pale : fur;
                }
                s.Egg(0, 0, 0, 0.57f, 0.47f, 0.60f, Skin);
                s.Egg(-0.03f, 0.18f, 0, 0.44f, 0.38f, 0.44f, n => n.X > 0.72f && n.Y < 0.35f && MathF.Abs(n.Z) < 0.35f ? White : fur);
                for (int side = -1; side <= 1; side += 2) s.Tube(V(0.02f, -0.14f, side * 0.46f), V(-0.06f, -0.20f, side * 0.74f), 0.17f, 0.02f, fur);
            });
            for (int side = -1; side <= 1; side += 2)
            {
                s.Egg(0.45f, 0.0f, side * 0.265f, 0.10f, 0.225f, 0.175f, n =>
                    n.Y * n.Y / 0.72f + n.Z * n.Z / 0.62f > 1 ? White : n.Y > 0.18f && MathF.Abs(n.Z + 0.22f) < 0.30f ? Glow(0xffffff) : new Mat(0x16303f));
                s.Egg(0.42f, 0.29f, side * 0.19f, 0.05f, 0.06f, 0.065f, dark);
                s.Egg(0.43f, -0.24f, side * 0.38f, 0.08f, 0.06f, 0.10f, M(0xffb7c4));
                s.In(Turn(side * 30, -side * 12, -4) * Move(-0.10f, 0.34f, side * 0.30f), () =>   // the big round ears
                {
                    s.Egg(0, 0.28f, 0, 0.12f, 0.42f, 0.34f, n => n.Y > 0.45f && n.X > 0.2f && n.Z * side < 0 ? M((dark.Rgb & 0xfefefe) / 2 + 0x505058) : dark);
                    s.Egg(0.09f, 0.10f, side * 0.10f, 0.07f, 0.20f, 0.15f, M(0xff8fa0));
                });
                s.Limb(V(0.10f, 0.44f, 0), V(0.16f, 0.60f, side * 0.13f), 0.05f, 0.075f, fur);   // tuft
            }
            s.Egg(0.53f, -0.20f, 0, 0.035f, 0.03f, 0.05f, M(0x7a4a58));
            hat?.Invoke();
        });
    }

    private static void ChattiniWraith(Shape s, Pose p, int _)
    {
        Mat fur = M(0x7be6fd), dark = M(0x1d5268), pale = M(0x4db8de);
        float back = p.Fire ? -0.07f : 0;
        s.In(Turn(0, 0, p.Fire ? 4 : -8) * Move(back, 0.62f, 0), () =>
        {
            Jetpack(s, p, fur, dark, pale);

            // Laser gun in both hands
            s.In(Turn(0, 0, 8) * Move(0.42f + back, -0.14f, 0.26f), () =>
            {
                s.Box(0.02f, 0.02f, 0, 0.32f, 0.15f, 0.125f, 0.05f, l => l.X < -0.20f || MathF.Abs(l.X - 0.12f) < 0.05f ? M(0xff5a4a) : Metal(0xeef2fb));
                s.Box(-0.08f, -0.20f, 0, 0.06f, 0.13f, 0.06f, 0.02f, DarkSteel);
                s.Limb(V(-0.06f, 0.22f, 0), V(0.16f, 0.22f, 0), 0.055f, 0.055f, DarkSteel);   // sight
                s.Tube(V(0.32f, 0.02f, 0), V(0.72f, 0.02f, 0), 0.095f, 0.075f, DarkSteel);
                s.Ring(V(0.46f, 0.02f, 0), Vector3.UnitX, 0.095f, 0.035f, Glow(p.Windup || p.Fire ? 0xffffff : 0xff5a78));
                s.Ball(0.74f, 0.02f, 0, p.Windup ? 0.15f : 0.10f, Glow(p.Windup || p.Fire ? 0xffffff : 0xff4d62));
                if (p.Fire) s.Gem(0.80f, 0, 0, 0.34f, 0.20f, 0.20f, _ => Glow(0xff8a9a));
                s.Muzzle = s.Point(0.85f, 0, 0);
            });
            s.Limb(V(0.05f, 0.06f, 0.26f), V(0.34f + back, -0.20f, 0.30f), 0.085f, 0.095f, fur);
            s.Limb(V(0.10f, 0.06f, -0.26f), V(0.60f + back, -0.12f, 0.14f), 0.085f, 0.095f, fur);
        });
        s.In(Turn(0, 0, p.Fire ? 4 : -8) * Move(back, 0.76f, 0), () => Chattini(s, p, fur, dark, pale, 24, null));
    }

    /// <summary>Body, legs and tail of a Chattini that flies by itself, with the jetpack on its back.</summary>
    private static void Jetpack(Shape s, Pose p, Mat fur, Mat dark, Mat pale)
    {
        s.Egg(-0.02f, -0.12f, 0, 0.29f, 0.33f, 0.31f, fur);
        for (int side = -1; side <= 1; side += 2)   // legs hang and paddle slowly
            s.Limb(V(-0.04f, -0.36f, side * 0.14f), V(-0.18f + p.Swing * side * 0.09f, -0.54f, side * 0.15f), 0.11f, 0.10f, pale);
        s.Rope([V(-0.24f, -0.26f, 0), V(-0.52f, -0.36f, p.Swing * 0.1f), V(-0.84f, -0.20f, p.Swing * 0.18f)], 0.075f, 0.10f, t => t > 0.72f ? White : dark);

        // Jetpack: two bottles, a red nose cone each, and flames that flicker
        s.Box(-0.34f, -0.02f, 0, 0.09f, 0.20f, 0.26f, 0.04f, DarkSteel);
        for (int side = -1; side <= 1; side += 2)
        {
            s.Tube(V(-0.46f, -0.30f, side * 0.27f), V(-0.46f, 0.22f, side * 0.27f), 0.17f, 0.17f, t => t is > 0.55f and < 0.72f ? M(0xff5a4a) : Metal(0xd5dcec));
            s.Tube(V(-0.46f, 0.22f, side * 0.27f), V(-0.46f, 0.44f, side * 0.27f), 0.17f, 0.03f, M(0xff5a4a));
            s.Tube(V(-0.46f, -0.30f, side * 0.27f), V(-0.46f, -0.42f, side * 0.27f), 0.11f, 0.17f, DarkSteel);
            float len = p.Step switch { 0 => 0.70f, 1 => 0.50f, 2 => 0.78f, 3 => 0.58f, _ => 0.60f };
            s.Limb(V(-0.46f, -0.48f, side * 0.27f), V(-0.50f, -0.46f - len, side * 0.27f), 0.155f, 0.03f, t => Glow(t < 0.30f ? 0xffffff : t < 0.62f ? 0xffe07a : 0xff8a2a));
            s.Limb(V(0.18f, 0.10f, side * 0.17f), V(0.22f, -0.22f, side * 0.17f), 0.05f, 0.05f, M(0xff5a4a));   // straps
        }
    }

    /// <summary>Carries buildings, four of them to each. In both hands the end of a rope, on the head the helmet that the job asks for.</summary>
    private static void ChattiniPorter(Shape s, Pose p, int _) => s.In(Size(0.68f), () =>   // small, or four of them would hide what they carry
    {
        Mat fur = M(0x7be6fd), dark = M(0x1d5268), pale = M(0x4db8de), rope = M(0xd9b070);
        s.In(Turn(0, 0, -4) * Move(0, 0.62f, 0), () =>
        {
            Jetpack(s, p, fur, dark, pale);
            float pull = p.Swing * 0.03f;
            for (int side = -1; side <= 1; side += 2) s.Limb(V(0.08f, 0.04f, side * 0.26f), V(0.40f, -0.30f + pull - side * 0.05f, side * 0.05f), 0.085f, 0.095f, fur);
            for (int i = 0; i < 3; i++) s.Ring(V(0.42f, -0.24f - i * 0.10f + pull, 0), V(0.2f, 1, 0), 0.075f, 0.045f, rope);
            s.Muzzle = s.Point(0.42f, -0.46f, 0);
        });
        s.In(Turn(0, 0, -4) * Move(0, 0.76f, 0), () => Chattini(s, p, fur, dark, pale, 14, () =>
        {
            Mat helmet = M(0xffc23a);
            s.Dome(0, 0.24f, 0, 0.50f, 0.44f, 0.49f, n => MathF.Abs(n.Z) < 0.16f ? M(0xffe9a8) : helmet);
            s.Tube(V(0.05f, 0.22f, 0), V(0.05f, 0.28f, 0), 0.56f, 0.54f, M(0xf0a52a));
        }));
    });

    private static void ChattiniVessel(Shape s, Pose p, int _)
    {
        Mat fur = M(0xd6b4ff), dark = M(0x5a2f7a), pale = M(0xa884dc), coat = White;
        // A lab-coated scientist in a saucer
        s.In(Turn(p.Swing * 3, 0, p.Fire ? 5 : 0) * Move(0, 0.34f, 0), () =>
        {
            s.Egg(0, 0.02f, 0, 1.02f, 0.24f, 1.02f, n => n.Y > 0.30f ? Metal(0xc9d4ee) : n.Y > -0.10f ? M(0x7a5cd0) : Metal(0x7682a6));
            s.Ring(V(0, 0.02f, 0), Vector3.UnitY, 0.99f, 0.075f, Metal(0xe9eefb));
            int lamp = p.Step < 0 ? 0 : p.Step;
            for (int i = 0; i < 12; i++)
            {
                (float sn, float c) = MathF.SinCos((i + 0.5f) * MathF.Tau / 12);
                s.Ball(c * 0.99f, 0.02f, sn * 0.99f, 0.10f, Glow((i + lamp) % 4 == 0 ? 0xffffff : (i + lamp) % 2 == 0 ? 0x7dffd0 : 0x3fc9a8));
            }
            s.Ring(V(0, 0.24f, 0), Vector3.UnitY, 0.50f, 0.09f, M(0x5a45a8));
            s.Egg(0, -0.22f, 0, 0.46f, 0.20f, 0.46f, Glow(p.Fire || p.Windup ? 0xffffff : lamp % 2 == 0 ? 0x9dffe4 : 0x5ff0c8));
            // Scanner dish behind the seat
            s.Tube(V(-0.62f, 0.16f, -0.36f), V(-0.68f, 0.86f, -0.40f), 0.05f, 0.04f, DarkSteel);
            s.In(Turn(0, p.Step < 0 ? 0 : p.Step * 90, 40) * Move(-0.68f, 0.96f, -0.40f), () =>
            {
                s.Tube(V(0, 0, 0), V(0, 0.13f, 0), 0.10f, 0.27f, Metal(0xe9eefb));
                s.Limb(V(0, 0.10f, 0), V(0, 0.32f, 0), 0.03f, 0.05f, Glow(0xff6a7a));
            });
            // Body
            s.Egg(-0.02f, 0.46f, 0, 0.32f, 0.36f, 0.34f, n => n.X > 0.5f && MathF.Abs(n.Z) < 0.28f ? fur : coat);
            float point = p.Windup ? 0.18f : p.Fire ? 0.30f : 0;
            s.Limb(V(0.05f, 0.58f, 0.28f), V(0.36f + point, 0.44f + point, 0.40f), 0.09f, 0.10f, t => t > 0.75f ? fur : coat);
            s.Limb(V(0.05f, 0.58f, -0.28f), V(0.36f, 0.42f, -0.40f), 0.09f, 0.10f, t => t > 0.75f ? fur : coat);
            if (p.Fire) s.Ball(0.80f, 0.84f, 0.42f, 0.13f, Glow(0x9dffe4));
            s.In(Move(0, 0.62f, 0), () => Chattini(s, p, fur, dark, pale, 18, () =>
            {
                // Round lab goggles pushed up on the forehead
                for (int side = -1; side <= 1; side += 2)
                    s.Tube(V(0.32f, 0.36f, side * 0.17f), V(0.46f, 0.40f, side * 0.17f), 0.15f, 0.15f, t => t > 0.85f ? Glow(0x9dffe4) : M(0xffb03a));
                s.Ring(V(-0.02f, 0.26f, 0), V(-0.25f, 1, 0), 0.46f, 0.045f, M(0x4a3a6a));
            }));
            s.Muzzle = s.Point(0.8f, 0.8f, 0.4f);
        });
    }
}
