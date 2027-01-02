// Usage: dotnet run -c Release --project src/Game.Bench -- [perf|duel|map [kind]|watch [seed] [faction] [faction]|ai [matches] [faction] [faction]|levels [matches]|melee kind [teams|alone] [matches] [seconds each]]
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Game.Sim;
using S = Game.Sim.Sim;

GameData data = GameData.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "game.json")));
string mode = args.Length > 0 ? args[0] : "perf";
if (mode == "perf") Perf();
else if (mode == "full") Full(args.Length > 1 ? int.Parse(args[1]) : 8);
else if (mode == "hash") Hashes();
else if (mode == "duel") Duel();
else if (mode == "map") Map(args.Length > 1 ? Enum.Parse<MapKind>(args[1], true) : MapKind.Duet);
else if (mode == "melee") Melee(Enum.Parse<MapKind>(args[1], true), args.Length > 2 && args[2] == "teams", args.Length > 3 ? int.Parse(args[3]) : 4, args.Length > 4 ? int.Parse(args[4]) : 50);
else if (mode == "ways") Ways();
else if (mode == "storm") Storm.Run(data, args);
else if (mode == "pets")
{
    // pets [damage of a small one] [damage of a giant] [its splash], all in thousandths, to try other numbers
    foreach (PetDef p in data.Pets.Kinds)
    {
        WeaponDef w = data.Entities[p.Unit].Weapon!;
        if (args.Length > (p.Giant ? 2 : 1)) w.Damage = Fix.FromMilli(long.Parse(args[p.Giant ? 2 : 1]));
        if (p.Giant && args.Length > 3) Array.Fill(w.Splash, Fix.FromMilli(long.Parse(args[3])));
    }
    PetFights();
}
else if (mode == "bosses") Bosses(args.Contains("plain"));
else if (mode == "giants")
{
    // giants [matches] [faction] [plain]: plain = the gifts of the giants do nothing, to see how often the stronger side is simply the first there
    if (args.Contains("plain")) foreach (PetDef p in data.Pets.Kinds) if (p.Giant) p.Effect = new GiftDef { Lasts = 24 };
    // scale=50: all their gifts at half strength
    if (args.FirstOrDefault(x => x.StartsWith("scale=")) is { } part && int.Parse(part[6..]) is var k)
        foreach (GiftDef g in data.Pets.Kinds.Where(p => p.Giant).Select(p => p.Effect))
            (g.Damage, g.Speed, g.Finish, g.CallCount, g.Lasts) = (g.Damage * k / 100, g.Speed * k / 100, g.Finish * k / 100, g.CallCount * k / 100, g.Revive ? g.Lasts * k / 100 : g.Lasts);
    Giants(args.Length > 1 ? int.Parse(args[1]) : 60, args.Length > 2 ? int.Parse(args[2]) : -1);
}
else if (mode == "save") Save();
else if (mode == "levels") Levels(args.Length > 1 ? int.Parse(args[1]) : 8);
else if (mode == "watch") Watch(args.Length > 1 ? ulong.Parse(args[1]) : 1, Side(2, 0), Side(3, 1));
else if (mode == "all") FreeForAll(args.Length > 1 ? int.Parse(args[1]) : 48, Enum.Parse<MapKind>(args.Length > 2 ? args[2] : "Quartet"), Enum.Parse<AiLevel>(args.Length > 3 ? args[3] : "Hard"));
else Ai(args.Length > 1 ? int.Parse(args[1]) : 40, Side(2, 0), Side(3, 1), Enum.Parse<AiLevel>(args.Length > 4 ? args[4] : "Hard"));

int Side(int arg, int other) => args.Length > arg ? Array.FindIndex(data.Factions, f => f.Id == args[arg]) : other;

EntityDef Def(string id) => data.Entities.Single(e => e.Id == id);

