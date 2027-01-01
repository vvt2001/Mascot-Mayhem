using System.Collections.Generic;
using Game.Sim;
using Godot;
using GameSim = Game.Sim.Sim;

namespace HoloRts;

/// <summary>What the skills of the giants look like: the signs on the ground before them, what lasts, those who help, and what happens to the units.</summary>
public partial class WorldView
{
    /// <summary>The pictures of Bloop without its bubble. It is no unit of its own.</summary>
    private const int Bare = -7;
    private const int Rows = PetWalk;
    /// <summary>What hurts, what only catches or pushes, and where one is safe. The shapes differ too: danger is hatched, a safe place is full of light.</summary>
    private static readonly Color Harm = new(1.55f, 0.36f, 0.14f), Catch = new(1.2f, 0.5f, 1.6f), Safe = new(0.75f, 1.6f, 0.95f);
    private static readonly Color Violet = new(1.15f, 0.75f, 1.9f), Water = new(0.45f, 0.95f, 1.5f), Flame = new(1.6f, 0.62f, 0.2f), Dust = new(0.85f, 0.75f, 0.6f, 0.8f);

    /// <summary>When a unit was first seen, and until when stars circle around its head.</summary>
    private readonly float[] _born = new float[GameSim.MaxEntities], _starry = new float[GameSim.MaxEntities];
    /// <summary>How far a unit is drawn above where it should be: in a bubble, in the grip of an arm, or on its way into the air.</summary>
    private readonly float[] _lift = new float[GameSim.MaxEntities];
    private readonly bool[] _flew = new bool[GameSim.MaxEntities];

    /// <summary>See spread.gdshader.</summary>
    private enum Mark { Disc = 2, Lane, Fan, Safe, Swirl, Arc }
    /// <summary>A sign that comes and goes by itself after a blow.</summary>
    private struct Flash { public Vector3 At, Along, Across; public float Age, Life, From, To, Cos; public Color Color; public Mark Mark; }
    private readonly List<Flash> _flashes = [];

    private void Lay(Vector3 at, Vector3 along, Vector3 across, Color c, Mark mark, float part = 0, float cos = 0, float lift = 0.08f) => _spread.Add(at, along, across, c, (float)mark, lift, part, cos);
    private void Lay(Vector3 at, float radius, Color c, Mark mark, float part = 0) => Lay(at, new Vector3(radius * 2, 0, 0), new Vector3(0, 0, -radius * 2), c, mark, part);

    private static float Cells(Fix f) => f.Raw / 65536f;
    private static Vector3 Way3(FixVec2 way) => new(Cells(way.X), 0, Cells(way.Y));
    /// <summary>To the left of a way over the ground.</summary>
    private static Vector3 Aside(Vector3 way) => new(way.Z, 0, -way.X);
    /// <summary>The angle a way over the ground has on the screen.</summary>
    private static float OnScreen(Vector3 way) => Mathf.Atan2(-way.Z * ToCamera.Y, way.X);

    /// <summary>Does this giant fight the player? What it does to others is drawn weaker.</summary>
    private bool Ours(Entity pet) => main.Demo || (pet.Grudge & 1 << main.Human) != 0;

    /// <summary>One picture that is turned.</summary>
    private void ShowTurned(string pic, Vector3 at, float size, int frame, Color c, float angle)
    {
        (int row, int frames) = _pics[pic];
        (float sin, float cos) = Mathf.SinCos(angle);
        float over = cos < -0.01f ? -size : size;
        _pictures.Add(at, new Vector3(cos * size, sin * size * Tall, 0), new Vector3(-sin * over, cos * over * Tall, 0), c, frame % frames, row);
    }

    // ---- Signs ----

    private void DrawSkills()
    {
        foreach (Omen o in Sim.Omens)
        {
            if (Sim.Get(o.Pet) is not { } pet || !(Sees(o.At) || Sees(pet.Pos))) continue;
            Vector3 way = Way3(o.Way);
            if (!InView(Flat(o.At)) && !InView(Flat(o.At) + new Vector2(way.X, way.Z) * Cells(o.Length))) continue;
            SkillDef s = Sim.SkillOf(o);
            if (o.Warn > 0) Warn(o, s, pet, way);
            else Last(o, s, pet, way);
        }
    }

    private static bool Catches(SkillKind k) => k is SkillKind.Bubbles or SkillKind.Arms or SkillKind.Ring or SkillKind.Bark or SkillKind.Ink or SkillKind.Whirlpool or SkillKind.Updraft or SkillKind.Souls or SkillKind.Call;

