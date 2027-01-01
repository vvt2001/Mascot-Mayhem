using System;
using System.Collections.Generic;

namespace Game.Sim;

// Upgrades, energy, abilities and everything that lingers on a unit or an area.
public sealed partial class Sim
{
    /// <summary>Clouds, searchlights and missiles on their way.</summary>
    public readonly List<Zone> Zones = [];
    /// <summary>Shots in the air, oldest first.</summary>
    public readonly List<Shell> Shells = [];
    private static readonly Fix EnergyPerTick = Fix.FromRaw(2048), RegenerationPerTick = Fix.FromRaw(1024), Three = Fix.FromInt(3);
    /// <summary>In the last seconds nothing can stop a missile any more.</summary>
    private const int NukeCommitted = 72;
    private const int MaxAcid = 9, AcidTicks = 720, BuildingDetection = 7;

    // ---- Upgrades ----

    /// <summary>What this unit is like with its owner's upgrades.</summary>
    public Stats StatsOf(Entity e) => e.Owner < 0 ? _wild[e.Def.Index] : Players[e.Owner].Stats[e.Def.Index];

    /// <summary>Call after changing a player's upgrade levels.</summary>
    public void Recalculate(Player p)
    {
        foreach (EntityDef d in Data.Entities)
        {
            var s = new Stats
            {
                Speed = d.SpeedPerTick, Armor = d.Armor, Sight = d.Sight, Range = d.Weapon?.Range ?? Fix.Zero, AirRange = d.AirWeapon?.Range ?? Fix.Zero,
                MaxEnergy = d.Energy ? Fix.FromInt(200) : Fix.Zero, Cargo = p.Has(d.CargoNeeds) ? d.Cargo : 0,
                WeaponLevel = Level(d.Weapon), AirWeaponLevel = Level(d.AirWeapon), ArmorLevel = d.ArmorUpgrade < 0 ? 0 : p.Levels[d.ArmorUpgrade],
            };
            s.Armor += Fix.FromInt(s.ArmorLevel);
            s.Hangar = d.Hangar;
            foreach (UpgradeDef u in Data.Upgrades)
            {
                if (u.Shields && d.MaxShield > Fix.Zero && Data.Entities[u.Building].Faction == d.Faction) s.ShieldLevel = p.Levels[u.Index];
                if (p.Levels[u.Index] == 0 || Array.IndexOf(u.Units, d.Index) < 0) continue;
                s.Speed = s.Speed * Fix.FromInt(u.SpeedPercent) / Fix.FromInt(100);
                s.Armor += u.Armor;
                s.Range += u.Range;
                s.AirRange += d.AirWeapon == d.Weapon ? u.Range : u.AirRange;
                s.Sight += u.Sight;
                s.Hangar += u.Hangar;
                s.MaxEnergy += Fix.FromInt(u.Energy);
                if (u.CooldownTicks > 0) s.Cooldown = u.CooldownTicks;
            }
            AddBoon(p, d, ref s);
            p.Stats[d.Index] = s;
        }

        int Level(WeaponDef? w) => w == null || w.Upgrade < 0 ? 0 : p.Levels[w.Upgrade];
    }

    /// <summary>The building still missing for the next level, or -1.</summary>
    public int ResearchNeeds(int player, UpgradeDef u)
    {
        int level = Players[player].Levels[u.Index];
        int needs = level < u.Levels ? u.Requires[level] : -1;
        return needs >= 0 && !Owns(player, needs) ? needs : -1;
    }

    public bool CanResearch(Entity b, UpgradeDef u)
    {
        Player p = Players[b.Owner];
        return b is { IsBuilding: true, Complete: true, Research: 0, MorphTo: 0, Shift: 0, Unpowered: false } && Array.IndexOf(b.Def.Researches, u.Index) >= 0
            && p.Levels[u.Index] < u.Levels && !p.Researching[u.Index] && ResearchNeeds(b.Owner, u) < 0;
    }

