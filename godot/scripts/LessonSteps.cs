using System;
using System.Collections.Generic;
using System.Linq;
using Game.Sim;
using Godot;
using GameSim = Game.Sim.Sim;

namespace HoloRts;

/// <summary>The tasks of the lessons about the factions and about pets. Economy and buildings are shown row by row.
/// For fighting there are trials (see Trials.cs): what a unit can do, a situation, and a goal that may be reached in any way.</summary>
public partial class Tutorial
{
    private const string Calm = "Nothing attacks your base by itself in this lesson. Buildings, units and upgrades are finished 3 times as fast as in a match.";

    /// <summary>How many of each kind there were when the task began.</summary>
    private readonly Dictionary<int, int> _from = [];
    private int _dark;
    private void Count()
    {
        _from.Clear();
        foreach (EntityDef d in main.Data.Entities) if (d.Faction == Sim.Players[main.Human].Faction) _from[d.Index] = Total(d);
    }
    /// <summary>Those that are there and those that are on their way.</summary>
    private int Total(EntityDef d) => Mine(e => e.Def == d).Count() + Coming(d) * d.Count;
    private int More(EntityDef d) => Total(d) - _from.GetValueOrDefault(d.Index);
    private int More(string id) => More(Def(id));
    private Entity? Ready1(string id) => Mine(e => e.Def.Id == id && e.Complete).OrderBy(e => !Clear(Over(e))).FirstOrDefault();

    // ---- Rows and arrows ----

    private IEnumerable<Entity> Cells => Mine(e => e.Def.Larvae);
    private Row[] Hatch(EntityDef d, int times, int cells = 1)
    {
        bool done = More(d) >= times * d.Count, chosen = main.Control.Selected().Count(e => e.Owner == main.Human && e.Def.Larvae && e.Complete) >= cells;
        string each = Me().Minerals < d.Cost ? Price(d) : $"{d.Cost} Penlight each";
        return
        [
            .. cells == 1 ? [new Row("@left", "Select The Cell", done || chosen)] : (Row[])[new("@left @twice", "Select both of The Cell", done || chosen)],
            new($"{PlayerControl.KeyAt(0)}", "Select hatchlings", done || chosen && main.Control.Mode == InputMode.Larvae),
            new($"{Slot(Def("adv_hq").Trains, d)}", times == 1 ? $"Hatch {Words.A(d.Name)}: {(each.EndsWith("each") ? $"{d.Cost} Penlight" : each)}" : $"Hatch {d.Name}{(d.Count > 1 ? " pairs" : "s")}, {times} times: {each}", done),
        ];
    }
    private Vector2? ToHatch(EntityDef d) => !Chosen(e => e.Def.Larvae && e.Complete) ? Over(Cells.FirstOrDefault(e => e.Complete)) : main.Control.Mode != InputMode.Larvae ? Button(c => c.Slot == 0) : Button(c => c.Shows == d.Id);

    /// <summary>What a building turns into or gets at its side. Those buttons begin in the lowest row.</summary>
    private Row[] Improve(EntityDef at, EntityDef into, string does)
    {
        bool begun = Improved(into);
        return
        [
            new("@left", $"Select the {at.Name}", begun || Chosen(e => e.Def == at)),
            new($"{PlayerControl.KeyAt(6 + Array.IndexOf([.. at.UpgradesTo, .. at.Addons], into.Index))}", $"{does}: {(begun || Me().Minerals >= into.Cost ? $"{into.Cost} Penlight{(into.Gas > 0 ? $", {into.Gas} Kirameki" : "")}" : Price(into))}", begun),
            new("", "Wait until it is finished", Ready1(into.Id) != null),
        ];
    }
    private bool Improved(EntityDef into) => Mine(e => e.Def == into || e.MorphTo == into.Index).Any();
    private Vector2? ToImprove(EntityDef at, EntityDef into) => Improved(into) ? null : !Chosen(e => e.Def == at) ? Over(Ready1(at.Id)) : Button(c => c.Shows == into.Id);

    /// <summary>Somebody who has skipped the task before still gets what this one needs.</summary>
    private Entity Need(string id, int x, int y) => Ready1(id) ?? _stage.Raise(id, main.Human, x, y, false);
    /// <summary>For whoever skips a task about a building: it stands at once, where the player has begun it, or else at this place.</summary>
    private Action Stand(EntityDef d, int x, int y)
    {
        bool there = _step < _far || More(d) > 0;
        return () =>
        {
            foreach (Entity w in Mine(e => e.Order.Type == OrderType.Build && e.Order.Target == 0 && e.Order.Def == d.Index)) _stage.Harvest([w]);
            Entity[] begun = [.. Mine(e => e.Def == d && !e.Complete)];
            foreach (Entity b in begun) _stage.Finish(b);
            if (!there && begun.Length == 0) _stage.Raise(d.Id, main.Human, x, y, false);
        };
    }
    /// <summary>The same for an add-on, or for what a building turns into.</summary>
    private Action Improve(EntityDef at, EntityDef into) => () =>
    {
        if (Mine(e => e.Def == into && !e.Complete || e.MorphTo == into.Index).FirstOrDefault() is { } begun) { _stage.Finish(begun); return; }
        if (Ready1(into.Id) != null || Mine(e => e.Def == at && e.Complete && !e.Aloft && (into.AddonOf < 0 || Sim.AddonOn(e) == null)).OrderBy(e => e.CellX).FirstOrDefault() is not { } b) return;
        if (into.AddonOf >= 0) { _stage.AddOn(b, into.Id, main.Human); return; }
        (b.MorphTo, b.MorphProgress) = (into.Index, 0);
        _stage.Finish(b);
    };
    private Action? _given;
    private void Need2Cells() { if (Cells.Count() < 2) _stage.Raise("adv_hq", main.Human, 30, 96, false); foreach (Entity c in Cells) if (c.Complete) c.Larvae = GameSim.MaxLarvae; }
    /// <summary>An add-on that stands and has light for the whole trial.</summary>
    private void NeedLight()
    {
        if (Hall is not { } hall) return;
        Entity light = Ready1("jus_comsat") ?? _stage.AddOn(hall, "jus_comsat", main.Human);
        light.Energy = Fix.FromInt(200);
    }

    private (int, int) Beaten() => (_foes - _stage.Units(Stage.Foe), _foes);
    private (int, int) Waves(int all) => (Math.Max(0, _stage.Part - (_stage.Units(Stage.Foe) > 0 ? 1 : 0)), all);
    private (int, int) Gone(string id, int all, int goal) => (_stage.Lent.Count == 0 ? 0 : all - _stage.Left(Stage.Foe, id).Count(), goal);
    private static readonly Row Fight = Note("A then @left", "Attack: fight every enemy on the way"), Walk = Note("M then @left", "Move: do not stop to fight");

    // ---- Advent ----

