using System;
using System.Numerics;
using static Shape;

/// <summary>Units without a reference picture of their own: variants of the mascots, or mascots in a machine.</summary>
public static partial class Mascots
{
    // ================ Advent ================

    private static void NoveliteBalloon(Shape s, Pose p, int _)
    {
        Mat ink = Ink(0x2c2838), violet = M(0x6d50bd), rim = Ink(0x3a3350);
        float puff = p.Breath || p.Step % 2 == 1 ? 1.02f : 1;
        s.In(Turn(p.Swing * 3, 0, p.Step >= 0 ? -4 : 0) * Move(0, 0.2f + p.Bob, 0), () =>
        {
            s.In(Move(0, 1.95f, 0) * Turn(0, 0, 0), () =>
            {
                s.Egg(0, 0, 0, 0.98f * puff, 1.02f * puff, 0.98f * puff, n =>
                {
                    float side = n.Z / 0.70f, high = (n.Y + 0.02f) / 0.42f;
                    if (n.X > 0.2f && MathF.Abs(high) <= 1 - side * side)
                        return n.Z * n.Z + (n.Y + 0.02f) * (n.Y + 0.02f) < 0.075f ? new Mat(0x08070c) : Glow(0xffffff);
                    if (n.X > 0.2f && MathF.Abs(high) <= 1.45f - side * side) return ink;
                    return MathF.Sin(MathF.Atan2(n.Z, n.X) * 6) > 0 ? violet : ink;
                });
                // The scalloped rim of a Novelite, around the whole balloon
                for (int i = 0; i < 20; i++)
                {
                    (float sn, float c) = MathF.SinCos(i * MathF.Tau / 20);
                    s.Ball(-0.05f, c * 1.0f, sn * 0.98f, 0.17f, rim);
                }
                for (int side = -1; side <= 1; side += 2) s.Rope([V(-0.1f, 0.95f, side * 0.10f), V(-0.12f, 1.20f, side * 0.22f), V(-0.12f, 1.24f, side * 0.44f)], 0.10f, 0.05f, _ => rim);   // sprout
            });
            s.Tube(V(0, 0.98f, 0), V(0, 0.84f, 0), 0.30f, 0.36f, Gold);
            for (int i = 0; i < 4; i++)
            {
                (float sn, float c) = MathF.SinCos((i + 0.5f) * MathF.Tau / 4);
                s.Limb(V(c * 0.75f, 1.35f, sn * 0.75f), V(c * 0.40f, 0.35f, sn * 0.40f), 0.03f, 0.03f, M(0xe8d9b8));
            }
            // A passenger looks out of the basket
            s.In(Size(0.52f) * Move(0.02f, 0.10f, 0), () => Novelite(s, new Pose(-1, p.Breath, false, false), 0));
            s.Tube(V(0, -0.12f, 0), V(0, 0.30f, 0), 0.32f, 0.42f, t => (t * 4) % 1 < 0.3f ? M(0x7a4b2c) : M(0xbf8a4d));
            s.Ring(V(0, 0.30f, 0), Vector3.UnitY, 0.42f, 0.06f, M(0x8a4fc0));
            for (int i = 0; i < 3; i++)
            {
                (float sn, float c) = MathF.SinCos(i * MathF.Tau / 3 + 0.5f);
                s.Egg(c * 0.44f, 0.02f, sn * 0.44f, 0.10f, 0.14f, 0.10f, M(0xd9c79a));
            }
        });
        s.Muzzle = V(0.9f, 2, 0);
    }

