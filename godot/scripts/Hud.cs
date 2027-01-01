using System;
using System.Collections.Generic;
using System.Linq;
using Game.Sim;
using Godot;
using GameSim = Game.Sim.Sim;

namespace HoloRts;

public partial class Hud(Main main) : Control
{
    private Label _penlight = null!, _kirameki = null!, _supply = null!, _clock = null!, _message = null!, _prompt = null!;
    private Console _console = null!;
    private PixelLayer _overlay = null!;
    private Label _overlayTitle = null!, _overlayText = null!;
    private Button _resume = null!, _again = null!, _watch = null!, _replay = null!, _save = null!, _load = null!, _look = null!, _settings = null!;
    /// <summary>The pause menu, and what takes its place when a page of it is opened.</summary>
    private Control _pausePage = null!, _savePage = null!, _loadPage = null!, _settingsPage = null!;
    private GridContainer _choices = null!;
    private Score _score = null!;
    /// <summary>Only in the tutorial.</summary>
    public Tutorial? Lesson { get; private set; }
    private LineEdit _saveName = null!;
    private Roster? _roster;
    private float _messageTime;
    private int _missiles;
    /// <summary>The match is over and the last word has been said.</summary>
    private bool _over;
    public Rect2 MinimapArea => _console.MinimapArea;
    /// <summary>Middle of a button of the command card, 0 to 8, in window coordinates.</summary>
    /// <summary>For screenshots: the number of a button, or a spot such as 300,400.</summary>
    public void PointAt(string what) { if (what == "") _console.Pointer = null; else if (what.Split(',') is [var x, var y]) _console.Pointer = new Vector2(float.Parse(x), float.Parse(y)); else _console.PointAt(int.Parse(what)); }
    public Vector2 ButtonAt(int slot) => _console.ButtonAt(slot);
    /// <summary>Middle of the picture of a group, in window coordinates, or null when it is not there.</summary>
    public Vector2? GroupAt(int n) => _console.GroupAt(n);
    /// <summary>Where the words Penlight, Kirameki and Supply stand for themselves, in the pixels of the console.</summary>
    public readonly List<(string Word, Control[] Parts)> Purse = [];
    /// <summary>A word somebody has asked about, and where its box goes: the upper left corner.</summary>
    public (Word Word, Vector2 At)? Asked;
    /// <summary>The words that are explained right now.</summary>
    public IReadOnlyList<Word> Explained => _console.Explained;

    public Hud() : this(null!) { }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        var layer = new PixelLayer { Layer = 3 };
        AddChild(layer);
        layer.Root.AddChild(_console = new Console(main));

