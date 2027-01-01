using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Sim;
using Godot;
using GameSim = Game.Sim.Sim;

namespace HoloRts;

/// <summary>One of the lessons about a faction or about pets, from the menu to its last page: -- --selftest --tutorial --course=1 (to 4). Tasks with rows are done by pressing just what the rows say,
/// and clicking where the arrow points. Every trial is lost once, to see what help comes, and then won in the way that its hint describes.</summary>
public sealed partial class SelfTest
{
    private async Task Course(int course)
    {
        foreach (string old in System.IO.Directory.GetFiles(Archive.Folder(false)).Concat(System.IO.Directory.GetFiles(Archive.Folder(true)))) System.IO.File.Delete(old);   // user://selftest-course-N
        Settings.Set("tutorial", "done", 0);
        main.GetWindow().Size = new Vector2I(1600, 900);
        await Frames(5);
        string[] names = ["New to real-time strategy? Start here", "ADVENT", "JUSTICE", "PROMISE", "Familiars, Myths, and the gifts they leave"];
        Label Name(string text) => Shown().OfType<Label>().First(l => l.Text == text);
        Vector2 On(Control c) => c.GetGlobalTransformWithCanvas() * (c.Size / 2);
        string? Lit() => main.GetViewport().GuiGetFocusOwner() is Button b ? b.Text != "" ? b.Text : b.FindChildren("*", "Label", true, false).OfType<Label>().First().Text : null;
        foreach (Vector2I size in (Vector2I[])[new(1280, 720), new(1600, 900)])
        {
            main.GetWindow().Size = size;
            await Frames(2);
            await Click(Middle("TUTORIAL"));
            await Frames(2);
            Check(names.Concat(["BASICS", "FACTIONS", "CREATURES"]).All(n => Shown().OfType<Label>().Any(l => l.Text == n)) && Lit() == names[0], $"the list of lessons is there, with BASICS lit ({Lit()})");
            Vector2 all = main.GetViewport().GetVisibleRect().Size;
            Check(Shown().Where(c => c is Label or Button).All(c => c.GetGlobalTransformWithCanvas() * Vector2.Zero is { X: >= 0, Y: >= 0 } && c.GetGlobalTransformWithCanvas() * c.Size is var end && end.X <= all.X && end.Y <= all.Y), $"and fits into {size.X}");
            foreach (Button b in Shown().OfType<Button>().ToArray())
            {
                b.GrabFocus();
                Rect2 light = b.GetChild<TextureRect>(0).GetGlobalRect(), card = b.GetGlobalRect();
                float text = b.FindChildren("*", "Label", true, false).OfType<Label>().Select(l => l.GetGlobalRect().Position.X).DefaultIfEmpty(card.Position.X + 38).Min();
                Check(b.GetChild<TextureRect>(0).Visible && light.Size == new Vector2(24, 24) && Math.Abs(light.GetCenter().Y - card.GetCenter().Y) <= 0.5f && light.Position.Y + 2 > card.Position.Y && light.End.Y - 2 < card.End.Y && Math.Abs(light.GetCenter().X - (card.Position.X + text) / 2) <= 1, $"the penlight is in the middle of its card, {light} in {card}");
            }
            await Press(Key.Escape);
            Check(Lit() == "PLAY", "Esc goes back to the title");
        }
        await Click(Middle("TUTORIAL"));
        await Click(On(Name(names[course])));
        await Frames(3);
        main.Control.EdgeScroll = main.Running = false;
        Tutorial L() => main.Hud.Lesson!;
        Check(main.Learning && main.Course == course && main.Sim.Players[0].Faction == Tutorial.Sides[course].Mine && main.Match.Computers.All(c => c == null), $"a click on {names[course]} starts that lesson");
        Tick(3);
        await Frames(2);
        int workers = Mine(e => e.Def.IsWorker).Length;
        Check(workers == GameSim.StartWorkers + 6 && main.Sim.Players[0].Minerals >= 1500 && Mine(e => !e.Def.IsWorker).All(e => main.World.OnScreen(e.Pos) || e.IsUnit || e.CellY > 100), $"with a base that stands already ({workers} workers, {main.Sim.Players[0].Minerals} Penlight)");

        // Everything has room, also with a hint and after a failure
        int tasks = L().At.All;
        foreach (Vector2I size in (Vector2I[])[new(1280, 720), new(1600, 900)])
        {
            main.GetWindow().Size = size;
            await Frames(3);
            for (int task = 1; task <= tasks; task++)
            {
                L().Go(task);
                Tick(2);
                await Frames(3);
                for (int look = 0; look < 2; look++)
                {
                    Rect2 panel = L().Panel;
                    float floor = L().Size.Y - 151;
                    string cut = string.Join(", ", L().FindChildren("*", "Label", true, false).OfType<Label>().Where(l => l.IsVisibleInTree() && l.Text != "" && (!panel.Encloses(l.GetGlobalRect()) || l.GetLineCount() > l.GetVisibleLineCount())).Select(l => l.Text));
                    Check(panel.End.Y <= floor && panel.Size.X < 330 && cut == "", $"task {task}{(look == 1 ? " with its hint" : "")} fits into {size.X} ({panel.Size}, {floor - panel.End.Y} left) {cut}");
                    if (look == 1 || L().Trial == null) break;
                    await Click(Middle("HINT"));
                    Check(L().Hinted && L().Shown.Text.Contains("HINT: "), $"task {task}: HINT shows it");
                    await Frames(2);
                }
            }
        }
        L().Go(1);

        var errors = new List<string>();
        int played = 0, trials = 0;
        bool saved = false;
        int[] army = [];
        while (L().At.Now < tasks && played++ < 40)
        {
            int now = L().At.Now;
            Tick(3);
            await Look_();
            int[] now_ = [.. L().Stage.Left(Stage.Me).Concat(L().Stage.Left(GameSim.Wild)).Select(e => e.Id)];
            int kept = army.Intersect(now_).Count(); if (L().Follows) Check(kept * 2 > army.Length, $"task {now}: the map and the units stay as they were ({kept} of {army.Length})");
            if (L().Trial is { } trial)
            {
                trials++;
                // Lost first: nobody is left
                Entity[] lent = [.. L().Stage.Left(Stage.Me).Where(e => e.IsUnit)];
                Rect2 text = new(L().GetGlobalTransformWithCanvas() * L().Panel.Position, L().GetGlobalTransformWithCanvas().BasisXform(L().Panel.Size));
                int hidden = lent.Count(e => text.HasPoint(Screen(main.World.At(e.Pos))) || !main.World.OnScreen(e.Pos));
                Check(trial.Uses != "" || hidden * 4 <= lent.Length, $"task {now}: the units are beside the text ({hidden} of {lent.Length} hidden)");
                Entity[] covered = [.. L().Stage.Left(Stage.Me).Concat(L().Stage.Left(Stage.Foe)).Where(e => !e.Def.Flying && e.IsUnit && main.World.Covered(e.Pos, 0.1f))];
                Check(covered.Length == 0, $"task {now}: nobody stands behind a cliff or a tree ({string.Join(", ", covered.Select(e => $"{e.Def.Id} {e.Pos.X}/{e.Pos.Y}"))})");
                int mine = L().Stage.Units(Stage.Me), foes = L().Stage.Left(Stage.Foe).Count();
                Check(!L().Hinted && !L().Won, $"task {now}: no hint before it is needed");
                // The units it is about have arrows until they are selected
                foreach (string id in trial.About.Length > 0 ? trial.About : [""])
                {
                    Entity[] kind = [.. L().Stage.Left(Stage.Me, id == "" ? null : id).Where(e => !e.Inside && (id != "" || e.IsUnit))];
                    if (kind.Length == 0) kind = Mine(e => e.Def.Id == id);
                    Entity? at = L().Arrow is { } tip ? kind.MinBy(e => Screen(main.World.At(e.Pos)).DistanceTo(tip)) : null;
                    Check(at != null && (Screen(main.World.At(at.Pos)).DistanceTo(L().Arrow!.Value) < 110 || !main.World.OnScreen(at.Pos) && main.Hud.MinimapArea.HasPoint(L().Arrow!.Value)) && L().Arrows >= 1 && L().Arrows <= Math.Min(6, kind.Length) && (kind.Length is 1 or > 6 || hidden > 0 || L().Arrows == kind.Length),
                        $"task {now}: {L().Arrows} arrows over {kind.Length} {id} ({(at == null ? "nobody" : Screen(main.World.At(at.Pos)))}, {L().Arrow})");
                    main.Control.Selection.Clear();
                    if (at != null) main.Control.Selection.Add(at.Id);
                    await Look_();
                    Check(L().Arrow is not { } rest || at == null || trial.Into != "" || L().Arrows != kind.Length || !main.World.OnScreen(at.Pos) || Screen(main.World.At(at.Pos)).DistanceTo(rest) > 20, $"task {now}: and no longer once {id} is selected");
                    if (trial.Uses == "" || id != trial.About[0]) continue;
                    Check(main.World.OnScreen(at!.Pos), $"task {now}: the view begins at {id}");
                    string key = $"{L().Stage.Ability(trial.Uses).Key}";
                    Check(L().Arrow is { } b && b.Y > 600 && b.X > 1100, $"task {now}: the arrow shows the button ({L().Arrow})");
                    await Press(OS.FindKeycodeFromString(key));
                    await Look_();
                    Check(main.Control.Mode == InputMode.Cast && L().Arrow is { } m && (main.Hud.MinimapArea.HasPoint(m) || m.DistanceTo(Screen(main.World.At(Stage.At(trial.Goal.X, trial.Goal.Y)))) < 30), $"task {now}: and then the place ({L().Arrow})");
                    Fix before = at.Energy;
                    if (L().Arrow is { } there) await Click(there);
                    Tick(4);
                    await Look_();
                    Check(at.Energy < before || at.Order.Type is OrderType.Cast or OrderType.Nuke, $"task {now}: a click there uses it ({before} to {at.Energy})");
                }
                main.Control.Selection.Clear();
                if (now % 2 == 0 && trial.Alone)
                {
                    foreach (Entity e in Mine(e => e.IsUnit && !e.Def.IsWorker && e.Def.ProvidesHalves == 0)) e.Alive = false;
                    Tick(3);
                    await Look_();
                    Check(L().Lost && L().Hinted && L().Shown.Text.Contains(trial.Failure), $"task {now}: whoever loses reads that, and gets the hint ({L().Shown.Text[..60]})");
                    Tick(120);
                    await Look_();
                    Check(!L().Lost && (L().Follows ? L().Stage.Units(Stage.Me) > 0 : L().Stage.Units(Stage.Me) == mine) && L().Stage.Left(Stage.Foe).Count() == foes && main.Sim.Winner == -1, $"task {now}: and everybody is there again ({L().Stage.Units(Stage.Me)}/{mine})");
                }
                if (!saved)
                {
                    saved = true;
                    main.SaveGame("save", "lesson");
                    string file = Archive.List(false).First(i => i.Info.Name == "lesson").Path;
                    main.LoadGame(Archive.Read(file));
                    await Frames(3);
                    main.Control.EdgeScroll = main.Running = false;
                    Tick(3);
                    await Look_();
                    Check(main.Course == course && L().At.Now == now && L().Stage.Units(Stage.Me) == mine && L().Stage.Left(Stage.Foe).Count() == foes && main.Sim.Entities.Count(e => e.Alive && e.Owner == 1 && e.IsUnit && !e.Def.IsWorker) is var n && n <= foes + 1,
                        $"task {now}: a saved lesson goes on at the same task, with everybody there once ({L().At.Now}, {L().Stage.Units(Stage.Me)}/{mine})");
                }
                string how = Way_(now, course);
                Action<Stage, List<Command>> play = Taught(how);
                int tick = 0;
                for (; tick < 24 * 200 && !L().Won; tick++)
                {
                    var orders = new List<Command>();
                    if (!L().Lost) play(L().Stage, orders);
                    else { Check(false, $"task {now} ({how}) is lost after {tick / 24} s"); break; }
                    foreach (Command c in orders) main.Send(c);
                    Tick(1);
                    if (tick % 240 == 0) await Frames(1);
                }
                Check(L().Won, $"task {now} ({how}) is won in {tick / 24} s");
                army = [.. L().Stage.Left(Stage.Me).Select(e => e.Id)];
                await Look_();
                Check(L().Shown.Text.Contains(Speech.In("Well done!")) && L().Shown.Text.Length > 60, $"task {now}: and says why that worked");
                if (!L().Won) { L().Go(now + 1); continue; }
                if (trials == 1)
                {
                    ulong since = Time.GetTicksMsec();
                    while (L().At.Now == now && Time.GetTicksMsec() - since < 8000) await Frames(1);
                    Check(L().At.Now == now + 1 && Time.GetTicksMsec() - since < 5000, $"task {now}: the next task comes by itself soon ({Time.GetTicksMsec() - since} ms)");
                    continue;
                }
                await Click(Middle("NEXT"));
                Check(L().At.Now == now + 1, $"task {now}: NEXT goes on ({L().At.Now})");
                continue;
            }
            Entity[] behind = [.. L().Stage.Left(Stage.Me).Concat(L().Stage.Left(Stage.Foe)).Where(e => main.World.Covered(e.Pos, 0.1f))];
            Check(behind.Length == 0, $"task {now}: nobody to practice with stands behind a cliff or a tree ({string.Join(", ", behind.Select(e => $"{e.Def.Id} at {e.Pos.X.Raw >> 16} {e.Pos.Y.Raw >> 16}"))})");
            if (L().Stage.Left(Stage.Foe).Any(e => !main.World.Visible_(e))) Tick(12);   // the fog is not lifted in every tick
            Entity[] unseen = [.. L().Stage.Left(Stage.Foe).Where(e => !main.World.Visible_(e))];
            Check(unseen.Length == 0, $"task {now}: everybody to try something on is in sight ({string.Join(", ", unseen.Select(e => e.Def.Id))})");
            // What the rows say, one after the other
            int steps = 0;
            string last = "";
            for (; L().At.Now == now && steps < 400; steps++)
            {
                if (L().Todo is not { } row)
                {
                    if (Shown().OfType<Button>().Any(b => b.Text == "NEXT") && L().Shown.All == 0) { await Click(Middle("NEXT")); continue; }
                    Tick(6); await Look_(); continue;
                }
                last = $"{row.Keys}: {row.Does}";
                army = [.. L().Stage.Left(Stage.Me).Concat(L().Stage.Left(GameSim.Wild)).Select(e => e.Id)];
                await Do(row.Keys, row.Does);
                Tick(4);
                await Look_();
            }
            await Frames(3);
            Check(L().Panel.Size.Y <= L().Least + 1 && L().Panel.Size.Y < 260, $"task {now}: and the text takes no more room than it needs ({L().Panel.Size.Y} for {L().Least})");
            Check(L().At.Now == now + 1, $"task {now}: the rows and the arrow are enough ({steps} steps, last {last}, selected {string.Join(' ', main.Control.Selected().Select(e => e.Def.Id))}, arrow {L().Arrow})");
            if (L().At.Now == now) L().Go(now + 1);
        }
        Check(trials >= 5, $"{trials} trials");
        if (course < 4) await Given(course switch { 1 => [(3, "adv_hq"), (4, "adv_creep")], 2 => [(2, "jus_ebay")], _ => [(2, "pro_pylon"), (3, "pro_cannon")] });
        if (course == 1) await Grown();
        if (course == 2) await Skips();
        Check(L().At.Now == tasks && !Tutorial.IsFinished(course), "the last page");
        await Click(Middle("BACK"));
        Check(L().At.Now == tasks - 1, "BACK returns to the last battle");
        L().Go(tasks);
        await Frames(2);
        await Click(Middle("FINISH"));
        await Frames(3);
        Check(Tutorial.IsFinished(course) && !main.Learning && Shown().OfType<Label>().Any(l => l.Text == "CHOOSE A TUTORIAL") && Lit() == names[0], $"FINISH leads back to the list, and the lesson has its tick ({Lit()})");
        Check(Archive.List(true).Count() == 0, "a lesson leaves no replay");

        // Whoever skips a building gets it at once, and what has been begun is finished instead
        async Task Given((int Task, string Id)[] tasks_)
        {
            Entity[] All(string id) => [.. main.Sim.Entities.Where(e => e.Alive && e.Owner == 0 && e.Def.Id == id)];
            foreach ((int task, string id) in tasks_) foreach (bool begun in (bool[])[false, true])
            {
                L().Go(task); Tick(3); await Look_();
                foreach (Entity e in All(id)) L().Stage.Finish(e);   // the lesson may have left one unfinished
                int had = All(id).Length;
                if (begun) { (int x, int y) = L().Stage.Room(L().Stage.Def(id), All(id)[0].CellX + 5, All(id)[0].CellY + 4); main.Sim.PlaceStatic(L().Stage.Def(id), 0, x, y, false); }
                await Click(Middle("SKIP")); Tick(3); await Look_();
                Check(L().At.Now == task + 1 && All(id).Length == had + 1 && All(id).All(e => e.Complete), $"SKIP at task {task}: one more {id}, {(begun ? "the one that was begun" : "at once")} ({had} to {All(id).Length}, {All(id).Count(e => e.Complete)} complete, now at {L().At.Now})");
                await Click(Middle("BACK")); Tick(3); await Look_();
                int now_ = All(id).Length;
                await Click(Middle("NEXT")); Tick(3); await Look_();
                Check(All(id).Length == now_, $"going back and on again adds no other {id} ({now_} to {All(id).Length})");
            }
            L().Go(tasks); Tick(3); await Look_();
        }

        async Task Grown()
        {
            Entity[] All(string id) => [.. main.Sim.Entities.Where(e => e.Alive && e.Owner == 0 && e.Def.Id == id)];
            foreach ((int task, string from, string into) in ((int, string, string)[])[(6, "adv_creep", "adv_sunken"), (10, "adv_hq", "adv_lair")]) foreach (bool begun in (bool[])[false, true])
            {
                foreach (Entity e in All(into)) main.Sim.Remove(e);
                L().Go(task); Tick(3); await Look_();
                int had = All(from).Length;
                if (begun) { main.Send(new Command { Player = 0, Type = CommandType.Upgrade, Units = [All(from)[0].Id], Def = L().Stage.Def(into).Index }); Tick(20); }
                await Click(Middle("SKIP")); Tick(4); await Look_();
                Check(All(into).Length == 1 && All(from).Length == had - 1, $"SKIP at task {task}: {from} is {into}{(begun ? ", as it had begun" : "")} ({All(into).Length}, {had} to {All(from).Length})");
            }
            L().Go(tasks); Tick(3); await Look_();
        }

        // Skipping while an add-on is on its way, or while a Final Verdict is being armed
        async Task Skips()
        {
            Entity[] All(string id) => [.. main.Sim.Entities.Where(e => e.Alive && e.Owner == 0 && e.Def.Id == id)];
            async Task Skip(int task) { await Click(Middle("SKIP")); Tick(40); await Look_(); Check(L().At.Now == task + 1, $"SKIP goes on from task {task} ({L().At.Now})"); }
            foreach (string id in (string[])["jus_comsat", "jus_silo"]) foreach (Entity e in All(id)) main.Sim.Remove(e);
            L().Go(11); Tick(3); await Look_();
            main.Send(new Command { Player = 0, Type = CommandType.Upgrade, Units = [All("jus_hq").OrderBy(e => e.CellX).First().Id], Def = L().Stage.Def("jus_comsat").Index });
            Tick(30);
            Check(All("jus_comsat") is [{ Complete: false }], "a Searchlight Tower is being built");
            await Skip(11);
            Check(All("jus_comsat") is [{ Complete: true } light] && All("jus_hq").Any(h => main.Sim.AddonOn(h) == light), $"SKIP finishes that one, and does not add a second ({All("jus_comsat").Length})");
            foreach (bool arming in (bool[])[false, true])
            {
                if (!arming) foreach (Entity e in All("jus_silo")) main.Sim.Remove(e);
                L().Go(17); Tick(3); await Look_();
                if (arming) foreach (Entity e in All("jus_silo")) e.Loaded = false;
                int halls = All("jus_hq").Length;
                if (!arming) main.Send(new Command { Player = 0, Type = CommandType.Upgrade, Units = [All("jus_hq").First(h => main.Sim.AddonOn(h) == null).Id], Def = L().Stage.Def("jus_silo").Index });
                else main.Send(new Command { Player = 0, Type = CommandType.Train, Units = [All("jus_silo")[0].Id], Def = L().Stage.Def("verdict").Index });
                Tick(30);
                Check(All("jus_silo") is [var s] && s.Complete == arming && s.TrainStarted == arming, arming ? "a Final Verdict is being armed" : "a Verdict Silo is being built");
                await Skip(17);
                Check(All("jus_silo") is [{ Complete: true, Loaded: true, TrainStarted: false }] && All("jus_hq").Length == halls, $"SKIP leaves one armed Verdict Silo, and no other Hall ({All("jus_silo").Length}, {All("jus_hq").Length}/{halls})");
            }
            L().Go(tasks); Tick(3); await Look_();
        }

        async Task Look_() { ulong end = Time.GetTicksMsec() + 130; while (Time.GetTicksMsec() < end) await Frames(1); }

        async Task Do(string keys, string does)
        {
            async Task<Vector2?> Where()
            {
                if (L().Arrow is not { } at) return null;
                // A player would move the view too if the text is in the way
                bool Under(Rect2 r) => new Rect2(L().GetGlobalTransformWithCanvas() * r.Position, L().GetGlobalTransformWithCanvas().BasisXform(r.Size)).HasPoint(at);
                for (int i = 0; i < 6 && (Under(L().Panel) || Under(L().Warning?.At ?? default)); i++)
                {
                    main.World.Focus(main.World.Where.At + (Under(L().Warning?.At ?? default) ? new Vector3(0, 0, -5) : new Vector3(course == Tutorial.PetCourse ? 6 : -6, 0, 0)));
                    await Frames(3);
                    if (L().Arrow is { } moved) at = moved; else return null;
                }
                if (!new Rect2(0, 0, 1600, 900).HasPoint(at)) { main.Control.GoHome(); await Frames(3); if (L().Arrow is { } again) return again; }
                return at;
            }
            if (keys == "") { Tick(20); return; }
            if (keys.StartsWith("@left @twice"))
            {
                if (await Where() is not { } two) { Tick(10); return; }
                foreach (bool down in (bool[])[true, false, true, false]) main.GetViewport().PushInput(new InputEventMouseButton { Position = two, GlobalPosition = two, ButtonIndex = MouseButton.Left, Pressed = down, DoubleClick = false }, true);
                main.GetViewport().PushInput(new InputEventMouseButton { Position = two, GlobalPosition = two, ButtonIndex = MouseButton.Left, Pressed = true, DoubleClick = true }, true);
                Button_(two, MouseButton.Left, false);
                await Frames(2);
                return;
            }
            if (keys == "@left" && main.Control.Mode == InputMode.Place) { await Put_(); return; }
            if (keys.Contains(" then @left"))
            {
                await Press(OS.FindKeycodeFromString(keys.Split(' ')[0]));
                if (main.Control.Mode == InputMode.Place) { await Put_(); return; }
                if (await Where() is { } there) await Click(there);
                return;
            }
            if (keys == "@right") { if (await Where() is { } aim) await Click(aim, MouseButton.Right); Tick(40); return; }
            if (keys == "@left") { if (await Where() is { } at) await Click(at); else Tick(10); return; }
            await Press(OS.FindKeycodeFromString(keys));
        }

        // The building in hand goes to the closest place where it fits
        async Task Put_()
        {
            EntityDef d = main.Control.Placing!;
            // An arrow shows what it has to stand next to
            FixVec2? near = L().Arrow is { } beside ? main.Sim.Entities.Where(e => e is { Alive: true, IsBuilding: true }).MinBy(e => Screen(main.World.At(e.Pos)).DistanceTo(beside))!.Pos : null;
            main.Control.GoHome();
            await Frames(3);
            Entity home = Mine(e => e.Def.IsHq)[0];
            (int x, int y) = Enumerable.Range(0, 128 * 128).Select(c => (X: c % 128, Y: c / 128)).Where(c => main.Sim.CanPlace(d, 0, c.X, c.Y) && main.Sim.CanPlace(d, 0, c.X + 1, c.Y)).MinBy(c => near is { } n ? (GameSim.CellCenter(c.X, c.Y) - n).LengthSquared.Raw : Math.Abs((GameSim.CellCenter(c.X, c.Y) - home.Pos).LengthSquared.Raw - Fix.FromInt(81).Raw));
            Vector3 there = Ground(x + d.Width / 2f, y + d.Height / 2f);
            main.World.Focus(there);
            await Frames(3);
            await Click(Screen(there));
            Tick(2);
        }

        string Way_(int task, int which) => (which switch
        {
            1 => new Dictionary<int, string> { [8] = "surround", [9] = "ambush", [11] = "raid", [12] = "pages", [13] = "corrupt", [14] = "burst", [15] = "ink", [16] = "last" },
            2 => new() { [6] = "gate", [7] = "drink", [9] = "siege", [10] = "mines", [12] = "hidden", [13] = "pilots", [15] = "impound", [18] = "verdict", [19] = "last justice" },
            3 => new() { [6] = "shields", [7] = "storm", [10] = "shadows", [11] = "buns", [12] = "pups", [16] = "last" },
            _ => new() { [2] = "wake", [3] = "race", [4] = "bites", [6] = "dodge", [7] = "beat", [8] = "claim" },
        })[task];
    }

