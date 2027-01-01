using System;

namespace Game.Sim;

public sealed partial class Sim
{
    private const int Bucket = 2;
    private readonly int B;
    private readonly int[] _bucketHead;
    private readonly int[] _bucketNext;
    /// <summary>Places of all buildings. One that is gone stays in it until the next tick.</summary>
    private readonly System.Collections.Generic.List<int> _standing = [];
    private readonly Fix[] _damage;
    private readonly FixVec2[] _push;
    private static readonly Fix Reach = Fix.FromMilli(300), AcquireRange = Fix.FromInt(8), MinDamage = Fix.FromMilli(500);

    private void BuildSpatialGrid()
    {
        Array.Fill(_bucketHead, -1);
        _standing.Clear();
        for (int i = SlotCount - 1; i >= 0; i--)
        {
            Entity e = Entities[i];
            if (!e.Alive) continue;
            if (e.IsBuilding) _standing.Add(i);
            if (!e.Roams || e.Container != 0) continue;
            int c = CellOf(e.Pos), b = c / N / Bucket * B + c % N / Bucket;
            _bucketNext[i] = _bucketHead[b];
            _bucketHead[b] = i;
        }
    }

    // ---- Buildings ----

    private void UpdateBuildings()
    {
        UpdatePower();
        for (int i = 0; i < SlotCount; i++)
        {
            Entity b = Entities[i];
            if (!b.Alive || !b.IsBuilding || b.Aloft) continue;
            if (b.Shift > 0) { b.Shift--; continue; }   // still settling down
            Player p = Players[b.Owner];
            if (!b.Complete)
            {
                if (Data.Factions[b.Def.Faction].BuilderStays && b.Def.AddonOf < 0)
                {
                    Entity? w = Get(b.Builder);
                    if (w == null || w.Order.Type != OrderType.Build || w.Order.Target != b.Id || EdgeDistance(w, b) > Reach) continue;
                }
                b.Progress++;
                // Starts at 10% health and gains the rest while building; damage taken stays.
                Fix gain = (b.Def.MaxHp - b.Def.MaxHp / Fix.FromInt(10)) / Fix.FromInt(b.Def.BuildTicks);
                b.Hp += gain;
                b.Shield = Fix.Min(b.Def.MaxShield, b.Shield + (b.Def.MaxShield - b.Def.MaxShield / Fix.FromInt(10)) / Fix.FromInt(b.Def.BuildTicks));
                if (b.Progress < b.Def.BuildTicks) continue;
                b.Complete = true;
                SeedCreep(b);
                // The last tick makes up for rounding, so an undamaged building ends at exactly full health.
                b.Hp += b.Def.MaxHp - b.Def.MaxHp / Fix.FromInt(10) - gain * Fix.FromInt(b.Def.BuildTicks);
                p.SupplyCap = Math.Min(MaxSupplyHalves, p.SupplyCap + b.Def.ProvidesHalves);
                p.Done.Built++;
                Events.Add(new SimEvent { Type = SimEventType.BuildingDone, Entity = b.Id, Owner = b.Owner, Def = b.Def, From = b.Pos, To = b.Pos });
                continue;
            }

            if (b.Unpowered) continue;
            Morph(b);
            ContinueResearch(b);
            if (b.Def.Larvae) { Grow(b); continue; }
            // A building that is putting up its add-on cannot train.
            if (b.TrainQueue.Count > 0 && b.MorphTo == 0 && AddonOn(b) is not { Complete: false }) Train(b, p);
        }
    }

    private void Train(Entity b, Player p)
    {
        EntityDef d = Data.Entities[b.TrainQueue[0]];
        if (!b.TrainStarted)
        {
            if (p.SupplyUsed + TrainSupply(d) > p.SupplyCap && TrainSupply(d) > 0) return;
            p.SupplyUsed += TrainSupply(d);
            b.TrainStarted = true;
            b.TrainProgress = 0;
        }
        if ((b.TrainProgress += Pace(p.Boon.Train)) < d.BuildTicks) return;
        b.TrainQueue.RemoveAt(0);
        b.TrainStarted = false;
        for (int k = 0; k < d.Count; k++) Produce(b, d, k);
    }

    private void Grow(Entity b)
    {
        int step = Pace(Players[b.Owner].Boon.Train);
        if (b.Larvae >= MaxLarvae) b.LarvaTimer = 0;
        else if ((b.LarvaTimer += step) >= LarvaTicks) { b.LarvaTimer = 0; b.Larvae++; }
        for (int k = 0; k < b.TrainQueue.Count;)
        {
            EntityDef d = Data.Entities[b.TrainQueue[k]];
            if ((b.Eggs[k] += step) < d.BuildTicks) { k++; continue; }
            b.TrainQueue.RemoveAt(k);
            b.Eggs.RemoveAt(k);
            for (int n = 0; n < d.Count; n++) Produce(b, d, n);
        }
    }

    private void Produce(Entity b, EntityDef d, int k)
    {
        if (d.IsMissile) { b.Loaded = true; return; }
        if (d.IsShot) { b.Ammo++; return; }
        if (d.IsLaunched)
        {
            Entity craft = Create(d, b.Owner, b.Pos);
            craft.Mother = craft.Container = b.Id;
            craft.Inside = true;
            return;
        }
        // Leave by the side facing the map centre.
        int side = b.CellY > N / 2 ? b.CellY - 1 : b.CellY + b.Def.Height;
        Entity u = SpawnNear(d, b.Owner, CellCenter(b.CellX + b.Def.Width / 2 - k, side));
        Players[b.Owner].Done.Made++;
        Events.Add(new SimEvent { Type = SimEventType.Spawn, Entity = u.Id, Owner = u.Owner, Def = d, From = u.Pos, To = u.Pos });
        if (d.IsWorker && b.RallyTarget != 0)
            Begin(u, new Order { Type = OrderType.Gather, Target = b.RallyTarget });
        else if (b.HasRally)
        {
            _group.Clear();
            _group.Add(u);
            GroupMove(b.Rally, OrderType.Move, false);
        }
    }

