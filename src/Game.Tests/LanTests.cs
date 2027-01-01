using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Game.Net;
using Game.Sim;
using Xunit;
using S = Game.Sim.Sim;

/// <summary>Several players over real connections on this computer, each with a simulation of its own. They must never see different matches.</summary>
public class LanTests
{
    private static readonly GameData Data = GameData.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "game.json")));
    private const string Version = "test", Rules = "0123456789ABCDEF";

    /// <summary>What the game itself does with a client: sets up the match, works out the ticks that are there, sends orders and reports.</summary>
    private sealed class Seated(LanClient lan, int seed)
    {
        public readonly LanClient Lan = lan;
        public readonly Dictionary<int, ulong> Hashes = [];
        public readonly List<string> Said = [];
        public Match? Match;
        /// <summary>Ticks at most in one step. 0: its computer hangs.</summary>
        public int Speed = 100;
        private readonly Random _dice = new(seed);
        private readonly List<Command> _orders = [];

        public void Step(double seconds)
        {
            if (Speed == 0) return;
            Lan.Pump();
            Lan.Advance(seconds);
            while (Lan.Heard.TryDequeue(out var h)) Said.Add($"{h.Who}: {h.Text}");
            if (Lan.Start != null) { MatchStart start = Lan.Took(); Match = new Match(Data, start); Hashes.Clear(); }
            for (int i = 0; i < Speed && Match != null && Match.Sim.Winner == -1 && Lan.Turns.TryDequeue(out Turn? t); i++)
            {
                Assert.Equal(Match.Sim.Tick, t.Tick);
                Match.Tick(t.Orders);
                int now = Match.Sim.Tick;
                if (now % 4 == 0) Hashes[now] = Match.Sim.Hash();
                if (now % 4 == 0) Lan.Done(now, now % 24 == 0 ? Hashes[now] : 0);
            }
            if (Match == null || Match.Sim.Winner != -1) return;
            _orders.Clear();
            Senseless(Match.Sim, Lan.Player, _dice, _orders);
            Lan.Order(_orders);
        }
    }

    /// <summary>Orders to the own units: most of them possible, some not at all. Unlike the monkey of the storm it only gives orders and no presents.</summary>
    private static void Senseless(S s, int p, Random dice, List<Command> to)
    {
        if (dice.Next(3) != 0) return;
        Entity[] own = [.. s.Entities.Where(e => e.Alive && e.Owner == p)];
        if (own.Length == 0) return;
        Entity one = own[dice.Next(own.Length)];
        EntityDef[] basics = [.. s.FactionOf(p).Basic.Select(i => s.Data.Entities[i])];
        EntityDef what = basics[dice.Next(basics.Length)];
        FixVec2 at = one.Pos + new FixVec2(Fix.FromInt(dice.Next(-20, 21)), Fix.FromInt(dice.Next(-20, 21)));
        CommandType type = dice.Next(4) switch { 0 => CommandType.Build, 1 => CommandType.Train, _ => (CommandType)dice.Next((int)CommandType.CallPet + 1) };
        if (type == CommandType.Resign) type = CommandType.AttackMove;
        to.Add(new Command
        {
            Player = dice.Next(8), Type = type, Units = [.. own.Where(e => e.Def == one.Def).Take(dice.Next(1, 9)).Select(e => e.Id)], Pos = at, To = new FixVec2(at.Y, at.X), Target = s.Entities[dice.Next(s.SlotCount)].Id,
            Def = type == CommandType.Build ? what.Index : type == CommandType.Train && one.Def.Trains.Length > 0 ? one.Def.Trains[dice.Next(one.Def.Trains.Length)] : dice.Next(-1, s.Data.Entities.Length),
            CellX = (int)(at.X.Raw >> 16), CellY = (int)(at.Y.Raw >> 16), Queued = dice.Next(3) == 0, Off = dice.Next(3) == 0,
        });
    }

    /// <summary>A host with its own player and guests who came in through the door.</summary>
    private sealed class Table : IDisposable
    {
        public readonly LanHost Host;
        public readonly List<Seated> All = [];
        public long Now = 1000;
        public readonly List<string> Log = [];

        public Table(MapKind map, int guests, bool teams = false, bool pets = true)
        {
            Host = new LanHost(Version, Rules, Room.New("A's game", map, pets, teams), true, () => Now) { Log = l => Log.Add(l) };
            All.Add(new Seated(new LanClient(Host.Own, Version, Rules, "A", () => Now), 1));
            for (int i = 0; i < guests; i++) Join($"{(char)('B' + i)}");
        }

        public Seated Join(string name, string rules = Rules)
        {
            Link link = LanClient.Connect($"127.0.0.1:{Host.Port}", 3000, CancellationToken.None).Result;
            var s = new Seated(new LanClient(link, Version, rules, name, () => Now), 100 + All.Count);
            All.Add(s);
            Until(() => s.Lan.Room != null || !s.Lan.Open);
            return s;
        }

        public void Step(double seconds = 1.0 / 24, bool time = true)
        {
            Host.Pump();
            if (time) { Now += (long)(seconds * 1000); Host.Advance(seconds); }
            foreach (Seated s in All) s.Step(seconds);
        }

        /// <summary>The network needs real time, however short.</summary>
        public void Until(Func<bool> done, double seconds = 0, int milliseconds = 8000)
        {
            for (long end = Environment.TickCount64 + milliseconds; !done();)
            {
                Assert.True(Environment.TickCount64 < end, $"It never happened. {string.Join("; ", Log)}; {string.Join("; ", All.Select(s => $"{s.Lan.Trouble} {s.Match?.Sim.Tick} {s.Lan.Hold}"))}");
                Step(seconds, seconds > 0);
                Thread.Sleep(0);   // a real nap would take 15 ms
            }
        }

        public void Ready() { foreach (Seated s in All.Skip(1)) s.Lan.Choose(-1, 0, true); Until(() => Host.Room.Seats.All(s => s.Kind != SeatKind.Person || s.Ready)); }
        public void Begin(ulong seed = 7) { Assert.Equal("", Host.Begin(seed)); Until(() => All.All(s => s.Match != null && s.Lan.Start == null)); }

        /// <summary>Until everybody has seen this tick, as fast as it goes.</summary>
        public void Play(int to) => Until(() => All.Where(s => s.Lan.Open || s.Lan.Alone).All(s => s.Match!.Sim.Tick >= to || s.Match.Sim.Winner != -1), 1.0 / 24, 60_000);

        /// <summary>At every tick that two of them have worked out they have the same state. Returns how many were compared.</summary>
        public int Same()
        {
            int n = 0;
            foreach (Seated s in All.Skip(1)) foreach ((int tick, ulong hash) in s.Hashes) if (All[0].Hashes.TryGetValue(tick, out ulong known)) { Assert.True(known == hash, $"tick {tick}"); n++; }
            return n;
        }

        public void Dispose() { foreach (Seated s in All) s.Lan.Dispose(); Host.Dispose(); }
    }

    [Fact]
    public void Orders_arrive_as_they_were_sent()
    {
        var dice = new Random(3);
        var sent = Enumerable.Range(0, 30).Select(i => new Command
        {
            Player = i % 8, Type = (CommandType)(i % 25), Units = [.. Enumerable.Range(0, i * 13).Select(_ => dice.Next(-5, 1 << 24))], Pos = new FixVec2(Fix.FromMilli(dice.Next(-9000, 250000)), Fix.FromMilli(dice.Next(250000))),
            Target = dice.Next(), Def = dice.Next(-1, 200), CellX = dice.Next(-20, 300), CellY = dice.Next(-20, 300), Queued = i % 2 == 0, Off = i % 3 == 0,
            To = i % 25 == (int)CommandType.Patrol ? S.CellCenter(40 + i, 90) : default,   // only patrols have one
        }).ToArray();
        Assert.Contains(sent, c => c.Type == CommandType.Patrol);
        List<Command> came = [];
        Assert.True(Wire.Open(Wire.Pack(Msg.Orders, w => Wire.Write(w, sent)), (type, r) => { Assert.Equal(Msg.Orders, type); came = Wire.Orders(r, 40); }));
        Assert.Equal(sent.Select(Text), came.Select(Text));

        static string Text(Command c) => $"{c.Player} {c.Type} {string.Join(',', c.Units)} {c.Pos.X.Raw} {c.Pos.Y.Raw} {c.To.X.Raw} {c.To.Y.Raw} {c.Target} {c.Def} {c.CellX} {c.CellY} {c.Queued} {c.Off}";
    }

    [Fact]
    public void Damaged_messages_are_refused_and_do_no_harm()
    {
        var dice = new Random(5);
        byte[] good = Wire.Pack(Msg.Orders, w => Wire.Write(w, [new Command { Type = CommandType.Move, Units = [1, 2, 3], Pos = S.CellCenter(5, 5) }]));
        for (int i = 0; i < 3000; i++)
        {
            byte[] bad = i % 2 == 0 ? [.. good] : new byte[dice.Next(0, 200)];
            if (i % 2 == 0) for (int k = 0; k < 3; k++) bad[dice.Next(1, bad.Length)] = (byte)dice.Next(256); else dice.NextBytes(bad);
            Wire.Open(bad, (_, r) => Assert.InRange(Wire.Orders(r, 40).Count, 0, 40));   // throws nothing but what Open catches
        }
        // The same through the door: whoever talks nonsense is shown out, and the others do not notice.
        using var t = new Table(MapKind.Quartet, 1);
        for (int i = 0; i < 40; i++)
        {
            Link link = LanClient.Connect($"127.0.0.1:{t.Host.Port}", 3000, CancellationToken.None).Result;
            if (i % 2 == 0) link.Send(Wire.Pack(Msg.Hello, w => { w.Write(Wire.Protocol); w.Write(Version); w.Write(Rules); w.Write("X"); }));
            byte[] bad = new byte[dice.Next(1, 300)];
            dice.NextBytes(bad);
            if (i % 4 == 0) bad[0] = (byte)Msg.Orders;
            link.Send(bad);
            for (int k = 0; k < 5; k++) t.Step(0.01);
            ((TcpLink)link).Cut();
        }
        using (var raw = new TcpClient("127.0.0.1", t.Host.Port)) { raw.GetStream().Write([255, 255, 255, 127, 1, 2, 3]); for (int k = 0; k < 20; k++) { t.Step(0.01); Thread.Sleep(1); } }
        t.Until(() => t.Host.Room.Persons == 2, 0.01);
        Assert.True(t.All[1].Lan.Open);
    }

    [Fact]
    public void Orders_that_make_no_sense_never_stop_the_rules()
    {
        var dice = new Random(11);
        var match = new Match(Data, new MatchStart(MapKind.Duet, 5, [0, 1], null, [2, 2], true));
        var orders = new List<Command>();
        for (int t = 0; t < 2500; t++)
        {
            orders.Clear();
            for (int i = 0; i < 6; i++)
                orders.Add(new Command
                {
                    Player = i % 2, Type = (CommandType)dice.Next((int)CommandType.CallPet + 1) is var type && type == CommandType.Resign ? CommandType.Cast : type,
                    Units = [.. Enumerable.Range(0, dice.Next(0, 12)).Select(_ => dice.Next(4) == 0 ? dice.Next(int.MinValue, int.MaxValue) : match.Sim.Entities[dice.Next(match.Sim.SlotCount)].Id)],
                    Def = dice.Next(3) == 0 ? dice.Next(-1, 10_001) : dice.Next(-1, 160), Target = dice.Next(3) == 0 ? dice.Next(int.MinValue, int.MaxValue) : match.Sim.Entities[dice.Next(match.Sim.SlotCount)].Id,
                    CellX = dice.Next(-1000, 1001), CellY = dice.Next(-1000, 1001), Pos = new FixVec2(Fix.FromInt(dice.Next(-1000, 1001)), Fix.FromInt(dice.Next(-1000, 1001))), Queued = dice.Next(2) == 0, Off = dice.Next(2) == 0,
                });
            match.Tick(orders);
        }
        Assert.Equal(2500, match.Sim.Tick);
    }

    [Theory]
    [InlineData(MapKind.Duet, 1, false, 3000)]
    [InlineData(MapKind.Quartet, 2, true, 2500)]
    [InlineData(MapKind.GrandLive, 4, false, 1500)]
    public void Everybody_sees_the_same_match(MapKind map, int guests, bool teams, int ticks)
    {
        using var t = new Table(map, guests, teams);
        for (int i = guests + 1; i < t.Host.Room.Seats.Length; i++) t.Host.Set(i, SeatKind.Computer, -1, i % 2, (int)AiLevel.Hard);
        if (teams) t.All[1].Lan.Choose(1, 1, false);
        t.Until(() => !teams || t.Host.Room.Seats[1].Team == 1);
        foreach (Seated s in t.All.Skip(1)) s.Lan.Choose(-1, teams ? 1 : 0, true);
        t.Until(() => t.Host.Room.Trouble == "");
        t.Begin();
        t.Play(ticks);
        Assert.True(t.Same() >= guests * (ticks / 4 - 20));
        Assert.All(t.All, s => Assert.Equal(-1, s.Lan.Apart));
        // Everybody's orders were heard, and only as his own.
        for (int p = 0; p <= guests; p++) Assert.True(t.All[p].Match!.Sim.Players[t.All[p].Lan.Player].Done.Built > 0 || t.All[p].Match!.Log.Count > 100);
        // The record of any of them is a replay for all.
        Match one = t.All[^1].Match!;
        var film = new Match(Data, one.Start, one.Log);
        while (film.Sim.Tick < one.Sim.Tick) film.Tick([]);
        Assert.Equal(one.Sim.Hash(), film.Sim.Hash());
    }

    [Fact]
    public void The_match_waits_for_a_slow_computer_and_goes_on_with_it()
    {
        using var t = new Table(MapKind.Duet, 1);
        t.Ready();
        t.Begin();
        t.Play(200);
        t.All[1].Speed = 0;
        t.Until(() => t.All[0].Lan.Hold.Kind == HoldKind.Waiting, 1.0 / 24);
        Assert.Equal("B", t.All[0].Lan.Hold.Who);
        int stands = t.Host.Tick;
        for (int i = 0; i < 100; i++) t.Step();
        Assert.Equal(stands, t.Host.Tick);
        Assert.InRange(stands, t.All[1].Match!.Sim.Tick, t.All[1].Match!.Sim.Tick + LanHost.MostAhead + 5);
        t.All[1].Speed = 100;
        t.Play(stands + 200);
        Assert.Equal(HoldKind.None, t.All[0].Lan.Hold.Kind);
        t.Same();
    }

    [Fact]
    public void Nobody_waits_for_ever()
    {
        using var t = new Table(MapKind.Duet, 1);
        t.Host.Silence = int.MaxValue;
        t.Ready();
        t.Begin();
        t.Play(100);
        t.All[1].Speed = 0;
        t.Until(() => t.All[0].Match!.Sim.Winner != -1, 0.1, 20_000);
        Assert.Equal(t.All[0].Lan.Player, t.All[0].Match!.Sim.Winner);
        Assert.Contains(t.All[0].Said, s => s.Contains("B left"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void In_a_duel_the_one_who_stays_wins(bool politely)
    {
        using var t = new Table(MapKind.Duet, 1);
        t.Ready();
        t.Begin();
        t.Play(300);
        Seated gone = t.All[1];
        t.All.RemoveAt(1);
        if (politely) gone.Lan.Dispose(); else gone.Speed = 0;
        if (!politely) { t.Host.Silence = 3000; }
        t.Until(() => t.All[0].Match!.Sim.Winner != -1, 1.0 / 24, 30_000);
        Assert.Equal(0, t.All[0].Match!.Sim.Winner);
        gone.Lan.Dispose();
    }

    [Fact]
    public void A_computer_player_takes_over_from_somebody_who_leaves_a_bigger_match()
    {
        using var t = new Table(MapKind.Quartet, 2);
        t.Ready();
        t.Begin();
        t.Play(400);
        Seated gone = t.All[1];
        int p = gone.Lan.Player, had = gone.Match!.Sim.Entities.Count(e => e.Alive && e.Owner == p);   // what is left after senseless orders is not the same every time
        t.All.RemoveAt(1);
        gone.Lan.Dispose();
        t.Play(3000);
        Assert.All(t.All, s => { Assert.NotNull(s.Match!.Computers[p]); Assert.Equal(-1, s.Match.Sim.Winner); Assert.False(s.Match.Sim.Players[p].Defeated); });
        Assert.True(t.All[0].Match!.Sim.Entities.Count(e => e.Alive && e.Owner == p) is var has && has > had, $"it goes on building ({had}, {has})");
        Assert.True(t.Same() > 600);
        Match one = t.All[0].Match!;
        var film = new Match(Data, one.Start, one.Log);
        while (film.Sim.Tick < one.Sim.Tick) film.Tick([]);
        Assert.Equal(one.Sim.Hash(), film.Sim.Hash());
    }

    [Fact]
    public void Without_the_host_the_others_go_on_alone()
    {
        using var t = new Table(MapKind.Quartet, 1);
        t.Host.Set(2, SeatKind.Computer);
        t.Ready();
        t.Begin();
        t.Play(400);
        t.Host.Dispose();
        Seated left = t.All[1];
        int tick = left.Match!.Sim.Tick, host = t.All[0].Lan.Player;
        for (int i = 0; i < 3000 && left.Match.Sim.Tick < tick + 600; i++) { left.Step(1.0 / 24); if (i < 50) Thread.Sleep(2); }
        Assert.True(left.Lan.Alone && left.Match.Sim.Tick >= tick + 600);
        Assert.NotNull(left.Match.Computers[host]);
        Assert.Null(left.Match.Computers[left.Lan.Player]);
        Assert.NotEqual("", left.Lan.Trouble);
        left.Lan.Pause(true);
        tick = left.Match.Sim.Tick;
        for (int i = 0; i < 100; i++) left.Step(1.0 / 24);
        Assert.InRange(left.Match.Sim.Tick, tick, tick + 2);
    }

    [Fact]
    public void Computers_that_do_not_agree_are_found_out()
    {
        using var t = new Table(MapKind.Duet, 1);
        t.Ready();
        t.Begin();
        t.Play(200);
        t.All[1].Match!.Sim.Players[0].Minerals += 1;
        t.Until(() => t.All.All(s => s.Lan.Apart > 0), 1.0 / 24);
        Assert.InRange(t.All[0].Lan.Apart, 200, 300);
        Assert.False(t.Host.Running);
        Assert.Contains(t.Log, l => l.Contains("OUT OF SYNC"));
    }

    [Fact]
    public void A_pause_holds_everybody_and_there_are_only_so_many()
    {
        using var t = new Table(MapKind.Duet, 1);
        t.Ready();
        t.Begin();
        t.Play(100);
        for (int i = 1; i <= LanHost.PausesEach; i++)
        {
            t.All[1].Lan.Pause(true);
            t.Until(() => t.All.All(s => s.Lan.Hold is { Kind: HoldKind.Paused, Who: "B" }), 1.0 / 24);
            int tick = t.Host.Tick;
            for (int k = 0; k < 50; k++) t.Step();
            Assert.Equal(tick, t.Host.Tick);
            t.All[0].Lan.Pause(false);   // anybody may go on
            t.Until(() => t.All.All(s => s.Lan.Hold.Kind == HoldKind.None), 1.0 / 24);
        }
        t.All[1].Lan.Pause(true);
        int now = t.Host.Tick;
        t.Play(now + 50);
        t.Same();
    }

    [Fact]
    public void The_room_has_seats_for_people_and_computers()
    {
        using var t = new Table(MapKind.Quartet, 2);
        LanHost h = t.Host;
        Assert.Equal(["A", "B", "C"], h.Room.Seats.Take(3).Select(s => s.Name));
        Assert.Equal([0, 1, 2], t.All.Select(s => s.Lan.You));
        Assert.Contains("not ready", h.Begin(1));
        h.Set(3, SeatKind.Closed);
        t.Until(() => t.All[2].Lan.Room!.Seats[3].Kind == SeatKind.Closed);
        Assert.Contains("lobby is full", t.Join("D").Lan.Trouble);
        t.All.RemoveAt(3);
        h.Set(3, SeatKind.Computer, 2, 0, (int)AiLevel.Insane);
        Assert.False(h.Change(MapKind.Duet, true, false));   // no room for three
        Assert.True(h.Change(MapKind.GrandLive, false, true));
        Assert.Equal([0, 1, 0, 0], h.Room.Seats.Take(4).Select(s => s.Team));   // another map, the same teams
        t.Ready();
        Assert.Contains("Both teams", h.Room.Trouble);
        h.Set(3, SeatKind.Computer, 2, 1, (int)AiLevel.Insane);
        t.All[1].Lan.Choose(2, 1, true);
        t.Until(() => h.Room.Trouble == "" && h.Room.Seats[1].Team == 1);
        Assert.True(h.Change(MapKind.GrandLive, true, true));
        Assert.Contains("not ready", h.Room.Trouble);   // the rules are others now
        // Sent away by the host
        h.Set(1, SeatKind.Open);
        t.Until(() => !t.All[1].Lan.Open);
        Assert.Contains("removed you from the lobby", t.All[1].Lan.Trouble);
        t.All.RemoveAt(1);
        t.Ready();
        t.All[1].Lan.Choose(1, 1, true);
        t.Until(() => h.Room.Seats[1].Team == 1);   // moved up
        t.Begin();
        Assert.Contains("already started", t.Join("E").Lan.Trouble);
        t.All.RemoveAt(2);
        Assert.Equal([-1, -1, (int)AiLevel.Insane], t.All[0].Match!.Start.Levels);
        Assert.Equal([0, 1, 1], t.All[0].Match!.Start.Teams!);
        t.Play(50);
        // After the match everybody is back at the same table, and nobody is ready by mistake.
        h.Finish();
        foreach (Seated p in t.All) { p.Lan.Finish(); p.Match = null; }
        t.Until(() => t.All.All(p => p.Lan.Room is { Playing: false }));
        Assert.Contains("not ready", h.Begin(2));
        t.Ready();
        t.Begin(9);
        t.Play(100);
        t.Same();
    }

    [Fact]
    public void Computer_players_come_one_by_one_into_the_smaller_team_and_leave_no_gap_behind()
    {
        using var t = new Table(MapKind.GrandLive, 1, true);
        LanHost h = t.Host;
        string Kinds() => string.Join("", h.Room.Seats.Select(s => s.Kind.ToString()[0]));
        string Teams() => string.Join("", h.Room.Seats.Where(s => s.Taken).Select(s => s.Team));
        Assert.Equal("01", Teams());   // people, too
        for (int i = 0; i < 3; i++) h.Add();
        Assert.Equal(("PPCCCOOO", "01010"), (Kinds(), Teams()));
        Assert.All(h.Room.Seats.Skip(2).Take(3), s => Assert.Equal((-1, (int)AiLevel.Normal), (s.Faction, s.Level)));
        h.Set(4, SeatKind.Computer, 1, 0, (int)AiLevel.Hard);
        h.Add();
        Assert.Equal((int)AiLevel.Hard, h.Room.Seats[5].Level);   // as strong as the one before
        h.Set(2, SeatKind.Open);
        Assert.Equal(("PPCCCOOO", "01101"), (Kinds(), Teams()));
        h.Add();
        Assert.Equal("011010", Teams());

        // A person behind them moves up as well, and what is chosen after that is for the right seat
        Seated c = t.Join("C");
        Assert.Equal(6, c.Lan.You);
        h.Set(1, SeatKind.Open);   // B
        h.Set(2, SeatKind.Open);
        t.Until(() => c.Lan.You == 4 && c.Lan.Room!.Seats[4].Name == "C");
        t.All.RemoveAt(1);
        c.Lan.Choose(2, 0, true);
        t.Until(() => h.Room.Seats[4] is { Name: "C", Faction: 2, Team: 0, Ready: true });
        Assert.Equal("PCCCPOOO", Kinds());

        for (int i = 0; i < 9; i++) h.Add();
        Assert.Equal("PCCCPCCC", Kinds());
        h.Set(0, SeatKind.Open);   // nobody sends himself away
        Assert.Equal("PCCCPCCC", Kinds());

        // Only two fit on the smallest map. Both were in the first team, so the next map deals them anew
        Assert.True(h.Change(MapKind.Duet, true, true));
        Assert.Equal("PP", Kinds());
        h.Add();
        c.Lan.Choose(2, 0, true);
        t.Until(() => h.Room.Seats[1] is { Team: 0, Ready: true });
        Assert.True(h.Change(MapKind.Quartet, true, true));
        Assert.Equal(("PPOO", "01"), (Kinds(), Teams()));
        h.Add();
        t.Ready();
        t.All[1].Lan.Choose(2, 1, true);
        t.Until(() => h.Room.Seats[1].Team == 1);
        t.Begin();
        h.Add();
        h.Set(2, SeatKind.Open);
        Assert.Equal("PPCO", Kinds());   // not while they play
        t.Play(50);
        t.Same();
    }

    [Fact]
    public void Every_address_on_the_screen_of_the_host_leads_to_the_table()
    {
        using var t = new Table(MapKind.GrandLive, 0);
        foreach ((string address, string network) in LanHost.Addresses())
        {
            Assert.NotEqual("", network);
            Link link = LanClient.Connect(address, 4000, CancellationToken.None).Result;   // without a port, as people type it
            var s = new Seated(new LanClient(link, Version, Rules, address, () => t.Now), 5);
            t.All.Add(s);
            t.Until(() => s.Lan.Welcome || !s.Lan.Open);
            Assert.True(s.Lan.Welcome, $"{address}: {s.Lan.Trouble}");
        }
    }

    [Fact]
    public void Another_version_is_refused_with_a_reason()
    {
        using var t = new Table(MapKind.Duet, 0);
        Assert.Contains("Both need the same", t.Join("B", "FEDCBA9876543210").Lan.Trouble);
        Assert.Equal(1, t.Host.Room.Persons);
    }

    [Fact]
    public void Players_without_a_name_can_be_told_apart()
    {
        using var t = new Table(MapKind.Quartet, 0);
        t.Join("");
        t.Join(" ");
        Assert.Equal(["A", "Player", "Player 2"], t.Host.Room.Seats.Take(3).Select(s => s.Name));
    }

    [Fact]
    public void Names_and_words_are_made_fit_for_the_pixel_font()
    {
        Assert.Equal("Dung an pho", Wire.Clean("Đừng ăn phở", 14));
        Assert.Equal("a?b", Wire.Clean("a日本b\n", 14));
        using var t = new Table(MapKind.Quartet, 0);
        t.Join("Nguyễn Văn Anh Tú");
        t.Join("nguyen van anh");
        Assert.Equal(["A", "Nguyen Van Anh", "nguyen van a 2"], t.Host.Room.Seats.Take(3).Select(s => s.Name));
        t.All[1].Lan.Say("Chào mọi người");
        t.Until(() => t.All.All(s => s.Said.Contains("Nguyen Van Anh: Chao moi nguoi")));
    }

    [Fact]
    public void A_game_in_the_network_is_found_and_forgotten()
    {
        using var finder = new Finder(Rules);
        Found[] Look() { finder.Pump(); return finder.Games; }
        string name = $"T{Environment.ProcessId}{Environment.TickCount64 % 1000}";
        var t = new LanHost(Version, Rules, Room.New(name, MapKind.Quartet, true, false));
        var other = new LanHost("9.9", "another", Room.New(name + "x", MapKind.Duet, true, false));
        for (int i = 0; i < 400 && Look().Count(g => g.Name.StartsWith(name)) < 2; i++) { t.Pump(); other.Pump(); Thread.Sleep(10); }
        Found one = Assert.Single(Look(), g => g.Name == name), two = Assert.Single(Look(), g => g.Name == name + "x");
        Assert.True(one.Fits && one.Map == MapKind.Quartet && one.Seats == 4 && !one.Playing && one.At.Port == t.Port);
        Assert.False(two.Fits);
        t.Dispose();
        other.Dispose();
        for (int i = 0; i < 600 && Look().Any(g => g.Name.StartsWith(name)); i++) Thread.Sleep(10);
        Assert.DoesNotContain(Look(), g => g.Name.StartsWith(name));
    }

    [Theory]
    [InlineData("")]
    [InlineData("127.0.0.1:abc")]
    [InlineData("not an address")]
    [InlineData("127.0.0.1:1")]
    public void A_wrong_address_is_told_and_not_waited_for(string address)
    {
        Exception e = Assert.ThrowsAny<Exception>(() => LanClient.Connect(address, 4000, CancellationToken.None).GetAwaiter().GetResult());
        Assert.True(e is FormatException or IOException);
    }
}
