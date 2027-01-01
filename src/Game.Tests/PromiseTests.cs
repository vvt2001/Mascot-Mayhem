using System;
using System.Collections.Generic;
using System.Linq;
using Game.Sim;
using Xunit;
using static SimTests;
using S = Game.Sim.Sim;

/// <summary>What only Promise has: shields, power fields, merging, units that launch others, and its spells. All of it like the Protoss of Brood War.</summary>
public class PromiseTests
{
    /// <summary>Promise (player 0) against Justice (player 1) on flat ground.</summary>
    private static S Field(int foe = 1) => new(Data, MapData.CreateFlat(), [2, foe], 1, startingBases: false);
    private static int Sh(Entity e) => (int)(e.Shield.Raw >> 16);
    private static float Num(Fix f) => f.Raw / 65536f;
    private static Command Order(CommandType type, Entity e, string? def = null, Entity? target = null, FixVec2 pos = default) =>
        new() { Player = e.Owner, Type = type, Units = [e.Id], Def = def == null ? 0 : Def(def).Index, Target = target?.Id ?? 0, Pos = pos };
    private static void Until(S s, Func<bool> done, int limit) { for (int i = 0; i < limit && !done(); i++) s.Step(None); Assert.True(done(), $"not after {limit} ticks"); }
    /// <summary>Breaks it on the spot.</summary>
    private static void Kill(S s, Entity e) { e.Life = 1; s.Step(None); Assert.False(e.Alive); }
    private static Entity Pylon(S s, int x, int y, int player = 0) => s.PlaceStatic(Def("pro_pylon"), player, x, y);

    // ---- Numbers ----

    [Theory]   // cost, gas, supply x2, frames, health, shield, armor, size, sight
    [InlineData("sapling", 50, 0, 2, 300, 20, 20, 0, UnitSize.Small, 8)]                 // Probe
    [InlineData("brat", 100, 0, 4, 600, 100, 60, 1, UnitSize.Small, 7)]                  // Zealot
    [InlineData("kronie", 125, 50, 4, 750, 100, 80, 1, UnitSize.Large, 8)]               // Dragoon
    [InlineData("irystocrat", 50, 150, 4, 750, 40, 40, 0, UnitSize.Small, 7)]            // High Templar
    [InlineData("hooman", 125, 100, 4, 750, 80, 40, 1, UnitSize.Small, 7)]               // Dark Templar
    [InlineData("irystocrat_seraph", 100, 300, 8, 300, 10, 350, 0, UnitSize.Large, 8)]   // Archon
    [InlineData("hooman_nightmare", 250, 200, 8, 300, 25, 200, 1, UnitSize.Large, 10)]   // Dark Archon
    [InlineData("sapling_lift", 200, 0, 4, 900, 80, 60, 1, UnitSize.Large, 8)]           // Shuttle
    [InlineData("sanallite", 200, 100, 8, 1050, 100, 80, 0, UnitSize.Large, 10)]         // Reaver
    [InlineData("hooman_lookout", 25, 75, 2, 600, 40, 20, 0, UnitSize.Small, 9)]         // Observer
    [InlineData("brat_pilot", 275, 125, 6, 1200, 150, 100, 0, UnitSize.Large, 8)]        // Scout
    [InlineData("brat_dicer", 150, 100, 4, 600, 100, 80, 1, UnitSize.Medium, 9)]         // Corsair
    [InlineData("sanallite_big", 350, 250, 12, 2100, 300, 150, 4, UnitSize.Large, 11)]   // Carrier
    [InlineData("sanallite_pup", 25, 0, 0, 300, 40, 40, 0, UnitSize.Small, 6)]           // Interceptor
    [InlineData("kronie_timekeeper", 100, 350, 8, 2400, 200, 150, 1, UnitSize.Large, 9)] // Arbiter
    public void Units_have_the_numbers_of_brood_war(string id, int cost, int gas, int supply, int frames, int hp, int shield, int armor, UnitSize size, int sight)
    {
        EntityDef d = Def(id);
        Assert.Equal((cost, gas, supply, frames, sight + 2), (d.Cost, d.Gas, d.SupplyHalves, d.BuildTicks, d.Sight));
        Assert.Equal((Fix.FromInt(hp), Fix.FromInt(shield), Fix.FromInt(armor), size), (d.MaxHp, d.MaxShield, d.Armor, d.Size));
    }

    [Theory]   // damage, hits, type, cooldown, range in pixels
    [InlineData("sapling", false, 5, 1, DamageType.Normal, 22, 32)]
    [InlineData("brat", false, 8, 2, DamageType.Normal, 22, 3)]
    [InlineData("kronie", false, 20, 1, DamageType.Explosive, 30, 128)]
    [InlineData("kronie", true, 20, 1, DamageType.Explosive, 30, 128)]
    [InlineData("hooman", false, 40, 1, DamageType.Normal, 30, 3)]
    [InlineData("irystocrat_seraph", true, 30, 1, DamageType.Normal, 20, 64)]
    [InlineData("brat_pilot", false, 8, 1, DamageType.Normal, 30, 128)]
    [InlineData("brat_pilot", true, 14, 2, DamageType.Explosive, 22, 128)]
    [InlineData("brat_dicer", true, 5, 1, DamageType.Explosive, 8, 160)]
    [InlineData("kronie_timekeeper", true, 10, 1, DamageType.Explosive, 45, 160)]
    [InlineData("pro_cannon", true, 20, 1, DamageType.Normal, 22, 224)]
    public void Weapons_have_the_numbers_of_brood_war(string id, bool air, int damage, int hits, DamageType type, int cooldown, int range)
    {
        WeaponDef w = (air ? Def(id).AirWeapon : Def(id).Weapon)!;
        Assert.Equal((Fix.FromInt(damage), hits, type, cooldown), (w.Damage, w.Hits, w.Type, w.Cooldown));
        Assert.InRange(Num(w.Range) * 32, range - 1, range + 1);
    }

