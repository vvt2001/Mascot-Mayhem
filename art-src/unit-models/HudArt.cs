using System;
using System.IO;
using System.Linq;
using System.Numerics;
using static Shape;

/// <summary>Pictures for the command card and the ornaments on the console, seen straight from the front.
/// X = right, Y = up, Z = towards the viewer. An icon is about 2 units wide and high.</summary>
public static class HudArt
{
    private static Vector3 V(float x, float y, float z = 0) => new(x, y, z);
    private static Mat M(int rgb) => new(rgb);
    private static Mat Glow(int rgb) => new(rgb, Kind.Glow);
    private static Mat Metal(int rgb) => new(rgb, Kind.Metal);
    private static readonly Mat White = M(0xfdfaf2), Dark = M(0x2a2338), Gold = Metal(0xf6c651), Steel = Metal(0xb9c4dc), Iron = Metal(0x6a7290), Wood = M(0xb0733f), Red = M(0xf0404e), Green = M(0x5fd35a), Violet = M(0x9a6cf0), Ink = M(0x5b3fa0);

    private static readonly (string Id, Action<Shape> Make)[] Icons =
    [
        // Commands
        ("move", s => Arrow(s, 0, 0, 0, 1, Green)),
        ("stop", s => { s.Tube(V(0, 0, -0.1f), V(0, 0, 0.1f), 0.86f, 0.86f, Red); s.Box(0, 0, 0.12f, 0.36f, 0.36f, 0.10f, 0.03f, White); }),
        ("attack", s => { Sword(s, 45); Sword(s, -45); }),
        ("patrol", s => { s.In(Move(0, 0.38f, 0), () => Arrow(s, 0, 0, 0, 0.72f, Green)); s.In(Move(0, -0.38f, 0), () => Arrow(s, 0, 0, 180, 0.72f, M(0x4fb8f0))); }),
        ("hold", s => Shield(s, M(0x4a9cf0), 1)),
        ("gather", s => { s.Limb(V(-0.62f, -0.72f), V(0.42f, 0.50f), 0.11f, 0.10f, Wood); s.Rope([V(-0.42f, 0.62f), V(0.10f, 0.74f), V(0.58f, 0.58f), V(0.74f, 0.10f), V(0.62f, -0.38f)], 0.13f, 0.05f, _ => Steel); s.Gem(-0.52f, 0.02f, 0.2f, 0.20f, 0.36f, 0.2f, _ => Glow(0x46d8f0)); }),
        ("build", s => { House(s, 0.12f, -0.1f, M(0xe5484d)); Hammer(s); }),
        ("build2", s => { House(s, 0.12f, -0.1f, Violet); s.In(Move(-0.42f, -0.36f, 0.35f), () => Gear(s, 0.36f)); }),
        ("repair", s => { s.Limb(V(-0.58f, -0.62f), V(0.34f, 0.36f), 0.16f, 0.15f, Steel); s.Limb(V(0.34f, 0.36f), V(0.20f, 0.78f), 0.17f, 0.12f, Steel); s.Limb(V(0.34f, 0.36f), V(0.78f, 0.20f), 0.17f, 0.12f, Steel); s.Ball(-0.58f, -0.62f, 0.14f, 0.11f, Dark); }),
        ("unload", s => { Crate(s); s.In(Move(0, 0.34f, 0.3f), () => Arrow(s, 0, 0, -90, 0.72f, Gold)); }),
        ("rally", s => { s.Limb(V(-0.45f, -0.82f), V(-0.45f, 0.82f), 0.08f, 0.08f, Wood); s.Box(0.12f, 0.40f, 0, 0.52f, 0.34f, 0.06f, 0.02f, p => p.X > 0.22f && MathF.Abs(p.Y) < p.X - 0.2f ? Dark : Green); s.Ball(-0.45f, 0.86f, 0, 0.12f, Gold); s.Egg(-0.45f, -0.80f, 0, 0.42f, 0.12f, 0.2f, M(0x8a5d39)); }),
        ("cancel", s => { s.Limb(V(-0.58f, -0.58f), V(0.58f, 0.58f), 0.19f, 0.19f, Red); s.Limb(V(-0.58f, 0.58f), V(0.58f, -0.58f), 0.19f, 0.19f, Red); }),
        ("larva", s => { s.Egg(0, -0.08f, 0, 0.60f, 0.78f, 0.6f, p => MathF.Sin(p.X * 7 + p.Y * 3) * MathF.Sin(p.Y * 6) > 0.45f ? Violet : M(0xe6dcff)); s.Ball(-0.18f, 0.02f, 0.56f, 0.12f, Dark); s.Ball(0.22f, 0.02f, 0.56f, 0.12f, Dark); }),

        ("lift", s => { s.In(Move(0, -0.30f, 0), () => s.In(Size(0.86f), () => House(s, 0, 0, M(0xe5484d)))); Ropes(s); s.In(Move(0, 0.56f, 0.6f), () => Arrow(s, 0, 0, 90, 0.60f, Green)); }),
        ("land", s => { s.Egg(0, -0.86f, 0, 0.92f, 0.13f, 0.3f, M(0x5cb848)); s.In(Move(0, -0.12f, 0), () => s.In(Size(0.86f), () => House(s, 0, 0, M(0xe5484d)))); s.In(Move(0, 0.52f, 0.6f), () => Arrow(s, 0, 0, -90, 0.60f, Gold)); }),
        ("dig", s =>
        {
            Mound(s);
            s.Egg(0, -0.46f, 0.42f, 0.40f, 0.26f, 0.12f, new Mat(0x120c1e));
            s.In(Turn(0, 0, -28) * Move(0.30f, 0.30f, 0.5f), () => { s.Limb(V(0, 0.62f), V(0, -0.20f), 0.09f, 0.08f, Steel); s.Egg(0, -0.42f, 0, 0.23f, 0.31f, 0.10f, n => n.X < -0.2f ? White : Steel); });
        }),

        // Abilities, by id
        ("burrow", s => { Mound(s); s.In(Move(0, 0.36f, 0.3f), () => Arrow(s, 0, 0, -90, 0.72f, Gold)); }),
        ("unburrow", s => { Mound(s); s.In(Move(0, 0.36f, 0.3f), () => Arrow(s, 0, 0, 90, 0.72f, Gold)); }),
        ("parasite", s => { s.Box(0, 0.10f, 0, 0.36f, 0.76f, 0.08f, 0.02f, Red); s.Roof(0, -0.88f, 0, 0.24f, 0.36f, 0.12f, _ => Dark); s.Egg(0, 0.32f, 0.10f, 0.26f, 0.20f, 0.06f, White); s.Ball(0, 0.32f, 0.14f, 0.12f, Dark); }),
        ("broodling", s => { Page(s, -0.26f, 0.12f, 12); Page(s, 0.28f, -0.14f, -10); }),
        ("ensnare", s => { s.Blend(0.25f, () => { s.Ball(0, 0.10f, 0, 0.44f, Ink); for (int i = 0; i < 6; i++) { (float a, float b) = MathF.SinCos(i * 1.047f + 0.3f); s.Limb(V(0, 0.1f), V(b * 0.72f, a * 0.62f + 0.05f), 0.13f, 0.17f, Ink); } }); s.Ball(-0.16f, 0.30f, 0.40f, 0.10f, M(0xc4a8ff)); }),
        ("infest", s => { House(s, 0, 0.05f, Ink); s.Egg(0, -0.22f, 0.45f, 0.40f, 0.26f, 0.12f, White); s.Ball(0, -0.22f, 0.54f, 0.15f, Glow(0xd043ff)); for (int k = -1; k <= 1; k += 2) s.Rope([V(k * 0.55f, -0.85f, 0.3f), V(k * 0.86f, -0.30f, 0.3f), V(k * 0.62f, 0.20f, 0.3f)], 0.13f, 0.05f, _ => Violet); }),
        ("swarm", s => { s.Blend(0.2f, () => { s.Ball(-0.42f, -0.10f, 0, 0.36f, Violet); s.Ball(0.05f, 0.16f, 0, 0.44f, Violet); s.Ball(0.48f, -0.10f, 0, 0.34f, Violet); s.Ball(0, -0.20f, 0.1f, 0.36f, Violet); }); for (int i = 0; i < 3; i++) s.Limb(V(-0.45f + i * 0.45f, -0.58f), V(-0.52f + i * 0.45f, -0.84f), 0.07f, 0.05f, Ink); }),
        ("plague", s => { s.Egg(0, 0.14f, 0, 0.62f, 0.56f, 0.5f, M(0xb8f07a)); s.Box(0, -0.48f, 0.1f, 0.34f, 0.24f, 0.3f, 0.06f, p => MathF.Abs(p.X * 6 % 1) < 0.25f ? Dark : M(0xb8f07a)); s.Ball(-0.24f, 0.10f, 0.44f, 0.17f, Dark); s.Ball(0.24f, 0.10f, 0.44f, 0.17f, Dark); }),
        ("consume", s => { s.Ring(V(0, 0), V(0, 0, 1), 0.58f, 0.20f, M(0xd05a8a)); s.Tube(V(0, 0, -0.3f), V(0, 0, -0.1f), 0.55f, 0.55f, Dark); for (int i = 0; i < 8; i++) { (float a, float b) = MathF.SinCos(i * MathF.Tau / 8); s.Tube(V(b * 0.48f, a * 0.48f, 0.12f), V(b * 0.12f, a * 0.12f, 0.12f), 0.15f, 0.02f, White); } }),
        ("stim", s => { s.Tube(V(0, -0.72f), V(0, 0.52f), 0.40f, 0.40f, t => t is > 0.28f and < 0.72f ? M(0x38c8f0) : White); s.Tube(V(0, 0.52f), V(0, 0.70f), 0.38f, 0.28f, Steel); Bolt(s, 0, -0.08f, 0.44f, 0.46f, Glow(0xffe34a)); }),
        ("restore", s => s.In(Turn(0, 0, -35), () => { Gear(s, 0.46f); s.In(Move(0, 0, 0.3f), () => { s.Limb(V(0, 0.30f), V(0, -0.74f), 0.10f, 0.10f, Gold); s.Box(0.16f, -0.62f, 0, 0.16f, 0.13f, 0.08f, 0.02f, Gold); s.Egg(-0.36f, 0.48f, 0, 0.36f, 0.27f, 0.12f, M(0xffbd62)); s.Egg(0.36f, 0.48f, 0, 0.36f, 0.27f, 0.12f, M(0xffbd62)); }); })),
        ("flare", s => { s.Box(0, -0.10f, 0, 0.80f, 0.50f, 0.25f, 0.08f, Iron); s.Box(-0.30f, 0.48f, 0, 0.24f, 0.14f, 0.2f, 0.03f, Iron); s.Tube(V(0.05f, -0.12f, 0.2f), V(0.05f, -0.12f, 0.45f), 0.36f, 0.34f, t => t > 0.8f ? Glow(0x9fe6ff) : White); s.Gem(0.56f, 0.52f, 0.4f, 0.38f, 0.38f, 0.1f, _ => Glow(0xfff6a8)); }),
        ("cloak", s => { s.Blend(0.1f, () => { s.Egg(0, 0.28f, 0, 0.50f, 0.52f, 0.4f, Glow(0x8fd8ff)); s.Box(0, -0.25f, 0, 0.50f, 0.42f, 0.3f, 0.05f, Glow(0x6ab4f0)); }); for (int i = -1; i <= 1; i++) s.Ball(i * 0.34f, -0.68f, 0, 0.17f, Glow(0x4a90dc)); s.Ball(-0.18f, 0.28f, 0.40f, 0.11f, Dark); s.Ball(0.18f, 0.28f, 0.40f, 0.11f, Dark); }),
        ("decloak", s => { s.Egg(0, 0, 0, 0.86f, 0.52f, 0.2f, White); s.Tube(V(0, 0, 0.1f), V(0, 0, 0.24f), 0.38f, 0.36f, M(0x4a9cf0)); s.Tube(V(0, 0, 0.2f), V(0, 0, 0.3f), 0.18f, 0.18f, Dark); }),
        ("lockdown", s =>   // a chain and barrier tape across, and a padlock on them
        {
            s.In(Turn(0, 0, -34), () => { for (int i = -2; i <= 2; i++) { s.Ring(V(i * 0.40f, 0), V(0, 0, 1), 0.17f, 0.065f, Steel); if (i < 2) s.Limb(V(i * 0.40f + 0.10f, 0, 0.1f), V(i * 0.40f + 0.30f, 0, 0.1f), 0.07f, 0.07f, Iron); } });
            s.In(Turn(0, 0, 34) * Move(0, 0, 0.2f), () => s.Box(0, 0, 0, 1.0f, 0.17f, 0.04f, 0.01f, p => ((p.X + p.Y) * 2.6f % 1 + 1) % 1 < 0.45f ? Dark : M(0xffd23a)));
            s.In(Move(0, -0.10f, 0.6f), () =>
            {
                s.Rope([V(-0.25f, 0.10f), V(-0.25f, 0.46f), V(0, 0.66f), V(0.25f, 0.46f), V(0.25f, 0.10f)], 0.085f, 0.085f, _ => Steel);
                s.Box(0, -0.18f, 0.1f, 0.42f, 0.34f, 0.16f, 0.06f, Gold);
                s.Ball(0, -0.12f, 0.27f, 0.10f, Dark); s.Box(0, -0.27f, 0.27f, 0.045f, 0.12f, 0.03f, 0.01f, Dark);
            });
        }),
        ("nuke", s => { s.In(Turn(0, 0, 40), () => { s.Limb(V(0, -0.98f), V(0, 0.2f), 0.10f, 0.09f, Wood); s.Tube(V(-0.62f, 0.36f), V(0.62f, 0.36f), 0.32f, 0.32f, t => t is < 0.12f or > 0.88f ? Gold : MathF.Abs(t - 0.5f) < 0.10f ? Red : Wood); }); s.Gem(-0.60f, -0.62f, 0.2f, 0.34f, 0.34f, 0.1f, _ => Glow(0xffb03a)); }),
        ("mine", s => { s.Dome(0, -0.42f, 0, 0.66f, 0.60f, 0.6f, p => p.Y is > 0.30f and < 0.52f ? Gold : Iron); for (int k = -1; k <= 1; k++) s.Limb(V(k * 0.5f, -0.40f, 0.1f), V(k * 0.80f, -0.80f, 0.1f), 0.12f, 0.07f, Dark); s.Tube(V(-0.36f, 0.05f), V(-0.52f, 0.52f), 0.14f, 0.02f, Gold); s.Tube(V(0.36f, 0.05f), V(0.52f, 0.52f), 0.14f, 0.02f, Gold); s.Ball(0, 0.02f, 0.52f, 0.17f, Glow(0xff4a3c)); }),
        ("siege", s => { Tank(s, 38, 1.15f); for (int k = -1; k <= 1; k += 2) s.Limb(V(k * 0.5f, -0.4f, 0.3f), V(k * 0.88f, -0.82f, 0.3f), 0.11f, 0.13f, Gold); }),
        ("unsiege", s => Tank(s, 6, 0.95f)),
        ("matrix", s => { s.Tube(V(0, 0, -0.1f), V(0, 0, 0), 0.90f, 0.90f, Glow(0x2f7fd0)); s.Tube(V(0, 0, 0), V(0, 0, 0.06f), 0.74f, 0.74f, Glow(0x65c4ff)); s.Ball(-0.30f, 0.32f, 0.1f, 0.18f, Glow(0xe6fbff)); s.In(Move(0.06f, -0.08f, 0.2f) , () => s.In(Size(0.5f), () => Shield(s, White, 1))); }),
        ("emp", s => { s.Ring(V(0, 0), V(0, 0, 1), 0.78f, 0.10f, Glow(0x5a7bff)); Bolt(s, 0, 0, 0.2f, 0.92f, Glow(0xc9d4ff)); }),
        ("irradiate", s => { for (int i = 0; i < 3; i++) { (float a, float b) = MathF.SinCos(i * MathF.Tau / 3 + MathF.PI / 2); s.Tube(V(b * 0.26f, a * 0.26f), V(b * 0.86f, a * 0.86f), 0.10f, 0.44f, Glow(0x9dff4a)); } s.Ball(0, 0, 0.2f, 0.19f, Glow(0xe8ffb0)); }),
        ("yamato", s => { s.Tube(V(-0.95f, -0.62f), V(-0.20f, -0.12f), 0.30f, 0.36f, t => t > 0.8f ? Gold : Iron); s.Ball(0.30f, 0.22f, 0.2f, 0.46f, Glow(0xff8a2a)); s.Ball(0.36f, 0.28f, 0.52f, 0.28f, Glow(0xfff0a0)); s.Gem(0.80f, 0.62f, 0.3f, 0.26f, 0.26f, 0.1f, _ => Glow(0xffd24a)); }),
        ("scan", s => { s.Tube(V(-0.58f, -0.55f), V(0.72f, 0.60f), 0.14f, 0.52f, t => Glow(t < 0.45f ? 0xfff6c0 : 0xffdf6a)); s.Tube(V(-0.86f, -0.80f, 0.1f), V(-0.46f, -0.44f, 0.1f), 0.24f, 0.32f, t => t > 0.7f ? Gold : Iron); }),

        // Promise
        ("halo", s => s.In(Move(0, -0.08f, 0), () => { s.Tube(V(0, -0.14f, -0.1f), V(0, -0.14f, 0), 0.72f, 0.72f, Glow(0x3fb8d8)); s.Tube(V(0, -0.14f, 0), V(0, -0.14f, 0.05f), 0.56f, 0.56f, Glow(0x9feaf8)); s.Ball(-0.24f, 0.10f, 0.1f, 0.15f, White); s.Ring(V(0, 0.68f, 0.2f), V(0, 1, 0.35f), 0.52f, 0.12f, Gold); })),
        ("storm", s => s.In(Move(0, -0.08f, 0), () => { s.Blend(0.15f, () => { s.Ball(-0.42f, 0.36f, 0, 0.34f, White); s.Ball(0.02f, 0.52f, 0, 0.42f, White); s.Ball(0.46f, 0.36f, 0, 0.32f, M(0xdfeaff)); s.Ball(0, 0.28f, 0.1f, 0.34f, M(0xdfeaff)); }); Bolt(s, -0.42f, -0.42f, 0.3f, 0.50f, Glow(0x4fb4ff)); Bolt(s, 0.36f, -0.42f, 0.3f, 0.50f, Glow(0xff6fc0)); })),
        ("mirror", s => { s.In(Turn(0, 0, -32), () => { s.Limb(V(0, -0.95f), V(0, -0.30f), 0.11f, 0.11f, Gold); s.Tube(V(0, 0.24f, -0.1f), V(0, 0.24f, 0), 0.64f, 0.64f, Gold); s.Tube(V(0, 0.24f, 0), V(0, 0.24f, 0.06f), 0.49f, 0.49f, Glow(0x8fdcff)); }); s.Limb(V(-0.06f, 0.10f, 0.3f), V(0.34f, 0.50f, 0.3f), 0.07f, 0.07f, White); s.Ball(0.36f, 0.12f, 0.3f, 0.09f, White); }),
        ("ascend", s => { s.Ring(V(0, 0.74f, 0.2f), V(0, 1, 0.45f), 0.40f, 0.11f, Glow(0xffe07a)); Wing(s, -1, 0x9fdcff, 0xf2fbff); Wing(s, 1, 0xff8fcc, 0xffe6f4); s.Egg(0, -0.05f, 0.2f, 0.30f, 0.42f, 0.25f, White); }),
        ("nightmare", s => { s.Egg(0, -0.05f, 0, 0.80f, 0.72f, 0.4f, M(0x4a3f66)); for (int k = -1; k <= 1; k += 2) { s.Tube(V(k * 0.42f, 0.42f), V(k * 0.72f, 0.92f), 0.26f, 0.03f, M(0x6a2f55)); s.Tube(V(k * 0.33f, 0.02f, 0.3f), V(k * 0.33f, 0.02f, 0.42f), 0.33f, 0.33f, M(0xf3e6f0)); s.Tube(V(k * 0.33f, 0.02f, 0.42f), V(k * 0.33f, 0.02f, 0.5f), 0.23f, 0.21f, Glow(0xff3a55)); s.Ball(k * 0.33f, 0.02f, 0.52f, 0.09f, Dark); } s.Tube(V(0, -0.22f, 0.5f), V(0, -0.52f, 0.5f), 0.14f, 0.02f, Gold); }),
        ("backfire", s => { for (int i = 0; i < 8; i++) { (float a, float b) = MathF.SinCos(i * MathF.Tau / 8 + 0.2f); s.Tube(V(b * 0.30f, a * 0.30f), V(b * (i % 2 == 0 ? 0.98f : 0.78f), a * (i % 2 == 0 ? 0.98f : 0.78f)), 0.26f, 0.02f, Glow(i % 2 == 0 ? 0xff5a3a : 0xffa53a)); } s.Tube(V(0, 0, 0), V(0, 0, 0.1f), 0.46f, 0.46f, Glow(0xffd45a)); Bolt(s, 0, 0, 0.3f, 0.46f, M(0x7a3fd0)); }),
        ("stare", s => { s.Egg(0, 0, 0, 0.94f, 0.60f, 0.2f, White); s.Tube(V(0, 0, 0.1f), V(0, 0, 0.24f), 0.48f, 0.46f, Glow(0xff4a66)); s.Ring(V(0, 0, 0.28f), V(0, 0, 1), 0.30f, 0.06f, M(0x7a1030)); s.Tube(V(0, 0, 0.24f), V(0, 0, 0.3f), 0.15f, 0.15f, Dark); s.Ball(-0.16f, 0.18f, 0.34f, 0.09f, White); for (int k = -1; k <= 1; k++) s.Limb(V(k * 0.46f, 0.56f - MathF.Abs(k) * 0.12f, 0), V(k * 0.62f, 0.86f - MathF.Abs(k) * 0.14f, 0), 0.07f, 0.05f, Dark); }),
        ("bad_dream", s => { s.Blend(0.2f, () => { s.Ball(-0.40f, -0.38f, 0, 0.38f, M(0x4a3f7a)); s.Ball(0.08f, -0.28f, 0, 0.46f, M(0x4a3f7a)); s.Ball(0.52f, -0.42f, 0, 0.34f, M(0x3a3166)); }); Zed(s, -0.34f, 0.30f, 0.44f); Zed(s, 0.44f, 0.56f, 0.30f); }),
        ("bad_roll", s => s.In(Turn(0, 0, 14), () => { s.Box(0, 0, 0, 0.70f, 0.70f, 0.3f, 0.14f, White); s.Tube(V(0, 0, 0.25f), V(0, 0, 0.36f), 0.26f, 0.26f, Red); for (int k = 0; k < 4; k++) s.Ball((k % 2 * 2 - 1) * 0.92f, (k / 2 * 2 - 1) * 0.86f, 0, 0.09f, Glow(0xff8a5a)); })),
        ("rewind", s => { Clock(s, White, 0.82f); s.In(Move(0, 0, 0.3f), () => { for (int k = 0; k < 2; k++) s.In(Turn(0, 0, 90) * Move(0.10f + k * 0.44f, -0.10f, 0), () => s.Roof(0, 0, 0, 0.66f, 0.44f, 0.08f, _ => M(0x2f6fe0))); }); }),
        ("time_stop", s => { Clock(s, M(0xbfe0ff), 0.82f); s.Box(-0.22f, -0.10f, 0.3f, 0.12f, 0.36f, 0.08f, 0.03f, M(0x2f4fc0)); s.Box(0.22f, -0.10f, 0.3f, 0.12f, 0.36f, 0.08f, 0.03f, M(0x2f4fc0)); }),
        ("refill", s => { s.Ball(0, -0.28f, 0, 0.58f, Glow(0x4fc0f0)); s.Tube(V(0, 0, 0), V(0, 0.92f, 0), 0.52f, 0.03f, Glow(0x4fc0f0)); s.Ball(-0.22f, -0.20f, 0.5f, 0.15f, White); s.In(Move(0.08f, -0.34f, 0.7f), () => { s.Box(0, 0, 0, 0.32f, 0.10f, 0.04f, 0.01f, White); s.Box(0, 0, 0, 0.10f, 0.32f, 0.04f, 0.01f, White); }); }),
    ];

