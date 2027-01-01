using System;
using System.Collections.Generic;
using System.Linq;
using Game.Sim;
using Godot;
using GameSim = Game.Sim.Sim;

namespace HoloRts;

/// <summary>What to play. Theirs: the faction of the opponents, or Random for each of them. Others: the faction or Random for each player by number, instead of Theirs. Teams: the first half of the players against the second.
/// Tutorial: see Tutorial. Pets: sleeping pets on the map that leave gifts, see Sim.Pets. Lan: with others in the network. Seat: which player sits here. Names: of the people, by player.
/// Course: which lesson of the tutorial (see Lessons.cs), Step: its task, from 1, or 0 before the first one, Lent: what belongs to that task, by id.</summary>
public sealed record Setup(int Mine, int Theirs, bool Demo, MapKind Map = MapKind.Duet, int Players = 2, bool Teams = false, bool Tutorial = false, bool Pets = false, bool Lan = false, int Seat = 0, string[]? Names = null, int[]? Others = null, int Course = 0, int Step = 0, int[]? Lent = null)
{
    public const int Random = -1;
}

/// <summary>Owns the simulation, runs it at a fixed 24 ticks per second and connects it to view and input.</summary>
public partial class Main : Node3D
{
    private const double TickTime = 1.0 / GameSim.TicksPerSecond;

    /// <summary>The match on screen: a live one, a replay, or the battle behind the menu.</summary>
    public Match Match = null!;
    public GameSim Sim => Match.Sim;
    public GameData Data = null!;
    public WorldView World = null!;
    public PlayerControl Control = null!;
    public Hud Hud = null!;
    public int Human;
    /// <summary>Both sides played by AI, whole map visible.</summary>
    public bool Demo;
    public bool Running, Paused;
    /// <summary>Progress between the last two ticks, 0 to 1.</summary>
    public float Alpha;

    private readonly List<Command> _commands = [];
    /// <summary>The battle behind the main menu, null during a match.</summary>
    private Backdrop? _backdrop;
    private Setup _last = new(0, 1, true);
    /// <summary>Of the computer players. Kept from match to match.</summary>
    public static AiLevel Level = AiLevel.Normal;
    /// <summary>Two armies play the same faction, so the picture has to tell them apart.</summary>
    public bool Mirror { get; private set; }
    /// <summary>The colour of every player as an index into Ui.Sides.</summary>
    private int[] _sides = [];
    public int SideOf(int player) => player < 0 ? 0 : _sides[player];
    /// <summary>For the ground under units and buildings, in linear light.</summary>
    public Color ColorOf(int player) => Ui.Sides[SideOf(player)].SrgbToLinear();
    private double _time;
    private Node _match = new();
    private readonly Dictionary<string, string> _args = [];

    public override void _Ready()
    {
        Data = GameData.Parse(FileAccess.GetFileAsString("res://data/game.json"));
        foreach (string a in OS.GetCmdlineUserArgs())
        {
            string[] kv = a.TrimStart('-').Split('=', 2);
            _args[kv[0]] = kv.Length > 1 ? kv[1] : "1";
        }
        var theme = new Theme();
        void Style(string state, string bg, string border) => theme.SetStylebox(state, "Button", new StyleBoxFlat
        {
            BgColor = new Color(bg), BorderColor = new Color(border), BorderWidthTop = 2, BorderWidthBottom = 2, BorderWidthLeft = 2, BorderWidthRight = 2,
            CornerRadiusTopLeft = 6, CornerRadiusTopRight = 6, CornerRadiusBottomLeft = 6, CornerRadiusBottomRight = 6,
        });
        Style("normal", "35305a", "5a5090"); Style("hover", "4a4380", "8f84d8"); Style("pressed", "262244", "8f84d8"); Style("disabled", "24213a", "35305a");
        Settings.OwnsWindow = (!_args.ContainsKey("selftest") || _args.ContainsKey("window")) && !_args.ContainsKey("stress") && !_args.ContainsKey("shot") && !_args.ContainsKey("audit") && !_args.ContainsKey("storm");
        if (_args.ContainsKey("selftest")) Archive.Root = _args.TryGetValue("lan", out string? part) ? $"user://selftest-lan-{part}" : _args.TryGetValue("course", out string? course) ? $"user://selftest-course-{course}" : _args.ContainsKey("tutorial") ? "user://selftest-tutorial" : _args.ContainsKey("window") ? "user://selftest-window" : _args.ContainsKey("pets") ? "user://selftest-pets" : _args.ContainsKey("faction") ? "user://selftest-promise" : "user://selftest";
        else Archive.Root = _args.GetValueOrDefault("archive", _args.ContainsKey("storm") ? "user://selftest-storm" + _args.GetValueOrDefault("lan", "") + _args.GetValueOrDefault("seed", "") : "user://");   // --archive=folder: with files to show in a picture
        if (!Settings.OwnsWindow || _args.ContainsKey("selftest")) Settings.Path = _args.ContainsKey("selftest") ? Archive.Root + "/settings.cfg" : "user://measuring.cfg";   // there is none, so everything is as in a new game
        if (_args.TryGetValue("lang", out string? language)) Speech.Forced = language == "vi";   // --lang=vi: only for this time
        Settings.Load();
        if (_args.TryGetValue("missing", out string? report)) Speech.Report = report;   // --missing=file: every text that has no translation
        AddChild(new Sound(this));
        Cursors.Fit(GetWindow());
        GetWindow().SizeChanged += () => Cursors.Fit(GetWindow());
        ThemeDB.GetDefaultTheme().MergeWith(theme);   // a window theme would not get past the plain nodes in between
        int faction = int.Parse(_args.GetValueOrDefault("faction", "0"));
        if (_args.TryGetValue("level", out string? level)) Level = Enum.Parse<AiLevel>(level, true);
        Archive.Enabled = !_args.ContainsKey("stress") && !_args.ContainsKey("shot") && !_args.ContainsKey("audit") || _args.ContainsKey("archive");
        if (Archive.Enabled) Journal.Open();
        if (_args.TryGetValue("crash", out string? how)) Crash(how);
        if (_args.ContainsKey("selftest") && (_args.ContainsKey("tutorial") || _args.ContainsKey("window") || _args.ContainsKey("lan"))) { ShowMenu(); _ = new SelfTest(this).Run(_args.GetValueOrDefault("lan", ""), int.Parse(_args.GetValueOrDefault("course", "0"))); }
        else if (_args.ContainsKey("selftest")) { StartMatch(new Setup(faction, faction == 0 ? 1 : 0, false, Pets: _args.ContainsKey("pets"))); _ = new SelfTest(this).Run(); }
        else if (_args.ContainsKey("stress")) _ = Stress();
        else if (_args.ContainsKey("shot")) { _ = Picture(faction); }
        else if (_args.TryGetValue("load", out string? file)) LoadGame(Archive.Read(file));   // --load=file: a save that somebody has sent
        else if (_args.ContainsKey("audit")) _ = Watch(faction);
        else if (_args.TryGetValue("storm", out string? time) && _args.TryGetValue("lan", out string? side)) { ShowMenu(); _ = new LanStorm(this).Run(int.Parse(time), int.Parse(_args.GetValueOrDefault("seed", "1")), side == "host", int.Parse(_args.GetValueOrDefault("guests", "1"))); }
        else if (_args.TryGetValue("storm", out string? seconds)) _ = new Storm(this).Run(int.Parse(seconds), int.Parse(_args.GetValueOrDefault("seed", "1")));
        else ShowMenu();
    }

    /// <summary>page: see Menu.Open. Whoever still sits at a table comes back to its room.</summary>
    public void ShowMenu(string page = "")
    {
        bool gone = Lan is { Open: false } || Online && Sim.Winner == -1 && Lan!.Apart < 0;
        Leave();
        if (gone) LeaveTable();
        if (Lan != null) { Lan.Finish(); page = "room"; }
        ClearMatch();
        // Any two factions meet behind the menu
        int all = Data.Factions.Length, left = _args.ContainsKey("shot") ? int.Parse(_args.GetValueOrDefault("faction", "0")) : (int)(GD.Randi() % all), right = (left + 1 + (_args.ContainsKey("shot") ? 0 : (int)(GD.Randi() % (all - 1)))) % all;
        var show = new Setup(left, right, true);
        Show(new Match(Data, Begin(show, false)), show, true);
        _backdrop = new Backdrop(this);
        World.Lines = true;
        var menu = new Menu(this);
        _match.AddChild(menu);
        if (page != "") menu.Open(page);
    }

