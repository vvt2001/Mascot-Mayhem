using System;
using System.Collections.Generic;
using System.Linq;
using Game.Sim;
using Xunit;
using static SimTests;
using S = Game.Sim.Sim;

/// <summary>Buildings that fly, buildings that burn, and tunnels. All of it like in Brood War.</summary>
public class MovingTests
{
    /// <summary>Advent (player 0) against Justice (player 1) on flat ground.</summary>
    private static S Field() => new(Data, MapData.CreateFlat(), [0, 1], 1, startingBases: false);
    private static Command Order(CommandType type, Entity e, Entity? target = null, FixVec2 pos = default, int x = 0, int y = 0, bool queued = false, string? def = null) =>
        new() { Player = e.Owner, Type = type, Units = [e.Id], Target = target?.Id ?? 0, Pos = pos, CellX = x, CellY = y, Queued = queued, Def = def == null ? 0 : Def(def).Index };
    private static void Until(S s, Func<bool> done, int limit) { for (int i = 0; i < limit && !done(); i++) s.Step(None); Assert.True(done(), $"not after {limit} ticks"); }
    private static bool Free(S s, int x, int y, int w, int h) => Enumerable.Range(0, w * h).All(i => s.Occupancy[(y + i / w) * s.Map.Size + x + i % w] == 0);

    // ---- Buildings that fly ----

    [Fact]
    public void The_same_six_buildings_fly_as_in_brood_war()
    {
        Assert.Equal(["jus_barracks", "jus_ebay", "jus_factory", "jus_hq", "jus_science", "jus_starport"], Data.Entities.Where(d => d.Lifts >= 0 && Data.Factions[d.Faction].Id == "justice").Select(d => d.Id).Order());
        foreach (EntityDef d in Data.Entities.Where(d => d.Lifts >= 0))
        {
            EntityDef air = Data.Entities[d.Lifts];
            Assert.Equal((d.Index, d.MaxHp, d.Armor, d.Size, d.ProvidesHalves), (air.Lands, air.MaxHp, air.Armor, air.Size, air.ProvidesHalves));
            Assert.True(air.Flying && air.Kind == EntityKind.Building && air.Trains.Length == 0);
            Assert.InRange(air.SpeedPerTick.Raw * 32 / 65536f, 0.99f, 1.01f);   // one pixel for each frame
        }
    }

    [Fact]
    public void A_building_takes_off_flies_over_walls_and_lands_elsewhere()
    {
        S s = Field();
        Entity b = s.PlaceStatic(Def("jus_barracks"), 1, 60, 60);
        for (int y = 40; y < 90; y += 2) s.PlaceStatic(Def("jus_supply"), 1, 70, y);   // a wall no walker gets through
        Put(s, "otomo_marine", 1, 79, 65);   // it lands only on ground somebody has seen
        s.Step([Order(CommandType.Lift, b)]);
        Assert.True(b.Aloft && !b.IsUnit && Free(s, 60, 60, 3, 3));
        FixVec2 at = b.Pos;
        s.Step([Order(CommandType.Move, b, pos: S.CellCenter(80, 61))]);
        Run(s, S.LiftTicks - 5);
        Assert.Equal(at, b.Pos);   // still rising
        Run(s, 60);
        Assert.True(b.Pos.X > at.X + Fix.One);
        s.Step([Order(CommandType.Land, b, x: 80, y: 60)]);
        Until(s, () => !b.Aloft, 800);
        Assert.Equal((80, 60, S.SiteCenter(b.Def, 80, 60)), (b.CellX, b.CellY, b.Pos));
        Assert.Equal(b.Id, s.Occupancy[61 * s.Map.Size + 81]);
        s.Step([Order(CommandType.Lift, b)]);
        Assert.False(b.Aloft);   // it is still settling down
        Until(s, () => b.Shift == 0, S.LiftTicks);
        Assert.True(s.CanLift(b));
    }

