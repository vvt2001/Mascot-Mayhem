using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Net.NetworkInformation;
using Game.Sim;

namespace Game.Net;

/// <summary>
/// The table everybody sits at. It keeps the room before a match, and during a match it is the clock: it collects the orders of all players and hands out
/// one packet for every tick, the same for everybody. Each computer works out the match by itself, so only orders travel, however big the battle is.
/// The host's own player is one of the guests. Pump and Advance are called many times a second by one thread.
/// </summary>
public sealed class LanHost : IDisposable
{
    /// <summary>The first free one of these is taken, for connections and for the question "is there a game?".</summary>
    public const int FirstPort = 47700, Ports = 5;
    /// <summary>Players may be so many ticks behind the clock before it slows down, and before it stands still.</summary>
    public const int Easy = 14, MostAhead = 40;
    public const int PausesEach = 3;
    private const double TickTime = 1.0 / Sim.Sim.TicksPerSecond;
    /// <summary>Milliseconds: how long the match waits for somebody, and how long nothing at all may come from a computer.</summary>
    public int Patience = 45_000, Silence = 20_000;
    private const int MostGuests = 16, BackLog = 400;

    private sealed class Guest
    {
        public required Link Link;
        public string Name = "";
        public bool Known;
        /// <summary>Place in the room and in the match, or -1.</summary>
        public int Seat = -1, Player = -1;
        /// <summary>Ticks this player has behind it; -1 while the match is being set up there.</summary>
        public int Done = -1;
        public long Heard;
        public int Pauses, Ping;
        public readonly Queue<Command> Orders = [];
    }

    private readonly string _version, _rules;
    private readonly Func<long> _clock;
    private readonly List<Guest> _guests = [];
    private readonly Guest _own;
    private readonly TcpListener? _door;
    private readonly Beacon? _beacon;
    private readonly Random _dice = new();
    /// <summary>The end of the pipe for the host's own player.</summary>
    public Link Own { get; }
    public Room Room { get; private set; }
    /// <summary>0 when nobody can come in from outside.</summary>
    public int Port { get; }
    /// <summary>For the log.</summary>
    public Action<string> Log = _ => { };

    public LanHost(string version, string rules, Room room, bool open = true, Func<long>? clock = null)
    {
        (_version, _rules, Room) = (version, rules, room);
        _clock = clock ?? (() => Environment.TickCount64);
        (Pipe here, Pipe there) = Pipe.Pair();
        Own = there;
        _guests.Add(_own = new Guest { Link = here, Heard = _clock() });
        if (!open) return;
        for (int p = FirstPort; p < FirstPort + Ports; p++)
        {
            var door = new TcpListener(IPAddress.Any, p) { ExclusiveAddressUse = true };
            try { door.Start(MostGuests); _beacon = new Beacon(p); (_door, Port) = (door, p); return; }
            catch (SocketException) { door.Stop(); }
        }
        throw new InvalidOperationException($"The ports {FirstPort} to {FirstPort + Ports - 1} are all in use");
    }

    /// <summary>Another way in, for tests.</summary>
    public void Admit(Link link) => _guests.Add(new Guest { Link = link, Heard = _clock() });

    public void Dispose()
    {
        foreach (Guest g in _guests) { g.Link.Send(Wire.Pack(Msg.Bye)); g.Link.Close(); }
        foreach (Guest g in _guests) (g.Link as TcpLink)?.Flush(100);
        _guests.Clear();
        _door?.Stop();
        _beacon?.Dispose();
    }

    // ---- Messages ----

    private long _pinged;

