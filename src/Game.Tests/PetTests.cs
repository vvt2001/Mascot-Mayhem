using System;
using System.Collections.Generic;
using System.Linq;
using Game.Sim;
using Xunit;
using S = Game.Sim.Sim;

/// <summary>Neutral pets: where and when they come, how they behave, the boxes they leave, and what is in them.</summary>
public partial class SimTests
{
    private static PetRules Pets => Data.Pets;
    private static S PetGame(ulong seed = 1, MapKind map = MapKind.Duet, int players = 2, int[]? teams = null) => new(Data, MapData.Of(map), Seats(players), seed, teams: teams, pets: true);
    private static S PetField(int[]? factions = null, int[]? teams = null) => new(Data, MapData.CreateFlat(), factions ?? [0, 1], 1, startingBases: false, teams: teams);
    private static int Kind(string id) => Array.FindIndex(Pets.Kinds, p => p.Id == id);
    private static Entity Pet(S s, string id, int x = 60, int y = 60) => s.Settle(Kind(id), 0, S.CellCenter(x, y));
    private static Entity At(S s, string id, int player, int x, int y) => s.SpawnNear(Def(id), player, S.CellCenter(x, y));
    private static Command Attack(Entity target, params Entity[] who) => new() { Player = who[0].Owner, Type = CommandType.Attack, Units = [.. who.Select(e => e.Id)], Target = target.Id };
    private static Command Walk(Entity who, int x, int y) => new() { Player = who.Owner, Type = CommandType.Move, Units = [who.Id], Pos = S.CellCenter(x, y) };
    private static double Num(Fix f) => f.Raw / 65536.0;
    private static List<SimEvent> Until(S s, Func<bool> done, int limit, params Command[] first)
    {
        var all = new List<SimEvent>();
        for (int i = 0; i < limit && !done(); i++) { s.Step(i == 0 ? first : None); all.AddRange(s.Events); }
        Assert.True(done(), $"not after {limit} ticks");
        return all;
    }

    /// <summary>Beaten by this unit, from full health on its last legs so that it takes no time.</summary>
    private static List<SimEvent> Beat(S s, Entity pet, Entity hero)
    {
        Run(s, 5);   // until it is in sight
        return Until(s, () => { if (pet.Anger > 0) pet.Hp = Fix.Min(pet.Hp, Fix.One); return !pet.Alive; }, 900, Attack(pet, hero));
    }

    // ---- Where and when ----

    [Theory]
    [InlineData(MapKind.Duet)]
    [InlineData(MapKind.Quartet)]
    [InlineData(MapKind.GrandLive)]
    [InlineData(MapKind.Encore)]
    public void Pets_have_places_on_every_map_that_are_as_far_for_everybody(MapKind kind)
    {
        MapData m = MapData.Of(kind);
        var s = new S(Data, m, Seats(m.Starts), 1, startingBases: false);
        int Cell(int x, int y) => y * m.Size + x;
        int Way(int start, int x, int y) => s.WalkCost(Cell(m.Bases[start].X + 2, m.Bases[start].Y + 2), Cell(x, y));
        Assert.Equal(m.Starts, m.Camps.Count);
        Assert.NotEmpty(m.Stages);
        int step = m.Starts == 8 ? 2 : 1;
        for (int p = 0; p < m.Starts; p++)
        {
            Assert.InRange(m.Camps[p].Length, 3, 4);
            for (int k = 1; k < m.Camps[p].Length; k++) Assert.All(m.Camps[p].Take(k), c => Assert.True((c.X - m.Camps[p][k].X) * (c.X - m.Camps[p][k].X) + (c.Y - m.Camps[p][k].Y) * (c.Y - m.Camps[p][k].Y) >= 15 * 15));
            Assert.Equal(m.Camps[p % step].Length, m.Camps[p].Length);
            for (int k = 0; k < m.Camps[p].Length; k++)
            {
                (int x, int y) = m.Camps[p][k];
                Assert.False(m.Wall[Cell(x, y)]);
                int own = Way(p, x, y);
                Assert.InRange(own - Way(p % step, m.Camps[p % step][k].X, m.Camps[p % step][k].Y), -30, 30);
                Assert.All(Enumerable.Range(0, m.Starts).Where(o => o != p), o => Assert.True(Way(o, x, y) > own, $"camp {k} of {p} is closer to {o}"));
            }
        }
        foreach ((int x, int y) in m.Stages)
        {
            int[] ways = [.. Enumerable.Range(0, m.Starts).Select(p => Way(p, x, y))];
            Assert.InRange(ways.Max() - ways.Min(), 0, m.Starts == 8 ? 560 : 45);   // corners have farther to go than sides, whatever the place
        }
        foreach ((int x, int y) in m.Stages.Concat(m.Camps.SelectMany(c => c)))
            Assert.All(m.Bases, b => Assert.True(Math.Max(Math.Abs(b.X + 2 - x), Math.Abs(b.Y + 2 - y)) > 8, $"{x},{y} is in the way of a base"));
    }