void Perf()
{
    // 400 against 400 crossing the map and fighting in the middle.
    var s = new S(data, MapData.CreateLadder(), [0, 1], 1, startingBases: false);
    string[][] kinds = [["ruffian", "pebble"], ["otomo_marine", "otomo_marine"]];
    var cmds = new List<Command>();
    for (int p = 0; p < 2; p++)
    {
        var ids = new List<int>();
        for (int i = 0; i < 400; i++)
            ids.Add(s.SpawnNear(Def(kinds[p][i % 2]), p, S.CellCenter(p == 0 ? 42 + i % 20 : 66 + i % 20, p == 0 ? 74 + i / 20 : 34 + i / 20)).Id);
        cmds.Add(new Command { Player = p, Type = CommandType.AttackMove, Units = [.. ids], Pos = S.CellCenter(p == 0 ? 76 : 51, p == 0 ? 42 : 85) });
    }
    var times = new List<double>();
    for (int t = 0; t < 1200; t++)
    {
        long start = Stopwatch.GetTimestamp();
        s.Step(t == 0 ? cmds : []);
        times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }
    int alive = s.Entities.Count(e => e.Alive);
    double[] sorted = [.. times.Skip(20).Order()];
    Console.WriteLine($"800 units: avg {sorted.Average():F2} ms, p99 {sorted[(int)(sorted.Length * .99)]:F2} ms, max {sorted[^1]:F2} ms per tick (budget 50 ms). Alive at end: {alive}");
}

/// <summary>Encore with everybody at the limit of 1000 supply, and all armies meeting in the middle.</summary>
void Full(int players)
{
    var s = new S(data, MapData.Create(MapKind.Encore), [.. Enumerable.Range(0, players).Select(p => p % 3)], 1);
    List<Command> cmds = Armies(s);
    int units = s.Entities.Count(e => e.Alive && e.IsUnit);
    var times = new List<double>();
    var all = Stopwatch.StartNew();
    while (s.Tick < 2400 && all.Elapsed.TotalSeconds < 45)
    {
        long start = Stopwatch.GetTimestamp();
        s.Step(s.Tick == 0 ? cmds : []);
        times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }
    for (int i = 0; i < times.Count; i += 240) { double[] part = [.. times.Skip(i).Take(240).Order()]; Console.WriteLine($"{players} players, {units} units, second {i / 24}: avg {part.Average():F1} ms, p99 {part[part.Length * 99 / 100]:F0}"); }
    Console.WriteLine($"left {s.Entities.Count(e => e.Alive && e.IsUnit)}");
}

List<Command> Armies(S s)
{
    string[][] kinds = [["ruffian", "pebble", "jailbird"], ["otomo_marine", "grem", "rosarian"], ["brat", "sapling", "brat_pilot"]];
    var cmds = new List<Command>();
    for (int p = 0; p < s.Players.Length; p++)
    {
        (int bx, int by) = s.Map.Bases[s.Players[p].Start];
        var ids = new List<int>();
        for (int used = 0, i = 0; used < s.MaxSupplyHalves - 20; i++)
        {
            EntityDef d = Def(kinds[s.Players[p].Faction][i % 3]);
            ids.Add(s.SpawnNear(d, p, S.CellCenter(Math.Clamp(bx - 15 + i % 34, 4, 250), Math.Clamp(by - 12 + i / 34 % 28, 4, 250))).Id);
            used += d.SupplyHalves;
        }
        cmds.Add(new Command { Player = p, Type = CommandType.AttackMove, Units = [.. ids], Pos = S.CellCenter(128, 128) });
    }
    return cmds;
}

/// <summary>A number for everything that happens in a few matches. Somebody who makes the rules faster runs this before and after: it has to stay the same.</summary>
void Hashes()
{
    (MapKind Map, int Ticks, bool Full, bool Pets)[] all = [(MapKind.Duet, 20000, false, true), (MapKind.Duet, 20000, false, false), (MapKind.Quartet, 14000, false, true), (MapKind.Encore, 9000, false, true), (MapKind.Encore, 1400, true, false)];
    var told = new string[all.Length];
    Parallel.For(0, all.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, k =>
    {
        (MapKind map, int ticks, bool full, bool pets) = all[k];
        int n = MapData.PlayersOn(map);
        var s = new S(data, MapData.Create(map), [.. Enumerable.Range(0, n).Select(p => (p + k) % 3)], (ulong)k + 5, pets: pets);
        SimpleAi[] ai = full ? [] : [.. Enumerable.Range(0, n).Select(p => new SimpleAi(p))];
        List<Command> c = full ? Armies(s) : [];
        ulong sum = 0;
        while (s.Tick < ticks && s.Winner == -1)
        {
            foreach (SimpleAi x in ai) x.Think(s, c);
            s.Step(c);
            c.Clear();
            unchecked { sum = sum * 31 + s.Hash(); }
        }
        told[k] = $"{map}{(full ? " full" : "")}{(pets ? " pets" : "")}: {sum:x16} after {s.Tick} ticks";
    });
    foreach (string t in told) Console.WriteLine(t);
}

