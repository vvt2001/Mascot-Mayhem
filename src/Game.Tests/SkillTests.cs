using System;
using System.Collections.Generic;
using System.Linq;
using Game.Sim;
using Xunit;
using S = Game.Sim.Sim;

/// <summary>The four skills of each giant: when they come, what they do, and what helps against them.</summary>
public partial class SimTests
{
    private static SkillDef SkillDefOf(string pet, string id) => Pets.Kinds[Kind(pet)].Skills.Single(k => k.Id == id);

    /// <summary>A giant in the middle that is angry with player 0 and does nothing by itself.</summary>
    private static (S, Entity) Arena(string pet)
    {
        S s = PetField();
        Entity p = Pet(s, pet);
        (p.Grudge, p.Anger, p.Cooldown, p.SkillNext) = (s.Players[0].Allies, 1_000_000, 1_000_000, 1_000_000);
        return (s, p);
    }

    /// <summary>Stands still and does not strike.</summary>
    private static Entity Dummy(S s, string id, int player, int x, int y, int health = 0)
    {
        Entity e = At(s, id, player, x, y);
        (e.Cooldown, e.Order) = (1_000_000, new Order { Type = OrderType.Hold });
        if (health > 0) e.Hp = Fix.FromInt(health);
        return e;
    }

    private static SkillDef Use(S s, Entity pet, string id)
    {
        int kind = s.KindOf(pet), index = Array.FindIndex(Pets.Kinds[kind].Skills, k => k.Id == id);
        Assert.True(s.Announce(pet, kind, index), id);
        pet.SkillNext = 1_000_000;
        return Pets.Kinds[kind].Skills[index];
    }

    private static List<SimEvent> Pass(S s, int ticks)
    {
        var all = new List<SimEvent>();
        for (int i = 0; i < ticks; i++) { s.Step(None); all.AddRange(s.Events); }
        return all;
    }

    /// <summary>Damage so far. Those of Advent heal a little by themselves meanwhile.</summary>
    private static double Lost(Entity e, int from) => from - Num(e.Hp);
    private static bool Unhurt(Entity e, int from) => Num(e.Hp) >= from;
    private static object[] SharedOf(S s) => [s.Data, s.Map, .. s.Data.Entities, .. s.Data.Upgrades, .. s.Data.Abilities, .. s.Data.Factions];

    [Fact]
    public void Every_giant_has_four_skills_of_its_own_and_keeps_one_for_the_end()
    {
        Assert.All(Pets.Kinds, p => Assert.Equal(p.Giant ? 4 : 0, p.Skills.Length));
        SkillDef[] all = [.. Pets.Kinds.SelectMany(p => p.Skills)];
        Assert.Equal(20, all.Select(k => k.Kind).Distinct().Count());
        Assert.Equal(20, all.Select(k => k.Name).Distinct().Count());
        Assert.All(Pets.Kinds.Where(p => p.Giant), p => Assert.True(p.Skills[3].Last && p.Skills.Count(k => k.Last) == 1));
        // Nobody is hit without a second to react
        Assert.All(all.Where(k => k.Damage > Fix.Zero && k.Kind is not (SkillKind.Bone or SkillKind.Dig)), k => Assert.InRange(k.Warn, 24, 48));
        Assert.All(all, k => Assert.True(k.Tip.Length > 10 && k.Counter.Length > 5));
        Assert.Equal((216, 40), (Pets.SkillEvery, Pets.LastAt));
    }

