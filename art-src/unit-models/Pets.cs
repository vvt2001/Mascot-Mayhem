using System;
using System.Numerics;
using static Shape;

public enum Act { Idle, Walk, Attack }

/// <summary>One frame of a pet. T runs from 0 to 1 over the whole animation.</summary>
public readonly record struct Motion(Act Act, float T)
{
    /// <summary>-1 to 1 while it rests.</summary>
    public float Breath => Act == Act.Idle ? MathF.Sin(T * MathF.Tau) : 0;
    /// <summary>-1 to 1 while it moves; phase in turns.</summary>
    public float Gait(float phase = 0) => Act == Act.Walk ? MathF.Sin((T + phase) * MathF.Tau) : 0;
    /// <summary>Up and down twice per cycle, once for each foot.</summary>
    public float Hop => Act == Act.Walk ? MathF.Abs(MathF.Sin(T * MathF.Tau)) : 0;
    /// <summary>For everything that never hangs still: tails, ears, tentacles.</summary>
    public float Sway(float phase = 0) => Act == Act.Attack ? 0 : MathF.Sin((T + phase) * MathF.Tau);
    /// <summary>Drawing back before the blow.</summary>
    public float Wind => Act != Act.Attack ? 0 : T switch { < 0.1f => 0.6f, < 0.3f => 1, _ => 0 };
    /// <summary>The blow itself and the way back.</summary>
    public float Hit => Act != Act.Attack ? 0 : T switch { < 0.3f => 0, < 0.5f => 1, < 0.7f => 0.8f, _ => 0.3f };
    public bool Blink => Act == Act.Idle && T > 0.7f;
}

/// <summary>The pets of the talents, after the reference pictures in "ref images/mascots/mythical creature".
/// Each keeps the shape it has there and moves in its own way.</summary>
public static partial class Mascots
{
    /// <summary>Shoots: the place where its shots start goes with the sheet.</summary>
    public sealed record Pet(string Id, string Name, Action<Shape, Motion> Build, float Size = 2, bool Shoots = false);

    /// <summary>The pets of Myth, whose fans have no faction, are the giants.</summary>
    private const float Giant = 3.2f;

    public static Pet[] Pets =>
    [
        new("bloop", "Bloop", Bloop, Giant, true),
        new("bubba", "Bubba", Bubba, Giant),
        new("death_sensei", "Death-sensei", DeathSensei, Giant),
        new("takodachi", "Takodachi", Takodachi, Giant),
        new("kotori", "Kotori", Kotori, Giant),
        new("bloom_gloom", "Bloom & Gloom", BloomGloom),
        new("squeaks", "Mr. Squeaks", Squeaks),
        new("nemu", "Nemu", Nemu, 1.7f),
        new("boros", "Boros", Boros),
        new("hootsie", "Hootsie", Hootsie),
        new("geow", "Geow", Geow, 2, true),
        new("yorick", "Yorick", Yorick),
        new("pero", "Pero", Pero),
        new("shadow", "Shadow", Shadow),
        new("immergold", "Immergold", Immergold),
        new("popo", "Popo", Popo),
    ];

    private static readonly Mat Cheek = M(0xffa9ae), Throat = M(0x8c2438);

    // ---- Parts several pets share ----

    /// <summary>Two feet that step in turn. When the pet leaps they go with it, by forward and up.</summary>
    private static void PetFeet(Shape s, Motion m, float x, float wide, float length, float r, Mat foot, float forward = 0, float up = 0)
    {
        x += forward * m.Hit;
        for (int side = -1; side <= 1; side += 2)
        {
            float at = side > 0 ? 0 : 0.5f;
            s.Egg(x + m.Gait(at) * 0.15f, r * 0.75f + up * m.Hit + MathF.Max(0, m.Gait(at + 0.25f)) * 0.11f, side * wide, length, r * 0.85f, r, foot);
        }
    }

    /// <summary>Four legs, trotting: the ones across from each other move together.</summary>
    private static void PetLegs(Shape s, Motion m, float front, float back, float wide, float high, float r, Mat leg, Mat hoof, float rear = 0)
    {
        for (int i = 0; i < 4; i++)
        {
            bool ahead = i < 2;
            float side = i % 2 == 0 ? 1 : -1, at = i is 0 or 3 ? 0 : 0.5f, up = ahead ? rear : 0;
            float dx = m.Gait(at) * 0.20f + up * 0.24f, lift = MathF.Max(0, m.Gait(at + 0.25f)) * 0.13f + up * 0.26f;
            float x = ahead ? front : back;
            s.Limb(V(x, high, side * wide), V(x + dx, r * 0.9f + lift, side * wide), r * 1.15f, r, leg);
            s.Egg(x + dx + r * 0.35f, r * 0.65f + lift, side * wide, r * 1.25f, r * 0.75f, r * 1.08f, hoof);
        }
    }

    /// <summary>A round white eye that looks towards the given direction.</summary>
    private static void GogglyEye(Shape s, float x, float y, float z, float r, Vector3 look, Mat iris)
    {
        look = Vector3.Normalize(look);
        s.Egg(x, y, z, r, r, r, n => Vector3.Dot(n, look) is var d && d > 0.93f ? Glow(0x1c1a26) : d > 0.76f ? iris : Glow(0xffffff));
    }

