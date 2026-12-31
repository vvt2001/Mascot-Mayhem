using System;
using System.Collections.Generic;
using System.Linq;
using Game.Sim;
using Xunit;
using static SimTests;
using S = Game.Sim.Sim;

/// <summary>What the table at the end of a match counts.</summary>
public class TallyTests
{
    private static (int, int, int) Units(S s, int p) => s.Players[p].Done is var t ? (t.Made, t.Lost, t.Killed) : default;
    private static (int, int, int) Buildings(S s, int p) => s.Players[p].Done is var t ? (t.Built, t.Ruined, t.Razed) : default;
    private static S Field(params int[] factions) => new(Data, MapData.CreateFlat(), factions, 1, startingBases: false);
    private static Entity Put(S s, string id, int player, int x, int y) => s.SpawnNear(Def(id), player, S.CellCenter(x, y));
    private static Command Cast(string id, Entity e, Entity? target = null, FixVec2 pos = default) =>
        new() { Player = e.Owner, Type = CommandType.Cast, Units = [e.Id], Def = Data.Abilities.First(a => a.Id == id).Index, Target = target?.Id ?? 0, Pos = pos };
    private static void Until(S s, Func<bool> done, int limit) { for (int i = 0; i < limit && !done(); i++) s.Step(None); Assert.True(done(), $"not after {limit} ticks"); }

    [Fact]
    public void What_workers_bring_home_is_counted_and_spending_is_not()
    {
        S s = NewGame();
        Run(s, 1500);
        Player p = s.Players[0];
        Assert.True(p.Done.Minerals > 100);
        Assert.Equal(50 + p.Done.Minerals, p.Minerals);
        int before = p.Done.Minerals;
        s.Step([new Command { Player = 0, Type = CommandType.Train, Units = [Own(s, 0).First(e => e.Def.IsHq).Id], Def = s.FactionOf(0).Worker }]);
        Assert.InRange(p.Done.Minerals, before, before + 8);
        Assert.Equal(p.Done.Minerals, p.Minerals);   // the 50 at the start paid for the worker
        Run(s, 320);
        Assert.Equal((1, 0, 0), Units(s, 0));
        Assert.Equal((0, 0, 0), Units(s, 1));
    }

    [Fact]
    public void A_handicap_counts_as_income()
    {
        S s = NewGame();
        s.Players[1].Handicap = 50;
        Run(s, 1500);
        Assert.Equal(50 + s.Players[1].Done.Minerals, s.Players[1].Minerals);
        Assert.True(s.Players[1].Done.Minerals > s.Players[0].Done.Minerals * 5 / 4);
    }

    [Fact]
    public void A_fight_counts_on_both_sides()
    {
        S s = Arena();
        for (int i = 0; i < 6; i++) Put(s, "otomo_marine", 1, 60 + i % 3, 60 + i / 3);
        for (int i = 0; i < 3; i++) Put(s, "ruffian", 0, 64, 60 + i);
        Until(s, () => !Own(s, 0).Any(), 1000);
        int left = Own(s, 1).Count();
        Assert.Equal((0, 3, 6 - left), Units(s, 0));
        Assert.Equal((0, 6 - left, 3), Units(s, 1));
    }

    [Fact]
    public void Buildings_have_their_own_columns()
    {
        S s = Arena();
        Entity supply = s.PlaceStatic(Def("jus_supply"), 1, 64, 60);
        supply.Hp = Fix.FromInt(20);
        for (int i = 0; i < 3; i++) Put(s, "ruffian", 0, 62, 60 + i);
        Until(s, () => !supply.Alive, 1000);
        Assert.Equal((0, 0, 1), Buildings(s, 0));
        Assert.Equal((0, 1, 0), Buildings(s, 1));
        Assert.Equal((0, 0, 0), Units(s, 1));
    }

    [Fact]
    public void A_finished_building_counts_but_not_one_that_was_called_off()
    {
        S s = NewGame();
        foreach (Player p in s.Players) p.Minerals = 1000;
        Entity worker = Own(s, 1).First(e => e.Def.IsWorker), home = Own(s, 1).First(e => e.Def.IsHq);
        EntityDef supply = Def("jus_supply");
        (int x, int y) = Enumerable.Range(0, Size * Size).Select(c => (c % Size, c / Size)).Where(c => s.CanPlace(supply, 1, c.Item1, c.Item2)).MinBy(c => (S.CellCenter(c.Item1, c.Item2) - home.Pos).LengthSquared.Raw);
        Command build = new() { Player = 1, Type = CommandType.Build, Units = [worker.Id], Def = supply.Index, CellX = x, CellY = y };
        s.Step([build]);
        Until(s, () => Own(s, 1).Any(e => e.Def == supply), 400);
        s.Step([new Command { Player = 1, Type = CommandType.CancelBuild, Units = [Own(s, 1).First(e => e.Def == supply).Id] }]);
        Assert.Equal((0, 0, 0), Buildings(s, 1));
        s.Step([build]);
        Until(s, () => Own(s, 1).Any(e => e.Def == supply && e.Complete), 1200);
        Assert.Equal((1, 0, 0), Buildings(s, 1));
    }

