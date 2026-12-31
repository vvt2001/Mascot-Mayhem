using System;
using System.Linq;
using System.Numerics;
using static Shape;

public static partial class Mascots
{
    /// <summary>A mascot that stands in a building. Looks along X like every unit.</summary>
    public static void Guest(Shape s, string id, int step) => All.First(u => u.Id == id).Build(s, new Pose(step, false, false, false), 0);
}

/// <summary>
/// Promise: pale blue stone, roofs of teal, gold ribs and crystals of hope, half blue and half pink.
/// Each building belongs to one of the five: nature, chaos, time, civilization, space, or to hope.
/// </summary>
public static partial class Buildings
{
    private static Building[] Promise =>
    [
        new("pro_hq", 4, 4, 8, 1, true, WorldTree),
        new("pro_pylon", 2, 2, 8, 1, true, HopeCrystal),
        new("pro_gas", 3, 2, 8, 1, true, StardustSiphon),
        new("pro_gate", 3, 3, 8, 1, true, HourGate),
        new("pro_forge", 3, 2, 8, 1, true, ChaosForge),
        new("pro_cannon", 2, 2, 8, 1, true, Sundial, 4),
        new("pro_core", 3, 2, 8, 1, true, ClockworkCore),
        new("pro_battery", 2, 2, 8, 1, true, HaloFountain),
        new("pro_robo", 3, 3, 8, 1, true, StarBakery),
        new("pro_support", 3, 2, 8, 1, true, StarMill),
        new("pro_stargate", 3, 3, 8, 1, true, CometHangar),
        new("pro_beacon", 3, 2, 8, 1, true, Orrery),
        new("pro_citadel", 3, 2, 8, 1, true, ChaosGym),
        new("pro_archives", 3, 2, 8, 1, true, TwilightChapel),
        new("pro_observatory", 3, 2, 8, 1, true, OwlObservatory),
        new("pro_tribunal", 3, 2, 8, 1, true, GrandClocktower),
    ];

    // ---- What they share ----

    private const int HopeBlue = 0x6fcaff, HopePink = 0xff78c8;
    private static readonly Func<Vector3, Mat> Azure = Bricks(0xd3e4f0, 0x93b1c9, 0xeaf5fb, 0.5f, 0.28f), TealTiles = Tiles(0x2f97a3, 0x1b6279);
    private static readonly Mat Trim = M(0xf4fafd), Teal = M(0x2f97a3), TealDark = M(0x1b6279), TealLight = M(0x63c4c4), Loaf = M(0xc98543), LoafDark = M(0x99592a), LoafLight = M(0xecb872), Crumbs = M(0xfbeed2), Night = new(0x241f4d);

    private static void PromisePad(Shape s, float hx, float hz, int seed) => Pad(s, hx, hz, 0xb4cbd8, 0x7f9fb4, seed);

    /// <summary>Blue on the left, pink on the right, with a bright edge.</summary>
    private static void Hope(Shape s, float x, float y, float z, float r, float h) => s.Gem(x, y, z, r, h, r, n =>
        MathF.Abs(n.X) < 0.10f ? Glow(0xffffff) : n.X < 0 ? Glow(n.Y > 0.30f ? 0xc4ecff : n.X < -0.45f ? 0x3f9ae8 : HopeBlue) : Glow(n.Y > 0.30f ? 0xffd0ec : n.X > 0.45f ? 0xe0509f : HopePink));

    private static Mat ClockFace(float x, float y, float hour, float minute, Mat face)
    {
        float r = MathF.Sqrt(x * x + y * y);
        if (r > 0.86f) return Gold;
        bool Hand(float turn, float length, float width)
        {
            (float sn, float c) = MathF.SinCos(turn * MathF.Tau);
            float along = y * c + x * sn, across = MathF.Abs(x * c - y * sn);
            return along > -0.05f && along < length && across < width;
        }
        if (r < 0.12f || Hand(hour, 0.46f, 0.13f) || Hand(minute, 0.70f, 0.10f)) return Glow(0x231d2e);
        float a = MathF.Atan2(y, x) / MathF.Tau * 12;
        return r > 0.68f && MathF.Abs(a - MathF.Round(a)) < 0.17f ? M(0x3a6fc4) : face;
    }

    /// <summary>A clock face that looks at the viewer.</summary>
    private static void Clock(Shape s, float x, float y, float z, float r, float hour, float minute, Mat? face = null) =>
        s.Egg(x, y, z, r, r, 0.10f, n => ClockFace(n.X, n.Y, hour, minute, face ?? M(0xfbfdff)));

    private static void Die(Shape s, float r, Mat body, Mat pips) => s.Box(0, 0, 0, r, r, r, r * 0.18f, l =>
    {
        Vector3 a = Vector3.Abs(l) / r;
        (float u, float v, int side) = a.X > a.Y && a.X > a.Z ? (l.Y / r, l.Z / r, 3) : a.Y > a.Z ? (l.X / r, l.Z / r, 1) : (l.X / r, l.Y / r, 5);
        bool Pip(float px, float py) => (u - px) * (u - px) + (v - py) * (v - py) < 0.055f;
        return side == 1 ? u * u + v * v < 0.10f ? pips : body : Pip(0, 0) || Pip(-0.5f, -0.5f) || Pip(0.5f, 0.5f) || side == 5 && (Pip(-0.5f, 0.5f) || Pip(0.5f, -0.5f)) ? pips : body;
    });

    /// <summary>Feathers or the ribs of a demon's wing, spread to one side (-1 or 1), in the plane of the picture.</summary>
    private static void HopeWing(Shape s, float x, float y, float z, int side, float size, float beat, bool angel)
    {
        for (int i = 0; i < 4; i++)
        {
            float a = 1.05f - i * 0.40f + beat, len = (1.0f - i * 0.13f) * size;
            Vector3 root = V(x, y, z), tip = V(x + side * MathF.Cos(a) * len, y + MathF.Sin(a) * len, z + 0.03f * i);
            if (angel) s.Limb(root, tip, 0.11f * size + 0.03f, 0.08f * size + 0.02f, t => t > 0.66f ? Glow(0xaee2ff) : White);
            else s.Tube(root, tip, 0.15f * size + 0.02f, 0.02f, t => t > 0.58f ? Glow(HopePink) : M(0x7a2f62));
        }
    }

    /// <summary>A sprout with two leaves, on roofs and in beds.</summary>
    private static void Sprig(Shape s, float x, float y, float z, float size)
    {
        s.Limb(V(x, y, z), V(x, y + 0.20f * size, z), 0.05f * size, 0.04f * size, Leaf);
        for (int side = -1; side <= 1; side += 2) s.In(Turn(0, 0, side * 28) * Move(x, y + 0.20f * size, z), () => s.Egg(side * 0.24f * size, 0, 0, 0.25f * size, 0.06f * size, 0.15f * size, n => MathF.Abs(n.Z) < 0.2f ? M(0xa6e59a) : M(0x4fbd78)));
    }

    /// <summary>Promise builds with light: a frame of it climbs while hands of a clock run around the ground.</summary>
    private static void WarpIn(Shape s, float hx, float hz, float top, int stage)
    {
        for (int i = 0; i < 4; i++)
        {
            float x = (i % 2 * 2 - 1) * hx * 0.96f, z = (i / 2 * 2 - 1) * hz * 0.96f;
            s.Tube(V(x, 0, z), V(x, 0.18f, z), 0.17f, 0.13f, Gold);
            s.Tube(V(x, 0.15f, z), V(x, top + 0.06f, z), 0.04f, 0.04f, Glow(0x9fe8ff));
            Hope(s, x, top + 0.28f, z, 0.15f, 0.27f);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            s.Tube(V(-hx * 0.96f, top + 0.06f, side * hz * 0.96f), V(hx * 0.96f, top + 0.06f, side * hz * 0.96f), 0.035f, 0.035f, Glow(0x9fe8ff));
            s.Tube(V(side * hx * 0.96f, top + 0.06f, -hz * 0.96f), V(side * hx * 0.96f, top + 0.06f, hz * 0.96f), 0.035f, 0.035f, Glow(0x9fe8ff));
        }
        // The clock of light lies over the place; it moves on with every stage
        float r = MathF.Min(hx, hz) * 0.62f;
        s.Ring(V(0, top + 0.10f, 0), Vector3.UnitY, r, 0.045f, Glow(0xffe27a));
        foreach ((float turn, float len) in new[] { (stage * 0.33f + 0.05f, 0.9f), (stage * 0.08f + 0.55f, 0.55f) })
            s.Tube(V(0, top + 0.10f, 0), V(MathF.Sin(turn * MathF.Tau) * r * len, top + 0.10f, -MathF.Cos(turn * MathF.Tau) * r * len), 0.05f, 0.03f, Glow(0xffffff));
    }

    // ---- Nature: the headquarters, where Saplings grow ----

