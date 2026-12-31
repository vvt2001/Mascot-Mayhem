using System;
using System.Collections.Generic;
using System.Linq;
using Game.Sim;
using Godot;
using GameSim = Game.Sim.Sim;

namespace HoloRts;

/// <summary>The first match, one small task after the other: what to do is written in the corner, and an arrow points at where to do it.
/// Whether a task is done is read off the match itself, so it does not matter how the player got there.</summary>
public partial class Tutorial(Main main) : Control
{
    /// <summary>Point: where the arrow goes, in the pixels of this layer. Count: how many there are and how many are wanted.</summary>
    private sealed record Step(string Title, Func<string> Text, Func<bool> Done, Func<Vector2?>? Point = null, Func<(int Now, int Goal)>? Count = null);

    private const int Foe = 1, Workers = 8, Soldiers = 6, Guards = 4, Width = 250;
    private const double Praise = 1.2;
    private static readonly Color Green = new("8fffb0");
    private Step[] _steps = [];
    private int _step;
    /// <summary>Counts down while the player is told that a task is done.</summary>
    private double _praise, _look, _time;
    private float _moved;
    private Vector3? _camera;
    private Vector2? _arrow;
    private Label _head = null!, _title = null!, _count = null!;
    private RichTextLabel _text = null!;
    private Button _skip = null!;

    public Tutorial() : this(null!) { }

    /// <summary>The task the player is at, from 1, and how many there are.</summary>
    public (int Now, int All) At => (_step + 1, _steps.Length);
    /// <summary>For screenshots: straight to a task, counted from 1.</summary>
    public void Go(int task) { _step = task - 1; Refresh(); }
    /// <summary>Where the arrow points, in window coordinates.</summary>
    public Vector2? Arrow => _arrow is { } a ? GetGlobalTransformWithCanvas() * a : null;

    private GameSim Sim => main.Sim;
    private EntityDef Def(string id) => Array.Find(main.Data.Entities, d => d.Id == id)!;
    private IEnumerable<Entity> Own(int player, Func<Entity, bool> which) => Sim.Entities.Take(Sim.SlotCount).Where(e => e.Alive && e.Owner == player && which(e));
    private IEnumerable<Entity> Mine(Func<Entity, bool> which) => Own(main.Human, which);
    private Entity? Hall => Mine(e => e.Def.IsHq).FirstOrDefault();
    private Entity? One(EntityDef d) => Mine(e => e.Def == d).OrderByDescending(e => e.Complete).FirstOrDefault();
    /// <summary>A worker that can be sent to build without leaving another site alone.</summary>
    private Entity? Free => Mine(e => e.Def.IsWorker && !e.Inside).OrderBy(e => e.Order.Type == OrderType.Build).FirstOrDefault();
    /// <summary>A site that its builder has left. It would never be finished, and that is hard to notice in a first match.</summary>
    private Entity? Forgotten => _step is > 4 and < 8 ? Mine(e => e.IsBuilding && !e.Complete && !(Sim.Get(e.Builder) is { Order.Type: OrderType.Build } w && w.Order.Target == e.Id)).FirstOrDefault() : null;
    private bool Chosen(Func<Entity, bool> which) => main.Control.Selected().Any(e => e.Owner == main.Human && which(e));