    public void ShowMenu() => ShowMenu("");
    public void PlayAgain() => StartMatch(_last with { Step = 0, Lent = null });

    /// <summary>Justice, whose people build and shoot the way most players expect, against an Advent that hardly fights back.</summary>
    public void StartTutorial() => StartLesson(0);
    /// <summary>0 is that one; the others are about one faction each, and about pets.</summary>
    public void StartLesson(int course) => StartMatch(new Setup(Tutorial.Sides[course].Mine, Tutorial.Sides[course].Theirs, false, Tutorial: true, Pets: course == Tutorial.PetCourse, Course: course));
    public int Course => _last.Course;
    public int LessonStep => _last.Step;
    public int[] LessonLent => _last.Lent ?? [];
    /// <summary>So that a saved game knows where the lesson was.</summary>
    public void KeepStep(int step, int[] lent) => _last = _last with { Step = step, Lent = lent };
    /// <summary>The match on screen is the tutorial, and not only a replay of it.</summary>
    public bool Learning => _last.Tutorial && Replay == null && _backdrop == null;

    private void ClearMatch()
    {
        Journal.Doing = "a new picture";
        Running = Paused = Broken = false;
        _backdrop = null;
        Hud = null!;
        _match.ProcessMode = ProcessModeEnum.Disabled;   // it lives until the end of this frame and must not see the next match
        _match.QueueFree();
        AddChild(_match = new Node());
    }

    public void StartMatch(Setup s)
    {
        Leave();
        ClearMatch();
        var match = new Match(Data, Begin(s, true));
        Journal.Begin(s.Tutorial ? "Tutorial" : "Match", Data, match.Start, 0, s.Demo);
        Show(match, s, false);
    }

    /// <summary>Rolls the dice: who plays which faction, and the seed for everything else.</summary>
    private MatchStart Begin(Setup s, bool computers)
    {
        int n = Math.Min(s.Players, MapData.PlayersOn(s.Map)), half = n / 2;
        bool still = _args.ContainsKey("shot") || _args.ContainsKey("audit");
        int[]? teams = TeamsOf(n, s.Teams);
        int Any(int p) => still ? p % Data.Factions.Length : (int)(GD.Randi() % Data.Factions.Length);
        int Wanted(int p) => p == 0 ? s.Mine : s.Others != null ? s.Others[p] : teams != null && p < half ? Setup.Random : s.Theirs;
        int[] factions = [.. Enumerable.Range(0, n).Select(p => Wanted(p) is var f && f == Setup.Random ? Any(p) : f)];
        int level = (int)(s.Demo ? AiLevel.Hard : Level);
        return new MatchStart(s.Map, still ? 5UL : (ulong)DateTime.Now.Ticks, factions, teams,
            [.. Enumerable.Range(0, n).Select(p => computers && !s.Tutorial && (s.Demo || p > 0) ? level : -1)], s.Pets);
    }

    /// <summary>The team of each of n players, or null when everybody is alone.</summary>
    public static int[]? TeamsOf(int n, bool teams) => teams && n > 2 ? [.. Enumerable.Range(0, n).Select(p => p / (n / 2))] : null;

    /// <summary>Blue is always the player's own colour; allies get the cool ones, enemies start with red. Teams may be of any size.</summary>
    public static int[] SidesOf(MatchStart s, int own = 0)
    {
        List<int> left = [1, 2, 3, 4, 5, 6, 7];
        return [.. Enumerable.Range(0, s.Factions.Length).Select(p =>
        {
            if (p == own) return 0;
            int[] liked = s.Teams == null ? [1, 3, 6, 5, 2, 7, 4] : s.Teams[p] == s.Teams[own] ? [7, 6, 5, 4, 3, 2, 1] : [1, 2, 3, 4, 5, 6, 7];
            int side = liked.First(left.Contains);
            left.Remove(side);
            return side;
        })];
    }

    /// <summary>The nodes that show a match. The menu needs only the picture, not the HUD.</summary>
    private void Show(Match match, Setup s, bool pictureOnly)
    {
        Match = match;
        Match.Recording = !pictureOnly;
        _from = Sim.Tick;
        Demo = s.Demo;
        Human = Math.Clamp(s.Seat, 0, match.Start.Factions.Length - 1);
        if (!pictureOnly) _last = s;
        Mirror = match.Start.Factions.Distinct().Count() < match.Start.Factions.Length;
        _sides = SidesOf(match.Start, Human);
        _commands.Clear();
        _time = 0;
        var ui = new CanvasLayer();
        _match.AddChild(ui);
        var pixels = new PixelView();
        ui.AddChild(pixels);
        ui.AddChild(Control = new PlayerControl(this) { EdgeScroll = !_args.ContainsKey("shot") && !_args.ContainsKey("stress") });
        pixels.Port.AddChild(World = new WorldView(this));
        if (pictureOnly) { Control.Visible = false; Control.ProcessMode = ProcessModeEnum.Disabled; }
        else ui.AddChild(Hud = new Hud(this));
        Running = true;
    }

    public void Send(Command c) { if (!Demo) _commands.Add(c); }

    public override void _Process(double delta)
    {
        Journal.Alive();
        Journal.Doing = "the network";
        PumpLan(delta);
        Journal.Doing = "the picture";
        if (_jump is { IsCompleted: true }) Arrive();
        if (Online) { LanTicks(delta); return; }
        if (!Running || Paused || Held || _jump != null) return;
        // After a hitch, slow down instead of trying to catch up without limit.
        int speed = Pace;
        _time = Math.Min(_time + delta * speed, TickTime * 5 * speed);
        while (_time >= TickTime && Running) { _time -= TickTime; TickOnce(); }
        Alpha = (float)Math.Min(1, _time / TickTime);
    }

    /// <summary>How fast the world moves on screen: 0 while it is held or over, more than 1 in a replay that runs faster.</summary>
    public int Pace => Paused || Held || _jump != null || !Running && (Sim.Winner != -1 || Replay != null) || Hold.Kind != Game.Net.HoldKind.None ? 0 : Replay != null ? Speed : 1;

    public void TickOnce()
    {
        Journal.Doing = _backdrop != null ? "the battle behind the menu" : "the rules";
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        bool online = Online;
        List<Command> orders = online ? Lan!.Turns.Dequeue().Orders : _commands;   // the player's own ones come back from the host in time
        try
        {
            _backdrop?.Think(orders);
            Hud?.Lesson?.Rival(orders);
            Match.Tick(orders);
            Hud?.Lesson?.After();
        }
        catch (Exception e) { Break(e); return; }
        long ruled = System.Diagnostics.Stopwatch.GetTimestamp();
        if (_backdrop == null) Journal.Tick(Sim, System.Diagnostics.Stopwatch.GetElapsedTime(start, ruled).TotalMilliseconds);
        Journal.Doing = "the picture";
        World.OnTick();
        Hud?.OnTick();
        RulesTime += System.Diagnostics.Stopwatch.GetElapsedTime(start, ruled).TotalMilliseconds;
        ShowTime += System.Diagnostics.Stopwatch.GetElapsedTime(ruled).TotalMilliseconds;
        if (online) Report(orders); else _commands.Clear();
        if (Sim.Winner != -1 && Running)
        {
            Running = false;
            if (_backdrop == null) Journal.Write($"The match is over at {Archive.Clock(Sim.Tick)}, winner {Sim.Winner}");
            if (Replay == null && Hud != null) KeepReplay();
            Hud?.ShowResult(Sim.Winner);
        }
        else if (Replay != null && Sim.Tick >= Replay.End && Running) { Running = false; Hud?.ShowEnd(); }
        else if (Hud != null && Replay == null && !Demo && Sim.Winner == -1 && Sim.Tick % AutoEvery == 0) SaveGame("auto");
        if (Replay != null && !Running && Sim.Tick == Replay.End && Sim.Hash() != _film.Hash) GD.PushError("The replay does not end like the match it was made from");
    }

