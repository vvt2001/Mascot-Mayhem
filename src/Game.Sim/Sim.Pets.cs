using System;
using System.Collections.Generic;

namespace Game.Sim;

/// <summary>What the gift of a pet does. Only the numbers that are set count; percent are on top of the normal value.</summary>
public sealed class GiftDef
{
    /// <summary>Ticks. 0: everything happens at once. Lasting: for the rest of the match, once per kind.</summary>
    public int Lasts;
    public bool Lasting;

    // At once
    /// <summary>Penlight for the side, shared out evenly. Heal: of the full health and shield of every unit, in percent. Energy: for every unit that has some.</summary>
    public int Penlight, Heal, Energy;
    /// <summary>Damage that every unit there is can take before it gets hurt, in percent of its health. What is left of it goes when the time is over.</summary>
    public int Shell;

    // As long as it lasts
    /// <summary>Of the weapons and the speed of units.</summary>
    public int Damage, Speed;
    /// <summary>Sight: more cells for units. Dim: fewer cells for the enemy. Detects: every unit sees who hides.</summary>
    public int Sight, Dim;
    public bool Detects;
    /// <summary>How much faster units are trained, larvae and all, and upgrades are researched.</summary>
    public int Train, Research;
    /// <summary>Of the full health of units and buildings, every second.</summary>
    public int Mend;
    /// <summary>Of the damage units do: what heals them, and what more buildings take. Thorns: of the damage units take, what goes back to the attacker.</summary>
    public int Leech, Raze, Thorns;
    /// <summary>Enemy units fall when a blow leaves them with less than this much of their health.</summary>
    public int Finish;
    /// <summary>Every unit that dies comes back at the main base, once.</summary>
    public bool Revive;

    // Kept until the player wants it
    /// <summary>The unit that can be called up (-1: none), how many of them, and how far around the place there must not be any building.</summary>
    public int Call = -1, CallCount;
    public Fix CallRadius, CallSpread;
}

/// <summary>A pet that may turn up in a match, and what it leaves to the side that beats it.</summary>
public sealed class PetDef
{
    public int Index;
    /// <summary>Gift: its name. Tip: what it does, in a few words.</summary>
    public string Id = "", Name = "", Gift = "", Tip = "";
    public int Unit;
    /// <summary>One of the big ones for everybody, not one of the small ones next to each base. Late: only in the second half of the waves.</summary>
    public bool Giant, Late;
    public GiftDef Effect = new();
    /// <summary>Giants only: see Sim.Skills.cs.</summary>
    public SkillDef[] Skills = [];
}

/// <summary>When pets come and how they behave. All times in ticks.</summary>
public sealed class PetRules
{
    public PetDef[] Kinds = [];
    /// <summary>First and Every: small ones, all at the same time. GiantFirst: the first giant, GiantAgain: from its end to the next one. Notice: how long before
    /// a giant everybody hears of it. Calm: without a blow for so long, a pet forgives.</summary>
    public int First, Every, GiantFirst, GiantAgain, Notice, Calm;
    /// <summary>How many kinds of early, late and giant pets one match has.</summary>
    public int Early, Late, Giants;
    /// <summary>How long a box waits, and how long it takes to open the one of a giant.</summary>
    public int BoxLasts, BoxOpens;
    /// <summary>How far from its place a pet follows an attacker.</summary>
    public Fix Leash;
    /// <summary>The most that one blow takes off a pet, however strong.</summary>
    public Fix MostBlow;
    /// <summary>Skills of giants: from the first blow to the first one, and from one to the next. LastAt: health in percent below which the last one comes.</summary>
    public int SkillFirst, SkillEvery, LastAt;
}

/// <summary>A pet on the map. Everybody knows about it. Side: the starting place it was put near to, or -1 for a giant.</summary>
public struct Camp
{
    public int Pet, Kind, Side;
    public FixVec2 At;
}

/// <summary>What a beaten pet leaves behind. Id: the pet it is from. Opener: the side that is opening it, one bit for each player, and for how many ticks so far.</summary>
public struct GiftBox
{
    public int Id, Kind, Left, Opener, Opening;
    public FixVec2 At;
}

/// <summary>All gifts a player has at the moment, added up. See GiftDef.</summary>
public struct Boon
{
    public int Damage, Speed, Sight, Dim, Train, Research, Mend, Leech, Raze, Thorns, Finish;
    public bool Detects, Revive;
}