    private static void PebbleSpike(Shape s, Pose p, int _)
    {
        Mat stone = M(0x5b4a78), shade = M(0x453763), pale = M(0x7a6799);
        float squash = p.Windup ? 0.80f : p.Fire ? 1.08f : p.Step >= 0 ? 1 + (p.Step % 2 == 0 ? 0.05f : -0.05f) : p.Breath ? 1.03f : 1;
        // Four spiked legs, so it scuttles where the ordinary Pebble hops
        for (int i = 0; i < 4; i++)
        {
            float side = i % 2 == 0 ? 1 : -1, x = i < 2 ? 0.38f : -0.42f, step = p.Swing * (i is 0 or 3 ? 1 : -1);
            Vector3 knee = V(x * 1.35f + step * 0.12f, 0.62f + MathF.Max(0, step) * 0.12f, side * 1.02f), foot = V(x * 1.7f + step * 0.22f, 0.02f + MathF.Max(0, step) * 0.12f, side * 1.22f);
            s.Limb(V(x, 0.40f, side * 0.55f), knee, 0.15f, 0.13f, shade);
            s.Tube(knee, foot, 0.14f, 0.02f, t => t > 0.55f ? M(0xff6fc4) : pale);
        }
        s.Dome(0, 0.10f, 0, 0.84f, 0.80f * squash, 0.78f, n => n.Y < 0.2f ? shade : MathF.Sin(n.X * 9) * MathF.Sin(n.Z * 8 + n.Y * 5) > 0.55f ? pale : stone);
        float hy = 0.80f * squash;
        for (int side = -1; side <= 1; side += 2)
        {
            s.In(Turn(-side * 18, 0, 0) * Move(0.74f, 0.10f + hy * 0.46f, side * 0.27f), () => s.Egg(0, 0, 0, 0.09f, 0.10f, 0.17f, n => n.X > 0 && n.Z * n.Z + n.Y * n.Y < 0.16f ? Black : Glow(p.Windup || p.Fire ? 0xffffff : 0xffd24a)));   // angry
            s.In(Turn(-side * 24, 0, 0) * Move(0.72f, 0.24f + hy * 0.46f, side * 0.27f), () => s.Box(0, 0, 0, 0.09f, 0.045f, 0.20f, 0.02f, shade));
            s.Tube(V(0.74f, 0.32f, side * 0.13f), V(0.82f, 0.18f, side * 0.13f), 0.05f, 0.01f, White);
        }
        // Spikes: they stand up to strike
        (float X, float Z, float Size, int Color)[] spikes = [(0.10f, 0, 0.62f, 0xff5fb8), (-0.28f, 0.34f, 0.52f, 0x9d6bff), (-0.28f, -0.34f, 0.52f, 0x9d6bff), (0.24f, 0.46f, 0.40f, 0x6fb7ff), (0.24f, -0.46f, 0.40f, 0x6fb7ff), (-0.62f, 0, 0.58f, 0xff5fb8), (-0.62f, 0.42f, 0.36f, 0x6fb7ff), (-0.62f, -0.42f, 0.36f, 0x6fb7ff)];
        foreach ((float x, float z, float size, int color) in spikes)
        {
            float y = 0.10f + hy * MathF.Sqrt(MathF.Max(0.05f, 1 - x * x / 0.70f - z * z / 0.62f)), high = size * (p.Fire ? 1.35f : p.Windup ? 0.75f : 1);
            s.In(Turn(z * 55, 0, -x * 50 + (p.Fire ? -10 : 8)) * Move(x, y, z), () => s.Tube(V(0, -0.12f, 0), V(0, high, 0), 0.16f, 0.015f, t => t > 0.62f ? Glow(color) : t > 0.35f ? M(color) : shade));
        }
        if (p.Fire) for (int i = 0; i < 3; i++) s.Tube(V(1.05f + i * 0.34f, 0, (i % 2 - 0.5f) * 0.24f), V(1.15f + i * 0.34f, 0.55f - i * 0.08f, (i % 2 - 0.5f) * 0.24f), 0.13f, 0.01f, t => t > 0.5f ? Glow(0xffb0e0) : M(0xff5fb8));
        s.Muzzle = V(1.1f, 0.2f, 0);
    }