    [Theory]   // cost, gas, frames, health and shield, armor, needs
    [InlineData("pro_hq", 400, 0, 1800, 750, 1, "")]                             // Nexus
    [InlineData("pro_pylon", 100, 0, 450, 300, 0, "")]                           // Pylon
    [InlineData("pro_gas", 100, 0, 600, 450, 1, "")]                             // Assimilator
    [InlineData("pro_gate", 150, 0, 900, 500, 1, "pro_hq")]                      // Gateway
    [InlineData("pro_forge", 150, 0, 600, 550, 1, "pro_hq")]                     // Forge
    [InlineData("pro_cannon", 150, 0, 750, 100, 0, "pro_forge")]                 // Photon Cannon
    [InlineData("pro_core", 200, 0, 900, 500, 1, "pro_gate")]                    // Cybernetics Core
    [InlineData("pro_battery", 100, 0, 450, 200, 1, "pro_gate")]                 // Shield Battery
    [InlineData("pro_robo", 200, 200, 1200, 500, 1, "pro_core")]                 // Robotics Facility
    [InlineData("pro_stargate", 150, 150, 1050, 600, 1, "pro_core")]             // Stargate
    [InlineData("pro_citadel", 150, 100, 900, 450, 1, "pro_core")]               // Citadel of Adun
    [InlineData("pro_support", 150, 100, 450, 450, 1, "pro_robo")]               // Robotics Support Bay
    [InlineData("pro_observatory", 50, 100, 450, 250, 1, "pro_robo")]            // Observatory
    [InlineData("pro_beacon", 300, 200, 900, 500, 1, "pro_stargate")]            // Fleet Beacon
    [InlineData("pro_archives", 150, 200, 900, 500, 1, "pro_citadel")]           // Templar Archives
    [InlineData("pro_tribunal", 200, 150, 900, 500, 1, "pro_archives,pro_stargate")]   // Arbiter Tribunal
    public void Buildings_have_the_numbers_and_the_order_of_brood_war(string id, int cost, int gas, int frames, int hp, int armor, string needs)
    {
        EntityDef d = Def(id);
        Assert.Equal((cost, gas, frames, Fix.FromInt(hp), Fix.FromInt(hp), Fix.FromInt(armor)), (d.Cost, d.Gas, d.BuildTicks, d.MaxHp, d.MaxShield, d.Armor));
        Assert.Equal(needs.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(n => Def(n).Index).Order(), d.Requires.Order());
        Assert.Equal(id is not ("pro_hq" or "pro_pylon" or "pro_gas"), d.NeedsPower);
    }

    [Theory]
    [InlineData("brat", "pro_gate", "")]
    [InlineData("kronie", "pro_gate", "pro_core")]
    [InlineData("irystocrat", "pro_gate", "pro_archives")]
    [InlineData("hooman", "pro_gate", "pro_archives")]
    [InlineData("sapling_lift", "pro_robo", "")]
    [InlineData("sanallite", "pro_robo", "pro_support")]
    [InlineData("hooman_lookout", "pro_robo", "pro_observatory")]
    [InlineData("brat_pilot", "pro_stargate", "")]
    [InlineData("brat_dicer", "pro_stargate", "")]
    [InlineData("sanallite_big", "pro_stargate", "pro_beacon")]
    [InlineData("kronie_timekeeper", "pro_stargate", "pro_tribunal")]
    public void Units_come_from_the_right_building(string id, string from, string needs)
    {
        S s = Field();
        Pylon(s, 44, 44);
        Entity b = s.PlaceStatic(Def(from), 0, 40, 40);
        s.Step(None);
        if (needs != "") { Assert.False(s.CanTrain(b, Def(id))); s.PlaceStatic(Def(needs), 0, 60, 60); }
        Assert.True(s.CanTrain(b, Def(id)));
    }

    [Theory]   // building, price, gas, frames, levels
    [InlineData("up_pro_weapons", "pro_forge", 100, 100, 4000, 3)]
    [InlineData("up_pro_armor", "pro_forge", 100, 100, 4000, 3)]
    [InlineData("up_pro_shields", "pro_forge", 200, 200, 4000, 3)]
    [InlineData("up_pro_air_weapons", "pro_core", 100, 100, 4000, 3)]
    [InlineData("up_pro_air_armor", "pro_core", 150, 150, 4000, 3)]
    [InlineData("up_kronie_range", "pro_core", 150, 150, 2500, 1)]     // Singularity Charge
    [InlineData("up_brat_speed", "pro_citadel", 150, 150, 2000, 1)]    // Leg Enhancements
    [InlineData("up_storm", "pro_archives", 200, 200, 1800, 1)]
    [InlineData("up_mirror", "pro_archives", 150, 150, 1200, 1)]
    [InlineData("up_stare", "pro_archives", 200, 200, 1800, 1)]
    [InlineData("up_bad_dream", "pro_archives", 100, 100, 1500, 1)]
    [InlineData("up_irys_energy", "pro_archives", 150, 150, 2500, 1)]
    [InlineData("up_nightmare_energy", "pro_archives", 150, 150, 2500, 1)]
    [InlineData("up_bun_damage", "pro_support", 200, 200, 2500, 1)]
    [InlineData("up_bun_capacity", "pro_support", 200, 200, 2500, 1)]
    [InlineData("up_lift_speed", "pro_support", 200, 200, 2500, 1)]
    [InlineData("up_lookout_speed", "pro_observatory", 150, 150, 2000, 1)]
    [InlineData("up_lookout_sight", "pro_observatory", 150, 150, 2000, 1)]
    [InlineData("up_pilot_sight", "pro_beacon", 100, 100, 2500, 1)]
    [InlineData("up_pilot_speed", "pro_beacon", 200, 200, 2500, 1)]
    [InlineData("up_pup_capacity", "pro_beacon", 100, 100, 1500, 1)]
    [InlineData("up_bad_roll", "pro_beacon", 200, 200, 1200, 1)]
    [InlineData("up_dicer_energy", "pro_beacon", 100, 100, 2500, 1)]
    [InlineData("up_rewind", "pro_tribunal", 150, 150, 1800, 1)]
    [InlineData("up_time_stop", "pro_tribunal", 150, 150, 1500, 1)]
    [InlineData("up_timekeeper_energy", "pro_tribunal", 150, 150, 2500, 1)]
    public void Upgrades_have_the_price_and_place_of_brood_war(string id, string building, int price, int gas, int frames, int levels)
    {
        UpgradeDef u = Data.Upgrades[Up(id)];
        Assert.Equal((Def(building).Index, price, gas, frames, levels), (u.Building, u.Cost, u.Gas, u.Ticks, u.Levels));
    }