    [Fact]
    public void A_skill_comes_every_nine_seconds_and_never_the_same_twice_in_a_row()
    {
        foreach (string id in new[] { "bloop", "bubba", "kotori", "takodachi" })
        {
            (S s, Entity pet) = Arena(id);
            pet.SkillNext = Pets.SkillFirst;
            Entity[] all = [.. Enumerable.Range(0, 6).Select(i => Dummy(s, "novelknight", 0, 57 + i, 64, 30000))];
            FixVec2[] places = [.. all.Select(e => e.Pos)];
            var times = new List<(int At, int Skill)>();
            for (int t = 0; t < 9 * 216; t++) 
            {
                s.Step(None);
                foreach (SimEvent e in s.Events.Where(e => e.Type == SimEventType.SkillNear)) times.Add((t, e.Target));
                pet.Hp = pet.Def.MaxHp;
                for (int i = 0; i < all.Length; i++) all[i].Pos = places[i];   // whatever pushes them
            }
            Assert.InRange(times.Count, 8, 9);
            Assert.InRange(times[0].At, 90, 100);
            for (int i = 1; i < times.Count; i++) { Assert.Equal(216, times[i].At - times[i - 1].At); Assert.NotEqual(times[i - 1].Skill, times[i].Skill); }
            Assert.Equal([0, 1, 2], times.Select(t => t.Skill).Distinct().Order());
        }
    }

    [Fact]
    public void The_last_skill_comes_once_below_forty_percent()
    {
        foreach (string id in new[] { "bloop", "bubba", "takodachi", "death_sensei" })
        {
            (S s, Entity pet) = Arena(id);
            Dummy(s, "novelknight", 0, 63, 60, 30000);
            Assert.DoesNotContain(Pass(s, 50), e => e.Type == SimEventType.SkillNear);
            pet.Hp = pet.Def.MaxHp * Fix.FromMilli(390);
            Assert.Equal(3, Assert.Single(Pass(s, 5), e => e.Type == SimEventType.SkillNear).Target);
            pet.SkillNext = 1_000_000;
            Assert.DoesNotContain(Pass(s, 600), e => e.Type == SimEventType.SkillNear);
        }
    }

    [Fact]
    public void Skills_spare_whoever_did_not_touch_the_giant()
    {
        foreach (PetDef p in Pets.Kinds.Where(p => p.Giant))
            foreach (SkillDef k in p.Skills.Where(k => k.Kind is not (SkillKind.Bone or SkillKind.Egg or SkillKind.Souls)))
            {
                (S s, Entity pet) = Arena(p.Id);
                Dummy(s, "novelknight", 0, 63, 60, 3000);
                Entity[] others = [.. Enumerable.Range(0, 8).Select(i => Dummy(s, "novelknight", 1, 58 + i % 4 * 2, 57 + i / 4 * 6))];
                for (int i = 0; i < 8; i++) others[i].Owner = 1;
                Use(s, pet, k.Id);
                // The two sides do not fight here, they only stand and watch
                for (int t = 0; t < 300; t++) { s.Step(None); foreach (Entity e in others) { e.Cooldown = 1_000_000; Assert.True(e.Alive && e.Hp == e.Def.MaxHp && e.Held == 0 && e.Shoved == 0 && e.Stun == 0, k.Id); } }
            }
    }

    [Fact]
    public void Tidal_Wave_hits_its_lane_and_carries_units_back()
    {
        (S s, Entity pet) = Arena("bloop");
        Entity near = Dummy(s, "novelknight", 0, 63, 60, 500), beside = Dummy(s, "novelknight", 0, 64, 63, 500), beyond = Dummy(s, "novelknight", 0, 70, 60, 500);
        FixVec2 at = near.Pos;
        pet.Target = near.Id;
        SkillDef k = Use(s, pet, "wave");
        Pass(s, k.Warn - 2);
        Assert.True(Unhurt(near, 500));
        Pass(s, k.Lasts + 16);
        Assert.InRange(Lost(near, 500), 20, 25);
        Assert.InRange(Num(near.Pos.X - at.X), 2.6, 3.4);
        Assert.True(Unhurt(beside, 500) && Unhurt(beyond, 500));
        Assert.Empty(s.Omens);
    }