    [Fact]
    public void There_are_eleven_small_pets_and_the_five_of_Myth_are_giants()
    {
        Assert.Equal(11, Pets.Kinds.Count(p => !p.Giant));
        Assert.Equal(5, Pets.Kinds.Count(p => !p.Giant && p.Late));
        Assert.Equal(["bloop", "bubba", "death_sensei", "kotori", "takodachi"], Pets.Kinds.Where(p => p.Giant).Select(p => p.Id).Order());
        Assert.All(Pets.Kinds, p => Assert.Equal((p.Giant ? 5000 : 600, 0.0), ((int)Num(Data.Entities[p.Unit].MaxHp), Num(Data.Entities[p.Unit].Armor))));
        Assert.Equal((3 * 60, 3 * 60, 7 * 60, 4 * 60, 40), (Pets.First / 24, Pets.Every / 24, Pets.GiantFirst / 24, Pets.GiantAgain / 24, Pets.Notice / 24));
    }

    [Fact]
    public void Every_match_draws_its_own_pets_and_they_come_in_that_order()
    {
        var sets = new HashSet<string>();
        for (ulong seed = 1; seed <= 30; seed++)
        {
            S s = PetGame(seed);
            Assert.Equal([false, false, true, true], s.SmallKinds.Select(k => Pets.Kinds[k].Late));
            Assert.Equal(4, s.SmallKinds.Distinct().Count());
            Assert.Equal(3, s.GiantKinds.Distinct().Count());
            Assert.All(s.GiantKinds, k => Assert.True(Pets.Kinds[k].Giant));
            Assert.All(s.SmallKinds, k => Assert.False(Pets.Kinds[k].Giant));
            sets.Add(string.Join(",", s.SmallKinds.Concat(s.GiantKinds).Order()));
        }
        Assert.True(sets.Count >= 27, $"only {sets.Count} of 30 are different");

        S g = PetGame(3);
        var came = new List<int>();
        for (int t = 0; t <= Pets.First + 5 * Pets.Every; t++)
        {
            if (t < Pets.First) Assert.Equal(g.SmallKinds[0], g.NextSmall);
            g.Step(None);
            SimEvent[] small = [.. g.Events.Where(e => e.Type == SimEventType.PetCame && !Pets.Kinds[e.What].Giant)];
            Assert.Contains(small.Length, new[] { 0, 2 });
            if (small.Length == 2) { came.Add(small[0].What); Assert.Equal(small[0].What, small[1].What); Assert.Equal(0, (t - Pets.First) % Pets.Every); }
        }
        Assert.Equal([.. g.SmallKinds, g.SmallKinds[0], g.SmallKinds[1]], came);
    }

    [Fact]
    public void The_same_pet_comes_to_both_sides_at_mirrored_places()
    {
        var places = new HashSet<long>();
        for (ulong seed = 1; seed <= 8; seed++)
        {
            S s = PetGame(seed);
            Run(s, Pets.First);
            Assert.Empty(s.Camps);
            Run(s, 1);
            Assert.Equal([0, 1], s.Camps.Select(c => c.Side).Order());
            Assert.Single(s.Camps.Select(c => c.Kind).Distinct());
            FixVec2 sum = s.Camps[0].At + s.Camps[1].At;   // one is where the other is when the map is turned half way round
            Assert.Equal((Fix.FromInt(s.Map.Size), Fix.FromInt(s.Map.Size)), (sum.X, sum.Y));
            places.Add(s.Camps[0].At.X.Raw);
        }
        Assert.True(places.Count >= 2);
    }

    [Fact]
    public void A_giant_is_announced_and_stays_until_it_is_beaten()
    {
        S s = PetGame(2);
        Run(s, Pets.GiantFirst - Pets.Notice);
        Assert.Equal(-1, s.Coming);
        s.Step(None);
        SimEvent word = Assert.Single(s.Events, e => e.Type == SimEventType.PetNear);
        Assert.Equal((s.GiantKinds[0], s.GiantKinds[0]), (s.Coming, word.What));
        FixVec2 at = s.ComingAt;
        Run(s, Pets.Notice);
        Camp giant = Assert.Single(s.Camps, c => c.Side < 0);
        Assert.Equal(word.What, giant.Kind);
        Assert.True((giant.At - at).Length < Fix.One);
        Run(s, Pets.GiantAgain + Pets.Every);
        Assert.Equal(giant.Pet, s.Camps.Single(c => c.Side < 0).Pet);
        // Four minutes after it is beaten the next one is there
        Entity pet = s.Get(giant.Pet)!;
        Entity hero = s.SpawnNear(Def("novelknight"), 0, pet.Pos);
        Beat(s, pet, hero);
        Until(s, () => s.Coming >= 0, Pets.GiantAgain - Pets.Notice + 2);
        Until(s, () => s.Camps.Exists(c => c.Side < 0), Pets.Notice + 2);
        Assert.Equal(s.GiantKinds[1], s.Camps.Single(c => c.Side < 0).Kind);
    }

