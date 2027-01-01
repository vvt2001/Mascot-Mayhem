using System;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Game.Net;
using Game.Sim;
using Godot;

namespace HoloRts;

/// <summary>Games in the same network: a list of those that are open, a way in by address, and a table of one's own.</summary>
public partial class SearchPage(Main main, Action<string> open) : CenterContainer
{
    private LineEdit _name = null!, _address = null!;
    private VBoxContainer _list = null!;
    private Label _state = null!, _none = null!;
    private Button _host = null!, _join = null!;
    private Finder? _finder;
    private Task<Link>? _calling;
    private CancellationTokenSource? _stop;
    private Found[] _shown = [];
    private const int Wide = 400;
    private static readonly Color Bad = new("ff9a80");

    public SearchPage() : this(null!, _ => { }) { }

    /// <summary>What went wrong the last time, for the next look at this page.</summary>
    public void Tell(string text) { _state.Text = Ui.Broken(text, Wide - 10); _state.AddThemeColorOverride("font_color", Bad); }
    private void Busy(string text) { _state.Text = text; _state.AddThemeColorOverride("font_color", Ui.Gold); }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        VBoxContainer box = Ui.Column(6);
        AddChild(box);
        box.AddChild(Ui.Text("LAN MULTIPLAYER", 2, Ui.Gold));
        box.AddChild(Ui.Text("For players on the same local network, each on their own computer", 1, Ui.Dim));

        PanelContainer panel = Ui.Panel("panel", 9);
        box.AddChild(panel);
        VBoxContainer inside = Ui.Column(6);
        panel.AddChild(inside);
        HBoxContainer name = Ui.Line(6);
        inside.AddChild(name);
        name.AddChild(Ui.Text("YOUR NAME", 1, Ui.Gold));
        name.AddChild(_name = new LineEdit { Text = Main.PlayerName, PlaceholderText = Wire.NoName, MaxLength = Wire.NameLength, CustomMinimumSize = new Vector2(130, 20) });
        Hud.Fold(_name);
        _name.TextChanged += _ => Main.PlayerName = _name.Text;
        _name.TextSubmitted += _ => _host.GrabFocus();

        inside.AddChild(Ui.Text("OPEN GAMES", 1, Ui.Gold, HorizontalAlignment.Left));
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(Wide, 116), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        inside.AddChild(scroll);
        scroll.AddChild(_list = Ui.Column(2));
        _list.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _none = Ui.Text("\nLooking for games...\n\nIs your friend hosting, but the game does not appear here? Allow it\nthrough the Windows firewall on the host's computer, for private and\npublic networks. Or enter the address shown in the host's lobby.", 1, Ui.Dim);
        Ui.Airy(_none);
        _list.AddChild(_none);

        HBoxContainer line = Ui.Line(6);
        inside.AddChild(line);
        line.AddChild(Ui.Text("ADDRESS", 1, Ui.Gold));
        line.AddChild(_address = new LineEdit { Text = Settings.Get("lan", "address", ""), PlaceholderText = "192.168.1.5", MaxLength = 60, CustomMinimumSize = new Vector2(170, 20) });
        _address.TextSubmitted += _ => Join();
        line.AddChild(_join = Ui.Button("JOIN", Join, 90));

