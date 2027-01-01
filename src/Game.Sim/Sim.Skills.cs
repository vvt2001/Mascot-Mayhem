using System;
using System.Collections.Generic;

namespace Game.Sim;

public enum SkillKind : byte { Wave, Bubbles, Whirlpool, Pop, Fetch, Bark, Dig, Bone, Sweep, Deadline, Souls, Exam, Breath, Feathers, Updraft, Egg, Arms, Ink, Ring, Call }

/// <summary>What only this giant can do. Which of the numbers count depends on the kind.</summary>
public sealed class SkillDef
{
    public int Index;
    /// <summary>Tip: what it does. Counter: what helps against it.</summary>
    public string Id = "", Name = "", Tip = "", Counter = "";
    public SkillKind Kind;
    /// <summary>Only once, when the giant is weak.</summary>
    public bool Last;
    /// <summary>Ticks. Warn: from the first sign on the ground to the blow. Lasts: what comes after it. Stun: how long somebody sees stars.</summary>
    public int Warn, Lasts, Stun;
    public int Count, Percent;
    /// <summary>Damage: at once, or every second if it burns or squeezes. For the bone: what makes the giant drop it.</summary>
    public Fix Damage;
    /// <summary>Radius is half the width of a lane. Inner: of the bright circles, or how far one can still shoot. Shove: cells it moves a unit in all. Cos: of half the angle of a fan.</summary>
    public Fix Length, Radius, Inner, Shove, Cos;
    /// <summary>Who helps the giant, or what it turns into (-1: nobody).</summary>
    public int Unit = -1;

    /// <summary>After the blow the giant is busy with it for so many ticks.</summary>
    public int Busy => Kind switch
    {
        SkillKind.Fetch => 2 * Lasts,   // there and back
        SkillKind.Wave or SkillKind.Dig or SkillKind.Bone or SkillKind.Egg or SkillKind.Call => Lasts,
        SkillKind.Breath => 12,
        _ => 0,
    };
}

public enum OmenShape : byte { Disc, Lane, Fan, Ring }

/// <summary>A place on the ground where a skill is about to strike (Warn ticks from now), or where it lasts (for Left more ticks).</summary>
public struct Omen
{
    /// <summary>The giant, its kind, and which of its skills this is.</summary>
    public int Pet, Kind, Skill;
    public OmenShape Shape;
    /// <summary>A bright circle: here one is safe from the rest.</summary>
    public bool Safe;
    /// <summary>Whole: the full time of the warning. Target: the unit that is marked, or how many arms stand in a ring.</summary>
    public int Warn, Whole, Left, Target;
    /// <summary>Way: where lanes and fans point to, one cell long.</summary>
    public FixVec2 At, Way;
    /// <summary>Lanes are twice Radius wide and Length long, fans reach as far as Length.</summary>
    public Fix Radius, Length, Cos;

    public readonly bool Covers(FixVec2 p)
    {
        FixVec2 d = p - At;
        switch (Shape)
        {
            case OmenShape.Lane:
                Fix along = d.X * Way.X + d.Y * Way.Y, aside = Fix.Abs(d.X * Way.Y - d.Y * Way.X);
                return along >= Fix.Zero && along <= Length && aside <= Radius;
            case OmenShape.Fan:
                Fix far = d.Length;
                return far <= Length && d.X * Way.X + d.Y * Way.Y >= Cos * far;
            default: return d.LengthSquared <= Radius * Radius;
        }
    }
}

/// <summary>Where a unit fell in the fight with this giant.</summary>
public struct Grave { public int Pet; public FixVec2 At; }

// Every giant has four skills of its own. One comes about every nine seconds, always with a sign on the ground first, and they only hurt the sides that fight it.
// The fourth is kept for the end of the fight and comes once.
public sealed partial class Sim
{
    public readonly List<Omen> Omens = [];
    public readonly List<Grave> Graves = [];
    private readonly List<Entity> _foes = [];
    /// <summary>What a whirlpool adds to the way of each unit in this tick.</summary>
    private readonly FixVec2[] _drift = new FixVec2[MaxEntities];

    private static readonly Fix SkillReach = Fix.FromInt(9);
    private const int DigWarn = 24, ShoveTicks = 12, Fallen = 6;
    /// <summary>Under the ground a dog is quick.</summary>
    private static readonly Fix DigSpeed = Fix.FromMilli(400);