    [Fact]
    public void Without_pets_nothing_comes()
    {
        S s = NewGame();
        Run(s, Pets.GiantFirst + 100);
        Assert.Empty(s.Camps);
        Assert.Empty(s.SmallKinds);
        Assert.DoesNotContain(s.Entities, e => e.Alive && e.Def.IsPet);
    }

    // ---- What a pet does ----

    [Fact]
    public void Nobody_minds_a_pet_until_it_is_attacked()
    {
        S s = PetField();
        Entity pet = Pet(s, "boros"), marine = At(s, "otomo_marine", 1, 57, 60), passer = At(s, "ruffian", 0, 50, 62);
        s.Step([new Command { Player = 0, Type = CommandType.AttackMove, Units = [passer.Id], Pos = S.CellCenter(80, 62) }]);
        Run(s, 60);
        passer.Hp = Fix.FromInt(200);
        Assert.Equal((pet.Def.MaxHp, 0, pet.Way), (pet.Hp, pet.Target, pet.Pos));
        s.Step([Attack(pet, marine)]);
        Until(s, () => pet.Hp < pet.Def.MaxHp, 60);
        Assert.True(s.Fights(1, pet));
        Assert.False(s.Fights(0, pet));
        Until(s, () => marine.Hp < marine.Def.MaxHp || !marine.Alive, 200);
    }

    [Fact]
    public void Idle_friends_join_in_and_strangers_do_not()
    {
        S s = PetField();
        Entity pet = Pet(s, "bloop");
        Entity[] own = [.. Enumerable.Range(0, 6).Select(i => At(s, "otomo_marine", 1, 54, 56 + i))];
        Entity other = At(s, "pebble", 0, 62, 67);
        Run(s, 5);
        s.Step([Attack(pet, own[0])]);
        Run(s, 60);
        Assert.True(own.Skip(1).Count(e => e.Target == pet.Id) >= 4);
        Assert.NotEqual(pet.Id, other.Target);
        Assert.Equal(other.Def.MaxHp, other.Hp);
    }

    [Fact]
    public void A_pet_goes_back_and_recovers_when_its_attacker_runs()
    {
        S s = PetField();
        Entity pet = Pet(s, "boros"), marine = At(s, "otomo_marine", 1, 57, 60);
        marine.Hp = Fix.FromInt(2000);
        Run(s, 5);
        s.Step([Attack(pet, marine)]);
        Until(s, () => pet.Hp < pet.Def.MaxHp - Fix.FromInt(20), 200);
        s.Step([Walk(marine, 20, 60)]);
        Fix far = Fix.Zero;
        Until(s, () => { far = Fix.Max(far, (pet.Pos - pet.Way).Length); return pet.Hp == pet.Def.MaxHp && pet.Grudge == 0 && (pet.Pos - pet.Way).Length < Fix.One; }, 900);
        Assert.InRange(Num(far), 1, 8.5);
        Assert.False(s.Fights(1, pet));
    }

    [Fact]
    public void Shooting_from_beyond_its_reach_gets_nobody_a_pet()
    {
        S s = PetField();
        Entity pet = Pet(s, "geow"), gun = At(s, "rosarian_siege", 1, 46, 60), eye = At(s, "otomo_worker", 1, 53, 70);
        for (int i = 0; i < 40; i++) { s.Step([Attack(pet, gun)]); Run(s, 80); }
        Assert.True(pet.Alive && eye.Alive);
        Assert.True(pet.Hp > pet.Def.MaxHp / Fix.FromInt(2));
    }

