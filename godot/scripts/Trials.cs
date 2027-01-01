using System;
using System.Collections.Generic;
using System.Linq;
using Game.Sim;
using GameSim = Game.Sim.Sim;

namespace HoloRts;

/// <summary>Puts units and buildings on the map for a lesson, and takes them away again. It changes the match from outside the rules, which is why lessons leave no replays.
/// Nothing in this file needs Godot, so that every trial can also be tried out without the game.</summary>
public sealed class Stage(GameSim sim)
{
    public const int Me = 0, Foe = 1;
    public readonly GameSim Sim = sim;
    /// <summary>Everything that belongs to the trial and goes when it ends, by id.</summary>
    public readonly List<int> Lent = [];
    /// <summary>The tick at which the trial began, and how many parts of it are over.</summary>
    public int Began, Part;
    public int Time => Sim.Tick - Began;

    public EntityDef Def(string id) => Array.Find(Sim.Data.Entities, d => d.Id == id)!;
    public UpgradeDef Upgrade(string id) => Array.Find(Sim.Data.Upgrades, u => u.Id == id)!;
    public AbilityDef Ability(string id) => Array.Find(Sim.Data.Abilities, a => a.Id == id)!;
    public static FixVec2 At(double x, double y) => new(Fix.FromMilli((long)(x * 1000)), Fix.FromMilli((long)(y * 1000)));
    public static Fix Seconds(int s) => Fix.FromInt(s);

    public IEnumerable<Entity> All(int owner) => Sim.Entities.Take(Sim.SlotCount).Where(e => e.Alive && e.Owner == owner);
    /// <summary>What is left of the lent ones. Mines and shots that came later do not count.</summary>
    public IEnumerable<Entity> Left(int owner, string? id = null) => Lent.Select(Sim.Get).OfType<Entity>().Where(e => e.Owner == owner && (id == null || e.Def.Id == id));
    public int Units(int owner) => Left(owner).Count(e => e.IsUnit);

    public void Learn(int owner, params string[] upgrades)
    {
        Player p = Sim.Players[owner];
        foreach (string u in upgrades) p.Levels[Upgrade(u).Index] = Math.Max(1, p.Levels[Upgrade(u).Index]);
        Sim.Recalculate(p);
    }

    /// <summary>So many of them around a place, in rows.</summary>
    public Entity[] Give(string id, int owner, double x, double y, int count = 1, int energy = 0)
    {
        EntityDef d = Def(id);
        int wide = (int)Math.Ceiling(Math.Sqrt(count));
        double gap = Math.Max(1, d.Radius.Raw / 65536.0 * 2 + 0.3);
        return [.. Enumerable.Range(0, count).Select(i =>
        {
            Entity e = Sim.SpawnNear(d, owner, At(x + (i % wide - (wide - 1) / 2.0) * gap, y + (i / wide - (count - 1) / wide / 2.0) * gap));
            if (energy > 0) e.Energy = Fix.FromInt(energy);
            Lent.Add(e.Id);
            return e;
        })];
    }

    /// <summary>A building at this cell, or as close to it as there is room.</summary>
    public Entity Raise(string id, int owner, int x, int y, bool lent = true)
    {
        EntityDef d = Def(id);
        (x, y) = Room(d, x, y);
        Entity b = Sim.PlaceStatic(d, owner, x, y);
        if (lent) Lent.Add(b.Id);
        if (d.Energy) b.Energy = Fix.FromInt(200);
        return b;
    }

    /// <summary>What is still being built stands at once.</summary>
    public Entity Finish(Entity b)
    {
        Sim.FinishNow(b);
        return b;
    }

    /// <summary>The add-on of this building: the one that is there, finished if need be, or a new one.</summary>
    public Entity AddOn(Entity at, string id, int owner)
    {
        if (Sim.AddonOn(at) is { } there) return Finish(there);
        (int x, int y) = GameSim.AddonSite(at);
        return Raise(id, owner, x, y, false);
    }

    /// <summary>The free place closest to this one. Leaves a lane around it, so that nobody gets locked in.</summary>
    public (int X, int Y) Room(EntityDef d, int x, int y)
    {
        int n = Sim.Map.Size;
        bool Free(int cx, int cy, int lane)
        {
            if (cx < 2 || cy < 2 || cx + d.Width > n - 2 || cy + d.Height > n - 2 || !Sim.Map.Buildable(cx, cy, d.Width, d.Height)) return false;
            for (int j = cy - lane; j < cy + d.Height + lane; j++) for (int i = cx - lane; i < cx + d.Width + lane; i++) if (Sim.Occupancy[j * n + i] > 0) return false;
            return !d.IsHq || !Sim.MineralWithin(d, cx, cy, 3);
        }
        if (Free(x, y, 0)) return (x, y);
        return Enumerable.Range(0, 41 * 41).Select(i => (X: x - 20 + i % 41, Y: y - 20 + i / 41)).Where(c => Free(c.X, c.Y, 1)).OrderBy(c => (c.X - x) * (c.X - x) + (c.Y - y) * (c.Y - y)).FirstOrDefault((x, y));
    }

