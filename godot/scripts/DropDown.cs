using System;
using Godot;

namespace HoloRts;

/// <summary>A button that shows what is chosen and opens a list of everything there is. Meant for names that stay the same in every language, so nothing in it is translated.</summary>
public partial class DropDown : Button
{
    private const int Row = 20, Edge = 3;
    private readonly string[] _options = [];
    private readonly Action<int> _choose = _ => { };
    private int _chosen;
    private Control? _list;

    public bool Opened => _list != null;

    public DropDown() { }

    public DropDown(string[] options, int chosen, int width, Action<int> choose)
    {
        (_options, _chosen, _choose) = (options, chosen, choose);
        CustomMinimumSize = new Vector2(width, Row);
        Plain(this, options[chosen]);
        Pressed += Open;
        VisibilityChanged += Close;
    }

    /// <summary>The letters with Vietnamese marks, whatever the language of the game is.</summary>
    private static void Plain(Button b, string text)
    {
        b.Text = text;
        b.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        b.AddThemeFontOverride("font", Ui.Letters(true));
    }

    /// <summary>The arrow at the right edge.</summary>
    public override void _Draw()
    {
        Vector2 at = new Vector2(Size.X - 15, Size.Y / 2 - 2).Floor();
        for (int i = 0; i < 4; i++) DrawRect(new Rect2(at.X + i, at.Y + i, 7 - i * 2, 1), Ui.Gold);
    }

    private void Open()
    {
        if (_list != null) return;
        Sound.Play("click");
        // All over the window, so that a click anywhere else closes the list
        // It stands apart from the page, which would pass on how to draw pixels: without Nearest the letters are blurred
        _list = new Control { TopLevel = true, ZIndex = 50, TextureFilter = TextureFilterEnum.Nearest, MouseFilter = MouseFilterEnum.Stop };
        AddChild(_list);
        _list.GlobalPosition = Vector2.Zero;
        _list.Size = GetViewportRect().Size;
        _list.GuiInput += ev => { if (ev is InputEventMouseButton { Pressed: true }) { _list?.AcceptEvent(); Close(); GrabFocus(); } };
        PanelContainer panel = Ui.Panel("panel", Edge);
        _list.AddChild(panel);
        VBoxContainer rows = Ui.Column(1);
        panel.AddChild(rows);
        var all = new Button[_options.Length];
        for (int i = 0; i < all.Length; i++)
        {
            int k = i;
            Button b = all[i] = new Button { CustomMinimumSize = new Vector2(Size.X - Edge * 2, Row) };
            Plain(b, _options[i]);
            if (i == _chosen) b.AddThemeColorOverride("font_color", Ui.Gold);
            if (i == _chosen) b.AddThemeColorOverride("font_focus_color", Ui.Gold);
            b.MouseEntered += () => b.GrabFocus();
            b.Pressed += () => Choose(k);
            rows.AddChild(b);
        }
        // The keys stay in the list
        for (int i = 0; i < all.Length; i++)
        {
            NodePath before = all[(i + all.Length - 1) % all.Length].GetPath(), after = all[(i + 1) % all.Length].GetPath(), here = all[i].GetPath();
            (all[i].FocusNeighborTop, all[i].FocusNeighborBottom, all[i].FocusPrevious, all[i].FocusNext, all[i].FocusNeighborLeft, all[i].FocusNeighborRight) = (before, after, before, after, here, here);
        }
        Rect2 me = GetGlobalRect();
        panel.Position = new Vector2(me.Position.X, me.End.Y + 1);
        all[_chosen].GrabFocus();
    }

    private void Close()
    {
        if (_list == null) return;
        _list.Visible = false;
        _list.QueueFree();
        _list = null;
    }

    private void Choose(int option)
    {
        Sound.Play("click");
        Close();
        GrabFocus();
        if (option == _chosen) return;
        _chosen = option;
        Text = _options[option];
        _choose(option);
    }

    /// <summary>Esc closes the list, and not the page it is on.</summary>
    public override void _Input(InputEvent ev)
    {
        if (_list == null || !ev.IsActionPressed("ui_cancel")) return;
        GetViewport().SetInputAsHandled();
        Close();
        GrabFocus();
    }
}
