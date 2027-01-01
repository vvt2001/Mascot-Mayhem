using System;
using System.Numerics;
using static Shape;

public static partial class Mascots
{
    // ---- Bloom & Gloom: two little devils in cat hoods, hand in hand ----

    private static void Hoodie(Shape s, Motion m, int side, Mat coat, Mat face, Mat eye, Mat other, bool bloom)
    {
        float at = bloom ? 0 : 0.5f, hop = m.Act == Act.Walk ? MathF.Max(0, m.Gait(at)) * 0.20f : MathF.Max(0, m.Breath * (bloom ? 1 : -1)) * 0.03f;
        float leap = m.Hit * 0.26f;
        s.In(Turn(m.Gait(at) * 5, 0, m.Wind * 12 - m.Hit * 10) * Move(m.Hit * 0.16f, hop + leap - m.Wind * 0.03f, side * 0.45f), () =>
        {
            for (int leg = -1; leg <= 1; leg += 2) s.Limb(V(0, 0.22f, leg * 0.11f), V(0.03f + m.Gait(at + leg * 0.25f) * 0.08f, 0.07f, leg * 0.13f), 0.09f, 0.085f, coat);
            s.Egg(0, 0.36f, 0, 0.21f, 0.25f, 0.23f, n => n.X > 0.35f && MathF.Abs(n.Z) < 0.30f + n.Y * 0.42f ? face : coat);
            s.In(Turn(m.Sway(at) * 4, 0, 6) * Move(0, 0.80f, 0), () =>
            {
                s.Egg(0, 0, 0, 0.37f, 0.33f, 0.40f, n =>
                {
                    float y = n.Y + 0.10f;
                    if (n.X < 0.25f || n.Z * n.Z / 0.42f + y * y / 0.34f > 1) return coat;
                    float z = n.Z * side;   // the coloured eye is the one next to the friend
                    if ((z + 0.30f) * (z + 0.30f) + (n.Y - 0.06f) * (n.Y - 0.06f) < 0.020f) return eye;
                    if ((z - 0.30f) * (z - 0.30f) + (n.Y - 0.06f) * (n.Y - 0.06f) < (m.Blink ? 0.003f : 0.012f)) return other;
                    if (MathF.Abs(n.Z) < 0.11f && MathF.Abs(n.Y + 0.17f - n.Z * n.Z * 4) < 0.045f) return other;
                    return face;
                });
                for (int ear = -1; ear <= 1; ear += 2) s.Tube(V(-0.02f, 0.20f, ear * 0.22f), V(-0.04f, 0.54f + m.Sway(at + 0.2f) * 0.02f, ear * 0.36f), 0.16f, 0.015f, coat);
            });
            for (int b = -1; b <= 1; b += 2) s.Tube(V(0.23f, 0.50f, 0), V(0.25f, 0.50f, b * 0.13f), 0.02f, 0.075f, bloom ? M(0xf5f3f7) : M(0x54505e));
            // One hand holds the friend's, the other waves
            float up = m.Act == Act.Attack ? 0.30f : 0.16f;
            s.Limb(V(0.03f, 0.46f, -side * 0.18f), V(0.06f, 0.46f + up, -side * 0.42f), 0.085f, 0.08f, coat);
            s.Limb(V(0.03f, 0.46f, side * 0.18f), V(0.08f + m.Hit * 0.20f, 0.42f + m.Sway(0.3f) * 0.05f + m.Wind * 0.24f + m.Hit * 0.10f, side * 0.38f), 0.085f, 0.075f, coat);
            for (int w = -1; w <= 1; w += 2) s.In(Turn(w * (36 + m.Sway(0.2f) * 14 + m.Hit * 24), 0, 0) * Move(-0.24f, 0.48f, w * 0.14f), () => s.Gem(0, 0.16f, 0, 0.03f, 0.19f, 0.11f, _ => coat));
            float tail = m.Sway(at + 0.1f) * 0.10f;
            s.Rope([V(-0.18f, 0.24f, side * 0.04f), V(-0.42f, 0.16f, side * 0.16f + tail), V(-0.56f, 0.36f, side * 0.30f + tail), V(-0.58f, 0.56f, side * 0.34f + tail)], 0.035f, 0.03f, _ => coat);
            if (bloom) for (int k = 0; k < 3; k++) s.In(Turn(k * 60, 0, 0) * Move(-0.58f, 0.70f, side * 0.34f + tail), () => s.Box(0, 0, 0, 0.02f, 0.13f, 0.02f, 0.01f, Glow(0xff8fd0)));
            else s.In(Move(-0.58f, 0.66f, side * 0.34f + tail), () => { s.Gem(0, 0.02f, 0, 0.05f, 0.15f, 0.13f, _ => coat); });
        });
    }