        PanelContainer top = Ui.Panel($"{main.Data.Factions[main.Sim.Players[main.Human].Faction].Id}_screen", 4);
        top.MouseFilter = MouseFilterEnum.Ignore;
        layer.Root.AddChild(top);
        HBoxContainer bar = Ui.Line(4);
        top.AddChild(bar);
        Known("Penlight", Icon("penlight"), _penlight = Number(34));
        Known("Kirameki", Icon("kirameki"), _kirameki = Number(34));
        Known("Supply", Icon("supply"), _supply = Number(60));
        bar.AddChild(_clock = Number(28));
        void Known(string word, params Control[] parts) { foreach (Control c in parts) bar.AddChild(c); Purse.Add((word, parts)); }
        top.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight, LayoutPresetMode.Minsize, 2);
        top.GrowHorizontal = GrowDirection.Begin;
        if (main.Replay != null)
        {
            layer.Root.AddChild(new ReplayBar(main));
            layer.Root.AddChild(new Ledger(main));
            top.Visible = false;
        }

        if (main.Sim.Players.Length > 2 && main.Replay == null)
        {
            layer.Root.AddChild(_roster = new Roster(main));
            _roster.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight, LayoutPresetMode.Minsize, 2);
            _roster.GrowHorizontal = GrowDirection.Begin;
            _roster.OffsetTop = 27; _roster.OffsetBottom = 27 + _roster.CustomMinimumSize.Y;
        }

        static Label Number(int width) { Label l = Ui.Text("", 1, null, HorizontalAlignment.Left); l.CustomMinimumSize = new Vector2(width, 0); return l; }

        if (main.Learning) layer.Root.AddChild(Lesson = new Tutorial(main));

        layer.Root.AddChild(_message = Words(Ui.Gold));
        layer.Root.AddChild(_prompt = Words(Colors.White));
        Lift(_prompt, 0);
        Lift(_message, 0);
        static Label Words(Color c)
        {
            Label l = Ui.Text("", 1, c);
            l.AddThemeColorOverride("font_outline_color", Ui.Ink);
            l.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom);
            l.GrowHorizontal = GrowDirection.Both;
            l.GrowVertical = GrowDirection.Begin;   // two lines reach up, not into the console
            return l;
        }
        AddLan(layer.Root);

        AddChild(_overlay = new PixelLayer { Layer = 5, Visible = false });
        _overlay.Root.AddChild(Ui.Cover(new ColorRect { Color = new Color("0d0a1ec0") }));
        var center = Ui.Cover(new CenterContainer());
        _overlay.Root.AddChild(_pausePage = center);
        _overlay.Root.AddChild(_savePage = SavePage());
        _overlay.Root.AddChild(_loadPage = new ArchivePage(main, false, Back) { Visible = false });
        _overlay.Root.AddChild(_settingsPage = new SettingsPage(Back) { Visible = false });
        var panel = Ui.Panel("panel");
        center.AddChild(panel);
        var box = Ui.Column(6);
        panel.AddChild(box);
        box.AddChild(_overlayTitle = Ui.Text("", 4));
        box.AddChild(_overlayText = Ui.Text("", 1, Ui.Dim));
        box.AddChild(new Control { CustomMinimumSize = new Vector2(230, 2) });
        box.AddChild(_score = new Score(main));
        box.AddChild(_choices = new GridContainer { SizeFlagsHorizontal = SizeFlags.ShrinkCenter });
        _choices.AddThemeConstantOverride("h_separation", 6);
        _choices.AddThemeConstantOverride("v_separation", 6);
        _choices.AddChild(_resume = Ui.Button("RESUME", TogglePause));
        _choices.AddChild(_halt = Ui.Button("PAUSE FOR ALL", Halt));
        _choices.AddChild(_watch = Ui.Button("KEEP WATCHING", Watch));
        _choices.AddChild(_again = Ui.Button("PLAY AGAIN", Again));
        _choices.AddChild(_replay = Ui.Button("WATCH REPLAY", main.WatchLast));
        _choices.AddChild(_look = Ui.Button("VIEW MAP", () => _overlay.Visible = false));
        _choices.AddChild(_save = Ui.Button("SAVE GAME", () => OpenPage(_savePage)));
        _choices.AddChild(_load = Ui.Button("LOAD GAME", () => OpenPage(_loadPage)));
        _choices.AddChild(_settings = Ui.Button("SETTINGS", () => OpenPage(_settingsPage)));
        _choices.AddChild(_leave = Ui.Button("MAIN MENU", LeaveMatch));
        _missiles = Missiles();
        OnTick();
    }

    private static TextureRect Icon(string name) => new()
    {
        Texture = GD.Load<Texture2D>($"res://art/hud/res_{name}.png"), StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = MouseFilterEnum.Ignore,
    };

    private static void Lift(Label l, int by) => (l.OffsetTop, l.OffsetBottom) = (-146 - by, -134 - by);

    /// <summary>What the next click is for, as long as an order waits for it. Messages go above it meanwhile.</summary>
    public string Prompt => _prompt.Text;

    private void ShowPrompt()
    {
        string now = main.Control?.Prompt ?? "";
        if (now == _prompt.Text) return;
        _prompt.Text = now;
        Lift(_message, now == "" ? 0 : 13);
    }

    public void Say(string text, float seconds = 2.5f)
    {
        // A warning is not wiped away by small talk.
        if (_messageTime > 2.5f && seconds <= 2.5f) return;
        _message.Text = text;
        _messageTime = seconds;
    }

    /// <summary>Tells the player why something cannot be done. It answers a click, so it does not wait for other words to go.</summary>
    public void Refuse(string text) { _messageTime = 0; Say(text); Sound.Play("error", 0.8f, 150); }

    public bool OverlayShown => _overlay.Visible;
    public byte[] MapPicture() => _console.MapPicture();

    private Control SavePage()
    {
        var page = Ui.Cover(new CenterContainer { Visible = false });
        PanelContainer panel = Ui.Panel("panel");
        page.AddChild(panel);
        VBoxContainer box = Ui.Column(6);
        panel.AddChild(box);
        box.AddChild(Ui.Text("SAVE GAME", 2, Ui.Gold));
        box.AddChild(Ui.Text("Name your save", 1, Ui.Dim));
        box.AddChild(_saveName = new LineEdit { CustomMinimumSize = new Vector2(230, 24), MaxLength = 28, Alignment = HorizontalAlignment.Center, SelectAllOnFocus = true });
        _saveName.TextSubmitted += _ => SaveNow();
        box.AddChild(Ui.Button("SAVE", SaveNow));
        box.AddChild(Ui.Button("BACK", Back));
        return page;
    }

    /// <summary>For screenshots: "save", "load" or "settings".</summary>
    public void OpenPage(string name) => OpenPage(name switch { "save" => _savePage, "settings" => _settingsPage, _ => _loadPage });

    private void OpenPage(Control page)
    {
        foreach (Control p in (Control[])[_pausePage, _savePage, _loadPage, _settingsPage]) p.Visible = p == page;
        if (page == _settingsPage) page.FindChildren("*", "Button", true, false).OfType<Button>().First(b => !b.ToggleMode && b is not DropDown).GrabFocus();
        if (page != _savePage) return;
        _saveName.Text = $"{Archive.MapName(main.Match.Start.Map)} {_clock.Text}";
        _saveName.GrabFocus();
        _saveName.SelectAll();
    }

    private void Back()
    {
        OpenPage(_pausePage);
        (_resume.Visible ? _resume : _again.Visible ? _again : _leave).GrabFocus();
    }

    private void SaveNow()
    {
        main.SaveGame("save", _saveName.Text.Trim());
        Archive.Flush();
        OpenPage(_pausePage);
        TogglePause();
        Say(Archive.Problem != "" ? Archive.Problem : "Game saved", 3);
    }

    /// <summary>One key, one place that is written over every time.</summary>
    public void QuickSave()
    {
        if (main.Replay != null || main.Sim.Winner != -1) return;
        if (main.Online) { Refuse("Multiplayer matches cannot be saved"); return; }
        main.SaveGame("quick");
        Archive.Flush();
        Sound.Play("click");
        Say(Archive.Problem != "" ? Archive.Problem : "Quick save complete", 3);
    }

    private void Again()
    {
        if (main.Replay != null) { ShowOverlay(false, false, "", Ui.Gold); main.JumpTo(0); }
        else if (main.Online) main.ShowMenu();   // which is the room, as long as there is one
        else if (!Passed) main.PlayAgain();
        else { Main.Level = AiLevel.Easy; main.ShowMenu("maps"); }
    }

    /// <summary>The tutorial is won.</summary>
    private bool Passed => Lesson != null && main.Sim.Winner == main.Human;

    public void TogglePause()
    {
        if (_overlay.Visible && !_pausePage.Visible) { Back(); return; }
        if (_over) { _overlay.Visible = !_overlay.Visible; return; }   // the same menu again, after a look around
        if (main.Sim.Winner != -1 || _watch.Visible && _overlay.Visible) return;
        if (main.Online) { ToggleMenu(); return; }
        main.Paused = !main.Paused;
        ShowOverlay(main.Paused, false, "PAUSED", Ui.Gold);
    }

    /// <summary>A player of the side that won, or -2 for a draw.</summary>
    public void ShowResult(int w)
    {
        bool won = main.Sim.Allied(main.Human, w), many = main.Sim.Players.Length > 2, team = w >= 0 && main.Sim.Players.Count(p => main.Sim.Allied(p.Id, w)) > 1;
        Sound.Play(won || main.Demo || w < 0 ? "victory" : "defeat");
        if (w < 0) ShowOverlay(true, true, "DRAW", Ui.Gold);
        else if (Passed) { Tutorial.Finished(main.Course); ShowOverlay(true, true, "TUTORIAL COMPLETE", Ui.Gold); }
        else if (!main.Demo) ShowOverlay(true, true, won ? "VICTORY!" : "DEFEAT", won ? Ui.Gold : new Color("ff7a6b"));
        else if (!many) ShowOverlay(true, true, $"{main.Sim.FactionOf(w).Name.ToUpperInvariant()} WINS", Ui.FactionColor(main.Sim.Players[w].Faction));
        else if (team) ShowOverlay(true, true, $"TEAM {(won ? 1 : 2)} WINS", Ui.Gold);
        else ShowOverlay(true, true, $"{main.NameOf(w).ToUpperInvariant()} WINS", Ui.Sides[main.SideOf(w)]);
    }

    /// <summary>A replay of a match that was left early has nothing more to show.</summary>
    public void ShowEnd() => ShowOverlay(true, true, "END OF REPLAY", Ui.Gold);

    /// <summary>The rules failed. The last automatic save is from before that.</summary>
    public void ShowBroken()
    {
        ShowOverlay(true, true, "SOMETHING WENT WRONG", new Color("ff7a6b"));
        _overlayText.Text = "An error stopped this match. Try the last automatic save under LOAD GAME.\nDetails are in the log: SETTINGS, LOG FOLDER";
        _score.Visible = _look.Visible = _replay.Visible = false;
        _choices.Columns = 1;
        _load.Visible = _settings.Visible = true;
    }

    /// <summary>The player's side is out, but others are still at it.</summary>
    private void Lost()
    {
        Sound.Play("defeat");
        main.Paused = !main.Online;   // the others do not wait for that
        ShowOverlay(true, true, "DEFEAT", new Color("ff7a6b"), true);
    }

    /// <summary>From now on the player only looks on, at the whole map.</summary>
    private void Watch()
    {
        main.Demo = true;
        main.Paused = false;
        main.Control.Selection.Clear();
        _overlay.Visible = false;
    }

    private void Eliminated(SimEvent e)
    {
        if (main.Sim.Players.Length < 3 || main.Sim.Winner != -1) return;
        FactionDef f = main.Sim.FactionOf(e.Owner);
        if (main.Demo || !main.Sim.Allied(main.Human, e.Owner)) Announce("learned", $"{main.NameOf(e.Owner)} ({f.Name}) has been eliminated", 5);
        else if (main.Sim.Players.All(p => p.Defeated || !main.Sim.Allied(main.Human, p.Id))) Lost();
        else if (e.Owner == main.Human) Announce("alarm", "All your buildings are destroyed. Your allies fight on!", 6);
        else Announce("alarm", $"Your ally {main.NameOf(e.Owner)} has been eliminated", 5);
    }

    private void ShowOverlay(bool show, bool over, string title, Color color, bool goesOn = false)
    {
        _overlay.Visible = show;
        _over = show && over && !goesOn;
        _overlayTitle.Text = title;
        _overlayTitle.AddThemeColorOverride("font_color", color);
        bool replay = main.Replay != null;
        _overlayText.Text = over ? Passed ? "You are ready for a real match. The difficulty is set to EASY for your first one." : $"Match time {_clock.Text}" : replay ? "F10 or Esc: resume the replay" : "F10 or Esc: resume the match";
        _resume.Visible = !over;
        _again.Visible = over;
        _again.Text = replay ? "WATCH AGAIN" : Passed ? "PLAY A REAL MATCH" : "PLAY AGAIN";
        _score.Visible = _over;
        _choices.Columns = _over ? 2 : 1;   // the table needs the room
        _settings.Visible = !over;
        _watch.Visible = goesOn;
        _look.Visible = over && !goesOn;
        _replay.Visible = over && !goesOn && !replay && main.HasReplay;
        _save.Visible = !over && !replay && Archive.Enabled;
        _load.Visible = !over && !replay;
        _resume.Text = "RESUME";
        LanButtons(over, goesOn);
        OpenPage(_pausePage);
        if (show) (goesOn ? _watch : !over ? _resume : _again.Visible ? _again : _leave).GrabFocus();
    }

    // ---- News ----

    /// <summary>Something of the player's is ready. Weight: 0.2 for a hatchling's first form up to 1 for a cruiser or a new base.</summary>
    public sealed record News(FixVec2 At, Color Color, float Weight, int Tick)
    {
        public float Life => 0.8f + Weight * 1.4f;   // seconds
    }
    public readonly List<News> Ready = [];

    public void Report(FixVec2 at, Color color, float weight)
    {
        int now = main.Sim.Tick;
        weight = Mathf.Clamp(weight, 0.2f, 1);
        Ready.RemoveAll(n => now - n.Tick > n.Life * GameSim.TicksPerSecond);
        // Pairs and whole broods come out together: one ping, that of the biggest.
        if (Ready.FindIndex(n => now - n.Tick < 12 && n.Color == color && (n.At - at).LengthSquared < Fix.FromInt(16)) is >= 0 and var i)
        {
            if (Ready[i].Weight < weight) Ready[i] = Ready[i] with { Weight = weight };
            return;
        }
        Ready.Add(new News(at, color, weight, now));
    }

    /// <summary>How much a finished unit or building matters: by the supply it takes, or by its price.</summary>
    private static float Weight(EntityDef d) => d.Kind == EntityKind.Unit ? 0.15f + d.SupplyHalves / 14f : d.IsHq ? 1 : 0.3f + (d.Cost + d.Gas) / 800f;

    // ---- Alarms ----

    /// <summary>Something of the player's is under attack. Pinged: the tick when the minimap last pointed there.</summary>
    public sealed record Alarm(FixVec2 At, Color Color) { public int Pinged, LastHit; }
    public const int PingTicks = 4 * GameSim.TicksPerSecond;
    private const int AlarmAgain = 10 * GameSim.TicksPerSecond, AlarmKept = 45 * GameSim.TicksPerSecond;
    private static readonly Fix AlarmReach = Fix.FromInt(14);
    /// <summary>Oldest first.</summary>
    public readonly List<Alarm> Alarms = [];
    private readonly Dictionary<string, int> _said = [];
    private int _jump;
    private ulong _jumped;

    /// <summary>The place of the latest alarm. Asked again within two seconds, it goes on to older ones. Null if all has been quiet.</summary>
    public FixVec2? NextAlarm()
    {
        if (Alarms.Count == 0) return null;
        _jump = Time.GetTicksMsec() - _jumped < 2000 ? _jump + 1 : 0;
        _jumped = Time.GetTicksMsec();
        return Alarms[Alarms.Count - 1 - _jump % Alarms.Count].At;
    }

    /// <summary>Hits by the enemy in this tick. The victim may be dead already.</summary>
    private void WatchAttacks()
    {
        int now = main.Sim.Tick;
        Alarms.RemoveAll(a => now - a.LastHit > AlarmKept);
        foreach (SimEvent e in main.Sim.Events)
        {
            if (e.Type is not (SimEventType.Attack or SimEventType.Bounce or SimEventType.Cast) || !main.Sim.Hostile(main.Human, e.Owner)) continue;
            if (e.Type == SimEventType.Cast && main.Data.Abilities[e.What] is { Kind: AbilityKind.Storm } storm
                && Array.Find(main.Sim.Entities, u => u.Alive && u.IsUnit && !u.Inside && u.Owner == main.Human && (u.Pos - e.To).LengthSquared <= storm.Radius * storm.Radius) is { } wet) Raise(wet.Def, wet.Pos);
            if (e.Target == 0) continue;
            if (e.Type == SimEventType.Cast && main.Data.Abilities[e.What].Kind == AbilityKind.Parasite) continue;   // a spy is not announced
            Entity victim = main.Sim.Entities[e.Target & main.Sim.Entities.Length - 1];   // keeps its data until the slot is used again
            if (victim.Id != e.Target || victim.Def.IsMine || victim.Def.IsLaunched) continue;
            if (victim.Owner == main.Human) Raise(victim.Def, victim.Pos);
            else if (victim.IsBuilding && main.Sim.Allied(main.Human, victim.Owner)) Raise(victim.Def, victim.Pos, main.NameOf(victim.Owner));
        }

        void Raise(EntityDef d, FixVec2 at, string ally = "")
        {
            (string text, Color color) = ally != "" ? ($"Your ally {ally} is under attack!", new Color("ffb0e6")) : d.Kind == EntityKind.Building ? ("Your base is under attack!", new Color("ff4a3d")) : d.IsWorker ? ("Your workers are under attack!", new Color("ff9d2e")) : ("Your forces are under attack!", new Color("ffe14a"));
            bool fighters = d.Kind == EntityKind.Unit && !d.IsWorker;
            if (Alarms.Find(a => (a.At - at).LengthSquared < AlarmReach * AlarmReach) is { } known)
            {
                bool still = now - known.LastHit < AlarmAgain;
                known.LastHit = now;
                if (still && now - known.Pinged < AlarmAgain) return;
                Alarms.Remove(known);
            }
            // A battle on screen needs no alarm, but a base may burn in a corner of it.
            else if (fighters && main.World.OnScreen(at)) return;
            Alarms.Add(new Alarm(at, color) { Pinged = now, LastHit = now });
            Sound.Play("ping", 0.8f);
            if (Alarms.Count > 8) Alarms.RemoveAt(0);
            if (_said.TryGetValue(text, out int last) && now - last < AlarmAgain) return;
            _said[text] = now;
            Sound.Play("alarm", 0.7f, 1000);
            Say(text, 4);
        }
    }

    private void Announce(string sound, string text, float seconds) { Say(text, seconds); Sound.Play(sound); }

    private static string Half(int halves) => halves % 2 == 0 ? $"{halves / 2}" : $"{halves / 2}.5";

    public void OnTick()
    {
        Player p = main.Sim.Players[main.Human];
        int s = main.Sim.Tick / GameSim.TicksPerSecond;
        _penlight.Text = $"{p.Minerals}";
        _kirameki.Text = $"{p.Gas}";
        _supply.Text = $"{Half(p.SupplyUsed)}/{Half(p.SupplyCap)}";
        _clock.Text = $"{s / 60}:{s % 60:00}";
        _supply.Modulate = p.SupplyUsed >= p.SupplyCap ? new Color(1, 0.6f, 0.5f) : Colors.White;
        foreach (SimEvent e in main.Sim.Events)
        {
            if (e.Type == SimEventType.Eliminated) Eliminated(e);
            if (main.Demo) continue;
            bool mine = e.Owner == main.Human;
            if (e.Type >= SimEventType.PetNear) PetNews(e);
            else if (e.Type == SimEventType.Spawn && mine && (!e.Def.Summoned || e.Def.Faction >= 0 && main.Data.Factions[e.Def.Faction].WarpsIn) && !e.Def.IsMine && !e.Def.IsMissile)
            {
                float weight = Weight(e.Def);
                Report(e.To, new Color("7dff9a"), weight);
                Sound.Speak(e.Def, true, 0.4f + 0.4f * Mathf.Min(1, weight), 500);
            }
            else if (e.Type == SimEventType.BuildingDone && mine)
            {
                Report(e.To, new Color("6fd3ff"), Weight(e.Def));
                Sound.Play("built", 0.8f);
                Say($"{e.Def.Name} complete", 2);
            }
            else if (e.Type == SimEventType.BuildFailed && mine) Refuse(main.Sim.Get(e.Entity) is { Aloft: true } ? $"{e.Def.Name} cannot land there" : $"Cannot build {e.Def.Name}");
            else if (e.Type == SimEventType.ResearchDone && mine)
            {
                Report(e.To, new Color("d29bff"), main.Data.Upgrades[e.What].Levels > 1 ? 0.5f + 0.15f * p.Levels[e.What] : 0.75f);
                Announce("learned", $"Research complete: {main.Data.Upgrades[e.What].Name}{(main.Data.Upgrades[e.What].Levels > 1 ? $" {p.Levels[e.What]}" : "")}", 2.5f);
            }
            else if (e.Type == SimEventType.NukeLaunched) Announce("siren", mine ? "Final Verdict launched. Keep the Otomo Phantom still!" : "WARNING: Final Verdict incoming!", 6);
            else if (e.Type == SimEventType.Taken && mine) Announce("alarm", e.Def.Kind == EntityKind.Building ? "Your Hall of Justice has been corrupted!" : $"The enemy has taken control of your {e.Def.Name}!", 5);
        }
        if (!main.Demo) WatchAttacks();
        int ready = Missiles();
        if (ready != _missiles) { if (ready > _missiles && !main.Demo) Announce("learned", "Final Verdict armed", 2.5f); _missiles = ready; }
    }

    /// <summary>Giants and the gifts of the other side matter to everybody, small pets only to those next to them.</summary>
    private void PetNews(SimEvent e)
    {
        if (e.Type == SimEventType.Finished) return;
        if (e.Type == SimEventType.Revived) { if (e.Owner == main.Human) Report(e.To, new Color("ffb35a"), 0.35f); return; }
        PetDef p = main.Data.Pets.Kinds[e.What];
        if (e.Type is SimEventType.SkillNear or SimEventType.SkillHit or SimEventType.SkillOver)
        {
            // Only for those who fight it: what comes, and what helps
            SkillDef s = p.Skills[e.Target];
            if (e.Type == SimEventType.SkillNear && main.Sim.Get(e.Entity) is { } giant && main.Sim.Fights(main.Human, giant)) Say($"{p.Name}: {s.Name}\n{s.Counter}", 2.6f);   // more urgent than an alarm
            return;
        }
        bool ours = e.Owner >= 0 && main.Sim.Allied(main.Human, e.Owner);
        string who = e.Owner >= 0 ? main.Sim.Players.Length > 2 || main.Named ? main.NameOf(e.Owner) : "The enemy" : "";
        var gold = new Color("ffcf52");
        switch (e.Type)
        {
            case SimEventType.PetNear:
                Report(e.To, gold, 1);
                Announce("chime", $"Myth approaching: {p.Name} arrives in {main.Data.Pets.Notice / GameSim.TicksPerSecond} s", 5);
                break;
            case SimEventType.PetCame when p.Giant:
                Report(e.To, gold, 1);
                Announce("chime", $"{p.Name} has arrived. Beat it to claim {p.Gift}", 5);
                break;
            case SimEventType.PetCame when main.Sim.Camps.Exists(c => c.Pet == e.Entity && c.Side == main.Sim.Players[main.Human].Start):
                Report(e.To, gold, 0.5f);
                Say($"{p.Name} is asleep near your base", 2.5f);
                Sound.Play("chime", 0.5f);
                break;
            case SimEventType.PetBeaten when p.Giant:
                Report(e.To, gold, 1);
                Announce("chime", ours ? $"{p.Name} is beaten. Stand at its box for {main.Data.Pets.BoxOpens / GameSim.TicksPerSecond} s to open it" : $"{who} has beaten {p.Name}. You can still claim its box!", 5);
                break;
            case SimEventType.PetBeaten when ours: Say($"{p.Name} is beaten. Pick up its box", 2.5f); break;
            case SimEventType.GiftTaken when ours: Announce("learned", $"Gift claimed: {p.Gift}{(p.Effect.Call >= 0 ? " (F2 to use it)" : "")}\n{p.Tip}", 6); break;
            case SimEventType.GiftTaken when p.Giant || main.Sim.Players.Length == 2: Announce(p.Giant ? "alarm" : "ping", $"{who} claimed {p.Gift}\n{p.Tip}", p.Giant ? 6 : 4); break;
            case SimEventType.GiftLost when p.Giant: Say($"Nobody claimed {p.Name}'s box", 3); break;
            case SimEventType.GiftOver when e.Owner == main.Human: Say($"{p.Gift} has expired", 2.5f); break;
            case SimEventType.Called when !ours: Announce("siren", $"{who} calls the Ancient One!", 5); break;
        }
    }

    public void TogglePets() => _console.TogglePets();
    /// <summary>The words in the middle of the screen, or "".</summary>
    public string Message => _message.Text;
    public bool PetListShown => _console.PetListShown;
    public Vector2 PetTabAt => _console.PetTabAt;
    /// <summary>What the board says below its pictures, for the self-test.</summary>
    public IReadOnlyList<string> PetWords => _console.PetWords;

    private int Missiles() => main.Sim.Entities.Count(e => e.Alive && e.Loaded && e.Owner == main.Human);

    public override void _Process(double delta)
    {
        _messageTime -= (float)delta;
        if (_messageTime <= 0) _message.Text = "";
        ShowPrompt();
        LanFrame();
    }
}

