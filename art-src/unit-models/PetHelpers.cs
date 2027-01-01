using System;
using System.Linq;
using System.Numerics;
using static Shape;

/// <summary>Who helps the giants with their skills, and what they turn into. They use the rows of the sheets in their own way:
/// what comes up out of the ground or a gate does so in the moving rows, and what holds somebody does it in the attacking ones.</summary>
public static partial class Mascots
{
    public static Pet[] Helpers =>
    [
        new("bubble", "Bubble", TrapBubble, 2.2f),
        new("ghost", "Lost Soul", LostSoul, 1.9f),
        new("arm", "Grasping Arm", GraspingArm, 1.7f),
        new("big_arm", "Ancient Arm", BigArm, 2.7f),
        new("egg", "Phoenix Egg", PhoenixEgg, 3.0f),
        new("bloop_bare", "Bloop without its bubble", BareBloop, Giant, true),
    ];

    /// <summary>A bubble around somebody, to be drawn in front of the unit. In the moving rows it swells up out of the ground.</summary>
    private static void TrapBubble(Shape s, Motion m)
    {
        float grown = m.Act == Act.Walk ? 0.30f + 0.70f * MathF.Min(1, m.T * 1.2f) : 1, wobble = m.Act == Act.Attack ? MathF.Sin(m.T * MathF.Tau * 2) * 0.05f : m.Breath * 0.025f;
        s.Bubbles.Add(new Bubble(V(0, 0.60f * grown + 0.04f + m.Sway(0.25f) * 0.02f, 0), 0.60f * grown * (1 + wobble), 0.60f * grown / (1 + wobble), -2, m.T));
    }

    /// <summary>What is left of a unit that fell: a pale sheet with hollow eyes, and the little flame of its soul above it.</summary>
    private static void LostSoul(Shape s, Motion m)
    {
        Mat pale = Glow(0xc9d6ff), low = Glow(0x9aa4f0), hollow = M(0x2b2350), flame = Glow(0xb58cff), core = Glow(0xf3e8ff);
        float lean = m.Act == Act.Walk ? -16 : m.Wind * 18 - m.Hit * 30, up = 0.16f + m.Sway() * 0.05f + m.Hit * 0.06f;
        s.In(Turn(0, 0, lean) * Move(m.Hit * 0.16f - m.Wind * 0.08f, up, 0), () =>
        {
            s.Blend(0.10f, () =>
            {
                s.Egg(0, 0.62f, 0, 0.34f, 0.36f, 0.35f, pale);
                s.Tube(V(0, 0.24f, 0), V(0, 0.60f, 0), 0.36f, 0.33f, n => n < 0.4f ? low : pale);
                // The hem waves, longer at the back
                for (int i = 0; i < 7; i++) { float a = i * MathF.Tau / 7, r = 0.27f + 0.03f * MathF.Sin((m.T + i * 0.31f) * MathF.Tau); s.Egg(MathF.Cos(a) * r, 0.16f - (MathF.Cos(a) < 0 ? 0.08f : 0) + 0.04f * MathF.Sin((m.T + i * 0.4f) * MathF.Tau), MathF.Sin(a) * r, 0.11f, 0.13f, 0.11f, low); }
            });
            for (int side = -1; side <= 1; side += 2)
            {
                s.Egg(0.30f, 0.66f, side * 0.13f, 0.05f, 0.085f, 0.06f, hollow);
                // Little arms that reach out before it strikes
                s.Limb(V(0.10f, 0.42f, side * 0.33f), V(0.30f + m.Hit * 0.18f + m.Wind * 0.05f, 0.40f + m.Wind * 0.22f + m.Sway(side * 0.2f) * 0.03f, side * (0.34f - m.Hit * 0.16f)), 0.09f, 0.06f, pale);
            }
            s.Egg(0.31f, 0.50f, 0, 0.04f, 0.04f + 0.05f * MathF.Max(m.Wind, m.Hit), 0.05f, hollow);
        });
        // The flame flickers on its own
        float f = m.Act == Act.Attack ? 1.2f : 1 + 0.12f * MathF.Sin(m.T * MathF.Tau * 2), y = up + 1.10f;
        s.Tube(V(-0.04f, y, 0), V(-0.06f - m.Sway(0.2f) * 0.05f, y + 0.26f * f, 0), 0.10f * f, 0.01f, flame);
        s.Ball(-0.04f, y, 0, 0.10f * f, flame);
        s.Ball(-0.03f, y, 0, 0.055f, core);
    }