    /// <summary>Puts units into a bunker.</summary>
    public void Man(Entity bunker, Entity[] crew) { foreach (Entity e in crew) { e.Container = bunker.Id; e.Pos = bunker.Pos; e.Inside = true; } }

    /// <summary>Workers at the closest Penlight.</summary>
    public void Harvest(IEnumerable<Entity> workers)
    {
        foreach (Entity w in workers)
            if (All(-1).Where(e => e.IsResource && !e.Def.IsGeyser).MinBy(e => (e.Pos - w.Pos).LengthSquared.Raw) is { } light) w.Order = new Order { Type = OrderType.Gather, Target = light.Id };
    }

    public static void Order(List<Command> orders, CommandType type, IEnumerable<Entity> who, FixVec2 to, int target = 0, int def = 0, bool queued = false)
    {
        Entity[] units = [.. who];
        if (units.Length > 0) orders.Add(new Command { Player = units[0].Owner, Type = type, Units = [.. units.Select(e => e.Id)], Pos = to, Target = target, Def = def, Queued = queued });
    }

    /// <summary>Everything lent goes, and what it has left behind.</summary>
    public void Clear()
    {
        foreach (Entity e in Lent.Select(Sim.Get).OfType<Entity>().OrderBy(e => e.Def.Cargo > 0).ToArray()) if (e.Alive) Sim.Remove(e);
        Lent.Clear();
        foreach (Entity e in Sim.Entities.Take(Sim.SlotCount).Where(e => e.Alive && e.Def.IsMine).ToArray()) Sim.Remove(e);
        Sim.Boxes.Clear();
        Sim.Shells.Clear();
        Part = 0;
        Began = Sim.Tick;
    }
}

/// <summary>A situation with a goal. How the player reaches it does not matter.</summary>
public sealed class Trial
{
    /// <summary>Where the player's units are, and where the goal is.</summary>
    public (double X, double Y) Look, Goal;
    public required Action<Stage> Set;
    /// <summary>What the enemy does, every tick.</summary>
    public Action<Stage, List<Command>>? Drive;
    /// <summary>Looks at what has just happened, every tick.</summary>
    public Action<Stage>? Watch;
    public Func<Stage, bool> Won = s => s.Units(Stage.Foe) == 0;
    public Func<Stage, bool> Lost = s => s.Units(Stage.Me) == 0;
    /// <summary>What the player reads when it is lost.</summary>
    public string Failure = "Your units are gone.";
    /// <summary>The kinds of units it is about, in the order in which the player should select them. They get an arrow. Empty: everybody.</summary>
    public string[] About = [];
    /// <summary>The player's own building that the selected units should go to first.</summary>
    public string Into = "";
    /// <summary>An ability that the first kind has to use on the goal before the others go. The view begins there, and the arrow shows the button and then the place on the small map.</summary>
    public string Uses = "";
    /// <summary>Only those who are lent take part.</summary>
    public bool Alone = true;
    /// <summary>What changes if the task before this one has just been won and everything on the map stays. Without it, the map is set up again.</summary>
    public Action<Stage>? Join;
    /// <summary>With Join: it begins at once, without time to read.</summary>
    public bool Rush;
    /// <summary>Every tick while the player reads, before the trial begins and after it is won: nothing may be decided then.</summary>
    public Action<Stage>? Calm;
    /// <summary>Where the goal is, if it can move.</summary>
    public Func<Stage, FixVec2?>? Place;

    private static void March(Stage s, List<Command> orders, int at, IEnumerable<Entity> who, double x, double y, int every = 120)
    {
        // Again from time to time, for those who have lost their way in a fight
        if (s.Time >= at && (s.Time - at) % every == 0) Stage.Order(orders, CommandType.AttackMove, who.Where(e => e.Order.Type is OrderType.None or OrderType.AttackMove), Stage.At(x, y));
    }

    // ---- Advent, against Justice ----

    /// <summary>A pack of fast, weak ones against guns on a hill that has two ways up.</summary>
    public static Trial Surround() => new()
    {
        Look = (42, 68), Goal = (62, 62), About = ["ruffian"],
        Set = s => { s.Give("ruffian", Stage.Me, 42, 68, 10); s.Give("otomo_marine", Stage.Foe, 62, 62, 10); },
        Alone = false,
        Lost = s => !s.All(Stage.Me).Any(e => e.Def.Id == "ruffian"),
    };

    /// <summary>Riflemen come up the ramp to the main base, one behind the other.</summary>
    public static Trial Ambush() => new()
    {
        Look = (28, 92), Goal = (28, 78), About = ["pebble_spike"],
        Set = s => { s.Give("pebble_spike", Stage.Me, 28, 95, 3); s.Give("otomo_marine", Stage.Foe, 38, 66, 14); },
        Drive = (s, o) => March(s, o, 25 * GameSim.TicksPerSecond, s.Left(Stage.Foe), 24, 102),
    };

