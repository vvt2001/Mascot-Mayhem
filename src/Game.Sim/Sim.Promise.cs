using System;
using System.Collections.Generic;

namespace Game.Sim;

// What only one faction has: shields, power fields, friends that hide each other, two units that become one, and units that
// fight with what they launch. Numbers and the order in which things happen are those of Brood War.
public sealed partial class Sim
{
    private static readonly Fix ShieldPerTick = Fix.FromRaw(1792), Five = Fix.FromInt(5), Quarter = Fix.FromMilli(250);

    // ---- Shields ----

    /// <summary>One attack on a target. Shields take every hit first, and whole: size and armor only count for what gets through.
    /// share: how much of the attack arrives at this distance. by: the player behind it. Returns what the target loses.</summary>
    private Fix Strike(Entity t, Fix power, DamageType type, int hits, Fix share, int by)
    {
        if (t.Stasis > 0 || t.Def.IsShot) return Fix.Zero;
        t.Bane = by;
        if (t.Def.IsPet)
        {
            // Nobody blows it away in one go.
            Provoke(t, by);
            Fix blows = Tender(t, Fix.Min(Rules.MostBlow, Reduce(power, type, Fix.Zero, t.Def.Size) * Fix.FromInt(hits) * share));
            _damage[t.Slot] += blows;
            return blows;
        }
        if (t.Phantom) power += power;
        Stats s = StatsOf(t);
        Fix armor = s.Armor - Fix.FromInt(t.Acid), before = _damage[t.Slot], held = Fix.Zero;
        for (; hits > 0 && t.Shield >= Fix.One && t.Matrix == Fix.Zero; hits--)
        {
            Fix blow = power * share, proof = Fix.FromInt(s.ShieldLevel);
            blow = blow > proof ? blow - proof : MinDamage;
            Fix taken = Fix.Min(blow, t.Shield);
            t.Shield -= taken;
            held += taken;
            if (blow - taken > armor) _damage[t.Slot] += ForSize(blow - taken - armor, type, t.Def.Size);
        }
        if (hits > 0) _damage[t.Slot] += Reduce(power, type, armor, t.Def.Size) * Fix.FromInt(hits) * share;
        return held + _damage[t.Slot] - before;
    }

    /// <summary>Damage that no armor helps against.</summary>
    private void Burn(Entity t, Fix damage, int by)
    {
        if (t.Stasis > 0 || t.Def.IsShot) return;
        t.Bane = by;
        if (t.Def.IsPet) { Provoke(t, by); damage = Tender(t, damage); }
        if (t.Phantom) damage += damage;
        if (t.Shield >= Fix.One && t.Matrix == Fix.Zero)
        {
            Fix taken = Fix.Min(t.Shield, damage);
            t.Shield -= taken;
            damage -= taken;
        }
        _damage[t.Slot] += damage;
    }

    /// <summary>From how far a battery fills up shields.</summary>
    private static readonly Fix BatteryReach = Fix.FromInt(4);

    public bool CanRecharge(Entity e, Entity? b) =>
        b is { Complete: true, Unpowered: false, Def.IsBattery: true } && b.Energy > Fix.Zero && b.Owner == e.Owner
        && e is { IsUnit: true, Phantom: false, Container: 0, Forming: false, Def.IsLaunched: false } && e.Shield < e.Def.MaxShield;

    private void Recharge(Entity e)
    {
        Entity? b = Get(e.Order.Target);
        if (!CanRecharge(e, b)) { NextOrder(e); return; }
        if (EdgeDistance(e, b!) > BatteryReach) { SteerTo(e, b!); return; }
        // Two points of shield for each point of energy.
        Fix give = Fix.Min(Five, e.Def.MaxShield - e.Shield), cost = give * Half;
        if (cost > b!.Energy) { cost = b.Energy; give = cost + cost; }
        e.Shield += give;
        b.Energy -= cost;
        if (Tick % 4 == 0) Events.Add(new SimEvent { Type = SimEventType.Heal, Entity = b.Id, Target = e.Id, Owner = e.Owner, Def = b.Def, From = b.Pos, To = e.Pos });
    }