    /// <summary>The place where something is about to happen. It fills up, and when it is full the blow falls.</summary>
    private void Warn(in Omen o, SkillDef s, Entity pet, Vector3 way)
    {
        if (s.Kind == SkillKind.Deadline) { Deadline(o, s, pet); return; }
        Vector3 at = At(o.At);
        float left = Mathf.Max(0, o.Warn - main.Alpha) / GameSim.TicksPerSecond, full = Mathf.Clamp(1 - (o.Warn - main.Alpha) / o.Whole, 0, 1), r = Cells(o.Radius), far = Cells(o.Length);
        float beat = 0.8f + 0.2f * Mathf.Sin(_clock * (7 + 9 * full));
        Color c = (o.Safe ? Safe : Catches(s.Kind) ? Catch : Harm) with { A = (Ours(pet) ? 0.95f : 0.4f) * beat };
        if (o.Safe)
        {
            // A column of light, so that it is seen from afar
            Lay(at, r, c, Mark.Safe);
            Spread(at, r * 2 * (1.5f - full * 0.5f), c with { A = 0.6f }, 1, 0.1f);
            for (int k = 0; k < 3; k++) _shots.Add(at + Vector3.Up * (1.8f + k * 0.2f) + ToCamera * 8, new Vector3(r * (1.7f - k * 0.5f), 0, 0), new Vector3(0, 5.2f, 0), new Color(1.1f, 1.7f, 1.2f, 0.22f));
            for (int k = 0; k < 4; k++) { float t = (_clock * 0.8f + k * 0.25f) % 1, a = k * 2.4f; Show("star", at + new Vector3(Mathf.Cos(a) * r * 0.6f, 0.2f + t * 3, Mathf.Sin(a) * r * 0.4f) + ToCamera * 14, 0.6f, 0, new Color(1.5f, 1.6f, 0.9f, Mathf.Min(1, 3 * (1 - t)))); }
            return;
        }
        switch (o.Shape)
        {
            case OmenShape.Lane: Lay(at + way * (far / 2), way * far, Aside(way) * (r * 2), c, Mark.Lane, full); break;
            case OmenShape.Fan: Lay(at, way * (far * 2), Aside(way) * (far * 2), c, Mark.Fan, full, Cells(o.Cos)); break;
            default: Lay(at, r, c, Mark.Disc, full); break;
        }
        switch (s.Kind)
        {
            case SkillKind.Feathers when left < 0.5f:
                // It is already on its way down
                ShowTurned("plume", at + new Vector3(left * 2.5f, 0.3f + left * 16, 0) + ToCamera * 14, 1.9f, (int)(_clock * 14), Colors.White, -Mathf.Pi / 2 - 0.35f);
                Show("fire", at + new Vector3(left * 2.5f, 1.0f + left * 16, 0) + ToCamera * 13, 0.9f, (int)(_clock * 14), Colors.White);
                break;
            case SkillKind.Bubbles:
                for (int k = 0; k < 4; k++) { float t = (_clock * 1.1f + k * 0.25f) % 1, a = k * 2.4f + o.At.X.Raw; Show("bubble", at + new Vector3(Mathf.Cos(a) * r * 0.6f, t * 1.5f, Mathf.Sin(a) * r * 0.4f) + ToCamera * 8, 0.35f + 0.4f * t, 0, Colors.White with { A = Mathf.Min(1, 3 * (1 - t)) }); }
                break;
            case SkillKind.Whirlpool: Lay(at, r, Water with { A = 0.5f * full }, Mark.Swirl, _clock * 3); break;
            case SkillKind.Ink: for (int k = 0; k < 9; k++) Drip(at, k, r * full); break;
            case SkillKind.Arms: Gate(at, 0.6f, full, Ours(pet)); break;
            case SkillKind.Call: Gate(at, 1.35f, full, Ours(pet)); break;
            case SkillKind.Dig: Trembles(at, r * 0.8f, 10, full); break;
            case SkillKind.Ring: for (int k = 0; k < s.Count; k++) Gate(Around(at, r, k, s.Count), 0.6f, full, Ours(pet)); break;
            case SkillKind.Souls:
                for (int k = 0; k < 2; k++) { float t = (_clock * 0.9f + k * 0.5f) % 1; Show("fire_blue", at + Vector3.Up * (0.3f + t * 1.1f) + ToCamera * 8, 0.5f + 0.6f * full, (int)(_clock * 12) + k, new Color(1.1f, 0.9f, 1.6f, full * (1 - t * 0.7f))); }
                break;
            case SkillKind.Exam:
                for (int k = 0; k < 10; k++) { float t = (_clock * 0.55f + k * 0.1f) % 1, a = k * 2.4f, d = r * 0.9f * Mathf.Sqrt((k + 0.5f) / 10); Show("paper", at + new Vector3(Mathf.Cos(a) * d + Mathf.Sin(_clock * 3 + k) * 0.3f, (1 - t) * 4 + 0.2f, Mathf.Sin(a) * d) + ToCamera * 9, 0.95f, (int)(_clock * 5 + k), Colors.White with { A = full * Mathf.Min(1, 4 * t) }); }
                break;
        }
    }

    private static Vector3 Around(Vector3 at, float r, int k, int of) => at + new Vector3(Mathf.Cos(k * Mathf.Tau / of), 0, Mathf.Sin(k * Mathf.Tau / of)) * r;

    /// <summary>A gate into the void that opens in the air, because an arm of the Ancient One is about to reach through it. As flat as the gates in the pictures of the arms, which take its place.</summary>
    private void Gate(Vector3 at, float r, float full, bool ours)
    {
        float wide = r * (0.2f + 0.8f * full) * (1 + 0.05f * Mathf.Sin(_clock * (9 + 8 * full) + at.X)), strong = ours ? 1 : 0.5f;
        Vector3 along = new(wide * 2, 0, 0), across = new(0, 0, -wide * 1.3f);
        _spread.Add(at, along * 1.1f, across * 1.1f, new Color(0.05f, 0.02f, 0.13f, 0.95f * strong), 0, 0.3f);
        Lay(at, along, across, new Color(0.62f, 0.3f, 1.3f, 0.85f * strong), Mark.Swirl, _clock * 4, 0, 0.32f);
        _spread.Add(at, along * 1.15f, across * 1.15f, Violet with { A = strong }, 1, 0.34f);
        for (int k = 0; k < 2; k++)
        {
            float t = (_clock * 1.3f + k * 0.5f + at.X * 0.37f) % 1, a = k * 2.4f + at.Z;
            Show("star", at + new Vector3(Mathf.Cos(a) * wide * 0.7f, 0.35f + t * (0.5f + r), Mathf.Sin(a) * wide * 0.4f) + ToCamera * 6, 0.35f + 0.2f * r, 0, Violet with { A = strong * full * (1 - t) });
        }
    }