    public void Pump()
    {
        while (_door?.Pending() == true)
        {
            Socket s = _door.AcceptSocket();
            if (_guests.Count >= MostGuests) s.Dispose(); else Admit(new TcpLink(s));
        }
        long now = _clock();
        foreach (Guest g in _guests.ToArray())
        {
            for (int i = 0; i < 500 && g.Link.TryTake(out byte[] m); i++)
            {
                g.Heard = now;
                if (!Wire.Open(m, (type, r) => Hear(g, type, r))) { Log($"{Called(g)} sent something that makes no sense"); Drop(g, "The host received unreadable data from you"); break; }
                if (!_guests.Contains(g)) break;
            }
            if (!_guests.Contains(g) || g == _own) continue;
            if (!g.Link.Open) Drop(g);
            else if (now - g.Heard > Silence) { Log($"Nothing from {Called(g)} for {Silence / 1000} s"); Drop(g, "Connection to the host timed out"); }
        }
        if (now - _pinged >= 1000)
        {
            _pinged = now;
            foreach (Guest g in _guests) g.Link.Send(Wire.Pack(Msg.Ping, w => w.Write(now)));
            bool news = false;
            foreach (Guest g in _guests) if (g.Seat >= 0 && Room.Seats[g.Seat] is var s && Math.Abs(s.Ping - g.Ping) > 2) { Room.Seats[g.Seat] = s with { Ping = g.Ping }; news = true; }
            if (news && !_running) Tell();
        }
        _beacon?.Answer(_version, _rules, Room);
    }

    private static string Called(Guest g) => g.Name == "" ? "Somebody" : g.Name;

    private void Hear(Guest g, Msg type, System.IO.BinaryReader r)
    {
        if (!g.Known && type is not (Msg.Hello or Msg.Bye or Msg.Pong)) throw new System.IO.InvalidDataException("No greeting");
        switch (type)
        {
            case Msg.Hello:
                if (g.Known) return;
                int protocol = r.ReadInt32();
                string version = r.ReadString(), rules = protocol == Wire.Protocol ? r.ReadString() : "", name = protocol == Wire.Protocol ? Wire.Clean(r.ReadString(), Wire.NameLength).Trim() : "";
                if (protocol != Wire.Protocol || rules != _rules) { Drop(g, $"Version mismatch: the host plays {_version}, you have {Wire.Clean(version, 12)}. Both need the same copy of the game"); return; }
                int seat = Array.FindIndex(Room.Seats, s => s.Kind == SeatKind.Open);
                if (_running) { Drop(g, "The match has already started"); return; }
                if (seat < 0) { Drop(g, "The lobby is full"); return; }
                (g.Known, g.Name, g.Seat) = (true, Free(name == "" ? Wire.NoName : name), seat);
                Room.Seats[seat] = new Seat(SeatKind.Person, g.Name, Team: Room.NextTeam, Ready: g == _own);
                g.Link.Send(Wire.Pack(Msg.Welcome));
                if (g != _own) { Log($"{g.Name} came in"); Say("", $"{g.Name} joined"); }
                Tell();
                break;
            case Msg.Choose:
                (int faction, int team, bool ready) = (r.ReadSByte(), r.ReadByte(), r.ReadBoolean());
                if (g.Seat < 0 || _running) return;
                Room.Seats[g.Seat] = Room.Seats[g.Seat] with { Faction = faction is >= 0 and < 3 ? faction : -1, Team = team == 1 ? 1 : 0, Ready = ready || g == _own };
                Tell();
                break;
            case Msg.Orders:
                List<Command> orders = Wire.Orders(r, Wire.MostOrders);
                if (_running && g.Player >= 0)
                    foreach (Command c in orders) if (g.Orders.Count < BackLog && c.Type != CommandType.Leave) { c.Player = g.Player; g.Orders.Enqueue(c); }   // whose orders they are is known here, whatever the message says
                break;
            case Msg.Done:
                (int tick, ulong hash) = (r.ReadInt32(), r.ReadUInt64());
                if (!_running || g.Player < 0 || tick > _tick) return;
                g.Done = Math.Max(g.Done, tick);
                if (hash != 0) Compare(g, tick, hash);
                break;
            case Msg.Say:
                if (Wire.Clean(r.ReadString(), Wire.TextLength).Trim() is { Length: > 0 } text) Say(g.Name, text);
                break;
            case Msg.Pause:
                bool on = r.ReadBoolean();
                if (!_running || g.Player < 0) return;
                if (!on && _pausedBy != "") { _pausedBy = ""; Say("", $"{g.Name} resumed the match"); }
                else if (on && _pausedBy == "" && g.Pauses < PausesEach) { g.Pauses++; _pausedBy = g.Name; Say("", $"{g.Name} paused the match ({g.Pauses} of {PausesEach} pauses)"); }
                break;
            case Msg.Pong:
                g.Ping = (int)Math.Clamp(_clock() - r.ReadInt64(), 0, 9999);
                break;
            case Msg.Bye:
                g.Link.Close();
                Drop(g);
                break;
            default: throw new System.IO.InvalidDataException("Only the host says that");
        }
    }