    private void Research(Player p, Entity b, UpgradeDef u)
    {
        int level = p.Levels[u.Index];
        if (!CanResearch(b, u) || p.Minerals < u.CostAt(level) || p.Gas < u.GasAt(level)) return;
        p.Minerals -= u.CostAt(level);
        p.Gas -= u.GasAt(level);
        p.Researching[u.Index] = true;
        b.Research = u.Index + 1;
        b.ResearchProgress = 0;
    }

    private void StopResearch(Entity b, bool refund)
    {
        if (b.Research == 0) return;
        Player p = Players[b.Owner];
        UpgradeDef u = Data.Upgrades[b.Research - 1];
        int level = p.Levels[u.Index];
        if (refund) { p.Minerals += u.CostAt(level); p.Gas += u.GasAt(level); }
        p.Researching[u.Index] = false;
        b.Research = b.ResearchProgress = 0;
    }

    private void ContinueResearch(Entity b)
    {
        if (b.Research == 0) return;
        Player p = Players[b.Owner];
        UpgradeDef u = Data.Upgrades[b.Research - 1];
        if ((b.ResearchProgress += Pace(p.Boon.Research)) < u.TicksAt(p.Levels[u.Index])) return;
        p.Levels[u.Index]++;
        p.Researching[u.Index] = false;
        b.Research = b.ResearchProgress = 0;
        Recalculate(p);
        Events.Add(new SimEvent { Type = SimEventType.ResearchDone, Entity = b.Id, Owner = b.Owner, Def = b.Def, What = u.Index, From = b.Pos, To = b.Pos });
    }

    // ---- What effects do to a unit ----

    private static Fix SpeedOf(Entity e, in Stats s)
    {
        Fix v = s.Speed;
        if (e.Stim > 0) v += v * Half;
        if (e.Ensnare > 0) v = v * Half;
        return v;
    }

    private int CooldownOf(Entity e, WeaponDef w)
    {
        int c = StatsOf(e).Cooldown is > 0 and var faster ? faster : w.Cooldown;
        if (e.Stim > 0) c = (c + 1) / 2;
        if (e.Ensnare > 0) c += c / 4;
        if (e.Acid > 0) c += e.Acid * Math.Max(3, c / 8);
        return c;
    }

    private void Statuses()
    {
        for (int i = 0; i < SlotCount; i++)
        {
            Entity e = Entities[i];
            if (!e.Alive || e.Owner < 0) continue;
            if (e.Complete && e.Hp < e.Def.MaxHp && Players[e.Owner].Boon.Mend is > 0 and var mend) e.Hp = Fix.Min(e.Def.MaxHp, e.Hp + Percent(e.Def.MaxHp, mend) / Fix.FromInt(TicksPerSecond));
            if (e.Complete && e.Hp < e.Def.MaxHp && e.Def.Faction >= 0 && Data.Factions[e.Def.Faction].Regenerates) e.Hp = Fix.Min(e.Def.MaxHp, e.Hp + RegenerationPerTick);
            if (e.Complete && e.Shield < e.Def.MaxShield) e.Shield = Fix.Min(e.Def.MaxShield, e.Shield + ShieldPerTick);
            if (Burns(e) && (e.Hp -= BurnPerTick) <= Fix.Zero) { Fall(e); continue; }
            if (e.Def.Energy && e.Complete && !e.Forming)
            {
                if (e.Cloaked)
                {
                    e.Energy -= DrainOf(e.Def);
                    if (e.Energy <= Fix.Zero) { e.Energy = Fix.Zero; e.Cloaked = false; }
                }
                else e.Energy = Fix.Min(StatsOf(e).MaxEnergy, e.Energy + EnergyPerTick);
            }
            if (e.Stim > 0) e.Stim--;
            if (e.Ensnare > 0) e.Ensnare--;
            if (e.Lockdown > 0) e.Lockdown--;
            if (e.Stasis > 0) e.Stasis--;
            if (e.Stun > 0) e.Stun--;
            if (e.MatrixTime > 0 && --e.MatrixTime == 0) e.Matrix = Fix.Zero;
            if (e.AcidTime > 0 && --e.AcidTime == 0) e.Acid = 0;
            if (e.Plague > 0)
            {
                e.Plague--;
                AbilityDef a = AbilityOf(AbilityKind.Plague);
                Fix left = e.Hp - a.Amount / Fix.FromInt(a.Ticks);
                if (e.Hp > Fix.One) e.Hp = Fix.Max(Fix.One, left);
            }
            if (e.Irradiate > 0) { e.Irradiate--; Radiate(e); }
            if (e.Life > 0 && --e.Life == 0) Vanish(e);
            // Any spell at all tears a phantom apart.
            else if (e.Phantom && (e.Matrix > Fix.Zero || e.Stim > 0 || e.Ensnare > 0 || e.Plague > 0 || e.Irradiate > 0 || e.Parasites != 0 || e.Blind || e.Disabled)) Vanish(e);
        }
    }