    /// <summary>Workers behind a guarded front door. Flyers do not need the door.</summary>
    public static Trial Raid() => new()
    {
        Look = (82, 74), Goal = (113, 64), About = ["jailbird"],
        Set = s =>
        {
            s.Give("jailbird", Stage.Me, 80, 76, 6);
            s.Raise("jus_hq", Stage.Foe, 108, 61);
            s.Harvest(s.Give("otomo_worker", Stage.Foe, 113, 63, 10));
            s.Raise("jus_turret", Stage.Foe, 97, 59); s.Raise("jus_turret", Stage.Foe, 97, 65); s.Raise("jus_turret", Stage.Foe, 100, 62);
            s.Give("otomo_marine", Stage.Foe, 95, 62, 9);
        },
        Won = s => s.Left(Stage.Foe, "otomo_worker").Count() <= 2,
    };

    /// <summary>Artillery that no ground unit gets close to, and casters that fly.</summary>
    public static Trial Spells() => new()
    {
        Look = (76, 59), Goal = (83, 60), About = ["page"],
        Set = s =>
        {
            s.Give("page", Stage.Me, 73, 59, 3, 200);
            foreach ((double x, double y) in ((double, double)[])[(81, 56), (82, 60), (81, 64)]) s.Give("rosarian_siege", Stage.Foe, x, y);
            s.Give("otomo_marine", Stage.Foe, 86, 60, 4);
        },
        // Whoever has aimed at the wrong one does not have to wait for minutes
        Drive = (s, o) => { if (s.Time % 6 == 0) foreach (Entity e in s.Left(Stage.Me, "page")) e.Energy = Fix.Min(Fix.FromInt(200), e.Energy + Fix.FromInt(1)); },
        Won = s => !s.Left(Stage.Foe, "rosarian_siege").Any(),
        Lost = s => !s.Left(Stage.Me, "page").Any(), Failure = "Your Pages are gone.",
    };

    /// <summary>A Hall of Justice that has to be damaged, but not destroyed.</summary>
    public static Trial Corrupt() => new()
    {
        Look = (90, 62), Goal = (110, 63), About = ["ruffian", "page"],
        Set = s =>
        {
            s.Give("ruffian", Stage.Me, 91, 63, 8); s.Give("page", Stage.Me, 88, 66, 2, 200);
            s.Raise("jus_hq", Stage.Foe, 108, 61);
            s.Give("otomo_marine", Stage.Foe, 104, 63, 3);
        },
        Won = s => s.Left(Stage.Me, "adv_infested").Any(),
        Lost = s => !s.Left(Stage.Me, "page").Any() || !s.Lent.Select(s.Sim.Get).OfType<Entity>().Any(e => e.IsBuilding), Failure = "The Hall of Justice is destroyed, or your Pages are gone.",
    };

    /// <summary>The same Hall, now on the player's side, and Riflemen who stand close together. Only a burst that hits several at once counts.</summary>
    public static Trial Burst()
    {
        int before = 0;
        // Without it they stand in the dark, where nobody can be sent at them
        void Watcher(Stage s) => s.Give("novelite_balloon", Stage.Me, 102, 66.5)[0].Order = new Order { Type = OrderType.Hold };
        // Two shots are too few to stop a Corrupted Otomo on its way
        void Squad(Stage s)
        {
            foreach (Entity e in (Entity[])[.. s.Give("otomo_medic", Stage.Foe, 96, 61.5, 3), .. s.Give("otomo_marine", Stage.Foe, 96.6, 62.1), .. s.Give("otomo_marine", Stage.Foe, 95.8, 63)]) e.Order = new Order { Type = OrderType.Hold };
        }
        return new()
        {
            Look = (102, 62), Goal = (96, 62), About = ["adv_infested"], Alone = false,
            Set = s => { s.Raise("adv_infested", Stage.Me, 108, 61); s.Give("ruffian", Stage.Me, 107, 67, 4); Watcher(s); Squad(s); },
            Join = s =>
            {
                // Whoever is left goes out of the way, so that they do not take the targets
                foreach (Entity e in s.Left(Stage.Me).Where(e => e.IsUnit)) { FixVec2 to = Stage.At(109, 67); e.Order = new Order { Type = OrderType.Move, Goal = to, Slot = to }; }
                Watcher(s);
                Squad(s);
            },
            Drive = (s, o) => { if (s.Part == 0 && s.Units(Stage.Foe) == 0) Squad(s); },
            Watch = s => { int now = s.Units(Stage.Foe); if (before - now >= 3) s.Part = 1; before = now; },
            Won = s => s.Part == 1,
            Lost = s => !s.Left(Stage.Me, "adv_infested").Any(), Failure = "The Corrupted Hall is destroyed.",
        };
    }

    /// <summary>Two manned bunkers in the open. Ranged attacks cannot hurt anybody under the ink.</summary>
    public static Trial Ink() => new()
    {
        Look = (66, 49), Goal = (82, 60), About = ["bookwyrm", "ruffian"],
        Set = s =>
        {
            s.Give("ruffian", Stage.Me, 66, 47, 16); s.Give("bookwyrm", Stage.Me, 62, 47, 2, 200);
            foreach (int y in (int[])[56, 61]) s.Man(s.Raise("jus_bunker", Stage.Foe, 80, y), s.Give("otomo_marine", Stage.Foe, 81, y, 4));
            s.Give("otomo_marine", Stage.Foe, 85, 60, 4);
        },
        Lost = s => !s.Left(Stage.Me, "ruffian").Any(),
    };

