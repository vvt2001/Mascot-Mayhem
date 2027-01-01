using System;
using System.Collections.Generic;

namespace Game.Sim;

// How the computer player uses abilities in a fight.
public sealed partial class SimpleAi
{
    private readonly List<int> _casters = [];
    private readonly List<Entity> _seen = [], _friends = [];

    private void Micro(Sim sim, List<Command> output)
    {
        _seen.Clear(); _friends.Clear();
        for (int i = 0; i < sim.SlotCount; i++)
        {
            Entity e = sim.Entities[i];
            if (!e.Alive || e.Owner < 0 || e.Inside) continue;
            if (e.Def.IsLaunched) continue;
            if (e.Owner == _player) { if (e.IsUnit && !e.Phantom) _friends.Add(e); }
            else if (sim.Hostile(_player, e.Owner) && sim.IsVisible(_player, e)) _seen.Add(e);
        }
        Rescue(sim, output);
        Dodge(sim, output);
        Search(sim, output);
        Refill(sim, output);
        Merge(sim, output);
        if (_seen.Count == 0 && sim.Tick % 40 >= 10) return;
        foreach (Entity e in _friends)
        {
            if (e.MorphTo != 0 || e.Container != 0 || e.Disabled || e.Shift > 0) continue;
            foreach (int id in e.Def.Abilities)
            {
                AbilityDef a = sim.Data.Abilities[id];
                if (a.Kind == AbilityKind.Burrow && e.Def.AttacksBurrowed)
                {
                    bool near = Closest(e, Fix.FromMilli(e.Burrowed ? 8000 : 5500), t => !t.Def.Flying) != null;
                    if (near != e.Burrowed) output.Add(new Command { Player = _player, Type = CommandType.Cast, Def = id, Units = [e.Id], Off = !near });
                    break;
                }
                if (!_skill.Tricks && a.Kind != AbilityKind.Siege) continue;
                if (e.Order.Type is OrderType.Cast or OrderType.Nuke or OrderType.Repair or OrderType.Merge || !sim.Ready(e, a) || !Wants(sim, e, a, out Entity? target, out FixVec2 pos)) continue;
                if (a.Radius > Fix.Zero && Promised(a, pos, output)) continue;
                output.Add(new Command { Player = _player, Type = CommandType.Cast, Def = id, Units = [e.Id], Target = target?.Id ?? 0, Pos = pos });
                break;
            }
        }
    }