    private static void JailbirdChick(Shape s, Pose p, int _)
    {
        s.In(Size(0.60f) * Move(0, 0.42f, 0), () => Jailbird(s, p, Ink(0x3f6fd0), Ink(0x5a90e6), Ink(0x86b9f7), M(0xfff3b0), Glow(0xffffff), Glow(0xffc23a), () =>
        {
            // Half an eggshell for a helmet
            s.Dome(-0.05f, 1.18f, 0, 0.52f, 0.44f, 0.52f, n => n.Y < 0.24f + 0.16f * MathF.Abs(MathF.Sin(MathF.Atan2(n.Z, n.X) * 4)) ? M(0xe6dcc8) : White);
        }));
        // The bomb it carries, fuse burning
        s.Limb(V(0, 0.62f, 0.05f), V(0, 0.40f, 0.05f), 0.035f, 0.035f, Steel);
        s.Ball(0.02f, 0.22f, 0, 0.25f, new Mat(0x2c2a38, Kind.Metal));
        s.Tube(V(0.10f, 0.40f, 0), V(0.16f, 0.50f, 0), 0.08f, 0.08f, DarkSteel);
        s.Limb(V(0.16f, 0.50f, 0), V(0.30f, 0.56f, 0), 0.03f, 0.03f, M(0xe8d9b8));
        s.Ball(0.33f, 0.57f, 0, p.Step % 2 == 0 || p.Breath ? 0.11f : 0.08f, Glow(p.Step % 2 == 0 ? 0xffffff : 0xffb03a));
        s.Muzzle = V(0.4f, 0.5f, 0);
    }

    private static void IronBall(Shape s, float x, float y, float z, float r, float swing)
    {
        s.Ball(x + swing, y, z, r, Metal(0x4b4f63));
        for (int i = 0; i < 4; i++) { float t = i / 4f; s.Ring(V(x + swing * (1 - t), y + r + 0.05f + t * 0.34f, z), i % 2 == 0 ? Vector3.UnitX : Vector3.UnitZ, 0.065f, 0.028f, Steel); }
    }

    private static void JailbirdWarden(Shape s, Pose p, int _)
    {
        float swing = p.Swing * 0.08f;
        s.In(Size(1.36f), () =>
        {
            Jailbird(s, p, Ink(0x2f4a3f), Ink(0x3f6a55), Ink(0x5c9474), Gold, Glow(0xffe27a), Glow(0xffc23a), () =>
            {
                // Peaked cap with a badge, and a jacket with buttons
                s.Tube(V(-0.05f, 1.26f, 0), V(-0.05f, 1.36f, 0), 0.40f, 0.42f, Black);
                s.Tube(V(-0.05f, 1.36f, 0), V(-0.07f, 1.52f, 0), 0.44f, 0.54f, M(0x2b3f7a));
                s.Egg(0.34f, 1.25f, 0, 0.26f, 0.045f, 0.34f, Black);
                s.Gem(0.44f, 1.42f, 0, 0.07f, 0.14f, 0.13f, _ => Glow(0xffd84a));
                for (int i = 0; i < 2; i++) s.Ball(0.57f - i * 0.04f, 0.58f - i * 0.15f, 0, 0.055f, Gold);
                s.Egg(0.52f, 0.72f, 0, 0.10f, 0.05f, 0.24f, M(0xf4efe2));   // moustache
            });
            s.Limb(V(0, 0.24f, 0), V(0, 0.10f, 0), 0.10f, 0.08f, Ink(0x2f4a3f));
        });
        if (!p.Fire) IronBall(s, 0.02f, -0.22f + (p.Windup ? 0.1f : 0), 0, 0.30f, swing);
        s.Ring(V(-0.30f, 0.32f, 0.55f), Vector3.UnitZ, 0.12f, 0.03f, Gold);   // keys
        for (int i = -1; i <= 1; i++) s.Limb(V(-0.30f + i * 0.07f, 0.20f, 0.55f), V(-0.30f + i * 0.12f, -0.04f, 0.55f), 0.03f, 0.04f, Gold);
        s.Muzzle = V(0.4f, 0.1f, 0);
    }