    [Fact]
    public void It_does_nothing_in_the_air_but_counts_and_keeps_its_supply()
    {
        S s = Field();
        Player p = s.Players[1];
        p.Minerals = p.Gas = 1000;
        Entity hq = s.PlaceStatic(Def("jus_hq"), 1, 40, 40), b = s.PlaceStatic(Def("jus_barracks"), 1, 60, 60);
        s.Step([Order(CommandType.Train, b, def: "otomo_marine")]);
        s.Step([Order(CommandType.Lift, b)]);
        Assert.False(b.Aloft);   // busy
        s.Step([Order(CommandType.CancelTrain, b)]);
        s.Step([Order(CommandType.Lift, b), Order(CommandType.Lift, hq)]);
        Assert.True(b.Aloft && hq.Aloft);
        s.Step([Order(CommandType.Train, b, def: "otomo_marine"), Order(CommandType.Train, hq, def: "otomo_worker")]);
        Assert.Empty(b.TrainQueue);
        Assert.Empty(hq.TrainQueue);
        Assert.True(s.Owns(1, Def("jus_barracks").Index) && s.HasTech(1, Def("jus_factory")));
        Assert.Equal(20, p.SupplyCap);
    }

    [Fact]
    public void It_lands_only_where_it_could_be_built()
    {
        S s = Field();
        Entity b = s.PlaceStatic(Def("jus_barracks"), 1, 60, 60), other = s.PlaceStatic(Def("jus_supply"), 1, 66, 60);
        s.Step([Order(CommandType.Lift, b)]);
        s.Step([Order(CommandType.Land, b, x: 65, y: 60)]);
        Assert.Equal(OrderType.None, b.Order.Type);
        // Taken on the way: it says so and stays in the air.
        s.Step([Order(CommandType.Land, b, x: 62, y: 66)]);
        s.PlaceStatic(Def("jus_supply"), 1, 63, 67);
        bool failed = false;
        for (int i = 0; i < 600 && !failed; i++) { s.Step(None); failed = s.Events.Exists(e => e.Type == SimEventType.BuildFailed && e.Entity == b.Id); }
        Assert.True(failed && b.Aloft && b.Order.Type == OrderType.None);
        Assert.True(other.Alive);
    }

    [Fact]
    public void An_addon_stays_behind_and_wakes_up_when_a_building_lands_next_to_it()
    {
        S s = Field();
        Entity f = s.PlaceStatic(Def("jus_factory"), 1, 60, 60), twin = s.PlaceStatic(Def("jus_factory"), 1, 50, 50);
        (int x, int y) = S.AddonSite(f);
        Entity addon = s.PlaceStatic(Def("jus_machine"), 1, x, y);
        s.Step(None);
        Assert.True(!addon.Unpowered && s.CanTrain(f, Def("rosarian")) && s.CanResearch(addon, Data.Upgrades.First(u => u.Id == "up_siege")));
        s.Step([Order(CommandType.Lift, f), Order(CommandType.Lift, twin)]);
        s.Step(None);
        Assert.True(addon.Unpowered && !s.CanResearch(addon, Data.Upgrades.First(u => u.Id == "up_siege")));
        s.Step([Order(CommandType.Move, f, pos: S.CellCenter(80, 80)), Order(CommandType.Land, twin, x: 60, y: 60)]);
        Until(s, () => !twin.Aloft && twin.Shift == 0, 900);
        Assert.Equal(addon, s.AddonOn(twin));
        Assert.True(!addon.Unpowered && s.CanTrain(twin, Def("rosarian")));
    }

    [Fact]
    public void Only_what_hits_flyers_hits_it_and_no_spell_for_units_does()
    {
        S s = Field();
        Entity b = s.PlaceStatic(Def("jus_barracks"), 1, 60, 60), dog = Put(s, "ruffian", 0, 58, 61), gem = Put(s, "pebble", 0, 55, 61), page = Full(Put(s, "page", 0, 55, 64));
        Run(s, 20);
        Assert.True(b.Hp < b.Def.MaxHp);
        s.Step([Order(CommandType.Lift, b)]);
        Run(s, 60);
        Assert.NotEqual(b.Id, dog.Target);
        Fix before = b.Hp;
        gem.Order = default;
        Run(s, 60);
        Assert.Equal(b.Id, gem.Target);
        Assert.True(b.Hp < before);
        s.Players[0].Levels[Data.Upgrades.First(u => u.Id == "up_ensnare").Index] = 1;
        Assert.False(s.ValidTarget(page, Data.Abilities.First(a => a.Id == "parasite"), b));
    }

    [Fact]
    public void A_player_with_nothing_but_a_flying_building_is_still_in_the_match()
    {
        S s = new(Data, MapData.CreateLadder(), [0, 1], 1);
        Entity hq = s.Entities.First(e => e.Alive && e.Owner == 1 && e.Def.IsHq);
        s.Step([Order(CommandType.Lift, hq)]);
        Run(s, 50);
        Assert.Equal(-1, s.Winner);
        hq.Hp = Fix.Zero; hq.Alive = false;
        s.Step(None);
        Assert.Equal(0, s.Winner);
    }

