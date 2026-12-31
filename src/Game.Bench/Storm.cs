using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Game.Sim;
using S = Game.Sim.Sim;

/// <summary>
/// Looks for whatever brings a match down: matches of every kind by lot, some of them with a player who gives senseless orders to all kinds of units.
/// Any error is printed with its seed, and so is a tick that does not come to an end. A stack overflow ends the program at once: then the files
/// storm_*.txt next to it tell which matches were running.
/// </summary>
public static class Storm
{
    private sealed class Place { public string What = ""; public S? Sim; public long Since; public bool Told; }

    /// <summary>storm [seconds] [threads] [first seed] [minutes of each match] [one: only the first seed] [plain: no senseless orders, everybody alone]</summary>
    public static void Run(GameData data, string[] args)
    {
        int Arg(int i, int other) => args.Length > i ? int.Parse(args[i]) : other;
        int seconds = Arg(1, 55), threads = Arg(2, 4), next = Arg(3, 1) - 1, minutes = Arg(4, 45), errors = 0, done = 0, orders = 0;
        long ticks = 0;
        bool one = args.Contains("one"), plain = args.Contains("plain");
        var clock = Stopwatch.StartNew();
        var places = Enumerable.Range(0, threads).Select(_ => new Place()).ToArray();
        var ends = new List<string>();
        Thread[] all = [.. places.Select((place, t) => new Thread(() =>
        {
            while (clock.Elapsed.TotalSeconds < seconds)
            {
                int seed = Interlocked.Increment(ref next);
                if (one && seed != Arg(3, 1)) return;
                try
                {
                    int n = Play(data, seed, minutes, plain, place, t, () => clock.Elapsed.TotalSeconds >= seconds, ref orders);
                    Interlocked.Add(ref ticks, n);
                    if (clock.Elapsed.TotalSeconds < seconds) Interlocked.Increment(ref done);
                }
                catch (Exception e)
                {
                    Interlocked.Increment(ref errors);
                    lock (ends) Console.WriteLine($"ERROR {place.What}, tick {place.Sim?.Tick}: {e}");
                }
                place.Sim = null;
            }
        }) { IsBackground = true })];
        foreach (Thread t in all) t.Start();
        // Somebody has to look whether the others still move.
        while (all.Any(t => t.IsAlive) && clock.Elapsed.TotalSeconds < seconds + 20)
        {
            Thread.Sleep(200);
            foreach (Place p in places)
                if (p.Sim != null && !p.Told && Stopwatch.GetElapsedTime(Volatile.Read(ref p.Since)).TotalSeconds > 8) { p.Told = true; errors++; Console.WriteLine($"HANGS {p.What}, tick {p.Sim.Tick}"); }
        }
        Console.WriteLine($"{done} matches to their end, {ticks / (60 * S.TicksPerSecond)} minutes played, {orders} senseless orders, {errors} errors, seeds {Arg(3, 1)} to {next}");
    }

    private static int Play(GameData data, int seed, int minutes, bool plain, Place place, int thread, Func<bool> stop, ref int orders)
    {
        var dice = new Random(seed);
        MapKind map = Enum.GetValues<MapKind>()[dice.Next(4)];
        int n = dice.Next(2, MapData.PlayersOn(map) + 1);
        int[]? teams = n > 2 && dice.Next(3) == 0 ? [.. Enumerable.Range(0, n).Select(p => p % dice.Next(2, 4))] : null;
        if (teams != null && teams.Distinct().Count() < 2) teams = null;
        if (plain) teams = null;
        int same = dice.Next(5) == 0 ? dice.Next(data.Factions.Length) : -1, level = dice.Next(6);
        int[] levels = [.. Enumerable.Range(0, n).Select(_ => level < 4 ? level : dice.Next(4))];
        int wild = plain || dice.Next(3) == 0 ? 0 : dice.Next(1, 3);
        bool pets = dice.Next(4) > 0;
        for (int p = 0; p < wild; p++) levels[p] = -1;
        var start = new MatchStart(map, (ulong)seed, [.. Enumerable.Range(0, n).Select(_ => same >= 0 ? same : dice.Next(data.Factions.Length))], teams, levels, pets);
        place.What = $"seed {seed}: {map}, factions {string.Join("", start.Factions)}, teams {(teams == null ? "-" : string.Join("", teams))}, levels {string.Join(" ", levels)}{(pets ? ", pets" : "")}";
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, $"storm_{thread}.txt"), place.What);
        var m = new Match(data, start) { Recording = false };
        place.Told = false;
        Volatile.Write(ref place.Since, Stopwatch.GetTimestamp());
        place.Sim = m.Sim;
        var c = new List<Command>();
        int end = minutes * 60 * S.TicksPerSecond;
        while (m.Sim.Tick < end && m.Sim.Winner == -1 && !stop())
        {
            c.Clear();
            for (int p = 0; p < wild; p++) if (!m.Sim.Players[p].Defeated) Monkey.Play(m.Sim, p, dice, c);
            orders += c.Count;
            Volatile.Write(ref place.Since, Stopwatch.GetTimestamp());
            m.Tick(c);
            // Now and then the match is put away and taken up again, as a save does it.
            if (m.Sim.Tick % 4320 != 0) continue;
            ulong before = m.Sim.Hash();
            m = Match.Resume(data, start, m.Save(), m.Log, false);
            m.Recording = false;
            place.Sim = m.Sim;
            if (m.Sim.Hash() != before) throw new InvalidOperationException("The match is another one after loading it");
        }
        return m.Sim.Tick;
    }
}