    private static void Wing(Shape s, int side, int tip, int root)
    {
        for (int i = 0; i < 3; i++) s.Limb(V(side * 0.22f, -0.10f - i * 0.10f, 0), V(side * (0.92f - i * 0.14f), 0.42f - i * 0.40f, 0), 0.17f, 0.10f, M(i == 0 ? tip : i == 1 ? root : tip));
    }

    private static void Zed(Shape s, float x, float y, float size) => s.In(Size(size) * Move(x, y, 0.3f), () =>
    {
        Mat m = Glow(0xe2c8ff);
        s.Limb(V(-0.62f, 0.66f), V(0.62f, 0.66f), 0.19f, 0.19f, m); s.Limb(V(0.62f, 0.66f), V(-0.62f, -0.66f), 0.19f, 0.19f, m); s.Limb(V(-0.62f, -0.66f), V(0.62f, -0.66f), 0.19f, 0.19f, m);
    });

    private static void Clock(Shape s, Mat face, float r) => s.In(Move(0, -0.10f, 0), () =>
    {
        s.Tube(V(0, 0, -0.1f), V(0, 0, 0), r, r, Gold);
        s.Tube(V(0, 0, 0), V(0, 0, 0.06f), r * 0.82f, r * 0.82f, face);
        s.Ring(V(0, r + 0.10f, 0), V(0, 0, 1), 0.15f, 0.06f, Gold);
        for (int i = 0; i < 4; i++) { (float a, float b) = MathF.SinCos(i * MathF.PI / 2); s.Ball(b * r * 0.66f, a * r * 0.66f, 0.06f, 0.06f, Dark); }
    });