void Duel()
{
    string[] a = ["ruffian", "pebble", "novelknight", "jailbird"], j = ["otomo_marine", "otomo_hellbat", "otomo_ghost", "grem", "rosarian", "chattini_wraith"];
    Console.WriteLine("Equal cost fights. Score = value left: + Advent, - Justice (percent of the starting value)");
    foreach (int budget in new[] { 600, 1800 })
        foreach (string x in a)
            foreach (string y in j)
            {
                var s = new S(data, MapData.CreateFlat(), [0, 1], 1, startingBases: false);
                int[] Army(int p, EntityDef d)
                {
                    int n = budget / d.Cost * d.Count;
                    return [.. Enumerable.Range(0, n).Select(i => s.SpawnNear(d, p, S.CellCenter(p == 0 ? 40 - i / 12 : 55 + i / 12, 32 + i % 12)).Id)];
                }
                int[] ua = Army(0, Def(x)), uj = Army(1, Def(y));
                s.Step([
                    new Command { Player = 0, Type = CommandType.AttackMove, Units = ua, Pos = S.CellCenter(55, 37) },
                    new Command { Player = 1, Type = CommandType.AttackMove, Units = uj, Pos = S.CellCenter(40, 37) },
                ]);
                for (int t = 0; t < 2400; t++) s.Step([]);
                double Left(int[] ids) => 100.0 * ids.Count(i => s.Get(i) != null) / ids.Length;
                Console.WriteLine($"{budget,5}  {x,-12} vs {y,-16} {Left(ua) - Left(uj),6:F0}");
            }
}

// Everybody against everybody on the large maps: how often each faction and each starting place wins, measured against its fair share.
void FreeForAll(int matches, MapKind kind, AiLevel level)
{
    int seats = MapData.PlayersOn(kind), open = 0;
    double[] wins = new double[3], fair = new double[3], at = new double[seats];
    var minutes = new List<double>();
    Parallel.For(0, matches, i =>
    {
        int[] factions = [.. Enumerable.Range(0, seats).Select(p => (i + p) % 3)];
        var s = new S(data, MapData.Of(kind), factions, (ulong)i + 1);
        var random = new Random(i * 7919 + 13);
        int[] late = [.. factions.Select(_ => random.Next(200))];
        SimpleAi[] ai = [.. factions.Select((_, p) => new SimpleAi(p, level))];
        foreach (Player p in s.Players) p.Minerals += random.Next(60);
        var c = new List<Command>();
        while (s.Winner == -1 && s.Tick < 60 * 60 * S.TicksPerSecond)
        {
            c.Clear();
            for (int p = 0; p < seats; p++) if (s.Tick >= late[p]) ai[p].Think(s, c);
            s.Step(c);
        }
        lock (minutes)
        {
            minutes.Add(s.Tick / 60.0 / S.TicksPerSecond);
            if (s.Winner < 0) { open++; return; }
            foreach (int f in factions) fair[f] += 1.0 / seats;
            wins[factions[s.Winner]]++;
            at[s.Players[s.Winner].Start]++;
        }
    });
    minutes.Sort();
    Console.WriteLine($"{matches} on {kind}, {level}: " + string.Join(", ", data.Factions.Select((f, i) => $"{f.Name} {wins[i]} (fair {fair[i]:F0})")) + $", unfinished/draw {open}. By starting place: {string.Join(" ", at)}. Median {minutes[minutes.Count / 2]:F1} min");
}