    private Step[] Advent()
    {
        Entity? Otomo() => Mine(e => e.Def.Id == "otomo_corrupt").FirstOrDefault();
        int Otomos() => Mine(e => e.Def.Id == "adv_infested").Sum(e => e.TrainQueue.Count);
        EntityDef cell = Def("adv_hq"), ruffian = Def("ruffian"), worker = Def("novelite"), balloon = Def("novelite_balloon"), sprout = Def("adv_creep"), tentacle = Def("adv_sunken"), prison = Def("adv_lair");
        return
        [
            Page("Advent", $"Advent wins with {Gold("numbers")}. Its units are cheap and fast, but each one is weak. All of them, workers included, hatch at {Gold("The Cell")}. Hurt units and buildings slowly heal by themselves.",
                () => [], Calm),

            new("Hatch several at once", () => $"Every unit hatches from a {Gold("hatchling")}. The Cell holds up to 3, and in a match a new one appears every 14 seconds. All 3 can hatch at the same time. One hatchling gives {Gold("two Ruffians")}.",
                () => Hatch(ruffian, 3), () => More(ruffian) >= 6, () => ToHatch(ruffian), () => (More(ruffian), 6), "At 3 hatchlings no new one appears, so use them soon.")
            { Enter = () => { foreach (Entity c in Cells) c.Larvae = GameSim.MaxLarvae; } },

            new("Build a second The Cell", () => $"{Gold("Only The Cell hatches units.")} Other buildings unlock new kinds, but never add hatchlings. To make more units at once, build another The Cell. The Novelite {Gold("turns into the building")}, so you have one worker less.",
                () => Build(cell, "Place it on free ground", 2), () => Cells.Count() >= 2, () => ToBuild(cell), Tip: "Most players build the second one at new Penlight, where it also serves as a new base.")
            { Skipped = () => Stand(cell, 30, 96) },

            new("Gloom", () => $"The dark ground is Gloom. {Gold("Most Advent buildings need it")}; only The Cell and the Kirameki Well do not. A Crystal Sprout spreads it farther.",
                () => Build(sprout, "Place it at the edge of the Gloom", _from.GetValueOrDefault(sprout.Index) + 1), () => More(sprout) > 0, () => ToBuild(sprout), Tip: "Other factions cannot build on Gloom.")
            { Skipped = () => Stand(sprout, 24, 97) },

            new("Replace your workers", () => $"Your buildings have used up workers. Hatch 2 Novelites, and a {Gold("Novelite Balloon")}: it adds 8 supply, and as a Lookout it reveals hidden enemies. Balloons have no weapon, so keep them over your base.",
                () => More(worker) < 2 ? [.. Hatch(worker, 2), Hatch(balloon, 1)[2]] : [.. Hatch(balloon, 1)[..2], Hatch(worker, 2)[2], Hatch(balloon, 1)[2]],
                () => More(worker) >= 2 && More(balloon) >= 1, () => ToHatch(More(worker) < 2 ? worker : balloon))
            { Enter = () => { foreach (Entity c in Cells) if (c.Complete) c.Larvae = GameSim.MaxLarvae; } },

            new("Towers", () => $"A Crystal Sprout cannot fight, but it can evolve. An {Gold("Abyss Tentacle")} hits ground units. An {Gold("Eye Tower")} hits air units and is a Lookout.",
                () => Improve(sprout, tentacle, "Abyss Tentacle"), () => Ready1("adv_sunken") != null, () => ToImprove(sprout, tentacle), Tip: "The Eye Tower also needs a Forbidden Library.")
            { Skipped = () => Improve(sprout, tentacle), Enter = () => { if (Ready1("adv_sunken") == null) Need("adv_creep", 24, 97); } },

            new("Hatch from both", () => Cells.Count(e => e.Complete) < 2 ? "Your second The Cell is still growing. Use the hatchlings of the first one in the meantime." : $"You now have two of The Cell, and {Gold("twice the hatchlings")}. Select both, and the same key uses the hatchlings of both.",
                () => Cells.Count(e => e.Complete) < 2 ? [new("", "Wait until it is finished")] : Hatch(ruffian, 4, 2), () => Cells.Count(e => e.Complete) >= 2 && Did("both", main.Control.Selected().Count(e => e.Def.Larvae) >= 2) && More(ruffian) >= 8,
                () => Cells.Count(e => e.Complete) < 2 ? null : ToHatch(ruffian), () => (More(ruffian), 8), "Give both the same group number, and hatch from anywhere on the map.")
            { Enter = Need2Cells },

            Try("Win with numbers", () => $"10 Otomo Riflemen hold the hill. Ruffians have to come close to bite, so {Gold("the first ones there get shot")}. 10 Ruffians wait below the hill, and that is not enough. Your others are at your base.",
                Trial.Surround(), () => [Fight, Note("M then @left", "Move: gather first")], "Defeat all Riflemen on the hill",
                "Bring at least 20 Ruffians to the foot of the hill. Attack only when all of them are there.", "With 20 or more, most Ruffians reach the Riflemen alive, and together they bite faster than they fall.", Beaten),

            Try("Ambush", () => $"Spiked Pebbles {Gold("attack only while burrowed")}, and their spikes hit everything in a line. Without a Lookout, nobody can shoot back. 14 Riflemen want to come up the ramp to your base.{In(25)}",
                Trial.Ambush(), () => [Note(KeyOf("burrow_spike"), "Burrow, and come out again"), Walk], "Defeat all Riflemen",
                "Move all 3 Spiked Pebbles to the top of the ramp, and burrow them before the Riflemen come.", "The Riflemen came in a line and had no Lookout, so they could neither dodge nor shoot back.", Beaten, "In a match, Pebbles evolve into them after the upgrade Spike Growth at the Gem Mine."),

            new("Evolve The Cell", () => $"Stronger units need a stronger The Cell. As a {Gold("Grand Prison")} it unlocks the Birdcage Tower for Jailbirds, and Spike Growth for Spiked Pebbles. It hatches units while it evolves.",
                () => Improve(cell, prison, "Grand Prison"), () => Ready1("adv_lair") != null, () => ToImprove(cell, prison), Tip: "One Grand Prison is enough. Later it can evolve once more, into an Abyssal Prison.")
            { Skipped = () => Improve(cell, prison), Enter = () => { if (Ready1("adv_lair") == null) Need("adv_hq", 30, 96); } },

            Try("Raid the workers", () => $"Jailbirds fly {Gold("over cliffs and walls")}. This enemy base has Firework Towers and Riflemen at its front. Without workers it cannot pay for anything.",
                Trial.Raid(), () => [Walk, Note("Shift + @right", "Queue several moves"), Fight], "Defeat 8 of the 10 workers",
                "Fly around the base in the south, outside the range of the towers, and attack from behind. The Penlight is at the back.", "The towers were at the front. Jailbirds can choose where to attack, so the enemy has to defend everywhere.", () => Gone("otomo_worker", 10, 8), "Each Jailbird shot hits up to 3 targets."),

            Try("Pages", () => $"A Page flies and has no weapon, but its {Gold("Living Pages")} destroy any ground unit at once, and two of them rise in its place. Three Rosarians in Artillery Mode guard this field. They hit everything on the ground, but {Gold("nothing in the air")}.",
                Trial.Spells(), () => [Note($"{KeyOf("broodling")} then @left", "Living Pages, 150 energy"), Note($"{KeyOf("ensnare")} then @left", "Sticky Ink: slows units, reveals hidden ones, 75 energy"), Note($"{KeyOf("parasite")} then @left", "Bookmark: see what a unit sees, 75 energy")], "Destroy all 3 Rosarians",
                "Select one Page at a time and use Living Pages on one Rosarian each. They reach 9 cells, so stay away from the Riflemen behind.", "One spell for 150 energy destroyed a unit that costs far more. Use it on the strongest ones.", () => (_stage.Lent.Count == 0 ? 0 : 3 - _stage.Left(Stage.Foe, "rosarian_siege").Count(), 3), "Pages need a Grand Prison. Living Pages and Sticky Ink are upgrades.", () => _stage.Learn(main.Human, "up_broodling", "up_ensnare")),

            Try("Corrupt a Hall", () => $"A Page can {Gold("take over a Hall of Justice")} that has less than half of its health. It costs no energy, but the Page has to fly right up to it. Your Ruffians can do the damage.",
                Trial.Corrupt(), () => [Note("@left", "Select the Hall of Justice to see its health"), Note($"{KeyOf("infest")} then @left", "Page: Corrupt the Hall of Justice"), Fight, Note("S", "Stop attacking")], "Take over the Hall of Justice",
                "Defeat the 3 Riflemen first, then attack the Hall with the Ruffians. Send a Page to it at the same time, and use Corrupt as soon as its health is below 750.", "The Corrupted Hall is yours. Now make use of it.", () => (_won ? 1 : 0, 1), "Do not wait too long: a building of Justice below one third of its health burns down."),

            Try("Corrupted Otomos", () => $"The Corrupted Hall trains {Gold("Corrupted Otomos")}. They run into the enemy and {Gold("burst for 500 Splash damage")}, once. 2 Riflemen and 3 Otomo Medics stand close together in the west. Train a Corrupted Otomo and send it at them.",
                Trial.Burst(), () =>
                [
                    new("@left", "Select the Corrupted Hall", _won || Otomo() != null || Otomos() > 0 || Chosen(e => e.Def.Id == "adv_infested")),
                    new($"{PlayerControl.KeyAt(0)}", "Train a Corrupted Otomo", _won || Otomo() != null || Otomos() > 0),
                    new("", "Wait until it is trained", _won || Otomo() != null),
                    new("@left", "Select the Corrupted Otomo", _won || Chosen(e => e.Def.Id == "otomo_corrupt")),
                    new("@right", "On one of them: run there and burst", _won),
                ], "Defeat at least 3 of them with one burst",
                "Right click the one in the middle. If the Riflemen shoot the Corrupted Otomo down on its way, train two and send both at once.", "One Corrupted Otomo is lost with its burst, but it takes a whole group with it.", () => (_won ? 1 : 0, 1), "The burst hurts your own units too, so keep them away.")
                with { First = () => _won || _failed > 0 ? null : Otomo() is { } o ? Chosen(e => e.Def.Id == "otomo_corrupt") ? _stage.Left(Stage.Foe).FirstOrDefault() is { } foe ? Near(foe) : null : Near(o)
                    : Otomos() > 0 || Mine(e => e.Def.Id == "adv_infested").FirstOrDefault() is not { } hall ? null : Chosen(e => e == hall) ? Button(c => c.Shows == "otomo_corrupt") : Near(hall) },

            Try("Ink Cloud", () => $"{Gold("Ranged attacks cannot hurt ground units under an Ink Cloud")}, but Ruffians still bite. Two Rose Bunkers full of Riflemen block the way.",
                Trial.Ink(), () => [Note($"{KeyOf("swarm")} then @left", "Bookwyrm: Ink Cloud, 100 energy"), Fight], "Destroy both Rose Bunkers and everyone there",
                "Select the Bookwyrms and put one Ink Cloud on each Rose Bunker. Then send the Ruffians in under the clouds.", "Riflemen in a Rose Bunker shoot from afar, and all of those shots missed.", Beaten, "Bookwyrms come late in a match: they need an Abyssal Prison and an Ink Pond."),

            Try("The last battle", () => $"This is a second base of Justice, and your whole army is ready. {Gold("Use everything you have learned.")} You can also hatch more units at home.",
                Trial.LastAdvent(), () => [Note($"{KeyOf("swarm")} then @left", "Bookwyrm: Ink Cloud"), Note(KeyOf("burrow_spike"), "Spiked Pebble: burrow"), Fight], "Destroy the Hall of Justice",
                "Put Ink Clouds on the two Rose Bunkers, and attack under them with all Ruffians and Pebbles at once.", "You are ready to play Advent in a real match."),

            Page("Advent in a match", $"{Gold("First:")} Abyss Cave, Ruffians and a second The Cell. Then a Gem Mine for Pebbles, which also hit air units.\n{Gold("Good:")} many units from several sides, Spiked Pebbles on ramps, Jailbirds at the enemy's workers.\n{Gold("Avoid:")} unused hatchlings, and Ruffians against Otomo Flamers, who burn whole groups.\n{Gold("Later:")} Pages destroy one ground unit at once, and take over damaged Halls of Justice. Novelknights break through strong defenses.\n{Gold("Upgrades:")} the Forbidden Library for units on the ground, and the Birdcage Tower for those in the air.",
                () => [], "Press FINISH to go back to the list of tutorials."),
        ];
    }