    private static void WorldTree(Shape s, int f, int _)
    {
        const float hz = 1.88f * Deep;
        PromisePad(s, 1.9f, hz, 301);
        s.Tube(V(0, 0.10f, 0.02f), V(0, 0.34f, 0.02f), 1.72f, 1.62f, t => t > 0.8f ? Trim : M(0xa9c3d3));
        s.Ring(V(0, 0.35f, 0.02f), Vector3.UnitY, 1.50f, 0.05f, Gold);
        Mat bark = M(0xb07a4c), barkDark = M(0x875836), barkLight = M(0xd2a06a);
        Mat Bark(Vector3 n) { float a = MathF.Atan2(n.Z, n.X) * 5 + n.Y * 1.4f; float w = a - MathF.Floor(a); return w < 0.22f ? barkDark : w > 0.82f ? barkLight : bark; }
        s.Blend(0.22f, () =>
        {
            s.Egg(0, 0.95f, -0.25f, 0.86f, 1.10f, 0.78f, Bark);
            s.Tube(V(0, 1.2f, -0.28f), V(0, 2.5f, -0.40f), 0.62f, 0.46f, bark);
            for (int i = 0; i < 7; i++)
            {
                float a = i * MathF.Tau / 7 + 0.35f;
                s.Limb(V(MathF.Cos(a) * 0.55f, 0.75f, -0.25f + MathF.Sin(a) * 0.5f), V(MathF.Cos(a) * 1.35f, 0.32f, -0.12f + MathF.Sin(a) * 1.20f), 0.25f, 0.10f, i % 2 == 0 ? bark : barkLight);
            }
            for (int side = -1; side <= 1; side += 2) s.Limb(V(side * 0.2f, 2.2f, -0.35f), V(side * 1.05f, 2.95f, -0.25f), 0.27f, 0.16f, bark);
        });
        // Crown: clumps of leaves, lighter on top
        (float X, float Y, float Z, float R)[] clumps = [(0, 3.35f, -0.60f, 1.02f), (-1.02f, 2.95f, -0.35f, 0.78f), (1.05f, 2.98f, -0.35f, 0.76f), (-0.52f, 2.92f, 0.32f, 0.66f), (0.58f, 2.90f, 0.30f, 0.66f), (-0.55f, 3.72f, -0.70f, 0.66f), (0.62f, 3.70f, -0.75f, 0.62f), (0, 3.95f, -0.75f, 0.55f), (-1.45f, 2.62f, -0.15f, 0.44f), (1.48f, 2.64f, -0.15f, 0.44f)];
        foreach ((float x, float y, float z, float r) in clumps)
            s.Egg(x, y, z, r, r * 0.80f, r, n =>
            {
                float leaf = MathF.Sin(n.X * 7 * r + x * 9) * MathF.Sin(n.Y * 8 * r + y * 5) * MathF.Sin(n.Z * 7 * r + 1.3f);
                return n.Y < -0.42f ? M(0x2c8064) : leaf > 0.30f ? M(0xa9ecab) : leaf < -0.34f ? M(0x35987a) : n.Y > 0.35f ? M(0x7fdc9f) : M(0x55c08c);
            });
        // Young Saplings hang in it, ripe when they glow
        (float X, float Y, float Z)[] fruit = [(-1.36f, 2.10f, 0.62f), (1.34f, 2.02f, 0.66f), (-0.72f, 2.16f, 1.12f), (0.78f, 2.06f, 1.12f)];
        for (int i = 0; i < fruit.Length; i++)
        {
            (float x, float y, float z) = fruit[i];
            float sway = MathF.Sin((f + i * 2) * MathF.PI / 4) * 0.05f;
            s.Limb(V(x, y + 0.62f, z - 0.20f), V(x + sway, y + 0.10f, z), 0.035f, 0.035f, Leaf);
            s.In(Size(0.42f) * Turn(0, -90, 0) * Move(x + sway, y - 0.36f, z), () => Mascots.Guest(s, "sapling", -1));
        }
        // The door, with the clock of the council above it
        s.Tube(V(0, 0.30f, 0.40f), V(0, 0.42f, 0.40f), 0.62f, 0.62f, Trim);
        s.Box(0, 0.70f, 0.50f, 0.34f, 0.40f, 0.16f, 0.05f, p => p.Z > 0.05f && MathF.Abs(p.X) < 0.24f && p.Y < 0.28f ? MathF.Abs(p.X) < 0.03f ? Gold : Teal : Gold);
        s.In(Turn(-12, 0, 0) * Move(0, 1.58f, 0.44f), () => { s.Ring(V(0, 0, 0), Vector3.UnitZ, 0.42f, 0.075f, Gold); Clock(s, 0, 0, 0, 0.42f, 0.30f + f / 96f, f / 8f); });
        // Lamps with hope in them, steps, beds
        for (int side = -1; side <= 1; side += 2)
        {
            s.Tube(V(side * 1.12f, 0.30f, 1.12f), V(side * 1.12f, 0.78f, 1.12f), 0.10f, 0.08f, Trim);
            s.Tube(V(side * 1.12f, 0.76f, 1.12f), V(side * 1.12f, 0.84f, 1.12f), 0.17f, 0.17f, Gold);
            Hope(s, side * 1.12f, 1.12f + MathF.Sin((f + (side > 0 ? 4 : 0)) * MathF.PI / 4) * 0.04f, 1.12f, 0.16f, 0.27f);
            Sprig(s, side * 1.55f, 0.12f, 1.55f, 1.3f);
            Sprig(s, side * 1.62f, 0.12f, 0.55f, 1.0f);
        }
        for (int i = 0; i < 3; i++) s.Box(0, 0.29f - i * 0.08f, 1.50f + i * 0.16f, 0.46f + i * 0.07f, 0.05f, 0.14f, 0.02f, i % 2 == 0 ? Trim : M(0xbfd5e2));
        Meadow(s, 1.92f, hz + 0.02f, 307, 15);
    }

    // ---- Hope: supply and the field that powers the rest ----

    private static void HopeCrystal(Shape s, int f, int _)
    {
        const float hz = 0.9f * Deep;
        PromisePad(s, 0.92f, hz, 311);
        s.Tube(V(0, 0.08f, 0), V(0, 0.28f, 0), 0.80f, 0.72f, t => t > 0.75f ? Trim : M(0xa9c3d3));
        s.Ring(V(0, 0.29f, 0), Vector3.UnitY, 0.60f, 0.05f, Gold);
        s.Egg(0, 0.28f, 0, 0.54f, 0.05f, 0.54f, n => { float w = MathF.Sqrt(n.X * n.X + n.Z * n.Z) * 3 - f / 8f * 1.5f; w = w / 1.5f - MathF.Floor(w / 1.5f); return Glow(w < 0.30f ? 0x9fe0ff : 0x3a63c0); });
        for (int i = 0; i < 4; i++)
        {
            (float sn, float c) = MathF.SinCos((i + 0.5f) * MathF.Tau / 4);
            s.Rope([V(c * 0.66f, 0.18f, sn * 0.66f), V(c * 0.74f, 0.58f, sn * 0.72f), V(c * 0.56f, 0.92f, sn * 0.54f)], 0.10f, 0.03f, t => t > 0.55f ? Gold : Trim);
        }
        float bob = MathF.Sin(f * MathF.PI / 4) * 0.05f;
        Hope(s, 0, 1.52f + bob, 0, 0.48f, 0.94f);
        // Halo and little horns: angel and demon at once
        s.Ring(V(0, 2.58f + bob, 0), V(0, 1, 0.12f), 0.28f, 0.045f, Glow(0xffd873));
        for (int i = 0; i < 4; i++) { float a = (i + f / 8f) * MathF.Tau / 4; s.Gem(MathF.Cos(a) * 0.70f, 1.40f + MathF.Sin(a * 2) * 0.10f, MathF.Sin(a) * 0.64f, 0.08f, 0.15f, 0.08f, _ => Glow(i % 2 == 0 ? 0xc4ecff : 0xffd0ec)); }
        Meadow(s, 0.94f, hz + 0.02f, 313, 8);
    }

    // ---- Space: kirameki drawn up as stardust ----