    // ---- Shields ----

    [Fact]
    public void Shields_take_hits_whole_before_armor_counts()
    {
        S s = Field();
        Entity gun = Put(s, "otomo_marine", 1, 40, 40), target = Dummy(s, "brat", 0, 43, 40);
        Until(s, () => s.Events.Any(e => e.Type == SimEventType.Attack), 60);
        Assert.Equal((100, 54), (Hp(target), Sh(target)));   // 6, although its armor is 1
        target.Shield = Fix.FromInt(4);
        s.Step(None);
        Until(s, () => s.Events.Any(e => e.Type == SimEventType.Attack), 60);
        Assert.InRange(Num(target.Hp), 99 - 0.01f, 99.5f);   // 2 got through, minus 1 armor, and the shield had grown a little
        Assert.Equal(0, Sh(target));
        Assert.True(gun.Alive);
    }

    [Fact]
    public void Shields_do_not_care_about_the_size_of_the_target()
    {
        S s = Field();
        Entity gun = Put(s, "kronie", 1, 40, 40), target = Dummy(s, "irystocrat", 0, 44, 40);
        target.Shield = Fix.FromInt(30);
        Until(s, () => s.Events.Any(e => e.Type == SimEventType.Impact && e.Entity == gun.Id), 60);
        Assert.Equal((40, 10), (Hp(target), Sh(target)));   // all 20 of an explosive hit, on a small target
        s.Step(None);
        Until(s, () => s.Events.Any(e => e.Type == SimEventType.Impact && e.Entity == gun.Id), 60);
        Assert.InRange(Num(target.Hp), 35, 35.7f);            // half of the 9 or 10 that were left over
    }

    [Fact]
    public void Halo_shields_weaken_every_single_hit()
    {
        S s = Field();
        Learn(s, 0, "up_pro_shields", "up_pro_shields");
        Entity biter = Put(s, "brat", 1, 40, 40), target = Dummy(s, "kronie", 0, 41, 40);
        Until(s, () => s.Events.Any(e => e.Type == SimEventType.Attack), 60);
        Assert.Equal((100, 80 - 2 * (8 - 2)), (Hp(target), Sh(target)));
        Assert.True(biter.Alive);
    }

    [Theory]
    [InlineData("brat", 60)]
    [InlineData("pro_gate", 500)]
    public void Shields_come_back_by_themselves(string id, int full)
    {
        S s = Field();
        Entity e = Def(id).Kind == EntityKind.Building ? s.PlaceStatic(Def(id), 0, 40, 40) : Put(s, id, 0, 40, 40);
        e.Shield = Fix.Zero; e.Hp = Fix.FromInt(10);
        Run(s, 256);
        Assert.Equal((10, 7), (Hp(e), Sh(e)));   // 7/256 in every frame, and nothing for the health
        e.Shield = e.Def.MaxShield - Fix.One;
        Run(s, 256);
        Assert.Equal(full, Sh(e));
    }

    // ---- Power ----

    [Fact]
    public void The_power_field_is_as_big_as_in_brood_war()
    {
        // Centres of buildings, in cells away from the middle of the pylon.
        (float X, float Y, bool Powered)[] places = [(7.5f, 0, true), (8, 0, false), (7.5f, 1.5f, true), (6.5f, 2, true), (7.5f, 2.5f, false), (5.5f, 3.5f, true), (6.5f, 3.5f, false), (2.5f, 4.5f, true), (3.5f, 4.5f, false), (0, 5, false)];
        foreach ((float x, float y, bool powered) in places)
            foreach ((int sx, int sy) in new[] { (1, 1), (-1, 1), (1, -1), (-1, -1) })
                Assert.True(powered == S.InPowerField(new FixVec2(Fix.FromMilli((int)(x * 1000) * sx), Fix.FromMilli((int)(y * 1000) * sy))), $"{x * sx},{y * sy}");
    }

    [Fact]
    public void Buildings_can_only_go_where_there_is_power()
    {
        S s = Field();
        s.PlaceStatic(Def("pro_hq"), 0, 30, 30);
        Put(s, "sapling", 0, 44, 44);
        Run(s, 8);
        Assert.False(s.CanPlace(Def("pro_gate"), 0, 42, 40));
        Assert.True(s.CanPlace(Def("pro_pylon"), 0, 40, 40));
        Entity p = s.PlaceStatic(Def("pro_pylon"), 0, 40, 40, false);
        Assert.False(s.CanPlace(Def("pro_gate"), 0, 42, 40));   // not finished yet
        p.Complete = true;
        Assert.True(s.CanPlace(Def("pro_gate"), 0, 42, 40));
        Assert.False(s.CanPlace(Def("pro_gate"), 1, 42, 40));   // it is not everybody's field
    }