    /// <summary>The same orders as a player who has read the hint. They count from the first one, because the clock of a trial waits for that.</summary>
    private static Action<Stage, List<Command>> Taught(string how)
    {
        int time = 0;
        var did = new HashSet<double>();
        const CommandType A = CommandType.AttackMove, M = CommandType.Move, C = CommandType.Cast;
        bool At(double s) => time >= (int)(s * 24) && did.Add(s);
        IEnumerable<Entity> Us(Stage s, string? id = null) => s.Left(Stage.Me, id);
        void Bake(Stage s, List<Command> o) { if (time % 10 == 0) foreach (Entity b in Us(s, "sanallite")) if (s.Sim.CanTrain(b, s.Def("bun"))) o.Add(new Command { Player = 0, Type = CommandType.Train, Units = [b.Id], Def = s.Def("bun").Index }); }
        double X(Fix f) => f.Raw / 65536.0;
        void Hit(Stage s, List<Command> o) { if (s.Left(GameSim.Wild).FirstOrDefault() is { } b) Stage.Order(o, CommandType.Attack, Us(s, "otomo_marine"), default, b.Id); Stage.Order(o, M, Us(s, "otomo_medic"), Stage.At(55, 65)); }
        void Flee(Stage s, List<Command> o)
        {
            if (s.Left(GameSim.Wild).FirstOrDefault() is not { } b) return;
            var busy = new HashSet<int>();
            foreach (Omen w in s.Sim.Omens)
                foreach (Entity e in Us(s))
                {
                    double dx = X(e.Pos.X - w.At.X), dy = X(e.Pos.Y - w.At.Y), ux, uy, need;
                    if (w.Shape == OmenShape.Lane) { double wx = X(w.Way.X), wy = X(w.Way.Y), side = dx * -wy + dy * wx; if (Math.Abs(side) > X(w.Radius) + 0.8) continue; need = X(w.Radius) + 1.6 - Math.Abs(side); double g = side >= 0 ? 1 : -1; ux = -wy * g; uy = wx * g; }
                    else { double d = Math.Max(0.1, Math.Sqrt(dx * dx + dy * dy)); if (d > X(w.Radius) + 0.8) continue; need = X(w.Radius) + 1.8 - d; ux = dx / d; uy = dy / d; }
                    busy.Add(e.Id);
                    if (time % 6 == 0) Stage.Order(o, M, [e], Stage.At(X(e.Pos.X) + ux * need, X(e.Pos.Y) + uy * need));
                }
            if (time > 7 * 24 && time % 12 == 0) Stage.Order(o, CommandType.Attack, Us(s, "otomo_marine").Where(e => !busy.Contains(e.Id) && e.Order.Type != OrderType.Attack), default, b.Id);
        }
        void Box(Stage s, List<Command> o, IEnumerable<Entity> who) { if (s.Sim.Boxes.Count > 0) Stage.Order(o, M, who, s.Sim.Boxes[0].At); }

        void Play(Stage s, List<Command> o)
        {
            switch (how)
            {
                case "surround":
                    Entity[] pack = [.. s.All(Stage.Me).Where(e => e.Def.Id == "ruffian")];
                    if (At(0)) Stage.Order(o, M, pack, Stage.At(42, 70));
                    if (At(25)) Stage.Order(o, A, pack, Stage.At(62, 62));
                    break;
                case "ambush":
                    if (At(0)) Stage.Order(o, M, Us(s), Stage.At(27, 92));
                    if (At(8)) Stage.Order(o, C, Us(s), default, 0, s.Ability("burrow_spike").Index);
                    break;
                case "raid":
                    if (At(0)) { Stage.Order(o, M, Us(s), Stage.At(112, 79)); Stage.Order(o, M, Us(s), Stage.At(117, 72), queued: true); Stage.Order(o, A, Us(s), Stage.At(114, 64), queued: true); }
                    break;
                case "pages":
                    if (At(0)) for (int k = 0; k < 3; k++) Stage.Order(o, C, Us(s, "page").Skip(k).Take(1), default, s.Left(Stage.Foe, "rosarian_siege").ElementAt(k).Id, s.Ability("broodling").Index);
                    break;
                case "corrupt":
                    if (At(0)) Stage.Order(o, A, Us(s, "ruffian"), Stage.At(104, 63));
                    if (s.Left(Stage.Foe, "jus_hq").FirstOrDefault() is not { } court) break;
                    if (s.Units(Stage.Foe) == 0 && did.Add(1)) { Stage.Order(o, CommandType.Attack, Us(s, "ruffian"), default, court.Id); Stage.Order(o, M, Us(s, "page"), Stage.At(106, 63)); }
                    if (court.Hp + court.Hp < court.Def.MaxHp && did.Add(2)) { Stage.Order(o, C, Us(s, "page"), default, court.Id, s.Ability("infest").Index); Stage.Order(o, CommandType.Stop, Us(s, "ruffian"), default); }
                    break;
                case "burst":
                    if (!Us(s, "adv_infested").Any()) break;
                    if (At(0)) Stage.Order(o, CommandType.Train, Us(s, "adv_infested"), default, 0, s.Def("otomo_corrupt").Index);
                    if (time % 24 == 0 && s.Left(Stage.Foe).FirstOrDefault() is { } mark) Stage.Order(o, CommandType.Attack, s.All(Stage.Me).Where(e => e.Def.Id == "otomo_corrupt"), default, mark.Id);
                    break;
                case "ink":
                    Entity[] books = [.. Us(s, "bookwyrm")];
                    if (At(0)) Stage.Order(o, C, books.Take(1), Stage.At(81, 57.5), 0, s.Ability("swarm").Index);
                    if (At(1)) Stage.Order(o, C, books.Skip(1), Stage.At(81, 62), 0, s.Ability("swarm").Index);
                    if (s.Sim.Zones.Exists(z => z.Type == ZoneType.Swarm) && time % 48 == 0) Stage.Order(o, A, Us(s, "ruffian"), Stage.At(82, 60));
                    break;
                case "gate":
                    Entity[] guns = [.. Us(s, "otomo_marine")];
                    if (At(0)) { Stage.Order(o, CommandType.Load, guns.Take(4), default, Us(s, "jus_bunker").First().Id); Stage.Order(o, A, guns.Skip(4), Stage.At(27, 96)); Stage.Order(o, A, Us(s, "otomo_medic"), Stage.At(28, 97)); }
                    break;
                case "siege":
                    int big = s.Ability("siege").Index, back = s.Ability("unsiege").Index;
                    if (At(0)) { Stage.Order(o, M, Us(s, "rosarian"), Stage.At(36, 44)); Stage.Order(o, M, Us(s, "otomo_marine"), Stage.At(37, 45)); }
                    if (At(6)) Stage.Order(o, C, Us(s, "rosarian"), default, 0, big);
                    if (At(40)) Stage.Order(o, C, Us(s, "rosarian_siege"), default, 0, back);
                    if (At(44)) Stage.Order(o, M, Us(s, "rosarian"), Stage.At(40, 44));
                    if (At(48)) Stage.Order(o, C, Us(s, "rosarian"), default, 0, big);
                    break;
                case "mines":
                    Entity[] grems = [.. Us(s, "grem")];
                    if (At(0)) for (int k = 0; k < 3; k++) for (int i = 0; i < 3; i++) Stage.Order(o, C, grems.Skip(i).Take(1), Stage.At(25.5 + i * 2.7, 82 + k * 2.5), 0, s.Ability("mine").Index, k > 0);
                    if (At(25)) Stage.Order(o, M, grems, Stage.At(28, 95));
                    if (time > 45 * 24 && time % 48 == 0) Stage.Order(o, A, grems, Stage.At(28, 90));
                    break;
                case "hidden":
                    foreach ((double t, double x, double y) in ((double, double, double)[])[(0, 42, 45), (22, 51, 38)])
                    {
                        if (At(t)) Stage.Order(o, C, s.All(Stage.Me).Where(e => e.Def.Id == "jus_comsat").Take(1), Stage.At(x, y), 0, s.Ability("scan").Index);
                        if (At(t + 0.5)) Stage.Order(o, A, Us(s), Stage.At(x, y));
                    }
                    break;
                case "drink":
                    if (At(0)) Stage.Order(o, A, Us(s), Stage.At(62, 62));
                    if (did.Contains(0) && s.Sim.Events.Exists(e => e.Type == SimEventType.Attack) && did.Add(1)) Stage.Order(o, C, Us(s).Where(e => e.Def.Armed), default, 0, s.Ability("stim").Index);
                    break;
                case "pilots":
                    if (At(0)) { Stage.Order(o, C, Us(s), default, 0, s.Ability("cloak_wraith").Index); Stage.Order(o, M, Us(s), Stage.At(114, 72)); }
                    if (time > 72 && time % 24 == 0 && s.Left(Stage.Foe, "novelite").FirstOrDefault() is { } prey) Stage.Order(o, CommandType.Attack, Us(s), default, prey.Id);
                    break;
                case "impound":
                    if (At(0)) Stage.Order(o, C, Us(s), default, 0, s.Ability("cloak_ghost").Index);
                    if (time > 24 && time % 48 == 0) foreach ((Entity who, Entity whom) in Us(s, "otomo_ghost").Zip(s.Left(Stage.Foe))) if (whom.Lockdown == 0 && who.Order.Type != OrderType.Cast)
                        if (s.Sim.IsVisible(0, whom)) Stage.Order(o, C, [who], default, whom.Id, s.Ability("lockdown").Index); else Stage.Order(o, M, [who], whom.Pos);
                    if (s.Part == 1 && time % 48 == 0) Stage.Order(o, A, Us(s, "otomo_marine"), Stage.At(83, 60));
                    break;
                case "verdict":
                    if (time % 24 == 0 && s.Sim.LoadedSilo(0) != null && Us(s).All(e => e.Order.Type is not (OrderType.Cast or OrderType.Nuke))) Stage.Order(o, C, Us(s), Stage.At(84, 60), 0, s.Ability("nuke").Index);
                    break;
                case "shields":
                    if (At(0)) Stage.Order(o, C, Us(s, "pro_battery"), default, 0, s.Ability("refill").Index);
                    break;
                case "storm":
                    Entity[] singers = [.. Us(s, "irystocrat")];
                    int storm = s.Ability("storm").Index;
                    if (At(0)) Stage.Order(o, M, Us(s), Stage.At(50, 66));
                    if (At(5)) for (int k = 0; k < singers.Length; k++) Stage.Order(o, C, singers.Skip(k).Take(1), Stage.At(59.5 + k * 1.6, 64), 0, storm);
                    if (time > 7.5 * 24 && time % 30 == 0 && singers.Length > 0 && s.Left(Stage.Foe).MinBy(e => (e.Pos - singers[0].Pos).LengthSquared.Raw) is { } near) Stage.Order(o, C, singers.Skip(time / 30 % singers.Length).Take(1), near.Pos, 0, storm);
                    break;
                case "shadows":
                    if (At(0)) { Stage.Order(o, M, Us(s), Stage.At(90, 56)); Stage.Order(o, M, Us(s), Stage.At(106, 55), queued: true); Stage.Order(o, A, Us(s), Stage.At(113, 62), queued: true); }
                    break;
                case "buns": Bake(s, o); break;
                case "pups":
                    if (time % 10 == 0) foreach (Entity b in Us(s, "sanallite_big")) if (s.Sim.CanTrain(b, s.Def("sanallite_pup"))) o.Add(new Command { Player = 0, Type = CommandType.Train, Units = [b.Id], Def = s.Def("sanallite_pup").Index });
                    if (time > 20 * 24 && time % 48 == 0 && s.Left(Stage.Foe).FirstOrDefault() is { } tower) Stage.Order(o, s.Sim.IsVisible(0, tower) ? CommandType.Attack : A, Us(s), tower.Pos, s.Sim.IsVisible(0, tower) ? tower.Id : 0);
                    break;
                case "wake":
                    if (At(0)) Stage.Order(o, CommandType.Attack, Us(s), default, s.Left(GameSim.Wild).First().Id);
                    if (time % 12 == 0) Box(s, o, Us(s).Take(1));
                    break;
                case "race": if (At(0)) Box(s, o, Us(s, "grem")); break;
                case "bites":
                    if (At(0)) Box(s, o, Us(s));
                    if (s.Sim.Boxes.Count == 0 && At(1)) Stage.Order(o, A, Us(s), Stage.At(62, 62));
                    break;
                case "dodge" or "beat":
                    if (At(0)) Stage.Order(o, M, Us(s), Stage.At(55, 65));
                    if (At(6)) Hit(s, o);
                    Flee(s, o);
                    break;
                case "claim": if (At(0)) Stage.Order(o, A, Us(s), Stage.At(62, 62)); break;
                case "last":
                    Bake(s, o);
                    if (time % 240 == 0) Stage.Order(o, A, Us(s).Where(e => e.IsUnit), Stage.At(108, 63));
                    break;
                case "last justice":
                    if (s.Part == 0) { if (At(0)) Stage.Order(o, A, Us(s, "otomo_marine"), Stage.At(26, 95)); break; }
                    // Everybody to a place out of reach, the guns set up there, light on the towers, and then in
                    if (At(-1)) time = 0;
                    Entity[] army = [.. Us(s).Where(e => e.IsUnit && e.Container == 0)];
                    int on = s.Ability("siege").Index, off = s.Ability("unsiege").Index;
                    if (At(1)) Stage.Order(o, CommandType.Unload, Us(s, "jus_bunker"), default);
                    if (At(3)) Stage.Order(o, A, army, Stage.At(80, 61));
                    if (At(38)) Stage.Order(o, A, army, Stage.At(83, 61));
                    if (At(44)) Stage.Order(o, C, Us(s, "rosarian"), default, 0, on);
                    for (int k = 0; k < 3; k++) if (At(47 + k * 11)) Stage.Order(o, C, s.All(Stage.Me).Where(e => e.Def.Id == "jus_comsat").Take(1), Stage.At(95, 62), 0, s.Ability("scan").Index);
                    if (At(82)) Stage.Order(o, C, Us(s, "rosarian_siege"), default, 0, off);
                    if (time > 86 * 24 && time % 120 == 0) Stage.Order(o, A, army, Stage.At(108, 63));
                    break;
            }
        }
        return (s, o) => { Play(s, o); time++; };
    }
}
