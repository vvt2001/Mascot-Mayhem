using System;
using System.Linq;
using System.Threading.Tasks;
using Game.Sim;
using Godot;
using GameSim = Game.Sim.Sim;

namespace HoloRts;

/// <summary>Plays the first steps of a match with real mouse and key events. Run with: -- --selftest, with -- --selftest --faction=2 for what only
/// Promise can do, and with -- --selftest --tutorial for the settings, the whole tutorial and the table at the end. These three also run with --headless;
/// -- --selftest --window looks at full screen and window sizes and needs a real window. The pets have their own part, -- --selftest --pets, in PetTest.cs.</summary>
public sealed partial class SelfTest(Main main)
{
    private int _failed;

    /// <summary>lan: "host" or "join" for the test with two games, see LanTest.cs.</summary>
    public async Task Run(string lan = "", int course = 0)
    {
        var errors = new Errors();
        OS.AddLogger(errors);
        try { await (lan != "" ? Together(lan == "host") : course > 0 ? Course(course) : main.Hud == null ? Settings.OwnsWindow ? Screens() : Lesson() : main.Sim.WithPets ? Pets() : main.Sim.Players[0].Faction == 2 ? Promise() : Steps()); }
        catch (Exception e) { _failed++; GD.PrintErr(e); }
        OS.RemoveLogger(errors);
        Check(errors.Count == 0, $"no errors in the log ({errors.Count}) {errors.First}");
        GD.Print(_failed == 0 ? "SELFTEST PASS" : $"SELFTEST FAIL ({_failed})");
        main.LeaveTable();
        Sound.Hush();   // a sound that still plays would be reported as a leak
        await main.ToSignal(main.GetTree().CreateTimer(0.3), SceneTreeTimer.SignalName.Timeout);
        main.GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    private async Task Steps()
    {
        foreach (bool replays in (bool[])[false, true]) foreach (string old in System.IO.Directory.GetFiles(Archive.Folder(replays))) System.IO.File.Delete(old);   // user://selftest
        main.GetWindow().Size = new Vector2I(1600, 900);   // headless windows start at 64x64
        main.Control.EdgeScroll = false;
        await Frames(5);
        main.Running = false;   // ticks are driven by hand from here
        Entity hq = Mine(e => e.Def.IsHq)[0];

        await Click(Screen(main.World.At(hq.Pos)));
        Check(main.Control.Selection.SequenceEqual([hq.Id]), "click selects the HQ");
        Check(Heard("select_advent"), "the HQ answers a click");
        await Press(Key.Q);
        await Press(Key.Q);
        Tick(1);
        Check(hq.TrainQueue.Count == 1, "Q for the larvae, Q again trains a worker");

        await Drag(new Vector2(200, 60), main.Control.Size - new Vector2(200, 230));
        int[] workers = Mine(e => e.Def.IsWorker).Select(e => e.Id).ToArray();
        Check(main.Control.Selection.Count == workers.Length, $"box selects the workers ({main.Control.Selection.Count}/{workers.Length})");

        Vector3 spot = Ground(27, 102);
        await Click(Screen(spot), MouseButton.Right);
        Tick(1);
        Check(workers.All(id => main.Sim.Get(id)!.Order.Type == OrderType.Move), "right click moves");
        Check(Heard("voice_shade") && Heard("voice_shade_order"), "workers answer when selected and when sent");

        main.Sim.Players[0].Minerals = 500;
        await Press(Key.V);
        await Press(Key.Q);
        Check(main.Control.Mode == InputMode.BuildMenu, "V then Q refuses a Spire while there is no Lair");
        await Press(Key.Escape);
        await Press(Key.B);
        await Press(Key.A);
        Check(main.Control.Mode == InputMode.Place, "B then A starts placing");
        await Click(Screen(Ground(38, 102)));
        Tick(1);
        Check(main.Control.Mode == InputMode.Place && Mine(e => e.Order.Type == OrderType.Build).Length == 0, "not beside the Gloom");
        await Click(Screen(spot));
        Tick(320);
        Check(Mine(e => e.Def.Id == "adv_pool").Length == 1, "click places the building");
        Check(main.Hud.Ready.Count > 0 && main.Hud.Ready.All(n => n.Weight is >= 0.2f and < 0.35f), "the new worker is announced by a small ping");
        Check(Mine(e => e.Def.IsWorker).Length == workers.Length, "the worker turned into it, and the one in training took its place");

        // Kirameki: a refinery on the spring next to the base, then two workers into it
        Entity spring = main.Sim.Entities.First(e => e.Alive && e.Def.IsGeyser && (e.Pos - hq.Pos).LengthSquared < Fix.FromInt(100));
        main.World.Focus(main.World.At(hq.Pos));
        await Frames(2);
        await Click(Screen(main.World.At(spring.Pos)), MouseButton.Right);
        Tick(1);
        Check(workers.All(id => main.Sim.Get(id) is not { Order.Type: OrderType.Gather }), "a bare spring cannot be harvested");
        await Press(Key.B);
        await Press(Key.E);
        await Click(Screen(main.World.At(spring.Pos) + new Vector3(0.8f, 0, 0.6f)));
        Tick(900);
        await Frames(2);
        Check(main.Hud.Ready.Any(n => (n.At - spring.Pos).LengthSquared < Fix.One) && Heard("built"), "a finished building is announced where it stands");
        Entity[] wells = Mine(e => e.Def.IsRefinery && e.Complete);
        Check(wells.Length == 1 && wells[0].CellX == spring.CellX, "E places a refinery exactly on the spring");
        await Click(Screen(main.World.At(wells[0].Pos)), MouseButton.Right);
        bool hidden = false;
        for (int i = 0; i < 400; i++) { Tick(1); hidden |= Mine(e => e.Inside).Length == 1; }
        Check(hidden && main.Sim.Players[0].Gas > 0, $"right click on the refinery brings in Kirameki ({main.Sim.Players[0].Gas})");

        await Press(Key.A);
        await Click(Screen(Ground(28, 96)));
        Tick(1);
        Check(Mine(e => e.Order.Type == OrderType.AttackMove).Length > 0, "A then click attack-moves");
        await Press(Key.S);
        Tick(1);
        Check(Mine(e => e.Order.Type == OrderType.AttackMove).Length == 0, "S stops");
        await Click(main.Hud.ButtonAt(0));
        Check(main.Control.Mode == InputMode.Move && main.Control.Cards() is [{ Slot: 8 }], "the Move button waits for a target and leaves only Cancel");
        await Click(Screen(Ground(26, 97)));
        Tick(1);
        Check(Mine(e => e.Order.Type == OrderType.Move).Length > 0, "and a click sends the workers off");
        await Click(main.Hud.ButtonAt(1));
        Tick(1);
        Check(Mine(e => e.Order.Type == OrderType.Move).Length == 0, "the Stop button stops them");

        Entity chattini = main.Sim.SpawnNear(main.Data.Entities.First(d => d.Id == "chattini_wraith"), 0, GameSim.CellCenter(28, 96));
        float low = float.MaxValue, high = float.MinValue, ground = main.World.At(chattini.Pos).Y;
        for (ulong start = Time.GetTicksMsec(); Time.GetTicksMsec() - start < 3000;)
        {
            await Frames(1);
            float y = main.World.Center(chattini).Y - ground;
            low = Mathf.Min(low, y);
            high = Mathf.Max(high, y);
        }
        Check(low > 2 && high - low is > 0.3f and < 0.6f, $"Chattini hovers gently above the ground ({low:F2} to {high:F2})");
        // From one high bank to the other, over a wide stretch of river: never lower than over the banks.
        Entity ferry = main.Sim.SpawnNear(chattini.Def, 0, GameSim.CellCenter(33, 116));
        main.World.Focus(new Vector3(44, 0, 116));
        await Frames(3);
        float lowest = float.MaxValue;
        for (int x = 34; x <= 53; x++)
        {
            ferry.Pos = ferry.PrevPos = GameSim.CellCenter(x, 116);
            for (int i = 0; i < 12; i++) await Frames(1);
            lowest = Mathf.Min(lowest, main.World.Center(ferry).Y);
        }
        Check(lowest > 5.8f, $"a flyer does not sink over the river (lowest {lowest:F2}, banks at 6 and 3, river bed at {main.World.At(GameSim.CellCenter(44, 116)).Y:F2})");
        ferry.Alive = false;
        main.World.Focus(main.World.At(chattini.Pos));
        await Frames(2);
        await Click(Screen(main.World.Center(chattini)));
        Check(main.Control.Selection.SequenceEqual([chattini.Id]), "a flyer is selected by clicking on it in the air");
        Entity prey = main.Sim.SpawnNear(main.Data.Entities.First(d => d.Id == "pebble"), 1, GameSim.CellCenter(31, 96));
        bool laser = false;
        for (int i = 0; i < 40 && !laser; i++) { Tick(1); laser = main.World.HasLaser; }
        Check(laser && prey.Hp < prey.Def.MaxHp, "it shoots its laser at a ground target");

        // Orders on something blink around its feet
        prey = main.Sim.SpawnNear(prey.Def, 1, GameSim.CellCenter(31, 98));
        Tick(1);
        await Frames(2);
        await Click(Screen(main.World.Center(prey)), MouseButton.Right);
        Tick(1);
        Check(main.Control.Marked == prey.Id && chattini.Order.Type == OrderType.Attack && chattini.Order.Target == prey.Id, "right click on an enemy marks it and attacks it");
        await Frames(2);
        Check(main.Control.MarkOn(prey) is { R: > 0.9f, G: < 0.5f } && main.Control.MarkOn(chattini) == null, "with a red ring around the enemy only");
        prey.Alive = false;
        Entity friend = main.Sim.SpawnNear(prey.Def, 0, GameSim.CellCenter(31, 98));
        Tick(1);
        await Frames(2);
        await Click(Screen(main.World.Center(friend)), MouseButton.Right);
        Tick(1);
        Check(main.Control.Marked == friend.Id && chattini.Order.Type == OrderType.Move && chattini.Order.Target == friend.Id, "right click on a friend marks it and follows it");
        friend.Alive = false;
        await Click(Screen(Ground(28, 97)), MouseButton.Right);
        Tick(1);
        Check(main.Control.Marked == 0 && chattini.Order.Target == 0, "right click on the ground is an ordinary move");

        // Rally: workers go to work only when it is on a resource
        main.World.Focus(main.World.At(hq.Pos));
        await Frames(2);
        main.Control.Selection.Clear();
        main.Control.Selection.Add(hq.Id);
        Entity patch = main.Sim.Entities.Where(e => e.Alive && e.IsResource && !e.Def.IsGeyser).MinBy(e => (e.Pos - hq.Pos).LengthSquared.Raw)!;
        await Click(Screen(Ground(27, 100)), MouseButton.Right);
        await Click(Screen(main.World.At(patch.Pos)), MouseButton.Right);
        Tick(1);
        Check(hq.HasRally && main.Sim.Get(hq.RallyTarget) is { IsResource: true } && main.Control.Marked == hq.RallyTarget, "right click with the base on Penlight sends new workers there, fighters keep their own rally");
        await Frames(3);
        await Click(Screen(main.World.At(hq.Pos)), MouseButton.Right);
        Tick(1);
        Check(!hq.HasRally && hq.RallyTarget == 0, "right click on the base itself takes the rally away");

        // Groups, and an alarm to jump to
        Entity[] two = Mine(e => e.Def.IsWorker)[..2];
        main.Control.Selection.Clear();
        main.Control.Selection.Add(two[0].Id);
        await Press(Key.Key5, ctrl: true);
        main.Control.Selection.Clear();
        main.Control.Selection.Add(two[1].Id);
        await Press(Key.Key5, shift: true);
        main.Control.Selection.Clear();
        await Press(Key.Key5);
        Check(main.Control.Selection.Order().SequenceEqual(two.Select(e => e.Id).Order()), "Ctrl+5, then Shift+5 with another unit: 5 picks both");
        await Groups();
        await Explanations(hq);
        Entity scout = main.Sim.SpawnNear(prey.Def, 0, GameSim.CellCenter(80, 60)), foe = main.Sim.SpawnNear(prey.Def, 1, GameSim.CellCenter(82, 60));
        Tick(60);
        await Frames(3);
        Check(main.Hud.Alarms.Count > 0, "a unit under attack far away raises an alarm");
        Check(Heard("ping") && Heard("alarm"), "the alarm can be heard");
        await Press(Key.Space);
        await Frames(2);
        Check(main.World.OnScreen(GameSim.CellCenter(80, 60)), "Space jumps there");
        await Press(Key.Backspace);
        await Frames(2);
        Check(main.World.OnScreen(hq.Pos) && !main.World.OnScreen(GameSim.CellCenter(80, 60)), "Backspace goes home");
        Check(Centred(hq), "with the base in the middle");
        scout.Alive = foe.Alive = false;

        // Larvae, a better hatchery and a unit that evolves
        Tick(700);
        await Pick(hq);
        int eggs = hq.TrainQueue.Count, larvae = hq.Larvae;
        (main.Sim.Players[0].Minerals, main.Sim.Players[0].Gas) = (2000, 2000);
        await Click(main.Hud.ButtonAt(0));
        Check(main.Control.Mode == InputMode.Larvae && main.Control.Cards().Count == 9, "Select larvae shows all nine units");
        await Press(Key.E);
        await Press(Key.W);
        await Press(Key.Escape);
        Tick(1);
        Check(hq.TrainQueue.Count == eggs + 2 && hq.Larvae == larvae - 2, $"E and W turn two larvae into eggs ({larvae} to {hq.Larvae})");
        await Use("Abyssal Vault", "adv_lair");
        Tick(1);
        Check(hq.MorphTo != 0, "a card starts the upgrade to a Lair");
        Tick(2100);
        await Frames(2);
        Check(hq.Alive && hq.Def.Id == "adv_lair" && main.Control.IsSelected(hq.Id), "the Lair is ready and still selected");
        Entity den = main.Sim.PlaceStatic(main.Data.Entities.First(d => d.Id == "adv_den"), 0, 24, 96);
        for (int i = 0; i < 2; i++) main.Sim.SpawnNear(main.Data.Entities.First(d => d.Id == "novelite_balloon"), 0, GameSim.CellCenter(18, 92));
        Tick(4);
        await Pick(den);
        int gasBefore = main.Sim.Players[0].Gas;
        await Use("Spike Growth");
        Tick(1);
        Check(den.Research != 0 && main.Sim.Players[0].Gas == gasBefore - 200, "a card starts research");
        await Press(Key.Escape);
        Tick(1);
        Check(den.Research == 0 && main.Sim.Players[0].Gas == gasBefore, "Esc cancels it and returns the money");
        await Use("Spike Growth");
        Tick(1802);
        Check(!main.Control.Cards().Any(c => c.Text == "Spike Growth"), "finished research leaves the command card");
        Entity pebble = main.Sim.SpawnNear(main.Data.Entities.First(d => d.Id == "pebble"), 0, GameSim.CellCenter(22, 94));
        Tick(1);
        main.Control.Selection.Clear();
        main.Control.Selection.Add(pebble.Id);
        await Press(Key.Z);
        Tick(1);
        Check(pebble.MorphTo != 0, "Z lets a Pebble evolve");

        await Press(Key.F10);
        Check(main.Paused, "F10 pauses");
        await Press(Key.Escape);
        Check(!main.Paused, "Esc resumes");
        for (int i = 0; i < 40_000 && main.Sim.Winner == -1; i += 200) { Tick(200); await Frames(1); }
        Check(main.Sim.Winner == 1, "an idle player loses to the AI");
        Sounds();
        // In the battle behind the menu everybody looks at the other side, whoever fights whom
        for (int left = 0; left < 3; left++)
        {
            for (int i = 0; i == 0 || i < 40 && main.Sim.Players[0].Faction != left; i++) { main.ShowMenu(); await Frames(2); }
            int looks = 0;
            var away = new System.Collections.Generic.HashSet<string>();
            for (int n = 0; n < 60; n++)
            {
                for (int k = 0; k < 10; k++) main.TickOnce();
                await Frames(5);
                // Left of the line to the right and the other way round, or at most half a turn to one side of it. Whoever walks back to its place may look elsewhere, and so may the workers at the bases, far out of the picture
                foreach (Entity e in main.Sim.Entities.Where(e => e.Alive && e.IsUnit && e.Owner >= 0 && !e.Def.IsLaunched && e.Order.Type is not (OrderType.Move or OrderType.Gather)))
                {
                    looks++;
                    if (Math.Abs(Mathf.Wrap(main.World.Direction(e) - (e.Owner == 0 ? 0 : 4), -4, 4)) > 1) away.Add($"{e.Def.Id} {main.World.Direction(e)} at {e.Pos.X.Raw >> 16},{e.Pos.Y.Raw >> 16} {e.Order.Type}");
                }
            }
            Check(main.Sim.Players[0].Faction == left && looks > 1000 && away.Count == 0, $"behind the menu {main.Data.Factions[left].Id} and {main.Data.Factions[main.Sim.Players[1].Faction].Id} face each other ({looks} looks){(away.Count > 0 ? ", but not " + string.Join(", ", away) : "")}");
        }
        main.StartMatch(new Setup(1, 0, false));
        await Frames(3);
        Check(main.Sim.Tick < 24, "a second match starts from the menu");

        // Justice: an add-on, and a bunker with somebody in it
        main.Running = false;
        Put("jus_barracks", 26, 104);
        Entity factory = Put("jus_factory", 26, 98), bunker = Put("jus_bunker", 20, 94);
        (main.Sim.Players[0].Minerals, main.Sim.Players[0].Gas) = (1000, 1000);
        main.World.Focus(main.World.At(factory.Pos));
        Tick(4);
        await Pick(factory);
        await Press(Key.W);
        Tick(1);
        Check(factory.TrainQueue.Count == 0, "no Rosarian without the add-on");
        await Use("", "jus_machine");
        Tick(1);
        Check(main.Sim.AddonOn(factory) is { Complete: false }, "a card puts an add-on next to the factory");
        Entity marine = main.Sim.SpawnNear(main.Data.Entities.First(d => d.Id == "otomo_marine"), 0, GameSim.CellCenter(24, 97));
        Tick(1);
        main.Control.Selection.Clear();
        main.Control.Selection.Add(marine.Id);
        await Click(Screen(main.World.At(bunker.Pos)), MouseButton.Right);
        Tick(100);
        Check(marine.Container == bunker.Id, "right click on the bunker sends a marine in");
        await Pick(bunker);
        await Press(Key.D);
        Tick(1);
        Check(marine.Container == 0, "D lets everyone out");

        // Abilities, with real keys and clicks
        Player p = main.Sim.Players[0];
        Choose(marine);
        await Press(Key.P);
        await Frames(1);
        string first = main.Hud.Prompt;
        Pointer one = main.Control.Pointing;
        await Click(Screen(Ground(25, 95)));
        await Frames(1);
        Tick(1);
        Check(main.Control.Mode == InputMode.Patrol && marine.Order.Type != OrderType.Patrol && first.Contains("first") && main.Hud.Prompt.Contains("second") && one == Pointer.Patrol && main.Control.Pointing == Pointer.PatrolEnd,
            $"P then a click: the first point, and the second one is asked for ({first}, {main.Hud.Prompt})");
        await Click(Screen(Ground(25, 95)));
        Check(main.Control.Mode == InputMode.Patrol && main.Hud.Message.Contains("farther"), $"the same point again is no patrol ({main.Hud.Message})");
        await Click(Screen(Ground(30, 97)));
        await Frames(1);
        Tick(1);
        Check(marine.Order is { Type: OrderType.Patrol } walk && (int)(walk.Goal.X.Raw >> 16) is 24 or 25 && (int)(marine.Order.Home.X.Raw >> 16) is 29 or 30 && main.Control.Mode == InputMode.Normal && main.Hud.Prompt == "",
            "and a second click: patrol between the two");
        var told = new System.Collections.Generic.List<string>();
        foreach ((Key key, InputMode mode, Pointer look) in new[] { (Key.M, InputMode.Move, Pointer.Move), (Key.A, InputMode.Attack, Pointer.Attack), (Key.P, InputMode.Patrol, Pointer.Patrol) })
        {
            await Press(key);
            await Frames(1);
            if (main.Control.Mode != mode || main.Control.Pointing != look || main.Control.MouseDefaultCursorShape != Cursors.ShapeOf(look) || !main.Hud.Prompt.StartsWith("Select ")) told.Add($"{key}: {main.Hud.Prompt}");
            await Frames(3);
            if (main.Hud.Prompt == "") told.Add($"{key} is silent too soon");
        }
        await Press(Key.Escape);
        await Frames(1);
        Check(told.Count == 0 && main.Hud.Prompt == "" && main.Control.Pointing == Pointer.Arrow, $"every order says what the next click is for, and the mouse shows it ({string.Join(", ", told)})");
        Check(Enum.GetValues<Pointer>().Select(Cursors.ShapeOf).Distinct().Count() == Enum.GetValues<Pointer>().Length && Enum.GetValues<Pointer>().All(p => Cursors.Draw(p, 2).GetUsedRect().Size > new Vector2I(8, 16)),
            "every mouse pointer has a picture and a place of its own");
        await Press(Key.T);
        Tick(1);
        Check(marine.Stim == 0, "no Energy Drink before the research");
        Learn("up_stim");
        await Press(Key.T);
        Tick(1);
        Check(marine.Stim > 0 && marine.Hp < marine.Def.MaxHp, "T: Energy Drink");
        Learn("up_siege");
        Entity tank = Unit("rosarian", 20, 100), vessel = Unit("chattini_vessel", 22, 92), worker = Mine(e => e.Def.IsWorker)[0];
        vessel.Energy = Fix.FromInt(200);
        Tick(1);
        Choose(tank);
        await Press(Key.O);
        Tick(70);
        await Frames(2);
        Check(tank.Def.Id == "rosarian_siege" && main.Control.Cards().Any(c => c.Text == "Walk Mode"), "O: Artillery Mode, and the card to leave it");
        Choose(vessel);
        main.World.Focus(main.World.At(tank.Pos));
        await Frames(2);
        await Press(Key.D);
        Check(main.Control.Mode == InputMode.Cast, "D waits for a target");
        await Click(Screen(main.World.Center(tank)));
        Tick(200);
        Check(tank.Matrix > Fix.Zero && main.Control.Mode == InputMode.Normal, "a click puts the Barrier on it");
        tank.Hp = Fix.FromInt(100);
        Choose(worker);
        await Click(Screen(main.World.Center(tank)), MouseButton.Right);
        bool sparks = false, wound = false;
        for (int k = 0; k < 80; k++) { Tick(5); sparks |= main.World.Flies("star"); wound |= main.World.Flies("key") || main.World.Flies("cog"); }
        Check(tank.Hp > Fix.FromInt(110), "right click with a worker repairs a machine");
        Check(sparks && !wound, $"with the wrench and sparks, and not with the key of an Otomo Medic ({sparks}, {wound})");
        Put("jus_hq", 30, 102);   // add-ons only work next to what they belong to
        Entity comsat = Put("jus_comsat", 34, 104);
        comsat.Energy = Fix.FromInt(100);
        Tick(4);
        Choose(comsat);
        await Press(Key.E);
        Rect2 map = main.Hud.MinimapArea;
        await Click(map.Position + map.Size * 0.75f);
        Tick(1);
        Check(main.Sim.Zones.Count == 1 && main.Sim.Zones[0].Pos.X > Fix.FromInt(85), "E, then a click on the minimap: Searchlight");
        Tick(300);
        // The Final Verdict, from a silo to the ground
        p.Minerals = p.Gas = 1000;
        for (int i = 0; i < 2; i++) Put("jus_supply", 30 + i * 3, 110);
        Put("jus_hq", 30, 94);   // a silo needs its Hall
        Entity silo = Put("jus_silo", 34, 96), ghost = Unit("otomo_ghost", 30, 92), victim = Unit("pebble", 36, 92, 1);
        victim.Order = new Order { Type = OrderType.Hold };
        Tick(4);
        Choose(silo);
        await Press(Key.Q);
        Tick(1502);
        Check(silo.Loaded, "Q builds a Final Verdict in the silo");
        victim = Unit("pebble", 36, 92, 1);   // the first one was shot meanwhile
        victim.Cooldown = ghost.Cooldown = 100_000;
        ghost.Order = victim.Order = new Order { Type = OrderType.Hold };
        Choose(ghost);
        main.World.Focus(main.World.At(ghost.Pos));
        await Frames(2);
        await Press(Key.N);
        await Click(Screen(Ground(37, 91)));
        Tick(8);
        int struck = victim.Id;   // the slot of a dead unit is used again, its id is not
        Check(main.Sim.Zones.Any(z => z.Type == ZoneType.Nuke) && !silo.Loaded, "N, then a click: the Final Verdict is launched");
        for (int i = 0; i < 40; i++) { Tick(9); await Frames(1); }
        Check(main.Sim.Get(struck) == null, "and it lands");

        await Moving();

        // Pause, back to the menu, and into a new match
        while (!main.Hud.OverlayShown) await Press(Key.Escape);
        await Click(Middle("RESUME"));
        Check(!main.Paused && !main.Hud.OverlayShown, "Esc or F10 pauses, RESUME goes on");
        await Press(Key.Escape);
        await Click(Middle("MAIN MENU"));
        await Frames(3);
        await Click(Middle("HOW TO PLAY"));
        await Press(Key.Escape);
        await Click(Middle("PLAY"));
        await Click(Middle("DUET"));
        await Click(Middle("JUSTICE"));
        await Click(Middle("EASY"));
        await Click(Middle("PLAY JUSTICE"));
        await Frames(3);
        Check(!main.Demo && main.Sim.Tick < 200 && main.Mirror && main.Sim.Players[0].Faction == 1 && Main.Level == AiLevel.Easy && main.Hud != null, "the menu starts Justice against an easy Justice");

        // Quick save, save with a name, load
        main.Running = main.Control.EdgeScroll = false;
        Check(Archive.List(false).Count is > 0 and <= Archive.AutoSlots && Archive.List(false).All(e => e.Info.Kind == "auto" && e.Fits) && Archive.List(true).Count == 1, $"the match before left automatic saves and a replay ({Archive.List(false).Count}, {Archive.List(true).Count})");
        foreach (Archive.Entry e in Archive.List(false)) Archive.Delete(e);
        Entity[] crew = Mine(e => e.Def.IsWorker);
        Tick(500);
        await Frames(2);
        main.Control.Selection.Clear();
        main.Control.Selection.AddRange(crew.Select(e => e.Id));
        await Press(Key.Key1, true);
        await Press(Key.F5);
        Check(Archive.List(false) is [{ Info: { Kind: "quick", Ticks: var quick } }] && quick == main.Sim.Tick, "F5 makes a quick save");
        main.Send(new Command { Player = 0, Type = CommandType.Move, Units = [.. crew.Select(e => e.Id)], Pos = GameSim.CellCenter(64, 64) });
        Tick(200);
        main.World.Focus(new Vector3(60, 0, 70));
        await Frames(2);
        ulong saved = main.Sim.Hash();
        (int tick, Vector3 camera) = (main.Sim.Tick, main.World.Where.At);
        await Press(Key.Escape);
        await Click(Middle("SAVE GAME"));
        foreach (char c in "My 1") main.GetViewport().PushInput(new InputEventKey { Unicode = c, Keycode = (Key)char.ToUpperInvariant(c), Pressed = true });
        await Click(Middle("SAVE"));
        Check(!main.Paused && !main.Hud.OverlayShown && Archive.List(false).Count == 2, "saved from the pause menu, back in the battle");
        Tick(300);
        await Press(Key.Escape);
        await Click(Middle("LOAD GAME"));
        await Click(Shown().OfType<Label>().First(l => l.Text == "SAVE") is var row ? row.GetGlobalTransformWithCanvas() * (row.Size / 2) : default);
        string name = Archive.List(false).First(e => e.Info.Kind == "save").Info.Name;
        Check(name == "My 1", $"under the name that was typed ({name})");
        await Click(Middle("LOAD"));
        await Frames(3);
        main.Running = false;
        while (main.Sim.Tick < tick) Tick(1);
        Check(main.Sim.Tick >= tick && main.Sim.Tick < tick + 9 && !main.Paused, $"{name}: loaded at tick {main.Sim.Tick} of {tick}");
        MatchFile copy = Archive.Read(Archive.List(false).First(e => e.Info.Kind == "save").Path);
        Check(copy.Info.Hash == saved && copy.Log.Count == 1 && copy.Info.Picture.Length > 100, $"the file holds what was there ({copy.Info.Picture.Length} bytes of picture)");
        main.LoadGame(copy);
        main.Running = main.Control.EdgeScroll = false;
        await Frames(2);
        Check(main.Sim.Hash() == saved && main.World.Where.At.DistanceTo(camera) < 0.1f, $"the same moment, seen from the same place ({main.Sim.Hash() == saved}, {main.World.Where.At} {camera})");
        await Press(Key.Key1);
        Check(main.Control.Selection.Count == crew.Length, "groups are back as well");
        while (main.Sim.Tick % (3 * 60 * 24) != 0) Tick(1);
        Check(Archive.List(false).Count(e => e.Info.Kind == "auto") > 0 && Archive.Problem == "", $"the game saves by itself {Archive.Problem}");
        ulong late = main.Sim.Hash();
        int until = main.Sim.Tick;
        Tick(100);
        await Press(Key.Escape);
        await Click(Middle("MAIN MENU"));
        await Frames(3);

        // The replay of all that
        await Click(Middle("REPLAYS"));
        await Click(Middle("WATCH"));
        await Frames(2);
        Check(main.Replay is { } film && film.End == until + 100 && main.Demo && main.Sim.Tick < 100, "the last match can be watched");
        await Click(Middle("8X"));
        int began = main.Sim.Tick;
        await Frames(20);
        Check(main.Speed == 8 && main.Sim.Tick > began, "eight times as fast");
        await Press(Key.Space);
        began = main.Sim.Tick;
        await Frames(5);
        Check(main.Held && main.Sim.Tick == began, "space holds it");
        var line = (TimeLine)Shown().First(c => c is TimeLine);
        ulong clock = Time.GetTicksMsec();
        await Click(line.Spot(2000));
        while (main.Jumping >= 0) await Frames(1);
        Check(Math.Abs(main.Sim.Tick - 2000) < 30, $"a click on the line jumps to {main.Sim.Tick} in {Time.GetTicksMsec() - clock} ms");
        main.JumpTo(until);
        while (main.Jumping >= 0) await Frames(1);
        Check(main.Sim.Tick == until && main.Sim.Hash() == late, "and everything is as it was in the match");
        main.JumpTo(700);
        main.JumpTo(until + 90);   // the first one is given up
        while (main.Jumping >= 0) await Frames(1);
        main.Send(new Command { Player = 0, Type = CommandType.Stop, Units = [.. crew.Select(e => e.Id)] });
        await Press(Key.Space);
        for (int i = 0; i < 300 && !main.Hud.OverlayShown; i++) await Frames(1);
        Check(main.Hud.OverlayShown && main.Sim.Tick == until + 100, "it stops at the end");
        await Click(Middle("VIEW MAP"));
        Check(!main.Hud.OverlayShown, "the menu makes way");
        await Press(Key.Escape);
        await Click(Middle("WATCH AGAIN"));
        while (main.Jumping >= 0) await Frames(1);
        Check(main.Hud.OverlayShown == false && main.Sim.Tick < 200, "once more from the beginning");
        await Press(Key.Escape);
        await Click(Middle("MAIN MENU"));
        await Frames(3);
        int films = Archive.List(true).Count;
        await Click(Middle("REPLAYS"));
        await Click(Middle("DELETE"));
        await Click(Middle("REALLY DELETE?"));
        Check(films == 2 && Archive.List(true).Count == 1, $"replays are kept once and can be deleted ({films})");
        await Press(Key.Escape);

        // Two against two on the map for four
        await Click(Middle("PLAY"));
        await Click(Middle("TWO TEAMS"));
        await Click(Middle("QUARTET"));
        await Click(Middle("RANDOM"));
        await Click(Middle("PLAY ADVENT"));
        await Frames(3);
        main.Running = false;
        Check(main.Sim.Players.Length == 4 && main.Sim.Map.Size == 192 && main.Sim.Allied(0, 1) && main.Sim.Hostile(0, 2) && main.Sim.Hostile(1, 3), "two teams of two on a bigger map");
        Check(main.SideOf(0) == 0 && Enumerable.Range(0, 4).Select(main.SideOf).Distinct().Count() == 4, "four colours, blue for the player");
        Entity home = Mine(e => e.Def.IsHq)[0];
        (int hx, int hy) = (home.CellX + (home.CellX < 96 ? 9 : -6), home.CellY + 2);
        Entity pup = Unit("ruffian", hx, hy), mate = Unit("otomo_marine", hx, hy + 4, 1), rival = Unit("otomo_medic", hx, hy - 4, 2);
        main.World.Focus(main.World.At(pup.Pos));
        Tick(4);
        await Frames(2);
        Choose(pup);
        await Click(Screen(main.World.Center(mate)), MouseButton.Right);
        Tick(1);
        Check(pup.Order.Type == OrderType.Move && pup.Order.Target == mate.Id, $"right click on an ally's unit goes with it ({pup.Order.Type})");
        await Press(Key.A);
        await Click(Screen(main.World.Center(mate)));
        Tick(1);
        Check(pup.Order.Type == OrderType.AttackMove, "an ally cannot be attacked");
        await Click(Screen(main.World.Center(rival)), MouseButton.Right);
        Tick(1);
        Check(pup.Order.Type == OrderType.Attack && pup.Order.Target == rival.Id, "but the enemy can");
        await Click(main.Hud.MinimapArea.Position + main.Hud.MinimapArea.Size * new Vector2(0.75f, 0.25f));
        await Frames(2);
        Vector3 there = main.World.GroundAt(main.Control.Size / 2);
        Check(Mathf.Abs(there.X - 144) < 4 && Mathf.Abs(there.Z - 48) < 12, $"the minimap covers the whole map ({there.X:F0},{there.Z:F0})");
        void Raze(int who) { foreach (Entity e in main.Sim.Entities.Where(e => e.Alive && e.IsBuilding && e.Owner == who).ToArray()) e.Alive = false; }
        Raze(0);
        Tick(2);
        Check(main.Sim.Players[0].Defeated && main.Sim.Winner == -1 && !main.Hud.OverlayShown, "without buildings the player is out, but the ally fights on");
        Raze(1);
        main.Running = true;
        for (int i = 0; i < 300 && !main.Hud.OverlayShown; i++) await Frames(1);
        Check(main.Sim.Winner >= 2 && main.Hud.OverlayShown, "both out: the other team wins");

        // Eight, everybody alone
        main.StartMatch(new Setup(0, Setup.Random, false, MapKind.GrandLive, 8));
        await Frames(3);
        main.Running = false;
        Check(main.Sim.Players.Length == 8 && Enumerable.Range(1, 7).All(o => main.Sim.Hostile(0, o)) && main.Mirror, "eight players, all against all");
        Tick(300);
        Raze(3);
        Tick(1);
        Check(main.Sim.Players[3].Defeated && !main.Hud.OverlayShown, "somebody else is eliminated");
        Raze(0);
        main.Running = true;
        await Frames(6);
        Check(main.Hud.OverlayShown && main.Paused && main.Sim.Winner == -1, "the player is out, the match is not over");
        await Click(Middle("KEEP WATCHING"));
        int then = main.Sim.Tick;
        await Frames(20);
        Check(main.Demo && !main.Hud.OverlayShown && main.Sim.Tick > then, "and can be watched to the end");
        main.ShowMenu();
        await Frames(5);
        Check(main.Sim.Map.Size == 128 && Shown().Any(c => c is Button { Text: "PLAY" }), "back to the menu from the largest map");
        await Diary();
    }

    /// <summary>What the log says, and what the player sees after something went wrong.</summary>
    private async Task Diary()
    {
        static string Text(string file) { using var r = new System.IO.StreamReader(new System.IO.FileStream(file, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite)); return r.ReadToEnd(); }
        string log = Text(Journal.File);
        Check(log.Contains("Match: Duet, advent, justice") && log.Contains("Loaded: ") && log.Contains("Replay: ") && log.Contains("saving (auto)") && log.Contains("saving (quick)") && log.Contains("units/buildings"), "the log knows what was played");
        Check(!log.Contains("ERROR"), "and nothing of any error");
        string home = System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile);
        Journal.Write($"Test of folders: {home}\\one, {home.Replace('\\', '/')}/two");
        Check(Text(Journal.File) is var folders && folders.Contains("Test of folders: (home)\\one, (home)/two") && !folders.Contains(home, System.StringComparison.OrdinalIgnoreCase), "nor of the name of the person who plays");

        main.StartMatch(new Setup(0, 1, false));
        main.Running = false;
        await Frames(3);
        Tick(30 * 24);
        int saves = Archive.List(false).Count, replays = Archive.List(true).Count;
        Player second = main.Sim.Players[1];
        main.Sim.Players[1] = null!;   // no tick can get past this
        main.Running = true;
        main.TickOnce();
        main.Sim.Players[1] = second;
        await Frames(3);
        Check(!main.Running && main.Hud.OverlayShown && Shown().OfType<Label>().Any(l => l.Text == "SOMETHING WENT WRONG") && Shown().Any(c => c is Button { Text: "LOAD GAME" }), "an error in the rules stops the match and says so");
        Tidy("the window after an error");
        Check(Text(Journal.File) is var now && now.Contains("ERROR in the rules, tick 720: System.NullReferenceException") && now.Contains("at Game.Sim.Sim."), "the log knows where it was");
        main.ShowMenu();
        await Frames(3);
        Check(Archive.List(false).Count == saves && Archive.List(true).Count == replays, "a broken match is not saved");

        string file = System.IO.Path.Combine(Journal.Folder, "test.log");
        System.IO.File.WriteAllText(file, "20:00:00  Match: Encore\n");
        Check(Journal.Broken(file) && !Journal.Broken(Journal.File), "a log without its last line comes from a crash, but not that of a game that still runs");
        System.IO.File.WriteAllText(file, "20:00:00  Match: Encore\n20:00:01  Closed normally\nWARNING: something\n");
        Check(!Journal.Broken(file), "and one with it does not");
        System.IO.File.Delete(file);
        Journal.Crashed = Journal.File;
        main.ShowMenu();
        await Frames(3);
        Check(Shown().OfType<Label>().Any(l => l.Text.StartsWith("The game did not close")) && Middle("LOG FOLDER") is var at && at.X > main.Control.Size.X / 2 && at.Y < main.Control.Size.Y / 3, "after a crash the menu says so, in the upper right corner");
        Tidy("the menu after a crash");
        main.GetWindow().Size = new Vector2I(1280, 720);
        await Frames(3);
        Tidy("the same in a small window");
        await Click(Middle("OK"));
        Check(Journal.Crashed == "" && !Shown().Any(c => c is Button { Text: "LOG FOLDER" }), "until the player has seen it");
        await Click(Middle("SETTINGS"));
        Check(Shown().Any(c => c is Button { Text: "LOG FOLDER" }), "the settings lead to the log as well");
        Tidy("the settings in a small window");
        await Press(Key.Escape);
        foreach (string way in (string[])["PLAY", "WATCH AI VS AI"])
        {
            await Click(Middle(way));
            await Frames(3);
            Tidy($"the maps after {way} in a small window");
            if (way == "PLAY")
            {
                await Press(Key.Enter);
                await Frames(3);
                Check(Shown().Any(c => c is Button { Text: "PLAY PROMISE" }), "Enter on a map leads to the factions");
                Tidy("the factions in a small window");
                await Click(Middle("BACK"));
                await Rivals();
                await Click(Middle("PLAY"));
                await Frames(3);
            }
            await Click(Middle("BACK"));
        }
        await Click(Middle("SETTINGS"));
        await Press(Key.Escape);
        await Click(Middle("HOW TO PLAY"));
        foreach (Vector2I size in (Vector2I[])[new(1280, 720), new(1600, 900)])
        {
            main.GetWindow().Size = size;
            await Frames(3);
            Vector2 tab = Middle("BASICS");
            foreach (string sheet in (string[])["MOUSE AND KEYS", "WORDS", "BASICS"])
            {
                await Click(Middle(sheet));
                await Frames(3);
                Tidy($"HOW TO PLAY, {sheet}, in a window of {size.X}");
                Check(Middle("BASICS") == tab, "and the tabs stay where they are");
            }
        }
        await Press(Key.Escape);
        Check(Shown().Any(c => c is Button { Text: "TUTORIAL" }), "Esc goes back to the title");

        // Files that a crash or a full disk has left behind
        Archive.Flush();
        byte[] whole = System.IO.File.ReadAllBytes(System.IO.Directory.GetFiles(Archive.Folder(false), "*.save")[0]);
        var broken = new System.Collections.Generic.List<string>();
        for (int i = 0; i < 24; i++)
        {
            byte[] bad = (byte[])whole.Clone();
            if (i < 8) bad = bad[..(bad.Length * i / 8)]; else for (int k = 0; k < 40; k++) bad[(i - 8) * 5 + k * (i % 3 + 1)] ^= (byte)(k * 37 + i);
            broken.Add(System.IO.Path.Combine(Archive.Folder(false), $"broken{i}.save"));
            System.IO.File.WriteAllBytes(broken[^1], bad);
        }
        int good = Archive.List(false).Count;
        await Click(Middle("LOAD"));
        await Frames(3);
        Check(good >= saves && Shown().Any(c => c is Button { Text: "OPEN FOLDER" }), $"the page of saved games opens in spite of damaged files ({good} of {saves + broken.Count} can be read)");
        foreach (string f in broken) System.IO.File.Delete(f);
        main.ShowMenu();
        await Frames(3);

        // Every computer player has a faction of its own, chosen one by one or for all opponents at once. Begins on the page of maps, ends on the title
        async Task Rivals()
        {
            string[] names = ["ADVENT", "JUSTICE", "PROMISE", "RANDOM"];
            Button[] Seats() => [.. Shown().OfType<Button>().Where(b => !b.ToggleMode && names.Contains(b.Text.Trim()))];
            string Chosen() => string.Join("", Seats().Select(b => b.Text.Trim()[0]));
            string All() => string.Join("", Shown().OfType<Button>().Where(b => b.ToggleMode && b.ButtonPressed && names.Contains(b.Text)).Select(b => b.Text[0]));
            async Task Turn_(int seat, MouseButton button = MouseButton.Left) { Button b = Seats()[seat]; await Click(b.GetGlobalTransformWithCanvas() * (b.Size / 2), button); }
            string Played() => string.Join("", main.Sim.Players.Skip(1).Select(p => names[p.Faction][0]));

            await Click(Middle("DUET"));
            await Frames(3);
            Check(Seats().Length == 0 && Shown().Any(c => c is Label { Text: "OPPONENT" }), "one opponent needs only one choice");
            await Click(Middle("BACK"));
            await Click(Middle("FREE FOR ALL"));
            await Click(Middle("GRAND LIVE"));
            await Frames(3);
            await Click(Middle("RANDOM"));
            Check(Chosen() == "RRRRRRR" && All() == "R", $"seven opponents, all random ({Chosen()}, {All()})");
            Tidy("the factions with seven opponents in a small window");
            await Click(Middle("ADVENT"));
            Check(Chosen() == "AAAAAAA" && All() == "A", $"one click gives all of them the same faction ({Chosen()}, {All()})");
            await Turn_(2);
            await Turn_(4); await Turn_(4);
            await Turn_(6, MouseButton.Right);
            Check(Chosen() == "AAJAPAR" && All() == "", $"a click changes only one of them, a right click goes back ({Chosen()}, {All()})");
            Color[] colours = [.. Seats().Select(b => b.GetChild<ColorRect>(1).Color)];
            await Click(Middle("BACK"));
            await Click(Middle("GRAND LIVE"));
            await Frames(3);
            Check(Chosen() == "AAJAPAR", "and it stays when the player goes back to the maps");
            await Click(Middle("PLAY PROMISE"));
            await Frames(3);
            main.Running = false;
            Check(main.Sim.Players[0].Faction == 2 && Played()[..6] == "AAJAPA" && colours.SequenceEqual(Enumerable.Range(1, 7).Select(p => Ui.Sides[main.SideOf(p)])), $"the match has these factions in these colours ({Played()})");
            main.PlayAgain();
            await Frames(3);
            main.Running = false;
            Check(Played()[..6] == "AAJAPA", "the next match has them as well");

            main.ShowMenu("maps");
            await Frames(3);
            await Click(Middle("TWO TEAMS"));
            await Click(Middle("GRAND LIVE"));
            await Frames(3);
            Check(Chosen() == "APARRRR" && Shown().Any(c => c is Label { Text: "  ALLIES" }), $"four opponents and three allies ({Chosen()})");
            Tidy("the factions with allies in a small window");
            await Click(Middle("JUSTICE"));
            await Turn_(4);
            Check(Chosen() == "JJJJARR", $"the choice for all opponents leaves the allies alone ({Chosen()})");
            await Click(Middle("PLAY ADVENT"));
            await Frames(3);
            main.Running = false;
            Check(Played() is var who && who[0] == 'A' && who[3..] == "JJJJ" && main.Sim.Allied(0, 3) && main.Sim.Hostile(0, 4), $"and so it is in the match ({Played()})");
            main.ShowMenu();
            await Frames(3);
        }

        // Buttons and lines of text are all inside the window, and none lies on another. What is written on a card stays on the card.
        void Tidy(string what)
        {
            (string Name, Rect2 At, Control It)[] all = [.. Shown().Where(c => c is Button || c is Label { Text: not "" }).Where(c => c.GetParent() is not Button)
                .Select(c => (c is Button b ? b.Text : ((Label)c).Text, c.GetGlobalTransformWithCanvas() * new Rect2(Vector2.Zero, c.Size), c))];
            var window = new Rect2(Vector2.Zero, main.Control.Size);
            string outside = string.Join(", ", all.Where(a => !window.Encloses(a.At) || all.Any(b => b.It is Button && b.It.IsAncestorOf(a.It) && !b.At.Encloses(a.At))).Select(a => $"{a.Name} {a.At}")), over = string.Join(", ", all.SelectMany((a, i) => all.Skip(i + 1).Where(b => a.At.Grow(-1).Intersects(b.At.Grow(-1)) && !a.It.IsAncestorOf(b.It) && !b.It.IsAncestorOf(a.It)).Select(b => $"{a.Name} {a.At} on {b.Name} {b.At}")));
            string cut = string.Join(", ", Shown().OfType<Label>().Where(l => l.ClipText && l.Text != "" && l.GetThemeFont("font").GetStringSize(Speech.In(l.Text), HorizontalAlignment.Left, -1, l.GetThemeFontSize("font_size")).X > l.Size.X).Select(l => l.Text));
            if (cut != "") GD.Print($"cut: {cut}");
            string covered = string.Join(", ", Shown().OfType<Button>().Where(b => b.Text is not ("" or "OK") && b.GetChildCount() > 0 && b.GetChild(0) is TextureRect && Ui.Before(b) < Ui.LightRoom).Select(b => $"{b.Atr(b.Text)} {Ui.Before(b)}"));
            Check(covered == "", $"{what}: the penlight has room next to the words {covered}");
            Check(all.Length > 2 && outside == "" && over == "", $"{what}: everything has its place{(outside != "" ? "; outside: " + outside : "")}{(over != "" ? "; " + over : "")}");
        }
    }