    /// <summary>A bat wing at the origin that reaches out along Z. up: how far it is raised, in degrees.</summary>
    private static void BatWing(Shape s, int side, float up, float size, Mat bone, Mat skin) => s.In(Size(size) * Turn(-side * up, side * 16, 0), () =>
    {
        s.Limb(V(0, 0, 0), V(0, 0.22f, side * 0.40f), 0.055f, 0.045f, bone);
        s.Limb(V(0, 0.22f, side * 0.40f), V(-0.02f, 0.06f, side * 0.86f), 0.045f, 0.02f, bone);
        s.In(Turn(-side * 8, 0, 0) * Move(-0.01f, 0.06f, side * 0.36f), () => s.Egg(0, 0, 0, 0.035f, 0.20f, 0.36f, skin));
        for (int k = 0; k < 3; k++) s.Tube(V(-0.01f, 0.04f, side * (0.18f + k * 0.21f)), V(-0.01f, -0.25f + k * 0.05f, side * (0.20f + k * 0.24f)), 0.10f, 0.01f, skin);
    });

    // ---- Bloop: a small shark that lives in a big bubble, with some of the sea in it ----

    private static void Bloop(Shape s, Motion m)
    {
        const float round = 0.68f;
        bool swims = m.Act == Act.Walk;
        // The bubble swells before the blow and gives way when the waves leave it
        float wide = 1 + m.Breath * 0.012f + m.Wind * 0.05f - m.Hit * 0.06f + m.Gait(0.25f) * 0.035f;
        Vector3 at = V(m.Hit * 0.08f - m.Wind * 0.10f, round + 0.05f + m.Sway(0.25f) * 0.035f + m.Hop * 0.05f + m.Wind * 0.06f, 0);
        s.Bubbles.Add(new Bubble(at, round * wide, round / wide, -0.34f + m.Wind * 0.46f - m.Hit * 0.22f, m.T));
        s.In(Move(0.16f, -0.74f, 0) * Size(0.53f) * Turn(m.Sway(0.4f) * 6, 0, (swims ? -20 : 0) + m.Wind * 20 - m.Hit * 24) * Move(at.X + m.Hit * 0.10f - m.Wind * 0.06f, at.Y + 0.02f + m.Sway() * 0.035f, 0), () => Shark(s, m));
        s.Muzzle = V(at.X + round, at.Y - 0.06f, 0);
        // A wave breaks out of the front. In the game more of them roll on to the target
        if (m.Hit <= 0) return;
        float gone = (m.T - 0.4f) * 0.8f;
        for (int i = 0; i < 2; i++) if (m.Hit > 0.5f || i > 0) Wave(s, 0.98f + i * 0.30f + gone, 0.30f + i * 0.09f - gone * 0.3f, 0.52f - i * 0.10f);
    }

    /// <summary>A crest of water that rolls ahead: blue at the back, foam along the top.</summary>
    private static void Wave(Shape s, float x, float size, float y)
    {
        Mat deep = Glow(0x3f93e6), light = Glow(0x7fcbff), foam = Glow(0xf2fcff);
        const int n = 8;
        Vector3 Along(int k) { float t = k / (float)n * 2 - 1; return V(x - t * t * size * 0.75f, y - t * t * size * 0.25f, t * size * 1.55f); }
        for (int k = 0; k < n; k++)
        {
            float t = MathF.Abs((k + 0.5f) / n * 2 - 1), r = size * 0.36f * (1.02f - t * 0.75f);
            Vector3 a = Along(k), b = Along(k + 1);
            s.Limb(a, b, r, r, k % 3 == 1 ? light : deep);
            s.Limb(a + V(r * 0.55f, r * 0.75f, 0), b + V(r * 0.55f, r * 0.75f, 0), r * 0.55f, r * 0.55f, foam);
        }
        for (int k = 0; k < 4; k++) s.Ball(x + size * (0.55f + k % 2 * 0.25f), y + size * (0.55f + (k * 7 % 4) * 0.12f), (k - 1.5f) * size * 0.62f, 0.035f, foam);
    }