/// <summary>Who plays: a square for everybody in the colour of the minimap, allies first. Whoever is out is crossed off.</summary>
public partial class Roster : Control
{
    private const int Square = 9, Gap = 3, Versus = 18;
    private readonly Main _main;
    private readonly Player[] _friends, _foes;

    public Roster() : this(null!) { }

    public Roster(Main main)
    {
        _main = main;
        _friends = [.. main?.Sim.Players.Where(p => main.Sim.Allied(main.Human, p.Id)) ?? []];
        _foes = [.. main?.Sim.Players.Where(p => !main.Sim.Allied(main.Human, p.Id)) ?? []];
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2((_friends.Length + _foes.Length) * (Square + Gap) - Gap + Versus + 8, Square + 8);
    }

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(Ui.Ink, 0.75f));
        float x = 4;
        foreach (Player p in _friends) One(p);
        DrawString(Ui.Theme.DefaultFont, new Vector2(x + 1, 12), Speech.In("vs"), HorizontalAlignment.Left, -1, 10, Ui.Dim);
        x += Versus - Gap;
        foreach (Player p in _foes) One(p);

        void One(Player p)
        {
            var at = new Rect2(x, 4, Square, Square);
            Color c = Ui.Sides[_main.SideOf(p.Id)];
            DrawRect(at, p.Defeated ? c.Darkened(0.75f) : c);
            if (p.Id == _main.Human && !_main.Demo) DrawRect(at.Grow(1), Colors.White, false, 1);
            for (int k = 1; p.Defeated && k < Square - 1; k++) { DrawRect(new Rect2(at.Position + new Vector2(k, k), Vector2.One), c); DrawRect(new Rect2(at.Position + new Vector2(k, Square - 1 - k), Vector2.One), c); }
            x += Square + Gap;
        }
    }
}

