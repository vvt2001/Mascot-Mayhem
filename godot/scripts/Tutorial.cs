using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Game.Sim;
using Godot;
using GameSim = Game.Sim.Sim;

namespace HoloRts;

/// <summary>The first match, for somebody who has never played a game like this: one small task after the other, with the keys and clicks for it as pictures.
/// What to do is written in the corner, every part of it gets a tick, and an arrow points at where to do it.
/// Whether something is done is read off the match itself, so it does not matter how the player got there.</summary>
public partial class Tutorial(Main main) : Control
{
    /// <summary>One thing to press or click (see Ui.Keys) and what it does. Done is null for what is only good to know.</summary>
    private sealed record Row(string Keys, string Does, bool? Done = false);

    /// <summary>Rows: what to do, in this order unless Free is set. Point: where the arrow goes, in the pixels of this layer. Count: how many there are and how many are wanted.
    /// Tip: what players of such games take for granted.
    /// Mark: a place that gets a target on the small map. The keys of a row are pictures, so its text only says what they are good for.</summary>
    private sealed record Step(string Title, Func<string> Text, Func<Row[]> Rows, Func<bool> Done, Func<Vector2?>? Point = null, Func<(int Now, int Goal)>? Count = null, string Tip = "", bool Free = false, Func<FixVec2>? Mark = null)
    {
        /// <summary>For the lessons about a faction (see Lessons.cs): what has to be there when the task begins, a situation to win, a hint for it and why it works.</summary>
        public Action? Enter;
        public Trial? Trial;
        public string Hint = "", Why = "";
        /// <summary>The units this task is about, as long as the player has not selected them. Each one gets an arrow, and while there are any, Point has to wait.</summary>
        public Func<IEnumerable<Entity>>? Crowd;
        /// <summary>An arrow that comes before all others, as long as it is not null.</summary>
        public Func<Vector2?>? First;
        /// <summary>Done before every tick of the match, for what has to stay as it is.</summary>
        public Action? Always;
        /// <summary>Goes on with the map as the task before has left it, if that one has just been done.</summary>
        public bool Follows;
        /// <summary>Called when the player skips this task. What it returns is done before the next one begins.</summary>
        public Func<Action>? Skipped;
    }

    private const int Foe = 1, MoreWorkers = 3, Soldiers = 6, Most = 4, Guards = 4, Width = 306, Beside = 186, Top = 28;   // Top: below the bar at the top right
    /// <summary>The tasks that only show how to look, choose and give orders. Nothing of them is left to see in a game that was saved.</summary>
    private const int Basics = 6;
    private const double Praise = 1.2;
    private static readonly Color Green = new("8fffb0"), Orange = new("ff9a2e"), Target = new("ff6b5e");
    private Step[] _steps = [];
    private int _step;
    /// <summary>What has been done in this task, even if there is nothing left to see of it.</summary>
    private readonly HashSet<string> _did = [];
    /// <summary>How the view had been moved, and how often each way to choose units had been used, before this task.</summary>
    private float[] _looked = [];
    private int[] _used = [];
    /// <summary>For how many more looks a building that was about to be placed counts as placed.</summary>
    private int _placed;
    /// <summary>Counts down while the player is told that a task is done.</summary>
    private double _praise, _look, _time;
    /// <summary>A game that was saved looks for its task first, once everything is back in its place.</summary>
    private bool _begun, _resuming;
    /// <summary>The farthest task so far. Whoever goes back to one that is done already may read it in peace, and goes on with NEXT.</summary>
    private int _far;
    private bool _again;
    private Vector2? _arrow;
    /// <summary>The other units that get an arrow together with the first one.</summary>
    private Vector2[] _arrows = [];
    /// <summary>A building that nobody works on has a box of its own beside the task, and an arrow of its own.</summary>
    private Vector2? _alarm;
    private Vector2? _mark;
    private PanelContainer _warning = null!;
    private Label _lost = null!;
    private GridContainer _help = null!;
    private string _warned = "";
    private PanelContainer _panel = null!;
    private Label _head = null!, _title = null!, _count = null!, _tip = null!;
    private RichTextLabel _text = null!;
    private GridContainer _rows = null!;
    private Button _skip = null!, _back = null!, _ask = null!;
    private string _shown = "";

    public Tutorial() : this(null!) { }

    /// <summary>The task the player is at, from 1, and how many there are.</summary>
    public (int Now, int All) At => (_step + 1, _steps.Length);
    /// <summary>For screenshots: straight to a task, counted from 1.</summary>
    public void Go(int task) { _far = 0; Begin(task - 1); }
    /// <summary>Where the arrow points, in window coordinates.</summary>
    public Vector2? Arrow => _arrow is { } a ? GetGlobalTransformWithCanvas() * a : null;
    /// <summary>How many arrows there are, for the self-test.</summary>
    public int Arrows => _arrow == null ? 0 : 1 + _arrows.Length;
    /// <summary>The same for the arrow over a building that nobody works on.</summary>
    public Vector2? Alarm => _alarm is { } a ? GetGlobalTransformWithCanvas() * a : null;
    /// <summary>The same for the target on the small map.</summary>
    public Vector2? Mark => _mark is { } a ? GetGlobalTransformWithCanvas() * a : null;
    /// <summary>The box about such a building, for the self-test.</summary>
    public (string Text, Rect2 At)? Warning => _warning.Visible ? (_lost.Text, _warning.GetRect()) : null;
    /// <summary>The part of this layer that the text covers.</summary>
    public Rect2 Panel => _panel.GetRect();
    public float Least => _panel.GetCombinedMinimumSize().Y;
    public bool Follows => _steps[_step].Follows;
    /// <summary>What the player reads, for the self-test: how many parts of the task are done, and all of its text.</summary>
    public (int Done, int All, string Text) Shown => (_now.Count(r => r.Done == true), _now.Count(r => r.Done != null), $"{_title.Text} {_text.Text} {string.Join(' ', _now.Select(r => $"{r.Keys} {r.Does}"))} {_tip.Text}");
    private Row[] _now = [];

