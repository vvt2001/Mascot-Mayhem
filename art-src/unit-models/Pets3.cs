using System;
using System.Numerics;
using static Shape;

public static partial class Mascots
{
    // ---- Geow: it floats. Its ears are longer than the rest of it: they hang down and curl up again at the ends. The crystal on its forehead shoots ----

    private static void Geow(Shape s, Motion m)
    {
        Mat fur = M(0xd3b2e6), deep = M(0xb48fcf), white = M(0xffffff), pad = M(0xf58fb0), gem = Glow(0xa06ae8), gemLight = Glow(0xe4c9ff);
        bool flies = m.Act == Act.Walk;
        float high = 0.36f + m.Sway(0.25f) * 0.05f + m.Wind * 0.06f, lean = flies ? -13 : 0;
        s.In(Turn(m.Sway() * 3, 0, lean + m.Wind * 12 - m.Hit * 8) * Move(-m.Wind * 0.08f - m.Hit * 0.05f, high, 0), () =>
        {
            // Feet that never touch the ground
            for (int side = -1; side <= 1; side += 2)
            {
                float dangle = m.Sway(side * 0.15f + 0.1f) * 0.05f - (flies ? 0.14f : 0);
                s.Limb(V(0, 0.32f, side * 0.15f), V(0.02f + dangle, 0.12f, side * 0.17f), 0.13f, 0.11f, fur);
                s.In(Turn(0, 0, -28 + (flies ? -20 : 0)) * Move(0.05f + dangle, 0.07f, side * 0.17f), () => s.Egg(0.05f, 0, 0, 0.16f, 0.085f, 0.11f, n => n.X > 0.72f || n.Y < -0.6f ? pad : white));
            }
            s.Egg(0, 0.48f, 0, 0.30f, 0.34f, 0.31f, n => n.X > 0.25f && n.Z * n.Z / 0.40f + (n.Y + 0.1f) * (n.Y + 0.1f) / 0.75f < 1 ? white : fur);
            for (int k = 0; k < 7; k++) { float a = (k - 3) * 0.42f; s.Tube(V(MathF.Cos(a) * 0.20f, 0.76f, MathF.Sin(a) * 0.22f), V(MathF.Cos(a) * 0.36f, 0.56f + (k % 2) * 0.05f, MathF.Sin(a) * 0.36f), 0.12f, 0.02f, white); }
            // Tail
            float w = m.Sway(0.15f) * 0.12f;
            s.Blend(0.08f, () => { s.Egg(-0.48f, 0.46f, w, 0.26f, 0.20f, 0.20f, fur); s.Limb(V(-0.60f, 0.52f, w), V(-0.90f, 0.72f, w * 1.6f), 0.18f, 0.03f, t => t > 0.25f ? white : fur); });
            for (int side = -1; side <= 1; side += 2)
            {
                float up = m.Wind * 0.20f - m.Hit * 0.04f + m.Sway(side * 0.2f) * 0.03f;
                s.Limb(V(0.06f, 0.66f, side * 0.24f), V(0.22f - m.Hit * 0.14f, 0.54f + up, side * (0.38f + m.Hit * 0.10f)), 0.10f, 0.095f, t => t > 0.7f ? white : fur);
            }
            s.In(Turn(m.Sway(0.1f) * 3, 0, 4 - lean * 0.6f) * Move(0.04f, 1.04f, 0), () =>
            {
                s.Egg(0, 0, 0, 0.38f, 0.33f, 0.41f, n =>
                {
                    float z = MathF.Abs(n.Z);
                    return n.X > 0.3f && n.Y < -0.12f - z * 0.05f && n.Y > -0.75f && z < 0.6f ? white : fur;
                });
                for (int side = -1; side <= 1; side += 2)
                {
                    s.Egg(0.31f, 0.03f, side * 0.20f, 0.07f, m.Blink ? 0.018f : 0.085f, 0.07f, FaceBlack);
                    if (!m.Blink) s.Ball(0.37f, 0.06f, side * 0.19f, 0.028f, Glow(0xc9b4ff));
                    s.Egg(0.29f, -0.11f, side * 0.29f, 0.05f, 0.045f, 0.07f, M(0xffa3c4));
                    // One long ribbon each, lilac above, white below and at the end: out, down past the feet, and up in a hook
                    s.In(Turn(0, -side * (flies ? 40 : 8 + m.Hit * 34), 0) * Move(-0.04f, 0.15f, side * 0.26f), () =>
                    {
                        float[] bend = [34, 8, -34, -66, -82, -70, -22, 34, 80, 122];
                        Vector3 p = default;
                        for (int i = 0; i < bend.Length; i++)
                        {
                            float t = i / (float)(bend.Length - 1), drift = m.Act == Act.Attack ? m.Wind * 16 - m.Hit * 10 : MathF.Sin((m.T - t * 0.7f) * MathF.Tau) * 15;
                            float a = (bend[i] + drift * MathF.Min(1, t * 2) + (flies ? 26 * (1 - t) : 0)) * MathF.PI / 180;
                            Vector3 q = p + V(0, MathF.Sin(a), side * MathF.Cos(a)) * 0.180f;
                            float Wide(float u) => u >= 1 ? 0.02f : 0.075f + 0.060f * MathF.Sin(MathF.Min(1, u * 1.1f) * 2.7f);
                            float wide = Wide(t * 0.9f), next = Wide(i == bend.Length - 1 ? 1 : (i + 1f) / (bend.Length - 1) * 0.9f);
                            s.Limb(p, q, wide, next, t > 0.68f ? white : fur);
                            s.Limb(p + V(0.05f, -0.03f, -side * 0.03f), q + V(0.05f, -0.03f, -side * 0.03f), wide * 0.82f, next * 0.82f, white);
                            p = q;
                        }
                    });
                }
                s.Egg(0.385f, -0.075f, 0, 0.035f, 0.03f, 0.05f, M(0x6a4a7a));
                s.Egg(0.355f, -0.16f, 0, 0.05f, 0.035f + 0.03f * m.Hit, 0.08f, M(0xd84a70));
                s.In(Turn(0, 0, 26) * Move(0.27f, 0.29f, 0), () => s.Gem(0, 0, 0, 0.06f + m.Wind * 0.03f, 0.17f + m.Wind * 0.04f, 0.10f + m.Wind * 0.03f, n => m.Act == Act.Attack || n.Z > 0.1f ? gemLight : gem));
                s.Muzzle = s.Point(0.42f, 0.36f, 0);
            });
        });
        // Light gathers in front of the crystal, then a thin beam leaves it. The game draws the beam all the way to the target
        Vector3 eye = s.Muzzle;
        if (m.Wind > 0) for (int i = 0; i < 6; i++) { float a = i * MathF.Tau / 6 + m.T * 4, far = 0.34f * (1.25f - m.Wind * 0.7f); s.Ball(eye.X + 0.04f, eye.Y + MathF.Cos(a) * far, eye.Z + MathF.Sin(a) * far, 0.03f + 0.02f * m.Wind, gemLight); }
        if (m.Hit > 0.5f)
        {
            float r = m.Hit > 0.9f ? 0.15f : 0.08f;
            s.Ball(eye.X + 0.02f, eye.Y, eye.Z, r, Glow(0xffffff));
            for (int i = 0; i < 4; i++) { float a = i * MathF.PI / 2 + 0.4f; s.Limb(eye, eye + V(0.05f, MathF.Cos(a), MathF.Sin(a)) * r * 2.3f, r * 0.4f, 0.015f, gemLight); }
        }
    }