    // ---- Justice, against Advent ----

    /// <summary>Three packs, one after the other, up the ramp to the main base.</summary>
    public static Trial Gate() => new()
    {
        Look = (28, 94), Goal = (28, 78), About = ["otomo_marine"], Into = "jus_bunker",
        Set = s => { s.Raise("jus_bunker", Stage.Me, 26, 92); s.Give("otomo_marine", Stage.Me, 20, 94, 6); s.Give("otomo_medic", Stage.Me, 20, 97, 2, 200); },
        Drive = (s, o) =>
        {
            int[] when = [20, 38, 56];
            if (s.Part < when.Length && s.Time >= when[s.Part] * GameSim.TicksPerSecond) { s.Give("ruffian", Stage.Foe, 38, 64, 6 + 2 * s.Part); s.Part++; }
            March(s, o, 1, s.Left(Stage.Foe), 24, 102);
        },
        Won = s => s.Part == 3 && s.Units(Stage.Foe) == 0,
        Lost = s => !s.Left(Stage.Me, "otomo_marine").Any(),
    };

    /// <summary>Towers that reach as far as a walking Rosarian, but not as far as one in Artillery Mode.</summary>
    public static Trial Siege() => new()
    {
        Look = (29, 44), Goal = (48, 44), About = ["rosarian"],
        Set = s =>
        {
            s.Give("rosarian", Stage.Me, 28, 44, 2); s.Give("otomo_marine", Stage.Me, 31, 44, 2);
            foreach ((int x, int y) in ((int, int)[])[(46, 42), (49, 44), (46, 46), (50, 41), (50, 48), (52, 45)]) s.Raise("adv_sunken", Stage.Foe, x, y);
        },
        Won = s => !s.Left(Stage.Foe).Any(),
        Lost = s => !s.Left(Stage.Me).Any(e => e.Def.Id.StartsWith("rosarian")), Failure = "Your Rosarians are gone.",
    };

    /// <summary>A big pack, and some time to prepare for it.</summary>
    public static Trial Mines() => new()
    {
        Look = (28, 86), Goal = (28, 78), About = ["grem"],
        Set = s => { s.Give("grem", Stage.Me, 28, 92, 3); s.Give("ruffian", Stage.Foe, 40, 64, 18); },
        Drive = (s, o) => March(s, o, 30 * GameSim.TicksPerSecond, s.Left(Stage.Foe), 24, 102),
    };

    /// <summary>Two that cannot be seen, and a light that shows them.</summary>
    public static Trial Hidden() => new()
    {
        Look = (29, 44), Goal = (46, 42), About = ["jus_comsat", "otomo_marine"], Uses = "scan",
        Set = s =>
        {
            s.Give("otomo_marine", Stage.Me, 29, 44, 8); s.Give("otomo_medic", Stage.Me, 26, 44, 2, 200);
            foreach ((double x, double y) in ((double, double)[])[(42, 45), (51, 38)]) s.Give("pebble_spike", Stage.Foe, x, y)[0].Burrowed = true;
        },
        Lost = s => !s.Left(Stage.Me, "otomo_marine").Any(),
    };

    /// <summary>A fight that is lost without the drink.</summary>
    public static Trial Drink() => new()
    {
        Look = (44, 67), Goal = (62, 62), About = ["otomo_marine", "otomo_hellbat"],
        Set = s => { s.Give("otomo_marine", Stage.Me, 42, 68, 9); s.Give("otomo_hellbat", Stage.Me, 46, 67, 3); s.Give("otomo_medic", Stage.Me, 39, 68, 2, 200); s.Give("pebble", Stage.Foe, 62, 62, 12); },
        Lost = s => !s.Left(Stage.Me).Any(e => e.Def.Armed),
    };

    /// <summary>Workers with guards that can shoot at the sky, but nobody who sees what is hidden.</summary>
    public static Trial Pilots() => new()
    {
        Look = (82, 63), Goal = (113, 64), About = ["chattini_wraith"],
        Set = s =>
        {
            s.Give("chattini_wraith", Stage.Me, 80, 63, 4, 200);
            s.Raise("adv_hq", Stage.Foe, 108, 61);
            s.Harvest(s.Give("novelite", Stage.Foe, 113, 63, 8));
            s.Give("pebble", Stage.Foe, 104, 66, 12);
        },
        Won = s => s.Left(Stage.Foe, "novelite").Count() <= 2,
    };