    private static void Arrow(Shape s, float x, float y, float turn, float size, Mat m) => s.In(Size(size) * Turn(0, 0, turn) * Move(x, y, 0), () =>
    {
        s.Box(-0.36f, 0, 0, 0.50f, 0.20f, 0.12f, 0.03f, m);
        s.In(Turn(0, 0, -90) * Move(0.06f, 0, 0), () => s.Roof(0, 0, 0, 0.60f, 0.80f, 0.12f, _ => m));
    });

    private static void Sword(Shape s, float turn) => s.In(Turn(0, 0, turn), () =>
    {
        s.Box(0, 0.26f, 0, 0.12f, 0.62f, 0.05f, 0.02f, p => p.X < 0 ? White : Steel);
        s.Roof(0, 0.86f, 0, 0.12f, 0.20f, 0.05f, _ => White);
        s.Box(0, -0.42f, 0.02f, 0.32f, 0.08f, 0.09f, 0.03f, Gold);
        s.Limb(V(0, -0.5f), V(0, -0.84f), 0.08f, 0.08f, M(0xa03a4a));
    });

    private static void Shield(Shape s, Mat m, float size) => s.In(Size(size), () => s.Blend(0.05f, () =>
    {
        s.Box(0, 0.30f, 0, 0.66f, 0.46f, 0.12f, 0.08f, p => MathF.Abs(p.X) < 0.10f || MathF.Abs(p.Y) < 0.09f ? Gold : m);
        s.In(Turn(0, 0, 180) * Move(0, -0.14f, 0), () => s.Roof(0, 0, 0, 0.66f, 0.76f, 0.12f, p => MathF.Abs(p.X) < 0.10f ? Gold : m));
    }));

