using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Game.Sim;

namespace Game.Net;

/// <summary>
/// One player at the table, the host's own included. During a match it gets a packet for every tick; the game may only work out a tick when its packet is there.
/// If the host is gone in the middle of a match, the match goes on here alone: from then on this one is its own clock, and computer players take over from the others.
/// </summary>
public sealed class LanClient : IDisposable
{
    private readonly Link _link;
    private readonly Func<long> _clock;
    private long _heard;
    private bool _gone;
    /// <summary>Milliseconds without a word from the host before it counts as gone.</summary>
    public int Silence = 20_000;

    public Room? Room { get; private set; }
    /// <summary>The own seat in the room.</summary>
    public int You { get; private set; } = -1;
    public bool Welcome { get; private set; }
    /// <summary>Why the connection ended, for the player. Empty as long as it is there.</summary>
    public string Trouble { get; private set; } = "";
    /// <summary>The host is there.</summary>
    public bool Open => !_gone;

    /// <summary>Set when a match begins, until Took.</summary>
    public MatchStart? Start { get; private set; }
    /// <summary>By player, empty for computer players.</summary>
    public string[] Names { get; private set; } = [];
    public int Player { get; private set; } = -1;
    /// <summary>Ticks that can be worked out.</summary>
    public readonly Queue<Turn> Turns = [];
    public Hold Hold
    {
        get => _hold.Kind == HoldKind.None && _playing && !Alone && _clock() - _heard is > 2500 and var quiet ? new Hold(HoldKind.Host, "the host", (int)Math.Max(0, (Silence - quiet + 999) / 1000)) : _hold;
        private set => _hold = value;
    }
    private Hold _hold = Hold.None;
    /// <summary>The tick at which the computers no longer agreed, or -1.</summary>
    public int Apart { get; private set; } = -1;
    /// <summary>The host is gone and the match goes on without it.</summary>
    public bool Alone { get; private set; }
    /// <summary>What people say, and with an empty name what the host has to tell. Taken by whoever shows it.</summary>
    public readonly Queue<(string Who, string Text)> Heard = [];

    private bool _playing;
    private int _next;
    private readonly HashSet<int> _people = [];

    public LanClient(Link link, string version, string rules, string name, Func<long>? clock = null)
    {
        _link = link;
        _clock = clock ?? (() => Environment.TickCount64);
        _heard = _clock();
        _link.Send(Wire.Pack(Msg.Hello, w => { w.Write(Wire.Protocol); w.Write(version); w.Write(rules); w.Write(name); }));
    }

    /// <summary>address: "192.168.1.5" or "192.168.1.5:47701" or the name of a computer. Without a port all of them are tried.</summary>
    public static async Task<Link> Connect(string address, int milliseconds, CancellationToken stop)
    {
        string host = address.Trim();
        int port = 0;
        if (host.Split(':') is [var h, var p]) { host = h; if (!int.TryParse(p, out port) || port is < 1 or > 65535) throw new FormatException("This is not a valid address"); }
        if (host == "" || Uri.CheckHostName(host) is not (UriHostNameType.IPv4 or UriHostNameType.Dns)) throw new FormatException("This is not a valid address");
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
        limit.CancelAfter(milliseconds);
        int[] ports = port != 0 ? [port] : [.. Enumerable.Range(LanHost.FirstPort, LanHost.Ports)];
        List<Task<Socket?>> tries = [.. ports.Select(One)];
        Socket? first = null;
        while (tries.Count > 0)
        {
            Task<Socket?> done = await Task.WhenAny(tries);
            tries.Remove(done);
            if (await done is not { } s) continue;
            if (first == null) { first = s; limit.Cancel(); } else s.Dispose();
        }
        stop.ThrowIfCancellationRequested();
        return first != null ? new TcpLink(first) : throw new IOException("No answer from this address");

        async Task<Socket?> One(int at)
        {
            var s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            try { await s.ConnectAsync(host, at, limit.Token); return s; }
            catch (Exception e) when (e is SocketException or OperationCanceledException or ArgumentException) { s.Dispose(); return null; }
        }
    }

    public void Pump()
    {
        long now = _clock();
        while (!_gone && _link.TryTake(out byte[] m))
        {
            _heard = now;
            if (!Wire.Open(m, Hear)) { End("Unreadable data from the host"); return; }
        }
        if (_gone) return;
        if (!_link.Open) End("Connection to the host lost");
        else if (now - _heard > Silence) End("The host stopped responding");
    }

