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
    /// Tip: what players of such games take for granted. Site: a building may have to be finished meanwhile.</summary>
    private sealed record Step(string Title, Func<string> Text, Func<Row[]> Rows, Func<bool> Done, Func<Vector2?>? Point = null, Func<(int Now, int Goal)>? Count = null, string Tip = "", bool Free = false, bool Site = false);

    private const int Foe = 1, Workers = 8, Soldiers = 6, Guards = 4, Width = 306;
    /// <summary>The tasks that only show how to look, choose and give orders. Nothing of them is left to see in a game that was saved.</summary>
    private const int Basics = 6;
    private const double Praise = 1.2;
    private static readonly Color Green = new("8fffb0");
    private Step[] _steps = [];
    private int _step;
    /// <summary>What has been done in this task, even if there is nothing left to see of it.</summary>
    private readonly HashSet<string> _did = [];
    /// <summary>How the view had been moved, and how often a group had been picked, before this task.</summary>
    private float[] _looked = [];
    private int _recalled;
    /// <summary>Counts down while the player is told that a task is done.</summary>
    private double _praise, _look, _time;
    /// <summary>A game that was saved looks for its task first, once everything is back in its place.</summary>
    private bool _begun, _resuming;
    private Vector2? _arrow;
    private PanelContainer _panel = null!;
    private Label _head = null!, _title = null!, _count = null!, _tip = null!;
    private RichTextLabel _text = null!;
    private GridContainer _rows = null!;
    private Button _skip = null!;
    private string _shown = "";

    public Tutorial() : this(null!) { }

    /// <summary>The task the player is at, from 1, and how many there are.</summary>
    public (int Now, int All) At => (_step + 1, _steps.Length);
    /// <summary>For screenshots: straight to a task, counted from 1.</summary>
    public void Go(int task) => Begin(task - 1);
    /// <summary>Where the arrow points, in window coordinates.</summary>
    public Vector2? Arrow => _arrow is { } a ? GetGlobalTransformWithCanvas() * a : null;
    /// <summary>The part of this layer that the text covers.</summary>
    public Rect2 Panel => _panel.GetRect();
    /// <summary>What the player reads, for the self-test: how many parts of the task are done, and all of its text.</summary>
    public (int Done, int All, string Text) Shown => (_now.Count(r => r.Done == true), _now.Count(r => r.Done != null), $"{_title.Text} {_text.Text} {string.Join(' ', _now.Select(r => $"{r.Keys} {r.Does}"))} {_tip.Text}");
    private Row[] _now = [];
    /// <summary>The base belongs beside the text, not under it. From the middle of the view to what is looked at.</summary>
    public Vector3 Aside => new(-Width / 2 / 16f, 0, 0);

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
    private Entity? Forgotten => _steps[_step].Site ? Mine(e => e.IsBuilding && !e.Complete && !(Sim.Get(e.Builder) is { Order.Type: OrderType.Build } w && w.Order.Target == e.Id)).FirstOrDefault() : null;
    private bool Chosen(Func<Entity, bool> which) => main.Control.Selected().Any(e => e.Owner == main.Human && which(e));
    private bool Did(string what, bool now) { if (now) _did.Add(what); return _did.Contains(what); }
    private bool Looked(Look way) => main.Control.Looked[(int)way] - _looked[(int)way] >= (way is Look.Wheel or Look.Map or Look.Home ? 1 : 3);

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
        // Never keeps the keyboard, or the space bar would press it again
        top.AddChild(_skip = new Button { Text = "SKIP", CustomMinimumSize = new Vector2(40, 16), FocusMode = FocusModeEnum.None });
        _skip.Pressed += () => { Sound.Play("click"); Next(); };
        box.AddChild(_text = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        _text.AddThemeFontOverride("normal_font", Ui.Theme.DefaultFont);
        _text.AddThemeFontSizeOverride("normal_font_size", 10);
        _text.AddThemeConstantOverride("line_separation", 1);
        _text.AddThemeConstantOverride("shadow_offset_x", 1);
        _text.AddThemeConstantOverride("shadow_offset_y", 1);
        _text.AddThemeColorOverride("font_shadow_color", Ui.Ink);
        box.AddChild(_rows = new GridContainer { Columns = 3, MouseFilter = MouseFilterEnum.Ignore });
        _rows.AddThemeConstantOverride("h_separation", 5);
        _rows.AddThemeConstantOverride("v_separation", 1);
        box.AddChild(_tip = Wrapped("", Ui.Dim));
        _steps = Steps();
        Begin(0);
        main.Control.GoHome();
    }

    /// <summary>A loaded game goes on where it was.</summary>
    private void Resume()
    {
        _resuming = true;
        for (Begin(Basics); _step < _steps.Length - 1 && _steps[_step].Done();) Begin(_step + 1);
        _resuming = false;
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

    private Step[] Steps()
    {
        FactionDef f = Sim.FactionOf(main.Human);
        EntityDef[] all = main.Data.Entities;
        EntityDef hall = all[f.Hq], worker = all[f.Worker], garden = all[f.Supply], pump = all[f.Refinery], ground = Def("jus_barracks"), rifle = Def("otomo_marine");
        string riflemen = rifle.Name.Replace("man", "men");
        Key Slot(int[] list, EntityDef d) => PlayerControl.KeyAt(Array.IndexOf(list, d.Index));
        Player Me() => Sim.Players[main.Human];
        int Riflemen() => Mine(e => e.Def == rifle).Count();
        int InGroup() => Enumerable.Range(0, 10).Max(n => main.Control.Crew(n).Count(e => e.IsUnit && !e.Def.IsWorker && e.Def.Armed));
        int Group() => Enumerable.Range(0, 10).First(n => main.Control.Crew(n).Count(e => e.IsUnit && !e.Def.IsWorker && e.Def.Armed) == InGroup());
        bool Worker() => Chosen(e => e.Def.IsWorker);
        Entity? Spring() => Hall is { } h ? Sim.Entities.Take(Sim.SlotCount).Where(e => e.Alive && e.Def.IsGeyser).MinBy(e => (e.Pos - h.Pos).LengthSquared.Raw) : null;
        string Price(EntityDef d) => Me().Minerals < d.Cost ? $"wait until you have {d.Cost} Penlight" : $"{d.Cost} Penlight";

        // A worker first, then the two buttons, then the place
        Vector2? ToBuild(EntityDef d, Entity? place = null) =>
            main.Control.Mode == InputMode.Place ? place != null ? Over(place) : null
            : !Worker() ? Over(Idler)
            : main.Control.Mode == InputMode.BuildMenu ? Button(c => c.Shows == d.Id) : Button(c => c.Key == Key.B);
        Row[] Build(EntityDef d, string place)
        {
            bool listed = main.Control.Mode is InputMode.BuildMenu or InputMode.Place;
            return
            [
                new("@left", $"Choose {Words.A(worker.Name)}", Worker()),
                new($"{Key.B}", "Open the list of buildings", Worker() && listed),
                new($"{Slot(f.Basic, d)}", $"{d.Name}: {Price(d)}", Worker() && main.Control.Mode == InputMode.Place),
                new("@left", place),
                new("Esc", "Never mind", null),
            ];
        }
        Vector2? ToTrain(Entity? at, EntityDef d) => at == null ? null : !Chosen(e => e == at) ? Over(at) : Button(c => c.Shows == d.Id);
        Row[] Train(EntityDef at, EntityDef d, bool enough) => [new("@left", $"Choose the {at.Name}", Chosen(e => e.Def == at && e.Complete)), new($"{Slot(at.Trains, d)}", $"Train {Words.A(d.Name)}: {Price(d)}", enough)];

        return
        [
            new("How this works", () => $"Two bases fight each other. Workers bring Penlight, Penlight pays for buildings and soldiers, and soldiers destroy the enemy. You win when {Gold("every enemy building")} is gone, and lose when all of yours are.",
                () => [new("F10", "The menu. The match waits meanwhile", null)],
                () => false, Tip: "Nobody waits for a turn here: both sides act all the time. In this first match nobody attacks you, so there is no hurry. Rest the mouse on a blue word to see what it means."),

            new("Move the view", () => $"You only see a small part of the battlefield. Try {Gold("two ways")} to move over it:",
                () =>
                [
                    new("@arrows", "The arrow keys", Looked(Look.Keys)),
                    new("@wheel @around", "Hold the mouse wheel down and drag the ground", Looked(Look.Drag)),
                    .. Settings.EdgeScroll ? [new Row("@edge", "Push the mouse against the edge of the screen", Looked(Look.Edge))] : (Row[])[],
                    new("@wheel @turn", "Turn the wheel: closer or farther away", Looked(Look.Wheel)),
                ],
                () => Enum.GetValues<Look>().Count(Looked) >= 2, Free: true, Tip: "In a window, dragging is the easiest: the mouse cannot slip off the edge."),

            new("The small map", () => "The map in the corner below shows the whole battlefield. Blue is you, red is the enemy, and the white frame is what you see now. It is dark where none of yours is: you only see what is close to your own units and buildings.",
                () => [new("@left", "Click on the small map to look there", Did("map", Looked(Look.Map))), new("Backspace", "Back to your base", Did("map", false) && Did("home", Looked(Look.Home)))],
                () => _did.Contains("home"), () => _did.Contains("map") ? null : OnMap(GameSim.CellCenter(Sim.Map.Size / 2, Sim.Map.Size / 2)), Tip: "Lost? Backspace always brings you home."),

            new("Left click: who", () => $"Everything takes two steps. First you {Gold("choose who")}, then you {Gold("tell them what to do")}. The left button chooses.",
                () => [new("@left", $"Click on {Words.A(worker.Name)}", Did("who", Worker()))],
                () => _did.Contains("who"), () => Over(Idler), Tip: "Who is chosen has a ring around the feet and a picture in the middle below. A click on empty ground chooses nobody."),

            new("Right click: what", () => $"The right button gives the order. They find out what to do by what you click on: {Gold("ground")} to go there, {Gold("Penlight")} to harvest it, {Gold("an enemy")} to attack.",
                () =>
                [
                    new("@left", $"Choose {Words.A(worker.Name)}", Worker()),
                    new("@right", "On free ground: go there", Did("go", Chosen(e => e.Def.IsWorker && e.Order.Type == OrderType.Move))),
                    new("@right", "On a Penlight: back to work", _did.Contains("go") && Did("work", Chosen(e => e.Def.IsWorker && e.Order.Type == OrderType.Gather))),
                ],
                () => _did.Contains("work"), () => !Worker() ? Over(Idler) : !_did.Contains("go") ? Aim() : Over(Light), Tip: "Left chooses, right gives orders. That is half of the game."),

            new("Several at once", () => $"Hold the left button on free ground, {Gold("drag a box")} around the workers, and let go. Everybody inside is chosen, and the next order goes to all of them.",
                () =>
                [
                    new("@left @box", "Drag a box around some workers", Did("box", main.Control.Selected().Count(e => e.Owner == main.Human && e.Def.IsWorker) >= 2)),
                    new("Shift + @left", "Add one, or take one out", null),
                    new("@left @twice", "Two quick clicks: all of this kind in sight", null),
                ],
                () => _did.Contains("box"), () => Over(Idler)),

            new("Straight to work", () => $"Buildings are chosen in the same way. They cannot walk, so a right click tells them {Gold("where their new units go")}. Send the new workers to a Penlight, and they will start there at once.",
                () => [new("@left", $"Choose the {hall.Name}", Chosen(e => e == Hall)), new("@right", "On a Penlight", Sim.Get(Hall?.RallyTarget ?? 0) != null)],
                () => Hall is { } h && Sim.Get(h.RallyTarget) != null,
                () => Hall is not { } h ? null : !Chosen(e => e == h) ? Over(h) : Over(Light)),

            new("More workers", () => $"More workers bring more Penlight. At the top right you see how much you have. The buttons at the lower right are all that the chosen one can do; the {Gold("letter")} on a button is its key, and a click on it does the same.",
                () => Train(hall, worker, Mine(e => e.Def.IsWorker).Count() >= Workers),
                () => Mine(e => e.Def.IsWorker).Count() >= Workers, () => ToTrain(Hall, worker), () => (Mine(e => e.Def.IsWorker).Count(), Workers),
                Tip: $"You can order up to {GameSim.MaxQueue} in a row. Go on training workers in every match: Penlight that lies around wins nothing."),

            new("Room for everybody", () => $"The last number at the top right is Supply: how many you have, and how many there is room for. Without room you cannot train anybody. A {garden.Name} makes room for {garden.ProvidesHalves / 2} more.",
                () => Build(garden, "Click on free ground. Green: it fits. Red: it does not"),
                () => One(garden) != null, () => ToBuild(garden), Tip: "Build the next one before the room runs out."),

            new("A place to train", () => $"Soldiers come out of a {ground.Name}. The worker stays with it until it is ready; that takes a while.",
                () => Build(ground, "Click on free ground"),
                () => One(ground) != null, () => ToBuild(ground), Site: true, Tip: "A dark button cannot be used yet. Rest the mouse on it to read what is missing."),

            new("Kirameki", () => One(pump) switch
                {
                    null => $"All the stronger units need Kirameki too. It comes out of the {Gold("glowing spring")} next to your base, but only through a {pump.Name}.",
                    { Complete: false } => $"The {pump.Name} is being built. Meanwhile you can train more workers.",
                    _ => $"The {pump.Name} is ready. Now it needs workers: three are enough.",
                },
                () => One(pump) switch
                {
                    null => Build(pump, "Click on the glowing spring"),
                    { Complete: false } => [new("", "Wait until it is ready")],
                    var p => [new("@left @box", "Choose three workers", Did("three", main.Control.Selected().Count(e => e.Owner == main.Human && e.Def.IsWorker) is >= 2 and < 6)), new("@right", $"On the {pump.Name}", Mine(e => e.Def.IsWorker && e.Order.Type == OrderType.Gather && e.Order.Target == p!.Id).Any())],
                },
                () => Me().Done.Gas > 0, () => One(pump) is { } p ? p.Complete ? Over(p) : null : ToBuild(pump, Spring()), Site: true),

            new("Your first soldiers", () => One(ground) switch
                {
                    { Complete: true } => $"Time for an army. If there is no room left, build another {garden.Name}.",
                    { } => $"The {ground.Name} is almost there. The worker goes back to the Penlight by itself when it is done.",
                    null => $"The {ground.Name} is gone. Build a new one.",
                },
                () => One(ground) switch { { Complete: true } => Train(ground, rifle, Riflemen() >= Soldiers), { } => [new("", "Wait until it is ready")], null => Build(ground, "Click on free ground") },
                () => Riflemen() >= Soldiers, () => One(ground) is { Complete: false } ? null : ToTrain(One(ground), rifle), () => (Riflemen(), Soldiers), Site: true,
                Tip: "Workers and soldiers at the same time: good players hardly ever let a building stand idle."),

            new("A key for your army", () => $"Give your soldiers a number, and you never have to look for them again. {Gold("Hold Ctrl and press 1")}: their picture appears above the small map.",
                () =>
                [
                    new("@left @box", $"Drag a box around your {riflemen}", Did("box", InGroup() >= 4 || main.Control.Selected().Count(e => e.Def == rifle) >= 4)),
                    new("Ctrl + 1", "Hold the first, press the second", InGroup() >= 4),
                    new("1", "Choose them, wherever you look. Twice: go there", InGroup() >= 4 && Did("recalled", main.Control.Recalled > _recalled)),
                    new("@left", "The same: click on their picture", null),
                ],
                () => InGroup() >= 4 && (_resuming || _did.Contains("recalled")), () => InGroup() < 4 ? !_did.Contains("box") || !Chosen(e => e.Def == rifle) ? Over(Mine(e => e.Def == rifle).FirstOrDefault()) : null : main.Hud.GroupAt(Group()) is { } tab ? Local(tab) - new Vector2(0, 8) : null),

            new("Attack!", () => $"The enemy is where the arrow points on the small map. With {Gold("A and a left click")} your soldiers go there and fight whatever they meet.",
                () =>
                [
                    new("1", "Choose your soldiers", _did.Contains("sent") || Chosen(e => e.Def == rifle)),
                    new("A then @left", "Press A, then click on the small map", Did("sent", Mine(e => e.Def == rifle && e.Order.Type is OrderType.AttackMove or OrderType.Attack && (e.Order.Goal - Theirs).LengthSquared < Fix.FromInt(15 * 15)).Any())),
                    new("@right", "Only go there: nobody shoots on the way", null),
                ],
                () => Sim.Players[Foe].Done.Ruined > 0 || Mine(e => e.Def == rifle && (e.Pos - Theirs).LengthSquared < Fix.FromInt(15 * 15)).Any(), () => _did.Contains("sent") ? null : OnMap(Theirs),
                Tip: "They need a while. Use it: train more soldiers at home."),

            new("Finish it", () => $"Destroy {Gold("every building")} to win. If you run out of soldiers, train more and send them in the same way.",
                () =>
                [
                    new("Space", "Look where the last alarm came from", null),
                    new("Shift", "Hold it to give several orders in a row", null),
                    new("S", "Stop", null),
                ],
                () => false, () => Over(Own(Foe, e => e.IsBuilding && main.World.Visible_(e)).OrderBy(e => e.Def.IsHq).FirstOrDefault()), Tip: "A match is always both: fight out there, and go on building at home."),
        ];
    }

    /// <summary>The middle of the enemy base.</summary>
    private FixVec2 Theirs => Sim.Map.Bases[Sim.Players[Foe].Start] is var (x, y) ? GameSim.CellCenter(x + 2, y + 2) : default;

    // ---- Where the arrow goes ----

    private Vector2 Local(Vector2 window) => GetGlobalTransformWithCanvas().AffineInverse() * window;
    private bool Clear(Vector2? at) => at is { } p && new Rect2(8, 8, Size.X - 16, Size.Y - 170).HasPoint(p) && !_panel.GetRect().Grow(10).HasPoint(p);
    private Vector2? Over(Entity? e) => e == null ? null : Local(main.World.ToScreen(e.IsUnit ? main.World.Center(e) + Vector3.Up * 0.7f : main.World.At(e.Pos) + Vector3.Up * (e.IsResource ? 1 : 2)));
    private Vector2? Button(Predicate<Card> which) => main.Control.Cards().Find(which) is { Enabled: true } c ? Local(main.Hud.ButtonAt(c.Slot)) - new Vector2(0, 10) : null;
    private Vector2? OnMap(FixVec2 at) => main.Hud.MinimapArea is var map ? Local(map.Position + map.Size * new Vector2(at.X.Raw, at.Y.Raw) / 65536 / Sim.Map.Size) : null;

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
        if (!_begun && Sim.Tick > GameSim.TicksPerSecond && _step == 0) Resume();
        _begun = true;
        if (main.Paused || Sim.Winner != -1) { _arrow = null; main.Hud.Asked = null; return; }
        main.Hud.Asked = WordAt(Pointer ?? GetLocalMousePosition()) is { } word ? (word, new Vector2(_panel.GetRect().End.X + 2, 28)) : null;   // below the bar at the top right
        if (_praise > 0) { if ((_praise -= delta) <= 0) Next(); return; }
        Step now = _steps[_step];
        _arrow = Forgotten is { } site ? Over(Chosen(e => e.Def.IsWorker) ? site : Idler) : now.Point?.Invoke();
        if ((_look -= delta) > 0) return;
        _look = 0.1;
        Refresh();
        if (!now.Done()) return;
        _praise = Praise;
        _arrow = null;
        Write($"[color=#{Green.ToHtml(false)}]Well done![/color]");
        Sound.Play("learned");
    }

    private void Begin(int step)
    {
        _step = step;
        _praise = 0;
        _did.Clear();
        _looked = [.. main.Control.Looked];
        _recalled = main.Control.Recalled;
        Refresh();
    }

    private void Next() { if (_step < _steps.Length - 1) Begin(_step + 1); else _praise = 0; }

    private void Write(string text)
    {
        if (_text.Text != text) _text.Text = text;
    }

    private void Refresh()
    {
        Step now = _steps[_step];
        _head.Text = $"{_step + 1}/{_steps.Length}";
        _title.Text = now.Title.ToUpperInvariant();
        _count.Text = now.Count?.Invoke() is var (n, goal) ? $"{Math.Min(n, goal)} of {goal}" : "";
        _skip.Text = _step == 0 ? "NEXT" : "SKIP";
        _skip.Visible = _step < _steps.Length - 1;
        _tip.Text = now.Tip;
        _tip.Visible = now.Tip != "";
        if (Forgotten is { } site)
        {
            Write(Known($"Nobody is working on the {site.Def.Name}. Send a worker to go on."));
            _now = [new("@left", "Choose a worker", Chosen(e => e.Def.IsWorker)), new("@right", $"On the {site.Def.Name}")];
        }
        else
        {
            Write(Known(now.Text()));
            _now = now.Rows();
        }
        string all = string.Join('\n', _now.Select(r => $"{r.Keys}|{r.Does}|{r.Done}"));
        if (all == _shown) return;
        _shown = all;
        foreach (Node old in _rows.GetChildren()) { _rows.RemoveChild(old); old.QueueFree(); }
        int next = now.Free ? -1 : Array.FindIndex(_now, r => r.Done == false);
        for (int i = 0; i < _now.Length; i++)
        {
            Row r = _now[i];
            _rows.AddChild(Ui.Sign(r.Done switch { null => "blank", true => "done", false => i == next ? "now" : "todo" }));
            HBoxContainer keys = Ui.Keys(r.Keys);
            keys.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            _rows.AddChild(keys);
            _rows.AddChild(Wrapped(r.Does, r.Done switch { null => Ui.Dim, true => Green, false => i == next || now.Free ? Colors.White : Ui.Dim }));
        }
    }

    public override void _Draw()
    {
        if (_arrow is not { } at) return;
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
                DrawRect(new Rect2(middle - across, across * 2 + Vector2.One).Grow(ink), ink == 1 ? Ui.Ink : k is 0 or > 9 ? new Color("e0a92e") : Ui.Gold);
            }
    }

    // ---- The other side ----

    /// <summary>Nobody plays Advent here. It only raises a few guards, enough for a fight and too few to lose it.</summary>
    public void Rival(List<Command> orders)
    {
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