    /// <summary>The battery calls everyone around it who has something to refill.</summary>
    private void CallToRecharge(Entity b)
    {
        for (int i = 0; i < SlotCount; i++)
            if (Entities[i] is { Alive: true } e && CanRecharge(e, b) && !e.Disabled && !e.Burrowed && e.Def.SpeedPerTick != Fix.Zero && EdgeDistance(e, b) <= BatteryReach)
                Give(e, new Order { Type = OrderType.Recharge, Target = b.Id, Goal = b.Pos }, false);
    }

    // ---- Power ----

    /// <summary>For each row of cells away from the source: how many cells the field reaches to each side.</summary>
    private static readonly int[] PowerReach = [8, 8, 7, 6, 3];
    private static readonly Fix PowerX = Fix.FromInt(8), PowerY = Five;
    private readonly List<Entity> _sources = [];

    /// <summary>from: the centre of a building as seen from the source of the field.</summary>
    public static bool InPowerField(FixVec2 from)
    {
        if (from.X >= PowerX || -from.X >= PowerX || from.Y >= PowerY || -from.Y >= PowerY) return false;
        return Cell(from.X) < PowerReach[Cell(from.Y)];
        static int Cell(Fix d) => (int)((d < Fix.Zero ? -d.Raw - 1 : d.Raw) >> Fix.Shift);
    }

    /// <summary>Would a building with its centre here have power?</summary>
    public bool HasPower(int player, FixVec2 center)
    {
        for (int i = 0; i < SlotCount; i++)
            if (Entities[i] is { Alive: true, Complete: true, Def.GivesPower: true } s && s.Owner == player && InPowerField(center - s.Pos)) return true;
        return false;
    }

    public bool HasPower(EntityDef def, int player, int cx, int cy) => !def.NeedsPower || HasPower(player, SiteCenter(def, cx, cy));

    private void UpdatePower()
    {
        _sources.Clear();
        for (int i = 0; i < SlotCount; i++) if (Entities[i] is { Alive: true, Complete: true, Def.GivesPower: true } s) _sources.Add(s);
        for (int i = 0; i < SlotCount; i++)
        {
            if (Entities[i] is { Alive: true, Def.AddonOf: >= 0 } addon) addon.Unpowered = HostOf(addon) == null;
            if (Entities[i] is { Alive: true, Def.NeedsPower: true } b)
            {
                b.Unpowered = true;
                foreach (Entity s in _sources) if (s.Owner == b.Owner && InPowerField(b.Pos - s.Pos)) { b.Unpowered = false; break; }
            }
        }
    }

    // ---- Hiding friends ----

    private void Veil()
    {
        _sources.Clear();
        for (int i = 0; i < SlotCount; i++)
            if (Entities[i] is { Alive: true, Def.Veils: true, Disabled: false, Phantom: false, Container: 0 } v) _sources.Add(v);
        for (int i = 0; i < SlotCount; i++)
        {
            Entity e = Entities[i];
            if (!e.Alive || !e.IsUnit) continue;
            bool now = false;
            if (!e.Def.Veils && !e.Phantom && e.Container == 0)
                foreach (Entity v in _sources) if (v.Owner == e.Owner && EdgeDistance(v, e) <= StatsOf(v).Range) { now = true; break; }
            if (now && !e.Hides) e.Detected = 0;
            e.Veiled = now;
        }
    }

    // ---- Two become one ----

    /// <summary>Everyone who can looks for the closest partner.</summary>
    private void Pair(Command c, AbilityDef a)
    {
        _group.Clear();
        foreach (int id in c.Units) if (Get(id) is { } e && e.Owner == c.Player && Ready(e, a) && !_group.Contains(e)) _group.Add(e);
        while (_group.Count > 1)
        {
            Entity e = _group[0];
            int best = 1;
            for (int i = 2; i < _group.Count; i++) if ((_group[i].Pos - e.Pos).LengthSquared < (_group[best].Pos - e.Pos).LengthSquared) best = i;
            Entity o = _group[best];
            _group.RemoveAt(best);
            _group.RemoveAt(0);
            Give(e, new Order { Type = OrderType.Merge, Def = a.Index, Target = o.Id, Goal = o.Pos }, false);
            Give(o, new Order { Type = OrderType.Merge, Def = a.Index, Target = e.Id, Goal = e.Pos }, false);
        }
    }