    private Control[] Shown() => [.. main.GetTree().Root.FindChildren("*", "Control", true, false).OfType<Control>().Where(c => c.IsVisibleInTree())];

    /// <summary>In the middle from left to right, and of what the console leaves free from top to bottom.</summary>
    private bool Centred(Entity e) => main.World.ToScreen(main.World.At(e.Pos)) is var at && Math.Abs(at.X / main.Control.Size.X - 0.5f) < 0.01f && Math.Abs(at.Y / main.Control.Size.Y - 0.37f) < 0.04f;

    /// <summary>The button with this text, or a label that begins with it. skip: when there are more of them.</summary>
    private Control Find(string text, int skip = 0)
    {
        Control[] shown = Shown();
        return shown.OfType<Button>().Where(b => b.Text == text).Skip(skip).FirstOrDefault() ?? (Control)shown.OfType<Label>().First(l => l.Text.StartsWith(text + " "));
    }

    private Vector2 Middle(string text, int skip = 0) => Find(text, skip) is var b ? b.GetGlobalTransformWithCanvas() * (b.Size / 2) : default;

    private async Task Pick(Entity e)
    {
        main.Control.Selection.Clear();
        main.World.Focus(main.World.At(e.Pos));
        await Frames(2);
        await Click(Screen(main.World.At(e.Pos)));
        Check(main.Control.Selection.SequenceEqual([e.Id]), $"click selects {e.Def.Id} ({main.Control.Mode}, {string.Join(' ', main.Control.Selected().Select(s => s.Def.Id))})");
    }