// Pets of the talents. They belong to nobody, harm nobody who leaves them alone, and leave a gift box when they are beaten: whoever gets to it first has it.
// Which ones come, and where, is up to chance, but at any time it is the same for everybody.
public sealed partial class Sim
{
    /// <summary>The owner of all pets.</summary>
    public const int Wild = -2;
    /// <summary>In Player.Gifts: for the rest of the match.</summary>
    public const int ForGood = -1;
    /// <summary>Everybody meets pets in this match.</summary>
    public readonly bool WithPets;
    public readonly List<Camp> Camps = [];
    public readonly List<GiftBox> Boxes = [];
    /// <summary>The kinds of this match in the order in which they come. After the last one it starts again.</summary>
    public readonly List<int> SmallKinds = [], GiantKinds = [];
    private int _waves, _giants, _nextSmall, _nextGiant;
    /// <summary>The giant that is announced: its kind (-1 = none) and its place.</summary>
    public int Coming { get; private set; } = -1;
    public FixVec2 ComingAt { get; private set; }
    /// <summary>Ticks until the announced one is there.</summary>
    public int ComingIn => _nextGiant - Tick;
    /// <summary>The next small ones: their kind, and ticks until they are there.</summary>
    public int NextSmall => SmallKinds.Count == 0 ? -1 : SmallKinds[_waves % SmallKinds.Count];
    public int NextSmallIn => _nextSmall - Tick;
    private int _lastStage = -1;
    private readonly Stats[] _wild = [];

    private PetRules Rules => Data.Pets;

    private static Stats[] WildStats(GameData data) =>
        Array.ConvertAll(data.Entities, d => new Stats { Speed = d.SpeedPerTick, Armor = d.Armor, Sight = d.Sight, Range = d.Weapon?.Range ?? Fix.Zero, AirRange = d.AirWeapon?.Range ?? Fix.Zero });

    /// <summary>May be attacked by this player, if told to.</summary>
    public bool Attackable(int player, Entity t) => t.Def.IsPet || Hostile(player, t.Owner);

    /// <summary>Worth shooting at without being told: enemies, and pets that are already in a fight with this side.</summary>
    public bool Fights(int player, Entity t) => t.Def.IsPet ? player >= 0 && (t.Grudge & 1 << player) != 0 : Hostile(player, t.Owner);

    // ---- Coming and going ----

    /// <summary>Which ones this match has.</summary>
    private void DrawPets()
    {
        Pick(SmallKinds, p => !p.Giant && !p.Late, Rules.Early);
        Pick(SmallKinds, p => !p.Giant && p.Late, Rules.Late);
        Pick(GiantKinds, p => p.Giant, Rules.Giants);

        void Pick(List<int> into, Predicate<PetDef> from, int count)
        {
            var deck = new List<int>();
            foreach (PetDef p in Rules.Kinds) if (from(p)) deck.Add(p.Index);
            for (; count > 0 && deck.Count > 0; count--)
            {
                int i = Rng.Next(deck.Count);
                into.Add(deck[i]);
                deck.RemoveAt(i);
            }
        }
    }

    private void UpdatePets()
    {
        UpdateBoxes();
        for (int i = Camps.Count - 1; i >= 0; i--) if (Get(Camps[i].Pet) == null) Camps.RemoveAt(i);
        if (!WithPets || Winner != -1) return;
        if (Tick >= _nextSmall)
        {
            _nextSmall += Rules.Every;
            Wave();
        }
        if (Coming < 0 && Tick >= _nextGiant - Rules.Notice && Map.Stages.Count > 0 && !Camps.Exists(c => c.Side < 0) && NextGiant() is >= 0 and var kind)
        {
            Coming = kind;
            // Never twice in a row at the same place, if there is a choice.
            int spot = Rng.Next(Map.Stages.Count - (_lastStage >= 0 && Map.Stages.Count > 1 ? 1 : 0));
            if (_lastStage >= 0 && Map.Stages.Count > 1 && spot >= _lastStage) spot++;
            _lastStage = spot;
            (int x, int y) = Map.Stages[spot];
            ComingAt = CellCenter(x, y);
            Tell(SimEventType.PetNear, 0, Wild, Coming, ComingAt);
        }
        if (Coming >= 0 && Tick >= _nextGiant)
        {
            Settle(Coming, -1, ComingAt);
            Coming = -1;
            _nextGiant = int.MaxValue;   // until this one is gone
        }
    }