    // ---- Justice ----

    private int _hurt;
    private Entity? Burning => Sim.Get(_hurt) is { IsBuilding: true } b && b.Owner == main.Human ? b : null;

    private Step[] Justice()
    {
        EntityDef office = Def("jus_ebay"), shop = Def("jus_factory"), annex = Def("jus_machine"), ground = Def("jus_barracks"), hall = Def("jus_hq"), light = Def("jus_comsat"), silo = Def("jus_silo"), verdict = Def("verdict");
        Entity? Silo() => Ready1(silo.Id) ?? One(silo);
        Entity? Spare() => Mine(e => e.Def == hall && e.Complete && Sim.AddonOn(e) == null).OrderByDescending(e => e.CellX).FirstOrDefault();
        bool Arming() => Silo() is { } s && (s.Loaded || s.TrainQueue.Count > 0);
        void ArmOne()
        {
            Entity s = Silo() is { } there ? _stage.Finish(there) : _stage.AddOn(Spare() ?? _stage.Raise("jus_hq", main.Human, 31, 94, false), silo.Id, main.Human);
            s.TrainQueue.Clear();
            s.TrainStarted = false;
            s.TrainProgress = 0;
            s.Loaded = true;
        }
        bool Aloft() => Did("up", Mine(e => e.Aloft).Any());
        bool Landed() => Aloft() && Did("down", !Mine(e => e.Aloft || e.Shift > 0).Any());
        return
        [
            Page("Justice", $"Justice wins with {Gold("range and preparation")}: bunkers, mines and artillery. Its units are slow to move, so pick your place before the fight. Nothing heals by itself: Otomo Medics heal Otomos, and workers repair machines and buildings.",
                () => [], Calm),

            new("Workers stay and build", () => $"An Otomo Worker {Gold("stays at the site")} until the building is finished. Protect it there. A Design Office has the upgrades for all Otomos.",
                () => Build(office, "Place it on free ground", _from.GetValueOrDefault(office.Index) + 1), () => More(office) > 0, () => ToBuild(office), Tip: "If the worker falls, right click the site with another one.")
            { Skipped = () => Stand(office, 20, 104) },

            new("Put out the fire", () => $"A building of Justice below one third of its health {Gold("burns")}, and the fire destroys it in the end. This {Burning?.Def.Name ?? ground.Name} is burning. Repair it.",
                () =>
                [
                    new("@left", "Select an Otomo Worker", Worker() || Mending()),
                    new($"{KeyOf("repair")} then @left", "On the burning building: repair it", Mending()),
                    new("", "Wait until the fire is out", Burning is { } b && !Sim.Burns(b)),
                ],
                () => Burning is { } b && !Sim.Burns(b) && _did.Contains("mend"), () => Mending() ? null : Worker() ? Over(Burning) : Over(Idler), Tip: "Several workers repair faster. Machines are repaired in the same way.")
            { Enter = () => { Entity b = Need("jus_barracks", 25, 105); b.Hp = b.Def.MaxHp / Fix.FromInt(4); _hurt = b.Id; } },

            new("Add-ons", () => $"Some buildings can build an add-on at their {Gold("right side")}. The Machine Annex lets the {shop.Name} train Rosarians, and has the upgrades for its machines. Always leave room for it.",
                () => Improve(shop, annex, "Machine Annex"), () => Ready1("jus_machine") != null, () => ToImprove(shop, annex), Tip: "The building cannot train units until its add-on is finished.")
            { Skipped = () => Improve(shop, annex), Enter = () => Need("jus_factory", 32, 105) },

            new("Move a building", () => $"Most buildings of Justice {Gold("can fly")}. Use it to move to new Penlight, to save a building, or to close a ramp.",
                () =>
                [
                    new("@left", $"Select the {ground.Name}", Aloft() || Chosen(e => e.Def == ground)),
                    new("L", "Lift off", Aloft()),
                    new("L then @left", "On free ground: land there", Landed()),
                ],
                Landed, () => Aloft() ? null : !Chosen(e => e.Def == ground) ? Over(Ready1("jus_barracks")) : Button(c => c.Key == Key.L), Tip: "It cannot work in the air, and an add-on stays behind.")
            { Enter = () => Need("jus_barracks", 25, 105) },

            Try("Hold the ramp", () => $"{Gold("Riflemen in a Rose Bunker")} shoot farther and cannot be hurt until it is destroyed. It holds 4. Otomo Medics heal those outside. Three packs of Ruffians want to come up the ramp.{(_stage.Part == 0 ? In(20) : "")}",
                Trial.Gate(), () => [Note("@right", "On the Rose Bunker: go inside"), Note("H", "Hold position"), Fight], "Defeat all 3 packs",
                "Send 4 Riflemen into the Rose Bunker. Keep the others and the Otomo Medics right behind it.", "The Ruffians had to bite through the Rose Bunker first, while everyone shot at them.", () => Waves(3), "An Otomo Worker can repair the Rose Bunker during the fight."),

            Try("Energy Drink", () => $"Riflemen and Flamers can have an {Gold("Energy Drink")}: for 12 seconds they walk faster and attack twice as fast. It costs each of them 10 health. 12 Pebbles hold the hill.",
                Trial.Drink(), () => [Note(KeyOf("stim"), "Energy Drink, for all selected"), Fight, Note("@left @twice", "Select all of a kind")], "Defeat all Pebbles",
                "Attack with everyone together. When the first shots fall, select the Riflemen and Flamers and give them the Energy Drink once.", "Twice as many shots in the same time decide a short fight. Otomo Medics heal the 10 health afterwards.", Beaten, "An upgrade at the Otomo Academy.", () => _stage.Learn(main.Human, "up_stim")),

            Practice("Otomo Medics", () => $"Otomo Medics heal by themselves, and have two abilities. {Gold("Tune-Up")} removes all harmful effects from a unit. {Gold("Flash Photo")} blinds an enemy for good: a blinded Lookout no longer reveals hidden units.",
                [new("restore", "otomo_medic", "otomo_marine", new($"{KeyOf("restore")} then @left", "On the Rifleman in Sticky Ink: Tune-Up")), new("flare", "otomo_medic", "novelite_balloon", new($"{KeyOf("flare")} then @left", "On the Novelite Balloon: Flash Photo"))],
                () => { _stage.Learn(main.Human, "up_restore", "up_flare"); _stage.Give("otomo_medic", main.Human, 76, 86, 1, 200); _stage.Give("otomo_marine", main.Human, 76, 89)[0].Ensnare = 600; _stage.Give("novelite_balloon", Stage.Foe, 83, 86); },
                "Both are upgrades at the Otomo Academy. Tune-Up costs 50 energy, Flash Photo 75. Here energy comes back at once."),

            Try("Artillery Mode", () => $"Six Abyss Tentacles guard this field, and they reach as far as a Rosarian. In {Gold("Artillery Mode")} a Rosarian reaches almost twice as far, but it cannot move.",
                Trial.Siege(), () => [Note(KeyOf("siege"), "Artillery Mode, and back to walking"), Walk], "Destroy all 6 Abyss Tentacles",
                "Stop well before the first Abyss Tentacle and turn on Artillery Mode there. When the closest ones are gone, move up and do it again.", "Artillery Mode reaches 12 cells. The Abyss Tentacles could not reach back.", () => (_stage.Lent.Count == 0 ? 0 : 6 - _stage.Left(Stage.Foe).Count(), 6), "Artillery does not hit targets that are very close, or in the air.", () => _stage.Learn(main.Human, "up_siege")),

            Try("Mines", () => $"A Grem is fast, but too weak to stop 18 Ruffians. It carries {Gold("3 hidden mines")}. Each one jumps at the first enemy that comes close and hurts everyone around it.{In(30)}",
                Trial.Mines(), () => [Note($"{KeyOf("mine")} then @left", "Lay a mine"), Note("Shift", "Hold it to queue several"), Walk], "Defeat all Ruffians",
                "Lay all 9 mines on the ramp, a few steps apart. Then move the Grems back, and attack whoever is left.", "The Ruffians ran close together, so each mine hit several of them.", Beaten, enter: () => _stage.Learn(main.Human, "up_mines")),

            new("Searchlight Tower", () => $"The {hall.Name} can have an add-on too. The Searchlight Tower lights up {Gold("any place on the map")} for 11 seconds, and reveals hidden enemies there.",
                () => Improve(hall, light, "Searchlight Tower"), () => Ready1("jus_comsat") != null, () => ToImprove(hall, light), Tip: "It requires an Otomo Academy. Each use costs 50 energy.")
            { Skipped = () => Improve(hall, light) },

            Try("Hidden enemies", () => $"Somewhere in the red circle, {Gold("Spiked Pebbles are burrowed")}. Your Riflemen cannot shoot what they cannot see. The Searchlight Tower in your base has energy for 4 uses.",
                Trial.Hidden(), () => [Note("@left", "Select the Searchlight Tower"), Note($"{KeyOf("scan")} then @left", "Light up a place, also on the minimap"), Fight], "Defeat both Spiked Pebbles",
                "Light up the red circle, and attack at once while the light lasts. If it goes out too early, light up the same place again.", "Riflemen shoot everything they can see. Without the light they would have fallen without one shot.", Beaten, "Firework Towers and Chattini Scientists are Lookouts too.", () => NeedLight()),

            Try("Chattini Pilots", () => $"A Chattini Pilot can {Gold("hide while its energy lasts")}, about 2 minutes here. Only a Lookout reveals it. 12 Pebbles guard these workers, and they have no Lookout.",
                Trial.Pilots(), () => [Note(KeyOf("cloak_wraith"), "Hide, and show yourself again"), Walk, Fight], "Defeat 6 of the 8 workers",
                "Select all 4 Chattini Pilots and hide before you fly close. Then attack the workers behind The Cell.", "The Pebbles could not see who was shooting. Hidden Pilots force the enemy to build Lookouts everywhere.", () => Gone("novelite", 8, 6), "Hiding is an upgrade at the Control Tower.", () => _stage.Learn(main.Human, "up_wraith_cloak")),

            Practice("Chattini Scientists", () => $"A Chattini Scientist has no weapon. It is a Lookout, and it has three abilities: a {Gold("Barrier")} for one unit, a {Gold("Power Cut")} against shields and energy, and a {Gold("Toxic Beam")} that only hurts mascots.",
                [
                    new("matrix", "chattini_vessel", "otomo_marine", new($"{KeyOf("matrix")} then @left", "On the Rifleman: Barrier, absorbs 250 damage")),
                    new("emp", "chattini_vessel", "brat", new($"{KeyOf("emp")} then @left", "On the Brats: Power Cut, their shields are gone")),
                    new("irradiate", "chattini_vessel", "ruffian", new($"{KeyOf("irradiate")} then @left", "On a Ruffian: Toxic Beam, hurts all beside it too")),
                ],
                () => { _stage.Learn(main.Human, "up_emp", "up_irradiate"); _stage.Give("chattini_vessel", main.Human, 78, 86, 1, 200); _stage.Give("otomo_marine", main.Human, 76, 89); _stage.Give("brat", Stage.Foe, 84, 83, 4); _stage.Give("ruffian", Stage.Foe, 84, 88, 3); },
                "Barrier and Power Cut cost 100 energy, Toxic Beam 75. Keep your own units away from a target of the Toxic Beam.",
                () => new("", "Wait until the Toxic Beam has defeated them", !_stage.Left(Stage.Foe, "ruffian").Any(e => e.Irradiate > 0))),

            Try("Otomo Phantoms", () => $"An Otomo Phantom can {Gold("hide")}, and {Gold("Impound")} disables a machine for 44 seconds. These 3 Rosarians are machines. Once all 3 are impounded, 8 Riflemen come to help you destroy them.",
                Trial.Impound(), () => [Note(KeyOf("cloak_ghost"), "Hide, 25 energy"), Note($"{KeyOf("lockdown")} then @left", "Impound a machine, 100 energy"), new("", "Impound all 3 Rosarians", _won || _stage.Part > 0), Fight], "Destroy all 3 Rosarians",
                "Select all 3 Otomo Phantoms and hide first. Then use Impound on one Rosarian after the other: each time one Phantom does it. When the Riflemen arrive, attack with them right away.", "An impounded machine cannot move or attack, so 8 Riflemen destroyed 3 Rosarians without a loss.", () => Gone("rosarian", 3, 3), "Both are upgrades at the Covert Office. Otomo Phantoms also shoot farther than Riflemen.", () => _stage.Learn(main.Human, "up_ghost_cloak", "up_lockdown")),

            Practice("Chattini Battleships", () => $"The Chattini Battleship is the strongest machine of Justice. Its {Gold("Giga Cannon")} does 260 damage to one target, more than any other shot. It {Gold("charges for 3 seconds")} first, and another order stops it. Use it on large units and towers.",
                [new("yamato", "chattini_cruiser", "novelknight", new($"{KeyOf("yamato")} then @left", "On the Novelknight: Giga Cannon"))],
                () => { _stage.Learn(main.Human, "up_yamato"); _stage.Give("chattini_cruiser", main.Human, 76, 86, 1, 200); _stage.Give("novelknight", Stage.Foe, 84, 86); },
                "It costs 150 energy, and is an upgrade at the Physics Lab."),

            new("The Verdict Silo", () => $"The {Gold("Final Verdict")} is the strongest weapon in the game. It needs a {Gold("Verdict Silo")}, an add-on of a {hall.Name}. This second Hall has room for it. Then arm one in the silo: {verdict.Cost} Penlight, {verdict.Gas} Kirameki and {verdict.SupplyHalves / 2} supply.",
                () =>
                [
                    new("@left", $"Select the second {hall.Name}", Silo() != null || Chosen(e => e == Spare())),
                    new($"{PlayerControl.KeyAt(6 + Array.IndexOf([.. hall.UpgradesTo, .. hall.Addons], silo.Index))}", $"Verdict Silo: {(Silo() != null || Me().Minerals >= silo.Cost ? $"{silo.Cost} Penlight, {silo.Gas} Kirameki" : Price(silo))}", Silo() != null),
                    new("", "Wait until it is finished", Silo() is { Complete: true }),
                    new("@left", "Select the Verdict Silo", Arming() || Silo() is { Complete: true } && Chosen(e => e.Def == silo)),
                    new($"{PlayerControl.KeyAt(0)}", "Arm a Final Verdict", Arming()),
                    new("", "Wait until it is armed", Silo() is { Loaded: true }),
                ],
                () => Silo() is { Loaded: true },
                () => Silo() is not { } s ? !Chosen(e => e == Spare()) ? Over(Spare()) : Button(c => c.Shows == silo.Id) : !s.Complete || Arming() ? null : !Chosen(e => e == s) ? Over(s) : Button(c => c.Shows == verdict.Id),
                Tip: "In a match it needs a Research Institute with a Covert Office first. Each silo holds one Final Verdict.")
            {
                Skipped = () => ArmOne,
                Enter = () =>
                {
                    if (Ready1("jus_covert") == null) { Entity lab = Need("jus_science", 38, 108); (int x, int y) = GameSim.AddonSite(lab); _stage.Raise("jus_covert", main.Human, x, y, false); }
                    for (int i = Mine(e => e.Def.Id == "jus_supply").Count(); i < 8; i++) _stage.Raise("jus_supply", main.Human, 11 + i * 3, 114, false);
                    Entity spare = Spare() ?? Silo() ?? _stage.Raise("jus_hq", main.Human, 31, 94, false);
                    Show(spare.Pos);
                },
            },

            Try("The Final Verdict", () => $"An {Gold("Otomo Phantom")} points at the target, and the Final Verdict falls there: {Gold("500 damage")}, in a circle 8 cells wide on every side. It takes 14 seconds, and the Phantom {Gold("must stand still")} until it lands. This Phantom is already hidden, so the 24 Pebbles cannot see it.",
                Trial.Verdict(), () => [Note($"{KeyOf("nuke")} then @left", "Final Verdict: point at the middle of them")], "Defeat 20 of the 24 Pebbles",
                "Select the Otomo Phantom, press the key and click the middle of the Pebbles. It walks into range by itself. Give it no other order until the explosion.", "The enemy hears a warning and sees a red dot. Without a Lookout nobody finds the Phantom in time.", () => (Math.Min(20, _foes - _stage.Units(Stage.Foe)), 20), "It also destroys buildings. Keep your own units away: it hurts friends too.",
                () => { _stage.Learn(main.Human, "up_ghost_cloak"); ArmOne(); }),

            Try("The last battle", () => _stage.Part == 0 ? $"A large pack attacks {Gold("your base")} first. Get ready at the ramp.{In(25)}" : $"Now destroy {Gold("the enemy base")} in the red circle. Hidden enemies may wait on the way. You can also train more units at home.",
                Trial.LastJustice(), () => [Note(KeyOf("siege"), "Rosarian: Artillery Mode"), Note($"{KeyOf("mine")} then @left", "Grem: lay a mine"), Note($"{KeyOf("scan")} then @left", "Searchlight Tower: light up a place")], "Hold your base, then destroy The Cell",
                "Move in short steps: Rosarians into Artillery Mode, Riflemen in front of them, and light up the ground before you enter it.", "You are ready to play Justice in a real match.", enter: () => { _stage.Learn(main.Human, "up_siege", "up_mines"); NeedLight(); }),

            Page("Justice in a match", $"{Gold("First:")} a Training Ground, and a Rose Bunker at your ramp. Then a Gremlin Workshop with a Machine Annex.\n{Gold("Good:")} Riflemen with Otomo Medics, Rosarians in Artillery Mode on high ground, mines on every path.\n{Gold("Avoid:")} walking Rosarians without Riflemen around them, and buildings left on fire.\n{Gold("Later:")} Chattini Pilots can hide, and an Otomo Phantom guides the Final Verdict: 500 damage in a large area.\n{Gold("Upgrades:")} the Design Office for Otomos, and the Armory for everyone else.",
                () => [], "Press FINISH to go back to the list of tutorials."),
        ];

        bool Mending() => Did("mend", Burning is { } b && Mine(e => e.Def.IsWorker && e.Order.Type == OrderType.Repair && e.Order.Target == b.Id).Any());
    }