    [Fact]
    public void Bubble_Trap_locks_three_up_until_somebody_shoots_the_bubble()
    {
        (S s, Entity pet) = Arena("bloop");
        Entity[] all = [.. Enumerable.Range(0, 5).Select(i => Dummy(s, "novelknight", 0, 57 + 2 * i, 64, 300))];
        SkillDef k = Use(s, pet, "bubbles");
        Assert.Equal(3, s.Omens.Count);
        Pass(s, k.Warn + 1);
        Entity[] inside = [.. all.Where(e => e.Held != 0)];
        Assert.Equal(3, inside.Length);
        Assert.All(inside, e => Assert.True(e.Stasis > 0 && s.Get(e.Held)!.Def.Id == "pet_bubble"));
        Assert.All(inside, e => Assert.False(S.CanHit(Dummy(s, "novelknight", 1, 80, 80), e)));
        Entity bubble = s.Get(inside[0].Held)!, sniper = At(s, "rosarian", 0, 60, 68);
        Run(s, 3);
        s.Step([Attack(bubble, sniper)]);
        Until(s, () => !bubble.Alive, 70);
        Run(s, 2);
        Assert.Equal((0, 0), (inside[0].Held, inside[0].Stasis));
        Pass(s, 72);
        Assert.All(all, e => Assert.True(e.Held == 0 && e.Stasis == 0));
        Assert.DoesNotContain(s.Entities, e => e.Alive && e.Def.Id == "pet_bubble");
    }

    [Fact]
    public void Leaving_the_circles_in_time_saves_from_bubbles_and_arms()
    {
        foreach ((string pet, string skill) in new[] { ("bloop", "bubbles"), ("takodachi", "arms") })
        {
            (S s, Entity p) = Arena(pet);
            Entity e = Dummy(s, "novelknight", 0, 60, 64, 300);
            SkillDef k = Use(s, p, skill);
            s.Step([Walk(e, 60, 72)]);
            Pass(s, k.Warn + 3);
            Assert.Equal(0, e.Held);
            Assert.True(Unhurt(e, 300));
        }
    }

    [Fact]
    public void Whirlpool_pulls_walkers_to_its_middle_and_bursts()
    {
        (S s, Entity pet) = Arena("bloop");
        Entity[] all = [.. Enumerable.Range(0, 4).Select(i => Dummy(s, "novelknight", 0, 60 + i % 2 * 3, 65 + i / 2 * 3, 300))];
        Entity flyer = Dummy(s, "jailbird", 0, 61, 66), runner = Dummy(s, "novelknight", 0, 62, 67, 300);
        SkillDef k = Use(s, pet, "whirlpool");
        FixVec2 middle = s.Omens[0].At;
        double before = all.Average(e => Num((e.Pos - middle).Length));
        Pass(s, k.Warn + 2);
        s.Step([Walk(runner, 62, 80)]);
        FixVec2 sky = flyer.Pos;
        Pass(s, k.Lasts / 2);
        Assert.True(all.Average(e => Num((e.Pos - middle).Length)) < before - 0.4);
        Assert.True((flyer.Pos - sky).Length < Fix.One);
        List<SimEvent> news = Pass(s, k.Lasts / 2 + 2);
        Assert.Single(news, e => e.Type == SimEventType.SkillOver);
        Assert.All(all, e => Assert.InRange(Lost(e, 300), 25, 30));
        Assert.True(Unhurt(runner, 300) && flyer.Hp == flyer.Def.MaxHp);
    }

    [Fact]
    public void Pop_hurts_around_it_and_leaves_Bloop_tender()
    {
        (S s, Entity pet) = Arena("bloop");
        Entity near = Dummy(s, "novelknight", 0, 63, 60, 300), far = Dummy(s, "novelknight", 0, 66, 60, 300), gun = Dummy(s, "rosarian", 0, 65, 64);
        double Shot()
        {
            Fix before = pet.Hp;
            gun.Cooldown = 0;
            for (int i = 0; i < 60 && pet.Hp >= before; i++) s.Step(i == 0 ? [Attack(pet, gun)] : None);
            Assert.True(pet.Hp < before);
            pet.Anger = 1_000_000;   // a blow sets it to the usual five seconds
            gun.Order = new Order { Type = OrderType.Hold };
            gun.Cooldown = 1_000_000;
            return Num(before - pet.Hp);
        }
        double plain = Shot();
        SkillDef k = Use(s, pet, "pop");
        Pass(s, k.Warn + 2);
        Assert.InRange(Lost(near, 300), 25, 30);
        Assert.True(Unhurt(far, 300));
        Assert.True(pet.Bare > 0);
        Assert.InRange(Shot() / plain, 1.28, 1.32);
        Pass(s, k.Lasts);
        Assert.Equal(0, pet.Bare);
        Assert.InRange(Shot() / plain, 0.99, 1.01);
    }