    /// <summary>An error in the rules stopped in the middle of a tick. What is left of this match must neither go on nor be saved.</summary>
    public bool Broken { get; private set; }

    private void Break(Exception e)
    {
        Journal.Trouble($"in the rules, tick {Sim.Tick}", e);
        GD.PrintErr(e);
        _commands.Clear();
        Broken = true;
        Running = false;
        if (Online) LeaveTable();   // everybody else is as far as that, too
        Hud?.ShowBroken();
    }

    /// <summary>--crash=overflow, error, thread, tick or still: to see what the journal keeps of each kind of trouble.</summary>
    private void Crash(string how)
    {
        if (how == "overflow") Callable.From(() => Deeper(1)).CallDeferred();
        else if (how == "error") Callable.From(() => throw new InvalidOperationException("Asked for with --crash=error")).CallDeferred();
        else if (how == "thread") new System.Threading.Thread(() => throw new InvalidOperationException("Asked for with --crash=thread")).Start();
        else if (how == "still") Callable.From(() => System.Threading.Thread.Sleep(15000)).CallDeferred();
        else if (how == "tick") Callable.From(() => { StartMatch(new Setup(0, 1, false)); Match.Computers[1] = null; Sim.Players[1] = null!; }).CallDeferred();

        static int Deeper(int n) => n == 0 ? 0 : Deeper(n + 1) + 1;
    }

    // ---- Saved games ----

    private const int AutoEvery = 3 * 60 * GameSim.TicksPerSecond;
    /// <summary>Matches that end sooner are not worth a file.</summary>
    private const int Shortest = 20 * GameSim.TicksPerSecond;

    private MatchInfo Describe(string kind, string name) => new()
    {
        Kind = kind, Name = name == "" && _last.Tutorial ? Tutorial.Sides[_last.Course].Name : name, Start = Match.Start, Human = Human, Watched = _last.Demo, Ticks = Sim.Tick, Winner = Sim.Winner, Hash = Sim.Hash(),
        Setup = System.Text.Json.JsonSerializer.Serialize(_last), Picture = Hud?.MapPicture() ?? [],
    };

    /// <summary>kind: "auto", "quick" or "save". Takes a few thousandths of a second; packing and writing go on in the background.</summary>
    public void SaveGame(string kind, string name = "")
    {
        if (!Archive.Enabled || Replay != null || Sim.Winner != -1 || Broken || _last.Lan) return;   // with others there is no going back
        Journal.Write($"  {Archive.Clock(Sim.Tick)}  saving ({kind})");
        using var view = new System.IO.MemoryStream();
        using (var w = new System.IO.BinaryWriter(view)) { World.Remember(w); Control.Remember(w); }
        Archive.Write(new MatchFile(Describe(kind, name), Match.Log.Copy(), Match.Save(), view.ToArray()));
    }

    /// <summary>Goes on where the file ends.</summary>
    public void LoadGame(MatchFile f)
    {
        Match match = Match.Resume(Data, f.Info.Start, f.State, f.Log, false);
        Leave();
        ClearMatch();
        Journal.Begin("Loaded", Data, f.Info.Start, match.Sim.Tick, f.Info.Watched);
        Show(match, SetupOf(f.Info), false);
        using var r = new System.IO.BinaryReader(new System.IO.MemoryStream(f.View));
        World.Recall(r);
        Control.Recall(r);
        if (!Demo && f.Info.Start.Levels.Max() is >= 0 and var level) Level = (AiLevel)level;
        Hud.Say("Game loaded");
    }

    public static Setup SetupOf(MatchInfo i)
    {
        Setup? kept = null;
        try { kept = System.Text.Json.JsonSerializer.Deserialize<Setup>(i.Setup); } catch (System.Text.Json.JsonException) { }
        return kept ?? new Setup(i.Start.Factions[0], Setup.Random, i.Watched, i.Start.Map, i.Start.Factions.Length, i.Start.Teams != null);
    }

    /// <summary>The player turns away from a match: keep what is worth keeping.</summary>
    private void Leave()
    {
        bool replay = Replay != null;
        EndReplay();
        if (Hud == null || _left == Match || replay) return;
        _left = Match;
        if (Sim.Winner == -1) Journal.Write($"The match was left at {Archive.Clock(Sim.Tick)}");
        if (Sim.Winner != -1 || Sim.Tick - _from < Shortest || Broken) return;
        if (!Demo) SaveGame("auto");
        KeepReplay();
    }
    private Match? _left;
    /// <summary>The tick at which the match was started or loaded.</summary>
    private int _from;