    /// <summary>Twelve ways out from a middle, as on a clock.</summary>
    private static readonly (int X, int Y)[] Spokes = [(1000, 0), (866, 500), (500, 866), (0, 1000), (-500, 866), (-866, 500), (-1000, 0), (-866, -500), (-500, -866), (0, -1000), (500, -866), (866, -500)];
    internal static FixVec2 Spoke(int i, Fix far) => new(Fix.FromMilli(Spokes[i % 12].X) * far, Fix.FromMilli(Spokes[i % 12].Y) * far);

    /// <summary>The kind of a pet in whatever shape it is, or -1 for those who only help one.</summary>
    public int KindOf(Entity pet) => !pet.Def.IsPet || pet.Mother != 0 ? -1 : Array.FindIndex(Rules.Kinds, p => p.Unit == (pet.Def.FormOf >= 0 ? pet.Def.FormOf : pet.Def.Index));

    public SkillDef SkillOf(in Omen o) => Rules.Kinds[o.Kind].Skills[o.Skill];

    /// <summary>The skill this giant is busy with, sign and all.</summary>
    public SkillDef? Performs(Entity pet) => pet.Skill > 0 && KindOf(pet) is >= 0 and var kind ? Rules.Kinds[kind].Skills[pet.Skill - 1] : null;

    /// <summary>Skills touch this unit: it is on a side the giant is angry with, and out in the open.</summary>
    public bool Suffers(Entity pet, Entity t) =>
        t.Alive && t.Owner >= 0 && t.IsUnit && Fights(t.Owner, pet) && !t.Inside && t.Container == 0 && t.Stasis == 0 && !t.Def.IsLaunched && !t.Def.IsMine;

    /// <summary>Would this one hurt or catch the unit if it stood there? For signs that are still a warning, and for what lasts.</summary>
    public bool Threatens(in Omen o, Entity e, FixVec2 at)
    {
        if (o.Safe || Get(o.Pet) is not { } pet || !Suffers(pet, e)) return false;
        SkillDef s = SkillOf(o);
        return s.Kind switch
        {
            SkillKind.Souls or SkillKind.Ring or SkillKind.Call or SkillKind.Ink => false,
            SkillKind.Whirlpool => !e.Def.Flying && o.Covers(at),
            SkillKind.Deadline => o.Target == e.Id && (at - pet.Pos).LengthSquared <= o.Radius * o.Radius,
            SkillKind.Exam => o.Covers(at) && !Bright(o.Pet, at),
            _ => o.Covers(at),
        };
    }

    private bool Bright(int pet, FixVec2 at)
    {
        foreach (Omen o in Omens) if (o.Safe && o.Pet == pet && o.Covers(at)) return true;
        return false;
    }

    // ---- What a giant does ----

    private void UpdateSkills()
    {
        bool any = false;
        foreach (Camp c in Camps)
        {
            if (Rules.Kinds[c.Kind].Skills.Length == 0 || Get(c.Pet) is not { } pet) continue;
            any = true;
            Act(pet, c.Kind);
        }
        if (!any) return;
        UpdateOmens();
        UpdateHelpers();
    }

    private void Act(Entity pet, int kind)
    {
        SkillDef[] skills = Rules.Kinds[kind].Skills;
        if (pet.Bare > 0) pet.Bare--;
        if (pet.Shaped > 0 && --pet.Shaped == 0) Unshape(pet, kind);
        if (pet.Stun > 0) { pet.Stun--; return; }
        if (pet.SkillNext > 0) pet.SkillNext--;
        if (pet.Skill > 0) { Perform(pet, kind); return; }
        if (pet.Anger == 0 || pet.Order.Type == OrderType.Move) { pet.SkillNext = Rules.SkillFirst; return; }
        int last = Array.FindIndex(skills, s => s.Last && s.Kind != SkillKind.Egg);
        if (last >= 0 && !pet.LastDone && pet.Hp < Percent(pet.Def.MaxHp, Rules.LastAt)) { if (Announce(pet, kind, last)) pet.LastDone = true; return; }
        if (pet.SkillNext > 0) return;
        // One of the others, by chance, but never the same twice in a row.
        int first = Rng.Next(skills.Length);
        for (int i = 0; i < skills.Length; i++)
        {
            int k = (first + i) % skills.Length;
            if (!skills[k].Last && k + 1 != pet.SkillBefore && Announce(pet, kind, k)) { pet.SkillBefore = k + 1; return; }
        }
        pet.SkillNext = TicksPerSecond;
    }

