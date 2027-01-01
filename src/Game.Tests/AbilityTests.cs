using System;
using System.Collections.Generic;
using System.Linq;
using Game.Sim;
using Xunit;
using S = Game.Sim.Sim;

/// <summary>Upgrades and abilities, with the numbers of Brood War.</summary>
public partial class SimTests
{
    internal static int Up(string id) => Data.Upgrades.Single(u => u.Id == id).Index;
    internal static AbilityDef Ability(string id) => Data.Abilities.Single(a => a.Id == id);
    internal static void Learn(S s, int player, params string[] ids)
    {
        foreach (string id in ids) s.Players[player].Levels[Up(id)]++;
        s.Recalculate(s.Players[player]);
    }
    internal static Entity Put(S s, string id, int player, int x, int y) => s.SpawnNear(Def(id), player, S.CellCenter(x, y));
    /// <summary>A unit that stands there and takes it.</summary>
    internal static Entity Dummy(S s, string id, int player, int x, int y)
    {
        Entity e = Put(s, id, player, x, y);
        e.Cooldown = 1_000_000;
        e.Order = new Order { Type = OrderType.Hold };
        return e;
    }
    internal static Command Use(string ability, Entity e, Entity? target = null, FixVec2 pos = default, bool off = false) =>
        new() { Player = e.Owner, Type = CommandType.Cast, Def = Ability(ability).Index, Units = [e.Id], Target = target?.Id ?? 0, Pos = pos, Off = off };
    internal static Entity Full(Entity e) { e.Energy = Fix.FromInt(200); return e; }
    internal static int Hp(Entity e) => (int)(e.Hp.Raw >> 16);

    [Fact]
    public void Patrol_walks_back_and_forth_between_two_points_and_fights_on_the_way()
    {
        S s = Arena();
        // They come from somewhere else and do not go back there.
        Entity a = Put(s, "otomo_marine", 0, 64, 54), b = Put(s, "otomo_marine", 0, 65, 54);
        var log = new CommandLog();
        log.Add(0, new Command { Player = 0, Type = CommandType.Patrol, Units = [a.Id, b.Id], Pos = S.CellCenter(70, 60), To = S.CellCenter(60, 60) });
        // The order as a replay gives it back
        using var file = new System.IO.MemoryStream();
        log.Write(new System.IO.BinaryWriter(file));
        file.Position = 0;
        var again = new List<Command>();
        CommandLog.Read(new System.IO.BinaryReader(file)).Take(0, again);
        s.Step(again);
        Assert.Equal(S.CellCenter(70, 60), a.Order.Goal);
        for (int i = 0; i < 400 && a.Order.Goal.X > Fix.FromInt(65); i++) s.Step(None);
        Assert.InRange((int)(a.Pos.X.Raw >> 16), 67, 72);
        for (int i = 0; i < 400 && a.Order.Goal.X < Fix.FromInt(65); i++) s.Step(None);
        int turns = 0;
        bool east = true;
        for (int i = 0; i < 900; i++)
        {
            s.Step(None);
            bool now = a.Order.Goal.X > Fix.FromInt(65);
            if (now != east) { turns++; east = now; Assert.InRange((int)(a.Pos.X.Raw >> 16), now ? 58 : 67, now ? 63 : 72); }
        }
        Assert.InRange(turns, 3, 20);
        Assert.Equal(OrderType.Patrol, b.Order.Type);
        Entity enemy = Dummy(s, "ruffian", 1, 65, 62);
        for (int i = 0; i < 400 && enemy.Alive; i++) s.Step(None);
        Assert.False(enemy.Alive);
    }

    // ---- Numbers ----

    /// <summary>The camera shows more ground than Brood War's, so everybody sees this much farther than there.</summary>
    private const int ExtraSight = 2;

    [Theory]   // id, cost, gas, supply x2, frames, health, armor, size, damage, cooldown, range, sight
    [InlineData("ruffian", 50, 0, 1, 420, 35, 0, UnitSize.Small, 5, 8, 0, 5)]                 // Zergling
    [InlineData("pebble", 75, 25, 2, 420, 80, 0, UnitSize.Medium, 10, 15, 4, 6)]              // Hydralisk
    [InlineData("pebble_spike", 50, 100, 4, 600, 125, 1, UnitSize.Large, 20, 37, 6, 8)]       // Lurker
    [InlineData("jailbird", 100, 100, 4, 600, 120, 0, UnitSize.Small, 9, 30, 3, 7)]           // Mutalisk
    [InlineData("jailbird_warden", 50, 100, 4, 600, 150, 2, UnitSize.Large, 20, 30, 8, 11)]   // Guardian
    [InlineData("novelknight", 200, 200, 8, 900, 400, 1, UnitSize.Large, 20, 15, 0, 7)]       // Ultralisk
    [InlineData("otomo_marine", 50, 0, 2, 360, 40, 0, UnitSize.Small, 6, 15, 4, 7)]           // Marine
    [InlineData("otomo_ghost", 25, 75, 2, 750, 45, 0, UnitSize.Small, 10, 22, 7, 9)]          // Ghost
    [InlineData("grem", 75, 0, 4, 450, 80, 0, UnitSize.Medium, 20, 30, 5, 8)]                 // Vulture
    [InlineData("rosarian", 150, 100, 4, 750, 150, 1, UnitSize.Large, 30, 37, 7, 10)]         // Siege Tank
    [InlineData("rosarian_siege", 150, 100, 4, 750, 150, 1, UnitSize.Large, 70, 75, 12, 10)]  // Siege Mode
    [InlineData("grem_mech", 100, 50, 4, 600, 125, 1, UnitSize.Large, 12, 22, 6, 8)]          // Goliath
    [InlineData("chattini_cruiser", 400, 300, 12, 2000, 500, 3, UnitSize.Large, 25, 30, 6, 11)] // Battlecruiser
    public void Units_have_the_numbers_of_brood_war(string id, int cost, int gas, int supply, int frames, int hp, int armor, UnitSize size, int damage, int cooldown, int range, int sight)
    {
        EntityDef d = Def(id);
        Assert.Equal((cost, gas, supply, frames, sight + ExtraSight), (d.Cost, d.Gas, d.SupplyHalves, d.BuildTicks, d.Sight));
        Assert.Equal((Fix.FromInt(hp), Fix.FromInt(armor), size), (d.MaxHp, d.Armor, d.Size));
        Assert.Equal((Fix.FromInt(damage), cooldown, (long)range), (d.Weapon!.Damage, d.Weapon.Cooldown, d.Weapon.Range.Raw >> 16));
    }

