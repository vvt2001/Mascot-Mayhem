using System.Linq;
using Game.Sim;
using Godot;

namespace HoloRts;

/// <summary>The time line and the speed of a replay, at the top of the screen.</summary>
public partial class ReplayBar(Main main) : PanelContainer
{
    private Button _pause = null!;
    private Label _time = null!;
    private static readonly int[] Speeds = [1, 2, 4, 8];

    public ReplayBar() : this(null!) { }

    public override void _Ready()
    {
        Ui.Panel(this, "panel", 6);
        VBoxContainer box = Ui.Column(4);
        AddChild(box);
        box.AddChild(new TimeLine(main));
        HBoxContainer row = Ui.Line(3);
        box.AddChild(row);
        row.AddChild(_pause = Small("PAUSE", 50, main.HoldReplay));
        var group = new ButtonGroup();
        foreach (int s in Speeds)
        {
            Button b = Ui.Option($"{s}X", group, main.Speed == s, 28, () => main.Speed = s);
            b.FocusMode = FocusModeEnum.None;
            row.AddChild(b);
        }
        row.AddChild(_time = Ui.Text("", 1, Colors.White, HorizontalAlignment.Right));
        _time.CustomMinimumSize = new Vector2(98, 0);
        SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop, LayoutPresetMode.Minsize, 2);
        GrowHorizontal = GrowDirection.Both;
    }

    /// <summary>Never keeps the keyboard, or the space bar would press it again.</summary>
    private static Button Small(string text, int width, System.Action run)
    {
        var b = new Button { Text = text, CustomMinimumSize = new Vector2(width, 20), FocusMode = FocusModeEnum.None };
        b.Pressed += () => { Sound.Play("click"); run(); };
        return b;
    }

    public override void _Process(double delta)
    {
        _pause.Text = main.Held ? "PLAY" : "PAUSE";
        _time.Text = main.Jumping >= 0 ? "LOADING..." : $"{Archive.Clock(main.Sim.Tick)} / {Archive.Clock(main.Replay!.End)}";
    }
}

/// <summary>A click on it jumps to that moment. The part that is computed already, where a jump takes no time, is lighter.</summary>
public partial class TimeLine(Main main) : Control
{
    private bool _drag;

    public TimeLine() : this(null!) { }

    public override void _Ready() => CustomMinimumSize = new Vector2(276, 14);
    public override void _Process(double delta) => QueueRedraw();

    private int TickAt(float x) => (int)(Mathf.Clamp(x / Size.X, 0, 1) * main.Replay!.End);
    /// <summary>Where a click has to go for this tick, in window coordinates.</summary>
    public Vector2 Spot(int tick) => GetGlobalTransformWithCanvas() * new Vector2(tick * Size.X / main.Replay!.End, Size.Y / 2);

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouseButton { ButtonIndex: MouseButton.Left } b)
        {
            AcceptEvent();
            if (_drag && !b.Pressed) main.JumpTo(TickAt(b.Position.X));
            _drag = b.Pressed;
        }
    }

    public override void _Draw()
    {
        int end = Mathf.Max(1, main.Replay!.End), now = main.Jumping >= 0 ? main.Jumping : main.Sim.Tick;
        float mouse = GetLocalMousePosition().X, y = 5;
        bool over = _drag || new Rect2(Vector2.Zero, Size).HasPoint(GetLocalMousePosition());
        if (_drag) now = TickAt(mouse);
        DrawRect(new Rect2(0, y - 1, Size.X, 7), Ui.Ink);
        DrawRect(new Rect2(1, y, Mathf.Round((Size.X - 2) * main.Replay.Ready / end), 5), new Color("4a4380"));
        float at = Mathf.Round((Size.X - 2) * now / end);
        DrawRect(new Rect2(1, y, at, 5), new Color("e0a92e"));
        DrawRect(new Rect2(1, y, at, 2), Ui.Gold);
        for (int m = 5 * 60 * Sim.TicksPerSecond; m < end; m += 5 * 60 * Sim.TicksPerSecond) DrawRect(new Rect2(Mathf.Round(m * Size.X / end), y - 3, 1, 2), Ui.Dim);
        DrawRect(new Rect2(at - 1, y - 3, 4, 11), Ui.Ink);
        DrawRect(new Rect2(at, y - 2, 2, 9), Colors.White);
        if (!over) return;
        string text = Archive.Clock(TickAt(mouse));
        var box = new Rect2(Mathf.Clamp(Mathf.Round(mouse) - 18, 0, Size.X - 36), Size.Y + 2, 36, 14);
        DrawRect(box, Ui.Ink);
        DrawString(Ui.Theme.DefaultFont, box.Position + new Vector2(0, 11), text, HorizontalAlignment.Center, box.Size.X, 10, Ui.Gold);
    }
}

/// <summary>What everybody has, for those who look on.</summary>
public partial class Ledger(Main main) : Control
{
    private const int Row = 13;
    private Texture2D[] _icons = [];
    private static readonly int[] Columns = [64, 112, 160];

    public Ledger() : this(null!) { }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _icons = [.. new[] { "penlight", "kirameki", "supply" }.Select(n => GD.Load<Texture2D>($"res://art/hud/res_{n}.png"))];
        CustomMinimumSize = Size = new Vector2(224, main.Sim.Players.Length * Row + 21);
        Position = new Vector2(2, 2);
    }

    public override void _Process(double delta)
    {
        Position = new Vector2(2, GetParentControl().Size.X < 740 ? 58 : 2);   // below the time line in a narrow window
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(Ui.Ink, 0.8f));
        for (int i = 0; i < 3; i++) DrawTexture(_icons[i], new Vector2(Columns[i] + 8, 2));
        Font font = Ui.Theme.DefaultFont;
        foreach (Player p in main.Sim.Players)
        {
            float y = 18 + p.Id * Row;
            Color c = Ui.Sides[main.SideOf(p.Id)], text = p.Defeated ? Ui.Dim : Colors.White;
            DrawRect(new Rect2(4, y + 2, 8, 8), p.Defeated ? c.Darkened(0.7f) : c);
            DrawString(font, new Vector2(16, y + 10), main.Sim.FactionOf(p.Id).Name, HorizontalAlignment.Left, -1, 10, text);
            string[] values = p.Defeated ? ["out", "", ""] : [$"{p.Minerals}", $"{p.Gas}", $"{p.SupplyUsed / 2}/{p.SupplyCap / 2}"];
            for (int i = 0; i < 3; i++) DrawString(font, new Vector2(Columns[i], y + 10), Speech.In(values[i]), HorizontalAlignment.Left, -1, 10, text);
        }
    }
}
