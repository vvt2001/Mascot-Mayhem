using System;
using System.Linq;
using Game.Sim;
using Godot;

namespace HoloRts;

/// <summary>Title, choice of map and faction, and help, in front of a battle that never ends.</summary>
public partial class Menu(Main main) : PixelLayer
{
    private Control _title = null!, _maps = null!, _factions = null!, _help = null!, _saves = null!, _replays = null!, _settings = null!, _lan = null!, _lessons = null!, _shade = null!, _logo = null!;
    private RoomPage _room = null!;
    /// <summary>The three portraits on each faction card, which take turns through the whole roster.</summary>
    private readonly TextureRect[][] _heroes = [new TextureRect[3], new TextureRect[3], new TextureRect[3]];
    private Texture2D[][] _rosters = [];
    private int _shown = -1;
    private double _time;
    private float _shift = 0.2f;
    /// <summary>Faction of each computer player by its number in the match, when it is an opponent and when it is an ally. This and the rest of the choices are kept while the game runs.</summary>
    private static readonly int[] _foes = [.. Enumerable.Repeat(Setup.Random, 8)], _allies = [.. Enumerable.Repeat(Setup.Random, 8)];
    private static MapKind _map = MapKind.Duet;
    /// <summary>How many may play, if the map has room for so many.</summary>
    private static int _players = 8;
    private static bool _teams, _pets = true;
    /// <summary>One choice for all opponents, and a button for each computer player where there are several.</summary>
    private Control _every = null!, _seats = null!;
    private readonly System.Collections.Generic.List<(Button Seat, int[] Side, int Player)> _bots = [];
    private Button _first = null!;
    /// <summary>The map is chosen to look on, not to play.</summary>
    private bool _watching;

    public Menu() : this(null!) { }