    private static readonly Fix FollowDistance = Fix.FromMilli(1500);

    // ---- Unit decisions ----

    private void UpdateUnit(Entity e)
    {
        e.Step = default;
        e.Inside = false;
        if (e.Shoved > 0)
        {
            e.Step = e.ShoveStep;
            if (--e.Shoved == 0) e.Afraid = false;
            return;
        }
        if (e.Disabled) { e.Inside = e.Container != 0; e.Charge = 0; return; }
        if (Morph(e)) return;
        if (e.Def.IsPet) { Guard(e); return; }
        if (e.Def.IsShot) { Roll(e); return; }
        if (e.Def.IsLaunched && !e.Phantom) { Fly(e); return; }
        if (e.Def.Launches >= 0 && !e.Phantom) Equip(e);
        if (e.Container != 0)
        {
            // Riding along. From inside a bunker it can shoot out.
            Entity carrier = Get(e.Container)!;
            e.Pos = carrier.Pos;
            e.Inside = true;
            if (carrier.IsBuilding) Defend(e);
            return;
        }
        if (e.Shift > 0)
        {
            if (--e.Shift > 0 || !e.Forming) return;
            e.Forming = false;
            Events.Add(new SimEvent { Type = SimEventType.Spawn, Entity = e.Id, Owner = e.Owner, Def = e.Def, From = e.Pos, To = e.Pos });
            return;
        }
        if (e.Def.IsMine) { Lurk(e); return; }
        if (e.Burrowed) { if (e.Def.AttacksBurrowed) Defend(e); return; }
        if (Striking(e)) return;
        bool rooted = e.Def.SpeedPerTick == Fix.Zero;

        switch (e.Order.Type)
        {
            case OrderType.None:
                if (e.Def.Heal > Fix.Zero) { Nurse(e, true); break; }
                if (!e.Def.IsWorker && Acquire(e, rooted ? null : AcquireRange) is { } idleTarget) { e.Foe = 0; Engage(e, idleTarget, true); }
                else if (e.Foe != 0) Help(e);
                break;
            case OrderType.Hold:
                if (e.Def.Heal > Fix.Zero) { Nurse(e, false); break; }
                if (Acquire(e, null) is { } holdTarget) Engage(e, holdTarget, false);
                break;
            case OrderType.Move:
                if (e.Order.Target != 0) Follow(e);
                else Travel(e);
                break;
            case OrderType.AttackMove:
            case OrderType.Patrol:
                if (e.Def.Heal > Fix.Zero && Nurse(e, true)) break;
                if (Acquire(e, AcquireRange) is { } moveTarget) Engage(e, moveTarget, true);
                else Travel(e);
                break;
            case OrderType.Attack:
                Entity? t = Get(e.Order.Target);
                if (t == null || !IsVisible(e.Owner, t) || !CanHit(e, t) || !Attackable(e.Owner, t) || rooted && !Reaches(e, t) || e.Def.Launches >= 0 && Stock(e) == 0) NextOrder(e);
                else Engage(e, t, true);
                break;
            case OrderType.Gather: Gather(e); break;
            case OrderType.Build: Build(e); break;
            case OrderType.Load: Board(e); break;
            case OrderType.Cast: GoCast(e); break;
            case OrderType.Repair: Repair(e); break;
            case OrderType.Merge: Merge(e); break;
            case OrderType.Recharge: Recharge(e); break;
            case OrderType.Land: Land(e); break;
            case OrderType.Nuke:
                if (!Zones.Exists(z => z.Caller == e.Id)) NextOrder(e);
                break;
            case OrderType.Unload:
                Steer(e, e.Order.Goal, e.Order.Goal, Fix.Zero, 0);
                if ((e.Order.Goal - e.Pos).LengthSquared >= Fix.FromMilli(40)) break;
                Unload(e);
                NextOrder(e);
                break;
        }
    }

    /// <summary>For whoever stands still and shoots: defence buildings and units in a bunker.</summary>
    private void Defend(Entity e)
    {
        if (!e.Unpowered && !Striking(e) && Acquire(e, null) is { } t) Engage(e, t, false);
    }

    /// <summary>Counts down the weapon. True while a blow is on its way.</summary>
    private bool Striking(Entity e)
    {
        if (e.Cooldown > 0) e.Cooldown--;
        if (e.Windup == 0) return false;
        Entity? t = Get(e.Target);
        // The target may have taken off, or landed, in the meantime.
        if (t == null || t.Inside || !IsVisible(e.Owner, t) || e.Def.WeaponAgainst(t.Def) == null) { e.Windup = 0; return false; }
        if (--e.Windup == 0) Hit(e, t);
        return true;
    }

    /// <summary>Walks to the closest wounded friend and heals. False when everybody nearby is fine.</summary>
    private bool Nurse(Entity e, bool walk)
    {
        if (e.Energy < Fix.One || e.Phantom) { e.Target = 0; return false; }
        Entity? best = Get(e.Target);
        if (best != null && (!Allied(e.Owner, best.Owner) || best.Inside || best.Stasis > 0 || best.Hp >= best.Def.MaxHp || EdgeDistance(e, best) > AcquireRange)) best = null;
        if (best == null && (Tick + e.Slot) % 5 == 0)
        {
            Fix bestD = Fix.Zero;
            int c = CellOf(e.Pos), bx = c % N / Bucket, by = c / N / Bucket, r = 5;
            for (int y = Math.Max(0, by - r); y <= Math.Min(B - 1, by + r); y++)
                for (int x = Math.Max(0, bx - r); x <= Math.Min(B - 1, bx + r); x++)
                    for (int i = _bucketHead[y * B + x]; i >= 0; i = _bucketNext[i])
                    {
                        Entity o = Entities[i];
                        if (o == e || !Allied(e.Owner, o.Owner) || o.Inside || o.Stasis > 0 || o.Def.Flying || (o.Def.Tags & Tags.Organic) == 0 || o.Hp >= o.Def.MaxHp) continue;
                        Fix d = EdgeDistance(e, o);
                        if (d > (walk ? AcquireRange : Fix.One) || best != null && (d > bestD || d == bestD && o.Id > best.Id)) continue;
                        best = o;
                        bestD = d;
                    }
        }
        e.Target = best?.Id ?? 0;
        if (best == null) return false;
        if (EdgeDistance(e, best) > Fix.One) { if (walk) SteerTo(e, best); return walk; }
        best.Hp = Fix.Min(best.Def.MaxHp, best.Hp + e.Def.Heal);
        e.Energy -= e.Def.Heal * Half;   // two health for each point of energy
        if (Tick % 8 == 0) Events.Add(new SimEvent { Type = SimEventType.Heal, Entity = e.Id, Target = best.Id, Owner = e.Owner, Def = e.Def, From = e.Pos, To = best.Pos });
        return true;
    }