    private static void BloomGloom(Shape s, Motion m)
    {
        Mat white = M(0xf6f4f8), black = M(0x5a5664);
        Hoodie(s, m, 1, white, M(0x4a4654), Glow(0xff3f96), Glow(0xffffff), true);
        Hoodie(s, m, -1, black, M(0xf6f4f8), Glow(0x3aa0f0), M(0x3a3644), false);
        // The spark grows between their hands and flies off as a star, half pink, half blue
        float r = m.Wind * 0.20f + m.Hit * 0.27f, x = 0.10f + m.Wind * 0.10f + (m.Hit > 0 ? 0.55f + (m.T - 0.4f) * 1.6f : 0);
        if (m.Hit is > 0 and < 0.5f) r = 0.12f;
        if (r <= 0) return;
        s.In(Move(x, 0.98f, 0), () =>
        {
            Mat pink = Glow(0xff6fb8), blue = Glow(0x5fbcff);
            foreach ((Vector3 to, Mat c) in new[] { (V(0, 1.9f, 0), pink), (V(0, 0, 1.6f), pink), (V(1.4f, 0, 0), pink), (V(0, -1.9f, 0), blue), (V(0, 0, -1.6f), blue), (V(-1.4f, 0, 0), blue) }) s.Tube(default, to * r, r * 0.42f, 0.005f, c);
            s.Ball(0, 0, 0, r * 0.50f, Glow(0xffffff));
        });
    }

    // ---- Mr. Squeaks: a real mouse, low on four legs. Red, mint from the back like a flame, with a plaster and a bow on its tail ----