    [Theory]
    [InlineData("otomo_marine", 9)]
    [InlineData("ruffian", 7)]
    [InlineData("rosarian_siege", 12)]   // as far as it shoots
    public void Units_see_as_far_as_their_sight(string id, int cells)
    {
        S s = Arena();
        Entity watcher = Put(s, id, 0, 40, 40), inside = Put(s, "otomo_medic", 1, 40 + cells, 40), outside = Put(s, "otomo_medic", 1, 40, 41 + cells);
        s.Step(None);
        Assert.Equal((true, false), (s.IsVisible(0, inside), s.IsVisible(0, outside)));
        Assert.Equal(cells, s.StatsOf(watcher).Sight);
    }

    [Theory]   // id, building, price, frames, levels
    [InlineData("up_ling_speed", "adv_pool", 100, 1500, 1)]
    [InlineData("up_ling_attack", "adv_pool", 200, 1500, 1)]
    [InlineData("up_burrow", "adv_hq", 100, 1200, 1)]
    [InlineData("up_lurker", "adv_den", 200, 1800, 1)]
    [InlineData("up_melee", "adv_evo", 100, 4000, 3)]
    [InlineData("up_carapace", "adv_evo", 150, 4000, 3)]
    [InlineData("up_plague", "adv_mound", 200, 1500, 1)]
    [InlineData("up_stim", "jus_academy", 100, 1200, 1)]
    [InlineData("up_marine_range", "jus_academy", 150, 1500, 1)]
    [InlineData("up_siege", "jus_machine", 150, 1200, 1)]
    [InlineData("up_infantry_weapons", "jus_ebay", 100, 4000, 3)]
    [InlineData("up_yamato", "jus_physics", 100, 1800, 1)]
    [InlineData("up_lockdown", "jus_covert", 200, 1500, 1)]
    [InlineData("up_irradiate", "jus_science", 200, 1200, 1)]
    public void Upgrades_have_the_price_and_place_of_brood_war(string id, string building, int price, int frames, int levels)
    {
        UpgradeDef u = Data.Upgrades[Up(id)];
        Assert.Equal((Def(building).Index, price, price, frames, levels), (u.Building, u.Cost, u.Gas, u.Ticks, u.Levels));
        Assert.Contains(u.Index, Def(building).Researches);
    }

    [Fact]
    public void Research_costs_takes_time_and_unlocks_the_next_level_with_the_next_hq()
    {
        S s = Arena();
        Player p = s.Players[0];
        p.Minerals = p.Gas = 1000;
        Entity hq = s.PlaceStatic(Def("adv_hq"), 0, 20, 20), lab = s.PlaceStatic(Def("adv_evo"), 0, 30, 20), lab2 = s.PlaceStatic(Def("adv_evo"), 0, 34, 20);
        Entity biter = Put(s, "ruffian", 0, 40, 40), victim = Dummy(s, "novelknight", 1, 60, 60);
        var go = (Entity b) => new Command { Player = 0, Type = CommandType.Research, Units = [b.Id], Def = Up("up_melee") };
        s.Step([go(lab), go(lab2)]);
        Assert.Equal((900, 900), (p.Minerals, p.Gas));   // the second building may not work on the same thing
        Assert.Equal(0, lab2.Research);
        s.Step([new Command { Player = 0, Type = CommandType.CancelResearch, Units = [lab.Id] }]);
        Assert.Equal((1000, 1000), (p.Minerals, p.Gas));
        Assert.Equal(Fix.FromInt(4), s.DamageOf(biter, biter.Def.Weapon!, victim));
        s.Step([go(lab)]);
        Run(s, 4000);
        Assert.Equal(1, p.Levels[Up("up_melee")]);
        Assert.Equal(Fix.FromInt(5), s.DamageOf(biter, biter.Def.Weapon!, victim));
        s.Step([go(lab)]);
        Assert.Equal(0, lab.Research);   // level 2 needs a Lair
        hq.Def = Def("adv_lair");
        s.Step([go(lab)]);
        Assert.Equal((750, 750), (p.Minerals, p.Gas));   // 150 this time
        lab.Hp = Fix.One;
        Put(s, "otomo_marine", 1, 30, 24);
        Run(s, 60);
        Assert.False(lab.Alive);
        s.Step([go(lab2)]);
        Assert.NotEqual(0, lab2.Research);   // free again after the building was lost
    }