    [Fact]
    public void A_worker_repairs_it_in_the_air()
    {
        S s = Field();
        s.Players[1].Minerals = 1000;
        Entity b = s.PlaceStatic(Def("jus_barracks"), 1, 60, 60), w = Put(s, "otomo_worker", 1, 58, 58);
        b.Hp = Fix.FromInt(900);
        s.Step([Order(CommandType.Lift, b)]);
        s.Step([new Command { Player = 1, Type = CommandType.Cast, Units = [w.Id], Target = b.Id, Def = Array.FindIndex(Data.Abilities, a => a.Kind == AbilityKind.Repair) }]);
        Run(s, 200);
        Assert.Equal(b.Def.MaxHp, b.Hp);
    }

    // ---- Fire ----

    [Fact]
    public void Justice_buildings_burn_down_below_a_third_and_others_do_not()
    {
        S s = Field();
        Entity hurt = s.PlaceStatic(Def("jus_barracks"), 1, 60, 60), fine = s.PlaceStatic(Def("jus_barracks"), 1, 70, 60), pool = s.PlaceStatic(Def("adv_pool"), 0, 30, 30), site = s.PlaceStatic(Def("jus_supply"), 1, 80, 60, false);
        hurt.Hp = Fix.FromInt(333); fine.Hp = Fix.FromInt(340); pool.Hp = Fix.FromInt(100); site.Hp = Fix.FromInt(50);
        Run(s, 240);
        Assert.InRange(hurt.Hp.Raw / 65536f, 333 - 240 * 20 / 256f - 0.2f, 333 - 240 * 20 / 256f + 0.2f);   // 20/256 each frame
        Assert.Equal((Fix.FromInt(340), Fix.FromInt(50)), (fine.Hp, site.Hp));
        Assert.True(pool.Hp > Fix.FromInt(100));
        hurt.Hp = Fix.One;
        Run(s, 14);
        Assert.False(hurt.Alive);
        Assert.True(Free(s, 60, 60, 3, 3));
    }

    // ---- Tunnels ----

    private static (S, Entity) Dug()
    {
        S s = Field();
        s.PlaceStatic(Def("adv_hq"), 0, 20, 20);
        s.PlaceStatic(Def("adv_hq"), 0, 90, 90);
        return (s, s.PlaceStatic(Def("adv_tunnel"), 0, 26, 22));
    }

    [Fact]
    public void The_other_end_is_free_needs_gloom_and_grows_by_itself()
    {
        (S s, Entity a) = Dug();
        EntityDef d = a.Def;
        Assert.Equal((150, 0, 600, Fix.FromInt(250)), (d.Cost, d.Gas, d.BuildTicks, d.MaxHp));   // Nydus Canal
        Assert.Equal([Def("adv_hive").Index], d.Requires);
        Run(s, 4);
        s.Step([Order(CommandType.Dig, a, x: 60, y: 60)]);
        Assert.Equal(0, a.Exit);   // no gloom there
        s.Step([Order(CommandType.Dig, a, x: 96, y: 92)]);
        Entity b = s.Get(a.Exit)!;
        Assert.Equal((a.Id, 0, false), (b.Exit, s.Players[0].Minerals - 50, b.Complete));
        Assert.False(s.CanDig(a));
        Run(s, 605);
        Assert.True(b.Complete);
        Assert.Equal(d.MaxHp, b.Hp);
    }

