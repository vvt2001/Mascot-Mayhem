using System;
using System.Collections.Generic;
using System.Numerics;
using static Shape;

/// <summary>
/// Buildings and resources. X = right, Y = up, Z = towards the viewer; the origin is the middle of the footprint.
/// They stand in a meadow, so stone is mossy and grass and flowers grow around every base.
/// </summary>
public static partial class Buildings
{
    /// <summary>Frame runs 0 to Frames-1 in a loop.</summary>
    /// <summary>Strike: frames of an attack. They come last in the sheet; Make gets them as the numbers after Frames.</summary>
    public sealed record Building(string Id, int Width, int Height, int Frames, int Variants, bool Built, Action<Shape, int, int> Make, int Strike = 0);

    public static readonly Building[] All =
    [
        new("adv_hq", 4, 4, 4, 1, true, (s, f, _) => TheCell(s, f, 0)),
        new("adv_lair", 4, 4, 4, 1, true, (s, f, _) => TheCell(s, f, 1)),
        new("adv_hive", 4, 4, 4, 1, true, (s, f, _) => TheCell(s, f, 2)),
        new("adv_gas", 3, 2, 8, 1, true, ChainedWell),
        new("adv_pool", 3, 3, 4, 1, true, AbyssCave),
        new("adv_evo", 2, 2, 4, 1, true, ForbiddenLibrary),
        new("adv_creep", 2, 2, 4, 1, true, CrystalSprout),
        new("adv_sunken", 2, 2, 8, 1, true, AbyssTentacle, 7),
        new("adv_sunken_arm", 1, 1, 7, 1, false, TentacleStrike),
        new("adv_spore", 2, 2, 8, 1, true, EyeTower),
        new("adv_den", 3, 3, 4, 1, true, GemMine),
        new("adv_spire", 2, 2, 8, 1, true, (s, f, _) => BirdcageTower(s, f, false)),
        new("adv_gspire", 2, 2, 8, 1, true, (s, f, _) => BirdcageTower(s, f, true)),
        new("adv_nest", 3, 3, 4, 1, true, BookNest),
        new("adv_cavern", 3, 3, 4, 1, true, KnightHall),
        new("adv_mound", 3, 2, 8, 1, true, InkPool),
        new("adv_tunnel", 2, 2, 8, 1, true, EscapeTunnel),
        new("larva", 1, 1, 4, 1, false, Larva),
        new("egg", 1, 1, 4, 1, false, Egg),
        new("jus_hq", 4, 4, 4, 1, true, Courthouse),
        new("jus_supply", 2, 2, 4, 1, true, RoseGarden),
        new("jus_barracks", 3, 3, 4, 1, true, TrainingHall),
        new("jus_factory", 3, 3, 8, 1, true, Workshop),
        new("jus_gas", 3, 2, 8, 1, true, PumpStation),
        new("jus_ebay", 3, 3, 4, 1, true, DesignOffice),
        new("jus_turret", 2, 2, 8, 1, true, FireworkTower),
        new("jus_academy", 3, 2, 8, 1, true, Academy),
        new("jus_bunker", 3, 2, 4, 1, true, RoseBunker),
        new("jus_starport", 3, 3, 8, 1, true, Starport),
        new("jus_science", 3, 3, 8, 1, true, ScienceHall),
        new("jus_armory", 3, 2, 8, 1, true, Armory),
        new("jus_machine", 2, 2, 8, 1, true, MachineShop),
        new("jus_control", 2, 2, 8, 1, true, ControlTower),
        new("jus_physics", 2, 2, 8, 1, true, PhysicsLab),
        new("jus_covert", 2, 2, 4, 1, true, CovertOffice),
        new("jus_comsat", 2, 2, 8, 1, true, SearchlightTower),
        new("jus_silo", 2, 2, 8, 1, true, VerdictSilo),
        new("adv_infested", 4, 4, 4, 1, true, CorruptedHall),
        new("mound", 1, 1, 4, 1, false, Mound),
        new("mineral", 2, 1, 4, 9, false, Penlights),
        new("geyser", 3, 2, 8, 2, false, Spring),
        .. Promise,
    ];

    /// <summary>Ground is seen less steeply here than in the game (45 instead of 55 degrees); stretching depth by this
    /// makes the base cover its footprint exactly.</summary>
    private const float Deep = 1.158f;

    private static Vector3 V(float x, float y, float z) => new(x, y, z);
    private static Mat M(int rgb) => new(rgb);
    private static Mat Glow(int rgb) => new(rgb, Kind.Glow);
    private static Mat Metal(int rgb) => new(rgb, Kind.Metal);
    private static readonly Mat White = M(0xfdfaf2), Dark = M(0x231d2e), Gold = Metal(0xf6c651), Wood = M(0xa9703f), WoodDark = M(0x7a4b2c), Moss = M(0x6fbf45), Leaf = M(0x3f9e44), LeafLight = M(0x74c750);
    private static readonly Mat Iron = Metal(0x59607a), Steel = Metal(0x98a3bd), Pink = Glow(0xff7bd0), PinkLight = Glow(0xffc4ee);

    private static int Hash(int i) { unchecked { uint h = (uint)i * 2654435761u; return (int)((h ^ h >> 15) & 0x7fffffff); } }
    private static float Rnd(int i) => Hash(i) % 1000 / 1000f;

    // ---- Surfaces ----

    /// <summary>Courses of stone with dark joints and a few odd-coloured blocks.</summary>
    private static Func<Vector3, Mat> Bricks(int stone, int joint, int odd, float w = 0.44f, float h = 0.25f) => p =>
    {
        float y = (p.Y + 20) / h;
        int row = (int)y;
        float x = (p.X + p.Z * 0.98f + 20) / w + (row & 1) * 0.5f;
        if (y - row < 0.28f || x - MathF.Floor(x) < 0.17f) return M(joint);
        return Hash((int)x * 31 + row * 7) % 5 == 0 ? M(odd) : M(stone);
    };

    private static Func<Vector3, Mat> Tiles(int tile, int joint, float run = 0.22f) => p =>
    {
        float d = (MathF.Abs(p.X) + 5) / run;
        int row = (int)d;
        float z = (p.Z + 20) / 0.30f + (row & 1) * 0.5f;
        return d - row < 0.30f ? M(joint) : z - MathF.Floor(z) < 0.2f ? M(joint) : M(tile);
    };

    private static Func<Vector3, Mat> Planks(int wood, int joint, float w = 0.2f) => p => { float x = (p.X + p.Z + 20) / w; return x - MathF.Floor(x) < 0.3f ? M(joint) : M(wood); };

    // ---- Things that repeat ----

    private static void Tuft(Shape s, float x, float z, int seed, float size = 1)
    {
        for (int i = 0; i < 4; i++)
        {
            float a = i * 1.7f + seed;
            s.Tube(V(x + MathF.Cos(a) * 0.05f, 0, z + MathF.Sin(a) * 0.05f), V(x + MathF.Cos(a) * 0.17f, (0.24f + Rnd(seed * 5 + i) * 0.14f) * size, z + MathF.Sin(a) * 0.10f), 0.075f, 0.02f, i % 2 == 0 ? LeafLight : M(0x5cb848));
        }
    }

    private static readonly int[] Petals = [0xff5d6e, 0xffd84a, 0xffffff, 0x7d8bff, 0xff8fd0];

    /// <summary>Grass and flowers along the edge of the footprint, thickest in front.</summary>
    private static void Meadow(Shape s, float hx, float hz, int seed, int count)
    {
        count = count * 2 / 3;
        for (int i = 0; i < count; i++)
        {
            float t = (i + 0.2f + Rnd(seed + i) * 0.6f) / count;
            Vector3 at = t < 0.8f ? V(-hx + 2 * hx * t / 0.8f, 0, hz) : t < 0.9f ? V(-hx, 0, hz - (t - 0.8f) / 0.1f * hz) : V(hx, 0, hz - (t - 0.9f) / 0.1f * hz);
            Tuft(s, at.X, at.Z, seed + i, 0.9f + Rnd(seed * 3 + i) * 0.5f);
            if (Hash(seed + i * 11) % 3 != 0) continue;
            float x = at.X + 0.12f, y = 0.28f + Rnd(i + seed) * 0.12f;
            s.Tube(V(x, 0, at.Z + 0.03f), V(x, y, at.Z + 0.03f), 0.03f, 0.03f, Leaf);
            s.Egg(x, y, at.Z + 0.03f, 0.10f, 0.08f, 0.10f, M(Petals[Hash(seed + i * 7) % Petals.Length]));
        }
    }

    private static void Rock(Shape s, float x, float y, float z, float r, int seed, int color = 0x8d8798)
    {
        s.In(Turn(Rnd(seed) * 50 - 25, seed * 70, Rnd(seed + 1) * 40 - 20) * Move(x, y, z), () =>
            s.Box(0, 0, 0, r, r * 0.75f, r * 0.85f, r * 0.42f, p => p.Y > r * 0.38f && Hash(seed) % 3 != 0 ? Moss : M(color)));
    }