    private static void StardustSiphon(Shape s, int f, int _)
    {
        const float hz = 0.86f * Deep;
        PromisePad(s, 1.4f, hz, 317);
        s.Tube(V(-0.36f, 0, 0), V(-0.36f, 0.42f, 0), 0.90f, 0.84f, t => t > 0.74f ? Gold : Azure(V(t * 3, t * 0.42f, 0)));
        s.In(Move(-0.36f, 0, 0), () => Pool(s, 0.45f, 0.70f, 0.70f, f));
        for (int i = 0; i < 3; i++)
        {
            (float sn, float c) = MathF.SinCos((i + 0.25f) * MathF.Tau / 3 + 0.55f);
            s.Rope([V(-0.36f + c * 0.98f, 0.10f, sn * 0.92f), V(-0.36f + c * 1.00f, 0.80f, sn * 0.88f), V(-0.36f + c * 0.66f, 1.24f, sn * 0.56f)], 0.10f, 0.07f, t => t > 0.72f ? Gold : Trim);
        }
        // Stardust winds up into a planet of glass
        for (int i = 0; i < 9; i++) { float t = (i + f / 8f * 3) % 9 / 9, a = t * 9; s.Ball(-0.36f + MathF.Cos(a) * 0.30f * (1 - t * 0.6f), 0.50f + t * 0.62f, MathF.Sin(a) * 0.30f * (1 - t * 0.6f), 0.085f * (1 - t * 0.4f), t < 0.4f ? Pink : t < 0.75f ? Glow(0xc88cff) : Glow(0xffffff)); }
        s.Ball(-0.36f, 1.56f, 0, 0.54f, M(0x5b3fc0));
        s.Egg(-0.36f, 1.56f, 0, 0.55f, 0.55f, 0.55f, n =>
        {
            float band = n.Y * 3.2f + MathF.Sin(n.X * 3 + f * MathF.PI / 4) * 0.35f;
            return n.X * n.X * 1.5f + (n.Y - 0.5f) * (n.Y - 0.5f) < 0.05f && n.Z > 0 ? Glow(0xffffff) : band > 1.2f ? Glow(0xff9ada) : band > 0.1f ? Glow(0xc06cf2) : band > -1.2f ? Glow(0x7a4fe0) : Glow(0x4a52d0);
        });
        s.Ring(V(-0.36f, 1.56f, 0), V(0.22f, 1, 0.30f), 0.80f, 0.055f, Gold);
        // Bottles of it, ready for the oven
        for (int i = 0; i < 2; i++)
        {
            float x = 0.86f + i * 0.02f, z = -0.42f + i * 0.86f, h = i == 0 ? 1.02f : 0.72f;
            s.Tube(V(x, 0.10f, z), V(x, h, z), 0.29f, 0.29f, t => t < 0.12f ? Gold : t > 0.92f ? Gold : (t * 4 + f / 8f) % 1 < 0.22f ? Glow(0xffc4ee) : t > 0.55f ? Glow(0xff8ad2) : Glow(0x8a5bea));
            s.Dome(x, h, z, 0.29f, 0.20f, 0.29f, _ => Metal(0xe2f0fa));
            s.Ball(x, h + 0.22f, z, 0.08f, Gold);
        }
        s.Rope([V(0.10f, 1.30f, 0.16f), V(0.52f, 1.26f, 0.02f), V(0.86f, 1.24f, -0.38f)], 0.065f, 0.065f, t => (t * 5) % 1 < 0.25f ? Gold : Trim);
        s.Rope([V(0.36f, 0.30f, 0.66f), V(0.62f, 0.28f, 0.72f), V(0.86f, 0.30f, 0.50f)], 0.075f, 0.075f, _ => Trim);
        if (f % 4 == 2) Star(s, 0.12f, 1.98f, 0.30f, 0.22f, Glow(0xffffff));
        Meadow(s, 1.42f, hz + 0.02f, 331, 11);
    }

    // ---- Time: the gate through which the troops arrive ----

    private static void HourGate(Shape s, int f, int _)
    {
        const float hz = 1.38f * Deep;
        PromisePad(s, 1.4f, hz, 337);
        for (int i = 0; i < 3; i++) s.Box(0, 0.16f + i * 0.13f, -0.18f - i * 0.10f, 1.26f - i * 0.10f, 0.10f, 0.98f - i * 0.16f, 0.02f, p => p.Y > 0.05f ? Trim : M(0xa9c3d3));
        s.Box(0, 0.47f, 0.20f, 0.42f, 0.03f, 0.62f, 0.01f, p => MathF.Abs(p.X) > 0.34f ? Gold : Teal);
        for (int i = 0; i < 3; i++) s.Box(0, 0.36f - i * 0.12f, 0.92f + i * 0.15f, 0.42f, 0.03f, 0.10f, 0.01f, p => MathF.Abs(p.X) > 0.34f ? Gold : Teal);
        s.In(Turn(-8, 0, 0) * Move(0, 1.62f, -0.38f), () =>
        {
            const float r = 1.02f;
            s.Tube(V(0, 0, -0.17f), V(0, 0, 0.10f), r + 0.20f, r + 0.20f, t => t > 0.80f ? Trim : Azure(V(t, 0.5f, 0)));
            s.Ring(V(0, 0, 0.12f), Vector3.UnitZ, r + 0.17f, 0.06f, Gold);
            s.Ring(V(0, 0, 0.12f), Vector3.UnitZ, r - 0.08f, 0.055f, Gold);
            for (int i = 0; i < 12; i++) s.In(Turn(0, 0, -i * 30) * Move(0, 0, 0.12f), () => s.Box(0, r + 0.045f, 0, i % 3 == 0 ? 0.07f : 0.045f, 0.075f, 0.04f, 0.01f, i * 2 / 3 == f ? Glow(0xffffff) : i % 3 == 0 ? Glow(0x3f9ae8) : M(0x4a78b8)));
            // Behind the dial another hour of another day
            s.Egg(0, 0, 0.10f, r - 0.08f, r - 0.08f, 0.05f, n =>
            {
                float d = MathF.Sqrt(n.X * n.X + n.Y * n.Y), a = MathF.Atan2(n.Y, n.X) / MathF.Tau * 3 + d * 2.1f - f / 8f, w = a - MathF.Floor(a);
                if (d < 0.16f) return Glow(0xffffff);
                if (Hash((int)((n.X + 2) * 9) * 57 + (int)((n.Y + 2) * 9)) % 19 == 0) return Glow(0xffffff);
                return Glow(w < 0.22f ? 0xffd0ec : w < 0.45f ? 0xe07ad8 : w < 0.72f ? 0x7a5be0 : 0x3a4fc0);
            });
        });
        // Pillars of hope on both sides, and the leaves of the tree around the ring
        for (int side = -1; side <= 1; side += 2)
        {
            s.Tube(V(side * 1.14f, 0.10f, 0.62f), V(side * 1.14f, 1.10f, 0.62f), 0.19f, 0.15f, t => t is < 0.12f or > 0.90f ? Gold : (t * 5) % 1 < 0.2f ? M(0x93b1c9) : Trim);
            Hope(s, side * 1.14f, 1.50f + MathF.Sin((f + (side > 0 ? 4 : 0)) * MathF.PI / 4) * 0.05f, 0.62f, 0.18f, 0.32f);
            Vine(s, [V(side * 1.20f, 0.45f, -0.20f), V(side * 1.24f, 1.20f, -0.22f), V(side * 1.18f, 2.05f, -0.28f)], 340 + side);
        }
        Hope(s, 0, 3.02f, -0.52f, 0.15f, 0.24f);
        Meadow(s, 1.42f, hz + 0.02f, 347, 12);
    }

    // ---- Chaos: the forge is a die, and luck is the fire in it ----

    private static void ChaosForge(Shape s, int f, int _)
    {
        const float hz = 0.86f * Deep;
        PromisePad(s, 1.4f, hz, 349);
        s.Box(-0.58f, 0.52f, -0.32f, 0.74f, 0.46f, 0.58f, 0.03f, Azure);
        s.In(Turn(0, 90, 0) * Move(-0.58f, 0.96f, -0.32f), () => s.Roof(0, 0, 0, 0.72f, 0.58f, 0.84f, TealTiles));
        s.In(Turn(0, 90, 0) * Move(-0.58f, 1.52f, -0.32f), () => s.Box(0, 0, 0, 0.06f, 0.05f, 0.88f, 0.02f, Gold));
        s.Box(-0.58f, 0.46f, 0.28f, 0.26f, 0.38f, 0.05f, 0.02f, p => MathF.Abs(p.X) > 0.20f || p.Y > 0.31f ? Gold : new Mat(0x3a1a28));
        s.Tube(V(-1.02f, 1.0f, -0.55f), V(-1.02f, 1.95f, -0.55f), 0.19f, 0.16f, t => t > 0.86f ? Gold : (t * 5) % 1 < 0.2f ? M(0x93b1c9) : Trim);
        Steam(s, -1.02f, 2.02f, -0.55f, f, 8, 0.75f, 0.22f, M(0xffd1c4), M(0xfff2ec), 3);
        // The furnace: fire behind every pip
        int fire = f % 2 == 0 ? 0xffe27a : 0xffb03a;
        s.Box(0.62f, 0.16f, -0.20f, 0.66f, 0.12f, 0.62f, 0.03f, Trim);
        s.In(Turn(0, 24, 0) * Move(0.62f, 0.84f, -0.22f), () => Die(s, 0.56f, M(0xdf3a40), Glow(fire)));
        for (int i = 0; i < 3; i++) { float t = (f / 8f + i / 3f) % 1; s.Limb(V(0.62f + (i - 1) * 0.10f, 1.40f, -0.22f), V(0.62f + (i - 1) * 0.16f, 1.52f + MathF.Sin(t * MathF.PI) * 0.36f, -0.22f), 0.13f, 0.03f, u => Glow(u < 0.4f ? 0xfff3a8 : 0xff8a3a)); }
        // Anvil and hammer
        float up = f % 4 switch { 0 => 58, 1 => 30, 2 => -8, _ => 24 };
        s.Tube(V(-0.12f, 0.08f, 0.66f), V(-0.12f, 0.34f, 0.66f), 0.20f, 0.16f, WoodDark);
        s.Box(-0.12f, 0.42f, 0.66f, 0.26f, 0.09f, 0.14f, 0.03f, Iron); s.Tube(V(-0.36f, 0.44f, 0.66f), V(-0.58f, 0.44f, 0.66f), 0.09f, 0.02f, Iron);
        s.In(Turn(0, 0, up) * Move(0.46f, 0.52f, 0.72f), () => { s.Tube(V(0, 0, 0), V(-0.54f, 0, 0), 0.045f, 0.045f, Wood); s.Box(-0.54f, 0.02f, 0, 0.09f, 0.17f, 0.10f, 0.02f, Gold); });
        if (f % 4 == 2) { Star(s, -0.12f, 0.62f, 0.80f, 0.30f, Glow(0xfff3a8)); s.Ball(-0.42f, 0.78f, 0.80f, 0.06f, Glow(0xffb03a)); s.Ball(0.16f, 0.82f, 0.80f, 0.06f, Glow(0xffb03a)); }
        s.In(Turn(0, 32, 0) * Move(-1.10f, 0.26f, 0.70f), () => Die(s, 0.16f, White, M(0xdf3a40)));
        s.In(Turn(0, -14, 0) * Move(-0.78f, 0.24f, 0.88f), () => Die(s, 0.14f, M(0xdf3a40), White));
        Meadow(s, 1.42f, hz + 0.02f, 353, 11);
    }