    [Fact]
    public void Units_walk_in_at_one_end_and_out_at_the_other_and_go_on()
    {
        (S s, Entity a) = Dug();
        Run(s, 4);
        s.Step([Order(CommandType.Dig, a, x: 96, y: 92)]);
        Entity b = s.Get(a.Exit)!, early = Put(s, "ruffian", 0, 30, 30);
        s.Step([Order(CommandType.Load, early, a)]);
        Assert.Equal(OrderType.None, early.Order.Type);   // the other end is not ready
        b.Progress = b.Def.BuildTicks - 1;
        s.Step(None);
        Entity[] all = [.. Enumerable.Range(0, 12).Select(i => Put(s, i < 10 ? "ruffian" : "novelknight", 0, 30 + i % 4, 30 + i / 4))];
        Entity bird = Put(s, "jailbird", 0, 30, 30), foe = Put(s, "otomo_marine", 1, 34, 34);
        Assert.False(s.CanEnter(bird, a) || s.CanEnter(foe, a));
        foe.Alive = false;
        int[] ids = [.. all.Select(e => e.Id)];
        int through = 0;
        s.Step([new Command { Player = 0, Type = CommandType.Load, Units = ids, Target = a.Id }, new Command { Player = 0, Type = CommandType.Move, Units = ids, Pos = S.CellCenter(80, 80), Queued = true }]);
        for (int i = 0; i < 500; i++) { s.Step(None); through += s.Events.Count(e => e.Type == SimEventType.Tunneled); }
        Assert.Equal(12, through);
        Assert.All(all, e => Assert.True((e.Pos - S.CellCenter(80, 80)).Length < Fix.FromInt(8), $"{e.Def.Id} at {e.Pos.X.Raw >> 16},{e.Pos.Y.Raw >> 16}"));
        // And back again
        s.Step([new Command { Player = 0, Type = CommandType.Load, Units = [ids[0]], Target = b.Id }]);
        Until(s, () => all[0].Pos.X < Fix.FromInt(40), 300);
    }

    [Fact]
    public void When_one_end_is_gone_the_other_can_dig_again()
    {
        (S s, Entity a) = Dug();
        Player p = s.Players[0];
        Run(s, 4);
        s.Step([Order(CommandType.Dig, a, x: 96, y: 92)]);
        Entity b = s.Get(a.Exit)!;
        int money = p.Minerals, units = s.Entities.Count(e => e.Alive && e.IsUnit);
        s.Step([Order(CommandType.CancelBuild, b)]);
        Assert.False(b.Alive);
        Assert.Equal((money, units, true), (p.Minerals, s.Entities.Count(e => e.Alive && e.IsUnit), s.CanDig(a)));   // it was free, so nothing comes back
        s.Step([Order(CommandType.Dig, a, x: 96, y: 92)]);
        b = s.Get(a.Exit)!;
        Run(s, 605);
        a.Life = 1;
        s.Step(None);
        Assert.False(a.Alive);
        Assert.True(b.Exit == 0 && s.CanDig(b));
    }

    // ---- The computer ----

    [Fact]
    public void The_computer_saves_a_building_from_those_who_cannot_reach_it()
    {
        S s = new(Data, MapData.CreateLadder(), [0, 1], 1);
        var ai = new SimpleAi(1);
        Entity hq = s.Entities.First(e => e.Alive && e.Owner == 1 && e.Def.IsHq);
        Entity b = s.PlaceStatic(Def("jus_barracks"), 1, hq.CellX - 8 > 4 ? hq.CellX - 8 : hq.CellX + 9, hq.CellY);
        b.Hp = Fix.FromInt(450);
        Entity[] dogs = [.. Enumerable.Range(0, 4).Select(i => Put(s, "ruffian", 0, b.CellX - 2, b.CellY + i))];
        var orders = new List<Command>();
        void Play(int ticks) { for (int i = 0; i < ticks; i++) { orders.Clear(); ai.Think(s, orders); s.Step(orders); } }
        Play(60);
        Assert.True(b.Aloft);
        foreach (Entity d in dogs) d.Alive = false;
        Play(300);
        Assert.False(b.Aloft);
    }

    /// <summary>With three sides or more the computer looked for somebody else to attack, again and again, until the game crashed.</summary>
    [Theory]
    [InlineData("otomo_medic")]
    [InlineData("chattini_valkyrie")]
    public void An_army_that_can_hit_no_building_ends_no_match_for_all(string kind)
    {
        S s = new(Data, MapData.Create(MapKind.Quartet), [0, 1, 0, 1], 1);
        var ai = new SimpleAi(1);
        Entity hq = s.Entities.First(e => e.Alive && e.Owner == 1 && e.Def.IsHq);
        for (int i = 0; i < 60; i++) Put(s, kind, 1, hq.CellX - 6 + i % 12, hq.CellY + 6 + i / 12);
        var orders = new List<Command>();
        for (int i = 0; i < 400; i++) { orders.Clear(); ai.Think(s, orders); s.Step(orders); }
        Assert.Equal(-1, s.Winner);
    }