    private static void JailbirdStorm(Shape s, Pose p, int _)
    {
        int blink = Math.Max(0, p.Step);
        s.In(Size(1.28f), () => Jailbird(s, p, Ink(0x3a1f5e), Ink(0x55308a), Ink(0x7a48b8), Glow(p.Windup || p.Fire ? 0xffffff : 0xfff07a), Glow(p.Fire ? 0xffffff : 0xfff07a), Glow(0xe9c8ff), () =>
        {
            // A storm cloud for a mane
            s.Blend(0.10f, () =>
            {
                (float X, float Y, float Z, float R)[] puffs = [(-0.32f, 1.18f, 0, 0.32f), (-0.20f, 1.10f, 0.36f, 0.26f), (-0.20f, 1.10f, -0.36f, 0.26f), (-0.52f, 0.96f, 0.22f, 0.24f), (-0.52f, 0.96f, -0.22f, 0.24f), (-0.02f, 1.32f, 0, 0.22f)];
                foreach ((float x, float y, float z, float r) in puffs) s.Ball(x, y, z, r, M(y > 1.15f ? 0xc3b8dd : 0x9a8dbd));
            });
            Bolt(-0.42f, 1.34f, 0.30f, 22 + blink * 9);
            Bolt(-0.42f, 1.34f, -0.30f, 30 - blink * 7);
            if (p.Windup || p.Fire) s.Ball(0.82f, 0.68f, 0, p.Fire ? 0.12f : 0.20f, Glow(0xfff7b0));
        }));
        s.Muzzle = V(1.05f, 0.85f, 0);

        void Bolt(float x, float y, float z, float tilt) => s.In(Turn(z * 60, 0, tilt) * Move(x, y, z), () =>
        {
            s.Limb(V(0, 0, 0), V(0.11f, 0.20f, 0), 0.055f, 0.055f, Glow(0xfff07a));
            s.Limb(V(0.11f, 0.20f, 0), V(-0.06f, 0.26f, 0), 0.05f, 0.05f, Glow(0xfff07a));
            s.Limb(V(-0.06f, 0.26f, 0), V(0.08f, 0.52f, 0), 0.05f, 0.015f, Glow(0xffffff));
        });
    }


    // ================ Justice ================

    private static void GremHead(Shape s, bool shout)
    {
        // Origin is the middle of the head
        Mat dark = M(0x5a4a52);
        s.Blend(0.08f, () =>
        {
            s.Egg(0, 0, 0, 0.47f, 0.44f, 0.46f, n => n.X < 0.1f && n.Y > 0.72f ? dark : n.Y < -0.18f ? White : M(0xffcb62));
        });
        s.Egg(0.42f, 0.12f, 0.17f, 0.05f, 0.085f, 0.065f, Black);
        for (int k = -1; k <= 1; k += 2) s.In(Turn(k * 45, 0, 0) * Move(0.43f, 0.12f, -0.18f), () => s.Box(0, 0, 0, 0.035f, 0.12f, 0.028f, 0.01f, M(0x4a2a28)));
        s.Egg(0.45f, -0.08f, 0, 0.05f, shout ? 0.11f : 0.06f, 0.09f, M(0xd8606a));
        for (int side = -1; side <= 1; side += 2) s.Egg(0.32f, -0.06f, side * 0.33f, 0.06f, 0.07f, 0.09f, M(0xffa0a0));
    }