void Ai(int matches, int a, int b, AiLevel level)
{
    var results = new (int Winner, int Ticks, bool Swapped)[matches];
    var moved = new (int Lifted, int Landed, int Dug, int Tunneled)[matches];
    Parallel.For(0, matches, i =>
    {
        bool swap = i % 2 == 1;
        var s = new S(data, MapData.CreateLadder(), swap ? [b, a] : [a, b], (ulong)i + 1);
        SimpleAi[] ai = [new(0, level), new(1, level)];
        // Computer players do the same things in every match, so small differences at the start keep 100 matches from being one match 100 times.
        var random = new Random(i * 7919 + 13);
        int[] late = [random.Next(200), random.Next(200)];
        foreach (Player p in s.Players) p.Minerals += random.Next(60);
        var c = new List<Command>();
        while (s.Winner == -1 && s.Tick < 60 * 60 * S.TicksPerSecond)
        {
            c.Clear();
            for (int p = 0; p < 2; p++) if (s.Tick >= late[p]) ai[p].Think(s, c);
            s.Step(c);
            foreach (SimEvent e in s.Events)
                if (e.Type == SimEventType.Lifted) moved[i].Lifted++;
                else if (e.Type == SimEventType.Landed) moved[i].Landed++;
                else if (e.Type == SimEventType.Tunneled) moved[i].Tunneled++;
                else if (e.Type == SimEventType.BuildingDone && s.Get(e.Entity) is { Dug: true }) moved[i].Dug++;
        }
        if (s.Winner < 0)
            foreach (Player p in s.Players)
                Console.WriteLine($"UNFINISHED seed {i + 1} p{p.Id} {s.FactionOf(p.Id).Id} money {p.Minerals}/{p.Gas} supply {p.SupplyUsed}/{p.SupplyCap}: " + string.Join(", ",
                    s.Entities.Where(e => e.Alive && e.Owner == p.Id).GroupBy(e => $"{e.Def.Id} {e.Order.Type}{(e.Complete ? "" : " incomplete")}").Select(g => $"{g.Count()}x {g.Key} @{g.First().Pos.X.Raw >> 16},{g.First().Pos.Y.Raw >> 16}")));
        results[i] = (s.Winner, s.Tick, swap);
    });
    int first = results.Count(r => r.Winner >= 0 && r.Winner == (r.Swapped ? 1 : 0)), unfinished = results.Count(r => r.Winner < 0);
    double[] minutes = [.. results.Select(r => r.Ticks / 60.0 / S.TicksPerSecond).Order()];
    Console.WriteLine($"{data.Factions[a].Name} wins from bottom-left {results.Count(r => !r.Swapped && r.Winner == 0)}/{(matches + 1) / 2}, from top-right {results.Count(r => r.Swapped && r.Winner == 1)}/{matches / 2}");
    Console.WriteLine($"{matches} matches: {data.Factions[a].Name} {first}, {data.Factions[b].Name} {matches - first - unfinished}, unfinished/draw {unfinished}. Bottom-left wins {results.Count(r => r.Winner == 0)}. Length min/median/max: {minutes[0]:F1}/{minutes[matches / 2]:F1}/{minutes[^1]:F1} min");
    Console.WriteLine($"  buildings taken off {moved.Sum(m => m.Lifted)}, landed {moved.Sum(m => m.Landed)}; second tunnel ends {moved.Sum(m => m.Dug)}, units through them {moved.Sum(m => m.Tunneled)}");
}

// What it costs to beat a pet: armies of one kind of unit against a small one and a giant.
void PetFights()
{
    Console.WriteLine("Seconds until the pet is beaten, and how much of the army is lost, in supply");
    string[] kinds = ["ruffian", "pebble", "jailbird", "novelknight", "otomo_marine", "otomo_hellbat", "grem", "rosarian", "grem_mech", "brat", "kronie", "hooman"];
    foreach ((string pet, int supply) in new[] { ("squeaks", 4), ("squeaks", 6), ("squeaks", 10), ("bloop", 20), ("bloop", 30), ("bloop", 45) })
    {
        var line = new List<string>();
        foreach (string k in kinds)
        {
            var s = new S(data, MapData.CreateFlat(), [0, 1], 1, startingBases: false);
            EntityDef d = Def(k);
            int kind = Array.FindIndex(data.Pets.Kinds, p => p.Id == pet), n = Math.Max(1, supply * 2 / d.SupplyHalves);
            Entity target = s.Settle(kind, 0, S.CellCenter(64, 64));
            int[] army = [.. Enumerable.Range(0, n).Select(i => s.SpawnNear(d, 1, S.CellCenter((pet == "bloop" ? 57 : 59) - i / 10, 60 + i % 10)).Id)];
            for (int t = 0; t < 5; t++) s.Step([]);
            int start = s.Tick, blow = 0;
            s.Step([new Command { Player = 1, Type = CommandType.Attack, Units = army, Target = target.Id }]);
            for (; target.Alive && s.Tick < start + 2400; s.Step([])) if (blow == 0 && target.Hp < target.Def.MaxHp) blow = s.Tick;
            double lost = army.Count(i => s.Get(i) == null) * d.SupplyHalves / 2.0;
            line.Add(target.Alive ? $"{k} -- (lost {lost})" : $"{k} {(s.Tick - blow) / 24.0:F0}s/{lost}");
        }
        Console.WriteLine($"{pet,-8} {supply,2} supply: {string.Join("  ", line)}");
    }
}