    /// <summary>Machines that shoot almost as far as Impound reaches.</summary>
    public static Trial Impound() => new()
    {
        Look = (74, 58), Goal = (83, 60), About = ["otomo_ghost"],
        Set = s =>
        {
            s.Give("otomo_ghost", Stage.Me, 70, 58, 3, 200);
            foreach ((double x, double y) in ((double, double)[])[(83, 55), (84, 60), (83, 65)]) s.Give("rosarian", Stage.Foe, x, y)[0].Order = new Order { Type = OrderType.Hold };
        },
        Drive = (s, o) => { if (s.Time % 6 == 0) foreach (Entity e in s.Left(Stage.Me, "otomo_ghost")) e.Energy = Fix.Min(Fix.FromInt(200), e.Energy + Fix.FromInt(1)); },
        // Phantoms do next to nothing to a machine of this size: others finish the work
        Watch = s => { if (s.Part == 0 && Free(s) == 0) { s.Part = 1; s.Give("otomo_marine", Stage.Me, 67, 61, 8); } },
        Won = s => s.Part == 1 && s.Units(Stage.Foe) == 0,
    };
    /// <summary>Those that are not impounded.</summary>
    public static int Free(Stage s) => s.Left(Stage.Foe).Count(e => e.Lockdown == 0);

    /// <summary>A crowd that is too big to fight, and one Otomo Phantom with a missile.</summary>
    public static Trial Verdict() => new()
    {
        Look = (76, 57), Goal = (84, 60), About = ["otomo_ghost"], Uses = "nuke",
        // Already hidden, and with the energy to stay so: the crowd sees almost as far as the mark reaches
        Set = s => { s.Give("otomo_ghost", Stage.Me, 70, 55, 1, 200)[0].Cloaked = true; s.Give("pebble", Stage.Foe, 84, 60, 24); },
        Drive = (s, o) => { foreach (Entity e in s.Left(Stage.Me)) e.Energy = Stage.Seconds(200); },
        Won = s => s.Units(Stage.Foe) <= 4,
        Lost = s => s.Units(Stage.Foe) > 4 && (s.Units(Stage.Me) == 0 || s.Sim.LoadedSilo(Stage.Me) == null) && !s.Sim.Zones.Exists(z => z.Type == ZoneType.Nuke),
        Failure = "The Final Verdict did not hit them.",
    };

    // ---- Promise, against Advent ----

    /// <summary>Tired Brats beside a Halo Fountain, and some time until a pack comes.</summary>
    public static Trial Shields() => new()
    {
        Look = (35, 66), Goal = (44, 66), About = ["pro_battery"],
        Set = s =>
        {
            s.Raise("pro_pylon", Stage.Me, 29, 64); s.Raise("pro_battery", Stage.Me, 32, 66);
            foreach (Entity e in s.Give("brat", Stage.Me, 36, 66, 4)) e.Shield = Fix.Zero;
            s.Give("ruffian", Stage.Foe, 52, 68, 10);
        },
        Drive = (s, o) => March(s, o, 20 * GameSim.TicksPerSecond, s.Left(Stage.Foe), 36, 66),
        Lost = s => !s.Left(Stage.Me, "brat").Any(),
    };

    /// <summary>A crowd that stands close together.</summary>
    public static Trial Storm() => new()
    {
        Look = (42, 68), Goal = (61, 64), About = ["irystocrat"],
        Set = s => { s.Give("irystocrat", Stage.Me, 41, 68, 3, 200); s.Give("brat", Stage.Me, 44, 68, 2); s.Give("pebble", Stage.Foe, 61, 64, 12); },
    };

    /// <summary>Workers that only an Eye Tower at one side of the way watches over.</summary>
    public static Trial Shadows() => new()
    {
        Look = (83, 62), Goal = (113, 64), About = ["hooman"],
        Set = s =>
        {
            s.Give("hooman", Stage.Me, 80, 62, 3);
            s.Raise("adv_hq", Stage.Foe, 108, 61);
            s.Harvest(s.Give("novelite", Stage.Foe, 113, 63, 8));
            s.Raise("adv_spore", Stage.Foe, 95, 69);
            s.Give("pebble", Stage.Foe, 92, 66, 8);
        },
        Won = s => s.Left(Stage.Foe, "novelite").Count() <= 2,
    };

    /// <summary>Carriers without anything to send out, and towers that only hit what flies close.</summary>
    public static Trial Pups() => new()
    {
        Look = (78, 49), Goal = (86, 49), About = ["sanallite_big"],
        Set = s => { s.Give("sanallite_big", Stage.Me, 72.5, 49, 3); foreach ((int x, int y) in ((int, int)[])[(84, 47), (90, 51)]) s.Raise("adv_spore", Stage.Foe, x, y); },
        Won = s => !s.Left(Stage.Foe).Any(),
    };

    /// <summary>The oven is empty, and a crowd is on its way.</summary>
    public static Trial Buns() => new()
    {
        Look = (28, 94), Goal = (28, 78), About = ["sanallite"],
        Set = s => { s.Give("sanallite", Stage.Me, 27, 97, 2); s.Give("brat", Stage.Me, 28, 93, 3); s.Give("pebble", Stage.Foe, 38, 66, 14); },
        Drive = (s, o) => March(s, o, 30 * GameSim.TicksPerSecond, s.Left(Stage.Foe), 24, 102),
    };

    // ---- The last battle of each faction ----

    private static bool Fighters(Stage s) => s.All(Stage.Me).Any(e => e.IsUnit && !e.Def.IsWorker && (e.Def.Armed || e.Def.Launches >= 0) && !e.Def.IsMine);

