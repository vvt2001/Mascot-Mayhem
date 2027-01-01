using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Sim;

/// <summary>Everything that decides how a match begins. Levels: the strength of each computer player, -1 for a person. Teams and Pets: see Sim.</summary>
public sealed record MatchStart(MapKind Map, ulong Seed, int[] Factions, int[]? Teams, int[] Levels, bool Pets = false);

/// <summary>What people have ordered since the beginning. Together with the start it is the whole match, because everything else follows from the rules.</summary>
public sealed class CommandLog
{
    private readonly List<(int Tick, Command Order)> _all = [];
    public int Count => _all.Count;

    /// <summary>Keeps a copy, since the simulation goes on with the original.</summary>
    public void Add(int tick, Command c) => _all.Add((tick, new Command
    {
        Player = c.Player, Type = c.Type, Units = [.. c.Units], Pos = c.Pos, To = c.To, Target = c.Target, Def = c.Def, CellX = c.CellX, CellY = c.CellY, Queued = c.Queued, Off = c.Off,
    }));

    /// <summary>The orders of one tick, in the order they were given.</summary>
    public void Take(int tick, List<Command> into)
    {
        int low = 0, high = _all.Count;
        while (low < high) { int mid = (low + high) / 2; if (_all[mid].Tick < tick) low = mid + 1; else high = mid; }
        for (; low < _all.Count && _all[low].Tick == tick; low++) into.Add(_all[low].Order);
    }

    public CommandLog Copy() { var c = new CommandLog(); c._all.AddRange(_all); return c; }

    public void Write(System.IO.BinaryWriter w)
    {
        w.Write7BitEncodedInt(_all.Count);
        int last = 0;
        foreach ((int tick, Command c) in _all)
        {
            w.Write7BitEncodedInt(tick - last);
            last = tick;
            w.Write((byte)c.Player); w.Write((byte)c.Type); w.Write((byte)((c.Queued ? 1 : 0) | (c.Off ? 2 : 0)));
            w.Write(c.Pos.X.Raw); w.Write(c.Pos.Y.Raw);
            if (c.Type == CommandType.Patrol) { w.Write(c.To.X.Raw); w.Write(c.To.Y.Raw); }
            foreach (int v in (int[])[c.Target, c.Def, c.CellX, c.CellY, c.Units.Length, .. c.Units]) w.Write7BitEncodedInt(v);
        }
    }

    public static CommandLog Read(System.IO.BinaryReader r)
    {
        var log = new CommandLog();
        int n = r.Read7BitEncodedInt(), tick = 0;
        for (int i = 0; i < n; i++)
        {
            tick += r.Read7BitEncodedInt();
            var c = new Command { Player = r.ReadByte(), Type = (CommandType)r.ReadByte() };
            byte flags = r.ReadByte();
            c.Queued = (flags & 1) != 0; c.Off = (flags & 2) != 0;
            c.Pos = new FixVec2(Fix.FromRaw(r.ReadInt64()), Fix.FromRaw(r.ReadInt64()));
            if (c.Type == CommandType.Patrol) c.To = new FixVec2(Fix.FromRaw(r.ReadInt64()), Fix.FromRaw(r.ReadInt64()));
            c.Target = r.Read7BitEncodedInt(); c.Def = r.Read7BitEncodedInt(); c.CellX = r.Read7BitEncodedInt(); c.CellY = r.Read7BitEncodedInt();
            c.Units = new int[r.Read7BitEncodedInt()];
            for (int k = 0; k < c.Units.Length; k++) c.Units[k] = r.Read7BitEncodedInt();
            log._all.Add((tick, c));
        }
        return log;
    }
}

/// <summary>A simulation with its computer players and the record of what people did. It can be put away and taken up again at any tick.</summary>
public sealed class Match
{
    public readonly MatchStart Start;
    public readonly Sim Sim;
    public readonly CommandLog Log;
    /// <summary>One place for every player, empty for people.</summary>
    public SimpleAi?[] Computers;
    /// <summary>Off for matches that nobody will want to see again.</summary>
    public bool Recording = true;
    /// <summary>The orders come out of the log instead of going in.</summary>
    public readonly bool Playing;
    private readonly List<Command> _orders = [];

    public Match(GameData data, MatchStart start, CommandLog? play = null)
    {
        Start = start;
        Sim = new Sim(data, MapData.Of(start.Map), start.Factions, start.Seed, teams: start.Teams, pets: start.Pets);
        Computers = [.. start.Levels.Select((level, p) => level < 0 ? null : new SimpleAi(p, (AiLevel)level))];
        for (int p = 0; p < start.Levels.Length; p++) if (start.Levels[p] >= 0) Sim.Players[p].Handicap = SimpleAi.Handicap((AiLevel)start.Levels[p]);
        Playing = play != null;
        Log = play ?? new CommandLog();
    }