public partial class Minimap(Main main) : Control
{
    /// <summary>Pixels along one edge, whatever the size of the map.</summary>
    public const int Pixels = 128;
    /// <summary>Cells along one edge of the map.</summary>
    private int N => main.Sim.Map.Size;
    private readonly byte[] _pixels = new byte[Pixels * Pixels * 3];
    private Color[] _ground = [];
    private Image _image = null!;
    private ImageTexture _texture = null!;
    private int _tick = -100;
    private bool _drag;
    private Texture2D _alert = null!;

    public Minimap() : this(null!) { }

    public override void _Ready()
    {
        _ground = Ground(main.Sim.Map);
        _image = Image.CreateEmpty(Pixels, Pixels, false, Image.Format.Rgb8);
        _texture = ImageTexture.CreateFromImage(_image);
        TextureFilter = TextureFilterEnum.Nearest;
        ClipContents = true;
        _alert = GD.Load<Texture2D>("res://art/ui/alert.png");
    }

    public override void _Process(double delta)
    {
        QueueRedraw();
        // An order can be given here too, and the mouse shows it.
        MouseDefaultCursorShape = Cursors.ShapeOf(main.Control.Targeting ? main.Control.Pointing : Pointer.Arrow);
        if (main.Sim.Tick - _tick < 5) return;
        _tick = main.Sim.Tick;
        byte[] vision = main.Sim.Players[main.Human].Vision;
        for (int i = 0; i < Pixels * Pixels; i++)
        {
            int cell = CellAt(i, N);
            float f = main.Demo ? 1 : vision[cell] switch { 2 => 1, 1 => 0.65f, _ => 0.4f };
            Color ground = _ground[i];
            if (main.World.CreepSeen(cell)) ground = ground.Lerp(new Color(0.42f, 0.22f, 0.66f), 0.75f);
            Set(i, ground * f);
        }
        for (int s = 0; s < main.Sim.SlotCount; s++)
        {
            Entity e = main.Sim.Entities[s];
            if (!e.Alive || e.Def.IsPet || !(e.Roams ? main.World.Visible_(e) : main.World.Knows(e))) continue;
            Color c = e.Def.IsGeyser ? new Color(1, 0.45f, 0.85f) : e.IsResource ? new Color(0.3f, 0.95f, 0.9f) : Ui.Sides[main.SideOf(e.Owner)];
            int cell = main.Sim.CellOf(e.Pos), x0 = (e.IsUnit ? cell % N : e.Aloft ? cell % N - e.Def.Width / 2 : e.CellX) * Pixels / N, y0 = (e.IsUnit ? cell / N : e.Aloft ? cell / N - e.Def.Height / 2 : e.CellY) * Pixels / N;
            int w = e.IsUnit ? 1 : Math.Max(1, e.Def.Width * Pixels / N), h = e.IsUnit ? 1 : Math.Max(1, e.Def.Height * Pixels / N);
            for (int y = Math.Max(0, y0); y < Math.Min(Pixels, y0 + h); y++) for (int x = Math.Max(0, x0); x < Math.Min(Pixels, x0 + w); x++) Set(y * Pixels + x, c);
        }
        _image.SetData(Pixels, Pixels, false, Image.Format.Rgb8, _pixels);
        _texture.Update(_image);

        void Set(int i, Color c) { _pixels[i * 3] = (byte)(c.R * 255); _pixels[i * 3 + 1] = (byte)(c.G * 255); _pixels[i * 3 + 2] = (byte)(c.B * 255); }
    }