    [Fact]
    public void Mines_stray_shots_and_tricks_leave_pets_alone()
    {
        S s = PetField();
        Entity pet = Pet(s, "hootsie");
        Entity mine = At(s, "grem_mine", 1, 61, 61);
        Run(s, 200);
        Assert.True(mine.Alive);
        // Splash of a siege gun next to it
        Entity gun = At(s, "rosarian_siege", 1, 52, 60), prey = At(s, "novelite", 0, 61, 60);
        s.Step([Attack(prey, gun)]);
        Until(s, () => !prey.Alive, 200);
        Assert.Equal(pet.Def.MaxHp, pet.Hp);
        foreach (AbilityDef a in Data.Abilities.Where(a => a.Target == AbilityTarget.Unit))
            foreach (EntityDef d in Data.Entities.Where(d => d.Kind == EntityKind.Unit && d.Abilities.Contains(a.Index)).Take(1))
                Assert.False(s.ValidTarget(At(s, d.Id, 1, 57, 57), a, pet), a.Id);
    }

    [Fact]
    public void One_blow_takes_at_most_a_hundred_off_a_pet()
    {
        S s = PetField();
        Entity pet = Pet(s, "nemu"), bomb = At(s, "otomo_corrupt", 0, 58, 60);
        Assert.True(bomb.Def.Weapon!.Damage > Fix.FromInt(400));
        Run(s, 5);
        Until(s, () => !bomb.Alive, 200, Attack(pet, bomb));
        Assert.Equal(pet.Def.MaxHp - Fix.FromInt(100), pet.Hp);
    }

    // ---- The box ----

    [Fact]
    public void The_box_belongs_to_whoever_touches_it_first_whoever_beat_the_pet()
    {
        S s = PetField();
        Entity pet = Pet(s, "popo"), sniper = At(s, "rosarian", 1, 54, 60), thief = At(s, "novelite", 0, 66, 66);
        List<SimEvent> news = Beat(s, pet, sniper);
        Assert.Equal((1, Kind("popo")), news.Where(e => e.Type == SimEventType.PetBeaten).Select(e => (e.Owner, e.What)).Single());
        Assert.DoesNotContain(news, e => e.Type == SimEventType.Death);
        GiftBox box = Assert.Single(s.Boxes);
        Assert.Equal(0, s.Players[1].Gifts[Kind("popo")]);
        news = Until(s, () => s.Boxes.Count == 0, 400, Walk(thief, (int)Num(box.At.X), (int)Num(box.At.Y)));
        Assert.Equal((0, Kind("popo")), news.Where(e => e.Type == SimEventType.GiftTaken).Select(e => (e.Owner, e.What)).Single());
        Assert.Equal((Pets.Kinds[Kind("popo")].Effect.Lasts, 0), (s.Players[0].Gifts[Kind("popo")], s.Players[1].Gifts[Kind("popo")]));
        // And it wears off
        news = Until(s, () => s.Players[0].Gifts[Kind("popo")] == 0, 90 * 24 + 1);
        Assert.Single(news, e => e.Type == SimEventType.GiftOver && e.Owner == 0);
        Assert.Equal(0, s.Players[0].Boon.Raze);
    }

    [Fact]
    public void A_box_is_gone_after_a_minute()
    {
        S s = PetField();
        Entity pet = Pet(s, "popo"), sniper = At(s, "rosarian", 1, 54, 60);
        Beat(s, pet, sniper);
        s.Step([Walk(sniper, 20, 20)]);
        List<SimEvent> news = Until(s, () => s.Boxes.Count == 0, 60 * 24 + 1);
        Assert.Single(news, e => e.Type == SimEventType.GiftLost);
        Assert.All(s.Players, p => Assert.All(p.Gifts, g => Assert.Equal(0, g)));
    }

    [Fact]
    public void The_box_of_a_giant_takes_three_seconds_without_an_enemy_next_to_it()
    {
        S s = PetField();
        Entity pet = Pet(s, "bubba"), hero = At(s, "novelknight", 0, 57, 60);
        Beat(s, pet, hero);
        FixVec2 at = s.Boxes[0].At;
        int x = (int)Num(at.X), y = (int)Num(at.Y);
        s.Step([Walk(hero, x, y)]);
        Until(s, () => s.Boxes[0].Opening == 30, 300);
        // Somebody else steps in: it goes on only when that one has left
        Entity foe = At(s, "chattini_wraith", 1, x, y);
        s.Step([new Command { Player = 1, Type = CommandType.Hold, Units = [foe.Id] }]);
        foe.Hp = Fix.FromInt(100000);
        int held = s.Boxes[0].Opening;
        Run(s, 50);
        Assert.Equal(held, s.Boxes[0].Opening);
        s.Step([Walk(foe, 100, 100)]);
        Until(s, () => s.Boxes.Count == 0, 200);
        Assert.Equal((S.ForGood, 0), (s.Players[0].Gifts[Kind("bubba")], s.Players[1].Gifts[Kind("bubba")]));
        // Leaving starts it all over again
        Entity again = Pet(s, "bloop");
        Beat(s, again, hero);
        Until(s, () => s.Boxes[0].Opening == 40, 300, Walk(hero, (int)Num(s.Boxes[0].At.X), (int)Num(s.Boxes[0].At.Y)));
        s.Step([Walk(hero, 30, 30)]);
        Until(s, () => s.Boxes[0].Opening == 0, 100);
    }