    private static void House(Shape s, float x, float y, Mat roof)
    {
        s.Box(x, y - 0.36f, 0, 0.50f, 0.40f, 0.3f, 0.02f, p => MathF.Abs(p.X) < 0.14f && p.Y < 0.12f ? Dark : White);
        s.Roof(x, y + 0.02f, 0, 0.74f, 0.66f, 0.36f, _ => roof);
    }

    private static void Ropes(Shape s) { for (int k = -1; k <= 1; k += 2) s.Limb(V(k * 0.52f, -0.30f, 0.2f), V(k * 0.84f, 0.92f, 0.2f), 0.055f, 0.055f, Gold); }

    private static void Hammer(Shape s) => s.In(Turn(0, 0, 38) * Move(-0.42f, -0.30f, 0.5f), () =>
    {
        s.Limb(V(0, -0.52f), V(0, 0.24f), 0.08f, 0.08f, Wood);
        s.Box(0, 0.32f, 0, 0.34f, 0.16f, 0.14f, 0.03f, Steel);
    });

    private static void Gear(Shape s, float r)
    {
        for (int i = 0; i < 4; i++) s.In(Turn(0, 0, i * 45), () => s.Box(0, 0, 0, r * 1.35f, r * 0.24f, 0.08f, 0.02f, Gold));
        s.Tube(V(0, 0, -0.1f), V(0, 0, 0.1f), r, r, Gold);
        s.Tube(V(0, 0, 0.1f), V(0, 0, 0.14f), r * 0.4f, r * 0.4f, Dark);
    }

