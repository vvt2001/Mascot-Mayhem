using System;
using System.Collections.Generic;

namespace Game.Sim;

// How the computer uses what moves: buildings that fly, and tunnels.
public sealed partial class SimpleAi
{
    private readonly List<int> _walkers = [];

    /// <summary>Buildings escape from fighters who cannot follow them into the air, and a base moves on when its Penlight is used up.</summary>
    private void Haul(Sim sim, List<Command> output)
    {
        if (!_skill.Tricks || sim.Tick % 40 >= 10) return;
        void Send(CommandType type, Entity b, int x = 0, int y = 0) => output.Add(new Command { Player = _player, Type = type, Units = [b.Id], CellX = x, CellY = y });
        bool alive = _workers.Count > 0 || _army.Count > 0;   // with nobody left there is nothing to save
        for (int i = 0; i < sim.SlotCount; i++)
        {
            Entity b = sim.Entities[i];
            if (!b.Alive || b.Owner != _player || b.Shift > 0) continue;
            if (b.Def.Lifts >= 0 && b.Complete && alive)
            {
                bool lost = b.Hp + b.Hp < b.Def.MaxHp && Around(sim, b.Pos, 9, out bool shots, out bool friends) && !shots && !friends;
                bool empty = b.Def.IsHq && b.MorphTo == 0 && _workers.Count > 0 && Patch(sim, b) == null && !_hatching.Contains(b.Id) && FreeSite(sim, sim.Data.Entities[b.Def.Index]) >= 0;
                if (!lost && !empty) continue;
                if (lost) foreach (int _ in b.TrainQueue) Send(CommandType.CancelTrain, b);
                if (lost && b.Research != 0) Send(CommandType.CancelResearch, b);
                if (lost || sim.CanLift(b)) Send(CommandType.Lift, b);
            }
            else if (b.Aloft && b.Order.Type == OrderType.None)
            {
                EntityDef d = sim.Data.Entities[b.Def.Lands];
                bool danger = Around(sim, b.Pos, 12, out _, out _);
                if (d.IsHq && FreeSite(sim, d) is >= 0 and var site && (Patch(sim, b) == null || danger)) Send(CommandType.Land, b, sim.Map.Bases[site].X, sim.Map.Bases[site].Y);
                // Back to the old place if possible: an add-on may be waiting there.
                else if ((!danger || !alive) && sim.CanPlace(d, _player, b.CellX, b.CellY)) Send(CommandType.Land, b, b.CellX, b.CellY);
                else if ((!danger || !alive) && FindSite(sim, b, d, out int x, out int y)) Send(CommandType.Land, b, x, y);
            }
        }
    }

    /// <summary>The first free place for a base with Penlight around it and nobody dangerous, or -1.</summary>
    private int FreeSite(Sim sim, EntityDef hq)
    {
        for (int k = 0; k < (Dry(sim) ? _sites.Length : _own); k++)
        {
            int i = _sites[k];
            (int x, int y) = sim.Map.Bases[i];
            FixVec2 at = Sim.SiteCenter(hq, x, y);
            if (sim.CanPlace(hq, _player, x, y) && Patch(sim, at) != null && !Around(sim, at, 12, out _, out _)) return i;
        }
        return -1;
    }

    /// <summary>Are there armed enemies in sight around here? shots: some of them hit flyers. friends: own fighters are there as well.</summary>
    private bool Around(Sim sim, FixVec2 at, int cells, out bool shots, out bool friends)
    {
        bool any = shots = friends = false;
        for (int i = 0; i < sim.SlotCount; i++)
        {
            Entity e = sim.Entities[i];
            if (!e.Alive || !e.IsUnit || !e.Def.Armed || e.Def.IsWorker || e.Def.IsMine || (e.Pos - at).LengthSquared > Fix.FromInt(cells * cells)) continue;
            if (e.Owner == _player) friends = true;
            else if (sim.Hostile(_player, e.Owner) && sim.IsVisible(_player, e)) { any = true; shots |= e.Def.AirWeapon != null; }
        }
        return any;
    }

    /// <summary>The other end of a tunnel goes to the base that is farthest away from the first one.</summary>
    private void Tunnel(Sim sim, List<Command> output)
    {
        if (sim.Tick % 40 >= 10) return;
        for (int i = 0; i < sim.SlotCount; i++)
        {
            Entity t = sim.Entities[i];
            if (!t.Alive || t.Owner != _player || !sim.CanDig(t)) continue;
            Entity? far = null;
            for (int k = 0; k < sim.SlotCount; k++)
                if (sim.Entities[k] is { Alive: true, Complete: true, Def.IsHq: true } b && b.Owner == _player && (far == null || (b.Pos - t.Pos).LengthSquared > (far.Pos - t.Pos).LengthSquared)) far = b;
            if (far == null || (far.Pos - t.Pos).LengthSquared < Fix.FromInt(26 * 26) || !Near(sim, far, t.Def, out int x, out int y)) continue;
            output.Add(new Command { Player = _player, Type = CommandType.Dig, Units = [t.Id], CellX = x, CellY = y });
        }
    }

    /// <summary>Sends those for whom a tunnel is much shorter through it, and takes them out of the list.</summary>
    private void Shortcut(Sim sim, List<int> units, FixVec2 to, List<Command> output)
    {
        for (int i = 0; i < sim.SlotCount; i++)
        {
            Entity t = sim.Entities[i];
            if (!t.Alive || t.Owner != _player || !t.Def.IsTunnel || !t.Complete || sim.Get(t.Exit) is not { Complete: true } end) continue;
            Fix rest = (to - end.Pos).Length + Fix.FromInt(20);
            _walkers.Clear();
            foreach (int id in units) if (sim.Get(id) is { } e && sim.CanEnter(e, t) && (e.Pos - t.Pos).Length + rest < (e.Pos - to).Length) _walkers.Add(id);
            if (_walkers.Count == 0) continue;
            units.RemoveAll(_walkers.Contains);
            output.Add(new Command { Player = _player, Type = CommandType.Load, Units = [.. _walkers], Target = t.Id, Pos = t.Pos });
            output.Add(new Command { Player = _player, Type = CommandType.AttackMove, Units = [.. _walkers], Pos = to, Queued = true });
        }
    }
}