    private bool Wants(Sim sim, Entity e, AbilityDef a, out Entity? target, out FixVec2 pos)
    {
        target = null;
        pos = e.Pos;
        Fix reach = a.Range + Fix.FromInt(3);
        switch (a.Kind)
        {
            case AbilityKind.Siege:
                bool dug = e.Def.FormOf >= 0;
                return Closest(e, Fix.FromInt(dug ? 14 : 11), t => !t.Def.Flying) != null != dug;
            case AbilityKind.Stim: return e.Stim == 0 && e.Hp > Fix.FromInt(25) && e.Target != 0 && Closest(e, Fix.FromInt(7), t => t.Def.Armed) != null;
            case AbilityKind.Cloak: return e.Energy > Fix.FromInt(60) && e.Target != 0 && Closest(e, Fix.FromInt(8), t => t.Def.Armed) != null;
            case AbilityKind.Mine: return e.Order.Type == OrderType.None && e.Target == 0 && sim.Rng.Next(8) == 0 && !_friends.Exists(f => f.Def.IsMine && (f.Pos - e.Pos).LengthSquared < Fix.FromInt(9));
            case AbilityKind.Parasite: target = Best(e, reach, t => t.IsUnit && t.Parasites == 0 && e.Energy > Fix.FromInt(180) ? t.Def.Cost : 0); break;
            case AbilityKind.Broodling: target = Best(e, reach, t => t.IsUnit && !t.Def.Flying && t.Def.Cost + t.Def.Gas >= 150 ? t.Def.Cost + t.Def.Gas : 0); break;
            case AbilityKind.Infest: target = Best(e, Fix.FromInt(10), t => sim.ValidTarget(e, a, t) ? 1 : 0); break;
            case AbilityKind.Lockdown: target = Best(e, reach, t => t.IsUnit && t.Lockdown == 0 && (t.Def.Tags & Tags.Mechanical) != 0 && t.Def.Gas >= 100 ? t.Def.Cost : 0); break;
            case AbilityKind.Blind: target = Best(e, reach, t => t is { IsUnit: true, Blind: false, Def.Detector: true } ? 1 : 0); break;
            case AbilityKind.Irradiate: target = Best(e, reach, t => t.IsUnit && t.Irradiate == 0 && (t.Def.Tags & Tags.Organic) != 0 && !t.Def.IsWorker && t.Def.Cost + t.Def.Gas >= 100 ? t.Def.Cost + t.Def.Gas : 0); break;
            case AbilityKind.Yamato: target = Best(e, reach, t => (t.IsUnit && t.Def.Cost + t.Def.Gas >= 250 || t.IsBuilding && t.Def.Armed) && !Doomed(t, a) ? t.Def.Cost + t.Def.Gas : 0); break;
            case AbilityKind.Matrix: target = Friend(e, reach, f => f.Matrix == Fix.Zero && f.Hp + f.Hp < f.Def.MaxHp && f.Def.Gas >= 100 ? f.Def.Cost + f.Def.Gas : 0); break;
            case AbilityKind.Restore: target = Friend(e, reach, f => f.Irradiate > 0 || f.Plague > 0 && f.Def.Gas > 0 || f.Lockdown > 0 || f.Stun > 0 || f.Blind ? 1 + f.Def.Cost : 0); break;
            case AbilityKind.Consume: target = e.Energy < Fix.FromInt(100) ? Friend(e, Fix.FromInt(6), f => f.Def.SupplyHalves == 1 && !f.Def.Flying && f.MorphTo == 0 ? 1 : 0) : null; break;
            case AbilityKind.Ensnare: return Crowd(e, reach, a.Radius, 5, t => t.IsUnit && t.Ensnare == 0 && t.Stasis == 0, out pos);
            case AbilityKind.Plague: return Crowd(e, reach, a.Radius, 5, t => t.Plague == 0 && t.Stasis == 0, out pos);
            case AbilityKind.Emp: return Crowd(e, reach, a.Radius, 1, t => t.Stasis == 0 && (t.Energy > Fix.FromInt(100) || t.IsUnit && t.Shield >= Fix.FromInt(150)), out pos)
                || Crowd(e, reach, a.Radius, 5, t => t.IsUnit && t.Stasis == 0 && t.Shield >= Fix.FromInt(40), out pos);
            case AbilityKind.Storm:
                return Crowd(e, reach, a.Radius, 4, t => t.IsUnit && t.Stasis == 0 && t.Def.Cost >= 25, out pos) && Among(pos, a.Radius) < 2 && !Raging(sim, ZoneType.Storm, pos, a.Radius);
            case AbilityKind.Maelstrom: return Crowd(e, reach, a.Radius, 5, t => t.IsUnit && t.Stun == 0 && t.Stasis == 0 && (t.Def.Tags & Tags.Organic) != 0, out pos) && Among(pos, a.Radius) < 2;
            case AbilityKind.Stasis: return Crowd(e, reach, a.Radius, 4, t => t.IsUnit && t.Stasis == 0 && t.Def is { Armed: true, IsWorker: false, IsMine: false }, out pos) && Among(pos, a.Radius) < 2;
            case AbilityKind.Web: return Crowd(e, reach, a.Radius, 3, t => t.Def is { Armed: true, Flying: false, IsWorker: false }, out pos) && !Raging(sim, ZoneType.Web, pos, a.Radius);
            case AbilityKind.Feedback: target = Best(e, reach, t => t.Energy >= Fix.FromInt(100) && sim.ValidTarget(e, a, t) ? 1 + t.Def.Gas : 0); break;
            case AbilityKind.MindControl: target = Best(e, reach, t => t.Def.Cost + t.Def.Gas >= 250 && sim.ValidTarget(e, a, t) ? t.Def.Cost + t.Def.Gas : 0); break;
            case AbilityKind.Swarm:
                // Over the enemy front line, when there are teeth and claws to follow it up.
                if (Closest(e, reach, t => t.Def.Armed) is not { } foe || sim.InSwarm(foe.Pos)) return false;
                int melee = 0;
                foreach (Entity f in _friends) if (f.Def.Weapon is { Ranged: false } && !f.Def.IsWorker && (f.Pos - foe.Pos).LengthSquared < Fix.FromInt(100)) melee++;
                pos = foe.Pos;
                return melee >= 4;
            default: return false;   // missiles, burrowing, copies and bringing units home are left to people
        }
        if (target != null) pos = target.Pos;
        return target != null;
    }

    /// <summary>The Giga Cannons that are already charging are enough for this one.</summary>
    private bool Doomed(Entity t, AbilityDef a)
    {
        Fix coming = Fix.Zero;
        foreach (Entity f in _friends) if (f.Order.Type == OrderType.Cast && f.Order.Def == a.Index && f.Order.Target == t.Id) coming += a.Amount;
        return coming >= t.Hp + t.Shield;
    }

    /// <summary>How many of its own units are there.</summary>
    private int Among(FixVec2 pos, Fix radius)
    {
        int n = 0;
        foreach (Entity f in _friends) if ((f.Pos - pos).LengthSquared <= radius * radius) n++;
        return n;
    }

    private static bool Raging(Sim sim, ZoneType type, FixVec2 pos, Fix radius)
    {
        foreach (Zone z in sim.Zones) if (z.Type == type && (z.Pos - pos).LengthSquared < radius * radius) return true;
        return false;
    }

    /// <summary>Somebody else is about to do the same to the same place.</summary>
    private bool Promised(AbilityDef a, FixVec2 pos, List<Command> output)
    {
        foreach (Command c in output) if (c.Type == CommandType.Cast && c.Def == a.Index && (c.Pos - pos).LengthSquared < a.Radius * a.Radius) return true;
        foreach (Entity f in _friends) if (f.Order.Type == OrderType.Cast && f.Order.Def == a.Index && (f.Order.Goal - pos).LengthSquared < a.Radius * a.Radius) return true;
        return false;
    }