    private static void GremMech(Shape s, Pose p, int _)
    {
        Mat hull = Metal(0x46607e), light = Metal(0x7f9cc0), trim = M(0xff8a2a), dark = M(0x5a4a52);
        for (int side = -1; side <= 1; side += 2)
        {
            float step = p.Swing * side, lift = p.Step >= 0 ? MathF.Max(0, step) * 0.16f : 0;
            Vector3 hip = V(-0.05f, 0.98f, side * 0.34f), knee = V(-0.38f + step * 0.12f, 0.62f + lift, side * 0.44f), foot = V(0.05f + step * 0.32f, 0.12f + lift, side * 0.46f);
            s.Ball(hip.X, hip.Y, hip.Z, 0.20f, trim);
            s.Limb(hip, knee, 0.15f, 0.13f, hull);
            s.Limb(knee, foot, 0.12f, 0.10f, light);
            s.Ball(knee.X, knee.Y, knee.Z, 0.15f, DarkSteel);
            s.Box(foot.X + 0.12f, foot.Y - 0.02f, foot.Z, 0.34f, 0.10f, 0.20f, 0.06f, l => l.X > 0.18f ? trim : hull);
        }
        float back = p.Fire ? -0.10f : 0;
        s.In(Turn(p.Swing * 2, 0, p.Fire ? 4 : 0) * Move(back, 0.98f + p.Bob * 0.8f, 0), () =>
        {
            s.Tube(V(0, -0.02f, 0), V(0, 0.18f, 0), 0.32f, 0.42f, DarkSteel);
            // Cockpit tub, open at the top
            s.Blend(0.08f, () =>
            {
                s.Egg(0.05f, 0.42f, 0, 0.72f, 0.42f, 0.58f, n => n.Y > 0.42f ? light : n.X > 0.55f && MathF.Abs(n.Z) < 0.55f ? trim : hull);
                s.Box(-0.52f, 0.52f, 0, 0.26f, 0.34f, 0.42f, 0.08f, l => l.X < -0.2f && (l.Y + 5) % 0.16f < 0.06f ? Black : hull);
            });
            s.Ball(0.70f, 0.34f, 0, 0.12f, Glow(0xfff0a0));
            s.In(Move(0.12f, 1.02f, 0), () => GremHead(s, p.Fire || p.Windup));
            s.Ring(V(0.10f, 0.76f, 0), Vector3.UnitY, 0.50f, 0.065f, trim);
            s.Box(-0.46f, 1.12f, 0, 0.05f, 0.34f, 0.38f, 0.04f, light);   // seat back
            float wag = p.Swing * 0.10f;   // its tail hangs over the back
            s.Rope([V(-0.50f, 0.98f, 0), V(-0.80f, 1.12f, wag * 0.5f), V(-0.90f, 1.34f, wag)], 0.14f, 0.12f, _ => dark);
            s.Egg(-0.92f, 1.52f, wag, 0.16f, 0.24f, 0.24f, n => n.X < -0.2f && n.Y * n.Y + n.Z * n.Z < 0.4f ? M(0xffa63a) : dark);
            for (int side = -1; side <= 1; side += 2)
            {
                // Shoulder, twin autocannon below, missile box on top
                s.Limb(V(-0.10f, 0.52f, side * 0.50f), V(-0.05f, 0.52f, side * 0.86f), 0.15f, 0.17f, DarkSteel);
                s.Box(0.14f, 0.42f, side * 0.94f, 0.36f, 0.17f, 0.17f, 0.05f, l => l.X < -0.12f ? trim : hull);
                for (int k = -1; k <= 1; k += 2) s.Tube(V(0.45f, 0.42f + k * 0.075f, side * 0.94f), V(1.05f, 0.42f + k * 0.075f, side * 0.94f), 0.06f, 0.055f, Steel);
                s.Box(-0.05f, 0.80f, side * 0.90f, 0.28f, 0.17f, 0.20f, 0.03f, l => l.X > 0.24f ? (MathF.Abs(MathF.Abs(l.Z) - 0.09f) < 0.055f && MathF.Abs(MathF.Abs(l.Y) - 0.08f) < 0.05f ? M(0xff5146) : Black) : light);
                if (p.Fire) { s.Gem(1.20f, 0.42f, side * 0.94f, 0.34f, 0.17f, 0.17f, _ => Glow(0xffe98a)); s.Gem(1.16f, 0.42f, side * 0.94f, 0.14f, 0.26f, 0.26f, _ => Glow(0xffffff)); }
            }
        });
        s.Muzzle = V(1.2f, 1.4f, 0);
    }