// What it costs to beat each giant with a mixed army, once by an army that only attacks and once by the computer player, who steps out of the way. plain: without their skills.
void Bosses(bool plain)
{
    // hit=10000: another normal attack, in thousandths. skill=sweep:30000 (several with commas): other damage for these skills
    if (plain) foreach (PetDef p in data.Pets.Kinds) p.Skills = [];
    foreach (PetDef p in data.Pets.Kinds.Where(p => p.Giant)) if (args.FirstOrDefault(x => x.StartsWith("hit=")) is { } hit) data.Entities[p.Unit].Weapon!.Damage = Fix.FromMilli(long.Parse(hit[4..]));
    foreach (string change in (args.FirstOrDefault(x => x.StartsWith("skill=")) ?? "skill=")[6..].Split(',', StringSplitOptions.RemoveEmptyEntries))
        data.Pets.Kinds.SelectMany(p => p.Skills).Single(k => k.Id == change.Split(':')[0]).Damage = Fix.FromMilli(long.Parse(change.Split(':')[1]));
    string[][] armies = [["ruffian", "ruffian", "pebble", "novelite", "jailbird"], ["otomo_marine", "otomo_marine", "otomo_hellbat", "grem", "rosarian"], ["brat", "brat", "kronie", "hooman", "brat"]];
    Console.WriteLine("Mixed armies against a giant: beaten in n of 12 fights, seconds until then, supply lost" + (plain ? " (no skills)" : ""));
    foreach (int supply in new[] { 30, 45 })
        foreach (bool clever in new[] { false, true })
        {
            var line = new List<string>();
            foreach (PetDef p in data.Pets.Kinds.Where(p => p.Giant))
            {
                var rows = new (bool Won, double Time, double Lost)[12];
                Parallel.For(0, rows.Length, i =>
                {
                    int f = i % 3;
                    MapData map = MapData.Of(MapKind.Duet);
                    var s = new S(data, map, [f, f], (ulong)i + 1, startingBases: false, pets: true);
                    (int x, int y) = map.Stages[i / 3 % map.Stages.Count];
                    // The computer needs a home and somebody to be against.
                    for (int side = 0; side < 2; side++)
                    {
                        s.PlaceStatic(data.Entities[data.Factions[f].Hq], side, map.Bases[side].X, map.Bases[side].Y);
                        s.SpawnNear(data.Entities[data.Factions[f].Worker], side, S.CellCenter(map.Bases[side].X + 5, map.Bases[side].Y));
                    }
                    var army = new List<int>();
                    for (int n = 0, half = 0; half < 2 * supply; n++)
                    {
                        EntityDef d = Def(armies[f][n % armies[f].Length]);
                        army.Add(s.SpawnNear(d, 0, S.CellCenter(x - 7 - n / 8, y - 4 + n % 8)).Id);
                        half += d.SupplyHalves;
                    }
                    Entity target = s.Settle(p.Index, -1, S.CellCenter(x, y));
                    var ai = new SimpleAi(0);
                    var c = new List<Command>();
                    int start = 0;
                    for (int t = 0; t < 24 * 150 && target.Alive && army.Exists(id => s.Get(id) != null); t++)
                    {
                        c.Clear();
                        if (clever) ai.Think(s, c);
                        else if (t % 24 == 5) c.Add(new Command { Player = 0, Type = CommandType.Attack, Units = [.. army.Where(id => s.Get(id) is { Order.Type: OrderType.None })], Target = target.Id });
                        s.Step(c);
                        if (start == 0 && target.Hp < target.Def.MaxHp) start = t;
                    }
                    rows[i] = (!target.Alive, (s.Tick - start) / 24.0, army.Where(id => s.Get(id) == null).Count() * (double)supply / army.Count);
                });
                line.Add($"{p.Name} {rows.Count(r => r.Won)} {(rows.Any(r => r.Won) ? rows.Where(r => r.Won).Average(r => r.Time) : 0):F0}s -{rows.Average(r => r.Lost):F1}");
            }
            Console.WriteLine($"  {supply} supply, {(clever ? "computer " : "only attacks")}: {string.Join("   ", line)}");
        }
}