    [Fact]
    public void Allies_share_a_gift_and_split_the_money()
    {
        S s = PetField([1, 1, 0], [0, 0, 1]);
        s.Reward(1, Kind("yorick"));
        Assert.Equal([2160, 2160, 0], s.Players.Select(p => p.Gifts[Kind("yorick")]));
        s.Reward(0, Kind("squeaks"));
        Assert.Equal([150, 150, 50], s.Players.Select(p => p.Minerals));
        s.Reward(2, Kind("squeaks"));
        Assert.Equal(250, s.Players[2].Minerals);
    }

    // ---- What is in it ----

    [Fact]
    public void Lasting_gifts_count_once_and_not_for_buildings()
    {
        S s = PetField();
        Entity marine = At(s, "otomo_marine", 1, 30, 30), dummy = At(s, "novelite", 0, 90, 90);
        Entity tower = s.PlaceStatic(Def("adv_sunken"), 0, 100, 100);
        Fix speed = s.StatsOf(marine).Speed, sting = s.DamageOf(tower, tower.Def.Weapon!, marine);
        Assert.Equal(6.0, Num(s.DamageOf(marine, marine.Def.Weapon!, dummy)), 2);
        for (int i = 0; i < 2; i++) { s.Reward(1, Kind("bloop")); s.Reward(1, Kind("bubba")); s.Reward(0, Kind("bloop")); }
        Assert.Equal(6.24, Num(s.DamageOf(marine, marine.Def.Weapon!, dummy)), 2);
        Assert.Equal(1.06, Num(s.StatsOf(marine).Speed) / Num(speed), 3);
        Assert.Equal(sting, s.DamageOf(tower, tower.Def.Weapon!, marine));
        Run(s, 4000);
        Assert.Equal((S.ForGood, S.ForGood), (s.Players[1].Gifts[Kind("bloop")], s.Players[1].Gifts[Kind("bubba")]));
    }

    [Fact]
    public void Every_kind_is_as_likely_as_the_others_with_seeds_from_the_clock()
    {
        var first = new int[Pets.Kinds.Length];
        for (int i = 0; i < 600; i++)
        {
            var s = new S(Data, MapData.Of(MapKind.Duet), [0, 1], 639_000_000_000_000_000UL + (ulong)i * 137_000_003UL, pets: true);
            first[s.GiantKinds[0]]++;
            first[s.SmallKinds[0]]++;
        }
        Assert.All(Pets.Kinds.Where(p => p.Giant), p => Assert.InRange(first[p.Index], 85, 155));              // 120 each
        Assert.All(Pets.Kinds.Where(p => !p.Giant && !p.Late), p => Assert.InRange(first[p.Index], 68, 134));   // 100 each
    }

    [Fact]
    public void A_lasting_giant_does_not_come_again_when_everybody_has_its_gift()
    {
        S s = PetGame(4);
        foreach (int k in s.GiantKinds) if (Pets.Kinds[k].Effect.Lasting) { s.Reward(0, k); s.Reward(1, k); }
        Run(s, Pets.GiantFirst + 1);
        int first = s.Camps.Single(c => c.Side < 0).Kind;
        Assert.Equal(s.GiantKinds.First(k => !Pets.Kinds[k].Effect.Lasting), first);
    }

    [Fact]
    public void Shed_skin_heals_all_units_at_once()
    {
        S s = PetField([2, 1]);
        Entity brat = At(s, "brat", 0, 30, 30), other = At(s, "otomo_marine", 1, 90, 90);
        Entity hall = s.PlaceStatic(Def("pro_hq"), 0, 60, 30);
        brat.Hp = Fix.FromInt(10); brat.Shield = Fix.Zero; other.Hp = Fix.FromInt(10); hall.Hp = Fix.FromInt(100);
        s.Reward(0, Kind("boros"));
        Assert.Equal(10 + Num(brat.Def.MaxHp) * .4, Num(brat.Hp), 1);
        Assert.Equal(Num(brat.Def.MaxShield) * .4, Num(brat.Shield), 1);
        Assert.Equal((10.0, 100.0), (Num(other.Hp), Num(hall.Hp)));
    }