    [Fact]
    public void Fetch_runs_a_lane_and_comes_back()
    {
        (S s, Entity pet) = Arena("bubba");
        Entity hit = Dummy(s, "novelknight", 0, 64, 60, 300), beside = Dummy(s, "novelknight", 0, 64, 63, 300);
        FixVec2 home = pet.Pos;
        pet.Target = hit.Id;
        SkillDef k = Use(s, pet, "fetch");
        Pass(s, k.Warn + k.Lasts);
        Assert.InRange(Num(pet.Pos.X - home.X), 7, 8.1);
        Assert.InRange(Lost(hit, 300), 15, 20);
        Assert.InRange(hit.Stun, 1, 24);
        Assert.True(Unhurt(beside, 300) && beside.Stun == 0);
        Pass(s, k.Lasts + 2);
        Assert.True((pet.Pos - home).Length < Fix.One);
        Assert.Equal(0, pet.Skill);
        Pass(s, 24);
        Assert.Equal(0, hit.Stun);
        Assert.InRange(Lost(hit, 300), 15, 20);   // once, not again on the way back
    }

    [Fact]
    public void Big_Bark_drives_away_whoever_stands_in_front()
    {
        (S s, Entity pet) = Arena("bubba");
        Entity front = Dummy(s, "novelknight", 0, 63, 60), behind = Dummy(s, "novelknight", 0, 56, 60);
        FixVec2 at = front.Pos, back = behind.Pos;
        pet.Target = front.Id;
        SkillDef k = Use(s, pet, "bark");
        Pass(s, k.Warn + 2);
        Assert.True(front.Afraid && front.Shoved > 0);
        Pass(s, k.Lasts);
        Assert.False(front.Afraid);
        Assert.InRange(Num(front.Pos.X - at.X), 3, 8);
        Assert.Equal(back, behind.Pos);
        Assert.Equal(front.Def.MaxHp, front.Hp);
    }

    [Fact]
    public void Dig_comes_up_in_the_crowd_and_nothing_reaches_it_below()
    {
        (S s, Entity pet) = Arena("bubba");
        Entity[] crowd = [.. Enumerable.Range(0, 5).Select(i => Dummy(s, "novelknight", 0, 63 + i % 3, 64 + i / 3, 300))];
        Entity alone = Dummy(s, "novelknight", 0, 55, 58, 300);
        SkillDef k = Use(s, pet, "dig");
        Pass(s, k.Warn + 5);
        Assert.True(pet.Stasis > 0);
        Assert.False(S.CanHit(alone, pet));
        Pass(s, k.Lasts - 5);
        Assert.Equal(0, pet.Stasis);
        Assert.True((pet.Pos - crowd[0].Pos).Length < Fix.FromInt(3));
        Assert.True((pet.Pos - pet.Way).Length <= Pets.Leash);
        Assert.All(crowd, e => Assert.InRange(Lost(e, 300), 25, 30));
        Assert.True(Unhurt(alone, 300));
        // And whoever walks away while the dust is coming is safe
        (S s2, Entity p2) = Arena("bubba");
        Entity runner = Dummy(s2, "novelknight", 0, 63, 63, 300);
        Use(s2, p2, "dig");
        Until(s2, () => s2.Omens.Count > 0, 100);
        s2.Step([Walk(runner, 63, 75)]);
        Pass(s2, 30);
        Assert.True(Unhurt(runner, 300));
    }

