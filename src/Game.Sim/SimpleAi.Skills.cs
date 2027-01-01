using System.Collections.Generic;

namespace Game.Sim;

// How computer players fight giants: units step out of the signs on the ground, and friends of those who are held cut them free.
public sealed partial class SimpleAi
{
    /// <summary>Units that got out of the way, and until when they stay there.</summary>
    private readonly List<(int Id, int Until)> _fled = [];

    /// <summary>For a marked unit it is early enough to go when so many ticks are left.</summary>
    private const int LeaveAt = 72, Rescuers = 4;

    private void Dodge(Sim sim, List<Command> output)
    {
        _fled.RemoveAll(f => f.Until <= sim.Tick);
        if (!_skill.Tricks || sim.Omens.Count == 0) return;
        foreach (Entity e in _friends)
        {
            if (e.Container != 0 || e.Burrowed || e.Disabled || e.Shoved > 0 || e.MorphTo != 0 || e.Shift > 0 || e.Def.SpeedPerTick == Fix.Zero || e.Def.IsMine) continue;
            int left = Danger(sim, e, e.Pos);
            if (left == 0 || Refuge(sim, e) is not { } to) continue;
            output.Add(new Command { Player = _player, Type = CommandType.Move, Units = [e.Id], Pos = to });
            _fled.RemoveAll(f => f.Id == e.Id);
            _fled.Add((e.Id, sim.Tick + left));
        }
    }

    /// <summary>For how many more ticks it is dangerous for this unit to be there.</summary>
    private static int Danger(Sim sim, Entity e, FixVec2 at)
    {
        int most = 0;
        foreach (Omen o in sim.Omens)
            if ((o.Target != e.Id || o.Warn <= LeaveAt) && o.Warn + o.Left > most && sim.Threatens(o, e, at)) most = o.Warn + o.Left;
        return most;
    }

    /// <summary>The closest place that is safe, on open ground.</summary>
    private static FixVec2? Refuge(Sim sim, Entity e)
    {
        for (int far = 1500; far <= 7500; far += 1500)
            for (int i = 0; i < 12; i++)
                if (Safe(e.Pos + Sim.Spoke(i + e.Slot, Fix.FromMilli(far))) is { } at) return at;
        foreach (Omen o in sim.Omens) if (o.Safe && Safe(o.At) is { } bright) return bright;
        return null;

        FixVec2? Safe(FixVec2 at)
        {
            int n = sim.Map.Size, x = (int)(at.X.Raw >> Fix.Shift), y = (int)(at.Y.Raw >> Fix.Shift);
            if (x < 1 || y < 1 || x >= n - 1 || y >= n - 1 || !e.Def.Flying && sim.Occupancy[y * n + x] != 0) return null;
            return Danger(sim, e, at) == 0 ? at : null;
        }
    }

    /// <summary>A few of those who stand close by go for whoever holds a friend.</summary>
    private void Rescue(Sim sim, List<Command> output)
    {
        if (!_skill.Tricks || sim.Camps.Count == 0) return;
        for (int i = 0; i < sim.SlotCount; i++)
        {
            Entity grip = sim.Entities[i];
            if (!grip.Alive || grip.Holds == 0 || sim.Get(grip.Holds)?.Owner != _player || !sim.IsVisible(_player, grip)) continue;
            int missing = Rescuers;
            foreach (Entity f in _friends) if (f.Order.Type == OrderType.Attack && f.Order.Target == grip.Id) missing--;
            foreach (Entity f in _friends)
            {
                if (missing <= 0) break;
                if (f.Def.IsWorker || f.Container != 0 || f.Burrowed || f.Disabled || f.Shoved > 0 || f.Order.Type == OrderType.Cast || !Sim.CanHit(f, grip) || Sim.EdgeDistance(f, grip) > Fix.FromInt(7) || Helps(sim, f) || Fled(f)) continue;
                output.Add(new Command { Player = _player, Type = CommandType.Attack, Units = [f.Id], Target = grip.Id });
                missing--;
            }
        }
    }

    private bool Fled(Entity e)
    {
        foreach ((int id, int _) in _fled) if (id == e.Id) return true;
        return false;
    }

    /// <summary>Is busy with somebody who helps a giant.</summary>
    private static bool Helps(Sim sim, Entity e) => e.Order.Type == OrderType.Attack && sim.Get(e.Order.Target) is { Def.IsPet: true, Mother: not 0 };
}