    private static void Squeaks(Shape s, Motion m)
    {
        Mat mint = M(0x8fe3d6), mintDark = M(0x54b8ac), pink = M(0xffbcb4), rosy = M(0xf08a8a);
        bool runs = m.Act == Act.Walk;
        float ahead = m.Hit * 0.34f - m.Wind * 0.16f, hop = m.Hit * 0.07f + m.Hop * 0.05f;
        // The mouth opens wide on the way and snaps shut on what it caught
        float jaw = m.Act != Act.Attack ? 0 : m.T switch { < 0.1f => 0.25f, < 0.3f => 0.75f, < 0.5f => 1, < 0.7f => 0.08f, _ => 0 };
        // Four thin legs with pink paws, running so fast that all of them are somewhere else
        for (int i = 0; i < 4; i++)
        {
            bool front = i < 2;
            float side = i % 2 == 0 ? 1 : -1, at = i is 0 or 3 ? 0 : 0.5f;
            float hip = (front ? 0.30f : -0.34f) + ahead * (front ? 1 : 0.45f), step = m.Gait(at) * 0.21f + (front ? m.Hit * 0.12f - m.Wind * 0.02f : -m.Hit * 0.10f), lift = MathF.Max(0, m.Gait(at + 0.25f)) * 0.12f + (front ? m.Hit * 0.12f : 0);
            s.Limb(V(hip, 0.30f + hop, side * 0.19f), V(hip + step * 0.8f, 0.09f + lift, side * 0.25f), front ? 0.085f : 0.13f, 0.05f, front ? Red : mint);
            s.Egg(hip + step + 0.06f, 0.045f + lift, side * 0.25f, front ? 0.11f : 0.15f, 0.045f, 0.065f, rosy);
        }
        s.In(Turn(m.Gait() * 4, 0, m.Gait(0.25f) * 5 - m.Wind * 7 + m.Hit * 5) * Move(ahead, 0.36f + hop - m.Wind * 0.05f + m.Breath * 0.008f, 0), () =>
        {
            // A long low body with a round back
            s.Blend(0.12f, () =>
            {
                s.Egg(-0.20f, 0.05f, 0, 0.44f, 0.33f + m.Breath * 0.012f, 0.33f, n =>
                {
                    float flame = -0.02f + MathF.Abs(Frac(n.Y * 1.7f + 0.2f) - 0.5f) * 0.72f;
                    if (n.X < flame - 0.10f) return mint;
                    if (n.X < flame) return M(0xffd9c8);
                    return Red;
                });
                s.Egg(0.18f, -0.01f, 0, 0.32f, 0.26f, 0.27f, n =>
                {
                    float x = n.X + 0.10f, y = n.Y - 0.35f;   // the plaster is on its left shoulder
                    if (n.Z < -0.4f && MathF.Abs(x) < 0.42f && MathF.Abs(y) < 0.42f && (MathF.Abs(x + y * 0.3f) < 0.13f || MathF.Abs(y - x * 0.3f) < 0.13f)) return M(0xffdc52);
                    return n.Y < -0.60f ? RedDark : Red;
                });
            });
            // The head is a wedge that ends in a pointed nose
            s.In(Turn(m.Sway(0.3f) * 4, 0, 4 + m.Wind * 12 - m.Hit * 6 + m.Breath * 3) * Move(0.44f + m.Hit * 0.12f, 0.10f + m.Wind * 0.04f, 0), () =>
            {
                s.In(Turn(0, 0, jaw * 20), () =>
                {
                    s.Blend(0.10f, () => { s.Egg(0, 0.02f, 0, 0.25f, 0.22f, 0.24f, Red); s.Limb(V(0.10f, -0.03f, 0), V(0.42f, -0.06f, 0), 0.16f, 0.065f, t => t > 0.65f ? M(0xff8a80) : Red); });
                    s.Ball(0.49f, -0.035f + m.Breath * 0.012f, 0, 0.06f, M(0x7a1420));
                    for (int side = -1; side <= 1; side += 2)
                    {
                        s.Egg(0.16f, 0.08f, side * 0.185f, 0.07f, m.Blink ? 0.02f : 0.085f, 0.05f, FaceBlack);
                        if (!m.Blink) s.Ball(0.19f, 0.115f, side * 0.215f, 0.027f, Glow(0xffffff));
                        // Whiskers
                        for (int k = 0; k < 2; k++) s.Limb(V(0.34f, -0.06f, side * 0.08f), V(0.30f - k * 0.10f, -0.02f - k * 0.10f + m.Sway(0.4f + k * 0.2f) * 0.02f, side * 0.33f), 0.017f, 0.014f, Glow(0xfff0e4));
                        // Ears as big as its head, laid back when it runs
                        s.In(Turn(-side * 20, side * 26, 10 + m.Sway(0.2f) * 5 + (runs ? 26 : 0) + m.Wind * 20 + m.Hit * 26) * Move(-0.10f, 0.15f, side * 0.17f), () =>
                        {
                            s.Egg(0, 0.19f, 0, 0.05f, 0.24f, 0.22f, Red);
                            s.Egg(0.035f, 0.185f, 0, 0.035f, 0.18f, 0.16f, pink);
                        });
                        if (jaw > 0) s.Box(0.42f, -0.14f, side * 0.032f, 0.026f, 0.065f, 0.030f, 0.01f, White);
                    }
                });
                if (jaw > 0)
                {
                    s.Egg(0.20f, -0.10f, 0, 0.20f, 0.05f + jaw * 0.08f, 0.10f, M(0x5a1020));
                    s.In(Turn(0, 0, -jaw * 34) * Move(0.06f, -0.13f, 0), () => { s.Limb(V(0, 0, 0), V(0.28f, 0.0f, 0), 0.10f, 0.05f, RedDark); if (jaw > 0.2f) for (int side = -1; side <= 1; side += 2) s.Box(0.29f, 0.06f, side * 0.028f, 0.022f, 0.055f, 0.026f, 0.01f, White); });
                }
            });
        });
        // A long thin tail, and the bow near its end
        float w = m.Sway(0.1f) * 0.16f, back = ahead * 0.45f - 0.58f;
        s.Rope([V(back, 0.34f + hop, 0), V(back - 0.26f, 0.22f, w * 0.5f), V(back - 0.50f, 0.26f, w), V(back - 0.66f, 0.46f, w * 1.5f), V(back - 0.62f, 0.70f + m.Hop * 0.05f, w * 1.8f)], 0.055f, 0.028f, _ => rosy);
        for (int side = -1; side <= 1; side += 2) s.Tube(V(back - 0.66f, 0.50f, w * 1.6f), V(back - 0.70f, 0.57f, w * 1.6f + side * 0.22f), 0.03f, 0.12f, mint);
        s.Ball(back - 0.65f, 0.50f, w * 1.6f, 0.065f, mintDark);
    }