    /// <summary>The shark itself, as if it stood on the ground.</summary>
    private static void Shark(Shape s, Motion m)
    {
        Mat skin = M(0x667aa6), fin = M(0x50628c), light = M(0xfbfdff), teal = M(0x86cfc4), red = M(0xc8432b), trim = M(0xffb347), brim = M(0xa39db0), iris = M(0x5b78e0);
        float open = MathF.Max(m.Wind * 0.25f, m.Hit), wag = m.Sway(0.1f) * (m.Act == Act.Walk ? 0.30f : 0.16f);
        // Its feet paddle in the water
        for (int side = -1; side <= 1; side += 2) s.Egg(0.02f + m.Sway(side * 0.25f) * 0.09f, 0.07f + m.Sway(side * 0.25f + 0.25f) * 0.04f, side * 0.24f, 0.17f, 0.10f, 0.12f, teal);
        float puff = 1 + m.Breath * 0.025f;
        s.Blend(0.12f, () =>
        {
            s.Egg(0, 0.70f, 0, 0.54f * puff, 0.67f / puff, 0.58f * puff, n =>
            {
                if (n.X < 0.02f + MathF.Abs(n.Z) * 0.35f || n.Y > 0.50f - n.Z * n.Z * 0.7f) return skin;
                float u = n.Z, v = n.Y + 0.24f;
                return MathF.Abs(u) < 0.27f && MathF.Abs(MathF.Abs(u) - MathF.Abs(v)) < 0.055f ? teal : light;
            });
            s.Limb(V(-0.34f, 0.44f, 0), V(-0.86f, 0.34f, wag), 0.30f, 0.10f, skin);
        });
        for (int up = -1; up <= 1; up += 2) s.Tube(V(-0.84f, 0.34f, wag), V(-1.14f, 0.36f + up * 0.30f, wag * 1.9f), 0.12f, 0.02f, fin);
        s.In(Turn(0, 0, 58) * Move(-0.44f, 0.86f, 0), () => s.Egg(0.02f, 0.14f, 0, 0.18f, 0.28f, 0.06f, fin));
        for (int side = -1; side <= 1; side += 2)
        {
            float flap = 32 + m.Gait() * 26 + m.Breath * 9 + m.Wind * 74 + m.Hit * 20;
            s.In(Turn(-side * flap, side * (18 + m.Hit * 40), 0) * Move(0.10f, 0.72f, side * 0.50f), () => s.Egg(0, -0.18f, 0, 0.14f, 0.27f, 0.06f, fin));
            GogglyEye(s, 0.34f, 1.10f, side * 0.35f, 0.185f, V(0.9f, m.Blink ? 0.35f : -0.05f, -side * 0.14f), iris);
        }
        // The grin opens to blow the waves
        s.Egg(0.48f, 0.90f - open * 0.06f, 0, 0.11f, 0.10f + 0.12f * open, 0.20f + 0.04f * open, open > 0 ? Throat : M(0xef7678));
        if (open < 0.5f) for (int k = 0; k < 4; k++)
        {
            float z = (k - 1.5f) * 0.09f, top = 0.99f - MathF.Abs(z) * 0.2f;
            s.Tube(V(0.575f - z * z, top, z), V(0.59f - z * z, top - 0.09f, z), 0.05f, 0.015f, White);
        }
        // The cap, worn backwards
        s.In(Turn(0, 0, 14) * Move(-0.08f, 1.17f, 0), () =>
        {
            s.Dome(0, 0, 0, 0.42f, 0.30f, 0.44f, n => n.Y < 0.20f || n.X > 0 && MathF.Abs(MathF.Abs(n.Z) - 0.45f) < 0.07f || n.X > 0 && MathF.Abs(n.Y - 0.80f) < 0.05f ? trim : red);
            s.Egg(-0.44f, 0.05f, 0, 0.20f, 0.055f, 0.30f, n => MathF.Abs(MathF.Abs(n.Z) - 0.35f) < 0.10f ? M(0x837d92) : brim);
        });
    }

    // ---- Bubba: a loaf of a dog in a detective's cap ----