    /// <summary>Puts the signs on the ground. False when there is nobody to use it on. Public for tests and tools.</summary>
    public bool Announce(Entity pet, int kind, int index)
    {
        SkillDef s = Rules.Kinds[kind].Skills[index];
        Entity? foe = Get(pet.Target) is { } t && Suits(pet, t) ? t : Nearest(pet);
        if (foe == null || Foes(pet, SkillReach).Count == 0) return false;
        pet.Aim = Toward(pet.Pos, foe.Pos);
        pet.From = pet.Pos;
        FixVec2 to = pet.Pos;
        switch (s.Kind)
        {
            case SkillKind.Wave:
            case SkillKind.Fetch:
                Sign(OmenShape.Lane, pet.Pos, s.Warn, s.Lasts).Length = Clear(pet.Pos, pet.Aim, s.Length);
                to = pet.Pos + pet.Aim * s.Length;
                break;
            case SkillKind.Bark:
            case SkillKind.Sweep:
            case SkillKind.Breath:
                Sign(OmenShape.Fan, pet.Pos, s.Warn, s.Kind == SkillKind.Breath ? s.Lasts : 0).Length = s.Length;
                to = pet.Pos + pet.Aim * s.Length;
                break;
            case SkillKind.Bubbles:
            case SkillKind.Arms:
                for (int i = 0; i < s.Count && _foes.Count > 0; i++) Sign(OmenShape.Disc, Draw().Pos, s.Warn, 0);
                break;
            case SkillKind.Whirlpool:
            case SkillKind.Ink:
                Sign(OmenShape.Disc, to = Crowd(pet, s.Radius), s.Warn, s.Lasts);
                break;
            case SkillKind.Pop:
            case SkillKind.Updraft:
                Sign(OmenShape.Disc, pet.Pos, s.Warn, 0);
                break;
            case SkillKind.Ring:
                Sign(OmenShape.Ring, pet.Pos, s.Warn, s.Lasts);
                break;
            case SkillKind.Feathers:
                Entity[] around = [.. _foes];
                for (int i = 0; i < s.Count; i++)
                {
                    // One for each of them, and what is left over comes down in between.
                    Entity below = _foes.Count > 0 ? Draw() : around[Rng.Next(around.Length)];
                    Sign(OmenShape.Disc, i < around.Length ? below.Pos : Clamp(below.Pos + Spoke(Rng.Next(12), Fix.FromInt(2))), s.Warn + 4 * i, 0);
                }
                break;
            case SkillKind.Deadline:
                for (int i = 0; i < s.Count && _foes.Count > 0; i++)
                {
                    Entity dear = _foes[0];
                    foreach (Entity e in _foes) if (e.Def.Cost + e.Def.Gas > dear.Def.Cost + dear.Def.Gas) dear = e;
                    _foes.Remove(dear);
                    Sign(OmenShape.Disc, dear.Pos, s.Lasts, 0).Target = dear.Id;
                }
                break;
            case SkillKind.Souls:
                bool any = false;
                foreach (Grave g in Graves) if (g.Pet == pet.Id) { Sign(OmenShape.Disc, g.At, s.Warn, 0); any = true; }
                if (!any) return false;
                Graves.RemoveAll(g => g.Pet == pet.Id);
                break;
            case SkillKind.Exam:
                Sign(OmenShape.Disc, pet.Pos, s.Warn, 0);
                for (int i = 0, k = Rng.Next(12), n = 0; i < 12 && n < s.Count; i++)
                {
                    // On opposite sides, and where one can stand.
                    FixVec2 at = pet.Pos + Spoke(k + (n == 0 ? i : 6 + i), Fix.FromMilli(3700));
                    if (Occupancy[CellOf(at)] != 0) continue;
                    ref Omen bright = ref Sign(OmenShape.Disc, at, s.Warn, 0);
                    bright.Safe = true;
                    bright.Radius = s.Inner;
                    n++;
                }
                break;
            case SkillKind.Call:
                for (int i = 0; i < s.Count; i++)
                {
                    ref Omen spot = ref Sign(OmenShape.Disc, OpenAt(pet.Pos + Spoke(1 + i * 12 / s.Count, s.Radius)), s.Warn, 0);
                    spot.Radius = Fix.One;
                }
                break;
        }
        pet.Skill = index + 1;
        pet.SkillTime = 0;
        pet.SkillNext = Rules.SkillEvery;
        pet.Windup = 0;
        pet.Mark = pet.Hp;
        TellSkill(SimEventType.SkillNear, pet, kind, index, to);
        return true;

        ref Omen Sign(OmenShape shape, FixVec2 at, int warn, int left)
        {
            Omens.Add(new Omen { Pet = pet.Id, Kind = kind, Skill = index, Shape = shape, Warn = warn, Whole = warn, Left = left, At = at, Way = pet.Aim, Radius = s.Radius, Cos = s.Cos });
            return ref System.Runtime.InteropServices.CollectionsMarshal.AsSpan(Omens)[Omens.Count - 1];
        }
        Entity Draw()
        {
            int i = Rng.Next(_foes.Count);
            Entity e = _foes[i];
            _foes.RemoveAt(i);
            return e;
        }
    }