    /// <summary>Clods that hop because something is about to come up.</summary>
    private void Trembles(Vector3 at, float r, int n, float full)
    {
        for (int k = 0; k < n; k++)
        {
            float a = k * 2.4f + at.X, hop = Mathf.Abs(Mathf.Sin(_clock * (9 + 8 * full) + k * 1.3f)) * (0.1f + 0.4f * full), d = n < 3 ? r : r * Mathf.Sqrt((k + 0.5f) / n);
            Show("clod", at + new Vector3(Mathf.Cos(a) * d, 0.15f + hop, Mathf.Sin(a) * d) + ToCamera * 4, 0.5f + 0.25f * full, k, new Color(1, 0.88f, 0.75f));
        }
    }

    private void Drip(Vector3 at, int k, float r)
    {
        float a = k * 2.4f + _clock * (k % 2 == 0 ? 0.3f : -0.25f), d = r * Mathf.Sqrt((k + 0.5f) / 9), size = 1.4f + 0.3f * Mathf.Sin(_clock * 1.9f + k * 1.3f);
        _shots.Add(at + new Vector3(Mathf.Cos(a) * d, 0.35f, Mathf.Sin(a) * d) + ToCamera * 5, new Vector3(size, 0, 0), new Vector3(0, size * 0.6f * Tall, 0), new Color(0.12f, 0.08f, 0.22f, 0.7f));
    }

    /// <summary>A marked unit carries a clock. As long as a line ties it to the teacher it is in reach; outside of the big ring nothing happens to it.</summary>
    private void Deadline(in Omen o, SkillDef s, Entity pet)
    {
        if (Sim.Get(o.Target) is not { } dear || !Visible_(dear)) return;
        float left = Mathf.Max(0, o.Warn - main.Alpha), over = 1 - left / o.Whole, r = Cells(o.Radius);
        bool near = Sim.Threatens(o, dear, dear.Pos), blink = left < 48 && _clock * 6 % 1 < 0.4f;
        Vector3 head = Center(dear) + Vector3.Up * 1.5f, feet = At(dear.Pos);
        Color c = (near ? blink ? new Color(1.8f, 0.4f, 0.3f) : Violet : Safe) with { A = Ours(pet) ? 0.95f : 0.4f };
        Spread(feet, 1.5f + 3.2f * left / o.Whole, c, 1, 0.1f);
        Show("clock", head + ToCamera * 16, near ? 1.15f + 0.15f * Mathf.Sin(_clock * (4 + 10 * over)) : 0.8f, (int)(_clock * (3 + 9 * over)), near ? Colors.White : new Color(0.7f, 1.1f, 0.8f, 0.75f));
        if (!near) return;
        Spread(At(pet.Pos), r * 2.17f, c with { A = 0.3f }, 1, 0.09f);
        Vector3 heart = Center(pet) + ToCamera * 9, there = Center(dear) + ToCamera * 9;
        for (int k = 0; k < 8; k++) { float a = (k + _clock * 1.5f % 1) / 8, b = Mathf.Min(1, a + 0.06f); Line(heart.Lerp(there, a), heart.Lerp(there, b), 0.12f, c with { A = 0.7f }); }
    }