    private static void Bubba(Shape s, Motion m)
    {
        Mat fur = M(0xf0b878), low = M(0xe0a463), jowl = M(0xe6cfae), nose = M(0x6d3f34), cap = M(0xa3917c), brown = M(0x7a5240), line = M(0xb08a6c);
        float bark = m.Hit, rest = m.Act == Act.Idle ? 1 : 0;
        // At rest it lies flat with its paws out, like a loaf of bread
        if (rest > 0) for (int side = -1; side <= 1; side += 2)
        {
            s.Limb(V(0.20f, 0.16f, side * 0.34f), V(0.56f, 0.11f, side * 0.42f), 0.14f, 0.125f, fur);
            s.Limb(V(-0.50f, 0.16f, side * 0.34f), V(-0.40f, 0.10f, side * 0.50f), 0.16f, 0.115f, low);
        }
        else PetLegs(s, m, 0.30f, -0.52f, 0.30f, 0.30f, 0.14f, low, fur, m.Hit * 0.5f);
        s.In(Turn(m.Gait() * 4, 0, -m.Wind * 9 + m.Hit * 12) * Move(-m.Wind * 0.18f + m.Hit * 0.30f, 0.05f - rest * 0.15f + m.Hop * 0.06f - m.Wind * 0.05f, 0), () =>
        {
            s.Blend(0.10f, () => s.Egg(-0.20f, 0.46f, 0, 0.64f, 0.38f + m.Breath * 0.015f, 0.46f, n => n.Y < -0.55f ? low : fur));
            // Its tail never stops
            s.Limb(V(-0.74f, 0.62f, 0), V(-0.94f, 0.82f, MathF.Sin(m.T * MathF.Tau * 2 + 0.6f) * 0.15f), 0.11f, 0.08f, fur);
            s.In(Turn(m.Sway() * 3, 0, m.Wind * 14 - m.Hit * 4) * Move(0.42f, 0.66f - rest * 0.10f + m.Breath * 0.02f, 0), () =>
            {
                s.Egg(0, 0, 0, 0.42f, 0.37f, 0.46f, fur);
                for (int side = -1; side <= 1; side += 2)
                {
                    s.Egg(0.36f, -0.12f, side * 0.13f, 0.17f, 0.15f, 0.16f, jowl);
                    s.Egg(0.355f, 0.085f, side * 0.235f, 0.06f, m.Blink ? 0.018f : 0.075f, 0.065f, FaceBlack);
                    // Ears under the flaps of the cap
                    float fly = m.Hop * 16 + bark * 34;
                    s.In(Turn(-side * (10 + fly), 0, 0) * Move(0.02f, 0.08f, side * 0.42f), () => s.Egg(0.04f, -0.22f, side * 0.03f, 0.18f, 0.27f, 0.09f, low));
                    s.In(Turn(-side * (6 + fly * 0.6f), 0, 0) * Move(-0.12f, 0.20f, side * 0.39f), () => s.Egg(0, -0.03f, side * 0.03f, 0.22f, 0.22f, 0.09f, n => Frac(n.X * 1.8f + 5.1f) < 0.24f || Frac(n.Y * 1.8f + 5.1f) < 0.24f ? line : brown));
                }
                s.Egg(0.50f, 0.015f, 0, 0.075f, 0.075f, 0.115f, nose);
                if (bark > 0) s.Egg(0.40f, -0.25f, 0, 0.13f, 0.06f + 0.09f * bark, 0.14f, Throat);
                s.Dome(-0.12f, 0.19f, 0, 0.36f, 0.31f, 0.40f, n => MathF.Abs(n.Z) < 0.05f ? M(0x8c7a68) : n.X < -0.25f ? (Frac(n.Y * 2.2f) < 0.22f || Frac(n.Z * 2.2f + 5.1f) < 0.22f ? line : brown) : cap);
                s.In(Turn(0, 0, 14) * Move(0.18f, 0.27f, 0), () => s.Egg(0.05f, 0, 0, 0.15f, 0.045f, 0.29f, _ => M(0x8f7e6b)));
                for (int side = -1; side <= 1; side += 2) s.Limb(V(-0.14f, 0.50f, 0), V(-0.12f + side * 0.06f, 0.55f, side * 0.20f), 0.06f, 0.03f, brown);
            });
        });
        if (m.Hit >= 0.75f) for (int i = 0; i < 3; i++) s.In(Turn(0, (i - 1) * 34, 0), () => s.Box(1.34f, 0.78f + (i == 1 ? 0.12f : 0), 0, 0.12f, 0.035f, 0.035f, 0.02f, Glow(0xfff3c0)));
    }

    // ---- Death-sensei: a cloak shaped like a drop, a skull in sunglasses, and a scythe that floats behind it ----

    private static void DeathSensei(Shape s, Motion m)
    {
        Mat cloak = M(0x56486c), inside = M(0x352c48), bone = M(0xe4e2dc), shade = M(0xa7a4a6);
        float drift = m.Sway() * 0.05f;
        s.In(Turn(m.Gait() * 5, 0, (m.Act == Act.Walk ? -10 : 0) + m.Wind * 14 - m.Hit * 20) * Move(-m.Wind * 0.10f + m.Hit * 0.22f, 0.24f + drift, 0), () =>
        {
            s.Blend(0.22f, () =>
            {
                s.Egg(0, 0.66f, 0, 0.56f, 0.62f, 0.58f, cloak);
                s.Limb(V(-0.10f, 1.02f, 0), V(-0.68f, 1.40f, m.Sway(0.2f) * 0.05f), 0.36f, 0.05f, t => t > 0.55f ? M(0x6d5a8a) : cloak);
                s.Limb(V(-0.16f, 0.24f, 0), V(-0.80f, 0.10f + m.Sway(0.4f) * 0.05f, m.Sway(0.1f) * 0.12f), 0.24f, 0.03f, cloak);
            });
            s.In(Turn(0, 0, 8) * Move(0.10f, 0.76f, 0), () =>
            {
                s.Egg(0.22f, 0.02f, 0, 0.25f, 0.35f, 0.42f, inside);
                s.Egg(0.28f, 0.06f, 0, 0.25f, 0.27f, 0.34f, bone);
                float jaw = m.Hit * 0.08f;
                s.Box(0.38f, -0.20f - jaw, 0, 0.12f, 0.10f, 0.18f, 0.04f, l => l.X > 0.05f && (MathF.Abs(MathF.Abs(l.Z) - 0.06f) < 0.017f) ? FaceBlack : bone);
                s.Box(0.45f, 0.11f, 0, 0.09f, 0.035f, 0.37f, 0.02f, FaceBlack);
                for (int side = -1; side <= 1; side += 2) s.Egg(0.47f, 0.03f, side * 0.165f, 0.09f, 0.115f, 0.145f, n => n.Y - n.Z * 1.2f is > 0.15f and < 0.45f && n.X > 0.2f ? Glow(0x6f6890) : FaceBlack);
            });
        });
        // The scythe hangs in the air behind it. For the blow it comes over the top.
        (Vector3 at, float lean, float yaw) = m.Wind > 0 ? (V(-0.35f, 1.40f, 0.52f), 40f * m.Wind, -24f) : m.Hit > 0.7f ? (V(0.62f, 0.86f, 0.44f), -62f, 24f) : m.Hit > 0 ? (V(0.2f, 0.95f, 0.55f), -20f, 0f) : (V(-0.62f, 0.98f + m.Sway(0.25f) * 0.07f, 0.34f), -18f + m.Sway(0.1f) * 5, 226f);
        s.In(Turn(0, yaw, lean) * Move(at.X, at.Y, at.Z), () =>
        {
            s.Limb(V(0, -0.72f, 0), V(0, 0.52f, 0), 0.045f, 0.045f, t => Frac(t * 4) < 0.18f ? M(0x6d5a8a) : M(0x2c2536));
            for (int i = 0; i < 9; i++)
            {
                float t = i / 8f, wide = 0.15f * (1 - t) + 0.025f;
                s.In(Turn(0, 0, -t * 66) * Move(0.04f + 0.66f * MathF.Sin(t * 1.35f), 0.46f - 0.62f * (1 - MathF.Cos(t * 1.35f)), 0), () => s.Box(0, 0, 0, 0.075f, wide, 0.03f, 0.01f, l => l.Y > wide * 0.45f ? M(0x4a4054) : l.Y < -wide * 0.35f ? White : shade));
            }
        });
        if (m.Hit > 0.75f) for (int i = 0; i < 6; i++) { float a = 0.35f + i * 0.24f; s.Ball(0.62f + MathF.Cos(a) * 1.02f, 0.62f + MathF.Sin(a) * 1.02f, 0.40f, 0.075f - i * 0.009f, Glow(0xc9a4ff)); }
    }

