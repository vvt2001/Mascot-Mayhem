using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Sim;
using Godot;

namespace HoloRts;

/// <summary>The list of saved games or of replays, with a closer look at the chosen one. In the main menu and in the pause menu.</summary>
public partial class ArchivePage(Main main, bool replays, Action back) : CenterContainer
{
    private VBoxContainer _rows = null!, _players = null!;
    private TextureRect _picture = null!;
    private Label _head = null!, _about = null!, _trouble = null!;
    private Control _details = null!;
    private Button _open = null!, _delete = null!, _back = null!;
    private List<Archive.Entry> _all = [];
    private Archive.Entry? _chosen;
    private const int ListWidth = 262;

    public ArchivePage() : this(null!, false, () => { }) { }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        VBoxContainer box = Ui.Column(8);
        AddChild(box);
        box.AddChild(Ui.Text(replays ? "REPLAYS" : "LOAD GAME", 2, Ui.Gold));
        HBoxContainer row = Ui.Line(8);
        box.AddChild(row);

        PanelContainer left = Ui.Panel("panel", 7);
        row.AddChild(left);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(ListWidth, 262), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        left.AddChild(scroll);
        scroll.AddChild(_rows = Ui.Column(2));
        _rows.SizeFlagsHorizontal = SizeFlags.ExpandFill;