    private void Board(Entity e)
    {
        Entity? carrier = Get(e.Order.Target);
        if (carrier is { Def.IsTunnel: true }) { Crawl(e, carrier); return; }
        if (!CanBoard(e, carrier)) { NextOrder(e); return; }
        if (EdgeDistance(e, carrier!) > Reach) { Chase(e, carrier!); return; }
        e.OrderQueue.Clear();
        Begin(e, default);
        e.Container = carrier!.Id;
        e.Pos = carrier.Pos;
        e.Inside = true;
    }

    /// <summary>Stays close to one of its own until told otherwise.</summary>
    private void Follow(Entity e)
    {
        Entity? leader = Get(e.Order.Target);
        if (leader == null || leader.Container != 0 || !Allied(e.Owner, leader.Owner)) { NextOrder(e); return; }
        if (EdgeDistance(e, leader) > FollowDistance) Chase(e, leader);
    }

    private void Travel(Entity e)
    {
        ref Order o = ref e.Order;
        Steer(e, o.Goal, o.Slot, o.GroupRadius, 0);
        if ((o.Slot - e.Pos).LengthSquared < Fix.FromMilli(40)) { NextOrder(e); return; }
        // Units jammed against others near the goal count as arrived, or they would shove forever.
        if ((Tick + e.Slot) % 10 != 0) return;
        Fix expected = SpeedOf(e, StatsOf(e)) * Fix.FromInt(3);
        if ((e.Pos - e.StuckPos).LengthSquared < expected * expected) e.StuckCount++;
        else e.StuckCount = 0;
        e.StuckPos = e.Pos;
        Fix near = o.GroupRadius + Fix.FromInt(2);
        if (e.StuckCount >= 2 && (o.Goal - e.Pos).LengthSquared < near * near || e.StuckCount >= 12) NextOrder(e);
    }

    /// <summary>Distance between the edges of a unit and any entity. Negative when overlapping.</summary>
    public static Fix EdgeDistance(Entity unit, Entity other)
    {
        if (other.IsUnit) return (other.Pos - unit.Pos).Length - unit.Def.Radius - other.Def.Radius;
        return DistanceTo(unit.Pos, other) - unit.Def.Radius;
    }

    private static Fix RectDistance(FixVec2 p, int cx, int cy, EntityDef d)
    {
        Fix dx = Fix.Max(Fix.Zero, Fix.Max(Fix.FromInt(cx) - p.X, p.X - Fix.FromInt(cx + d.Width)));
        Fix dy = Fix.Max(Fix.Zero, Fix.Max(Fix.FromInt(cy) - p.Y, p.Y - Fix.FromInt(cy + d.Height)));
        return new FixVec2(dx, dy).Length;
    }

    /// <summary>For a building in the air, which stands on no cells.</summary>
    private static Fix RectDistance(FixVec2 p, FixVec2 center, EntityDef d)
    {
        Fix dx = Fix.Max(Fix.Zero, Fix.Abs(p.X - center.X) - Fix.FromInt(d.Width) * Half), dy = Fix.Max(Fix.Zero, Fix.Abs(p.Y - center.Y) - Fix.FromInt(d.Height) * Half);
        return new FixVec2(dx, dy).Length;
    }

    // ---- Combat ----

    /// <summary>Best target within maxRange, or within the reach of the weapon if that is null.</summary>
    private Entity? Acquire(Entity e, Fix? maxRange)
    {
        if (!e.Def.Armed || e.Def.AttacksBurrowed && !e.Burrowed || Webbed(e) || e.Def.Launches >= 0 && Stock(e) == 0) return null;
        Fix range = maxRange ?? Fix.Max(e.Def.Weapon is { } g ? RangeOf(e, g) : Fix.Zero, e.Def.AirWeapon is { } a ? RangeOf(e, a) : Fix.Zero);
        Entity? current = Get(e.Target);
        if (current != null && (!IsVisible(e.Owner, current) || !CanHit(e, current) || !Fights(e.Owner, current))) current = null;
        bool lost = current == null && e.Target != 0;
        // Fighters stay on a target they can hit; a building is dropped when something better shows up.
        if (current is { IsUnit: true } && Reaches(e, current)) return current;
        if (!lost && (Tick + e.Slot) % 5 != 0)
        {
            if (current != null && (EdgeDistance(e, current) > range || maxRange == null && !Reaches(e, current))) current = null;
            e.Target = current?.Id ?? 0;
            return current;
        }

        Entity? best = null;
        int bestPriority = -1;
        Fix bestDistance = Fix.Zero;
        int c = CellOf(e.Pos), bx = c % N / Bucket, by = c / N / Bucket, r = (int)(range.Raw >> Fix.Shift) / Bucket + 1;
        for (int y = Math.Max(0, by - r); y <= Math.Min(B - 1, by + r); y++)
            for (int x = Math.Max(0, bx - r); x <= Math.Min(B - 1, bx + r); x++)
                for (int i = _bucketHead[y * B + x]; i >= 0; i = _bucketNext[i])
                    if (Fights(e.Owner, Entities[i])) Consider(Entities[i]);
        if (bestPriority < 1)
            foreach (int i in _standing)   // in any order: Consider picks the same one
                if (Entities[i].Alive && Entities[i].IsBuilding && Hostile(e.Owner, Entities[i].Owner)) Consider(Entities[i]);
        e.Target = best?.Id ?? 0;
        return best;

        void Consider(Entity t)
        {
            int priority = t.IsBuilding && (!t.Def.Armed || t.Unpowered) ? 0 : t.Def.IsWorker || t.Def.IsLaunched || !t.Def.Armed && !t.Def.Energy ? 1 : 2;
            if (priority < bestPriority || t.Stasis > 0 || t.Def.IsShot || e.Def.WeaponAgainst(t.Def) is not { } w) return;
            Fix d = EdgeDistance(e, t);
            // Units pressed against each other are a little closer than zero.
            if (d > (maxRange ?? RangeOf(e, w)) || w.MinRange > Fix.Zero && d < w.MinRange || !t.Alive || !IsVisible(e.Owner, t)) return;
            if (priority > bestPriority || d < bestDistance || d == bestDistance && t.Id < best!.Id) { best = t; bestPriority = priority; bestDistance = d; }
        }
    }