    private GameSim Sim => main.Sim;
    private EntityDef Def(string id) => Array.Find(main.Data.Entities, d => d.Id == id)!;
    private IEnumerable<Entity> Own(int player, Func<Entity, bool> which) => Sim.Entities.Take(Sim.SlotCount).Where(e => e.Alive && e.Owner == player && which(e));
    private IEnumerable<Entity> Mine(Func<Entity, bool> which) => Own(main.Human, which);
    private Entity? Hall => Mine(e => e.Def.IsHq).FirstOrDefault();
    private Entity? One(EntityDef d) => Mine(e => e.Def == d).OrderByDescending(e => e.Complete).FirstOrDefault();
    /// <summary>A worker that can be sent to build without leaving another site alone, and that is not hidden by the text.</summary>
    private Entity? Idler => Mine(e => e.Def.IsWorker && !e.Inside).OrderBy(e => e.Order.Type == OrderType.Build).ThenBy(e => !Clear(Over(e))).FirstOrDefault();
    /// <summary>The Penlight closest to the Hall that is not hidden by the text.</summary>
    private Entity? Light => Hall is not { } h ? null : Sim.Entities.Take(Sim.SlotCount).Where(e => e.Alive && e.IsResource && !e.Def.IsGeyser).OrderBy(e => !Clear(Over(e))).ThenBy(e => (e.Pos - h.Pos).LengthSquared.Raw).FirstOrDefault();
    /// <summary>A site that its builder has left. It would never be finished, and that is hard to notice in a first match.</summary>
    private Entity? Forgotten => Mine(e => e.IsBuilding && !e.Complete && e.Def.AddonOf < 0 && !(Sim.Get(e.Builder) is { Order.Type: OrderType.Build } w && w.Order.Target == e.Id)).FirstOrDefault();
    private bool Chosen(Func<Entity, bool> which) => main.Control.Selected().Any(e => e.Owner == main.Human && which(e));
    private bool Did(string what, bool now) { if (now) _did.Add(what); return _did.Contains(what); }
    private bool Looked(Look way) => main.Control.Looked[(int)way] - _looked[(int)way] >= (way is Look.Wheel or Look.Map or Look.Home ? 1 : 3);
    private bool Used(Way way) => Did(way.ToString(), main.Control.Used[(int)way] > _used[(int)way]);