    /// <summary>Engine with a flame that points backwards.</summary>
    private static void Engine(Shape s, Pose p, float x, float y, float z, float r, float len, Mat body)
    {
        s.Tube(V(x + len, y, z), V(x, y, z), r * 0.8f, r, body);
        s.Tube(V(x, y, z), V(x - r * 0.4f, y, z), r * 0.75f, r * 1.1f, DarkSteel);
        float jet = p.Step < 0 ? 1.2f : p.Step % 2 == 0 ? 2.6f : 2.0f;
        s.Limb(V(x - r * 0.4f, y, z), V(x - r * (0.6f + jet), y, z), r * 0.75f, r * 0.2f, t => Glow(t < 0.35f ? 0xffffff : t < 0.65f ? 0x9ff0ff : 0x4aa8ff));
    }

    private static void ChattiniDropship(Shape s, Pose p, int _)
    {
        Mat hull = Metal(0xe6ebf5), green = M(0x4fb878), deep = M(0x2c7d56);
        Mat fur = M(0xa8f0b8), dark = M(0x2c6248), pale = M(0x74cf92);
        s.In(Turn(p.Swing * 2, 0, p.Step >= 0 ? -5 : 0) * Move(0, 0.35f + p.Bob * 0.6f, 0), () =>
        {
            s.Box(-0.25f, 0.40f, 0, 1.02f, 0.46f, 0.62f, 0.16f, l => l.Y > 0.26f ? green : MathF.Abs(l.Z) > 0.5f && (l.X + 9) % 0.52f < 0.28f && l.Y is > -0.14f and < 0.12f ? Glow(0xffe08a) : l.Y < -0.26f ? deep : hull);
            s.Egg(0.88f, 0.26f, 0, 0.52f, 0.34f, 0.52f, n => n.Y > 0.2f ? green : hull);
            s.Box(-1.24f, 0.36f, 0, 0.07f, 0.34f, 0.46f, 0.03f, l => (l.Y + 5) % 0.2f < 0.07f ? DarkSteel : M(0xffc23a));   // loading ramp
            s.Box(-0.25f, 0.88f, 0, 0.5f, 0.05f, 0.30f, 0.03f, l => Cross(l.X, l.Z, 0.24f) ? M(0xe8304a) : White);
            // The pilot sits in an open cockpit with a headset
            s.Ring(V(0.72f, 0.60f, 0), V(-0.3f, 1, 0), 0.42f, 0.07f, deep);
            s.In(Size(0.80f) * Move(0.72f, 0.56f, 0), () => Chattini(s, p, fur, dark, pale, 18, () =>
            {
                s.Ring(V(-0.05f, 0.10f, 0), Vector3.UnitX, 0.60f, 0.05f, Black);
                for (int side = -1; side <= 1; side += 2) s.Ball(-0.02f, -0.05f, side * 0.62f, 0.15f, M(0xff8a2a));
                s.Limb(V(0, -0.12f, 0.62f), V(0.46f, -0.30f, 0.36f), 0.03f, 0.05f, Black);
            }));
            for (int side = -1; side <= 1; side += 2)
            {
                s.Box(-0.35f, 0.52f, side * 0.86f, 0.24f, 0.08f, 0.30f, 0.03f, green);
                s.In(Turn(0, 0, p.Step >= 0 ? -8 : 0) * Move(-0.35f, 0.52f, side * 1.16f), () => Engine(s, p, -0.40f, 0, 0, 0.24f, 0.80f, hull));
                s.Tube(V(-1.10f, 0.80f, side * 0.42f), V(-1.40f, 1.30f, side * 0.50f), 0.14f, 0.07f, t => t > 0.6f ? White : green);
            }
        });
        s.Muzzle = V(1.4f, 0.8f, 0);
    }