    private static Fix DrainOf(EntityDef d, Sim s)
    {
        foreach (int a in d.Abilities) if (s.Data.Abilities[a].Kind == AbilityKind.Cloak) return s.Data.Abilities[a].Drain;
        return Fix.Zero;
    }
    private Fix DrainOf(EntityDef d) => DrainOf(d, this);

    private AbilityDef AbilityOf(AbilityKind kind)
    {
        foreach (AbilityDef a in Data.Abilities) if (a.Kind == kind) return a;
        throw new InvalidOperationException($"No ability {kind}");
    }

    /// <summary>The carrier may be a machine; only living things around it get hurt.</summary>
    private void Radiate(Entity e)
    {
        AbilityDef a = AbilityOf(AbilityKind.Irradiate);
        Fix damage = a.Amount / Fix.FromInt(a.Ticks);
        if (e.Container != 0) { if ((e.Def.Tags & Tags.Organic) != 0) Burn(e, damage, e.Irradiator); return; }
        int c = CellOf(e.Pos), bx = c % N / Bucket, by = c / N / Bucket, r = 1;
        for (int y = Math.Max(0, by - r); y <= Math.Min(B - 1, by + r); y++)
            for (int x = Math.Max(0, bx - r); x <= Math.Min(B - 1, bx + r); x++)
                for (int i = _bucketHead[y * B + x]; i >= 0; i = _bucketNext[i])
                {
                    Entity o = Entities[i];
                    if (!o.Alive || o.Def.IsPet || (o.Def.Tags & Tags.Organic) == 0 || o != e && (o.Inside || o.Burrowed || EdgeDistance(e, o) > a.Radius)) continue;
                    Burn(o, damage, e.Irradiator);
                }
    }

    // ---- Areas ----

    private void UpdateZones()
    {
        if (Tick % 8 == 0 && Zones.Exists(z => z.Type == ZoneType.Storm)) Rain();
        for (int i = Zones.Count - 1; i >= 0; i--)
        {
            Zone z = Zones[i];
            z.Left--;
            if (z.Type == ZoneType.Nuke)
            {
                // The caller has to keep pointing at the target.
                bool guided = Get(z.Caller) is { Order.Type: OrderType.Nuke, Disabled: false, Container: 0 };
                if (z.Left > NukeCommitted && !guided) { Zones.RemoveAt(i); continue; }
                if (z.Left <= 0) Explode(z);
            }
            if (z.Type == ZoneType.Recall && z.Left <= 0) Bring(z);
            if (z.Left <= 0) Zones.RemoveAt(i);
            else Zones[i] = z;
        }
    }

