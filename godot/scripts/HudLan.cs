using System.Collections.Generic;
using System.Linq;
using Game.Net;
using Game.Sim;
using Godot;

namespace HoloRts;

// What the screen needs when others play along: who they are, what they say, and why the match stands still.
public partial class Hud
{
    private PanelContainer _waiting = null!;
    private Label _waitingFor = null!;
    private VBoxContainer _talk = null!;
    private LineEdit _line = null!;
    private Button _halt = null!, _leave = null!;
    /// <summary>How long a line stays on screen, and how many there are at most.</summary>
    private const ulong Shown = 9000;
    /// <summary>What was said in the room before has been read there.</summary>
    private readonly ulong _since = Time.GetTicksMsec();
    private const int Lines = 6;

    /// <summary>The player is writing to the others, so letters are no orders.</summary>
    public bool Typing => _line is { Visible: true };

    private void AddLan(Control root)
    {
        root.AddChild(_waiting = Ui.Panel("panel", 7));
        _waiting.MouseFilter = MouseFilterEnum.Ignore;
        _waiting.AddChild(_waitingFor = Ui.Text("", 1, Ui.Gold));
        _waiting.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop, LayoutPresetMode.Minsize);
        _waiting.GrowHorizontal = GrowDirection.Both;
        _waiting.OffsetTop = _waiting.OffsetBottom = 60;
        _waiting.Visible = false;

        // Above the minimap and the pictures of the groups
        root.AddChild(_talk = Ui.Column(1));
        _talk.MouseFilter = MouseFilterEnum.Ignore;
        _talk.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom, LayoutPresetMode.Minsize);
        _talk.GrowHorizontal = GrowDirection.Both;
        _talk.GrowVertical = GrowDirection.Begin;
        _talk.OffsetTop = _talk.OffsetBottom = -188;
        root.AddChild(_line = new LineEdit { Visible = false, MaxLength = Wire.TextLength, CustomMinimumSize = new Vector2(330, 22), PlaceholderText = "Message to all players" });
        _line.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom, LayoutPresetMode.Minsize);
        _line.GrowHorizontal = GrowDirection.Both;
        _line.OffsetTop = -186; _line.OffsetBottom = -164;
        _line.TextSubmitted += text => { if (Wire.Clean(text, Wire.TextLength).Trim() is { Length: > 0 } said) main.Lan?.Say(said); StopTalking(); };
        _line.GuiInput += ev => { if (ev is InputEventKey { Pressed: true, PhysicalKeycode: Key.Escape }) { _line.AcceptEvent(); StopTalking(); } };
        _line.FocusExited += StopTalking;
        Fold(_line);
        if (main.Match.Start.Factions.Length > 1 && main.Named) root.AddChild(new NameList(main));
    }

    /// <summary>The pixel font has no accents, so they are taken off while somebody types.</summary>
    public static void Fold(LineEdit line) => line.TextChanged += text =>
    {
        string plain = Wire.Clean(text, line.MaxLength);
        if (plain == text) return;
        int caret = line.CaretColumn - (text.Length - plain.Length);
        line.Text = plain;
        line.CaretColumn = Mathf.Clamp(caret, 0, plain.Length);
    };

    public void StartTalking() { _line.Visible = true; _line.Text = ""; _line.GrabFocus(); }
    private void StopTalking() { if (!_line.Visible) return; _line.Visible = false; _line.ReleaseFocus(); }

    /// <summary>In words that say whose turn it is to do something.</summary>
    private static string Reason(Hold h) => h.Kind switch
    {
        HoldKind.Loading => $"Waiting for players to load:\n{h.Who}",
        HoldKind.Waiting => $"Waiting for {h.Who}\nThe match continues without them in {h.Seconds} s",
        HoldKind.Paused => $"{h.Who} paused the match.\nEsc, then UNPAUSE",
        HoldKind.Host => $"Connection to the host lost\nThe match continues on this computer in {h.Seconds} s",
        _ => "",
    };

    private void LanFrame()
    {
        string why = Reason(main.Hold);
        _waiting.Visible = why != "" && !_overlay.Visible;
        if (_waitingFor.Text != why) { _waitingFor.Text = why; _waiting.ResetSize(); }
        if (_overlay.Visible && _halt.Visible) _halt.Text = main.Hold.Kind == HoldKind.Paused ? "UNPAUSE" : "PAUSE FOR ALL";

        ulong now = Time.GetTicksMsec();
        _talk.Visible = !_overlay.Visible;
        (string Who, string Text, ulong At)[] lines = main.Lan == null ? [] : [.. main.Talk.Where(t => now - t.At < Shown && t.At >= _since).TakeLast(Lines)];
        while (_talk.GetChildCount() > lines.Length) { Node old = _talk.GetChild(0); _talk.RemoveChild(old); old.QueueFree(); }
        while (_talk.GetChildCount() < lines.Length) { Label l = Ui.Text("", 1, Colors.White); l.AutoTranslateMode = AutoTranslateModeEnum.Disabled; l.AddThemeColorOverride("font_outline_color", Ui.Ink); l.AddThemeConstantOverride("outline_size", 2); _talk.AddChild(l); }
        for (int i = 0; i < lines.Length; i++)
        {
            var l = (Label)_talk.GetChild(i);
            string text = Ui.BrokenRaw(lines[i].Who == "" ? Speech.In(lines[i].Text) : $"{lines[i].Who}: {lines[i].Text}", 330);
            if (l.Text != text) l.Text = text;
            l.Modulate = new Color(lines[i].Who == "" ? Ui.Gold : Colors.White, Mathf.Clamp((Shown - (now - lines[i].At)) / 1000f, 0, 1));
        }
    }

    // ---- The menu during a match with others ----

    /// <summary>Opens and closes the menu. The battle goes on meanwhile.</summary>
    private void ToggleMenu()
    {
        StopTalking();
        ShowOverlay(!_overlay.Visible, false, "MENU", Ui.Gold);
    }

    private void Halt() { main.Lan?.Pause(main.Hold.Kind != HoldKind.Paused); _overlay.Visible = false; }

    /// <summary>In the middle of a match it takes two clicks, as there is no way back.</summary>
    private void LeaveMatch()
    {
        bool counts = main.Table != null || !main.Sim.Players[main.Human].Defeated;   // whoever is out already is not missed
        if (main.Online && main.Sim.Winner == -1 && !_over && counts && _leave.Text != "REALLY LEAVE?")
        {
            _leave.Text = "REALLY LEAVE?";
            _overlayText.Text = main.Table != null ? "You are the host. Without you, each of the others continues alone with computer players" : main.Sim.Players.Length > 2 ? "A computer player will take your place" : "Leaving now counts as a defeat";
            return;
        }
        if (_over) main.LeaveTable();
        main.ShowMenu();
    }

    /// <summary>Called whenever the overlay changes.</summary>
    private void LanButtons(bool over, bool goesOn)
    {
        bool online = main.Online;
        _halt.Visible = online && !over;
        _leave.Text = !online ? "MAIN MENU" : over && !goesOn ? "LEAVE GAME" : "LEAVE MATCH";
        if (!online) return;
        _save.Visible = _load.Visible = false;
        if (!over) _overlayText.Text = "The match is still running. F10 or Esc: return to it";
        _resume.Text = "RETURN TO MATCH";
        _again.Text = "BACK TO LOBBY";
        _again.Visible = over && !goesOn && main.Lan!.Open;
    }

    /// <summary>The computers of the players have come to different results.</summary>
    public void ShowApart()
    {
        ShowOverlay(true, true, "OUT OF SYNC", new Color("ff7a6b"));
        _overlayText.Text = "The match is no longer the same on every computer, so it has to end here.\nPlease report this with the newest log files of both players: SETTINGS, LOG FOLDER";
        _settings.Visible = true;
    }
}