    [Fact]
    public void Good_Boy_heals_unless_enough_damage_makes_it_drop_the_bone()
    {
        foreach (bool stopped in new[] { false, true })
        {
            (S s, Entity pet) = Arena("bubba");
            Dummy(s, "novelknight", 0, 63, 60, 300);
            pet.Hp = Fix.FromInt(1500);
            pet.LastDone = true;
            SkillDef k = Use(s, pet, "bone");
            Pass(s, k.Warn + 10);
            if (stopped) pet.Hp -= Fix.FromInt(300);
            List<SimEvent> news = Pass(s, k.Lasts);
            Assert.Equal(stopped ? 1200 : 2000, Num(pet.Hp));
            Assert.Equal(stopped ? 1 : 0, news.Count(e => e.Type == SimEventType.SkillOver));
            Assert.Equal(0, pet.Skill);
        }
    }

    [Fact]
    public void Reapers_Sweep_hits_the_half_in_front()
    {
        (S s, Entity pet) = Arena("death_sensei");
        Entity front = Dummy(s, "novelknight", 0, 63, 60, 300), side = Dummy(s, "novelknight", 0, 61, 64, 300), behind = Dummy(s, "novelknight", 0, 57, 60, 300), far = Dummy(s, "novelknight", 0, 67, 60, 300);
        pet.Target = front.Id;
        SkillDef k = Use(s, pet, "sweep");
        Pass(s, k.Warn + 1);
        Assert.All(new[] { front, side }, e => Assert.InRange(Lost(e, 300), 20, 25));
        Assert.All(new[] { behind, far }, e => Assert.True(Unhurt(e, 300)));
    }

    [Fact]
    public void Deadline_takes_forty_percent_from_the_dearest_who_stay()
    {
        (S s, Entity pet) = Arena("death_sensei");
        Entity[] cheap = [.. Enumerable.Range(0, 4).Select(i => Dummy(s, "novelite", 0, 57 + i, 63))];
        Entity[] dear = [.. Enumerable.Range(0, 3).Select(i => Dummy(s, "novelknight", 0, 62 + i, 61, 200))];
        SkillDef k = Use(s, pet, "deadline");
        Assert.Equal(dear.Select(e => e.Id).Order(), s.Omens.Select(o => o.Target).Order());
        s.Step([Walk(dear[2], 75, 61)]);
        Pass(s, k.Lasts + 1);
        Assert.All(dear.Take(2), e => Assert.InRange(Num(e.Hp), 119, 123));
        Assert.True(Unhurt(dear[2], 200));
        Assert.All(cheap, e => Assert.Equal(e.Def.MaxHp, e.Hp));
        Assert.True(k.Warn < k.Lasts);
    }

    [Fact]
    public void Lost_Souls_are_as_many_as_fell_and_fade()
    {
        (S s, Entity pet) = Arena("death_sensei");
        Entity witness = Dummy(s, "novelknight", 0, 63, 60, 3000);
        Assert.False(s.Announce(pet, s.KindOf(pet), 2));   // nobody has fallen yet
        for (int i = 0; i < 9; i++) { Entity e = Dummy(s, "novelite", 0, 56 + i, 64); e.Plague = 0; e.Hp = Fix.Zero; e.Stim = 0; if (i > 6) s.Get(e.Id)!.Hp = Fix.One; }
        // Those with no health left go down with the next blow
        SkillDef sweep = Use(s, pet, "exam");
        Pass(s, sweep.Warn + 5);
        Assert.InRange(s.Graves.Count, 1, 6);
        int graves = s.Graves.Count;
        SkillDef k = Use(s, pet, "souls");
        Pass(s, k.Warn + 2);
        Entity[] ghosts = [.. s.Entities.Where(e => e.Alive && e.Def.Id == "pet_ghost")];
        Assert.Equal(graves, ghosts.Length);
        Assert.Empty(s.Graves);
        double before = Num(witness.Hp);
        Pass(s, 120);
        Assert.True(Num(witness.Hp) < before);
        Pass(s, k.Lasts - 120);
        Assert.DoesNotContain(s.Entities, e => e.Alive && e.Def.Id == "pet_ghost");
    }