    private void Explode(Zone z)
    {
        AbilityDef a = AbilityOf(AbilityKind.Nuke);
        for (int i = 0; i < SlotCount; i++)
        {
            Entity e = Entities[i];
            if (!e.Alive || e.Owner < 0 || e.Container != 0) continue;
            Fix d = DistanceTo(z.Pos, e), near = a.Radius * Half;
            if (d > a.Radius) continue;
            Fix damage = Fix.Max(a.Amount, e.Def.Toughness * Fix.FromInt(2) / Three);
            if (d > near) damage = damage * Half;
            if (d > near + near * Half) damage = damage * Half;
            Strike(e, damage, DamageType.Explosive, 1, Fix.One, z.Owner);
        }
        Events.Add(new SimEvent { Type = SimEventType.NukeLanded, Owner = z.Owner, Def = Data.Entities[Data.Mineral], From = z.Pos, To = z.Pos, What = a.Index });
    }

    private static Fix DistanceTo(FixVec2 p, Entity e) =>
        e.IsUnit ? Fix.Max(Fix.Zero, (e.Pos - p).Length - e.Def.Radius) : e.Aloft ? RectDistance(p, e.Pos, e.Def) : RectDistance(p, e.CellX, e.CellY, e.Def);

    /// <summary>Under an ink cloud, where shots cannot reach ground units.</summary>
    public bool InSwarm(FixVec2 p)
    {
        foreach (Zone z in Zones) if (z.Type == ZoneType.Swarm && (z.Pos - p).LengthSquared <= z.Radius * z.Radius) return true;
        return false;
    }

    // ---- Using abilities ----

    /// <summary>Does the unit know this ability by now?</summary>
    public bool Knows(Entity e, AbilityDef a) => Array.IndexOf(e.Def.Abilities, a.Index) >= 0 && Players[e.Owner].Has(a.Needs);

    /// <summary>Could it be used right now, apart from the target?</summary>
    public bool Ready(Entity e, AbilityDef a)
    {
        if (!e.Alive || !e.Complete || e.Container != 0 || e.MorphTo != 0 || e.Disabled || e.Phantom || e.Forming || e.Unpowered || !Knows(e, a) || e.Energy < a.Energy) return false;
        return a.Kind switch
        {
            AbilityKind.Burrow => e.Shift == 0 && !e.Burrowed,
            AbilityKind.Siege => e.Shift == 0,
            AbilityKind.Stim => e.Hp > a.Health,
            AbilityKind.Cloak => !e.Cloaked,
            AbilityKind.Mine => e.Mines > 0,
            AbilityKind.Nuke => LoadedSilo(e.Owner) != null && !e.Burrowed,
            _ => !e.Burrowed,
        };
    }

    public Entity? LoadedSilo(int player)
    {
        for (int i = 0; i < SlotCount; i++) if (Entities[i] is { Alive: true, Loaded: true, Unpowered: false } s && s.Owner == player) return s;
        return null;
    }

    public bool ValidTarget(Entity e, AbilityDef a, Entity? t)
    {
        if (t == null || t == e || t.IsResource || t.Inside || t.Stasis > 0 || t.Def.IsShot || !IsVisible(e.Owner, t)) return false;
        if (t.Def.IsPet) return false;   // no trick works on a pet
        bool own = t.Owner == e.Owner, foe = Hostile(e.Owner, t.Owner), organic = (t.Def.Tags & Tags.Organic) != 0, machine = (t.Def.Tags & Tags.Mechanical) != 0;
        return a.Kind switch
        {
            AbilityKind.Parasite or AbilityKind.Blind => foe && t.IsUnit,
            AbilityKind.Broodling => foe && t.IsUnit && !t.Def.Flying && (organic || machine) && (t.Def.Tags & Tags.Robotic) == 0,
            AbilityKind.Hallucinate => t is { IsUnit: true, Def: { IsLaunched: false, IsMine: false } },
            AbilityKind.Feedback => foe && t is { IsUnit: true, Def.Energy: true, Phantom: false },
            AbilityKind.MindControl => foe && t is { IsUnit: true, Def: { IsLaunched: false, IsMine: false } },
            AbilityKind.Lockdown => foe && t.IsUnit && machine,
            AbilityKind.Infest => foe && t.IsBuilding && t.Complete && Data.Entities[a.Into].FormOf == t.Def.Index && t.Hp + t.Hp < t.Def.MaxHp,
            AbilityKind.Consume => own && t.IsUnit && !t.Def.Flying && organic,
            AbilityKind.Repair => own && machine && t.Complete && t.Hp < t.Def.MaxHp,
            AbilityKind.Restore or AbilityKind.Matrix => !foe && t.IsUnit,
            AbilityKind.Irradiate => t.IsUnit,
            AbilityKind.Yamato => foe,
            _ => false,
        };
    }