// Is it too good to have the first giant? The same faction on both sides, and how often its owner wins. Also what the gifts are worth one by one.
void Giants(int matches, int faction)
{
    // Two runs with the same seed are the same match up to the first giant, so "plain" and normal can be compared match by match.
    ulong seed = args.FirstOrDefault(x => x.StartsWith("seed=")) is { } from ? ulong.Parse(from[5..]) : 1;
    var kinds = new int[matches];
    var rows = new (int First, int Winner, int Ticks, int Small0, int Small1, int Big0, int Big1, int Beaten, int Lost, int Calls, int Revived, int Finished)[matches];
    Parallel.For(0, matches, i =>
    {
        int f = faction < 0 ? i % data.Factions.Length : faction;
        var s = new S(data, MapData.Of(MapKind.Duet), [f, f], (ulong)i + seed, pets: true);
        SimpleAi[] ai = [new(0), new(1)];
        var c = new List<Command>();
        rows[i].First = -1;
        while (s.Winner == -1 && s.Tick < 45 * 60 * S.TicksPerSecond)
        {
            c.Clear();
            foreach (SimpleAi x in ai) x.Think(s, c);
            s.Step(c);
            foreach (SimEvent e in s.Events)
                switch (e.Type)
                {
                    case SimEventType.PetBeaten: rows[i].Beaten++; break;
                    case SimEventType.GiftLost: rows[i].Lost++; break;
                    case SimEventType.Called: rows[i].Calls++; break;
                    case SimEventType.Revived: rows[i].Revived++; break;
                    case SimEventType.Finished: rows[i].Finished++; break;
                    case SimEventType.GiftTaken:
                        if (!data.Pets.Kinds[e.What].Giant) { if (e.Owner == 0) rows[i].Small0++; else rows[i].Small1++; break; }
                        if (e.Owner == 0) rows[i].Big0++; else rows[i].Big1++;
                        if (rows[i].First < 0) (rows[i].First, kinds[i]) = (e.Owner, e.What);
                        break;
                }
        }
        (rows[i].Winner, rows[i].Ticks) = (s.Winner, s.Tick);
    });
    var some = rows.Where(r => r.First >= 0 && r.Winner >= 0).ToArray();
    Console.WriteLine($"{matches} mirror matches: a giant was won in {rows.Count(r => r.First >= 0)}; its first owner wins {some.Count(r => r.First == r.Winner)} of {some.Length} ({100.0 * some.Count(r => r.First == r.Winner) / Math.Max(1, some.Length):F0}%), unfinished {rows.Count(r => r.Winner < 0)}, bottom-left wins {rows.Count(r => r.Winner == 0)}");
    Console.WriteLine($"  for each match: {rows.Average(r => r.Beaten):F1} pets beaten, {rows.Average(r => r.Small0 + r.Small1):F1} small and {rows.Average(r => r.Big0 + r.Big1):F1} giant gifts, {rows.Average(r => r.Lost):F1} boxes left lying; {rows.Average(r => r.Ticks) / 1440:F1} min; calls {rows.Sum(r => r.Calls)}, revived {rows.Sum(r => r.Revived)}, finished {rows.Sum(r => r.Finished)}");
    foreach (PetDef p in data.Pets.Kinds)
    {
        var with = rows.Where((r, i) => p.Giant && kinds[i] == p.Index && r.First >= 0 && r.Winner >= 0).ToArray();
        if (with.Length > 0) Console.WriteLine($"  first giant {p.Name,-14} its owner wins {with.Count(r => r.First == r.Winner),3} of {with.Length,3}");
    }
}

// Every level against the next one, both with the same faction, half the time from the other corner.
void Levels(int matches)
{
    foreach (AiLevel low in new[] { AiLevel.Easy, AiLevel.Normal, AiLevel.Hard })
        for (int f = 0; f < data.Factions.Length; f++)
        {
            var won = new int[matches];
            var minutes = new double[matches];
            var strike = new double[matches];   // when the weaker one first hits a building
            Parallel.For(0, matches, i =>
            {
                int strong = i % 2;
                var s = new S(data, MapData.CreateLadder(), [f, f], (ulong)i + 1);
                s.Players[strong].Handicap = SimpleAi.Handicap(low + 1);
                SimpleAi[] ai = [new(0, strong == 0 ? low + 1 : low), new(1, strong == 1 ? low + 1 : low)];
                var c = new List<Command>();
                while (s.Winner == -1 && s.Tick < 45 * 60 * S.TicksPerSecond)
                {
                    c.Clear();
                    foreach (SimpleAi x in ai) x.Think(s, c);
                    s.Step(c);
                    if (strike[i] == 0 && s.Events.Any(e => e.Type == SimEventType.Attack && e.Owner == 1 - strong && s.Get(e.Target) is { IsBuilding: true })) strike[i] = s.Tick / 60.0 / S.TicksPerSecond;
                }
                won[i] = s.Winner == strong ? 1 : s.Winner < 0 ? 2 : 0;
                minutes[i] = s.Tick / 60.0 / S.TicksPerSecond;
            });
            Console.WriteLine($"{data.Factions[f].Name,-8} {low + 1} beats {low}: {won.Count(w => w == 1)}/{matches}, unfinished {won.Count(w => w == 2)}, median {minutes.Order().ElementAt(matches / 2):F1} min; {low} first hits a building at {string.Join(" ", strike.Order().Select(m => m == 0 ? "never" : $"{m:F1}"))}");
        }
}