    [Fact]
    public void Without_power_a_building_stops_until_it_has_some_again()
    {
        S s = Field();
        Player p = s.Players[0];
        p.Minerals = p.Gas = 1000;
        Entity hq = s.PlaceStatic(Def("pro_hq"), 0, 20, 20), pylon = Pylon(s, 40, 40), gate = s.PlaceStatic(Def("pro_gate"), 0, 42, 40), forge = s.PlaceStatic(Def("pro_forge"), 0, 42, 44), gun = s.PlaceStatic(Def("pro_cannon"), 0, 38, 42);
        s.Step([Order(CommandType.Train, gate, "brat"), new Command { Player = 0, Type = CommandType.Research, Units = [forge.Id], Def = Up("up_pro_weapons") }]);
        Run(s, 100);
        Assert.InRange(gate.TrainProgress, 99, 101);
        Kill(s, pylon);
        Run(s, 4);
        int at = gate.TrainProgress, lab = forge.ResearchProgress;
        Entity marine = Dummy(s, "otomo_marine", 1, 38, 45);
        Run(s, 200);
        Assert.Equal((at, lab, 40), (gate.TrainProgress, forge.ResearchProgress, Hp(marine)));
        Assert.True(gate.Unpowered && gun.Unpowered && !hq.Unpowered);
        Assert.True(s.HasTech(0, Def("pro_core")));           // it still counts for the tech tree
        Assert.False(s.CanTrain(gate, Def("brat")));
        Pylon(s, 40, 40);
        Run(s, 60);
        Assert.InRange(gate.TrainProgress, at + 58, at + 60);
        Assert.True(!marine.Alive, $"{Hp(marine)} at {Num(marine.Pos.X)},{Num(marine.Pos.Y)}, {gun.Unpowered} t{gun.Target} cd{gun.Cooldown}");
    }

    [Fact]
    public void A_cannon_sees_hidden_units_only_with_power()
    {
        S s = Field();
        Entity pylon = Pylon(s, 40, 40);
        s.PlaceStatic(Def("pro_cannon"), 0, 42, 40);
        Entity ghost = Dummy(s, "otomo_ghost", 1, 46, 40);
        ghost.Cloaked = true; ghost.Energy = Fix.FromInt(200);
        Run(s, 8);
        Assert.True(s.IsVisible(0, ghost));
        Kill(s, pylon);
        Run(s, 8);
        Assert.False(s.IsVisible(0, ghost));
    }

    // ---- Building ----

    [Fact]
    public void A_worker_only_starts_a_building_and_goes_back_to_work()
    {
        S s = new(Data, MapData.CreateLadder(), [2, 1], 1);
        Player p = s.Players[0];
        p.Minerals = 250;
        Entity w = Own(s, 0).First(e => e.Def.IsWorker);
        int workers = Own(s, 0).Count(e => e.Def.IsWorker);
        s.Step([BuildAt(0, w, "pro_pylon", (25, 100))]);
        Until(s, () => Own(s, 0).Any(e => e.Def.Id == "pro_pylon"), 400);
        Entity b = Own(s, 0).Single(e => e.Def.Id == "pro_pylon");
        Assert.Equal((150, 30, 30), (p.Minerals / 150 * 150, Hp(b), Sh(b)));   // a tenth of both to begin with
        Run(s, 30);
        Assert.True(w.Alive && w.Order.Type == OrderType.Gather && !b.Complete);
        Run(s, 425);
        Assert.True(b.Complete);
        Assert.InRange(Hp(b), 299, 300);
        Assert.InRange(Sh(b), 299, 300);
        Assert.Equal(36 - 2, p.SupplyCap);   // 9 and 8
        // Taking one back returns three quarters of the price and no second worker.
        p.Minerals = 150;
        s.Step([BuildAt(0, w, "pro_gate", (27, 100))]);
        Until(s, () => Own(s, 0).Any(e => e.Def.Id == "pro_gate"), 400);
        Entity gate = Own(s, 0).Single(e => e.Def.Id == "pro_gate");
        int before = p.Minerals;
        s.Step([Order(CommandType.CancelBuild, gate)]);
        Assert.InRange(p.Minerals - before, 112, 113);
        Assert.Equal(workers, Own(s, 0).Count(e => e.Def.IsWorker));
    }

    [Fact]
    public void Saplings_dig_like_everybody_else()
    {
        S s = new(Data, MapData.CreateLadder(), [2, 1], 1);
        s.Players[0].Minerals = s.Players[1].Minerals = 0;
        Run(s, 60 * S.TicksPerSecond);
        Assert.True(s.Players[0].Minerals > 200);
        Assert.InRange(s.Players[0].Minerals - s.Players[1].Minerals, -40, 40);
    }

    // ---- Hidden units ----

    [Fact]
    public void Hoomans_are_never_seen_without_a_detector()
    {
        S s = Field();
        Entity h = Put(s, "hooman", 0, 40, 40), look = Put(s, "hooman_lookout", 0, 41, 40);
        Entity tank = Put(s, "grem_mech", 1, 44, 40);
        Run(s, 8);
        Assert.False(s.IsVisible(1, h) || s.IsVisible(1, look));
        Assert.Equal(0, tank.Target);
        s.PlaceStatic(Def("jus_turret"), 1, 43, 42);
        Run(s, 8);
        Assert.True(s.IsVisible(1, h) && s.IsVisible(1, look));
    }

    [Fact]
    public void A_timekeeper_hides_its_friends_but_not_itself()
    {
        S s = Field();
        Entity t = Put(s, "kronie_timekeeper", 0, 40, 40), near = Dummy(s, "brat", 0, 44, 40), far = Dummy(s, "brat", 0, 40, 48), other = Dummy(s, "kronie_timekeeper", 0, 38, 40);
        Entity gate = s.PlaceStatic(Def("pro_gate"), 0, 38, 42), watcher = Dummy(s, "otomo_marine", 1, 46, 43);
        Run(s, 8);
        Assert.Equal((true, false, true, true, true), (s.IsVisible(1, t), s.IsVisible(1, near), s.IsVisible(1, far), s.IsVisible(1, other), s.IsVisible(1, gate)));
        t.Alive = false; other.Alive = false;
        Run(s, 8);
        Assert.True(s.IsVisible(1, near) && watcher.Alive);
    }