    private void TellSkill(SimEventType type, Entity pet, int kind, int index, FixVec2 to) =>
        Events.Add(new SimEvent { Type = type, Entity = pet.Id, Owner = Wild, Def = pet.Def, What = kind, Target = index, From = pet.Pos, To = to });

    /// <summary>One more tick of what it is doing.</summary>
    private void Perform(Entity pet, int kind)
    {
        int index = pet.Skill - 1;
        SkillDef s = Rules.Kinds[kind].Skills[index];
        int t = ++pet.SkillTime - s.Warn;   // below zero it is still a warning
        bool done = t >= Math.Max(0, s.Busy - 1);
        if (t >= 0)
            switch (s.Kind)
            {
                case SkillKind.Pop: pet.Bare = s.Lasts; break;
                case SkillKind.Updraft: Shape(pet, s.Unit, s.Lasts); break;
                case SkillKind.Fetch:
                    Fix step = s.Length / Fix.FromInt(s.Lasts);
                    FixVec2 next = t < s.Lasts ? pet.Pos + pet.Aim * step : FixVec2.MoveToward(pet.Pos, pet.From, step);
                    if (Occupancy[CellOf(next)] == 0) pet.Pos = next;
                    break;
                case SkillKind.Dig:
                    pet.Stasis = 2;   // nothing reaches it down there
                    if (t < s.Lasts - DigWarn) { pet.From = Within(pet, Crowd(pet, s.Radius)); pet.Pos = FixVec2.MoveToward(pet.Pos, pet.From, DigSpeed); }
                    if (t == s.Lasts - DigWarn)
                    {
                        pet.From = OpenAt(pet.From);
                        Omens.Add(new Omen { Pet = pet.Id, Kind = kind, Skill = index, Warn = DigWarn, Whole = DigWarn, At = pet.From, Radius = s.Radius });
                    }
                    if (t >= s.Lasts - DigWarn) pet.Pos = FixVec2.MoveToward(pet.Pos, pet.From, DigSpeed + DigSpeed);
                    if (!done) break;
                    pet.Pos = pet.From;
                    pet.Stasis = 0;
                    break;
                case SkillKind.Bone:
                    if (t == 0) pet.Mark = pet.Hp;
                    if (pet.Mark - pet.Hp >= s.Damage) { TellSkill(SimEventType.SkillOver, pet, kind, index, pet.Pos); done = true; }
                    else if (done) { pet.Hp = Fix.Min(pet.Def.MaxHp, pet.Hp + Percent(pet.Def.MaxHp, s.Percent)); TellSkill(SimEventType.SkillHit, pet, kind, index, pet.Pos); }
                    break;
                case SkillKind.Egg:
                    if (!done) break;
                    Unshape(pet, kind);
                    pet.Hp = Percent(pet.Def.MaxHp, s.Percent);
                    TellSkill(SimEventType.SkillHit, pet, kind, index, pet.Pos);
                    break;
                case SkillKind.Call:
                    pet.Stasis = 2;
                    bool alone = t > 0 && Helpers(pet, s.Unit) == 0;
                    if (alone) { pet.Stun = s.Stun; TellSkill(SimEventType.SkillOver, pet, kind, index, pet.Pos); done = true; }
                    if (!done) break;
                    pet.Stasis = 0;
                    SendAway(pet, s.Unit);
                    break;
            }
        if (!done) return;
        pet.Skill = pet.SkillTime = 0;
        pet.SkillNext = Math.Max(pet.SkillNext, 2 * TicksPerSecond);   // time to breathe after a long one
    }

