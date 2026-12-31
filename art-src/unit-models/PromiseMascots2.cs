using System;
using System.Numerics;
using static Shape;

/// <summary>Promise, second half: IRyStocrat, Hooman and Sanallite.</summary>
public static partial class Mascots
{
    // ---- IRyStocrat: a stick figure with a happy face and a cap that is one line ----

    private static void IRySHead(Shape s, float r, bool lit, bool shout)
    {
        s.Egg(0, 0, 0, r, r, r, n =>
        {
            float z = MathF.Abs(n.Z);
            if (n.X > 0.1f)
            {
                if ((z - 0.38f) * (z - 0.38f) + (n.Y - 0.24f) * (n.Y - 0.24f) < 0.022f) return Black;
                float smile = MathF.Sqrt(n.Z * n.Z + (n.Y - 0.10f) * (n.Y - 0.10f));
                if (shout ? smile < 0.20f : n.Y < 0.06f && smile is > 0.19f and < 0.33f) return Black;
                if ((z - 0.68f) * (z - 0.68f) / 0.030f + (n.Y - 0.02f) * (n.Y - 0.02f) / 0.012f < 1) return M(0xffa0aa);
            }
            return lit ? Glow(0xfffbe8) : White;
        });
        s.Ring(V(0, r * 0.76f, 0), V(0, 1, 0.20f), r * 0.66f, r * 0.085f, Black);
        s.Limb(V(r * 0.30f, r * 0.88f, -r * 0.56f), V(r * 0.40f, r * 1.10f, -r * 1.56f), r * 0.10f, r * 0.085f, Black);
    }

    /// <summary>The whole figure, feet at the origin. arms: how high the hands are above the shoulders; reach: how far in front.</summary>
    private static void Doodle(Shape s, Pose p, Mat line, bool lit, bool walks, float arms, float reach)
    {
        const float thin = 0.045f;
        Vector3 hip = V(0, 0.52f, 0), neck = V(0, 1.12f, 0), chest = V(0, 0.98f, 0);
        s.Limb(hip, neck, thin, thin, line);
        for (int side = -1; side <= 1; side += 2)
        {
            float step = walks ? p.Swing * side : -0.35f, lift = walks && p.Step >= 0 ? MathF.Max(0, step) * 0.12f : 0;
            s.Limb(hip, V(step * 0.26f, 0.06f + lift, side * 0.22f), thin, thin, line);
            s.Limb(chest, V(0.10f + reach, 0.98f + arms, side * 0.56f), thin, thin, line);
        }
        s.In(Move(0.02f, 1.50f, 0), () => IRySHead(s, 0.46f, lit, p.Fire));
    }

    private static void Crystal(Shape s, float x, float y, float z, float size, int color) =>
        s.Gem(x, y, z, 0.13f * size, 0.24f * size, 0.13f * size, n => n.X + n.Y * 0.5f > 0.45f ? Glow(0xffffff) : Glow(color));

    /// <summary>A crystal of hope floats over each hand.</summary>
    private static void IRyStocrat(Shape s, Pose p, int _)
    {
        float arms = p.Fire ? 0.52f : p.Windup ? 0.30f : -0.06f + p.Swing * 0.05f, reach = p.Fire ? 0.16f : 0;
        s.In(Turn(0, 0, p.Fire ? 5 : 0) * Move(0, p.Bob, 0), () =>
        {
            Doodle(s, p, Black, false, true, arms, reach);
            for (int side = -1; side <= 1; side += 2)
                Crystal(s, 0.12f + reach, 1.30f + arms + (p.Breath ? 0.05f : 0) + p.Swing * side * 0.04f, side * 0.64f, p.Fire ? 1.35f : 1, p.Fire ? 0xffffff : side > 0 ? 0x6fcaff : 0xff78c8);
        });
        s.Muzzle = V(0.8f, 1.6f, 0);
    }