    // ---- Time: a dial that shoots the light it gathers ----

    private static void Sundial(Shape s, int f, int _)
    {
        const float hz = 0.9f * Deep;
        int shot = f - 8;   // 0 to 3 while it fires
        PromisePad(s, 0.92f, hz, 359);
        s.Tube(V(0, 0.08f, 0), V(0, 0.52f, 0), 0.58f, 0.44f, t => t < 0.18f ? Gold : Azure(V(t * 3, t * 0.5f, 0)));
        s.In(Turn(22, 0, 0) * Move(0, 0.66f, 0.02f), () =>
        {
            s.Tube(V(0, -0.08f, 0), V(0, 0.06f, 0), 0.82f, 0.82f, t => t > 0.55f ? Gold : M(0xc08a35));
            s.Egg(0, 0.07f, 0, 0.72f, 0.03f, 0.72f, n =>
            {
                float r = MathF.Sqrt(n.X * n.X + n.Z * n.Z), a = MathF.Atan2(n.Z, n.X) / MathF.Tau * 12;
                float shade = MathF.Atan2(n.Z, n.X) / MathF.Tau * 8 - f; shade -= MathF.Round(shade / 8) * 8;
                return shot < 0 && r < 0.62f && MathF.Abs(shade) < 0.45f ? M(0x7f9fc4) : r > 0.70f && MathF.Abs(a - MathF.Round(a)) < 0.17f ? M(0x3a6fc4) : Trim;
            });
            for (int side = -1; side <= 1; side += 2) s.Rope([V(side * 0.74f, 0.05f, 0), V(side * 0.70f, 0.42f, 0), V(side * 0.46f, 0.66f, 0)], 0.075f, 0.04f, _ => Gold);
        });
        float bob = shot < 0 ? MathF.Sin(f * MathF.PI / 4) * 0.05f : 0, r = shot switch { 0 => 0.38f, 1 => 0.50f, 2 => 0.44f, 3 => 0.34f, _ => 0.32f };
        Mat core = Glow(shot is 0 or 1 or 2 ? 0xffffff : 0xffe27a), ray = Glow(shot is 1 or 2 ? 0xfff3a8 : 0xffb03a);
        s.In(Turn(0, 0, f * 5.625f) * Move(0, 1.56f + bob, 0), () =>
        {
            s.Ball(0, 0, 0, r, core);
            for (int i = 0; i < 8; i++) s.In(Turn(0, 0, i * 45), () => s.Tube(V(0, r + 0.05f, 0), V(0, r + (i % 2 == 0 ? 0.32f : 0.20f) * (shot == 1 ? 1.4f : 1), 0), 0.10f, 0.01f, ray));
        });
        if (shot is 1 or 2) s.Ring(V(0, 1.56f, 0), V(0, 0.2f, 1), 0.86f, 0.05f, Glow(0xfff3a8));
        Sprig(s, -0.72f, 0.12f, 0.72f, 0.8f); Sprig(s, 0.74f, 0.12f, 0.66f, 0.7f);
        Meadow(s, 0.94f, hz + 0.02f, 367, 8);
    }

    // ---- Time: the movement that wakes the Kronies ----

    private static void ClockworkCore(Shape s, int f, int _)
    {
        const float hz = 0.86f * Deep;
        PromisePad(s, 1.4f, hz, 373);
        s.Box(0, 0.34f, -0.08f, 1.24f, 0.28f, 0.74f, 0.04f, Azure);
        s.Box(0, 0.64f, -0.08f, 1.30f, 0.05f, 0.80f, 0.02f, p => MathF.Abs(p.X) > 1.18f || p.Z > 0.68f ? Gold : (p.X + 20) % 0.34f < 0.09f ? TealDark : Teal);
        // A pocket watch without its lid stands on the hall
        s.In(Turn(-14, 0, 0) * Move(0, 1.50f, -0.20f), () =>
        {
            s.Tube(V(0, 0, -0.22f), V(0, 0, 0.06f), 0.94f, 0.94f, t => t > 0.75f ? Gold : M(0xc08a35));
            s.Tube(V(0, 0, 0), V(0, 0, 0.075f), 0.80f, 0.80f, M(0x24446e));
            s.Tube(V(0, 0.92f, -0.08f), V(0, 1.10f, -0.08f), 0.11f, 0.11f, Gold);
            s.Ring(V(0, 1.26f, -0.08f), Vector3.UnitZ, 0.17f, 0.05f, Gold);
            float step = f * 5.625f;
            s.In(Turn(0, 0, step) * Move(-0.24f, -0.20f, 0.12f), () => Gear(s, 0.40f, 0.05f, 8, Metal(0xf6c651), M(0xc97a2c)));
            s.In(Turn(0, 0, -step * 8 / 6 + 14) * Move(0.38f, 0.18f, 0.12f), () => Gear(s, 0.27f, 0.05f, 6, Metal(0xbfd6ee), Teal));
            s.In(Turn(0, 0, step + 8) * Move(-0.26f, 0.46f, 0.12f), () => Gear(s, 0.18f, 0.05f, 4, Metal(0xe59a5c), Gold));
            s.Ball(0.38f, 0.18f, 0.20f, 0.10f, Glow(0xff6a8a));
            s.Ball(-0.24f, -0.20f, 0.20f, 0.12f, Glow(f % 4 < 2 ? 0xffffff : 0x9fe8ff));
        });
        for (int side = -1; side <= 1; side += 2)
        {
            s.Tube(V(side * 1.10f, 0.60f, 0.32f), V(side * 1.10f, 1.02f, 0.32f), 0.15f, 0.12f, Trim);
            Hope(s, side * 1.10f, 1.32f + MathF.Sin((f + (side > 0 ? 4 : 0)) * MathF.PI / 4) * 0.04f, 0.32f, 0.15f, 0.25f);
            s.Box(side * 0.72f, 0.36f, 0.67f, 0.18f, 0.13f, 0.04f, 0.02f, p => MathF.Abs(p.X) < 0.03f ? Gold : Glow(0x9fe8ff));
        }
        // The key that winds it
        s.In(Turn(0, 0, 0) * Move(0, 0.34f, 0.70f), () => { s.Box(0, -0.02f, 0, 0.24f, 0.26f, 0.05f, 0.03f, p => MathF.Abs(p.X) > 0.18f || p.Y > 0.20f ? Gold : TealDark); });
        Meadow(s, 1.42f, hz + 0.02f, 379, 11);
    }

    // ---- Hope: water that gives the shields back ----