    private void Shape(Entity pet, int def, int ticks)
    {
        pet.Def = Data.Entities[def];
        pet.Shaped = ticks;
    }

    private void Unshape(Entity pet, int kind)
    {
        pet.Def = Data.Entities[Rules.Kinds[kind].Unit];
        pet.Shaped = 0;
        pet.Pos = OpenAt(pet.Pos);
    }

    /// <summary>Kotori does not fall the first time: an egg is left. False if there is no more of that.</summary>
    private bool TurnsToEgg(Entity pet)
    {
        int kind = KindOf(pet), index = kind < 0 ? -1 : Array.FindIndex(Rules.Kinds[kind].Skills, s => s.Kind == SkillKind.Egg);
        if (index < 0 || pet.LastDone) return false;
        SkillDef egg = Rules.Kinds[kind].Skills[index];
        Unshape(pet, kind);
        pet.Def = Data.Entities[egg.Unit];
        pet.Hp = pet.Def.MaxHp;
        pet.LastDone = true;
        pet.Skill = index + 1;
        pet.SkillTime = pet.Windup = pet.Bare = pet.Stun = 0;
        pet.SkillNext = Rules.SkillEvery;
        TellSkill(SimEventType.SkillNear, pet, kind, index, pet.Pos);
        return true;
    }

    /// <summary>The fight is over: no more signs, nobody who helps, and the next fight starts from the beginning.</summary>
    private void Forget(Entity pet)
    {
        int kind = KindOf(pet);
        if (kind < 0 || Rules.Kinds[kind].Skills.Length == 0) return;
        if (pet.Def.FormOf >= 0) Unshape(pet, kind);
        pet.Skill = pet.SkillTime = pet.SkillBefore = pet.Bare = pet.Stun = pet.Stasis = 0;
        pet.SkillNext = Rules.SkillFirst;
        pet.LastDone = false;
        Omens.RemoveAll(o => o.Pet == pet.Id);
        Graves.RemoveAll(g => g.Pet == pet.Id);
        SendAway(pet, -1);
    }

    // ---- Signs on the ground ----

    private void UpdateOmens()
    {
        for (int i = 0; i < Omens.Count; i++)
        {
            Omen o = Omens[i];
            if (Get(o.Pet) is not { } pet) continue;
            if (o.Warn > 0) { if (--o.Warn == 0 && !o.Safe) Strike(ref o, pet); }
            else if (o.Left > 0) { o.Left--; Go(ref o, pet); }
            Omens[i] = o;
        }
        Omens.RemoveAll(o => o.Warn == 0 && o.Left == 0);
    }

    /// <summary>The warning is over.</summary>
    private void Strike(ref Omen o, Entity pet)
    {
        SkillDef s = SkillOf(o);
        FixVec2 to = o.Target != 0 && Get(o.Target) is { } marked ? marked.Pos : o.Shape is OmenShape.Lane or OmenShape.Fan ? o.At + o.Way * o.Length : o.At;
        TellSkill(SimEventType.SkillHit, pet, o.Kind, o.Skill, to);
        switch (s.Kind)
        {
            case SkillKind.Bubbles:
            case SkillKind.Arms:
                Entity? caught = null;
                foreach (Entity e in Foes(pet, null))
                    if (e.Held == 0 && !e.Burrowed && o.Covers(e.Pos) && (caught == null || (e.Pos - o.At).LengthSquared < (caught.Pos - o.At).LengthSquared)) caught = e;
                if (caught == null) break;
                Entity grip = Help(pet, s, caught.Pos);
                grip.Holds = caught.Id;
                caught.Held = grip.Id;
                caught.Windup = caught.Shoved = 0;
                Hold(grip, caught, s);
                break;
            case SkillKind.Souls:
            case SkillKind.Call:
                Help(pet, s, o.At);
                break;
            case SkillKind.Ring:
                for (int i = 0; i < s.Count; i++)
                {
                    FixVec2 at = o.At + Spoke(i * 12 / s.Count, o.Radius);
                    if (Clamp(at) is var inside && (inside.X != at.X || inside.Y != at.Y) || Occupancy[CellOf(at)] != 0) continue;
                    Help(pet, s, at);
                    o.Target++;
                }
                break;
            case SkillKind.Bark:
                foreach (Entity e in Foes(pet, null)) if (o.Covers(e.Pos)) Shove(e, Toward(pet.Pos, e.Pos) * SpeedOf(e, StatsOf(e)), s.Lasts, true);
                break;
            case SkillKind.Updraft:
                foreach (Entity e in Foes(pet, null)) if (o.Covers(e.Pos)) Shove(e, Toward(pet.Pos, e.Pos) * (s.Shove / Fix.FromInt(ShoveTicks)), ShoveTicks, false);
                break;
            case SkillKind.Deadline:
                if (Get(o.Target) is { } dear && Suffers(pet, dear) && (dear.Pos - pet.Pos).LengthSquared <= o.Radius * o.Radius) Burn(dear, Percent(dear.Hp, s.Percent), Wild);
                break;
            case SkillKind.Pop:
            case SkillKind.Sweep:
            case SkillKind.Feathers:
            case SkillKind.Dig:
            case SkillKind.Exam:
                foreach (Entity e in Foes(pet, null)) if (o.Covers(e.Pos) && (s.Kind != SkillKind.Exam || !Bright(o.Pet, e.Pos))) Blow(e, s.Damage);
                break;
        }
    }