    // ---- Promise ----

    private Step[] Promise()
    {
        EntityDef crystal = Def("pro_pylon"), dial = Def("pro_cannon");
        Entity[] Both(string id) => [.. main.Control.Selected().Where(e => e.Owner == main.Human && e.Def.Id == id)];
        bool Seraph() => Did("seraph", Mine(e => e.Def.Id == "irystocrat_seraph").Any());
        bool Nightmare() => Did("nightmare", Mine(e => e.Def.Id == "hooman_nightmare").Any());
        return
        [
            Page("Promise", $"Promise wins with {Gold("few but strong units")}. Each one is expensive, so losing one hurts. Every unit and building has a shield, which recharges by itself after a fight. Lost health never comes back.",
                () => [], Calm),

            new("Hope Crystals", () => $"The Hope Crystal is {Gold("your most important building")}. It adds 8 supply, and it gives {Gold("power")} to the ground around it. Almost all other buildings have to stand on that ground. Build one now.",
                () => Build(crystal, "Place it on free ground", _from.GetValueOrDefault(crystal.Index) + 1), () => More(crystal) > 0, () => ToBuild(crystal), Tip: "A Sapling only starts a building and is free again at once, so one Sapling can start your whole base.")
            { Skipped = () => Stand(crystal, 21, 104) },

            new("Power", () => $"The blue area shows {Gold("where there is power")}. You can only place a Sundial inside it. A Sundial is a tower that hits ground and air units, and it is a Lookout.",
                () => Build(dial, "Place it near a Hope Crystal", _from.GetValueOrDefault(dial.Index) + 1), () => More(dial) > 0, () => ToBuild(dial), Tip: "A tower without power does not shoot.")
            { Skipped = () => Stand(dial, 28, 111), Enter = () => Need("pro_forge", 28, 108) },

            new("A lost Hope Crystal", () => $"The enemy has destroyed the Hope Crystal beside this Hour Gate. Its 8 supply are gone, and {Gold("the Hour Gate has no power")}: it cannot train anybody. Give it power again.",
                () =>
                [
                    new("@left", "Select the Hour Gate: it has no power", Seen()),
                    .. Build(crystal, "Place it right next to the Hour Gate", _from.GetValueOrDefault(crystal.Index) + 1).Where(r => r.Done != null),
                    new("", "Wait until the Hour Gate has power", Lit()),
                ],
                () => Seen() && Lit(), () => Gate() is not { } g ? null : !Seen() ? Over(g) : More(crystal) > 0 ? null : ToBuild(crystal, g),
                Tip: "Enemies attack Hope Crystals first. Put two next to important buildings, so that one can fall.")
            {
                Enter = () =>
                {
                    Entity[] crystals = [.. Mine(e => e.Def == crystal)];
                    (int x, int y) = ((int X, int Y)[])[(26, 93), (36, 97), (12, 93), (20, 90), (32, 92)] is var spots ? spots.OrderByDescending(p => crystals.Min(c => (c.Pos - Stage.At(p.X, p.Y)).LengthSquared.Raw)).First() : default;
                    Entity g = _stage.Raise("pro_gate", main.Human, x, y);
                    _dark = g.Id;
                    Show(g.Pos);
                },
            },

            new("Merge two into one", () => $"Two IRyStocrats merge into a {Gold("Seraph IRyStocrat")}: a strong shield, and attacks with Splash. Two Hoomans merge into a {Gold("Nightmare Hooman")}, which fights with abilities only. You have two of each here.",
                () =>
                [
                    new("@left @twice", "Select both IRyStocrats", Seraph() || Both("irystocrat").Length >= 2),
                    new(KeyOf("ascend"), "Ascend: merge them", Seraph()),
                    new("@left @twice", "Select both Hoomans", Nightmare() || Both("hooman").Length >= 2),
                    new(KeyOf("nightmare"), "Nightmare: merge them", Nightmare()),
                ],
                () => Seraph() && Nightmare(), () => !Seraph() ? Both("irystocrat").Length >= 2 ? Button(c => c.Key == Key.R) : Over(Mine(e => e.Def.Id == "irystocrat").FirstOrDefault()) : Both("hooman").Length >= 2 ? Button(c => c.Key == Key.R) : Over(Mine(e => e.Def.Id == "hooman").FirstOrDefault()),
                Tip: "They cannot be separated again. Merge IRyStocrats that have used up their energy.")
            {
                Crowd = () => !Seraph() ? Both("irystocrat").Length >= 2 ? [] : Mine(e => e.Def.Id == "irystocrat") : Nightmare() || Both("hooman").Length >= 2 ? [] : Mine(e => e.Def.Id == "hooman"),
                Enter = () => { _stage.Give("irystocrat", main.Human, 20, 94, 2, 100); _stage.Give("hooman", main.Human, 24, 94, 2); main.Control.GoHome(); },
            },

            Try("Refill the shields", () => $"A {Gold("Halo Fountain")} turns its energy into shield for the units around it. 4 Brats have just come out of a fight, and {Gold("their shields are empty")}. 10 Ruffians are on their way to them.{In(20)}",
                Trial.Shields(), () => [Note("@left", "Select the Halo Fountain"), Note(KeyOf("refill"), "Refill the shields nearby"), Fight], "Defeat all Ruffians",
                "Press Refill before the Ruffians arrive, while the Brats stand next to the Halo Fountain. Let the Ruffians come to you.", "Full shields gave each Brat 60 more health. Without them, 4 Brats lose this fight.", Beaten, "Shields come back by themselves too, but slowly. The light blue bar shows them."),

            Try("Storm of Hope", () => $"IRyStocrats have no weapon. Their {Gold("Storm of Hope")} does 112 damage over 3 seconds to everyone in its area, {Gold("friend or foe")}. 12 Pebbles stand close together on the hill.",
                Trial.Storm(), () => [Note($"{KeyOf("storm")} then @left", "Storm of Hope, 75 energy"), Walk], "Defeat all Pebbles",
                "Keep the Brats back. Bring the IRyStocrats closer together, and cast one Storm of Hope after the other on different spots of the group.", "A crowd cannot leave the storm fast enough. Each Storm of Hope hits everyone who stands in it.", Beaten, "Two storms on the same spot do not add up.", () => _stage.Learn(main.Human, "up_storm")),

            Practice("Mirror Image", () => $"IRyStocrats can also make {Gold("2 copies of a unit")}. Copies do no damage and last 56 seconds, but the enemy shoots at them. Send them in first.",
                [new("mirror", "irystocrat", "brat", new($"{KeyOf("mirror")} then @left", "On the Brat: Mirror Image"))],
                () => { _stage.Learn(main.Human, "up_mirror"); _stage.Give("irystocrat", main.Human, 76, 86, 1, 200); _stage.Give("brat", main.Human, 81, 86); },
                "It costs 100 energy, and is an upgrade at the Twilight Chapel. A copy takes double damage."),

            Practice("Nightmare Hoomans", () => $"A Nightmare Hooman has no weapon, but three abilities. {Gold("Backfire")} turns the energy of a unit into damage to it. {Gold("Bad Dream")} stuns all mascots in an area. {Gold("Hypnotic Stare")} makes an enemy unit yours for good.",
                [
                    new("backfire", "hooman_nightmare", "bookwyrm", new($"{KeyOf("backfire")} then @left", "On the Bookwyrm: Backfire")),
                    new("bad_dream", "hooman_nightmare", "ruffian", new($"{KeyOf("bad_dream")} then @left", "On the Ruffians: Bad Dream, 7 seconds")),
                    new("stare", "hooman_nightmare", "novelknight", new($"{KeyOf("stare")} then @left", "On the Novelknight: Hypnotic Stare")),
                ],
                () => { _stage.Learn(main.Human, "up_bad_dream", "up_stare"); _stage.Give("hooman_nightmare", main.Human, 76, 86, 1, 200); _stage.Give("bookwyrm", Stage.Foe, 81, 83, 1, 200); _stage.Give("ruffian", Stage.Foe, 82, 88, 6); _stage.Give("novelknight", Stage.Foe, 85, 85); },
                "Hypnotic Stare uses up the whole shield, so use it from behind your army. Backfire is always there, the others are upgrades."),

            Try("Never seen", () => $"Hoomans are {Gold("always hidden")}. Only a Lookout reveals them. Here an Eye Tower watches one side of the way to the enemy's workers, and 8 Pebbles wait beside it.",
                Trial.Shadows(), () => [Walk, Note("Shift + @right", "Queue several moves"), Fight], "Defeat 6 of the 8 workers",
                "The Eye Tower stands in the south. Walk past it in the north, close to the cliff.", "Without a Lookout nearby, the Pebbles could not attack your Hoomans at all.", () => Gone("novelite", 8, 6), "Destroy or avoid the Lookout first. Novelite Balloons are Lookouts too."),

            Try("Bake first", () => $"A Sanallite sends out {Gold("Fresh Buns")}, and it has to bake each one before: 15 Penlight each, up to 5. Without them it cannot attack. 14 Pebbles are on their way.{In(30)}",
                Trial.Buns(), () => [Note("@left @twice", "Select both Sanallites"), Note($"{BunKey()}", "Bake a Fresh Bun"), Note("H", "Hold position")], "Defeat all Pebbles",
                "Select both Sanallites and press the key until each one has 5 Fresh Buns. Keep baking during the fight, with the Brats in front.", "Fresh Buns run 8 cells far and burst for 100 Splash damage, so a full oven decides the fight.", Beaten, "Sanallites are slow. A Sapling Lift carries them."),

            Try("Raise the Pups", () => $"A Big Sanallite fights with {Gold("Sanallite Pups")} that fly out and come back. They do not come with it: make up to 4 for each, 25 Penlight each. Two Eye Towers reach 7 cells, and the Pups start from 8.",
                Trial.Pups(), () => [Note("@left @twice", "Select all 3 Big Sanallites"), Note(PupKey(), "Make a Sanallite Pup"), Fight], "Destroy both Eye Towers",
                "Select all 3 Big Sanallites and press the key until each one has 4 Sanallite Pups. Then attack one Eye Tower after the other.", "The Pups took the hits, and the expensive Big Sanallites stayed out of range.", () => (_stage.Lent.Count == 0 ? 0 : 2 - _stage.Left(Stage.Foe).Count(), 2), "Replace lost Sanallite Pups in every pause. Without them a Big Sanallite is harmless."),

            Practice("Brat Dicers", () => $"Brat Dicers only hit air units. Against the ground they have {Gold("Bad Roll")}: for 15 seconds, nothing on the ground in the area can attack, not even towers.",
                [new("bad_roll", "brat_dicer", "adv_sunken", new($"{KeyOf("bad_roll")} then @left", "On the Abyss Tentacle: Bad Roll"))],
                () => { _stage.Learn(main.Human, "up_bad_roll"); _stage.Give("brat_dicer", main.Human, 76, 86, 1, 200); _stage.Raise("adv_sunken", Stage.Foe, 84, 85); },
                "It costs 125 energy, and is an upgrade at the Orrery. Your own ground units in the area cannot attack either."),

            Practice("Kronie Timekeepers", () => $"All your units near a Kronie Timekeeper are {Gold("hidden")}. {Gold("Rewind")} brings units to it from anywhere on the map. {Gold("Time Stop")} freezes an area: nobody in it can act or be hurt.",
                [
                    new("rewind", "kronie_timekeeper", "brat", new($"{KeyOf("rewind")} then @left", "On the Brats at home, on the minimap: Rewind")),
                    new("time_stop", "kronie_timekeeper", "ruffian", new($"{KeyOf("time_stop")} then @left", "On the Ruffians: Time Stop, 44 seconds")),
                ],
                () => { _stage.Learn(main.Human, "up_rewind", "up_time_stop"); _stage.Give("kronie_timekeeper", main.Human, 76, 86, 1, 200); _stage.Give("brat", main.Human, 24, 94, 4); _stage.Give("ruffian", Stage.Foe, 84, 86, 6); },
                "Both are upgrades at the Grand Clocktower. Use Rewind to bring a whole army into the enemy's base, or to save it."),

            new("Sapling Lift", () => $"A Sapling Lift {Gold("carries ground units")} over cliffs and water: 8 Saplings, 4 Brats or 2 Sanallites. Nobody inside can fight, so unload before the enemy is close.",
                () =>
                [
                    new("@left @twice", "Select the 4 Brats", Chosen(e => e.Def.Id == "brat") || Aboard()),
                    new("@right", "On the Sapling Lift: get in", Aboard()),
                    new("@left", "Select the Sapling Lift", Out() || Aboard() && Chosen(e => e.Def.Id == "sapling_lift")),
                    new($"{Key.D} then @left", "On free ground: fly there and unload", Out()),
                ],
                Out, () => Lift() is not { } lift ? null : !Aboard() ? Chosen(e => e.Def.Id == "brat") ? Over(lift) : null
                    : !Chosen(e => e == lift) ? Over(lift) : main.Control.Mode == InputMode.Unload ? Spot(Stage.At(74, 49)) : Button(c => c.Key == Key.D),
                Tip: "Sanallites are slow, so let a Sapling Lift carry them to the fight and away again.")
            {
                Crowd = () => Aboard() || Chosen(e => e.Def.Id == "brat") ? [] : _stage.Left(Stage.Me, "brat"),
                Enter = () => { _stage.Give("brat", main.Human, 62, 49, 4); _stage.Give("sapling_lift", main.Human, 67, 49); Show(Stage.At(66, 49)); },
            },

            Try("The last battle", () => $"This is a second base of Advent, and your whole army is ready. {Gold("Use everything you have learned.")} Bake before you leave, and watch your shields.",
                Trial.LastPromise(), () => [Note($"{KeyOf("storm")} then @left", "IRyStocrat: Storm of Hope"), Note($"{BunKey()}", "Sanallite: bake a Fresh Bun"), Fight], "Destroy The Cell",
                "Let the Sanallites break the Abyss Tentacles from afar, and cast Storm of Hope on the units that come out. Step back between fights until the shields are full.", "You are ready to play Promise in a real match.", enter: () => _stage.Learn(main.Human, "up_storm")),

            Page("Promise in a match", $"{Gold("First:")} a Hope Crystal, two Hour Gates and Brats. Keep building Hope Crystals, two next to everything important. Then a Clockwork Core for Kronies, which also hit air units.\n{Gold("Good:")} Brats in front and Kronies behind, Storm of Hope on crowds, Hoomans against an enemy without Lookouts.\n{Gold("Avoid:")} small fights that cost you units, and buildings that depend on a single Hope Crystal.\n{Gold("Later:")} Kronie Timekeepers bring units back from anywhere. Big Sanallites launch Sanallite Pups.\n{Gold("Upgrades:")} the Chaos Forge for units on the ground and all shields, and the Clockwork Core for units in the air.",
                () => [], "Press FINISH to go back to the list of tutorials."),
        ];

        Entity? Gate() => Sim.Get(_dark) is { Alive: true } g ? g : null;
        bool Seen() => Did("dark", Chosen(e => e.Id == _dark));
        bool Lit() => Gate() is { Unpowered: false } && More(crystal) > 0;
        Entity? Lift() => _stage.Left(Stage.Me, "sapling_lift").FirstOrDefault();
        bool Aboard() => Did("in", Lift() is { } l && Sim.CargoUsed(l) > 0);
        bool Out() => Aboard() && Did("out", Lift() is { } l && Sim.CargoUsed(l) == 0);
        string PupKey() => main.Control.Cards().Find(c => c.Shows == "sanallite_pup") is { } card ? $"{card.Key}" : "C";
        string BunKey() => main.Control.Cards().Find(c => c.Shows == "bun") is { } card ? $"{card.Key}" : "C";
    }