    // ---- Yorick: a black blob with spikes, melting eyes and a jagged mouth, sitting in the ink that keeps running off it ----

    private static void Yorick(Shape s, Motion m)
    {
        Mat black = Ink(0x2c2b30), spike = Ink(0x38363c), pale = Glow(0xd9d4cf), wet = Glow(0x8d86b4), shine = Glow(0x5d5878);
        bool crawls = m.Act == Act.Walk, strikes = m.Act == Act.Attack;
        float squash = 1 + m.Breath * 0.03f - m.Wind * 0.14f + m.Hit * 0.10f + (crawls ? m.Gait(0.25f) * 0.07f : 0), wide = 1 / MathF.Sqrt(squash);
        float gape = m.Hit, flow = strikes ? m.T * 0.5f : m.T, pool = 1 - m.Wind * 0.16f + m.Hit * 0.20f;
        s.Blend(0.13f, () =>
        {
            s.In(Turn(0, 0, m.Wind * 10 - m.Hit * 14) * Move(crawls ? m.Gait() * 0.06f : -m.Wind * 0.12f + m.Hit * 0.26f, 0, 0), () =>
            {
                s.Egg(0, 0.46f * squash, 0, 0.60f * wide, 0.50f * squash, 0.72f * wide, n =>
                {
                    if (n.X < 0.1f) return black;
                    float z = MathF.Abs(n.Z), ey = 0.42f - (z - 0.34f) * 0.25f;
                    // Eyes that run down
                    if ((z - 0.36f) * (z - 0.36f) / 0.040f + (n.Y - ey) * (n.Y - ey) / (m.Blink ? 0.004f : 0.034f) < 1) return pale;
                    float drip = n.Z > 0 ? 0.36f : 0.46f, down = n.Z > 0 ? 0.20f : 0.12f;
                    if (m.Act == Act.Idle) down -= m.T * 0.10f;
                    if (MathF.Abs(z - drip) < 0.045f && n.Y < ey && n.Y > down - 0.06f) return pale;
                    // The mouth: two zigzag lines
                    float edge = MathF.Abs(Frac(n.Z * 1.9f + 0.5f) - 0.5f) * 2, top = -0.22f + edge * 0.36f + gape * 0.10f, bottom = -0.40f + edge * 0.26f - gape * 0.26f;
                    return z < 0.66f && n.Y < top && n.Y > bottom ? (gape > 0 && n.Y < top - 0.14f && n.Y > bottom + 0.14f ? M(0x7c1f3a) : pale) : black;
                });
                // Flippers it drags itself along with
                for (int side = -1; side <= 1; side += 2)
                {
                    float pull = m.Gait(side > 0 ? 0 : 0.5f);
                    s.Limb(V(0.04f, 0.16f, side * 0.52f), V(0.10f + pull * 0.26f + m.Hit * 0.20f, 0.11f + MathF.Max(0, m.Gait(side > 0 ? 0.25f : 0.75f)) * 0.10f + m.Wind * 0.26f, side * 0.92f), 0.13f, 0.12f, black);
                }
            });
            // The pool: tongues of ink that push out and draw back in turn, longer behind it when it moves
            s.Egg(0, 0.02f, 0, 0.74f * pool, 0.075f, 0.82f * pool, black);
            for (int i = 0; i < 9; i++)
            {
                float a = i * MathF.Tau / 9 + 0.2f, push = MathF.Sin((flow + i * 0.37f) * MathF.Tau), cos = MathF.Cos(a), drag = crawls && cos < -0.2f ? -cos * 0.30f : 0, r = (0.72f + push * 0.11f + i % 3 * 0.05f + drag) * pool;
                s.Egg(cos * r, 0.015f, MathF.Sin(a) * r * 1.08f, 0.21f + push * 0.03f + drag * 0.3f, 0.058f, 0.19f + push * 0.03f, black);
            }
            // Drops that run down its sides and melt into the pool
            for (int i = 0; i < 8; i++)
            {
                float a = i * MathF.Tau / 8 + 0.38f, run = Frac(flow + i * 0.375f), y = 0.60f - run * 0.52f, off = MathF.Sqrt(MathF.Max(0.05f, 1 - (y - 0.46f) * (y - 0.46f) / 0.25f)) + run * run * 0.14f;
                s.Egg(MathF.Cos(a) * 0.60f * off, y, MathF.Sin(a) * 0.72f * off, 0.075f, 0.13f, 0.075f, black);
            }
            if (crawls) for (int i = 0; i < 3; i++) { float gone = Frac(-m.T + i / 3f); s.Egg(-1.02f - gone * 0.42f, 0.01f, (i - 1) * 0.30f, 0.15f * (1.1f - gone), 0.045f, 0.12f * (1.1f - gone), black); }
        });
        // Light on the wet ink: it travels outwards with the flow
        for (int i = 0; i < 12; i++)
        {
            float a = i * MathF.Tau / 12 + i % 2 * 0.2f, out_ = Frac(flow + i * 0.29f), r = (0.60f + out_ * 0.30f) * pool, size = 1 - out_ * 0.55f;
            s.In(Turn(0, -a * 180 / MathF.PI, 0) * Move(MathF.Cos(a) * r, 0.085f - out_ * 0.030f, MathF.Sin(a) * r * 1.08f), () => s.Egg(0, 0, 0, 0.030f * size, 0.022f, 0.100f * size, i % 3 == 0 ? wet : shine));
        }
        for (int i = 0; i < 8; i += 2) { float a = i * MathF.Tau / 8 + 0.38f, run = Frac(flow + i * 0.375f), y = 0.60f - run * 0.52f, off = MathF.Sqrt(MathF.Max(0.05f, 1 - (y - 0.46f) * (y - 0.46f) / 0.25f)) + run * run * 0.14f; s.Egg(MathF.Cos(a) * (0.60f * off + 0.065f), y - 0.03f, MathF.Sin(a) * (0.72f * off + 0.065f), 0.022f, 0.045f, 0.022f, wet); }
        // The blow throws ink about
        if (m.Hit > 0.5f) for (int i = 0; i < 9; i++) { float a = i * MathF.Tau / 9 + 0.5f, far = 0.98f + (m.T - 0.4f) * 1.1f + i % 3 * 0.08f; s.Ball(MathF.Cos(a) * far, 0.16f + i % 2 * 0.12f, MathF.Sin(a) * far, 0.055f + i % 3 * 0.012f, black); }
        s.In(Turn(0, 0, m.Wind * 10 - m.Hit * 14) * Move(crawls ? m.Gait() * 0.06f : -m.Wind * 0.12f + m.Hit * 0.26f, 0, 0), () =>
        {
            // Spikes grow when it is angry
            (float Out, float Back)[] spikes = [(-74, -0.02f), (-50, 0.10f), (-24, 0.02f), (0, -0.16f), (24, 0.02f), (50, 0.10f), (74, -0.02f)];
            for (int i = 0; i < 7; i++)
            {
                (float a, float x) = spikes[i];
                float len = 0.50f + m.Sway(i * 0.14f) * 0.03f + m.Hit * 0.24f - m.Wind * 0.20f, tilt = m.Sway(i * 0.2f) * 4;
                s.In(Turn(a + tilt, 0, 6 + m.Hop * 6) * Move(x, 0.44f * squash, 0), () => { float r = 0.48f + MathF.Abs(a) / 74 * 0.18f; s.Tube(V(0, r - 0.20f, 0), V(0, r + 0.15f, 0), 0.19f, 0.04f, black); s.Limb(V(0, r + 0.10f, 0), V(0, r + len * 0.7f, 0), 0.036f, 0.048f, spike); s.Limb(V(0, r + len * 0.7f, 0), V(0, r + len, 0), 0.048f, 0.028f, spike); });
            }
        });
        if (m.Hit > 0.75f) for (int i = 0; i < 3; i++) s.In(Turn(0, (i - 1) * 22, -8) * Move(0, 0.62f, 0), () => { s.Tube(V(1.30f, 0, 0), V(1.75f, 0, 0), 0.055f, 0.01f, spike); s.Tube(V(1.30f, 0, 0), V(1.10f, 0, 0), 0.055f, 0.01f, pale); });   // needles
    }