    /// <summary>From inside a bunker the reach is longer: the wall is further out, and it stands a little higher.</summary>
    /// <summary>With upgrades, and farther from inside a bunker.</summary>
    public Fix RangeOf(Entity e, WeaponDef w)
    {
        Stats s = StatsOf(e);
        Fix range = w == e.Def.Weapon ? s.Range : s.AirRange;
        if (Omens.Count > 0 && e.Container == 0 && Inked(e) is { } near) return Fix.Min(range, near);
        return e.Container != 0 ? range + Fix.FromInt(2) : range;
    }

    /// <summary>Has a weapon for it and could use it now.</summary>
    public static bool CanHit(Entity e, Entity t) => e.Def.WeaponAgainst(t.Def) != null && !(e.Def.AttacksBurrowed && !e.Burrowed) && t.Stasis == 0 && !t.Def.IsShot;

    private bool Reaches(Entity e, Entity t)
    {
        WeaponDef w = e.Def.WeaponAgainst(t.Def)!;
        Fix d = EdgeDistance(e, t);
        return d <= RangeOf(e, w) && (w.MinRange == Fix.Zero || d >= w.MinRange);   // over a building the distance is below zero
    }

    /// <summary>Whoever stands idle around a victim, with it in sight, goes after the attacker.</summary>
    private void CallForHelp(Entity victim, Entity attacker)
    {
        if (!Hostile(victim.Owner, attacker.Owner) && (!attacker.Def.IsPet || victim.Owner < 0)) return;
        int c = CellOf(victim.Pos), bx = c % N / Bucket, by = c / N / Bucket, r = (HelpReach + 3) / Bucket + 1;   // and the size of the two
        for (int y = Math.Max(0, by - r); y <= Math.Min(B - 1, by + r); y++)
            for (int x = Math.Max(0, bx - r); x <= Math.Min(B - 1, bx + r); x++)
                for (int i = _bucketHead[y * B + x]; i >= 0; i = _bucketNext[i])
                {
                    Entity o = Entities[i];
                    if (!Allied(o.Owner, victim.Owner) || !o.Alive || !CanHelp(o, attacker) || Get(o.Foe) != null) continue;
                    if (EdgeDistance(o, victim) <= Fix.Max(AcquireRange, Fix.FromInt(Math.Min(HelpReach, StatsOf(o).Sight)))) o.Foe = attacker.Id;
                }
    }

    /// <summary>No sight is longer.</summary>
    private const int HelpReach = 14;

    private static bool CanHelp(Entity e, Entity foe) =>
        e.Order.Type == OrderType.None && !e.Def.IsWorker && e.Container == 0 && !e.Burrowed && e.Def.SpeedPerTick != Fix.Zero && CanHit(e, foe);

    /// <summary>Until the attacker is close enough to be found without help, dies or gets out of sight.</summary>
    private void Help(Entity e)
    {
        if (Get(e.Foe) is { } foe && CanHelp(e, foe) && IsVisible(e.Owner, foe)) Engage(e, foe, true);
        else e.Foe = 0;
    }

    private void Engage(Entity e, Entity t, bool chase)
    {
        WeaponDef w = e.Def.WeaponAgainst(t.Def)!;
        e.Target = t.Id;
        if (Reaches(e, t) && !Webbed(e))
        {
            if (e.Cooldown > 0) return;
            if (e.Def.Launches >= 0)
            {
                if (!Data.Entities[e.Def.Launches].IsShot || HasWay(e, t, w)) Launch(e, t, w);
                else if (chase) Chase(e, t);
                return;
            }
            e.Cooldown = CooldownOf(e, w);
            e.Windup = w.Windup;
        }
        else if (chase) Chase(e, t);
    }

    private void Chase(Entity e, Entity t)
    {
        // A flyer can hover over a cliff or a wall; walkers follow it along the ground as close as they can.
        FixVec2 goal = t.Pos;
        if (t.Def.Flying && !e.Def.Flying && Occupancy[CellOf(goal)] != 0)
        {
            int open = NearestOpenCell(CellOf(goal));
            goal = CellCenter(open % N, open / N);
        }
        Steer(e, goal, goal, Fix.Zero, t.IsUnit ? 0 : t.Id);
    }

    private void Hit(Entity e, Entity t)
    {
        WeaponDef w = e.Def.WeaponAgainst(t.Def)!;
        Events.Add(new SimEvent { Type = SimEventType.Attack, Entity = e.Id, Target = t.Id, Owner = e.Owner, Def = e.Def, Air = t.Def.Flying, From = e.Pos, To = t.Pos });
        if (w.Flight > 0)
        {
            Shells.Add(new Shell { Shooter = e.Id, Owner = e.Owner, Def = e.Def.Index, Target = t.Id, Left = w.Flight, From = e.Pos, At = t.Pos, Harmless = e.Phantom, Air = t.Def.Flying, Jumps = w.Bounces });
            return;
        }
        CallForHelp(t, Get(e.Mother) ?? e);
        if (w.Suicide) Vanish(e);
        if (!e.Phantom) Blow(e, w, t);
    }