        box.AddChild(_state = Ui.Text("", 1, Bad));
        HBoxContainer below = Ui.Line(8);
        below.Alignment = BoxContainer.AlignmentMode.Center;
        box.AddChild(below);
        below.AddChild(_host = Ui.Button("HOST GAME", Host, 170));
        below.AddChild(Ui.Button("BACK", () => open(""), 110));
        VisibilityChanged += Turned;
        Turned();
    }

    private void Turned()
    {
        if (!IsVisibleInTree()) { Quiet(); return; }
        if (_finder != null) return;
        try { _finder = new Finder(Archive.Rules); }
        catch (SocketException e) { Journal.Trouble("while looking for games", e); Tell("No network connection"); }
        _host.GrabFocus();
    }

    /// <summary>No questions into the network while nobody looks at the answers.</summary>
    private void Quiet()
    {
        _finder?.Dispose();
        _finder = null;
        _stop?.Cancel();
        // Whoever answers after all is not wanted any more
        _calling?.ContinueWith(t => t.Result.Close(), TaskContinuationOptions.OnlyOnRanToCompletion);
        (_calling, _stop) = (null, null);
        if (_state != null && main.Lan == null) _state.Text = "";
    }

    public override void _ExitTree() => Quiet();

    private void Host()
    {
        if (main.HostGame(RoomPage.Map, RoomPage.Pets, RoomPage.Teams) is { Length: > 0 } why) Tell(why); else open("room");
    }

    private void Join() { string to = _address.Text.Trim(); if (to == "") { Tell("Enter the address shown in the host's lobby"); return; } Settings.Set("lan", "address", to); Call(to); }

    private void Call(string address)
    {
        if (_calling != null) return;
        main.LeaveTable();
        Busy($"Connecting to {address}...");
        _stop = new CancellationTokenSource();
        _calling = LanClient.Connect(address, 5000, _stop.Token);
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        if (_finder != null) { _finder.Pump(); List(_finder.Games); }
        _join.Disabled = _calling != null || main.Lan != null;
        if (_calling is { IsCompleted: true } done)
        {
            _calling = null;
            if (done.IsCompletedSuccessfully) main.JoinGame(done.Result);
            else if (done.Exception?.InnerException is FormatException e) Tell(e.Message);
            else Tell("No answer. Check that the lobby is open, and that the host's firewall allows the game");
        }
        if (main.Lan is not { } lan) return;
        if (!lan.Open) { string why = lan.Trouble; main.LeaveTable(); Tell(why); }
        else if (lan.Welcome && lan.Room != null) { _state.Text = ""; open("room"); }
    }

    private void List(Found[] games)
    {
        if (games.SequenceEqual(_shown)) return;
        _shown = games;
        bool lit = GetViewport().GuiGetFocusOwner() is { } f && _list.IsAncestorOf(f);
        foreach (Node n in _list.GetChildren()) if (n != _none) { _list.RemoveChild(n); n.QueueFree(); }
        _none.Visible = games.Length == 0;
        foreach (Found g in games)
        {
            string why = !g.Fits ? $"VERSION {g.Version}" : g.Playing ? "PLAYING" : g.Taken >= g.Seats ? "FULL" : "";
            HBoxContainer row = Ui.Line(6);
            _list.AddChild(row);
            Label name = Ui.Text(g.Name, 1, why == "" ? Colors.White : Ui.Dim, HorizontalAlignment.Left);
            name.CustomMinimumSize = new Vector2(150, 0);
            row.AddChild(name);
            Label map = Ui.Text(Archive.MapName(g.Map), 1, Ui.Dim, HorizontalAlignment.Left);
            map.CustomMinimumSize = new Vector2(78, 0);
            row.AddChild(map);
            Label seats = Ui.Text($"{g.Taken} of {g.Seats}", 1, Ui.Dim, HorizontalAlignment.Left);
            seats.CustomMinimumSize = new Vector2(42, 0);
            row.AddChild(seats);
            Button join = Ui.Button(why == "" ? "JOIN" : why, () => Call(g.At.ToString()), 104);
            join.Disabled = why != "";
            row.AddChild(join);
        }
        if (lit) _host.GrabFocus();
    }
}

/// <summary>The table before a match: who sits where, with which faction, and on which map. Whatever is shown comes from the host.</summary>
public partial class RoomPage(Main main, Action<string> open) : CenterContainer
{
    /// <summary>What the host chose the last time, kept while the game runs.</summary>
    internal static MapKind Map = MapKind.Duet;
    internal static bool Pets = true, Teams = true;

