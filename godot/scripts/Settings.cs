using System;
using System.IO;
using Godot;

namespace HoloRts;

/// <summary>What the player has chosen on the settings page. A change takes effect at once and is kept in settings.cfg for the next time.</summary>
public static class Settings
{
    /// <summary>The self-test uses a file of its own.</summary>
    public static string Path = Default;
    private const string Default = "user://settings.cfg";
    /// <summary>Off when the command line decides about the window: for screenshots, measurements and tests.</summary>
    public static bool OwnsWindow = true;

    private static readonly Vector2I[] AllSizes = [new(1280, 720), new(1600, 900), new(1920, 1080), new(2560, 1440)];
    /// <summary>How fast the view moves, in percent.</summary>
    public static readonly int[] Speeds = [50, 75, 100, 150, 200];

    private static readonly ConfigFile Kept = new();
    private static bool _full, _edge = true, _words = true, _vietnamese;
    private static Vector2I _size = AllSizes[1];
    private static int _speed = 100;

    /// <summary>Reads the file. Whatever is missing or makes no sense stays as it is without a file.</summary>
    public static void Load()
    {
        Kept.Clear();
        // Godot names the folder after the game. The one without pets has its own, and before that it had another name.
        if (Path != Default || Godot.FileAccess.FileExists(Path)) Kept.Load(Path);
        else foreach (string older in (string[])["Mascot Mayhem", "Hololive RTS Prototype"]) if (Kept.Load(OS.GetUserDataDir().GetBaseDir().PathJoin(older + "/settings.cfg")) == Error.Ok) break;
        _full = Get("display", "full_screen", !Fits(AllSizes[1]));   // a small screen has no room for the usual window
        _size = Get("display", "window", AllSizes[1]);
        if (Array.IndexOf(AllSizes, _size) < 0) _size = AllSizes[1];
        _edge = Get("camera", "edge_scroll", true);
        _speed = Mathf.Clamp(Get("camera", "speed", 100), Speeds[0], Speeds[^1]);
        _words = Get("help", "words", true);
        _vietnamese = Get("help", "language", "en") == "vi";
        Speech.Use(Speech.Forced ?? _vietnamese);
        ApplyWindow();
    }

    /// <summary>A value somebody has written into the file by hand may be of the wrong kind.</summary>
    public static T Get<[MustBeVariant] T>(string section, string key, T without)
    {
        if (!Kept.HasSectionKey(section, key)) return without;
        Variant v = Kept.GetValue(section, key);
        return v.VariantType == Variant.From(without).VariantType ? v.As<T>() : without;
    }

    public static void Set<[MustBeVariant] T>(string section, string key, T value)
    {
        Kept.SetValue(section, key, Variant.From(value));
        Directory.CreateDirectory(ProjectSettings.GlobalizePath(Path.GetBaseDir()));
        Kept.Save(Path);
    }

    // ---- The window ----

    /// <summary>The sizes that leave room for the frame of the window on this screen.</summary>
    public static Vector2I[] Sizes => Array.FindAll(AllSizes, Fits);

    private static bool Headless => DisplayServer.GetName() == "headless";
    private static bool Fits(Vector2I size) => !OwnsWindow || Headless || DisplayServer.ScreenGetSize() is var screen && size.X < screen.X && size.Y < screen.Y;

    public static bool FullScreen
    {
        get => _full;
        set { _full = value; Set("display", "full_screen", value); ApplyWindow(); }
    }

    /// <summary>Of the window when it does not fill the screen.</summary>
    public static Vector2I WindowSize
    {
        get => _size;
        set { _size = value; _full = false; Set("display", "window", value); Set("display", "full_screen", false); ApplyWindow(); }
    }

    private static void ApplyWindow()
    {
        if (!OwnsWindow || Headless) return;
        Window w = ((SceneTree)Engine.GetMainLoop()).Root;
        if (_full) w.Mode = Window.ModeEnum.ExclusiveFullscreen;
        else
        {
            if (w.Mode != Window.ModeEnum.Windowed) w.Mode = Window.ModeEnum.Windowed;
            if (w.Size != _size) { w.Size = _size; w.MoveToCenter(); }
        }
        // With a second screen the mouse would slip off the edge that is meant to move the view.
        Input.MouseMode = _full ? Input.MouseModeEnum.Confined : Input.MouseModeEnum.Visible;
    }

    // ---- The view ----

    /// <summary>Does the view move when the mouse touches the edge of the window?</summary>
    public static bool EdgeScroll { get => _edge; set { _edge = value; Set("camera", "edge_scroll", value); } }