    /// <summary>The next one in line whose gift is still worth something to somebody.</summary>
    private int NextGiant()
    {
        for (int i = 0; i < GiantKinds.Count; i++)
        {
            int kind = GiantKinds[_giants++ % GiantKinds.Count];
            if (!Rules.Kinds[kind].Effect.Lasting || Array.Exists(Players, p => !p.Defeated && p.Gifts[kind] == 0)) return kind;
        }
        return -1;
    }

    /// <summary>The same kind for everybody, at the same one of the places around each base. Whoever is still there and not in a fight goes.</summary>
    private void Wave()
    {
        foreach (Camp c in Camps)
            if (c.Side >= 0 && Get(c.Pet) is { Anger: 0 } old)
            {
                old.Alive = false;
                Tell(SimEventType.PetLeft, old.Id, Wild, c.Kind, old.Pos);
            }
        Camps.RemoveAll(c => Get(c.Pet) == null);
        if (SmallKinds.Count == 0) return;
        int kind = SmallKinds[_waves++ % SmallKinds.Count], spot = Rng.Next(60);   // 60: any of up to six places is as likely as the others
        foreach (Player p in Players)
        {
            if (p.Defeated || p.Start >= Map.Camps.Count || Map.Camps[p.Start].Length == 0 || Camps.Exists(c => c.Side == p.Start)) continue;
            (int x, int y) = Map.Camps[p.Start][spot % Map.Camps[p.Start].Length];
            Settle(kind, p.Start, CellCenter(x, y));
        }
    }

    /// <summary>Puts a pet on the map. Public for tests and tools.</summary>
    public Entity Settle(int kind, int side, FixVec2 at)
    {
        PetDef p = Rules.Kinds[kind];
        Entity e = SpawnNear(Data.Entities[p.Unit], Wild, at);
        e.Way = e.Pos;
        e.SkillNext = Rules.SkillFirst;
        Camps.Add(new Camp { Pet = e.Id, Kind = kind, Side = p.Giant ? -1 : side, At = e.Pos });
        Tell(SimEventType.PetCame, e.Id, Wild, kind, e.Pos);
        return e;
    }

    private void Tell(SimEventType type, int id, int owner, int kind, FixVec2 at) =>
        Events.Add(new SimEvent { Type = type, Entity = id, Owner = owner, Def = Data.Entities[Rules.Kinds[kind].Unit], What = kind, From = at, To = at });

    // ---- What a pet does ----

    /// <summary>Somebody hurts it. It stays angry with that whole side for a while, but not with anybody else.</summary>
    private void Provoke(Entity pet, int by)
    {
        if (by < 0 || pet.Order.Type == OrderType.Move) return;   // on its way home it minds nobody
        if (Get(pet.Mother) is { } giant) pet = giant;            // whoever hurts its helpers hurts the giant
        pet.Grudge |= Players[by].Allies;
        pet.Anger = Rules.Calm;
    }

    /// <summary>Sleeps at its place until somebody hurts it. Then it fights that side, but never goes far, and whoever runs away finds it as healthy as before.</summary>
    private void Guard(Entity e)
    {
        if (e.Skill > 0 || e.Mother != 0 && !e.Def.Armed) return;
        if (Striking(e)) return;
        FixVec2 back = e.Way - e.Pos;
        if (e.Order.Type == OrderType.Move)
        {
            Rest(e);
            if (back.LengthSquared >= Fix.FromMilli(40)) { Steer(e, e.Way, e.Way, Fix.Zero, 0); return; }
            Begin(e, default);
            return;
        }
        if (e.Anger == 0) { Rest(e); return; }
        e.Anger--;
        Entity? foe = Get(e.Target);
        if (foe != null && !Suits(e, foe)) foe = null;
        if (foe == null || (Tick + e.Slot) % 12 == 0) foe = Nearest(e);
        if (foe != null && e.Anger > 0 && back.LengthSquared <= Rules.Leash * Rules.Leash) { Engage(e, foe, true); return; }
        if (e.Mother != 0) return;
        // Nobody within reach: whoever shoots from farther away than it may go achieves nothing.
        Forget(e);
        e.Anger = e.Grudge = 0;
        Begin(e, new Order { Type = OrderType.Move, Goal = e.Way, Slot = e.Way });
    }

    /// <summary>Back to full health within ten seconds.</summary>
    private static void Rest(Entity e) => e.Hp = Fix.Min(e.Def.MaxHp, e.Hp + e.Def.MaxHp / Fix.FromInt(10 * TicksPerSecond));