    // ---- Pero: a white ball with horns and bat wings ----

    private static void Pero(Shape s, Motion m)
    {
        Mat white = M(0xfcfafd), shade = M(0xe6def0), violet = M(0x7a4fc0), dark = M(0x57389a), pink = M(0xffb3c8);
        float hover = 0.30f + m.Sway(0.25f) * 0.06f + m.Wind * 0.34f - m.Hit * 0.16f, wing = m.Act == Act.Attack ? m.Wind * 52 - m.Hit * 38 : MathF.Sin(m.T * MathF.Tau) * (m.Act == Act.Walk ? 46 : 22);
        float squash = 1 + m.Wind * 0.06f - m.Hit * 0.12f + m.Breath * 0.015f, wide = 1 / MathF.Sqrt(squash);
        s.In(Turn(m.Gait(0.1f) * 4, 0, (m.Act == Act.Walk ? -9 : 0) + m.Wind * 16 - m.Hit * 10) * Move(-m.Wind * 0.10f + m.Hit * 0.42f, hover, 0), () =>
        {
            s.Egg(0, 0.56f, 0, 0.56f * wide, 0.53f * squash, 0.61f * wide, n =>
            {
                if (n.X > 0.2f)
                {
                    float z = MathF.Abs(n.Z);
                    if ((z - 0.34f) * (z - 0.34f) / 0.0095f + (n.Y - 0.22f) * (n.Y - 0.22f) / (m.Blink ? 0.0014f : 0.018f) < 1) return FaceBlack;
                    if (m.Hit <= 0 && z < 0.20f && MathF.Abs(n.Y - 0.04f - MathF.Abs(z - 0.10f) * 0.75f) < 0.042f) return FaceBlack;
                    if ((z - 0.56f) * (z - 0.56f) / 0.012f + (n.Y - 0.03f) * (n.Y - 0.03f) / 0.006f < 1) return pink;
                }
                return n.Y < -0.66f ? shade : white;
            });
            s.Egg(0.55f * wide, 0.65f, 0, 0.035f, 0.025f, 0.04f, FaceBlack);
            if (m.Hit > 0) { s.Egg(0.44f, 0.47f, 0, 0.17f, 0.20f * m.Hit + 0.02f, 0.26f, Throat); s.Egg(0.50f, 0.36f, 0, 0.11f, 0.06f, 0.14f, pink); for (int side = -1; side <= 1; side += 2) s.Tube(V(0.60f, 0.63f, side * 0.13f), V(0.62f, 0.47f, side * 0.13f), 0.055f, 0.006f, White); }
            for (int side = -1; side <= 1; side += 2)
            {
                s.Tube(V(-0.02f, 0.94f, side * 0.30f), V(-0.04f, 1.32f, side * 0.48f), 0.20f, 0.02f, white);
                s.Tube(V(0.07f, 0.98f, side * 0.31f), V(0.03f, 1.22f, side * 0.43f), 0.12f, 0.01f, pink);
                s.Rope([V(0.18f, 1.02f, side * 0.10f), V(0.22f, 1.16f, side * 0.13f), V(0.17f, 1.27f, side * 0.11f)], 0.065f, 0.012f, _ => violet);
                s.In(Move(-0.12f, 0.66f, side * 0.56f), () => BatWing(s, side, wing, 0.86f, dark, violet));
            }
        });
    }