    private static void Vine(Shape s, Vector3[] points, int seed)
    {
        for (int i = 0; i + 1 < points.Length; i++)
            for (int k = 0; k < 3; k++)
            {
                Vector3 p = Vector3.Lerp(points[i], points[i + 1], k / 3f);
                s.Ball(p.X + (Rnd(seed + i * 3 + k) - 0.5f) * 0.12f, p.Y, p.Z, 0.10f + 0.05f * Rnd(seed + i * 5 + k), k % 2 == 0 ? Leaf : LeafLight);
            }
    }

    private static void Flag(Shape s, float x, float y, float z, float high, int frame, Mat cloth, Mat mark)
    {
        s.Tube(V(x, y, z), V(x, y + high, z), 0.045f, 0.04f, WoodDark);
        s.Ball(x, y + high, z, 0.075f, Gold);
        for (int i = 0; i < 4; i++)
        {
            float wave = MathF.Sin((frame + i) * MathF.PI / 2) * 0.07f;
            s.Box(x + 0.12f + i * 0.17f, y + high - 0.28f + wave * 0.6f, z + wave, 0.10f, 0.20f - i * 0.025f, 0.035f, 0.01f, i == 1 ? mark : cloth);
        }
    }

    /// <summary>Steam as solid little clouds that rise, spread and shrink, the way pixel art does it.</summary>
    private static void Steam(Shape s, float x, float y, float z, int frame, int frames, float rise, float size, Mat a, Mat b, int count = 4, int seed = 0)
    {
        for (int i = 0; i < count; i++)
        {
            float t = ((float)frame / frames + (float)i / count) % 1, r = size * MathF.Sin(MathF.PI * MathF.Min(1, 0.18f + t * 0.80f));
            if (r < 0.05f) continue;
            float sway = MathF.Sin(t * 4 + i * 2.1f + seed) * 0.22f * (0.3f + t);
            s.Blend(0.05f, () => { s.Ball(x + sway, y + t * rise, z, r, t < 0.35f ? a : b); s.Ball(x + sway + r * 0.7f, y + t * rise + r * 0.35f, z, r * 0.62f, t < 0.35f ? a : b); });
        }
    }

    private static void Star(Shape s, float x, float y, float z, float r, Mat m)
    {
        s.Gem(x, y, z, r * 0.42f, r, r * 0.42f, _ => m);
        s.Gem(x, y, z, r, r * 0.42f, r * 0.42f, _ => m);
    }

