using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace HoloRts;

/// <summary>A canvas layer measured in the big square pixels of the game picture, so menus sit on the same pixel grid as the world.</summary>
public partial class PixelLayer : CanvasLayer
{
    public readonly Control Root = new() { Theme = Ui.Theme, TextureFilter = CanvasItem.TextureFilterEnum.Nearest, MouseFilter = Control.MouseFilterEnum.Ignore };

    public override void _Ready() { AddChild(Root); Fit(); }
    public override void _Process(double delta) => Fit();

    private void Fit()
    {
        Vector2 window = GetWindow().Size, view = GetViewport().GetVisibleRect().Size;
        float pixel = PixelView.ScaleFor((int)window.Y);
        Scale = Vector2.One * (pixel * view.Y / window.Y);
        Vector2 size = (window / pixel).Ceil();
        if (Root.Size != size) Root.Size = size;
    }
}

/// <summary>Building blocks of the pixel-art menus. The art comes from art-src/ui/make_ui.py and art-src/logos.</summary>
public static class Ui
{
    public static readonly Color Gold = new("ffd84f"), Dim = new("b9b2dc"), Ink = new("150f2b");
    /// <summary>One colour for every player. The first is always the one at this computer.</summary>
    public static readonly Color[] Sides = [new("4fb3ff"), new("ff4b4b"), new("ff9a2e"), new("ffe23d"), new("ff7ad9"), new("b06bff"), new("5fe36a"), new("2fe0c8")];
    public static readonly string[] SideNames = ["Blue", "Red", "Orange", "Yellow", "Pink", "Violet", "Green", "Teal"];
    /// <summary>The same for the shaders, which count in linear light.</summary>
    public static readonly Vector3[] SideRims = Array.ConvertAll(Sides, c => c.SrgbToLinear() is var l ? new Vector3(l.R, l.G, l.B) : default);
    private static readonly Color[] FactionColors = [new("c3a8ff"), new("ff9a80"), new("7fe6e0")];
    public static Color FactionColor(int faction) => FactionColors[faction];
    private static readonly string[] FactionNames = ["ADVENT", "JUSTICE", "PROMISE"];
    public static string FactionName(int faction) => faction < 0 ? "RANDOM" : FactionNames[faction];

    private static Theme? _theme;
    public static Theme Theme => _theme ??= MakeTheme();

    private static Theme MakeTheme()
    {
        var t = new Theme { DefaultFontSize = LetterSize };
        Dress(t);
        t.SetStylebox("normal", "Button", Frame("button", 4));
        foreach (string s in (string[])["hover", "focus"]) t.SetStylebox(s, "Button", Frame("button_on", 4));
        foreach (string s in (string[])["pressed", "hover_pressed"]) t.SetStylebox(s, "Button", Frame("button_down", 4));
        t.SetColor("font_color", "Button", new Color("e6e1ff"));
        foreach (string s in (string[])["font_hover_color", "font_focus_color"]) t.SetColor(s, "Button", Colors.White);
        t.SetColor("font_pressed_color", "Button", Gold);
        t.SetStylebox("normal", "LineEdit", Frame("button_down", 5));
        t.SetStylebox("focus", "LineEdit", new StyleBoxEmpty());
        t.SetColor("font_color", "LineEdit", Colors.White);
        t.SetColor("caret_color", "LineEdit", Gold);
        t.SetColor("selection_color", "LineEdit", new Color("6a5fc0"));
        t.SetColor("font_disabled_color", "Button", new Color("7a739c"));
        t.SetStylebox("disabled", "Button", Frame("button_down", 4));
        StyleBoxFlat Bar(string color, int side) => new() { BgColor = new Color(color), ContentMarginLeft = side, ContentMarginRight = side };
        t.SetStylebox("scroll", "VScrollBar", Bar("150f2b", 3));
        t.SetStylebox("grabber", "VScrollBar", Bar("5a5090", 3));
        foreach (string s in (string[])["grabber_highlight", "grabber_pressed"]) t.SetStylebox(s, "VScrollBar", Bar("ffd84f", 3));
        t.SetColor("font_shadow_color", "Label", Ink);
        return t;
    }

    /// <summary>Puts on the letters of the language. Those of Vietnamese need two more rows for their marks.</summary>
    public static void Dress() => Dress(Theme);