    /// <summary>A shell follows its target and comes down even when the shooter is gone by then. If the target gets away, it hits the place where it was last.</summary>
    private void UpdateShells()
    {
        if (Shells.Count == 0) return;
        int flying = Shells.Count;   // those that jump on join the end of the list
        for (int i = 0; i < flying; i++)
        {
            Shell s = Shells[i];
            WeaponDef w = (s.Air ? Data.Entities[s.Def].AirWeapon : Data.Entities[s.Def].Weapon)!;
            Entity? t = Get(s.Target);
            if (t == null || t.Inside || t.Def.Flying != s.Air || (t.Pos - s.At).LengthSquared > Fix.FromInt(4)) (t, s.Target) = (null, 0);   // in a transport, taken off or landed, or suddenly far away
            else s.At = t.Pos;
            s.Left--;
            Shells[i] = s;
            if (s.Left > 0) continue;
            Events.Add(new SimEvent { Type = SimEventType.Impact, Entity = s.Shooter, Target = s.Target, Owner = s.Owner, Def = Data.Entities[s.Def], Air = s.Air, What = s.Bounced ? 1 : 0, From = s.From, To = s.At });
            Entity? e = Get(s.Shooter);
            if (e != null && e.Owner != s.Owner) e = null;
            if (e != null && t != null && !s.Bounced) CallForHelp(t, Get(e.Mother) ?? e);
            if (s.Harmless) continue;
            if (e == null)   // somebody has to have fired it
            {
                e = new Entity();
                e.Reset(s.Shooter, 0, s.Owner, Data.Entities[s.Def], s.From);
                e.Alive = false;
            }
            bool stopped = false;
            if (s.Bounced) { if (t != null) Strike(t, s.Power, w.Type, 1, Fix.One, s.Owner); }
            else if (t != null) stopped = !Blow(e, w, t, s.From);
            else if (w.Splash.Length > 0) Splash(e, w, s.At, null, s.Air);
            if (s.Jumps > 0 && !stopped) Bounce(e, w, s, t);
        }
        Shells.RemoveAll(s => s.Left <= 0);
    }

    private void Blow(Entity e, WeaponDef w, Entity t) => Blow(e, w, t, e.Pos);

    /// <summary>False if the shot did not get through.</summary>
    private bool Blow(Entity e, WeaponDef w, Entity t, FixVec2 from)
    {
        bool shot = w.Ranged && !w.Line, ground = !t.Def.Flying && t.IsUnit;
        // Uphill almost half of the shots miss, and no shot gets through an ink cloud.
        if (shot && !e.Def.Flying && !t.Def.Flying && _level[CellOf(t.Pos)] > _level[CellOf(from)] && Rng.Next(256) >= 136) return false;
        bool blocked = w.Range > Fix.FromInt(2) && !w.Line && ground && InSwarm(t.Pos);
        if (!blocked) Strike(e, w, t, Fix.One);
        else if (w.Splash.Length > 0) Strike(e, w, t, Half);
        if (w.Acid > Fix.Zero)
            foreach (Entity o in InArea(t.Pos, w.Acid))
                if (Hostile(e.Owner, o.Owner) && o.Def.Flying) { o.Acid = Math.Min(MaxAcid, o.Acid + 1); o.AcidTime = AcidTicks; }
        if (w.Line) HitLine(e, t, w);
        if (w.Splash.Length > 0) Splash(e, w, t.Pos, t, t.Def.Flying);
        return !blocked;
    }

    /// <summary>Everybody around a place except the one who was aimed at.</summary>
    private void Splash(Entity e, WeaponDef w, FixVec2 at, Entity? t, bool air)
    {
        Fix far = w.Splash[2];
        int c = CellOf(at), bx = c % N / Bucket, by = c / N / Bucket, r = (int)(far.Raw >> Fix.Shift) / Bucket + 1;
        for (int y = Math.Max(0, by - r); y <= Math.Min(B - 1, by + r); y++)
            for (int x = Math.Max(0, bx - r); x <= Math.Min(B - 1, bx + r); x++)
                for (int i = _bucketHead[y * B + x]; i >= 0; i = _bucketNext[i])
                {
                    Entity o = Entities[i];
                    if (!o.Alive || o == t || o == e || Allied(e.Owner, o.Owner) && !w.FriendlyFire || Bystander(e, o) || o.Inside || o.Def.Flying != air) continue;
                    Fix d = DistanceTo(at, o);
                    if (d > far) continue;
                    Strike(e, w, o, d <= w.Splash[0] ? Fix.One : d <= w.Splash[1] ? Half : Quarter);
                }
    }

    /// <summary>How long a shot takes from one target to the next.</summary>
    private const int BounceTicks = 4;

    /// <summary>A shot jumps on to the next target, each time with a third of the damage. If the one before is gone by now, it goes on from that place.</summary>
    private void Bounce(Entity e, WeaponDef w, Shell s, Entity? last)
    {
        Entity? next = null;
        Fix best = Three;
        int c = CellOf(s.At), bx = c % N / Bucket, by = c / N / Bucket, r = 3;
        for (int y = Math.Max(0, by - r); y <= Math.Min(B - 1, by + r); y++)
            for (int x = Math.Max(0, bx - r); x <= Math.Min(B - 1, bx + r); x++)
                for (int i = _bucketHead[y * B + x]; i >= 0; i = _bucketNext[i])
                {
                    Entity o = Entities[i];
                    if (!o.Alive || Allied(s.Owner, o.Owner) || Bystander(e, o) || o == last || o.Id == s.Last || o.Inside || !IsVisible(s.Owner, o)) continue;
                    Fix d = last != null ? EdgeDistance(last, o) : DistanceTo(s.At, o);
                    if (d < best || d == best && next != null && o.Id < next.Id) { best = d; next = o; }
                }
        if (next == null) return;
        Shells.Add(new Shell
        {
            Shooter = s.Shooter, Owner = s.Owner, Def = s.Def, Target = next.Id, Left = BounceTicks, From = s.At, At = next.Pos, Air = next.Def.Flying,
            Bounced = true, Power = (s.Bounced ? s.Power : PowerOf(e, w)) / Three, Jumps = s.Jumps - 1, Last = last?.Id ?? 0,
        });
        Events.Add(new SimEvent { Type = SimEventType.Bounce, Entity = s.Shooter, Target = next.Id, Owner = s.Owner, Def = Data.Entities[s.Def], Air = next.Def.Flying, From = s.At, To = next.Pos });
    }