    public byte[] Png() { _tick = -100; _Process(0); return _image.SavePngToBuffer(); }

    /// <summary>The cell of the map in the middle of a pixel.</summary>
    private static int CellAt(int pixel, int n) => (pixel / Pixels * 2 + 1) * n / (Pixels * 2) * n + (pixel % Pixels * 2 + 1) * n / (Pixels * 2);

    /// <summary>The land without anybody on it.</summary>
    private static Color[] Ground(MapData m) => [.. Enumerable.Range(0, Pixels * Pixels).Select(i => Ground(m, CellAt(i, m.Size)))];

    /// <summary>A picture of the whole map with its resources and starting places, for the menu.</summary>
    public static ImageTexture Portrait(MapData m)
    {
        Color[] pixels = Ground(m);
        void Fill(int x, int y, int w, int h, Color c)
        {
            for (int py = y * Pixels / m.Size; py < Math.Max(1, h * Pixels / m.Size) + y * Pixels / m.Size; py++)
                for (int px = x * Pixels / m.Size; px < Math.Max(1, w * Pixels / m.Size) + x * Pixels / m.Size; px++) pixels[py * Pixels + px] = c;
        }
        foreach ((int x, int y) in m.Minerals) Fill(x, y, 2, 1, new Color(0.3f, 0.95f, 0.9f));
        foreach ((int x, int y) in m.Geysers) Fill(x, y, 3, 2, new Color(1, 0.45f, 0.85f));
        for (int i = 0; i < m.Starts; i++) { Fill(m.Bases[i].X - 1, m.Bases[i].Y - 1, 6, 6, Ui.Ink); Fill(m.Bases[i].X, m.Bases[i].Y, 4, 4, Colors.White); }
        byte[] bytes = [.. pixels.SelectMany(c => new[] { (byte)(c.R * 255), (byte)(c.G * 255), (byte)(c.B * 255) })];
        return ImageTexture.CreateFromImage(Image.CreateFromData(Pixels, Pixels, false, Image.Format.Rgb8, bytes));
    }