    private static void Crate(Shape s) { s.Box(0, -0.50f, 0, 0.74f, 0.32f, 0.3f, 0.03f, p => MathF.Abs(MathF.Abs(p.X) - 0.6f) < 0.1f || MathF.Abs(p.Y) < 0.05f ? M(0x7a4b2c) : Wood); }
    private static void Mound(Shape s) => s.Dome(0, -0.82f, 0, 0.92f, 0.56f, 0.5f, p => MathF.Sin(p.X * 9) * MathF.Sin(p.Y * 11) > 0.35f ? M(0xa87448) : M(0x7d5232));

    private static void Page(Shape s, float x, float y, float turn) => s.In(Turn(0, 0, turn) * Move(x, y, y < 0 ? 0.3f : 0), () =>
    {
        s.Box(0, 0, 0, 0.42f, 0.54f, 0.05f, 0.02f, p => p.Y < -0.12f && MathF.Abs(p.X) < 0.30f && (p.Y + 3) % 0.18f < 0.08f ? M(0x8a7a90) : M(0xf4ead2));
        for (int k = -1; k <= 1; k += 2) s.Ball(k * 0.15f, 0.16f, 0.08f, 0.10f, Glow(0xb040f0));
    });

    private static void Bolt(Shape s, float x, float y, float z, float size, Mat m) => s.In(Size(size) * Move(x, y, z), () =>
    {
        s.Limb(V(0.28f, 0.86f), V(-0.26f, -0.02f), 0.13f, 0.15f, m);
        s.Limb(V(-0.26f, 0.02f), V(0.28f, 0.06f), 0.13f, 0.13f, m);
        s.Limb(V(0.28f, 0.04f), V(-0.24f, -0.90f), 0.15f, 0.06f, m);
    });