    private void Merge(Entity e)
    {
        Entity? o = Get(e.Order.Target);
        if (o == null || o.Owner != e.Owner || o.Order.Type != OrderType.Merge || o.Order.Target != e.Id || o.Container != 0) { NextOrder(e); return; }
        if (EdgeDistance(e, o) > Reach) { Chase(e, o); return; }
        if (e.Slot > o.Slot) return;   // the other one does it
        AbilityDef a = Data.Abilities[e.Order.Def];
        EntityDef d = Data.Entities[a.Into];
        FixVec2 middle = e.Pos + (o.Pos - e.Pos) * Half;
        if (Occupancy[CellOf(middle)] == 0) e.Pos = middle;
        o.Alive = false;
        e.Def = d;
        e.Hp = d.MaxHp;
        e.Shield = d.MaxShield;
        e.Energy = d.Energy ? Fix.FromInt(50) : Fix.Zero;
        if (o.Irradiate > e.Irradiate) e.Irradiator = o.Irradiator;
        e.Ensnare = Math.Max(e.Ensnare, o.Ensnare); e.Plague = Math.Max(e.Plague, o.Plague); e.Irradiate = Math.Max(e.Irradiate, o.Irradiate);
        e.Stun = Math.Max(e.Stun, o.Stun); e.AcidTime = Math.Max(e.AcidTime, o.AcidTime); e.Acid = Math.Max(e.Acid, o.Acid);
        e.Parasites |= o.Parasites;
        e.Blind |= o.Blind;
        e.OrderQueue.Clear();
        Begin(e, default);
        e.Forming = true;
        e.Shift = d.BuildTicks;
        Events.Add(new SimEvent { Type = SimEventType.Cast, Entity = e.Id, Target = o.Id, Owner = e.Owner, Def = d, What = a.Index, From = e.Pos, To = e.Pos });
    }

    // ---- Units that fight with what they launch ----

    /// <summary>What it has made and not lost yet.</summary>
    public int Stock(Entity e)
    {
        if (e.Def.Launches < 0) return 0;
        if (Data.Entities[e.Def.Launches].IsShot) return e.Ammo;
        int n = 0;
        for (int i = 0; i < SlotCount; i++) if (Entities[i].Alive && Entities[i].Mother == e.Id) n++;
        return n;
    }

    /// <summary>Makes the next one, or repairs one of those at home.</summary>
    private void Equip(Entity e)
    {
        if (e.TrainQueue.Count > 0) { Train(e, Players[e.Owner]); return; }
        if (Data.Entities[e.Def.Launches].IsShot) return;
        for (int i = 0; i < SlotCount; i++)
            if (Entities[i] is { Alive: true } craft && craft.Mother == e.Id && craft.Container == e.Id && craft.Hp < craft.Def.MaxHp)
            {
                craft.Hp = Fix.Min(craft.Def.MaxHp, craft.Hp + Half);
                return;
            }
    }

    /// <summary>Shots have to run to the target, so there must be a way that is not much longer than the straight one.</summary>
    private bool HasWay(Entity e, Entity t, WeaponDef w)
    {
        if (LineClear(e.Pos, t.Pos, t.IsUnit ? 0 : t.Id)) return true;
        int goal = CellOf(t.Pos);
        if (t.IsUnit && Occupancy[goal] != 0) goal = NearestOpenCell(goal);
        return _flow.Get(goal, _mapVersion, Tick) is { } cost && cost[CellOf(e.Pos)] <= (int)(RangeOf(e, w).Raw >> Fix.Shift) * 20;
    }