    private static Color Ground(MapData m, int i)
    {
        if (m.Height[i] == 0) return new Color(0.12f, 0.45f, 0.8f);
        if (m.Forest[i]) return new Color(0.08f, 0.32f, 0.2f);
        if (m.Wall[i]) return new Color(0.45f, 0.3f, 0.22f);
        if (m.Ramp[i]) return new Color(0.75f, 0.6f, 0.4f);
        return new Color(0.2f, 0.5f, 0.25f).Lerp(new Color(0.55f, 0.85f, 0.35f), (m.Height[i] / 16f - 1) / 2);
    }

    private float Side => Mathf.Min(Size.X, Size.Y);

    public override void _Draw()
    {
        DrawTextureRect(_texture, new Rect2(0, 0, Side, Side), false);
        Vector2 view = main.Control.Size;
        Vector3 a = main.World.GroundAt(Vector2.Zero), b = main.World.GroundAt(view);
        float k = Side / N;
        Rect2 r = new Rect2(a.X * k, a.Z * k, (b.X - a.X) * k, (b.Z - a.Z) * k).Intersection(new Rect2(0, 0, Side, Side));
        Pets(k);
        DrawRect(r, Colors.White, false, 1);
        if (main.Hud == null) return;
        foreach (Hud.News news in main.Hud.Ready) Ping(news, k);
        foreach (Hud.Alarm alarm in main.Hud.Alarms) Ping(alarm, k);
    }