    // ---- Two become one ----

    [Theory]
    [InlineData("irystocrat", "ascend", "irystocrat_seraph", 0)]
    [InlineData("hooman", "nightmare", "hooman_nightmare", 50)]
    public void Two_become_one(string id, string ability, string into, int energy)
    {
        S s = Field();
        Entity a = Put(s, id, 0, 40, 40), b = Put(s, id, 0, 45, 40), c = Put(s, id, 0, 60, 40);
        s.Step([new Command { Player = 0, Type = CommandType.Cast, Def = Ability(ability).Index, Units = [a.Id, b.Id, c.Id] }]);
        Until(s, () => Own(s, 0).Any(e => e.Def.Id == into), 120);
        Entity m = Own(s, 0).Single(e => e.Def.Id == into);
        Assert.Equal(2, Own(s, 0).Count());   // the third had nobody
        Assert.Equal((m.Def.MaxHp, m.Def.MaxShield, true), (m.Hp, m.Shield, m.Forming));
        Assert.InRange(Num(m.Pos.X), 41, 45);
        s.Step([Order(CommandType.Move, m, pos: S.CellCenter(50, 50))]);
        FixVec2 at = m.Pos;
        Run(s, 290);
        Assert.Equal(at, m.Pos);
        Assert.Equal(energy, (int)(m.Energy.Raw >> 16));
        Run(s, 15);
        Assert.False(m.Forming);
        s.Step([Order(CommandType.Move, m, pos: S.CellCenter(50, 50))]);
        Run(s, 5);
        Assert.NotEqual(at, m.Pos);
        s.Step(None);
        Assert.Equal(8 + Def(id).SupplyHalves, s.Players[0].SupplyUsed);
    }

    [Fact]
    public void A_seraph_burns_everything_around_its_target_but_no_friends()
    {
        S s = Field();
        Put(s, "irystocrat_seraph", 0, 40, 40);
        Entity target = Dummy(s, "otomo_medic", 1, 43, 40), beside = Dummy(s, "otomo_medic", 1, 43, 41), friend = Dummy(s, "brat", 0, 43, 39);
        Until(s, () => s.Events.Any(e => e.Type == SimEventType.Attack && e.Target == target.Id), 200);
        Assert.InRange(Hp(target), 60 - 30, 60 - 28);
        Assert.InRange(Hp(beside), 60 - 15, 59);
        Assert.Equal((100, 60), (Hp(friend), Sh(friend)));
    }

    // ---- Buns ----

    [Fact]
    public void A_sanallite_fights_with_buns_that_it_has_to_bake()
    {
        S s = Field();
        Player p = s.Players[0];
        p.Minerals = 1000;
        Entity r = Put(s, "sanallite", 0, 40, 40), target = Dummy(s, "chattini_cruiser", 1, 60, 60), wall = s.PlaceStatic(Def("jus_hq"), 1, 46, 39);
        Run(s, 100);
        Assert.Equal(0, r.Target);                                 // nothing to throw
        s.Step([.. Enumerable.Repeat(Order(CommandType.Train, r, "bun"), 7)]);
        Assert.Equal((1000 - 5 * 15, 5), (p.Minerals, r.TrainQueue.Count));   // room for five
        Run(s, 103);
        Assert.Equal(0, r.Ammo);
        Until(s, () => s.Events.Any(e => e.Type == SimEventType.Launch), 5);
        Assert.Equal(0, r.Ammo);
        Until(s, () => wall.Hp < wall.Def.MaxHp, 60);
        Assert.Equal(1500 - 99, Hp(wall));                         // 100 against 1 armor
        s.Step(None);
        Assert.DoesNotContain(Own(s, 0), e => e.Def.IsShot);
        Assert.Equal(0, p.SupplyUsed - r.Def.SupplyHalves);
        r.Ammo = 5; r.TrainQueue.Clear(); r.TrainStarted = false;
        int shots = 0, from = s.Tick;
        for (; r.Ammo > 0 && s.Tick < from + 1000; s.Step(None)) ;
        shots = s.Tick - from;
        Assert.InRange(shots, 4 * 60, 5 * 60 + 5);                 // one every 60 frames
        Learn(s, 0, "up_bun_capacity", "up_bun_damage");
        Assert.Equal(10, s.StatsOf(r).Hangar);
        Assert.True(target.Alive);
    }

    [Fact]
    public void A_bun_hurts_everyone_close_to_where_it_bursts()
    {
        S s = Field();
        Entity r = Put(s, "sanallite", 0, 40, 40), target = Dummy(s, "otomo_marine", 1, 47, 40);
        Entity[] around = [Dummy(s, "novelknight", 1, 47, 42), Dummy(s, "brat", 0, 48, 41)];
        Run(s, 4);
        r.Ammo = 1;
        s.Step([Order(CommandType.Attack, r, target: target)]);
        Until(s, () => !target.Alive, 200);
        s.Step(None);
        Assert.InRange(Hp(around[0]), 300, 390);
        Assert.Equal((100, 60), (Hp(around[1]), Sh(around[1])));    // friends are safe
    }