    /// <summary>Two players with one name would be hard to tell apart.</summary>
    private string Free(string name)
    {
        string free = name;
        for (int i = 2; _guests.Exists(g => g.Known && string.Equals(g.Name, free, StringComparison.OrdinalIgnoreCase)); i++) free = $"{name[..Math.Min(name.Length, Wire.NameLength - 2)]} {i}";
        return free;
    }

    private void Drop(Guest g, string why = "")
    {
        if (!_guests.Remove(g)) return;
        if (why != "") g.Link.Send(Wire.Pack(Msg.Refused, w => w.Write(why)));
        g.Link.Close();
        if (!g.Known) return;
        Log($"{g.Name} is gone");
        if (g.Seat >= 0) Clear(g.Seat);
        if (_running && g.Player >= 0) _left.Add(g.Player);
        Say("", $"{g.Name} left the game");
        Tell();
    }

    private void Everybody(byte[] message) { foreach (Guest g in _guests) if (g.Known) g.Link.Send(message); }
    private void Say(string who, string text) => Everybody(Wire.Pack(Msg.Said, w => { w.Write(who); w.Write(text); }));

    /// <summary>The room as it is now, and to each where he sits.</summary>
    private void Tell()
    {
        foreach (Guest g in _guests) if (g.Known) g.Link.Send(Wire.Pack(Msg.Room, w => { w.Write((sbyte)g.Seat); Wire.Json(w, Room); }));
    }

    // ---- What the host decides ----

    /// <summary>Another map, other rules. Everybody has to agree again. False if there would not be a seat for everybody.</summary>
    public bool Change(MapKind map, bool pets, bool teams)
    {
        if (_running || Room.Persons > MapData.PlayersOn(map)) return false;
        Seat[] before = Room.Seats;
        Room = Room with { Map = map, Pets = pets, Teams = teams, Seats = Room.Chairs(before, map) };
        foreach (Guest g in _guests) if (g.Seat >= 0) g.Seat = Array.FindIndex(Room.Seats, s => s.Kind == SeatKind.Person && s.Name == g.Name);
        Again();
        Tell();
        return true;
    }

    /// <summary>A computer player on the next free seat, in the team that has fewer players and as strong as the one before it.</summary>
    public void Add()
    {
        int seat = Array.FindIndex(Room.Seats, s => s.Kind == SeatKind.Open);
        if (seat >= 0) Set(seat, SeatKind.Computer, -1, Room.NextTeam, Room.Seats.LastOrDefault(s => s.Kind == SeatKind.Computer)?.Level ?? (int)AiLevel.Normal);
    }

    /// <summary>Everybody behind this seat moves up, so that the free ones are at the end.</summary>
    private void Clear(int seat)
    {
        Room = Room with { Seats = [.. Room.Seats.Where((_, i) => i != seat), new Seat(SeatKind.Open)] };
        foreach (Guest g in _guests) if (g.Seat > seat) g.Seat--;
    }