    [Fact]
    public void Passive_upgrades_change_the_units()
    {
        S s = Arena();
        Entity ling = Put(s, "ruffian", 0, 20, 20), balloon = Put(s, "novelite_balloon", 0, 30, 20), knight = Put(s, "novelknight", 0, 40, 20), hydra = Put(s, "pebble", 0, 24, 20), marine = Put(s, "otomo_marine", 1, 100, 100), goliath = Put(s, "grem_mech", 1, 104, 100);
        Fix slow = s.StatsOf(ling).Speed;
        Learn(s, 0, "up_ling_speed", "up_ling_attack", "up_overlord_speed", "up_overlord_sight", "up_ultra_armor", "up_carapace", "up_hydra_range");
        Learn(s, 1, "up_marine_range", "up_goliath_range");
        Assert.Equal(slow + slow * Fix.FromMilli(500), s.StatsOf(ling).Speed);
        Assert.Equal(6, s.StatsOf(ling).Cooldown);
        Assert.Equal(Def("novelite_balloon").SpeedPerTick * Fix.FromInt(4), s.StatsOf(balloon).Speed);
        Assert.Equal(11 + ExtraSight, s.StatsOf(balloon).Sight);
        Assert.Equal(Fix.FromInt(4), s.StatsOf(knight).Armor);
        Assert.Equal(Fix.FromInt(5), s.StatsOf(hydra).Range);
        Assert.Equal(Fix.FromInt(5), s.StatsOf(marine).AirRange);
        Assert.Equal((Fix.FromInt(6), Fix.FromInt(8)), (s.StatsOf(goliath).Range, s.StatsOf(goliath).AirRange));
    }

    // ---- Hiding and finding ----

    [Fact]
    public void Burrowed_units_are_hidden_until_a_detector_comes()
    {
        S s = Arena();
        Entity ling = Put(s, "ruffian", 0, 40, 40), marine = Put(s, "otomo_marine", 1, 50, 40);
        s.Step([Use("burrow", ling)]);
        Assert.False(ling.Burrowed);   // not researched
        Learn(s, 0, "up_burrow");
        s.Step([Use("burrow", ling)]);
        Run(s, 30);
        s.Step([new Command { Player = 1, Type = CommandType.AttackMove, Units = [marine.Id], Pos = S.CellCenter(42, 40) }]);
        Run(s, 200);
        Assert.False(s.IsVisible(1, ling));
        Assert.Equal((ling.Def.MaxHp, marine.Def.MaxHp), (ling.Hp, marine.Hp));
        FixVec2 at = ling.Pos;
        s.Step([new Command { Player = 0, Type = CommandType.Move, Units = [ling.Id], Pos = S.CellCenter(60, 60) }]);
        Run(s, 20);
        Assert.Equal(at, ling.Pos);
        Put(s, "chattini_vessel", 1, 41, 41);
        Run(s, 60);
        Assert.True(!ling.Alive || ling.Hp < ling.Def.MaxHp);
    }

    [Fact]
    public void Unburrowing_makes_it_fight_again()
    {
        S s = Arena();
        Learn(s, 0, "up_burrow");
        Entity ling = Put(s, "ruffian", 0, 40, 40), marine = Dummy(s, "otomo_marine", 1, 43, 40);
        s.Step([Use("burrow", ling)]);
        Run(s, 60);
        Assert.Equal(marine.Def.MaxHp, marine.Hp);
        s.Step([Use("burrow", ling, off: true)]);
        Run(s, 80);
        Assert.True(marine.Hp < marine.Def.MaxHp);
    }

    [Fact]
    public void Spiked_pebbles_only_attack_from_the_ground()
    {
        S s = Arena();
        Entity spike = Put(s, "pebble_spike", 0, 40, 40), marine = Dummy(s, "otomo_marine", 1, 44, 40);
        Run(s, 100);
        Assert.Equal(marine.Def.MaxHp, marine.Hp);
        s.Step([Use("burrow_spike", spike)]);
        Run(s, 60);
        Assert.True(marine.Hp < marine.Def.MaxHp);
        Assert.False(s.IsVisible(1, spike));
    }

    [Fact]
    public void Cloaking_drains_energy_and_ends_by_itself()
    {
        S s = Arena();
        Learn(s, 1, "up_wraith_cloak");
        Entity w = Put(s, "chattini_wraith", 1, 40, 40), hydra = Put(s, "pebble", 0, 44, 40);
        w.Energy = Fix.FromInt(30);
        s.Step([Use("cloak_wraith", w)]);
        w.Hp = w.Def.MaxHp;
        Assert.True(w.Cloaked);
        Run(s, 60);
        Assert.False(s.IsVisible(0, w));
        Assert.Equal(w.Def.MaxHp, w.Hp);
        Assert.True(hydra.Hp < hydra.Def.MaxHp);   // it can shoot all the same
        Run(s, 60);
        Assert.False(w.Cloaked);
    }

    [Theory]
    [InlineData("adv_spore")]
    [InlineData("jus_turret")]
    [InlineData("novelite_balloon")]
    [InlineData("chattini_vessel")]
    public void These_are_detectors(string id) => Assert.True(Def(id).Detector);

    // ---- Justice ----

    [Fact]
    public void Energy_drinks_double_the_fire_rate_for_ten_health()
    {
        int Shots(bool drink)
        {
            S s = Arena();
            Learn(s, 1, "up_stim");
            Entity m = Put(s, "otomo_marine", 1, 40, 40);
            Dummy(s, "novelknight", 0, 43, 40);
            s.Step(drink ? [Use("stim", m)] : []);
            Assert.Equal(drink ? 30 : 40, Hp(m));
            int n = 0;
            for (int i = 0; i < 240; i++) { s.Step(None); n += s.Events.Count(e => e.Type == SimEventType.Attack && e.Owner == 1); }
            return n;
        }
        int slow = Shots(false), fast = Shots(true);
        Assert.InRange(fast, slow * 17 / 10, slow * 2 + 1);
    }