    private sealed record Row(Control Whole, Button Who, Label Ping, Button Faction, Button Team, Button Level, Label State, Button Away);
    private readonly Row[] _rows = new Row[8];
    private Label _title = null!, _about = null!, _trouble = null!, _said = null!;
    private TextureRect _picture = null!;
    private Button _map = null!, _pets = null!, _rules = null!, _go = null!, _add = null!;
    private Label _free = null!;
    private LineEdit _line = null!;
    private MapKind? _drawn;
    private string _addresses = "";
    private const int Said = 4, Wide = 362, Side = 206;

    private static readonly Color Good = new("8fffb0");

    public RoomPage() : this(null!, _ => { }) { }

    private bool Hosting => main.Table != null;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        VBoxContainer box = Ui.Column(6);
        AddChild(box);
        box.AddChild(_title = Ui.Text("", 2, Ui.Gold));
        HBoxContainer two = Ui.Line(6);
        box.AddChild(two);
        VBoxContainer left = Ui.Column(5), right = Ui.Column(5);
        two.AddChild(left);
        two.AddChild(right);

        PanelContainer seats = Ui.Panel("panel", 7);
        left.AddChild(seats);
        VBoxContainer rows = Ui.Column(1);
        rows.CustomMinimumSize = new Vector2(Wide, 8 * 21 - 1);
        seats.AddChild(rows);
        for (int i = 0; i < _rows.Length; i++) { _rows[i] = MakeRow(i); rows.AddChild(_rows[i].Whole); }
        HBoxContainer more = Ui.Line(8);
        more.CustomMinimumSize = new Vector2(0, 20);
        rows.AddChild(more);
        more.AddChild(_add = Ui.Turner(134, _ => main.Table?.Add()));
        _add.Text = "ADD COMPUTER";
        more.AddChild(_free = Ui.Text("", 1, Ui.Dim));
        _free.VerticalAlignment = VerticalAlignment.Center;
        _free.CustomMinimumSize = new Vector2(0, 20);

        PanelContainer talk = Ui.Panel("panel", 7);
        left.AddChild(talk);
        VBoxContainer chat = Ui.Column(3);
        talk.AddChild(chat);
        chat.AddChild(_said = Ui.Text("", 1, new Color("e6e1ff"), HorizontalAlignment.Left));
        _said.CustomMinimumSize = new Vector2(Wide, Said * 12);
        _said.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        _said.VerticalAlignment = VerticalAlignment.Bottom;
        chat.AddChild(_line = new LineEdit { MaxLength = Wire.TextLength, PlaceholderText = "Message to all players", CustomMinimumSize = new Vector2(Wide, 20), KeepEditingOnTextSubmit = true });
        Hud.Fold(_line);
        _line.TextSubmitted += text => { if (Wire.Clean(text, Wire.TextLength).Trim() is { Length: > 0 } said) main.Lan?.Say(said); _line.Clear(); };

