using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Sim;
using Xunit;
using S = Game.Sim.Sim;

public partial class SimTests
{
    internal static readonly GameData Data = GameData.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "game.json")));
    internal static EntityDef Def(string id) => Data.Entities.Single(e => e.Id == id);
    internal static S NewGame(ulong seed = 1) => new(Data, MapData.CreateLadder(), [0, 1], seed);
    internal const int Size = 128;   // of the ladder map and of the arena
    internal static S Arena() => new(Data, MapData.CreateFlat(), [0, 1], 1, startingBases: false);
    internal static readonly Command[] None = [];
    internal static void Run(S sim, int ticks) { for (int i = 0; i < ticks; i++) sim.Step(None); }
    internal static IEnumerable<Entity> Own(S s, int p) => s.Entities.Where(e => e.Alive && e.Owner == p);

    [Fact]
    public void Same_seed_and_ai_give_the_same_hash_every_tick()
    {
        S a = NewGame(7), b = NewGame(7);
        SimpleAi[] ai = [new(0), new(1)], bi = [new(0), new(1)];
        var ca = new List<Command>(); var cb = new List<Command>();
        for (int t = 0; t < 10_000 && a.Winner == -1; t++)
        {
            ca.Clear(); cb.Clear();
            foreach (SimpleAi x in ai) x.Think(a, ca);
            foreach (SimpleAi x in bi) x.Think(b, cb);
            a.Step(ca); b.Step(cb);
            Assert.True(a.Hash() == b.Hash(), $"Desync at tick {t}");
        }
    }

    [Fact]
    public void Bases_are_connected()
    {
        S s = NewGame();
        int Cell(int i) => (s.Map.Bases[i].Y - 1) * Size + s.Map.Bases[i].X;
        for (int i = 1; i < s.Map.Bases.Count; i++) Assert.True(s.Reachable(Cell(0), Cell(i)), $"Base {i}");
    }

    [Fact]
    public void Map_is_fair_and_bases_are_on_flat_ground()
    {
        MapData m = MapData.CreateLadder();
        int last = Size * Size - 1;
        for (int c = 0; c <= last; c++)
        {
            Assert.Equal(m.Height[c], m.Height[last - c]);
            Assert.Equal(m.Wall[c], m.Wall[last - c]);
        }
        // Every ramp must be a real route: both ends reach each other within a short walk.
        S s = NewGame();
        foreach ((int ax, int ay, int bx, int by) in new[] { (28, 91, 28, 78), (32, 66, 45, 66), (61, 102, 61, 89), (74, 103, 87, 95), (25, 19, 25, 32), (60, 66, 47, 72) })
            Assert.InRange(s.WalkCost(ay * Size + ax, by * Size + bx), 1, 260);
        foreach ((int x, int y) in m.Bases) Assert.True(m.Buildable(x, y, 4, 4), $"HQ {x},{y}");
        foreach ((int x, int y) in m.Minerals) Assert.True(m.Buildable(x, y, 2, 1), $"Mineral {x},{y}");
        Assert.Equal(m.Bases.Count, m.Geysers.Count);
        for (int i = 0; i < m.Geysers.Count; i++)
        {
            (int x, int y) = m.Geysers[i];
            Assert.True(m.Buildable(x, y, 3, 2), $"Spring {x},{y}");
            // Three free cells to the HQ, like the minerals, at every base.
            (int hx, int hy) = m.Bases[i];
            Assert.Equal(3, Math.Max(Math.Max(hx - (x + 3), x - (hx + 4)), Math.Max(hy - (y + 2), y - (hy + 4))));
            Assert.Equal(m.Height[hy * Size + hx], m.Height[y * Size + x]);
        }
        // Both players can put an HQ exactly on every free base site.
        for (int i = 2; i < m.Bases.Count; i++)
            Assert.All(new[] { 0, 1 }, p => Assert.True(s.CanPlace(Def(p == 0 ? "adv_hq" : "jus_hq"), p, m.Bases[i].X, m.Bases[i].Y), $"HQ at base {i}"));
        Entity[] solid = [.. s.Entities.Where(e => e.Alive && !e.IsUnit)];
        Assert.All(solid, e => Assert.Equal(e.Def.Width * e.Def.Height, s.Occupancy.Count(o => o == e.Id)));   // nothing overlaps
    }

    internal static Command BuildAt(int player, Entity worker, string id, (int X, int Y) at) =>
        new() { Player = player, Type = CommandType.Build, Units = [worker.Id], Def = Def(id).Index, CellX = at.X, CellY = at.Y };

    /// <summary>Where a worker appears that this main building trains.</summary>
    private static (int X, int Y) Trained(S s, Entity hq)
    {
        string worker = s.Players[hq.Owner].Faction == 0 ? "novelite" : s.Players[hq.Owner].Faction == 1 ? "otomo_worker" : "sapling";
        s.Players[hq.Owner].Minerals = 1000;
        s.Step([new Command { Player = hq.Owner, Type = CommandType.Train, Units = [hq.Id], Def = Def(worker).Index }]);
        for (int t = 0; t < 1000; t++)
        {
            if (s.Events.Find(e => e.Type == SimEventType.Spawn && e.Owner == hq.Owner) is { Def: not null } made) return ((int)(made.From.X.Raw >> 16), (int)(made.From.Y.Raw >> 16));
            s.Step([]);
        }
        throw new Exception("nobody came out");
    }

    [Theory]
    [InlineData(MapKind.Duet)]
    [InlineData(MapKind.Quartet)]
    [InlineData(MapKind.GrandLive)]
    public void Units_leave_a_building_in_front_of_it_at_every_starting_place(MapKind kind)
    {
        MapData map = MapData.Of(kind);
        int n = map.Gather.Count;
        var s = new S(Data, map, [.. Enumerable.Range(0, n).Select(p => p % 3)], 1);
        for (int p = 0; p < n; p++)
        {
            Entity hq = Own(s, p).Single(e => e.Def.IsHq);
            (int x, int y) = Trained(s, hq);
            Assert.Equal((hq.CellX + 4, hq.CellY + 4), (x, y));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Five_units_stand_in_front_and_the_next_ones_go_round_clockwise(int player)
    {
        S s = new(Data, MapData.CreateLadder(), [0, 0], 1);
        Entity hq = Own(s, player).Single(e => e.Def.IsHq);
        for (int i = 0; i < 4; i++) s.SpawnNear(Def("novelite_balloon"), player, hq.Pos);   // supply; they fly, so they are in nobody's way
        foreach (Entity w in Own(s, player).Where(e => e.Def.IsWorker).ToList()) s.Remove(w);
        List<(int X, int Y)> at = [.. Enumerable.Range(0, 20).Select(_ => { hq.Larvae = 3; return Trained(s, hq); }).Select(c => (c.X - hq.CellX, c.Y - hq.CellY))];
        Assert.Equal([(4, 4), (3, 4), (2, 4), (1, 4), (0, 4)], at.Take(5));
        Assert.Equal([(-1, 4), (-1, 3), (-1, 2), (-1, 1), (-1, 0), (-1, -1), (0, -1), (1, -1), (2, -1), (3, -1), (4, -1), (4, 0), (4, 1), (4, 2), (4, 3)], at.Skip(5));
        hq.Larvae = 3;
        Assert.Equal((4, 5), Trained(s, hq) is var next ? (next.X - hq.CellX, next.Y - hq.CellY) : default);   // the wider ring begins in front again
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Units_come_out_beside_the_building_when_its_front_is_blocked(int player)
    {
        S s = NewGame();
        Entity hq = Own(s, player).Single(e => e.Def.IsHq);
        int front = hq.CellY + hq.Def.Height;
        for (int x = hq.CellX - 6; x < hq.CellX + 10; x++) s.Occupancy[front * s.Map.Size + x] = -1;
        Assert.Equal((hq.CellX - 1, front - 1), Trained(s, hq));
        for (int y = front; y < front + 4; y++)
            for (int x = hq.CellX - 6; x < hq.CellX + 10; x++) s.Occupancy[y * s.Map.Size + x] = -1;
        (int cx, int cy) = Trained(s, hq);
        Assert.Equal(0, s.Occupancy[cy * s.Map.Size + cx]);
        Assert.True(Math.Abs(s.Map.Height[cy * s.Map.Size + cx] - s.Map.Height[hq.CellY * s.Map.Size + hq.CellX]) < 8);
    }

    /// <summary>Builds a refinery on the first spring of a player and puts three workers on it.</summary>
    private static Entity Refinery(S s, int player)
    {
        string id = player == 0 ? "adv_gas" : "jus_gas";
        s.Players[player].Minerals = 100;
        s.Step([BuildAt(player, Own(s, player).First(e => e.Def.IsWorker), id, s.Map.Geysers[player])]);
        Run(s, 800);
        Entity r = Own(s, player).Single(e => e.Def.Id == id);
        for (int i = Own(s, player).Count(e => e.Def.IsWorker); i < 4; i++) s.SpawnNear(Def(player == 0 ? "novelite" : "otomo_worker"), player, r.Pos);   // Advent's builder is gone
        Assert.True(r.Complete);
        int[] team = Own(s, player).Where(e => e.Def.IsWorker).Take(3).Select(e => e.Id).ToArray();
        s.Step([new Command { Player = player, Type = CommandType.Gather, Units = team, Target = r.Id }]);
        return r;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Three_workers_harvest_kirameki(int player)
    {
        S s = NewGame();
        Entity r = Refinery(s, player);
        int before = s.Players[player].Gas, left = r.Amount;
        Run(s, 60 * S.TicksPerSecond);
        int income = s.Players[player].Gas - before;
        Assert.InRange(income, 270, 330);   // about 300 a minute, as in Brood War
        Assert.InRange(left - r.Amount - income, 0, 24);   // the rest is being carried
        Assert.Equal(0, s.Players[player].Gas % 8);
    }

    [Fact]
    public void Justice_builder_starts_harvesting_when_the_refinery_is_done()
    {
        S s = NewGame();
        s.Players[1].Minerals = 100;
        Entity w = Own(s, 1).First(e => e.Def.IsWorker);
        s.Step([BuildAt(1, w, "jus_gas", s.Map.Geysers[1])]);
        Run(s, 900);
        Assert.Equal(Own(s, 1).Single(e => e.Def.IsRefinery).Id, w.Order.Target);
        Assert.True(s.Players[1].Gas > 0);
    }

    [Fact]
    public void A_refinery_only_fits_on_a_spring_and_a_spring_needs_a_refinery()
    {
        S s = NewGame();
        s.Players[0].Minerals = 1000;
        (int x, int y) = s.Map.Geysers[0];
        Assert.True(s.CanPlace(Def("adv_gas"), 0, x, y));
        Assert.False(s.CanPlace(Def("adv_gas"), 0, x + 1, y));
        Assert.False(s.CanPlace(Def("adv_gas"), 0, 25, 100));
        Assert.False(s.CanPlace(Def("adv_evo"), 0, x, y));
        Entity w = Own(s, 0).First(e => e.Def.IsWorker), spring = s.Entities.First(e => e.Alive && e.Def.IsGeyser && e.CellX == x && e.CellY == y);
        s.Step([new Command { Player = 0, Type = CommandType.Gather, Units = [w.Id], Target = spring.Id }]);
        Run(s, 200);
        Assert.Equal(0, s.Players[0].Gas);
        Assert.False(s.Get(w.Order.Target)!.Def.IsGeyser);
    }

    [Fact]
    public void A_spring_comes_back_with_what_was_left_when_its_refinery_is_gone()
    {
        S s = NewGame();
        Entity r = Refinery(s, 0);
        Run(s, 600);
        int left = r.Amount, cell = s.CellOf(r.Pos);
        Assert.InRange(left, 1, 4999);
        r.Hp = Fix.FromMilli(1);
        Entity enemy = s.SpawnNear(Def("rosarian"), 1, r.Pos);
        Run(s, 5);   // it has to see the target first
        s.Step([new Command { Player = 1, Type = CommandType.Attack, Units = [enemy.Id], Target = r.Id }]);
        for (int i = 0; i < 400 && r.Alive && r.Def.IsRefinery; i++) { left = r.Amount; s.Step(None); }
        Entity spring = s.Get(s.Occupancy[cell])!;
        Assert.True(spring.Def.IsGeyser);
        Assert.InRange(spring.Amount, left - 8, left);
        Run(s, 100);
        Assert.DoesNotContain(Own(s, 0), e => e.Inside);
        Assert.All(Own(s, 0).Where(e => e.Def.IsWorker && e.Order.Type == OrderType.Gather), e => Assert.NotEqual(spring.Id, e.Order.Target));
    }

    [Fact]
    public void An_empty_spring_still_gives_a_little()
    {
        S s = NewGame();
        Entity r = Refinery(s, 0);
        r.Amount = 0;
        int before = s.Players[0].Gas;
        Run(s, 600);
        Assert.InRange(s.Players[0].Gas - before, 10, 60);
        Assert.Equal(0, r.Amount);
    }

    [Fact]
    public void A_worker_inside_a_refinery_cannot_be_seen_or_hit()
    {
        S s = NewGame();
        Entity r = Refinery(s, 0);
        s.SpawnNear(Def("chattini_vessel"), 1, r.Pos);   // sees everything around, unarmed
        int inside = 0;
        for (int i = 0; i < 400; i++)
        {
            s.Step(None);
            Entity[] hidden = [.. Own(s, 0).Where(e => e.Inside)];
            Assert.True(hidden.Length <= 1);
            foreach (Entity w in hidden) { inside++; Assert.False(s.IsVisible(1, w)); Assert.True(s.IsVisible(0, w)); }
        }
        Assert.InRange(inside, 100, 400);
        Assert.True(s.IsVisible(1, r));
    }

    [Fact]
    public void Kirameki_is_spent_and_refunded()
    {
        S s = NewGame();
        Player p = s.Players[1];
        p.Minerals = 5000;
        Entity b = s.PlaceStatic(Def("jus_barracks"), 1, 98, 24);
        s.PlaceStatic(Def("jus_academy"), 1, 98, 29);
        var train = new Command { Player = 1, Type = CommandType.Train, Units = [b.Id], Def = Def("otomo_medic").Index };
        s.Step([train]);
        Assert.Empty(b.TrainQueue);   // no Kirameki yet
        p.Gas = 40;
        s.Step([train, train]);
        Assert.Single(b.TrainQueue);
        Assert.Equal(15, p.Gas);
        s.Step([new Command { Player = 1, Type = CommandType.CancelTrain, Units = [b.Id] }]);
        Assert.Equal(40, p.Gas);
    }

    // ---- Tech tree ----

    /// <summary>The same order as in Brood War. The building in the comment is the one it stands for.</summary>
    [Theory]
    [InlineData("adv_pool", "adv_hq")]            // Spawning Pool: Hatchery
    [InlineData("adv_evo", "adv_hq")]             // Evolution Chamber: Hatchery
    [InlineData("adv_creep", "adv_hq")]           // Creep Colony: Hatchery
    [InlineData("adv_sunken", "adv_pool")]        // Sunken Colony: Spawning Pool
    [InlineData("adv_spore", "adv_evo")]          // Spore Colony: Evolution Chamber
    [InlineData("adv_den", "adv_pool")]           // Hydralisk Den: Spawning Pool
    [InlineData("adv_lair", "adv_pool")]          // Lair: Spawning Pool
    [InlineData("adv_spire", "adv_lair")]         // Spire: Lair
    [InlineData("adv_nest", "adv_lair")]          // Queen's Nest: Lair
    [InlineData("adv_hive", "adv_nest")]          // Hive: Queen's Nest
    [InlineData("adv_gspire", "adv_hive")]        // Greater Spire: Hive
    [InlineData("adv_cavern", "adv_hive")]        // Ultralisk Cavern: Hive
    [InlineData("adv_mound", "adv_hive")]         // Defiler Mound: Hive
    [InlineData("jus_barracks", "jus_hq")]        // Barracks: Command Center
    [InlineData("jus_ebay", "jus_hq")]            // Engineering Bay: Command Center
    [InlineData("jus_turret", "jus_ebay")]        // Missile Turret: Engineering Bay
    [InlineData("jus_academy", "jus_barracks")]   // Academy: Barracks
    [InlineData("jus_bunker", "jus_barracks")]    // Bunker: Barracks
    [InlineData("jus_factory", "jus_barracks")]   // Factory: Barracks
    [InlineData("jus_armory", "jus_factory")]     // Armory: Factory
    [InlineData("jus_starport", "jus_factory")]   // Starport: Factory
    [InlineData("jus_science", "jus_starport")]   // Science Facility: Starport
    [InlineData("jus_supply", "")]
    [InlineData("jus_gas", "")]
    [InlineData("adv_gas", "")]
    public void Buildings_unlock_like_in_brood_war(string id, string needs)
    {
        Assert.Equal(needs == "" ? [] : [Def(needs).Index], Def(id).Requires);
        if (needs == "") return;
        // It really is refused without, and allowed with.
        S s = Arena();
        int player = Def(id).Faction;
        Assert.False(s.HasTech(player, Def(id)));
        s.PlaceStatic(Def(needs), player, 40, 40);
        Assert.True(s.HasTech(player, Def(id)));
    }

    [Theory]
    [InlineData("ruffian", "adv_pool", null)]
    [InlineData("pebble", "adv_den", null)]
    [InlineData("jailbird", "adv_spire", null)]
    [InlineData("jailbird_chick", "adv_spire", null)]
    [InlineData("page", "adv_nest", null)]
    [InlineData("novelknight", "adv_cavern", null)]
    [InlineData("bookwyrm", "adv_mound", null)]
    [InlineData("otomo_hellbat", "jus_academy", null)]
    [InlineData("otomo_medic", "jus_academy", null)]
    [InlineData("otomo_ghost", "jus_academy,jus_covert", null)]
    [InlineData("rosarian", "", "jus_machine")]
    [InlineData("grem_mech", "jus_armory", null)]
    [InlineData("chattini_dropship", "", "jus_control")]
    [InlineData("chattini_vessel", "jus_science", "jus_control")]
    [InlineData("chattini_valkyrie", "jus_armory", "jus_control")]
    [InlineData("chattini_cruiser", "jus_physics", "jus_control")]
    public void Units_unlock_like_in_brood_war(string id, string needs, string? addon)
    {
        S s = Arena();
        EntityDef d = Def(id);
        EntityDef home = Data.Entities.First(e => e.Trains.Contains(d.Index));
        Entity b = s.PlaceStatic(home, d.Faction, 40, 40);
        int free = 50;
        foreach (string n in needs.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            Assert.False(s.CanTrain(b, d));
            s.PlaceStatic(Def(n), d.Faction, free += 5, 40);
        }
        if (addon != null)
        {
            Assert.False(s.CanTrain(b, d));
            s.PlaceStatic(Def(addon), d.Faction, 60, 60);   // somewhere else does not count
            Assert.False(s.CanTrain(b, d));
            (int x, int y) = S.AddonSite(b);
            s.PlaceStatic(Def(addon), d.Faction, x, y);
        }
        Assert.True(s.CanTrain(b, d));
    }

    [Fact]
    public void The_hq_grows_twice_and_still_counts_as_what_it_was()
    {
        S s = NewGame();
        Player p = s.Players[0];
        p.Minerals = p.Gas = 2000;
        Entity hq = Own(s, 0).Single(e => e.IsBuilding);
        var up = (string id) => new Command { Player = 0, Type = CommandType.Upgrade, Units = [hq.Id], Def = Def(id).Index };
        s.Step([up("adv_lair")]);
        Assert.Equal(0, hq.MorphTo);   // needs the pool
        s.PlaceStatic(Def("adv_pool"), 0, 25, 100);
        s.Step([up("adv_hive")]);
        Assert.Equal(0, hq.MorphTo);   // no skipping
        s.Step([up("adv_lair")]);
        Assert.Equal((1850, 1900), (p.Minerals, p.Gas));
        Run(s, Def("adv_lair").BuildTicks);
        Assert.Equal("adv_lair", hq.Def.Id);
        Assert.Equal(Fix.FromInt(1800), hq.Hp);
        Assert.True(s.Owns(0, Def("adv_hq").Index));
        s.PlaceStatic(Def("adv_nest"), 0, 25, 104);
        s.Step([up("adv_hive")]);
        Run(s, Def("adv_hive").BuildTicks);
        Assert.Equal("adv_hive", hq.Def.Id);
        Assert.True(s.Owns(0, Def("adv_lair").Index) && hq.Def.IsHq && hq.Def.Larvae);
        Assert.Contains(Def("ruffian").Index, hq.Def.Trains);
        Assert.Equal(18, p.SupplyCap);
        int before = p.Minerals;
        Run(s, 300);
        Assert.True(p.Minerals > before);   // mining never stopped
    }

    [Fact]
    public void Larvae_hatch_side_by_side_and_come_back()
    {
        S s = NewGame();
        Player p = s.Players[0];
        p.Minerals = 1000;
        Entity hq = Own(s, 0).Single(e => e.IsBuilding);
        var train = new Command { Player = 0, Type = CommandType.Train, Units = [hq.Id], Def = Def("novelite").Index };
        s.Step([train, train, train, train]);
        Assert.Equal(3, hq.TrainQueue.Count);
        Assert.Equal(0, hq.Larvae);
        Assert.Equal(14, p.SupplyUsed);
        s.Step([new Command { Player = 0, Type = CommandType.CancelTrain, Units = [hq.Id] }]);
        Assert.Equal((2, 1), (hq.TrainQueue.Count, hq.Larvae));
        Run(s, 300);
        Assert.Equal(6, Own(s, 0).Count(e => e.Def.IsWorker));   // both at the same time
        Run(s, S.LarvaTicks * 2);
        Assert.Equal(S.MaxLarvae, hq.Larvae);
    }

    [Fact]
    public void Balloons_carry_the_supply_of_advent()
    {
        S s = NewGame();
        Player p = s.Players[0];
        s.SpawnNear(Def("novelite_balloon"), 0, S.CellCenter(25, 95));
        s.Step(None);
        Assert.Equal(34, p.SupplyCap);
        foreach (Entity e in Own(s, 0).Where(e => e.Def.Id == "novelite_balloon").ToArray()) e.Hp = Fix.Zero;
        Entity gun = s.PlaceStatic(Def("jus_turret"), 1, 27, 95);
        Run(s, 200);
        Assert.Equal(2, p.SupplyCap);
        Assert.True(gun.Alive);
    }

    [Fact]
    public void Units_evolve()
    {
        S s = Arena();
        Player p = s.Players[0];
        p.Minerals = p.Gas = 1000;
        s.PlaceStatic(Def("adv_hive"), 0, 30, 30);
        Learn(s, 0, "up_lurker");
        s.PlaceStatic(Def("adv_hq"), 0, 20, 30);
        for (int i = 0; i < 2; i++) s.SpawnNear(Def("novelite_balloon"), 0, S.CellCenter(20, 20));   // a Spiked Pebble needs one more supply
        s.PlaceStatic(Def("adv_den"), 0, 36, 30);
        s.PlaceStatic(Def("adv_gspire"), 0, 42, 30);
        Entity a = s.SpawnNear(Def("pebble"), 0, S.CellCenter(40, 40)), b = s.SpawnNear(Def("jailbird"), 0, S.CellCenter(44, 40)), c = s.SpawnNear(Def("jailbird"), 0, S.CellCenter(48, 40));
        a.Hp -= Fix.FromInt(10);
        s.Step(None);
        Command Up(Entity e, string id) => new() { Player = 0, Type = CommandType.Upgrade, Units = [e.Id], Def = Def(id).Index };
        s.Step([Up(a, "pebble_spike"), Up(b, "jailbird_warden"), Up(c, "jailbird_storm"), Up(c, "pebble_spike")]);
        FixVec2 at = a.Pos;
        s.Step([new Command { Player = 0, Type = CommandType.Move, Units = [a.Id], Pos = S.CellCenter(60, 60) }]);   // a cocoon does not listen
        Run(s, 600);
        Assert.Equal(["pebble_spike", "jailbird_warden", "jailbird_storm"], new[] { a, b, c }.Select(e => e.Def.Id));
        Assert.Equal(at, a.Pos);
        Assert.True(a.Hp >= a.Def.MaxHp - Fix.FromInt(10) && a.Hp < a.Def.MaxHp);   // the wound stays, apart from what grew back
        Assert.Equal((1000 - 50 - 50 - 150, 1000 - 100 - 100 - 50), (p.Minerals, p.Gas));
        Assert.Equal(12, p.SupplyUsed);
    }

    [Fact]
    public void An_addon_is_built_by_its_building_and_blocks_it_meanwhile()
    {
        S s = NewGame();
        Player p = s.Players[1];
        p.Minerals = p.Gas = 1000;
        Entity f = s.PlaceStatic(Def("jus_factory"), 1, 96, 24);
        s.Step([new Command { Player = 1, Type = CommandType.Upgrade, Units = [f.Id], Def = Def("jus_control").Index }]);
        Assert.Null(s.AddonOn(f));   // belongs to the starport
        s.Step([new Command { Player = 1, Type = CommandType.Upgrade, Units = [f.Id], Def = Def("jus_machine").Index },
            new Command { Player = 1, Type = CommandType.Train, Units = [f.Id], Def = Def("grem").Index }]);
        Run(s, 590);
        Assert.False(s.AddonOn(f)!.Complete);
        Assert.False(f.TrainStarted);
        Run(s, 20);
        Assert.True(s.AddonOn(f)!.Complete);
        Assert.True(f.TrainStarted);
        Assert.True(s.CanTrain(f, Def("rosarian")));
    }

    // ---- New units ----

    [Fact]
    public void Medics_heal_infantry_but_not_machines()
    {
        S s = Arena();
        Entity medic = s.SpawnNear(Def("otomo_medic"), 1, S.CellCenter(40, 40)), marine = s.SpawnNear(Def("otomo_marine"), 1, S.CellCenter(44, 40)), bike = s.SpawnNear(Def("grem"), 1, S.CellCenter(40, 44));
        marine.Hp = bike.Hp = Fix.FromInt(10);
        Run(s, 200);
        Assert.Equal(marine.Def.MaxHp, marine.Hp);
        Assert.Equal(Fix.FromInt(10), bike.Hp);
        Assert.True(medic.Alive);
    }

    [Fact]
    public void Chicks_blow_themselves_up_on_flyers()
    {
        S s = Arena();
        Entity chick = s.SpawnNear(Def("jailbird_chick"), 0, S.CellCenter(40, 40)), target = s.SpawnNear(Def("chattini_dropship"), 1, S.CellCenter(45, 40));
        Run(s, 100);
        Assert.False(chick.Alive);
        Assert.Equal(target.Def.MaxHp - Fix.FromInt(109), target.Hp);
    }

    [Fact]
    public void Spikes_hit_everything_in_a_line()
    {
        S s = Arena();
        Entity a = s.SpawnNear(Def("pebble_spike"), 0, S.CellCenter(40, 40));
        a.Burrowed = true;
        Entity[] line = [.. Enumerable.Range(0, 3).Select(i => s.SpawnNear(Def("otomo_medic"), 1, S.CellCenter(43 + i, 40)))];
        Entity aside = s.SpawnNear(Def("otomo_medic"), 1, S.CellCenter(43, 43));
        foreach (Entity e in line) e.Order = new Order { Type = OrderType.Hold };
        aside.Order = new Order { Type = OrderType.Hold };
        for (int i = 0; i < 40 && line[0].Hp == line[0].Def.MaxHp; i++) s.Step(None);
        Assert.All(line, e => Assert.True(e.Hp < e.Def.MaxHp));
        Assert.Equal(aside.Def.MaxHp, aside.Hp);
        Assert.True(a.Alive);
    }

    [Fact]
    public void A_dropship_carries_troops_over_cliffs()
    {
        S s = new(Data, MapData.CreateLadder(), [0, 1], 1, startingBases: false);
        Entity ship = s.SpawnNear(Def("chattini_dropship"), 1, S.CellCenter(103, 26));
        int[] marines = [.. Enumerable.Range(0, 5).Select(i => s.SpawnNear(Def("otomo_marine"), 1, S.CellCenter(100 + i, 28)).Id)];
        int tank = s.SpawnNear(Def("rosarian"), 1, S.CellCenter(103, 29)).Id;
        s.Step([new Command { Player = 1, Type = CommandType.Load, Units = [.. marines, tank], Target = ship.Id }]);
        Run(s, 200);
        Assert.InRange(s.CargoUsed(ship), 5, 8);   // the tank only fits if it came early
        int aboard = s.CargoUsed(ship);
        Entity rider = s.Get(marines.First(id => s.Get(id)!.Container == ship.Id))!;
        Assert.True(rider.Inside);
        FixVec2 goal = S.CellCenter(66, 20);
        s.Step([new Command { Player = 1, Type = CommandType.Unload, Units = [ship.Id], Pos = goal }]);
        Run(s, 250);
        Assert.Equal(0, s.CargoUsed(ship));
        Assert.False(rider.Inside);
        Assert.True((rider.Pos - goal).Length < Fix.FromInt(4));
        Assert.Equal(0, s.Occupancy[s.CellOf(rider.Pos)]);
        Assert.True(aboard > 0);
    }

    [Fact]
    public void Passengers_shoot_out_of_a_bunker_and_survive_it()
    {
        S s = Arena();
        Entity bunker = s.PlaceStatic(Def("jus_bunker"), 1, 40, 40);
        int[] marines = [.. Enumerable.Range(0, 5).Select(i => s.SpawnNear(Def("otomo_marine"), 1, S.CellCenter(39 + i, 43)).Id)];
        s.Step([new Command { Player = 1, Type = CommandType.Load, Units = marines, Target = bunker.Id }]);
        Run(s, 60);
        Assert.Equal(4, s.CargoUsed(bunker));
        s.Step([new Command { Player = 1, Type = CommandType.Move, Units = marines, Pos = S.CellCenter(20, 90) }]);   // the fifth leaves, the others stay
        Entity victim = s.SpawnNear(Def("novelknight"), 0, S.CellCenter(47, 41));
        victim.Order = new Order { Type = OrderType.Hold };
        Run(s, 40);
        Assert.True(victim.Hp < victim.Def.MaxHp);
        Assert.All(marines.Take(4), id => Assert.Equal(Def("otomo_marine").MaxHp, s.Get(id)!.Hp));
        victim.Hp = victim.Def.MaxHp;
        bunker.Hp = Fix.FromInt(5);
        s.Step([new Command { Player = 0, Type = CommandType.Attack, Units = [victim.Id], Target = bunker.Id }]);
        for (int i = 0; i < 200 && bunker.Alive; i++) s.Step(None);
        Assert.False(bunker.Alive);
        Assert.Equal(5, marines.Count(id => s.Get(id) is { Container: 0 }));
    }

    [Theory]
    [InlineData("adv_sunken", "otomo_marine", true)]
    [InlineData("adv_sunken", "chattini_wraith", false)]
    [InlineData("adv_spore", "chattini_wraith", true)]
    [InlineData("jus_turret", "jailbird", true)]
    [InlineData("jus_turret", "ruffian", false)]
    public void Defence_buildings_shoot(string building, string intruder, bool hits)
    {
        S s = Arena();
        int side = Def(building).Faction;
        s.PlaceStatic(Def(building), side, 40, 40);
        Entity t = s.SpawnNear(Def(intruder), 1 - side, S.CellCenter(46, 41));
        t.Order = new Order { Type = OrderType.Move, Goal = t.Pos, Slot = t.Pos };
        Run(s, 60);
        Assert.Equal(hits, t.Hp < t.Def.MaxHp || !t.Alive);
    }

    [Fact]
    public void Ai_builds_refineries_and_spends_kirameki()
    {
        S s = NewGame(5);
        SimpleAi[] ai = [new(0), new(1)];
        var c = new List<Command>();
        var trained = new HashSet<string>[] { [], [] };
        for (int t = 0; t < 9 * 60 * S.TicksPerSecond && s.Winner == -1; t++)
        {
            c.Clear();
            foreach (SimpleAi x in ai) x.Think(s, c);
            s.Step(c);
            foreach (SimEvent e in s.Events) if (e.Type == SimEventType.Spawn && e.Def.Gas > 0) trained[e.Owner].Add(e.Def.Id);
        }
        Assert.All(trained, t => Assert.True(t.Count >= 3, string.Join(",", t)));
    }

    [Fact]
    public void High_ground_is_hidden_from_below_but_sees_down()
    {
        S s = new(Data, MapData.CreateLadder(), [0, 1], 1, startingBases: false);
        Entity high = s.SpawnNear(Def("otomo_marine"), 1, S.CellCenter(20, 87)), low = s.SpawnNear(Def("pebble"), 0, S.CellCenter(20, 80));
        Assert.True(s.Map.Height[s.CellOf(high.Pos)] > s.Map.Height[s.CellOf(low.Pos)]);
        s.Step(None);
        Assert.True(s.IsVisible(1, low));
        Assert.False(s.IsVisible(0, high));
    }

    [Fact]
    public void Army_walks_from_main_to_enemy_main_over_the_ramps()
    {
        S s = new(Data, MapData.CreateLadder(), [0, 1], 1, startingBases: false);
        int[] ids = Enumerable.Range(0, 40).Select(i => s.SpawnNear(Def("ruffian"), 0, S.CellCenter(22 + i % 8, 98 + i / 8)).Id).ToArray();
        FixVec2 goal = S.CellCenter(103, 26);
        s.Step([new Command { Player = 0, Type = CommandType.Move, Units = ids, Pos = goal }]);
        Run(s, 90 * S.TicksPerSecond);
        Assert.All(ids, id => Assert.True((s.Get(id)!.Pos - goal).Length < Fix.FromInt(8)));
    }

    [Fact]
    public void Workers_mine()
    {
        S s = NewGame();
        Run(s, 60 * S.TicksPerSecond);
        Assert.InRange(s.Players[0].Minerals, 400, 520);   // four workers
        Assert.InRange(s.Players[0].Minerals - s.Players[1].Minerals, -60, 60);
    }

    [Theory]
    [InlineData("rosarian", "novelknight", 29000)]   // 30 explosive - 1 armor, all of it against Large
    [InlineData("rosarian", "pebble", 22500)]       // three quarters against Medium
    [InlineData("rosarian", "ruffian", 15000)]      // half against Small
    [InlineData("grem", "ruffian", 20000)]          // 20 concussive
    [InlineData("grem", "pebble", 10000)]
    [InlineData("grem", "novelknight", 4750)]
    [InlineData("ruffian", "chattini_cruiser", 2000)]
    public void Damage_uses_type_size_and_armor(string attacker, string target, int expected) =>
        Assert.Equal(Fix.FromMilli(expected), S.DamageOf(Def(attacker).Weapon!, Def(target)));

    [Fact]
    public void Group_arrives_and_goes_idle()
    {
        S s = Arena();
        int[] ids = Enumerable.Range(0, 60).Select(i => s.SpawnNear(Def("otomo_marine"), 0, S.CellCenter(6 + i % 10, 80 + i / 10)).Id).ToArray();
        FixVec2 goal = S.CellCenter(80, 30);
        s.Step([new Command { Player = 0, Type = CommandType.Move, Units = ids, Pos = goal }]);
        Run(s, 60 * S.TicksPerSecond);
        Assert.All(ids, id => Assert.Equal(OrderType.None, s.Get(id)!.Order.Type));
        Assert.All(ids, id => Assert.True((s.Get(id)!.Pos - goal).Length < Fix.FromInt(8)));
    }

    private static Command Rally(Entity b, FixVec2 at, int target = 0) => new() { Player = b.Owner, Type = CommandType.Rally, Units = [b.Id], Pos = at, Target = target };

    /// <summary>Trains one worker in this building and returns it as soon as it is there.</summary>
    private static Entity NewWorker(S s, Entity b, string id)
    {
        s.Players[b.Owner].Minerals += 50;
        HashSet<int> old = [.. s.Entities.Where(e => e.Alive).Select(e => e.Id)];
        s.Step([new Command { Player = b.Owner, Type = CommandType.Train, Units = [b.Id], Def = Def(id).Index }]);
        for (int i = 0; i <= Def(id).BuildTicks + 1; i++)
        {
            if (Own(s, b.Owner).FirstOrDefault(e => e.Def.Id == id && !old.Contains(e.Id)) is { } w) return w;
            s.Step(None);
        }
        throw new Exception($"No {id} came out");
    }

    [Theory]
    [InlineData(0, "novelite")]
    [InlineData(1, "otomo_worker")]
    public void New_workers_wait_unless_the_rally_is_on_a_resource(int player, string id)
    {
        S s = NewGame();
        Entity hq = Own(s, player).Single(e => e.IsBuilding);
        Entity w = NewWorker(s, hq, id);
        Run(s, 50);
        Assert.Equal(OrderType.None, w.Order.Type);
        Entity patch = s.Entities.Where(e => e.Alive && e.IsResource && !e.Def.IsGeyser).MinBy(e => (e.Pos - hq.Pos).LengthSquared.Raw)!;
        s.Step([Rally(hq, patch.Pos, patch.Id)]);
        w = NewWorker(s, hq, id);
        Assert.Equal((OrderType.Gather, patch.Id), (w.Order.Type, w.Order.Target));
        s.Step([Rally(hq, hq.Pos, hq.Id)]);   // on itself: off again
        Assert.Equal((false, 0), (hq.HasRally, hq.RallyTarget));
        w = NewWorker(s, hq, id);
        Run(s, 5);
        Assert.Equal(OrderType.None, w.Order.Type);
    }

    [Theory]
    [InlineData(0, "adv_hq", "novelite", 2)]
    [InlineData(0, "adv_hq", "novelite", 4)]
    [InlineData(0, "adv_hq", "novelite", 6)]
    [InlineData(1, "jus_hq", "otomo_worker", 3)]
    [InlineData(1, "jus_hq", "otomo_worker", 5)]
    [InlineData(1, "jus_hq", "otomo_worker", 7)]
    public void Workers_rallied_at_a_new_base_mine_there(int player, string hqId, string id, int site)
    {
        S s = NewGame();
        foreach (Entity e in Own(s, player).Where(e => e.IsUnit).ToArray()) e.Alive = false;
        s.Step(None);
        Entity hq = s.PlaceStatic(Def(hqId), player, s.Map.Bases[site].X, s.Map.Bases[site].Y);
        hq.Larvae = hq.Def.Larvae ? 1 : 0;
        Entity patch = s.Entities.Where(e => e.Alive && e.IsResource && !e.Def.IsGeyser).MinBy(e => (e.Pos - hq.Pos).LengthSquared.Raw)!;
        s.Step([Rally(hq, patch.Pos, patch.Id)]);
        Entity w = NewWorker(s, hq, id);
        int before = s.Players[player].Minerals;
        for (int i = 0; i < 700; i++) { s.Step(None); Assert.True((w.Pos - hq.Pos).Length < Fix.FromInt(12)); }
        Assert.InRange(s.Players[player].Minerals - before, 16, 64);
        Assert.Equal(OrderType.Gather, w.Order.Type);
    }

    [Fact]
    public void Workers_can_be_rallied_into_a_refinery_and_go_on_with_the_next_patch()
    {
        S s = NewGame();
        Entity hq = Own(s, 1).Single(e => e.IsBuilding);
        (int x, int y) = s.Map.Geysers[1];
        Entity spring = s.Entities.First(e => e.Alive && e.Def.IsGeyser && e.CellX == x && e.CellY == y);
        s.Step([Rally(hq, spring.Pos, spring.Id)]);
        Assert.Equal((true, 0), (hq.HasRally, hq.RallyTarget));   // a bare spring is only a place
        Entity r = Refinery(s, 1);
        s.Step([Rally(hq, r.Pos, r.Id)]);
        Assert.Equal((false, r.Id), (hq.HasRally, hq.RallyTarget));
        Entity w = NewWorker(s, hq, "otomo_worker");
        Assert.Equal((OrderType.Gather, r.Id), (w.Order.Type, w.Order.Target));
        Entity[] line = [.. s.Entities.Where(e => e.Alive && e.IsResource && !e.Def.IsGeyser).OrderBy(e => (e.Pos - hq.Pos).LengthSquared.Raw)];
        s.Step([Rally(hq, line[0].Pos, line[0].Id)]);
        line[0].Amount = 1;
        s.Step([new Command { Player = 1, Type = CommandType.Gather, Units = [w.Id], Target = line[0].Id }]);
        for (int i = 0; i < 1500 && line[0].Alive; i++) s.Step(None);
        Assert.Contains(line[1..8], m => m.Id == hq.RallyTarget && m.Alive);
    }

    [Fact]
    public void Fighters_of_a_hatchery_keep_their_own_rally()
    {
        S s = NewGame();
        Entity hq = Own(s, 0).Single(e => e.IsBuilding), patch = s.Entities.First(e => e.Alive && e.IsResource && !e.Def.IsGeyser);
        FixVec2 front = S.CellCenter(30, 90);
        s.Step([Rally(hq, front), Rally(hq, patch.Pos, patch.Id)]);
        Assert.Equal((true, front, patch.Id), (hq.HasRally, hq.Rally, hq.RallyTarget));
        // A barracks has no workers: for it the patch is a place like any other.
        Entity cell = s.PlaceStatic(Def("jus_barracks"), 1, 60, 60);
        s.Step([Rally(cell, patch.Pos, patch.Id)]);
        Assert.Equal((true, 0), (cell.HasRally, cell.RallyTarget));
    }

    [Theory]
    [InlineData("otomo_marine", OrderType.None, true)]
    [InlineData("otomo_marine", OrderType.Hold, false)]
    [InlineData("otomo_worker", OrderType.None, false)]
    public void Idle_friends_in_sight_help_whoever_is_attacked(string id, OrderType order, bool comes)
    {
        S s = Arena();
        Entity victim = s.PlaceStatic(Def("jus_supply"), 1, 40, 40), helper = s.SpawnNear(Def(id), 1, S.CellCenter(47, 41)), far = s.SpawnNear(Def(id), 1, S.CellCenter(60, 41));
        Entity foe = s.SpawnNear(Def("pebble"), 0, S.CellCenter(35, 41));
        FixVec2 stood = far.Pos;
        if (order == OrderType.Hold) s.Step([new Command { Player = 1, Type = CommandType.Hold, Units = [helper.Id] }]);
        s.Step([new Command { Player = 0, Type = CommandType.Attack, Units = [foe.Id], Target = victim.Id }]);
        Assert.True(S.EdgeDistance(helper, foe) > Fix.FromInt(8));   // too far away to be noticed otherwise
        Run(s, 160);
        Assert.Equal(comes, foe.Hp < foe.Def.MaxHp || !foe.Alive);
        Assert.Equal(stood, far.Pos);
    }

    [Fact]
    public void Helpers_give_up_when_told_to_move_or_when_the_attacker_is_gone()
    {
        S s = Arena();
        s.PlaceStatic(Def("jus_supply"), 1, 40, 40);
        Entity helper = s.SpawnNear(Def("otomo_marine"), 1, S.CellCenter(47, 41)), foe = s.SpawnNear(Def("pebble"), 0, S.CellCenter(35, 41));
        for (int i = 0; i < 100 && helper.Foe == 0; i++) s.Step(None);
        Assert.Equal(foe.Id, helper.Foe);
        s.Step([new Command { Player = 1, Type = CommandType.Move, Units = [helper.Id], Pos = S.CellCenter(60, 41) }]);
        Assert.Equal(0, helper.Foe);
        Run(s, 400);
        Assert.True((helper.Pos - S.CellCenter(60, 41)).Length < Fix.One);
        helper.Foe = foe.Id;
        foe.Alive = false;
        s.Step(None);
        Assert.Equal((0, 0), (helper.Foe, helper.Target));
    }

    [Fact]
    public void A_move_onto_a_friend_follows_it()
    {
        S s = Arena();
        Entity a = s.SpawnNear(Def("otomo_marine"), 1, S.CellCenter(40, 40)), b = s.SpawnNear(Def("otomo_marine"), 1, S.CellCenter(44, 40));
        s.Step([new Command { Player = 1, Type = CommandType.Move, Units = [a.Id, b.Id], Target = b.Id, Pos = b.Pos }]);
        Assert.Equal((OrderType.Move, b.Id, OrderType.None), (a.Order.Type, a.Order.Target, b.Order.Type));
        s.Step([new Command { Player = 1, Type = CommandType.Move, Units = [b.Id], Pos = S.CellCenter(60, 50) }]);
        Run(s, 400);
        Assert.True((b.Pos - S.CellCenter(60, 50)).Length < Fix.One);
        Assert.True((a.Pos - b.Pos).Length < Fix.FromInt(3));
        b.Alive = false;
        Run(s, 3);
        Assert.Equal(OrderType.None, a.Order.Type);
    }

    [Fact]
    public void Supply_blocks_production_until_there_is_room()
    {
        S s = NewGame();
        Entity hq = Own(s, 1).Single(e => e.IsBuilding);
        s.Players[1].Minerals = 1000;
        for (int i = 0; i < 4; i++) s.SpawnNear(Def("otomo_marine"), 1, S.CellCenter(100, 30));
        var train = new Command { Player = 1, Type = CommandType.Train, Units = [hq.Id], Def = Def("otomo_worker").Index };
        s.Step([train, train, train, train, train]);
        Run(s, 5 * 300 + 100);
        Assert.Equal(10, Own(s, 1).Count(e => e.IsUnit));
        Assert.Equal(3, hq.TrainQueue.Count);
        Assert.Equal(20, s.Players[1].SupplyUsed);
    }

    [Theory]
    [InlineData(0, "adv_evo", 18)]
    [InlineData(1, "jus_supply", 36)]
    public void Worker_builds_then_returns_to_mining(int player, string id, int cap)
    {
        S s = NewGame();
        s.Players[player].Minerals = 100;
        Entity w = Own(s, player).First(e => e.Def.IsWorker);
        (int x, int y) = player == 0 ? (25, 100) : (101, 26);
        s.Step([new Command { Player = player, Type = CommandType.Build, Units = [w.Id], Def = Def(id).Index, CellX = x, CellY = y }]);
        Run(s, 600 + 250);
        Entity built = Own(s, player).Single(e => e.Def.Id == id);
        Assert.True(built.Complete);
        Assert.Equal(built.Def.MaxHp, built.Hp);
        Assert.Equal(cap, s.Players[player].SupplyCap);
        // Advent's worker has turned into the building, as in Brood War.
        if (player == 0) { Assert.False(w.Alive); Assert.Equal(3, Own(s, 0).Count(e => e.Def.IsWorker)); }
        else Assert.Equal(OrderType.Gather, w.Order.Type);
    }

    [Fact]
    public void Cannot_command_enemy_units_or_skip_tech()
    {
        S s = NewGame();
        s.Players[0].Minerals = 1000;
        Entity mine = Own(s, 0).First(e => e.Def.IsWorker), enemy = Own(s, 1).First(e => e.Def.IsWorker);
        s.Step([
            new Command { Player = 0, Type = CommandType.Stop, Units = [enemy.Id] },
            new Command { Player = 0, Type = CommandType.Build, Units = [mine.Id], Def = Def("adv_den").Index, CellX = 25, CellY = 100 },
        ]);
        Assert.Equal(OrderType.Gather, enemy.Order.Type);
        Assert.Equal(OrderType.Gather, mine.Order.Type);
    }

    [Fact]
    public void Flyers_cross_cliffs_and_forest_and_can_stop_anywhere()
    {
        S s = new(Data, MapData.CreateLadder(), [0, 1], 1, startingBases: false);
        int wall = Array.FindIndex(s.Map.Wall, 64 * Size + 5, w => w);
        FixVec2 goal = S.CellCenter(wall % Size, wall / Size);
        Entity air = s.SpawnNear(Def("chattini_wraith"), 1, S.CellCenter(103, 26)), ground = s.SpawnNear(Def("otomo_marine"), 1, S.CellCenter(103, 26));
        s.Step([new Command { Player = 1, Type = CommandType.Move, Units = [air.Id], Pos = goal }, new Command { Player = 1, Type = CommandType.Move, Units = [ground.Id], Pos = goal }]);
        int ticks = (int)((air.Pos - goal).Length / air.Def.SpeedPerTick).Raw / 65536 + 10;   // straight line at full speed
        Run(s, ticks);
        Assert.True((air.Pos - goal).Length < Fix.One);
        Assert.Equal(OrderType.None, air.Order.Type);
        Assert.Equal(0, s.Occupancy[s.CellOf(ground.Pos)]);
    }

    [Fact]
    public void Flyers_see_up_cliffs()
    {
        S s = new(Data, MapData.CreateLadder(), [0, 1], 1, startingBases: false);
        Entity high = s.SpawnNear(Def("otomo_marine"), 1, S.CellCenter(20, 87));
        s.SpawnNear(Def("jailbird"), 0, S.CellCenter(20, 80));
        s.Step(None);
        Assert.True(s.IsVisible(0, high));
    }

    [Theory]
    [InlineData("ruffian", "chattini_wraith", false)]
    [InlineData("rosarian", "jailbird", false)]
    [InlineData("grem", "jailbird", false)]
    [InlineData("pebble", "chattini_wraith", true)]
    [InlineData("otomo_ghost", "jailbird", true)]
    [InlineData("jailbird", "novelknight", true)]
    public void Only_some_weapons_reach_flyers(string attacker, string target, bool hits)
    {
        S s = Arena();
        int side = Def(attacker).Faction;
        Entity a = s.SpawnNear(Def(attacker), side, S.CellCenter(40, 40)), t = s.SpawnNear(Def(target), 1 - side, S.CellCenter(43, 40));
        a.Order = new Order { Type = OrderType.Hold };
        t.Order = new Order { Type = OrderType.Move, Goal = t.Pos, Slot = t.Pos };   // stays without shooting back first
        s.Step([new Command { Player = side, Type = CommandType.Attack, Units = [a.Id], Target = t.Id }]);
        Run(s, 100);
        Assert.Equal(hits, t.Hp < t.Def.MaxHp);
    }

    [Fact]
    public void Wraith_uses_its_laser_on_the_ground_and_a_stronger_weapon_in_the_air()
    {
        EntityDef w = Def("chattini_wraith");
        Assert.Equal(Fix.FromInt(8), S.DamageOf(w.WeaponAgainst(Def("pebble"))!, Def("pebble")));
        Assert.Equal(Fix.FromInt(10), S.DamageOf(w.WeaponAgainst(Def("jailbird"))!, Def("jailbird")));
        Assert.Equal(Fix.FromInt(18), S.DamageOf(w.WeaponAgainst(Def("jailbird_storm"))!, Def("jailbird_storm")));
    }

    [Fact]
    public void Flyers_and_walkers_do_not_push_each_other()
    {
        S s = Arena();
        FixVec2 at = S.CellCenter(40, 40);
        Entity air = s.SpawnNear(Def("jailbird"), 0, at), ground = s.SpawnNear(Def("ruffian"), 0, at);
        Run(s, 40);
        Assert.Equal(at, air.Pos);
        Assert.Equal(at, ground.Pos);
    }

    [Fact]
    public void Every_unit_can_be_trained_and_fits_the_command_card()
    {
        var reachable = Data.Entities.SelectMany(e => e.Trains.Concat(e.UpgradesTo).Concat(e.Addons)).Concat(Data.Factions.SelectMany(f => f.Basic.Concat(f.Advanced))).ToHashSet();
        Assert.All(Data.Entities.Where(e => e.Kind != EntityKind.Resource && !e.Summoned && !e.IsPet && e.FormOf < 0 && e.Id != "otomo_corrupt" && e.Id != "living_page"), e => Assert.Contains(e.Index, reachable));
        Assert.All(Data.Entities, e => Assert.True(e.Trains.Length + e.UpgradesTo.Length + e.Addons.Length + e.Researches.Length <= 17, e.Id));
    }

    [Fact]
    public void An_easy_ai_sends_ones_and_twos_before_its_first_attack() =>
        Assert.Multiple([.. Enumerable.Range(0, 6).Select(n => (Action)(() => EasyRaids(n % 3, 4 + n, n > 2)))]);

    /// <summary>Against somebody who only harvests, with or without three Riflemen at home: nobody before minute 5, never more than two until minute 15, and workers are left then.</summary>
    private static void EasyRaids(int faction, int seed, bool guarded)
    {
        S s = new(Data, MapData.CreateLadder(), [1, faction], (ulong)seed);
        SimpleAi ai = new(1, AiLevel.Easy);
        var c = new List<Command>();
        Entity hall = Own(s, 0).First(e => e.Def.IsHq);
        int first = 0, most = 0, raids = 0, army = 0, wave = 0, big = 0, kept = 0, end = 0;
        bool near = false;
        int Close() => Own(s, 1).Count(e => e.IsUnit && !e.Def.IsWorker && e.Def.Armed && (e.Pos - hall.Pos).LengthSquared < Fix.FromInt(24 * 24));
        while (s.Winner == -1 && s.Tick < 60 * 60 * S.TicksPerSecond)
        {
            c.Clear();
            if (s.Tick % 48 == 0 && hall.Alive && hall.TrainQueue.Count == 0 && Own(s, 0).Count(e => e.Def.IsWorker) < 9 && s.Players[0].Minerals >= 50)
                c.Add(new Command { Player = 0, Type = CommandType.Train, Units = [hall.Id], Def = hall.Def.Trains.First(t => Data.Entities[t].IsWorker) });
            ai.Think(s, c);
            s.Step(c);
            if (guarded && s.Tick == 4 * 60 * S.TicksPerSecond) for (int i = 0; i < 3; i++) s.SpawnNear(Def("otomo_marine"), 0, hall.Pos);
            if (s.Tick % 24 != 0) continue;
            int there = Close(), minute = s.Tick / (60 * S.TicksPerSecond);
            if (minute < 15)
            {
                if (there > 0 && first == 0) first = s.Tick / S.TicksPerSecond;
                if (there > 0 && !near) raids++;
                most = Math.Max(most, there);
                if (minute == 9) army = Own(s, 1).Where(e => e.IsUnit && !e.Def.IsWorker).Sum(e => e.Def.SupplyHalves);
                kept = Own(s, 0).Count(e => e.Def.IsWorker);
            }
            else if (there > 2 && wave == 0) wave = s.Tick / S.TicksPerSecond;
            if (wave > 0 && s.Tick / S.TicksPerSecond < wave + 60) big = Math.Max(big, there);
            near = there > 0;
            end = s.Tick / S.TicksPerSecond;
        }
        string all = $"{Data.Factions[faction].Id} against {(guarded ? "three Riflemen" : "nobody")}: first {first / 60}:{first % 60:00}, at most {most}, {raids} raids, army at 10 min {army / 2f}, workers left {kept}, attack {wave / 60}:{wave % 60:00} with {big}, over {end / 60}:{end % 60:00} won by {s.Winner}";
        Assert.True(first >= 5 * 60 && most <= 2 && raids >= 3 && army <= 16 && kept >= (guarded ? 8 : 2) && wave >= 15 * 60 && big <= 14 && s.Winner == 1, all);
        Console.WriteLine(all);
    }

    [Fact]
    public void An_easy_ai_stays_small_and_leaves_time_to_settle_in()
    {
        S s = new(Data, MapData.CreateLadder(), [0, 0], 4);   // the same faction on both sides
        SimpleAi ai = new(1, AiLevel.Easy);
        var c = new List<Command>();
        while (s.Winner == -1 && s.Tick < 8 * 60 * S.TicksPerSecond)
        {
            c.Clear();
            ai.Think(s, c);
            s.Step(c);
            if (s.Tick < 5 * 60 * S.TicksPerSecond) Assert.DoesNotContain(s.Events, e => e.Type == SimEventType.Attack && e.Owner == 1);
        }
        Assert.Contains(Own(s, 0), e => e.Def.IsHq);
        Assert.InRange(Own(s, 1).Count(e => e.Def.IsWorker), 8, 16);
    }

    [Theory]
    [InlineData(0, 8)]
    [InlineData(50, 12)]
    public void A_handicap_adds_to_every_trip(int percent, int expected)
    {
        S s = NewGame();
        s.Players[0].Handicap = percent;
        int before = s.Players[0].Minerals;
        while (s.Players[0].Minerals == before && s.Tick < 2000) s.Step(None);
        Assert.Equal(0, (s.Players[0].Minerals - before) % expected);
        Assert.NotEqual(before, s.Players[0].Minerals);
    }

    [Fact]
    public void Ai_matches_finish()
    {
        S s = NewGame(3);
        SimpleAi[] ai = [new(0), new(1)];
        var c = new List<Command>();
        while (s.Winner == -1 && s.Tick < 45 * 60 * S.TicksPerSecond)
        {
            c.Clear();
            foreach (SimpleAi x in ai) x.Think(s, c);
            s.Step(c);
        }
        Assert.NotEqual(-1, s.Winner);
    }
}