    [Fact]
    public void Final_Exam_spares_the_bright_circles()
    {
        (S s, Entity pet) = Arena("death_sensei");
        Entity lost = Dummy(s, "novelknight", 0, 62, 62, 300), far = Dummy(s, "novelknight", 0, 68, 60, 300);
        SkillDef k = Use(s, pet, "exam");
        Omen[] bright = [.. s.Omens.Where(o => o.Safe)];
        Assert.Equal(2, bright.Length);
        Entity good = Dummy(s, "novelknight", 0, 60, 60, 300);
        good.Pos = good.PrevPos = bright[0].At;
        lost.Pos = lost.PrevPos = pet.Pos + (bright[0].At - pet.Pos) * Fix.FromMilli(-400);
        Pass(s, k.Warn + 2);
        Assert.InRange(Lost(lost, 300), 35, 40);
        Assert.True(Unhurt(good, 300) && Unhurt(far, 300));
    }

    [Fact]
    public void Fire_Breath_sets_the_ground_in_front_on_fire()
    {
        (S s, Entity pet) = Arena("kotori");
        Entity front = Dummy(s, "novelknight", 0, 64, 60, 300), behind = Dummy(s, "novelknight", 0, 56, 60, 300);
        pet.Target = front.Id;
        SkillDef k = Use(s, pet, "breath");
        Pass(s, k.Warn + 48);
        Assert.InRange(Lost(front, 300), 10, 13);
        Pass(s, 60);
        Assert.InRange(Lost(front, 300), 21, 25);
        Assert.True(Unhurt(behind, 300));
        Assert.Empty(s.Omens);
    }

    [Fact]
    public void Feather_Rain_brings_six_feathers()
    {
        (S s, Entity pet) = Arena("kotori");
        Entity[] all = [.. Enumerable.Range(0, 3).Select(i => Dummy(s, "novelknight", 0, 57 + 4 * i, 65, 300))];
        SkillDef k = Use(s, pet, "feathers");
        Assert.Equal(6, s.Omens.Count);
        Assert.Equal(6, Pass(s, k.Warn + 30).Count(e => e.Type == SimEventType.SkillHit));
        Assert.All(all, e => Assert.InRange(Lost(e, 300), 15, 80));
    }

    [Fact]
    public void Updraft_takes_it_out_of_reach_of_swords()
    {
        (S s, Entity pet) = Arena("kotori");
        Entity sword = Dummy(s, "novelite", 0, 62, 60), gun = Dummy(s, "otomo_marine", 0, 60, 64);
        FixVec2 at = sword.Pos;
        SkillDef k = Use(s, pet, "updraft");
        Assert.True(S.CanHit(sword, pet));
        Pass(s, k.Warn + 14);
        Assert.InRange(Num((sword.Pos - at).Length), 1.5, 2.5);
        Assert.True(pet.Def.Flying);
        Assert.Equal((false, true), (S.CanHit(sword, pet), S.CanHit(gun, pet)));
        Assert.Equal(Kind("kotori"), s.KindOf(pet));
        Pass(s, k.Lasts);
        Assert.Equal("pet_kotori", pet.Def.Id);
    }

    [Fact]
    public void Kotori_leaves_an_egg_that_has_to_be_broken_in_time()
    {
        foreach (bool broken in new[] { false, true })
        {
            (S s, Entity pet) = Arena("kotori");
            Entity hero = At(s, "novelknight", 0, 62, 60);
            hero.Hp = Fix.FromInt(100000);
            pet.Hp = Fix.One;
            Run(s, 3);
            Until(s, () => pet.Def.Id == "pet_egg", 100, Attack(pet, hero));
            Assert.Equal((600.0, true), (Num(pet.Hp), pet.Alive));
            Assert.Empty(s.Boxes);
            if (broken)
            {
                pet.Hp = Fix.One;
                Until(s, () => !pet.Alive, 100);
                Assert.Equal(Kind("kotori"), Assert.Single(s.Boxes).Kind);
                continue;
            }
            hero.Cooldown = 1_000_000;
            hero.Order = new Order { Type = OrderType.Hold };
            Until(s, () => pet.Def.Id == "pet_kotori", 195);
            Assert.InRange(Num(pet.Hp), 1200, 1250);
            // The second time it is over
            pet.Hp = Fix.One;
            hero.Cooldown = 0;
            Until(s, () => !pet.Alive, 200, Attack(pet, hero));
            Assert.Single(s.Boxes);
        }
    }