    // ---- Nemu: a pale green deer with blossoms on its antlers and its back ----

    private static void Blossom(Shape s, float x, float y, float z, float r)
    {
        for (int k = 0; k < 5; k++) { (float sn, float cs) = MathF.SinCos(k * MathF.Tau / 5); s.Ball(x, y + cs * r * 0.62f, z + sn * r * 0.62f, r * 0.50f, M(0xffc3cc)); }
        s.Ball(x + r * 0.30f, y, z, r * 0.38f, M(0xe0607c));
    }

    private static void Nemu(Shape s, Motion m)
    {
        Mat fur = M(0xdfeaa8), low = M(0xc6d88c), white = M(0xfffaf0), rose = M(0xf7a9a4), hoof = M(0x9c4a5e), horn = M(0x7a5a50), teal = Glow(0x3fd0d8);
        float rear = m.Wind;
        PetLegs(s, m, 0.24f, -0.48f, 0.17f, 0.72f, 0.095f, fur, hoof, rear);
        s.In(Move(0.48f, -0.6f, 0) * Turn(0, 0, rear * 13 - m.Hit * 7) * Move(-0.48f + m.Hit * 0.30f - m.Wind * 0.06f, 0.6f + m.Hop * 0.05f, 0), () =>
        {
            s.Blend(0.14f, () =>
            {
                s.Egg(-0.12f, 0.86f, 0, 0.56f, 0.28f + m.Breath * 0.012f, 0.28f, n => n.Y > 0.30f && n.X < 0.45f ? (Frac(n.X * 2.6f + 5) < 0.30f && Frac(n.Z * 2.2f + n.X * 1.3f + 5) < 0.42f ? white : rose) : n.Y < -0.5f ? low : fur);
                s.Limb(V(0.26f, 0.94f, 0), V(0.46f, 1.32f, 0), 0.23f, 0.17f, fur);
            });
            // Chest of white fluff with a jewel
            for (int k = 0; k < 5; k++) s.Tube(V(0.42f - MathF.Abs(k - 2) * 0.05f, 1.10f, (k - 2) * 0.08f), V(0.50f - MathF.Abs(k - 2) * 0.06f, 0.72f + MathF.Abs(k - 2) * 0.07f, (k - 2) * 0.07f), 0.13f, 0.02f, white);
            s.Ring(V(0.38f, 1.15f, 0), V(0.6f, 1, 0), 0.21f, 0.03f, Gold);
            s.Gem(0.60f, 0.98f, 0, 0.055f, 0.10f, 0.06f, _ => teal);
            // Tail: a short plume, all fluff, that floats behind it. A wave runs through it from the root to the tip
            Vector3 Plume(float t)
            {
                float flow = m.Act == Act.Attack ? m.Wind * 0.5f - m.Hit * 0.7f : MathF.Sin((m.T - t * 0.45f) * MathF.Tau), away = m.Act == Act.Walk ? 0.10f : 0;
                return V(-0.60f - t * (0.42f + away), 0.96f + 0.20f * MathF.Sin(t * 2.5f) - 0.24f * t * t + flow * 0.10f * t, MathF.Sin((m.T - t * 0.45f + 0.2f) * MathF.Tau) * 0.17f * t * (m.Act == Act.Attack ? 0.3f : 1));
            }
            s.Blend(0.09f, () =>
            {
                for (int k = 0; k <= 5; k++)
                {
                    float t = k / 5f, r = 0.10f + 0.12f * MathF.Sin(0.35f + t * 2.3f);
                    Vector3 p = Plume(t);
                    s.Ball(p.X, p.Y, p.Z, r, t > 0.55f ? rose : white);
                    // Locks that lift and settle one after the other
                    if (k is 0 or 5) continue;
                    float puff = 0.05f + 0.03f * MathF.Sin((m.T + k * 0.27f) * MathF.Tau);
                    for (int side = -1; side <= 1; side += 2) s.Tube(p, p + V(-0.13f, 0.02f + side * 0.04f - puff, side * (r + puff)), r * 0.62f, 0.02f, t > 0.55f ? rose : white);
                    s.Tube(p, p + V(-0.12f, r + puff, 0), r * 0.62f, 0.02f, t > 0.35f ? rose : white);
                }
                Vector3 tip = Plume(1), end = Plume(1.35f);
                for (int k = -1; k <= 1; k++) s.Tube(tip, end + V(0, k * 0.07f, k * 0.09f), 0.12f, 0.015f, rose);
            });
            s.In(Turn(m.Sway() * 4, 0, -m.Wind * 4 - m.Hit * 40) * Move(0.54f, 1.52f, 0), () =>
            {
                s.Blend(0.06f, () => { s.Egg(0, 0, 0, 0.35f, 0.33f, 0.36f, fur); s.Egg(0.24f, -0.12f, 0, 0.17f, 0.13f, 0.19f, white); });
                s.Egg(0.40f, -0.05f, 0, 0.05f, 0.045f, 0.06f, FaceBlack);
                for (int side = -1; side <= 1; side += 2)
                {
                    s.Egg(0.27f, 0.05f, side * 0.21f, 0.07f, m.Blink ? 0.018f : 0.085f, 0.07f, n => m.Blink || n.Y > -0.1f ? M(0x3c2a66) : Glow(0x9a78ea));
                    s.In(Turn(-side * (14 + m.Sway(0.3f) * 9 + m.Hop * 10), side * 22, 0) * Move(-0.06f, 0.08f, side * 0.30f), () =>
                    {
                        s.Egg(0, 0, side * 0.24f, 0.10f, 0.14f, 0.28f, fur);
                        s.Egg(0.05f, -0.015f, side * 0.24f, 0.07f, 0.095f, 0.21f, rose);
                        if (side > 0) { s.Ball(0.04f, -0.14f, 0.36f, 0.045f, Gold); s.Gem(0.04f, -0.24f, 0.36f, 0.04f, 0.075f, 0.04f, _ => teal); }
                    });
                    s.Rope([V(-0.02f, 0.26f, side * 0.13f), V(-0.05f, 0.52f, side * 0.26f), V(-0.02f, 0.80f, side * 0.50f)], 0.05f, 0.03f, _ => horn);
                    s.Limb(V(-0.05f, 0.50f, side * 0.25f), V(0.02f, 0.74f, side * 0.18f), 0.04f, 0.028f, horn);
                    s.Limb(V(-0.03f, 0.64f, side * 0.36f), V(0.0f, 0.62f, side * 0.56f), 0.035f, 0.025f, horn);
                    Blossom(s, 0.05f, 0.62f, side * 0.30f, 0.12f); Blossom(s, 0.03f, 0.84f, side * 0.50f, 0.10f);
                }
            });
        });
        // Petals fly where the antlers hit
        if (m.Hit > 0) for (int i = 0; i < 9; i++) { float a = i * 2.4f, r = 0.16f + (m.T - 0.35f) * (0.9f + i * 0.08f); s.Egg(1.50f + MathF.Cos(a) * r * 0.6f, 1.02f + MathF.Sin(a) * r, MathF.Cos(a * 1.7f) * r, 0.06f, 0.045f, 0.06f, Glow(i % 3 == 0 ? 0xffffff : 0xff9fb2)); }
    }