    private static void HaloFountain(Shape s, int f, int _)
    {
        const float hz = 0.9f * Deep;
        PromisePad(s, 0.92f, hz, 383);
        s.Tube(V(0, 0.06f, 0), V(0, 0.36f, 0), 0.80f, 0.84f, t => t > 0.78f ? Trim : M(0xa9c3d3));
        s.Ring(V(0, 0.37f, 0), Vector3.UnitY, 0.76f, 0.06f, Gold);
        s.Egg(0, 0.35f, 0, 0.70f, 0.05f, 0.70f, n => MathF.Sin(n.X * 8 + f * MathF.PI / 4) * MathF.Sin(n.Z * 7 - f * MathF.PI / 4) > 0.45f ? Glow(0x9fe8ff) : Glow(0x3f9ae0));
        s.Tube(V(0, 0.30f, 0), V(0, 1.06f, 0), 0.22f, 0.16f, t => t is > 0.80f or < 0.25f ? Gold : Trim);
        s.Tube(V(0, 1.02f, 0), V(0, 1.18f, 0), 0.20f, 0.40f, Trim);
        s.Ring(V(0, 1.18f, 0), Vector3.UnitY, 0.38f, 0.045f, Gold);
        s.Egg(0, 1.17f, 0, 0.34f, 0.04f, 0.34f, Glow(0x6fcaff));
        for (int i = 0; i < 4; i++)
        {
            (float sn, float c) = MathF.SinCos((i < 2 ? 32 + i * 116 : 212 + (i - 2) * 116) * MathF.PI / 180);
            s.Rope([V(c * 0.38f, 1.18f, sn * 0.38f), V(c * 0.52f, 1.08f, sn * 0.52f), V(c * 0.60f, 0.76f, sn * 0.60f), V(c * 0.63f, 0.38f, sn * 0.63f)], 0.055f, 0.075f, t => { float w = t * 2.5f - f / 4f; return Glow(w - MathF.Floor(w) < 0.45f ? 0xffffff : 0x9fe0ff); });
            s.Egg(c * 0.63f, 0.38f, sn * 0.63f, 0.14f, 0.05f, 0.12f, Glow(0xffffff));
        }
        float beat = MathF.Sin(f * MathF.PI / 4) * 0.10f;
        HopeWing(s, -0.12f, 1.36f, -0.12f, -1, 0.92f, beat, true);
        HopeWing(s, 0.12f, 1.36f, -0.12f, 1, 0.92f, beat, false);
        Hope(s, 0, 1.62f, 0.02f, 0.21f, 0.40f);
        s.Ring(V(0, 2.22f + beat * 0.4f, 0), V(0, 1, 0.15f), 0.30f, 0.05f, Glow(0xffd873));
        Meadow(s, 0.94f, hz + 0.02f, 389, 8);
    }

    // ---- Space: the bakery, where Sanallites come out of the oven ----

    private static void StarBakery(Shape s, int f, int _)
    {
        const float hz = 1.38f * Deep;
        PromisePad(s, 1.4f, hz, 397);
        s.Box(0, 0.20f, -0.32f, 1.30f, 0.14f, 1.10f, 0.03f, Azure);
        // The house is a loaf with a slice cut off
        s.Blend(0.10f, () =>
        {
            s.Limb(V(0, 1.22f, -1.00f), V(0, 1.22f, -0.15f), 0.80f, 0.86f, Loaf);
            s.Tube(V(0, 1.22f, -0.55f), V(0, 1.22f, 0.52f), 0.90f, 0.92f, Loaf);
            s.Box(0, 0.80f, -0.30f, 1.00f, 0.52f, 0.82f, 0.14f, p => p.Y < -0.36f ? LoafDark : Loaf);
        });
        s.Blend(0.06f, () =>
        {
            s.Tube(V(0, 1.22f, 0.46f), V(0, 1.22f, 0.60f), 0.80f, 0.80f, Crumbs);
            s.Box(0, 0.80f, 0.53f, 0.86f, 0.46f, 0.07f, 0.03f, Crumbs);
        });
        for (int i = 0; i < 3; i++) s.Rope([V(-0.62f, 1.86f, -0.85f + i * 0.44f), V(0, 2.16f, -0.72f + i * 0.44f), V(0.62f, 1.86f, -0.85f + i * 0.44f)], 0.07f, 0.07f, _ => LoafLight);
        // Oven door with an arch, window, awning
        int heat = f % 2 == 0 ? 0xffb03a : 0xffd45e;
        s.Box(0, 0.66f, 0.62f, 0.40f, 0.36f, 0.07f, 0.03f, p => MathF.Abs(p.X) > 0.32f ? Gold : p.Y < -0.18f ? Glow(0xff7a3a) : Glow(heat));
        s.Tube(V(0, 1.00f, 0.55f), V(0, 1.00f, 0.69f), 0.40f, 0.40f, t => t > 0.7f ? Glow(heat) : Gold);
        s.Ring(V(0, 1.00f, 0.68f), Vector3.UnitZ, 0.38f, 0.055f, Gold);
        s.In(Turn(24, 0, 0) * Move(0, 1.50f, 0.78f), () => s.Box(0, 0, 0, 0.78f, 0.04f, 0.24f, 0.02f, p => (p.X + 5) % 0.40f < 0.20f ? Teal : White));
        // A tray of buns slides out
        float outward = 0.05f + MathF.Max(0, MathF.Sin(f * MathF.PI / 4)) * 0.14f;
        s.Box(0, 0.40f, 0.86f + outward, 0.50f, 0.03f, 0.24f, 0.01f, Iron);
        for (int i = 0; i < 3; i++) s.Egg(-0.31f + i * 0.31f, 0.50f, 0.88f + outward, 0.135f, 0.12f, 0.15f, n => n.Y > 0.3f && MathF.Abs(n.X) < 0.3f ? LoafLight : Loaf);
        // Chimney and the pink antenna that calls the others
        s.Tube(V(0.70f, 1.70f, -0.90f), V(0.70f, 2.52f, -0.90f), 0.20f, 0.17f, t => t > 0.85f ? Gold : (t * 4) % 1 < 0.22f ? M(0x93b1c9) : Trim);
        Steam(s, 0.70f, 2.60f, -0.90f, f, 8, 0.9f, 0.25f, M(0xf6ead2), M(0xfffaf0), 3);
        Mat signal = Glow(f == 5 ? 0xffffff : 0xff5fc0);
        s.Limb(V(-0.30f, 2.08f, -0.25f), V(-0.30f, 2.50f, -0.25f), 0.045f, 0.04f, signal);
        s.Ring(V(-0.30f, 2.58f, 0.02f), V(0.12f, 1, 0.05f), 0.36f, 0.055f, signal);
        // Sacks, baskets of long loaves
        s.Tube(V(-1.12f, 0.08f, 1.02f), V(-1.12f, 0.42f, 1.02f), 0.20f, 0.25f, t => (t * 3) % 1 < 0.35f ? M(0x94683a) : M(0xc79a5e));
        for (int i = 0; i < 4; i++) s.Limb(V(-1.18f + i * 0.05f, 0.30f, 1.00f + i % 2 * 0.06f), V(-1.32f + i * 0.14f, 0.92f - i % 2 * 0.10f, 0.98f + i % 2 * 0.08f), 0.065f, 0.055f, i % 2 == 0 ? Loaf : LoafLight);
        s.Egg(1.08f, 0.30f, 1.04f, 0.24f, 0.27f, 0.20f, p => p.Y > 0.72f ? WoodDark : M(0xf1e6cf)); s.Egg(0.80f, 0.26f, 1.26f, 0.20f, 0.22f, 0.17f, p => p.Y > 0.72f ? WoodDark : M(0xe6d8ba));
        Hope(s, 1.20f, 0.92f, 0.30f, 0.14f, 0.25f); s.Tube(V(1.20f, 0.10f, 0.30f), V(1.20f, 0.60f, 0.30f), 0.10f, 0.08f, Trim);
        Meadow(s, 1.42f, hz + 0.02f, 401, 12);
    }

    // ---- Space: flour for better buns ----

    private static void StarMill(Shape s, int f, int _)
    {
        const float hz = 0.86f * Deep;
        PromisePad(s, 1.4f, hz, 409);
        s.Tube(V(-0.30f, 0.06f, -0.22f), V(-0.30f, 1.62f, -0.22f), 0.76f, 0.50f, t => t is > 0.94f or < 0.07f ? Gold : Azure(V(t * 2.2f, t * 1.6f, 0)));
        s.Dome(-0.30f, 1.60f, -0.22f, 0.58f, 0.62f, 0.58f, n => MathF.Abs(MathF.Sin(MathF.Atan2(n.Z, n.X) * 4)) < 0.24f ? Gold : Teal);
        Hope(s, -0.30f, 2.42f, -0.22f, 0.12f, 0.22f);
        s.Box(-0.30f, 0.44f, 0.46f, 0.22f, 0.36f, 0.08f, 0.03f, p => MathF.Abs(p.X) > 0.16f || p.Y > 0.29f ? Gold : TealDark);
        for (int side = -1; side <= 1; side += 2) s.Box(-0.30f + side * 0.34f, 0.92f, 0.32f, 0.10f, 0.12f, 0.08f, 0.02f, Glow(0xffd873));
        // Sails like the hands of a clock
        s.Tube(V(-0.30f, 1.66f, 0.20f), V(-0.30f, 1.66f, 0.62f), 0.10f, 0.08f, WoodDark);
        s.In(Turn(0, 0, -f * 11.25f - 20) * Move(-0.30f, 1.66f, 0.62f), () =>
        {
            for (int i = 0; i < 4; i++)
                s.In(Turn(0, 0, i * 90), () =>
                {
                    s.Tube(V(0, 0, 0), V(0, 1.14f, 0), 0.05f, 0.035f, Wood);
                    s.Box(0.15f, 0.70f, 0.01f, 0.15f, 0.42f, 0.025f, 0.01f, p => p.X < -0.09f ? Wood : MathF.Abs(p.Y) < 0.04f ? M(0xd9c7a0) : i % 2 == 0 ? White : M(0xbfe9ff));
                });
            s.Ball(0, 0, 0.05f, 0.13f, Gold);
        });
        // Store of flour, wheat
        s.Box(0.86f, 0.36f, -0.34f, 0.44f, 0.30f, 0.46f, 0.03f, Planks(0xe6cfa0, 0xb58f58, 0.22f));
        s.Roof(0.86f, 0.64f, -0.34f, 0.54f, 0.40f, 0.54f, TealTiles);
        s.Egg(0.62f, 0.28f, 0.44f, 0.22f, 0.25f, 0.19f, p => p.Y > 0.72f ? WoodDark : M(0xf1e6cf)); s.Egg(0.96f, 0.26f, 0.52f, 0.21f, 0.23f, 0.18f, p => p.Y > 0.72f ? WoodDark : M(0xe6d8ba)); s.Egg(0.80f, 0.60f, 0.46f, 0.20f, 0.20f, 0.17f, p => p.Y > 0.72f ? WoodDark : M(0xfaf1de));
        for (int i = 0; i < 9; i++)
        {
            float x = -1.28f + i % 5 * 0.13f, z = 0.42f + i / 5 * 0.30f + i % 2 * 0.08f, sway = MathF.Sin((f + i) * MathF.PI / 4) * 0.04f;
            s.Limb(V(x, 0.05f, z), V(x + sway, 0.52f, z), 0.03f, 0.025f, M(0xd9a83c)); s.Egg(x + sway * 1.3f, 0.62f, z, 0.065f, 0.15f, 0.065f, M(0xffd45e));
        }
        Meadow(s, 1.42f, hz + 0.02f, 419, 11);
    }