    private void Hear(Msg type, BinaryReader r)
    {
        switch (type)
        {
            case Msg.Welcome: Welcome = true; break;
            case Msg.Refused: End(Wire.Clean(r.ReadString(), 200)); break;
            case Msg.Bye: End("The host closed the game"); break;
            case Msg.Ping: long sent = r.ReadInt64(); _link.Send(Wire.Pack(Msg.Pong, w => w.Write(sent))); break;
            case Msg.Room:
                int you = r.ReadSByte();
                Room room = Wire.Json<Room>(r);
                if (room.Seats == null || room.Seats.Length != MapData.PlayersOn(room.Map) || !Enum.IsDefined(room.Map) || room.Seats.Any(s => s == null || s.Name == null) || you >= room.Seats.Length) throw new InvalidDataException("A strange room");
                (You, Room) = (you, room);
                break;
            case Msg.Start:
                int player = r.ReadSByte();
                MatchStart start = Wire.Json<MatchStart>(r);
                string[] names = Wire.Json<string[]>(r);
                int n = start.Factions?.Length ?? 0;
                if (n < 2 || n > MapData.PlayersOn(start.Map) || !Enum.IsDefined(start.Map) || start.Levels?.Length != n || names.Length != n || player < 0 || player >= n || start.Teams is { } t && t.Length != n
                    || start.Factions!.Any(f => f is < 0 or > 2) || start.Levels.Any(l => l < -1 || l > (int)AiLevel.Insane)) throw new InvalidDataException("A strange match");
                (Start, Names, Player, Hold, Apart, Alone, _playing, _next, _time) = (start, [.. names.Select(s => Wire.Clean(s ?? "", Wire.NameLength))], player, new Hold(HoldKind.Loading), -1, false, true, 0, 0);
                Turns.Clear();
                _own.Clear();
                _people.Clear();
                for (int p = 0; p < n; p++) if (start.Levels[p] < 0) _people.Add(p);
                break;
            case Msg.Turn:
                int tick = r.ReadInt32();
                List<Command> orders = Wire.Orders(r, 16 * Wire.MostOrders);
                if (!_playing) break;   // the match was left here, but the host does not know yet
                if (tick != _next) throw new InvalidDataException("A tick is missing");
                if (orders.Any(c => c.Player >= Names.Length)) throw new InvalidDataException("Nobody has this number");
                Add(orders);
                break;
            case Msg.Said: Heard.Enqueue((Wire.Clean(r.ReadString(), Wire.NameLength), Wire.Clean(r.ReadString(), Wire.TextLength + 40))); break;
            case Msg.Hold: Hold = new Hold((HoldKind)r.ReadByte(), Wire.Clean(r.ReadString(), 60), r.ReadInt32()); break;
            case Msg.Apart: Apart = r.ReadInt32(); _playing = false; break;
            default: throw new InvalidDataException("Only a player says that");
        }
    }

    private void Add(List<Command> orders)
    {
        foreach (Command c in orders) if (c.Type == CommandType.Leave) _people.Remove(c.Player);
        Turns.Enqueue(new Turn(_next++, orders));
    }

    private void End(string why)
    {
        if (_gone) return;
        _gone = true;
        Trouble = why;
        _link.Close();
        if (!_playing) return;
        Alone = true;
        Hold = Hold.None;
        Heard.Enqueue(("", why));
    }

    // ---- What the player does ----

    private readonly List<Command> _own = [];
    private double _time;

    public void Choose(int faction, int team, bool ready) => _link.Send(Wire.Pack(Msg.Choose, w => { w.Write((sbyte)faction); w.Write((byte)team); w.Write(ready); }));
    public void Say(string text) { if (_gone) Heard.Enqueue(("", "Not sent: no other players are connected")); else _link.Send(Wire.Pack(Msg.Say, w => w.Write(text))); }

    public void Pause(bool on)
    {
        if (Alone) Hold = on ? new Hold(HoldKind.Paused, Names[Player]) : Hold.None;
        else _link.Send(Wire.Pack(Msg.Pause, w => w.Write(on)));
    }

    public void Order(IReadOnlyList<Command> orders)
    {
        if (!_playing || orders.Count == 0) return;
        if (Alone) { _own.AddRange(orders); return; }
        foreach (Command[] some in orders.Chunk(Wire.MostOrders))
        {
            foreach (Command c in some) if (c.Units.Length > Wire.MostUnits) c.Units = c.Units[..Wire.MostUnits];
            _link.Send(Wire.Pack(Msg.Orders, w => Wire.Write(w, some)));
        }
    }

    /// <summary>The match begins here: nothing in Start any more, and the host hears that everything is set up.</summary>
    public MatchStart Took() { MatchStart s = Start!; Start = null; Done(0, 0); return s; }

    /// <summary>tick: how many ticks have been worked out. hash: of the state then, or 0 to say nothing about it.</summary>
    public void Done(int tick, ulong hash) { if (_playing && !_gone) _link.Send(Wire.Pack(Msg.Done, w => { w.Write(tick); w.Write(hash); })); }

    /// <summary>The match is over here, or left. The room stays.</summary>
    public void Finish() { _playing = Alone = false; Turns.Clear(); Hold = Hold.None; Start = null; }

    /// <summary>Time that goes by when there is no host any more to keep it.</summary>
    public void Advance(double seconds)
    {
        if (!Alone || Hold.Kind == HoldKind.Paused || Turns.Count > 1) return;
        _time += Math.Min(seconds, 0.2);
        for (; _time >= 1.0 / Sim.Sim.TicksPerSecond; _time -= 1.0 / Sim.Sim.TicksPerSecond)
        {
            List<Command> orders = [.. _people.Where(p => p != Player).Order().Select(p => new Command { Player = p, Type = CommandType.Leave }), .. _own];
            _own.Clear();
            Add(orders);
        }
    }

    public void Dispose()
    {
        if (!_gone) { _link.Send(Wire.Pack(Msg.Bye)); _link.Close(); (_link as TcpLink)?.Flush(100); }
        _gone = true;
    }
}