    // ---- Pets ----

    private Step[] Pets()
    {
        bool Listed() => Did("list", main.Hud.PetListShown);
        bool Found() => Did("found", Looked(Look.Map));
        Row Take = Note("@right", "On the box: go there and take it");
        return
        [
            new("Creatures", () => $"Creatures come to the map in matches where {Gold("CREATURES")} is on. They belong to nobody. {Gold("Beat one")}, and it leaves a box with a gift for your whole army. The button at the top left shows which creatures this match has.",
                () => [new("F1", "Open the list of creatures", Listed()), new("F1", "Close it again", Listed() && !main.Hud.PetListShown)], () => Listed() && !main.Hud.PetListShown,
                Tip: "Every match has 4 kinds of Familiars and 3 Myths. Here creatures come only when the lesson needs them."),

            Try("Wake a Familiar", () => $"Every 3 minutes, one Familiar settles {Gold("near each base")}. It sleeps until you attack it, and it has 600 health. Mr. Squeaks is sleeping next to your base.",
                Trial.Wake(), () => [Note("@right", "On Mr. Squeaks: attack"), Take], "Beat Mr. Squeaks and take his box",
                "Attack with all Riflemen at once. When he runs off, right click the box he leaves.", "+200 Penlight. Each Familiar has a different gift.", tip: "If you leave, the Familiar goes back to sleep and recovers all of its health."),

            Try("The first one there", () => $"{Gold("Whoever touches a box first")} gets the gift, no matter who beat the Familiar. 10 Ruffians start to run for this one as soon as you do.",
                Trial.Race(), () => [Take, Fight], "Take the box before the Ruffians",
                "Your Riflemen are too slow alone. Grems are the fastest units you have here.", "A fast unit near a fight can win the box for you, or steal it.", tip: "A box stays for 60 seconds."),

            Try("Use a gift in time", () => $"Most gifts last {Gold("90 seconds")}, so take them right before a fight. Pero's gift heals your units for 15% of the damage they do. 24 Ruffians hold the hill, too many for 6 Otomo Flamers without it.",
                Trial.Bites(), () => [Take, Fight], "Defeat all Ruffians",
                "Take the box first, then attack at once with all 6 together.", "Flamers hit many Ruffians at once, so the gift healed them many times.", Beaten, "The gift and its time are shown at the top left."),

            new("Myths", () => $"The first Myth comes after 7 minutes, and the next one 4 minutes after that one is beaten. The minimap shows its place 40 seconds before. A Myth has {Gold("5,000 health")} and attacks nobody who leaves it alone.",
                () => [new("@left", "On the minimap, in the red circle: look at Bloop", Found())], Found, () => OnMap(Stage.At(62, 62)) - new Vector2(0, 13), Tip: "Myths come to the middle of the map, where the enemy can reach them too.", Mark: () => Stage.At(62, 62))
            { Enter = () => Trial.Meet(_stage), Always = () => Trial.Hold(_stage) },

            Try("Dodge the skills", () => $"A Myth uses a skill every 9 seconds. {Gold("Marks on the ground")} show where it will hit, about one second before. Wake Bloop, and get your Riflemen out of the marks. Here it does nothing but use skills.",
                Trial.Dodge(), () => [Note("@right", "On Bloop: attack"), Walk], "Survive 3 skills with 3 Riflemen hit at most",
                "Spread the Riflemen out around Bloop. When a mark appears, move those inside to the nearest edge, and attack again after it.", "Every Myth has 4 skills of its own, and each one can be avoided.", () => (Math.Min(_stage.Part, Trial.Skills), Trial.Skills), "Rest the mouse on a Myth in the list (F1) to read its skills."),

            Try("Beat a Myth", () => $"Now beat Bloop. Two Otomo Medics have joined you. It fights back, and below 40% health it also uses {Gold("its last skill")}: a burst around it, after which it takes more damage. This Bloop is weaker, with 3,000 health.",
                Trial.Beat(), () => [Note("@right", "On Bloop: attack"), Walk], "Beat Bloop",
                "Dodge the marks, and keep the Otomo Medics a few steps behind the Riflemen. When the ring of the last skill appears, step back and then attack again.", "Now get its box!", tip: "A Myth that nobody attacks recovers, so finish what you start. In a match, bring a whole army."),

            Try("Hold the big box", () => $"The box of a Myth {Gold("takes 3 seconds to open")}. One of your units has to stay next to it, and no enemy may be there. 9 Ruffians are coming for it, and a new squad has come to help you.",
                Trial.Claim(), () => [Note("@right", "On the box: go there"), Fight], "Open the box",
                "Attack to the box with everyone. Defeat the Ruffians around it, and leave one unit next to the box.", "+4% damage for all your units, for the rest of the match.", tip: "You can let the enemy beat the Myth, and then fight for the box."),

            Page("The Myths and their gifts", $"{Gold("Bloop:")} +4% damage for the rest of the match.\n{Gold("Bubba:")} +6% speed for the rest of the match.\n{Gold("Kotori:")} for 1 minute, units that fall revive once.\n{Gold("Takodachi:")} calls 5 tentacles to fight for you, once.\n{Gold("Death-sensei:")} for 2 minutes, enemies below 8% health are defeated at once.", () => [new("F2", "Call the tentacles of Takodachi", null)], "Press FINISH to go back to the list of tutorials.") with { Follows = true },
        ];
    }
}
