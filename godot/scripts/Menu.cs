using System.Linq;
using Game.Sim;
using Godot;

namespace HoloRts;

/// <summary>Title, choice of map and faction, and help, in front of a battle that never ends.</summary>
public partial class Menu(Main main) : PixelLayer
{
    private Control _title = null!, _maps = null!, _factions = null!, _help = null!, _saves = null!, _replays = null!, _settings = null!, _shade = null!, _logo = null!;
    /// <summary>The three portraits on each faction card, which take turns through the whole roster.</summary>
    private readonly TextureRect[][] _heroes = [new TextureRect[3], new TextureRect[3], new TextureRect[3]];
    private Texture2D[][] _rosters = [];
    private int _shown = -1;
    private double _time;
    private float _shift = 0.2f;
    /// <summary>Faction of the computer players. This and the rest of the choices are kept while the game runs.</summary>
    private static int _opponent = Setup.Random;
    private static MapKind _map = MapKind.Duet;
    /// <summary>How many may play, if the map has room for so many.</summary>
    private static int _players = 8;
    private static bool _teams, _pets = true;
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
        Root.AddChild(_saves = new ArchivePage(main, false, () => Open("")) { Visible = false });
        Root.AddChild(_replays = new ArchivePage(main, true, () => Open("")) { Visible = false });
        Root.AddChild(_settings = new SettingsPage(() => Open("")) { Visible = false });
        // On the right: in a small window the buttons reach down to the lower left corner.
        Label note = Ui.Text("Fan-made game, not affiliated with COVER Corp.", 1, Colors.White, HorizontalAlignment.Right);
        note.AddThemeStyleboxOverride("normal", new StyleBoxFlat { BgColor = new Color("150f2bb0"), ContentMarginLeft = 5, ContentMarginRight = 4, ContentMarginTop = 1, ContentMarginBottom = 2 });
        _title.AddChild(note);   // first, as the font belongs to its size
        note.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight, Control.LayoutPresetMode.Minsize, 4);
        if (Journal.Crashed != "") _title.AddChild(Notice());
        Open("");
    }

    /// <summary>In the upper right corner, until the player has seen it.</summary>
    private static Control Notice()
    {
        PanelContainer panel = Ui.Panel("panel");
        VBoxContainer box = Ui.Column(4);
        panel.AddChild(box);
        box.AddChild(Ui.Text("The game did not close\nproperly the last time", 1, Ui.Gold));
        box.AddChild(Ui.Text("LOAD has the automatic saves", 1, Ui.Dim));
        HBoxContainer line = Ui.Line(4);
        line.Alignment = BoxContainer.AlignmentMode.Center;
        box.AddChild(line);
        line.AddChild(Ui.Button("LOG FOLDER", Journal.Show, 90));
        line.AddChild(Ui.Button("OK", () => { Journal.Crashed = ""; panel.Visible = false; }, 40));
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight, Control.LayoutPresetMode.Minsize, 6);
        panel.GrowHorizontal = Control.GrowDirection.Begin;
        return panel;
    }

    /// <summary>"maps", "watch", "factions", "help", "saves", "replays", "settings", or anything else for the title.</summary>
    public void Open(string page)
    {
        _watching = page == "watch" || page == "factions" && _watching;
        Control open = page switch { "maps" or "watch" => _maps, "factions" => _factions, "help" => _help, "saves" => _saves, "replays" => _replays, "settings" => _settings, _ => _title };
        if (open == _help) Turn(0);
        foreach (Control c in (Control[])[_title, _maps, _factions, _help, _saves, _replays, _settings]) c.Visible = c == open;
        _shade.Visible = !_title.Visible;
        if (open is ArchivePage) return;   // it knows best what to light
        Button[] buttons = [.. open.FindChildren("*", "Button", true, false).OfType<Button>().Where(b => !b.ToggleMode)];
        buttons[open == _maps ? (int)_map : 0].GrabFocus();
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
        Open(_factions.Visible ? "maps" : "");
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
        VBoxContainer box = Ui.Column(5);
        side.AddChild(box);
        var texture = GD.Load<Texture2D>("res://art/ui/logo.png");
        var hold = new Control { CustomMinimumSize = texture.GetSize() + new Vector2(0, 8), MouseFilter = Control.MouseFilterEnum.Ignore };
        hold.AddChild(_logo = new TextureRect { Texture = texture });
        box.AddChild(hold);
        box.AddChild(Ui.Text($"EARLY ACCESS {Version}", 1, Ui.Gold));
        box.AddChild(Ui.Button("PLAY", () => Open("maps"), 220));
        box.AddChild(Pair(("TUTORIAL", main.StartTutorial), ("WATCH AI VS AI", () => Open("watch"))));
        box.AddChild(Pair(("LOAD", () => Open("saves")), ("REPLAYS", () => Open("replays"))));
        box.AddChild(Pair(("HOW TO PLAY", () => Open("help")), ("SETTINGS", () => Open("settings"))));
        box.AddChild(Ui.Button("QUIT", () => main.GetTree().Quit(), 220));
        return page;
    }

    /// <summary>From project.godot. The last number only counts when it is not zero.</summary>
    private static string Version => ProjectSettings.GetSetting("application/config/version").AsString() is var v && v.EndsWith(".0") ? v[..^2] : v;

    private static Control Pair(params (string Text, System.Action Run)[] two)
    {
        HBoxContainer line = Ui.Line(4);
        line.Alignment = BoxContainer.AlignmentMode.Center;
        foreach ((string text, System.Action run) in two) line.AddChild(Ui.Button(text, run, 108));
        return line;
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
        row.AddChild(MapCard(MapKind.Duet, "DUET", "Ladder map with\nthree lanes and\nfive bases each"));
        row.AddChild(MapCard(MapKind.Quartet, "QUARTET", "A corner for each\nand one hill\nin the middle"));
        row.AddChild(MapCard(MapKind.GrandLive, "GRAND LIVE", "The big melee:\nneighbours on\nboth sides"));
        row.AddChild(MapCard(MapKind.Encore, "ENCORE", "Grand Live where\nPenlight never\nruns out"));
        VBoxContainer choices = Ui.Column(3);
        box.AddChild(choices);
        choices.AddChild(Ui.Choice("PETS", ["ON", "OFF"], _pets ? 0 : 1, i => _pets = i == 0));
        choices.AddChild(Ui.Text("On maps for more than two", 1, Ui.Dim));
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

    private Setup Choice(int mine, int theirs) => new(mine, theirs, _watching, _map, _players, _teams, Pets: _pets);

    private Control Factions()
    {
        var page = Ui.Cover(new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore });
        VBoxContainer box = Ui.Column(6);
        page.AddChild(box);
        box.AddChild(Ui.Text("CHOOSE YOUR FACTION", 2, Ui.Gold));
        VBoxContainer choices = Ui.Column(3);
        box.AddChild(choices);
        choices.AddChild(Ui.Choice("RIVALS", ["ADVENT", "JUSTICE", "PROMISE", "RANDOM"], _opponent < 0 ? 3 : _opponent, i => _opponent = i == 3 ? Setup.Random : i, 300));
        choices.AddChild(Ui.Choice("LEVEL", [.. System.Enum.GetNames<AiLevel>().Select(n => n.ToUpperInvariant())], (int)Main.Level, i => Main.Level = (AiLevel)i, 300));
        HBoxContainer row = Ui.Line(8);
        box.AddChild(row);
        row.AddChild(Card(0, "ADVENT", "The swarm that never stops", "Whole waves hatch at once\nWounds close on their own\nBurrow, ink clouds and curses"));
        row.AddChild(Card(1, "JUSTICE", "Law, order and big guns", "Shoots from far away\nRepairs machines and buildings\nBarriers, artillery, Final Verdict"));
        row.AddChild(Card(2, "PROMISE", "Few, proud and full of hope", "Shields that come back by themselves\nBuildings that arrive on their own\nStorms, stolen minds, stopped time"));
        box.AddChild(Ui.Button("BACK", () => Open("maps"), 110));
        return page;
    }

    private Control Card(int faction, string name, string motto, string traits)
    {
        PanelContainer panel = Ui.Panel($"panel_{main.Data.Factions[faction].Id}", 9);
        VBoxContainer box = Ui.Column(4);
        panel.AddChild(box);
        // The logo of the generation, with the troops in front of its foot
        var top = new Control { CustomMinimumSize = new Vector2(216, 158), MouseFilter = Control.MouseFilterEnum.Ignore };
        box.AddChild(top);
        var logo = GD.Load<Texture2D>($"res://art/ui/logo_{main.Data.Factions[faction].Id}.png");
        top.AddChild(new TextureRect { Texture = logo, Position = new Vector2((216 - logo.GetWidth()) / 2, (116 - logo.GetHeight()) / 2), MouseFilter = Control.MouseFilterEnum.Ignore });
        for (int i = 0; i < 3; i++) { top.AddChild(_heroes[faction][i] = Ui.Picture(null, 72)); _heroes[faction][i].Position = new Vector2(i * 72, 91); }
        box.AddChild(Ui.Text(motto, 1, Ui.Gold));
        Label list = Ui.Text(traits, 1, new Color("e6e1ff"));
        list.AddThemeConstantOverride("line_spacing", 3);
        box.AddChild(list);
        box.AddChild(new Control { CustomMinimumSize = new Vector2(0, 2) });
        box.AddChild(Ui.Button($"PLAY {name}", () => main.StartMatch(Choice(faction, _opponent))));
        return panel;
    }

    // ---- How to play ----

    private readonly System.Collections.Generic.List<(Button Tab, Control Page)> _pages = [];
    private PanelContainer _sheet = null!;

    /// <summary>Three pages: what somebody who has played such games before takes for granted, the mouse and the keys, and the words of this one.</summary>
    private Control Help()
    {
        var page = Ui.Cover(new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore });
        VBoxContainer box = Ui.Column(6);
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
            (Ui.Keys("@left"), "Left click: choose who.\nTheir picture appears below."),
            (Ui.Keys("@right"), "Right click: tell them what to do.\nGround, Penlight or an enemy: they know."),
            (Small(f.Worker), "Workers fetch Penlight and Kirameki.\nThe more of them, the richer you are."),
            (Art("hud/res_penlight", 14), "Spend it as fast as it comes in.\nWhat lies around wins nothing.")));
        two.AddChild(List(
            (Art("hud/res_supply", 14), "Every unit needs room, called Supply.\nMake more before it runs out."),
            (Ui.Keys("A then @left"), "Attack: go there and fight on the way.\nWith a right click they only walk."),
            (Art("ui/badge_sight", 11), "It is dark where none of yours is.\nSend somebody to look what they are up to."),
            (Small(f.Hq), "Destroy every enemy building to win.\nGo on building at home while you fight.")));
        page.AddChild(Ui.Text("Sleeping pets carry gifts. Beat one, then touch the box it leaves. When a giant marks the ground, leave the mark.", 1, new Color("ffe9a8")));
        page.AddChild(Ui.Text("Rest the mouse on a button in a match to see what it does, what it costs and its key.\nNever played a game like this? The TUTORIAL shows all of it, one step at a time.", 1, Ui.Dim));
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
        row.AddChild(Keys(("@left", "Choose somebody"), ("@left @box", "Drag a box: choose all in it"), ("@left @twice", "All of this kind in sight"), ("Shift + @left", "Add one, or take one out"), ("@right", "Go, attack, harvest"),
            ("A then @left", "Go and attack on the way"), ("@wheel @around", "Hold and drag: move the view"), ("@wheel @turn", "Closer, farther"), ("@edge", "At the edge: move the view")));
        row.AddChild(Keys(("@arrows", "Move the view"), ("Backspace", "To your base"), ("Space", "To the last alarm"), ("Ctrl + 1", "Make group 1, up to 0"), ("Shift + 1", "Add to group 1"), ("1", "Choose group 1"), ("1 then 1", "Go to group 1")));
        row.AddChild(Keys(("B", "Buildings"), ("V", "More buildings"), ("S", "Stop"), ("H", "Hold position"), ("P", "Patrol"), ("Shift", "Orders in a row"), ("F1", "Pets of this match"), ("F2", "Call the Ancient One"), ("Esc", "Cancel, menu"), ("F5", "Quick save"), ("F11", "Full screen")));
        return row;
    }

    private Control Glossary()
    {
        HBoxContainer two = Ui.Line(12);
        for (int side = 0; side < 2; side++)
        {
            VBoxContainer list = Ui.Column(3);
            two.AddChild(list);
            int half = (Words.All.Length + 1) / 2;
            foreach (Word w in Words.All.Skip(side * half).Take(half))
            {
                HBoxContainer line = Ui.Line(5);
                list.AddChild(line);
                var hold = new CenterContainer { CustomMinimumSize = new Vector2(16, 0), SizeFlagsVertical = Control.SizeFlags.ShrinkBegin };
                line.AddChild(hold);
                if (w.Icon != "") hold.AddChild(Ui.Picture(GD.Load<Texture2D>($"res://art/{w.Icon}.png"), 16));
                VBoxContainer text = Ui.Column(0);
                line.AddChild(text);
                text.AddChild(Ui.Text(w.Name, 1, Words.Lit, HorizontalAlignment.Left));
                text.AddChild(Ui.Text(Broken(Words.About(w, main.Data, -1), 262), 1, new Color("e6e1ff"), HorizontalAlignment.Left));
            }
        }
        return two;

        // By hand, because the page has to know its size before it is shown
        static string Broken(string text, float width)
        {
            string all = "", line = "";
            foreach (string word in text.Split(' '))
            {
                if (line != "" && Ui.Theme.DefaultFont.GetStringSize($"{line} {word}", HorizontalAlignment.Left, -1, 10).X > width) { all += line + "\n"; line = word; }
                else line = line == "" ? word : $"{line} {word}";
            }
            return all + line;
        }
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