    private void Launch(Entity e, Entity t, WeaponDef w)
    {
        EntityDef d = Data.Entities[e.Def.Launches];
        Entity? craft = null;
        if (d.IsShot)
        {
            if (e.Ammo == 0) return;
            e.Ammo--;
            FixVec2 at = FixVec2.MoveToward(e.Pos, t.Pos, e.Def.Radius);
            craft = Create(d, e.Owner, Occupancy[CellOf(at)] == 0 ? at : e.Pos);
            craft.Mother = e.Id;
            craft.Phantom = e.Phantom;
            craft.Order = new Order { Type = OrderType.Attack, Target = t.Id, Goal = t.Pos };
        }
        else
        {
            // The healthiest one, if any is fit to fly.
            for (int i = 0; i < SlotCount; i++)
                if (Entities[i] is { Alive: true } o && o.Mother == e.Id && o.Container == e.Id && o.Hp + o.Hp >= d.MaxHp && (craft == null || o.Hp > craft.Hp)) craft = o;
            if (craft == null) return;
            craft.Container = 0;
            craft.Inside = false;
            craft.Pos = craft.PrevPos = e.Pos;
            craft.Shield = d.MaxShield;
            craft.Pass = Out;
            craft.MineTimer = 15;
            craft.Way = Around(t.Pos, 12);
        }
        craft.Target = t.Id;
        e.Cooldown = CooldownOf(e, w);
        Events.Add(new SimEvent { Type = SimEventType.Launch, Entity = craft.Id, Target = t.Id, Owner = e.Owner, Def = d, Air = t.Def.Flying, From = e.Pos, To = t.Pos });
    }

    /// <summary>A shot on its way: runs after the target and takes it along, or fizzles out where the target was last.</summary>
    private void Roll(Entity e)
    {
        Entity? t = Get(e.Order.Target);
        if (t != null && !t.Inside && CanHit(e, t) && Attackable(e.Owner, t))
        {
            if (EdgeDistance(e, t) <= Reach) { Hit(e, t); return; }
            e.Order.Goal = t.Pos;
            Chase(e, t);
        }
        else if ((e.Order.Goal - e.Pos).LengthSquared < Fix.One) _damage[e.Slot] += e.Hp;
        else Steer(e, e.Order.Goal, e.Order.Goal, Fix.Zero, 0);
    }

    /// <summary>The parts of a flight: leaving, flying at the target, passing it, turning around, and going home.</summary>
    private const int Out = 0, Attack = 1, Past = 2, Turn = 3, Home = 4;

    private void Fly(Entity e)
    {
        if (Get(e.Mother) is not { } m) { _damage[e.Slot] += e.Hp; return; }
        if (e.Container != 0) { e.Pos = m.Pos; e.Inside = true; return; }
        if (e.Cooldown > 0) e.Cooldown--;
        if (e.MineTimer > 0) e.MineTimer--;
        if (e.Pass != Home)
        {
            // All of them go for what their carrier goes for. When it has nothing in mind they finish what they have begun.
            if (m.Target != e.Target && Get(m.Target) is { } aim && CanHit(e, aim)) e.Target = m.Target;
            Entity? t = Get(e.Target);
            if (t == null || t.Inside || !CanHit(e, t) || !IsVisible(e.Owner, t) || !Attackable(e.Owner, t)) t = Acquire(e, null);
            if (t == null || m.Disabled || e.Shield < e.Def.MaxShield * Quarter || EdgeDistance(m, t) > RangeOf(m, m.Def.WeaponAgainst(t.Def)!) + Fix.FromInt(2)) e.Pass = Home;
            else Circle(e, t);
        }
        if (e.Pass == Home)
        {
            e.Target = 0;
            e.Way = m.Pos;
            if ((m.Pos - e.Pos).LengthSquared <= Half * Half) { e.Container = m.Id; e.Inside = true; e.Pos = m.Pos; e.Pass = Out; return; }
        }
        e.Step = FixVec2.MoveToward(e.Pos, e.Way, SpeedOf(e, StatsOf(e))) - e.Pos;
    }

    private void Circle(Entity e, Entity t)
    {
        Fix close = Fix.FromMilli(1560);
        bool there = (e.Way - e.Pos).LengthSquared <= close * close;
        switch (e.Pass)
        {
            case Out: if (e.MineTimer == 0) e.Pass = Attack; break;
            case Attack:
                WeaponDef w = e.Def.WeaponAgainst(t.Def)!;
                Fix d = EdgeDistance(e, t);
                e.Way = t.Pos;
                if (e.Cooldown == 0 && d <= RangeOf(e, w)) { e.Cooldown = CooldownOf(e, w); Hit(e, t); }
                if (d <= close) { e.Way = Around(t.Pos, 4); e.Pass = Past; }
                break;
            case Past: if (there) { e.Way = Around(t.Pos, 8); e.Pass = Turn; } break;
            case Turn: if (there) e.Pass = Attack; break;
        }
    }