        PanelContainer map = Ui.Panel("panel", 7);
        right.AddChild(map);
        map.SizeFlagsVertical = SizeFlags.ExpandFill;
        VBoxContainer what = Ui.Column(2);
        what.CustomMinimumSize = new Vector2(Side, 0);
        map.AddChild(what);
        what.AddChild(_picture = Ui.Picture(null, 96));
        _picture.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        what.AddChild(_map = Ui.Turner(150, by => Change(by, 0, 0)));
        what.AddChild(_pets = Ui.Turner(150, by => Change(0, by, 0)));
        what.AddChild(_rules = Ui.Turner(150, by => Change(0, 0, by)));
        what.AddChild(_about = Ui.Text("", 1, Ui.Dim));
        right.AddChild(_trouble = Ui.Text("", 1, new Color("ffb27a")));
        _trouble.CustomMinimumSize = new Vector2(Side, 24);
        _trouble.VerticalAlignment = VerticalAlignment.Center;
        right.AddChild(_go = Ui.Button("", Go, 200));
        right.AddChild(Ui.Button("LEAVE", Leave, 200));
        VisibilityChanged += Turned;
        Turned();
    }

    private void Turned()
    {
        if (!IsVisibleInTree()) return;
        _go.GrabFocus();
        // To ask for the network cards takes a moment
        if (Hosting) Task.Run(LanHost.Addresses).ContinueWith(t => _addresses = string.Join("\n", t.Result.Take(3).Select(a => $"{a.Address} ({Short(a.Network)})")), TaskContinuationOptions.OnlyOnRanToCompletion);

        static string Short(string name) => Wire.Clean(name, 40) is var n && n.Length > 14 ? n[..13].TrimEnd() + "." : n;
    }

    private Row MakeRow(int i)
    {
        HBoxContainer line = Ui.Line(3);
        line.CustomMinimumSize = new Vector2(0, 20);
        var who = new Button { Disabled = true, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(134, 20), ClipText = true };
        Button faction = Ui.Turner(72, by => Faction(i, by)), team = Ui.Turner(56, _ => Team(i)), level = Ui.Turner(64, by => Level(i, by)), away = Ui.Turner(20, _ => main.Table?.Set(i, SeatKind.Open));
        away.Text = "X";

        Label ping = Ui.Text("", 1, Ui.Dim, HorizontalAlignment.Right), state = Ui.Text("", 1, Good);
        ping.MouseFilter = MouseFilterEnum.Ignore;
        who.AddChild(ping);
        ping.Position = new Vector2(84, 4);
        ping.Size = new Vector2(46, 12);
        who.Alignment = HorizontalAlignment.Left;
        state.CustomMinimumSize = new Vector2(64, 20);
        state.VerticalAlignment = VerticalAlignment.Center;
        foreach (Control c in (Control[])[who, faction, team, level, state, away]) line.AddChild(c);
        return new Row(line, who, ping, faction, team, level, state, away);
    }

    // ---- What the buttons do ----

    private Seat? At(int i) => main.Lan?.Room is { } r && (uint)i < r.Seats.Length ? r.Seats[i] : null;


    private void Faction(int i, int by) { if (At(i) is { } s) Put(i, s with { Faction = Ui.Next(s.Faction + 1, by, 4) - 1 }); }
    private void Team(int i) { if (At(i) is { } s) Put(i, s with { Team = 1 - s.Team }); }
    private void Level(int i, int by) { if (At(i) is { } s) Put(i, s with { Level = Ui.Next(s.Level, by, Enum.GetValues<AiLevel>().Length) }); }

    private void Put(int i, Seat s)
    {
        if (i == main.Lan!.You) main.Lan.Choose(s.Faction, s.Team, s.Ready);
        else if (s.Kind == SeatKind.Computer) main.Table?.Set(i, s.Kind, s.Faction, s.Team, s.Level);
    }

    private void Change(int map, int pets, int rules)
    {
        if (!Hosting || main.Lan?.Room is not { } r) return;
        MapKind to = r.Map;
        if (map != 0) do to = (MapKind)Ui.Next((int)to, map, Enum.GetValues<MapKind>().Length); while (MapData.PlayersOn(to) < r.Persons);   // where everybody finds a seat
        if (main.Table!.Change(to, r.Pets ^ pets != 0, r.Teams ^ rules != 0)) (Map, Pets, Teams) = (to, r.Pets ^ pets != 0, r.Teams ^ rules != 0);
    }

    private void Go()
    {
        if (Hosting) { if (main.Table!.Begin((ulong)GD.Randi() << 32 | GD.Randi()) is { Length: > 0 } why) Set(_trouble, why); }
        else if (main.Lan is { } lan && At(lan.You) is { } s) lan.Choose(s.Faction, s.Team, !s.Ready);
    }

    public void Leave() { main.LeaveTable(); open("lan"); }

    // ---- What is shown ----

    private static void Set(Label l, string text) { if (l.Text != text) l.Text = text; }
    private static void Set(Button b, string text, bool can) { if (b.Text != text) b.Text = text; if (b.Disabled == can) b.Disabled = !can; }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        if (main.Lan is not { } lan) { open("lan"); return; }
        if (!lan.Open) { string why = lan.Trouble; main.LeaveTable(); open("lan"); (GetParent().GetChildren().OfType<SearchPage>().FirstOrDefault())?.Tell(why); return; }
        if (lan.Room is not { } room) return;
        bool host = Hosting, teams = room.Teams && room.Seats.Length > 2;
        Set(_title, room.Name.ToUpperInvariant());
        for (int i = 0; i < _rows.Length; i++) ShowRow(i, i < room.Seats.Length ? room.Seats[i] : null, lan.You, host, teams);
        int free = room.Seats.Count(s => s.Kind == SeatKind.Open);
        _add.Visible = host && free > 0;
        Set(_free, free == 0 ? "" : free == 1 ? "1 open seat" : $"{free} open seats");
        // The button that was pressed last may be gone with its row
        if (host && GetViewport().GuiGetFocusOwner() == null) (_add.Visible ? _add : _rows[lan.You].Faction).GrabFocus();

        if (_drawn != room.Map) { _drawn = room.Map; _picture.Texture = Minimap.Portrait(MapData.Of(room.Map)); }
        Set(_map, $"{Archive.MapName(room.Map).ToUpperInvariant()}  {MapData.PlayersOn(room.Map)}P", host);
        Set(_pets, room.Pets ? "CREATURES: ON" : "CREATURES: OFF", host);
        Set(_rules, room.Teams ? "TWO TEAMS" : "FREE FOR ALL", host);
        _pets.Visible = _rules.Visible = room.Seats.Length > 2;
        Set(_about, host ? _addresses == "" ? "" : $"Other players see this lobby in their\nlist, or enter the address:\n{_addresses}" : "The host chooses the map");

        Seat? me = At(lan.You);
        string trouble = room.Trouble;
        Set(_go, host ? "START" : me?.Ready == true ? "CANCEL READY" : "READY", host ? trouble == "" && !room.Playing : !room.Playing);
        Set(_trouble, Ui.Broken(room.Playing ? "Match in progress" : host ? trouble : me?.Ready == true ? trouble == "" ? "Waiting for the host to start" : trouble : "Choose your faction, then press READY", Side));
        string[] lines = [.. main.Talk.TakeLast(Said + 2).SelectMany(t => Ui.BrokenRaw(t.Who == "" ? $"* {Speech.In(t.Text)}" : $"{t.Who}: {t.Text}", Wide - 4).Split('\n')).TakeLast(Said)];
        Set(_said, string.Join("\n", lines));
    }

    private void ShowRow(int i, Seat? s, int you, bool host, bool teams)
    {
        Row r = _rows[i];
        r.Whole.Visible = s is { Taken: true };
        if (s is not { Taken: true }) return;
        bool person = s.Kind == SeatKind.Person, mine = i == you, computer = s.Kind == SeatKind.Computer, change = mine || host && computer;
        Set(r.Who, computer ? "Computer" : s.Name, false);
        r.Who.AddThemeColorOverride("font_disabled_color", mine ? Ui.Gold : person ? Colors.White : Ui.Dim);
        Set(r.Ping, person && !mine && s.Ping > 0 ? $"{s.Ping} ms" : "");

        Set(r.Faction, Ui.FactionName(s.Faction), change);
        r.Faction.AddThemeColorOverride("font_disabled_color", s.Faction < 0 ? Ui.Dim : Ui.FactionColor(s.Faction));
        r.Team.Visible = teams;
        Set(r.Team, s.Team == 0 ? "TEAM 1" : "TEAM 2", change);
        r.Team.AddThemeColorOverride("font_disabled_color", Ui.Dim);
        r.Level.Visible = computer;
        Set(r.Level, ((AiLevel)Math.Clamp(s.Level, 0, 3)).ToString().ToUpperInvariant(), host);
        r.Level.AddThemeColorOverride("font_disabled_color", Ui.Dim);
        r.State.Visible = person;
        Set(r.State, s.Ready ? "READY" : "...");
        r.Away.Visible = host && !mine;
        r.Away.TooltipText = person ? "Kick" : "Remove";
    }
}