    private void Cast(Command c)
    {
        if ((uint)c.Def >= Data.Abilities.Length) return;
        AbilityDef a = Data.Abilities[c.Def];
        Entity? t = Get(c.Target);
        FixVec2 pos = a.Target == AbilityTarget.Unit && t != null ? t.Pos : Clamp(c.Pos);
        if (a.Kind == AbilityKind.Merge) { Pair(c, a); return; }
        Entity? best = null;
        bool bestBusy = false;
        Fix bestD = Fix.Zero;
        foreach (int id in c.Units)
        {
            if (Get(id) is not { } e || e.Owner != c.Player) continue;
            if (c.Off)
            {
                if (a.Kind == AbilityKind.Cloak && Knows(e, a)) e.Cloaked = false;
                if (a.Kind == AbilityKind.Burrow && Knows(e, a) && e is { Burrowed: true, Shift: 0 }) { e.Burrowed = false; e.Shift = a.Ticks; Begin(e, default); }
                continue;
            }
            if (!Ready(e, a)) continue;
            if (a.Target == AbilityTarget.None) { UseOnSelf(e, a); continue; }
            if (a.Target == AbilityTarget.Unit && !ValidTarget(e, a, t)) continue;
            if (a.Kind == AbilityKind.Repair) { Give(e, new Order { Type = OrderType.Repair, Target = t!.Id }, c.Queued); continue; }
            // One caster is enough: the closest that is not already casting something.
            bool busy = e.Order.Type is OrderType.Cast or OrderType.Nuke;
            Fix d = (e.Pos - pos).LengthSquared;
            if (best == null || bestBusy && !busy || busy == bestBusy && d < bestD) { best = e; bestBusy = busy; bestD = d; }
        }
        if (best == null) return;
        if (best.IsBuilding) Execute(best, a, t, pos);
        else Give(best, new Order { Type = OrderType.Cast, Def = a.Index, Target = c.Target, Goal = pos, Slot = pos }, c.Queued || bestBusy);
    }

    private void UseOnSelf(Entity e, AbilityDef a)
    {
        e.Energy -= a.Energy;
        switch (a.Kind)
        {
            case AbilityKind.Stim: e.Hp -= a.Health; e.Stim = a.Ticks; break;
            case AbilityKind.Cloak: e.Cloaked = true; e.Detected = 0; break;
            case AbilityKind.Burrow: e.OrderQueue.Clear(); Begin(e, default); e.Burrowed = true; e.Detected = 0; e.Shift = a.Ticks; break;
            case AbilityKind.Recharge: CallToRecharge(e); break;
            case AbilityKind.Siege: e.OrderQueue.Clear(); Begin(e, default); e.Def = Data.Entities[a.Into]; e.Shift = a.Ticks; break;
        }
        Events.Add(new SimEvent { Type = SimEventType.Cast, Entity = e.Id, Owner = e.Owner, Def = e.Def, What = a.Index, From = e.Pos, To = e.Pos });
    }