    /// <summary>One of those it is angry with, that it can hit, and not out of its reach.</summary>
    private bool Suits(Entity pet, Entity t) =>
        t.Alive && t.IsUnit && Fights(t.Owner, pet) && !t.Inside && t.Container == 0 && !t.Phantom && !t.Def.IsLaunched && CanHit(pet, t)
        && (t.Pos - pet.Way).Length <= Rules.Leash + pet.Def.Radius + (t.Def.Flying ? pet.Def.AirWeapon! : pet.Def.Weapon!).Range;

    private Entity? Nearest(Entity pet)
    {
        Entity? best = null;
        Fix bestD = Fix.Zero;
        for (int i = 0; i < SlotCount; i++)
        {
            Entity t = Entities[i];
            if (!t.Alive || t.Owner < 0 || !Suits(pet, t)) continue;
            Fix d = EdgeDistance(pet, t);
            if (best == null || d < bestD) { best = t; bestD = d; }
        }
        return best;
    }

    /// <summary>Out of breath: it runs off and leaves its gift.</summary>
    private void Beaten(Entity pet)
    {
        int kind = KindOf(pet);
        Forget(pet);
        pet.Alive = false;
        Camps.RemoveAll(c => c.Pet == pet.Id);
        if (Rules.Kinds[kind].Giant) _nextGiant = Tick + Rules.GiantAgain;
        Boxes.Add(new GiftBox { Id = pet.Id, Kind = kind, Left = Rules.BoxLasts, At = pet.Pos });
        Tell(SimEventType.PetBeaten, pet.Id, pet.Bane, kind, pet.Pos);
    }

    // ---- Gift boxes ----

    /// <summary>How close somebody has to be to a box, from edge to middle.</summary>
    public static readonly Fix BoxReach = Fix.FromMilli(700), GiantBoxReach = Fix.FromMilli(1500);

    private void UpdateBoxes()
    {
        for (int i = Boxes.Count - 1; i >= 0; i--)
        {
            GiftBox b = Boxes[i];
            bool giant = Rules.Kinds[b.Kind].Giant;
            Fix reach = giant ? GiantBoxReach : BoxReach, bestD = Fix.Zero;
            Entity? first = null;
            bool contested = false;
            for (int k = 0; k < SlotCount; k++)
            {
                Entity e = Entities[k];
                if (!e.Alive || e.Owner < 0 || !e.IsUnit || e.Container != 0 || e.Inside || e.Burrowed || e.Phantom || e.Disabled || e.Def.IsMine || e.Def.IsLaunched || e.Def.LifeTicks > 0) continue;
                Fix d = (e.Pos - b.At).Length - e.Def.Radius;
                if (d > reach) continue;
                contested |= first != null && !Allied(first.Owner, e.Owner);
                if (first == null || d < bestD) { first = e; bestD = d; }
            }
            if (giant)
            {
                // Somebody has to stay with it, and no enemy may stand there as well.
                if (first == null) b.Opening = 0;
                else if (!contested)
                {
                    int side = Players[first.Owner].Allies;
                    b.Opening = b.Opener == side ? b.Opening + 1 : 1;
                    b.Opener = side;
                }
                if (first == null || contested || b.Opening < Rules.BoxOpens) first = null;
            }
            if (first != null)
            {
                Boxes.RemoveAt(i);
                Reward(first.Owner, b.Kind);
                Tell(SimEventType.GiftTaken, b.Id, first.Owner, b.Kind, b.At);
            }
            else if (--b.Left <= 0)
            {
                Boxes.RemoveAt(i);
                Tell(SimEventType.GiftLost, b.Id, Wild, b.Kind, b.At);
            }
            else Boxes[i] = b;
        }
    }

    // ---- Gifts ----

    /// <summary>The whole side of this player gets it. Public for tests and tools.</summary>
    public void Reward(int player, int kind)
    {
        GiftDef g = Rules.Kinds[kind].Effect;
        int friends = 0;
        foreach (Player p in Players) if (!p.Defeated && Allied(player, p.Id)) friends++;
        foreach (Player p in Players)
        {
            if (p.Defeated || !Allied(player, p.Id)) continue;
            p.Minerals += g.Penlight / friends;
            if (g.Lasting) p.Gifts[kind] = ForGood;
            else if (g.Lasts > 0) p.Gifts[kind] = g.Lasts;
            if (g.Call >= 0) p.Calls[kind]++;
        }
        AddUp();
        if (g.Heal == 0 && g.Energy == 0 && g.Shell == 0) return;
        for (int i = 0; i < SlotCount; i++)
        {
            Entity e = Entities[i];
            if (!e.Alive || !e.IsUnit || !Allied(player, e.Owner) || e.Phantom || e.Def.IsLaunched) continue;
            e.Hp = Fix.Min(e.Def.MaxHp, e.Hp + Percent(e.Def.MaxHp, g.Heal));
            e.Shield = Fix.Min(e.Def.MaxShield, e.Shield + Percent(e.Def.MaxShield, g.Heal));
            if (e.Def.Energy && !e.Forming) e.Energy = Fix.Min(StatsOf(e).MaxEnergy, e.Energy + Fix.FromInt(g.Energy));
            e.Shell = Fix.Max(e.Shell, Percent(e.Def.MaxHp, g.Shell));
        }
    }