    public override void _Ready()
    {
        Ui.Cover(this);
        MouseFilter = MouseFilterEnum.Ignore;
        PanelContainer panel = Ui.Panel("panel", 8);
        panel.MouseFilter = MouseFilterEnum.Stop;   // a click on the text is not an order
        panel.Position = new Vector2(3, 3);
        AddChild(panel);
        VBoxContainer box = Ui.Column(5);
        box.CustomMinimumSize = new Vector2(Width, 0);
        panel.AddChild(box);
        HBoxContainer top = Ui.Line(6);
        box.AddChild(top);
        top.AddChild(_title = Ui.Text("", 1, Ui.Gold, HorizontalAlignment.Left));
        _title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        top.AddChild(_head = Ui.Text("", 1, Ui.Dim, HorizontalAlignment.Right));
        box.AddChild(_text = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        _text.AddThemeFontOverride("normal_font", Ui.Theme.DefaultFont);
        _text.AddThemeFontSizeOverride("normal_font_size", 10);
        _text.AddThemeConstantOverride("line_separation", 3);
        _text.AddThemeConstantOverride("shadow_offset_x", 1);
        _text.AddThemeConstantOverride("shadow_offset_y", 1);
        _text.AddThemeColorOverride("font_shadow_color", Ui.Ink);
        HBoxContainer below = Ui.Line(6);
        box.AddChild(below);
        below.AddChild(_count = Ui.Text("", 1, Colors.White, HorizontalAlignment.Left));
        _count.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        // Never keeps the keyboard, or the space bar would press it again
        below.AddChild(_skip = new Button { Text = "SKIP", CustomMinimumSize = new Vector2(44, 18), FocusMode = FocusModeEnum.None });
        _skip.Pressed += () => { Sound.Play("click"); Next(); };
        _steps = Steps();
        Refresh();
    }

    // ---- The tasks ----

    private static string Gold(string text) => $"[color=#ffd84f]{text}[/color]";
    private static string Press(Key key) => Gold(OS.GetKeycodeString(key));

    private Step[] Steps()
    {
        FactionDef f = Sim.FactionOf(main.Human);
        EntityDef[] all = main.Data.Entities;
        EntityDef hall = all[f.Hq], worker = all[f.Worker], garden = all[f.Supply], pump = all[f.Refinery], ground = Def("jus_barracks"), rifle = Def("otomo_marine");
        string Build(EntityDef d) => $"{Press(Key.B)}, then {Press(PlayerControl.KeyAt(Array.IndexOf(f.Basic, d.Index)))}";
        string Train(EntityDef at, EntityDef d) => Press(PlayerControl.KeyAt(Array.IndexOf(at.Trains, d.Index)));
        int Riflemen() => Mine(e => e.Def == rifle).Count();
        Entity? Spring() => Hall is { } h ? Sim.Entities.Take(Sim.SlotCount).Where(e => e.Alive && e.Def.IsGeyser).MinBy(e => (e.Pos - h.Pos).LengthSquared.Raw) : null;
        // A worker first, then the two buttons, then the place
        Vector2? ToBuild(EntityDef d, Entity? place = null) =>
            main.Control.Mode == InputMode.Place ? place != null ? Over(place) : null
            : !Chosen(e => e.Def.IsWorker) ? Over(Free)
            : main.Control.Mode == InputMode.BuildMenu ? Button(c => c.Shows == d.Id) : Button(c => c.Key == Key.B);
        Vector2? ToTrain(Entity? at, EntityDef d) => at == null ? null : !Chosen(e => e == at) ? Over(at) : Button(c => c.Shows == d.Id);

        return
        [
            new("Look around", () => $"This is your base. Move the view with the {Gold("arrow keys")}{(Settings.EdgeScroll ? $", or push the {Gold("mouse")} against the edge of the screen" : "")}. The {Gold("wheel")} zooms.",
                () => _moved > 12),
            new("Your workers", () => $"{Press(Key.Backspace)} brings you home. The {worker.Name}s there carry Penlight to your {hall.Name} all by themselves. Draw a box around them: hold the {Gold("left button")} and drag.",
                () => main.Control.Selected().Count(e => e.Owner == main.Human && e.Def.IsWorker) >= 2, () => Over(Free)),
            new("Straight to work", () => $"{Gold("Click")} on the {hall.Name}, then {Gold("right click")} on a Penlight. Every new worker will go there and start at once.",
                () => Hall is { } h && Sim.Get(h.RallyTarget) != null,
                () => Hall is not { } h ? null : !Chosen(e => e == h) ? Over(h) : Over(Sim.Entities.Take(Sim.SlotCount).Where(e => e.Alive && e.IsResource && !e.Def.IsGeyser).MinBy(e => (e.Pos - h.Pos).LengthSquared.Raw))),
            new("More workers", () => $"With the {hall.Name} selected, press {Train(hall, worker)}. A worker costs {worker.Cost} Penlight; what you have is shown at the top right. You can order several in a row.",
                () => Mine(e => e.Def.IsWorker).Count() >= Workers, () => ToTrain(Hall, worker), () => (Mine(e => e.Def.IsWorker).Count(), Workers)),
            new("Room for everybody", () => $"The last number at the top right shows how many you have and how many there is room for. A {garden.Name} ({garden.Cost} Penlight) makes room for {garden.ProvidesHalves / 2} more. Click on a worker, press {Build(garden)}, and click on free ground.",
                () => One(garden) != null, () => ToBuild(garden)),
            new("A place to train", () => $"Soldiers come out of a {ground.Name} ({ground.Cost} Penlight). It is built the same way: a worker, {Build(ground)}, and a free place.",
                () => One(ground) != null, () => ToBuild(ground)),
            new("Kirameki", () => One(pump) switch
                {
                    null => $"While that is going up: the glowing spring next to your base holds Kirameki, which all the stronger units need. Build a {pump.Name} on it: a worker, {Build(pump)}, and a click on the spring.",
                    { Complete: false } => $"The {pump.Name} is being built. Meanwhile you can train more workers.",
                    _ => $"The {pump.Name} is ready. Select three workers and {Gold("right click")} on it.",
                },
                () => Sim.Players[main.Human].Done.Gas > 0, () => One(pump) is { } p ? p.Complete ? Over(p) : null : ToBuild(pump, Spring())),
            new("Your first soldiers", () => One(ground) switch
                {
                    { Complete: true } => $"Click on the {ground.Name} and press {Train(ground, rifle)} once for every {rifle.Name}. If there is no room left, build another {garden.Name}.",
                    { } => $"The {ground.Name} is almost there. The worker goes back to the Penlight by itself when it is done.",
                    null => $"The {ground.Name} is gone. Build a new one: a worker, {Build(ground)}, and a free place.",
                },
                () => Riflemen() >= Soldiers, () => One(ground) is { Complete: false } ? null : ToTrain(One(ground), rifle), () => (Riflemen(), Soldiers)),
            new("One key for all of them", () => $"Draw a box around your {rifle.Name.Replace("man", "men")}, then hold {Gold("Ctrl")} and press {Gold("1")}. From now on {Gold("1")} selects them, wherever you are looking.",
                () => Enumerable.Range(0, 10).Any(n => main.Control.GroupOf(n).Count(id => Sim.Get(id) is { IsUnit: true, Def: { IsWorker: false, Armed: true } }) >= 4), () => Over(Mine(e => e.Def == rifle).FirstOrDefault())),
            new("Attack!", () => $"Press {Gold("1")}, then {Press(Key.A)}, and click on the small map in the corner, where the arrow points: the enemy is there. With {Press(Key.A)} they fight whatever they meet. A plain right click only makes them walk.",
                () => Sim.Players[Foe].Done.Ruined > 0 || Mine(e => e.Def == rifle && (e.Pos - Theirs).LengthSquared < Fix.FromInt(15 * 15)).Any(), () => OnMap(Theirs)),
            new("Finish it", () => $"Destroy {Gold("every building")} to win. If you run out of soldiers, train more and send them the same way.",
                () => false, () => Over(Own(Foe, e => e.IsBuilding && main.World.Visible_(e)).OrderBy(e => e.Def.IsHq).FirstOrDefault())),
        ];
    }

    /// <summary>The middle of the enemy base.</summary>
    private FixVec2 Theirs => Sim.Map.Bases[Sim.Players[Foe].Start] is var (x, y) ? GameSim.CellCenter(x + 2, y + 2) : default;

    // ---- Where the arrow goes ----

    private Vector2 Local(Vector2 window) => GetGlobalTransformWithCanvas().AffineInverse() * window;
    private Vector2? Over(Entity? e) => e == null ? null : Local(main.World.ToScreen(e.IsUnit ? main.World.Center(e) + Vector3.Up * 0.7f : main.World.At(e.Pos) + Vector3.Up * (e.IsResource ? 1 : 2)));
    private Vector2? Button(Predicate<Card> which) => main.Control.Cards().Find(which) is { Enabled: true } c ? Local(main.Hud.ButtonAt(c.Slot)) - new Vector2(0, 10) : null;
    private Vector2? OnMap(FixVec2 at) => main.Hud.MinimapArea is var map ? Local(map.Position + map.Size * new Vector2(at.X.Raw, at.Y.Raw) / 65536 / Sim.Map.Size) : null;

    public override void _Process(double delta)
    {
        _time += delta;
        QueueRedraw();
        Vector3 camera = main.World.Where.At;
        if (_camera is { } before) _moved += Mathf.Min(6, before.DistanceTo(camera));   // a jump is not a look around
        else if (Sim.Tick > GameSim.TicksPerSecond) while (_step < 2 || _step < _steps.Length - 1 && _steps[_step].Done()) _step++;   // a loaded game goes on where it was
        _camera = camera;
        if (main.Paused || Sim.Winner != -1) { _arrow = null; return; }
        if (_praise > 0) { if ((_praise -= delta) <= 0) Next(); return; }
        Step now = _steps[_step];
        _arrow = Forgotten is { } site ? Over(Chosen(e => e.Def.IsWorker) ? site : Free) : now.Point?.Invoke();
        if ((_look -= delta) > 0) return;
        _look = 0.1;
        if (!now.Done()) { Refresh(); return; }
        Refresh();
        _praise = Praise;
        _arrow = null;
        _text.Text = $"[color=#{Green.ToHtml(false)}]Well done![/color]";
        Sound.Play("learned");
    }

    private void Next()
    {
        _praise = 0;
        if (_step < _steps.Length - 1) _step++;
        Refresh();
    }

    private void Refresh()
    {
        Step now = _steps[_step];
        _head.Text = $"{_step + 1}/{_steps.Length}";
        _title.Text = now.Title.ToUpperInvariant();
        string text = Forgotten is { } site ? $"Nobody is working on the {site.Def.Name}. Select a worker and {Gold("right click")} on it to go on building." : now.Text();
        if (_text.Text != text) _text.Text = text;
        _count.Text = now.Count?.Invoke() is var (n, goal) ? $"{Math.Min(n, goal)} of {goal}" : "";
        _skip.Visible = _step < _steps.Length - 1;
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