    private Match(MatchStart start, State state, CommandLog log, bool playing) => (Start, Sim, Computers, Log, Playing) = (start, state.Sim, state.Computers, log, playing);

    /// <summary>One tick with these orders. A replay takes its own.</summary>
    public void Tick(IReadOnlyList<Command> orders)
    {
        _orders.Clear();
        if (Playing) Log.Take(Sim.Tick, _orders);
        else foreach (Command c in orders) { if (Recording) Log.Add(Sim.Tick, c); _orders.Add(c); }
        _orders.RemoveAll(c => c.Type == CommandType.Leave && Replaced(c.Player));
        foreach (SimpleAi? ai in Computers) ai?.Think(Sim, _orders);
        Sim.Step(_orders);
    }

    /// <summary>Somebody who has left a match over the network. A side of its own that fights the only other side gives up with that. Everywhere else a computer
    /// player takes over, so that neither the allies nor the balance between the others suffer. True if there is nothing more to do.</summary>
    private bool Replaced(int player)
    {
        if ((uint)player >= Sim.Players.Length || Sim.Players[player].Defeated) return true;
        Player[] alive = [.. Sim.Players.Where(p => !p.Defeated)];
        if (alive.Count(p => p.Allies == Sim.Players[player].Allies) == 1 && alive.Select(p => p.Allies).Distinct().Count() <= 2) return false;
        if (Computers.Length > player) Computers[player] ??= new SimpleAi(player, AiLevel.Normal);
        return true;
    }

    private sealed class State { public Sim Sim = null!; public SimpleAi?[] Computers = []; }

    private static IEnumerable<object> Shared(GameData data, MapData map) => [data, map, .. data.Entities, .. data.Upgrades, .. data.Abilities, .. data.Factions];

    /// <summary>The state right now, for Resume. Some hundred kilobytes that pack well.</summary>
    public byte[] Save() => Snapshot.Write(new State { Sim = Sim, Computers = Computers }, Shared(Sim.Data, Sim.Map));

    /// <summary>log: up to this moment when the match goes on, complete when it is a replay.</summary>
    public static Match Resume(GameData data, MatchStart start, byte[] state, CommandLog log, bool playing) =>
        new(start, Snapshot.Read<State>(state, Shared(data, MapData.Of(start.Map))), log, playing);
}

/// <summary>Jumps to any moment of a recorded match. All of it may run on another thread than the picture.</summary>
public sealed class Playback(GameData data, MatchStart start, CommandLog log, int end)
{
    /// <summary>Ticks between two marks. Twice as many whenever the marks take too much memory.</summary>
    private int _every = 60 * Sim.TicksPerSecond;
    private const long Memory = 200_000_000;
    private readonly List<(int Tick, byte[] Packed)> _marks = [];
    public int End => end;
    /// <summary>Up to here a jump takes no more than a moment.</summary>
    public int Ready { get { lock (_marks) return _marks.Count == 0 ? 0 : _marks[^1].Tick; } }

    /// <summary>The match at this tick. On the way it leaves marks to start from the next time. stop: asked again and again, true ends the way early.</summary>
    public Match At(int tick, Func<int, bool>? stop = null)
    {
        tick = Math.Clamp(tick, 0, end);
        (int Tick, byte[] Packed) mark;
        lock (_marks) mark = _marks.FindLast(m => m.Tick <= tick);
        Match m = mark.Packed == null ? new Match(data, start, log) : Match.Resume(data, start, MatchFile.Unpack(mark.Packed), log, true);
        while (m.Sim.Tick < tick && m.Sim.Winner == -1 && stop?.Invoke(m.Sim.Tick) != true)
        {
            m.Tick([]);
            int now = m.Sim.Tick;
            lock (_marks) if (now % _every != 0 || _marks.Exists(k => k.Tick == now)) continue;
            byte[] packed = MatchFile.Pack(m.Save());
            lock (_marks)
            {
                _marks.Add((now, packed));
                _marks.Sort((a, b) => a.Tick.CompareTo(b.Tick));
                long all = 0;
                foreach ((_, byte[] p) in _marks) all += p.Length;
                if (all < Memory) continue;
                _every *= 2;
                _marks.RemoveAll(k => k.Tick % _every != 0);
            }
        }
        return m;
    }
}