    // ---- Shadow: a raven, black and blue, with a white rose at its throat and a devil's tail ----

    private static void RavenWing(Shape s, int side, float open, float beat, Mat dark, Mat blue)
    {
        // Folded: long narrow blades along the body, the tips past its tail
        if (open < 0.3f)
        {
            for (int k = 0; k < 4; k++)
            {
                float up = open * 26 - k * 5;
                s.In(Turn(0, 0, 40 + up) * Move(0.04f - k * 0.02f, 0.05f - k * 0.05f, side * (0.05f - k * 0.012f)), () => s.Limb(V(0, 0, 0), V(-1.08f + k * 0.13f, 0, -side * 0.13f), 0.085f, 0.022f, u => u > 0.62f - k * 0.05f ? blue : dark));
            }
            s.Egg(-0.04f, -0.01f, side * 0.02f, 0.17f, 0.16f, 0.10f, dark);
            return;
        }
        // Spread: a thin arm, a hand that lags behind it, and slim feathers that get longer towards the tip
        s.In(Turn(-side * beat * 0.72f, 0, 0), () =>
        {
            Vector3 wrist = V(0.12f, 0.03f, side * 0.58f * open);
            s.Limb(V(0, 0, 0), wrist, 0.085f, 0.055f, dark);
            for (int k = 0; k < 5; k++)
            {
                float t = k / 4f;
                Vector3 root = wrist * (0.12f + t * 0.80f);
                s.Limb(root, root + V(-0.36f - t * 0.05f, -0.02f, side * (0.06f + t * 0.10f)), 0.065f, 0.022f, u => u > 0.58f ? blue : dark);
            }
            s.In(Turn(-side * beat * 0.42f, side * (1 - open) * -40, 0) * Move(wrist.X, wrist.Y, wrist.Z), () =>
            {
                Vector3 tip = V(-0.10f, 0, side * 0.62f);
                s.Limb(V(0, 0, 0), tip, 0.055f, 0.032f, dark);
                for (int k = 0; k < 7; k++)
                {
                    float t = k / 6f, turn = (38 + t * 44) * MathF.PI / 180, len = 0.44f + t * 0.36f;
                    Vector3 root = tip * t;
                    s.Limb(root, root + V(-MathF.Cos(turn) * len, -0.015f * k, side * MathF.Sin(turn) * len), 0.050f, 0.014f, u => u > 0.52f ? blue : dark);
                }
            });
        });
        s.Egg(-0.06f, 0, side * 0.06f, 0.16f, 0.12f, 0.12f, dark);
    }