    private void HitLine(Entity e, Entity t, WeaponDef w)
    {
        FixVec2 way = t.Pos - e.Pos;
        Fix length = way.Length, reach = RangeOf(e, w) + e.Def.Radius;
        if (length < Fix.FromMilli(100)) return;
        var dir = new FixVec2(way.X / length, way.Y / length);
        int c = CellOf(e.Pos), bx = c % N / Bucket, by = c / N / Bucket, r = (int)(reach.Raw >> Fix.Shift) / Bucket + 1;
        for (int y = Math.Max(0, by - r); y <= Math.Min(B - 1, by + r); y++)
            for (int x = Math.Max(0, bx - r); x <= Math.Min(B - 1, bx + r); x++)
                for (int i = _bucketHead[y * B + x]; i >= 0; i = _bucketNext[i])
                {
                    Entity o = Entities[i];
                    if (!o.Alive || Allied(e.Owner, o.Owner) || Bystander(e, o) || o == t || o.Inside || o.Def.Flying) continue;
                    FixVec2 to = o.Pos - e.Pos;
                    Fix along = to.X * dir.X + to.Y * dir.Y, aside = to.X * dir.Y - to.Y * dir.X, wide = o.Def.Radius + Half;
                    if (along >= Fix.Zero && along <= reach && aside <= wide && -aside <= wide) Strike(e, w, o, Fix.One);
                }
    }

    private void Strike(Entity e, WeaponDef w, Entity t, Fix share)
    {
        Fix dealt = Strike(t, PowerAgainst(e, w, t), w.Type, w.Hits, share, e.Owner);
        if (dealt == Fix.Zero || t.Owner == e.Owner) return;
        if (BoonOf(e).Leech is > 0 and var leech) e.Hp = Fix.Min(e.Def.MaxHp, e.Hp + Percent(dealt, leech));
        if (BoonOf(t).Thorns is > 0 and var thorns && !w.Suicide && e.Alive && !t.Phantom && !Allied(e.Owner, t.Owner)) Burn(e, Percent(dealt, thorns), t.Owner);
    }

    /// <summary>One of the gifts makes units stronger against buildings.</summary>
    private Fix PowerAgainst(Entity e, WeaponDef w, Entity t)
    {
        Fix power = PowerOf(e, w);
        return t.IsBuilding ? power + Percent(power, BoonOf(e).Raze) : power;
    }

    /// <summary>A pet that nobody of this side has touched yet: no stray shot wakes it up. Pets do not hurt each other.</summary>
    private bool Bystander(Entity e, Entity o) => o.Def.IsPet && !Fights(e.Owner, o) || e.Def.IsPet && !Fights(o.Owner, e);

    /// <summary>With upgrades and effects on both sides, once the shield is gone.</summary>
    public Fix DamageOf(Entity e, WeaponDef w, Entity t) =>
        Reduce(PowerAgainst(e, w, t), w.Type, t) * Fix.FromInt(w.Hits);

    private int LevelOf(Entity e, WeaponDef w) => w.Upgrade < 0 ? 0 : Players[e.Owner].Levels[w.Upgrade];

    private Fix Reduce(Fix damage, DamageType type, Entity t) => Reduce(damage, type, StatsOf(t).Armor - Fix.FromInt(t.Acid), t.Def.Size);

    /// <summary>Without any upgrades, for tables and tests.</summary>
    public static Fix DamageOf(WeaponDef w, EntityDef target) => Reduce(w.Damage, w.Type, target.Armor, target.Size) * Fix.FromInt(w.Hits);

    /// <summary>Armor counts against every hit separately, so many weak hits suffer most. Then size decides how much gets
    /// through. A hit always does at least 0.5.</summary>
    private static Fix Reduce(Fix damage, DamageType type, Fix armor, UnitSize size) => Fix.Max(MinDamage, ForSize(damage - armor, type, size));

    private static Fix ForSize(Fix damage, DamageType type, UnitSize size)
    {
        int percent = (type, size) switch
        {
            (DamageType.Explosive, UnitSize.Small) => 50, (DamageType.Explosive, UnitSize.Medium) => 75,
            (DamageType.Concussive, UnitSize.Medium) => 50, (DamageType.Concussive, UnitSize.Large) => 25,
            _ => 100,
        };
        return damage * Fix.FromInt(percent) / Fix.FromInt(100);
    }

    /// <summary>Damage lands after every unit has acted, so two units can kill each other in the same tick.</summary>
    private void ApplyDamage()
    {
        for (int i = 0; i < SlotCount; i++)
        {
            if (_damage[i] == Fix.Zero) continue;
            Entity e = Entities[i];
            if (e.Alive)
            {
                Fix absorbed = Fix.Min(e.Matrix, _damage[i]);
                e.Matrix -= absorbed;
                Fix crystal = Fix.Min(e.Shell, _damage[i] - absorbed);
                e.Shell -= crystal;
                e.Hp -= _damage[i] - absorbed - crystal;
                if (e.Hp > Fix.Zero && e.IsUnit && Hostile(e.Bane, e.Owner) && Players[e.Bane].Boon.Finish is > 0 and var weak && e.Hp < Percent(e.Def.MaxHp, weak))
                {
                    e.Hp = Fix.Zero;
                    Events.Add(new SimEvent { Type = SimEventType.Finished, Entity = e.Id, Owner = e.Bane, Def = e.Def, From = e.Pos, To = e.Pos });
                }
                if (e.Hp <= Fix.Zero) Fall(e);
            }
            _damage[i] = Fix.Zero;
        }
    }