    /// <summary>Walks into range, then casts.</summary>
    private void GoCast(Entity e)
    {
        AbilityDef a = Data.Abilities[e.Order.Def];
        Entity? t = Get(e.Order.Target);
        bool onUnit = a.Target == AbilityTarget.Unit;
        if (!Ready(e, a) || onUnit && !ValidTarget(e, a, t)) { NextOrder(e); return; }
        Fix d = onUnit ? EdgeDistance(e, t!) : (e.Order.Goal - e.Pos).Length;
        // Once it charges, the target does not get away by leaving the range, but by getting out of sight
        if (d > a.Range && e.Charge == 0)
        {
            if (onUnit) Chase(e, t!);
            else Steer(e, e.Order.Goal, e.Order.Goal, Fix.Zero, 0);
            // A mine that cannot be brought all the way is laid as close as possible.
            if (a.Kind != AbilityKind.Mine || ++e.StuckCount < 400) return;
        }
        FixVec2 pos = onUnit ? t!.Pos : e.Order.Goal;
        if (a.Kind == AbilityKind.Nuke)
        {
            Execute(e, a, t, pos);
            Begin(e, new Order { Type = OrderType.Nuke, Goal = pos, Slot = pos });
            return;
        }
        if (a.Kind == AbilityKind.Yamato)
        {
            if (e.Charge == 0) { e.Charge = a.Ticks; return; }
            if (--e.Charge > 0) return;
        }
        Execute(e, a, t, pos);
        NextOrder(e);
    }