    private static void Shadow(Shape s, Motion m)
    {
        Mat dark = Ink(0x2b2c4a), ruff = Ink(0x383a60), blue = M(0x3f62d8), beak = Ink(0x2a2836), rose = M(0xfaf7f4), roseShade = M(0xd8d0d4), eye = Glow(0xffc4dc);
        bool fly = m.Act == Act.Walk;
        float open = fly ? 1 : m.Act == Act.Attack ? MathF.Max(m.Wind, m.Hit) : MathF.Max(0, m.Breath) * 0.10f, beat = fly ? m.Gait() * 46 + 8 : m.Wind * 58 - m.Hit * 22;
        float high = fly ? 0.46f + m.Gait(0.55f) * 0.08f : m.Hit * 0.30f + m.Wind * 0.22f, tip = fly ? -38 : m.Wind * 14 - m.Hit * 46;
        s.In(Turn(0, 0, tip) * Move(m.Hit * 0.26f - m.Wind * 0.10f, 0.34f + high, 0), () =>
        {
            if (!fly) for (int side = -1; side <= 1; side += 2)
            {
                s.Limb(V(0, 0.16f, side * 0.13f), V(0.04f, -0.29f, side * 0.13f), 0.035f, 0.03f, beak);
                for (int k = -1; k <= 1; k++) s.Limb(V(0.04f, -0.31f, side * 0.13f), V(0.18f - MathF.Abs(k) * 0.03f, -0.32f, side * 0.13f + k * 0.08f), 0.028f, 0.018f, beak);
            }
            s.In(Turn(0, 0, 22), () =>
            {
                s.Egg(0, 0.38f, 0, 0.30f, 0.40f, 0.30f, n => n.Y < -0.35f ? blue : dark);
                // Long tail
                for (int k = 0; k < 7; k++)
                {
                    float z = (k - 3) * 0.075f, spread = (k - 3) * (0.13f + open * 0.07f), len = 1.05f - MathF.Abs(k - 3) * 0.10f;
                    s.Limb(V(-0.10f, 0.12f, z), V(-0.10f - len * 0.72f, 0.02f - len * 0.42f + m.Sway(0.2f) * 0.03f, z + spread), 0.09f, 0.035f, t => t > 0.55f ? blue : dark);
                }
                float w = m.Sway(0.1f) * 0.16f;
                s.Rope([V(-0.14f, 0.08f, 0), V(-0.42f, -0.30f, 0.16f + w * 0.5f), V(-0.72f, -0.30f, 0.34f + w), V(-0.94f, -0.10f, 0.38f + w)], 0.03f, 0.025f, _ => beak);
                s.In(Turn(0, 0, 40) * Move(-0.99f, -0.03f, 0.39f + w), () => s.Gem(0, 0, 0, 0.09f, 0.15f, 0.05f, _ => beak));
            });
            for (int side = -1; side <= 1; side += 2) s.In(Move(-0.10f, 0.60f, side * 0.24f), () => RavenWing(s, side, open, beat, dark, blue));
            // The head stays level when the body tips over
            s.In(Turn(m.Sway(0.3f) * 4, 0, -tip * 0.72f) * Move(0.04f, 0.92f, 0), () =>
            {
                for (int k = 0; k < 11; k++) { (float sn, float cs) = MathF.SinCos(k * MathF.Tau / 11); s.Tube(V(cs * 0.17f, -0.08f, sn * 0.17f), V(cs * 0.36f, -0.23f + (k % 2) * 0.06f, sn * 0.36f), 0.10f, 0.015f, ruff); }
                s.Egg(0.04f, 0.10f, 0, 0.26f, 0.25f, 0.24f, dark);
                s.Tube(V(0.24f, 0.09f, 0), V(0.52f, 0.02f, 0), 0.095f, 0.02f, beak);
                if (m.Hit > 0) s.Tube(V(0.22f, 0.02f, 0), V(0.44f, -0.09f, 0), 0.06f, 0.015f, beak);
                for (int side = -1; side <= 1; side += 2) if (!m.Blink) s.In(Turn(0, side * -34, -16) * Move(0.23f, 0.15f, side * 0.135f), () => s.Box(0, 0, 0, 0.05f, 0.028f, 0.065f, 0.01f, eye));
                // The rose
                s.Ball(0.29f, -0.18f, 0, 0.11f, rose);
                for (int k = 0; k < 5; k++) { (float sn, float cs) = MathF.SinCos(k * MathF.Tau / 5); s.Egg(0.29f, -0.18f + cs * 0.09f, sn * 0.09f, 0.075f, 0.075f, 0.075f, k % 2 == 0 ? rose : roseShade); }
                s.Ball(0.385f, -0.17f, 0, 0.045f, roseShade);
            });
        });
        if (m.Hit > 0.5f) for (int i = 0; i < 4; i++) s.In(Turn(0, 0, -30 + i * 26) * Move(1.08f + (i % 2) * 0.18f, 0.82f - i * 0.12f, (i - 1.5f) * 0.30f), () => s.Egg(0, 0, 0, 0.17f, 0.045f, 0.045f, n => n.X > 0.1f ? blue : dark));
    }

    // ---- Immergold: a clockwork doll with a key on its head and the jaw of a nutcracker ----