    [Fact]
    public void Crystals_take_the_first_damage_and_break_when_the_time_is_over()
    {
        S s = PetField();
        Entity tank = At(s, "novelknight", 0, 60, 60), shooter = At(s, "otomo_marine", 1, 57, 60);
        s.Reward(0, Kind("geow"));
        Assert.Equal(60, Num(tank.Shell), 1);
        Until(s, () => tank.Shell < Fix.FromInt(60), 200, Attack(tank, shooter));
        Assert.Equal(tank.Def.MaxHp, tank.Hp);
        shooter.Alive = false;
        Run(s, 2170);
        Assert.Equal(Fix.Zero, tank.Shell);
        Assert.Equal(tank.Def.MaxHp, tank.Hp);
    }

    [Fact]
    public void Night_owls_see_farther_and_find_who_hides()
    {
        S s = PetField();
        Entity marine = At(s, "otomo_marine", 1, 60, 60), ruffian = At(s, "ruffian", 0, 65, 60);
        int sight = s.StatsOf(marine).Sight;
        ruffian.Burrowed = true;
        ruffian.Hp = Fix.FromInt(100000);
        Run(s, 8);
        Assert.False(s.IsVisible(1, ruffian));
        s.Reward(1, Kind("hootsie"));
        Run(s, 8);
        Assert.Equal(sight + 3, s.StatsOf(marine).Sight);
        Assert.True(s.IsVisible(1, ruffian));
        Run(s, 2170);
        Assert.False(s.IsVisible(1, ruffian));
    }

    [Fact]
    public void A_long_night_takes_sight_from_the_enemy_only()
    {
        S s = PetField();
        Entity marine = At(s, "otomo_marine", 1, 60, 60), ruffian = At(s, "ruffian", 0, 80, 60);
        (int one, int two) = (s.StatsOf(marine).Sight, s.StatsOf(ruffian).Sight);
        s.Reward(1, Kind("shadow"));
        Assert.Equal((one, two - 3), (s.StatsOf(marine).Sight, s.StatsOf(ruffian).Sight));
        Assert.Equal(Math.Max(4, Def("adv_hq").Sight - 3), s.Players[0].Stats[Def("adv_hq").Index].Sight);
        Run(s, 2170);
        Assert.Equal(two, s.StatsOf(ruffian).Sight);
    }

    [Theory]
    [InlineData(1, "jus_hq", "otomo_worker")]
    [InlineData(0, "adv_hq", "novelite")]
    public void A_double_shift_makes_units_a_quarter_faster(int faction, string hall, string worker)
    {
        int Ticks(bool gift)
        {
            var s = new S(Data, MapData.Of(MapKind.Duet), [faction, faction], 1);
            if (gift) s.Reward(0, Kind("bloom_gloom"));
            Entity hq = s.Entities.First(e => e.Alive && e.Owner == 0 && e.Def.Id == hall);
            return Until(s, () => s.Events.Exists(e => e.Type == SimEventType.Spawn && e.Owner == 0 && e.Def.Id == worker), 2000, new Command { Player = 0, Type = CommandType.Train, Units = [hq.Id], Def = Def(worker).Index }) is { } && true ? s.Tick : 0;
        }
        Assert.Equal(1.25, Ticks(false) / (double)Ticks(true), 2);
    }

    [Fact]
    public void A_golden_tune_gives_energy_and_speeds_up_research()
    {
        S s = PetField();
        Entity medic = At(s, "otomo_medic", 1, 30, 30);
        medic.Energy = Fix.FromInt(20);
        UpgradeDef u = Data.Upgrades.First(x => x.Id == "up_infantry_weapons");
        Entity lab = s.PlaceStatic(Data.Entities[u.Building], 1, 60, 60);
        (s.Players[1].Minerals, s.Players[1].Gas) = (1000, 1000);
        s.Reward(1, Kind("immergold"));
        Assert.Equal(70, Num(medic.Energy), 1);
        s.Step([new Command { Player = 1, Type = CommandType.Research, Units = [lab.Id], Def = u.Index }]);
        Run(s, 1000);
        Assert.InRange(lab.ResearchProgress, 1498, 1503);
    }

    [Fact]
    public void Sweet_dreams_heal_units_and_buildings()
    {
        S s = PetField();
        Entity marine = At(s, "otomo_marine", 1, 30, 30), hall = s.PlaceStatic(Def("jus_hq"), 1, 60, 60);
        (marine.Hp, hall.Hp) = (Fix.FromInt(10), Fix.FromInt(1000));
        s.Reward(1, Kind("nemu"));
        Run(s, 10 * 24);
        Assert.Equal(14, Num(marine.Hp), 1);
        Assert.Equal(1150, Num(hall.Hp), 0);
    }