    public override void _Ready()
    {
        base._Ready();
        Layer = 2;
        _rosters = [.. Enumerable.Range(0, main.Data.Factions.Length).Select(f => main.Data.Entities.Where(u => u.Kind == EntityKind.Unit && u.Faction == f && !u.IsWorker && !u.IsLaunched && u.Id is not ("verdict" or "grem_mine" or "living_page"))
            .Select(u => GD.Load<Texture2D>($"res://art/units/{u.Id}_icon.png")).ToArray())];

        Root.AddChild(_shade = Ui.Cover(new ColorRect { Color = new Color("120d2690"), MouseFilter = Control.MouseFilterEnum.Ignore }));
        Root.AddChild(_title = Title());
        Root.AddChild(_maps = Maps());
        Root.AddChild(_factions = Factions());
        Root.AddChild(_help = Help());
        Root.AddChild(_lessons = LessonList());
        Root.AddChild(_saves = new ArchivePage(main, false, () => Open("")) { Visible = false });
        Root.AddChild(_replays = new ArchivePage(main, true, () => Open("")) { Visible = false });
        Root.AddChild(_settings = new SettingsPage(() => Open(""), () => main.ShowMenu("settings")) { Visible = false });
        Root.AddChild(_lan = new SearchPage(main, Open) { Visible = false });
        Root.AddChild(_room = new RoomPage(main, Open) { Visible = false });
        // On the right: in a small window the buttons reach down to the lower left corner.
        Label note = Ui.Text("Fan-made game, not affiliated with COVER Corp.", 1, Colors.White, HorizontalAlignment.Right);
        note.AddThemeStyleboxOverride("normal", new StyleBoxFlat { BgColor = new Color("150f2bb0"), ContentMarginLeft = 5, ContentMarginRight = 4, ContentMarginTop = 1, ContentMarginBottom = 2 });
        _title.AddChild(note);   // first, as the font belongs to its size
        note.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight, Control.LayoutPresetMode.Minsize, 4);
        if (Journal.Crashed != "") _title.AddChild(Notice());
        Open(main.Lan != null ? "room" : "");
    }

    /// <summary>In the upper right corner, until the player has seen it.</summary>
    private static Control Notice()
    {
        PanelContainer panel = Ui.Panel("panel");
        VBoxContainer box = Ui.Column(4);
        panel.AddChild(box);
        box.AddChild(Ui.Text("The game did not close\nproperly the last time", 1, Ui.Gold));
        box.AddChild(Ui.Text("Automatic saves are under LOAD", 1, Ui.Dim));
        HBoxContainer line = Ui.Line(4);
        line.Alignment = BoxContainer.AlignmentMode.Center;
        box.AddChild(line);
        line.AddChild(Ui.Button("LOG FOLDER", Journal.Show, 120));
        line.AddChild(Ui.Button("OK", () => { Journal.Crashed = ""; panel.Visible = false; }, 40));
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight, Control.LayoutPresetMode.Minsize, 6);
        panel.GrowHorizontal = Control.GrowDirection.Begin;
        return panel;
    }

    /// <summary>"maps", "watch", "factions", "help", "saves", "replays", "settings", "lan", "room", "lessons", or anything else for the title.</summary>
    public void Open(string page)
    {
        _watching = page == "watch" || page == "factions" && _watching;
        Control open = page switch { "maps" or "watch" => _maps, "factions" => _factions, "help" => _help, "saves" => _saves, "replays" => _replays, "settings" => _settings, "lan" => _lan, "room" => _room, "lessons" => _lessons, _ => _title };
        if (open != _room && open != _lan) main.LeaveTable();
        if (open == _help) Turn(0);
        foreach (Control c in (Control[])[_title, _maps, _factions, _help, _saves, _replays, _settings, _lan, _room, _lessons]) c.Visible = c == open;
        _shade.Visible = !_title.Visible;
        if (open is ArchivePage or SearchPage or RoomPage) return;   // they know best what to light
        if (open == _factions) { Seat(); _first.GrabFocus(); return; }
        Button[] buttons = [.. open.FindChildren("*", "Button", true, false).OfType<Button>().Where(b => !b.ToggleMode && b is not DropDown)];
        buttons[open == _maps ? (int)_map : open == _lessons ? NextLesson : 0].GrabFocus();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        _time += delta;
        _shift = Mathf.Lerp(_shift, _title.Visible ? 0.2f : 0, 1 - Mathf.Exp(-(float)delta * 5));
        main.World.Focus(Backdrop.View(_time, _shift));
        _logo.Position = new Vector2(_logo.Position.X, Mathf.Round(Mathf.Sin((float)_time * 1.8f) * 2) + 3);
        int turn = (int)(_time / 1.8);
        if (turn == _shown) return;
        _shown = turn;
        for (int f = 0; f < _heroes.Length; f++) for (int i = 0; i < 3; i++) _heroes[f][i].Texture = _rosters[f][(turn + i) % _rosters[f].Length];
    }

    public override void _UnhandledInput(InputEvent ev)
    {
        if (_title.Visible || !ev.IsActionPressed("ui_cancel")) return;
        if (_room.Visible) _room.Leave(); else Open(_factions.Visible ? "maps" : "");
        GetViewport().SetInputAsHandled();
    }

    private Control Title()
    {
        var page = Ui.Cover(new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        var gradient = new Gradient { Colors = [new Color("150f2bf0"), new Color("150f2bc0"), new Color("150f2b00")], Offsets = [0, 0.55f, 1] };
        var dark = new TextureRect { Texture = new GradientTexture2D { Gradient = gradient, Width = 64, Height = 4 }, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = Control.MouseFilterEnum.Ignore };
        page.AddChild(dark);
        dark.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.LeftWide);
        dark.OffsetRight = 420;

        var side = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        page.AddChild(side);
        side.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.LeftWide);
        side.OffsetLeft = 18; side.OffsetRight = 18 + 266;
        VBoxContainer box = Ui.Column(3);
        side.AddChild(box);
        var texture = GD.Load<Texture2D>("res://art/ui/logo.png");
        var hold = new Control { CustomMinimumSize = texture.GetSize() + new Vector2(0, 8), MouseFilter = Control.MouseFilterEnum.Ignore };
        hold.AddChild(_logo = new TextureRect { Texture = texture });
        box.AddChild(hold);
        box.AddChild(Ui.Text($"EARLY ACCESS {Version}", 1, Ui.Gold));
        box.AddChild(Ui.Button("PLAY", () => Open("maps"), 264));
        box.AddChild(Ui.Button("LAN MULTIPLAYER", () => Open("lan"), 264));
        box.AddChild(Pair(("TUTORIAL", () => Open("lessons")), ("WATCH AI VS AI", () => Open("watch"))));
        box.AddChild(Pair(("LOAD", () => Open("saves")), ("REPLAYS", () => Open("replays"))));
        box.AddChild(Pair(("HOW TO PLAY", () => Open("help")), ("SETTINGS", () => Open("settings"))));
        box.AddChild(Ui.Button("QUIT", () => main.GetTree().Quit(), 264));
        return page;
    }

    /// <summary>From project.godot. The last number only counts when it is not zero.</summary>
    private static string Version => ProjectSettings.GetSetting("application/config/version").AsString() is var v && v.EndsWith(".0") ? v[..^2] : v;

    private static Control Pair(params (string Text, System.Action Run)[] two)
    {
        HBoxContainer line = Ui.Line(4);
        line.Alignment = BoxContainer.AlignmentMode.Center;
        foreach ((string text, System.Action run) in two) line.AddChild(Ui.Button(text, run, 130));   // eight lines of them just fit into the smallest window
        return line;
    }

    /// <summary>The first lesson that is not finished yet.</summary>
    private static int NextLesson => Math.Max(0, Array.FindIndex(Lessons, l => !Tutorial.IsFinished(Array.IndexOf(Lessons, l))));

    private static readonly (string Name, string About, string Time)[] Lessons =
    [
        ("BASICS", "New to real-time strategy? Start here", "20 min"),
        ("ADVENT", "Hatch in numbers, spread Gloom, ambush and raid", "15 min"),
        ("JUSTICE", "Bunkers, mines, artillery, and buildings that fly", "15 min"),
        ("PROMISE", "Shields, power, storms, and units no one sees", "15 min"),
        ("CREATURES", "Familiars, Myths, and the gifts they leave", "10 min"),
    ];

    /// <summary>One wide button for every lesson of the tutorial, in any order, in three parts: BASICS, FACTIONS and CREATURES.</summary>
    private Control LessonList()
    {
        var page = Ui.Cover(new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore });
        VBoxContainer box = Ui.Column(6);
        page.AddChild(box);
        box.AddChild(Ui.Text("CHOOSE A TUTORIAL", 2, Ui.Gold));
        for (int i = 0; i < Lessons.Length; i++)
        {
            int course = i;
            (string name, string about, string time) = Lessons[i];
            bool faction = i is >= 1 and <= 3;   // the other two parts have one lesson, which needs no name of its own
            if (i is 0 or 1 or 4) box.AddChild(Ui.Text(faction ? "FACTIONS" : name, 1, Ui.Gold, HorizontalAlignment.Left));
            Button card = Ui.Button("", () => main.StartLesson(course), 350);
            card.CustomMinimumSize = new Vector2(350, faction ? 34 : 26);
            box.AddChild(card);
            HBoxContainer line = Ui.Cover(Ui.Line(8));
            line.MouseFilter = Control.MouseFilterEnum.Ignore;
            line.OffsetLeft = 38; line.OffsetRight = -10;   // the penlight has the left side for itself
            card.AddChild(line);
            Control sign = Ui.Sign(Tutorial.IsFinished(i) ? "done" : "blank");
            sign.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            VBoxContainer words = Ui.Column(1);
            words.MouseFilter = Control.MouseFilterEnum.Ignore;
            words.Alignment = BoxContainer.AlignmentMode.Center;
            words.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            line.AddChild(words);
            if (faction) words.AddChild(Ui.Text(name, 1, Ui.Gold, HorizontalAlignment.Left));
            words.AddChild(Ui.Text(about, 1, new Color("e6e1ff"), HorizontalAlignment.Left));
            line.AddChild(sign);
            line.AddChild(Ui.Text(time, 1, Ui.Dim, HorizontalAlignment.Right));
        }
        box.AddChild(Ui.Button("BACK", () => Open(""), 110));
        return page;
    }

    /// <summary>A card with a picture for every map. A click on one goes on to the factions, or starts the show.</summary>
    private Control Maps()
    {
        var page = Ui.Cover(new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore });
        VBoxContainer box = Ui.Column(10);
        page.AddChild(box);
        box.AddChild(Ui.Text("CHOOSE A MAP", 2, Ui.Gold));
        HBoxContainer row = Ui.Line(6);
        row.Alignment = BoxContainer.AlignmentMode.Center;
        box.AddChild(row);
        row.AddChild(MapCard(MapKind.Duet, "DUET", "A stage for two:\nthree lanes, five\nbases per side"));
        row.AddChild(MapCard(MapKind.Quartet, "QUARTET", "Four corners, and\none hill in the\nmiddle to hold"));
        row.AddChild(MapCard(MapKind.GrandLive, "GRAND LIVE", "Full stage: eight\nplayers, rivals on\nboth sides"));
        row.AddChild(MapCard(MapKind.Encore, "ENCORE", "Grand Live with\nendless resources\nand 1000 supply"));
        VBoxContainer choices = Ui.Column(3);
        box.AddChild(choices);
        choices.AddChild(Ui.Choice("CREATURES", ["ON", "OFF"], _pets ? 0 : 1, i => _pets = i == 0));
        choices.AddChild(Ui.Text("On maps for more than 2 players:", 1, Ui.Dim));
        choices.AddChild(Ui.Choice("PLAYERS", ["2", "4", "6", "FULL"], _players / 2 - 1, i => _players = i * 2 + 2));
        choices.AddChild(Ui.Choice("RULES", ["FREE FOR ALL", "TWO TEAMS"], _teams ? 1 : 0, i => _teams = i == 1));
        box.AddChild(Ui.Button("BACK", () => Open(""), 110));
        return page;
    }

    private Button MapCard(MapKind kind, string name, string about)
    {
        Button card = Ui.Button("", () =>
        {
            _map = kind;
            if (!_watching) { Open("factions"); return; }
            // Two different ones where there are only two, anybody anywhere else
            int all = main.Data.Factions.Length, one = (int)(GD.Randi() % all);
            main.StartMatch(Choice(one, kind == MapKind.Duet ? (one + 1 + (int)(GD.Randi() % (all - 1))) % all : Setup.Random));
        }, 118);
        card.CustomMinimumSize = new Vector2(118, 170);
        card.GetChild<TextureRect>(0).SetAnchorsPreset(Control.LayoutPreset.TopLeft);
        card.GetChild<TextureRect>(0).Position = new Vector2(1, 104);   // the penlight goes next to the name
        VBoxContainer inside = Ui.Cover(Ui.Column(3));
        inside.MouseFilter = Control.MouseFilterEnum.Ignore;
        inside.OffsetTop = 11;
        card.AddChild(inside);
        TextureRect picture = Ui.Picture(Minimap.Portrait(MapData.Of(kind)), 96);
        picture.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        inside.AddChild(picture);
        inside.AddChild(Ui.Text($"{name}  {MapData.PlayersOn(kind)}P", 1, Ui.Gold));
        inside.AddChild(Ui.Text(about, 1, new Color("e6e1ff")));
        return card;
    }

    private Setup Choice(int mine, int theirs, int[]? others = null) => new(mine, theirs, _watching, _map, _players, _teams, Pets: _pets, Others: others);

    /// <summary>How many play on the chosen map.</summary>
    private static int Count => System.Math.Min(_players, MapData.PlayersOn(_map));
    private static bool Ally(int player) => _teams && Count > 2 && player < Count / 2;

    private Control Factions()
    {
        var page = Ui.Cover(new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore });
        VBoxContainer box = Ui.Column(4);   // all of it has to fit into 640 x 360
        page.AddChild(box);
        box.AddChild(Ui.Text("CHOOSE YOUR FACTION", 2, Ui.Gold));
        HBoxContainer choices = Ui.Line(12);
        choices.Alignment = BoxContainer.AlignmentMode.Center;
        box.AddChild(choices);
        choices.AddChild(_every = Ui.Choice("ALL OPPONENTS", [.. Enumerable.Range(0, 4).Select(i => Ui.FactionName(i == 3 ? Setup.Random : i))], 3, i => { System.Array.Fill(_foes, i == 3 ? Setup.Random : i); Light(); }, 224, 82));
        choices.AddChild(Ui.Choice("DIFFICULTY", [.. System.Enum.GetNames<AiLevel>().Select(n => n.ToUpperInvariant())], (int)Main.Level, i => Main.Level = (AiLevel)i, 224, 62));
        HBoxContainer seats = Ui.Line(3);
        seats.Alignment = BoxContainer.AlignmentMode.Center;
        box.AddChild(_seats = seats);
        HBoxContainer row = Ui.Line(6);
        box.AddChild(row);
        row.AddChild(Card(0, "ADVENT", "Escaped prisoners in great numbers", "Hatches whole waves at once\nUnits and buildings heal over time\nBurrowing, ink and curses"));
        row.AddChild(Card(1, "JUSTICE", "Law and order at long range", "Strongest guns and artillery\nRepairs machines and buildings\nBarriers and the Final Verdict"));
        row.AddChild(Card(2, "PROMISE", "Few and strong, led by the Council", "Shields that recharge over time\nBuildings that finish by themselves\nStorms, mind control, Time Stop"));
        box.AddChild(Ui.Button("BACK", () => Open("maps"), 110));
        return page;
    }

    /// <summary>A button for every computer player of the chosen map, with the colour it will have. A click goes on to its next faction, a right click back to the one before.</summary>
    private void Seat()
    {
        foreach (Node n in _seats.GetChildren()) { _seats.RemoveChild(n); n.QueueFree(); }
        _bots.Clear();
        int all = Count;
        int[] colours = Main.SidesOf(new MatchStart(_map, 0, new int[all], Main.TeamsOf(all, _teams), []));
        _every.GetChild<Label>(0).Text = all > 2 ? "ALL OPPONENTS" : "OPPONENT";
        _seats.Visible = all > 2;
        foreach (int[] side in (int[][])[_foes, _allies])
        {
            int[] who = [.. Enumerable.Range(1, all - 1).Where(p => Ally(p) == (side == _allies))];
            if (who.Length == 0) continue;
            Label title = Ui.Text(side == _foes ? "OPPONENTS" : who.Length > 1 ? "  ALLIES" : "  ALLY", 1, Ui.Gold);
            title.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            _seats.AddChild(title);
            foreach (int p in who)
            {
                Button seat = Ui.Turner(66, by => { side[p] = Ui.Next(side[p] + 1, by, 4) - 1; Light(); });
                seat.AddChild(new ColorRect { Color = Ui.Ink, Position = new Vector2(4, 5), Size = new Vector2(7, 10), MouseFilter = Control.MouseFilterEnum.Ignore });
                seat.AddChild(new ColorRect { Color = Ui.Sides[colours[p]], Position = new Vector2(5, 6), Size = new Vector2(5, 8), MouseFilter = Control.MouseFilterEnum.Ignore });
                _seats.AddChild(seat);
                _bots.Add((seat, side, p));
            }
        }
        Light();
    }

    /// <summary>Shows what is chosen. The choice for all is only lit while all opponents have the same.</summary>
    private void Light()
    {
        foreach ((Button seat, int[] side, int p) in _bots) seat.Text = "  " + Ui.FactionName(side[p]);
        int[] foes = [.. Enumerable.Range(1, Count - 1).Where(p => !Ally(p)).Select(p => _foes[p]).Distinct()];
        Button[] options = [.. _every.GetChildren().OfType<Button>()];
        for (int i = 0; i < options.Length; i++) options[i].SetPressedNoSignal(foes.Length == 1 && foes[0] == (i == 3 ? Setup.Random : i));
    }

    private Control Card(int faction, string name, string motto, string traits)
    {
        PanelContainer panel = Ui.Panel($"panel_{main.Data.Factions[faction].Id}", 8);
        VBoxContainer box = Ui.Column(4);
        panel.AddChild(box);
        // The logo of the generation, with the troops in front of its foot
        var top = new Control { CustomMinimumSize = new Vector2(190, 150), MouseFilter = Control.MouseFilterEnum.Ignore };
        box.AddChild(top);
        var logo = GD.Load<Texture2D>($"res://art/ui/logo_{main.Data.Factions[faction].Id}.png");
        top.AddChild(new TextureRect { Texture = logo, Position = new Vector2((190 - logo.GetWidth()) / 2, (110 - logo.GetHeight()) / 2), MouseFilter = Control.MouseFilterEnum.Ignore });
        for (int i = 0; i < 3; i++) { top.AddChild(_heroes[faction][i] = Ui.Picture(null, 72)); _heroes[faction][i].Position = new Vector2(i * 59, 83); }
        box.AddChild(Ui.Text(motto, 1, Ui.Gold));
        box.AddChild(Speech.Vietnamese ? Ui.Text(traits, 1, new Color("e6e1ff")) : Ui.Airy(Ui.Text(traits, 1, new Color("e6e1ff"))));
        if (!Speech.Vietnamese) box.AddChild(new Control { CustomMinimumSize = new Vector2(0, 2) });
        Button play = Ui.Button($"PLAY {name}", () => main.StartMatch(Choice(faction, Setup.Random, [.. Enumerable.Range(0, Count).Select(p => p == 0 ? faction : Ally(p) ? _allies[p] : _foes[p])])));
        box.AddChild(play);
        if (faction == 0) _first = play;
        return panel;
    }

    // ---- How to play ----

    private readonly System.Collections.Generic.List<(Button Tab, Control Page)> _pages = [];
    private PanelContainer _sheet = null!;

    /// <summary>Three pages: what somebody who has played such games before takes for granted, the mouse and the keys, and the words of this one.</summary>
    private Control Help()
    {
        var page = Ui.Cover(new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore });
        VBoxContainer box = Ui.Column(Speech.Vietnamese ? 4 : 6);
        page.AddChild(box);
        box.AddChild(Ui.Text("HOW TO PLAY", 2, Ui.Gold));
        HBoxContainer tabs = Ui.Line(3);
        tabs.Alignment = BoxContainer.AlignmentMode.Center;
        box.AddChild(tabs);
        box.AddChild(_sheet = Ui.Panel("panel", 9));
        var group = new ButtonGroup();
        foreach ((string name, Control sheet) in new[] { ("BASICS", Basics()), ("MOUSE AND KEYS", Controls()), ("WORDS", Glossary()) })
        {
            int n = _pages.Count;
            Button tab = Ui.Option(name, group, n == 0, 110, () => Turn(n));
            tabs.AddChild(tab);
            _sheet.AddChild(sheet);
            _pages.Add((tab, sheet));
        }
        box.AddChild(Ui.Button("BACK", () => Open(""), 110));
        return page;
    }

    private void Turn(int page)
    {
        for (int i = 0; i < _pages.Count; i++) { _pages[i].Page.Visible = i == page; _pages[i].Tab.SetPressedNoSignal(i == page); }
        // As big as the biggest, so that the tabs stay where they are
        _sheet.CustomMinimumSize = _pages.Select(p => p.Page.GetCombinedMinimumSize()).Aggregate((a, b) => a.Max(b)) + new Vector2(18, 18);
    }

    private Control Basics()
    {
        FactionDef f = main.Data.Factions[1];
        Control Art(string path, int size = 28) => Ui.Picture(GD.Load<Texture2D>($"res://art/{path}.png"), size);
        Control Small(int entity) => Art(Console.PictureOf(main.Data.Entities[entity], "small"));
        VBoxContainer page = Ui.Column(8);
        HBoxContainer two = Ui.Line(14);
        page.AddChild(two);
        two.AddChild(List(
            (Ui.Keys("@left"), "Left click: select a unit or building.\nIts orders appear at the lower right."),
            (Ui.Keys("@right"), "Right click: give an order. The target\ndecides: move, harvest or attack."),
            (Small(f.Worker), "Workers harvest Penlight and Kirameki.\nMore workers bring in more of both."),
            (Art("hud/res_penlight", 14), "Spend Penlight as it comes in, on\nworkers, buildings and soldiers.")));
        two.AddChild(List(
            (Art("hud/res_supply", 14), "Every unit uses Supply. Raise it\nbefore you reach the limit."),
            (Ui.Keys("A then @left"), "Attack: move and fight on the way.\nAfter a right click they only move."),
            (Art("ui/badge_sight", 11), "You only see around your own units and\nbuildings. Send a scout to the enemy."),
            (Small(f.Hq), "Destroy every enemy building to win.\nKeep training at home while you fight.")));
        page.AddChild(Ui.Text("Sleeping creatures guard gifts. Beat one, then pick up the box it drops. When a Myth marks the ground, leave the mark.", 1, new Color("ffe9a8")));
        page.AddChild(Ui.Text("In a match, rest the mouse on a button to see its effect, its cost and its key.\nNew to real-time strategy? The TUTORIAL teaches all of this step by step.", 1, Ui.Dim));
        return page;

        static Control List(params (Control Picture, string Text)[] lines)
        {
            var grid = new GridContainer { Columns = 2 };
            grid.AddThemeConstantOverride("h_separation", 8);
            grid.AddThemeConstantOverride("v_separation", 8);
            foreach ((Control picture, string text) in lines)
            {
                var hold = new CenterContainer { CustomMinimumSize = new Vector2(30, 30) };
                hold.AddChild(picture);
                grid.AddChild(hold);
                Label l = Ui.Text(text, 1, new Color("e6e1ff"), HorizontalAlignment.Left);
                l.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
                grid.AddChild(l);
            }
            return grid;
        }
    }

    private Control Controls()
    {
        HBoxContainer row = Ui.Line(12);
        row.AddChild(Keys(("@left", "Select"), ("@left @box", "Drag a box: select all inside"), ("@left @twice", "Select all of its kind"), ("Shift + @left", "Add or remove one"), ("@right", "Move, attack, harvest"),
            ("A then @left", "Attack, fight on the way"), ("@wheel @around", "Hold and drag: move the camera"), ("@wheel @turn", "Zoom in and out"), ("@edge", "At the edge: move the camera")));
        row.AddChild(Keys(("@arrows", "Move the camera"), ("Backspace", "Go to your base"), ("Space", "Go to the last alert"), ("Ctrl + 1", "Form group 1 (keys 1 to 0)"), ("Shift + 1", "Add to group 1"), ("1", "Select group 1"), ("1 then 1", "Go to group 1"), ("Enter", "Chat in LAN matches")));
        row.AddChild(Keys(("B", "Basic buildings"), ("V", "Advanced buildings"), ("S", "Stop"), ("H", "Hold position"), ("P", "Patrol"), ("Shift", "Queue orders"), ("F1", "List of creatures"), ("F2", "Call the Ancient One"), ("Esc", "Cancel, menu"), ("F5", "Quick save"), ("F11", "Full screen")));
        return row;
    }

    private Control Glossary()
    {
        HBoxContainer two = Ui.Line(12);
        string[] texts = [.. Words.All.Select(w => Ui.BrokenRaw($"{Speech.In(w.Name)}  {Words.About(w, main.Data, -1)}", Speech.Vietnamese ? 276 : 258))];
        // Both columns about as high
        int Lines(int from, int to) => texts[from..to].Sum(t => t.Count(c => c == '\n') + 1);
        int half = Enumerable.Range(1, texts.Length - 1).MinBy(n => Math.Max(Lines(0, n), Lines(n, texts.Length)));
        for (int side = 0; side < 2; side++)
        {
            VBoxContainer list = Ui.Column(Speech.Vietnamese ? 2 : 4);   // its letters are taller
            two.AddChild(list);
            for (int n = side * half; n < (side == 0 ? half : texts.Length); n++)
            {
                Word w = Words.All[n];
                HBoxContainer line = Ui.Line(5);
                list.AddChild(line);
                var hold = new CenterContainer { CustomMinimumSize = new Vector2(16, 0), SizeFlagsVertical = Control.SizeFlags.ShrinkBegin };
                line.AddChild(hold);
                if (w.Icon != "") hold.AddChild(Ui.Picture(GD.Load<Texture2D>($"res://art/{w.Icon}.png"), 16));
                VBoxContainer text = Ui.Column(0);
                line.AddChild(text);
                // The text begins next to the word, and goes on below it
                string name = Speech.In(w.Name);
                string[] lines = texts[n].Split('\n', 2);
                HBoxContainer first = Ui.Line(7);
                text.AddChild(first);
                first.AddChild(Ui.Text(w.Name, 1, Words.Lit, HorizontalAlignment.Left));
                first.AddChild(Written(lines[0][(name.Length + 2)..]));
                if (lines.Length > 1) text.AddChild(Written(lines[1]));
            }
        }
        return two;

        // In the language of the player already
        static Label Written(string t) { Label l = Ui.Text(t, 1, new Color("e6e1ff"), HorizontalAlignment.Left); l.AutoTranslateMode = AutoTranslateModeEnum.Disabled; return l; }
    }

    private static Control Keys(params (string Keys, string Does)[] keys)
    {
        var grid = new GridContainer { Columns = 2, SizeFlagsVertical = Control.SizeFlags.ShrinkBegin };
        grid.AddThemeConstantOverride("h_separation", 6);
        grid.AddThemeConstantOverride("v_separation", 4);
        foreach ((string key, string does) in keys)
        {
            HBoxContainer press = Ui.Keys(key);
            press.Alignment = BoxContainer.AlignmentMode.End;
            press.CustomMinimumSize = new Vector2(0, 16);
            grid.AddChild(press);
            grid.AddChild(Ui.Text(does, 1, Colors.White, HorizontalAlignment.Left));
        }
        return grid;
    }
}