    private static Fix Percent(Fix of, int percent) => percent == 0 ? Fix.Zero : of * Fix.FromInt(percent) / Fix.FromInt(100);

    private void WearOff()
    {
        bool changed = false;
        foreach (Player p in Players)
            for (int k = 0; k < p.Gifts.Length; k++)
            {
                if (p.Gifts[k] <= 0 || --p.Gifts[k] > 0) continue;
                changed = true;
                Tell(SimEventType.GiftOver, 0, p.Id, k, default);
                if (Rules.Kinds[k].Effect.Shell > 0) for (int i = 0; i < SlotCount; i++) if (Entities[i].Alive && Entities[i].Owner == p.Id) Entities[i].Shell = Fix.Zero;
            }
        if (changed) AddUp();
    }

    /// <summary>What everybody's gifts come to. Those of the enemy count as well: one of them takes away sight.</summary>
    private void AddUp()
    {
        foreach (Player p in Players)
        {
            var b = new Boon();
            for (int k = 0; k < p.Gifts.Length; k++)
            {
                if (p.Gifts[k] == 0) continue;
                GiftDef g = Rules.Kinds[k].Effect;
                b.Damage += g.Damage; b.Speed += g.Speed; b.Sight += g.Sight; b.Dim += g.Dim; b.Train += g.Train; b.Research += g.Research; b.Mend += g.Mend;
                b.Leech += g.Leech; b.Raze += g.Raze; b.Thorns += g.Thorns; b.Finish += g.Finish; b.Detects |= g.Detects; b.Revive |= g.Revive;
            }
            p.Boon = b;
        }
        foreach (Player p in Players) Recalculate(p);
    }

    /// <summary>The part of it that is in the numbers of a unit.</summary>
    private void AddBoon(Player p, EntityDef d, ref Stats s)
    {
        if (d.Kind == EntityKind.Unit)
        {
            s.Speed += Percent(s.Speed, p.Boon.Speed);
            if (d.Sight > 0) s.Sight += p.Boon.Sight;
        }
        int dim = 0;
        foreach (Player o in Players) if (Hostile(p.Id, o.Id)) dim = Math.Max(dim, o.Boon.Dim);
        if (dim > 0 && d.Sight > 0) s.Sight = Math.Max(Math.Min(s.Sight, 4), s.Sight - dim);
    }

    /// <summary>What helps a unit in a fight. Buildings have to do without.</summary>
    private Boon BoonOf(Entity e) => e.IsUnit && e.Owner >= 0 ? Players[e.Owner].Boon : default;

    /// <summary>What one hit of this weapon does, with everything its owner has learned and been given.</summary>
    private Fix PowerOf(Entity e, WeaponDef w)
    {
        Fix power = w.Damage + w.PerLevel * Fix.FromInt(LevelOf(e, w));
        return power + Percent(power, BoonOf(e).Damage);
    }

    /// <summary>How far something goes on in this tick when it is this much faster: now and then two steps at once.</summary>
    private int Pace(int percent) => percent > 0 && Tick % (100 / percent) == 0 ? 2 : 1;

