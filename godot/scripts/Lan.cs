using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Game.Net;
using Game.Sim;
using Godot;
using GameSim = Game.Sim.Sim;

namespace HoloRts;

// Playing with others in the same network. Game.Net does the talking; here it meets the picture and the menus.
public partial class Main
{
    /// <summary>The place at the table, from joining to leaving. Matches come and go in the meantime.</summary>
    public LanClient? Lan { get; private set; }
    /// <summary>The table itself, on the computer of the host only.</summary>
    public LanHost? Table { get; private set; }
    /// <summary>The match on screen is played with others.</summary>
    public bool Online => Lan != null && _last.Lan && Replay == null && _backdrop == null;
    /// <summary>The players of the match on screen have names. In a replay of such a match, too.</summary>
    public bool Named => _last.Names != null;
    /// <summary>Everybody waits: for somebody whose computer is slow, or because of a pause.</summary>
    public Hold Hold => Online ? Lan!.Hold : Hold.None;

    /// <summary>How many times faster than life the match runs. Only the tests change it.</summary>
    internal static int Hurry = 1;

    /// <summary>What has been said, newest last. Who is empty when the host tells something.</summary>
    public readonly List<(string Who, string Text, ulong At)> Talk = [];

    private static string GameVersion => ProjectSettings.GetSetting("application/config/version").AsString();

    /// <summary>Under which name others see the player. Empty until the player enters one; the host then calls them Wire.NoName.</summary>
    public static string PlayerName
    {
        get => Wire.Clean(Settings.Get("lan", "player", ""), Wire.NameLength).Trim();
        set => Settings.Set("lan", "player", Wire.Clean(value, Wire.NameLength).Trim());
    }

    /// <summary>The name of a player if there is one, otherwise the colour.</summary>
    public string NameOf(int player) => _last.Names is { } names && player >= 0 && player < names.Length && names[player] != "" ? names[player] : Ui.SideNames[SideOf(player)];

    // ---- Coming and going ----

    /// <summary>"" if the table stands, otherwise why not.</summary>
    public string HostGame(MapKind map, bool pets, bool teams)
    {
        LeaveTable();
        try { Table = new LanHost(GameVersion, Archive.Rules, Room.New($"{(PlayerName == "" ? Wire.NoName : PlayerName)}'s game", map, pets, teams)) { Log = text => Journal.Write($"LAN: {text}") }; }
        catch (InvalidOperationException e) { Journal.Trouble("while opening a game", e); return "Cannot host: the network ports of the game are in use or blocked"; }
        Journal.Write($"LAN: hosting on port {Table.Port}");
        Lan = new LanClient(Table.Own, GameVersion, Archive.Rules, PlayerName);
        return "";
    }

    public void JoinGame(Link link)
    {
        LeaveTable();
        Journal.Write("LAN: joining a game");
        Lan = new LanClient(link, GameVersion, Archive.Rules, PlayerName);
    }

    public void LeaveTable()
    {
        if (Lan != null) Journal.Write("LAN: left the table");
        Lan?.Dispose();
        Table?.Dispose();
        (Lan, Table) = (null, null);
        Talk.Clear();
    }

    /// <summary>Every frame, whatever is on screen: messages, and the clock of the match.</summary>
    private void PumpLan(double delta)
    {
        if (Lan == null) return;
        Table?.Pump();
        Table?.Advance(delta * Hurry);
        Lan.Pump();
        Lan.Advance(delta * Hurry);
        while (Lan.Heard.TryDequeue(out (string Who, string Text) said))
        {
            Talk.Add((said.Who, said.Text, Time.GetTicksMsec()));
            if (Talk.Count > 60) Talk.RemoveAt(0);
            Sound.Play("ping", 0.5f, 200);
        }
        if (Lan.Start == null) return;
        // The host has begun a match
        MatchStart start = Lan.Start;
        int seat = Lan.Player;
        Leave();
        ClearMatch();
        Journal.Begin("LAN", Data, start, 0, false);
        Show(new Match(Data, start), new Setup(start.Factions[seat], Setup.Random, false, start.Map, start.Factions.Length, start.Teams != null, Pets: start.Pets, Lan: true, Seat: seat, Names: Lan.Names), false);
        Lan.Took();
        _dumps.Clear();
    }