    [Fact]
    public void A_bun_that_loses_its_target_fizzles_out()
    {
        S s = Field();
        Entity r = Put(s, "sanallite", 0, 40, 40), target = Dummy(s, "otomo_marine", 1, 48, 40), safe = Dummy(s, "otomo_medic", 1, 48, 42);
        Run(s, 4);
        r.Ammo = 1;
        s.Step([Order(CommandType.Attack, r, target: target)]);
        Until(s, () => s.Events.Any(e => e.Type == SimEventType.Launch), 100);
        target.Alive = false;
        Run(s, 95);
        Assert.DoesNotContain(Own(s, 0), e => e.Def.IsShot);
        Assert.Equal(safe.Def.MaxHp, safe.Hp);
    }

    // ---- Pups ----

    private static Entity Carrier(S s, int pups, int x = 40, int y = 40, int player = 0)
    {
        Entity c = Put(s, "sanallite_big", player, x, y);
        for (int i = 0; i < pups; i++) { Entity o = Put(s, "sanallite_pup", player, x, y); o.Mother = o.Container = c.Id; o.Inside = true; }
        return c;
    }

    [Fact]
    public void A_big_sanallite_makes_its_own_pups()
    {
        S s = Field();
        Player p = s.Players[0];
        p.Minerals = 1000;
        Entity c = Carrier(s, 0);
        s.Step([.. Enumerable.Repeat(Order(CommandType.Train, c, "sanallite_pup"), 6)]);
        Assert.Equal((900, 4), (p.Minerals, c.TrainQueue.Count));
        Run(s, 4 * 300 + 2);
        Assert.Equal(4, s.Stock(c));
        Assert.False(s.CanTrain(c, Def("sanallite_pup")));
        Learn(s, 0, "up_pup_capacity");
        Assert.True(s.CanTrain(c, Def("sanallite_pup")));
        s.Step(None);
        Assert.Equal(12, p.SupplyUsed);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(8)]
    public void Pups_do_as_much_damage_as_in_brood_war(int pups)
    {
        S s = Field();
        Learn(s, 0, "up_pup_capacity");
        Entity c = Carrier(s, pups), target = s.PlaceStatic(Def("jus_hq"), 1, 46, 38);
        target.Hp = Fix.FromInt(20000);
        Run(s, 200);
        Fix before = target.Hp;
        Run(s, 2000);
        float each = Num(before - target.Hp) / pups / 5;      // hits of every pup, 5 damage after armor
        Assert.InRange(2000 / each, 33, 42);                  // one about every 37 frames
        Assert.InRange((c.Pos - S.CellCenter(40, 40)).LengthSquared.Raw >> 16, 0, 1);   // the big one stays where it is
    }

    [Fact]
    public void Pups_come_home_when_the_work_is_done_and_die_with_their_mother()
    {
        S s = Field();
        Entity c = Carrier(s, 4), target = Dummy(s, "otomo_marine", 1, 46, 40);
        Until(s, () => !target.Alive, 600);
        Until(s, () => s.Entities.Count(e => e.Alive && e.Container == c.Id) == 4, 300);
        Dummy(s, "novelknight", 1, 46, 40);
        Until(s, () => s.Entities.Count(e => e.Alive && e.Mother == c.Id && e.Container == 0) == 4, 100);
        Kill(s, c);
        s.Step(None);
        Assert.Empty(Own(s, 0));
    }

    [Fact]
    public void Pups_can_be_shot_down_and_flee_when_their_shield_is_gone()
    {
        S s = Field();
        Entity c = Carrier(s, 1), target = Dummy(s, "novelknight", 1, 46, 40), pup = s.Entities.Single(e => e.Alive && e.Mother == c.Id);
        Until(s, () => pup.Pass == 1 && pup.Container == 0, 100);
        pup.Shield = Fix.FromInt(5);
        s.Step(None);
        Assert.Equal(4, pup.Pass);
        Until(s, () => pup.Container == c.Id, 100);
        pup.Hp = Fix.FromInt(5);
        Run(s, 20);
        Assert.InRange(Hp(pup), 14, 15);                      // mended at home, half a point in each frame
        Until(s, () => pup.Container == 0, 30);               // fit again at half health
        Assert.True(Sh(pup) >= 39 && target.Alive);
        s.Step([Order(CommandType.Attack, Put(s, "chattini_wraith", 1, 45, 41), target: pup)]);
        Until(s, () => !pup.Alive || pup.Shield < pup.Def.MaxShield, 200);
    }

    // ---- Spells ----

    [Fact]
    public void Storm_hurts_everybody_once_even_where_two_overlap()
    {
        S s = Field();
        Learn(s, 0, "up_storm");
        Entity a = Full(Put(s, "irystocrat", 0, 40, 40)), b = Full(Put(s, "irystocrat", 0, 40, 42));
        Entity foe = Dummy(s, "novelknight", 1, 47, 40), friend = Dummy(s, "kronie", 0, 48, 40), house = s.PlaceStatic(Def("jus_supply"), 1, 46, 42), flyer = Dummy(s, "chattini_cruiser", 1, 47, 39);
        s.Step([Use("storm", a, pos: foe.Pos), Use("storm", b, pos: foe.Pos)]);
        Run(s, 90);
        Assert.InRange(Hp(foe), 400 - 112, 400 - 110);   // Advent heals a little
        Assert.Equal(500 - 112, Hp(flyer));
        Assert.InRange(Num(friend.Hp + friend.Shield), 180 - 112, 180 - 112 + 2.5f);   // its shield grew a little
        Assert.Equal(house.Def.MaxHp, house.Hp);
        Assert.InRange(Num(a.Energy), 125, 129);
    }