    // ---- Space: the hangar opens on the sky it leads to ----

    private static void CometHangar(Shape s, int f, int _)
    {
        const float hz = 1.38f * Deep;
        PromisePad(s, 1.4f, hz, 421);
        s.Box(-0.10f, 0.20f, -0.52f, 1.22f, 0.14f, 0.92f, 0.03f, Azure);
        s.Tube(V(-0.10f, 0.55f, -1.42f), V(-0.10f, 0.55f, 0.34f), 1.10f, 1.10f, t => t > 0.92f ? Gold : (t * 3.4f + 0.30f) % 1 < 0.17f ? Gold : (t * 6.8f + 0.1f) % 1 < 0.20f ? TealDark : Teal);
        // Inside: stars, and the ribbon of a galaxy
        s.Tube(V(-0.10f, 0.55f, 0.20f), V(-0.10f, 0.55f, 0.37f), 0.92f, 0.92f, Night);
        s.Egg(-0.10f, 0.55f, 0.38f, 0.90f, 0.90f, 0.03f, n =>
        {
            float wave = n.Y - 0.42f - MathF.Sin(n.X * 3.4f + f * MathF.PI / 4) * 0.16f;
            if (Hash((int)((n.X + 2) * 8) * 31 + (int)((n.Y + 2) * 8) * 7 + (f / 4)) % 15 == 0) return Glow(0xffffff);
            return wave is > -0.30f and < 0.24f ? Glow(wave > 0.12f ? 0xff8ad2 : wave > 0.0f ? 0xc06cf2 : wave > -0.14f ? 0x7a4fe0 : 0x4a52d0) : Night;
        });
        // Runway with lights that run outwards
        s.Box(-0.10f, 0.22f, 0.86f, 0.74f, 0.12f, 0.62f, 0.03f, p => p.Y < 0.05f ? M(0x93b1c9) : MathF.Abs(p.X) > 0.62f ? Gold : MathF.Abs(MathF.Abs(p.X) - (p.Z + 5) % 0.44f * 0.8f) < 0.06f ? White : M(0x4a6a92));
        for (int i = 0; i < 4; i++) for (int side = -1; side <= 1; side += 2) s.Ball(-0.10f + side * 0.68f, 0.37f, 0.42f + i * 0.32f, 0.07f, Glow(i == f % 4 ? 0xffffff : 0xff78c8));
        // The next pilot waits for the signal
        s.In(Size(0.62f) * Turn(0, -90, 0) * Move(-0.10f, 0.38f + (f % 4 < 2 ? 0.03f : 0), 0.62f), () => Mascots.Guest(s, "brat_pilot", -1));
        // A comet over the gate
        s.In(Move(-0.10f, 1.84f, 0.30f), () => { Star(s, 0.10f, 0, 0.06f, 0.30f, Glow(0xfff3a8)); s.Ball(0.10f, 0, 0, 0.15f, Gold); for (int i = 0; i < 3; i++) s.Tube(V(0, 0.02f, 0), V(-0.62f + i * 0.10f, 0.34f - i * 0.16f, -0.04f), 0.08f, 0.01f, Glow(i == 0 ? 0xff8ad2 : i == 1 ? 0xc06cf2 : 0x6fcaff)); });
        // Windsock and tower
        s.Tube(V(1.16f, 0.05f, -0.42f), V(1.16f, 1.45f, -0.42f), 0.22f, 0.17f, t => (t * 5) % 1 < 0.18f ? M(0x93b1c9) : Trim);
        s.Tube(V(1.16f, 1.42f, -0.42f), V(1.16f, 1.74f, -0.42f), 0.28f, 0.30f, t => t is < 0.15f or > 0.88f ? Gold : Glow(0x9fe8ff));
        s.Tube(V(1.16f, 1.74f, -0.42f), V(1.16f, 2.10f, -0.42f), 0.34f, 0.03f, Teal);
        s.Ball(1.16f, 2.14f, -0.42f, 0.08f, Glow(f % 4 < 2 ? 0xffffff : 0xff78c8));
        s.Tube(V(1.18f, 0, 1.15f), V(1.18f, 1.05f, 1.15f), 0.045f, 0.04f, Trim);
        for (int i = 0; i < 4; i++) s.Tube(V(1.14f - i * 0.15f, 0.98f + MathF.Sin(f * 0.785f + i) * 0.03f * i, 1.15f), V(0.99f - i * 0.15f, 0.97f + MathF.Sin(f * 0.785f + i + 1) * 0.03f * i, 1.15f), 0.12f - i * 0.02f, 0.10f - i * 0.02f, i % 2 == 0 ? M(0xdf3a40) : M(0x8fe3d6));
        Meadow(s, 1.42f, hz + 0.02f, 431, 11);
    }

    // ---- Space: all planets at home on one table ----

    private static void Orrery(Shape s, int f, int _)
    {
        const float hz = 0.86f * Deep;
        PromisePad(s, 1.4f, hz, 433);
        s.Tube(V(0, 0.08f, 0), V(0, 0.36f, 0), 0.92f, 0.84f, t => t > 0.76f ? Trim : Azure(V(t * 3, t * 0.4f, 0)));
        s.Egg(0, 0.36f, 0, 0.74f, 0.04f, 0.74f, n => { float r = MathF.Sqrt(n.X * n.X + n.Z * n.Z); return MathF.Abs(r - 0.55f) < 0.05f || MathF.Abs(r - 0.9f) < 0.05f ? Gold : Hash((int)((n.X + 2) * 7) * 13 + (int)((n.Z + 2) * 7)) % 9 == 0 ? Glow(0xffffff) : Night; });
        s.Tube(V(0, 0.34f, 0), V(0, 1.32f, 0), 0.13f, 0.07f, Gold);
        Vector3 sun = V(0, 1.62f, 0);
        s.Ball(sun.X, sun.Y, sun.Z, 0.34f, Glow(0xffe27a));
        for (int i = 0; i < 6; i++) s.In(Turn(0, 0, i * 60 + f * 7.5f) * Move(sun.X, sun.Y, sun.Z), () => s.Tube(V(0, 0.34f, 0), V(0, 0.50f, 0), 0.10f, 0.01f, Glow(0xffb03a)));
        // Two orbits, tilted against each other
        Matrix4x4 near = Turn(-6, 0, 14) * Move(sun.X, sun.Y, sun.Z), wide = Turn(4, 0, -11) * Move(sun.X, sun.Y - 0.05f, sun.Z);
        s.In(near, () => s.Ring(V(0, 0, 0), Vector3.UnitY, 0.72f, 0.03f, Gold));
        s.In(wide, () => s.Ring(V(0, 0, 0), Vector3.UnitY, 1.12f, 0.03f, Gold));
        void Planet(Matrix4x4 orbit, float turn, float radius, float size, Func<Vector3, Mat> paint, bool ring) => s.In(orbit, () =>
        {
            (float sn, float c) = MathF.SinCos(turn * MathF.Tau);
            s.Egg(c * radius, 0, sn * radius, size, size, size, paint);
            if (ring) s.Ring(V(c * radius, 0, sn * radius), V(0.25f, 1, 0.35f), size * 1.5f, 0.045f, M(0xfff0c8));
        });
        // The big ones only sway; the moons go all the way round
        float sway = MathF.Sin(f * MathF.PI / 4) * 0.022f;
        Planet(wide, 0.47f + sway, 1.12f, 0.25f, n => MathF.Abs(n.Y) < 0.22f ? M(0xffd0a0) : M(0xe88a5c), true);
        Planet(wide, 0.04f + sway, 1.12f, 0.25f, n => MathF.Sin(n.X * 5 + 1) * MathF.Sin(n.Y * 5) > 0.15f ? M(0x6fcf6a) : M(0x3f8fe8), false);
        Planet(near, 0.33f - sway, 0.72f, 0.16f, n => n.X > 0.1f ? M(0xff9ada) : M(0xc06cf2), false);
        Planet(wide, 0.70f + sway, 1.12f, 0.20f, n => (n.Y + 5) % 0.5f < 0.25f ? M(0xc9f4ea) : M(0x4fb8b4), false);
        for (int i = 0; i < 3; i++) { float t = (i - f / 8f) / 3f; Planet(near, t, 0.72f, 0.07f, _ => Glow(0xffffff), false); }
        // A beacon at each end calls the fleet
        for (int side = -1; side <= 1; side += 2)
        {
            s.Tube(V(side * 1.16f, 0.08f, -0.50f), V(side * 1.16f, 0.80f, -0.50f), 0.15f, 0.11f, t => t > 0.86f ? Gold : Trim);
            Hope(s, side * 1.16f, 1.10f + MathF.Sin((f + (side > 0 ? 4 : 0)) * MathF.PI / 4) * 0.04f, -0.50f, 0.14f, 0.25f);
        }
        Meadow(s, 1.42f, hz + 0.02f, 439, 11);
    }