        PanelContainer right = Ui.Panel("panel", 9);
        right.CustomMinimumSize = new Vector2(216, 0);
        row.AddChild(right);
        VBoxContainer details = Ui.Column(6);
        right.AddChild(_details = details);
        details.AddChild(_head = Ui.Text("", 1, Ui.Gold));
        HBoxContainer top = Ui.Line(6);
        details.AddChild(top);
        top.AddChild(_picture = Ui.Picture(null, 92));
        top.AddChild(_players = Ui.Column(2));
        details.AddChild(_about = Ui.Text("", 1, new Color("e6e1ff")));
        Ui.Airy(_about);
        details.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });
        details.AddChild(_trouble = Ui.Text("", 1, new Color("ff9a80")));
        details.AddChild(_open = Ui.Button(replays ? "WATCH" : "LOAD", Open, 190));
        details.AddChild(_delete = Ui.Button("DELETE", Delete, 190));

        HBoxContainer below = Ui.Line(8);
        below.Alignment = BoxContainer.AlignmentMode.Center;
        box.AddChild(below);
        below.AddChild(_back = Ui.Button("BACK", back, 110));
        below.AddChild(Ui.Button("OPEN FOLDER", () => OS.ShellOpen(Archive.Folder(replays)), 130));
        VisibilityChanged += () => { if (IsVisibleInTree()) Refresh(); };
        if (IsVisibleInTree()) Refresh();
    }

    public void Refresh()
    {
        foreach (Node n in _rows.GetChildren()) { _rows.RemoveChild(n); n.QueueFree(); }
        _all = Archive.List(replays);
        var group = new ButtonGroup();
        foreach (Archive.Entry e in _all) _rows.AddChild(Row(e, group));
        if (_all.Count == 0)
        {
            Label none = Ui.Text(replays ? "\n\nNo replays yet.\n\nEvery match you play or watch\nis recorded automatically." : "\n\nNo saved games yet.\n\nThe game saves automatically every\nthree minutes and when you leave.\nF5 or SAVE GAME saves at once.", 1, Ui.Dim);
            Ui.Airy(none);
            _rows.AddChild(none);
        }
        Choose(_all.FirstOrDefault());
        (_rows.GetChildren().OfType<Button>().FirstOrDefault() ?? _back).GrabFocus();
    }

    private Button Row(Archive.Entry e, ButtonGroup group)
    {
        MatchInfo i = e.Info;
        var b = new Button { ToggleMode = true, ButtonGroup = group, ButtonPressed = e == _all[0], CustomMinimumSize = new Vector2(0, 30), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        b.Pressed += () => { Sound.Play("click"); Choose(e); };
        b.FocusEntered += () => { b.ButtonPressed = true; Choose(e); };
        b.GuiInput += ev => { if (ev is InputEventMouseButton { ButtonIndex: MouseButton.Left, DoubleClick: true }) Open(); };
        (string tag, Color color) = i.Kind switch
        {
            "auto" => ("AUTO", new Color("8fd8ff")), "quick" => ("QUICK", new Color("8fffb0")), "save" => ("SAVE", Ui.Gold),
            _ => Archive.Result(main.Data, i) switch { "VICTORY" => ("WON", Ui.Gold), "DEFEAT" => ("LOST", new Color("ff8a7a")), "DRAW" => ("DRAW", Ui.Dim), "NOT FINISHED" => ("LEFT", Ui.Dim), _ => ("SEEN", new Color("8fd8ff")) },
        };
        Put(tag, 6, 3, 44, e.Fits ? color : Ui.Dim);
        Put(i.Name != "" ? i.Name : Archive.Sides(main.Data, i.Start, i.Human), 52, 3, 150, e.Fits ? Colors.White : Ui.Dim);
        Put(Archive.Clock(i.Ticks), 0, 3, ListWidth - 20, e.Fits ? Colors.White : Ui.Dim, HorizontalAlignment.Right);
        Put(Archive.MapName(i.Start.Map), 52, 15, 100, Ui.Dim);
        Put(When(i.Written), 0, 15, ListWidth - 20, Ui.Dim, HorizontalAlignment.Right);
        return b;

        void Put(string text, float x, float y, float width, Color c, HorizontalAlignment align = HorizontalAlignment.Left)
        {
            Label l = Ui.Text(text, 1, c, align);
            l.Position = new Vector2(x, y);
            l.ClipText = true;
            l.Size = l.CustomMinimumSize = new Vector2(width, 12);
            b.AddChild(l);
        }
    }

    private static string When(long ticks)
    {
        var t = new DateTime(ticks);
        string day = t.Date == DateTime.Today ? "Today" : t.Date == DateTime.Today.AddDays(-1) ? "Yesterday" : t.ToString((t.Year == DateTime.Today.Year, Speech.Vietnamese) switch { (true, false) => "d MMM", (false, false) => "d MMM yyyy", (true, true) => "d/M", _ => "d/M/yyyy" }, System.Globalization.CultureInfo.InvariantCulture);
        return $"{Speech.In(day)} {t:HH:mm}";
    }

    private void Choose(Archive.Entry? e)
    {
        _chosen = e;
        _details.Visible = e != null;
        _delete.Text = "DELETE";
        if (e == null) return;
        MatchInfo i = e.Info;
        _head.Text = i.Name != "" ? i.Name : Archive.Sides(main.Data, i.Start, i.Human);
        var image = new Image();
        _picture.Texture = i.Picture.Length > 0 && image.LoadPngFromBuffer(i.Picture) == Error.Ok ? ImageTexture.CreateFromImage(image) : Minimap.Portrait(MapData.Of(i.Start.Map));
        foreach (Node n in _players.GetChildren()) { _players.RemoveChild(n); n.QueueFree(); }
        int[] sides = Main.SidesOf(i.Start, i.Human);
        string[]? names = Main.SetupOf(i).Names;
        for (int p = 0; p < i.Start.Factions.Length; p++)
        {
            HBoxContainer line = Ui.Line(4);
            line.AddChild(new ColorRect { Color = Ui.Sides[sides[p]], CustomMinimumSize = new Vector2(8, 8), SizeFlagsVertical = SizeFlags.ShrinkCenter });
            line.AddChild(Ui.Text(main.Data.Factions[i.Start.Factions[p]].Name, 1, Colors.White, HorizontalAlignment.Left));
            line.AddChild(Ui.Text(!i.Watched && p == i.Human ? "you" : i.Start.Levels[p] >= 0 ? ((AiLevel)i.Start.Levels[p]).ToString().ToLowerInvariant() : names?.ElementAtOrDefault(p) ?? "", 1, Ui.Dim, HorizontalAlignment.Left));
            _players.AddChild(line);
        }
        string result = Archive.Result(main.Data, i);
        _about.Text = $"{Archive.MapName(i.Start.Map)}, {Archive.Clock(i.Ticks)}\n{When(i.Written)}{(result != "" ? "\n" + result : "")}";
        _trouble.Text = e.Fits ? "" : "Made with another version of the\ngame. It cannot be opened.";
        _open.Disabled = !e.Fits;
    }

    private void Open()
    {
        if (_chosen is not { Fits: true } e) return;
        try
        {
            if (replays) main.WatchReplay(Archive.Read(e.Path));
            else main.LoadGame(Archive.Read(e.Path));
        }
        catch (Exception x)
        {
            _trouble.Text = x is IOException or UnauthorizedAccessException ? x.Message : "This file cannot be opened.\nDetails are in the log.";
            Journal.Trouble("while opening a file", x);
        }
    }

    private void Delete()
    {
        if (_chosen == null) return;
        if (_delete.Text == "DELETE") { _delete.Text = "REALLY DELETE?"; return; }
        Archive.Delete(_chosen);
        Refresh();
    }
}