// One match between two AIs, told every minute: what they own and when each building was finished.
void Watch(ulong seed, int a, int b)
{
    var s = new S(data, MapData.CreateLadder(), [a, b], seed);
    Dictionary<string, int>[] spells = [[], []];
    void Count(int p, string what) => spells[p][what] = spells[p].GetValueOrDefault(what) + 1;
    SimpleAi[] ai = [new(0), new(1)];
    var c = new List<Command>();
    while (s.Winner == -1 && s.Tick < 40 * 60 * S.TicksPerSecond)
    {
        c.Clear();
        foreach (SimpleAi x in ai) x.Think(s, c);
        s.Step(c);
        foreach (SimEvent e in s.Events)
            if (e.Type == SimEventType.Launch) Count(e.Owner, e.Def.Id);
            else if (e.Type == SimEventType.Cast) Count(e.Owner, data.Abilities[e.What].Id);
        foreach (SimEvent e in s.Events.Where(e => e.Type == SimEventType.BuildingDone)) Console.WriteLine($"  {s.Tick / (60 * S.TicksPerSecond)}:{s.Tick / S.TicksPerSecond % 60:00} p{e.Owner} {e.Def.Id}");
        if (s.Tick % (60 * S.TicksPerSecond) != 0) continue;
        foreach (Player p in s.Players)
            Console.WriteLine($"{s.Tick / (60 * S.TicksPerSecond),2} min p{p.Id} {p.Minerals}/{p.Gas} supply {p.SupplyUsed / 2}/{p.SupplyCap / 2}: " + string.Join(", ", s.Entities.Where(e => e.Alive && e.IsUnit && e.Owner == p.Id).GroupBy(e => e.Def.Id).Select(g => $"{g.Count()} {g.Key}")));
    }
    for (int p = 0; p < 2; p++) Console.WriteLine($"Spells of p{p}: " + string.Join(", ", spells[p].OrderBy(x => x.Key).Select(x => $"{x.Value} {x.Key}")));
    Console.WriteLine($"Winner {s.Winner} after {s.Tick / 60.0 / S.TicksPerSecond:F1} min");
}

// How long one flow field takes on every map.
void Ways()
{
    foreach (MapKind kind in new[] { MapKind.Duet, MapKind.Quartet, MapKind.GrandLive })
    {
        var s = new S(data, MapData.Create(kind), [.. new int[MapData.PlayersOn(kind)]], 1);
        int n = s.Map.Size, built = 0;
        long sum = 0;
        for (int round = 0; round < 2; round++)
        {
            var clock = Stopwatch.StartNew();
            built = 0; sum = 0;
            for (int c = n * 20; c < n * n && built < 200; c += n * n / 233) if (s.Occupancy[c] == 0) { sum += s.WalkCost(c, c) + (s.Reachable(s.Map.Bases[0].Y * n + s.Map.Bases[0].X - 1, c) ? 1 : 0); built++; }
            if (round == 0) Console.WriteLine($"{kind}: {clock.Elapsed.TotalMilliseconds / built:F2} ms for a field ({built} built, {sum} reachable)");
        }
    }
}