    [Fact]
    public void Grasping_Arms_hold_and_squeeze_until_they_are_cut_down()
    {
        (S s, Entity pet) = Arena("takodachi");
        Entity[] all = [.. Enumerable.Range(0, 3).Select(i => Dummy(s, "novelknight", 0, 57 + 3 * i, 64, 300))];
        SkillDef k = Use(s, pet, "arms");
        Pass(s, k.Warn + 1);
        Assert.All(all, e => Assert.True(e.Held != 0 && e.Stun > 0 && e.Stasis == 0));
        FixVec2 at = all[1].Pos;
        s.Step([Walk(all[1], 58, 75)]);
        s.Get(all[0].Held)!.Hp = Fix.Zero;
        Pass(s, 20);
        Assert.Equal(at, all[1].Pos);
        List<SimEvent> _ = Pass(s, k.Lasts - 18);
        Assert.All(all, e => Assert.Equal((0, 0), (e.Held, e.Stun)));
        Assert.InRange(Lost(all[2], 300), 7, 11);
        Assert.DoesNotContain(s.Entities, e => e.Alive && e.Def.Id == "pet_arm");
    }

    [Fact]
    public void Nobody_shoots_far_out_of_the_ink()
    {
        (S s, Entity pet) = Arena("takodachi");
        Entity gun = Dummy(s, "rosarian", 0, 60, 65), sword = Dummy(s, "novelite", 0, 61, 65), other = Dummy(s, "rosarian", 1, 60, 66);
        Fix far = s.RangeOf(gun, gun.Def.Weapon!), close = s.RangeOf(sword, sword.Def.Weapon!);
        SkillDef k = Use(s, pet, "ink");
        Pass(s, k.Warn + 2);
        Assert.Equal((Fix.FromInt(2), close, far), (s.RangeOf(gun, gun.Def.Weapon!), s.RangeOf(sword, sword.Def.Weapon!), s.RangeOf(other, other.Def.Weapon!)));
        Pass(s, k.Lasts);
        Assert.Equal(far, s.RangeOf(gun, gun.Def.Weapon!));
    }

    [Fact]
    public void Ring_of_Arms_keeps_walkers_in_until_one_arm_is_gone()
    {
        (S s, Entity pet) = Arena("takodachi");
        Entity walker = Dummy(s, "novelknight", 0, 63, 60, 3000), flyer = Dummy(s, "jailbird", 0, 63, 62);
        SkillDef k = Use(s, pet, "ring");
        Pass(s, k.Warn + 1);
        Assert.Equal(12, s.Entities.Count(e => e.Alive && e.Def.Id == "pet_arm"));
        s.Step([Walk(walker, 80, 60), Walk(flyer, 80, 62)]);
        Pass(s, 60);
        Assert.InRange(Num((walker.Pos - pet.Way).Length), 3.5, 4.8);
        Assert.True((flyer.Pos - pet.Way).Length > Fix.FromInt(5));
        Entity arm = s.Entities.First(e => e.Alive && e.Def.Id == "pet_arm"), axe = At(s, "novelknight", 0, (int)Num(arm.Pos.X), (int)Num(arm.Pos.Y) - 2);
        arm.Hp = Fix.One;
        Until(s, () => !arm.Alive, 60, Attack(arm, axe));
        Pass(s, 2);
        Assert.DoesNotContain(s.Entities, e => e.Alive && e.Def.Id == "pet_arm");
        Assert.Empty(s.Omens);
        s.Step([Walk(walker, 80, 60)]);
        Pass(s, 48);
        Assert.True((walker.Pos - pet.Way).Length > Fix.FromInt(6));
    }