    /// <summary>Two casters who have nothing left to cast with are more useful as one fighter.</summary>
    private void Merge(Sim sim, List<Command> output)
    {
        if (!_skill.Tricks || sim.Tick % 40 >= 10) return;
        foreach (Entity e in _friends)
            foreach (int id in e.Def.Abilities)
            {
                AbilityDef a = sim.Data.Abilities[id];
                if (a.Kind != AbilityKind.Merge || !Spent(e)) continue;
                Entity? other = Friend(e, Fix.FromInt(12), f => f.Def == e.Def && f.Id > e.Id && Spent(f) ? 100 - (int)((f.Pos - e.Pos).Length.Raw >> Fix.Shift) : 0);
                if (other == null) continue;
                output.Add(new Command { Player = _player, Type = CommandType.Cast, Def = id, Units = [e.Id, other.Id] });
                return;

                // Fighters only do it when there are many of them, and only for a caster it does not have yet.
                bool Spent(Entity u) => u.Order.Type is not (OrderType.Merge or OrderType.Cast) && sim.Ready(u, a) && (u.Def.Armed
                    ? _friends.FindAll(f => f.Def == u.Def).Count > 5 && !_friends.Exists(f => f.Def.Index == a.Into)
                    : !Array.Exists(u.Def.Abilities, k => sim.Data.Abilities[k] is { Energy.Raw: > 0 } spell && sim.Knows(u, spell) && u.Energy >= spell.Energy - Fix.FromInt(15)));
            }
    }

    /// <summary>Its batteries call for units with broken shields.</summary>
    private void Refill(Sim sim, List<Command> output)
    {
        if (sim.Tick % 40 >= 10) return;
        for (int i = 0; i < sim.SlotCount; i++)
            if (sim.Entities[i] is { Alive: true, Def.IsBattery: true } b && b.Owner == _player && b.Energy > Fix.FromInt(10) && sim.Ready(b, sim.Data.Abilities[b.Def.Abilities[0]])
                && _friends.Exists(f => f.Shield + f.Shield < f.Def.MaxShield && Sim.EdgeDistance(f, b) < Fix.FromInt(4) && sim.CanRecharge(f, b) && f.Order.Type != OrderType.Recharge))
                output.Add(new Command { Player = _player, Type = CommandType.Cast, Def = b.Def.Abilities[0], Units = [b.Id] });
    }

    private Entity? Closest(Entity e, Fix range, Predicate<Entity> which)
    {
        Entity? best = null;
        Fix bestD = range;
        foreach (Entity t in _seen)
        {
            Fix d = Sim.EdgeDistance(e, t);
            if (d < bestD && which(t)) { best = t; bestD = d; }
        }
        return best;
    }

    private Entity? Best(Entity e, Fix range, Func<Entity, int> worth) => Most(_seen, e, range, worth);
    private Entity? Friend(Entity e, Fix range, Func<Entity, int> worth) => Most(_friends, e, range, worth);

    private static Entity? Most(List<Entity> list, Entity e, Fix range, Func<Entity, int> worth)
    {
        Entity? best = null;
        int most = 0;
        foreach (Entity t in list)
        {
            if (t == e || Sim.EdgeDistance(e, t) > range) continue;
            int w = worth(t);
            if (w > most) { best = t; most = w; }
        }
        return best;
    }

    private bool Crowd(Entity e, Fix range, Fix radius, int least, Predicate<Entity> which, out FixVec2 pos)
    {
        pos = e.Pos;
        int most = least - 1;
        foreach (Entity t in _seen)
        {
            if (Sim.EdgeDistance(e, t) > range || !which(t)) continue;
            int n = 0;
            foreach (Entity o in _seen) if (which(o) && (o.Pos - t.Pos).LengthSquared <= radius * radius) n++;
            if (n > most) { most = n; pos = t.Pos; }
        }
        return most >= least;
    }

    /// <summary>Lights up hidden attackers close to its units.</summary>
    private void Search(Sim sim, List<Command> output)
    {
        for (int i = 0; i < sim.SlotCount; i++)
        {
            Entity tower = sim.Entities[i];
            if (!tower.Alive || tower.Owner != _player || !tower.IsBuilding || !tower.Def.Energy) continue;
            AbilityDef a = sim.Data.Abilities[tower.Def.Abilities[0]];
            if (a.Kind != AbilityKind.Scan || !sim.Ready(tower, a)) continue;
            for (int k = 0; k < sim.SlotCount; k++)
            {
                Entity t = sim.Entities[k];
                if (!t.Alive || !sim.Hostile(_player, t.Owner) || !t.Hidden || t.Inside || t.Target == 0 || sim.IsVisible(_player, t)) continue;
                if (!_friends.Exists(f => f.Def.Armed && (f.Pos - t.Pos).LengthSquared < Fix.FromInt(100))) continue;
                output.Add(new Command { Player = _player, Type = CommandType.Cast, Def = a.Index, Units = [tower.Id], Pos = t.Pos });
                return;
            }
        }
    }
}