    // ---- During a match ----

    /// <summary>Works out the ticks that have come. Their pace is that of the host; whoever is behind hurries.</summary>
    private void LanTicks(double delta)
    {
        if (Lan!.Hold.Kind != HoldKind.Paused) Lan.Order(_commands);   // a pause is no time to give orders in peace
        _commands.Clear();
        if (!Running) return;
        if (Lan.Apart >= 0) { OutOfStep(); return; }
        int waiting = Lan.Turns.Count;
        _time += delta * Hurry * (waiting <= 3 ? 1 : Math.Min(8, 1 + (waiting - 3) * 0.15));
        _time = Math.Min(_time, TickTime * Math.Clamp(waiting, 1, 12));
        while (_time >= TickTime && Running && Lan.Turns.Count > 0) { _time -= TickTime; TickOnce(); }
        Alpha = (float)Math.Min(1, _time / TickTime);
    }

    /// <summary>After a tick with others: tells the host how far this computer is and, once a second, what it has come to.</summary>
    private void Report(List<Command> orders)
    {
        foreach (Command c in orders)
            if (c.Type == CommandType.Leave && Match.Computers[c.Player] != null && Sim.Winner == -1) Hud?.Say($"A computer player replaces {NameOf(c.Player)}", 4);
        int now = Sim.Tick;
        if (now % GameSim.TicksPerSecond == 0)
        {
            _dumps.Enqueue((now, Dump()));
            if (_dumps.Count > 4) _dumps.Dequeue();
        }
        if (now % 4 == 0) Lan!.Done(now, now % GameSim.TicksPerSecond == 0 ? Sim.Hash() : 0);
        if (Sim.Winner == -1) return;
        Table?.Finish();
        Lan!.Finish();
    }

    /// <summary>The last seconds as text, to find out what went apart when two computers do not agree.</summary>
    private readonly Queue<(int Tick, string State)> _dumps = [];

    private string Dump()
    {
        var s = new StringBuilder();
        s.Append($"tick {Sim.Tick} hash {Sim.Hash():x16} dice {Sim.Rng.State:x16}\n");
        foreach (Player p in Sim.Players) s.Append($"player {p.Id} {p.Minerals} {p.Gas} {p.SupplyUsed}/{p.SupplyCap} {string.Join("", p.Levels)}\n");
        for (int i = 0; i < Sim.SlotCount; i++)
            if (Sim.Entities[i] is { Alive: true, IsResource: false } e) s.Append(e.Id).Append(' ').Append(e.Def.Id).Append(' ').Append(e.Owner).Append(' ').Append(e.Pos.X.Raw).Append(' ').Append(e.Pos.Y.Raw).Append(' ').Append(e.Hp.Raw).Append(' ').Append((int)e.Order.Type).Append(' ').Append(e.Target).Append(' ').Append(e.Cooldown).Append('\n');
        return s.ToString();
    }

    /// <summary>The computers have come to different results. Going on would show everybody another match, so it ends here, with something to look into.</summary>
    private void OutOfStep()
    {
        Running = false;
        string file = System.IO.Path.Combine(Journal.Folder, $"out of sync {DateTime.Now:yyyy-MM-dd HH-mm-ss} player {Human + 1}.txt");
        Journal.Write($"LAN: OUT OF SYNC at tick {Lan!.Apart}, here at {Sim.Tick}. The state is in {System.IO.Path.GetFileName(file)}");
        try { System.IO.File.WriteAllText(file, string.Join("\n", _dumps.Where(d => d.Tick <= Lan.Apart + GameSim.TicksPerSecond).Select(d => d.State))); }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { Journal.Trouble("while writing it", e); }
        KeepReplay();
        Table?.Finish();
        Lan.Finish();
        Hud?.ShowApart();
    }
}