    /// <summary>What is on a seat without a person: nobody, a computer player, or nothing at all. From a seat with a person it only sends that person away.</summary>
    public void Set(int seat, SeatKind kind, int faction = -1, int team = 0, int level = (int)AiLevel.Normal)
    {
        if (_running || kind == SeatKind.Person || (uint)seat >= Room.Seats.Length) return;
        if (_guests.Find(g => g.Seat == seat) is { } g) { if (g != _own) Drop(g, "The host removed you from the lobby"); return; }
        if (kind == SeatKind.Open) Clear(seat);
        else Room.Seats[seat] = new Seat(kind, kind == SeatKind.Computer ? "Computer" : "", faction, team, kind == SeatKind.Computer, level);
        Tell();
    }

    private void Again() { for (int i = 0; i < Room.Seats.Length; i++) if (Room.Seats[i].Kind == SeatKind.Person) Room.Seats[i] = Room.Seats[i] with { Ready = i == _own.Seat }; }

    // ---- The match ----

    private bool _running;
    private int _tick;
    private double _time;
    private string _pausedBy = "";
    private Hold _hold = Hold.None;
    private long _held, _told;
    /// <summary>Players who have gone since the last tick.</summary>
    private readonly List<int> _left = [];
    /// <summary>What the first player who got there says about a tick.</summary>
    private readonly SortedDictionary<int, ulong> _hashes = [];
    private readonly List<Command> _turn = [];
    public bool Running => _running;
    /// <summary>The next tick to hand out.</summary>
    public int Tick => _tick;

    /// <summary>"" if the match begins, otherwise why not.</summary>
    public string Begin(ulong seed)
    {
        if (_running) return "The match has already started";
        if (Room.Trouble is { Length: > 0 } why) return why;
        int[] seats = [.. Enumerable.Range(0, Room.Seats.Length).Where(i => Room.Seats[i].Taken)];
        Seat[] who = [.. seats.Select(i => Room.Seats[i])];
        int[]? teams = Room.Teams && Room.Seats.Length > 2 ? [.. who.Select(s => s.Team)] : null;
        var start = new MatchStart(Room.Map, seed, [.. who.Select(s => s.Faction < 0 ? _dice.Next(3) : s.Faction)], teams, [.. who.Select(s => s.Kind == SeatKind.Computer ? s.Level : -1)], Room.Pets);
        string[] names = [.. who.Select((s, p) => s.Kind == SeatKind.Computer ? "" : s.Name)];
        (_running, _tick, _time, _pausedBy, _hold, _held) = (true, 0, 0, "", Hold.None, _clock());
        _hashes.Clear();
        _left.Clear();
        Room = Room with { Playing = true };
        foreach (Guest g in _guests)
        {
            (g.Player, g.Done, g.Pauses) = (Array.IndexOf(seats, g.Seat), -1, 0);
            g.Orders.Clear();
            if (g.Known) g.Link.Send(Wire.Pack(Msg.Start, w => { w.Write((sbyte)g.Player); Wire.Json(w, start); Wire.Json(w, names); }));
        }
        Again();
        Log($"A match begins: {start.Map}, {who.Count(s => s.Kind == SeatKind.Person)} people, {who.Count(s => s.Kind == SeatKind.Computer)} computer players");
        return "";
    }

    /// <summary>The match is decided, or given up by everybody. Back to the room.</summary>
    public void Finish()
    {
        if (!_running) return;
        _running = false;
        Room = Room with { Playing = false };
        foreach (Guest g in _guests) g.Player = -1;
        Tell();
    }