    private static void Tank(Shape s, float barrel, float length)
    {
        s.Box(0, -0.52f, 0, 0.72f, 0.24f, 0.3f, 0.18f, p => MathF.Abs(p.X * 3 % 1) < 0.35f ? Dark : Iron);
        s.Box(-0.05f, -0.20f, 0, 0.52f, 0.20f, 0.28f, 0.06f, Red);
        s.In(Turn(0, 0, barrel) * Move(-0.05f, -0.02f, 0.1f), () => s.Tube(V(0, 0), V(length, 0), 0.15f, 0.17f, t => t > 0.82f ? Gold : Steel));
        s.Ball(-0.08f, -0.02f, 0.05f, 0.28f, Iron);
    }

    // ---- Ornaments of the console ----

    private static int Hash(int i) { unchecked { uint h = (uint)i * 2654435761u; return (int)((h ^ h >> 15) & 0x7fffffff); } }

    private static void Crystal(Shape s, float x, float y, float z, float r, float h, float tilt, int dark, int light) => s.In(Turn(0, 0, tilt) * Move(x, y, z), () =>
        s.Gem(0, h * 0.5f, 0, r, h * 0.5f + r, r, p => Glow(p.X is > -0.15f and < 0.25f ? light : p.X > 0 ? dark : (dark + light >> 1 & 0x7f7f7f) + (light >> 1 & 0x7f7f7f))));