    [Fact]
    public void The_computer_moves_on_when_the_penlight_is_used_up()
    {
        S s = new(Data, MapData.CreateLadder(), [0, 1], 1);
        var ai = new SimpleAi(1);
        Entity hq = s.Entities.First(e => e.Alive && e.Owner == 1 && e.Def.IsHq);
        FixVec2 old = hq.Pos;
        foreach (Entity m in s.Entities.Where(e => e.Alive && e.IsResource && (e.Pos - hq.Pos).LengthSquared < Fix.FromInt(200)).ToArray()) { m.Alive = false; for (int k = 0; k < s.Occupancy.Length; k++) if (s.Occupancy[k] == m.Id) s.Occupancy[k] = 0; }
        s.Players[1].Minerals = 0;
        var orders = new List<Command>();
        for (int i = 0; i < 4000; i++) { orders.Clear(); ai.Think(s, orders); s.Step(orders); if (!hq.Pos.Equals(old) && !hq.Aloft) break; }
        Assert.True(!hq.Aloft && (hq.Pos - old).LengthSquared > Fix.FromInt(100));
    }

    [Fact]
    public void The_computer_connects_two_bases_and_sends_help_through_the_tunnel()
    {
        S s = new(Data, MapData.CreateLadder(), [0, 1], 1);
        var ai = new SimpleAi(0);
        Entity hq = s.Entities.First(e => e.Alive && e.Owner == 0 && e.Def.IsHq);
        (int X, int Y) site = s.Map.Bases.Where(b => s.Occupancy[b.Y * s.Map.Size + b.X] == 0).MaxBy(b => (b.X - hq.CellX) * (b.X - hq.CellX) + (b.Y - hq.CellY) * (b.Y - hq.CellY));
        Entity far = s.PlaceStatic(Def("adv_hq"), 0, site.X, site.Y);
        (int tx, int ty) = Enumerable.Range(0, 400).Select(i => (hq.CellX - 8 + i % 20, hq.CellY - 8 + i / 20)).First(c => s.CanPlace(Def("adv_tunnel"), 0, c.Item1, c.Item2));
        Entity a = s.PlaceStatic(Def("adv_tunnel"), 0, tx, ty);
        var orders = new List<Command>();
        int through = 0;
        void Play(int ticks, Func<bool>? until = null) { for (int i = 0; i < ticks && until?.Invoke() != true; i++) { orders.Clear(); ai.Think(s, orders); s.Step(orders); through += s.Events.Count(e => e.Type == SimEventType.Tunneled); } }
        Play(60);
        Entity b = s.Get(a.Exit)!;
        Assert.True((b.Pos - far.Pos).Length < Fix.FromInt(24));
        Play(700, () => b.Complete);
        foreach (int i in Enumerable.Range(0, 8)) Put(s, "ruffian", 0, tx + i % 4, ty + 3);
        Entity foe = Put(s, "novelknight", 1, far.CellX + 1, far.CellY + 5);
        foe.Order = new Order { Type = OrderType.Hold };
        Play(700, () => through > 0);
        Assert.True(through > 0);
    }

    [Fact]
    public void The_computer_gets_its_money_back_or_gives_up_when_nothing_is_left()
    {
        S s = new(Data, MapData.CreateLadder(), [0, 1], 1);
        var ai = new SimpleAi(1);
        var orders = new List<Command>();
        void Play(int ticks) { for (int i = 0; i < ticks && s.Winner < 0; i++) { orders.Clear(); ai.Think(s, orders); s.Step(orders); } }
        Entity hq = s.Entities.First(e => e.Alive && e.Owner == 1 && e.Def.IsHq), site = s.PlaceStatic(Def("jus_supply"), 1, hq.CellX, hq.CellY + 8, false);
        foreach (Entity w in s.Entities.Where(e => e.Alive && e.Owner == 1 && e.IsUnit)) w.Alive = false;
        s.Players[1].Minerals = 0;
        Play(40);
        Assert.True(!site.Alive && s.Winner == -1 && hq.TrainQueue.Count == 1);   // 75 back are enough for a worker
        Play(600);
        Assert.Contains(s.Entities, e => e.Alive && e.Owner == 1 && e.Def.IsWorker);
        foreach (Entity w in s.Entities.Where(e => e.Alive && e.Owner == 1 && e.IsUnit)) w.Alive = false;
        hq.TrainQueue.Clear();
        s.Players[1].Minerals = 0;
        Play(40);
        Assert.Equal(0, s.Winner);
    }
}
