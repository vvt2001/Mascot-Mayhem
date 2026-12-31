using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Sim;
using Xunit;
using S = Game.Sim.Sim;

public class CreepTests
{
    private const int N = 128;
    private static readonly GameData Data = GameData.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "game.json")));
    private static EntityDef Def(string id) => Data.Entities.First(e => e.Id == id);
    private static S Arena() => new(Data, MapData.CreateFlat(), [0, 1], 1, startingBases: false);
    private static void Run(S s, int ticks) { for (int i = 0; i < ticks; i++) s.Step([]); }
    private static int Count(S s) => s.Creep.Count(c => c);
    private static bool At(S s, int x, int y) => s.Creep[y * N + x];

    [Fact]
    public void Starting_base_has_its_creep_on_both_sides_of_the_map()
    {
        S s = new(Data, MapData.CreateLadder(), [0, 0], 1);
        int half = N * N / 2;
        Assert.InRange(s.Creep.Take(half).Count(c => c), 130, 200);
        Assert.InRange(s.Creep.Skip(half).Count(c => c), 130, 200);
        Assert.DoesNotContain(Enumerable.Range(0, N * N), c => s.Creep[c] && (s.Map.Wall[c] || s.Map.Ramp[c]));
    }

    [Fact]
    public void It_reaches_ten_cells_sideways_and_six_up_and_down()
    {
        S s = Arena();
        s.PlaceStatic(Def("adv_hq"), 0, 60, 60);   // centre at 62,62
        Assert.True(At(s, 52, 62) && At(s, 71, 62) && At(s, 62, 56) && At(s, 62, 67));
        Assert.False(At(s, 51, 62) || At(s, 72, 62) || At(s, 62, 55) || At(s, 62, 68) || At(s, 53, 57));
    }

    [Fact]
    public void A_new_source_grows_it_cell_by_cell()
    {
        S s = Arena();
        Entity hq = s.PlaceStatic(Def("adv_hq"), 0, 60, 60, false);
        hq.Hp = hq.Def.MaxHp / Fix.FromInt(10);
        Assert.Equal(0, Count(s));
        hq.Progress = hq.Def.BuildTicks - 1;
        Run(s, 1);
        int first = Count(s);
        Assert.InRange(first, 44, 46);   // 8x6 without its corners
        Run(s, 160);
        Assert.InRange(Count(s), first + 9, first + 11);
        Run(s, 16 * 170);
        int full = Count(s);
        Run(s, 200);
        Assert.Equal(full, Count(s));
        Assert.InRange(full, 185, 205);
    }

    [Fact]
    public void Advent_builds_on_it_and_justice_does_not()
    {
        S s = Arena();
        s.PlaceStatic(Def("adv_hq"), 0, 60, 60);
        s.SpawnNear(Def("novelite_balloon"), 0, S.CellCenter(75, 62));
        s.SpawnNear(Def("chattini_wraith"), 1, S.CellCenter(68, 62));
        Run(s, 5);
        Assert.True(s.CanPlace(Def("adv_evo"), 0, 66, 61));
        Assert.False(s.CanPlace(Def("adv_evo"), 0, 71, 61));   // half on it
        Assert.False(s.CanPlace(Def("adv_evo"), 0, 78, 61));
        Assert.True(s.CanPlace(Def("adv_hq"), 0, 78, 61));
        Assert.False(s.CanPlace(Def("jus_supply"), 1, 66, 61));
        Assert.True(s.CanPlace(Def("jus_supply"), 1, 73, 61));
    }

    [Fact]
    public void Creep_that_was_not_seen_is_no_obstacle_until_the_builder_gets_there()
    {
        S s = Arena();
        Entity scout = s.SpawnNear(Def("chattini_wraith"), 1, S.CellCenter(68, 62));
        Run(s, 5);
        scout.Alive = false;
        s.PlaceStatic(Def("adv_hq"), 0, 60, 60);
        Run(s, 5);
        Assert.True(s.CanPlace(Def("jus_supply"), 1, 66, 61));
        s.SpawnNear(Def("otomo_worker"), 1, S.CellCenter(68, 64));
        Run(s, 5);
        Assert.False(s.CanPlace(Def("jus_supply"), 1, 66, 61));
    }

    [Fact]
    public void It_withdraws_when_the_source_dies_but_stays_under_buildings()
    {
        S s = Arena();
        Entity hq = s.PlaceStatic(Def("adv_hq"), 0, 60, 60), lab = s.PlaceStatic(Def("adv_evo"), 0, 67, 61);
        int full = Count(s);
        Kill(s, hq);
        Assert.Equal(full, Count(s));
        Run(s, 300);
        Assert.InRange(Count(s), full - 60, full - 15);
        Run(s, 4000);
        Assert.Equal(4, Count(s));
        Assert.True(At(s, 67, 61) && At(s, 68, 62));
        Assert.True(lab.Alive);
    }

    [Fact]
    public void Another_source_keeps_its_share()
    {
        S s = Arena();
        Entity hq = s.PlaceStatic(Def("adv_hq"), 0, 60, 60);
        s.PlaceStatic(Def("adv_creep"), 0, 69, 61);
        Kill(s, hq);
        Run(s, 5000);
        Assert.False(At(s, 54, 62));
        Assert.True(At(s, 62, 62) && At(s, 78, 62));
    }

    [Fact]
    public void An_upgrade_does_not_interrupt_it()
    {
        S s = Arena();
        Entity sprout = s.PlaceStatic(Def("adv_creep"), 0, 60, 60);
        s.PlaceStatic(Def("adv_pool"), 0, 63, 60);
        s.Players[0].Minerals = 500;
        int full = Count(s);
        s.Step([new Command { Player = 0, Type = CommandType.Upgrade, Units = [sprout.Id], Def = Def("adv_sunken").Index }]);
        Run(s, 400);
        Assert.Equal("adv_sunken", sprout.Def.Id);
        Assert.Equal(full, Count(s));
    }

    private static void Kill(S s, Entity e)
    {
        Entity marine = s.SpawnNear(Def("otomo_marine"), 1, S.CellCenter(62, 66));
        s.Step([new Command { Player = 1, Type = CommandType.Attack, Units = [marine.Id], Target = e.Id }]);
        for (int i = 0; i < 1000 && e.Alive; i++) { e.Hp = Fix.FromMilli(1000); s.Step([]); }
        Assert.False(e.Alive);
        marine.Alive = false;
    }
}