    [Fact]
    public void Artillery_mode_outranges_everything_but_has_a_blind_spot()
    {
        S s = Arena();
        Learn(s, 1, "up_siege");
        Entity tank = Put(s, "rosarian", 1, 40, 40), far = Dummy(s, "novelknight", 0, 51, 40);
        Put(s, "chattini_vessel", 1, 46, 40);   // spots for it
        s.Step([Use("siege", tank)]);
        Assert.Equal("rosarian_siege", tank.Def.Id);
        Run(s, 50);
        Assert.Equal(far.Def.MaxHp, far.Hp);   // still digging in
        Run(s, 100);
        Assert.True(far.Hp <= far.Def.MaxHp - Fix.FromInt(60));
        FixVec2 at = tank.Pos;
        s.Step([new Command { Player = 1, Type = CommandType.Move, Units = [tank.Id], Pos = S.CellCenter(20, 20) }]);
        far.Hp = Fix.Zero;
        Run(s, 100);
        Assert.Equal(at, tank.Pos);
        Entity close = Dummy(s, "novelknight", 0, 42, 40);
        Fix before = close.Hp;
        Run(s, 160);
        Assert.Equal(before, close.Hp);
        s.Step([Use("unsiege", tank)]);
        Run(s, 160);
        Assert.Equal("rosarian", tank.Def.Id);
        Assert.True(close.Hp < before);
    }