    /// <summary>Presses the key that a card on screen shows, found by its text or its picture.</summary>
    private async Task Use(string text, string shows = "")
    {
        Card? card = main.Control.Cards().FirstOrDefault(c => shows != "" ? c.Shows == shows : c.Text.StartsWith(text));
        if (card == null || !card.Enabled) { Check(false, $"card {text}{shows} is there ({card?.Tip})"); return; }
        await Press(card.Key);
    }

    private static bool Heard(string sound) => Sound.Played.ContainsKey(sound);

    /// <summary>The pictures of the groups above the small map. Group 5 is there already.</summary>
    private async Task Groups()
    {
        await Frames(2);
        Check(Enumerable.Range(0, 10).Where(n => main.Hud.GroupAt(n) != null).SequenceEqual([5]), "group 5 has a picture, and no other number");
        Entity[] pack = [.. Enumerable.Range(0, 5).Select(i => Unit("ruffian", 30 + i, 104)), Unit("jailbird", 30, 106), Unit("jailbird", 32, 106)];
        Choose(pack);
        await Press(Key.Key2, ctrl: true);
        Check(main.Control.Crew(2).Length == 7 && PlayerControl.Face(main.Control.Crew(2)).Id == "jailbird", "two Jailbirds (4 supply) stand for a group with five Ruffians (2.5)");
        Entity[] more = [.. Enumerable.Range(0, 4).Select(i => Unit("ruffian", 34 + i, 106))];
        Choose(more);
        await Press(Key.Key2, shift: true);
        pack = [.. pack, .. more];
        Check(PlayerControl.Face(main.Control.Crew(2)).Id == "ruffian", "with four Ruffians more (4.5) it is a Ruffian");
        main.Control.Selection.Clear();
        await Frames(2);
        Rect2 map = main.Hud.MinimapArea;
        Vector2 at = main.Hud.GroupAt(2) ?? default, other = main.Hud.GroupAt(5) ?? default;
        Check(at.X < other.X && other.X < map.End.X && at.Y < map.Position.Y && at.Y == other.Y, $"the pictures stand above the small map in the order of their numbers ({at}, {other}, {map})");
        await Click(at);
        Check(main.Control.Selection.Order().SequenceEqual(pack.Select(e => e.Id).Order()), $"a click on the picture picks the group ({main.Control.Selection.Count})");
        await Seconds(0.5);
        main.World.Focus(new Vector3(100, 0, 20));
        await Click(at);
        Check(!main.World.OnScreen(pack[0].Pos), "one click leaves the view where it is");
        await Click(at);
        Check(main.World.OnScreen(pack[0].Pos), "two clicks go there");
        Entity foe = Unit("otomo_marine", 40, 104, 1);
        Choose(foe);
        await Press(Key.Key2, ctrl: true);
        Check(main.Control.Crew(2).Length == pack.Length, "an enemy cannot be put into a group");
        pack[0].Owner = 1;
        Check(main.Control.Crew(2).Length == pack.Length - 1, "who changes sides is out of it");
        main.Control.Selection.Clear();
        foreach (Entity e in pack.Append(foe)) { e.Hp = Fix.Zero; e.Alive = false; }
        await Frames(2);
        Check(main.Hud.GroupAt(2) == null && main.Hud.GroupAt(5) == at, "nobody is left: the picture goes, and the next one moves up");
        async Task Seconds(double s) { ulong end = Time.GetTicksMsec() + (ulong)(s * 1000); while (Time.GetTicksMsec() < end) await Frames(1); }
    }