    /// <summary>What stays for a while after the blow.</summary>
    private void Last(in Omen o, SkillDef s, Entity pet, Vector3 way)
    {
        Vector3 at = At(o.At);
        float left = Mathf.Max(0, o.Left - main.Alpha), over = 1 - left / Mathf.Max(1, s.Lasts), r = Cells(o.Radius), fade = Mathf.Clamp(left / 12, 0, 1), far = Cells(o.Length), front = over * Cells(s.Length);
        switch (s.Kind)
        {
            case SkillKind.Wave:
            {
                float head = Mathf.Min(front, far), tail = Mathf.Max(0, front - 3.5f), angle = OnScreen(way);
                if (tail < far) Lay(at + way * ((head + Mathf.Min(tail, far)) / 2), way * Mathf.Max(0.1f, head - tail), Aside(way) * (r * 2.1f), Water with { A = 0.75f }, Mark.Lane, 1);
                if (front > far + 0.6f) break;   // it has broken at a wall
                for (int row = 0; row < 2; row++)
                    for (int k = -2; k <= 2; k++)
                    {
                        Vector3 p = at + way * (head - row * 0.9f) + Aside(way) * (k * r * 0.42f);
                        ShowTurned("wave", p with { Y = Terrain.HeightAt(p.X, p.Z) + 0.8f + 0.15f * Mathf.Sin(_clock * 14 + k * 1.7f) } + ToCamera * 10, 2.5f - row * 0.7f, (int)(_clock * 12 + k + 5), Colors.White, angle);
                    }
                break;
            }
            case SkillKind.Fetch:
                Lay(at + way * (far / 2), way * far, Aside(way) * (r * 2), Harm with { A = 0.35f * fade }, Mark.Lane, 0);
                break;
            case SkillKind.Whirlpool:
                Spread(at, r * 2.2f, new Color(0.1f, 0.35f, 0.75f, 0.6f * Mathf.Max(fade, 0.4f)));
                Lay(at, r, Water with { A = 0.9f }, Mark.Swirl, _clock * (4 + 5 * over));
                Spread(at, r * 2.15f, new Color(1.2f, 1.6f, 1.8f, 0.8f), 1, 0.1f);
                for (int k = 0; k < 12; k++) { float t = (_clock * 0.7f + k / 12f) % 1, a = k * 2.4f - t * 7, d = r * (1 - t); Show("drop", at + new Vector3(Mathf.Cos(a) * d, 0.25f, Mathf.Sin(a) * d) + ToCamera * 5, 0.7f, k, Colors.White with { A = Mathf.Min(1, 4 * t) }); }
                break;
            case SkillKind.Breath:
            {
                Lay(at, way * (far * 2), Aside(way) * (far * 2), Flame with { A = 0.75f * Mathf.Max(fade, 0.1f) }, Mark.Fan, 1, Cells(o.Cos));
                float half = Mathf.Acos(Cells(o.Cos)), middle = Mathf.Atan2(way.Z, way.X);
                for (int k = 0; k < 24; k++)
                {
                    uint h = Mix(k * 131 + pet.Id);
                    float d = far * Mathf.Sqrt((k + 0.8f) / 24.8f), a = middle + ((h & 255) / 127.5f - 1) * half * 0.92f, size = (1.0f + (h >> 8 & 3) * 0.18f) * Mathf.Min(fade * 1.5f, 1);
                    Vector3 p = at + new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                    if (size > 0.05f) ShowTurned("fire", p with { Y = Terrain.HeightAt(p.X, p.Z) + size * 0.55f } + ToCamera * 4, size, (int)(_clock * 12 + k * 1.7f), Colors.White, Mathf.Pi / 2);
                }
                break;
            }
            case SkillKind.Ink:
                Spread(at, r * 2.15f, new Color(0.06f, 0.03f, 0.13f, 0.75f * fade));
                Spread(at, r * 2.15f, Violet with { A = 0.7f * fade }, 1, 0.1f);
                for (int k = 0; k < 30; k++)
                {
                    float a = k * 2.4f + _clock * (k % 2 == 0 ? 0.22f : -0.18f), d = r * 0.92f * Mathf.Sqrt((k + 0.5f) / 30), size = 1.8f + 0.35f * Mathf.Sin(_clock * 1.6f + k * 1.3f);
                    Color c = (k % 3) switch { 0 => new Color(0.08f, 0.05f, 0.15f), 1 => new Color(0.16f, 0.10f, 0.28f), _ => new Color(0.30f, 0.20f, 0.45f) };
                    _shots.Add(at + new Vector3(Mathf.Cos(a) * d, 0.4f + 0.3f * Mathf.Sin(_clock + k), Mathf.Sin(a) * d) + ToCamera * 6, new Vector3(size, 0, 0), new Vector3(0, size * 0.68f * Tall, 0), c with { A = 0.42f * fade });
                }
                break;
            case SkillKind.Ring:
                Spread(at, r * 2.17f, Violet with { A = 0.55f + 0.2f * Mathf.Sin(_clock * 5) }, 1, 0.09f);
                for (int k = 0; k < s.Count; k++)
                {
                    float a = k * Mathf.Tau / s.Count, b = (k + 1) * Mathf.Tau / s.Count;
                    Line(at + new Vector3(Mathf.Cos(a) * r, 0.7f, Mathf.Sin(a) * r) + ToCamera * 3, at + new Vector3(Mathf.Cos(b) * r, 0.7f, Mathf.Sin(b) * r) + ToCamera * 3, 0.1f, Violet with { A = 0.35f + 0.25f * Mathf.Sin(_clock * 6 + k) });
                }
                break;
        }
    }

    // ---- The giant ----

    /// <summary>Which picture a giant that is busy with a skill has, or -1 for its usual ones.</summary>
    private int Acts(Entity e, SkillDef s)
    {
        bool over = e.SkillTime >= s.Warn;
        if (s.Kind == SkillKind.Egg)
        {
            float t = (e.SkillTime + main.Alpha) / s.Lasts;
            return t < 0.55f ? (int)(_clock * 4) % 4 : t < 0.88f ? Rows + (int)(_clock * (6 + 12 * t)) % 6 : PetStrike + (int)((t - 0.88f) / 0.12f * 4.99f);
        }
        if (s.Kind == SkillKind.Dig && !over || s.Kind == SkillKind.Bone && over) return (int)(_clock * 8) % 2 == 0 ? PetStrike + 1 : PetStrike + 2;
        if (s.Kind == SkillKind.Fetch && over) return Rows + (int)(_clock * 16) % 6;
        return over || _struck[e.Slot] < 0.34f ? -1 : e.SkillTime * 3 < s.Warn ? PetStrike : PetStrike + 1;
    }