    [Fact]
    public void Copies_do_no_damage_break_easily_and_fade()
    {
        S s = Field();
        Learn(s, 0, "up_mirror");
        Entity caster = Full(Put(s, "irystocrat", 0, 40, 40)), giant = Dummy(s, "novelknight", 1, 45, 40);
        Run(s, 4);
        s.Step([Use("mirror", caster, giant)]);
        Run(s, 10);
        Entity[] copies = [.. s.Entities.Where(e => e.Alive && e.Phantom)];
        Assert.Equal(2, copies.Length);
        Assert.All(copies, c => Assert.Equal((0, 400, giant.Def), (c.Owner, Hp(c), c.Def)));
        Assert.Equal(4, s.Players[0].SupplyUsed);                     // copies need no supply
        Run(s, 60);
        Assert.Contains(copies, c => c.Target == giant.Id);
        Assert.Equal(400, Hp(giant));                                 // they hit, but only air
        Entity shooter = Put(s, "otomo_marine", 1, 47, 46);
        foreach (Entity c in copies) c.Order = new Order { Type = OrderType.Hold };
        s.Step([Order(CommandType.Attack, shooter, target: copies[0])]);
        Until(s, () => copies[0].Hp < copies[0].Def.MaxHp, 200);
        Assert.Equal(400 - (12 - 1), Hp(copies[0]));                  // twice the damage of a marine
        shooter.Alive = false;
        Learn(s, 0, "up_storm");
        s.Step([Use("storm", caster, pos: copies[1].Pos)]);
        Run(s, 20);
        Assert.False(copies[1].Alive);                                // any spell tears them apart
        Run(s, 1350);
        Assert.False(copies[0].Alive);
        Assert.True(giant.Alive);
    }

    [Fact]
    public void Backfire_turns_energy_against_its_owner()
    {
        S s = Field();
        Entity n = Full(Put(s, "hooman_nightmare", 0, 40, 40)), vessel = Dummy(s, "chattini_vessel", 1, 46, 40);
        vessel.Energy = Fix.FromInt(120);
        Run(s, 4);
        s.Step([Use("backfire", n, vessel)]);
        Run(s, 5);
        Assert.InRange(Hp(vessel), 200 - 121, 200 - 120);
        Assert.InRange(Num(vessel.Energy), 0, 1);
        Assert.InRange(Num(n.Energy), 150, 152);
    }

    [Fact]
    public void A_stare_takes_a_unit_for_good_and_costs_the_shield()
    {
        S s = Field();
        Learn(s, 0, "up_stare");
        s.Players[0].Minerals = s.Players[0].Gas = 5000;
        Entity n = Full(Put(s, "hooman_nightmare", 0, 40, 40)), w = Put(s, "otomo_worker", 1, 45, 40), hq = s.PlaceStatic(Def("jus_hq"), 1, 60, 60);
        Run(s, 4);
        s.Step([Use("stare", n, w)]);
        Run(s, 12);
        Assert.Equal((0, 0), (w.Owner, Sh(n)));
        Assert.InRange(Num(n.Energy), 50, 52);
        // The worker knows how to build the things of its own people, for its new master.
        s.Step([BuildAt(0, w, "jus_hq", (46, 44))]);
        Until(s, () => Own(s, 0).Any(e => e.Def.Id == "jus_hq"), 200);
        Assert.Equal(OrderType.Build, w.Order.Type);                 // and has to stay for that
        Entity own = Own(s, 0).Single(e => e.Def.Id == "jus_hq");
        Until(s, () => own.Complete, 1900);
        s.Step([Order(CommandType.Train, own, "otomo_worker")]);
        Run(s, 305);
        Assert.Equal(2, Own(s, 0).Count(e => e.Def.Id == "otomo_worker"));
        Assert.True(hq.Alive);
    }

    [Fact]
    public void Bad_dreams_stop_mascots_but_not_machines()
    {
        S s = Field();
        Learn(s, 0, "up_bad_dream");
        Entity n = Full(Put(s, "hooman_nightmare", 0, 40, 40)), marine = Put(s, "otomo_marine", 1, 47, 40), grem = Put(s, "grem_mech", 1, 47, 41);
        FixVec2 there = S.CellCenter(60, 40);
        s.Step([Use("bad_dream", n, pos: marine.Pos)]);
        Until(s, () => marine.Stun > 0, 20);
        Assert.Equal(0, grem.Stun);
        s.Step([Order(CommandType.Move, marine, pos: there), Order(CommandType.Move, grem, pos: there)]);
        FixVec2 at = marine.Pos;
        Run(s, 170);
        Assert.Equal(at, marine.Pos);
        Assert.True(grem.Pos.X > Fix.FromInt(55));
        Run(s, 20);
        Assert.NotEqual(at, marine.Pos);
    }

    [Fact]
    public void Nobody_on_the_ground_attacks_from_inside_a_bad_roll()
    {
        S s = Field();
        Learn(s, 0, "up_bad_roll");
        Entity d = Full(Put(s, "brat_dicer", 0, 40, 40)), gun = Put(s, "otomo_marine", 1, 47, 40), bunker = s.PlaceStatic(Def("jus_turret"), 1, 46, 41), wraith = Put(s, "chattini_wraith", 1, 47, 39);
        s.Step([Use("bad_roll", d, pos: gun.Pos)]);
        Until(s, () => s.Zones.Count > 0, 20);
        Entity target = Dummy(s, "kronie", 0, 45, 40), flyer = Dummy(s, "brat_pilot", 0, 45, 42);
        gun.Order = new Order { Type = OrderType.Hold };
        int from = s.Tick;
        bool air = false;
        for (; s.Tick < from + 340; s.Step(None))
        {
            Assert.DoesNotContain(s.Events, e => e.Type == SimEventType.Attack && (e.Entity == gun.Id || e.Entity == bunker.Id));
            air |= s.Events.Any(e => e.Type == SimEventType.Attack && e.Entity == wraith.Id);
            flyer.Hp = flyer.Def.MaxHp; target.Hp = target.Def.MaxHp;
        }
        Assert.True(air);
        Until(s, () => s.Events.Any(e => e.Type == SimEventType.Attack && e.Entity == gun.Id), 60);
    }

