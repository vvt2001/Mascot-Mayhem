using System;
using System.Collections.Generic;
using System.Linq;
using Game.Sim;
using Xunit;
using S = Game.Sim.Sim;

/// <summary>The maps for four and eight, and what changes when there are more than two players.</summary>
public partial class SimTests
{
    private static int[] Seats(int n) => [.. Enumerable.Range(0, n).Select(i => i % 2)];
    private static S BigGame(MapKind kind, ulong seed = 1, int[]? teams = null, int players = 0) =>
        new(Data, MapData.Create(kind), Seats(players > 0 ? players : MapData.PlayersOn(kind)), seed, teams: teams);

    [Theory]
    [InlineData(MapKind.Duet, 2, 10)]
    [InlineData(MapKind.Quartet, 4, 20)]
    [InlineData(MapKind.GrandLive, 8, 28)]
    [InlineData(MapKind.Encore, 8, 28)]
    public void Bases_of_every_map_can_be_used(MapKind kind, int players, int bases)
    {
        MapData m = MapData.Create(kind);
        S s = BigGame(kind);
        Assert.Equal(players, MapData.PlayersOn(kind));
        Assert.Equal(players, m.Starts);
        Assert.Equal(players, m.Gather.Count);
        Assert.Equal(bases, m.Bases.Count);
        Assert.Equal(bases, m.Geysers.Count);
        Assert.Equal(bases * 8, m.Minerals.Count);
        Assert.All(m.Gather, g => Assert.False(m.Wall[g.Y * m.Size + g.X]));
        for (int i = 0; i < bases; i++)
        {
            (int hx, int hy) = m.Bases[i];
            int high = m.Height[hy * m.Size + hx];
            Assert.True(m.Buildable(hx, hy, 4, 4), $"HQ {hx},{hy}");
            if (i >= players) Assert.All(new[] { 0, 1 }, p => Assert.True(s.CanPlace(Def(p == 0 ? "adv_hq" : "jus_hq"), p, hx, hy), $"HQ at base {i}: {hx},{hy}"));
            foreach ((int x, int y, int w, int h) in m.Minerals.Skip(i * 8).Take(8).Select(c => (c.X, c.Y, 2, 1)).Append((m.Geysers[i].X, m.Geysers[i].Y, 3, 2)))
            {
                Assert.True(m.Buildable(x, y, w, h), $"Resource {x},{y} of base {i}");
                Assert.Equal(high, m.Height[y * m.Size + x]);
                Assert.InRange(Math.Max(Math.Max(hx - (x + w), x - (hx + 4)), Math.Max(hy - (y + h), y - (hy + 4))), 3, 5);
            }
        }
        Assert.All(s.Entities.Where(e => e.Alive && !e.IsUnit), e => Assert.Equal(e.Def.Width * e.Def.Height, s.Occupancy.Count(o => o == e.Id)));   // nothing overlaps
    }

    [Theory]
    [InlineData(MapKind.Quartet)]
    [InlineData(MapKind.GrandLive)]
    public void Big_maps_are_fair(MapKind kind)
    {
        MapData m = MapData.Create(kind);
        int n = m.Size;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int c = y * n + x;
                var same = new List<int> { y * n + n - 1 - x, (n - 1 - y) * n + x };
                if (m.Starts == 8) same.Add(x * n + y);
                foreach (int o in same) Assert.True(m.Height[c] == m.Height[o] && m.Wall[c] == m.Wall[o] && m.Ramp[c] == m.Ramp[o], $"{x},{y}");
            }