    private static void ChattiniValkyrie(Shape s, Pose p, int _)
    {
        Mat fur = M(0xffd27a), dark = M(0x8a4a1c), pale = M(0xe0a24a), red = M(0xf0503c), hull = Metal(0xf1ecdf);
        s.In(Turn(p.Swing * 3, 0, p.Fire ? 6 : -4) * Move(p.Fire ? -0.08f : 0, 0.42f + p.Bob * 0.6f, 0), () =>
        {
            s.Limb(V(-0.95f, 0.22f, 0), V(1.05f, 0.18f, 0), 0.30f, 0.15f, t => t > 0.86f ? red : t is > 0.62f and < 0.68f ? red : hull);
            s.Ring(V(0.06f, 0.42f, 0), V(-0.2f, 1, 0), 0.36f, 0.07f, red);
            s.In(Size(0.78f) * Move(0.05f, 0.42f, 0), () => Chattini(s, p, fur, dark, pale, 16, () =>
            {
                // Aviator cap, goggles and a scarf
                s.Dome(-0.04f, 0.20f, 0, 0.49f, 0.36f, 0.52f, _ => M(0x9a5a34));
                for (int side = -1; side <= 1; side += 2) s.Tube(V(0.30f, 0.40f, side * 0.17f), V(0.46f, 0.42f, side * 0.17f), 0.15f, 0.15f, t => t > 0.85f ? Glow(0x9fe8ff) : Gold);
            }));
            s.Limb(V(-0.24f, 0.55f, 0.1f), V(-0.85f, 0.70f + p.Swing * 0.06f, 0.05f), 0.10f, 0.13f, red);
            s.Box(-1.02f, 0.62f, 0, 0.18f, 0.32f, 0.05f, 0.03f, l => l.Y > 0.15f ? red : hull);
            for (int side = -1; side <= 1; side += 2)
            {
                s.In(Turn(-side * 7, side * 14, 0) * Move(-0.10f, 0.22f, side * 0.72f), () => s.Box(0, 0, 0, 0.40f, 0.05f, 0.60f, 0.03f, l => l.Z * side > 0.40f ? red : hull));
                s.Box(-1.02f, 0.30f, side * 0.36f, 0.16f, 0.04f, 0.26f, 0.02f, red);
                // Rocket pods: six red noses each
                s.In(Turn(0, 0, 4) * Move(0.12f, 0.36f, side * 1.02f), () =>
                {
                    s.Box(0, 0, 0, 0.42f, 0.23f, 0.29f, 0.05f, l => l.X < -0.30f ? red : l.X > 0.38f ? Black : hull);
                    for (int i = 0; i < 6; i++)
                    {
                        if (p.Fire && i % 2 == 0) continue;
                        s.Tube(V(0.30f, 0.09f - i / 3 * 0.18f, (i % 3 - 1) * 0.17f), V(0.60f, 0.09f - i / 3 * 0.18f, (i % 3 - 1) * 0.17f), 0.075f, 0.01f, t => t > 0.4f ? red : White);
                    }
                    if (p.Fire) { s.Gem(0.68f, 0, 0, 0.36f, 0.24f, 0.24f, _ => Glow(0xffb040)); s.Ball(-0.56f, 0, 0, 0.20f, M(0xf4f1ee)); }
                });
            }
            Engine(s, p, -1.12f, 0.20f, 0, 0.22f, 0.35f, hull);
        });
        s.Muzzle = V(0.8f, 0.8f, 0);
    }