    /// <summary>Lets time go by. The match never runs away from anybody: it goes slower when one computer cannot keep up, and waits when a player does not answer.</summary>
    public void Advance(double seconds)
    {
        if (!_running) return;
        long now = _clock();
        Guest[] all = [.. _guests.Where(g => g.Player >= 0)];
        int behind = all.Length == 0 ? 0 : _tick - all.Min(g => g.Done);
        Guest[] slow = [.. all.Where(g => g.Done < 0 || _tick - g.Done > MostAhead)];
        // Whoever has gone is dealt with in a tick, so a pause ends when the one who asked for it is not there any more.
        if (_pausedBy != "" && !all.Any(g => g.Name == _pausedBy)) _pausedBy = "";
        Hold hold = slow.Length > 0 ? new Hold(slow.Any(g => g.Done < 0) ? HoldKind.Loading : HoldKind.Waiting, string.Join(", ", slow.Select(g => g.Name)), (int)Math.Max(0, (Patience - (now - _held) + 999) / 1000))
            : _pausedBy != "" ? new Hold(HoldKind.Paused, _pausedBy) : Hold.None;
        if (hold.Kind != _hold.Kind) { _held = now; if (slow.Length > 0) hold = hold with { Seconds = Patience / 1000 }; }
        if (hold.Kind != _hold.Kind || hold.Who != _hold.Who || hold.Kind != HoldKind.None && now - _told >= 1000)
        {
            _told = now;
            _hold = hold;
            Everybody(Wire.Pack(Msg.Hold, w => { w.Write((byte)hold.Kind); w.Write(hold.Who); w.Write(hold.Seconds); }));
        }
        if (slow.Length > 0 && now - _held > Patience)
        {
            foreach (Guest g in slow) if (g != _own) { Log($"{g.Name} was too slow at tick {_tick}: {g.Done}"); Drop(g, "Your computer could not keep up with the match"); }
            _held = now;
            return;
        }
        if (hold.Kind != HoldKind.None) return;
        double pace = behind <= Easy ? 1 : Math.Max(0.2, (MostAhead - behind) / (double)(MostAhead - Easy));
        _time += Math.Min(seconds, 0.2) * pace;
        for (; _time >= TickTime; _time -= TickTime) Issue();
    }

    private void Issue()
    {
        _turn.Clear();
        foreach (int p in _left) _turn.Add(new Command { Player = p, Type = CommandType.Leave });
        _left.Clear();
        foreach (Guest g in _guests) for (int i = 0; i < Wire.MostOrders && g.Orders.TryDequeue(out Command? c); i++) _turn.Add(c);
        byte[] turn = Wire.Pack(Msg.Turn, w => { w.Write(_tick); Wire.Write(w, _turn); });
        foreach (Guest g in _guests) if (g.Player >= 0) g.Link.Send(turn);
        _tick++;
    }

    /// <summary>All computers must have come to the same result. If not, going on would only show everybody another match.</summary>
    private void Compare(Guest g, int tick, ulong hash)
    {
        if (!_hashes.TryGetValue(tick, out ulong known)) { _hashes[tick] = hash; while (_hashes.Count > 40) _hashes.Remove(_hashes.First().Key); return; }
        if (known == hash) return;
        Log($"OUT OF SYNC at tick {tick}: {g.Name} has {hash:x16}, somebody else {known:x16}");
        Everybody(Wire.Pack(Msg.Apart, w => w.Write(tick)));
        Finish();
    }

    /// <summary>Addresses under which others in the network can reach this computer, the most likely first, and the network each belongs to: the one at home, or a private one over the
    /// internet such as Tailscale or Radmin VPN. The networks between this computer and its own virtual ones are left out.</summary>
    public static (string Address, string Network)[] Addresses()
    {
        try
        {
            string[] own = ["Hyper-V", "VirtualBox", "VMware"];
            return [.. NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback && !own.Any(o => n.Description.Contains(o, StringComparison.OrdinalIgnoreCase)))
                .Select(n => (Of: n, Is: n.GetIPProperties()))
                .OrderBy(n => n.Of.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211 && n.Is.GatewayAddresses.Any(a => a.Address.AddressFamily == AddressFamily.InterNetwork) ? 0 : 1)
                .SelectMany(n => n.Is.UnicastAddresses.Select(a => (a.Address, n.Of.Name)))
                .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork && !a.Address.ToString().StartsWith("169.254.")).Select(a => (a.Address.ToString(), a.Name)).DistinctBy(a => a.Item1)];
        }
        catch (NetworkInformationException) { return []; }
    }
}