    public static int ScrollSpeed { get => _speed; set { _speed = value; Set("camera", "speed", value); } }

    /// <summary>Are the words of the game explained next to the texts they are used in?</summary>
    public static bool WordHelp { get => _words; set { _words = value; Set("help", "words", value); } }

    /// <summary>English otherwise.</summary>
    public static bool Vietnamese { get => _vietnamese; set { _vietnamese = value; Set("help", "language", value ? "vi" : "en"); Speech.Use(value); } }
}

/// <summary>The settings, in the main menu and in the pause menu.</summary>
public partial class SettingsPage(Action back, Action? again = null) : CenterContainer
{
    private const int Width = 380, Name = 84;
    /// <summary>The page has to be made anew when the language changes, and so has the rest of the menu.</summary>
    private readonly Action? _again = again;
    private Control _screen = null!;
    private Vector2I[] _sizes = [];

    public SettingsPage() : this(() => { }) { }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        _sizes = Settings.Sizes;
        VBoxContainer box = Ui.Column(8);
        AddChild(box);
        box.AddChild(Ui.Text("SETTINGS", 2, Ui.Gold));
        PanelContainer panel = Ui.Panel("panel");
        box.AddChild(panel);
        VBoxContainer rows = Ui.Column(5);
        panel.AddChild(rows);

        HBoxContainer language = Ui.Line(3);
        language.Alignment = BoxContainer.AlignmentMode.Center;
        Label title = Ui.Text("LANGUAGE", 1, Ui.Gold, HorizontalAlignment.Right);
        title.CustomMinimumSize = new Vector2(Name, 0);
        language.AddChild(title);
        language.AddChild(new DropDown(["English", "Tiếng Việt"], Settings.Vietnamese ? 1 : 0, Width - 3, i => { Settings.Vietnamese = i == 1; if (_again != null) Callable.From(_again).CallDeferred(); }));
        rows.AddChild(language);
        rows.AddChild(Ui.Choice("SOUND", [.. Array.ConvertAll(Sound.Steps, s => s == 0 ? "OFF" : $"{s}")], Array.FindIndex(Sound.Steps, s => s >= Sound.Volume), i => Sound.Volume = Sound.Steps[i], Width, Name));
        rows.AddChild(_screen = Ui.Choice("SCREEN", ["FULL", .. Array.ConvertAll(_sizes, s => $"{s.X}x{s.Y}")], Lit, i => { if (i == 0) Settings.FullScreen = true; else Settings.WindowSize = _sizes[i - 1]; }, Width, Name));
        rows.AddChild(Note("F11 switches between full screen and window at any time"));
        rows.AddChild(new Control { CustomMinimumSize = new Vector2(0, 2) });
        rows.AddChild(Ui.Choice("CAMERA SPEED", [.. Array.ConvertAll(Settings.Speeds, s => $"{s}%")], Array.FindIndex(Settings.Speeds, s => s >= Settings.ScrollSpeed), i => Settings.ScrollSpeed = Settings.Speeds[i], Width, Name));
        rows.AddChild(Ui.Choice("EDGE SCROLL", ["ON", "OFF"], Settings.EdgeScroll ? 0 : 1, i => Settings.EdgeScroll = i == 0, Width, Name));
        rows.AddChild(Note("ON: move the mouse to the edge of the screen to move the camera.\nIn a window, holding the mouse wheel down and dragging is easier"));
        rows.AddChild(Ui.Choice("KEYWORD TIPS", ["ON", "OFF"], Settings.WordHelp ? 0 : 1, i => Settings.WordHelp = i == 0, Width, Name));
        HBoxContainer below = Ui.Line(4);
        below.Alignment = BoxContainer.AlignmentMode.Center;
        below.AddChild(Ui.Button("BACK", back, 130));
        below.AddChild(Ui.Button("LOG FOLDER", Journal.Show, 130));
        box.AddChild(below);
    }

    private static Label Note(string text) => Ui.Airy(Ui.Text(text, 1, Ui.Dim));

    /// <summary>Which of the buttons for the screen is lit: the first for full screen, none for a size that is not offered here.</summary>
    private int Lit => Settings.FullScreen ? 0 : Array.IndexOf(_sizes, Settings.WindowSize) is >= 0 and var i ? i + 1 : -1;

    /// <summary>F11 changes it behind the back of this page.</summary>
    public override void _Process(double delta)
    {
        int lit = Lit;
        for (int i = 0; i <= _sizes.Length; i++) if (_screen.GetChild<Button>(i + 1) is { } b && b.ButtonPressed != (i == lit)) b.SetPressedNoSignal(i == lit);
    }
}
