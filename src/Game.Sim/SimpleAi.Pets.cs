using System;
using System.Collections.Generic;

namespace Game.Sim;

// Computer players like pets as well. While the army waits for the next wave it goes for the one close to its own base, and for the giant when it is big enough.
// Somebody always runs for a gift box, and the tentacles of the Ancient One rise where most enemies are.
public sealed partial class SimpleAi
{
    /// <summary>The pet the army is after, and since when.</summary>
    private int _quarry, _quarrySince;
    /// <summary>Those that were too much for it.</summary>
    private readonly List<int> _spared = [];

    /// <summary>Army in half supply that is enough for a small one and for a giant.</summary>
    private const int ForSmall = 12, ForGiant = 60, Patience = 90 * Sim.TicksPerSecond;

    /// <summary>Sends the army to a pet, or to the box of a giant. False when there is none to go for.</summary>
    private bool Hunt(Sim sim, int armySupply, List<Command> output)
    {
        if (!sim.WithPets || !_skill.Tricks) return false;
        if (armySupply >= ForGiant)
            foreach (GiftBox b in sim.Boxes)
            {
                if (!sim.Data.Pets.Kinds[b.Kind].Giant || !Wants(sim, b.Kind)) continue;
                _idle.RemoveAll(id => (sim.Get(id)!.Pos - b.At).LengthSquared < Fix.FromInt(36));
                if (_idle.Count > 0) output.Add(new Command { Player = _player, Type = CommandType.AttackMove, Units = [.. _idle], Pos = b.At });
                return true;
            }
        Entity? pet = sim.Get(_quarry);
        if (pet != null && sim.Tick - _quarrySince > Patience * (IsGiant(sim, pet) ? 2 : 1)) { _spared.Add(_quarry); pet = null; }
        pet ??= Quarry(sim, armySupply);
        if (pet == null) { _quarry = 0; return false; }
        if (_quarry != pet.Id) (_quarry, _quarrySince) = (pet.Id, sim.Tick);
        bool seen = sim.IsVisible(_player, pet);
        if (seen && pet.Stasis > 0) return true;   // out of reach for a while: its helpers come first
        _picks.Clear();
        foreach (int id in _army)
            if (sim.Get(id) is { Container: 0 } e && (e.Def.WeaponAgainst(pet.Def) != null || e.Def.Heal > Fix.Zero) && !Fled(e) && !Helps(sim, e)
                && (seen && e.Def.Weapon != null ? e.Order.Type != OrderType.Attack || e.Order.Target != pet.Id : e.Order.Type is OrderType.None or OrderType.Move)) _picks.Add(id);
        if (_picks.Count == 0) return true;
        if (!seen) { output.Add(new Command { Player = _player, Type = CommandType.AttackMove, Units = [.. _picks], Pos = pet.Pos }); return true; }
        // Whoever only heals walks along.
        int[] fighters = _picks.FindAll(id => sim.Get(id)!.Def.WeaponAgainst(pet.Def) != null).ToArray(), others = _picks.FindAll(id => sim.Get(id)!.Def.WeaponAgainst(pet.Def) == null).ToArray();
        if (fighters.Length > 0) output.Add(new Command { Player = _player, Type = CommandType.Attack, Units = fighters, Target = pet.Id });
        if (others.Length > 0) output.Add(new Command { Player = _player, Type = CommandType.AttackMove, Units = others, Pos = pet.Pos });
        return true;
    }

    private static bool IsGiant(Sim sim, Entity pet) => sim.Camps.Exists(c => c.Pet == pet.Id && c.Side < 0);

    private Entity? Quarry(Sim sim, int armySupply)
    {
        foreach (Camp c in sim.Camps)
            if ((c.Side < 0 ? armySupply >= ForGiant : c.Side == sim.Players[_player].Start && armySupply >= ForSmall) && Wants(sim, c.Kind) && !_spared.Contains(c.Pet) && sim.Get(c.Pet) is { } pet) return pet;
        return null;
    }

    /// <summary>A gift for good is worth nothing the second time.</summary>
    private bool Wants(Sim sim, int kind) => sim.Players[_player].Gifts[kind] != Sim.ForGood;

    /// <summary>The closest one runs for each box. Three go for the box of a giant, and stay with it. They are not idle meanwhile.</summary>
    private void Fetch(Sim sim, List<Command> output)
    {
        if (!_skill.Tricks) return;
        foreach (GiftBox b in sim.Boxes)
        {
            bool giant = sim.Data.Pets.Kinds[b.Kind].Giant;
            if (!Wants(sim, b.Kind)) continue;
            int missing = giant ? 3 : 1;
            Fix far = Fix.FromInt(_attacking ? 12 : giant ? 70 : 45), close = giant ? Fix.One : Fix.FromMilli(300);
            foreach (int id in _army)
                if (sim.Get(id) is { } e && (e.Order.Type == OrderType.Move && (e.Order.Goal - b.At).LengthSquared < Fix.One || giant && (e.Pos - b.At).Length < close + e.Def.Radius)) { missing--; _idle.Remove(id); }
            for (; missing > 0; missing--)
            {
                int best = 0;
                Fix bestD = far;
                foreach (int id in _army)
                {
                    if (sim.Get(id) is not { Container: 0, Burrowed: false, Disabled: false, Def.LifeTicks: 0 } e || e.Def.SpeedPerTick == Fix.Zero || _picks.Contains(id) || e.Order.Type == OrderType.Cast) continue;
                    if (e.Order.Type == OrderType.Move && (e.Order.Goal - b.At).LengthSquared < Fix.One) continue;
                    Fix d = (e.Pos - b.At).Length;
                    if (d < bestD) { best = id; bestD = d; }
                }
                if (best == 0 && !giant && Helper(sim, b.At) is { } worker && (worker.Pos - b.At).Length < Fix.FromInt(30)) best = worker.Id;
                if (best == 0) break;
                _picks.Add(best);
                _idle.Remove(best);
                output.Add(new Command { Player = _player, Type = CommandType.Move, Units = [best], Pos = b.At });
                if (!_army.Contains(best)) break;   // one worker is enough
            }
        }
        _picks.Clear();
    }

    /// <summary>Uses a call at the place with the most enemies around it, once it is worth it.</summary>
    private void Summon(Sim sim, List<Command> output)
    {
        foreach (PetDef pet in sim.Data.Pets.Kinds)
        {
            if (pet.Effect.Call < 0 || !sim.HasCall(_player, pet.Index)) continue;
            Entity? best = null;
            int most = 15;   // in half supply
            for (int i = 0; i < sim.SlotCount; i++)
            {
                if (sim.Entities[i] is not { Alive: true, IsUnit: true, Def.IsLaunched: false } t || !sim.Hostile(_player, t.Owner) || !sim.IsVisible(_player, t)) continue;
                int around = 0;
                for (int k = 0; k < sim.SlotCount; k++)
                    if (sim.Entities[k] is { Alive: true, IsUnit: true } o && sim.Hostile(_player, o.Owner) && (o.Pos - t.Pos).LengthSquared < Fix.FromInt(20)) around += o.Def.SupplyHalves;
                if (around > most && sim.CanCall(_player, pet.Index, t.Pos)) { best = t; most = around; }
            }
            if (best != null) output.Add(new Command { Player = _player, Type = CommandType.CallPet, Def = pet.Index, Pos = best.Pos });
        }
    }
}