        // The way to the middle and to the first expansion is as long for everybody, corners and sides apart.
        S s = BigGame(kind);
        int Cell((int X, int Y) b) => (b.Y + (b.Y < n / 2 ? 5 : -2)) * n + b.X + 1;
        int[] middle = [.. m.Bases.Take(m.Starts).Select(b => s.WalkCost(Cell(b), n / 2 * n + n / 2))], natural = [.. Enumerable.Range(0, m.Starts).Select(i => s.WalkCost(Cell(m.Bases[i]), Cell(m.Bases[m.Expansions(i)[1]])))];
        for (int i = 0; i < m.Starts; i++)
        {
            Assert.Equal(i, m.Expansions(i)[0]);
            Assert.True(m.Expansions(i)[1] >= m.Starts);
            Assert.InRange(middle[i], middle.Min(), middle.Min() * 1.6);   // corners are farther away
            Assert.InRange(natural[i], 200, 620);
            Assert.InRange(middle[i], middle[i % (m.Starts / 4)] - 60, middle[i % (m.Starts / 4)] + 60);
        }
        Assert.All(m.Bases, b => Assert.True(s.Reachable(Cell(b), n / 2 * n + n / 2), $"Base {b}"));
    }

    [Theory]
    [InlineData(MapKind.Quartet, 4)]
    [InlineData(MapKind.GrandLive, 8)]
    [InlineData(MapKind.GrandLive, 2)]
    [InlineData(MapKind.GrandLive, 3)]
    [InlineData(MapKind.GrandLive, 6)]
    public void Everybody_starts_somewhere_else_and_allies_side_by_side(MapKind kind, int players)
    {
        int seats = MapData.PlayersOn(kind);
        var first = new HashSet<int>();
        for (ulong seed = 1; seed <= 12; seed++)
        {
            S s = BigGame(kind, seed, players % 2 == 0 ? [.. Enumerable.Range(0, players).Select(p => p % 2)] : null, players);
            Assert.Equal(players, s.Players.Select(p => p.Start).Distinct().Count());
            first.Add(s.Players[0].Start);
            foreach (Player p in s.Players)
            {
                Entity hq = Own(s, p.Id).Single(e => e.Def.IsHq);
                Assert.Equal(s.Map.Bases[p.Start], (hq.CellX, hq.CellY));
                Assert.Equal(4, Own(s, p.Id).Count(e => e.Def.IsWorker));
                if (players != seats || players == 2) continue;
                int[] team = [.. s.Players.Where(o => s.Allied(p.Id, o.Id)).Select(o => o.Start)];
                Assert.Contains(Enumerable.Range(0, seats), from => team.All(t => (t - from + seats) % seats < team.Length));   // one arc of the ring
            }
        }
        Assert.True(first.Count > 2, "The place changes from match to match");
    }

    [Fact]
    public void Resources_of_encore_do_not_run_out()
    {
        S s = BigGame(MapKind.Encore);
        Assert.All(s.Entities.Where(e => e.Alive && e.IsResource), e => Assert.Equal(50000, e.Amount));
        Assert.All(BigGame(MapKind.GrandLive).Entities.Where(e => e.Alive && e.IsResource), e => Assert.Equal(e.Def.Amount, e.Amount));
    }

    [Fact]
    public void The_supply_limit_is_1000_on_encore_and_200_elsewhere()
    {
        foreach ((MapKind kind, int limit) in new[] { (MapKind.Duet, 400), (MapKind.Quartet, 400), (MapKind.GrandLive, 400), (MapKind.Encore, 2000) })
        {
            S s = new(Data, MapData.Create(kind), [1, 1], 1);
            Assert.Equal(limit, s.MaxSupplyHalves);
            EntityDef depot = Def("jus_supply");
            for (int i = 0; i < 130; i++) s.PlaceStatic(depot, 0, 5 + i % 13 * 4, 5 + i / 13 * 4);
            s.Step([]);
            Assert.Equal(limit, s.Players[0].SupplyCap);
        }
    }

    [Fact]
    public void Eight_full_armies_of_the_smallest_units_fit_on_encore()
    {
        S s = new(Data, MapData.Create(MapKind.Encore), [0, 0, 0, 0, 0, 0, 0, 0], 1);
        EntityDef small = Def("ruffian");
        for (int i = 0; i < 8 * s.MaxSupplyHalves / small.SupplyHalves; i++) s.SpawnNear(small, i % 8, S.CellCenter(20 + i % 216, 20 + i / 216));
        Entity last = s.Entities.Last(e => e.Alive);
        Assert.Same(last, s.Get(last.Id));
        Assert.Null(s.Get(int.MaxValue));
        s.Step([]);
        Assert.All(s.Players, p => Assert.True(p.SupplyUsed >= s.MaxSupplyHalves));
    }

    [Fact]
    public void Too_many_players_are_refused() => Assert.Throws<ArgumentException>(() => BigGame(MapKind.Quartet, 1, null, 5));

    /// <summary>Four players on the plain, two against two.</summary>
    private static S Doubles() => new(Data, MapData.CreateFlat(), [1, 1, 0, 0], 1, startingBases: false, teams: [0, 0, 1, 1]);

    [Fact]
    public void Allies_see_the_same_and_do_not_fight()
    {
        S s = Doubles();
        Entity mine = s.SpawnNear(Def("otomo_marine"), 0, S.CellCenter(40, 40)), friend = s.SpawnNear(Def("otomo_marine"), 1, S.CellCenter(42, 40));
        Entity scout = s.SpawnNear(Def("otomo_marine"), 1, S.CellCenter(80, 80)), foe = s.SpawnNear(Def("novelite"), 3, S.CellCenter(84, 80));
        s.Step([new Command { Player = 0, Type = CommandType.Attack, Units = [mine.Id], Target = friend.Id }]);
        Assert.NotEqual(OrderType.Attack, mine.Order.Type);
        Run(s, 60);
        Assert.Equal(friend.Def.MaxHp, friend.Hp);
        Assert.True(s.IsVisible(0, scout));
        Assert.True(s.IsVisible(0, foe) || !foe.Alive);   // through the eyes of the ally
        Assert.True(s.Allied(0, 1) && !s.Hostile(0, 1) && s.Hostile(0, 2) && !s.Hostile(0, -1) && !s.Allied(0, -1));
        // An order on an enemy that only the ally sees is fine.
        Entity far = s.SpawnNear(Def("ruffian"), 2, S.CellCenter(76, 80));
        Run(s, 4);
        s.Step([new Command { Player = 0, Type = CommandType.Attack, Units = [mine.Id], Target = far.Id }]);
        Assert.Equal(far.Id, mine.Order.Target);
    }

    [Fact]
    public void Friends_of_the_same_team_heal_and_help_each_other()
    {
        S s = Doubles();
        s.SpawnNear(Def("otomo_medic"), 0, S.CellCenter(40, 40));
        Entity hurt = s.SpawnNear(Def("otomo_marine"), 1, S.CellCenter(42, 40));
        hurt.Hp = Fix.FromInt(20);
        Run(s, 300);
        Assert.Equal(hurt.Def.MaxHp, hurt.Hp);

        Entity guard = s.SpawnNear(Def("otomo_marine"), 0, S.CellCenter(80, 80)), victim = s.SpawnNear(Def("otomo_worker"), 1, S.CellCenter(87, 80));
        Entity biter = s.SpawnNear(Def("ruffian"), 2, S.CellCenter(91, 80));
        s.Step([new Command { Player = 2, Type = CommandType.Attack, Units = [biter.Id], Target = victim.Id }]);
        for (int i = 0; i < 200 && guard.Target != biter.Id; i++) s.Step(None);
        Assert.Equal(biter.Id, guard.Target);
    }

    [Fact]
    public void Splash_and_spells_spare_allies()
    {
        S s = Doubles();
        Entity spike = s.SpawnNear(Def("pebble_spike"), 2, S.CellCenter(60, 60)), foe = s.SpawnNear(Def("otomo_marine"), 0, S.CellCenter(65, 60)), friend = s.SpawnNear(Def("ruffian"), 3, S.CellCenter(63, 60));
        spike.Burrowed = true;
        friend.Order = foe.Order = new Order { Type = OrderType.Hold };
        foe.Cooldown = friend.Cooldown = 1_000_000;
        Run(s, 200);
        Assert.False(foe.Alive);
        Assert.Equal(friend.Def.MaxHp, friend.Hp);
        AbilityDef[] spells = Data.Abilities;
        Entity ghost = s.SpawnNear(Def("otomo_ghost"), 0, S.CellCenter(30, 30)), machine = s.SpawnNear(Def("grem_mech"), 1, S.CellCenter(33, 30)), theirs = s.SpawnNear(Def("grem_mech"), 2, S.CellCenter(27, 30));
        AbilityDef impound = spells.Single(a => a.Kind == AbilityKind.Lockdown);
        Run(s, 4);
        Assert.False(s.ValidTarget(ghost, impound, machine));
        Assert.True(s.ValidTarget(ghost, impound, theirs));
    }

    [Fact]
    public void A_match_ends_when_one_side_is_left()
    {
        S s = BigGame(MapKind.Quartet, 3, [0, 1, 0, 1]);
        void Raze(int p) { foreach (Entity b in Own(s, p).Where(e => e.IsBuilding).ToArray()) b.Alive = false; }
        Raze(1);
        s.Step(None);
        Assert.Equal(-1, s.Winner);
        Assert.True(s.Players[1].Defeated);
        Assert.Contains(s.Events, e => e.Type == SimEventType.Eliminated && e.Owner == 1);
        Assert.Empty(Own(s, 1));   // the others go on without his units
        s.Players[1].Minerals = 5000;
        Run(s, 50);
        Assert.DoesNotContain(s.Events, e => e.Type == SimEventType.Eliminated);
        Raze(3);
        s.Step(None);
        Assert.True(s.Allied(s.Winner, 0));
        Assert.False(s.Players[0].Defeated || s.Players[2].Defeated);
    }

    [Theory]
    [InlineData(MapKind.Quartet, true, 2500)]
    [InlineData(MapKind.GrandLive, false, 2500)]
    public void Same_seed_with_many_players_gives_the_same_hash(MapKind kind, bool teams, int ticks)
    {
        int n = MapData.PlayersOn(kind);
        S[] s = [.. new int[2].Select(_ => BigGame(kind, 5, teams ? [.. Enumerable.Range(0, n).Select(p => p % 2)] : null))];
        SimpleAi[][] ai = [.. s.Select(_ => Enumerable.Range(0, n).Select(p => new SimpleAi(p, AiLevel.Hard)).ToArray())];
        var c = new List<Command>();
        for (int t = 0; t < ticks; t++)
        {
            for (int k = 0; k < 2; k++)
            {
                c.Clear();
                foreach (SimpleAi x in ai[k]) x.Think(s[k], c);
                s[k].Step(c);
            }
            if (t % 20 == 0) Assert.True(s[0].Hash() == s[1].Hash(), $"Desync at tick {t}");
        }
        Assert.All(s[0].Players, p => Assert.True(Own(s[0], p.Id).Count(e => e.Def.IsWorker) > 8, $"Player {p.Id} has a working base"));
    }

    [Fact]
    public void Computer_players_expand_and_attack_on_the_big_map()
    {
        S s = BigGame(MapKind.Quartet, 2, [0, 0, 1, 1]);
        SimpleAi[] ai = [.. Enumerable.Range(0, 4).Select(p => new SimpleAi(p, AiLevel.Hard))];
        var c = new List<Command>();
        var hurt = new HashSet<(int, int)>();
        var bases = new HashSet<int>();
        for (int t = 0; t < 12 * 60 * S.TicksPerSecond && s.Winner == -1; t++)
        {
            c.Clear();
            foreach (SimpleAi x in ai) x.Think(s, c);
            s.Step(c);
            foreach (SimEvent e in s.Events) if (e.Type == SimEventType.Attack && s.Get(e.Target) is { Owner: >= 0 } v) hurt.Add((e.Owner, v.Owner));
            if (t % 100 == 0) foreach (Entity e in s.Entities) if (e.Alive && e.Def.IsHq && e.Complete && !s.Players.Any(p => s.Map.Bases[p.Start] == (e.CellX, e.CellY))) bases.Add(e.Owner);
        }
        Assert.DoesNotContain(hurt, h => s.Allied(h.Item1, h.Item2));
        Assert.True(hurt.Select(h => h.Item1).Distinct().Count() == 4, "Everybody fights");
        Assert.True(bases.Count >= 3, $"Expansions by {string.Join(",", bases)}");
    }

    /// <summary>At Normal a base has 12 workers, and the plan used to wait for 13 before the second base: for minutes nothing was built any more.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void A_computer_player_at_normal_gets_a_second_base_and_does_not_hoard(int faction)
    {
        var s = new S(Data, MapData.Of(MapKind.Duet), [faction, faction], 3);
        SimpleAi[] ai = [new(0, AiLevel.Normal), new(1, AiLevel.Normal)];
        var c = new List<Command>();
        while (s.Tick < 390 * S.TicksPerSecond)
        {
            c.Clear();
            foreach (SimpleAi a in ai) a.Think(s, c);
            s.Step(c);
        }
        for (int p = 0; p < 2; p++)
        {
            Assert.True(s.Entities.Count(e => e.Alive && e.Owner == p && e.Def.IsHq) >= 2, $"player {p} has one base");
            Assert.True(s.Players[p].Minerals < 1000, $"player {p} has {s.Players[p].Minerals} left");
        }
    }

    /// <summary>The map looks the same from both starting places, so computer players have to use it the same way.</summary>
    [Fact]
    public void Both_starting_places_put_their_first_building_at_the_same_side_of_the_base()
    {
        var s = new S(Data, MapData.Of(MapKind.Duet), [1, 1], 3);
        SimpleAi[] ai = [new(0), new(1)];
        var c = new List<Command>();
        var first = new Entity?[2];
        while ((first[0] == null || first[1] == null) && s.Tick < 200 * S.TicksPerSecond)
        {
            c.Clear();
            foreach (SimpleAi a in ai) a.Think(s, c);
            s.Step(c);
            foreach (Entity e in s.Entities) if (e.Alive && e.IsBuilding && e.Owner >= 0 && !e.Def.IsHq) first[e.Owner] ??= e;
        }
        int n = s.Map.Size;
        Assert.InRange(first[0]!.CellX + first[1]!.CellX + first[0]!.Def.Width, n - 1, n + 1);
        Assert.InRange(first[0]!.CellY + first[1]!.CellY + first[0]!.Def.Height, n - 1, n + 1);
    }
}