    /// <summary>The boxes that say what a word means.</summary>
    private async Task Explanations(Entity hq)
    {
        async Task<string> At(string where) { main.Hud.PointAt(where); await Frames(3); return string.Join(' ', main.Hud.Explained.Select(w => w.Name)); }
        Choose(hq);
        Check(await At("0") == "Hatchling", $"the button for hatchlings explains them ({await At("0")})");
        await Press(Key.Q);
        Check(await At("0") == "Supply Penlight", $"a unit with a price: what supply and Penlight are ({await At("0")})");
        Settings.WordHelp = false;
        Check(await At("0") == "", "KEYWORD TIPS off: nothing");
        foreach ((string word, Control[] parts) in main.Hud.Purse)
        {
            Vector2 at = parts[0].GetGlobalRect().GetCenter();
            Check(await At($"{(int)at.X},{(int)at.Y}") == word, $"but {word} at the top right is always explained");
        }
        Settings.WordHelp = true;
        main.Hud.PointAt("");
        await Press(Key.Escape);
        string In(string text) => string.Join(' ', Words.In(text).Select(w => w.Name));
        if (Speech.Vietnamese) Translated();
        if (Speech.Vietnamese) Check(In("Trinh sát: làm lộ quân tàng hình") == "Lookout Hidden" && In("Cần điện từ Pha Lê Hy Vọng ở gần") == "Power" && In("Ẩn dưới đất. Bị giật điện, ít giáp") == "Hidden Armor" && In("Sửa máy và công trình") == "Mascots and machines"
            && In("Phải đặt lên Suối Kirameki. Công nhân khai thác Kirameki từ đây") == "Kirameki", "words are found where they mean what is explained, and only there");
        else Check(In("Lookout: reveals hidden units") == "Lookout Hidden" && In("Needs power from a Hope Crystal nearby") == "Power" && In("+50 maximum energy for Bookwyrms") == "Energy" && In("Chattini Scientists learn Power Cut") == "" && In("+2 sight for Hooman Lookouts") == ""
            && In("Must be placed on a Kirameki Spring. Workers harvest Kirameki from it") == "Kirameki", "words are found where they mean what is explained, and only there");
        // Names have a colour for what they are, and a word inside a name is not explained
        string Marked(string text) => string.Join('|', Words.Marks(text).Select(m => text.Substring(m.From, m.Length) + (m.Tint == Words.Unit ? " u" : m.Tint == Words.Building ? " b" : m.Tint == Words.Skill ? " s" : " w")));
        string seen = Speech.Vietnamese ? Marked(Speech.In("Produces: Otomo Rifleman, Otomo Flamer") + "\n" + Speech.In("Unlocks: Rose Bunker, Sundial") + "\n" + Speech.In("Researches: Halo Shields, Otomo Gear") + "\n" + Speech.In("+2 sight for Novelite Balloons") + "\n" + Speech.In("Shield"))
            : Marked("Produces: Otomo Riflemen, Otomo Flamer\nUnlocks: Rose Bunker, Sundial\nResearches: Halo Shields, Otomo Gear\n+2 sight for Novelite Balloons\nShield");
        Check(seen == (Speech.Vietnamese ? "Otomo Súng Trường u|Otomo Phun Lửa u|Lô Cốt Hoa Hồng b|Đồng Hồ Mặt Trời b|Khiên Hào Quang s|Trang Bị Otomo s|Khinh Khí Cầu Novelite u|Khiên w"
            : "Otomo Riflemen u|Otomo Flamer u|Rose Bunker b|Sundial b|Halo Shields s|Otomo Gear s|Novelite Balloons u|Shield w"), $"names in tooltips have their colours ({seen})");
        foreach (Word w in Words.All)
            if (w.Icon != "" && !ResourceLoader.Exists($"res://art/{w.Icon}.png") || Enumerable.Range(-1, 4).Any(f => Words.About(w, main.Data, f) is var s && (s.Contains('{') || s.Length > 150))) Check(false, $"the word {w.Name} has a picture and a text");
        main.Control.Selection.Clear();
    }