    public override void _Ready()
    {
        Ui.Cover(this);
        MouseFilter = MouseFilterEnum.Ignore;
        _panel = Ui.Panel("panel", 7);
        _panel.MouseFilter = MouseFilterEnum.Stop;   // a click on the text is not an order
        _panel.Position = new Vector2(3, 3);
        AddChild(_panel);
        VBoxContainer box = Ui.Column(4);
        box.CustomMinimumSize = new Vector2(Width, 0);
        _panel.AddChild(box);
        HBoxContainer top = Ui.Line(6);
        box.AddChild(top);
        top.AddChild(_title = Ui.Text("", 1, Ui.Gold, HorizontalAlignment.Left));
        _title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        top.AddChild(_count = Ui.Text("", 1, Green, HorizontalAlignment.Right));
        top.AddChild(_head = Ui.Text("", 1, Ui.Dim, HorizontalAlignment.Right));
        // They never keep the keyboard, or the space bar would press them again
        top.AddChild(_ask = new Button { Text = "HINT", CustomMinimumSize = new Vector2(40, 16), FocusMode = FocusModeEnum.None, Visible = false });
        _ask.Pressed += () => { Sound.Play("click"); _hinted = true; Refresh(); };
        top.AddChild(_back = new Button { Text = "BACK", CustomMinimumSize = new Vector2(40, 16), FocusMode = FocusModeEnum.None });
        _back.Pressed += () => { Sound.Play("click"); if (_step > 0) Begin(_step - 1); };
        top.AddChild(_skip = new Button { Text = "SKIP", CustomMinimumSize = new Vector2(40, 16), FocusMode = FocusModeEnum.None });
        _skip.Pressed += () => { Sound.Play("click"); if (_step == _steps.Length - 1) { Finish(); return; } _given = _steps[_step].Skipped?.Invoke(); Next(); };
        box.AddChild(_text = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        _text.AddThemeFontSizeOverride("normal_font_size", 10);
        _text.AddThemeConstantOverride("shadow_offset_x", 1);
        _text.AddThemeConstantOverride("shadow_offset_y", 1);
        _text.AddThemeColorOverride("font_shadow_color", Ui.Ink);
        box.AddChild(_rows = Grid());
        box.AddChild(_tip = Wrapped("", Ui.Dim));
        _warning = Ui.Panel("panel", 7);
        _warning.MouseFilter = MouseFilterEnum.Stop;
        _warning.Visible = false;
        AddChild(_warning);
        VBoxContainer notice = Ui.Column(4);
        notice.CustomMinimumSize = new Vector2(Beside, 0);
        _warning.AddChild(notice);
        notice.AddChild(_lost = Ui.Text("", 1, Orange, HorizontalAlignment.Left));
        notice.AddChild(Wrapped("Its worker has left the site.", Colors.White));
        notice.AddChild(_help = Grid());
        _steps = main.Course == 0 ? Steps() : Lesson(main.Course);
        main.Control.GoHome();
        if (main.Course > 0) Return(); else Begin(0);
    }

    /// <summary>A loaded game goes on where it was.</summary>
    private void Resume()
    {
        _resuming = true;
        for (Begin(Basics); _step < _steps.Length - 1 && _steps[_step].Done();) Begin(_step + 1);
        _resuming = false;
    }

    private static GridContainer Grid()
    {
        var g = new GridContainer { Columns = 3, MouseFilter = MouseFilterEnum.Ignore };
        g.AddThemeConstantOverride("h_separation", 5);
        g.AddThemeConstantOverride("v_separation", 1);
        return g;
    }

    private static Label Wrapped(string text, Color color)
    {
        Label l = Ui.Text(text, 1, color, HorizontalAlignment.Left);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        l.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        return l;
    }

    // ---- The tasks ----

    private static string Gold(string text) => $"[color=#ffd84f]{text}[/color]";
    private static string Red(string text) => $"[color=#{Target.ToHtml(false)}]{text}[/color]";

    /// <summary>Words that can be explained get their colour, and a box when the mouse rests on them.</summary>
    private static string Known(string text)
    {
        var s = new StringBuilder(text);
        foreach ((int from, int length, _) in Words.Spots(text).Reverse()) s.Insert(from + length, "[/color]").Insert(from, $"[color=#{Words.Lit.ToHtml(false)}]");
        return s.ToString();
    }

    /// <summary>The word at this place, in the pixels of this layer. The box of the text knows where its lines are, but not where a word is in them.</summary>
    public Word? WordAt(Vector2 at)
    {
        Rect2 box = _text.GetGlobalRect();
        if (!box.HasPoint(at)) return null;
        string all = _text.GetParsedText();
        float Wide(int from, int to) => Ui.Theme.DefaultFont.GetStringSize(all[from..to], HorizontalAlignment.Left, -1, 10).X;
        for (int i = _text.GetLineCount() - 1; i >= 0; i--)
        {
            if (at.Y - box.Position.Y < _text.GetLineOffset(i)) continue;
            int start = _text.GetLineRange(i).X, end = i + 1 < _text.GetLineCount() ? _text.GetLineRange(i + 1).X : all.Length;
            foreach ((int from, int length, Word word) in Words.Spots(all))
                if (from >= start && from + length <= end && at.X - box.Position.X - Wide(start, from) is var x && x >= -1 && x <= Wide(from, from + length)) return word;
            return null;
        }
        return null;
    }

    /// <summary>For the self-test and for screenshots: takes the place of the mouse.</summary>
    public Vector2? Pointer;

    private FactionDef Side => Sim.FactionOf(main.Human);
    private Player Me() => Sim.Players[main.Human];
    private bool Worker() => Chosen(e => e.Def.IsWorker);
    private static Key Slot(int[] list, EntityDef d) => PlayerControl.KeyAt(Array.IndexOf(list, d.Index));
    private string Price(EntityDef d) => Me().Minerals < d.Cost ? $"wait until you have {d.Cost} Penlight" : $"{d.Cost} Penlight";

    // A worker first, then the two buttons, then the place
    private Vector2? ToBuild(EntityDef d, Entity? place = null) =>
        main.Control.Mode == InputMode.Place ? place != null ? Over(place) : null
        : !Worker() ? Over(Idler)
        : main.Control.Mode == InputMode.BuildMenu ? Button(c => c.Shows == d.Id) : Button(c => c.Key == Key.B);
    private Row[] Build(EntityDef d, string place, int want = 1)
    {
        bool listed = main.Control.Mode is InputMode.BuildMenu or InputMode.Place, placing = Worker() && main.Control.Mode == InputMode.Place;
        // The place is chosen and the worker on its way: that is all done, and only somebody who gives up starts again. The order itself arrives a moment after the click.
        bool sent = Mine(e => e.Def == d).Count() >= want || Mine(e => e.Def.IsWorker && e.Order.Type == OrderType.Build && e.Order.Def == d.Index).Any();
        _placed = placing ? 2 : Math.Max(0, _placed - 1);
        bool ready = placing || sent || _placed > 0;
        return
        [
            new("@left", $"Select {Words.A(main.Data.Entities[Side.Worker].Name)}", Worker() || ready),
            new($"{Key.B}", "Open the building list", Worker() && listed || ready),
            new($"{Slot(Side.Basic, d)}", $"{d.Name}: {(sent ? $"{d.Cost} Penlight" : Price(d))}", ready),
            new("@left", place, sent),
            new("Esc", "Cancel", null),
        ];
    }
    private Vector2? ToTrain(Entity? at, EntityDef d) => at == null ? null : !Chosen(e => e == at) ? Over(at) : Button(c => c.Shows == d.Id);
    private int Coming(EntityDef d) => Mine(e => e.IsBuilding).Sum(e => e.TrainQueue.Count(q => q == d.Index));
    private int Ordered(EntityDef d) => Mine(e => e.Def == d).Count() + Coming(d);
    // goal: how many there shall be in all, press: how many of them this task is about. Only for a single one the player has to wait
    private Row[] Train(EntityDef at, EntityDef d, int goal, int press = 1)
    {
        bool ordered = Ordered(d) >= goal;
        string price = ordered ? $"{d.Cost} Penlight" : Price(d);
        Row choose = new("@left", $"Select the {at.Name}", ordered || Chosen(e => e.Def == at && e.Complete));
        string key = $"{Slot(at.Trains, d)}";
        return press > 1 ? [choose, new(key, $"Train {press} more: {price}{(price[0] == 'w' ? "" : " each")}", ordered)]
            : [choose, new(key, $"Train {Words.A(d.Name)}: {price}", ordered), new("", "Wait until training is done", Ordered(d) - Coming(d) >= goal)];
    }

    private Step[] Steps()
    {
        FactionDef f = Sim.FactionOf(main.Human);
        EntityDef[] all = main.Data.Entities;
        EntityDef hall = all[f.Hq], worker = all[f.Worker], garden = all[f.Supply], pump = all[f.Refinery], ground = Def("jus_barracks"), rifle = Def("otomo_marine");
        string riflemen = rifle.Name.Replace("man", "men");
        int Riflemen() => Mine(e => e.Def == rifle).Count();
        int InGroup() => Enumerable.Range(0, 10).Max(n => main.Control.Crew(n).Count(e => e.IsUnit && !e.Def.IsWorker && e.Def.Armed));
        int Group() => Enumerable.Range(0, 10).First(n => main.Control.Crew(n).Count(e => e.IsUnit && !e.Def.IsWorker && e.Def.Armed) == InGroup());
        static Row Flag(bool set) => new("@right", "On free ground: set the rally point", set);
        EntityDef academy = Def("jus_academy"), medic = Def("otomo_medic");
        UpgradeDef barrels = main.Data.Upgrades.First(u => u.Id == "up_marine_range");
        bool Longer() => Me().Levels[barrels.Index] > 0 || Me().Researching[barrels.Index];
        string Both(int light, int gas) => Me().Minerals < light ? $"wait until you have {light} Penlight" : Me().Gas < gas ? $"wait until you have {gas} Kirameki" : $"{light} Penlight, {gas} Kirameki";
        bool Together() => main.Control.Selected().Count(e => e.Def == rifle) >= Most;
        bool Rallied() => One(ground) is { HasRally: true };
        int Pumping(Entity p) => Mine(e => e.Def.IsWorker && e.Order.Type == OrderType.Gather && e.Order.Target == p.Id).Count();
        Entity? Spring() => Hall is { } h ? Sim.Entities.Take(Sim.SlotCount).Where(e => e.Alive && e.Def.IsGeyser).MinBy(e => (e.Pos - h.Pos).LengthSquared.Raw) : null;

        return
        [
            new("Your goal", () => $"Workers harvest Penlight. Penlight pays for buildings and soldiers, and soldiers destroy the enemy base. You win when {Gold("every enemy building")} is destroyed, and lose when all of yours are.",
                () => [new("F10", "Open the menu and pause the match", null)],
                () => false, Tip: "Both sides act in real time, without turns. In this tutorial the enemy never attacks you, so take your time. Rest the mouse on a blue word to see what it means."),

            new("Move the camera", () => $"The screen shows only a small part of the battlefield. Try {Gold("all of these ways")} to look around:",
                () =>
                [
                    new("@arrows", "Move the camera", Looked(Look.Keys)),
                    new("@wheel @around", "Drag the battlefield", Looked(Look.Drag)),
                    .. Settings.EdgeScroll ? [new Row("@edge", "Move the camera that way", Looked(Look.Edge))] : (Row[])[],
                    new("@wheel @turn", "Zoom in and out", Looked(Look.Wheel)),
                ],
                () => Looked(Look.Keys) && Looked(Look.Drag) && (Looked(Look.Edge) || !Settings.EdgeScroll) && Looked(Look.Wheel), Free: true, Tip: "When you play in a window, dragging is the easiest: the mouse cannot slip past the edge."),

            new("The minimap", () => "The minimap in the lower left corner shows the whole battlefield. Blue is you, red is the enemy, and the white frame is what the camera shows. Dark areas are out of sight: you only see around your own units and buildings.",
                () => [new("@left", "On the minimap: move the camera there", Did("map", Looked(Look.Map))), new("Backspace", "Go to your base", Did("map", false) && Did("home", Looked(Look.Home)))],
                () => _did.Contains("home"), () => _did.Contains("map") ? null : OnMap(GameSim.CellCenter(Sim.Map.Size / 2, Sim.Map.Size / 2)), Tip: "When you are under attack, Space moves the camera to the fight."),

            new("Select a unit", () => $"Every command takes two steps: first {Gold("select a unit")}, then {Gold("give it an order")}. A left click selects.",
                () => [new("@left", $"Select {Words.A(worker.Name)}", Did("who", Worker()))],
                () => _did.Contains("who"), () => Over(Idler), Tip: "A selected unit has a ring around its feet, and its picture is shown at the bottom of the screen. Click empty ground to clear the selection."),

            new("Give an order", () => $"A right click gives the order, and the target decides which one: {Gold("ground")} to move, {Gold("Penlight")} to harvest, {Gold("an enemy")} to attack.",
                () =>
                [
                    new("@left", $"Select {Words.A(worker.Name)}", Worker()),
                    new("@right", "On free ground: move there", Did("go", Chosen(e => e.Def.IsWorker && e.Order.Type == OrderType.Move))),
                    new("@right", "On a Penlight: harvest again", _did.Contains("go") && Did("work", Chosen(e => e.Def.IsWorker && e.Order.Type == OrderType.Gather))),
                ],
                () => _did.Contains("work"), () => !Worker() ? Over(Idler) : !_did.Contains("go") ? Aim() : Over(Light), Tip: "Left click selects, right click orders. This works for every unit in the game."),

            new("Select several units", () => $"Hold the left button on free ground, {Gold("drag a box")} around the workers, and let go. All units inside are selected, and your next order goes to all of them.",
                () =>
                [
                    new("@left @box", "Select several workers", Used(Way.Box)),
                    new("Shift + @left", "Add or remove one unit", Used(Way.Shift)),
                    new("@left @twice", "Select all of its kind on screen", Used(Way.Kind)),
                ],
                () => Used(Way.Box) && Used(Way.Shift) && Used(Way.Kind), () => Over(Idler), Free: true),

            new("Put new workers to work", () => $"Buildings are selected in the same way. With a building selected, a right click sets {Gold("where its new units go")}. Set it on a Penlight, and new workers start harvesting at once.",
                () => [new("@left", $"Select the {hall.Name}", Chosen(e => e == Hall)), new("@right", "On a Penlight: new workers harvest it", Sim.Get(Hall?.RallyTarget ?? 0) != null)],
                () => Hall is { } h && Sim.Get(h.RallyTarget) != null,
                () => Hall is not { } h ? null : !Chosen(e => e == h) ? Over(h) : Over(Light)),

            new("Train a worker", () => $"More workers bring in more Penlight. The top right corner shows how much you have. The buttons in the lower right corner are the orders for your selection: click one, or press the {Gold("letter")} on it.",
                () => Train(hall, worker, GameSim.StartWorkers + 1),
                () => Mine(e => e.Def == worker).Count() > GameSim.StartWorkers, () => ToTrain(Hall, worker),
                Tip: "Training takes a moment. Then the new worker goes straight to the Penlight you set."),

            new("Train more workers", () => $"Train {Gold($"{MoreWorkers} more")}. You do not have to wait for each one: press the key several times to queue them up.",
                () => Train(hall, worker, GameSim.StartWorkers + 1 + MoreWorkers, MoreWorkers),
                () => Ordered(worker) > GameSim.StartWorkers + MoreWorkers, () => ToTrain(Hall, worker),
                () => (Math.Max(0, Ordered(worker) - GameSim.StartWorkers - 1), MoreWorkers),
                Tip: $"A building can queue up to {GameSim.MaxQueue} units. Keep training workers in every match, and spend your Penlight as it comes in."),

            new("Raise your supply", () => $"{(Coming(worker) > 0 ? "While you wait for your workers, look at the top right corner. The last number there" : "The last number in the top right corner")} is Supply: how much your units use, and how much you have. At the limit you cannot train more units. A {garden.Name} adds {garden.ProvidesHalves / 2}.",
                () => Build(garden, "Place it on free ground. Green fits, red does not"),
                () => One(garden) != null, () => ToBuild(garden), Tip: "In a real match, build the next one before you reach the limit."),

            new($"Build a {ground.Name}", () => $"Soldiers are trained at the {ground.Name}. The worker stays there until the building is finished.",
                () => Build(ground, "Place it on free ground"),
                () => One(ground) != null, () => ToBuild(ground), Tip: "A dark button is not available yet. Rest the mouse on it to see what it requires."),

            new("Kirameki", () => One(pump) switch
                {
                    null => $"Stronger units and upgrades also cost Kirameki. Build a {pump.Name} on the {Gold("glowing spring")} next to your base to harvest it.",
                    { Complete: false } => $"The {pump.Name} is under construction. Train more workers in the meantime.",
                    _ => $"The {pump.Name} is finished. Send three workers to harvest from it.",
                },
                () => One(pump) switch
                {
                    null => Build(pump, "Place it on the glowing spring"),
                    { Complete: false } => [new("", "Wait until it is finished")],
                    var p => [new("@left @box", "Select three workers", Did("three", Pumping(p) >= 3 || main.Control.Selected().Count(e => e.Owner == main.Human && e.Def.IsWorker) is >= 3 and < 6)), new("@right", $"On the {pump.Name}: harvest Kirameki", Did("pump", Pumping(p) >= 3))],
                },
                () => Me().Done.Gas > 0 && (_resuming || _did.Contains("three") && _did.Contains("pump")), () => One(pump) is { } p ? !p.Complete ? null : _did.Contains("three") ? Over(p) : Over(Idler) : ToBuild(pump, Spring())),

            new("Train a soldier", () => One(ground) switch
                {
                    { Complete: true } => $"First set the {Gold("rally point")} of the {ground.Name}: new soldiers go there on their own, so your army gathers in one place. Then train one.",
                    { } => $"The {ground.Name} is almost finished. Its worker then returns to the Penlight on its own.",
                    null => $"The {ground.Name} is gone. Build a new one.",
                },
                () => One(ground) switch
                {
                    { Complete: true } => Train(ground, rifle, 1) is var t && Rallied() ? [t[0], Flag(true), .. t[1..]] : [new("@left", $"Select the {ground.Name}", Chosen(e => e == One(ground))), Flag(false), .. t[1..]],
                    { } => [new("", "Wait until it is finished")],
                    null => Build(ground, "Place it on free ground"),
                },
                () => Riflemen() > 0 && Rallied(),
                () => One(ground) is not { Complete: true } g ? One(ground) == null ? ToBuild(ground) : null : Rallied() || !Chosen(e => e == g) ? ToTrain(g, rifle) : Aim(),
                Tip: "You can move the rally point at any time with another right click."),

            new("New units and upgrades", () => One(academy) switch
                {
                    null => $"{Gold("New buildings unlock new units.")} An {academy.Name} unlocks the {medic.Name}, who heals your soldiers. It also has {Gold("upgrades")} for them. Build one.",
                    { Complete: false } => $"While you wait: select the {ground.Name} and rest the mouse on a dark button. It tells you {Gold("which building")} you need for that unit.",
                    _ => $"An upgrade works for {Gold("all of your units, for the whole match")}. {barrels.Name} lets {riflemen} shoot farther. And the {ground.Name} can now train {medic.Name}s.",
                },
                () => One(academy) switch
                {
                    null => Build(academy, "Place it on free ground"),
                    { Complete: false } => [new("", "Wait until it is finished")],
                    _ =>
                    [
                        new("@left", $"Select the {academy.Name}", Longer() || Chosen(e => e.Def == academy)),
                        new($"{PlayerControl.KeyAt(Array.IndexOf(academy.Researches, barrels.Index))}", $"{barrels.Name}: {(Longer() ? $"{barrels.Cost} Penlight, {barrels.Gas} Kirameki" : Both(barrels.Cost, barrels.Gas))}", Longer()),
                        new("@left", $"Select the {ground.Name}", Ordered(medic) > 0 || Longer() && Chosen(e => e.Def == ground)),
                        new($"{Slot(ground.Trains, medic)}", $"Train {Words.A(medic.Name)}: {(Ordered(medic) > 0 ? $"{medic.Cost} Penlight, {medic.Gas} Kirameki" : Both(medic.Cost, medic.Gas))}", Ordered(medic) > 0),
                    ],
                },
                () => Longer() && Ordered(medic) > 0,
                () => One(academy) is not { } a ? ToBuild(academy) : !a.Complete ? null : !Longer() ? Chosen(e => e == a) ? Button(c => c.Text == barrels.Name) : Over(a) : ToTrain(One(ground), medic),
                Tip: "A Design Office has more upgrades, for the damage and the armor of all Otomos."),

            new("Train a squad", () => $"One soldier cannot take a base. Train {Gold($"{Soldiers - 1} more")}. If you run out of supply, build another {garden.Name} first.",
                () => One(ground) is { } g ? g.Complete ? Train(ground, rifle, Soldiers, Soldiers - 1) : [new("", "Wait until it is finished")] : Build(ground, "Place it on free ground"),
                () => Ordered(rifle) >= Soldiers,
                () => One(ground) is { } g ? g.Complete ? ToTrain(g, rifle) : null : ToBuild(ground), () => (Math.Max(0, Ordered(rifle) - 1), Soldiers - 1),
                Tip: "Train workers and soldiers at the same time, so that none of your buildings stands idle."),

            new("Form a control group", () => $"{(Coming(rifle) > 0 ? "While you wait for the others, give" : "Give")} your soldiers a group number, so that you can select them at any time. {Gold("Hold Ctrl and press 1")}: their picture appears above the minimap.",
                () =>
                [
                    new("@left @box", $"Select your {riflemen}", Did("box", InGroup() > 0 || Chosen(e => e.Def == rifle))),
                    new("Ctrl + 1", "Form a group", InGroup() > 0),
                    new("1", "Select the group. Twice: move the camera to it", InGroup() > 0 && Used(Way.Number)),
                    new("@left", "On their picture: the same", InGroup() > 0 && Used(Way.Picture)),
                ],
                () => InGroup() > 0 && (_resuming || Used(Way.Number) && Used(Way.Picture)), () => InGroup() == 0 ? !Chosen(e => e.Def == rifle) ? Over(Mine(e => e.Def == rifle).FirstOrDefault()) : null : main.Hud.GroupAt(Group()) is { } tab ? Local(tab) - new Vector2(0, 8) : null,
                Tip: "Shift + 1 adds new soldiers to the group."),

            new("Attack!", () => _did.Contains("sent") || Riflemen() >= Soldiers ? $"The enemy base is in the {Red("red circle")} on the minimap. Order your soldiers to {Gold("attack")} it: they fight every enemy they meet on the way."
                    : $"While you wait for the others: soldiers who go alone fall one by one. Gather {Gold($"all {Soldiers}")} before you attack, and train more workers in the meantime.",
                () =>
                [
                    new("", Ordered(rifle) < Soldiers ? $"Train {Soldiers - Ordered(rifle)} more {riflemen}" : $"Wait until all {Soldiers} are ready", _did.Contains("sent") || Riflemen() >= Soldiers),
                    new("@left @box", "Select all of them", _did.Contains("sent") || Together()),
                    new("A then @left", "Attack the red circle on the minimap", Did("sent", Mine(e => e.Def == rifle && e.Order.Type is OrderType.AttackMove or OrderType.Attack && (e.Order.Goal - Theirs).LengthSquared < Fix.FromInt(15 * 15)).Count() >= Most)),
                    new("Ctrl + 1", "Form the group again with all of them", null),
                    new("@right", "Move only: they do not fight on the way", null),
                ],
                () => (_resuming || _did.Contains("sent")) && (Sim.Players[Foe].Done.Ruined > 0 || Mine(e => e.Def == rifle && (e.Pos - Theirs).LengthSquared < Fix.FromInt(15 * 15)).Any()),
                () => _did.Contains("sent") ? null : Riflemen() < Soldiers ? Ordered(rifle) < Soldiers ? ToTrain(One(ground), rifle) : null : Together() ? OnMap(Theirs) - new Vector2(0, 13) : Over(Mine(e => e.Def == rifle).FirstOrDefault()), () => (Riflemen(), Soldiers),
                Tip: "The march takes a while. Train more soldiers at home in the meantime.", Mark: () => Theirs),

            new("Destroy the base", () => $"Destroy {Gold("every building")} to win. If you run out of soldiers, train more and attack again.",
                () =>
                [
                    new("Space", "Go to the last alert", null),
                    new("Shift + @right", "Queue several orders", null),
                    new("S", "Stop", null),
                ],
                () => false, () => Over(Own(Foe, e => e.IsBuilding && main.World.Visible_(e)).OrderBy(e => e.Def.IsHq).FirstOrDefault()), Tip: "Keep building and training at home while your army fights.", Mark: () => Theirs),
        ];
    }

    /// <summary>The middle of the enemy base.</summary>
    private FixVec2 Theirs => Sim.Map.Bases[Sim.Players[Foe].Start] is var (x, y) ? GameSim.CellCenter(x + 2, y + 2) : default;

    // ---- Where the arrow goes ----

    private Vector2 Local(Vector2 window) => GetGlobalTransformWithCanvas().AffineInverse() * window;
    private bool Clear(Vector2? at) => at is { } p && new Rect2(8, 8, Size.X - 16, Size.Y - 170).HasPoint(p) && !_panel.GetRect().Grow(10).HasPoint(p) && !(_warning.Visible && _warning.GetRect().Grow(10).HasPoint(p));
    private Vector2? Over(Entity? e) => e == null ? null : Local(main.World.ToScreen(e.IsUnit ? main.World.Center(e) + Vector3.Up * 0.7f : main.World.At(e.Pos) + Vector3.Up * (e.IsResource ? 1 : 2)));
    private Vector2? Button(Predicate<Card> which) => main.Control.Cards().Find(which) is { Enabled: true } c ? Local(main.Hud.ButtonAt(c.Slot)) - new Vector2(0, 10) : null;
    private Vector2? OnMap(FixVec2 at) => main.Hud.MinimapArea is var map ? Local(map.Position + map.Size * new Vector2(at.X.Raw, at.Y.Raw) / 65536 / Sim.Map.Size) : null;

    /// <summary>More units than this get one arrow over the middle of the group. Arrows over all of them would hide the units.</summary>
    private const int Crowded = 6;

    /// <summary>An arrow over every unit that the task is about, in _arrows, except for the one that is returned. Those out of sight only get one if nobody is in sight.</summary>
    private Vector2? ToCrowd(Step now)
    {
        Entity[] crowd = [.. now.Crowd?.Invoke() ?? []];
        if (crowd.Length == 0) return null;
        if (crowd.Length > Crowded)
        {
            long x = (long)crowd.Average(e => (double)e.Pos.X.Raw), y = (long)crowd.Average(e => (double)e.Pos.Y.Raw);
            crowd = [crowd.MinBy(e => Math.Abs(e.Pos.X.Raw - x) + Math.Abs(e.Pos.Y.Raw - y))!];
        }
        Vector2[] all = [.. crowd.Select(e => Over(e)!.Value).OrderBy(at => !Clear(at))];
        // Nobody is in sight: a click on the small map shows them
        if (!crowd.Any(e => main.World.OnScreen(e.Pos))) return OnMap(crowd[0].Pos);
        if (Clear(all[0])) _arrows = [.. all.Skip(1).Where(at => Clear(at))];
        return all[0];
    }

    /// <summary>Free ground a few steps from the Hall where somebody could walk to, on the side away from the Penlight.</summary>
    private Vector2? Aim()
    {
        if (Hall is not { } h || Light is not { } light) return null;
        FixVec2 away = h.Pos + (h.Pos - light.Pos);
        for (int i = 0; i < 81; i++)
        {
            (int x, int y) = ((int)(away.X.Raw >> 16) + (i % 9 + 1) / 2 * (i % 2 == 0 ? 1 : -1), (int)(away.Y.Raw >> 16) + (i / 9 + 1) / 2 * (i / 9 % 2 == 0 ? 1 : -1));
            if (x < 1 || y < 1 || x >= Sim.Map.Size - 1 || y >= Sim.Map.Size - 1 || !Sim.CanPlace(Def("jus_supply"), main.Human, x, y)) continue;
            if (Local(main.World.ToScreen(main.World.At(GameSim.CellCenter(x, y)))) is var at && Clear(at)) return at;
        }
        return null;
    }

    public override void _Process(double delta)
    {
        _time += delta;
        QueueRedraw();
        Place();
        if (main.Course == 0 && !_begun && Sim.Tick > GameSim.TicksPerSecond && _step == 0) Resume();
        _begun = true;
        if (main.Paused || Sim.Winner != -1) { _arrow = _alarm = _mark = null; _arrows = []; _warning.Visible = false; main.Hud.Asked = null; return; }
        Warn();
        _mark = _steps[_step].Mark is { } place ? OnMap(place()) : null;
        main.Hud.Asked = WordAt(Pointer ?? GetLocalMousePosition()) is { } word ? (word, new Vector2((main.Course == PetCourse ? 0 : _panel.GetRect().End.X) + 2, main.Course == PetCourse ? 75 : _warning.Visible ? _warning.GetRect().End.Y + 2 : Top)) : null;
        if (_praise > 0) { if ((_praise -= delta) <= 0) Next(); return; }
        Step now = _steps[_step];
        _arrows = [];
        _arrow = _again ? null : now.First?.Invoke() ?? ToCrowd(now) ?? now.Point?.Invoke();
        if ((_look -= delta) > 0) return;
        _look = 0.1;
        Refresh();
        if (_again || _entering || !now.Done()) return;
        _praise = now.Why == "" || _step + 1 < _steps.Length && _steps[_step + 1].Trial is { Rush: true } ? Praise : Reading;
        _arrow = null;
        _arrows = [];
        _skip.Text = now.Why == "" ? _skip.Text : "NEXT";
        _ask.Visible = false;
        _tip.Visible = false;
        Write($"[color=#{Green.ToHtml(false)}]Well done![/color] {now.Why}");
        Sound.Play("learned");
    }

    private void Begin(int step)
    {
        _follow = main.Course > 0 && step == _step + 1 && _steps[step].Follows && !_again && !_entering && _steps[_step].Done();
        _step = step;
        _praise = 0;
        _did.Clear();
        _looked = [.. main.Control.Looked];
        _used = [.. main.Control.Used];
        _placed = 0;
        _again = false;
        _far = Math.Max(_far, step);
        Anew();
        Refresh();
        if (step == _far || !_steps[step].Done()) return;
        _again = true;
        Refresh();
    }

    private void Next() { if (_step < _steps.Length - 1) Begin(_step + 1); else _praise = 0; }

    private void Write(string text)
    {
        text = Known(Speech.In(text));
        int gap = Speech.Vietnamese ? -1 : 1;
        if (!_text.HasThemeConstantOverride("line_separation") || _text.GetThemeConstant("line_separation") != gap) _text.AddThemeConstantOverride("line_separation", gap);
        if (_text.Text != text) _text.Text = text;
    }

    private void Refresh()
    {
        Step now = _steps[_step];
        _head.Text = $"{_step + 1}/{_steps.Length}";
        _title.Text = now.Title.ToUpperInvariant();
        _count.Text = now.Count?.Invoke() is var (n, goal) ? $"{Math.Min(n, goal)} of {goal}" : "";
        _skip.Text = _step == 0 || _step < _far ? "NEXT" : "SKIP";
        _skip.Visible = _step < _steps.Length - 1 || main.Course > 0;
        if (_step == _steps.Length - 1) _skip.Text = "FINISH";
        _back.Visible = _step > 0;
        _ask.Visible = now.Hint != "" && !_hinted;
        _tip.Text = _hinted ? $"HINT: {now.Hint}" : now.Tip;
        _tip.AddThemeColorOverride("font_color", _hinted ? Ui.Gold : Ui.Dim);
        _tip.Visible = _tip.Text != "";
        Row[] rows = now.Rows();
        Write(_failed > 0 ? $"{Loud(now.Trial!.Failure)} You get new units in a moment." : now.Text());
        _now = _again ? [.. rows.Select(r => r.Done == null ? r : r with { Done = true })] : rows;
        Fill(_rows, _now, now.Free, ref _shown);
    }

    /// <summary>Puts the rows into a list, unless they are there already.</summary>
    private static void Fill(GridContainer list, Row[] rows, bool free, ref string shown)
    {
        string all = string.Join('\n', rows.Select(r => $"{r.Keys}|{r.Does}|{r.Done}"));
        if (all == shown) return;
        shown = all;
        foreach (Node old in list.GetChildren()) { list.RemoveChild(old); old.QueueFree(); }
        int next = free ? -1 : Array.FindIndex(rows, r => r.Done == false);
        for (int i = 0; i < rows.Length; i++)
        {
            Row r = rows[i];
            list.AddChild(Ui.Sign(r.Done switch { null => "blank", true => "done", false => i == next ? "now" : "todo" }));
            HBoxContainer keys = Ui.Keys(r.Keys);
            keys.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            list.AddChild(keys);
            list.AddChild(Wrapped(r.Does, r.Done switch { null => Ui.Dim, true => Green, false => i == next || free ? Colors.White : Ui.Dim }));
        }
    }

    /// <summary>Says which building nobody works on, without taking the place of the task.</summary>
    private void Warn()
    {
        Entity? site = Forgotten;
        _alarm = Over(site);
        _warning.Visible = site != null;
        if (site == null) return;
        // At the right edge, as far as possible from the base in the middle, and no taller than its rows
        _warning.Size = Vector2.Zero;
        _warning.Position = new Vector2(Size.X - _warning.Size.X - 3, Top);
        _lost.Text = $"UNFINISHED {site.Def.Name.ToUpperInvariant()}";
        Fill(_help, [new("@left", "Select a worker", Chosen(e => e.Def.IsWorker)), new("@right", "On the building: continue")], false, ref _warned);
    }

    public override void _Draw()
    {
        if (_mark is { } place) Circle(place.Round());
        if (_alarm is { } site) Point(site, Orange, new Color("c4601a"));
        foreach (Vector2 other in _arrows) Point(other, Ui.Gold, new Color("e0a92e"));
        if (_arrow is { } at) Point(at, Ui.Gold, new Color("e0a92e"));
    }

    /// <summary>A target that gets wider and narrower: a ring, four strokes around it and a dot.</summary>
    private void Circle(Vector2 at)
    {
        int r = 6 + (int)(_time * 5) % 4;
        Color lit = (int)(_time * 5) % 2 == 0 ? Target : Target.Lightened(0.45f);
        var dots = new List<Vector2>();
        for (int y = -r - 3; y <= r + 3; y++)
            for (int x = -r - 3; x <= r + 3; x++)
                if (Mathf.RoundToInt(Mathf.Sqrt(x * x + y * y)) == r || (x == 0 || y == 0) && (Math.Abs(x + y) > r || x + y == 0)) dots.Add(at + new Vector2(x, y));
        foreach (Vector2 dot in dots) DrawRect(new Rect2(dot, Vector2.One).Grow(1), Ui.Ink);
        foreach (Vector2 dot in dots) DrawRect(new Rect2(dot, Vector2.One), lit);
    }

    private void Point(Vector2 at, Color light, Color dark)
    {
        // What is out of sight gets the arrow at that edge. Below the world is the console.
        bool panel = at.Y > Size.Y - 150 && (at.X < 140 || at.X > Size.X - 140) && new Rect2(Vector2.Zero, Size).HasPoint(at);
        var room = new Rect2(14, 14, Size.X - 28, Size.Y - (panel ? 18 : 160));
        Vector2 tip = at.Clamp(room.Position, room.End);
        Vector2I way = at.X < room.Position.X ? Vector2I.Left : at.X > room.End.X ? Vector2I.Right : at.Y < room.Position.Y ? Vector2I.Up : Vector2I.Down;
        tip = (tip - (Vector2)way * (2 + Mathf.Abs(Mathf.Sin((float)_time * 5)) * 5)).Round();
        for (int ink = 1; ink >= 0; ink--)
            for (int k = 0; k < 13; k++)
            {
                int half = k < 7 ? k : 2;
                Vector2 middle = tip - way * k, across = new Vector2(Math.Abs(way.Y), Math.Abs(way.X)) * half;
                DrawRect(new Rect2(middle - across, across * 2 + Vector2.One).Grow(ink), ink == 1 ? Ui.Ink : k is 0 or > 9 ? dark : light);
            }
    }

    // ---- The other side ----

    /// <summary>Nobody plays Advent here. It only raises a few guards, enough for a fight and too few to lose it.</summary>
    public void Rival(List<Command> orders)
    {
        if (main.Course > 0) { Direct(orders); return; }
        if (Sim.Tick % GameSim.TicksPerSecond != 0 || Sim.Winner != -1 || !Mine(e => e.Def.Id == "jus_barracks").Any()) return;
        Player p = Sim.Players[Foe];
        EntityDef cave = Def("adv_pool"), guard = Def("ruffian");
        if (Own(Foe, e => e.Def.IsHq).FirstOrDefault() is not { } hall) return;
        if (Own(Foe, e => e.Def == cave).FirstOrDefault() is { } ready)
        {
            if (ready.Complete && p.Done.Made + hall.TrainQueue.Count * guard.Count < Guards && Sim.CanTrain(hall, guard) && p.CanAfford(guard))
                orders.Add(new Command { Player = Foe, Type = CommandType.Train, Units = [hall.Id], Def = guard.Index });
            return;
        }
        Entity[] workers = [.. Own(Foe, e => e.Def.IsWorker)];
        if (workers.Length == 0 || !p.CanAfford(cave) || workers.Any(e => e.Order.Type == OrderType.Build)) return;
        // On the side away from the resources, where it is in nobody's way
        Entity[] resources = [.. Sim.Entities.Take(Sim.SlotCount).Where(e => e.Alive && e.IsResource && (e.Pos - hall.Pos).LengthSquared < Fix.FromInt(200))];
        (int X, int Y)[] free = [.. Enumerable.Range(0, 21 * 21).Select(i => (X: hall.CellX - 8 + i % 21, Y: hall.CellY - 8 + i / 21)).Where(c => Sim.CanPlace(cave, Foe, c.X, c.Y))];
        if (free.Length == 0) return;
        (int x, int y) = free.MaxBy(c => resources.Select(r => (r.Pos - GameSim.CellCenter(c.X + 1, c.Y + 1)).LengthSquared.Raw).DefaultIfEmpty().Min());
        orders.Add(new Command { Player = Foe, Type = CommandType.Build, Units = [workers[0].Id], Def = cave.Index, CellX = x, CellY = y });
    }
}