    // ---- Takodachi. It has no arms of its own: those of the Ancient One reach through gates into the void when it is angry, never out of the ground ----

    /// <summary>A gate into the void: a dark whirl full of stars in a burning rim. It faces up, hangs in the air, and wisps of the void drip from it.
    /// Phase, in turns, moves the whirl; the last picture of a loop goes over into the first.</summary>
    private static void VoidGate(Shape s, float r, float phase, bool clear = false)
    {
        Kind kind = clear ? Kind.Veil : Kind.Glow;
        Mat deep = new(0x0e0722, kind), night = new(0x27124f, kind), whirl = new(0x50279c, kind), star = Glow(0xe9dcff), rim = Glow(0xb98cff), flare = Glow(0x7d45d6);
        s.Plate(0, 0, 0, r, 0.02f, n =>
        {
            float far = MathF.Sqrt(n.X * n.X + n.Z * n.Z), turn = MathF.Atan2(n.Z, n.X) + phase * MathF.Tau / 3 - far * 3.6f, arm = MathF.Sin(turn * 3);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 2.4f + phase * MathF.Tau / 3, d = 0.42f + i % 3 * 0.17f, x = n.X - MathF.Cos(a) * d, z = n.Z - MathF.Sin(a) * d;
                if (x * x + z * z < 0.0035f) return star;
            }
            return far < 0.30f ? deep : arm > 0.45f ? whirl : arm > -0.35f ? night : deep;
        });
        s.Ring(V(0, 0, 0), V(0, 1, 0), r, 0.02f + r * 0.055f, rim);
        for (int i = 0; i < 9; i++)
        {
            // Flames of the rim, all blown the same way around
            float a = (i + phase) * MathF.Tau / 9, far = r * (1.20f + i % 3 * 0.05f);
            s.Limb(V(MathF.Cos(a) * r, 0, MathF.Sin(a) * r), V(MathF.Cos(a + 0.45f) * far, r * 0.05f, MathF.Sin(a + 0.45f) * far), 0.02f + r * 0.06f, 0.01f, flare);
        }
        for (int i = 0; i < 5; i++)
        {
            float a = i * MathF.Tau / 5 + 0.6f, drop = r * (0.34f + 0.10f * MathF.Sin((phase + i * 0.37f) * MathF.Tau));
            s.Tube(V(MathF.Cos(a) * r * 0.72f, -0.02f, MathF.Sin(a) * r * 0.72f), V(MathF.Cos(a) * r * 0.62f, -0.02f - drop, MathF.Sin(a) * r * 0.62f), 0.015f + r * 0.07f, 0.006f, flare);
        }
    }

    /// <summary>A gate that hangs level over a spot of the ground and bobs a little. Open: 0 to 1. Returns how high the arms in it begin.</summary>
    private static float HoveringGate(Shape s, float r, float high, float phase, float open = 1)
    {
        float y = high + 0.02f * MathF.Sin(phase * MathF.Tau);
        s.In(Move(0, y, 0), () => VoidGate(s, r * open, phase));
        return y - 0.03f;
    }

    /// <summary>An arm that starts in a gate at the given height. Its angle over the ground is given along the arm.</summary>
    private static void AncientArm(Shape s, float around, float from, float up, float length, Func<float, float> angle, float thick)
    {
        Mat dark = M(0x4b2f6b), light = M(0x7c55a6), rune = M(0xc98de8), sucker = M(0xe09a58);
        const int parts = 9;
        s.In(Turn(0, -around, 0), () =>
        {
            Vector3 p = V(from, up, 0);
            for (int i = 0; i < parts; i++)
            {
                float t = i / (float)parts, a = angle(t) * MathF.PI / 180, r = thick * (1 - t * 0.78f), next = thick * (1 - (t + 1f / parts) * 0.78f);
                Vector3 d = V(MathF.Cos(a), MathF.Sin(a), 0) * (length / parts), q = p + d;
                int k = i;
                s.Limb(p, q, r, next, u => u is > 0.38f and < 0.62f ? (k % 2 == 0 ? rune : light) : t > 0.75f ? light : dark);
                // Suckers on the underside
                Vector3 under = Vector3.Normalize(V(d.Y, -d.X, 0));
                if (i is > 0 and < 8) s.Ball(q.X + under.X * next * 0.8f, q.Y + under.Y * next * 0.8f, 0, next * 0.45f, sucker);
                p = q;
            }
        });
    }

    /// <summary>What Takodachi calls up: one arm of the Ancient One, out of a gate of its own. It rears back and slams down in front of it.</summary>
    private static void AncientTentacle(Shape s, Pose pose, int _)
    {
        float sway = pose.Breath ? 9 : pose.Step >= 0 ? 9 * MathF.Sin(pose.Step * MathF.PI / 2) : 0;
        float up = HoveringGate(s, 0.42f, 0.24f, pose.Breath ? 0.5f : pose.Step >= 0 ? pose.Step / 4f : 0);
        AncientArm(s, 0, 0, up, pose.Fire ? 2.05f : 1.70f, t => pose.Fire ? 118 - 290 * t * (1.25f - 0.6f * t) : pose.Windup ? 92 + 62 * t + 40 * t * t : 84 + sway * t + (34 - sway) * t * t - 150 * t * t * t * t, 0.23f);
        // Two small ones beside it
        for (int side = -1; side <= 1; side += 2) AncientArm(s, side * 118, 0.22f, up, 0.56f, t => 70 + sway * side * t + 60 * t * t, 0.09f);
        if (pose.Fire) for (int i = -2; i <= 2; i++) s.Gem(1.20f - MathF.Abs(i) * 0.08f, 0.12f, i * 0.17f, 0.08f, 0.17f, 0.08f, _ => Glow(0xd9a2ff));
        s.Muzzle = V(1.30f, 0.20f, 0);
    }

    // ---- What a pet leaves behind ----

    /// <summary>A gift box that hops because it cannot wait to be opened. The one of a giant has gold on it and a star on top.</summary>
    private static void GiftBox(Shape s, Motion m, bool big)
    {
        Mat side = big ? M(0x6d4fd0) : M(0xff6fae), top = big ? M(0x8a6cf0) : M(0xff94c6), ribbon = big ? M(0xffd24a) : M(0xfff3d8), shade = big ? M(0xe0a92e) : M(0xe9cfae);
        float hop = m.T switch { < 0.25f => 0, < 0.5f => 0.10f, < 0.75f => 0.05f, _ => 0 }, lean = m.T switch { < 0.25f => 0, < 0.5f => 6, < 0.75f => -5, _ => 0 }, lid = hop * 0.6f;
        s.In(Turn(lean, 0, 0) * Move(0, hop, 0), () =>
        {
            s.Box(0, 0.34f, 0, 0.42f, 0.34f, 0.42f, 0.03f, p => MathF.Abs(p.X) < 0.10f || MathF.Abs(p.Z) < 0.10f ? ribbon : side);
            s.Box(0, 0.74f + lid, 0, 0.48f, 0.10f, 0.48f, 0.03f, p => MathF.Abs(p.X) < 0.10f || MathF.Abs(p.Z) < 0.10f ? shade : top);
            float y = 0.86f + lid;
            for (int k = -1; k <= 1; k += 2)
            {
                s.Ring(V(0, y + 0.10f, k * 0.17f), V(1, 0.25f, 0), 0.12f, 0.05f, ribbon);
                s.Limb(V(0, y, k * 0.05f), V(0.24f, y - 0.03f, k * 0.24f), 0.045f, 0.035f, shade);
            }
            s.Ball(0, y + 0.04f, 0, 0.085f, shade);
            if (big) for (int k = 0; k < 5; k++) { float a = k * MathF.Tau / 5 + MathF.PI / 2; s.Limb(V(0, y + 0.44f, 0), V(0, y + 0.44f + MathF.Sin(a) * 0.17f, MathF.Cos(a) * 0.17f), 0.075f, 0.02f, Glow(0xffe27a)); }
        });
    }

    public static Pet[] Boxes => [new("box", "Gift box", (s, m) => GiftBox(s, m, false), 1.25f), new("box_big", "Gift box of a giant", (s, m) => GiftBox(s, m, true), 2.1f)];

    private static void Takodachi(Shape s, Motion m)
    {
        Mat skin = M(0x8f7f9e), low = M(0x7a6b8b), light = M(0xb3a5c2), halo = Glow(0xffb45e), tick = Glow(0xffb060);
        float squash = 1 + m.Breath * 0.03f - m.Wind * 0.10f + m.Hit * 0.06f + (m.Hop - 0.5f) * (m.Act == Act.Walk ? 0.12f : 0);
        if (m.Act == Act.Attack) ArmsOfTheVoid(s, m);
        s.In(Turn(m.Gait() * 6, 0, m.Wind * 12 - m.Hit * 9) * Move(-0.04f - m.Wind * 0.06f, 0.02f + m.Hop * 0.05f + m.Wind * 0.05f, 0), () =>
        {
            float top = 0.62f * squash;
            s.Blend(0.14f, () =>
            {
                // A bell with a ruffled hem and two small horns
                s.Egg(0, top, 0, 0.51f, 0.46f * squash, 0.55f, n => n.Y is > 0.45f and < 0.80f && n.Z is > 0.12f and < 0.42f && n.X > 0 ? light : skin);
                s.Tube(V(0, 0.12f, 0), V(0, top, 0), 0.60f, 0.50f, skin);
                for (int i = 0; i < 11; i++)
                {
                    float a = i * MathF.Tau / 11, r = 0.57f + 0.05f * MathF.Sin((m.T + i * 0.3f) * MathF.Tau);
                    s.Egg(MathF.Cos(a) * r, 0.12f, MathF.Sin(a) * r * 1.06f, 0.15f, 0.12f, 0.15f, low);
                }
                for (int side = -1; side <= 1; side += 2) s.Limb(V(-0.06f, top + 0.24f, side * 0.38f), V(-0.06f, top + 0.40f + m.Sway(0.1f) * 0.02f, side * 0.62f), 0.13f, 0.12f, skin);
            });
            // The sleepy face
            for (int side = -1; side <= 1; side += 2)
            {
                s.Limb(V(0.545f, top + 0.10f, side * 0.13f), V(0.465f, top + 0.04f, side * 0.33f), 0.042f, 0.042f, FaceBlack);
                s.Rope([V(0.575f, top - 0.03f, 0), V(0.57f, top - 0.075f, side * 0.05f), V(0.555f, top - 0.03f, side * 0.11f)], 0.026f, 0.022f, _ => FaceBlack);
                for (int k = 0; k < 3; k++) s.Limb(V(0.505f - k * 0.025f, top - 0.05f, side * (0.28f + k * 0.055f)), V(0.515f - k * 0.025f, top - 0.11f, side * (0.28f + k * 0.055f)), 0.018f, 0.018f, tick);
            }
            // The halo is always gold. While it strikes, a bright edge lights up around it, inside and outside
            Vector3 above = V(-0.02f, top + 0.66f + m.Sway(0.2f) * 0.03f + m.Wind * 0.08f, 0), axis = V(0.10f, 1, 0);
            s.Ring(above, axis, 0.30f, 0.05f, halo);
            if (m.Act == Act.Attack)
            {
                s.Ring(above, axis, 0.392f, 0.045f, Glow(0xffee66));
                s.Ring(above, axis, 0.222f, 0.028f, Glow(0xffee66));
            }
        });
    }

    /// <summary>A gate into the void opens under the target. The arms rise out of it in a ring, close over the target like a hand, and sink back.
    /// The void in this gate is see-through, or a target behind it would not be seen.</summary>
    private static void ArmsOfTheVoid(Shape s, Motion m)
    {
        float open = m.T switch { < 0.1f => 0.70f, < 0.7f => 1, _ => 0.80f }, grown = m.T switch { < 0.1f => 0.42f, < 0.7f => 1, _ => 0.50f }, shut = m.T switch { < 0.3f => 0, < 0.5f => 1, < 0.7f => 0.92f, _ => 0.35f };
        const float middle = 1.20f, high = 0.12f;
        s.In(Move(middle, high, 0), () => VoidGate(s, 0.64f * open, m.T * 1.5f, true));
        (float Around, float Length, float Thick)[] arms = [(28, 1.08f, 0.125f), (84, 1.32f, 0.14f), (138, 1.03f, 0.115f), (222, 1.03f, 0.115f), (276, 1.32f, 0.14f), (332, 1.08f, 0.125f)];
        foreach ((float around, float length, float thick) in arms)
            // Rearing outwards with a curled tip, then down over the middle
            s.In(Turn(0, -around, 0) * Move(middle, 0, 0), () =>
                AncientArm(s, 0, 0.47f * open, high - 0.02f, length * grown, t => (72 + 46 * t * t * (1 - shut) - 34 * t * (1 - shut)) + shut * (18 + 128 * t), thick * (0.75f + 0.25f * grown)));
        if (m.Hit > 0.75f) for (int i = 0; i < 6; i++) { float a = i * MathF.Tau / 6 + 0.5f; s.Gem(middle + MathF.Cos(a) * 0.80f, 0.20f, MathF.Sin(a) * 0.80f, 0.06f, 0.16f, 0.06f, _ => Glow(0xd9a2ff)); }
    }

    // ---- Kotori: a plump orange phoenix, eyes squeezed shut, with teal feathers ----

    private static void Kotori(Shape s, Motion m)
    {
        Mat orange = M(0xf47a4c), deep = M(0xe05f38), teal = M(0x5cc9bb), tealDark = M(0x349b93), beak = M(0xffd25e);
        float fly = m.Act == Act.Walk ? 0.34f + m.Gait(0.25f) * 0.08f : m.Hit * 0.24f + MathF.Max(0, m.Breath) * 0.03f;
        float wing = m.Act == Act.Walk ? m.Gait() * 58 + 12 : m.Wind * 66 + m.Hit * 24 + m.Breath * 6 - 26;
        if (m.Act != Act.Walk) for (int side = -1; side <= 1; side += 2) for (int k = -1; k <= 1; k++) s.Limb(V(0.02f + m.Hit * 0.10f, 0.05f + fly, side * 0.17f), V(0.17f + m.Hit * 0.10f - MathF.Abs(k) * 0.03f, 0.03f + fly, side * 0.17f + k * 0.08f), 0.035f, 0.025f, beak);
        s.In(Turn(0, 0, (m.Act == Act.Walk ? -6 : 0) + m.Wind * 22 - m.Hit * 16) * Move(-m.Wind * 0.10f + m.Hit * 0.14f, 0.08f + fly, 0), () =>
        {
            s.Blend(0.18f, () =>
            {
                s.Egg(0.04f, 0.50f, 0, 0.53f, 0.50f + m.Breath * 0.012f, 0.55f, n =>
                {
                    float z = MathF.Abs(n.Z), u = z - 0.40f, v = n.Y - 0.30f;   // > <
                    if (n.X > 0.1f && MathF.Abs(u) < 0.14f && MathF.Abs(MathF.Abs(v) - (0.14f + u) * 0.55f) < 0.055f && MathF.Abs(v) < 0.20f) return FaceBlack;
                    if (n.X > 0.1f && (z - 0.56f) * (z - 0.56f) + (n.Y - 0.02f) * (n.Y - 0.02f) < 0.012f) return M(0xffb99a);
                    return n.Y < -0.62f ? deep : orange;
                });
                s.Limb(V(-0.24f, 0.50f, 0), V(-0.98f, 0.70f + m.Sway(0.15f) * 0.05f, 0), 0.36f, 0.05f, t => t > 0.78f ? teal : orange);
            });
            s.Tube(V(0.53f, 0.62f, 0), V(0.68f, 0.58f - m.Hit * 0.02f, 0), 0.075f, 0.015f, beak);
            if (m.Hit > 0) s.Tube(V(0.52f, 0.52f, 0), V(0.64f, 0.46f, 0), 0.055f, 0.015f, beak);
            // The crest: three round lobes and a feather with an eye
            s.In(Turn(0, 0, m.Sway() * 8 - m.Hop * 10) * Move(-0.10f, 0.96f, 0), () =>
            {
                s.Limb(V(0, -0.04f, 0), V(-0.10f, 0.16f, 0), 0.05f, 0.05f, tealDark);
                s.Ball(-0.02f, 0.24f, 0, 0.12f, teal); s.Ball(-0.18f, 0.28f, 0, 0.11f, teal);
                s.Limb(V(-0.16f, 0.16f, 0), V(-0.52f, 0.12f, 0), 0.13f, 0.02f, t => t is > 0.25f and < 0.50f ? orange : teal);
            });
            for (int side = -1; side <= 1; side += 2)
                s.In(Turn(-side * wing, side * 26, 0) * Move(-0.06f, 0.60f, side * 0.48f), () =>
                {
                    s.Egg(-0.04f, 0, side * 0.26f, 0.23f, 0.075f, 0.34f, n => n.Z * side > 0.25f ? teal : orange);
                    for (int k = 0; k < 3; k++) s.Limb(V(-0.02f - k * 0.09f, 0, side * 0.42f), V(-0.10f - k * 0.15f, 0.02f, side * (0.76f - k * 0.13f)), 0.08f, 0.045f, k == 1 ? tealDark : teal);
                    if (m.Hit > 0.5f) for (int k = 0; k < 4; k++) s.Gem(-0.24f - k * 0.02f, 0.06f, side * (0.20f + k * 0.17f), 0.17f, 0.09f, 0.08f, _ => Glow(k % 2 == 0 ? 0xffd24a : 0xff8a3a));
                });
        });
        // Breathes fire
        if (m.Hit > 0) for (int i = 0; i < 6; i++) { float r = (0.10f + i * 0.035f) * (m.Hit > 0.5f ? 1 : 0.5f), x = 0.92f + i * 0.17f * m.Hit; s.Ball(x, 0.72f - i * 0.05f + MathF.Sin(i * 2.3f + m.T * 20) * 0.05f, MathF.Sin(i * 1.7f + m.T * 9) * 0.06f, r, Glow(i < 2 ? 0xfff2b0 : i < 4 ? 0xffb23e : 0xff6a35)); }
    }
}