    /// <summary>One more tick of something that lasts.</summary>
    private void Go(ref Omen o, Entity pet)
    {
        SkillDef s = SkillOf(o);
        switch (s.Kind)
        {
            case SkillKind.Wave:
            case SkillKind.Fetch:
                // Whoever the front passes in this tick
                Fix step = s.Length / Fix.FromInt(s.Lasts), to = step * Fix.FromInt(s.Lasts - o.Left), from = o.Left == s.Lasts - 1 ? -Fix.One : to - step;
                foreach (Entity e in Foes(pet, null))
                {
                    FixVec2 d = e.Pos - o.At;
                    Fix along = d.X * o.Way.X + d.Y * o.Way.Y;
                    if (along <= from || along > to || along > o.Length || Fix.Abs(d.X * o.Way.Y - d.Y * o.Way.X) > o.Radius || e.Shoved > 0) continue;
                    Blow(e, s.Damage);
                    if (s.Kind == SkillKind.Wave) Shove(e, o.Way * (s.Shove / Fix.FromInt(ShoveTicks)), ShoveTicks, false);
                    else { e.Stun = Math.Max(e.Stun, s.Stun); e.Windup = 0; }
                }
                break;
            case SkillKind.Whirlpool:
                Fix pull = s.Shove / Fix.FromInt(s.Lasts);
                foreach (Entity e in Foes(pet, null))
                {
                    if (!o.Covers(e.Pos)) continue;
                    if (o.Left == 0) { if (!e.Def.Flying) Blow(e, s.Damage); }
                    else if (!e.Def.Flying && Loose(e)) _drift[e.Slot] = FixVec2.MoveToward(e.Pos, o.At, pull) - e.Pos;
                }
                if (o.Left == 0) TellSkill(SimEventType.SkillOver, pet, o.Kind, o.Skill, o.At);
                break;
            case SkillKind.Breath:
                foreach (Entity e in Foes(pet, null)) if (o.Covers(e.Pos)) Burn(e, s.Damage / Fix.FromInt(TicksPerSecond), Wild);
                break;
            case SkillKind.Ring:
                // One gap is enough
                if (o.Left > 0 && Helpers(pet, s.Unit) >= o.Target) break;
                o.Left = 0;
                SendAway(pet, s.Unit);
                break;
        }
    }

    private void Blow(Entity e, Fix damage) => Strike(e, damage, DamageType.Normal, 1, Fix.One, Wild);

    /// <summary>Can be moved by something else than its own feet.</summary>
    private static bool Loose(Entity e) => e.Def.SpeedPerTick != Fix.Zero && !e.Burrowed && !e.Forming && e.MorphTo == 0 && e.Shift == 0 && e.Held == 0;

    private static void Shove(Entity e, FixVec2 step, int ticks, bool afraid)
    {
        if (!Loose(e)) return;
        (e.Shoved, e.ShoveStep, e.Afraid, e.Windup) = (ticks, step, afraid, 0);
    }