    [Fact]
    public void Little_bites_heal_the_attacker_and_needles_hurt_it()
    {
        S s = PetField();
        Entity knight = At(s, "novelknight", 0, 60, 60), prey = At(s, "rosarian", 1, 58, 60);
        prey.Order = default;
        prey.Hp = Fix.FromInt(5000);
        knight.Hp = Fix.FromInt(100);
        s.Reward(0, Kind("pero"));
        Fix blow = s.DamageOf(knight, knight.Def.Weapon!, prey), before = prey.Hp;
        s.Step([Attack(prey, knight)]);
        prey.Stun = 1000;   // it only takes it
        Until(s, () => prey.Hp < before, 100);
        Assert.Equal(100 + Num(blow) * .15, Num(knight.Hp), 0);
        s.Reward(1, Kind("yorick"));
        s.Players[0].Boon.Leech = 0;
        (before, Fix own) = (prey.Hp, knight.Hp);
        Until(s, () => prey.Hp < before, 100);
        Assert.Equal(Num(own) - Num(blow) * .15, Num(knight.Hp), 0);
    }

    [Fact]
    public void A_wrecking_beak_is_for_buildings_only()
    {
        S s = PetField();
        Entity marine = At(s, "otomo_marine", 1, 60, 60), ruffian = At(s, "ruffian", 0, 90, 90), pool = s.PlaceStatic(Def("adv_pool"), 0, 64, 60);
        WeaponDef gun = marine.Def.Weapon!;
        (Fix unit, Fix building) = (s.DamageOf(marine, gun, ruffian), s.DamageOf(marine, gun, pool));
        s.Reward(1, Kind("popo"));
        Assert.Equal(unit, s.DamageOf(marine, gun, ruffian));
        Assert.Equal(Num(building) + 1.8, Num(s.DamageOf(marine, gun, pool)), 1);
    }

    [Fact]
    public void The_last_lesson_ends_a_weak_enemy_at_once()
    {
        foreach (bool gift in new[] { false, true })
        {
            S s = PetField();
            Entity knight = At(s, "novelknight", 0, 60, 60), marine = At(s, "otomo_marine", 1, 57, 60);
            knight.Hp = Fix.FromInt(33);   // a little more than 8% of 400
            if (gift) s.Reward(1, Kind("death_sensei"));
            List<SimEvent> news = Until(s, () => !knight.Alive || knight.Hp < Fix.FromInt(32), 100, Attack(knight, marine));
            Assert.Equal(!gift, knight.Alive);
            Assert.Equal(gift ? 1 : 0, news.Count(e => e.Type == SimEventType.Finished));
        }
    }

    [Fact]
    public void Whoever_falls_comes_back_once_at_the_main_base()
    {
        var s = new S(Data, MapData.Of(MapKind.Duet), [0, 1], 1);
        Entity home = s.MainBase(1)!, marine = s.SpawnNear(Def("otomo_marine"), 1, S.CellCenter(64, 64)), tank = s.SpawnNear(Def("rosarian_siege"), 1, S.CellCenter(68, 64)), mine = s.SpawnNear(Def("grem_mine"), 1, S.CellCenter(60, 66));
        Run(s, 2);
        s.Reward(1, Kind("kotori"));
        SimEvent[] Kill(Entity e)
        {
            Entity killer = s.SpawnNear(Def("novelknight"), 0, e.Pos);
            e.Hp = Fix.One; e.Plague = 100;
            List<SimEvent> news = Until(s, () => !e.Alive || (e.Pos - home.Pos).Length < Fix.FromInt(8), 300, Attack(e, killer));
            killer.Alive = false;
            return [.. news.Where(x => x.Type == SimEventType.Revived)];
        }
        Assert.Equal(marine.Id, Assert.Single(Kill(marine)).Entity);
        Assert.True(marine is { Alive: true, Revived: true, Plague: 0 });
        Assert.Equal(20, Num(marine.Hp), 1);
        Assert.Single(Kill(tank));
        Assert.Equal("rosarian", tank.Def.Id);   // not dug in any more
        Assert.Empty(Kill(mine));
        Assert.False(mine.Alive);
        // Only once
        marine.Pos = S.CellCenter(64, 64);
        Assert.Empty(Kill(marine));
        Assert.False(marine.Alive);
        // And not after the minute is over
        Run(s, 60 * 24);
        Entity late = s.SpawnNear(Def("otomo_marine"), 1, S.CellCenter(64, 64));
        Assert.Empty(Kill(late));
    }