    // ---- Boros: a white snake with a blue bow and a very friendly face, until it shows its two fangs ----

    private static void Boros(Shape s, Motion m)
    {
        Mat skin = M(0xece7e8), shade = M(0xcfc8cc), belly = M(0xffffff), bow = M(0x2f7fd6), bowDark = M(0x1f5fae), eye = M(0x8a5a30);
        float slide = m.T * MathF.Tau * (m.Act == Act.Attack ? 0 : 1), sway = m.Act == Act.Attack ? 0 : MathF.Sin(slide);
        // The body lies behind it and moves in a wave
        s.Blend(0.12f, () =>
        {
            Vector3 last = V(0.04f, 0.30f, 0);
            for (int i = 1; i <= 8; i++)
            {
                float t = i / 8f, amp = m.Act == Act.Walk ? 0.26f : 0.32f;
                Vector3 p = V(0.04f - t * 1.35f, 0.27f - t * 0.16f + (i == 8 ? 0.16f : 0), MathF.Sin(t * 5.4f + (m.Act == Act.Walk ? -slide : MathF.Sin(slide) * 0.35f)) * amp * MathF.Min(1, t * 1.8f));
                s.Limb(last, p, 0.30f - (t - 0.125f) * 0.26f, 0.30f - t * 0.26f, i % 2 == 0 ? skin : skin);
                last = p;
            }
        });
        float reach = -m.Wind * 0.26f + m.Hit * 0.62f, height = 0.92f + m.Breath * 0.025f + m.Wind * 0.10f - m.Hit * 0.22f;
        s.Limb(V(0.02f, 0.28f, 0), V(0.05f + reach * 0.75f, height - 0.18f, sway * 0.03f), 0.31f, 0.27f, skin);
        s.Limb(V(0.12f, 0.24f, 0), V(0.15f + reach * 0.75f, height - 0.18f, sway * 0.03f), 0.25f, 0.21f, belly);
        s.In(Turn(sway * 5, 0, m.Wind * 14 - m.Hit * 10) * Move(0.10f + reach, height, sway * 0.04f), () =>
        {
            float open = MathF.Max(m.Wind * 0.45f, m.Hit);
            s.Egg(0, 0.05f, 0, 0.50f, 0.42f - open * 0.05f, 0.54f, n => n.Y < -0.72f ? belly : skin);
            for (int side = -1; side <= 1; side += 2)
            {
                s.In(Turn(0, side * -27, 0) * Move(0.42f, 0.09f, side * 0.25f), () => s.Box(0.0f, 0, 0, 0.05f, m.Blink ? 0.02f : 0.135f, 0.05f, 0.012f, eye));
                s.In(Turn(0, side * -40, 0) * Move(0.36f, -0.10f, side * 0.38f), () => s.Egg(0, 0, 0, 0.05f, 0.065f, 0.08f, M(0xffb9bf)));
            }
            if (open <= 0) s.Tube(V(0.47f, 0.02f, 0), V(0.51f, -0.07f, 0), 0.075f, 0.01f, M(0xf79a7c));
            else
            {
                // The jaw drops as low as only a snake can: nothing in there but two long fangs and a tongue
                s.Egg(0.24f, -0.20f - open * 0.06f, 0, 0.24f, 0.10f + 0.16f * open, 0.30f, n => n.X < 0.35f && n.Y > 0 ? M(0x6a1a30) : Throat);
                s.In(Turn(0, 0, -30 * open) * Move(0.02f, -0.26f, 0), () => { s.Egg(0.20f, -0.05f, 0, 0.27f, 0.075f, 0.27f, belly); s.Egg(0.20f, -0.005f, 0, 0.21f, 0.05f, 0.21f, M(0xe0808c)); });
                for (int side = -1; side <= 1; side += 2) s.Rope([V(0.42f, -0.05f, side * 0.17f), V(0.47f, -0.17f, side * 0.165f), V(0.46f, -0.27f - open * 0.04f, side * 0.16f), V(0.41f, -0.35f - open * 0.06f, side * 0.155f)], 0.062f, 0.012f, _ => Glow(0xfffdf2));
                s.Limb(V(0.26f, -0.27f, 0), V(0.52f, -0.35f, 0), 0.03f, 0.025f, Glow(0xff6f86));
                for (int f = -1; f <= 1; f += 2) s.Limb(V(0.52f, -0.35f, 0), V(0.62f, -0.33f, f * 0.06f), 0.022f, 0.016f, Glow(0xff6f86));
            }
            // The bow sits a little to its right
            s.In(Turn(24, 0, 0) * Move(0.10f, 0.45f, 0.20f), () =>
            {
                for (int side = -1; side <= 1; side += 2) s.Tube(V(0, 0, 0), V(0, 0.04f + m.Sway(0.2f) * 0.01f, side * 0.25f), 0.03f, 0.125f, bow);
                s.Ball(0.02f, 0.01f, 0, 0.07f, bowDark);
            });
            if (m.Act == Act.Idle && m.T is > 0.2f and < 0.6f) { s.Limb(V(0.48f, -0.10f, 0), V(0.68f, -0.13f, 0), 0.025f, 0.02f, Glow(0xff6f86)); for (int f = -1; f <= 1; f += 2) s.Limb(V(0.68f, -0.13f, 0), V(0.76f, -0.11f, f * 0.05f), 0.02f, 0.015f, Glow(0xff6f86)); }
        });
    }