    /// <summary>Somewhere in a square around a place.</summary>
    private FixVec2 Around(FixVec2 p, int cells)
    {
        Fix Off() => Fix.FromRaw((long)(Rng.Next(256) - 128) * cells << Fix.Shift) / Fix.FromInt(128);
        Fix x = Off(), y = Off();
        return Clamp(new FixVec2(p.X + x, p.Y + y));
    }

    private void CallHome(Entity m)
    {
        for (int i = 0; i < SlotCount; i++) if (Entities[i] is { Alive: true, Def.IsShot: false } o && o.Mother == m.Id) o.Pass = o.Container == 0 ? Home : Out;
    }

    // ---- Spells ----

    /// <summary>Changes sides, together with whoever sits inside and whatever it has launched.</summary>
    private void Take(Entity t, int owner)
    {
        Events.Add(new SimEvent { Type = SimEventType.Taken, Entity = t.Id, Owner = t.Owner, Def = t.Def, From = t.Pos, To = t.Pos });
        for (int i = 0; i < SlotCount; i++)
        {
            Entity o = Entities[i];
            if (!o.Alive || o != t && o.Container != t.Id && o.Mother != t.Id) continue;
            o.Owner = owner;
            o.OrderQueue.Clear();
            Begin(o, default);
            o.Detected = 0;
        }
    }

    /// <summary>Storms beat down together, so standing in two of them at once is no worse than standing in one.</summary>
    private void Rain()
    {
        AbilityDef? a = null;
        for (int i = 0; i < SlotCount; i++)
        {
            Entity e = Entities[i];
            if (!e.Alive || !e.IsUnit || e.Inside || e.Container != 0 || e.Def.IsPet) continue;
            int by = InZone(ZoneType.Storm, e);
            if (by < 0) continue;
            a ??= AbilityOf(AbilityKind.Storm);
            if (e.Phantom) Vanish(e);
            else Burn(e, a.Amount, by);
        }
    }

    /// <summary>Gone by itself: no enemy gets the credit.</summary>
    private void Vanish(Entity e) { _damage[e.Slot] += e.Hp + e.Matrix + e.Shell; e.Bane = Nobody; }
    private const int Nobody = -1;

    /// <summary>Whose zone of this type covers it, or -1.</summary>
    private int InZone(ZoneType type, Entity e)
    {
        foreach (Zone z in Zones) if (z.Type == type && DistanceTo(z.Pos, e) <= z.Radius) return z.Owner;
        return -1;
    }

    /// <summary>Inside a web, where nobody on the ground can attack.</summary>
    public bool Webbed(Entity e) => Zones.Count > 0 && !e.Def.Flying && !e.Def.IsPet && InZone(ZoneType.Web, e) >= 0;

    /// <summary>Brings the owner's units from the area to the one who called them. They keep their places.</summary>
    private void Bring(Zone z)
    {
        if (Get(z.Caller) is not { } to || to.Owner != z.Owner) return;
        foreach (Entity e in InArea(z.Pos, z.Radius))
        {
            if (e == to || e.Owner != z.Owner || !e.IsUnit || e.Phantom || e.Burrowed || e.Stasis > 0 || e.Forming || e.Inside || e.Def.IsLaunched || e.Def.IsMine || e.Def.SpeedPerTick == Fix.Zero) continue;
            FixVec2 from = e.Pos, at = Clamp(to.Pos + (e.Pos - z.Pos));
            if (!e.Def.Flying && Occupancy[CellOf(at)] != 0) { int open = NearestOpenCell(CellOf(to.Pos)); at = CellCenter(open % N, open / N); }
            e.Pos = e.PrevPos = at;
            e.OrderQueue.Clear();
            Begin(e, default);
            Events.Add(new SimEvent { Type = SimEventType.Recalled, Entity = e.Id, Owner = e.Owner, Def = e.Def, From = from, To = at });
        }
    }
}