    private static void Immergold(Shape s, Motion m)
    {
        Mat skin = M(0xffe6d8), hair = M(0xf4d685), hairDark = M(0xd9b45e), mint = M(0x7fe0c0), glass = Glow(0xc6f7e0), glassLow = Glow(0x7fdcb6), brass = M(0xd9b27a), brassDark = M(0xa8824e);
        Mat dress = M(0x2f9a6e), apron = M(0xfff4e6), red = M(0xc83a56), shoe = M(0x5a3a34);
        float open = m.Hit * 0.13f + m.Wind * 0.03f, stiff = m.Act == Act.Walk ? m.Gait() : 0;
        // A tin walk: straight legs, the whole doll tips from side to side
        for (int side = -1; side <= 1; side += 2)
        {
            float g = m.Gait(side > 0 ? 0 : 0.5f), lift = MathF.Max(0, m.Gait(side > 0 ? 0.25f : 0.75f)) * 0.08f;
            s.Limb(V(0, 0.32f, side * 0.11f), V(g * 0.15f, 0.11f + lift, side * 0.12f), 0.065f, 0.06f, skin);
            s.Egg(0.04f + g * 0.15f, 0.06f + lift, side * 0.12f, 0.115f, 0.06f, 0.075f, shoe);
        }
        s.In(Turn(stiff * 9, 0, m.Wind * 10 - m.Hit * 8) * Move(0, m.Hop * 0.02f + m.Breath * 0.008f, 0), () =>
        {
            s.Tube(V(0, 0.28f, 0), V(0, 0.52f, 0), 0.31f, 0.17f, t => t < 0.10f ? M(0x24795a) : dress);
            s.Limb(V(0, 0.52f, 0), V(0, 0.66f, 0), 0.165f, 0.13f, dress);
            s.In(Turn(0, 0, 20) * Move(0.20f, 0.40f, 0), () => s.Box(0, 0, 0, 0.035f, 0.13f, 0.17f, 0.03f, l => l.Y < -0.05f && Frac(l.Z * 9) < 0.35f ? M(0xe2bd72) : apron));
            s.Ring(V(0, 0.53f, 0), Vector3.UnitY, 0.165f, 0.035f, red);
            for (int b = -1; b <= 1; b += 2) s.Tube(V(0.13f, 0.52f, -0.13f), V(0.15f, 0.50f + b * 0.05f, -0.13f - 0.12f), 0.02f, 0.05f, red);
            s.Egg(0.09f, 0.66f, 0, 0.09f, 0.05f, 0.11f, White);
            for (int side = -1; side <= 1; side += 2)
            {
                float swing = -stiff * side * 0.16f, up = m.Wind * 0.30f + m.Hit * 0.22f + (side < 0 ? m.Breath * 0.02f : 0);
                s.Ball(0, 0.62f, side * 0.20f, 0.095f, White);
                s.Limb(V(0.01f, 0.58f, side * 0.24f), V(0.06f + swing + m.Hit * 0.10f, 0.42f + up, side * 0.42f), 0.05f, 0.05f, skin);
                s.Ball(0.07f + swing + m.Hit * 0.10f, 0.40f + up * 1.05f, side * 0.45f, 0.065f, skin);
            }
            s.In(Turn(stiff * -5 + m.Sway(0.25f) * 3, 0, m.Hit * 6) * Move(0.02f, 1.06f, 0), () =>
            {
                s.Egg(0.04f, -0.02f, 0, 0.41f, 0.37f, 0.44f, skin);
                // Hair: a cap of it, bangs, mint underneath
                s.Blend(0.05f, () =>
                {
                    s.Egg(-0.09f, 0.07f, 0, 0.44f, 0.41f, 0.50f, n => n.Z < -0.30f && n.Z > -0.62f && n.X > 0.15f && n.Y > 0.25f ? mint : n.Y > 0.55f && n.X < 0.4f ? hair : hair);
                    for (int side = -1; side <= 1; side += 2) { s.Limb(V(0.10f, 0.12f, side * 0.42f), V(0.12f, -0.32f, side * 0.50f), 0.13f, 0.04f, hair); s.Limb(V(-0.10f, 0.05f, side * 0.44f), V(-0.12f, -0.34f, side * 0.56f), 0.14f, 0.03f, hairDark); }
                });
                for (int k = 0; k < 5; k++) { float z = (k - 2) * 0.16f; s.Limb(V(0.24f, 0.32f, z * 0.8f), V(0.40f - z * z * 0.6f, 0.13f + (k % 2) * 0.05f, z * 1.35f + 0.03f), 0.085f, 0.025f, k == 1 ? mint : hair); }
                for (int k = 0; k < 6; k++) s.Limb(V(-0.22f, -0.16f, (k - 2.5f) * 0.14f), V(-0.24f, -0.42f - (k % 2) * 0.05f, (k - 2.5f) * 0.18f), 0.10f, 0.03f, mint);
                s.Limb(V(0.10f, -0.26f, -0.50f), V(0.12f, -0.44f, -0.52f), 0.065f, 0.045f, hair); s.Ball(0.13f, -0.33f, -0.51f, 0.065f, red);
                for (int side = -1; side <= 1; side += 2)
                {
                    s.In(Turn(0, side * -24, 0) * Move(0.385f, 0.0f, side * 0.20f), () => s.Egg(0, 0, 0, 0.05f, m.Blink ? 0.03f : 0.135f, 0.125f, n => n.Y < -0.15f ? glassLow : n.Y * n.Y + n.Z * n.Z > 0.78f ? M(0x4a9a80) : glass));
                    s.In(Turn(0, side * -36, 0) * Move(0.35f, -0.16f, side * 0.28f), () => s.Egg(0, 0, 0, 0.035f, 0.04f, 0.07f, Cheek));
                }
                s.Ball(0.445f, -0.09f, 0, 0.03f, M(0xc86a5a));
                // The jaw is a loose block of wood
                if (open > 0) s.Box(0.37f, -0.24f, 0, 0.07f, 0.06f + open * 0.4f, 0.115f, 0.02f, Throat);
                s.Box(0.375f, -0.23f - open, 0, 0.075f, 0.075f, 0.13f, 0.02f, l => l.X > 0.03f && (MathF.Abs(l.Z) > 0.105f || l.Y > 0.052f) ? M(0x8a4a48) : skin);
                // The key never stops turning, and races before the song
                float spin = (m.Act == Act.Attack ? m.T * 540 : m.T * 180) + 90;
                s.Tube(V(-0.02f, 0.42f, 0), V(-0.02f, 0.62f, 0), 0.065f, 0.05f, brass);
                s.In(Turn(0, spin, 0) * Move(-0.02f, 0.70f, 0), () => { for (int side = -1; side <= 1; side += 2) { s.Ring(V(0, 0.02f, side * 0.17f), Vector3.UnitX, 0.115f, 0.052f, brass); } s.Ball(0, -0.02f, 0, 0.07f, brassDark); });
            });
        });
        // It sings; the notes hit hard
        if (m.Hit > 0)
            for (int i = 0; i < 3; i++)
            {
                float x = 0.78f + i * 0.34f + (m.T - 0.4f) * 0.7f, y = 0.92f + MathF.Sin(i * 1.9f + m.T * 8) * 0.14f, z = (i - 1) * 0.22f;
                Mat c = Glow(i == 1 ? 0xffe27a : 0x7ff0c4);
                s.Egg(x, y, z, 0.085f, 0.065f, 0.085f, c); s.Limb(V(x + 0.03f, y, z + 0.07f), V(x + 0.03f, y + 0.28f, z + 0.07f), 0.026f, 0.026f, c); s.Limb(V(x + 0.03f, y + 0.28f, z + 0.07f), V(x + 0.03f, y + 0.20f, z + 0.20f), 0.03f, 0.024f, c);
            }
    }