    /// <summary>Violet masonry with iron bands, a lamp of living crystal on top.</summary>
    private static void AdventPost(Shape s)
    {
        Func<Vector3, Mat> stone = p =>
        {
            float row = (p.Y + 20) / 0.44f, x = p.X + ((int)row % 2) * 0.3f + 20;
            return row - (int)row < 0.14f || x / 0.62f % 1 < 0.10f ? M(0x40376a) : Hash((int)row * 7 + (int)(x / 0.62f)) % 4 == 0 ? M(0x8d80c8) : M(0x7468ac);
        };
        s.Box(0, 0, 0, 0.52f, 4.0f, 0.4f, 0.06f, stone);
        foreach (float y in (float[])[-3.5f, -1.2f, 1.2f, 3.45f]) { s.Box(0, y, 0.05f, 0.62f, 0.13f, 0.45f, 0.03f, Iron); s.Ball(-0.38f, y, 0.5f, 0.07f, Steel); s.Ball(0.38f, y, 0.5f, 0.07f, Steel); }
        s.Egg(0, 0, 0.42f, 0.40f, 0.30f, 0.12f, M(0xf4eeff)); s.Egg(0, 0, 0.50f, 0.17f, 0.22f, 0.08f, Glow(0xb040ff)); s.Egg(0, 0, 0.56f, 0.06f, 0.16f, 0.05f, Dark);
        s.Box(0, 0.32f, 0.44f, 0.46f, 0.08f, 0.12f, 0.03f, M(0x55497f)); s.Box(0, -0.32f, 0.44f, 0.46f, 0.08f, 0.12f, 0.03f, M(0x55497f));
        s.Rope([V(-0.40f, -1.3f, 0.45f), V(0.05f, -1.9f, 0.5f), V(0.40f, -1.3f, 0.45f)], 0.08f, 0.08f, t => (int)(t * 9) % 2 == 0 ? Steel : Iron);
        Crystal(s, 0, 3.6f, 0, 0.30f, 1.0f, 0, 0x8a4df0, 0xe2c4ff); Crystal(s, -0.30f, 3.5f, 0.2f, 0.20f, 0.6f, 24, 0xc043c8, 0xffc6f4); Crystal(s, 0.32f, 3.5f, 0.2f, 0.20f, 0.55f, -26, 0x5a62e8, 0xc4d4ff);
        Crystal(s, -0.42f, -4.0f, 0.4f, 0.16f, 0.6f, 14, 0x8a4df0, 0xe2c4ff);
    }

    /// <summary>A marble column with a gold capital, climbed by roses.</summary>
    private static void JusticePost(Shape s)
    {
        s.Tube(V(0, -3.6f), V(0, 3.5f), 0.46f, 0.42f, White);
        for (int i = -1; i <= 1; i++) s.Box(i * 0.24f, 0, 0.40f - MathF.Abs(i) * 0.08f, 0.035f, 3.4f, 0.04f, 0.01f, M(0xc9b9ae));
        foreach (float y in (float[])[-3.72f, 3.52f]) { s.Box(0, y, 0, 0.60f, 0.15f, 0.5f, 0.04f, Gold); s.Box(0, y + (y > 0 ? 0.24f : -0.24f), 0, 0.68f, 0.12f, 0.55f, 0.03f, M(0xe5484d)); }
        s.Box(0, 0, 0.05f, 0.54f, 0.10f, 0.48f, 0.03f, Gold);
        Vector3[] vine = [.. Enumerable.Range(0, 15).Select(i => V(MathF.Sin(i * 0.95f) * 0.42f, -3.6f + i * 0.40f, 0.46f))];
        s.Rope(vine, 0.075f, 0.05f, _ => M(0x3f9e44));
        for (int i = 1; i < 14; i++)
        {
            Vector3 p = vine[i];
            s.Egg(p.X + (i % 2 == 0 ? 0.16f : -0.16f), p.Y + 0.14f, p.Z + 0.05f, 0.14f, 0.08f, 0.05f, M(i % 3 == 0 ? 0x86d65a : 0x57b84c));
            if (i % 3 == 1) Rose(s, p.X, p.Y, p.Z + 0.10f, 0.21f);
        }
        Rose(s, 0, 4.18f, 0.1f, 0.42f); s.Egg(-0.44f, 3.98f, 0, 0.22f, 0.12f, 0.1f, M(0x57b84c)); s.Egg(0.44f, 3.98f, 0, 0.22f, 0.12f, 0.1f, M(0x3f9e44));
    }