    /// <summary>Stand-ins for what is still missing. Stage 0 to 2.</summary>
    public static void Unfinished(Shape s, Building b, int stage)
    {
        bool advent = b.Id.StartsWith("adv");
        bool promise = b.Id.StartsWith("pro");
        float hx = b.Width / 2f - 0.25f, hz = (b.Height / 2f - 0.25f) * Deep, top = 0.35f + stage * (b.Width > 2 ? 0.75f : 0.45f);
        if (promise)
        {
            s.CutAbove(top, Glow(0xd8f6ff), p => (p.X + 20) % 0.45f < 0.10f || (p.Z + 20) % 0.45f < 0.10f ? Glow(0x9fe8ff) : M(0x3f7fa8));
            WarpIn(s, hx, hz, top, stage);
            return;
        }
        s.CutAbove(top, advent ? M(0xb0a5e0) : M(0xfff6e4), advent
            ? p => MathF.Sin(p.X * 6) * MathF.Sin(p.Z * 5) > 0.55f ? M(0x5a4590) : M(0x3a2f60)
            : p => (p.X + 20) % 0.45f < 0.12f ? M(0x6a4228) : (p.Z + 20) % 0.9f < 0.12f ? M(0x6a4228) : M(0x96643c));
        if (advent)
        {
            // Violet crystals and floating blocks: the building grows out of the ground by itself.
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 * 2 - 1) * hx * 0.92f, z = (i / 2 * 2 - 1) * hz * 0.92f;
                s.Gem(x, 0.25f + top * 0.35f, z, 0.17f, 0.45f + top * 0.4f, 0.17f, p => Glow(p.X > 0 ? 0xb06bff : 0xe0b0ff));
            }
            for (int i = 0; i < 7; i++)
                s.In(Turn(i * 40, i * 77, i * 25) * Move((Rnd(i + stage * 9) * 2 - 1) * hx * 0.75f, top + 0.35f + Rnd(i * 3 + stage) * 0.7f, (Rnd(i * 7 + stage) * 2 - 1) * hz * 0.6f), () => s.Box(0, 0, 0, 0.15f, 0.11f, 0.12f, 0.02f, M(i % 2 == 0 ? 0x8a78bd : 0x6d5da0)));
            return;
        }
        // Wooden scaffolding
        float high = top + 0.55f;
        for (int i = 0; i < 6; i++) s.Tube(V((i % 3 - 1) * hx, 0, (i / 3 * 2 - 1) * hz * 0.95f), V((i % 3 - 1) * hx, high, (i / 3 * 2 - 1) * hz * 0.95f), 0.06f, 0.06f, Wood);
        for (int side = -1; side <= 1; side += 2)
        {
            s.Box(0, high - 0.30f, side * hz * 0.95f, hx + 0.1f, 0.045f, 0.14f, 0.01f, Planks(0xc58a50, 0x7a4b2c, 0.5f));
            s.Tube(V(-hx, 0.1f, side * hz * 0.95f), V(0, high - 0.3f, side * hz * 0.95f), 0.04f, 0.04f, WoodDark);
            s.Tube(V(hx, 0.1f, side * hz * 0.95f), V(0, high - 0.3f, side * hz * 0.95f), 0.04f, 0.04f, WoodDark);
        }
        s.Box(-hx * 0.4f, 0.13f, hz + 0.12f, 0.32f, 0.10f, 0.12f, 0.02f, Planks(0xc58a50, 0x7a4b2c));
    }

    // ================ Advent: old violet stone, crystals, things that watch ================

    private static readonly Func<Vector3, Mat> Violet = Bricks(0x8577b8, 0x4d4378, 0x9d92cf), VioletDark = Bricks(0x5f5292, 0x382f5c, 0x7164a6);

    private static void Pad(Shape s, float hx, float hz, int stone, int joint, int seed)
    {
        s.Box(0, 0.06f, 0, hx, 0.10f, hz, 0.06f, p =>
        {
            float gx = (p.X + 20) / 0.42f, gz = (p.Z + 20) / 0.46f + ((int)gx & 1) * 0.5f;
            int id = (int)gx * 13 + (int)gz * 7 + seed;
            bool edge = MathF.Abs(p.X) > hx - 0.26f || MathF.Abs(p.Z) > hz - 0.28f;
            if (edge && Hash(id) % 5 < 2) return Moss;
            return gx - (int)gx < 0.18f || gz - (int)gz < 0.18f ? M(joint) : M(Hash(id) % 4 == 0 ? stone + 0x101010 : stone);
        });
    }

    /// <summary>Level 0 to 2: it grows darker, taller and more alive with every upgrade.</summary>
    private static void TheCell(Shape s, int f, int level)
    {
        (int roof, int roofDark, int cloth, int light, int dark, int white) = level switch
        {
            0 => (0x4668c8, 0x2c3f86, 0x3c55b5, 0xb978ff, 0x8a4df0, 0xf0d0ff),
            1 => (0x8a4cc4, 0x5a2c8a, 0x7a35b0, 0xff7bd0, 0xd043a8, 0xffd6f2),
            _ => (0xb0344e, 0x701c38, 0xa8203c, 0xff6a5a, 0xd02c48, 0xffe0b0),
        };
        const float hz = 1.88f * Deep;
        Pad(s, 1.9f, hz, 0x7d739f, 0x4f4672, 1);
        // Keep
        s.Box(0, 1.05f, -0.25f, 1.22f, 1.00f, 1.25f, 0.05f, Violet);
        s.Box(0, 2.06f, -0.25f, 1.34f, 0.11f, 1.37f, 0.03f, M(0x55497f));
        for (int i = 0; i < 6; i++) s.Box(-1.2f + i * 0.48f, 2.26f, 1.03f, 0.13f, 0.13f, 0.09f, 0.02f, M(0x9d92cf));
        for (int side = -1; side <= 1; side += 2) for (int i = 0; i < 4; i++) s.Box(side * 1.27f, 2.26f, 0.55f - i * 0.55f, 0.08f, 0.13f, 0.15f, 0.02f, M(0x9d92cf));
        // Corner towers with pointed roofs
        (float X, float Z, float H)[] towers = [(-1.35f, 1.15f, 2.05f), (1.35f, 1.15f, 2.05f), (-1.35f, -1.5f, 2.7f), (1.35f, -1.5f, 2.7f)];
        foreach ((float x, float z, float h) in towers)
        {
            s.Tube(V(x, 0, z), V(x, h, z), 0.47f, 0.42f, t => { float y = t * h; int row = (int)(y / 0.25f); return y / 0.25f - row < 0.28f ? M(0x4d4378) : M(row % 3 == 1 ? 0x9488c6 : 0x8577b8); });
            s.Tube(V(x, h, z), V(x, h + 0.13f, z), 0.53f, 0.53f, M(0x55497f));
            s.Tube(V(x, h + 0.13f, z), V(x, h + 1.05f, z), 0.50f, 0.03f, t => (t * 5) % 1 < 0.25f ? M(roofDark) : M(roof));
            s.Ball(x, h + 1.10f, z, 0.09f, Gold);
            s.Box(x, h - 0.55f, z + 0.42f, 0.09f, 0.17f, 0.06f, 0.02f, Glow(0xffd873));
        }
        // Gate with one bent bar: somebody got out
        s.Box(0, 0.72f, 1.02f, 0.58f, 0.68f, 0.09f, 0.03f, M(0x3b3260));
        s.Tube(V(0, 1.36f, 0.95f), V(0, 1.36f, 1.10f), 0.56f, 0.56f, M(0x3b3260));
        s.Box(0, 0.68f, 1.06f, 0.44f, 0.62f, 0.09f, 0.02f, _ => Glow(0x6fe0ff));
        s.Tube(V(0, 1.30f, 0.98f), V(0, 1.30f, 1.15f), 0.43f, 0.43f, Glow(0x6fe0ff));
        for (int i = 0; i < 4; i++)
        {
            float x = -0.33f + i * 0.22f;
            if (i == 2) s.Rope([V(x, 0.1f, 1.18f), V(x + 0.05f, 0.55f, 1.28f), V(x + 0.22f, 0.80f, 1.34f), V(x + 0.02f, 1.15f, 1.20f), V(x, 1.60f, 1.18f)], 0.045f, 0.045f, _ => Iron);
            else s.Tube(V(x, 0.08f, 1.18f), V(x, 1.66f, 1.18f), 0.045f, 0.045f, Iron);
        }
        s.Tube(V(-0.45f, 0.95f, 1.18f), V(0.45f, 0.95f, 1.18f), 0.04f, 0.04f, Iron);
        s.Box(0, 0.10f, 1.55f, 0.50f, 0.07f, 0.45f, 0.03f, M(0x9d92cf));
        for (int side = -1; side <= 1; side += 2)
        {
            s.Box(side * 0.80f, 1.42f, 1.03f, 0.17f, 0.42f, 0.04f, 0.01f, p => MathF.Abs(p.X) + MathF.Abs(p.Y) < 0.13f ? Gold : p.Y < -0.36f ? Gold : M(cloth));   // banners
            s.Ball(side * 0.66f, 0.92f, 1.22f, 0.08f, Glow(f % 2 == 0 ? 0xffe08a : 0xffb950));
        }
        // The cage on the roof, with the thing it holds floating inside
        float bob = MathF.Sin(f * MathF.PI / 2) * 0.05f;
        s.Tube(V(0, 2.12f, -0.3f), V(0, 2.32f, -0.3f), 0.82f, 0.78f, M(0x6d5da0));
        s.In(Turn(0, f * 22.5f, 0) * Move(0, 2.92f + bob, -0.3f), () => s.Gem(0, 0, 0, 0.32f, 0.50f, 0.32f, p => Glow(p.Y > 0.25f ? white : p.X * p.Z > 0 ? light : dark)));
        for (int i = 0; i < 9; i++)
        {
            (float sn, float c) = MathF.SinCos((i + 0.5f) * MathF.Tau / 9);
            s.Rope([V(c * 0.70f, 2.30f, sn * 0.70f - 0.3f), V(c * 0.72f, 2.95f, sn * 0.72f - 0.3f), V(c * 0.45f, 3.45f, sn * 0.45f - 0.3f), V(0, 3.68f, -0.3f)], 0.05f, 0.05f, _ => Gold);
        }
        s.Ring(V(0, 2.85f, -0.3f), Vector3.UnitY, 0.73f, 0.045f, Gold);
        s.Ring(V(0, 3.84f, -0.3f), Vector3.UnitZ, 0.13f, 0.045f, Gold);
        if (level > 0)
        {
            // Horn-shaped buttresses, crystals breaking through the walls and a crown of floating shards
            for (int side = -1; side <= 1; side += 2)
            {
                s.Rope([V(side * 1.72f, 0, 0.35f), V(side * 1.98f, 0.95f, 0.30f), V(side * 1.92f, 1.75f, 0.25f), V(side * 1.58f, 2.35f, 0.20f)], 0.26f, 0.05f, t => t > 0.75f ? Glow(light) : (t * 8) % 1 < 0.28f ? M(0x382f5c) : M(0x5f5292));
                Crystal(s, side * 1.02f, 1.45f, 1.05f, 0.15f, 0.55f, -side * 24, 0, dark, white, f % 2 == 0);
                Crystal(s, side * 1.78f, 0.05f, 1.72f, 0.17f, 0.60f, -side * 18, 0, dark, white, f % 2 == 1);
            }
            for (int i = 0; i < 5; i++)
            {
                float a = (i + f / 4f * (level == 2 ? 1 : 0.5f)) * MathF.Tau / 5;
                s.Gem(MathF.Cos(a) * 1.10f, 3.25f + (i + f) % 2 * 0.08f, MathF.Sin(a) * 1.0f - 0.3f, 0.11f, 0.24f, 0.11f, p => Glow(p.X > 0 ? dark : white));
            }
        }
        if (level > 1)
        {
            // A single eye opens over the keep, between two great horns
            for (int side = -1; side <= 1; side += 2)
                s.Rope([V(side * 0.62f, 3.55f, -0.35f), V(side * 1.05f, 3.95f, -0.35f), V(side * 1.10f, 4.45f, -0.35f), V(side * 0.72f, 4.85f, -0.35f)], 0.20f, 0.03f, t => t > 0.7f ? Glow(0xffb070) : (t * 7) % 1 < 0.28f ? M(0x382f5c) : M(0x5f5292));
            s.Egg(0, 4.22f + bob, -0.3f, 0.58f, f == 3 ? 0.30f : 0.46f, 0.34f, p =>
            {
                float d = p.X * p.X * 1.4f + p.Y * p.Y;
                return p.X * p.X * 9 + p.Y * p.Y < 0.30f ? new Mat(0x1a0c18) : d < 0.42f ? Glow(0xff8a3a) : d < 0.50f ? Glow(0xffe08a) : M(0xf4e4ea);
            });
            for (int i = 0; i < 7; i++) s.Tube(V((i - 3) * 0.17f, 4.55f + bob - MathF.Abs(i - 3) * 0.05f, -0.25f), V((i - 3) * 0.24f, 4.90f + bob - MathF.Abs(i - 3) * 0.07f, -0.25f), 0.06f, 0.01f, M(roofDark));
        }
        Vine(s, [V(-1.18f, 0.2f, 1.05f), V(-1.10f, 0.9f, 1.03f), V(-0.95f, 1.35f, 1.02f)], 3);
        Vine(s, [V(1.75f, 0.2f, 1.35f), V(1.62f, 0.8f, 1.50f), V(1.45f, 1.5f, 1.56f), V(1.30f, 1.9f, 1.55f)], 8);
        Vine(s, [V(-1.30f, 2.18f, 0.6f), V(-1.30f, 1.7f, 0.65f)], 5);
        Meadow(s, 1.92f, hz + 0.02f, 2, 15);
        Rock(s, -1.72f, 0.1f, 1.95f, 0.20f, 4); Rock(s, 1.80f, 0.1f, 0.3f, 0.18f, 6);
    }

    private static void Book(Shape s, float y, float hx, float hy, float hz, float turn, int cover, float x = 0, float z = 0)
    {
        s.In(Turn(0, turn, 0) * Move(x, y, z), () =>
        {
            s.Box(0.03f, 0, 0, hx, hy - 0.05f, hz - 0.05f, 0.01f, p => (p.Y + 5) % 0.13f < 0.05f ? M(0xcdbf9f) : M(0xf6ecd2));
            s.Box(0, hy - 0.035f, 0, hx + 0.05f, 0.055f, hz + 0.03f, 0.02f, p => MathF.Abs(MathF.Abs(p.X) - hx + 0.10f) < 0.045f || MathF.Abs(MathF.Abs(p.Z) - hz + 0.12f) < 0.045f ? Gold : M(cover));
            s.Box(0, -hy + 0.035f, 0, hx + 0.05f, 0.055f, hz + 0.03f, 0.02f, M(cover));
            s.Box(-hx - 0.02f, 0, 0, 0.06f, hy, hz + 0.03f, 0.03f, p => MathF.Abs(MathF.Abs(p.Z) - hz * 0.55f) < 0.06f ? Gold : M(cover));
        });
    }

    private static void ForbiddenLibrary(Shape s, int f, int _)
    {
        const float hz = 0.9f * Deep;
        Pad(s, 0.92f, hz, 0x7d739f, 0x4f4672, 4);
        Book(s, 0.36f, 0.72f, 0.22f, 0.66f, 6, 0xa93a55);
        Book(s, 0.76f, 0.64f, 0.18f, 0.60f, -12, 0x3f62bf);
        Book(s, 1.10f, 0.56f, 0.16f, 0.54f, 9, 0x3f9a68);
        // An open book on top. Its eye blinks once per loop.
        for (int side = -1; side <= 1; side += 2)
            s.In(Turn(0, 0, side * 12) * Move(side * 0.30f, 1.42f, 0.02f), () =>
            {
                s.Box(0, -0.06f, 0, 0.34f, 0.035f, 0.44f, 0.01f, M(0x4a3476));
                s.Box(0, 0.01f, 0, 0.31f, 0.05f, 0.40f, 0.02f, p => (p.Z + 5) % 0.16f < 0.05f && MathF.Abs(p.X) < 0.22f && p.Z > -0.3f ? M(0x9a8fae) : M(0xfbf3dc));
            });
        float bob = MathF.Sin(f * MathF.PI / 2) * 0.06f;
        s.Egg(0, 1.98f + bob, 0.05f, 0.30f, f == 3 ? 0.07f : 0.20f, 0.17f, p => f == 3 ? M(0x4a3476) : p.X * p.X + p.Y * p.Y * 0.6f < 0.12f ? new Mat(0x15121c) : p.X * p.X + p.Y * p.Y * 0.6f < 0.40f ? Glow(0xffcf62) : White);
        for (int i = 0; i < 3; i++)   // loose pages circling
        {
            float a = (f / 4f + i) * MathF.Tau / 3;
            s.In(Turn(20 * i, -a * 57, 25) * Move(MathF.Cos(a) * 0.68f, 1.80f + i * 0.12f, MathF.Sin(a) * 0.55f), () => s.Box(0, 0, 0, 0.11f, 0.02f, 0.14f, 0.005f, White));
        }
        // Candles and ink
        s.Tube(V(0.66f, 0.1f, 0.78f), V(0.66f, 0.42f, 0.78f), 0.07f, 0.07f, White);
        s.Limb(V(0.66f, 0.50f, 0.78f), V(0.66f, 0.60f + (f % 2) * 0.05f, 0.78f), 0.055f, 0.02f, Glow(0xffc95a));
        s.Limb(V(-0.40f, 0.56f, 0.72f), V(-0.42f, 0.22f, 0.76f), 0.07f, 0.05f, new Mat(0x2a2536, Kind.Ink));
        s.Egg(-0.42f, 0.14f, 0.86f, 0.22f, 0.05f, 0.14f, new Mat(0x2a2536, Kind.Ink));
        Meadow(s, 0.94f, hz + 0.02f, 21, 9);
    }

    private static void AbyssCave(Shape s, int f, int _)
    {
        const float hz = 1.36f * Deep;
        // A hill shaped like a demon hound's head: ears, glowing eyes and fangs around the entrance.
        Mat Rocky(Vector3 n) => n.Y > 0.72f + 0.10f * MathF.Sin(n.X * 9 + n.Z * 5) ? (MathF.Sin(n.X * 23) * MathF.Sin(n.Z * 19) > 0.3f ? LeafLight : Moss)
            : MathF.Sin(n.X * 11 + n.Y * 17) * MathF.Sin(n.Z * 13 - n.Y * 7) > 0.35f ? M(0x6a5d99) : M(0x8073b0);
        s.Blend(0.22f, () =>
        {
            s.Dome(0, 0, -0.10f, 1.30f, 1.75f, 1.32f, Rocky);
            s.Dome(-0.85f, 0, 0.35f, 0.62f, 0.85f, 0.85f, Rocky);
            s.Dome(0.85f, 0, 0.35f, 0.62f, 0.85f, 0.85f, Rocky);
            s.Egg(0, 1.12f, 0.95f, 0.70f, 0.30f, 0.42f, _ => M(0x8073b0));   // snout above the entrance
        });
        s.Egg(0, 1.30f, 1.30f, 0.20f, 0.13f, 0.13f, Dark);
        s.Egg(0, 0.42f, 1.10f, 0.56f, 0.66f, 0.42f, _ => new Mat(0x1a1428));
        s.Egg(0, 0.14f, 1.46f, 0.38f, 0.07f, 0.24f, M(0xd0557c));   // a tongue for a doormat
        for (int side = -1; side <= 1; side += 2)
        {
            Mat eye = side < 0 ? Glow(f == 2 ? 0xc8e6ff : 0x5fb4ff) : Glow(f == 2 ? 0xffd9ef : 0xff72bd);
            s.In(Turn(0, 0, side * 16) * Move(side * 0.52f, 1.40f, 1.02f), () => s.Egg(0, 0, 0, 0.20f, 0.13f, 0.14f, eye));
            s.Tube(V(side * 0.36f, 0.98f, 1.34f), V(side * 0.32f, 0.58f, 1.40f), 0.12f, 0.015f, White);
            s.Tube(V(side * 0.14f, 0.98f, 1.40f), V(side * 0.13f, 0.76f, 1.42f), 0.075f, 0.012f, White);
            s.Tube(V(side * 0.40f, 0.05f, 1.38f), V(side * 0.36f, 0.34f, 1.40f), 0.09f, 0.012f, White);
            // Ears: blue on the left, pink on the right
            Mat ear = side < 0 ? M(0x5c86ea) : M(0xff82bf), inner = side < 0 ? M(0xa9c6ff) : M(0xffc4e2);
            s.In(Turn(0, 0, -side * 20) * Move(side * 0.82f, 1.42f, 0.05f), () =>
            {
                s.Tube(V(0, 0, 0), V(0, 1.00f, 0), 0.40f, 0.03f, ear);
                s.Tube(V(0, 0.08f, 0.17f), V(0, 0.72f, 0.09f), 0.24f, 0.02f, inner);
            });
            // Torches
            s.Tube(V(side * 1.10f, 0, 1.40f), V(side * 1.10f, 0.72f, 1.40f), 0.06f, 0.075f, WoodDark);
            s.Limb(V(side * 1.10f, 0.80f, 1.40f), V(side * 1.10f + (f % 2 * 0.08f - 0.04f), 1.05f + (f + side + 1) % 3 * 0.05f, 1.40f), 0.11f, 0.02f, t => t < 0.5f ? inner.Rgb == 0xa9c6ff ? Glow(0xd8ecff) : Glow(0xffe4f3) : side < 0 ? Glow(0x5fb4ff) : Glow(0xff72bd));
        }
        // Bones
        s.Limb(V(0.70f, 0.08f, 1.58f), V(1.02f, 0.08f, 1.66f), 0.05f, 0.05f, White);
        s.Ball(0.68f, 0.10f, 1.53f, 0.075f, White); s.Ball(0.68f, 0.08f, 1.64f, 0.07f, White); s.Ball(1.05f, 0.10f, 1.61f, 0.075f, White); s.Ball(1.04f, 0.08f, 1.72f, 0.07f, White);
        Rock(s, -1.25f, 0.12f, 1.25f, 0.24f, 3, 0x6a5d99); Rock(s, 1.30f, 0.12f, 0.75f, 0.22f, 9, 0x6a5d99);
        Tuft(s, -0.2f, -0.1f, 3); s.In(Move(0.25f, 1.66f, 0.15f), () => Tuft(s, 0, 0, 5, 1.2f)); s.In(Move(-0.30f, 1.64f, 0.05f), () => Tuft(s, 0, 0, 8, 1.2f));
        Meadow(s, 1.38f, hz, 31, 13);
    }

    private static void Crystal(Shape s, float x, float y, float z, float r, float h, float tilt, float turn, int dark, int light, bool lit) =>
        s.In(Turn(0, turn, tilt) * Move(x, y, z), () => s.Gem(0, h * 0.45f, 0, r, h, r, p =>
            p.Y > 0.62f * h || p.X > -0.05f * r && p.X < 0.35f * r ? Glow(light) : p.X > 0 ? lit ? Glow(dark) : M(dark) : lit ? Glow(Blend(dark, light, 0.6f)) : M(Blend(dark, light, 0.3f))));

    private static int Blend(int a, int b, float t)
    {
        int Channel(int shift) => (int)((a >> shift & 255) * (1 - t) + (b >> shift & 255) * t) << shift;
        return Channel(16) | Channel(8) | Channel(0);
    }

    private static void GemMine(Shape s, int f, int _)
    {
        const float hz = 1.36f * Deep;
        Mat Hill(Vector3 n) => n.Y > 0.66f + 0.12f * MathF.Sin(n.X * 8 + n.Z * 6) ? (MathF.Sin(n.X * 21) * MathF.Sin(n.Z * 17) > 0.3f ? LeafLight : Moss) : MathF.Sin(n.Y * 24 + n.X * 4) > 0.55f ? M(0x6a5d99) : M(0x8073b0);
        s.Blend(0.25f, () =>
        {
            s.Dome(-0.30f, 0, -0.35f, 1.05f, 1.45f, 1.15f, Hill);
            s.Dome(0.62f, 0, -0.10f, 0.78f, 0.95f, 1.05f, Hill);
            s.Dome(-0.85f, 0, 0.55f, 0.50f, 0.60f, 0.70f, Hill);
        });
        // Crystals: one glows at a time
        Crystal(s, -0.25f, 1.15f, -0.45f, 0.34f, 1.15f, 4, 20, 0xa04df0, 0xeab8ff, f == 0);
        Crystal(s, -0.72f, 0.95f, -0.25f, 0.24f, 0.80f, 28, 0, 0xf04fb8, 0xffc4ea, f == 1);
        Crystal(s, 0.22f, 1.05f, -0.55f, 0.24f, 0.85f, -22, 10, 0x4f9bf5, 0xbfe6ff, f == 2);
        Crystal(s, 0.95f, 0.62f, -0.20f, 0.23f, 0.75f, -20, 30, 0xa04df0, 0xeab8ff, f == 3);
        Crystal(s, 1.18f, 0.15f, 0.70f, 0.17f, 0.52f, -25, 0, 0xf04fb8, 0xffc4ea, f == 0);
        Crystal(s, -1.18f, 0.12f, 0.95f, 0.16f, 0.50f, 24, 0, 0x4f9bf5, 0xbfe6ff, f == 1);
        // Entrance
        s.Box(0.22f, 0.45f, 0.95f, 0.42f, 0.45f, 0.30f, 0.04f, new Mat(0x1a1428));
        for (int side = -1; side <= 1; side += 2) s.Box(0.22f + side * 0.46f, 0.48f, 1.22f, 0.09f, 0.48f, 0.10f, 0.02f, Wood);
        s.Box(0.22f, 1.00f, 1.24f, 0.66f, 0.10f, 0.12f, 0.02f, Wood);
        s.Gem(0.22f, 1.02f, 1.38f, 0.14f, 0.16f, 0.07f, p => p.Y > 0 ? Glow(0xffc4ea) : Glow(0xc06bff));
        s.Ball(0.52f, 0.78f, 1.36f, 0.075f, Glow(f % 2 == 0 ? 0xffe08a : 0xffb950));
        // Rails and a loaded cart that rolls out and in
        for (int i = 0; i < 4; i++) s.Box(0.22f, 0.06f, 1.12f + i * 0.17f, 0.34f, 0.03f, 0.045f, 0.01f, WoodDark);
        for (int side = -1; side <= 1; side += 2) s.Box(0.22f + side * 0.21f, 0.11f, 1.35f, 0.035f, 0.03f, 0.34f, 0.01f, Steel);
        float roll = f switch { 0 => 0, 1 => 0.06f, 2 => 0.12f, _ => 0.06f };
        s.In(Move(0.22f, 0.32f, 1.28f + roll), () =>
        {
            s.Box(0, 0, 0, 0.27f, 0.15f, 0.21f, 0.03f, p => p.Y > 0.09f ? Iron : M(0x8a5a38));
            for (int i = 0; i < 4; i++) s.Gem(-0.15f + i * 0.10f, 0.20f + (i & 1) * 0.05f, (i & 1) * 0.12f - 0.06f, 0.10f, 0.15f, 0.10f, p => p.X > 0 ? Glow(i % 2 == 0 ? 0xff7bd0 : 0x7fd0ff) : Glow(i % 2 == 0 ? 0xffc4ea : 0xd0f0ff));
        });
        s.In(Turn(0, 0, 35) * Move(-0.62f, 0.32f, 1.38f), () => { s.Tube(V(0, -0.25f, 0), V(0, 0.30f, 0), 0.04f, 0.04f, Wood); s.Rope([V(-0.24f, 0.22f, 0), V(0, 0.32f, 0), V(0.24f, 0.22f, 0)], 0.05f, 0.05f, _ => Steel); });   // pickaxe
        Rock(s, -1.05f, 0.10f, 1.40f, 0.20f, 5, 0x6a5d99); Rock(s, 1.25f, 0.14f, 1.20f, 0.24f, 2, 0x6a5d99);
        Meadow(s, 1.38f, hz, 47, 13);
    }

    /// <summary>The bubbling pool shared by the spring and both buildings on it.</summary>
    private static void Pool(Shape s, float y, float rx, float rz, int f)
    {
        s.Egg(0, y, 0, rx, 0.07f, rz, p => MathF.Sin(p.X * 7 + f * MathF.PI / 4) * MathF.Sin(p.Z * 6 - f * MathF.PI / 4) > 0.35f ? PinkLight : Pink);
        for (int i = 0; i < 3; i++) { float t = (f / 8f + i / 3f) % 1; s.Ball(MathF.Cos(i * 2.2f) * rx * 0.5f, y + 0.04f, MathF.Sin(i * 2.2f) * rz * 0.45f, 0.05f + t * 0.09f, PinkLight); }
    }

    private static void ChainedWell(Shape s, int f, int _)
    {
        const float hz = 0.86f * Deep;
        Pad(s, 1.4f, hz, 0x7d739f, 0x4f4672, 9);
        s.Tube(V(0, 0, 0), V(0, 0.52f, 0), 0.92f, 0.82f, t => t > 0.80f ? M(0x9d92cf) : (t * 3) % 1 < 0.22f ? M(0x4d4378) : M(0x8577b8));
        for (int i = 0; i < 12; i++) { (float sn, float c) = MathF.SinCos(i * MathF.Tau / 12); s.Box(c * 0.78f, 0.55f, sn * 0.78f, 0.15f, 0.09f, 0.15f, 0.05f, M(i % 3 == 0 ? 0x7164a6 : 0x9d92cf)); }
        Pool(s, 0.56f, 0.64f, 0.64f, f);
        // Four claws hold a crystal over the spring; it drinks the light
        for (int i = 0; i < 4; i++)
        {
            (float sn, float c) = MathF.SinCos((i + 0.5f) * MathF.Tau / 4);
            s.Rope([V(c * 1.12f, 0.05f, sn * 1.00f), V(c * 1.22f, 0.75f, sn * 1.02f), V(c * 0.95f, 1.35f, sn * 0.80f), V(c * 0.42f, 1.62f, sn * 0.36f)], 0.17f, 0.05f, t => t > 0.8f ? Gold : (t * 9) % 1 < 0.3f ? M(0x382f5c) : M(0x5f5292));
        }
        float bob = MathF.Sin(f * MathF.PI / 4) * 0.05f;
        s.In(Turn(0, f * 11.25f, 0) * Move(0, 1.48f + bob, 0), () => s.Gem(0, 0, 0, 0.27f, 0.40f, 0.27f, p => p.X * p.Z > 0 ? Glow(0xff8fdc) : Glow(0xc97bff)));
        for (int i = 0; i < 3; i++) { float t = (f / 8f + i / 3f) % 1; Star(s, MathF.Sin(i * 2.5f) * 0.28f, 0.65f + t * 0.65f, MathF.Cos(i * 2.5f) * 0.28f, 0.15f * (1 - t * 0.6f), PinkLight); }
        for (int side = -1; side <= 1; side += 2)   // chains
            for (int i = 0; i < 5; i++) { float t = i / 4f; s.Ring(V(side * (0.95f + t * 0.35f), 0.60f - MathF.Sin(t * 2.2f) * 0.25f - t * 0.18f, 0.66f + t * 0.20f), i % 2 == 0 ? Vector3.UnitY : Vector3.UnitZ, 0.07f, 0.03f, Steel); }
        Meadow(s, 1.42f, hz + 0.02f, 55, 11);
    }

    // ================ Justice: white marble, red roofs, roses and machines ================

    private static readonly Func<Vector3, Mat> Marble = Bricks(0xf7f0e2, 0xcfc2b4, 0xfffaf0, 0.5f, 0.28f), RedTiles = Tiles(0xe5484d, 0xa82a3c);

    private static void Rose(Shape s, float x, float y, float z, float r, int seed)
    {
        s.Ball(x, y, z, r, M(Hash(seed) % 4 == 0 ? 0xffc0cc : Hash(seed) % 4 == 1 ? 0xffffff : 0xf0344e));
        s.Ball(x - r * 0.2f, y + r * 0.35f, z + r * 0.45f, r * 0.55f, M(Hash(seed) % 4 == 0 ? 0xff8fa6 : Hash(seed) % 4 == 1 ? 0xffd9df : 0xb81a38));
    }

    private static void Hedge(Shape s, float x, float z, float hx, float hz, float h, int seed)
    {
        s.Box(x, h / 2, z, hx, h / 2, hz, 0.09f, p => MathF.Sin(p.X * 25 + seed) * MathF.Sin(p.Y * 21 + p.Z * 23) > 0.25f ? LeafLight : Leaf);
        int n = (int)((hx + hz) * 5);
        for (int i = 0; i < n; i++) Rose(s, x + (Rnd(seed + i) * 2 - 1) * hx * 0.9f, h * (0.55f + 0.5f * Rnd(seed + i * 3)), z + hz * (i % 3 == 0 ? 0 : 1), 0.095f, seed + i);
    }

    private static void Courthouse(Shape s, int f, int _)
    {
        const float hz = 1.88f * Deep;
        Pad(s, 1.9f, hz, 0xd9cfc4, 0xaea295, 3);
        // Wings
        s.Box(0, 0.80f, -0.70f, 1.72f, 0.72f, 0.95f, 0.04f, Marble);
        s.Box(0, 1.56f, -0.70f, 1.82f, 0.08f, 1.05f, 0.02f, White);
        for (int side = -1; side <= 1; side += 2)
        {
            s.In(Turn(0, 90, 0) * Move(side * 1.16f, 1.62f, -0.70f), () => s.Roof(0, 0, 0, 1.06f, 0.62f, 0.68f, RedTiles));
            for (int i = 0; i < 2; i++)
            {
                s.Box(side * (1.05f + i * 0.40f), 0.85f, 0.26f, 0.12f, 0.30f, 0.05f, 0.02f, _ => Glow(0x8fdcff));
                s.Box(side * (1.05f + i * 0.40f), 0.50f, 0.28f, 0.16f, 0.05f, 0.08f, 0.01f, White);
            }
        }
        // Middle hall and its portico
        s.Box(0, 1.02f, -0.35f, 0.86f, 0.98f, 1.10f, 0.03f, Marble);
        s.Box(0, 0.12f, 1.05f, 1.05f, 0.12f, 0.75f, 0.02f, p => (p.Z + 5) % 0.28f < 0.07f ? M(0xcfc2b4) : White);
        s.Box(0, 0.24f, 0.85f, 0.98f, 0.12f, 0.50f, 0.02f, White);
        s.Box(0, 0.86f, 0.76f, 0.26f, 0.52f, 0.06f, 0.02f, p => MathF.Abs(p.X) < 0.035f ? Gold : M(0x8a4a2c));
        s.Tube(V(0, 1.36f, 0.70f), V(0, 1.36f, 0.83f), 0.26f, 0.26f, Glow(0xffd873));
        for (int i = 0; i < 4; i++)
        {
            float x = -0.81f + i * 0.54f;
            s.Tube(V(x, 0.34f, 1.18f), V(x, 1.72f, 1.18f), 0.14f, 0.125f, White);
            s.Box(x, 0.40f, 1.18f, 0.18f, 0.06f, 0.18f, 0.02f, Gold); s.Box(x, 1.74f, 1.18f, 0.18f, 0.06f, 0.18f, 0.02f, Gold);
        }
        s.Box(0, 1.90f, 0.35f, 1.06f, 0.11f, 1.10f, 0.02f, White);
        s.Roof(0, 2.00f, 0.32f, 1.14f, 0.66f, 1.14f, p => p.Z > 1.08f ? (MathF.Abs(p.X) * 0.66f + p.Y * 1.14f > 0.62f ? Gold : White) : RedTiles(p));
        // Scales on the pediment
        s.Tube(V(0, 2.10f, 1.52f), V(0, 2.42f, 1.52f), 0.035f, 0.035f, Gold);
        s.Tube(V(-0.26f, 2.36f, 1.52f), V(0.26f, 2.36f, 1.52f), 0.035f, 0.035f, Gold);
        for (int side = -1; side <= 1; side += 2) s.Egg(side * 0.26f, 2.19f, 1.52f, 0.11f, 0.05f, 0.05f, Gold);
        // Dome and lantern
        s.Tube(V(0, 1.9f, -0.75f), V(0, 2.75f, -0.75f), 0.70f, 0.66f, t => (t * 4) % 1 < 0.14f ? M(0xcfc2b4) : White);
        for (int i = 0; i < 8; i++) { (float sn, float c) = MathF.SinCos((i + 0.5f) * MathF.Tau / 8); s.Box(c * 0.66f, 2.45f, sn * 0.66f - 0.75f, 0.10f, 0.17f, 0.10f, 0.03f, Glow(0x8fdcff)); }
        s.Dome(0, 2.75f, -0.75f, 0.76f, 0.66f, 0.76f, n => MathF.Abs(MathF.Sin(MathF.Atan2(n.Z, n.X) * 4)) < 0.22f ? Gold : M(0xe5484d));
        s.Tube(V(0, 3.38f, -0.75f), V(0, 3.62f, -0.75f), 0.16f, 0.12f, White);
        s.Ball(0, 3.76f, -0.75f, 0.17f, Glow(f % 4 == 0 ? 0xffffff : 0xffdf7e));
        Flag(s, -1.62f, 1.6f, 0.15f, 1.25f, f, M(0x3f6fd8), White);
        Flag(s, 1.42f, 1.6f, 0.15f, 1.25f, f + 1, M(0xe5344a), Gold);
        Hedge(s, -1.48f, 1.55f, 0.30f, 0.30f, 0.42f, 11); Hedge(s, 1.48f, 1.55f, 0.30f, 0.30f, 0.42f, 17);
        Hedge(s, -1.48f, 0.62f, 0.30f, 0.16f, 0.34f, 23); Hedge(s, 1.48f, 0.62f, 0.30f, 0.16f, 0.34f, 29);
        Meadow(s, 1.92f, hz + 0.02f, 61, 14);
    }

    private static void RoseGarden(Shape s, int f, int _)
    {
        const float hz = 0.9f * Deep;
        Pad(s, 0.92f, hz, 0xd9cfc4, 0xaea295, 7);
        Hedge(s, 0, -0.80f, 0.82f, 0.14f, 0.55f, 41);
        for (int side = -1; side <= 1; side += 2) Hedge(s, side * 0.72f, 0.05f, 0.15f, 0.62f, 0.42f, 43 + side);
        // Trellis arch covered in roses
        for (int side = -1; side <= 1; side += 2) { s.Tube(V(side * 0.50f, 0.1f, 0.82f), V(side * 0.50f, 1.15f, 0.82f), 0.06f, 0.06f, White); s.Tube(V(side * 0.50f, 0.1f, 0.55f), V(side * 0.50f, 1.15f, 0.55f), 0.06f, 0.06f, White); }
        for (int i = 0; i <= 8; i++)
        {
            float a = i * MathF.PI / 8;
            s.Ball(MathF.Cos(a) * 0.52f, 1.12f + MathF.Sin(a) * 0.45f, 0.68f, 0.17f, i % 2 == 0 ? Leaf : LeafLight);
            Rose(s, MathF.Cos(a + 0.15f) * 0.56f, 1.14f + MathF.Sin(a + 0.15f) * 0.50f, 0.84f, 0.115f, 71 + i);
        }
        for (int i = 0; i < 3; i++) { Rose(s, -0.52f, 0.35f + i * 0.28f, 0.92f, 0.085f, 90 + i); Rose(s, 0.54f, 0.45f + i * 0.26f, 0.92f, 0.085f, 95 + i); }
        // Fountain
        s.Tube(V(0, 0.08f, 0), V(0, 0.30f, 0), 0.42f, 0.46f, White);
        s.Egg(0, 0.31f, 0, 0.38f, 0.04f, 0.38f, p => MathF.Sin(p.X * 8 + f * 1.57f) > 0.4f ? Glow(0xdcf6ff) : Glow(0x74ccff));
        s.Tube(V(0, 0.28f, 0), V(0, 0.68f, 0), 0.08f, 0.06f, White);
        s.Egg(0, 0.72f, 0, 0.23f, 0.07f, 0.23f, White);
        for (int i = 0; i < 4; i++) { (float sn, float c) = MathF.SinCos(i * MathF.Tau / 4 + f * 0.4f); float t = (f + i) % 4 / 4f; s.Ball(c * (0.12f + t * 0.20f), 0.92f - t * t * 0.45f, sn * (0.12f + t * 0.20f), 0.06f, Glow(0xdcf6ff)); }
        Meadow(s, 0.94f, hz + 0.02f, 83, 9);
    }

    private static void TrainingHall(Shape s, int f, int _)
    {
        const float hz = 1.38f * Deep;
        Pad(s, 1.4f, hz, 0xe0c897, 0xc4a570, 5);   // sand
        // Hall
        s.Box(0, 0.72f, -0.68f, 1.22f, 0.66f, 0.72f, 0.03f, Marble);
        foreach (float x in new[] { -1.2f, -0.45f, 0.45f, 1.2f }) s.Box(x, 0.72f, 0.03f, 0.08f, 0.68f, 0.07f, 0.02f, WoodDark);
        s.Box(0, 1.36f, 0.04f, 1.26f, 0.07f, 0.07f, 0.02f, WoodDark);
        s.In(Turn(0, 90, 0) * Move(0, 1.38f, -0.68f), () => s.Roof(0, 0, 0, 0.92f, 0.85f, 1.36f, RedTiles));
        s.In(Turn(0, 90, 0) * Move(0, 2.17f, -0.68f), () => s.Box(0, 0, 0, 0.07f, 0.06f, 1.40f, 0.03f, Gold));
        s.Box(0, 0.56f, 0.06f, 0.30f, 0.46f, 0.07f, 0.02f, Planks(0x9a5f38, 0x6a3c24, 0.15f));
        for (int side = -1; side <= 1; side += 2) s.Box(side * 0.82f, 0.85f, 0.06f, 0.17f, 0.20f, 0.05f, 0.02f, p => MathF.Abs(p.X) < 0.03f || MathF.Abs(p.Y) < 0.03f ? WoodDark : Glow(0xffd873));
        // Shield and crossed swords over the door
        s.In(Move(0, 1.72f, 0.22f), () =>
        {
            for (int side = -1; side <= 1; side += 2) s.In(Turn(0, 0, side * 45), () => { s.Box(0, 0.10f, -0.02f, 0.05f, 0.50f, 0.03f, 0.01f, Metal(0xe4ecfb)); s.Box(0, -0.34f, 0, 0.14f, 0.04f, 0.05f, 0.01f, Gold); });
            s.Egg(0, 0, 0.06f, 0.27f, 0.31f, 0.09f, n => MathF.Abs(n.X) < 0.18f || MathF.Abs(n.Y - 0.1f) < 0.16f ? White : M(0x3f6fd8));
        });
        // Yard: fence, straw dummy, target, sword rack
        for (int i = 0; i < 7; i++) { float x = -1.32f + i * 0.44f; if (i == 3) continue; s.Box(x, 0.24f, 1.50f, 0.07f, 0.24f, 0.05f, 0.02f, Wood); }
        s.Box(-0.88f, 0.28f, 1.50f, 0.50f, 0.045f, 0.035f, 0.01f, WoodDark); s.Box(0.88f, 0.28f, 1.50f, 0.50f, 0.045f, 0.035f, 0.01f, WoodDark);
        float hit = f == 1 ? 14 : f == 2 ? -8 : 0;
        s.In(Turn(0, 0, hit) * Move(-0.78f, 0.05f, 0.82f), () =>
        {
            s.Tube(V(0, 0, 0), V(0, 0.5f, 0), 0.05f, 0.05f, WoodDark);
            s.Egg(0, 0.62f, 0, 0.22f, 0.26f, 0.19f, p => (p.Y + 5) % 0.5f < 0.14f ? M(0xb98a3c) : M(0xecc15c));
            s.Tube(V(-0.36f, 0.68f, 0), V(0.36f, 0.68f, 0), 0.065f, 0.065f, M(0xecc15c));
            s.Ball(0, 0.98f, 0, 0.17f, M(0xf6dfa0));
            s.Box(0, 0.98f, 0.16f, 0.09f, 0.025f, 0.03f, 0.005f, Dark);
        });
        s.In(Turn(-12, 0, 0) * Move(0.78f, 0.62f, 0.72f), () =>
        {
            s.Tube(V(0, 0, -0.06f), V(0, 0, 0.06f), 0.36f, 0.36f, White); s.Tube(V(0, 0, 0), V(0, 0, 0.075f), 0.27f, 0.27f, M(0xe5344a)); s.Tube(V(0, 0, 0), V(0, 0, 0.09f), 0.17f, 0.17f, White); s.Tube(V(0, 0, 0), V(0, 0, 0.105f), 0.09f, 0.09f, M(0xe5344a));
            s.Tube(V(0.08f, 0.06f, 0.08f), V(0.20f, 0.16f, 0.42f), 0.03f, 0.03f, WoodDark);
            s.Tube(V(-0.22f, -0.6f, -0.05f), V(-0.10f, 0.1f, -0.05f), 0.045f, 0.045f, Wood); s.Tube(V(0.22f, -0.6f, -0.05f), V(0.10f, 0.1f, -0.05f), 0.045f, 0.045f, Wood);
        });
        Flag(s, -1.28f, 1.3f, 0.0f, 1.25f, f, M(0xe5344a), White);
        Hedge(s, 1.18f, 0.22f, 0.16f, 0.16f, 0.34f, 91);
        Meadow(s, 1.42f, hz + 0.02f, 97, 12);
    }

    private static void Gear(Shape s, float r, float thick, int teeth, Mat m, Mat hub)
    {
        s.Tube(V(0, 0, -thick), V(0, 0, thick), r, r, m);
        for (int i = 0; i < teeth; i++) s.In(Turn(0, 0, i * 360f / teeth), () => s.Box(0, r + 0.03f, 0, 0.075f, 0.10f, thick, 0.02f, m));
        s.Tube(V(0, 0, -thick), V(0, 0, thick + 0.04f), r * 0.45f, r * 0.45f, hub);
    }

    private static void Workshop(Shape s, int f, int _)
    {
        const float hz = 1.38f * Deep;
        Pad(s, 1.4f, hz, 0xb9b4c2, 0x8c8799, 6);
        // Hangar with a round tin roof
        s.Box(-0.32f, 0.55f, -0.30f, 0.98f, 0.52f, 1.02f, 0.03f, p => p.Y < -0.30f ? M(0xb9602a) : Planks(0xffa53c, 0xd97a26, 0.26f)(p));
        s.Tube(V(-0.32f, 1.02f, -1.38f), V(-0.32f, 1.02f, 0.80f), 0.98f, 0.98f, t => (t * 9) % 1 < 0.22f ? Metal(0x5d6b8e) : t > 0.96f ? M(0xffa53c) : Metal(0x9fb0d2));
        s.Box(-0.32f, 0.62f, 0.76f, 0.62f, 0.56f, 0.06f, 0.02f, _ => new Mat(0x2a2438));
        s.Box(-0.32f, 1.24f, 0.80f, 0.70f, 0.08f, 0.07f, 0.02f, p => (p.X * 2.4f + p.Y * 2 + 9) % 0.5f < 0.25f ? Dark : M(0xffd23f));
        // A half-finished jetpack waits inside
        for (int side = -1; side <= 1; side += 2)
        {
            s.Tube(V(-0.32f + side * 0.20f, 0.20f, 0.92f), V(-0.32f + side * 0.20f, 0.68f, 0.92f), 0.16f, 0.16f, t => t is > 0.5f and < 0.7f ? M(0xff5a4a) : Metal(0xd5dcec));
            s.Tube(V(-0.32f + side * 0.20f, 0.68f, 0.92f), V(-0.32f + side * 0.20f, 0.88f, 0.92f), 0.16f, 0.03f, M(0xff5a4a));
        }
        s.Box(-0.32f, 0.14f, 0.95f, 0.46f, 0.07f, 0.28f, 0.03f, DarkSteelPlate);
        if (f % 4 == 1) Star(s, 0.02f, 0.55f, 1.12f, 0.24f, Glow(0xfff3a8));
        // Big gears on the side, turning
        s.In(Turn(0, 0, f * 5.6f) * Move(0.90f, 1.05f, 0.42f), () => Gear(s, 0.42f, 0.09f, 8, Metal(0xf6c651), M(0xb9602a)));
        s.In(Turn(0, 0, -f * 7.5f + 10) * Move(1.12f, 0.44f, 0.56f), () => Gear(s, 0.27f, 0.08f, 6, Steel, M(0xff5a4a)));
        s.Box(0.98f, 0.55f, -0.20f, 0.36f, 0.55f, 0.50f, 0.04f, Marble);
        // Chimneys
        s.Tube(V(0.92f, 1.0f, -0.50f), V(0.92f, 2.10f, -0.50f), 0.24f, 0.20f, t => (t * 5) % 1 < 0.2f ? M(0x8c3a30) : M(0xc9574a));
        s.Tube(V(0.92f, 2.08f, -0.50f), V(0.92f, 2.24f, -0.50f), 0.27f, 0.27f, DarkSteelPlate);
        Steam(s, 0.92f, 2.35f, -0.50f, f, 8, 1.0f, 0.26f, M(0xe9e6f2), M(0xf8f6ff), 3);
        // Radar dish on the roof
        s.Tube(V(-0.75f, 1.75f, -0.35f), V(-0.75f, 2.25f, -0.35f), 0.05f, 0.05f, Steel);
        s.In(Turn(0, f * 45, 50) * Move(-0.75f, 2.32f, -0.35f), () => { s.Tube(V(0, 0, 0), V(0, 0.15f, 0), 0.10f, 0.33f, White); s.Limb(V(0, 0.12f, 0), V(0, 0.36f, 0), 0.03f, 0.06f, Glow(0xff6a7a)); });
        // Crates, barrel, propeller spare part
        s.Box(-1.20f, 0.24f, 1.18f, 0.17f, 0.16f, 0.17f, 0.02f, Planks(0xc58a50, 0x7a4b2c, 0.14f));
        s.Tube(V(0.72f, 0.08f, 1.22f), V(0.72f, 0.48f, 1.22f), 0.16f, 0.16f, t => (t * 3) % 1 < 0.25f ? Dark : M(0x4a9ee0));
        s.In(Turn(70, 20, 0) * Move(1.12f, 0.24f, 1.28f), () => { s.Egg(0.17f, 0, 0, 0.18f, 0.05f, 0.11f, M(0xffbd62)); s.Egg(-0.17f, 0, 0, 0.18f, 0.05f, 0.11f, M(0xffbd62)); });
        Meadow(s, 1.42f, hz + 0.02f, 103, 11);
    }

    private static readonly Mat DarkSteelPlate = Metal(0x4a5268);

    private static void PumpStation(Shape s, int f, int _)
    {
        const float hz = 0.86f * Deep;
        Pad(s, 1.4f, hz, 0xd9cfc4, 0xaea295, 13);
        // Glass dome over the spring, on a white ring
        s.Tube(V(-0.42f, 0, 0), V(-0.42f, 0.42f, 0), 0.86f, 0.80f, t => t > 0.72f ? M(0xe5484d) : Marble(V(t * 3, t * 0.42f, 0)));
        s.In(Move(-0.42f, 0, 0), () => Pool(s, 0.46f, 0.66f, 0.66f, f));
        for (int i = 0; i < 6; i++) { (float sn, float c) = MathF.SinCos((i + 0.5f) * MathF.Tau / 6); s.Rope([V(-0.42f + c * 0.76f, 0.40f, sn * 0.76f), V(-0.42f + c * 0.68f, 0.92f, sn * 0.68f), V(-0.42f + c * 0.34f, 1.30f, sn * 0.34f), V(-0.42f, 1.40f, 0)], 0.05f, 0.05f, _ => White); }
        s.Ring(V(-0.42f, 0.90f, 0), Vector3.UnitY, 0.69f, 0.04f, White);
        for (int i = 0; i < 3; i++) { float t = (f / 8f + i / 3f) % 1; Star(s, -0.42f + MathF.Sin(i * 2.4f) * 0.30f, 0.55f + t * 0.60f, MathF.Cos(i * 2.4f) * 0.30f, 0.16f * (1 - t * 0.5f), PinkLight); }
        // Otomo propeller on top drives the pump
        s.Tube(V(-0.42f, 1.36f, 0), V(-0.42f, 1.62f, 0), 0.09f, 0.06f, M(0xc97228));
        s.In(Turn(0, f * 22.5f, 0) * Move(-0.42f, 1.64f, 0), () => s.Blend(0.12f, () => { s.Egg(0.33f, 0, 0, 0.31f, 0.075f, 0.17f, M(0xffbd62)); s.Egg(-0.33f, 0, 0, 0.31f, 0.075f, 0.17f, M(0xffbd62)); }));
        // Tank with a level window, and pipes
        s.Tube(V(0.88f, 0.08f, -0.22f), V(0.88f, 1.15f, -0.22f), 0.42f, 0.42f, t => t is > 0.86f or < 0.10f ? M(0xe5484d) : White);
        s.Dome(0.88f, 1.15f, -0.22f, 0.42f, 0.24f, 0.42f, _ => Metal(0xe2e8f6));
        s.Box(0.88f, 0.62f, 0.18f, 0.10f, 0.34f, 0.06f, 0.03f, p => p.Y < -0.05f + MathF.Sin(f * MathF.PI / 4) * 0.12f ? Pink : Dark);
        s.Rope([V(0.30f, 0.30f, 0.62f), V(0.88f, 0.30f, 0.70f), V(1.22f, 0.30f, 0.40f), V(1.22f, 0.55f, 0.10f)], 0.09f, 0.09f, t => (t * 7) % 1 < 0.2f ? Gold : M(0xe5484d));
        s.Ring(V(0.66f, 0.46f, 0.74f), V(0, 0.5f, 1), 0.13f, 0.035f, Gold);
        Steam(s, 0.88f, 1.42f, -0.22f, f, 8, 0.6f, 0.15f, M(0xffd6f2), M(0xfff0fb), 2);
        Meadow(s, 1.42f, hz + 0.02f, 113, 11);
    }

    // ================ Resources ================

    /// <summary>Glow sticks growing like crystals. Variants: 3 colour mixes, each full, half used and almost gone.</summary>
    private static void Penlights(Shape s, int f, int variant)
    {
        int mix = variant / 3, used = variant % 3;
        (int Dark, int Light)[] colors = [(0x22c8dc, 0xc4fbff), (0x4f8dff, 0xcfe2ff), (0x62dd6a, 0xdcffd0), (0x9d6bff, 0xe6d6ff)];
        s.Blend(0.10f, () =>
        {
            s.Dome(-0.35f, 0, 0, 0.55f, 0.24f, 0.42f, n => n.Y > 0.55f && n.X < 0.2f ? Moss : M(0x8d8798));
            s.Dome(0.40f, 0, 0.03f, 0.50f, 0.20f, 0.40f, n => n.Y > 0.6f && n.X > 0 ? Moss : M(0x7d778a));
        });
        (float X, float Z, float H, float Tilt, float Lean)[] sticks =
            [(-0.12f, -0.12f, 1.30f, 4, -4), (0.32f, -0.10f, 1.05f, -14, -6), (-0.52f, -0.05f, 0.98f, 17, 0), (0.10f, 0.20f, 0.80f, -5, 14), (-0.34f, 0.24f, 0.62f, 13, 18), (0.64f, 0.12f, 0.70f, -26, 8), (-0.80f, 0.12f, 0.55f, 30, 8)];
        int count = used == 0 ? 7 : used == 1 ? 5 : 3;
        float size = used == 0 ? 1 : used == 1 ? 0.78f : 0.55f;
        for (int i = 0; i < count; i++)
        {
            (float x, float z, float h, float tilt, float lean) = sticks[i];
            h *= size * 0.78f;
            (int dark, int light) = colors[(i * 2 + mix + i / 3) % (mix == 2 ? 4 : 3)];
            bool flash = (i * 3 + mix) % 7 == f;
            s.In(Turn(lean, 0, tilt) * Move(x, 0.10f, z), () =>
            {
                s.Tube(V(0, 0, 0), V(0, 0.24f, 0), 0.105f, 0.115f, t => t > 0.72f ? White : Metal(0x3d4560));   // grip
                s.Limb(V(0, 0.32f, 0), V(0, h, 0), 0.105f, 0.095f, _ => Glow(flash ? light : dark));
                s.Limb(V(-0.04f, 0.36f, 0.07f), V(-0.04f, h - 0.05f, 0.07f), 0.045f, 0.04f, Glow(light));
            });
        }
        Rock(s, -0.88f, 0.06f, 0.28f, 0.15f, 7 + variant); Rock(s, 0.86f, 0.06f, 0.30f, 0.13f, 12 + variant);
        Tuft(s, -0.60f, 0.42f, 3 + variant); Tuft(s, 0.20f, 0.46f, 8 + variant, 0.9f); Tuft(s, 0.92f, 0.05f, 5 + variant);
    }

    /// <summary>Kirameki spring: a mossy crater with glowing pink water and starry steam. Variant 1 has run dry.</summary>
    private static void Spring(Shape s, int f, int variant)
    {
        bool dry = variant == 1;
        Mat Stone(Vector3 n) => n.Y > 0.55f + 0.2f * MathF.Sin(n.X * 9 + n.Z * 4) ? (MathF.Sin(n.X * 19) * MathF.Sin(n.Z * 21) > 0.2f ? LeafLight : Moss) : MathF.Sin(n.X * 14 + n.Y * 9) > 0.4f ? M(0x7d778a) : M(0x9a94a8);
        s.Tube(V(0, 0, 0), V(0, 0.40f, 0), 1.18f, 0.80f, t => t > 0.86f ? M(0xb8b2c4) : (t * 4) % 1 < 0.2f ? M(0x6a6478) : M(0x8d8798));
        for (int i = 0; i < 13; i++)
        {
            float a = i * MathF.Tau / 13, r = 0.88f + Rnd(i) * 0.12f, size = 0.20f + Rnd(i * 3) * 0.12f;
            s.Egg(MathF.Cos(a) * r, 0.30f + Rnd(i * 5) * 0.10f, MathF.Sin(a) * r * 0.86f, size * 1.1f, size, size, Stone);
        }
        for (int i = 0; i < 8; i++)
        {
            float a = i * MathF.Tau / 8 + 0.4f;
            Rock(s, MathF.Cos(a) * 1.28f, 0.10f, MathF.Sin(a) * 0.86f, 0.17f + Rnd(i) * 0.08f, 20 + i);
        }
        if (dry) s.Egg(0, 0.42f, 0, 0.66f, 0.06f, 0.56f, p => MathF.Sin(p.X * 9) * MathF.Sin(p.Z * 8) > 0.5f ? Pink : M(0xa0668e));
        else Pool(s, 0.44f, 0.68f, 0.58f, f);
        // Crystals of dried kirameki on the rim
        Crystal(s, -0.98f, 0.38f, -0.25f, 0.12f, 0.42f, 18, 0, 0xff7bd0, 0xffd6f2, true); Crystal(s, 0.92f, 0.36f, -0.42f, 0.14f, 0.50f, -16, 0, 0xff7bd0, 0xffd6f2, true); Crystal(s, 1.05f, 0.30f, 0.28f, 0.09f, 0.28f, -24, 0, 0xc97bff, 0xecd0ff, true);
        Steam(s, 0, 0.62f, -0.05f, f, 8, dry ? 0.7f : 1.7f, dry ? 0.12f : 0.30f, M(0xffb4e6), M(0xffe3f6), dry ? 2 : 4);
        if (!dry) for (int i = 0; i < 4; i++) { float t = (f / 8f + i / 4f) % 1; Star(s, MathF.Sin(i * 2.7f + t) * 0.55f, 0.65f + t * 1.5f, 0.30f, 0.17f * MathF.Sin(MathF.PI * MathF.Min(1, t + 0.15f)) + 0.03f, Glow(0xfff6c8)); }
        Meadow(s, 1.40f, 0.95f * Deep, 131, 11);
    }

    // ---- Small pictures for the resource bar ----

    public static void PenlightIcon(Shape s) => s.In(Turn(0, 0, -35) * Move(0, 0, 0), () =>
    {
        s.Tube(V(0, -0.62f, 0), V(0, -0.22f, 0), 0.20f, 0.21f, t => t > 0.75f ? White : Metal(0x59658c));
        s.Limb(V(0, -0.10f, 0), V(0, 0.55f, 0), 0.19f, 0.17f, Glow(0x22c8dc));
        s.Limb(V(-0.05f, -0.02f, 0.14f), V(-0.05f, 0.48f, 0.12f), 0.07f, 0.06f, Glow(0xc4fbff));
    });

    public static void KiramekiIcon(Shape s)
    {
        s.Gem(0, 0, 0, 0.30f, 0.72f, 0.3f, _ => Pink); s.Gem(0, 0, 0, 0.72f, 0.30f, 0.3f, _ => Pink);
        s.Gem(0, 0, 0.2f, 0.18f, 0.40f, 0.2f, _ => Glow(0xffffff)); s.Gem(0, 0, 0.2f, 0.40f, 0.18f, 0.2f, _ => Glow(0xffffff));
    }
}