    /// <summary>First the gate opens, then the arm comes out of it. Read backwards: the arm slips back and the gate shuts.</summary>
    private static (float Open, float Grown) Coming(Motion m) => m.Act == Act.Walk ? (MathF.Min(1, 0.35f + m.T * 2.4f), Math.Clamp((m.T - 0.12f) / 0.70f, 0, 1)) : (1, 1);

    /// <summary>One arm that sways and lets nobody by. In the moving rows it comes out of its gate, in the attacking ones four thin arms, each out of a small gate in the air, are closed around somebody.</summary>
    private static void GraspingArm(Shape s, Motion m)
    {
        if (m.Act == Act.Attack)
        {
            float grip = 6 * MathF.Sin(m.T * MathF.Tau);
            for (int i = 0; i < 4; i++)
            {
                float high = 0.30f + i % 2 * 0.06f;
                s.In(Turn(0, 0, 24) * Move(0.52f, high, 0) * Turn(0, -45 - i * 90, 0), () => VoidGate(s, 0.19f, m.T));
                AncientArm(s, 45 + i * 90, 0.52f, high - 0.02f, 0.86f + i % 2 * 0.10f, t => 104 + grip + 122 * t * t, 0.105f);
            }
            return;
        }
        (float open, float grown) = Coming(m);
        float sway = 14 * m.Sway(), up = HoveringGate(s, 0.33f, 0.22f, m.T, open);
        if (grown > 0) AncientArm(s, 0, 0, up, 1.36f * grown, t => 88 + sway * t + (70 - sway) * t * t - 150 * t * t * t * t, 0.19f * (0.5f + 0.5f * grown));
    }

    /// <summary>One of the four that fight for Takodachi: thick, with an eye that looks where it strikes.</summary>
    private static void BigArm(Shape s, Motion m)
    {
        (float open, float grown) = Coming(m);
        float sway = 9 * m.Sway(), up = HoveringGate(s, 0.48f, 0.24f, m.T, open), eye = up + 0.44f;
        if (grown > 0)
        {
            AncientArm(s, 0, 0, up, (1.50f + m.Hit * 0.55f) * grown, t => m.Hit > 0 ? 118 - 290 * t * (1.25f - 0.6f * t) * m.Hit : m.Wind > 0 ? 92 + 62 * t + 40 * t * t : 84 + sway * t + (44 - sway) * t * t - 150 * t * t * t * t, 0.27f * (0.5f + 0.5f * grown));
            for (int side = -1; side <= 1; side += 2) AncientArm(s, side * 118, 0.26f, up, 0.58f * grown, t => 70 + sway * side * t + 60 * t * t, 0.10f);
        }
        if (grown > 0.6f) { s.Ball(0.17f, eye, 0, 0.13f, M(0xf6ecd2)); s.Ball(0.25f, eye, 0, 0.075f, Glow(0xffb45e)); s.Ball(0.305f, eye, 0, 0.035f, M(0x1f1630)); }
        if (m.Hit > 0.75f) for (int i = -2; i <= 2; i++) s.Gem(1.25f - MathF.Abs(i) * 0.08f, 0.12f, i * 0.17f, 0.08f, 0.17f, 0.08f, _ => Glow(0xd9a2ff));
        s.Muzzle = V(1.2f, 0.2f, 0);
    }