    /// <summary>A teal clock tower with gold bands, the leaves of the World Tree, and a crystal of hope under its halo.</summary>
    private static void PromisePost(Shape s)
    {
        Func<Vector3, Mat> tiles = p =>
        {
            float row = (p.Y + 20) / 0.36f, x = p.X + ((int)row % 2) * 0.17f + 20;
            return row - (int)row < 0.13f || x / 0.34f % 1 < 0.12f ? M(0x1f5a69) : Hash((int)row * 5 + (int)(x / 0.34f)) % 4 == 0 ? M(0x7ccad0) : M(0x4a9fae);
        };
        s.Box(0, 0, 0, 0.46f, 3.9f, 0.4f, 0.05f, tiles);
        for (int k = -1; k <= 1; k += 2) s.Box(k * 0.48f, 0, 0.05f, 0.07f, 3.9f, 0.42f, 0.03f, White);
        foreach (float y in (float[])[-3.6f, -1.5f, 1.5f, 3.4f]) s.Box(0, y, 0.06f, 0.62f, 0.12f, 0.46f, 0.03f, Gold);
        s.In(Move(0, 0, 0.5f), () =>
        {
            s.Tube(V(0, 0, 0), V(0, 0, 0.1f), 0.62f, 0.62f, Gold); s.Tube(V(0, 0, 0.1f), V(0, 0, 0.16f), 0.49f, 0.49f, White);
            s.Limb(V(0, 0, 0.2f), V(0, 0.34f, 0.2f), 0.06f, 0.05f, Dark); s.Limb(V(0, 0, 0.2f), V(0.25f, -0.10f, 0.2f), 0.06f, 0.05f, Dark);
        });
        Vector3[] vine = [.. Enumerable.Range(0, 15).Select(i => V(MathF.Sin(i * 0.9f + 1.4f) * 0.40f, -3.7f + i * 0.20f, 0.50f))];
        s.Rope(vine, 0.075f, 0.04f, _ => M(0x2f8a4c));
        for (int i = 1; i < 14; i++) s.Egg(vine[i].X + (i % 2 == 0 ? 0.15f : -0.15f), vine[i].Y + 0.10f, 0.56f, 0.15f, 0.08f, 0.05f, M(i % 3 == 0 ? 0xa8f0b0 : i % 3 == 1 ? 0x6fd694 : 0x4fb878));
        foreach ((float x, float y) in new[] { (0.02f, 2.45f), (0.02f, -2.6f) }) s.Gem(x, y, 0.5f, 0.15f, 0.34f, 0.12f, p => Glow(p.X < -0.03f ? 0x4fb4ff : p.X < 0.05f ? 0xffffff : 0xff6fc0));
        // The crystal on top: blue, white and pink like the one it stands for
        s.Gem(0, 4.14f, 0.1f, 0.36f, 0.60f, 0.3f, p => Glow(p.X < -0.10f ? 0x4fb4ff : p.X < 0.09f ? 0xffffff : 0xff6fc0));
        s.Ring(V(0, 4.72f, 0.2f), V(0, 1, 0.4f), 0.34f, 0.09f, Gold);
        s.Egg(-0.42f, 3.66f, 0.2f, 0.24f, 0.12f, 0.1f, M(0x6fd694)); s.Egg(0.42f, 3.66f, 0.2f, 0.24f, 0.12f, 0.1f, M(0x4fb878));
    }

    private static void Rose(Shape s, float x, float y, float z, float r)
    {
        s.Ball(x, y, z, r, M(0xf0344e));
        s.Ring(V(x, y + r * 0.1f, z + r * 0.75f), V(0, 0.3f, 1), r * 0.52f, r * 0.17f, M(0xff7a8a));
        s.Ball(x, y + r * 0.15f, z + r * 0.85f, r * 0.30f, M(0xb81a38));
    }

    public static void Draw(string folder, string[] only)
    {
        if (only.Length > 0 && !only.Contains("hud")) return;
        folder = Path.Combine(folder, "hud");
        Directory.CreateDirectory(folder);
        foreach ((string id, Action<Shape> make) in Icons) Save(id, 26, 26, 12.2f, 0, make);
        Save("res_penlight", 14, 14, 9, 0, Buildings.PenlightIcon);
        Save("res_kirameki", 14, 14, 9, 0, Buildings.KiramekiIcon);
        Save("res_supply", 14, 14, 6.6f, 0, s => House(s, 0, 0.05f, Red));
        Save("advent_post", 28, 156, 16, 6, AdventPost);
        Save("justice_post", 28, 156, 16, 6, JusticePost);
        Save("promise_post", 28, 156, 16, 6, PromisePost);
        Console.WriteLine($"hud: {Icons.Length} icons");

        void Save(string id, int w, int h, float scale, int below, Action<Shape> make)
        {
            var shape = new Shape();
            make(shape);
            int space = Math.Max(w, h);
            Picture all = Render.Draw(shape, new View(0, 0), space, scale), cut = new(w, h);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) if (y - below + (space - h) / 2 is var sy && sy >= 0 && sy < space) cut[x, y] = all[x + (space - w) / 2, sy];
            cut.SavePng(Path.Combine(folder, id + ".png"));
        }
    }
}