    private static void ChattiniCruiser(Shape s, Pose p, int _)
    {
        Mat hull = Metal(0xeef1fa), navy = M(0x35508f), deep = M(0x24345f), red = M(0xe5344a);
        s.In(Turn(p.Swing * 1.2f, 0, 0) * Move(p.Fire ? -0.06f : 0, 0.55f + p.Bob * 0.5f, 0), () =>
        {
            // Long hull with a ram-shaped bow; navy below, white above, gold line between
            Mat Skin(float y) => y > 0.10f ? hull : y > 0.00f ? Gold : y > -0.22f ? navy : deep;
            s.Blend(0.12f, () =>
            {
                s.Egg(-0.10f, 0, 0, 1.75f, 0.46f, 0.62f, n => n.X > 0.80f ? red : MathF.Abs(n.Z) > 0.6f && (n.X * 6 + 60) % 1 < 0.4f && n.Y is > 0.30f and < 0.52f ? Glow(0xffe08a) : Skin(n.Y * 0.46f));
                s.Box(-1.10f, 0.04f, 0, 0.55f, 0.34f, 0.60f, 0.12f, l => Skin(l.Y + 0.04f));
            });
            // Deck and the captain's bridge
            s.Box(-0.20f, 0.40f, 0, 1.05f, 0.08f, 0.40f, 0.04f, M(0xc58a50));
            s.Box(-0.75f, 0.66f, 0, 0.42f, 0.26f, 0.38f, 0.06f, l => l.X > 0.30f && l.Y > -0.05f ? Glow(0x9fe8ff) : hull);
            s.In(Size(0.86f) * Move(-0.68f, 0.86f, 0), () => Chattini(s, p, M(0xc9d8f5), M(0x3d4f82), M(0x9db3e0), 16, () =>
            {
                s.Tube(V(-0.02f, 0.34f, 0), V(-0.02f, 0.46f, 0), 0.40f, 0.42f, Black);
                s.Tube(V(-0.02f, 0.46f, 0), V(-0.04f, 0.62f, 0), 0.44f, 0.54f, White);
                s.Egg(0.34f, 0.35f, 0, 0.24f, 0.04f, 0.32f, Black);
                s.Gem(0.44f, 0.52f, 0, 0.06f, 0.14f, 0.13f, _ => Glow(0xffd84a));
            }));
            // The great cannon in the bow and two turrets on deck
            s.Tube(V(1.30f, 0.10f, 0), V(1.92f, 0.10f, 0), 0.24f, 0.28f, t => t > 0.93f ? Glow(p.Windup || p.Fire ? 0xffffff : 0xff8a5a) : t > 0.7f ? Gold : DarkSteel);
            for (int i = 0; i < 2; i++)
                s.In(Move(0.15f + i * 0.60f, 0.54f - i * 0.06f, 0), () =>
                {
                    s.Dome(0, -0.04f, 0, 0.24f, 0.20f, 0.24f, _ => navy);
                    for (int side = -1; side <= 1; side += 2) s.Tube(V(0.12f, 0.06f, side * 0.09f), V(0.56f, 0.12f, side * 0.09f), 0.055f, 0.05f, Steel);
                });
            if (p.Fire) { s.Gem(2.05f, 0.10f, 0, 0.42f, 0.24f, 0.24f, _ => Glow(0xffd23f)); s.Gem(2.0f, 0.10f, 0, 0.18f, 0.40f, 0.40f, _ => Glow(0xffffff)); }
            for (int side = -1; side <= 1; side += 2)
            {
                s.In(Turn(-side * 8, side * 24, 0) * Move(-0.95f, 0.05f, side * 0.92f), () => s.Box(0, 0, 0, 0.36f, 0.06f, 0.42f, 0.03f, l => l.Z * side > 0.26f ? red : hull));
                Engine(s, p, -1.70f, 0.06f, side * 0.34f, 0.22f, 0.30f, navy);
                s.Tube(V(0.10f, -0.22f, side * 0.56f), V(0.75f, -0.22f, side * 0.50f), 0.09f, 0.08f, Steel);
            }
            s.Tube(V(-1.25f, 0.60f, 0), V(-1.25f, 1.55f, 0), 0.05f, 0.04f, DarkSteel);
            for (int i = 0; i < 3; i++) s.Box(-1.38f - i * 0.17f, 1.36f + MathF.Sin(i + p.Step) * 0.05f, 0, 0.10f, 0.16f, 0.03f, 0.01f, i == 1 ? White : red);
        });
        s.Muzzle = V(2.0f, 0.65f, 0);
    }
}