    /// <summary>Without its bubble it feels every blow more.</summary>
    private Fix Tender(Entity pet, Fix damage) =>
        pet.Bare > 0 && KindOf(pet) is >= 0 and var kind ? damage + Percent(damage, Array.Find(Rules.Kinds[kind].Skills, s => s.Kind == SkillKind.Pop)!.Percent) : damage;

    /// <summary>In a cloud of ink nobody shoots far. Null outside.</summary>
    public Fix? Inked(Entity e)
    {
        foreach (Omen o in Omens) if (o.Warn == 0 && SkillOf(o) is { Kind: SkillKind.Ink } s && o.Covers(e.Pos) && Get(o.Pet) is { } pet && Suffers(pet, e)) return s.Inner;
        return null;
    }

    /// <summary>A ring of arms lets nobody out who walks.</summary>
    private FixVec2 Fenced(Entity e, FixVec2 to)
    {
        foreach (Omen o in Omens)
        {
            if (o.Shape != OmenShape.Ring || o.Warn > 0 || Get(o.Pet) is not { } pet || !Suffers(pet, e)) continue;
            Fix edge = o.Radius - Half - e.Def.Radius, far = (to - o.At).Length;
            if (far <= edge || (e.Pos - o.At).Length > edge + Fix.FromMilli(100)) continue;
            FixVec2 at = o.At + (to - o.At) * (edge / far);
            to = Occupancy[CellOf(at)] == 0 ? at : e.Pos;
        }
        return to;
    }

    // ---- Those who help it ----

    private Entity Help(Entity pet, SkillDef s, FixVec2 at)
    {
        Entity e = s.Kind is SkillKind.Bubbles or SkillKind.Arms or SkillKind.Ring ? Create(Data.Entities[s.Unit], Wild, at) : SpawnNear(Data.Entities[s.Unit], Wild, at);
        e.Mother = pet.Id;
        e.Grudge = pet.Grudge;
        e.Anger = Rules.Calm;
        e.Life = s.Lasts;
        e.Way = s.Kind == SkillKind.Souls ? pet.Way : e.Pos;
        Events.Add(new SimEvent { Type = SimEventType.Spawn, Entity = e.Id, Owner = Wild, Def = e.Def, From = e.Pos, To = e.Pos });
        return e;
    }

    /// <summary>How many of them there are. Those who hold somebody count only by themselves.</summary>
    private int Helpers(Entity pet, int def)
    {
        int n = 0;
        for (int i = 0; i < SlotCount; i++) if (Entities[i] is { Alive: true, Def.IsPet: true, Holds: 0 } e && e.Mother == pet.Id && e.Def.Index == def) n++;
        return n;
    }

    /// <summary>All of them (def -1), or all of one kind who hold nobody.</summary>
    private void SendAway(Entity pet, int def)
    {
        for (int i = 0; i < SlotCount; i++)
            if (Entities[i] is { Alive: true, Def.IsPet: true } e && e.Mother == pet.Id && (def < 0 || e.Def.Index == def && e.Holds == 0)) Leave(e);
    }

    private void Leave(Entity helper)
    {
        if (Get(helper.Holds) is { } held && held.Held == helper.Id) held.Held = held.Stasis = held.Stun = 0;
        Remove(helper);
    }

    private void UpdateHelpers()
    {
        for (int i = 0; i < SlotCount; i++)
        {
            if (Entities[i] is not { Alive: true, Def.IsPet: true, Mother: not 0 } e) continue;
            if (Get(e.Mother) is not { } pet || --e.Life <= 0) { Leave(e); continue; }
            e.Grudge = pet.Grudge;
            e.Anger = Rules.Calm;
            if (e.Holds == 0) continue;
            if (Get(e.Holds) is not { Container: 0 } held || held.Held != e.Id) { Leave(e); continue; }
            SkillDef s = Rules.Kinds[KindOf(pet)].Skills[Array.FindIndex(Rules.Kinds[KindOf(pet)].Skills, k => k.Unit == e.Def.Index)];
            Hold(e, held, s);
            if (s.Kind == SkillKind.Arms) Burn(held, s.Damage / Fix.FromInt(TicksPerSecond), Wild);
        }
    }