    /// <summary>The second base of Justice, with everything that the trials were about.</summary>
    public static Trial LastAdvent() => new()
    {
        Look = (62, 47), Goal = (108, 62),
        Set = s =>
        {
            s.Give("ruffian", Stage.Me, 64, 46, 24); s.Give("pebble", Stage.Me, 59, 48, 10); s.Give("pebble_spike", Stage.Me, 55, 50, 3); s.Give("jailbird", Stage.Me, 62, 41, 6); s.Give("bookwyrm", Stage.Me, 54, 47, 2, 200);
            s.Raise("jus_hq", Stage.Foe, 108, 61);
            s.Harvest(s.Give("otomo_worker", Stage.Foe, 113, 63, 8));
            foreach (int y in (int[])[58, 64]) s.Man(s.Raise("jus_bunker", Stage.Foe, 94, y), s.Give("otomo_marine", Stage.Foe, 95, y, 4));
            s.Raise("jus_turret", Stage.Foe, 98, 61); s.Raise("jus_turret", Stage.Foe, 104, 66);
            s.Give("otomo_marine", Stage.Foe, 100, 62, 12); s.Give("otomo_medic", Stage.Foe, 102, 62, 2, 150); s.Give("rosarian", Stage.Foe, 102, 58, 2);
        },
        Won = s => !s.Left(Stage.Foe, "jus_hq").Any(),
        Lost = s => !Fighters(s),
    };

    /// <summary>First a big attack on the player's own base, then the second base of Advent.</summary>
    public static Trial LastJustice() => new()
    {
        Look = (28, 94), Goal = (108, 62),
        Set = s =>
        {
            s.Man(s.Raise("jus_bunker", Stage.Me, 26, 92), s.Give("otomo_marine", Stage.Me, 27, 93, 4));
            s.Give("otomo_marine", Stage.Me, 21, 95, 14); s.Give("otomo_medic", Stage.Me, 20, 99, 4, 200); s.Give("rosarian", Stage.Me, 27, 98, 3); s.Give("grem", Stage.Me, 32, 93, 3);
            s.Raise("adv_hq", Stage.Foe, 108, 61);
            s.Harvest(s.Give("novelite", Stage.Foe, 113, 63, 8));
            foreach ((int x, int y) in ((int, int)[])[(95, 59), (95, 65), (98, 62)]) s.Raise("adv_sunken", Stage.Foe, x, y);
            s.Raise("adv_spore", Stage.Foe, 101, 65);
            s.Give("pebble", Stage.Foe, 101, 61, 6); s.Give("pebble_spike", Stage.Foe, 92, 62)[0].Burrowed = true;
            s.Give("ruffian", Stage.Foe, 38, 64, 16); s.Give("pebble", Stage.Foe, 42, 66, 6);
        },
        Drive = (s, o) => { if (s.Part == 0) March(s, o, 25 * GameSim.TicksPerSecond, Raiders(s), 24, 102); },
        Watch = s => { if (s.Part == 0 && !Raiders(s).Any()) s.Part = 1; },
        Won = s => s.Part == 1 && !s.Left(Stage.Foe, "adv_hq").Any(),
        Lost = s => !Fighters(s),
    };
    /// <summary>Those who come to the player.</summary>
    public static Entity[] Raiders(Stage s) => [.. s.Left(Stage.Foe).Where(e => e.Def.Id is "ruffian" or "pebble" && e.Pos.X < Fix.FromInt(80))];

    /// <summary>The second base of Advent.</summary>
    public static Trial LastPromise() => new()
    {
        Look = (62, 47), Goal = (108, 62),
        Set = s =>
        {
            s.Give("brat", Stage.Me, 64, 46, 8); s.Give("kronie", Stage.Me, 60, 48, 5); s.Give("irystocrat", Stage.Me, 55, 46, 3, 200); s.Give("sanallite", Stage.Me, 56, 50, 2); s.Give("hooman", Stage.Me, 68, 47, 2);
            s.Raise("adv_hq", Stage.Foe, 108, 61);
            s.Harvest(s.Give("novelite", Stage.Foe, 113, 63, 8));
            foreach ((int x, int y) in ((int, int)[])[(95, 59), (95, 65), (98, 62)]) s.Raise("adv_sunken", Stage.Foe, x, y);
            s.Raise("adv_spore", Stage.Foe, 101, 65);
            s.Give("pebble", Stage.Foe, 101, 61, 12); s.Give("ruffian", Stage.Foe, 92, 62, 12);
        },
        Won = s => !s.Left(Stage.Foe, "adv_hq").Any(),
        Lost = s => !Fighters(s),
    };

    // ---- Pets, Justice against Advent ----

    public static int Kind(Stage s, string id) => Array.Find(s.Sim.Data.Pets.Kinds, p => p.Id == id)!.Index;

    private static void Drop(Stage s, string pet, double x, double y) => s.Sim.Boxes.Add(new GiftBox { Id = -s.Sim.Tick - 1, Kind = Kind(s, pet), Left = s.Sim.Data.Pets.BoxLasts, At = Stage.At(x, y) });