    [Fact]
    public void Artillery_also_hits_its_own_side()
    {
        S s = Arena();
        Entity tank = Put(s, "rosarian_siege", 1, 40, 40), enemy = Dummy(s, "novelknight", 0, 47, 40), friend = Dummy(s, "otomo_marine", 1, 48, 41);
        Run(s, 30);
        Assert.True(tank.Alive && enemy.Hp < enemy.Def.MaxHp);
        Assert.True(friend.Hp < friend.Def.MaxHp);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_artillery_shell_does_its_damage_when_it_lands(bool gunFalls)
    {
        S s = Arena();
        Entity tank = Put(s, "rosarian_siege", 1, 40, 40), enemy = Dummy(s, "novelknight", 0, 47, 40), friend = Dummy(s, "otomo_marine", 1, 48, 41);
        int flight = tank.Def.Weapon!.Flight, fired = -1, landed = -1;
        for (int i = 0; i < 40 && landed < 0; i++)
        {
            s.Step(None);
            if (fired < 0 && s.Events.Any(e => e.Type == SimEventType.Attack)) { fired = s.Tick; if (gunFalls) tank.Hp = Fix.Zero; }
            if (s.Events.Any(e => e.Type == SimEventType.Impact)) landed = s.Tick;
            else { Assert.Equal(enemy.Def.MaxHp, enemy.Hp); Assert.Equal(friend.Def.MaxHp, friend.Hp); }
        }
        Assert.True(flight > 0);
        Assert.Equal(fired + flight, landed);
        Assert.True(enemy.Hp < enemy.Def.MaxHp && friend.Hp < friend.Def.MaxHp);
        Assert.Empty(s.Shells);
    }

    public static TheoryData<string, bool> WhatFlies()
    {
        var all = new TheoryData<string, bool>();
        foreach (EntityDef d in Data.Entities.Where(d => d.Faction >= 0 && !d.IsLaunched))
            foreach (bool air in new[] { false, true })
                if ((air ? d.AirWeapon : d.Weapon) is { Flight: > 0 }) all.Add(d.Id, air);
        return all;
    }

    [Theory]
    [MemberData(nameof(WhatFlies))]
    public void What_flies_hurts_when_it_arrives(string id, bool air)
    {
        EntityDef d = Def(id);
        S s = new(Data, MapData.CreateFlat(), [d.Faction, 1], 1, startingBases: false);
        WeaponDef w = (air ? d.AirWeapon : d.Weapon)!;
        int off = Math.Max(1, (int)(w.Range.Raw >> Fix.Shift) - 1);
        Entity gun = d.Kind == EntityKind.Building ? s.PlaceStatic(d, 0, 40, 40) : Put(s, id, 0, 40, 40);
        if (d.NeedsPower) s.PlaceStatic(Data.Entities.First(o => o.GivesPower), 0, 38, 42);
        Entity target = Dummy(s, air ? "chattini_cruiser" : "rosarian", 1, 41 + off, 40);
        if (d.IsWorker) Run(s, 5);   // until it sees the target
        if (d.IsWorker) s.Step([new Command { Player = 0, Type = CommandType.Attack, Units = [gun.Id], Target = target.Id }]);
        int fired = -1;
        for (int i = 0; i < 80 && target.Hp == target.Def.MaxHp; i++)
        {
            s.Step(None);
            if (fired < 0 && s.Events.Any(e => e.Type == SimEventType.Attack && e.Entity == gun.Id)) fired = s.Tick;
        }
        Assert.True(fired > 0 && target.Hp < target.Def.MaxHp);
        Assert.Equal(fired + w.Flight, s.Tick);
        Assert.Contains(s.Events, e => e.Type == SimEventType.Impact && e.Target == target.Id && e.Air == air);
    }

    [Fact]
    public void A_shell_lands_where_its_target_got_away()
    {
        S s = Arena();
        Put(s, "rosarian_siege", 1, 40, 40);
        Entity enemy = Dummy(s, "novelknight", 0, 47, 40), near = Dummy(s, "novelknight", 0, 48, 40);
        Until(s, () => s.Shells.Count > 0, 40);
        Entity aimed = s.Get(s.Shells[0].Target)!, other = aimed == enemy ? near : enemy;
        aimed.Pos = S.CellCenter(60, 60);
        Until(s, () => s.Shells.Count == 0, 40);
        Assert.Equal(aimed.Def.MaxHp, aimed.Hp);
        Assert.True(other.Hp < other.Def.MaxHp);
    }

    [Fact]
    public void A_grem_lays_three_mines_that_jump_at_walkers()
    {
        S s = Arena();
        Learn(s, 1, "up_mines");
        Entity grem = Put(s, "grem", 1, 40, 40);
        for (int i = 0; i < 4; i++) { s.Step([Use("mine", grem, null, S.CellCenter(40 + i * 5, 40))]); Run(s, 100); }
        Entity[] mines = [.. Own(s, 1).Where(e => e.Def.IsMine)];
        Assert.Equal(3, mines.Length);
        Assert.All(mines, m => Assert.True(m.Burrowed && !s.IsVisible(0, m)));
        grem.Hp = Fix.Zero;
        Entity drone = Put(s, "novelite", 0, 40, 42);
        Run(s, 50);
        Assert.True(drone.Alive);   // hovers over them
        Entity knight = Put(s, "novelknight", 0, 38, 41);
        Run(s, 60);
        Assert.InRange(Hp(knight), 400 - 125, 400 - 115);
        Assert.Equal(2, Own(s, 1).Count(e => e.Def.IsMine));
    }

    [Fact]
    public void Impound_stops_machines_only()
    {
        S s = Arena();
        Learn(s, 1, "up_lockdown");
        Entity ghost = Full(Put(s, "otomo_ghost", 1, 40, 40)), tank = Put(s, "grem_mech", 0, 45, 40), hydra = Put(s, "pebble", 0, 45, 60);
        ghost.Order = tank.Order = new Order { Type = OrderType.Hold };
        s.Step([Use("lockdown", ghost, hydra)]);
        Assert.Equal(Fix.FromInt(200), ghost.Energy);
        s.Step([Use("lockdown", ghost, tank)]);
        Run(s, 2);
        Assert.True(tank.Lockdown > 1000);
        Fix hp = ghost.Hp;
        FixVec2 at = tank.Pos;
        s.Step([new Command { Player = 0, Type = CommandType.Move, Units = [tank.Id], Pos = S.CellCenter(80, 80) }]);
        Run(s, 100);
        Assert.Equal((at, hp), (tank.Pos, ghost.Hp));
    }

    [Fact]
    public void A_barrier_takes_250_damage_first()
    {
        S s = Arena();
        Entity vessel = Full(Put(s, "chattini_vessel", 1, 40, 60)), marine = Dummy(s, "otomo_marine", 1, 42, 60);
        s.Step([Use("matrix", vessel, marine)]);
        Entity knight = Put(s, "novelknight", 0, 44, 60);
        for (int i = 0; i < 400 && marine.Matrix > Fix.Zero; i++) { Assert.Equal(marine.Def.MaxHp, marine.Hp); s.Step(None); }
        Run(s, 60);
        Assert.False(marine.Alive);
        Assert.True(knight.Alive);
    }

    [Fact]
    public void Toxic_beam_hurts_the_living_and_their_neighbours()
    {
        S s = Arena();
        Learn(s, 1, "up_irradiate");
        Entity vessel = Full(Put(s, "chattini_vessel", 1, 40, 40)), knight = Dummy(s, "novelknight", 0, 45, 40), near = Dummy(s, "novelknight", 0, 47, 40), away = Dummy(s, "novelknight", 0, 53, 40), machine = Dummy(s, "grem_mech", 0, 45, 42);
        s.Step(None);
        s.Step([Use("irradiate", vessel, knight)]);
        Run(s, 605);
        Assert.InRange(Hp(knight), 400 - 250 - 1, 400 - 250 + 10);   // it heals a little meanwhile
        Assert.InRange(Hp(near), 150, 165);
        Assert.Equal((400, 125), (Hp(away), Hp(machine)));
    }

    [Fact]
    public void Power_cut_empties_batteries_and_ends_cloaks()
    {
        S s = Arena();
        Learn(s, 1, "up_emp");
        Entity vessel = Full(Put(s, "chattini_vessel", 1, 40, 40)), queen = Full(Put(s, "page", 0, 46, 40));
        s.Step([Use("emp", vessel, null, S.CellCenter(46, 40))]);
        Run(s, 1);
        Assert.True(queen.Energy < Fix.One);
    }

    [Fact]
    public void The_giga_cannon_does_260()
    {
        S s = Arena();
        Learn(s, 1, "up_yamato");
        Entity ship = Full(Put(s, "chattini_cruiser", 1, 40, 40)), hall = s.PlaceStatic(Def("adv_pool"), 0, 48, 40);
        ship.Cooldown = 10_000;
        s.Step(None);
        s.Step([Use("yamato", ship, hall)]);
        Run(s, 70);
        Assert.InRange(ship.Charge, 1, 3);
        Assert.InRange(Hp(hall), 750, 750);
        Assert.InRange((int)(ship.Energy.Raw >> 16), 200, 250);   // it is paid for when it fires
        Run(s, 4);
        Assert.Equal(0, ship.Charge);
        Assert.InRange(Hp(hall), 750 - 259, 750 - 257);
        Assert.InRange((int)(ship.Energy.Raw >> 16), 50, 51);
    }

    [Fact]
    public void Another_order_stops_the_giga_cannon_for_free()
    {
        S s = Arena();
        Learn(s, 1, "up_yamato");
        Entity ship = Full(Put(s, "chattini_cruiser", 1, 40, 40)), hall = s.PlaceStatic(Def("adv_pool"), 0, 48, 40);
        ship.Cooldown = 10_000;
        s.Step(None);
        s.Step([Use("yamato", ship, hall)]);
        Run(s, 40);
        Assert.True(ship.Charge > 0);
        s.Step([new Command { Player = 1, Type = CommandType.Move, Units = [ship.Id], Pos = S.CellCenter(39, 40) }]);
        Run(s, 60);
        Assert.Equal(0, ship.Charge);
        Assert.Equal(hall.Def.MaxHp, hall.Hp);
        Assert.True(ship.Energy >= Fix.FromInt(200));
    }

    [Fact]
    public void A_disabled_ship_begins_to_charge_anew()
    {
        S s = Arena();
        Learn(s, 1, "up_yamato");
        Entity ship = Full(Put(s, "chattini_cruiser", 1, 40, 40)), hall = s.PlaceStatic(Def("adv_pool"), 0, 48, 40);
        ship.Cooldown = 10_000;
        s.Step(None);
        s.Step([Use("yamato", ship, hall)]);
        Run(s, 60);
        ship.Lockdown = 20;
        Run(s, 60);
        Assert.Equal(hall.Def.MaxHp, hall.Hp);
        Run(s, 50);
        Assert.InRange(Hp(hall), 750 - 259, 750 - 256);
    }

    [Fact]
    public void Medics_heal_for_energy_cure_and_blind()
    {
        S s = Arena();
        Learn(s, 1, "up_restore", "up_flare");
        Entity medic = Full(Put(s, "otomo_medic", 1, 40, 40)), marine = Dummy(s, "otomo_marine", 1, 41, 40);
        marine.Hp = Fix.FromInt(20);
        Run(s, 40);
        Assert.Equal(marine.Def.MaxHp, marine.Hp);
        Assert.InRange((int)(medic.Energy.Raw >> 16), 189, 192);   // 20 health for 10 energy
        marine.Plague = marine.Irradiate = 500; marine.Blind = true;
        s.Step([Use("restore", medic, marine)]);
        Assert.Equal((0, 0, false), (marine.Plague, marine.Irradiate, marine.Blind));
        Entity balloon = Put(s, "novelite_balloon", 0, 46, 40);
        s.Step([Use("flare", medic, balloon)]);
        Assert.True(balloon.Blind);
        medic.Energy = Fix.Zero;
        marine.Hp = Fix.FromInt(20);
        Run(s, 20);
        Assert.InRange(Hp(marine), 20, 22);   // nothing left to heal with
    }

    [Fact]
    public void Workers_repair_for_a_quarter_of_the_price()
    {
        S s = Arena();
        Player p = s.Players[1];
        p.Minerals = p.Gas = 100;
        Entity w = Put(s, "otomo_worker", 1, 40, 40), tank = Dummy(s, "rosarian", 1, 42, 40);
        tank.Hp = Fix.FromInt(75);
        s.Step([Use("repair", w, tank)]);
        Run(s, 450);
        Assert.Equal(tank.Def.MaxHp, tank.Hp);
        Assert.InRange(p.Minerals, 100 - 20, 100 - 17);   // half of 150 / 4
        Assert.InRange(p.Gas, 100 - 13, 100 - 11);
        Assert.Equal(OrderType.None, w.Order.Type);
    }

    [Fact]
    public void The_searchlight_reveals_a_place_far_away()
    {
        S s = Arena();
        s.PlaceStatic(Def("jus_hq"), 1, 16, 18);
        Entity tower = Full(s.PlaceStatic(Def("jus_comsat"), 1, 20, 20)), ling = Put(s, "ruffian", 0, 90, 90);
        ling.Burrowed = true;
        Run(s, 4);
        Assert.False(s.IsVisible(1, ling));
        s.Step([Use("scan", tower, null, S.CellCenter(92, 90))]);
        Assert.True(s.IsVisible(1, ling));
        Run(s, 270);
        Assert.False(s.IsVisible(1, ling));
    }

    [Fact]
    public void The_final_verdict_needs_a_silo_and_a_phantom_that_holds_still()
    {
        S s = Arena();
        Player p = s.Players[1];
        p.Minerals = p.Gas = 1000;
        s.PlaceStatic(Def("jus_hq"), 1, 16, 18);
        Entity silo = s.PlaceStatic(Def("jus_silo"), 1, 20, 20), ghost = Put(s, "otomo_ghost", 1, 60, 60);
        Entity pool = s.PlaceStatic(Def("adv_pool"), 0, 66, 60), knight = Dummy(s, "novelknight", 0, 68, 64), safe = Dummy(s, "novelknight", 0, 85, 60);
        FixVec2 at = S.CellCenter(67, 61);
        s.PlaceStatic(Def("jus_supply"), 1, 24, 24);
        s.Step([Use("nuke", ghost, null, at)]);
        Assert.Empty(s.Zones);
        s.Step([new Command { Player = 1, Type = CommandType.Train, Units = [silo.Id], Def = Def("verdict").Index }]);
        Run(s, 1501);
        Assert.True(silo.Loaded);
        Assert.Equal(2 + 16, p.SupplyUsed);
        ghost.Cooldown = 100_000;
        s.Step([Use("nuke", ghost, null, at)]);
        Run(s, 5);
        Assert.Single(s.Zones);
        Assert.False(silo.Loaded);
        Run(s, 335);
        Assert.False(knight.Alive);
        Assert.InRange(Hp(pool), 245, 260);
        Assert.Equal(400, Hp(safe));
        Assert.Equal(OrderType.None, ghost.Order.Type);

        silo.Loaded = true;   // once more, but the phantom walks away
        s.Step([Use("nuke", ghost, null, at)]);
        Run(s, 5);
        s.Step([new Command { Player = 1, Type = CommandType.Move, Units = [ghost.Id], Pos = S.CellCenter(50, 60) }]);
        Run(s, 400);
        Assert.InRange(Hp(pool), 250, 280);
    }

    // ---- Advent ----

    [Fact]
    public void An_ink_cloud_stops_shots_but_not_teeth()
    {
        S s = Arena();
        Entity ink = Full(Put(s, "bookwyrm", 0, 40, 60)), knight = Dummy(s, "novelknight", 0, 46, 40), marine = Put(s, "otomo_marine", 1, 50, 40);
        s.Step([Use("swarm", ink, null, S.CellCenter(46, 40))]);
        for (int i = 0; i < 400 && s.Zones.Count == 0; i++) s.Step(None);
        Fix hp = knight.Hp = knight.Def.MaxHp;
        Run(s, 100);
        Assert.Equal(hp, knight.Hp);
        knight.Cooldown = 0;
        s.Step([new Command { Player = 0, Type = CommandType.Attack, Units = [knight.Id], Target = marine.Id }]);
        Run(s, 150);
        Assert.False(marine.Alive);
    }

    [Fact]
    public void Cursed_ink_drains_295_but_never_kills()
    {
        S s = Arena();
        Learn(s, 0, "up_plague");
        Entity ink = Full(Put(s, "bookwyrm", 0, 40, 40)), ship = Dummy(s, "chattini_cruiser", 1, 46, 40), marine = Dummy(s, "otomo_marine", 1, 46, 41);
        s.Step([Use("plague", ink, null, S.CellCenter(46, 40))]);
        Run(s, 610);
        Assert.InRange(Hp(ship), 204, 206);
        Assert.Equal(Fix.One, marine.Hp);
    }

    [Fact]
    public void Devour_turns_a_ruffian_into_energy()
    {
        S s = Arena();
        Learn(s, 0, "up_consume");
        Entity ink = Put(s, "bookwyrm", 0, 40, 40), ling = Put(s, "ruffian", 0, 42, 40);
        s.Step([Use("consume", ink, ling)]);
        Run(s, 40);
        Assert.False(ling.Alive);
        Assert.InRange((int)(ink.Energy.Raw >> 16), 100, 102);
    }

    [Fact]
    public void Living_pages_replace_a_tank_and_fade()
    {
        S s = Arena();
        Learn(s, 0, "up_broodling");
        Entity queen = Full(Put(s, "page", 0, 40, 40)), tank = Dummy(s, "rosarian", 1, 46, 40), flyer = Dummy(s, "chattini_wraith", 1, 46, 44);
        s.Step([Use("broodling", queen, flyer)]);
        Assert.True(flyer.Alive);
        s.Step([Use("broodling", queen, tank)]);
        Run(s, 2);
        Assert.False(tank.Alive);
        Assert.Equal(2, Own(s, 0).Count(e => e.Def.Id == "living_page"));
        flyer.Hp = Fix.Zero;
        Run(s, 1810);
        Assert.Equal(0, Own(s, 0).Count(e => e.Def.Id == "living_page"));
    }

    [Fact]
    public void Sticky_ink_slows_and_reveals()
    {
        S s = Arena();
        Learn(s, 0, "up_ensnare");
        Entity queen = Full(Put(s, "page", 0, 40, 40)), bike = Put(s, "grem", 1, 46, 40), spy = Full(Put(s, "chattini_wraith", 1, 46, 41));
        spy.Cloaked = true;
        spy.Cooldown = bike.Cooldown = 10_000;
        s.Step([Use("ensnare", queen, null, S.CellCenter(46, 40))]);
        Run(s, 1);
        Assert.True(bike.Ensnare > 0 && s.IsVisible(0, spy));
        s.Step([new Command { Player = 1, Type = CommandType.Move, Units = [bike.Id], Pos = S.CellCenter(80, 40) }]);
        Run(s, 5);
        Assert.InRange((bike.Pos - bike.PrevPos).Length.Raw, bike.Def.SpeedPerTick.Raw / 2 - 10, bike.Def.SpeedPerTick.Raw / 2 + 10);
    }

    [Fact]
    public void A_bookmark_shares_the_view_of_its_carrier()
    {
        S s = Arena();
        Entity queen = Full(Put(s, "page", 0, 40, 40)), marine = Put(s, "otomo_marine", 1, 48, 40);
        marine.Cooldown = 10_000;
        s.Step(None);
        s.Step([Use("parasite", queen, marine)]);
        Run(s, 2);
        Assert.Equal(1, marine.Parasites);
        s.Step([new Command { Player = 1, Type = CommandType.Move, Units = [marine.Id], Pos = S.CellCenter(90, 90) }]);
        Run(s, 700);
        Assert.True(s.IsVisible(0, marine));
    }

    [Fact]
    public void A_page_corrupts_a_weakened_hall()
    {
        S s = Arena();
        Entity queen = Put(s, "page", 0, 40, 40), hall = s.PlaceStatic(Def("jus_hq"), 1, 45, 38);
        s.Step([Use("infest", queen, hall)]);
        Run(s, 60);
        Assert.Equal(1, hall.Owner);   // too healthy
        hall.Hp = Fix.FromInt(700);
        s.Step([Use("infest", queen, hall)]);
        Run(s, 100);
        Assert.Equal((0, "adv_infested"), (hall.Owner, hall.Def.Id));
        s.Players[0].Minerals = s.Players[0].Gas = 500;
        s.PlaceStatic(Def("adv_hive"), 0, 20, 20);
        s.SpawnNear(Def("novelite_balloon"), 0, S.CellCenter(20, 30));
        Run(s, 1);
        s.Step([new Command { Player = 0, Type = CommandType.Train, Units = [hall.Id], Def = Def("otomo_corrupt").Index }]);
        Run(s, 610);
        Entity bomber = Own(s, 0).Single(e => e.Def.Id == "otomo_corrupt");
        Entity target = Dummy(s, "chattini_cruiser", 1, 60, 60);
        Assert.Null(bomber.Def.WeaponAgainst(target.Def));
    }

    [Fact]
    public void Glaives_bounce_twice_and_acid_eats_armor()
    {
        S s = Arena();
        Entity bird = Put(s, "jailbird", 0, 40, 40);
        Put(s, "novelite_balloon", 0, 48, 44);   // sees them all
        Entity[] row = [.. Enumerable.Range(0, 4).Select(i => Dummy(s, "novelknight", 1, 43 + i * 3, 40))];
        for (int i = 0; i < 40 && row[0].Hp == row[0].Def.MaxHp; i++) s.Step(None);
        Assert.Equal(row[1].Def.MaxHp, row[1].Hp);   // the shot is on its way to the next one
        Until(s, () => s.Shells.Count == 0, 10);
        int[] lost = [.. row.Select(e => (int)Math.Round((e.Def.MaxHp - e.Hp).Raw / 65536.0 * 10))];
        Assert.InRange(lost[0], 79, 80);   // 9 - 1 armor
        Assert.InRange(lost[1], 19, 20);   // 3 - 1
        Assert.InRange(lost[2], 4, 5);     // the least a hit can do
        Assert.Equal(0, lost[3]);
        Assert.True(bird.Alive);

        S t = Arena();
        Entity storm = Put(t, "jailbird_storm", 0, 40, 40), ship = Dummy(t, "chattini_cruiser", 1, 44, 40), wing = Dummy(t, "chattini_cruiser", 1, 45, 41);
        Run(t, 150);
        Assert.Equal((2, 2), (ship.Acid, wing.Acid));
        Assert.Equal(Fix.FromInt(24), t.DamageOf(storm, storm.Def.AirWeapon!, ship));   // 25 - (3 - 2)
    }

    [Fact]
    public void Balloons_carry_troops_after_the_upgrade()
    {
        S s = Arena();
        Entity balloon = Put(s, "novelite_balloon", 0, 40, 40), ling = Put(s, "ruffian", 0, 41, 40);
        Assert.False(s.CanBoard(ling, balloon));
        Learn(s, 0, "up_overlord_cargo");
        s.Step([new Command { Player = 0, Type = CommandType.Load, Units = [ling.Id], Target = balloon.Id }]);
        Run(s, 60);
        Assert.Equal(balloon.Id, ling.Container);
    }

    [Fact]
    public void Advent_heals_by_itself_and_justice_does_not()
    {
        S s = Arena();
        Entity a = Put(s, "pebble", 0, 20, 20), j = Put(s, "rosarian", 1, 100, 100);
        a.Hp = j.Hp = Fix.FromInt(30);
        Run(s, 640);
        Assert.Equal(40, Hp(a));   // one point every 64 frames
        Assert.Equal(30, Hp(j));
    }

    [Fact]
    public void Shots_uphill_often_miss()
    {
        S s = new(Data, MapData.CreateLadder(), [0, 1], 1, startingBases: false);
        // The two sides of a cliff, as close together as they can stand.
        int y = 80;
        while (s.Map.Height[y * Size + 20] == s.Map.Height[80 * Size + 20] || s.Occupancy[y * Size + 20] != 0) y++;
        Entity high = Dummy(s, "novelknight", 1, 20, y + 1);
        while (s.Map.Height[y * Size + 20] != s.Map.Height[80 * Size + 20] || s.Occupancy[y * Size + 20] != 0) y--;
        Entity low = Put(s, "pebble", 0, 20, y);
        Learn(s, 0, "up_hydra_range");
        Put(s, "novelite_balloon", 0, 20, y + 3);
        int shots = 0, hits = 0;
        for (int i = 0; i < 3000; i++)
        {
            Fix before = high.Hp = high.Def.MaxHp;
            s.Step(None);
            if (s.Events.Any(e => e.Type == SimEventType.Attack && e.Entity == low.Id)) { shots++; if (high.Hp < before) hits++; }
        }
        Assert.True(shots > 150, $"{shots} shots");
        Assert.InRange(hits * 100 / shots, 43, 63);   // 53% in Brood War
    }

    [Fact]
    public void Cancelling_an_advent_building_gives_the_worker_back()
    {
        S s = NewGame();
        s.Players[0].Minerals = 200;
        Entity w = Own(s, 0).First(e => e.Def.IsWorker);
        s.Step([BuildAt(0, w, "adv_pool", (25, 100))]);
        for (int i = 0; i < 400 && w.Alive; i++) s.Step(None);
        Assert.False(w.Alive);
        Entity site = Own(s, 0).Single(e => e.Def.Id == "adv_pool");
        int before = s.Players[0].Minerals;
        s.Step([new Command { Player = 0, Type = CommandType.CancelBuild, Units = [site.Id] }]);
        Assert.Equal(before + 150, s.Players[0].Minerals);
        Assert.Equal(4, Own(s, 0).Count(e => e.Def.IsWorker));
    }

    [Fact]
    public void Every_ability_belongs_to_somebody_and_every_upgrade_does_something()
    {
        Assert.All(Data.Abilities, a => Assert.Contains(Data.Entities, e => e.Abilities.Contains(a.Index)));
        Assert.All(Data.Upgrades, u => Assert.True(
            u.Shields || u.Units.Length > 0 || Data.Abilities.Any(a => a.Needs == u.Index) || Data.Entities.Any(e => e.ArmorUpgrade == u.Index || e.CargoNeeds == u.Index || e.NeedsUpgrade == u.Index || e.Weapon?.Upgrade == u.Index || e.AirWeapon?.Upgrade == u.Index), u.Id));
        Assert.All(Data.Factions, f => Assert.All(f.Research, u => Assert.Equal(Array.IndexOf(Data.Factions, f), Data.Entities[Data.Upgrades[u].Building].Faction)));
    }
}