    private void Execute(Entity e, AbilityDef a, Entity? t, FixVec2 pos)
    {
        e.Energy -= a.Energy;
        Events.Add(new SimEvent { Type = SimEventType.Cast, Entity = e.Id, Target = t?.Id ?? 0, Owner = e.Owner, Def = e.Def, Air = t?.Def.Flying ?? false, What = a.Index, From = e.Pos, To = pos });
        switch (a.Kind)
        {
            case AbilityKind.Parasite: t!.Parasites |= 1 << e.Owner; break;
            case AbilityKind.Blind: t!.Blind = true; break;
            case AbilityKind.Lockdown: t!.Lockdown = a.Ticks; t.Windup = 0; break;
            case AbilityKind.Matrix: t!.Matrix = a.Amount; t.MatrixTime = a.Ticks; break;
            case AbilityKind.Irradiate: t!.Irradiate = a.Ticks; t.Irradiator = e.Owner; break;
            case AbilityKind.Yamato: Strike(t!, a.Amount, DamageType.Explosive, 1, Fix.One, e.Owner); break;
            case AbilityKind.Feedback:
                Burn(t!, t!.Energy, e.Owner);
                t.Energy = Fix.Zero;
                break;
            case AbilityKind.MindControl:
                e.Shield = Fix.Zero;
                if (t!.Phantom) { Vanish(t); break; }
                Take(t, e.Owner);
                if (Array.IndexOf(t.Def.Abilities, a.Index) >= 0) t.Energy = Fix.Zero;
                break;
            case AbilityKind.Hallucinate:
                for (int k = 0; k < 2; k++)
                {
                    Entity copy = SpawnNear(t!.Def, e.Owner, t.Pos + new FixVec2(Fix.FromInt(k) - Half, Fix.Zero));
                    copy.Phantom = true;
                    copy.Life = a.Ticks;
                    copy.Ammo = t.Ammo;
                }
                break;
            case AbilityKind.Maelstrom:
                foreach (Entity o in InArea(pos, a.Radius))
                {
                    if (o == e || !o.IsUnit || o.Burrowed || o.Stasis > 0) continue;
                    if (o.Phantom) Vanish(o);
                    else if ((o.Def.Tags & Tags.Organic) != 0) { o.Stun = Math.Max(o.Stun, a.Ticks); o.Windup = 0; }
                }
                break;
            case AbilityKind.Stasis:
                foreach (Entity o in InArea(pos, a.Radius))
                    if (o != e && o is { IsUnit: true, Burrowed: false, Inside: false }) { o.Stasis = Math.Max(o.Stasis, a.Ticks); o.Windup = 0; }
                break;
            case AbilityKind.Storm: Zones.Add(new Zone { Type = ZoneType.Storm, Owner = e.Owner, Left = a.Ticks, Pos = pos, Radius = a.Radius }); break;
            case AbilityKind.Web: Zones.Add(new Zone { Type = ZoneType.Web, Owner = e.Owner, Left = a.Ticks, Pos = pos, Radius = a.Radius }); break;
            case AbilityKind.Recall: Zones.Add(new Zone { Type = ZoneType.Recall, Owner = e.Owner, Left = a.Ticks, Pos = pos, Radius = a.Radius, Caller = e.Id }); break;
            case AbilityKind.Restore:
                t!.Ensnare = t.Plague = t.Irradiate = t.Lockdown = t.Stun = t.Parasites = t.Acid = t.AcidTime = 0;
                t.Blind = false;
                break;
            case AbilityKind.Broodling:
                _damage[t!.Slot] += t.Hp + t.Matrix + t.Shell;
                t.Bane = e.Owner;
                for (int k = 0; k < 2; k++) SpawnNear(Data.Entities[a.Spawns], e.Owner, t.Pos + new FixVec2(Fix.FromInt(k) - Half, Fix.Zero));
                break;
            case AbilityKind.Consume:
                Vanish(t!);
                e.Energy = Fix.Min(StatsOf(e).MaxEnergy, e.Energy + a.Amount);
                break;
            case AbilityKind.Infest:
                StopResearch(t!, false);
                Events.Add(new SimEvent { Type = SimEventType.Taken, Entity = t!.Id, Owner = t.Owner, Def = t.Def, From = e.Pos, To = t.Pos });
                t.Owner = e.Owner; t.Def = Data.Entities[a.Into];
                t.TrainQueue.Clear(); t.TrainStarted = t.HasRally = false; t.TrainProgress = t.RallyTarget = 0;
                break;
            case AbilityKind.Ensnare:
                foreach (Entity o in InArea(pos, a.Radius)) if (o.IsUnit && !o.Burrowed && o.Stasis == 0) { o.Ensnare = a.Ticks; o.Stim = 0; }
                break;
            case AbilityKind.Plague:
                foreach (Entity o in InArea(pos, a.Radius)) if (o.Stasis == 0) o.Plague = a.Ticks;
                break;
            case AbilityKind.Emp:
                foreach (Entity o in InArea(pos, a.Radius))
                {
                    if (o == e || o.Stasis > 0) continue;
                    if (o.Phantom) Vanish(o);
                    o.Energy = o.Shield = Fix.Zero;
                }
                break;
            case AbilityKind.Swarm: Zones.Add(new Zone { Type = ZoneType.Swarm, Owner = e.Owner, Left = a.Ticks, Pos = pos, Radius = a.Radius }); break;
            case AbilityKind.Scan:
                Zones.Add(new Zone { Type = ZoneType.Scan, Owner = e.Owner, Left = a.Ticks, Pos = pos, Radius = a.Radius });
                UpdateVision();
                break;
            case AbilityKind.Nuke:
                LoadedSilo(e.Owner)!.Loaded = false;
                Zones.Add(new Zone { Type = ZoneType.Nuke, Owner = e.Owner, Left = a.Ticks, Pos = pos, Radius = a.Radius, Caller = e.Id });
                Events.Add(new SimEvent { Type = SimEventType.NukeLaunched, Entity = e.Id, Owner = e.Owner, Def = e.Def, What = a.Index, From = e.Pos, To = pos });
                break;
            case AbilityKind.Mine:
                e.Mines--;
                Entity mine = SpawnNear(Data.Entities[a.Spawns], e.Owner, e.Pos);
                mine.Shift = 30;
                break;
        }
    }