    /// <summary>Every unit and every ability has a sound file, and what the player cannot see is silent.</summary>
    private void Sounds()
    {
        Vector3 here = main.World.At(GameSim.CellCenter(27, 102));
        main.World.Focus(here);
        int before = Sound.Played.Values.Sum();
        Sound.Event(main, new SimEvent { Type = SimEventType.Attack, Def = main.Data.Entities.First(d => d.Id == "rosarian_siege") }, main.World.At(GameSim.CellCenter(110, 20)));
        Check(Sound.Played.Values.Sum() == before, "a shot far from the camera is silent");
        foreach (EntityDef d in main.Data.Entities.Where(d => d.Armed)) Sound.Event(main, new SimEvent { Type = SimEventType.Attack, Def = d }, here);
        foreach (EntityDef d in main.Data.Entities.Where(d => d.Faction >= 0)) { Sound.Speak(d, false, 1, 0); Sound.Speak(d, true, 1, 0); Sound.Event(main, new SimEvent { Type = SimEventType.Death, Def = d }, here); }
        foreach (AbilityDef a in main.Data.Abilities) Sound.Event(main, new SimEvent { Type = SimEventType.Cast, What = a.Index, Def = main.Data.Entities[0] }, here);
        foreach (string s in Sound.Played.Keys) if (!ResourceLoader.Exists($"res://art/sfx/{s}.wav")) Check(false, $"sound file {s}");
        Check(Sound.Played.Count > 40, $"many different sounds ({Sound.Played.Count})");
        int volume = Sound.Volume;
        Sound.Volume = 0;
        Check(AudioServer.IsBusMute(AudioServer.GetBusIndex("SFX")), "sound can be turned off");
        Sound.Volume = volume;
    }

    /// <summary>Full screen and back, with the window this runs in.</summary>
    private async Task Screens()
    {
        Window window = main.GetWindow();
        Vector2I small = new(800, 450), screen = DisplayServer.ScreenGetSize();
        async Task<bool> Is(bool full)
        {
            Vector2I size = full ? screen : small;
            bool There() => window.Mode == (full ? Window.ModeEnum.ExclusiveFullscreen : Window.ModeEnum.Windowed) && window.Size == size && window.GetTexture().GetImage().GetSize() == size;
            for (int i = 0; i < 90 && !There(); i++) await Frames(1);   // the system takes its time
            await Frames(5);
            if (!There()) GD.Print($"      {window.Mode} {window.Size}, picture {window.GetTexture().GetImage().GetSize()}, screen {screen}");
            return There();
        }
        Settings.WindowSize = small;
        Check(await Is(false), "a window of the chosen size");
        await Press(Key.F11);
        Check(await Is(true) && Input.MouseMode == Input.MouseModeEnum.Confined, "F11 fills the screen and keeps the mouse in it");
        await Press(Key.F11);
        Check(await Is(false) && Input.MouseMode == Input.MouseModeEnum.Visible, "F11 again: the window has its size back and the mouse is free");
        Vector2I middle = window.Position + window.Size / 2 - DisplayServer.ScreenGetPosition() - screen / 2;
        Check(Math.Abs(middle.X) < 60 && Math.Abs(middle.Y) < 60, $"it is in the middle of the screen ({middle})");
        for (int i = 0; i < 5; i++) await Press(Key.F11);
        Check(await Is(true), "five quick presses end in full screen");
        Settings.WindowSize = small;
        Check(await Is(false), "choosing a size leaves full screen");
    }