    [Fact]
    public void Rewind_brings_units_from_anywhere()
    {
        S s = Field();
        Learn(s, 0, "up_rewind");
        Entity t = Full(Put(s, "kronie_timekeeper", 0, 100, 100)), a = Put(s, "brat", 0, 20, 20), b = Put(s, "kronie", 0, 21, 20), far = Put(s, "brat", 0, 26, 20), foe = Put(s, "otomo_medic", 1, 20, 21);
        s.Step([Use("rewind", t, pos: S.CellCenter(20, 20))]);
        Run(s, 26);
        Assert.InRange((a.Pos - t.Pos).LengthSquared.Raw >> 16, 0, 9);
        Assert.InRange((b.Pos - t.Pos).LengthSquared.Raw >> 16, 0, 9);
        Assert.True(far.Pos.X < Fix.FromInt(30) && foe.Pos.X < Fix.FromInt(30));
        Assert.InRange(Num(t.Energy), 50, 51);
    }

    [Fact]
    public void Units_out_of_time_neither_act_nor_suffer()
    {
        S s = Field();
        Learn(s, 0, "up_time_stop", "up_storm");
        Entity t = Full(Put(s, "kronie_timekeeper", 0, 40, 40)), knight = Put(s, "novelknight", 1, 47, 40), priest = Full(Put(s, "irystocrat", 0, 40, 41));
        s.Step([Use("time_stop", t, pos: knight.Pos)]);
        Until(s, () => knight.Stasis > 0, 20);
        FixVec2 at = knight.Pos;
        Entity gun = Put(s, "kronie", 0, 44, 40);
        s.Step([Use("storm", priest, pos: at), Order(CommandType.Attack, gun, target: knight), Order(CommandType.Move, knight, pos: S.CellCenter(60, 60))]);
        Run(s, 1000);
        Assert.Equal((at, 400), (knight.Pos, Hp(knight)));
        Until(s, () => knight.Hp < knight.Def.MaxHp, 120);
    }

    [Fact]
    public void A_fountain_turns_energy_into_shields()
    {
        S s = Field();
        Pylon(s, 38, 40);
        Entity b = s.PlaceStatic(Def("pro_battery"), 0, 40, 40), hurt = Put(s, "kronie", 0, 44, 40), away = Put(s, "irystocrat_seraph", 0, 60, 40);
        b.Energy = Fix.FromInt(100);
        hurt.Shield = away.Shield = Fix.Zero;
        s.Step([Use("refill", b)]);
        Run(s, 20);
        Assert.Equal(80, Sh(hurt));
        Assert.InRange(Num(b.Energy), 60, 61);     // 40 for 80
        s.Step([Order(CommandType.Recharge, away, target: b)]);
        Run(s, 200);
        Assert.InRange(Num(away.Shield), 130, 142); // walked there and took all that was left, and what the fountain made meanwhile
        Assert.InRange(Num(b.Energy), 0, 1);
    }

    [Fact]
    public void A_power_cut_takes_shields_too()
    {
        S s = Field();
        Learn(s, 1, "up_emp");
        Entity v = Full(Put(s, "chattini_vessel", 1, 40, 40)), a = Full(Dummy(s, "irystocrat", 0, 46, 40)), b = Dummy(s, "irystocrat_seraph", 0, 47, 40);
        s.Step([Use("emp", v, pos: a.Pos)]);
        Until(s, () => a.Shield < Fix.One, 60);
        Assert.Equal((0, 0, 40, 10), ((int)Num(a.Energy), (int)Num(b.Shield), Hp(a), Hp(b)));
    }

    [Fact]
    public void Some_units_cannot_be_turned_into_pages()
    {
        S s = new(Data, MapData.CreateFlat(), [2, 0], 1, startingBases: false);
        Entity q = Put(s, "page", 1, 40, 40);
        AbilityDef a = Data.Abilities.Single(x => x.Kind == AbilityKind.Broodling);
        bool Can(string id) => s.ValidTarget(q, a, Put(s, id, 0, 43, 40));
        Run(s, 8);
        Assert.Equal((false, false, false, true, true), (Can("sapling"), Can("sanallite"), Can("irystocrat_seraph"), Can("brat"), Can("kronie")));
    }

    // ---- The computer player ----

    [Theory]
    [InlineData(0, 11)]
    [InlineData(1, 12)]
    [InlineData(2, 13)]
    public void The_computer_plays_promise_with_everything_it_has(int foe, ulong seed)
    {
        S s = new(Data, MapData.CreateLadder(), [2, foe], seed), twin = new(Data, MapData.CreateLadder(), [2, foe], seed);
        SimpleAi[] ai = [new(0), new(1)], bi = [new(0), new(1)];
        List<Command> c = [], d = [];
        var seen = new HashSet<string>();
        while (s.Winner == -1 && s.Tick < 16 * 60 * S.TicksPerSecond)
        {
            c.Clear(); d.Clear();
            foreach (SimpleAi x in ai) x.Think(s, c);
            s.Step(c);
            if (s.Tick < 9000)
            {
                foreach (SimpleAi x in bi) x.Think(twin, d);
                twin.Step(d);
                if (s.Tick % 16 == 0) Assert.True(s.Hash() == twin.Hash(), $"Desync at tick {s.Tick}");
            }
            if (s.Tick % 24 == 0) foreach (Entity e in Own(s, 0)) if (e.Complete) seen.Add(e.Def.Id);
        }
        string all = $"tick {s.Tick}, winner {s.Winner}: " + string.Join(" ", seen.Order());
        Assert.True(seen.IsSupersetOf(["pro_pylon", "pro_gate", "pro_gas", "pro_core", "brat", "kronie"]), all);
        Assert.True(seen.Contains("pro_robo") || s.Tick < 9 * 60 * S.TicksPerSecond, all);
    }
}