/// <summary>Who plays, by name, below the resources. Allies first, and whoever is out is crossed off.</summary>
public partial class NameList(Main main) : Control
{
    private const int Row = 11, Wide = 104;
    private Player[] _all = [];

    public NameList() : this(null!) { }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _all = [.. main.Sim.Players.OrderBy(p => p.Id == main.Human ? 0 : main.Sim.Allied(main.Human, p.Id) ? 1 : 2).ThenBy(p => p.Team).ThenBy(p => p.Id)];
        CustomMinimumSize = new Vector2(Wide, _all.Length * Row + 5);
        SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight, LayoutPresetMode.Minsize, 2);
        GrowHorizontal = GrowDirection.Begin;
        OffsetLeft = OffsetRight - Wide;
        OffsetTop = main.Sim.Players.Length > 2 ? 47 : 27;
        OffsetBottom = OffsetTop + CustomMinimumSize.Y;
    }

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(Ui.Ink, 0.6f));
        for (int i = 0; i < _all.Length; i++)
        {
            Player p = _all[i];
            float y = 3 + i * Row;
            Color c = Ui.Sides[main.SideOf(p.Id)];
            DrawRect(new Rect2(4, y + 1, 7, 7), p.Defeated ? c.Darkened(0.6f) : c);
            string name = main.Match.Computers.ElementAtOrDefault(p.Id) != null ? main.Match.Start.Levels[p.Id] >= 0 ? $"computer, {(AiLevel)main.Match.Start.Levels[p.Id]}".ToLowerInvariant() : $"({main.NameOf(p.Id)})" : main.NameOf(p.Id);
            DrawString(Ui.Theme.DefaultFont, new Vector2(15, y + 8), p.Id < main.Match.Computers.Length && main.Match.Computers[p.Id] != null ? Speech.In(name) : name, HorizontalAlignment.Left, Wide - 18, 10, p.Defeated ? Ui.Dim.Darkened(0.4f) : p.Id == main.Human ? Colors.White : Ui.Dim);
            if (p.Defeated) DrawLine(new Vector2(14, y + 4.5f), new Vector2(Wide - 6, y + 4.5f), Ui.Dim, 1);
        }
    }
}