    /// <summary>Kotori's fire: whoever falls is back at the main base with half its health. False if it stays dead.</summary>
    private bool Revive(Entity e)
    {
        if (!BoonOf(e).Revive || e.Revived || e.Bane == Nobody || e.Phantom || e.Def.IsMine || e.Def.IsLaunched || e.Def.LifeTicks > 0 || Players[e.Owner].Defeated || MainBase(e.Owner) is not { } home) return false;
        FixVec2 from = e.Pos;
        if (e.Def.SpeedPerTick == Fix.Zero && e.Def.FormOf >= 0) e.Def = Data.Entities[e.Def.FormOf];   // nobody arrives dug in
        e.Revived = true;
        e.Hp = e.Def.MaxHp * Half;
        e.Shield = e.Matrix = e.Shell = Fix.Zero;
        e.Stim = e.Lockdown = e.Ensnare = e.Plague = e.Irradiate = e.MatrixTime = e.AcidTime = e.Acid = e.Stasis = e.Stun = e.Charge = e.Parasites = e.Detected = e.Shift = e.Container = e.Held = e.Shoved = 0;
        e.Cloaked = e.Burrowed = e.Blind = e.Inside = e.Forming = e.Afraid = false;
        e.Step = default;
        e.OrderQueue.Clear();
        int side = home.CellY > N / 2 ? home.CellY - 2 : home.CellY + home.Def.Height + 1;
        FixVec2 at = Clamp(CellCenter(home.CellX + e.Slot % 6 - 1, side));
        if (!e.Def.Flying && NearestOpenCell(CellOf(at)) is var open && open != CellOf(at)) at = CellCenter(open % N, open / N);
        e.Pos = e.PrevPos = at;
        Begin(e, e.Def.IsWorker ? new Order { Type = OrderType.Gather } : default);
        Events.Add(new SimEvent { Type = SimEventType.Revived, Entity = e.Id, Owner = e.Owner, Def = e.Def, From = from, To = at });
        return true;
    }

    /// <summary>The finished main building closest to where the player started.</summary>
    public Entity? MainBase(int player)
    {
        (int x, int y) = Map.Bases[Players[player].Start];
        FixVec2 start = CellCenter(x + 2, y + 1);
        Entity? best = null;
        Fix bestD = Fix.Zero;
        for (int i = 0; i < SlotCount; i++)
        {
            if (Entities[i] is not { Alive: true, Complete: true, Def.IsHq: true } b || b.Owner != player) continue;
            Fix d = (b.Pos - start).LengthSquared;
            if (best == null || d < bestD) { best = b; bestD = d; }
        }
        return best;
    }

    /// <summary>Has a gift of this kind to use, and may use it here: in sight of the own side, on open ground, and with no building around.</summary>
    public bool CanCall(int player, int kind, FixVec2 at) => HasCall(player, kind) && Players[player].Vision[CellOf(at)] == 2 && Occupancy[CellOf(at)] == 0 && !BuiltUp(Rules.Kinds[kind].Effect, at);

    public bool HasCall(int player, int kind) => (uint)kind < Rules.Kinds.Length && Players[player].Calls[kind] > 0;

    /// <summary>Some building, of whatever side, stands in the circle.</summary>
    public bool BuiltUp(GiftDef g, FixVec2 at)
    {
        for (int i = 0; i < SlotCount; i++) if (Entities[i] is { Alive: true, IsBuilding: true, Aloft: false } b && DistanceTo(at, b) <= g.CallRadius) return true;
        return false;
    }

    /// <summary>One in the middle and the others around it.</summary>
    private static readonly (int X, int Y)[] Ring = [(0, 0), (-800, -600), (800, -600), (800, 600), (-800, 600)];

    private void Call(int player, int kind, FixVec2 at)
    {
        if (!CanCall(player, kind, at)) return;
        GiftDef g = Rules.Kinds[kind].Effect;
        foreach (Player p in Players) if (Allied(player, p.Id) && p.Calls[kind] > 0) p.Calls[kind]--;   // the side has it together
        for (int i = 0; i < g.CallCount; i++)
        {
            (int x, int y) = Ring[i % Ring.Length];
            SpawnNear(Data.Entities[g.Call], player, Clamp(at + new FixVec2(Fix.FromMilli(x) * g.CallSpread, Fix.FromMilli(y) * g.CallSpread)));
        }
        Tell(SimEventType.Called, 0, player, kind, at);
    }

    private void HashPets(ref StateHash h)
    {
        h.Add(_nextSmall); h.Add(_nextGiant); h.Add(_waves); h.Add(_giants); h.Add(Coming); h.Add(_lastStage);
        foreach (int k in SmallKinds) h.Add(k);
        foreach (int k in GiantKinds) h.Add(k);
        foreach (Camp c in Camps) { h.Add(c.Pet); h.Add(c.Kind); h.Add(c.Side); }
        foreach (GiftBox b in Boxes) { h.Add(b.Id); h.Add(b.Kind); h.Add(b.Left); h.Add(b.Opener); h.Add(b.Opening); h.Add(b.At); }
        HashSkills(ref h);
        foreach (Player p in Players) for (int k = 0; k < p.Gifts.Length; k++) { h.Add(p.Gifts[k]); h.Add(p.Calls[k]); }
    }
}