    /// <summary>What is left of Kotori: an egg in a nest of embers. Resting rows: whole. Moving rows: it rocks and cracks. Attacking rows: light breaks out of it.</summary>
    private static void PhoenixEgg(Shape s, Motion m)
    {
        Mat shell = M(0xf7a05a), warm = M(0xef7b46), spot = M(0x5cc9bb), twig = M(0x6b3f2a), ember = Glow(0xff8a3a), hot = Glow(0xffe08a);
        float rock = m.Act == Act.Walk ? 9 * MathF.Sin(m.T * MathF.Tau) : 0, open = m.Act == Act.Attack ? 0.35f + m.T * 0.8f : m.Act == Act.Walk ? 0.12f : 0;
        for (int i = 0; i < 12; i++)
        {
            float a = i * MathF.Tau / 12, r = 0.46f;
            Vector3 p = V(MathF.Cos(a) * r, 0.08f, MathF.Sin(a) * r), q = V(MathF.Cos(a + 0.9f) * r * 1.05f, 0.10f + i % 3 * 0.05f, MathF.Sin(a + 0.9f) * r * 1.05f);
            s.Limb(p, q, 0.055f, 0.045f, i % 3 == 0 ? ember : twig);
        }
        for (int i = 0; i < 5; i++) { float a = i * MathF.Tau / 5 + 0.4f, high = 0.16f + 0.08f * MathF.Sin((m.T + i * 0.37f) * MathF.Tau); s.Tube(V(MathF.Cos(a) * 0.52f, 0.08f, MathF.Sin(a) * 0.52f), V(MathF.Cos(a) * 0.54f, 0.08f + high * 1.6f, MathF.Sin(a) * 0.54f), 0.08f, 0.01f, i % 2 == 0 ? ember : hot); }
        s.In(Turn(rock, 0, rock * 0.3f) * Move(0, 0.10f, 0), () =>
            s.Egg(0, 0.52f, 0, 0.42f * (1 + m.Breath * 0.012f), 0.54f, 0.42f * (1 + m.Breath * 0.012f), n =>
            {
                // Cracks run zigzag around the middle and up, and what is inside shines through
                float turn = MathF.Atan2(n.Z, n.X), zig = 0.10f * MathF.Asin(MathF.Sin(turn * 5)), up = 0.10f * MathF.Asin(MathF.Sin(n.Y * 13));
                if (open > 0 && (MathF.Abs(n.Y - 0.12f - zig) < open * 0.12f || n.Y > 0 && MathF.Abs(MathF.Sin(turn * 1.5f + up * 2)) < open * 0.14f)) return hot;
                if (MathF.Sin(turn * 3 + n.Y * 5) * MathF.Cos(n.Y * 6 - turn) > 0.72f) return spot;
                return n.Y < -0.45f ? warm : shell;
            }));
        if (m.Act == Act.Attack) for (int i = 0; i < 6; i++) { float a = i * MathF.Tau / 6 + m.T; s.Gem(MathF.Cos(a) * 0.62f, 0.62f + (i % 3 - 1) * 0.28f, MathF.Sin(a) * 0.62f, 0.05f, 0.12f + m.T * 0.08f, 0.05f, _ => hot); }
    }

    /// <summary>Bloop when its bubble has burst: the same shark, wet and on its own feet, and not happy about it.</summary>
    private static void BareBloop(Shape s, Motion m)
    {
        s.In(Size(0.62f) * Turn(m.Gait() * 7, 0, m.Wind * 16 - m.Hit * 20) * Move(m.Hit * 0.10f - m.Wind * 0.06f, 0.02f + m.Hop * 0.06f, m.Act == Act.Idle ? 0.012f * MathF.Sin(m.T * MathF.Tau * 2) : 0), () => Shark(s, m));
        // A puddle, and the last drops of the bubble
        Mat water = Glow(0x7fcbff);
        for (int i = 0; i < 6; i++) { float a = i * MathF.Tau / 6 + 0.5f; s.Egg(MathF.Cos(a) * 0.42f, 0.015f, MathF.Sin(a) * 0.42f, 0.17f, 0.02f, 0.14f, water); }
        for (int i = 0; i < 4; i++) { float t = (m.T + i * 0.25f) % 1, a = i * 1.7f + 0.6f; s.Ball(MathF.Cos(a) * 0.36f, 0.80f - t * 0.72f, MathF.Sin(a) * 0.36f, 0.035f, water); }
        s.Muzzle = V(0.60f, 0.52f, 0);
        if (m.Hit <= 0) return;
        float gone = (m.T - 0.4f) * 0.8f;
        Wave(s, 0.92f + gone, 0.28f - gone * 0.2f, 0.42f);
    }
}
