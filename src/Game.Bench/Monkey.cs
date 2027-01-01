using System;
using System.Collections.Generic;
using System.Linq;
using Game.Sim;
using S = Game.Sim.Sim;

/// <summary>A player who does everything there is to do, but nothing for a reason. For Storm, here and in the game itself.</summary>
public static class Monkey
{
    /// <summary>Presents of all kinds of units and buildings, and orders without any sense, some of them impossible. Presents would not reach the others in a match over the network.</summary>
    public static void Play(S s, int player, Random dice, List<Command> to, bool presents = true)
    {
        Player me = s.Players[player];
        if (presents && s.Tick % 240 == player)
        {
            me.Minerals = Math.Max(me.Minerals, 1500);
            me.Gas = Math.Max(me.Gas, 1500);
            int have = s.Entities.Count(e => e.Alive && e.IsUnit && e.Owner == player);
            (int bx, int by) = s.Map.Bases[me.Start];
            for (int i = 0; i < 3 && have < 90; i++)
            {
                EntityDef d = s.Data.Entities[dice.Next(s.Data.Entities.Length)];
                if (d.Kind == EntityKind.Unit && !d.IsShot && !d.IsLaunched && !d.IsMissile && d.Faction >= 0) s.SpawnNear(d, player, S.CellCenter(bx + dice.Next(-8, 12), by + dice.Next(-8, 12))).Energy = d.Energy ? Fix.FromInt(200) : Fix.Zero;
                else if (d.Kind == EntityKind.Building && d.Faction >= 0 && !d.IsRefinery && bx + dice.Next(-12, 14) is var x && by + dice.Next(-12, 14) is var y && s.CanPlace(d, player, x, y)) s.PlaceStatic(d, player, x, y);
            }
            if (s.SmallKinds.Count > 0 && dice.Next(4) == 0) s.Reward(player, dice.Next(s.Data.Pets.Kinds.Length));
            // Everything researched, a little at a time.
            int u = dice.Next(s.Data.Upgrades.Length);
            if (me.Levels[u] < s.Data.Upgrades[u].Levels) { me.Levels[u]++; s.Recalculate(me); }
        }
        if (dice.Next(3) != 0) return;
        Entity[] own = [.. s.Entities.Where(e => e.Alive && e.Owner == player)];
        if (own.Length == 0) return;
        // Everything of one kind is more likely to be able to do what is asked for.
        Entity one = own[dice.Next(own.Length)];
        int[] units = dice.Next(4) == 0 ? [.. Enumerable.Range(0, dice.Next(1, 13)).Select(_ => own[dice.Next(own.Length)].Id)] : [.. own.Where(e => e.Def == one.Def).Take(dice.Next(1, 13)).Select(e => e.Id)];
        if (dice.Next(50) == 0) units = [.. units, dice.Next(-5, 100000), 0];
        CommandType type;
        do type = Enum.GetValues<CommandType>()[dice.Next(Enum.GetValues<CommandType>().Length)]; while (type is CommandType.Resign or CommandType.Leave);
        if (dice.Next(2) == 0) type = CommandType.Cast;
        else if (dice.Next(20) == 0) type = CommandType.CallPet;
        int[] can = type switch { CommandType.CallPet => [Array.FindIndex(s.Data.Pets.Kinds, p => p.Effect.Call >= 0)], CommandType.Cast => one.Def.Abilities, CommandType.Train => one.Def.Trains, CommandType.Upgrade => one.Def.UpgradesTo, _ => [] };
        int def = can.Length > 0 && dice.Next(10) > 0 ? can[dice.Next(can.Length)] : dice.Next(-1, s.Data.Entities.Length + 1);
        int slot = dice.Next(s.SlotCount);
        Entity target = s.Entities[slot];
        FixVec2 at = dice.Next(3) > 0 && target.Alive ? target.Pos : S.CellCenter(dice.Next(-20, s.Map.Size + 20), dice.Next(-20, s.Map.Size + 20));
        to.Add(new Command
        {
            Player = player, Type = type, Units = units, Def = def, Target = dice.Next(20) == 0 ? dice.Next(-10, 100000) : target.Id, Pos = at, To = new FixVec2(at.Y, at.X),
            CellX = (int)(at.X.Raw >> 16) + dice.Next(-2, 3), CellY = (int)(at.Y.Raw >> 16) + dice.Next(-2, 3), Queued = dice.Next(4) == 0, Off = dice.Next(3) == 0,
        });
    }
}