    /// <summary>What else is to be seen of a giant that is busy. False when the giant itself is not.</summary>
    private bool DrawBusy(Entity e, SkillDef s, Vector3 p, float high, bool selected)
    {
        bool over = e.SkillTime >= s.Warn;
        float left = Mathf.Clamp((s.Warn + s.Lasts - e.SkillTime - main.Alpha) / Mathf.Max(1, s.Lasts), 0, 1);
        switch (s.Kind)
        {
            case SkillKind.Dig when e.Stasis > 0:
            {
                // A heap of earth that moves, and dust behind it
                Upright(p, _moundArt, out Vector3 spot, out Vector3 wide, out Vector3 up, 2.1f);
                _mound.Add(spot, wide, up, new Color(p.X / 128, p.Z / 128, 0), (int)(_clock * 9) % _moundArt.Frames);
                Trembles(p, 1.2f, 7, 0.8f);
                Vector3 back = (At(e.PrevPos) - At(e.Pos)) with { Y = 0 };
                back = back.LengthSquared() < 0.0001f ? Vector3.Zero : back.Normalized();
                for (int k = 0; k < 6; k++) { float t = (_clock * 1.4f + k / 6f) % 1; _shots.Add(p + back * (0.6f + t * 2.6f) + new Vector3(Mathf.Sin(k * 2.4f) * 0.4f, 0.3f + t * 0.7f, 0) + ToCamera * 3, new Vector3(0.8f + t, 0, 0), new Vector3(0, (0.8f + t) * Tall, 0), Dust with { A = 0.6f * (1 - t) }); }
                return false;
            }
            case SkillKind.Dig when !over:
                Trembles(p, 1.4f, 8, 1);
                break;
            case SkillKind.Bone when over:
            {
                // The bone, how long it still chews, and how close it is to letting it drop
                Vector3 mouth = Muzzle(e);
                ShowTurned("bone", mouth + Vector3.Up * (0.1f * Mathf.Sin(_clock * 16)) + ToCamera * 16, 1.7f, 0, Colors.White, 0.15f * Mathf.Sin(_clock * 12));
                for (int k = 0; k < 3; k++) { float t = (_clock * 0.9f + k / 3f) % 1; Show("star", p + new Vector3(Mathf.Sin(k * 2.1f) * 1.2f, high * 0.4f + t * 1.8f, 0) + ToCamera * 16, 0.6f, 0, new Color(0.7f, 1.7f, 0.7f, Mathf.Min(1, 3 * (1 - t)))); }
                float hurt = Mathf.Clamp((e.Mark - e.Hp).Raw / (float)s.Damage.Raw, 0, 1);
                Bar(p + Vector3.Up * (high + 0.8f), 3.2f, 1 - hurt, new Color(1.2f, 1.1f, 0.85f));
                Bar(p + Vector3.Up * (high + 1.2f), 3.2f, left, PetGold);
                break;
            }
            case SkillKind.Egg:
                Spread(p, 5.5f + 0.4f * Mathf.Sin(_clock * 6), Flame with { A = 0.35f + 0.3f * (1 - left) });
                Bar(p + Vector3.Up * (high + 0.8f), 3.2f, left, PetGold);
                break;
            case SkillKind.Call when over:
            {
                // Asleep under a dome that nothing gets through
                Vector3 heart = p + Vector3.Up * (high * 0.45f) + ToCamera * 15;
                float size = 4.6f + 0.12f * Mathf.Sin(_clock * 3);
                _shots.Add(heart, new Vector3(size, 0, 0), new Vector3(0, size * Tall, 0), new Color(0.6f, 0.35f, 1.1f, 0.22f));
                _shots.Add(heart, new Vector3(size, 0, 0), new Vector3(0, size * Tall, 0), new Color(1.1f, 0.8f, 1.8f, 0.9f), 1);
                for (int k = 0; k < 2; k++) { float t = (_clock * 0.5f + k * 0.5f) % 1; Show("sleep", p + new Vector3(1 + t * 0.6f, high * 0.8f + t * 1.2f, 0) + ToCamera * 16, 0.9f + 0.3f * t, k, Colors.White with { A = Mathf.Min(1, 2 * (1 - t)) }); }
                Bar(p + Vector3.Up * (high + 0.8f), 3.2f, left, PetGold);
                break;
            }
            case SkillKind.Fetch when over:
                for (int k = 0; k < 5; k++) { float t = (_clock * 2.2f + k / 5f) % 1; _shots.Add(p + new Vector3(Mathf.Sin(k * 2.4f) * 0.9f, 0.2f + t * 0.8f, 0.2f), new Vector3(0.9f + t, 0, 0), new Vector3(0, (0.9f + t) * Tall, 0), Dust with { A = 0.6f * (1 - t) }); }
                break;
        }
        return true;
    }

    private void Dazed(Vector3 head, float wide)
    {
        for (int k = 0; k < 5; k++) { float a = _clock * 4 + k * Mathf.Tau / 5; Show("star", head + new Vector3(Mathf.Cos(a) * wide, Mathf.Sin(a) * wide * 0.35f, 0) + ToCamera * (16 - Mathf.Sin(a)), 0.55f + wide * 0.15f, 0, new Color(1.7f, 1.5f, 0.6f)); }
    }

    // ---- Those who help ----

    private void DrawHelper(Entity e, bool selected, float dt)
    {
        int i = e.Slot;
        float age = _clock - _born[i], radius = Cells(e.Def.Radius), left = (e.Life - main.Alpha) / GameSim.TicksPerSecond;
        bool wants = Settle(e, dt), moving = Walks(e, wants, dt), ghost = e.Def.SpeedPerTick > Fix.Zero;
        Entity? held = Sim.Get(e.Holds);
        _keep[i] -= dt;
        _struck[i] += dt;
        _hit[i] = Mathf.Max(0, _hit[i] - dt * 6);
        if (wants && e.Windup == 0) Follow(i, Flat(e.Step), false, dt);
        else if (Sim.Get(e.Target) is { } foe && foe != e) Turn(i, foe.Pos - e.Pos, 26);
        else if (held != null) _direction[i] = 1;

        // A bubble swells up, and an arm comes out of the gate that the sign has opened. At the end it slips back, and the gate shuts
        int up = !ghost && (age < 0.36f || left < 0.3f) ? Rows + (age < 0.36f ? Mathf.Clamp(1 + (int)(age / 0.36f * 5), 1, 5) : Mathf.Clamp((int)(left / 0.3f * 6), 0, 5)) : -1;
        int row = held != null && up < 0 ? PetStrike + (int)(_clock * 5 + i) % 5 : up >= 0 ? up : PetFrame(e, moving);
        Vector3 p = held != null && Visible_(held) ? Stand(held, main.Alpha) : Stand(e, main.Alpha), flat = At(e.Pos) + Vector3.Up * (Sim.Map.Ramp[Sim.CellOf(e.Pos)] ? 0.25f : 0.05f);
        float scale = 1;
        if (held != null)
        {
            // As big as whom it holds
            UnitArt art = _art[held.Def.Index], own = _art[e.Def.Index];
            float full = Mathf.Max(art.W, art.H) * 1.05f / (own.W * 0.9f);
            scale = Mathf.Clamp(Mathf.Round(full * 4) / 4, 0.75f, 3);
            if (held.Stasis > 0) p = Center(held) - Vector3.Up * ((own.H * 0.5f - own.Below) / ArtPixels * Tall * scale) + ToCamera * 1.5f;
            else p.Y = Mathf.Min(p.Y, flat.Y + 0.6f);
        }
        _markers.Add(flat, new Vector3(radius * 2.9f, 0, 0), new Vector3(0, 0, -radius * 2.9f), new Color(0.03f, 0.05f, 0.1f, 0.4f));
        _markers.Add(flat + Vector3.Up * 0.01f, new Vector3(radius * 3.1f, 0, 0), new Vector3(0, 0, -radius * 3.1f), Violet with { A = 0.5f }, 1);
        if (selected) _markers.Add(flat + Vector3.Up * 0.02f, new Vector3(radius * 3.6f, 0, 0), new Vector3(0, 0, -radius * 3.6f), new Color(0.4f, 1, 0.5f), 1);
        if (main.Control.MarkOn(e) is { } blink) Blink(flat, radius * 4f, radius * 4f, blink);
        Color tint = Tint(e);
        if (ghost) { tint.A = Mathf.Min(Mathf.Min(1, age * 3), Mathf.Min(1, left)) * (0.72f + 0.12f * Mathf.Sin(_clock * 5 + i)); p.Y += 0.12f * Mathf.Sin(_clock * 3 + i); }
        PetPicture(e.Def.Index, p, tint, _direction[i], row, _hit[i] * 0.4f, held == null && !ghost, scale);
        float high = _petHeight[e.Def.Index] * scale;
        if (selected || e.Hp < e.Def.MaxHp) Bar(p + Vector3.Up * (high + 0.2f), Mathf.Max(1.1f, radius * 2.8f), Ratio(e), HpColor(Ratio(e)));
    }