    // ---- Workers ----

    private void Gather(Entity e)
    {
        if (e.Carry > 0)
        {
            Entity? hq = NearestHq(e);
            if (hq == null) { NextOrder(e); return; }
            if (EdgeDistance(e, hq) > Reach) { SteerTo(e, hq); return; }
            Player p = Players[e.Owner];
            int brought = e.Carry + e.Carry * p.Handicap / 100;
            if (e.CarryGas) { p.Gas += brought; p.Done.Gas += brought; }
            else { p.Minerals += brought; p.Done.Minerals += brought; }
            e.Carry = 0;
            e.CarryGas = false;
            if (e.OrderQueue.Count > 0) { NextOrder(e); return; }
        }

        Entity? m = Get(e.Order.Target);
        if (!Harvestable(m, e.Owner))
        {
            m = NearestMineral(e.Pos, true) ?? NearestMineral(e.Pos, false);
            if (m == null) { NextOrder(e); return; }
            e.Order.Target = m.Id;
            e.MineTimer = 0;
        }
        if (EdgeDistance(e, m!) > Reach) { SteerTo(e, m!); return; }
        bool gas = m!.Def.IsRefinery;
        if (MinerOf(m) is { } other && other != e)
        {
            // Busy patch: move to a free one close by, else wait here for a turn.
            if (!gas && (Tick + e.Slot) % 8 == 0 && NearestMineral(m.Pos, true) is { } free && (free.Pos - m.Pos).LengthSquared < Fix.FromInt(64)) e.Order.Target = free.Id;
            return;
        }
        m.Miner = e.Id;
        e.Inside = gas;
        if (++e.MineTimer < (gas ? RefineTicks : MineTicks)) return;
        e.Inside = false;
        e.MineTimer = 0;
        m.Miner = 0;
        e.CarryGas = gas;
        e.Carry = Math.Min(CarryAmount, m.Amount);
        m.Amount -= e.Carry;
        // A spring never runs dry completely; it just gives less.
        if (gas) e.Carry = Math.Max(e.Carry, DepletedCarry);
        else if (m.Amount <= 0) Remove(m);
    }

    private Entity? MinerOf(Entity mineral) =>
        Get(mineral.Miner) is { } w && w.Order.Type == OrderType.Gather && w.Order.Target == mineral.Id && w.MineTimer > 0 ? w : null;

    private Entity? NearestHq(Entity worker)
    {
        Entity? best = null;
        Fix bestD = Fix.Zero;
        for (int i = 0; i < SlotCount; i++)
        {
            Entity b = Entities[i];
            if (!b.Alive || b.Owner != worker.Owner || !b.Def.IsHq || !b.Complete) continue;
            Fix d = (b.Pos - worker.Pos).LengthSquared;
            if (best == null || d < bestD) { best = b; bestD = d; }
        }
        return best;
    }

    /// <summary>With preferFree, returns the patch with the fewest assigned workers among those within 12 of pos.</summary>
    private Entity? NearestMineral(FixVec2 pos, bool preferFree)
    {
        Entity? best = null;
        Fix bestD = Fix.Zero;
        int bestLoad = 0;
        for (int i = 0; i < SlotCount; i++)
        {
            Entity m = Entities[i];
            if (!m.Alive || !m.IsResource || m.Def.IsGeyser) continue;
            Fix d = (m.Pos - pos).LengthSquared;
            if (preferFree && d > Fix.FromInt(144)) continue;
            int load = 0;
            if (preferFree)
                for (int k = 0; k < SlotCount; k++)
                    if (Entities[k].Alive && Entities[k].Order.Type == OrderType.Gather && Entities[k].Order.Target == m.Id) load++;
            if (best == null || load < bestLoad || load == bestLoad && d < bestD) { best = m; bestD = d; bestLoad = load; }
        }
        return best;
    }

    private void Build(Entity e)
    {
        ref Order o = ref e.Order;
        if (o.Target != 0)
        {
            // Construction is under way and this faction's builder has to stay with it.
            Entity? b = Get(o.Target);
            if (b == null || b.Complete || !Data.Factions[b.Def.Faction].BuilderStays) { NextOrder(e); return; }
            if (EdgeDistance(e, b) > Reach) SteerTo(e, b);
            else if (Get(b.Builder) is not { } w || w == e || w.Order.Type != OrderType.Build || w.Order.Target != b.Id) b.Builder = e.Id;
            return;
        }

        EntityDef d = Data.Entities[o.Def];
        if (RectDistance(e.Pos, o.CellX, o.CellY, d) - e.Def.Radius > Reach)
        {
            Steer(e, o.Goal, o.Goal, Fix.Zero, d.IsRefinery ? Occupancy[CellOf(o.Goal)] : 0);
            return;
        }
        Player p = Players[e.Owner];
        if (!p.CanAfford(d) || !HasTech(e.Owner, d) || !CanPlace(d, e.Owner, o.CellX, o.CellY))
        {
            Events.Add(new SimEvent { Type = SimEventType.BuildFailed, Entity = e.Id, Owner = e.Owner, Def = d, From = e.Pos, To = o.Goal });
            NextOrder(e);
            return;
        }
        p.Pay(d);
        // A refinery swallows the spring it stands on and keeps what was left in it.
        Entity? spring = d.IsRefinery ? Get(Occupancy[o.CellY * N + o.CellX]) : null;
        if (spring != null) spring.Alive = false;
        int amount = spring?.Amount ?? 0;
        Entity site = PlaceStatic(d, e.Owner, o.CellX, o.CellY, false);
        site.Amount = amount;
        site.Hp = d.MaxHp / Fix.FromInt(10);
        site.Builder = e.Id;
        o.Target = site.Id;
        site.Shield = d.MaxShield / Fix.FromInt(10);
        if (Data.Factions[d.Faction] is { BuilderStays: false, WarpsIn: false }) e.Alive = false;   // it has become the building
    }