    [Fact]
    public void Tentacles_rise_once_in_sight_and_away_from_buildings()
    {
        S s = PetField();
        int tako = Kind("takodachi");
        Entity marine = At(s, "otomo_marine", 1, 60, 60), depot = s.PlaceStatic(Def("adv_pool"), 0, 70, 70);
        Command Call(int x, int y) => new() { Player = 1, Type = CommandType.CallPet, Def = tako, Pos = S.CellCenter(x, y) };
        int Arms() => s.Entities.Count(e => e.Alive && e.Def.Id == "ancient_arm");
        Run(s, 5);
        s.Step([Call(62, 60)]);
        Assert.Equal(0, Arms());   // has no such gift
        s.Reward(1, tako);
        s.Step([Call(100, 100)]);
        Assert.Equal(0, Arms());   // cannot see it
        s.SpawnNear(Def("otomo_marine"), 1, S.CellCenter(68, 72));
        Run(s, 5);
        s.Step([Call(68, 68)]);
        Assert.Equal((0, 1), (Arms(), s.Players[1].Calls[tako]));   // a building
        Assert.False(s.CanCall(1, tako, S.CellCenter(68, 68)));
        Entity victim = At(s, "novelknight", 0, 57, 57);
        s.Step([Call(58, 57)]);
        Assert.Equal((5, 0), (Arms(), s.Players[1].Calls[tako]));
        s.Step([Call(58, 57)]);
        Assert.Equal(5, Arms());
        Until(s, () => !victim.Alive || victim.Hp < Fix.FromInt(200), 480);
        Run(s, 485);
        Assert.Equal(0, Arms());

    }

    [Fact]
    public void A_team_has_one_call_together()
    {
        S s = PetField([1, 1, 0], [0, 0, 1]);
        int tako = Kind("takodachi");
        At(s, "otomo_marine", 0, 60, 60);
        Run(s, 5);
        s.Reward(1, tako);
        s.Step([new Command { Player = 1, Type = CommandType.CallPet, Def = tako, Pos = S.CellCenter(62, 60) }]);   // in the sight of the friend
        Assert.Equal([0, 0, 0], s.Players.Select(p => p.Calls[tako]));
        Assert.Equal(5, s.Entities.Count(e => e.Alive && e.Def.Id == "ancient_arm" && e.Owner == 1));
    }

    // ---- With everything else ----

    [Theory]
    [InlineData(AiLevel.Normal, true)]
    [InlineData(AiLevel.Easy, false)]
    public void Computer_players_go_for_pets_but_not_the_easy_ones(AiLevel level, bool hunts)
    {
        S s = PetGame(1);
        SimpleAi[] ai = [new(0, level), new(1, level)];
        var orders = new List<Command>();
        int gifts = 0;
        for (int i = 0; i < 9 * 60 * S.TicksPerSecond && s.Winner == -1; i++)
        {
            orders.Clear();
            foreach (SimpleAi a in ai) a.Think(s, orders);
            s.Step(orders);
            gifts += s.Events.Count(e => e.Type == SimEventType.GiftTaken);
        }
        Assert.InRange(gifts, hunts ? 2 : 0, hunts ? 20 : 0);
    }

    [Fact]
    public void A_computer_player_calls_the_tentacles_on_a_crowd()
    {
        var s = new S(Data, MapData.Of(MapKind.Duet), [1, 0], 1);
        s.Reward(0, Kind("takodachi"));
        s.SpawnNear(Def("otomo_marine"), 0, S.CellCenter(64, 62));
        for (int i = 0; i < 10; i++) s.SpawnNear(Def("pebble"), 1, S.CellCenter(66 + i % 4, 64 + i / 4));
        var ai = new SimpleAi(0);
        var orders = new List<Command>();
        for (int i = 0; i < 60 && s.Players[0].Calls[Kind("takodachi")] > 0; i++) { orders.Clear(); ai.Think(s, orders); s.Step(orders); }
        Assert.Equal(5, s.Entities.Count(e => e.Alive && e.Def.Id == "ancient_arm"));
    }

    [Fact]
    public void A_match_with_pets_goes_on_the_same_after_loading()
    {
        var start = new MatchStart(MapKind.Duet, 9, [0, 1], null, [2, 2], true);
        var match = new Match(Data, start);
        for (int i = 0; i < Pets.GiantFirst + 200; i++) match.Tick(None);
        Assert.Contains(match.Sim.Camps, c => c.Side < 0);
        match.Sim.Reward(0, Kind("bloop")); match.Sim.Reward(1, Kind("takodachi")); match.Sim.Reward(1, Kind("kotori"));
        Match again = Match.Resume(Data, start, MatchFile.Unpack(MatchFile.Pack(match.Save())), match.Log.Copy(), false);
        Assert.Equal(match.Sim.Hash(), again.Sim.Hash());
        for (int i = 0; i < 3000 && match.Sim.Winner == -1; i++)
        {
            match.Tick(None); again.Tick(None);
            if (i % 50 == 0) Assert.True(match.Sim.Hash() == again.Sim.Hash(), $"tick {i}");
        }
    }
}