    /// <summary>Moves a unit up into its bubble, down into the grip of an arm, or into the air.</summary>
    private void Raise(Entity e, float dt)
    {
        int i = e.Slot;
        if (e.Def.Flying != _flew[i]) { _lift[i] += e.Def.Flying ? -FlyHeight : FlyHeight; _flew[i] = e.Def.Flying; }
        float to = e.Held == 0 ? 0 : e.Stasis > 0 ? e.Def.Flying ? 0 : 0.55f + 0.1f * Mathf.Sin(_clock * 3 + i) : e.Def.Flying ? 1.1f - FlyHeight : 0;
        _lift[i] = Mathf.MoveToward(_lift[i], to, dt * (e.Def.IsPet ? 5 : 7));
    }

    /// <summary>In front of a unit: what a skill does to it.</summary>
    private void DrawTroubles(Entity e, Vector3 middle, float size)
    {
        Vector3 head = middle + Vector3.Up * (size * 0.62f + 0.35f);
        if (_starry[e.Slot] > _clock) Dazed(head - Vector3.Up * 0.3f, size * 0.42f);
        if (e.Shoved > 0 && e.Afraid)
        {
            Show("alert", head + new Vector3(0, 0.25f + 0.12f * Mathf.Abs(Mathf.Sin(_clock * 12)), 0) + ToCamera * 16, 1, (int)(_clock * 8), Colors.White);
            for (int k = -1; k <= 1; k += 2) { float t = (_clock * 2.5f + k * 0.25f + 1) % 1; ShowTurned("drop", middle + new Vector3(k * (0.4f + t * 0.5f) * size, size * (0.3f + 0.2f * t), 0) + ToCamera * 16, 0.5f, 1, Colors.White with { A = 1 - t }, k * 0.8f); }
        }
        else if (e.Shoved > 0)
            for (int k = 0; k < 3; k++) { float t = (_clock * 3 + k / 3f) % 1; Show("drop", middle + new Vector3((k - 1) * size * 0.4f, -size * 0.3f + t * size * 0.5f, 0) + ToCamera * 16, 0.6f, k, Colors.White with { A = 1 - t }); }
    }

    /// <summary>Fetch! goes over units without a word for each: whoever has just begun to see stars in its lane was hit by it.</summary>
    private void WatchStars()
    {
        foreach (Omen o in Sim.Omens)
        {
            if (o.Warn > 0 || Sim.SkillOf(o) is not { Kind: SkillKind.Fetch } s) continue;
            for (int i = 0; i < Sim.SlotCount; i++)
                if (Sim.Entities[i] is { Alive: true, IsUnit: true } e && e.Stun >= s.Stun - 1 && !e.Def.IsPet && o.Covers(e.Pos)) { _starry[i] = _clock + s.Stun / (float)GameSim.TicksPerSecond; _hit[i] = 1; }
        }
    }

    // ---- What happens in one moment ----

    private void Sweep(Mark mark, Vector3 at, Vector3 way, float far, float from, float to, float life, Color c, float cos = -1, float delay = 0) =>
        _flashes.Add(new Flash { Mark = mark, At = at, Along = way * (far * 2), Across = Aside(way) * (far * 2), From = from, To = to, Life = life, Age = -delay, Color = c, Cos = cos });

    private void DrawFlashes(float dt)
    {
        for (int i = _flashes.Count - 1; i >= 0; i--)
        {
            Flash f = _flashes[i];
            f.Age += dt;
            if (f.Age >= f.Life) { _flashes.RemoveAt(i); continue; }
            _flashes[i] = f;
            if (f.Age < 0) continue;
            float t = f.Age / f.Life;
            Lay(f.At, f.Along, f.Across, f.Color with { A = f.Color.A * (1 - t * t) }, f.Mark, Mathf.Lerp(f.From, f.To, t), f.Cos, 0.12f);
        }
    }

