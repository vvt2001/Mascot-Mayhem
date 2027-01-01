using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Sim;
using Godot;
using GameSim = Game.Sim.Sim;

namespace HoloRts;

public sealed partial class SelfTest
{
    /// <summary>Everything about pets that a player sees and clicks. The rules have their own tests in src/Game.Tests/PetTests.cs.</summary>
    private async Task Pets()
    {
        foreach (string old in System.IO.Directory.GetFiles(Archive.Folder(false))) System.IO.File.Delete(old);   // user://selftest-pets
        main.GetWindow().Size = new Vector2I(1600, 900);
        main.Control.EdgeScroll = false;
        main.Match.Computers = [];
        await Frames(5);
        main.Running = false;
        PetRules rules = main.Data.Pets;
        EntityDef marine = main.Data.Entities.First(d => d.Id == "otomo_marine");
        Vector3 home = main.World.At(Mine(e => e.Def.IsHq)[0].Pos);

        // The board and the list
        Check(main.Hud.PetWords is ["3:00", "7:00"], $"the board counts down to the first pets ({string.Join(" ", main.Hud.PetWords)})");
        await Press(Key.F1);
        Check(main.Hud.PetListShown, "F1 opens the list of pets");
        int[] before = [.. main.Control.Selection];
        await Click(main.Hud.PetTabAt + new Vector2(60, 200));
        Check(main.Control.Selection.SequenceEqual(before) && main.Hud.PetListShown, "a click on the list does not reach the map");
        await Click(main.Hud.PetTabAt);
        Check(!main.Hud.PetListShown, "a click on the button closes it");

        // The list and the pictures of the groups share the left side
        Choose([.. Mine(e => e.Def.IsWorker)]);
        await Press(Key.Key1, ctrl: true);
        foreach ((Vector2I size, bool both) in new[] { (new Vector2I(1280, 720), false), (new Vector2I(1600, 900), true) })
        {
            main.GetWindow().Size = size;
            await Frames(3);
            Check(main.Hud.GroupAt(1) != null, $"a group has its picture in a window of {size.X}");
            await Press(Key.F1);
            await Frames(2);
            Check(main.Hud.PetListShown && main.Hud.GroupAt(1) != null == both, both ? "and next to the list of pets as well" : "but not while the list of pets needs the place");
            main.Control.Selection.Clear();
            await Press(Key.Key1);
            Check(main.Control.Selection.Count > 0, "its key works with the list open");
            await Press(Key.F1);
        }
        main.Control.Selection.Clear();

        // A small one near the base
        Tick(rules.First + 1);
        await Frames(2);
        Camp camp = main.Sim.Camps.First(c => c.Side == main.Sim.Players[0].Start);
        Entity pet = main.Sim.Get(camp.Pet)!;
        Check(main.Hud.PetWords[0] == "here" && main.Hud.Message.Contains("asleep near your base") && main.Hud.Ready.Any(n => (n.At - pet.Pos).LengthSquared < Fix.One), $"the pet next to the base is announced ({main.Hud.Message})");
        await Click(main.Hud.PetTabAt + new Vector2(-20, 60));
        Check(main.World.OnScreen(pet.Pos), "a click on its picture looks at it");
        await Click(Screen(main.World.Center(pet)));
        Check(main.Control.Selection.Count == 0 || main.Sim.IsVisible(0, pet), "it cannot be selected in the dark");
        Entity[] squad = [.. Enumerable.Range(0, 8).Select(i => main.Sim.SpawnNear(marine, 0, pet.Pos + new FixVec2(Fix.FromInt(4), Fix.FromInt(i - 4))))];
        Tick(30);
        await Frames(3);
        await Click(Screen(main.World.Center(pet)));
        Check(main.Control.Selection.SequenceEqual([pet.Id]), "a click selects the pet");
        Check(pet.Hp == pet.Def.MaxHp && squad.All(e => e.Target == 0), "nobody attacks it without an order");
        Choose(squad);
        await Press(Key.A);
        await Click(Screen(main.World.Center(pet)));
        Tick(1);
        Check(squad.All(e => e.Order.Type == OrderType.Attack && e.Order.Target == pet.Id), "A and a click on it is an order to attack it");
        await Press(Key.S);
        await Click(Screen(main.World.Center(pet)), MouseButton.Right);
        Tick(1);
        Check(squad.All(e => e.Order.Type == OrderType.Attack) && main.Control.Marked == pet.Id && main.Control.MarkOn(pet) is null or { R: > 0.9f }, "and so is a right click");
        bool woke = false;
        for (int i = 0; i < 1500 && pet.Alive; i++) { Tick(1); woke |= pet.Anger > 0 && pet.Windup > 0; if (i % 20 == 0) await Frames(1); }
        Check(!pet.Alive && woke && main.Sim.Boxes.Count == 1, "it fights back, gives up and leaves a box");
        await Frames(2);
        Check(main.Hud.Message.Contains("Pick up its box") && Heard("poof_big"), $"which is announced ({main.Hud.Message})");
        FixVec2 box = main.Sim.Boxes[0].At;
        PetDef small = rules.Kinds[main.Sim.Boxes[0].Kind];
        Choose([.. squad.Where(e => e.Alive)]);
        await Click(Screen(main.World.At(box)), MouseButton.Right);
        for (int i = 0; i < 400 && main.Sim.Boxes.Count > 0; i++) Tick(1);
        await Frames(2);
        Check(main.Sim.Boxes.Count == 0 && main.Hud.Message.Contains(small.Gift) && Heard("cleanse"), $"whoever walks onto the box has the gift ({main.Hud.Message.Replace("\n", ": ")})");
        Check(small.Effect.Lasts == 0 || main.Hud.PetWords.Count == 3, "and it is on the board while it lasts");

        // Every kind of gift, for both sides
        foreach (PetDef p in rules.Kinds) { main.Sim.Reward(0, p.Index); Tick(2); await Frames(1); }
        await Frames(2);
        int shown = rules.Kinds.Count(p => p.Effect.Lasts > 0 || p.Effect.Lasting || p.Effect.Call >= 0);
        Check(main.Hud.PetWords.Count == 2 + shown && main.Hud.PetWords.Contains("always") && main.Hud.PetWords.Contains("ready"), $"all gifts are on the board ({string.Join(" ", main.Hud.PetWords)})");
        foreach (PetDef p in rules.Kinds) main.Sim.Reward(1, p.Index);
        Tick(1);
        await Frames(3);

        // The arms of the Ancient One
        await Press(Key.F2);
        Check(main.Control.Mode == InputMode.CallPet && main.Control.Cards() is [{ Slot: 8 }], "F2 asks for a place");
        await Press(Key.Escape);
        Check(main.Control.Mode == InputMode.Normal, "Escape forgets about it");
        main.Control.Selection.Clear();
        await Press(Key.F2);
        main.World.Focus(home);
        await Frames(2);
        await Click(Screen(home + new Vector3(0, 0, 4.5f)));
        Tick(1);
        Check(main.Control.Mode == InputMode.CallPet && main.Hud.Message == "Too close to a building" && Mine(e => e.Def.Id == "ancient_arm").Length == 0, $"not next to a building ({main.Hud.Message})");
        main.World.Focus(new Vector3(64, 0, 64));
        await Frames(2);
        await Click(Screen(Ground(64, 64)));
        Check(main.Control.Mode == InputMode.CallPet && main.Hud.Message == "The target must be in your sight", $"not in the dark ({main.Hud.Message})");
        FixVec2 there = squad.First(e => e.Alive).Pos;
        main.World.Focus(main.World.At(there));
        await Frames(2);
        await Click(Screen(main.World.At(there)));
        Tick(1);
        await Frames(2);
        Entity[] arms = Mine(e => e.Def.Id == "ancient_arm");
        Check(arms.Length == 5 && main.Control.Mode == InputMode.Normal && Heard("giga") && !main.Sim.HasCall(0, main.Sim.Data.Pets.Kinds.First(p => p.Id == "takodachi").Index), $"but where the own side looks on ({arms.Length} arms)");
        Entity victim = main.Sim.SpawnNear(main.Data.Entities.First(d => d.Id == "novelknight"), 1, there);
        for (int i = 0; i < 60; i++) { Tick(1); await Frames(1); }
        Check(victim.Hp < victim.Def.MaxHp && Heard("tentacle"), "they hit whoever comes near");
        await Drag(new Vector2(200, 230), main.Control.Size - new Vector2(200, 230));
        Check(main.Control.Selection.Count > 0 && !main.Control.Selection.Any(id => arms.Any(a => a.Id == id)), "and a box around the army leaves them alone");
        Tick(480);
        Check(arms.All(a => !a.Alive), "after 20 seconds they are gone");

        // Somebody comes back to life
        main.Sim.Reward(0, rules.Kinds.First(p => p.Effect.Revive).Index);
        main.World.Focus(home);
        await Frames(2);
        FixVec2 alone = GameSim.CellCenter(64, 64);
        Entity hero = main.Sim.SpawnNear(marine, 0, alone);
        for (int i = 0; i < 3; i++) main.Sim.SpawnNear(victim.Def, 1, alone + new FixVec2(Fix.One, Fix.FromInt(i - 1)));
        for (int i = 0; i < 200 && !hero.Revived; i++) { Tick(1); await Frames(1); }
        float far = Mathf.Sqrt((hero.Pos - Mine(e => e.Def.IsHq)[0].Pos).LengthSquared.Raw / 65536f);
        Check(hero.Alive && hero.Revived && far < 9 && Heard("merge"), $"who falls comes back at the main base ({hero.Alive} {hero.Revived} {far:F1})");
        foreach (Entity e in main.Sim.Entities.Where(e => e.Alive && e.Def == victim.Def && e.Owner == 1)) e.Alive = false;   // they would wait for whoever comes for the giant

        // A giant: announced, there, beaten, opened
        for (int i = 0; i < rules.GiantFirst && main.Sim.Coming < 0; i++) Tick(1);
        await Frames(2);
        Check(main.Sim.Coming >= 0 && main.Hud.PetWords[1] is "0:40" or "0:39" && main.Hud.Message.Contains("Giant pet approaching"), $"a giant is announced ({main.Hud.Message}, {main.Hud.PetWords[1]})");
        main.World.Focus(main.World.At(main.Sim.ComingAt));
        for (int i = 0; i < rules.Notice + 1; i++) { Tick(1); if (i % 40 == 0) await Frames(1); }
        await Frames(2);
        Entity giant = main.Sim.Get(main.Sim.Camps.First(c => c.Side < 0).Pet)!;
        Check(main.Hud.PetWords[1] == "here" && main.World.Visible_(giant) == main.Sim.IsVisible(0, giant), "and then it is here");
        Entity[] army = [.. Enumerable.Range(0, 6).Select(i => main.Sim.SpawnNear(marine, 0, giant.Pos + new FixVec2(Fix.FromInt(4), Fix.FromInt(i - 3))))];
        Tick(30);
        Choose(army);
        await Frames(2);
        await Click(Screen(main.World.Center(giant)), MouseButton.Right);
        for (int i = 0; i < 1500 && giant.Alive; i++)
        {
            Tick(1);
            foreach (Entity e in army) if (e.Alive) e.Hp = e.Def.MaxHp;   // its skills would be too much for six
            if (giant.Anger > 0) giant.Hp = Fix.Min(giant.Hp, Fix.FromInt(20));   // asleep it would heal at once
            if (i % 5 == 0) await Frames(1);
        }
        await Frames(2);
        Check(!giant.Alive && main.Hud.PetWords[1] == "box!" && main.Hud.Message.Contains("Stand at its box"), $"a giant can be beaten ({main.Hud.Message})");

        // In the middle of all this: saved and loaded
        await Press(Key.F5);
        ulong hash = main.Sim.Hash();
        main.LoadGame(Archive.Read(Archive.List(false).First(e => e.Info.Kind == "quick").Path));
        main.Match.Computers = [];
        main.Control.EdgeScroll = false;
        main.Running = false;
        await Frames(3);
        Check(main.Sim.Hash() == hash && main.Sim.WithPets && main.Hud.PetWords[1] == "box!", "a loaded match has the same pets, boxes and gifts");
        FixVec2 big = main.Sim.Boxes.First(b => rules.Kinds[b.Kind].Giant).At;
        PetDef gift = rules.Kinds[main.Sim.Boxes.First(b => rules.Kinds[b.Kind].Giant).Kind];
        // Fresh ones: what the giant left of the others may be held or on the run.
        Choose([.. Enumerable.Range(0, 3).Select(i => main.Sim.SpawnNear(marine, 0, big + new FixVec2(Fix.FromInt(4), Fix.FromInt(i - 1))))]);
        main.World.Focus(main.World.At(big));
        await Frames(2);
        await Click(Screen(main.World.At(big)), MouseButton.Right);
        bool opening = false;
        for (int i = 0; i < 400 && main.Sim.Boxes.Any(b => rules.Kinds[b.Kind].Giant); i++) { Tick(1); opening |= main.Sim.Boxes.Any(b => b.Opening > 40); if (i % 10 == 0) await Frames(1); }
        await Frames(2);
        Check(opening && main.Hud.Message.Contains(gift.Gift), $"its box takes a while to open ({main.Hud.Message.Replace("\n", ": ")})");

        // One of each on the map, asleep, awake and beaten
        Entity[] all = [.. rules.Kinds.Select(p => main.Sim.Settle(p.Index, p.Giant ? -1 : 0, GameSim.CellCenter(52 + p.Index % 4 * 7, 50 + p.Index / 4 * 7)))];
        main.World.Zoom(3);
        main.World.Focus(new Vector3(62, 0, 62));
        for (int i = 0; i < 40; i++) { Tick(1); await Frames(1); }
        Entity[] baits = [.. all.Select(e => main.Sim.SpawnNear(main.Data.Entities.First(d => d.Id == "grem_mech"), 0, e.Pos + new FixVec2(Fix.FromInt(3), Fix.Zero)))];
        Tick(6);   // until they see
        for (int k = 0; k < all.Length; k++)
        {
            Choose(baits[k]);
            main.Control.AttackOrder(main.World.At(all[k].Pos), all[k], false);
        }
        bool[] struck = new bool[all.Length];
        for (int i = 0; i < 260; i++)
        {
            Tick(1);
            for (int k = 0; k < all.Length; k++) struck[k] |= all[k].Windup > 0;
            await Frames(1);
        }
        Check(struck.All(s => s), $"every pet strikes back ({string.Join(" ", all.Where((_, k) => !struck[k]).Select(e => e.Def.Id))})");
        foreach (Entity e in all) { Choose(e); await Frames(1); }
        Check(main.Control.Selection.Count <= 1, "and each can be looked at");

        // The skills of the giants: the player hears what comes and what helps, and every one of them is drawn from the first sign to the end
        foreach (Entity e in all) if (e.Alive) main.Sim.Remove(e);
        foreach (Entity e in baits) if (e.Alive) main.Sim.Remove(e);
        main.Sim.Camps.Clear();
        main.World.Zoom(-3);
        FixVec2 field = GameSim.CellCenter(62, 60);
        main.World.Focus(main.World.At(field));
        string silent = "", quiet = "";
        int helpers = 0;
        HashSet<int> caught = [];
        foreach (PetDef p in rules.Kinds.Where(p => p.Giant))
        {
            Entity boss = main.Sim.Settle(p.Index, -1, field);
            Entity[] foes = [];
            foreach (SkillDef s in p.Skills)
            {
                foreach (Entity e in foes) if (e.Alive) main.Sim.Remove(e);
                boss.Pos = boss.Way = field;   // some of them carry it away
                foes = [.. Enumerable.Range(0, 9).Select(i => main.Sim.SpawnNear(main.Data.Entities.First(d => d.Id == (i % 3 == 0 ? "grem_mech" : i % 3 == 1 ? "otomo_marine" : "novelknight")), 0, boss.Pos + new FixVec2(Fix.FromInt(3 + i % 3), Fix.FromInt(i / 3 * 2 - 2))))];
                foreach (Entity e in foes) (e.Order, e.Cooldown) = (new Order { Type = OrderType.Hold }, 100_000);
                (boss.Grudge, boss.Anger, boss.Skill, boss.Hp) = (main.Sim.Players[0].Allies, 100_000, 0, s.Kind == SkillKind.Egg ? Fix.One : boss.Def.MaxHp / Fix.FromInt(2));
                if (s.Kind == SkillKind.Souls) for (int i = 0; i < 4; i++) main.Sim.Graves.Add(new Grave { Pet = boss.Id, At = boss.Pos + new FixVec2(Fix.FromInt(-3), Fix.FromInt(i - 2)) });
                boss.SkillNext = 1000;
                Tick(12);   // until they see it
                if (s.Kind == SkillKind.Egg) foreach (Entity e in foes) (e.Order, e.Cooldown) = (new Order { Type = OrderType.Attack, Target = boss.Id }, 0);
                else { boss.Skill = 0; main.Sim.Omens.Clear(); if (!main.Sim.Announce(boss, p.Index, s.Index)) silent += $" {s.Id}"; main.World.OnTick(); main.Hud.OnTick(); }
                bool said = main.Hud.Message.Contains(s.Name) && main.Hud.Message.Contains(s.Counter);
                for (int i = 0; i < s.Warn + s.Lasts + 40 && boss.Alive; i++)
                {
                    (boss.Anger, boss.SkillNext) = (100_000, 1000);
                    Sound.Hush();   // minutes go by in seconds here: every sound shall find a free voice
                    Tick(1);
                    foreach (Entity e in foes) if (e.Alive && e.Held != 0) caught.Add(e.Id);   // over the whole skill: who is held at one moment differs from run to run
                    if (s.Kind == SkillKind.Egg && said) foreach (Entity e in foes) (e.Order, e.Cooldown) = (new Order { Type = OrderType.Hold }, 100_000);
                    said |= main.Hud.Message.Contains(s.Name) && main.Hud.Message.Contains(s.Counter);
                    if (i % 3 == 0) await Frames(1);
                    if (i == s.Warn + 5) { helpers += main.Sim.Entities.Count(e => e.Alive && e.Mother == boss.Id); Choose(foes.FirstOrDefault(e => e.Held != 0) ?? boss); await Frames(1); }
                    else if (i == s.Warn + 9 && main.Sim.Entities.FirstOrDefault(e => e.Alive && e.Mother == boss.Id) is { } friend) { Choose(friend); await Frames(1); }
                }
                if (!said) quiet += $" {s.Id}";
            }
            if (boss.Alive) main.Sim.Remove(boss);
            foreach (Entity e in foes) if (e.Alive) main.Sim.Remove(e);
            foreach (Entity e in main.Sim.Entities.Where(e => e.Alive && e.Mother != 0 && e.Def.IsPet).ToArray()) main.Sim.Remove(e);
            main.Sim.Camps.Clear();
            main.Sim.Omens.Clear();
        }
        Check(silent == "" && quiet == "", $"every skill of a giant is announced together with what helps against it (not used:{silent}, not told:{quiet})");
        Check(helpers > 12 && caught.Count >= 4, $"bubbles, arms and lost souls are there and hold units ({helpers}, {caught.Count})");
        string[] mute = [.. new[] { "omen", "bark", "bell", "bubble", "whirl", "gust", "wail", "crack" }.Where(n => !Heard(n))];
        Check(mute.Length == 0, $"and they are heard (not: {string.Join(" ", mute)})");

        string[] twice = [.. main.Data.Pets.Kinds.Where(k => k.Effect.Lasting && Console.GiftText(k, GameSim.ForGood).Split("for the rest of the match", StringSplitOptions.None).Length != 2).Select(k => k.Id)];
        Check(twice.Length == 0, $"a gift that stays says once that it does (not: {string.Join(" ", twice)})");

        // The menu
        main.ShowMenu("maps");
        await Frames(3);
        Button off = Shown().OfType<Button>().First(b => b.Text == "OFF");
        Check(Shown().OfType<Button>().First(b => b.Text == "ON").ButtonPressed, "pets are on unless the player turns them off");
        await Click(off.GetGlobalTransformWithCanvas() * (off.Size / 2));
        await Click(Middle(Shown().OfType<Button>().First(b => !b.ToggleMode)));
        await Click(Middle(Shown().OfType<Button>().First(b => b.Text == "PLAY JUSTICE")));
        await Frames(3);
        main.Running = false;
        Check(main.Hud != null && !main.Sim.WithPets && main.Hud.PetWords.Count == 0, "and without them there is no board");
        await Press(Key.F1);
        Check(!main.Hud!.PetListShown, "nor a list");
    }

    private static Vector2 Middle(Control c) => c.GetGlobalTransformWithCanvas() * (c.Size / 2);
}