    /// <summary>The pixel font, with or without the marks of Vietnamese.</summary>
    public static FontFile Letters(bool vietnamese)
    {
        var font = GD.Load<FontFile>($"res://art/ui/pixel_font{(vietnamese ? "_vi" : "")}.fnt");
        font.FixedSizeScaleMode = TextServer.FixedSizeScaleMode.IntegerOnly;
        return font;
    }

    private static void Dress(Theme t)
    {
        FontFile font = Letters(Speech.Vietnamese);
        t.DefaultFont = font;
        t.SetFont("normal_font", "RichTextLabel", font);
        t.SetConstant("line_spacing", "Label", Speech.Vietnamese ? -1 : 1);
    }

    /// <summary>For text that stands a little apart.</summary>
    public static T Airy<T>(T text) where T : Control { text.AddThemeConstantOverride("line_spacing", Speech.Vietnamese ? 1 : 3); return text; }

    /// <summary>From one line to the next in what is drawn by hand.</summary>
    public static int Pitch => Speech.Vietnamese ? 12 : 10;

    /// <summary>Height of a line of the pixel font at its own size.</summary>
    private const int LetterSize = 10;

    private static StyleBoxTexture Frame(string name, int margin)
    {
        var s = new StyleBoxTexture { Texture = GD.Load<Texture2D>($"res://art/ui/{name}.png") };
        s.SetTextureMarginAll(margin);
        s.SetContentMarginAll(margin);
        return s;
    }