    [Fact]
    public void Whoever_set_a_building_on_fire_gets_the_credit_when_it_burns_down()
    {
        S s = Arena();
        Entity supply = s.PlaceStatic(Def("jus_supply"), 1, 64, 60), ruffian = Put(s, "ruffian", 0, 62, 60);
        supply.Hp = supply.Def.MaxHp * Fix.FromMilli(300);
        Until(s, () => supply.Hp < supply.Def.MaxHp * Fix.FromMilli(290), 100);
        ruffian.Alive = false;
        Until(s, () => !supply.Alive, 8000);
        Assert.Equal((0, 0, 1), Buildings(s, 0));
    }

    [Fact]
    public void Spells_count_for_whoever_cast_them()
    {
        S s = Field(2, 1);
        Entity priest = Put(s, "irystocrat", 0, 60, 60), prey = Put(s, "otomo_marine", 1, 66, 60), own = Put(s, "sapling", 0, 66, 61);
        own.Hp = own.Shield = Fix.One;
        prey.Order = new Order { Type = OrderType.Hold };
        prey.Cooldown = 10_000;
        priest.Energy = Fix.FromInt(200);
        Array.Fill(s.Players[0].Levels, 1);
        s.Step([Cast("storm", priest, pos: prey.Pos)]);
        Until(s, () => !prey.Alive && !own.Alive, 300);
        Assert.Equal((0, 1, 1), Units(s, 0));   // friendly fire is a loss, but nobody's kill
        Assert.Equal((0, 1, 0), Units(s, 1));
    }

    [Fact]
    public void Radiation_counts_for_whoever_cast_it()
    {
        S s = Arena();
        Entity vessel = Put(s, "chattini_vessel", 1, 60, 60), prey = Put(s, "pebble", 0, 66, 60);
        vessel.Energy = Fix.FromInt(200);
        Array.Fill(s.Players[1].Levels, 1);
        Run(s, 4);   // until they see each other
        s.Step([Cast("irradiate", vessel, prey)]);
        Until(s, () => !prey.Alive, 2000);
        Assert.Equal((0, 0, 1), Units(s, 1));
    }

    [Fact]
    public void Who_goes_down_with_a_transport_was_lost_too()
    {
        S s = Arena();
        Entity ship = Put(s, "chattini_dropship", 1, 64, 60);
        for (int i = 0; i < 3; i++) { Entity m = Put(s, "otomo_marine", 1, 64, 60); (m.Container, m.Inside) = (ship.Id, true); }
        ship.Hp = Fix.One;
        Put(s, "pebble", 0, 62, 60);
        Until(s, () => !ship.Alive, 200);
        Assert.Equal((0, 4, 0), Units(s, 1));
        Assert.Equal((0, 0, 4), Units(s, 0));
    }

    [Fact]
    public void Mines_broodlings_and_phantoms_are_not_worth_counting()
    {
        S s = Arena();
        Entity mine = Put(s, "grem_mine", 1, 60, 60), page = Put(s, "living_page", 0, 90, 90), copy = Put(s, "otomo_marine", 1, 30, 30);
        (copy.Phantom, copy.Life, page.Life, mine.Life) = (true, 5, 5, 5);
        Run(s, 10);
        Assert.False(mine.Alive || page.Alive || copy.Alive);
        Assert.Equal((0, 0, 0), Units(s, 0));
        Assert.Equal((0, 0, 0), Units(s, 1));
    }

    /// <summary>Over whole matches: everybody who was ever there is still there, was lost, or turned into something else.</summary>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, 0)]
    [InlineData(1, 2)]
    public void The_books_balance(int one, int two)
    {
        var start = new MatchStart(MapKind.Duet, 11, [one, two], null, [2, 2]);
        var match = new Match(Data, start);
        S s = match.Sim;
        var seen = new int[2];
        int[] first = [.. s.Players.Select(p => Own(s, p.Id).Count(e => e.IsUnit))];
        while (s.Tick < 20_000 && s.Winner == -1)
        {
            match.Tick([]);
            foreach (SimEvent e in s.Events) if (e.Type == SimEventType.Spawn && !e.Def.IsMine && e.Def.LifeTicks == 0) seen[e.Owner]++;
        }
        foreach (Player p in s.Players)
        {
            Tally t = p.Done, foe = s.Players[1 - p.Id].Done;
            Assert.InRange(t.Made, 20, seen[p.Id]);   // those that change their shape are announced again
            Assert.InRange(foe.Killed, t.Lost / 2, t.Lost);
            Assert.InRange(foe.Razed, 0, t.Ruined);
            int alive = Own(s, p.Id).Count(e => e.IsUnit && !e.Def.IsMine && !e.Def.IsLaunched && !e.Def.IsShot && e.Def.LifeTicks == 0 && !e.Phantom);
            Assert.InRange(alive, 0, first[p.Id] + t.Made - t.Lost);
            Assert.True(t.Minerals > 1000 && t.Gas > 0 && t.Built > 3, $"{t.Minerals} {t.Gas} {t.Built}");
        }
        // The table is part of what a save keeps.
        Match again = Match.Resume(Data, start, match.Save(), match.Log.Copy(), false);
        for (int p = 0; p < 2; p++) Assert.Equal((Units(s, p), Buildings(s, p), s.Players[p].Done.Gas), (Units(again.Sim, p), Buildings(again.Sim, p), again.Sim.Players[p].Done.Gas));
    }
}