    /// <summary>Good news: calm waves without a sign, wider and longer for what matters more.</summary>
    private void Ping(Hud.News n, float k)
    {
        float t = (main.Sim.Tick + main.Alpha - n.Tick) / GameSim.TicksPerSecond;
        if (t < 0 || t > n.Life) return;
        var at = new Vector2(Mathf.Round(n.At.X.Raw / 65536f * k), Mathf.Round(n.At.Y.Raw / 65536f * k));
        float wide = 3 + n.Weight * 15, fade = Mathf.Clamp((n.Life - t) * 3, 0, 1);
        int waves = n.Weight > 0.6f ? 3 : n.Weight > 0.3f ? 2 : 1;
        for (int i = 0; i < waves; i++)
        {
            float wave = (t - i * 0.4f) / (n.Life - (waves - 1) * 0.4f);
            if (wave is < 0 or > 1) continue;
            Ring(at, 1 + wave * wide, n.Color with { A = 1 - wave * 0.8f });
            if (n.Weight > 0.6f) Ring(at, 2 + wave * wide, n.Color with { A = (1 - wave) * 0.7f });
        }
        float dot = n.Weight > 0.6f ? 5 : n.Weight > 0.3f ? 4 : 3;
        DrawRect(new Rect2((at - Vector2.One * dot / 2).Floor(), Vector2.One * dot), n.Color.Lerp(Colors.White, 0.5f) with { A = fade });
    }