    // ---- Hootsie: a round tan owl ----

    private static void Hootsie(Shape s, Motion m)
    {
        Mat fur = M(0xe0b47a), brown = M(0x7c4a30), cream = M(0xfff0d6), beak = M(0x3f6fa0), ring = M(0xf39a3e);
        float lift = m.Act == Act.Attack ? m.Hit * 0.34f : 0, open = m.Act == Act.Walk ? 24 + m.Gait(0.25f) * 16 : m.Wind * 74 + m.Hit * 40 + MathF.Max(0, m.Breath) * 5;
        PetFeet(s, m, 0.06f, 0.20f, 0.13f, 0.09f, M(0xc07f45), 0.10f, 0.36f);
        s.In(Turn(m.Gait() * 11, 0, m.Wind * 14 - m.Hit * 22) * Move(-m.Wind * 0.08f + m.Hit * 0.22f, 0.05f + m.Hop * 0.06f + lift, 0), () =>
        {
            float puff = 1 + m.Breath * 0.02f + m.Wind * 0.05f;
            s.Blend(0.10f, () =>
            {
                s.Egg(0, 0.56f, 0, 0.52f * puff, 0.56f / puff, 0.62f * puff, n =>
                {
                    if (n.X > 0.15f)
                    {
                        float z = MathF.Abs(n.Z);
                        // Mask of two round discs, and spots on the forehead
                        if ((z - 0.27f) * (z - 0.27f) / 0.105f + (n.Y - 0.42f) * (n.Y - 0.42f) / 0.085f < 1) return cream;
                        for (int k = 0; k < 3; k++) { float sz = (k - 1) * 0.15f, sy = 0.78f - MathF.Abs(k - 1) * 0.05f; if ((n.Z - sz) * (n.Z - sz) + (n.Y - sy) * (n.Y - sy) < 0.0035f) return k == 1 ? brown : cream; }
                        // Drops on the belly, two rows
                        for (int k = 0; k < 5; k++)
                        {
                            float sz = (k - 2) * 0.29f, sy = k % 2 == 0 ? -0.10f : -0.36f, dy = n.Y - sy;
                            if (MathF.Abs(n.Z - sz) < 0.075f * MathF.Min(1, (0.14f - dy) / 0.17f) && dy is > -0.10f and < 0.14f) return brown;
                        }
                    }
                    else if (n.X < -0.3f && n.Y is > -0.35f and < 0.35f && Frac(n.Z * 3 + (n.Y > 0 ? 0.5f : 0) + 9) < 0.34f && MathF.Abs(MathF.Abs(n.Y) - 0.18f) < 0.07f) return brown;
                    return fur;
                });
                for (int side = -1; side <= 1; side += 2) s.Tube(V(0.02f, 0.98f, side * 0.34f), V(-0.02f, 1.24f, side * 0.52f), 0.16f, 0.03f, t => t > 0.42f ? brown : fur);
            });
            for (int side = -1; side <= 1; side += 2)
            {
                s.In(Turn(0, side * -20, 18) * Move(0.42f, 0.83f, side * 0.185f), () => s.Egg(0, 0, 0, 0.05f, m.Blink ? 0.03f : 0.135f, 0.135f, n => n.Length() > 0 && n.Y * n.Y + n.Z * n.Z is var d && d < 0.40f ? (n.Y > 0.15f && n.Z > 0.05f ? Glow(0xffffff) : M(0x6e3420)) : ring));
                s.In(Turn(-side * open, 0, 0) * Move(-0.02f, 0.62f, side * 0.58f), () => { s.Egg(0, -0.18f, side * 0.02f, 0.21f, 0.27f, 0.07f, fur); for (int k = 0; k < 3; k++) s.Limb(V(-0.12f + k * 0.11f, -0.32f, side * 0.02f), V(-0.15f + k * 0.13f, -0.46f, side * 0.02f), 0.06f, 0.035f, k == 1 ? brown : fur); });
            }
            s.In(Turn(0, 0, -20) * Move(0.50f, 0.73f, 0), () => s.Gem(0.02f, 0, 0, 0.07f, 0.11f, 0.07f, _ => beak));
            if (m.Hit > 0) s.Egg(0.50f, 0.60f, 0, 0.06f, 0.05f, 0.06f, Throat);
        });
        // A hoot you can see
        if (m.Hit > 0.5f) for (int i = 0; i < 3; i++) { float x = 1.02f + i * 0.26f + (m.T - 0.4f) * 0.7f; s.Ring(V(x, 0.84f + lift * 0.3f, 0), Vector3.UnitX, 0.14f + i * 0.13f, 0.035f, Glow(i == 0 ? 0xffffff : i == 1 ? 0xffe0a0 : 0xffb95a)); }
    }
}