    // ---- Chaos: running gets you nowhere, but faster ----

    private static void ChaosGym(Shape s, int f, int _)
    {
        const float hz = 0.86f * Deep;
        PromisePad(s, 1.4f, hz, 443);
        s.Box(-0.18f, 0.18f, 0, 0.98f, 0.12f, 0.56f, 0.03f, p => p.Y > 0.06f ? Trim : M(0xa9c3d3));
        // The wheel stands towards the viewer; a Brat runs in it
        s.In(Turn(0, 14, 0) * Move(-0.18f, 1.22f, 0), () =>
        {
            const float r = 0.92f;
            for (int side = -1; side <= 1; side += 2)
            {
                s.Ring(V(0, 0, side * 0.40f), Vector3.UnitZ, r, 0.06f, Gold);
                if (side < 0) for (int i = 0; i < 4; i++) s.In(Turn(0, 0, i * 45 - f * 11.25f), () => s.Tube(V(0, -r, side * 0.40f), V(0, r, side * 0.40f), 0.035f, 0.035f, M(0xc08a35)));
            }
            for (int i = 0; i < 16; i++)
            {
                // Only the lower steps are there to see, or the runner would be hidden
                float at = (i * 22.5f + f * 22.5f + 180) % 360 - 180;
                if (MathF.Abs(at) < 86) s.In(Turn(0, 0, at), () => s.Box(0, -r, 0, 0.14f, 0.035f, 0.40f, 0.01f, i % 2 == 0 ? TealLight : White));
            }
            s.In(Size(0.78f) * Turn(-32, -22, 0) * Move(-0.04f, -0.80f, 0.06f), () => Mascots.Guest(s, "brat", f % 4));
        });
        for (int side = -1; side <= 1; side += 2) s.Limb(V(-0.18f + side * 0.62f, 0.20f, -0.52f), V(-0.18f, 1.22f, -0.48f), 0.09f, 0.08f, Teal);
        // Weights made of dice, cheese for the winner, a score board
        s.In(Turn(0, -18, 0) * Move(1.02f, 0.30f, 0.62f), () => { s.Tube(V(-0.26f, 0, 0), V(0.26f, 0, 0), 0.045f, 0.045f, Steel); for (int side = -1; side <= 1; side += 2) s.In(Move(side * 0.27f, 0, 0), () => Die(s, 0.15f, M(0xdf3a40), White)); });
        s.Tube(V(1.06f, 0.08f, -0.18f), V(1.06f, 0.52f, -0.18f), 0.24f, 0.20f, t => t > 0.8f ? Gold : Trim);
        s.In(Turn(0, 0, 0) * Move(1.06f, 0.52f, -0.18f), () => s.Roof(0, 0, 0, 0.27f, 0.36f, 0.16f, p => (p.X + 0.08f) * (p.X + 0.08f) + (p.Y - 0.12f) * (p.Y - 0.12f) < 0.006f || (p.X - 0.10f) * (p.X - 0.10f) + (p.Y - 0.08f) * (p.Y - 0.08f) < 0.004f ? M(0xd9902c) : M(0xffd23f)));
        s.In(Turn(0, 25, 0) * Move(-1.22f, 0.24f, 0.68f), () => Die(s, 0.15f, White, M(0xdf3a40)));
        Flag(s, 1.26f, 0.1f, -0.70f, 1.55f, f, M(0xdf3a40), M(0x8fe3d6));
        Meadow(s, 1.42f, hz + 0.02f, 449, 11);
    }

    // ---- Hope: half of the chapel is heaven, the other half is not ----

    private static void TwilightChapel(Shape s, int f, int _)
    {
        const float hz = 0.86f * Deep;
        PromisePad(s, 1.4f, hz, 457);
        Func<Vector3, Mat> wine = Bricks(0x7d4a78, 0x4a2a52, 0x935c8c, 0.5f, 0.28f);
        s.Box(0, 0.74f, -0.24f, 0.62f, 0.68f, 0.70f, 0.03f, p => p.X < 0 ? Azure(p) : wine(p));
        s.Roof(0, 1.40f, -0.24f, 0.74f, 0.74f, 0.78f, p => p.Z > 0.70f ? MathF.Abs(p.X) * 0.74f + p.Y * 0.74f > 0.44f ? Gold : p.X < 0 ? Trim : M(0x935c8c) : p.X < 0 ? Tiles(0x6fb8e8, 0x3f7fc0)(p) : Tiles(0xc04a90, 0x7a2a62)(p));
        // Window like an owl's eye, that never sleeps
        s.Ring(V(0, 1.38f, 0.50f), Vector3.UnitZ, 0.31f, 0.06f, Gold);
        s.Egg(0, 1.38f, 0.48f, 0.30f, 0.30f, 0.05f, n => { float r = n.X * n.X + n.Y * n.Y; return r < 0.16f ? Glow(f == 5 ? 0xffe6a8 : 0x2a1830) : n.X < 0 ? Glow(r > 0.55f ? HopeBlue : 0xc4ecff) : Glow(r > 0.55f ? HopePink : 0xffd0ec); });
        s.Box(0, 0.46f, 0.48f, 0.24f, 0.38f, 0.06f, 0.03f, p => MathF.Abs(p.X) > 0.18f || p.Y > 0.31f ? Gold : p.X < 0 ? M(0x3f7fc0) : M(0x7a2a62));
        // Spires
        for (int side = -1; side <= 1; side += 2)
        {
            bool angel = side < 0;
            float x = side * 0.92f;
            s.Box(x, 0.92f, -0.08f, 0.30f, 0.86f, 0.32f, 0.03f, angel ? Azure : wine);
            s.Box(x, 1.78f, -0.08f, 0.35f, 0.05f, 0.37f, 0.02f, Gold);
            s.Box(x, 1.34f, 0.24f, 0.10f, 0.20f, 0.04f, 0.02f, Glow(angel ? 0xbfe9ff : 0xffa8da));
            s.Tube(V(x, 1.80f, -0.08f), V(x, 2.72f, -0.08f), 0.38f, 0.03f, t => (t * 5) % 1 < 0.18f ? angel ? M(0x3f7fc0) : M(0x7a2a62) : angel ? M(0x6fb8e8) : M(0xc04a90));
            if (angel) s.Ring(V(x, 2.82f, -0.08f), V(0, 1, 0.2f), 0.21f, 0.045f, Glow(0xffd873));
            else for (int h = -1; h <= 1; h += 2) s.Rope([V(x + h * 0.06f, 2.62f, -0.08f), V(x + h * 0.24f, 2.76f, -0.08f), V(x + h * 0.22f, 2.98f, -0.08f)], 0.07f, 0.02f, _ => Glow(HopePink));
            HopeWing(s, x + side * 0.16f, 1.02f, 0.22f, side, 0.46f, MathF.Sin(f * MathF.PI / 4) * 0.08f, angel);
        }
        Hope(s, 0, 2.38f + MathF.Sin(f * MathF.PI / 4) * 0.05f, 0.30f, 0.17f, 0.30f);
        for (int side = -1; side <= 1; side += 2) { s.Tube(V(side * 0.44f, 0.08f, 0.82f), V(side * 0.44f, 0.38f, 0.82f), 0.07f, 0.06f, Gold); s.Ball(side * 0.44f, 0.48f, 0.82f, 0.09f, Glow(f % 2 == 0 ? 0xffe27a : 0xffc04a)); }
        Meadow(s, 1.42f, hz + 0.02f, 461, 11);
    }

    // ---- Civilization: an owl that looks at the stars ----

