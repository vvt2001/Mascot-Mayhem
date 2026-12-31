using System.Collections.Generic;
using System.Linq;
using Game.Sim;
using Godot;
using GameSim = Game.Sim.Sim;

namespace HoloRts;

/// <summary>The endless battle behind the main menu: two lines trade fire across the middle of the map. Everyone is patched up
/// each tick, and whoever still falls is replaced from the rear.</summary>
public sealed class Backdrop
{
    private const int MidX = 65, MidY = 62;
    /// <summary>For each faction: unit, cells from the middle line, row.</summary>
    private static readonly (string Unit, int Away, int Row)[][] Lines =
    [
        [("ruffian", 1, -3), ("ruffian", 1, 1), ("novelknight", 1, 4), ("ruffian", 1, -1), ("pebble", 3, -4), ("pebble", 3, 0), ("pebble_spike", 4, 3), ("jailbird", 3, 2), ("jailbird", 4, -6),
            ("jailbird_warden", 7, -2), ("pebble", 4, 6), ("page", 8, 5)],
        [("otomo_hellbat", 1, -3), ("otomo_hellbat", 1, 1), ("grem", 3, 4), ("otomo_marine", 3, -4), ("otomo_marine", 3, -1), ("otomo_marine", 3, 2), ("otomo_medic", 4, 0), ("grem_mech", 5, -3), ("rosarian", 6, 5),
            ("rosarian_siege", 8, 1), ("chattini_wraith", 4, -6), ("chattini_cruiser", 8, -5), ("otomo_marine", 4, 7)],
        [("brat", 1, -3), ("brat", 1, 0), ("brat", 1, 4), ("hooman", 1, 2), ("kronie", 3, -4), ("kronie", 3, -1), ("kronie", 3, 3), ("irystocrat_seraph", 3, 1), ("brat_pilot", 4, -6),
            ("irystocrat", 7, -2), ("kronie", 4, 6), ("brat_dicer", 8, -5), ("sanallite", 8, 5)],
    ];

    private readonly Main _main;
    private readonly (string Unit, int Side, int Away, int Row)[] _posts;
    private readonly int[] _ids;

    /// <summary>The factions of the first two players take the field.</summary>
    public Backdrop(Main main)
    {
        _main = main;
        _posts = [.. main.Sim.Players.Take(2).SelectMany((p, side) => Lines[p.Faction].Select(u => (u.Unit, side, u.Away, u.Row)))];
        _ids = new int[_posts.Length];
        for (int i = 0; i < _posts.Length; i++) _ids[i] = Spawn(i, 0);
    }

    private FixVec2 Place(int post, int back)
    {
        (_, int side, int away, int row) = _posts[post];
        return GameSim.CellCenter(MidX + (away + back) * (side == 0 ? -1 : 1), MidY + row);
    }

    private int Spawn(int post, int back) => _main.Sim.SpawnNear(_main.Data.Entities.First(d => d.Id == _posts[post].Unit), _posts[post].Side, Place(post, back)).Id;

    public void Think(List<Command> commands)
    {
        for (int i = 0; i < _posts.Length; i++)
        {
            if (_main.Sim.Get(_ids[i]) is not { } e) { _ids[i] = Spawn(i, 9); continue; }
            e.Hp = e.Def.MaxHp;
            e.Shield = e.Def.MaxShield;
            e.Ammo = e.Def.Launches >= 0 ? 1 : 0;
            if (e.Order.Type != OrderType.None) continue;
            bool there = (e.Pos - Place(i, 0)).LengthSquared <= Fix.FromInt(4);
            commands.Add(new Command { Player = e.Owner, Type = there ? CommandType.Hold : CommandType.Move, Units = [e.Id], Pos = Place(i, 0) });
        }
    }

    /// <summary>shift: how far the battle sits from the middle of the window, as a part of its width.</summary>
    public static Vector3 View(double time, float shift) => new(MidX + 0.5f - shift * 34 + Mathf.Sin((float)time * 0.12f) * 1.5f, 0, MidY - 3.5f + Mathf.Sin((float)time * 0.09f) * 0.7f);
}