    public static T Cover<T>(T c) where T : Control { c.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); return c; }

    /// <summary>size: how many times the size of the font, a whole number.</summary>
    public static Label Text(string text, int size = 1, Color? color = null, HorizontalAlignment align = HorizontalAlignment.Center)
    {
        var l = new Label { Text = text, HorizontalAlignment = align };
        l.AddThemeFontSizeOverride("font_size", size * LetterSize);
        l.AddThemeColorOverride("font_color", color ?? Colors.White);
        l.AddThemeConstantOverride("shadow_offset_x", size);
        l.AddThemeConstantOverride("shadow_offset_y", size);
        return l;
    }

    /// <summary>The text in lines that are no wider than that. By hand, because pages have to know their size before they are shown.</summary>
    public static string Broken(string text, float width) => BrokenRaw(Speech.In(text), width);

    /// <summary>The same for what people write: that is never translated.</summary>
    public static string BrokenRaw(string text, float width)
    {
        if (text.Contains('\n')) return string.Join('\n', text.Split('\n').Select(part => BrokenRaw(part, width)));
        string all = "", line = "";
        foreach (string word in text.Split(' '))
        {
            if (line != "" && Wide($"{line} {word}") > width) { all += line + "\n"; line = word; }
            else line = line == "" ? word : $"{line} {word}";
            // Somebody leaning on a key writes words that are longer than a line
            while (line.Length > 1 && Wide(line) > width) { int n = line.Length - 1; while (n > 1 && Wide(line[..n]) > width) n--; all += line[..n] + "\n"; line = line[n..]; }
        }
        return all + line;

        static float Wide(string s) => Theme.DefaultFont.GetStringSize(s, HorizontalAlignment.Left, -1, LetterSize).X;
    }

    public static PanelContainer Panel(string frame, int padding = 12) => Panel(new PanelContainer(), frame, padding);
    public static T Panel<T>(T p, string frame, int padding) where T : PanelContainer
    {
        StyleBoxTexture style = Frame(frame, 8);
        style.SetContentMarginAll(padding);
        p.AddThemeStyleboxOverride("panel", style);
        return p;
    }

    public static VBoxContainer Column(int gap) { var b = new VBoxContainer(); b.AddThemeConstantOverride("separation", gap); return b; }
    public static HBoxContainer Line(int gap) { var b = new HBoxContainer(); b.AddThemeConstantOverride("separation", gap); return b; }

    /// <summary>Size of the picture of the penlight on a button. The penlight itself is 16 wide and 20 high, in the middle of it.</summary>
    public const int Light = 24;

    /// <summary>The one under the mouse or picked with the arrow keys is lit and carries a penlight.</summary>
    public static Button Button(string text, Action run, int width = 160)
    {
        var b = new Button { Text = text, CustomMinimumSize = new Vector2(width, 24), SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        TextureRect light = Picture(GD.Load<Texture2D>("res://art/buildings/penlight_icon.png"), Light);
        light.SetAnchorsPreset(Control.LayoutPreset.CenterLeft);   // in the middle of a button of any height
        (light.OffsetLeft, light.OffsetRight, light.OffsetTop, light.OffsetBottom) = (7, 7 + Light, -Light / 2, Light / 2);
        light.Visible = false;
        b.AddChild(light);
        b.FocusEntered += () => { Shine(b, light); Sound.Play("hover", 0.6f, 30); };
        b.FocusExited += () => light.Visible = false;
        b.MouseEntered += () => { if (b.GetViewport().GuiGetFocusOwner() is not LineEdit { Editable: true }) b.GrabFocus(); };   // somebody is writing: the mouse may rest anywhere
        b.Pressed += () => { Sound.Play("click"); run(); };
        return b;
    }

    /// <summary>How much room there is to the left of the words on a button, in the language of the player.</summary>
    public static float Before(Button b) => (b.Size.X - b.GetThemeFont("font").GetStringSize(b.Atr(b.Text), HorizontalAlignment.Left, -1, b.GetThemeFontSize("font_size")).X) / 2;
    /// <summary>What the penlight needs there: itself, and 2 on each side.</summary>
    public const int LightRoom = 20;

    /// <summary>The penlight never lies on the words: it moves to the left for long ones, and stays away where there is no room at all.</summary>
    private static void Shine(Button b, TextureRect light)
    {
        light.Visible = b.Text == "" || Before(b) >= LightRoom;
        if (b.Text == "") return;
        float x = Mathf.Floor(Mathf.Min(7, Before(b) - 2 - 20));   // the penlight ends 20 from the left edge of its picture
        (light.OffsetLeft, light.OffsetRight) = (x, x + Light);
    }

    /// <summary>Shows one of several choices. A click goes on to the next one, a right click back to the one before.</summary>
    public static Button Turner(int width, Action<int> turn)
    {
        var b = new Button { CustomMinimumSize = new Vector2(width, 20), ClipText = true, SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        b.Pressed += () => { Sound.Play("click"); turn(1); };
        b.GuiInput += ev => { if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right } && !b.Disabled) { Sound.Play("click"); turn(-1); } };
        return b;
    }

    public static int Next(int from, int by, int all) => ((from + by) % all + all) % all;

    /// <summary>One of several choices; the chosen one stays pressed.</summary>
    public static Button Option(string text, ButtonGroup group, bool chosen, int width, Action choose)
    {
        var b = new Button { Text = text, ToggleMode = true, ButtonGroup = group, ButtonPressed = chosen, CustomMinimumSize = new Vector2(width, 20) };
        b.Pressed += () => { choose(); Sound.Play("click"); };
        return b;
    }

    /// <summary>A line of buttons of which one stays lit.</summary>
    public static Control Choice(string name, string[] options, int chosen, Action<int> choose, int width = 264, int label = 60)
    {
        HBoxContainer line = Line(3);
        line.Alignment = BoxContainer.AlignmentMode.Center;
        Label title = Text(name, 1, Gold, HorizontalAlignment.Right);
        title.CustomMinimumSize = new Vector2(label, 0);
        line.AddChild(title);
        var group = new ButtonGroup();
        for (int i = 0; i < options.Length; i++)
        {
            int k = i;
            line.AddChild(Option(options[i], group, i == chosen, width / options.Length - 3, () => choose(k)));
        }
        return line;
    }

    public static TextureRect Picture(Texture2D? texture, int size) => new()
    {
        Texture = texture, Size = new Vector2(size, size), CustomMinimumSize = new Vector2(size, size), MouseFilter = Control.MouseFilterEnum.Ignore,
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
    };

    /// <summary>A key as it looks on a keyboard.</summary>
    public static Control Key(string text)
    {
        Label l = Text(text, 1, new Color("2a2350"));
        l.AddThemeColorOverride("font_shadow_color", Colors.Transparent);
        return Key(l);
    }

    private static Control Key(Control inside)
    {
        var p = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        StyleBoxTexture style = Frame("key", 3);
        style.ContentMarginLeft = style.ContentMarginRight = 5;
        style.ContentMarginTop = 2; style.ContentMarginBottom = 3;
        p.AddThemeStyleboxOverride("panel", style);
        p.AddChild(inside);
        return p;
    }

    /// <summary>What to press or click, in pictures: "Ctrl + 1", "A then @left", "@left @box". Everything is the name of a key, except for "+", "then" and what starts with @:
    /// left, right and wheel are the mouse with that part of it lit; box, around, turn and twice go behind it and say what to do with it; arrows are the four keys.</summary>
    public static HBoxContainer Keys(string combination)
    {
        HBoxContainer line = Line(2);
        line.MouseFilter = Control.MouseFilterEnum.Ignore;
        foreach (string s in combination.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            foreach (Control c in s switch
            {
                "+" or "then" => [Text(s, 1, Dim)],
                "@twice" => [Text("x2", 1, Gold)],
                "@arrows" => [Key(Sign("key_left")), Key(Sign("key_up")), Key(Sign("key_down")), Key(Sign("key_right"))],
                _ when s[0] == '@' => [Sign(s[1..])],
                _ => (Control[])[Key(s)],
            }) line.AddChild(c);
        return line;
    }

    public static TextureRect Sign(string name) => new()
    {
        Texture = SignOf(name), StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
    };

    private static readonly Dictionary<string, ImageTexture> Drawn = [];

    // One letter for each pixel. In the mouse l, m and r are the parts that can be lit.
    private static readonly string[] Mouse =
    [
        "..#########..", ".#lll#m#rrr#.", "#llll#m#rrrr#", "#llll#m#rrrr#", "#llll#m#rrrr#", "#lllll#rrrrr#", "#############",
        "#wwwwwwwwwww#", "#wwwwwwwwwww#", "#wwwwwwwwwww#", "#wwwwwwwwwww#", ".#wwwwwwwww#.", "..#########..",
    ];
    private static readonly Dictionary<string, string[]> Signs = new()
    {
        ["box"] = ["nn.nn.nn.nn", "n.........n", "...........", "n.........n", "n.........n", "...........", "n.........n", "nn.nn.nn.nn"],
        ["around"] = [".....y.....", "....yyy....", ".....y.....", "..y.....y..", ".y.......y.", "yyy.....yyy", ".y.......y.", "..y.....y..", ".....y.....", "....yyy....", ".....y....."],
        ["turn"] = ["..y..", ".yyy.", "yyyyy", ".....", ".....", ".....", "yyyyy", ".yyy.", "..y.."],
        ["edge"] = ["#############", "#wwwwwwwwwyy#", "#wwwwwwwwwyy#", "#wwwwwwwywyy#", "#wwwwyyyyyyy#", "#wwwwwwwywyy#", "#wwwwwwwwwyy#", "#wwwwwwwwwyy#", "#############"],
        ["key_left"] = [".......", "..k....", ".kk....", "kkkkkkk", ".kk....", "..k....", "......."],
        ["key_right"] = [".......", "....k..", "....kk.", "kkkkkkk", "....kk.", "....k..", "......."],
        ["key_up"] = ["...k...", "..kkk..", ".kkkkk.", "...k...", "...k...", "...k...", "...k..."],
        ["key_down"] = ["...k...", "...k...", "...k...", "...k...", ".kkkkk.", "..kkk..", "...k..."],
        ["todo"] = ["ddddddd", "d.....d", "d.....d", "d.....d", "d.....d", "d.....d", "ddddddd"],
        ["now"] = ["yy.....", "yyyy...", "yyyyyy.", "yyyyyyy", "yyyyyy.", "yyyy...", "yy....."],
        ["done"] = [".......", "......n", ".....nn", "n...nn.", "nn.nn..", ".nnn...", "..n...."],
        ["blank"] = [".......", ".......", ".......", ".......", ".......", ".......", "......."],
    };

    private static ImageTexture SignOf(string name)
    {
        if (Drawn.TryGetValue(name, out ImageTexture? known)) return known;
        char lit = name switch { "left" => 'l', "right" => 'r', "wheel" => 'm', _ => ' ' };
        string[] rows = lit == ' ' ? Signs[name] : Mouse;
        var image = Image.CreateEmpty(rows[0].Length, rows.Length, false, Image.Format.Rgba8);
        for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < rows[y].Length; x++)
                image.SetPixel(x, y, rows[y][x] is var c && c == lit ? Gold : c switch
                {
                    '#' => Ink, 'w' or 'l' or 'r' => new Color("d9d2f5"), 'm' => new Color("9a92c4"), 'y' => Gold, 'n' => new Color("8fffb0"), 'd' => new Color("7a739c"), 'k' => new Color("2a2350"), _ => Colors.Transparent,
                });
        return Drawn[name] = ImageTexture.CreateFromImage(image);
    }
}