    /// <summary>Works everywhere, before any button or unit gets to see the key.</summary>
    public override void _Input(InputEvent ev)
    {
        if (ev is not InputEventKey { Pressed: true, Echo: false } k || k.PhysicalKeycode != Key.F11 && !(k.AltPressed && k.PhysicalKeycode is Key.Enter or Key.KpEnter)) return;
        Settings.FullScreen = !Settings.FullScreen;
        GetViewport().SetInputAsHandled();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest && Match != null) { Leave(); LeaveTable(); Archive.Flush(); }
    }

    public override void _ExitTree() { EndReplay(); LeaveTable(); Archive.Flush(); Journal.Close(); }

    // ---- Replays ----

    /// <summary>Set while a replay is on.</summary>
    public Playback? Replay { get; private set; }
    /// <summary>1, 2, 4 or 8 times as fast. Only for replays.</summary>
    public int Speed = 1;
    /// <summary>The replay stands still, but without the pause menu.</summary>
    public bool Held;
    /// <summary>The tick that the replay is on its way to, or -1.</summary>
    public int Jumping { get; private set; } = -1;
    private MatchInfo _film = new();
    private MatchFile? _lastReplay;
    private System.Threading.Tasks.Task<Match>? _jump;
    private System.Threading.CancellationTokenSource _replaying = new(), _jumping = new();

    private void KeepReplay()
    {
        if (Sim.Tick < Shortest || _last.Course > 0) return;   // a lesson puts units on the map that no order has made
        Archive.Write(_lastReplay = new MatchFile(Describe("replay", ""), Match.Log.Copy(), [], []));
    }

    public bool HasReplay => _lastReplay != null && _lastReplay.Info.Start == Match.Start;
    /// <summary>The match that has just ended, from the beginning.</summary>
    public void WatchLast() { if (HasReplay) WatchReplay(_lastReplay!); }

    public void WatchReplay(MatchFile f)
    {
        Leave();
        ClearMatch();
        _film = f.Info;
        Replay = new Playback(Data, f.Info.Start, f.Log, f.Info.Ticks);
        Speed = 1;
        Journal.Begin("Replay", Data, f.Info.Start, 0, true);
        Show(new Match(Data, f.Info.Start, f.Log), SetupOf(f.Info) with { Demo = true }, false);
        // Goes through the whole match once on another thread, so that soon every jump is short.
        _replaying = new System.Threading.CancellationTokenSource();
        System.Threading.CancellationToken over = _replaying.Token;
        Playback replay = Replay;
        System.Threading.Tasks.Task.Run(() => replay.At(replay.End, _ => over.IsCancellationRequested));
    }

    private void EndReplay()
    {
        _replaying.Cancel();
        _jumping.Cancel();
        _jump = null;
        Jumping = -1;
        Replay = null;
        Held = false;
    }

    public void HoldReplay() => Held = !Held;

    /// <summary>To another moment of the replay. The picture waits until the simulation is there.</summary>
    public void JumpTo(int tick)
    {
        if (Replay is not { } replay) return;
        _jumping.Cancel();
        _jumping = new System.Threading.CancellationTokenSource();
        System.Threading.CancellationToken over = _jumping.Token;
        Jumping = Math.Clamp(tick, 0, Math.Max(0, replay.End - 1));
        int to = Jumping;
        _jump = System.Threading.Tasks.Task.Run(() => replay.At(to, _ => over.IsCancellationRequested));
    }

    private void Arrive()
    {
        System.Threading.Tasks.Task<Match> way = _jump!;
        _jump = null;
        Jumping = -1;
        if (way.Exception is { } e) { Break(e); return; }
        Match there = way.Result;
        (Vector3 at, int zoom) = World.Where;
        int[] chosen = [.. Control.Selection];
        ClearMatch();
        Show(there, _last, false);
        World.LookAt(at, zoom);
        Control.Selection.AddRange(chosen.Where(id => Sim.Get(id) != null));
    }

    /// <summary>800 units fighting in real time; prints the frame rate. Run with: -- --stress. With --map=grandlive --ticks=14000 it measures
    /// a match of computer players instead, from that moment on.</summary>
    private async System.Threading.Tasks.Task Stress()
    {
        ulong load = Time.GetTicksMsec();
        StartMatch(_args.TryGetValue("map", out string? on) ? new Setup(0, Setup.Random, true, Enum.Parse<MapKind>(on, true), 8, _args.ContainsKey("teams"), Pets: _args.ContainsKey("pets")) : new Setup(0, 1, true));
        GD.Print($"Match ready after {Time.GetTicksMsec() - load} ms");
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        if (on != null)
        {
            for (int i = int.Parse(_args.GetValueOrDefault("ticks", "14000")); i > 0 && Sim.Winner == -1; i--) TickOnce();
            World.Zoom(3);
            if (Sim.Entities.Where(e => e.Alive && e.IsUnit && e.Windup > 0).OrderBy(e => e.Id).FirstOrDefault() is { } fighter) World.Focus(World.At(fighter.Pos));
            await Measure();
            return;
        }
        Match.Computers = [];
        if (_args.ContainsKey("full")) { await FullArmies(); return; }
        int[] ids = new int[800];
        for (int i = 0; i < 800; i++)
        {
            int p = i % 2, k = i / 2;
            string kind = p == 0 ? k % 8 == 0 ? "jailbird_storm" : k % 4 == 0 ? "jailbird" : k % 8 == 2 ? "pebble_spike" : k % 2 == 0 ? "pebble" : "ruffian" : k % 8 == 0 ? "chattini_valkyrie" : k % 4 == 0 ? "chattini_wraith" : k % 8 == 2 ? "grem_mech" : k % 2 == 0 ? "grem" : "otomo_marine";
            ids[i] = Sim.SpawnNear(Data.Entities.First(d => d.Id == kind), p, GameSim.CellCenter((p == 0 ? 42 : 66) + k % 20, (p == 0 ? 74 : 34) + k / 20)).Id;
        }
        for (int p = 0; p < 2; p++)
            _commands.Add(new Command { Player = p, Type = CommandType.AttackMove, Units = ids.Where((_, i) => i % 2 == p).ToArray(), Pos = GameSim.CellCenter(p == 0 ? 76 : 51, p == 0 ? 42 : 85) });
        World.Zoom(3);
        World.Focus(new Vector3(64, 0, 64));
        await Measure();
    }

    /// <summary>--stress --full=8: that many players with as many units as Encore allows, all on their way to the middle. --after=20: measured
    /// that many seconds later, where they fight.</summary>
    private async System.Threading.Tasks.Task FullArmies()
    {
        string[][] kinds = [["ruffian", "pebble", "jailbird"], ["otomo_marine", "grem", "rosarian"], ["brat", "sapling", "brat_pilot"]];
        int players = int.Parse(_args["full"]);
        StartMatch(new Setup(0, Setup.Random, true, MapKind.Encore, players));
        Match.Computers = [];
        for (int p = 0; p < players; p++)
        {
            (int bx, int by) = Sim.Map.Bases[Sim.Players[p].Start];
            var army = new List<int>();
            for (int used = 0, i = 0; used < Sim.MaxSupplyHalves - 20; i++)
            {
                EntityDef d = Data.Entities.First(e => e.Id == kinds[p % 3][i % 3]);
                army.Add(Sim.SpawnNear(d, p, GameSim.CellCenter(Mathf.Clamp(bx - 15 + i % 34, 4, 250), Mathf.Clamp(by - 12 + i / 34 % 28, 4, 250))).Id);
                used += d.SupplyHalves;
            }
            _commands.Add(new Command { Player = p, Type = CommandType.AttackMove, Units = [.. army], Pos = GameSim.CellCenter(128, 128) });
        }
        World.Zoom(3);
        World.Focus(World.At(Sim.Entities.First(e => e.Alive && e.IsUnit && e.Owner == 0).Pos));
        for (ulong until = Time.GetTicksMsec() + ulong.Parse(_args.GetValueOrDefault("after", "0")) * 1000; Time.GetTicksMsec() < until;) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (_args.ContainsKey("after") && Sim.Entities.Where(e => e.Alive && e.IsUnit && e.Windup > 0).OrderBy(e => e.Id).FirstOrDefault() is { } fighter) World.Focus(World.At(fighter.Pos));
        await Measure();
    }

    /// <summary>For Stress: milliseconds spent on the rules, and on what the picture and the sound make of every tick.</summary>
    private double RulesTime, ShowTime;

    private async System.Threading.Tasks.Task Measure()
    {
        var times = new List<double>();
        for (int i = 0; i < 30; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        AudioEffectRecord? tape = _args.ContainsKey("listen") ? Sound.Record() : null;
        ulong start = Time.GetTicksUsec(), last = start, worst = 0;
        int from = Sim.Tick;
        (RulesTime, ShowTime, World.DrawTime) = (0, 0, 0);
        int frames = 0, units = Sim.Entities.Count(e => e.Alive && e.IsUnit);
        while (last - start < 5_000_000)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            ulong now = Time.GetTicksUsec();
            worst = Math.Max(worst, now - last);
            times.Add((now - last) / 1000.0);
            last = now;
            frames++;
        }
        times.Sort();
        double speed = (Sim.Tick - from) * TickTime * 1e6 / (last - start);
        GD.Print($"STRESS {units} units: avg {frames * 1e6 / (last - start):F0} fps, 1 frame in 20 takes more than {times[times.Count * 95 / 100]:F1} ms, worst frame {worst / 1000.0:F1} ms, game speed {speed:P0}, {Sim.Entities.Count(e => e.Alive && e.IsUnit)} left; rules {RulesTime / (Sim.Tick - from):F1} ms and their picture {ShowTime / (Sim.Tick - from):F1} ms a tick, drawing {World.DrawTime / frames:F1} ms a frame");
        tape?.GetRecording()?.SaveToWav(_args["listen"]);
        if (_args.TryGetValue("stress", out string? path) && path != "1") GetViewport().GetTexture().GetImage().SavePng(path);
        GetTree().Quit();
    }

    /// <summary>--audit=40000: two computers play for that many ticks, and somebody looks at the animation. See Audit.</summary>
    private async System.Threading.Tasks.Task Watch(int faction)
    {
        StartMatch(new Setup(faction, int.Parse(_args.GetValueOrDefault("versus", "1")), true, Pets: _args.ContainsKey("pets")));
        World.Audit = new Audit(Sim);
        ulong start = Time.GetTicksMsec();
        while (Running && Sim.Tick < int.Parse(_args["audit"])) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        GD.Print($"AUDIT {Data.Factions[Sim.Players[0].Faction].Name} - {Data.Factions[Sim.Players[1].Faction].Name}, {Sim.Tick} ticks in {(Time.GetTicksMsec() - start) / 1000} s");
        World.Audit.Report();
        GetTree().Quit();
    }

    /// <summary>One of each unit of the two factions in rows, to look at the art. --parade=buildings shows the buildings. With --laser, flyers of both sides fight instead.</summary>
    private void Parade()
    {
        Match.Computers = [];
        int ours = Sim.Players[0].Faction;
        bool Plays(EntityDef d) => Sim.Players.Any(p => p.Faction == d.Faction);
        World.Focus(new Vector3(64, 0, 64));
        if (_args.ContainsKey("laser"))
        {
            for (int i = 0; i < 5; i++)
            {
                Sim.SpawnNear(Data.Entities.First(d => d.Id == "chattini_wraith"), 1, GameSim.CellCenter(67, 60 + i * 2));
                Sim.SpawnNear(Data.Entities.First(d => d.Id == (i % 2 == 0 ? "novelknight" : "jailbird")), 0, GameSim.CellCenter(60 + i % 2, 60 + i * 2));
            }
            return;
        }
        if (_args["parade"] == "buildings")
        {
            foreach (EntityDef d in Data.Entities.Where(d => d.Kind == EntityKind.Building && !d.IsRefinery && d.AddonOf < 0 && d.Lands < 0 && Plays(d)))
            {
                (int X, int Y) at = Enumerable.Range(46 * 128, 34 * 128).Select(c => (X: c % 128, Y: c / 128)).FirstOrDefault(c => c.X is > 44 and < 84 && Free(c.X - 1, c.Y - 1, d.Width + 1, d.Height + 1));
                if (at.X != 0) Sim.PlaceStatic(d, d.Faction == ours ? 0 : 1, at.X, at.Y);
            }
            for (int i = 0; i < 4; i++) TickOnce();
            return;

            bool Free(int x0, int y0, int w, int h)
            {
                for (int y = y0; y < y0 + h; y++) for (int x = x0; x < x0 + w; x++) if (Sim.Occupancy[y * Sim.Map.Size + x] != 0) return false;
                return Sim.Map.Buildable(x0 + 1, y0 + 1, w - 1, h - 1);
            }
        }
        if (_args["parade"] == "abilities") { Effects(); return; }
        if (_args["parade"] == "shots") { Shots(); return; }
        if (_args["parade"] == "casts") { Casts(); return; }
        if (_args["parade"] == "moving") { Moving(); return; }
        if (_args["parade"] == "pets") { Pets(); return; }
        if (_args["parade"] == "petfight") { PetFight(); return; }
        if (_args["parade"] == "skill") { Skill(); return; }
        if (_args["parade"] == "slopes")   // what lies on the ground, on ramps
        {
            var ramps = new List<FixVec2>();
            foreach (FixVec2 at in Enumerable.Range(0, Sim.Map.Ramp.Length).Where(c => Sim.Map.Ramp[c]).Select(c => GameSim.CellCenter(c % Sim.Map.Size, c / Sim.Map.Size)).OrderBy(p => (p - GameSim.CellCenter(64, 64)).LengthSquared))
                if (ramps.All(r => (r - at).LengthSquared > Fix.FromInt(150))) ramps.Add(at);
            foreach ((ZoneType kind, int radius, int i) in new[] { (ZoneType.Scan, 10, 0), (ZoneType.Swarm, 3, 1), (ZoneType.Web, 2, 2), (ZoneType.Recall, 3, 3), (ZoneType.Storm, 2, 4), (ZoneType.Nuke, 8, 5) })
                if (i < ramps.Count) Sim.Zones.Add(new Zone { Type = kind, Left = 900, Pos = ramps[i], Radius = Fix.FromInt(radius) });
            return;
        }
        if (_args["parade"] == "army")   // a mixed group of the player, selected
        {
            foreach (EntityDef d in Data.Entities.Where(d => d.Kind == EntityKind.Unit && d.Faction == Sim.Players[0].Faction && !d.IsWorker && !d.IsMissile && !d.IsMine && !d.IsLaunched && !d.Summoned))
                for (int n = 0; n < 2; n++)
                {
                    Entity e = Sim.SpawnNear(d, 0, GameSim.CellCenter(56 + Control.Selection.Count % 8 * 2, 56 + Control.Selection.Count / 8 * 2));
                    e.Hp = e.Def.MaxHp * Fix.FromMilli(1000 - Control.Selection.Count * 40 % 900);
                    e.Shield = e.Def.MaxShield * Fix.FromMilli(1000 - Control.Selection.Count * 130 % 1000);
                    Control.Selection.Add(e.Id);
                }
            Sim.Players[0].Levels[0] = 1;
            return;
        }
        int[] column = new int[2];
        foreach (EntityDef d in Data.Entities.Where(d => d.Kind == EntityKind.Unit && Plays(d)))
            for (int n = 0; n < (d.Id == "ruffian" ? 4 : d.Radius.Raw > 1 << 16 ? 1 : 2); n++)
            {
                int side = d.Faction == ours ? 0 : 1, k = column[side]++;
                Sim.SpawnNear(d, side, GameSim.CellCenter(50 + k % 8 * 4, (side == 0 ? 53 : 66) + k / 8 * 3));
            }
    }

    /// <summary>Everyone with a weapon next to somebody to hit. Use with --film.</summary>
    private void Shots()
    {
        int n = 0;
        foreach (EntityDef d in Data.Entities.Where(d => d.Armed && !d.IsMine && !d.IsLaunched && Sim.Players.Any(p => p.Faction == d.Faction) && d.Id is not ("jus_turret" or "adv_spore")).OrderBy(d => d.Faction))
        {
            int owner = d.Faction == Sim.Players[0].Faction ? 0 : 1;
            bool air = d.Weapon == null;
            float reach = (d.Weapon ?? d.AirWeapon)!.Range.Raw / 65536f;
            int x = 47 + n % 4 * 9, y = 52 + n / 4 * 5, off = reach < 1 ? 1 : (int)Math.Min(5, Math.Max(reach, d.Weapon?.MinRange.Raw / 65536f + 1 ?? 0));
            n++;
            Entity e = d.Kind == EntityKind.Building ? Sim.PlaceStatic(d, owner, x, y) : Sim.SpawnNear(d, owner, GameSim.CellCenter(x, y));
            Entity t = Sim.SpawnNear(Data.Entities.First(o => o.Id == (air ? d.Faction != 1 ? "chattini_dropship" : "novelite_balloon" : d.Faction != 1 ? "rosarian" : "novelknight")), 1 - owner, GameSim.CellCenter(x + off, y));
            if (d.NeedsPower) Sim.PlaceStatic(Data.Entities.First(o => o.GivesPower), owner, x - 1, y + 2);
            if (d.Launches >= 0 && Data.Entities[d.Launches].IsShot) e.Ammo = 5;
            else if (d.Launches >= 0) for (int i = 0; i < 4; i++) { Entity pup = Sim.SpawnNear(Data.Entities[d.Launches], owner, e.Pos); (pup.Mother, pup.Container, pup.Inside) = (e.Id, e.Id, true); }
            t.Cooldown = 1_000_000;
            t.Order = e.Order = new Order { Type = OrderType.Hold };
            if (d.Weapon?.Line == true) e.Burrowed = true;
        }
    }

    /// <summary>Every spell of Promise is cast by somebody at the same moment. Use with --film.</summary>
    private void Casts()
    {
        Array.Fill(Sim.Players[0].Levels, 1);
        int row = 0;
        var casts = new List<Command>();
        Entity Put(string id, int owner, int x, int y) { Entity e = Sim.SpawnNear(Data.Entities.First(d => d.Id == id), owner, GameSim.CellCenter(x, y)); e.Cooldown = 1_000_000; e.Order = new Order { Type = OrderType.Hold }; if (e.Def.Energy) e.Energy = Fix.FromInt(200); return e; }
        foreach ((string spell, string caster, string target, int owner) in new[] { ("storm", "irystocrat", "novelknight", 1), ("mirror", "irystocrat", "kronie", 0), ("backfire", "hooman_nightmare", "jailbird_warden", 1), ("stare", "hooman_nightmare", "novelknight", 1),
            ("bad_dream", "hooman_nightmare", "novelknight", 1), ("bad_roll", "brat_dicer", "otomo_marine", 1), ("rewind", "kronie_timekeeper", "brat", 0), ("time_stop", "kronie_timekeeper", "rosarian", 1) })
        {
            int x = 50 + row % 3 * 11, y = 54 + row++ / 3 * 6;
            Entity c = Put(caster, 0, x, y), t = Put(target, owner, x + 5, y);
            AbilityDef a = Data.Abilities.First(o => o.Id == spell);
            casts.Add(new Command { Player = 0, Type = CommandType.Cast, Def = a.Index, Units = [c.Id], Target = a.Target == AbilityTarget.Unit ? t.Id : 0, Pos = t.Pos });
        }
        foreach ((string spell, string who, int x) in new[] { ("ascend", "irystocrat", 74), ("nightmare", "hooman", 80) })
            casts.Add(new Command { Player = 0, Type = CommandType.Cast, Def = Data.Abilities.First(o => o.Id == spell).Index, Units = [Put(who, 0, x, 68).Id, Put(who, 0, x + 2, 68).Id] });
        for (int i = 0; i < 5; i++) TickOnce();   // until they see each other
        _commands.AddRange(casts);
    }

    /// <summary>All sixteen pets, two boxes, a giant that is coming and the arms of the Ancient One. Use with --pets.</summary>
    private void Pets()
    {
        for (int k = 0; k < Data.Pets.Kinds.Length; k++)
        {
            bool giant = Data.Pets.Kinds[k].Giant;
            int i = giant ? k - 11 : k;
            Sim.Settle(k, giant ? -1 : 0, GameSim.CellCenter(giant ? 47 + i * 8 : 47 + i % 8 * 5, giant ? 55 : 61 + i / 8 * 5));
        }
        Sim.Boxes.Add(new GiftBox { Id = 1, Kind = 0, Left = 1200, At = GameSim.CellCenter(65, 66) });
        Sim.Boxes.Add(new GiftBox { Id = 2, Kind = 11, Left = 900, Opening = 40, Opener = 1, At = GameSim.CellCenter(70, 66) });
        for (int i = 0; i < 5; i++) Sim.SpawnNear(Data.Entities.First(d => d.Id == "ancient_arm"), 0, GameSim.CellCenter(76 + i % 3 * 3, 64 + i / 3 * 4));
        // With --gifts everybody has some
        if (_args.ContainsKey("gifts")) for (int k = 0; k < Data.Pets.Kinds.Length; k++) if (Sim.SmallKinds.Contains(k) || Sim.GiantKinds.Contains(k)) Sim.Reward(k % 2, k);
        if (_args.ContainsKey("gifts")) { Sim.Reward(0, 14); Sim.Reward(0, 11); }
        for (int i = 0; i < int.Parse(_args.GetValueOrDefault("wait", "14")); i++) TickOnce();
    }

    /// <summary>Every pet strikes at somebody who only stands there: the small ones in two rows, the giants below. Use with --film.</summary>
    private void PetFight()
    {
        for (int k = 0; k < Data.Pets.Kinds.Length; k++)
        {
            bool giant = Data.Pets.Kinds[k].Giant;
            int i = giant ? k - 11 : k, x = giant ? 47 + i * 8 : 47 + i % 6 * 7, y = giant ? 63 : 53 + i / 6 * 5;
            Entity pet = Sim.Settle(k, giant ? -1 : 0, GameSim.CellCenter(x, y));
            bool far = pet.Def.Weapon!.Range > Fix.FromInt(2);
            Entity foe = Sim.SpawnNear(Data.Entities.First(d => d.Id == "novelknight"), 0, GameSim.CellCenter(x + (giant ? 3 : 2) + (far ? 1 : 0), y + (far ? 1 : 0)));
            (foe.Cooldown, foe.Order) = (1_000_000, new Order { Type = OrderType.Hold });
            (pet.Grudge, pet.Anger) = (Sim.Players[0].Allies, 100_000);
        }
        for (int i = 0; i < int.Parse(_args.GetValueOrDefault("wait", "14")); i++) TickOnce();
    }

    /// <summary>One skill of a giant, with units in front of it that only stand there: --boss=bloop --which=0. Use with --film.</summary>
    private void Skill()
    {
        PetDef p = Data.Pets.Kinds.First(k => k.Id == _args.GetValueOrDefault("boss", "bloop"));
        Entity pet = Sim.Settle(p.Index, -1, GameSim.CellCenter(62, 60));
        (string, int, int)[] crowd = [("novelknight", 4, 0), ("otomo_marine", 5, 1), ("otomo_marine", 5, -1), ("ruffian", 3, 2), ("ruffian", 3, -2), ("pebble", 6, 0), ("jailbird", 6, 2), ("rosarian", 7, -2), ("otomo_marine", -4, 1)];
        foreach ((string id, int x, int y) in crowd)
        {
            Entity foe = Sim.SpawnNear(Data.Entities.First(d => d.Id == id), 0, GameSim.CellCenter(62 + x, 60 + y));
            (foe.Cooldown, foe.Order) = (1_000_000, new Order { Type = OrderType.Hold });
        }
        (pet.Grudge, pet.Anger, pet.Cooldown) = (Sim.Players[0].Allies, 100_000, 1_000_000);
        TickOnce();
        int which = int.Parse(_args.GetValueOrDefault("which", "0"));
        for (int i = 0; i < 5; i++) Sim.Graves.Add(new Grave { Pet = pet.Id, At = GameSim.CellCenter(60 + i * 2, 57 + i % 2 * 7) });
        if (p.Skills[which].Kind == SkillKind.Egg)
        {
            // It has to fall first
            pet.Hp = Fix.One;
            foreach (Entity e in Sim.Entities.Where(e => e.Alive && e.Owner == 0 && e.IsUnit)) (e.Cooldown, e.Order) = (0, new Order { Type = OrderType.Attack, Target = pet.Id });
        }
        else Sim.Announce(pet, p.Index, which);
        for (int i = 0; i < int.Parse(_args.GetValueOrDefault("wait", "0")); i++) TickOnce();
    }

    /// <summary>Buildings on their way up, in the air, coming down and on fire, and a tunnel that is used. Use with --film, --play and Justice first.</summary>
    private void Moving()
    {
        Entity Put(string id, int owner, int x, int y, int health = 1000) { Entity e = Sim.PlaceStatic(Data.Entities.First(d => d.Id == id), owner, x, y); e.Hp = e.Def.MaxHp * Fix.FromMilli(health); return e; }
        void Do(CommandType type, Entity e, int x = 0, int y = 0, int target = 0) => _commands.Add(new Command { Player = e.Owner, Type = type, Units = [e.Id], CellX = x, CellY = y, Pos = GameSim.CellCenter(x, y), Target = target });
        int us = Sim.Players[0].Faction == 1 ? 0 : 1, them = 1 - us;
        Entity hq = Put("jus_hq", us, 50, 52), fly = Put("jus_barracks", us, 57, 52), land = Put("jus_factory", us, 62, 55), up = Put("jus_starport", us, 74, 53, 300);
        Put("jus_science", us, 50, 60, 600); Put("jus_ebay", us, 56, 60, 300); Put("jus_armory", us, 62, 60, 200); Put("jus_control", us, 78, 54);
        Entity a = Put("adv_tunnel", them, 52, 67), b = Put("adv_tunnel", them, 72, 67);
        (a.Exit, b.Exit, b.Dug) = (b.Id, a.Id, true);
        Entity[] diggers = [.. Enumerable.Range(0, 8).Select(i => Sim.SpawnNear(Data.Entities.First(d => d.Id == (i % 3 == 0 ? "pebble" : "ruffian")), them, GameSim.CellCenter(56 + i % 4, 66 + i / 4)))];
        foreach (Entity e in new[] { fly, land }) Do(CommandType.Lift, e);
        for (int i = 0; i < 60; i++) TickOnce();
        Do(CommandType.Move, fly, 58, 44);
        Do(CommandType.Land, land, 62, 55);
        TickOnce();
        Do(CommandType.Lift, hq); Do(CommandType.Lift, up);
        foreach (Entity e in diggers) Do(CommandType.Load, e, target: a.Id);
        for (int i = int.Parse(_args.GetValueOrDefault("wait", "0")); i > 0; i--) TickOnce();
        Control.Selection.Add(Sim.Players[0].Faction == 1 ? fly.Id : a.Id);
    }

    /// <summary>Every ability at once, for pictures.</summary>
    private void Effects()
    {
        Entity Put(string id, int owner, int x, int y) { Entity e = Sim.SpawnNear(Data.Entities.First(d => d.Id == id), owner, GameSim.CellCenter(x, y)); e.Cooldown = 1_000_000; e.Order = new Order { Type = OrderType.Hold }; e.Energy = Fix.FromInt(150); return e; }
        if (Sim.Players[0].Faction == 2)
        {
            Put("kronie", 0, 50, 56).Stasis = 1000; Put("ruffian", 1, 54, 56).Stun = 160; Put("novelknight", 1, 57, 56).Stun = 160;
            Put("kronie_timekeeper", 0, 64, 56); Put("kronie", 0, 62, 58); Put("brat", 0, 66, 58); Put("brat_pilot", 0, 64, 53);
            Entity copy = Put("brat", 0, 71, 56); (copy.Phantom, copy.Life) = (true, 1000); copy = Put("kronie", 0, 73, 56); (copy.Phantom, copy.Life) = (true, 1000);
            Entity two = Put("irystocrat_seraph", 0, 77, 56); (two.Forming, two.Shift) = (true, two.Def.BuildTicks / 2);
            Sim.Zones.Add(new Zone { Type = ZoneType.Storm, Left = 60, Pos = GameSim.CellCenter(52, 64), Radius = Fix.FromMilli(1500) }); Put("novelknight", 1, 52, 64); Put("ruffian", 1, 53, 65);
            Sim.Zones.Add(new Zone { Type = ZoneType.Web, Left = 300, Pos = GameSim.CellCenter(60, 64), Radius = Fix.FromInt(2) }); Put("otomo_marine", 1, 60, 64);
            Entity seat = Put("kronie_timekeeper", 0, 78, 66);
            Sim.Zones.Add(new Zone { Type = ZoneType.Recall, Left = 30, Pos = GameSim.CellCenter(68, 64), Radius = Fix.FromMilli(2500), Caller = seat.Id }); Put("brat", 0, 68, 64); Put("kronie", 0, 69, 65);
            foreach ((string id, int x) in new[] { ("brat", 50), ("kronie", 53), ("irystocrat_seraph", 56), ("sanallite_big", 60) }) { Entity hit = Put(id, 0, x, 70); hit.Shield = hit.Def.MaxShield * Fix.FromMilli(500); hit.Hp = hit.Def.MaxHp * Fix.FromMilli(500); }
            Sim.PlaceStatic(Data.Entities.First(d => d.Id == "pro_gate"), 0, 72, 69);
            for (int i = 0; i < int.Parse(_args.GetValueOrDefault("wait", "4")); i++) TickOnce();
            return;
        }
        Put("ruffian", 0, 50, 56).Burrowed = true; Put("pebble_spike", 0, 53, 56).Burrowed = true;
        Put("chattini_wraith", 1, 57, 56).Cloaked = true; Put("otomo_ghost", 1, 61, 56).Cloaked = true;
        Put("grem_mine", 1, 64, 56).Burrowed = true; Put("grem_mine", 1, 66, 56);
        Entity m = Put("rosarian", 1, 70, 56); (m.Matrix, m.MatrixTime) = (Fix.FromInt(250), 1000);
        Put("grem_mech", 0, 75, 56).Lockdown = 1000;
        Put("novelknight", 1, 50, 61).Irradiate = 500; Put("chattini_cruiser", 1, 56, 61).Plague = 500;
        Put("grem", 1, 61, 61).Ensnare = 500; (Entity a, Entity s) = (Put("chattini_valkyrie", 1, 66, 61), Put("otomo_marine", 1, 70, 61)); (a.Acid, a.AcidTime, s.Stim) = (6, 500, 250);
        Entity b = Put("novelite_balloon", 1, 74, 61); b.Blind = true; b.Parasites = 1;
        Put("rosarian_siege", 1, 52, 68); Put("living_page", 0, 57, 68); Put("living_page", 0, 58, 69); Put("otomo_corrupt", 0, 61, 68);
        Sim.Zones.Add(new Zone { Type = ZoneType.Swarm, Left = 900, Pos = GameSim.CellCenter(69, 68), Radius = Fix.FromInt(3) });
        Put("ruffian", 0, 68, 68); Put("novelknight", 0, 70, 67);
        foreach ((string id, int x) in new[] { ("otomo_marine", 56), ("otomo_hellbat", 62) }) { Put("otomo_medic", 1, x - 1, 64); Entity hurt = Put(id, 1, x, 64); hurt.Hp = Fix.FromInt(1); }
        Sim.Zones.Add(new Zone { Type = ZoneType.Nuke, Left = _args.TryGetValue("nuke", out string? n) ? int.Parse(n) : 12, Pos = GameSim.CellCenter(78, 66), Radius = Fix.FromInt(8), Owner = 1 });
        int run = _args.ContainsKey("nuke") ? 24 : 1;
        for (int i = 0; i < run; i++) TickOnce();
    }

    /// <summary>A picture that cannot be taken ends the program instead of leaving it open.</summary>
    private async System.Threading.Tasks.Task Picture(int faction)
    {
        try { await Screenshot(faction); }
        catch (Exception e) { GD.PrintErr(e); GetTree().Quit(1); }
    }

    private async System.Threading.Tasks.Task Screenshot(int faction)
    {
        if (_args.TryGetValue("menu", out string? page))
        {
            if (page == "room")
            {
                HostGame(MapKind.Encore, true, true);
                for (int i = 1; i < 7; i++) Table!.Set(i, Game.Net.SeatKind.Computer, i % 4 - 1, i % 2, i % 4);
                foreach (string text in (string[])["Hello everybody", "One more computer player, or shall we wait for somebody who is a little late?"]) Lan!.Say(text);
                for (int i = 0; i < 10; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            ShowMenu();
            _match.GetChildren().OfType<Menu>().First().Open(page);
            if (_args.ContainsKey("drop"))
            {
                for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);   // until the page has its places
                _match.FindChildren("*", "Button", true, false).OfType<DropDown>().First(d => d.IsVisibleInTree()).EmitSignal(BaseButton.SignalName.Pressed);
            }
            for (int i = 0; i < 90; i++) TickOnce();
        }
        // --lan=menu: a match with others, although only computer players are there. Without "menu" the menu stays closed
        else if (_args.TryGetValue("lan", out string? opened))
        {
            HostGame(MapKind.Quartet, true, true);
            for (int i = 1; i < 4; i++) Table!.Set(i, Game.Net.SeatKind.Computer, i - 1, i / 2, i);
            for (int i = 0; i < 10; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Table!.Begin(5);
            while (!Online || Sim.Tick < 60) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Lan!.Say("Good luck everybody, and may the bigger army win");
            Lan.Pause(true);
            for (int i = 0; i < 20; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (opened == "menu") Hud.TogglePause();
            for (int i = 0; i < 5; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        // --tutorial=6: one of its tasks, after some time that nobody has used
        else if (_args.TryGetValue("tutorial", out string? task))
        {
            StartLesson(int.Parse(_args.GetValueOrDefault("course", "0")));
            Running = false;
            for (int i = int.Parse(_args.GetValueOrDefault("ticks", "900")); i > 0; i--) TickOnce();
            Alpha = 1;
            for (int i = 0; i < 5; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Hud.Lesson!.Go(int.Parse(task));
            if (Course > 0) { for (int i = int.Parse(_args.GetValueOrDefault("after", "10")); i > 0; i--) TickOnce(); for (int i = 0; i < 20; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
            if (_args.ContainsKey("result")) Hud.ShowResult(int.Parse(_args["result"]));
            if (_args.TryGetValue("select", out string? who)) Control.Selection.AddRange(Sim.Entities.Where(e => e.Alive && e.Owner == 0 && e.Def.Id == who).Take(1).Select(e => e.Id));
            if (_args.ContainsKey("build")) Control.Mode = InputMode.BuildMenu;
        }
        else
        {
            // --map=grandlive --players=6 --teams: somewhere else than on the ladder map
            MapKind map = Enum.Parse<MapKind>(_args.GetValueOrDefault("map", "duet"), true);
            StartMatch(new Setup(faction, map != MapKind.Duet ? Setup.Random : _args.ContainsKey("mirror") ? faction : int.Parse(_args.GetValueOrDefault("versus", faction == 0 ? "1" : "0")), !_args.ContainsKey("play"), map, int.Parse(_args.GetValueOrDefault("players", "8")), _args.ContainsKey("teams"), Pets: _args.ContainsKey("pets")));
            Running = false;
            for (int i = int.Parse(_args.GetValueOrDefault("ticks", "2000")); i > 0 && Sim.Winner == -1; i--) TickOnce();
            Alpha = 1;
            // --fight=12: goes on until so many are shooting close to each other, and looks there
            if (_args.TryGetValue("fight", out string? crowd))
                for (Entity[] busy = []; busy.Length < int.Parse(crowd) && Sim.Winner == -1; TickOnce())
                {
                    Entity[] all = [.. Sim.Entities.Where(e => e.Alive && e.IsUnit && e.Cooldown > 0)];
                    busy = all.Length == 0 ? [] : all.Select(a => all.Where(b => (a.Pos - b.Pos).LengthSquared < Fix.FromInt(64)).ToArray()).Where(g => g.Select(e => e.Owner).Distinct().Count() > 1).MaxBy(g => g.Length) ?? [];
                    if (busy.Length > 0) World.Focus(busy.Aggregate(Vector3.Zero, (v, e) => v + World.At(e.Pos)) / busy.Length);
                }
            if (_args.ContainsKey("parade")) Parade();
            if (_args.TryGetValue("focus", out string? f))
            {
                if (f == "army" && Sim.Entities.Where(e => e.Alive && e.IsUnit && e.Windup > 0).OrderBy(e => e.Id).FirstOrDefault() is { } u) World.Focus(World.At(u.Pos));
                else if (f != "army") { float[] v = f.Split(',').Select(float.Parse).ToArray(); World.Focus(new Vector3(v[0], 0, v[1])); }
            }
            if (_args.TryGetValue("zoom", out string? z)) World.Zoom(int.Parse(z));
            if (_args.TryGetValue("spawn", out string? made)) World.Focus(World.At(Sim.SpawnNear(Data.Entities.First(d => d.Id == made), 0, GameSim.CellCenter(26, 98)).Pos));
            if (_args.TryGetValue("select", out string? id)) Control.Selection.AddRange(Sim.Entities.Where(e => e.Alive && e.Owner == int.Parse(_args.GetValueOrDefault("of", "0")) && (e.Def.Id == id || id == "hq" && e.Def.IsHq)).Take(12).Select(e => e.Id));
            // --raid: enemies at the mineral line and at a far outpost, for the alarms
            if (_args.ContainsKey("raid"))
            {
                foreach ((string kind, int owner, int x, int y) in new[] { ("ruffian", 1, 20, 100), ("ruffian", 1, 20, 101), ("pebble", 0, 90, 70), ("otomo_marine", 1, 92, 70) })
                    Sim.SpawnNear(Data.Entities.First(d => d.Id == kind), owner, GameSim.CellCenter(x, y));
                for (int i = 0; i < 60; i++) TickOnce();
            }
            // --raided=1: two enemies at the main building of player 1, on any map
            if (_args.TryGetValue("raided", out string? victim))
            {
                Entity home = Sim.Entities.First(e => e.Alive && e.Owner == int.Parse(victim) && e.Def.IsHq);
                int raider = Enumerable.Range(0, Sim.Players.Length).First(p => Sim.Hostile(p, home.Owner));
                int[] pack = [.. Enumerable.Range(0, 2).Select(_ => Sim.SpawnNear(Data.Entities.First(d => d.Id == "ruffian"), raider, home.Pos).Id)];
                TickOnce();   // so that they see it
                _commands.Add(new Command { Player = raider, Type = CommandType.Attack, Units = pack, Target = home.Id });
                for (int i = 0; i < 60; i++) TickOnce();
            }
            // --replay=600,8000: the replay of what was just played, at the first tick of a match that lasted until the second
            if (_args.TryGetValue("replay", out string? film) && film.Split(',') is [var show, _])
            {
                Archive.Enabled = false;
                WatchReplay(new MatchFile(Describe("replay", ""), Match.Log.Copy(), [], []));
                while (Replay!.Ready < Replay.End / 2) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                JumpTo(int.Parse(show));
                while (Jumping >= 0) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                Held = true;
            }
            // --groups=ruffian*6+jailbird*2,chattini*8: that many of them next to the base, in the groups 1, 2, ...
            if (_args.TryGetValue("groups", out string? teamed))
            {
                foreach ((int n, string[] crew) in teamed.Split(',').Select((g, i) => (i + 1, g.Split('+'))))
                {
                    Control.Selection.Clear();
                    foreach (string[] part in crew.Select(c => c.Split('*')))
                        for (int i = 0; i < int.Parse(part[1]); i++) Control.Selection.Add(Sim.SpawnNear(Data.Entities.First(d => d.Id == part[0]), 0, GameSim.CellCenter(28, 97)).Id);
                    GetViewport().PushInput(new InputEventKey { PhysicalKeycode = Key.Key0 + n, Keycode = Key.Key0 + n, CtrlPressed = true, Pressed = true }, true);
                }
                TickOnce();
            }
            if (_args.ContainsKey("pause")) Hud.TogglePause();
            if (_args.TryGetValue("page", out string? open)) Hud.OpenPage(open);
            if (_args.ContainsKey("result")) Hud.ShowResult(int.Parse(_args["result"]));
            if (_args.ContainsKey("build")) Control.Mode = InputMode.BuildMenu;
            // --rich --keys=Q.Q.E: what a player would press, with a moment after each
            if (_args.ContainsKey("rich")) Sim.Players[0].Minerals = Sim.Players[0].Gas = 5000;
            foreach (string k in _args.GetValueOrDefault("keys", "").Split('.', StringSplitOptions.RemoveEmptyEntries))
            {
                Key key = Enum.Parse<Key>(k);
                GetViewport().PushInput(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = true }, true);
                for (int i = 0; i < 40; i++) TickOnce();
            }
            // --news: a small unit, a big one, a building and an upgrade are ready
            if (_args.ContainsKey("news"))
            {
                foreach ((int x, int y, string color, float weight) in new[] { (29, 95, "7dff9a", 0.2f), (60, 60, "7dff9a", 1f), (30, 60, "6fd3ff", 0.5f), (29, 105, "d29bff", 0.8f) })
                    Hud.Report(GameSim.CellCenter(x, y), new Color(color), weight);
                for (int i = 0; i < int.Parse(_args["news"]); i++) TickOnce();
            }
            // --foe=otomo_marine: an enemy next to the base
            if (_args.TryGetValue("foe", out string? foe)) { Sim.SpawnNear(Data.Entities.First(d => d.Id == foe), 1, GameSim.CellCenter(28, 103)); TickOnce(); }
            // --click=26,98: a right click on that place of the map. --click=ruffian: on the last one of those
            if (_args.TryGetValue("click", out string? place))
            {
                for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                Vector2 at = place.Split(',') is [var cx, var cy] ? World.ToScreen(World.At(new FixVec2(Fix.FromMilli((long)(float.Parse(cx) * 1000)), Fix.FromMilli((long)(float.Parse(cy) * 1000)))))
                    : Sim.Entities.Last(e => e.Alive && e.Def.Id == place && World.Visible_(e)) is var there && there.IsUnit ? World.ToScreen(World.Center(there)) : Sim.Entities.Where(e => e.Alive && e.Def.Id == place).Select(e => World.ToScreen(World.At(e.Pos))).MinBy(v => v.DistanceTo(new Vector2(420, 200)));
                Control._GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = true, Position = at });
                TickOnce();
            }
            if (_args.TryGetValue("mouse", out string? spot) && spot.Split(',') is [var mx, var my]) Control.Pointer = new Vector2(float.Parse(mx), float.Parse(my));
            if (_args.TryGetValue("hover", out string? slot)) Hud.PointAt(slot);
        }
        // --film=20: that many pictures, one frame apart, of what happens next. Start Godot with --fixed-fps 30.
        if (_args.TryGetValue("film", out string? length))
        {
            Running = true;
            for (int i = 0; i < int.Parse(length); i++)
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                if (i % int.Parse(_args.GetValueOrDefault("every", "1")) != 0) continue;   // --every=5: only every fifth of them
                GetViewport().GetTexture().GetImage().SavePng(_args["shot"].Replace(".png", $"_{i:00}.png"));
            }
            GetTree().Quit();
            return;
        }
        for (int i = 0; i < 30; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        // --laser: keep playing until a laser is on screen
        if (_args.ContainsKey("laser"))
        {
            Running = true;
            for (int i = 0; i < 2000 && !World.HasLaser; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        Error err = GetViewport().GetTexture().GetImage().SavePng(_args["shot"]);
        GD.Print($"SHOT {err} fps={Engine.GetFramesPerSecond()}");
        GetTree().Quit();
    }
}