    [Fact]
    public void Ancient_Call_is_over_when_all_four_arms_are_down()
    {
        foreach (bool cut in new[] { false, true })
        {
            (S s, Entity pet) = Arena("takodachi");
            Entity hero = Dummy(s, "novelknight", 0, 63, 60, 30000);
            SkillDef k = Use(s, pet, "call");
            Pass(s, k.Warn + 3);
            Entity[] arms = [.. s.Entities.Where(e => e.Alive && e.Def.Id == "pet_big_arm")];
            Assert.Equal(4, arms.Length);
            Assert.True(pet.Stasis > 0 && !S.CanHit(hero, pet));
            Pass(s, 60);
            Assert.True(Num(hero.Hp) < 30000);
            if (cut)
                foreach (Entity arm in arms) { arm.Hp = Fix.One; hero.Cooldown = 0; hero.Pos = hero.PrevPos = arm.Pos + new FixVec2(Fix.One, Fix.Zero); Until(s, () => !arm.Alive, 60, Attack(arm, hero)); }
            else Pass(s, k.Lasts - 60);
            Pass(s, 2);
            Assert.Equal((0, cut), (pet.Stasis, pet.Stun > 0));
            Assert.DoesNotContain(s.Entities, e => e.Alive && e.Def.Id == "pet_big_arm");
            Pass(s, k.Stun);
            Assert.Equal((0, 0), (pet.Stun, pet.Skill));
        }
    }

    [Fact]
    public void Everything_is_gone_when_the_giant_is_beaten_or_goes_home()
    {
        foreach (bool beaten in new[] { false, true })
        {
            (S s, Entity pet) = Arena("takodachi");
            Dummy(s, "novelknight", 0, 63, 60, 30000);
            Dummy(s, "novelknight", 0, 57, 63, 3000);
            Use(s, pet, "arms");
            Pass(s, 30);
            Use(s, pet, "ring");
            Pass(s, 35);
            Assert.True(s.Entities.Count(e => e.Alive && e.Mother == pet.Id) >= 12);
            if (beaten) { pet.Hp = Fix.One; Until(s, () => !pet.Alive, 80, Attack(pet, At(s, "novelknight", 0, 60, 63))); }
            else { pet.Skill = 0; pet.Anger = 1; Pass(s, 3); Assert.Equal((0, 0), (pet.Anger, pet.Grudge)); }
            Pass(s, 1);
            Assert.DoesNotContain(s.Entities, e => e.Alive && (e.Mother == pet.Id || e.Held != 0 || e.Stun > 0));
            Assert.Empty(s.Omens);
        }
    }

    [Fact]
    public void A_fight_with_skills_is_the_same_after_loading_and_on_every_machine()
    {
        foreach (string id in new[] { "bloop", "bubba", "kotori", "takodachi", "death_sensei" })
        {
            S Make()
            {
                S s = PetField();
                Entity pet = Pet(s, id);
                                Entity[] army = [.. Enumerable.Range(0, 24).Select(i => At(s, i % 3 == 0 ? "novelknight" : i % 3 == 1 ? "otomo_marine" : "novelite", 0, 50 + i % 6, 56 + i / 6 * 2))];
                s.Step(None);
                s.Step([.. army.Select(e => Attack(pet, e))]);
                return s;
            }
            S a = Make(), b = Make();
            int skills = 0;
            for (int t = 0; t < 1800; t++)
            {
                a.Step(None); b.Step(None);
                skills += a.Events.Count(e => e.Type == SimEventType.SkillNear);
                Assert.Equal(a.Hash(), b.Hash());
                if (t % 211 == 210) b = Snapshot.Read<S>(Snapshot.Write(b, SharedOf(b)), SharedOf(b));
            }
            Assert.True(skills >= 2, $"{id}: {skills}");
        }
    }
}