    /// <summary>Part 1: the player has the gift. Part -1: nobody gets it any more.</summary>
    private static void Claims(Stage s)
    {
        foreach (SimEvent e in s.Sim.Events)
            if (e.Type is SimEventType.GiftTaken or SimEventType.GiftLost) s.Part = e.Type == SimEventType.GiftTaken && e.Owner == Stage.Me ? 1 : -1;
    }

    /// <summary>A small pet beside the base, asleep.</summary>
    public static Trial Wake() => new()
    {
        Look = (26, 94), Goal = (30, 94), About = ["otomo_marine"],
        Set = s => { s.Lent.Add(s.Sim.Settle(Kind(s, "squeaks"), 0, Stage.At(30, 94)).Id); s.Give("otomo_marine", Stage.Me, 23, 95, 8); s.Give("otomo_medic", Stage.Me, 20, 95, 2, 200); },
        Watch = Claims, Won = s => s.Part == 1, Lost = s => s.Part == -1 || s.Units(Stage.Me) == 0, Failure = "You did not get the box.",
    };

    /// <summary>A box halfway between the player and a pack that runs for it as soon as the player does.</summary>
    public static Trial Race() => new()
    {
        Look = (40, 67), Goal = (62, 62), About = ["grem"],
        Set = s => { Drop(s, "squeaks", 62, 62); s.Give("grem", Stage.Me, 37, 64, 2); s.Give("otomo_marine", Stage.Me, 38, 68, 8); s.Give("ruffian", Stage.Foe, 89, 60, 10); s.Sim.Players[Stage.Me].Done.Lost = 0; },
        Drive = (s, o) =>
        {
            // A box does not stay for ever, but the race has not begun yet
            if (s.Part == 0 && s.Left(Stage.Me).All(e => e.Order.Type == OrderType.None) && s.Sim.Boxes.Count > 0 && s.Lent.Count > 0 && !s.Left(Stage.Foe).Any(e => e.Order.Type != OrderType.None))
            {
                s.Sim.Boxes[0] = s.Sim.Boxes[0] with { Left = s.Sim.Data.Pets.BoxLasts };
                return;
            }
            if (s.Part == 0 && s.Left(Stage.Foe).All(e => e.Order.Type == OrderType.None)) Stage.Order(o, CommandType.Move, s.Left(Stage.Foe), Stage.At(62, 62));
        },
        Watch = Claims, Won = s => s.Part == 1, Lost = s => s.Part == -1, Failure = "The Ruffians took the box.",
    };

    /// <summary>A gift that runs out, and a fight that is too hard without it.</summary>
    public static Trial Bites() => new()
    {
        Look = (41, 67), Goal = (62, 62), About = ["otomo_hellbat"],
        Set = s => { Drop(s, "pero", 46, 66); s.Give("otomo_hellbat", Stage.Me, 40, 67, 6); s.Give("ruffian", Stage.Foe, 62, 62, 24); },
        Drive = (s, o) => { if (s.Sim.Boxes.Count > 0) s.Sim.Boxes[0] = s.Sim.Boxes[0] with { Left = s.Sim.Data.Pets.BoxLasts }; },
    };

    /// <summary>Its health at the start of both trials, and the least it has while the player only learns to get out of the way: below that it would use its last skill.</summary>
    public const int BloopHealth = 3000, BloopKept = 2100;

    private static void Bloop(Stage s)
    {
        s.Lent.Add(s.Sim.Settle(Kind(s, "bloop"), -1, Stage.At(62, 62)).Id);
        s.Give("otomo_marine", Stage.Me, 44, 67, 10);
    }

    /// <summary>The same with the giant already in sight, for the page before the trials.</summary>
    public static void Meet(Stage s) => Bloop(s);

    /// <summary>The squad as it was at the beginning, without moving those who are still there.</summary>
    private static void Refill(Stage s, int riflemen, int medics)
    {
        s.Lent.RemoveAll(id => s.Sim.Get(id) is not { Alive: true });
        Entity[] left = [.. s.Left(Stage.Me)];
        (double x, double y) = left.Length == 0 ? (48, 67) : (left.Average(e => e.Pos.X.Raw / 65536.0) - 3, left.Average(e => e.Pos.Y.Raw / 65536.0) + 1);   // next to the others
        foreach (Entity e in left) { e.Hp = e.Def.MaxHp; if (e.Def.Energy) e.Energy = Stage.Seconds(200); }
        if (riflemen - s.Left(Stage.Me, "otomo_marine").Count() is > 0 and var few) s.Give("otomo_marine", Stage.Me, x, y, few);
        if (medics - s.Left(Stage.Me, "otomo_medic").Count() is > 0 and var two) s.Give("otomo_medic", Stage.Me, x, y, two, 200);
    }

    /// <summary>The giant neither hits anybody nor falls.</summary>
    public static void Hold(Stage s)
    {
        if (Giant(s) is not { } b) return;
        b.Hp = Fix.Max(Fix.FromInt(BloopKept), Fix.Min(Fix.FromInt(BloopHealth), b.Hp));
        b.Cooldown = 20;
        b.SkillNext = Math.Max(b.SkillNext, 3 * GameSim.TicksPerSecond);
    }