    /// <summary>In a bubble nothing can hurt it, in the grip of an arm it only cannot do anything.</summary>
    private static void Hold(Entity helper, Entity held, SkillDef s)
    {
        helper.Pos = held.Pos;
        if (s.Kind == SkillKind.Bubbles) held.Stasis = Math.Max(held.Stasis, 2);
        else held.Stun = Math.Max(held.Stun, 2);
    }

    /// <summary>Remembers where a unit fell, for the pet that brings them back.</summary>
    private void Bury(Entity e)
    {
        if (!e.IsUnit || e.Phantom || e.Def.IsMine || e.Def.IsLaunched) return;
        foreach (Camp c in Camps)
        {
            if (Get(c.Pet) is not { } pet || !Fights(e.Owner, pet) || (e.Pos - pet.Pos).LengthSquared > Fix.FromInt(196) || !Array.Exists(Rules.Kinds[c.Kind].Skills, s => s.Kind == SkillKind.Souls)) continue;
            Graves.Add(new Grave { Pet = pet.Id, At = OpenAt(e.Pos) });
            if (Graves.FindAll(g => g.Pet == pet.Id).Count > Fallen) Graves.RemoveAt(Graves.FindIndex(g => g.Pet == pet.Id));
        }
    }

    // ---- Where ----

    /// <summary>Everybody it is angry with, or only those within reach. The same list every time.</summary>
    private List<Entity> Foes(Entity pet, Fix? reach)
    {
        _foes.Clear();
        for (int i = 0; i < SlotCount; i++)
            if (Suffers(pet, Entities[i]) && (reach is not { } far || (Entities[i].Pos - pet.Pos).LengthSquared <= far * far)) _foes.Add(Entities[i]);
        return _foes;
    }

    /// <summary>The unit with most others around it.</summary>
    private FixVec2 Crowd(Entity pet, Fix radius)
    {
        int most = 0;
        FixVec2 at = pet.Way;
        foreach (Entity e in Foes(pet, SkillReach + Three))
        {
            int n = 0;
            foreach (Entity o in _foes) if ((o.Pos - e.Pos).LengthSquared <= radius * radius) n++;
            if (n > most) { most = n; at = e.Pos; }
        }
        return at;
    }

    /// <summary>As close to a place as its leash allows.</summary>
    private FixVec2 Within(Entity pet, FixVec2 p)
    {
        FixVec2 d = p - pet.Way;
        Fix far = d.Length, most = Rules.Leash - Half;
        return far <= most ? p : pet.Way + d * (most / far);
    }

    private FixVec2 OpenAt(FixVec2 p)
    {
        p = Clamp(p);
        int cell = CellOf(p), open = NearestOpenCell(cell);
        return open == cell ? p : CellCenter(open % N, open / N);
    }

    private static FixVec2 Toward(FixVec2 from, FixVec2 to)
    {
        FixVec2 d = to - from;
        Fix far = d.Length;
        return far < Fix.FromMilli(10) ? new FixVec2(Fix.One, Fix.Zero) : new FixVec2(d.X / far, d.Y / far);
    }

    /// <summary>How far a straight way goes on before the first wall.</summary>
    private Fix Clear(FixVec2 from, FixVec2 way, Fix length)
    {
        Fix step = Fix.FromMilli(250), far = step;
        for (; far < length; far += step) if (Occupancy[CellOf(from + way * far)] != 0) return far - step;
        return length;
    }

    private void HashSkills(ref StateHash h)
    {
        foreach (Omen o in Omens) { h.Add(o.Pet); h.Add(o.Skill); h.Add(o.Warn); h.Add(o.Left); h.Add(o.Target); h.Add(o.At); h.Add(o.Way); h.Add(o.Length); h.Add(o.Safe ? 1 : 0); }
        foreach (Grave g in Graves) { h.Add(g.Pet); h.Add(g.At); }
    }

    private static void HashSkills(ref StateHash h, Entity e)
    {
        h.Add(e.Skill); h.Add(e.SkillTime); h.Add(e.SkillNext); h.Add(e.SkillBefore); h.Add(e.LastDone ? 1 : 0); h.Add(e.Bare); h.Add(e.Shaped); h.Add(e.Mark); h.Add(e.Aim); h.Add(e.From);
        h.Add(e.Holds); h.Add(e.Held); h.Add(e.Shoved); h.Add(e.ShoveStep); h.Add(e.Afraid ? 1 : 0);
    }
}