    // ---- Popo: a green bird in an orange hood with ears like sails and one stubborn hair on top, which it flies with ----

    private static void Popo(Shape s, Motion m)
    {
        Mat green = M(0xa9d352), wing = M(0x90bd42), yellow = M(0xffe070), hood = M(0xf59a36), inner = M(0xf0642a), mask = M(0xf7a63c), twig = M(0x5a4038), beak = M(0xffd34e);
        bool flies = m.Act == Act.Walk;
        float air = flies ? 0.42f + m.Gait(0.25f) * 0.05f : m.Hit * 0.28f;
        // On the ground it stands on thin legs; in the air they hang down behind it
        for (int side = -1; side <= 1; side += 2)
        {
            float swing = flies ? -0.15f + m.Sway(side * 0.2f) * 0.05f : 0, foot = flies ? air - 0.02f : m.Hit * 0.24f;
            s.Limb(V(m.Hit * 0.12f, 0.20f + air, side * 0.17f), V(0.02f + m.Hit * 0.06f + swing, 0.06f + foot, side * 0.17f), 0.03f, 0.03f, M(0x4a342e));
            s.In(Turn(0, 0, flies ? -42 : -m.Hit * 20) * Move(0.03f + m.Hit * 0.06f + swing, 0.045f + foot, side * 0.17f), () => s.Egg(0.04f, 0, 0, 0.12f, 0.045f, 0.055f, M(0x4a342e)));
        }
        s.In(Turn(flies ? m.Sway(0.1f) * 5 : 0, 0, (flies ? -10 : 0) + m.Wind * 14 - m.Hit * 24) * Move(-m.Wind * 0.08f + m.Hit * 0.26f, 0.08f + air, 0), () =>
        {
            float puff = 1 + m.Breath * 0.022f;
            s.Egg(-0.02f, 0.46f, 0, 0.47f * puff, 0.44f, 0.52f * puff, n =>
            {
                if (n.X > 0.05f)
                {
                    if (n.Y is > 0.02f and < 0.16f && MathF.Abs(n.Z) < 0.72f && Frac(n.Z * 4.2f + 5) < 0.42f) return yellow;
                    if (n.Y is > -0.30f and < -0.18f && MathF.Abs(n.Z) < 0.55f && Frac(n.Z * 4.2f + 5.5f) < 0.36f) return M(0xf7f0a0);
                    if (n.Y < -0.34f - n.Z * n.Z * 0.4f) return yellow;
                }
                return green;
            });
            s.Tube(V(-0.40f, 0.36f, 0), V(-0.72f, 0.42f + m.Sway(0.2f) * 0.03f, 0), 0.20f, 0.03f, green);
            for (int side = -1; side <= 1; side += 2)
            {
                float flap = m.Act == Act.Attack ? m.Wind * 84 + m.Hit * 40 : flies ? 44 + m.Gait(0.25f) * 8 : 8 + m.Breath * 5;
                s.In(Turn(-side * flap, 0, 0) * Move(0.02f, 0.62f, side * 0.45f), () => s.Egg(0, -0.19f, side * 0.02f, 0.17f, 0.27f, 0.07f, wing));
            }
            // Collar with zigzags and a zip
            for (int k = 0; k < 12; k++) { (float sn, float cs) = MathF.SinCos(k * MathF.Tau / 12); s.Tube(V(cs * 0.34f, 0.84f, sn * 0.38f), V(cs * 0.50f, 0.66f, sn * 0.55f), 0.14f, 0.02f, yellow); }
            s.Box(0.50f, 0.66f, 0, 0.04f, 0.085f, 0.045f, 0.015f, Steel);
            s.In(Turn(m.Sway(0.1f) * 4, 0, 6) * Move(0.0f, 1.06f, 0), () =>
            {
                s.Egg(0, 0, 0, 0.45f, 0.38f, 0.48f, n =>
                {
                    if (n.X > 0.15f)
                    {
                        float z = MathF.Abs(n.Z), y = n.Y + 0.24f, face = n.Z * n.Z / 0.36f + y * y / 0.22f;
                        // Orange mask like glasses on the green face
                        if (face < 1)
                        {
                            float d = (z - 0.21f) * (z - 0.21f) / 0.052f + (y - 0.06f) * (y - 0.06f) / 0.036f;
                            if ((z - 0.23f) * (z - 0.23f) + (y - 0.07f) * (y - 0.07f) * (m.Blink ? 12 : 1) < 0.0065f) return FaceBlack;
                            return d < 0.78f ? mask : d < 1.05f ? yellow : green;
                        }
                        // Zigzag edge of the hood
                        if (face < 1.25f + MathF.Abs(Frac(MathF.Atan2(n.Z, y) * 1.6f + 9) - 0.5f) * 0.9f) return yellow;
                        // Crosses for eyes
                        float u = z - 0.40f, v = n.Y - 0.52f;
                        if (MathF.Abs(u) < 0.14f && MathF.Abs(v) < 0.14f && MathF.Abs(MathF.Abs(u) - MathF.Abs(v)) < 0.055f) return twig;
                        if (u * u + v * v < 0.032f) return yellow;
                    }
                    return hood;
                });
                s.Ball(0.45f, -0.10f, 0, 0.08f, beak);
                if (m.Hit > 0) s.Egg(0.44f, -0.20f, 0, 0.06f, 0.05f, 0.06f, Throat);
                for (int side = -1; side <= 1; side += 2)
                {
                    float up = flies ? m.Gait() * 8 - 12 : m.Act == Act.Attack ? m.Wind * 50 - m.Hit * 24 : m.Breath * 6;   // pressed down by the wind from above
                    s.In(Turn(-side * up, side * 14, 0) * Move(-0.04f, 0.14f, side * 0.38f), () =>
                    {
                        s.Limb(V(0, 0, 0), V(-0.02f, 0.10f, side * 0.34f), 0.15f, 0.19f, hood); s.Limb(V(-0.02f, 0.10f, side * 0.34f), V(-0.06f, 0.06f, side * 0.92f), 0.19f, 0.02f, hood);
                        s.Limb(V(0.08f, 0.02f, side * 0.14f), V(0.08f, 0.06f, side * 0.38f), 0.09f, 0.14f, inner); s.Limb(V(0.08f, 0.06f, side * 0.38f), V(-0.02f, 0.05f, side * 0.82f), 0.14f, 0.01f, inner);
                    });
                }
                // The one hair on its head. At rest it bobs in a hook; to fly it lies flat and turns like a propeller
                if (!flies)
                {
                    float nod = m.Sway(0.2f) * 0.05f, stiff = m.Wind * 0.14f, whip = m.Hit * 0.22f;
                    s.Rope([V(-0.04f, 0.34f, 0), V(-0.13f - stiff, 0.52f, 0.02f), V(-0.09f - stiff + whip * 0.5f, 0.70f, 0.05f), V(0.07f + nod + whip, 0.80f - whip * 0.3f, 0.09f), V(0.24f + nod + whip, 0.74f - m.Breath * 0.03f - whip * 0.6f, 0.12f)], 0.062f, 0.022f, _ => twig);
                }
                else
                {
                    s.Limb(V(-0.04f, 0.34f, 0), V(-0.04f, 0.56f, 0), 0.055f, 0.045f, twig);
                    s.In(Turn(0, m.T * 720, 0) * Move(-0.04f, 0.58f, 0), () =>
                    {
                        s.Rope([V(0, 0, 0), V(0.20f, 0.045f, 0.03f), V(0.40f, 0.02f, 0.02f), V(0.60f, 0.05f, -0.06f)], 0.055f, 0.026f, _ => twig);
                        // The air it cuts: streaks that fade behind the hair
                        for (int k = 0; k < 9; k++)
                        {
                            float a = (22 + k * 24) * MathF.PI / 180, b = (22 + k * 24 + 26) * MathF.PI / 180, r = 0.60f, thin = 0.030f * (1 - k / 11f);
                            s.Limb(V(MathF.Cos(a) * r, 0.04f, MathF.Sin(a) * r), V(MathF.Cos(b) * r, 0.04f, MathF.Sin(b) * r), thin, thin, Glow(k < 4 ? 0xfff8e0 : 0xe8f4c8));
                            if (k < 5) s.Limb(V(MathF.Cos(a) * r * 0.6f, 0.03f, MathF.Sin(a) * r * 0.6f), V(MathF.Cos(b) * r * 0.6f, 0.03f, MathF.Sin(b) * r * 0.6f), thin * 0.8f, thin * 0.8f, Glow(0xe8f4c8));
                        }
                    });
                }
            });
        });
        if (m.Hit > 0.75f) for (int k = 0; k < 2; k++) s.In(Turn(45 + k * 90, 0, 0) * Move(1.20f, 0.72f, 0), () => s.Box(0, 0, 0, 0.05f, 0.30f, 0.065f, 0.02f, Glow(0xffe27a)));
    }
}