    /// <summary>The settings page, then the tutorial from the first task to the victory. Whatever the arrow points at has to be the right place to click.</summary>
    private async Task Lesson()
    {
        foreach (bool replays in (bool[])[false, true]) foreach (string old in System.IO.Directory.GetFiles(Archive.Folder(replays))) System.IO.File.Delete(old);   // user://selftest-tutorial
        string file = ProjectSettings.GlobalizePath(Settings.Path);
        System.IO.File.Delete(file);
        Settings.Load();
        main.GetWindow().Size = new Vector2I(1600, 900);
        await Frames(5);
        string? Lit() => (main.GetViewport().GuiGetFocusOwner() as Button)?.Text;
        bool Down(string text, int skip = 0) => Find(text, skip) is Button { ButtonPressed: true };

        await Click(Middle("SETTINGS"));
        Check(Lit() == "BACK" && Down("1600x900") && Down("100%") && Down("ON") && !Settings.FullScreen, "the settings show what is set, with BACK lit");
        await Press(Key.Up);
        Check(Lit() is not (null or "BACK"), $"the arrow keys reach the choices ({Lit()})");
        await Click(Middle("1280x720"));
        await Click(Middle("150%"));
        await Click(Middle("OFF", 1));
        await Click(Middle("25"));
        Check(Settings.WindowSize == new Vector2I(1280, 720) && Settings.ScrollSpeed == 150 && !Settings.EdgeScroll && Sound.Volume == 25, "a click changes them at once");
        await Press(Key.F11);
        Check(Settings.FullScreen && Down("FULL") && !Down("1280x720"), "F11 turns on full screen, and the page shows it");
        Settings.Load();
        Check(Settings.FullScreen && Settings.WindowSize == new Vector2I(1280, 720) && Settings.ScrollSpeed == 150 && !Settings.EdgeScroll && Settings.Get("sound", "volume", 0) == 25, "all of it is there the next time");
        await Press(Key.F11);
        Check(!Settings.FullScreen && Down("1280x720"), "F11 again: back to the window of before");
        System.IO.File.WriteAllText(file, "[display]\nwindow=\"big\"\nfull_screen=3\n[camera]\nspeed=100000\nedge_scroll=\"no\"\n[sound]\nvolume=-5\n");
        Settings.Load();
        Check(Settings.WindowSize == new Vector2I(1600, 900) && !Settings.FullScreen && Settings.ScrollSpeed == 200 && Settings.EdgeScroll, "nonsense in the file does no harm");

        // The language: all of the menu at once, and it is kept
        bool? forced = Speech.Forced;
        if (Speech.Vietnamese) { Speech.Forced = null; Settings.Load(); main.ShowMenu("settings"); await Frames(3); }
        string Seen(string text) => Shown().OfType<Button>().First(b => b.Text == text) is var b ? b.Atr(b.Text) : "";
        DropDown Drop() => Shown().OfType<DropDown>().First();
        string NoLetters() => string.Join(", ", Shown().Where(c => c is Label or Button).Select(c => (c, c.Atr(c is Label l ? l.Text : ((Button)c).Text))).Where(x => x.Item2.Any(k => k > ' ' && !x.c.GetThemeFont("font").HasChar(k))).Select(x => x.Item2));
        await Click(Middle("English"));
        Check(Drop().Opened && Find("English", 1) != null && Find("Tiếng Việt") is Button item && main.Control.Size is var all && item.GetGlobalRect().End is var end && end.X <= all.X && end.Y <= all.Y, "a click on the language opens a list of both");
        Check(NoLetters() == "", $"every letter on the page is in its font ({NoLetters()})");
        await Press(Key.Escape);
        Check(!Drop().Opened && Lit() == "English" && Seen("BACK") == "BACK", "Esc closes the list, and the page stays");
        await Press(Key.Enter);
        await Press(Key.Down);
        Check(Drop().Opened && Lit() == "Tiếng Việt", $"it works with the keys too ({Lit()})");
        await Click(new Vector2(5, 5));
        Check(!Drop().Opened && !Speech.Vietnamese, "a click beside the list only closes it");
        await Click(Middle("English"));
        await Click(Middle("Tiếng Việt"));
        await Frames(5);
        Check(NoLetters() == "", $"and in Vietnamese too ({NoLetters()})");
        Check(Speech.Vietnamese && Drop() is { Opened: false, Text: "Tiếng Việt" } && Seen("BACK") == "QUAY LẠI" && Ui.Theme.DefaultFont.HasChar('ễ') && Shown().OfType<Label>().First(l => l.Text == "SETTINGS") is var title && title.Atr(title.Text) == "CÀI ĐẶT" && title.GetThemeFont("font").HasChar('ễ'), $"a click changes the language, and the page stays open ({Seen("BACK")})");
        Settings.Load();
        Check(Settings.Vietnamese && Speech.Vietnamese, "it is there the next time");
        await Click(Middle("Tiếng Việt"));
        await Click(Middle("English"));
        await Frames(5);
        Check(!Speech.Vietnamese && Drop().Text == "English" && Seen("BACK") == "BACK" && !Ui.Theme.DefaultFont.HasChar('ễ'), "and another click brings English back");
        Speech.Forced = forced;
        if (forced == true) { Settings.Load(); main.ShowMenu("settings"); await Frames(3); }
        await Press(Key.Escape);
        Check(Lit() == "PLAY", "Esc goes back to the title, where PLAY is lit");

        await Click(Middle("TUTORIAL"));
        await Click(Basics());
        await Frames(3);
        main.Control.EdgeScroll = main.Running = false;
        GameSim Sim() => main.Sim;
        (int Now, int All) At() => main.Hud.Lesson!.At;
        Check(main.Learning && At() == (1, 18) && Sim().Players[0].Faction == 1 && main.Match.Computers.All(c => c == null), "TUTORIAL starts a match against nobody");
        Entity home = Sim().Entities.First(e => e.Alive && e.Owner == 0 && e.Def.IsHq);

        main.World.Focus(main.World.At(GameSim.CellCenter(80, 60)));
        await Press(Key.Space);
        await Frames(2);
        Check(Centred(home), $"Space brings the base to the middle ({main.World.ToScreen(main.World.At(home.Pos))} in {main.Control.Size})");

        // Every task has room for its text, in the smallest window too, and none of it lies on the console
        foreach (Vector2I size in (Vector2I[])[new(1280, 720), new(1600, 900)])
        {
            main.GetWindow().Size = size;
            await Frames(3);
            for (int task = 1; task <= At().All; task++)
            {
                main.Hud.Lesson!.Go(task);
                await Frames(4);
                Rect2 panel = main.Hud.Lesson.Panel;
                float floor = main.Hud.Lesson.Size.Y - (task >= 16 ? 186 : 151);
                string cut = string.Join(", ", main.Hud.Lesson.FindChildren("*", "Label", true, false).OfType<Label>().Where(l => l.IsVisibleInTree() && l.Text != "" && (!panel.Encloses(l.GetGlobalRect()) || l.GetLineCount() > l.GetVisibleLineCount())).Select(l => l.Text));
                Check(panel.End.Y <= floor && panel.Size.X < 330 && cut == "", $"task {task} fits into a window of {size.X} ({panel.Size}, {floor - panel.End.Y} left) {cut}");
            }
        }
        main.Hud.Lesson!.Go(1);
        await Frames(3);

        // A word in the text
        Rect2 text = main.Hud.Lesson.Panel;
        Vector2[] on = [.. Enumerable.Range(0, (int)(text.Size.X * text.Size.Y)).Select(i => text.Position + new Vector2(i % (int)text.Size.X, i / (int)text.Size.X)).Where(p => main.Hud.Lesson.WordAt(p) != null)];
        // Penlight stands there twice, 8 letters of 5 or 6 pixels each on a line of 11
        Check(on.Length is > 2 * 40 * 9 and < 2 * 50 * 13 && on.All(p => main.Hud.Lesson.WordAt(p)!.Name == "Penlight"), $"the text knows where its words are ({on.Length} pixels)");
        main.Hud.Lesson.Pointer = on[0] + new Vector2(5, 3);
        await Frames(3);
        Check(main.Hud.Asked is { Word.Name: "Penlight" } && main.Hud.Explained.Count == 1, $"the mouse on the word Penlight brings up what it is ({main.Hud.Asked?.Word.Name})");
        main.Hud.Lesson.Pointer = null;
        await Click(Middle("NEXT"));
        Check(At().Now == 2 && main.Hud.Asked == null, "NEXT goes on to the first task");

        // How fast the view moves
        async Task<float> Travel(int speed)
        {
            Settings.ScrollSpeed = speed;
            main.World.Focus(new Vector3(40, 0, 90));
            await Frames(2);
            Vector3 from = main.World.Where.At;
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Right, Keycode = Key.Right, Pressed = true });
            ulong start = Time.GetTicksMsec();
            while (Time.GetTicksMsec() - start < 300) await Frames(1);
            float far = main.World.Where.At.DistanceTo(from);
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Right, Keycode = Key.Right, Pressed = false });
            await Frames(2);
            return far;
        }
        float slow = await Travel(50), fast = await Travel(200);
        Check(slow > 0.5f && fast > slow * 2.5f, $"CAMERA SPEED counts ({slow:F1} and {fast:F1} cells)");
        Settings.ScrollSpeed = 100;
        await Seconds(0.3);
        Check(At().Now == 2 && main.Hud.Lesson.Shown.Done == 1, $"one way to move the view is not enough ({main.Hud.Lesson.Shown.Done})");
        main.World.Focus(new Vector3(60, 0, 60));
        await Frames(2);
        Vector2 hold = new(900, 300), pull = new(140, -90);
        Vector3 held = main.World.GroundAt(hold);
        Button_(hold, MouseButton.Middle, true);
        for (int i = 1; i <= 10; i++) main.GetViewport().PushInput(new InputEventMouseMotion { Position = hold + pull * i / 10, GlobalPosition = hold + pull * i / 10, Relative = pull / 10, ButtonMask = MouseButtonMask.Middle }, true);
        Button_(hold + pull, MouseButton.Middle, false);
        await Frames(2);
        Vector3 now = main.World.GroundAt(hold + pull);
        Check(new Vector2(now.X - held.X, now.Z - held.Z).Length() < 0.4f, $"the ground stays under the mouse while the wheel is held down ({held} {now})");
        await Seconds(0.3);
        Check(At().Now == 2 && main.Hud.Lesson.Shown is { Done: 2, All: 4 }, $"nor are two of four ({main.Hud.Lesson.Shown.Done} of {main.Hud.Lesson.Shown.All})");
        Button_(hold, MouseButton.WheelUp, true);
        Button_(hold, MouseButton.WheelUp, false);
        Button_(hold, MouseButton.WheelDown, true);
        Button_(hold, MouseButton.WheelDown, false);
        await Seconds(0.3);
        Check(At().Now == 2 && main.Hud.Lesson.Shown.Done == 3, "nor three");
        (main.Control.EdgeScroll, main.Control.Pointer) = (true, new Vector2(main.Control.Size.X - 2, 300));
        await Seconds(0.5);
        (main.Control.EdgeScroll, main.Control.Pointer) = (false, null);
        await Reach(3, "looking around in all four ways");
        await Click(Middle("BACK"));
        await Seconds(0.3);
        Check(At().Now == 2 && main.Hud.Lesson.Shown.Done == 0 && Shown().OfType<Button>().Any(b => b.Text == "NEXT"), $"BACK shows the task before once more ({At()})");
        await Click(Middle("NEXT"));
        Check(At().Now == 3 && Shown().OfType<Button>().Any(b => b.Text == "SKIP"), "and NEXT goes on without doing it again");

        Vector3 before = main.World.Where.At;
        await ClickArrow();
        Check(main.World.Where.At.DistanceTo(before) > 3, "the arrow points at the small map, and a click there moves the view");
        await Seconds(0.3);
        await Press(Key.Backspace);
        await Reach(4, "to the small map and back");

        Entity hall = Mine(e => e.Def.IsHq)[0];
        Check(Centred(hall) && !(main.Hud.Lesson.GetGlobalTransformWithCanvas() * main.Hud.Lesson.Panel).Grow(30).HasPoint(Screen(main.World.At(hall.Pos))), "the base lies in the middle, and not under the text");
        await ClickArrow();
        await Reach(5, "a worker is chosen");
        await ClickArrow(MouseButton.Right);
        Tick(1);
        Check(main.Control.Selected().Single().Order.Type == OrderType.Move, "the arrow points at free ground");
        await Seconds(0.3);
        await ClickArrow(MouseButton.Right);
        Tick(1);
        await Reach(6, "to free ground and back to work");

        await Drag(new Vector2(1400, 60), new Vector2(200, 560));   // not across the text in the corner, which keeps clicks to itself
        await Seconds(0.3);
        Check(At().Now == 6 && main.Hud.Lesson.Shown is { Done: 1, All: 3 }, $"a box is one of three ways to choose several ({main.Hud.Lesson.Shown.Done} of {main.Hud.Lesson.Shown.All})");
        int boxed = main.Control.Selection.Count;
        Vector2 one = main.Hud.Lesson.Arrow!.Value;
        Press_(one, true, false);
        await Seconds(0.3);
        Check(main.Control.Selection.Count == boxed - 1 && At().Now == 6 && main.Hud.Lesson.Shown.Done == 2, $"Shift takes one out ({boxed}, {main.Control.Selection.Count})");
        Press_(one, false, false);
        Press_(one, false, true);
        Check(main.Control.Selection.Count >= 4, $"two quick clicks choose all workers ({main.Control.Selection.Count})");
        await Reach(7, "three ways to choose several workers");

        await ClickArrow();
        Check(main.Control.Selection.SequenceEqual([hall.Id]), "the arrow points at the Hall");
        await ClickArrow(MouseButton.Right);
        Tick(1);
        await Reach(8, "then at a Penlight, where the workers shall go");

        int had = Mine(e => e.Def.IsWorker).Length;
        await ClickArrow();
        Tick(1);
        Check(hall.TrainQueue.Count == 1, "the arrow points at the button of the worker");
        await Seconds(0.3);
        Check(At().Now == 8 && main.Hud.Lesson.Shown is { Done: 2, All: 3 }, "it is ordered, now it takes a while");
        for (int i = 0; i < 40 && Mine(e => e.Def.IsWorker).Length == had; i++) Tick(24);
        await Reach(9, "one more worker");
        Check(main.Hud.Lesson.Shown.All == 2 && main.Hud.Lesson.Shown.Text.Contains("Train 3 more"), "three more are wanted next");
        Choose([hall]);
        for (int i = 0; i < 200 && hall.TrainQueue.Count + Mine(e => e.Def.IsWorker).Length < 8; i++)
        {
            if (Sim().Players[0].Minerals >= 50) await Press(Key.Q);
            Tick(6);
        }
        int late = hall.TrainQueue.Count;
        await Reach(10, "three more workers are ordered");
        Check(late > 0 && main.Hud.Lesson.Shown.Text.Contains(Speech.Vietnamese ? "Trong lúc chờ" : "While you wait for your workers"), $"nobody has to wait until they are there ({late} to come)");
        for (int i = 0; i < 200 && Mine(e => e.Def.IsWorker).Length < 8; i++) Tick(24);
        await Seconds(0.3);
        Check(Mine(e => e.Def.IsWorker && e.Order.Type == OrderType.Gather).Length == 8 && !main.Hud.Lesson.Shown.Text.Contains("While"), "eight workers, all of them at work");

        await Raise("jus_supply", Key.W, 100, false);
        await Reach(11, "a Rose Garden");
        await Click(Middle("BACK"));
        await Click(Middle("BACK"));
        await Seconds(1.6);
        Check(At().Now == 9 && main.Hud.Lesson.Shown is { Done: 2, All: 2 }, $"a task that is done already can be read in peace ({At()}, {main.Hud.Lesson.Shown.Done} of {main.Hud.Lesson.Shown.All})");
        await Click(Middle("NEXT"));
        await Seconds(1.6);
        Check(At().Now == 10 && main.Hud.Lesson.Shown is { Done: 4, All: 4 } && main.Hud.Lesson.Arrow == null, "the next one as well");
        await Click(Middle("NEXT"));
        await Seconds(0.3);
        Check(At().Now == 11 && main.Hud.Lesson.Arrow != null && Shown().OfType<Button>().Any(b => b.Text == "SKIP"), "and then the task of before goes on");
        await Raise("jus_barracks", Key.A, 150, true);
        await Reach(12, "a Training Ground");
        Entity spring = Sim().Entities.Where(e => e.Alive && e.Def.IsGeyser).MinBy(e => (e.Pos - hall.Pos).LengthSquared.Raw)!;
        await Raise("jus_gas", Key.E, 100, false, spring);
        Entity pump = Mine(e => e.Def.IsRefinery)[0];
        for (int i = 0; i < 80 && !pump.Complete; i++) Tick(24);
        await Seconds(0.3);
        Entity ground = Mine(e => e.Def.Id == "jus_barracks")[0], builder = Sim().Get(ground.Builder)!;
        Choose([Mine(e => e.Def.IsWorker && !e.Inside && e.Carry == 0 && e != builder)[0]]);
        await Click(Screen(main.World.At(pump.Pos)), MouseButton.Right);
        for (int i = 0; i < 40 && Sim().Players[0].Gas == 0; i++) Tick(24);
        await Seconds(0.3);
        Check(At().Now == 12 && Sim().Players[0].Gas > 0 && main.Hud.Lesson.Shown.Done == 0, $"one worker at the pump is not three ({main.Hud.Lesson.Shown.Done})");
        Choose([builder, .. Mine(e => e.Def.IsWorker && !e.Inside && e.Carry == 0 && e != builder && e.Order.Target != pump.Id)[..2]]);   // the builder should have stayed
        await Seconds(0.3);
        await ClickArrow(MouseButton.Right);
        Tick(1);
        await Reach(13, "the first Kirameki");

        // A site that was left alone
        main.Control.Selection.Clear();
        await Seconds(0.3);
        Check(main.Hud.Lesson.Warning is { } lost && lost.Text.Contains(ground.Def.Name, StringComparison.OrdinalIgnoreCase) && main.Hud.Lesson.Shown.Text.Contains(Speech.Vietnamese ? "sắp xong" : "almost finished"), $"it is told beside the task, which stays ({main.Hud.Lesson.Warning?.Text} {main.Hud.Lesson.Shown.Text})");
        foreach (Vector2I size in (Vector2I[])[new(1280, 720), new(1600, 900)])
        {
            main.GetWindow().Size = size;
            await Frames(3);
            Rect2 box = main.Hud.Lesson.Warning!.Value.At;
            Check(!box.Intersects(main.Hud.Lesson.Panel) && box.End.X < main.Hud.Lesson.Size.X && box.Position.X > main.Hud.Lesson.Size.X * 0.66f && box.End.Y < 110 && box.Position.Y >= 26, $"its box has room in a window of {size.X} ({box})");
        }
        await GoOn(ground);
        for (int i = 0; i < 80 && !ground.Complete; i++) Tick(24);
        Check(ground.Complete, "the Training Ground is ready");
        EntityDef garden = main.Data.Entities.First(e => e.Id == "jus_supply");
        Entity away = Mine(e => e.Def.IsWorker && !e.Inside && e.Carry == 0)[0];
        (int cx, int cy) = Enumerable.Range(0, 21 * 21).Select(i => (hall.CellX - 8 + i % 21, hall.CellY - 8 + i / 21)).First(c => Sim().CanPlace(garden, 0, c.Item1, c.Item2));
        main.Send(new Command { Player = 0, Type = CommandType.Build, Units = [away.Id], Def = garden.Index, CellX = cx, CellY = cy });
        for (int i = 0; i < 40 && !Mine(e => e.Def == garden && !e.Complete).Any(); i++) Tick(12);
        Entity second = Mine(e => e.Def == garden && !e.Complete)[0];
        Check(main.Hud.Lesson.Warning == null, "nobody is warned while the worker is at it");
        main.Send(new Command { Player = 0, Type = CommandType.Move, Units = [away.Id], Pos = hall.Pos });
        Tick(4);
        main.Control.Selection.Clear();
        await Seconds(0.3);
        Check(main.Hud.Lesson.Warning is { } left && left.Text.Contains(garden.Name, StringComparison.OrdinalIgnoreCase) && main.Hud.Lesson.Shown is { All: 4 } && main.Hud.Lesson.Shown.Text.Contains("rally point") && main.Hud.Lesson.Arrow is { } there && there != main.Hud.Lesson.Alarm,
            $"the way to the first soldier stays while the {garden.Name} is left alone ({main.Hud.Lesson.Warning?.Text} {main.Hud.Lesson.Shown.Text})");
        await GoOn(second);
        await Seconds(0.3);
        await ClickArrow();
        Check(main.Control.Selection.SequenceEqual([ground.Id]), "the arrow points at the Training Ground");
        await Seconds(0.3);
        Check(main.Hud.Lesson.Shown is { Done: 1, All: 4 } && !ground.HasRally, "where its soldiers go comes first");
        await ClickArrow(MouseButton.Right);
        Tick(1);
        await Seconds(0.3);
        Check(ground.HasRally && main.Hud.Lesson.Shown.Done == 2, "the arrow points at free ground for the rally point");
        while (Sim().Players[0].Minerals < 50) Tick(24);
        await Seconds(0.3);
        await ClickArrow();
        for (int i = 0; i < 60 && !Mine(e => e.Def.Id == "otomo_marine").Any(); i++) Tick(24);
        await Reach(14, "one Rifleman");
        await Raise("jus_academy", Key.Z, 150, false);
        Entity academy = Mine(e => e.Def.Id == "jus_academy")[0];
        main.Control.Selection.Clear();
        await Seconds(0.3);
        Check(At().Now == 14 && main.Hud.Lesson.Shown is { Done: 0, All: 1 }, "the Otomo Academy is on its way");
        for (int i = 0; i < 80 && !academy.Complete; i++) Tick(24);
        await Seconds(0.3);
        Check(main.Hud.Lesson.Shown is { Done: 0, All: 4 } && main.Hud.Lesson.Shown.Text.Contains("Long Barrels"), $"then it has an upgrade ({main.Hud.Lesson.Shown.Text})");
        for (int i = 0; i < 200 && (Sim().Players[0].Gas < 150 || Sim().Players[0].Minerals < 150); i++) Tick(24);
        await Seconds(0.3);
        await ClickArrow();
        Check(main.Control.Selection.SequenceEqual([academy.Id]), "the arrow points at the Otomo Academy");
        await Seconds(0.3);
        await ClickArrow();
        Tick(2);
        Check(academy.Research != 0, "and then at the button of Long Barrels");
        for (int i = 0; i < 200 && (Sim().Players[0].Gas < 25 || Sim().Players[0].Minerals < 50); i++) Tick(24);
        await Seconds(0.3);
        Check(At().Now == 14 && main.Hud.Lesson.Shown.Done == 2, $"the Otomo Medic is still to come ({main.Hud.Lesson.Shown.Done})");
        await ClickArrow();
        Check(main.Control.Selection.SequenceEqual([ground.Id]), "the arrow points at the Training Ground again");
        await Press(Key.E);
        Tick(2);
        await Reach(15, "an upgrade and an Otomo Medic");
        for (int i = 0; i < 60 && !Mine(e => e.Def.Id == "otomo_medic").Any(); i++) Tick(24);
        Choose([ground]);
        for (int i = 0; i < 300 && ground.TrainQueue.Count + Mine(e => e.Def.Id == "otomo_marine").Length < 6; i++)
        {
            if (Sim().Players[0].Minerals >= 50) await Press(Key.Q);
            Tick(6);
        }
        late = ground.TrainQueue.Count;
        await Reach(16, "five more are ordered");
        Check(late > 0 && main.Hud.Lesson.Shown.Text.Contains(Speech.Vietnamese ? "Trong lúc chờ" : "While you wait for the others"), $"the key for the army comes while {late} are on their way");

        // Put away and taken up again
        await Press(Key.F5);
        main.LoadGame(Archive.Read(Archive.List(false).First(e => e.Info.Kind == "quick").Path));
        main.Running = main.Control.EdgeScroll = false;
        await Seconds(0.5);
        Check(main.Learning && At().Now == 16 && Archive.List(false)[0].Info.Name == "Tutorial", $"a loaded tutorial goes on with the same task ({At()})");
        int early = Mine(e => e.Def.Id == "otomo_marine").Length;
        Choose(Mine(e => e.Def.Id == "otomo_marine"));
        await Press(Key.Key1, true);
        main.Control.Selection.Clear();
        await Seconds(0.5);
        Check(At().Now == 16 && main.Hud.Lesson!.Shown.Done == 2, $"the group is made, but nobody has used it yet ({main.Hud.Lesson!.Shown.Done})");
        await ClickArrow();
        Check(main.Control.Selection.Count == early && early < 6, $"the arrow points at the picture of the group ({early})");
        main.Control.Selection.Clear();
        await Seconds(0.5);
        Check(At().Now == 16 && main.Hud.Lesson.Shown is { Done: 3, All: 4 }, $"the picture is not the number ({main.Hud.Lesson.Shown.Done} of {main.Hud.Lesson.Shown.All})");
        await Press(Key.Key1);
        Check(main.Control.Selection.Count == early, "the number chooses the same");
        await Reach(17, "a group");
        Check(main.Hud.Lesson.Shown is { Done: 0, All: 3 } && main.Hud.Lesson.Arrow == null && main.Hud.Lesson.Shown.Text.Contains("Wait until all 6"), $"nobody is sent before all of them are ready ({main.Hud.Lesson.Shown.Text})");
        Rect2 waiting = main.Hud.Lesson.Panel;
        Check(waiting.End.Y < main.Hud.Lesson.Size.Y - 186, $"the text has room ({waiting})");
        for (int i = 0; i < 300 && Mine(e => e.Def.Id == "otomo_marine").Length < 6; i++) Tick(24);
        await Seconds(0.3);
        Check(main.Hud.Lesson.Shown.Done == 1 && main.Hud.Lesson.Arrow != null, "then they are to be chosen");
        Choose(Mine(e => e.Def.Id == "otomo_marine"));
        await Press(Key.Key1, true);
        await Seconds(0.3);
        Check(main.Hud.Lesson.Shown.Done == 2, "all of them");

        Entity[] army = Mine(e => e.Def.Id == "otomo_marine");
        Entity foe = Sim().Entities.First(e => e.Alive && e.Owner == 1 && e.Def.IsHq);
        FixVec2[] stood = [.. army.Select(e => e.Pos)];
        for (int i = 0; i < army.Length; i++) army[i].Pos = army[i].PrevPos = foe.Pos + new FixVec2(Fix.FromInt(i - 9), Fix.FromInt(9));
        await Seconds(0.3);
        Check(At().Now == 17, "to be at the enemy base is not enough without A and a click");
        for (int i = 0; i < army.Length; i++) army[i].Pos = army[i].PrevPos = stood[i];
        main.Control.Selection.Clear();
        await Press(Key.Key1);
        await Press(Key.A);
        await Seconds(0.2);
        Check(main.Hud.Lesson.Mark is { } ring && main.Hud.Lesson.Arrow is { } above && above.X == ring.X && ring.Y - above.Y is > 20 and < 60 && main.Hud.MinimapArea.HasPoint(ring), $"the arrow is above the red circle on the small map ({main.Hud.Lesson.Mark}, {main.Hud.Lesson.Arrow})");
        await Click(main.Hud.Lesson.Mark!.Value);
        Tick(1);
        Check(Mine(e => e.Order.Type == OrderType.AttackMove && (e.Order.Goal - foe.Pos).LengthSquared < Fix.FromInt(25)).Length == 6, "the red circle is around the enemy base");
        for (int i = 0; i < 200 && !Mine(e => e.Def.Id == "otomo_marine" && (e.Pos - foe.Pos).LengthSquared < Fix.FromInt(200)).Any(); i++) Tick(24);
        await Reach(18, "at the enemy base");
        Check(Sim().Players[1].Done is { Made: 4, Built: 1 }, $"four Ruffians guard it ({Sim().Players[1].Done.Made})");
        int arrived = Sim().Tick;
        main.Running = true;   // the last tick has to come by itself, for the table
        for (int i = 0; i < 400 && Sim().Winner == -1; i++) { for (int k = 0; k < 24 && Sim().Winner == -1; k++) main.TickOnce(); if (i % 8 == 0) await Frames(1); }
        Check(Sim().Winner == 0 && main.Hud.OverlayShown, $"six Riflemen are enough to win, without another order ({(Sim().Tick - arrived) / 24} s, {Mine(e => e.Def.Id == "otomo_marine").Length} left, after {Sim().Tick / 24 / 60} minutes)");

        // The table
        Tally mine = Sim().Players[0].Done, theirs = Sim().Players[1].Done;
        int[] own = Score.Values(mine), other = Score.Values(theirs);
        Check(Shown().OfType<Score>().Count() == 1 && own[0] == 11 && own[3] == 5 && own[5] == 2 && other[4] == 2 && own[2] == other[1] && own[1] == other[2] && own[6] > 700 && own[7] > 0, $"the table: {string.Join(' ', own)} against {string.Join(' ', other)}");
        await Frames(3);
        await Click(Middle("VIEW MAP"));
        Check(!main.Hud.OverlayShown, "a look around after the victory");
        await Press(Key.Escape);
        await Click(Middle("WATCH REPLAY"));
        await Frames(3);
        Check(main.Replay != null && !main.Learning && main.Hud.Lesson == null, "the replay has no tasks");
        main.JumpTo(main.Replay!.End - 10);
        while (main.Jumping >= 0) await Frames(1);
        for (int i = 0; i < 300 && !main.Hud.OverlayShown; i++) await Frames(1);
        Check(Sim().Winner == 0 && Score.Values(Sim().Players[0].Done).SequenceEqual(own) && Score.Values(Sim().Players[1].Done).SequenceEqual(other), "and ends with the same table");
        await Click(Middle("MAIN MENU"));
        await Frames(3);

        // What the last page of the tutorial offers
        await Click(Middle("TUTORIAL"));
        Check(Tutorial.IsFinished(0), "the victory has left a tick in the list of lessons");
        await Click(Basics());
        await Frames(3);
        main.Running = false;
        await Click(Middle("NEXT"));
        await Click(Middle("SKIP"));
        Check(At().Now == 3, "SKIP goes on to the next task");
        await Press(Key.F10);
        await Click(Middle("SETTINGS"));
        Check(Lit() == "BACK" && main.Paused, "the settings open from the pause menu too");
        await Press(Key.Escape);
        Check(Lit() == "RESUME" && main.Hud.OverlayShown, "Esc goes back to the pause menu");
        await Press(Key.Escape);
        Check(!main.Paused, "and once more to the battle");
        foreach (Entity e in Sim().Entities.Where(e => e.Alive && e.IsBuilding && e.Owner == 1).ToArray()) e.Alive = false;
        main.Running = true;
        for (int i = 0; i < 100 && !main.Hud.OverlayShown; i++) await Frames(1);
        Main.Level = AiLevel.Hard;
        await Click(Middle("PLAY A REAL MATCH"));
        await Frames(3);
        Check(Main.Level == AiLevel.Easy && Shown().OfType<Label>().Any(l => l.Text == "CHOOSE A MAP"), "PLAY A REAL MATCH leads to the maps, with the level set to EASY");

        Vector2 Basics() => Shown().OfType<Label>().First(l => l.Text == "New to real-time strategy? Start here") is var b ? b.GetGlobalTransformWithCanvas() * (b.Size / 2) : default;

        async Task Seconds(double s) { ulong end = Time.GetTicksMsec() + (ulong)(s * 1000); while (Time.GetTicksMsec() < end) await Frames(1); }

        async Task Reach(int step, string what)
        {
            ulong end = Time.GetTicksMsec() + 4000;
            while (At().Now < step && Time.GetTicksMsec() < end) await Frames(1);
            Check(At().Now == step, $"task {step - 1} is done: {what} ({At()})");
            await Seconds(0.2);   // until the arrow has moved on
        }

        // A click with Shift, or the second of two quick ones
        void Press_(Vector2 at, bool shift, bool twice)
        {
            foreach (bool down in (bool[])[true, false])
                main.GetViewport().PushInput(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = down, ShiftPressed = shift, DoubleClick = down && twice }, true);
        }

        // What the box about a site that was left alone asks for: a worker, and a right click where its arrow points
        async Task GoOn(Entity site)
        {
            main.World.Focus(main.World.At(site.Pos));
            await Frames(3);
            Choose([Mine(e => e.Def.IsWorker && !e.Inside && e.Carry == 0 && e.Order.Type != OrderType.Build)[0]]);
            await Frames(2);
            await Click(main.Hud.Lesson!.Alarm!.Value, MouseButton.Right);
            Tick(1);
            for (int i = 0; i < 40 && Sim().Get(site.Builder) is not { Order.Type: OrderType.Build }; i++) Tick(12);
            await Frames(3);
            Check(!site.Complete && Sim().Get(site.Builder) is { Order.Type: OrderType.Build } && main.Hud.Lesson.Warning == null && main.Hud.Lesson.Alarm == null, $"its arrow helps to go on with the {site.Def.Name}");
        }

        async Task ClickArrow(MouseButton button = MouseButton.Left)
        {
            await Frames(2);
            if (main.Hud.Lesson!.Arrow is { } at) await Click(at, button);
            else Check(false, $"there is an arrow at task {At().Now}");
        }

        // A worker, B, the key, and a free place, waiting for the money first
        async Task Raise(string id, Key key, int cost, bool byArrow, Entity? on = null)
        {
            EntityDef d = main.Data.Entities.First(e => e.Id == id);
            for (int i = 0; i < 100 && Sim().Players[0].Minerals < cost; i++) Tick(24);
            main.World.Focus(main.World.At(hall.Pos));
            await Frames(3);
            main.Control.Selection.Clear();
            await ClickArrow();
            Check(main.Control.Selected().Any(e => e.Def.IsWorker), $"{id}: the arrow points at a worker");
            if (byArrow) { await ClickArrow(); await ClickArrow(); }
            else { await Press(Key.B); await Press(key); }
            Check(main.Control.Mode == InputMode.Place, $"{id}: ready to be placed");
            await Seconds(0.3);
            Check(main.Hud.Lesson!.Shown is { Done: 3, All: 4 }, $"{id}: only the place is missing ({main.Hud.Lesson.Shown.Done})");
            await Press(Key.Escape);
            await Seconds(0.4);
            Check(main.Control.Mode != InputMode.Place && main.Hud.Lesson.Shown.Done < 3, $"{id}: whoever gives it up has to choose it again ({main.Hud.Lesson.Shown.Done})");
            if (main.Control.Mode == InputMode.Normal) await Press(Key.B);
            await Press(key);
            Vector3 there;
            if (on != null) there = main.World.At(on.Pos);
            else
            {
                (int x, int y) = Enumerable.Range(0, 128 * 128).Select(c => (X: c % 128, Y: c / 128)).Where(c => Sim().CanPlace(d, 0, c.X, c.Y) && main.World.OnScreen(GameSim.CellCenter(c.X, c.Y)) && main.World.OnScreen(GameSim.CellCenter(c.X + d.Width, c.Y + d.Height + 1)))
                    .MinBy(c => Math.Abs((GameSim.CellCenter(c.X, c.Y) - hall.Pos).LengthSquared.Raw - Fix.FromInt(64).Raw));
                there = Ground(x + d.Width / 2f, y + d.Height / 2f);
            }
            await Click(Screen(there));
            Tick(1);
            await Seconds(0.3);
            Check(Mine(e => e.Def == d).Any() || main.Hud.Lesson.Shown is { Done: 4, All: 4 }, $"{id}: all of it stays done while the worker walks there ({main.Hud.Lesson.Shown.Done})");
            for (int i = 0; i < 40 && !Mine(e => e.Def == d).Any(); i++) Tick(12);
            Check(Mine(e => e.Def == d).Length == 1, $"{id}: the worker begins");
        }
    }

    /// <summary>What only Promise has: crystals and power, shields, copies, two that become one, and units that make what they fight with.</summary>
    private async Task Promise()
    {
        Archive.Enabled = false;   // the other half of the test uses the folder
        main.GetWindow().Size = new Vector2I(1600, 900);
        main.Control.EdgeScroll = false;
        main.Match.Computers = [];
        await Frames(5);
        main.Running = false;
        Player p = main.Sim.Players[0];
        Entity hq = Mine(e => e.Def.IsHq)[0];
        await Click(Screen(main.World.At(hq.Pos)));
        Check(main.Control.Selection.SequenceEqual([hq.Id]) && Heard("select_promise"), "click selects the World Tree");
        await Press(Key.Q);
        Tick(1);
        Check(hq.TrainQueue.Count == 1, "Q trains a Sapling");
        await Press(Key.Escape);
        Tick(1);

        // A crystal first, then what needs its power
        p.Minerals = p.Gas = 3000;
        Entity worker = Mine(e => e.Def.IsWorker)[0];
        Choose(worker);
        await Press(Key.B);
        await Press(Key.A);
        await Click(Screen(Ground(29, 104)));
        Tick(1);
        Check(main.Control.Mode == InputMode.Place && worker.Order.Type != OrderType.Build, "no Hour Gate where there is no power");
        await Press(Key.Escape);
        await Press(Key.B);
        await Press(Key.W);
        await Click(Screen(Ground(29, 104)));
        for (int i = 0; i < 300 && !Mine(e => e.Def.GivesPower).Any(); i++) Tick(1);
        Entity crystal = Mine(e => e.Def.GivesPower)[0];
        for (int i = 0; i < 200 && worker.Order.Type != OrderType.Gather; i++) Tick(1);
        Check(!crystal.Complete && worker.Alive && worker.Order.Type == OrderType.Gather, "the crystal arrives by itself, the Sapling goes back to work");
        Choose(crystal);
        await Frames(2);
        Tick(crystal.Def.BuildTicks);
        Check(crystal.Complete && crystal.Shield == crystal.Def.MaxShield, "and it is there, with its shield");
        Choose(worker);
        await Press(Key.B);
        await Press(Key.A);
        await Click(Screen(Ground(33, 104)));
        for (int i = 0; i < 300 && !Mine(e => e.Def.Id == "pro_gate").Any(); i++) Tick(1);
        Entity gate = Mine(e => e.Def.Id == "pro_gate")[0], dark = Put("pro_gate", 60, 60);
        Tick(gate.Def.BuildTicks + 4);
        Check(gate.Complete && !gate.Unpowered, "next to it the gate has power");
        await Pick(gate);
        await Press(Key.Q);
        Tick(1);
        Check(gate.TrainQueue.Count == 1, "Q trains a Brat");
        Tick(main.Data.Entities.First(d => d.Id == "brat").BuildTicks + 2);
        Entity brat = Mine(e => e.Def.Id == "brat")[0];
        Choose(dark);
        main.World.Focus(main.World.At(dark.Pos));
        await Press(Key.Q);
        Tick(1);
        Check(dark.Unpowered && dark.TrainQueue.Count == 0 && main.Control.Cards().First(c => c.Shows == "brat") is { Enabled: false } off && off.Tip.StartsWith("No power"), "a gate without power does nothing");

        // Shields
        Entity fountain = Put("pro_battery", 26, 107);
        fountain.Energy = Fix.FromInt(100);
        brat.Shield = Fix.FromInt(10);
        Tick(4);
        main.World.Focus(main.World.At(fountain.Pos));
        await Frames(2);
        Choose(brat);
        await Click(Screen(main.World.At(fountain.Pos)), MouseButton.Right);
        Tick(1);
        Check(brat.Order.Type == OrderType.Recharge, "right click on the fountain sends the Brat there");
        Tick(200);
        Check(brat.Shield == brat.Def.MaxShield && fountain.Energy < Fix.FromInt(100), "and its shield is full again");
        brat.Shield = Fix.One;
        Choose(fountain);
        await Press(Key.R);
        Tick(100);
        Check(brat.Shield > Fix.FromInt(50), "R calls everybody around the fountain");

        // Two become one
        Entity a = Unit("irystocrat", 24, 94), b = Unit("irystocrat", 27, 94);
        Tick(4);
        main.World.Focus(main.World.At(a.Pos));
        Choose(a);
        await Press(Key.R);
        Tick(1);
        Check(a.Order.Type == OrderType.None, "one alone cannot ascend");
        Choose(a, b);
        await Press(Key.R);
        Tick(80);
        Entity seraph = a.Alive ? a : b;
        Check(a.Alive != b.Alive && seraph is { Forming: true, Def.Id: "irystocrat_seraph" }, "R: two IRyStocrats become one");
        await Frames(3);
        Check(main.Control.Selection.SequenceEqual([seraph.Id]) && main.Control.Cards().Count == 0, "nothing to order until it has taken shape");
        Tick(seraph.Def.BuildTicks);
        Check(!seraph.Forming && main.Control.Cards().Count > 3, "then it obeys");

        // Spells on enemies
        void Foe(Entity e) { e.Order = new Order { Type = OrderType.Hold }; e.Cooldown = 1_000_000; }
        a = Unit("irystocrat", 24, 90);
        a.Energy = Fix.FromInt(200);
        Entity foe = Unit("novelknight", 30, 90, 1);
        Foe(foe);
        Tick(4);
        Choose(a);
        await Press(Key.T);
        Check(main.Control.Mode == InputMode.Normal, "no storm before the research");
        Learn("up_storm"); Learn("up_mirror"); Learn("up_stare"); Learn("up_rewind"); Learn("up_time_stop");
        await Press(Key.T);
        Check(main.Control.CastingOnGround, "T waits for a spot");
        await Click(Screen(main.World.At(foe.Pos)));
        Tick(50);
        Check(foe.Hp < foe.Def.MaxHp && a.Energy < Fix.FromInt(130), "a click calls the storm");
        Tick(60);
        await Press(Key.L);
        await Click(Screen(main.World.Center(brat)));
        Tick(brat.Def.BuildTicks / 4);
        await Frames(2);
        Entity[] copies = Mine(e => e.Phantom);
        Check(copies.Length == 2, "L, then a click on the Brat: two copies");
        Choose(copies);
        await Frames(2);
        Choose(copies[0]);
        await Frames(2);
        Entity night = Unit("hooman_nightmare", 26, 90);
        night.Energy = Fix.FromInt(200);
        foreach (Entity e in Mine(e => e.IsUnit && e.Def.Armed && !e.Def.IsWorker)) e.Alive = false;   // they would be faster
        foreach (Entity e in main.Sim.Entities.Where(e => e.Alive && e.Owner == 1 && e.IsUnit && !e.Def.IsWorker)) e.Alive = false;
        foe = Unit("novelknight", 31, 91, 1);
        Foe(foe);
        Tick(4);
        await Frames(2);
        Choose(night);
        await Press(Key.C);
        await Click(Screen(main.World.Center(foe)));
        Tick(40);
        Check(foe.Owner == 0 && night.Shield < Fix.FromInt(3), $"C, then a click: the Novelknight changes sides ({foe.Alive} {foe.Owner} {foe.Def.Id} {night.Energy.Raw >> 16} {night.Shield.Raw >> 16} {main.Control.Mode} {night.Order.Type})");

        // Those who make what they fight with
        Entity baker = Unit("sanallite", 24, 97), big = Unit("sanallite_big", 27, 97);
        Tick(4);
        Choose(baker);
        await Press(Key.Z);
        await Press(Key.Z);
        Tick(1);
        await Press(Key.Escape);
        Tick(1);
        Check(baker.TrainQueue.Count == 1, "Z bakes a bun, Esc takes the second one back");
        Choose(big);
        await Press(Key.Z);
        Tick(1000);
        Check(main.Sim.Stock(baker) == 1 && main.Sim.Stock(big) == 1, "a bun and a pup are ready");
        await Frames(2);
        Entity[] prey = [Unit("rosarian", 31, 97, 1), Unit("rosarian", 31, 94, 1)];
        foreach (Entity e in prey) Foe(e);
        Tick(4);
        main.World.Focus(main.World.At(baker.Pos));
        await Frames(2);
        foreach ((Entity from, Entity to) in new[] { (baker, prey[0]), (big, prey[1]) })
        {
            Choose(from);
            await Press(Key.A);
            await Click(Screen(main.World.Center(to)));
            bool flew = false;
            for (int i = 0; i < 200 && (!flew || to.Hp == to.Def.MaxHp); i++) { Tick(1); flew |= main.Sim.Entities.Any(e => e.Alive && e.Mother == from.Id && !e.Inside); if (i % 5 == 0) await Frames(1); }
            Check(flew && to.Hp < to.Def.MaxHp, $"A, then a click: {from.Def.Name} sends it out ({to.Hp.Raw >> 16}/{to.Def.MaxHp.Raw >> 16})");
        }

        // Time
        Entity keeper = Unit("kronie_timekeeper", 22, 100), far = Unit("kronie", 70, 62), frozen = Unit("rosarian", 27, 100, 1);
        Foe(frozen);
        keeper.Energy = Fix.FromInt(250);
        Tick(4);
        Choose(keeper);
        await Press(Key.R);
        Rect2 map = main.Hud.MinimapArea;
        await Click(map.Position + map.Size * new Vector2(70f / 128, 62f / 128));
        Tick(80);
        Check((far.Pos - keeper.Pos).LengthSquared < Fix.FromInt(60), "R, then a click on the minimap brings a Kronie home");
        keeper.Energy = Fix.FromInt(200);
        await Press(Key.T);
        await Click(Screen(main.World.At(frozen.Pos)));
        Tick(12);
        await Frames(2);
        Check(frozen.Stasis > 0, "T stops the time around an enemy");

        // Every picture and text is there
        foreach (EntityDef d in main.Data.Entities.Where(d => d.Faction == 2))
        {
            Entity e = d.Kind == EntityKind.Building ? Put(d.Id, 66, 56) : Unit(d.Id, 66, 56);
            Tick(1);
            Choose(e);
            await Frames(1);
            foreach (Card c in main.Control.Cards()) if (!ResourceLoader.Exists($"res://art/{c.Icon}.png") || c.Badge != "" && !ResourceLoader.Exists($"res://art/ui/badge_{c.Badge}.png")) Check(false, $"{d.Name}: picture of {c.Text} ({c.Icon} {c.Badge})");
            if (d.Kind == EntityKind.Building && main.Control.Purpose(d) == "") Check(false, $"{d.Name}: what is it for?");
            e.Hp = Fix.Zero;
            e.Alive = false;
        }
        Check(true, "pictures and texts of the whole faction");
    }

    /// <summary>Buildings that take off and land, and a tunnel with two ends.</summary>
    private async Task Moving()
    {
        Player p = main.Sim.Players[0];
        p.Minerals = p.Gas = 3000;
        for (int y = 50; y < 76; y++) for (int x = 48; x < 82; x++) p.Vision[y * main.Sim.Map.Size + x] = Math.Max(p.Vision[y * main.Sim.Map.Size + x], (byte)1);
        Entity hall = Put("jus_barracks", 60, 60), watch = Unit("chattini_wraith", 58, 58), other = Unit("chattini_wraith", 70, 64);
        Tick(12);
        await Pick(hall);
        await Press(Key.L);
        Tick(1);
        Check(hall.Aloft && Heard("haul"), "L: the Training Ground takes off");
        Tick(GameSim.LiftTicks);
        await Frames(3);
        Check(!main.World.Knows(hall) && main.Control.IsSelected(hall.Id), "its place is free, and it is still selected");
        Check(main.Control.Cards().Select(c => c.Text).Order().SequenceEqual(["Land", "Move", "Stop"]), "in the air it can only move, stop and land");
        main.Control.Selection.Clear();
        await Click(Screen(main.World.Center(hall)));
        Check(main.Control.Selection.SequenceEqual([hall.Id]), "a click on it in the air selects it");
        FixVec2 was = hall.Pos;
        await Click(Screen(Ground(66, 63)), MouseButton.Right);
        Tick(60);
        Check((hall.Pos - was).LengthSquared > Fix.One, "a right click sends it away");
        await Press(Key.L);
        Check(main.Control.Mode == InputMode.Place, "L: choose a place to land");
        await Click(Screen(Ground(68, 62.5f)));
        for (int i = 0; i < 600 && hall.Aloft; i++) Tick(1);
        Check(!hall.Aloft && main.Control.Mode == InputMode.Normal, "a click: it lands there");
        await Frames(2);
        Card? wait = main.Control.Cards().Find(c => c.Text == "Lift off");
        Check(wait is { Enabled: false }, "it cannot take off again before it is down");
        for (int i = 0; i < 6; i++) { Tick(GameSim.LiftTicks / 6 + 1); await Frames(1); }
        await Frames(1);
        Check(main.World.Knows(hall) && Heard("set_down") && main.Control.Cards().Find(c => c.Text == "Lift off") is { Enabled: true }, "it is down and ready for work");
        hall.Hp = hall.Def.MaxHp * Fix.FromMilli(300);
        Fix burning = hall.Hp;
        Tick(48);
        await Frames(2);
        Check(hall.Hp < burning, "badly damaged, it burns");

        Entity tunnel = Put("adv_tunnel", 60, 66);
        for (int y = 60; y < 76; y++) for (int x = 56; x < 80; x++) main.Sim.Creep[y * main.Sim.Map.Size + x] = true;
        Tick(12);
        await Pick(tunnel);
        await Press(Key.D);
        Check(main.Control.Mode == InputMode.Place, "D: choose a place for the other end");
        await Click(Screen(Ground(74, 71)));
        Tick(1);
        Entity? end = main.Sim.Get(tunnel.Exit);
        Check(end is { Complete: false, Dug: true } && main.Control.Mode == InputMode.Normal, "a click: the other end is being dug");
        if (end == null) return;
        end.Complete = true; end.Hp = end.Def.MaxHp;
        Entity digger = Unit("ruffian", 57, 66), flyer = Unit("jailbird", 57, 64);
        Choose(digger, flyer);
        await Click(Screen(main.World.At(tunnel.Pos)), MouseButton.Right);
        Check(main.Control.Marked == tunnel.Id, "a right click on the tunnel marks it");
        Tick(2);
        for (int i = 0; i < 200 && digger.Order.Type != OrderType.None; i++) Tick(1);
        Check((digger.Pos - end.Pos).LengthSquared < Fix.FromInt(16) && (flyer.Pos - end.Pos).LengthSquared > Fix.FromInt(16), "a Ruffian comes out at the other end, a Jailbird does not");
        await Frames(2);
        Check(Heard("burrow"), "and it is heard");
        foreach (Entity e in new[] { hall, tunnel, end, watch, other, digger, flyer }) { e.Hp = Fix.Zero; e.Alive = false; }
        foreach (EntityDef d in main.Data.Entities.Where(d => d.Lands >= 0 || d.IsTunnel)) if (!ResourceLoader.Exists($"res://art/{Console.PictureOf(d, "icon")}.png") || !ResourceLoader.Exists($"res://art/{Console.PictureOf(d, "small")}.png")) Check(false, $"{d.Name}: picture");
    }

    private Entity[] Mine(Func<Entity, bool> f) => [.. main.Sim.Entities.Where(e => e.Alive && e.Owner == 0 && f(e))];
    private Entity Put(string id, int x, int y) => main.Sim.PlaceStatic(main.Data.Entities.First(d => d.Id == id), 0, x, y);
    private Entity Unit(string id, int x, int y, int owner = 0) => main.Sim.SpawnNear(main.Data.Entities.First(d => d.Id == id), owner, GameSim.CellCenter(x, y));
    private void Learn(string id) { Player p = main.Sim.Players[0]; p.Levels[main.Data.Upgrades.First(u => u.Id == id).Index]++; main.Sim.Recalculate(p); }
    private void Choose(params Entity[] who) { main.Control.Selection.Clear(); main.Control.Selection.AddRange(who.Select(e => e.Id)); }
    private void Check(bool ok, string name) { if (!ok) _failed++; GD.Print((ok ? "ok    " : "FAIL  ") + name + $" [{Time.GetTicksMsec() / 1000f:F1} s, frame {Engine.GetProcessFrames()}, tick {main.Sim.Tick}]"); }
    private Vector3 Ground(float x, float z) => new(x, main.World.Terrain.HeightAt(x, z), z);
    private void Tick(int n) { for (int i = 0; i < n && main.Sim.Winner == -1; i++) main.TickOnce(); }
    private Vector2 Screen(Vector3 p) => main.World.ToScreen(p);
    private async Task Frames(int n) { for (int i = 0; i < n; i++) await main.ToSignal(main.GetTree(), SceneTree.SignalName.ProcessFrame); }

    private async Task Press(Key key, bool ctrl = false, bool shift = false)
    {
        main.GetViewport().PushInput(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = true, CtrlPressed = ctrl, ShiftPressed = shift }, true);
        main.GetViewport().PushInput(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = false });
        await Frames(2);
    }

    private async Task Click(Vector2 at, MouseButton button = MouseButton.Left)
    {
        Button_(at, button, true);
        Button_(at, button, false);
        await Frames(2);
    }

    private async Task Drag(Vector2 a, Vector2 b)
    {
        Button_(a, MouseButton.Left, true);
        main.GetViewport().PushInput(new InputEventMouseMotion { Position = b, GlobalPosition = b, Relative = b - a, ButtonMask = MouseButtonMask.Left }, true);
        Button_(b, MouseButton.Left, false);
        await Frames(2);
    }

    private void Button_(Vector2 at, MouseButton button, bool pressed) =>
        main.GetViewport().PushInput(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = button, Pressed = pressed }, true);
}

/// <summary>What the engine and the scripts complain about while the test runs. Without this it would only be a line in the log.</summary>
public sealed partial class Errors : Logger
{
    public int Count { get; private set; }
    public string First { get; private set; } = "";

    public override void _LogError(string function, string file, int line, string code, string rationale, bool editorNotify, int errorType, Godot.Collections.Array<ScriptBacktrace> scriptBacktraces)
    {
        if (errorType == (int)ErrorType.Warning) return;
        if (Count++ == 0) First = $"{(rationale != "" ? rationale : code)} in {function}, {file}:{line}";
    }
}