    // ---- Movement ----

    private void SteerTo(Entity e, Entity t) => Steer(e, t.Pos, t.Pos, Fix.Zero, t.Id);

    private void Steer(Entity e, FixVec2 goal, FixVec2 slot, Fix groupRadius, int ignore)
    {
        Fix direct = Fix.FromInt(8) + groupRadius;
        FixVec2 waypoint = slot;
        if (!e.Def.Flying && ((slot - e.Pos).LengthSquared > direct * direct || !LineClear(e.Pos, slot, ignore)))
        {
            int[]? cost = _flow.Get(CellOf(goal), _mapVersion, Tick);
            if (cost == null) return;
            // Look a few cells ahead and cut straight to the farthest one in a clear line, for smooth paths.
            int cell = CellOf(e.Pos);
            for (int i = 0; i < 6; i++)
            {
                int next = _flow.Next(cost, cell);
                if (next == cell) break;
                FixVec2 p = CellCenter(next % N, next / N);
                if (i > 0 && !LineClear(e.Pos, p, ignore)) break;
                waypoint = p;
                cell = next;
            }
        }
        e.Step = FixVec2.MoveToward(e.Pos, waypoint, SpeedOf(e, StatsOf(e))) - e.Pos;
    }

    private bool LineClear(FixVec2 a, FixVec2 b, int ignore)
    {
        FixVec2 d = b - a;
        Fix ax = Fix.Max(d.X, -d.X), ay = Fix.Max(d.Y, -d.Y);
        int steps = (int)(Fix.Max(ax, ay).Raw >> (Fix.Shift - 1)) + 1;   // two samples per cell
        Fix n = Fix.FromInt(steps);
        for (int i = 1; i <= steps; i++)
        {
            Fix t = Fix.FromInt(i);
            int o = Occupancy[CellOf(new FixVec2(a.X + d.X * t / n, a.Y + d.Y * t / n))];
            if (o != 0 && (o != ignore || ignore == 0)) return false;
        }
        return true;
    }

    private void MoveUnits()
    {
        Fix maxPush = Fix.FromMilli(150);
        for (int i = 0; i < SlotCount; i++)
        {
            Entity a = Entities[i];
            _push[i] = _drift[i];
            _drift[i] = default;
            if (!a.Alive || !a.IsUnit || a.Container != 0 || a.Burrowed || a.Def.IsMine || a.Def.IsLaunched || a.Def.SpeedPerTick == Fix.Zero || a.Order.Type == OrderType.Gather || a.Stasis > 0 || a.Forming || a.Def.IsPet || a.Held != 0) continue;   // miners pass through each other
            int c = CellOf(a.Pos), bx = c % N / Bucket, by = c / N / Bucket;
            FixVec2 push = default;
            for (int y = Math.Max(0, by - 1); y <= Math.Min(B - 1, by + 1); y++)
                for (int x = Math.Max(0, bx - 1); x <= Math.Min(B - 1, bx + 1); x++)
                    for (int k = _bucketHead[y * B + x]; k >= 0; k = _bucketNext[k])
                    {
                        Entity b = Entities[k];
                        if (k == i || b.Aloft || b.Burrowed || b.Def.IsMine || b.Def.IsLaunched || b.Order.Type == OrderType.Gather || b.Def.Flying != a.Def.Flying || b.Holds != 0 || b.Def.IsPet && b.Stasis > 0) continue;
                        FixVec2 d = a.Pos - b.Pos;
                        Fix min = a.Def.Radius + b.Def.Radius, d2 = d.LengthSquared;
                        if (d2 >= min * min) continue;
                        Fix len = Fix.Sqrt(d2);
                        if (len < Fix.FromMilli(10))
                        {
                            // Same spot: split along a direction that differs per unit but is the same on all machines.
                            d = new FixVec2(Fix.FromInt(a.Slot < k ? 1 : -1), Fix.FromInt(((a.Slot + k) & 1) == 0 ? 1 : -1));
                            len = d.Length;
                            push += d * (min * Half / len);
                        }
                        else push += d * ((min - len) * Half / len);
                    }
            if (a.Order.Type == OrderType.Hold || a.Windup > 0 || a.MorphTo != 0) push = push * Fix.FromMilli(250);
            Fix pl = push.Length;
            _push[i] += pl > maxPush ? push * (maxPush / pl) : push;
        }

        for (int i = 0; i < SlotCount; i++)
        {
            Entity e = Entities[i];
            if (!e.Alive || !e.Roams || e.Container != 0 || e.Def.IsPet && e.Stasis > 0) continue;
            if (e.Def.Flying) { e.Pos = Clamp(e.Pos + e.Step + _push[i]); continue; }
            int cell = CellOf(e.Pos);
            if (Occupancy[cell] != 0)
            {
                // A building was placed on top of the unit: walk out quickly.
                int open = NearestOpenCell(cell);
                e.Pos = FixVec2.MoveToward(e.Pos, CellCenter(open % N, open / N), Fix.FromMilli(400));
                continue;
            }
            FixVec2 move = e.Step + _push[i];
            FixVec2 to = e.Pos + move;
            if (Omens.Count > 0) to = Fenced(e, to);
            if (Occupancy[CellOf(to)] == 0) e.Pos = to;
            else if (Occupancy[CellOf(new FixVec2(to.X, e.Pos.Y))] == 0) e.Pos = new FixVec2(to.X, e.Pos.Y);
            else if (Occupancy[CellOf(new FixVec2(e.Pos.X, to.Y))] == 0) e.Pos = new FixVec2(e.Pos.X, to.Y);
        }
    }

    /// <summary>For tests: is there a walking route between two cells?</summary>
    public bool Reachable(int fromCell, int toCell) => WalkCost(fromCell, toCell) != FlowFields.Unreachable;

    /// <summary>For tests: path length, 10 per cell.</summary>
    public int WalkCost(int fromCell, int toCell)
    {
        _flow.BeginTick();
        return _flow.Get(toCell, _mapVersion, Tick)![fromCell];
    }
}