    private readonly List<Entity> _area = [];
    /// <summary>Everyone inside a circle, friend or foe, but not who sits in a transport.</summary>
    private List<Entity> InArea(FixVec2 pos, Fix radius)
    {
        _area.Clear();
        for (int i = 0; i < SlotCount; i++)
            if (Entities[i] is { Alive: true, Owner: >= 0, Container: 0 } e && DistanceTo(pos, e) <= radius) _area.Add(e);
        return _area;
    }

    // ---- Standing jobs ----

    /// <summary>A mine digs in, waits, and runs at the first enemy on the ground that comes close.</summary>
    private void Lurk(Entity e)
    {
        WeaponDef w = e.Def.Weapon!;
        if (e.Order.Type == OrderType.Attack)
        {
            Entity? t = Get(e.Order.Target);
            if (t == null || t.Inside || t.Burrowed || t.Stasis > 0 || !IsVisible(e.Owner, t) || EdgeDistance(e, t) > Fix.FromInt(8)) { Begin(e, default); e.Shift = 20; return; }
            if (EdgeDistance(e, t) <= w.Range) Hit(e, t);
            else Chase(e, t);
            return;
        }
        e.Burrowed = true;
        if ((Tick + e.Slot) % 4 != 0) return;
        Entity? prey = null;
        Fix best = Three;
        int c = CellOf(e.Pos), bx = c % N / Bucket, by = c / N / Bucket, r = 3;
        for (int y = Math.Max(0, by - r); y <= Math.Min(B - 1, by + r); y++)
            for (int x = Math.Max(0, bx - r); x <= Math.Min(B - 1, bx + r); x++)
                for (int i = _bucketHead[y * B + x]; i >= 0; i = _bucketNext[i])
                {
                    Entity o = Entities[i];
                    if (!o.Alive || o.Def.IsPet || Allied(e.Owner, o.Owner) || o.Inside || o.Burrowed || o.Def.Flying || o.Stasis > 0 || o.Def.IsShot || (o.Def.Tags & Tags.Hover) != 0 || !IsVisible(e.Owner, o)) continue;
                    Fix d = EdgeDistance(e, o);
                    if (d < best || d == best && prey != null && o.Id < prey.Id) { best = d; prey = o; }
                }
        if (prey == null) return;
        e.Burrowed = false;
        Begin(e, new Order { Type = OrderType.Attack, Target = prey.Id });
    }

    private void Repair(Entity e)
    {
        Entity? t = Get(e.Order.Target);
        if (t == null || !ValidTarget(e, AbilityOf(AbilityKind.Repair), t)) { NextOrder(e); return; }
        if (EdgeDistance(e, t) > Reach) { SteerTo(e, t); return; }
        // A complete repair takes as long as building it and costs a quarter of the price.
        Player p = Players[e.Owner];
        Fix ticks = Fix.FromInt(4 * Math.Max(1, t.Def.BuildTicks));
        e.BillMinerals += Fix.FromInt(t.Def.Cost) / ticks;
        e.BillGas += Fix.FromInt(t.Def.Gas) / ticks;
        if (e.BillMinerals >= Fix.One) { if (p.Minerals < 1) { NextOrder(e); return; } p.Minerals--; e.BillMinerals -= Fix.One; }
        if (e.BillGas >= Fix.One) { if (p.Gas < 1) { NextOrder(e); return; } p.Gas--; e.BillGas -= Fix.One; }
        t.Hp = Fix.Min(t.Def.MaxHp, t.Hp + t.Def.MaxHp / Fix.FromInt(Math.Max(1, t.Def.BuildTicks)));
        if (Tick % 10 == 0) Events.Add(new SimEvent { Type = SimEventType.Heal, Entity = e.Id, Target = t.Id, Owner = e.Owner, Def = e.Def, From = e.Pos, To = t.Pos });
    }
}