    private static void OwlObservatory(Shape s, int f, int _)
    {
        const float hz = 0.86f * Deep;
        PromisePad(s, 1.4f, hz, 463);
        s.Tube(V(-0.12f, 0.06f, -0.10f), V(-0.12f, 0.92f, -0.10f), 0.92f, 0.86f, t => t is > 0.88f or < 0.10f ? Gold : Azure(V(t * 3, t * 0.86f, 0)));
        for (int i = 0; i < 3; i++) { float a = MathF.PI * (0.25f + i * 0.25f); if (i != 1) s.Box(-0.12f + MathF.Cos(a) * 0.86f, 0.52f, -0.10f + MathF.Sin(a) * 0.86f, 0.12f, 0.18f, 0.12f, 0.03f, Glow(0xffd873)); }
        s.Box(-0.12f, 0.44f, 0.80f, 0.24f, 0.36f, 0.07f, 0.03f, p => MathF.Abs(p.X) > 0.18f || p.Y > 0.29f ? Gold : M(0x74503c));
        // The dome wears the hood of a Hooman: pale face, two big lenses, points over the ears
        Mat hood = M(0xb09c92), dark = M(0x6a564e);
        float look = MathF.Sin(f * MathF.PI / 4) * 0.05f;
        s.Dome(-0.12f, 0.90f, -0.10f, 0.90f, 1.10f, 0.90f, n =>
        {
            float x = MathF.Abs(n.X), y = n.Y - 0.42f, face = n.X * n.X * 1.15f + y * y * 1.6f;
            if (n.Z > 0.1f && face < 0.34f && n.Y < 0.66f + x * 0.35f) return M(0xfffcf6);
            if (n.Z > 0.1f && face < 0.46f && n.Y < 0.76f + x * 0.35f) return dark;
            return n.Y < 0.10f ? Gold : MathF.Abs(MathF.Sin(MathF.Atan2(n.Z, n.X) * 3.5f)) < 0.13f ? dark : hood;
        });
        for (int side = -1; side <= 1; side += 2)
        {
            s.Tube(V(-0.12f + side * 0.50f, 1.66f, 0.02f), V(-0.12f + side * 0.88f, 2.20f, 0.05f), 0.24f, 0.03f, hood);
            Vector3 eye = V(-0.12f + side * 0.31f, 1.46f, 0.64f);
            s.In(Turn(-28, side * 14, 0) * Move(eye.X, eye.Y, eye.Z), () =>
            {
                s.Tube(V(0, 0, -0.10f), V(0, 0, 0.10f), 0.23f, 0.23f, Gold);
                s.Egg(0, 0, 0.09f, 0.19f, 0.19f, 0.06f, n => f == 6 ? hood : (n.X - look * 5) * (n.X - look * 5) + n.Y * n.Y < 0.30f ? new Mat(0x1c2a4a) : (n.X + 0.3f) * (n.X + 0.3f) + (n.Y - 0.4f) * (n.Y - 0.4f) < 0.06f ? Glow(0xffffff) : Glow(0x8fe8ff));
            });
        }
        // The telescope is its beak
        s.In(Turn(-34, 0, 0) * Move(-0.12f, 1.22f, 0.70f), () => { s.Tube(V(0, 0, -0.10f), V(0, 0, 0.34f), 0.12f, 0.12f, M(0x54403c)); s.Tube(V(0, 0, 0.30f), V(0, 0, 0.62f), 0.15f, 0.17f, t => t > 0.86f ? Glow(0x9fe8ff) : t < 0.2f || t > 0.70f ? Gold : M(0x74503c)); });
        for (int side = -1; side <= 1; side += 2) s.In(Turn(0, 0, -side * 22) * Move(-0.12f + side * 0.08f, 1.98f, -0.10f), () => s.Egg(0, 0.24f, 0, 0.12f, 0.28f, 0.05f, n => n.Y > 0.35f ? dark : (n.Y + 5) % 0.5f < 0.22f ? hood : M(0xe6dccb)));
        // Star charts and a globe outside
        s.In(Turn(-30, 0, 0) * Move(1.04f, 0.52f, 0.44f), () => s.Box(0, 0, 0, 0.30f, 0.24f, 0.035f, 0.01f, p => MathF.Abs(p.X) > 0.25f || MathF.Abs(p.Y) > 0.19f ? Wood : Hash((int)((p.X + 2) * 13) * 17 + (int)((p.Y + 2) * 13)) % 5 == 0 ? Glow(0xffffff) : Night));
        for (int side = -1; side <= 1; side += 2) s.Tube(V(1.04f + side * 0.24f, 0.05f, 0.56f), V(1.04f + side * 0.24f, 0.48f, 0.42f), 0.035f, 0.035f, WoodDark);
        s.Tube(V(1.10f, 0.05f, -0.45f), V(1.10f, 0.42f, -0.45f), 0.16f, 0.06f, Gold); s.Egg(1.10f, 0.66f, -0.45f, 0.24f, 0.24f, 0.24f, n => MathF.Sin(n.X * 5 + f * 0.785f) * MathF.Sin(n.Y * 5) > 0.15f ? M(0x6fcf6a) : M(0x3f8fe8)); s.Ring(V(1.10f, 0.66f, -0.45f), V(1, 0.3f, 0), 0.29f, 0.03f, Gold);
        Meadow(s, 1.42f, hz + 0.02f, 467, 11);
    }

    // ---- Time: here the Kronies sit in judgement on every second ----

    private static void GrandClocktower(Shape s, int f, int _)
    {
        const float hz = 0.86f * Deep;
        PromisePad(s, 1.4f, hz, 479);
        // Halls at both sides
        for (int side = -1; side <= 1; side += 2)
        {
            s.Box(side * 0.92f, 0.44f, -0.18f, 0.40f, 0.38f, 0.58f, 0.03f, Azure);
            s.Roof(side * 0.92f, 0.80f, -0.18f, 0.48f, 0.42f, 0.64f, TealTiles);
            s.Box(side * 0.92f, 0.48f, 0.42f, 0.13f, 0.19f, 0.04f, 0.02f, Glow(0xffd873));
            s.In(Turn(0, 0, side * f * 5.625f + (side > 0 ? 11 : 0)) * Move(side * 0.92f, 1.00f, 0.50f), () => Gear(s, 0.24f, 0.05f, 8, Metal(0xf6c651), M(0xc97a2c)));
        }
        // The tower, with a pendulum behind glass
        s.Box(0, 1.08f, -0.12f, 0.52f, 1.02f, 0.52f, 0.04f, Azure);
        foreach (int side in new[] { -1, 1 }) s.Box(side * 0.50f, 1.08f, 0.38f, 0.07f, 1.02f, 0.07f, 0.02f, Trim);
        s.Box(0, 0.80f, 0.40f, 0.28f, 0.60f, 0.05f, 0.03f, p => MathF.Abs(p.X) > 0.22f || MathF.Abs(p.Y) > 0.54f ? Gold : new Mat(0x24304f));
        float swing = MathF.Sin(f * MathF.PI / 4) * 0.17f;
        s.Tube(V(0, 1.28f, 0.47f), V(swing, 0.58f, 0.47f), 0.035f, 0.035f, Gold); s.Ball(swing, 0.54f, 0.49f, 0.12f, Glow(0xffe27a));
        s.Box(0, 2.12f, -0.12f, 0.62f, 0.07f, 0.62f, 0.02f, Gold);
        s.Box(0, 2.56f, -0.12f, 0.58f, 0.40f, 0.56f, 0.10f, M(0xaed3ff));
        s.In(Move(0, 2.56f, 0.46f), () => { s.Ring(V(0, 0, 0), Vector3.UnitZ, 0.44f, 0.07f, M(0x7ba4e0)); Clock(s, 0, 0, 0, 0.44f, 0.22f + f / 96f, f / 8f); });
        // Bells of an alarm clock, and the only hat that is late for nothing
        for (int side = -1; side <= 1; side += 2) { s.Dome(side * 0.50f, 2.92f, -0.10f, 0.22f, 0.22f, 0.22f, _ => Gold); s.Ball(side * 0.50f, 3.15f, -0.10f, 0.05f, Gold); }
        s.In(Turn(0, 0, f % 4 == 1 ? -5 : 0) * Move(0, 2.96f, -0.14f), () =>
        {
            Mat felt = new(0x2f2b40, Kind.Ink);
            s.Tube(V(0, 0, 0), V(0, 0.08f, 0), 0.52f, 0.52f, felt);
            s.Tube(V(0, 0.07f, 0), V(0, 0.62f, 0), 0.31f, 0.37f, t => t < 0.30f ? M(0x5fb0ff) : felt);
        });
        Hope(s, -1.20f, 0.62f, 0.72f, 0.13f, 0.23f); Hope(s, 1.20f, 0.62f, 0.72f, 0.13f, 0.23f);
        for (int side = -1; side <= 1; side += 2) s.Tube(V(side * 1.20f, 0.08f, 0.72f), V(side * 1.20f, 0.36f, 0.72f), 0.12f, 0.09f, Trim);
        for (int i = 0; i < 2; i++) s.Box(0, 0.16f - i * 0.06f, 0.60f + i * 0.14f, 0.40f + i * 0.08f, 0.05f, 0.12f, 0.02f, Trim);
        Meadow(s, 1.42f, hz + 0.02f, 487, 11);
    }
}