    /// <summary>Two of them in one: a larger figure drawn in light, with an angel's wing and a demon's.</summary>
    private static void Seraph(Shape s, Pose p, int _)
    {
        Mat wine = M(0x7a2f62);
        float beat = p.Swing * 0.20f + (p.Fire ? 0.25f : p.Windup ? -0.25f : p.Breath ? 0.06f : 0);
        s.In(Size(1.22f) * Turn(0, 0, p.Step >= 0 ? -7 : 0) * Move(0, 0.34f + p.Bob * 1.3f, 0), () =>
        {
            Doodle(s, p, Glow(0xffd257), true, false, p.Fire ? 0.10f : p.Windup ? 0.34f : -0.08f, p.Fire ? 0.52f : 0);
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 4; i++)
                {
                    float a = 0.95f - i * 0.42f + beat, len = 1.05f - i * 0.12f;
                    Vector3 root = V(-0.10f, 0.98f, side * 0.06f), tip = V(-0.34f, 0.98f + MathF.Sin(a) * len, side * (0.10f + MathF.Cos(a) * len));
                    if (side > 0) s.Limb(root, tip, 0.12f, 0.08f, t => t > 0.70f ? Glow(0xbfe9ff) : White);
                    else s.Tube(root, tip, 0.14f, 0.02f, t => t > 0.55f ? Glow(0xff78c8) : wine);
                }
            s.Ring(V(-0.04f, 2.16f, 0), V(-0.15f, 1, 0), 0.28f, 0.05f, Glow(0xffc94a));
            if (p.Fire) for (int side = -1; side <= 1; side += 2) s.Gem(0.78f, 1.10f, side * 0.50f, 0.32f, 0.15f, 0.15f, _ => Glow(0xffffff));
        });
        s.Muzzle = V(1.1f, 1.7f, 0);
    }

    // ---- Hooman: an owl in a hooded cape ----

    private sealed record Plumage(Mat Hood, Mat Trim, Mat Hem, Mat Face, Mat Belly, Mat Bow, Mat Feet);
    private static readonly Plumage Owl = new(M(0xb09c92), M(0x6a564e), M(0x8a746a), M(0xfffcf6), M(0xfaf4ea), M(0x54403c), M(0x74503c));
    private static readonly Plumage Dark = new(Ink(0x453a52), M(0x8a2c52), Ink(0x2a2234), M(0xd9cde6), M(0x8d7f9c), M(0xb0303c), M(0x54404c));

    /// <summary>Where the hood is open, like a heart.</summary>
    private static bool OwlFace(Vector3 n) => n.X > 0.1f && n.Z * n.Z + (n.Y - 0.04f) * (n.Y - 0.04f) * 1.05f < 0.66f && n.Y < 0.44f + MathF.Abs(n.Z) * 0.50f;

    /// <summary>Head around the origin: face, hood with its two points, feathers on top.</summary>
    private static void OwlHead(Shape s, float r, Plumage c, Func<Vector3, Mat?> eyes)
    {
        s.Egg(0, 0, 0, r, r * 0.94f, r * 1.08f, n => OwlFace(n) ? eyes(n) ?? c.Face : OwlFace(n * 0.90f) ? c.Trim : c.Hood);
        s.Tube(V(r * 0.92f, 0, 0), V(r * 1.10f, -r * 0.34f, 0), r * 0.17f, r * 0.03f, M(0x4a3c40));
        for (int side = -1; side <= 1; side += 2)
        {
            s.Tube(V(0, r * 0.56f, side * r * 0.62f), V(r * 0.04f, r * 0.98f, side * r * 1.26f), r * 0.34f, r * 0.05f, c.Hood);
            s.In(Turn(side * 26, 0, 10) * Move(-r * 0.08f, r * 0.80f, side * r * 0.10f), () => s.Egg(0, r * 0.50f, 0, r * 0.09f, r * 0.52f, r * 0.24f, n => n.Y > 0.40f ? c.Trim : Frac(n.Y * 2.4f + MathF.Abs(n.Z) * 0.8f) < 0.38f ? c.Hood : M(0xe6dccb)));
        }
    }

    private static Mat? DotEyes(Vector3 n) { float z = MathF.Abs(n.Z) - 0.38f; return z * z + (n.Y - 0.14f) * (n.Y - 0.14f) < 0.030f ? Black : null; }

    private static void Bow(Shape s, float x, float y, float size, Mat m)
    {
        for (int side = -1; side <= 1; side += 2) s.Tube(V(x, y, side * size * 0.15f), V(x - size * 0.1f, y + size * 0.05f, side * size), size * 0.16f, size * 0.52f, m);
        s.Ball(x + size * 0.08f, y, 0, size * 0.32f, m);
    }

    /// <summary>Feet on the ground, belly, cape that is open in front, bow and head.</summary>
    private static void HoomanBody(Shape s, Pose p, Plumage c, Func<Vector3, Mat?> eyes, Action? held)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            float step = p.Swing * side, lift = p.Step >= 0 ? MathF.Max(0, step) * 0.10f : 0;
            s.Egg(0.10f + step * 0.18f, 0.08f + lift, side * 0.20f, 0.20f, 0.08f, 0.14f, c.Feet);
        }
        s.In(Turn(p.Step >= 0 ? p.Swing * 5 : 0, 0, p.Windup ? 7 : p.Fire ? -12 : p.Step >= 0 ? -5 : 0) * Move(p.Fire ? 0.12f : 0, p.Bob, 0), () =>
        {
            s.Egg(0.02f, 0.52f, 0, 0.44f, 0.44f, 0.46f, n =>
                n.X > 0 && n.Y is > 0.10f and < 0.36f && Frac(n.Z * 1.8f + 0.5f) < 0.45f ? c.Trim : n.X > 0 && n.Z * n.Z < 0.42f ? c.Belly : c.Hood);
            s.Dome(-0.05f, 0.50f, 0, 0.56f, 0.72f, 0.62f, n =>
            {
                if (n.X > 0 && MathF.Abs(n.Z) < 0.58f - n.Y * 0.9f) return c.Belly;
                float zigzag = MathF.Abs(Frac(MathF.Atan2(n.Z, n.X) * 2.2f) - 0.5f) * 2;
                return n.Y < 0.12f ? c.Trim : n.Y is > 0.20f and < 0.48f ? n.Y < 0.22f + zigzag * 0.24f ? c.Belly : c.Trim : c.Hood;
            });
            Bow(s, 0.46f, 0.92f, 0.24f, c.Bow);
            s.In(Move(0.02f, 1.32f, 0), () => OwlHead(s, 0.50f, c, eyes));
            s.Limb(V(0.02f, 0.70f, -0.50f), V(0.10f, 0.42f - p.Swing * 0.04f, -0.68f), 0.13f, 0.06f, c.Belly);
            if (held == null) s.Limb(V(0.02f, 0.70f, 0.50f), V(0.10f, 0.42f + p.Swing * 0.04f, 0.68f), 0.13f, 0.06f, c.Belly);
            else held();
        });
    }

    private static readonly Mat Leather = M(0x4a2a2c), LeatherRed = M(0x7d3a36), Fuller = M(0x4a1c12);

    /// <summary>The golden dagger, held at the origin and pointing along X: broad blade with a dark groove.</summary>
    private static void Dagger(Shape s, bool flash)
    {
        Mat edge = flash ? Glow(0xffe58a) : Gold;
        s.Limb(V(-0.17f, 0, 0), V(0.10f, 0, 0), 0.055f, 0.045f, Gold);
        s.Egg(-0.20f, 0, 0, 0.05f, 0.07f, 0.08f, Gold);
        s.Box(0.13f, 0, 0, 0.045f, 0.045f, 0.22f, 0.02f, Gold);
        for (int side = -1; side <= 1; side += 2) s.Ball(0.11f, 0, side * 0.22f, 0.06f, Gold);
        s.Box(0.27f, 0, 0, 0.12f, 0.035f, 0.145f, 0.02f, l => MathF.Abs(l.Z) < 0.075f ? Fuller : edge);
        s.Gem(0.52f, 0, 0, 0.42f, 0.045f, 0.19f, n => n.X < 0.30f && MathF.Abs(n.Z) < 0.34f - MathF.Max(0, n.X) ? Fuller : edge);
    }

    /// <summary>Silent as an owl, with a golden dagger.</summary>
    private static void Hooman(Shape s, Pose p, int _)
    {
        HoomanBody(s, p, Owl, DotEyes, () =>
        {
            float swing = p.Windup ? -75 : p.Fire ? 58 : -6 + p.Swing * 6;
            s.Limb(V(0.02f, 0.72f, 0.48f), V(0.30f, 0.66f, 0.62f), 0.13f, 0.08f, Owl.Belly);
            s.In(Turn(0, swing, p.Windup ? 34 : p.Fire ? -4 : 24) * Move(0.34f, 0.68f, 0.64f), () => Dagger(s, p.Fire));
            // Its sheath on the other hip
            s.In(Turn(0, 0, 38) * Move(-0.16f, 0.52f, -0.62f), () => s.Box(0, 0, 0, 0.27f, 0.09f, 0.05f, 0.02f, l => l.X < -0.17f ? Gold : l.X < 0.06f ? LeatherRed : Leather));
        });
        s.Muzzle = V(1.1f, 0.8f, 0.2f);
    }

    /// <summary>The same owl after two of them shared one bad dream. Do not look into its eyes.</summary>
    private static void Nightmare(Shape s, Pose p, int _)
    {
        const int red = 0xff3f5e;
        s.In(Size(1.30f), () =>
        {
            HoomanBody(s, p, Dark, n =>
            {
                float z = MathF.Abs(n.Z) - 0.38f, d = MathF.Sqrt(z * z + (n.Y - 0.14f) * (n.Y - 0.14f));
                return d < 0.10f ? Glow(0xffffff) : d < 0.19f ? Glow(red) : d < 0.25f ? new Mat(0x2a1830) : d < 0.34f ? Glow(p.Fire || p.Windup ? 0xffffff : red) : null;
            }, null);
            if (p.Fire) for (int i = 0; i < 3; i++) s.Ring(V(0.86f + i * 0.17f, 1.30f, 0), Vector3.UnitX, 0.12f + i * 0.12f, 0.04f, Glow(i % 2 == 0 ? 0xffffff : red));
        });
        s.Muzzle = V(1.2f, 1.8f, 0);
    }

    /// <summary>A small one on its own wings, with a spyglass.</summary>
    private static void HoomanLookout(Shape s, Pose p, int _)
    {
        Mat teal = M(0x3fa3ae);
        float flap = p.Step switch { 0 => 34, 1 => 4, 2 => -26, 3 => 4, _ => p.Breath ? 16 : 2 };
        s.In(Size(1.15f) * Turn(0, 0, p.Step >= 0 ? 4 : 10) * Move(0, 0.16f + p.Bob, 0), () =>
        {
            s.Box(0, 0.44f, 0, 0.38f, 0.40f, 0.44f, 0.30f, l =>
            {
                float z = MathF.Abs(l.Z);
                if (l.X > 0.10f && z is > 0.12f and < 0.22f && l.Y is > 0.08f and < 0.18f) return Black;
                if (l.X > 0.10f && l.Z * l.Z / 0.11f + (l.Y - 0.10f) * (l.Y - 0.10f) / 0.045f < 1) return Owl.Face;
                if (l.Y < -0.14f) return Owl.Belly;
                return l.Y < -0.07f && Frac(MathF.Atan2(l.Z, l.X) * 2.4f) < 0.5f ? Owl.Belly : l.X > 0.10f && l.Z * l.Z / 0.15f + (l.Y - 0.10f) * (l.Y - 0.10f) / 0.070f < 1 ? Owl.Trim : Owl.Hood;
            });
            for (int side = -1; side <= 1; side += 2)
            {
                s.Tube(V(0, 0.72f, side * 0.28f), V(0.02f, 0.96f, side * 0.44f), 0.14f, 0.03f, Owl.Hood);
                s.In(Turn(side * 24, 0, 0) * Move(-0.02f, 0.80f, side * 0.04f), () => s.Egg(0, 0.17f, 0, 0.05f, 0.19f, 0.10f, n => n.Y > 0.3f ? Owl.Trim : M(0xe6dccb)));
                s.In(Turn(-side * flap, 0, 0) * Move(-0.06f, 0.48f, side * 0.40f), () => s.Egg(0, 0, side * 0.28f, 0.21f, 0.06f, 0.34f, n => n.Z * side > 0.55f ? Owl.Trim : Owl.Hood));
                s.Egg(0.12f, 0.03f, side * 0.14f, 0.12f, 0.06f, 0.09f, Owl.Feet);
            }
            s.Tube(V(0.40f, 0.50f, 0), V(0.48f, 0.40f, 0), 0.06f, 0.01f, M(0x4a3c40));
            Bow(s, 0.42f, 0.24f, 0.18f, teal);
            // Spyglass at its side
            s.In(Turn(0, 0, -8) * Move(0.34f, 0.34f, 0.36f), () => { s.Tube(V(0, 0, 0), V(0.22f, 0, 0), 0.055f, 0.055f, M(0x8a5a34)); s.Tube(V(0.20f, 0, 0), V(0.46f, 0, 0), 0.07f, 0.085f, t => t > 0.7f ? Glow(0x9ff0ff) : Gold); });
        });
        s.Muzzle = V(0.6f, 0.9f, 0);
    }

    // ---- Sanallite: a dog that is a loaf of bread ----

    private static readonly Mat Crust = M(0xc47f3c), CrustDark = M(0x9a5c2a), CrustLight = M(0xe6ae66), Crumb = M(0xfbeed2);

    /// <summary>The cut end of the loaf is the face. Around the origin, looking along X. small: only what still shows from far away.</summary>
    private static void BreadFace(Shape s, float r, bool shout, bool small)
    {
        s.Egg(0, 0, 0, r * 0.30f, r * 0.98f, r, n =>
        {
            float z = MathF.Abs(n.Z);
            if (small) return (z - 0.42f) * (z - 0.42f) + (n.Y - 0.12f) * (n.Y - 0.12f) < 0.036f ? Black : z < 0.16f && n.Y is > -0.48f and < -0.18f ? M(0xf2606a) : (z - 0.38f) * (z - 0.38f) / 0.05f + (n.Y - 0.56f) * (n.Y - 0.56f) / 0.02f < 1 ? CrustLight : Crumb;
            if ((z - 0.30f) * (z - 0.30f) / 0.022f + (n.Y - 0.42f) * (n.Y - 0.42f) / 0.010f < 1) return CrustLight;   // brows
            if ((z - 0.38f) * (z - 0.38f) + (n.Y - 0.10f) * (n.Y - 0.10f) < 0.020f) return Black;
            if ((z - 0.66f) * (z - 0.66f) / 0.030f + (n.Y + 0.14f) * (n.Y + 0.14f) / 0.016f < 1) return M(0xffb79c);
            if (shout && n.Z * n.Z / 0.07f + (n.Y + 0.32f) * (n.Y + 0.32f) / 0.05f < 1) return M(0x8a2c34);
            if (!shout && z < 0.13f && n.Y is > -0.40f and < -0.20f) return M(0xf2606a);   // tongue
            if (z < 0.20f && MathF.Abs(n.Y + 0.14f - z * 0.35f) < 0.05f) return Black;
            return Crumb;
        });
        s.Egg(r * 0.27f, -r * 0.02f, 0, r * 0.08f, r * 0.08f, r * (small ? 0.15f : 0.11f), Black);
        for (int side = -1; side <= 1; side += 2) s.In(Turn(-side * 14, 0, 0) * Move(-r * 0.10f, r * 0.52f, side * r * 0.86f), () => s.Egg(0, -r * 0.34f, side * r * 0.10f, r * 0.26f, r * 0.56f, r * 0.24f, Crust));   // ears of crust
    }

    /// <summary>The whole dog, paws on the ground: a short loaf, four stubs, a tail like a cinnamon roll and an antenna on its head.</summary>
    private static void SanalliteBody(Shape s, Pose p, bool small, bool walks, bool shout, bool lit)
    {
        const float x0 = -0.74f, x1 = 0.66f, y = 0.60f, r = 0.52f, top = y + r * 1.32f;
        for (int fx = -1; fx <= 1; fx += 2)
            for (int side = -1; side <= 1; side += 2)
            {
                float step = walks ? p.Swing * side * fx : 0, lift = walks && p.Step >= 0 ? MathF.Max(0, step) * 0.07f : 0, x = fx > 0 ? 0.50f : -0.56f;
                s.Limb(V(x, 0.36f, side * 0.38f), V(x + step * 0.10f + 0.03f, 0.16f + lift, side * 0.45f), 0.18f, 0.16f, Crust);
                s.Egg(x + 0.10f + step * 0.10f, 0.11f + lift, side * 0.46f, 0.18f, 0.10f, 0.15f, Crumb);
            }
        s.In(Turn(0, 0, p.Windup ? 6 : p.Fire ? -3 : 0) * Move(p.Fire ? -0.08f : 0, p.Bob * 0.5f, 0), () =>
        {
            s.Blend(0.08f, () =>
            {
                // The front is cut flat: that is where the face goes
                s.Limb(V(x0 + r * 0.75f, y + r * 0.30f, 0), V(x1 - r, y + r * 0.30f, 0), r * 0.98f, r * 1.02f, Crust);
                s.Tube(V(x1 - r * 1.2f, y + r * 0.30f, 0), V(x1, y + r * 0.30f, 0), r * 1.02f, r * 1.04f, Crust);
                s.Box((x0 + x1) / 2, y - r * 0.30f, 0, (x1 - x0) / 2, r * 0.55f, r * 0.86f, r * 0.24f, l => l.Y < -r * 0.25f ? CrustDark : Crust);
            });
            for (int i = 0; i < 3; i++) { float x = 0.36f - i * 0.17f; s.Rope([V(x + 0.05f, top - 0.13f, -0.34f), V(x, top + 0.01f, 0), V(x + 0.05f, top - 0.13f, 0.34f)], 0.035f, 0.035f, _ => CrustLight); }
            // The antenna: a ring lying on a thin stalk
            Mat signal = lit ? Glow(0xffffff) : Glow(0xff5fc0);
            s.In(Turn(-6, 0, p.Step >= 0 ? 10 + p.Swing * 6 : p.Breath ? 4 : 0) * Move(0.40f, top - 0.04f, -0.12f), () =>
            {
                float ring = small ? 0.44f : 0.30f;
                s.Limb(V(0, 0, 0), V(0, 0.28f, 0), 0.035f, 0.03f, signal);
                s.Ring(V(ring * 0.75f, 0.36f, 0), V(-0.25f, 1, 0.10f), ring, small ? 0.05f : 0.032f, signal);   // the stalk holds it at its rear edge
            });
            s.In(Move(x1, y + 0.13f, 0), () => BreadFace(s, 0.55f, shout, small));
            s.Limb(V(x0 + 0.10f, y + 0.34f, 0), V(x0 - 0.02f, y + 0.52f, 0), 0.12f, 0.12f, Crust);
            s.In(Turn(0, p.Swing * 16, 0) * Move(x0 - 0.04f, y + 0.62f, 0), () =>
            {
                s.Tube(V(0, 0, -0.12f), V(0, 0, 0.12f), 0.21f, 0.21f, t => t is < 0.08f or > 0.92f ? Crumb : Crust);
                for (int side = -1; side <= 1; side += 2) s.Ring(V(0, 0, side * 0.12f), Vector3.UnitZ, 0.11f, 0.028f, CrustDark);
            });
        });
    }

    /// <summary>It is slow, but what it spits out is fresh from the oven.</summary>
    private static void Sanallite(Shape s, Pose p, int _)
    {
        SanalliteBody(s, p, false, true, p.Windup || p.Fire, false);
        if (p.Fire) BunShape(s, 1.10f, 0.52f, 0, 0.25f, 20);
        s.Muzzle = V(1.1f, 0.5f, 0);
    }

    private static void BunShape(Shape s, float x, float y, float z, float r, float roll) => s.In(Turn(0, 0, -roll) * Move(x, y, z), () =>
        s.Egg(0, 0, 0, r, r * 0.92f, r, n => n.Y > 0.2f && MathF.Min(MathF.Abs(n.X), MathF.Abs(n.Z)) < 0.17f ? Glow(0xffe27a) : n.Y < -0.35f ? CrustDark : Crust));

    private static void Bun(Shape s, Pose p, int _)
    {
        float hop = p.Step is 0 or 2 ? 0.10f : 0;
        BunShape(s, 0, 0.32f + hop, 0, 0.32f, Math.Max(0, p.Step) * 90);
        for (int i = 0; i < 3; i++) s.Gem(-0.42f - i * 0.17f, 0.24f + hop + (i % 2) * 0.16f, (i - 1) * 0.10f, 0.10f - i * 0.02f, 0.10f - i * 0.02f, 0.08f, _ => Glow(i == 0 ? 0xffe27a : 0xff9a3a));
        s.Muzzle = V(0.3f, 0.3f, 0);
    }

    /// <summary>What it leaves behind in flight: a striped ribbon of galaxy that waves in steps, with stars drifting back along it.</summary>
    private static void GalaxyTrail(Shape s, Pose p, float x, float y, float half, float piece, int pieces)
    {
        if (p.Step < 0) return;
        int[] stripes = [0xff8ad2, 0xc06cf2, 0x7a4fe0, 0x4a52d0, 0x6fcaff];
        for (int i = 0; i < pieces; i++)
        {
            int run = i + 4 - p.Step;
            float up = ((i + p.Step) % 2 == 0 ? 0.5f : -0.5f) * half * 0.24f, star = run % 4 == 0 ? half * (0.55f - run / 4 % 3 * 0.5f) : run % 4 == 2 ? half * (run / 4 % 3 * 0.5f - 0.65f) : 9;
            s.Box(x - (i + 0.5f) * piece, y + up, 0, piece * 0.5f + 0.01f, half * 0.10f, half, 0, l =>
            {
                float a = MathF.Abs(l.X), b = MathF.Abs(l.Z - star);
                if (a < 0.035f && b < half * 0.22f || b < 0.035f && a < half * 0.22f) return Glow(0xffffff);
                return Glow(stripes[Math.Clamp((int)((l.Z / half * 0.5f + 0.5f) * stripes.Length), 0, stripes.Length - 1)]);
            });
        }
        for (int i = 0; i < 3; i++)   // sparks beside it
            s.Gem(x - piece * ((i * 2 + p.Step) % pieces + 0.5f), y + half * 0.3f, (i % 2 == 0 ? 1 : -1) * half * 1.35f, half * 0.13f, half * 0.13f, half * 0.13f, _ => Glow(0xffffff));
    }

    /// <summary>The same dog, as big as a ship. The small ones live under its ears.</summary>
    private static void BigSanallite(Shape s, Pose p, int _)
    {
        s.In(Turn(p.Swing * 1.2f, 0, 0) * Move(0, 0.24f + p.Bob * 0.5f, 0), () =>
        {
            GalaxyTrail(s, p, -1.10f, 0.96f, 0.70f, 0.36f, 6);
            s.In(Size(1.80f), () => SanalliteBody(s, p, false, true, p.Fire, p.Windup || p.Fire));
            if (p.Fire) for (int side = -1; side <= 1; side += 2) s.In(Size(0.42f) * Move(1.10f, 0.86f, side * 1.36f), () => SanalliteBody(s, new Pose(-1, false, false, false), true, false, false, false));
        });
        s.Muzzle = V(1.0f, 1.0f, 0.9f);
    }

    private static void SanallitePup(Shape s, Pose p, int _)
    {
        s.In(Turn(p.Swing * 8, 0, 0) * Move(0, 0.24f + p.Bob, 0), () =>
        {
            GalaxyTrail(s, p, -0.32f, 0.32f, 0.26f, 0.19f, 5);
            s.In(Size(0.58f), () => SanalliteBody(s, p, true, true, false, false));
            if (p.Fire) s.Gem(0.62f, 0.34f, 0, 0.20f, 0.11f, 0.11f, _ => Glow(0xffe27a));
        });
        s.Muzzle = V(0.6f, 0.5f, 0);
    }
}