// Computer players on the big maps: who wins from where, how long it takes and how fast the simulation runs.
void Melee(MapKind kind, bool teams, int matches, int seconds)
{
    int n = MapData.PlayersOn(kind);
    var told = new string[matches];
    Parallel.For(0, matches, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
    {
        var s = new S(data, MapData.Create(kind), [.. Enumerable.Range(0, n).Select(p => (p + i) % data.Factions.Length)], (ulong)i + 1, teams: teams ? [.. Enumerable.Range(0, n).Select(p => p * 2 / n)] : null);
        SimpleAi[] ai = [.. Enumerable.Range(0, n).Select(p => new SimpleAi(p))];
        var c = new List<Command>();
        var clock = new Stopwatch();
        double worst = 0, total = 0, thinking = 0;
        int most = 0;
        var ticks = new List<double>();
        var fallen = new List<string>();
        while (s.Winner == -1 && s.Tick < 60 * 60 * S.TicksPerSecond && total < seconds * 1000)
        {
            c.Clear();
            clock.Restart();
            foreach (SimpleAi x in ai) x.Think(s, c);
            double think = clock.Elapsed.TotalMilliseconds;
            s.Step(c);
            double ms = clock.Elapsed.TotalMilliseconds;
            total += ms; thinking += think; worst = Math.Max(worst, ms); ticks.Add(ms);
            if (s.Tick % 24 != 0) continue;
            most = Math.Max(most, s.Entities.Count(e => e.Alive && e.IsUnit));
            foreach (Player p in s.Players) if (p.Defeated && !fallen.Exists(f => f.StartsWith($"p{p.Id}"))) fallen.Add($"p{p.Id}{data.Factions[p.Faction].Id[0]}@{p.Start}:{s.Tick / 1440}'");
        }
        ticks.Sort();
        told[i] = $"seed {i + 1}: winner {(s.Winner < 0 ? "none" : $"p{s.Winner} {data.Factions[s.Players[s.Winner].Faction].Id} from {s.Players[s.Winner].Start}")} after {s.Tick / 1440.0:F1} min; avg {total / s.Tick:F2} ms per tick ({thinking / s.Tick:F2} thinking), p99 {ticks[ticks.Count * 99 / 100]:F0}, max {worst:F0}, up to {most} units; out: {string.Join(" ", fallen)}";
    });
    foreach (string t in told) Console.WriteLine(t);
}

// One character per cell, for a quick look at the layout.
void Map(MapKind kind)
{
    MapData m = MapData.Create(kind);
    var sites = new HashSet<int>();
    foreach ((int x, int y) in m.Bases) for (int i = 0; i < 16; i++) sites.Add((y + i / 4) * m.Size + x + i % 4);
    var springs = m.Geysers.SelectMany(p => Enumerable.Range(0, 6).Select(k => (p.Y + k / 3) * m.Size + p.X + k % 3)).ToHashSet();
    var minerals = m.Minerals.SelectMany(p => new[] { p.Y * m.Size + p.X, p.Y * m.Size + p.X + 1 }).ToHashSet();
    for (int y = 0; y < m.Size; y++)
        Console.WriteLine(string.Concat(Enumerable.Range(y * m.Size, m.Size).Select(c =>
            sites.Contains(c) ? 'H' : springs.Contains(c) ? 'g' : minerals.Contains(c) ? 'm' : m.Height[c] == 0 ? '~' : m.Forest[c] ? 'T' : m.Wall[c] ? '#' : m.Ramp[c] ? '/' : (char)('0' + m.Height[c] / 16))));
}

/// <summary>What a save costs in the middle of a game.</summary>
void Save()
{
    foreach ((MapKind map, int n) in new[] { (MapKind.Duet, 2), (MapKind.GrandLive, 8) })
    {
        var start = new MatchStart(map, 5, [.. Enumerable.Range(0, n).Select(p => p % data.Factions.Length)], null, [.. Enumerable.Repeat(2, n)]);
        var m = new Match(data, start);
        var clock = Stopwatch.StartNew();
        while (m.Sim.Tick < 14000 && m.Sim.Winner == -1) m.Tick([]);
        double tick = clock.Elapsed.TotalMilliseconds / m.Sim.Tick;
        byte[] raw = m.Save(), packed = MatchFile.Pack(raw);
        for (int i = 0; i < 5; i++) m.Save();
        clock.Restart(); m.Save(); double save = clock.Elapsed.TotalMilliseconds;
        clock.Restart(); MatchFile.Pack(raw); double pack = clock.Elapsed.TotalMilliseconds;
        clock.Restart(); Match.Resume(data, start, MatchFile.Unpack(packed), m.Log, false); double load = clock.Elapsed.TotalMilliseconds;
        Console.WriteLine($"{map} {n}: tick {m.Sim.Tick}, {tick:F2} ms a tick; save {save:F1} ms, {raw.Length / 1024} KB; pack {pack:F0} ms, {packed.Length / 1024} KB; load {load:F0} ms");
    }
}