    private void SkillEvent(SimEvent e, bool seen)
    {
        if (Sim.Get(e.Entity) is not { } pet || !(seen || Sees(e.From) && InView(Flat(e.From)))) return;
        SkillDef s = main.Data.Pets.Kinds[e.What].Skills[e.Target];
        Vector3 at = At(e.To) + Vector3.Up * 0.3f, from = At(e.From) + Vector3.Up * 0.3f, ground = At(e.From), way = Way3(pet.Aim);
        float r = Cells(s.Radius), far = Cells(s.Length), cos = Cells(s.Cos);
        if (e.Type == SimEventType.SkillNear)
        {
            Turn(pet.Slot, pet.Aim, 23);
            if (s.Kind != SkillKind.Egg) return;
            Cloud(from, 6, 0.6f, Flame);
            Burst("plume", from, 12, 1.1f, 3, 0.8f, Colors.White, 1.2f);
            Meet(pet);
            return;
        }
        if (e.Type == SimEventType.SkillOver)
        {
            if (s.Kind == SkillKind.Whirlpool)
            {
                Cloud(at, r * 2.2f, 0.5f, Water with { A = 0.95f });
                Sweep(Mark.Arc, At(e.To), Vector3.Right, r * 1.1f, 0.1f, 1, 0.35f, new Color(1.3f, 1.7f, 1.9f));
                Burst("drop", at, 16, 1.1f, r, 0.6f, Colors.White, 0);
                Burst("drop", at, 8, 0.8f, r * 0.5f, 0.5f, Colors.White, 0, 0.05f);
            }
            else if (s.Kind == SkillKind.Bone) { Fling("bone", from + Vector3.Up, 0.6f, 1.6f, 3, 0.7f, 0, Colors.White, 2, 0); Stay("alert", from + Vector3.Up * 3.4f, 1.5f, 0.6f, Loop, Colors.White); }
            else { Cloud(from + Vector3.Up, 5, 0.5f, Violet); Burst("star", from + Vector3.Up, 14, 0.9f, 3, 0.7f, new Color(1.7f, 1.5f, 0.6f)); }
            return;
        }
        if (pet.Stasis == 0) _struck[pet.Slot] = 0;
        switch (s.Kind)
        {
            case SkillKind.Wave: Cloud(from + way, 4, 0.4f, Water with { A = 0.9f }); Burst("drop", from + way * 1.4f, 10, 0.9f, 1.8f, 0.45f, Colors.White, 0); break;
            case SkillKind.Bubbles: Cloud(at, 2, 0.35f, Water with { A = 0.8f }); Burst("bubble", at, 5, 0.6f, 1, 0.45f, Colors.White, 0); break;
            case SkillKind.Whirlpool: Cloud(at, r * 1.6f, 0.4f, Water with { A = 0.8f }); break;
            case SkillKind.Pop:
                Stay("bubble", from + Vector3.Up * 0.8f, 5, 0.22f, 2, Colors.White);
                Cloud(from, r * 2.1f, 0.45f, Water with { A = 0.95f });
                Sweep(Mark.Arc, ground, Vector3.Right, r * 1.05f, 0.1f, 1, 0.3f, new Color(1.3f, 1.7f, 1.9f));
                Burst("drop", from + Vector3.Up * 0.5f, 20, 1.1f, r, 0.55f, Colors.White, 0);
                Burst("bubble", from + Vector3.Up * 0.5f, 7, 0.8f, r * 0.6f, 0.5f, Colors.White, 0);
                break;
            case SkillKind.Fetch: Cloud(from, 3.4f, 0.4f, Dust); Burst("clod", from, 6, 0.7f, 1.7f, 0.4f, Colors.White, 1.5f); break;
            case SkillKind.Bark:
                for (int k = 0; k < 4; k++) Sweep(Mark.Arc, ground, way, far, 0.12f, 1, 0.42f, new Color(1.7f, 1.5f, 0.9f), cos, k * 0.09f);
                Stay("alert", from + way * 1.6f + Vector3.Up * 2, 1.7f, 0.5f, Loop, Colors.White);
                break;
            case SkillKind.Dig:
                Cloud(at, r * 2.6f, 0.6f, Dust);
                Burst("clod", at, 16, 1.0f, r * 1.1f, 0.6f, new Color(1, 0.9f, 0.75f), 1.5f);
                Burst("clod", at, 8, 0.7f, r * 0.5f, 0.45f, new Color(1, 0.9f, 0.75f), 1.5f);
                Sweep(Mark.Arc, At(e.To), Vector3.Right, r * 1.1f, 0.1f, 1, 0.3f, new Color(1.5f, 1.2f, 0.8f));
                break;
            case SkillKind.Bone: Cloud(from + Vector3.Up, 4, 0.5f, new Color(0.6f, 1.6f, 0.7f, 0.8f)); Burst("star", from + Vector3.Up, 12, 0.9f, 2.2f, 0.7f, new Color(0.7f, 1.7f, 0.8f)); break;
            case SkillKind.Sweep:
            {
                // The scythe goes once around the front
                float middle = Mathf.Atan2(way.Z, way.X);
                for (int k = 0; k < 9; k++)
                {
                    float a = middle + (k - 4) * 0.37f;
                    var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    Stay("cut", from + dir * far * 0.66f + Vector3.Up * 0.5f, 3.4f, 0.2f, Once, Violet, OnScreen(Aside(dir)) + Mathf.Pi, 0, k * 0.022f);
                    if (k % 2 == 0) Cloud(from + dir * far * 0.6f, 2.4f, 0.4f, new Color(0.4f, 0.2f, 0.7f, 0.6f), k * 0.022f);
                }
                Sweep(Mark.Arc, ground, way, far, 0.55f, 1, 0.3f, Violet, 0);
                break;
            }
            case SkillKind.Deadline:
                if (Sim.Get(pet.Id) != null && Flat(e.To).DistanceTo(Flat(e.From)) > r) { Stay("star", at + Vector3.Up * 2, 1.1f, 0.4f, 0, Safe); break; }
                Stay("cut", at + Vector3.Up * 0.6f, 3, 0.22f, Once, Violet, 0.8f);
                Stay("cut", at + Vector3.Up * 0.6f, 3, 0.22f, Once, Violet, 2.3f, 0, 0.07f);
                Cloud(at, 2.6f, 0.45f, new Color(0.45f, 0.2f, 0.8f, 0.9f));
                Fling("clock", at + Vector3.Up * 1.5f, 1, 1.1f, 1.5f, 0.6f, 0, Colors.White, 1.5f, 0);
                break;
            case SkillKind.Souls: Cloud(at, 2.2f, 0.6f, new Color(0.65f, 0.7f, 1.5f, 0.9f)); Burst("fire_blue", at, 5, 0.7f, 1, 0.55f, new Color(1.1f, 0.95f, 1.5f), 0); break;
            case SkillKind.Exam:
                Cloud(at, r * 2.2f, 0.7f, new Color(1.0f, 0.75f, 1.7f, 0.95f));
                Cloud(at, r * 1.3f, 0.4f, new Color(1.7f, 1.6f, 1.8f, 0.9f));
                for (int k = 0; k < 3; k++) Sweep(Mark.Arc, At(e.To), Vector3.Right, r, 0.1f, 1, 0.4f, new Color(1.8f, 1.2f, 1.9f), -1, k * 0.08f);
                Burst("paper", at, 18, 1.1f, r * 0.9f, 0.9f, Colors.White, 0.8f);
                break;
            case SkillKind.Breath:
            {
                float half = Mathf.Acos(cos) * 0.8f, middle = Mathf.Atan2(way.Z, way.X);
                for (int k = 0; k < 14; k++)
                {
                    float a = middle + (k % 5 - 2) / 2f * half;
                    Vector3 mouth = Muzzle(pet);
                    _live.Add(new Shot { From = mouth, To = ground + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * far * (0.55f + k % 3 * 0.2f) + Vector3.Up * 0.4f, Age = -k * 0.025f, Life = 0.32f, Size = 1.2f + k % 3 * 0.35f, Color = Colors.White, Pic = "fire", Frame = Loop });
                }
                Cloud(from + way * 2, 4.5f, 0.5f, Flame with { A = 0.8f });
                break;
            }
            case SkillKind.Feathers: Blast(at, r * 2, 0); Burst("plume", at, 5, 0.8f, 1.5f, 0.5f, Colors.White, 1.5f); break;
            case SkillKind.Updraft:
                for (int k = 0; k < 3; k++) Sweep(Mark.Arc, ground, Vector3.Right, r * 1.1f, 0.1f, 1, 0.4f, new Color(1.4f, 1.6f, 1.7f), -1, k * 0.08f);
                Cloud(from, r * 2, 0.6f, Dust);
                Burst("plume", from + Vector3.Up, 10, 0.9f, r, 0.7f, Colors.White, 1.2f);
                break;
            case SkillKind.Egg:
                Cloud(from, 8, 0.7f, Flame);
                Cloud(from, 5, 0.5f, new Color(1.8f, 1.5f, 0.8f, 0.95f), 0.05f);
                Burst("plume", from + Vector3.Up, 16, 1.2f, 4, 0.9f, Colors.White, 1.2f);
                for (int k = 0; k < 7; k++) Stay("fire", from + new Vector3((k - 3) * 0.55f, 0, 0), 1.7f - Mathf.Abs(k - 3) * 0.2f, 0.7f, Loop, Colors.White, 0, 3.2f - Mathf.Abs(k - 3) * 0.5f, k % 2 * 0.08f);
                break;
            case SkillKind.Arms: Rift(at, 1.4f, 6); break;
            case SkillKind.Call: Rift(at, 2.4f, 10); break;
            case SkillKind.Ring: for (int k = 0; k < s.Count; k++) Rift(Around(at, r, k, s.Count), 0.9f, 3); break;
            case SkillKind.Ink: Cloud(at, r * 2.2f, 0.6f, new Color(0.15f, 0.08f, 0.3f, 0.95f)); Burst("ink", at, 12, 1.3f, r * 0.8f, 0.55f, new Color(0.4f, 0.3f, 0.65f), 0.4f); break;
        }
    }