    /// <summary>The box stays, and nobody opens it.</summary>
    private static void Shut(Stage s)
    {
        if (s.Sim.Boxes.Count > 0) s.Sim.Boxes[0] = s.Sim.Boxes[0] with { Left = s.Sim.Data.Pets.BoxLasts, Opening = 0, Opener = 0 };
    }

    private static Entity? Giant(Stage s) => s.Left(GameSim.Wild).FirstOrDefault(e => e.Def.IsPet);

    /// <summary>Riflemen that a skill has caught, dead or alive.</summary>
    public static int Caught(Stage s) => s.Lent.Count - 1 - s.Left(Stage.Me).Count(e => e.Hp >= e.Def.MaxHp);
    public const int Skills = 3, MostCaught = 3;

    /// <summary>Three skills of a giant, which does nothing else. Most of the squad has to stay out of them.</summary>
    public static Trial Dodge() => new()
    {
        Look = (45, 67), Goal = (62, 62), About = ["otomo_marine"],
        Set = Bloop, Join = s => Refill(s, 10, 0), Calm = Hold,
        Drive = (s, o) =>
        {
            if (Giant(s) is not { } b) return;
            b.Hp = Fix.Max(Fix.FromInt(BloopKept), Fix.Min(Fix.FromInt(BloopHealth), b.Hp));
            b.Cooldown = 20;
        },
        Watch = s => { if (Giant(s) is { Skill: > 0 } b && b.SkillTime == 1) s.Part++; if (s.Part == Skills && Giant(s) is { Skill: 0 } && s.Sim.Omens.Count == 0) s.Part = Skills + 1; },
        Won = s => s.Part > Skills && Caught(s) <= MostCaught,
        Lost = s => Caught(s) > MostCaught, Failure = "Too many Riflemen were hit.",
    };

    /// <summary>The same giant, to the end.</summary>
    public static Trial Beat() => new()
    {
        Look = (45, 67), Goal = (62, 62), About = ["otomo_marine", "otomo_medic"],
        Set = s => { Bloop(s); s.Give("otomo_medic", Stage.Me, 41, 67, 2, 200); },
        Join = s => Refill(s, 10, 2), Calm = s => { Hold(s); Shut(s); },
        Drive = (s, o) => { if (Giant(s) is { } b) b.Hp = Fix.Min(Fix.FromInt(BloopHealth), b.Hp); },
        Watch = s => { if (s.Sim.Events.Exists(e => e.Type == SimEventType.PetBeaten)) s.Part = 1; },
        Won = s => s.Part == 1,
        Lost = s => !s.Left(Stage.Me, "otomo_marine").Any(),
    };

    /// <summary>The box of a giant: three seconds beside it, with a pack on its way.</summary>
    public static Trial Claim() => new()
    {
        Look = (57, 65), Goal = (62, 62), About = ["otomo_marine"],
        Set = s => { Drop(s, "bloop", 62, 62); s.Give("otomo_marine", Stage.Me, 48, 67, 8); s.Give("otomo_medic", Stage.Me, 46, 67, 2, 200); s.Give("ruffian", Stage.Foe, 84, 60, 9); },
        // The pack comes as soon as the giant has fallen, and a new squad that can win without the old one, in case the giant has cost too many
        Join = s =>
        {
            foreach (Entity e in s.Give("otomo_marine", Stage.Me, 53, 66, 8).Concat(s.Give("otomo_medic", Stage.Me, 50, 67, 2, 200))) { FixVec2 to = e.Pos + Stage.At(5, -2); e.Order = new Order { Type = OrderType.AttackMove, Goal = to, Slot = to }; }
            s.Give("ruffian", Stage.Foe, 82, 60, 9);
        },
        Rush = true, Calm = Shut, Place = s => s.Sim.Boxes.Count > 0 ? s.Sim.Boxes[0].At : null,
        Drive = (s, o) =>
        {
            if (s.Left(Stage.Me).Any(e => e.Order.Type != OrderType.None) || s.Time > 40 * GameSim.TicksPerSecond) s.Part = 2;
            FixVec2 box = s.Sim.Boxes.Count > 0 ? s.Sim.Boxes[0].At : Stage.At(62, 62);
            // As long as somebody can still fight for it, the pack does not get it
            if (s.Sim.Boxes.Count > 0 && s.Sim.Boxes[0].Opener == s.Sim.Players[Stage.Foe].Allies && s.Units(Stage.Me) > 0) s.Sim.Boxes[0] = s.Sim.Boxes[0] with { Opening = 0 };
            if (s.Part == 2) March(s, o, 0, s.Left(Stage.Foe), box.X.Raw / 65536.0, box.Y.Raw / 65536.0, 12);
            else if (s.Part == 0 && s.Sim.Boxes.Count > 0) s.Sim.Boxes[0] = s.Sim.Boxes[0] with { Left = s.Sim.Data.Pets.BoxLasts };
        },
        Watch = Claims, Won = s => s.Part == 1, Lost = s => s.Part == -1 || s.Units(Stage.Me) == 0, Failure = "The box is lost.",
    };
}