    /// <summary>A ring closes in on the spot, then a warning sign beats there while waves run outwards.</summary>
    private void Ping(Hud.Alarm a, float k)
    {
        float t = (main.Sim.Tick + main.Alpha - a.Pinged) / GameSim.TicksPerSecond, life = Hud.PingTicks / (float)GameSim.TicksPerSecond;
        if (t < 0 || t > life) return;
        var at = new Vector2(Mathf.Round(a.At.X.Raw / 65536f * k), Mathf.Round(a.At.Y.Raw / 65536f * k));
        float fade = Mathf.Clamp((life - t) * 2, 0, 1);
        if (t < 0.45f)
        {
            float closing = Mathf.Lerp(34, 5, Mathf.Ease(t / 0.45f, 0.5f));
            Ring(at, closing, a.Color);
            Ring(at, closing + 1, a.Color);
            return;
        }
        for (int i = 0; i < 2; i++)
        {
            float wave = Mathf.PosMod((t - 0.45f) / 1.1f + i * 0.5f, 1);
            if (t - 0.45f > i * 0.55f) Ring(at, 5 + wave * 13, a.Color with { A = (1 - wave) * fade });
        }
        float beat = Mathf.Max(0, Mathf.Sin((t - 0.45f) * 11));
        DrawTexture(_alert, at - (_alert.GetSize() / 2).Floor() - new Vector2(0, beat > 0.5f ? 1 : 0), a.Color.Lerp(Colors.White, beat * 0.45f) with { A = fade });
    }

    private static readonly string[] Paw = [".#.#.", "#.#.#", ".###.", ".###."], BigPaw = ["..##.##..", "..##.##..", "##.....##", "##.###.##", "..#####..", "..#####..", "...###..."];
    private static readonly Color PawGold = new("ffd24a");

    /// <summary>A paw for every pet, a big one for a giant, a little parcel for every box, and rings where a giant is about to come. Everybody knows all of this.</summary>
    private void Pets(float k)
    {
        float time = (main.Sim.Tick + main.Alpha) / GameSim.TicksPerSecond;
        Vector2 Spot(FixVec2 p) => new(Mathf.Round(p.X.Raw / 65536f * k), Mathf.Round(p.Y.Raw / 65536f * k));
        foreach (Camp c in main.Sim.Camps)
        {
            bool angry = main.Sim.Get(c.Pet) is { Anger: > 0 } pet && main.World.Visible_(pet);
            Print(c.Side < 0 ? BigPaw : Paw, Spot(c.At), angry && time * 4 % 1 < 0.5f ? new Color("ff5a3c") : PawGold);
        }
        foreach (GiftBox b in main.Sim.Boxes)
        {
            Vector2 at = Spot(b.At);
            float half = main.Data.Pets.Kinds[b.Kind].Giant ? 4 : 2;
            bool lit = time * 3 % 1 < 0.6f;
            DrawRect(new Rect2(at - Vector2.One * (half + 1), Vector2.One * (half * 2 + 3)), Ui.Ink);
            DrawRect(new Rect2(at - Vector2.One * half, Vector2.One * (half * 2 + 1)), lit ? new Color("ff8ad0") : new Color("b3508a"));
            DrawRect(new Rect2(at - new Vector2(0, half), new Vector2(1, half * 2 + 1)), PawGold);
            DrawRect(new Rect2(at - new Vector2(half, 0), new Vector2(half * 2 + 1, 1)), PawGold);
        }
        if (main.Sim.Coming < 0) return;
        Vector2 place = Spot(main.Sim.ComingAt);
        float turn = time * 0.8f % 1;
        Ring(place, 9, PawGold);
        Ring(place, 9 + (1 - turn) * 7, PawGold with { A = 0.25f + turn * 0.6f });
        if (time * 2 % 1 < 0.65f) Print(BigPaw, place, PawGold);
    }

    private void Print(string[] rows, Vector2 middle, Color c)
    {
        Vector2 corner = middle - new Vector2(rows[0].Length / 2, rows.Length / 2);
        foreach (bool shade in new[] { true, false })
            for (int y = 0; y < rows.Length; y++)
                for (int x = 0; x < rows[y].Length; x++)
                    if (rows[y][x] == '#') DrawRect(shade ? new Rect2(corner + new Vector2(x - 1, y - 1), new Vector2(3, 3)) : new Rect2(corner + new Vector2(x, y), Vector2.One), shade ? Ui.Ink : c);
    }

    /// <summary>A circle made of whole pixels.</summary>
    private void Ring(Vector2 at, float radius, Color c)
    {
        int steps = Mathf.CeilToInt(radius * 6);
        var last = new Vector2(float.NaN, 0);
        for (int i = 0; i < steps; i++)
        {
            Vector2 p = (at + Vector2.FromAngle(i * Mathf.Tau / steps) * radius).Round();
            if (p == last) continue;
            DrawRect(new Rect2(p, Vector2.One), c);
            last = p;
        }
    }

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouseButton { ButtonIndex: MouseButton.Left } l)
        {
            _drag = l.Pressed && !main.Control.Targeting;
            if (l.Pressed && main.Control.Targeting) main.Control.TargetClick(At(l.Position), null, l.ShiftPressed);
            else if (l.Pressed) { main.World.Focus(At(l.Position)); main.Control.Looked[(int)Look.Map]++; }
        }
        else if (ev is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } r) main.Control.SmartOrder(At(r.Position), null, r.ShiftPressed);
        else if (ev is InputEventMouseMotion m && _drag) main.World.Focus(At(m.Position));
        AcceptEvent();
    }

    private Vector3 At(Vector2 p) => new(Mathf.Clamp(p.X / Side, 0, 1) * N, 0, Mathf.Clamp(p.Y / Side, 0, 1) * N);
}