    /// <summary>Shreds of the void that fly around when an arm comes out of a gate, strikes or is cut off.</summary>
    private void Rift(Vector3 at, float far, int n)
    {
        Cloud(at, far * 1.6f, 0.4f, new Color(0.26f, 0.11f, 0.52f, 0.85f));
        Cloud(at, far * 0.8f, 0.28f, new Color(0.95f, 0.6f, 1.7f, 0.8f), 0.03f);
        Burst("ink", at, n, 0.6f, far, 0.45f, new Color(0.5f, 0.3f, 0.95f), 0.4f);
        Burst("star", at, n / 2 + 1, 0.55f, far * 0.75f, 0.5f, Violet);
    }

    /// <summary>One of those who help is gone.</summary>
    private void HelperGone(SimEvent e)
    {
        Vector3 at = At(e.To) + Vector3.Up * 0.5f;
        switch (e.Def.Id)
        {
            case "pet_bubble": Stay("bubble", at + Vector3.Up * 0.5f, 2.4f, 0.2f, 2, Colors.White); Burst("drop", at + Vector3.Up * 0.5f, 9, 0.8f, 1.5f, 0.45f, Colors.White, 0); break;
            case "pet_ghost": Cloud(at, 1.6f, 0.45f, new Color(0.7f, 0.75f, 1.5f, 0.8f)); Stay("fire_blue", at + Vector3.Up * 0.5f, 0.9f, 0.7f, Loop, new Color(1.1f, 0.95f, 1.5f), Mathf.Pi / 2, 1.8f); break;
            default: Rift(at, e.Def.Id == "pet_big_arm" ? 2.4f : 1.2f, e.Def.Id == "pet_big_arm" ? 10 : 5); break;
        }
    }
}
