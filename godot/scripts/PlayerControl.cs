using System;
using System.Collections.Generic;
using System.Linq;
using Game.Sim;
using Godot;
using GameSim = Game.Sim.Sim;

namespace HoloRts;

public enum InputMode { Normal, Attack, BuildMenu, Place, Unload, Cast, Move, Patrol, Gather, Rally, Larvae, CallPet }

/// <summary>The ways to move the view.</summary>
public enum Look { Keys, Drag, Edge, Wheel, Map, Home }

/// <summary>The ways to choose several units: a box, Shift and a click, two quick clicks, the number of a group, the picture of a group.</summary>
public enum Way { Box, Shift, Kind, Number, Picture }

/// <summary>A button of the command card. Icon and Badge are pictures in res://art; Slot is its place, 0 to 8 (-1: any).</summary>
public sealed record Card(string Text, Key Key, Action Run, string Icon, int Slot = -1, bool Enabled = true, string Tip = "", string Badge = "", int Cost = 0, int Gas = 0, int Energy = 0, bool Lit = false, string Shows = "");

/// <summary>Selection, orders and camera. Turns input into Commands.</summary>
public partial class PlayerControl(Main main) : Control
{
    public readonly List<int> Selection = [];
    public InputMode Mode;
    /// <summary>Off in the self-test, where the fake mouse can rest on a screen edge.</summary>
    public bool EdgeScroll = true;
    /// <summary>For screenshots: where the mouse is said to be.</summary>
    public Vector2? Pointer;
    private EntityDef? _placing;
    /// <summary>What happens at the place that is chosen: a worker builds, a building lands, or a tunnel gets its other end.</summary>
    private CommandType _there = CommandType.Build;
    /// <summary>The abilities waiting for a target. More than one when different units have the same trick.</summary>
    private AbilityDef[] _casting = [];
    /// <summary>The pet whose gift is called up at the next click.</summary>
    private int _calling;
    /// <summary>The first of the two points of a patrol, once it is chosen.</summary>
    private Vector3? _patrolFrom;
    /// <summary>Which of the two building menus is open.</summary>
    private bool _advanced;
    private bool _dragging, _middle;
    private Vector2 _dragStart;
    private readonly List<int>[] _groups = Enumerable.Range(0, 10).Select(_ => new List<int>()).ToArray();
    private int _lastGroup = -1;
    private ulong _lastGroupTime;
    private readonly ulong[] _grouped = new ulong[10];
    /// <summary>How often each way to choose several units has been used.</summary>
    public readonly int[] Used = new int[Enum.GetValues<Way>().Length];
    /// <summary>How much each way to move the view has been used: in cells, or how often.</summary>
    public readonly float[] Looked = new float[Enum.GetValues<Look>().Length];
    private Vector3 _pingAt;
    private float _ping;
    private Color _pingColor;
    private int _marked;
    private float _markTime;
    private const float MarkTime = 0.9f;

    public PlayerControl() : this(null!) { }
    private GameSim Sim => main.Sim;
    public bool IsSelected(int id) => Selection.Contains(id);

    public override void _Ready() => SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

    // ---- Selection helpers ----

    private bool Mine(Entity e) => e.Owner == main.Human && !main.Demo;
    public IEnumerable<Entity> Selected() => Selection.Select(id => Sim.Get(id)).OfType<Entity>();
    private int[] MyUnits() => Selected().Where(e => Mine(e) && e.Roams).Select(e => e.Id).ToArray();

    private void Prune() => Selection.RemoveAll(id => Sim.Get(id) is not { } e || !main.World.Visible_(e));

    /// <summary>The building that waits for a place.</summary>
    public EntityDef? Placing => _placing;

    private void SetMode(InputMode mode, EntityDef? placing = null, CommandType there = CommandType.Build)
    {
        Mode = mode;
        _placing = placing;
        _there = there;
        _patrolFrom = null;
        if (mode != InputMode.Place) main.World.ShowGhost(null);
    }

    /// <summary>What the next click is for, or "" when it only selects.</summary>
    public string Prompt => Mode switch
    {
        InputMode.Move => "Select where to move",
        InputMode.Attack => "Select a target or a place to attack",
        InputMode.Patrol => _patrolFrom == null ? "Select the first patrol point" : "Select the second patrol point",
        InputMode.Gather => Harvest,
        InputMode.Rally => "Select a rally point",
        InputMode.Unload => "Select where to unload",
        InputMode.Place => _there switch { CommandType.Land => "Select where to land", CommandType.Dig => "Select where to dig the exit", _ => $"Select where to build {Words.A(_placing!.Name)}" },
        InputMode.Cast => $"{_casting[0].Name}: {(CastingOnGround ? "select a place" : Wanted(_casting[0]))}",
        InputMode.CallPet => $"{main.Data.Pets.Kinds[_calling].Gift}: select a place in your sight, away from buildings",
        _ => "",
    };

    private string Harvest => $"Select Penlight or {Words.A(main.Data.Entities[Sim.FactionOf(main.Human).Refinery].Name)}";

    /// <summary>What the mouse looks like over the map.</summary>
    public Pointer Pointing => _middle ? HoloRts.Pointer.Grab : Mode switch
    {
        InputMode.Move => HoloRts.Pointer.Move,
        InputMode.Attack => HoloRts.Pointer.Attack,
        InputMode.Patrol => _patrolFrom == null ? HoloRts.Pointer.Patrol : HoloRts.Pointer.PatrolEnd,
        InputMode.Gather => HoloRts.Pointer.Harvest,
        InputMode.Rally => HoloRts.Pointer.Rally,
        InputMode.Unload => HoloRts.Pointer.Unload,
        InputMode.Place => HoloRts.Pointer.Place,
        InputMode.Cast when _casting[0].Kind is AbilityKind.Repair or AbilityKind.Restore or AbilityKind.Matrix => HoloRts.Pointer.Aid,
        InputMode.Cast or InputMode.CallPet => HoloRts.Pointer.Cast,
        _ => HoloRts.Pointer.Arrow,
    };

    private Vector2 ScreenOf(Entity e) => main.World.ToScreen(e.Roams ? main.World.Center(e) : main.World.At(e.Pos));

    /// <summary>For orders, own units are ignored: they are no target, but often stand in front of one. Transports are.</summary>
    private Entity? Pick(Vector2 at, bool forOrder = false)
    {
        float scale = main.World.ScreenScale, bestD = float.MaxValue;
        Entity? best = null;
        int[] workers = forOrder ? [.. Selection.Where(id => Sim.Get(id) is { Def.IsWorker: true })] : [];
        for (int i = 0; i < Sim.SlotCount; i++)
        {
            Entity e = Sim.Entities[i];
            if (!e.Alive || !e.IsUnit || e.Inside || e.Def.IsShot || !main.World.Visible_(e)) continue;
            // Orders pass over your own units and those of allies, except a transport to board and a machine to repair
            if (forOrder && Sim.Allied(main.Human, e.Owner) && !main.Demo && (!Mine(e) || IsSelected(e.Id) || e.Def.Cargo == 0 && Repairers(workers, e).Length == 0)) continue;
            float d = ScreenOf(e).DistanceTo(at);
            if (d < bestD && d < main.World.ClickRadius(e) * scale) { best = e; bestD = d; }
        }
        if (best != null) return best;
        for (int i = 0; i < Sim.SlotCount; i++)
        {
            Entity e = Sim.Entities[i];
            if (!e.Alive || !e.Aloft || !main.World.Visible_(e) || forOrder && Sim.Allied(main.Human, e.Owner) && !main.Demo && (!Mine(e) || Repairers(workers, e).Length == 0)) continue;
            if (main.World.Covers(e, at) && (best == null || e.Pos.Y > best.Pos.Y)) best = e;
        }
        if (best != null) return best;
        // One of your own side, to go with, only where there is nothing else to order.
        return main.World.StaticAt(at) ?? (forOrder && MyUnits().Length > 0 ? Friend(at) : null);
    }

    private Entity? Friend(Vector2 at) => Sim.Entities.Take(Sim.SlotCount)
        .Where(e => e.Alive && e.IsUnit && Sim.Allied(main.Human, e.Owner) && !e.Inside && !e.Def.IsMine && !e.Def.IsLaunched && !IsSelected(e.Id) && ScreenOf(e).DistanceTo(at) < main.World.ClickRadius(e) * main.World.ScreenScale)
        .MinBy(e => ScreenOf(e).DistanceSquaredTo(at));

    // ---- Mouse ----

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouseMotion motion)
        {
            if (_middle) { main.World.Drag(motion.Relative); Looked[(int)Look.Drag] += motion.Relative.Length() / main.World.ScreenScale; }
            if (_dragging) QueueRedraw();
            return;
        }
        if (ev is not InputEventMouseButton b) return;
        AcceptEvent();
        switch (b.ButtonIndex)
        {
            case MouseButton.WheelUp when b.Pressed: main.World.Zoom(-1); Looked[(int)Look.Wheel]++; break;
            case MouseButton.WheelDown when b.Pressed: main.World.Zoom(1); Looked[(int)Look.Wheel]++; break;
            case MouseButton.Middle: _middle = b.Pressed; break;
            case MouseButton.Right when b.Pressed:
                if (Mode != InputMode.Normal) SetMode(InputMode.Normal);
                else SmartOrder(main.World.GroundAt(b.Position), Pick(b.Position, true), b.ShiftPressed);
                break;
            case MouseButton.Left when b.Pressed:
                if (Mode is InputMode.Attack or InputMode.Move or InputMode.Patrol or InputMode.Gather or InputMode.Rally or InputMode.CallPet) TargetClick(main.World.GroundAt(b.Position), Pick(b.Position, true), b.ShiftPressed);
                else if (Mode == InputMode.Unload) { Vector3 at = main.World.GroundAt(b.Position); Order(CommandType.Unload, MyUnits(), at, 0, b.ShiftPressed); Ping(at, new Color(0.4f, 1, 0.5f)); SetMode(InputMode.Normal); }
                else if (Mode == InputMode.Cast) CastAt(main.World.GroundAt(b.Position), Pick(b.Position), b.ShiftPressed);
                else if (Mode == InputMode.Place) Place(main.World.GroundAt(b.Position), b.ShiftPressed);
                else if (b.DoubleClick) SelectSameType(Pick(b.Position));
                else { _dragging = true; _dragStart = b.Position; }
                break;
            case MouseButton.Left when _dragging:
                _dragging = false;
                QueueRedraw();
                SelectBox(new Rect2(_dragStart, b.Position - _dragStart).Abs(), b.ShiftPressed);
                break;
        }
    }

    /// <summary>The arms of the Ancient One do what they want.</summary>
    private static bool Rooted(EntityDef d) => d.LifeTicks > 0 && d.SpeedPerTick == Fix.Zero;

    private void SelectBox(Rect2 box, bool add)
    {
        SetMode(InputMode.Normal);
        var found = new List<int>();
        if (box.Size.Length() < 8)
        {
            if (Pick(box.GetCenter()) is { } e) found.Add(e.Id);
        }
        else
        {
            List<Entity> mine = [.. Sim.Entities.Where(e => e.Alive && e.IsUnit && !e.Inside && !e.Def.IsMine && !e.Def.IsLaunched && !Rooted(e.Def) && e.Owner == main.Human && box.HasPoint(ScreenOf(e)))];
            // Fighters win over workers when the box holds both, as in most RTS games, and both over supply balloons.
            int Rank(Entity e) => e.Def.IsWorker ? 1 : e.Def.ProvidesHalves > 0 ? 0 : 2;
            int best = mine.Count == 0 ? 0 : mine.Max(Rank);
            mine.RemoveAll(e => Rank(e) < best);
            found.AddRange(mine.Select(e => e.Id));
            if (found.Count == 0) found.AddRange(Sim.Entities.Where(e => e.Alive && e.Aloft && e.Owner == main.Human && box.HasPoint(ScreenOf(e))).Select(e => e.Id));
            if (found.Count == 0) found.AddRange(Sim.Entities.Where(e => e.Alive && e.IsBuilding && e.Owner == main.Human && box.HasPoint(ScreenOf(e))).Take(1).Select(e => e.Id));
        }
        if (!add) Selection.Clear();
        else if (found.Count > 0 && Mine(Sim.Get(found[0])!)) Used[(int)Way.Shift]++;
        if (add && found.Count == 1 && Selection.Remove(found[0])) return;
        if (box.Size.Length() >= 8 && found.Count > 1) Used[(int)Way.Box]++;
        // Enemies and minerals can be looked at one at a time, never mixed with own units.
        if (found.Any(id => !Mine(Sim.Get(id)!)) || Selection.Any(id => Sim.Get(id) is { } s && !Mine(s))) Selection.Clear();
        Selection.AddRange(found.Except(Selection).ToArray());
        if (found.Count > 0) Hello();
    }

    private void SelectSameType(Entity? like)
    {
        if (like == null || !Mine(like) || like.Def.IsLaunched) return;
        var screen = new Rect2(Vector2.Zero, Size);
        Selection.Clear();
        Selection.AddRange(Sim.Entities.Where(e => e.Alive && e.Owner == like.Owner && e.Def == like.Def && screen.HasPoint(ScreenOf(e))).Select(e => e.Id));
        Used[(int)Way.Kind]++;
        Hello();
    }

    // ---- Orders ----

    private static FixVec2 ToSim(Vector3 p) => new(Fix.FromMilli((long)(p.X * 1000)), Fix.FromMilli((long)(p.Z * 1000)));

    private void Order(CommandType type, int[] units, Vector3 at = default, int target = 0, bool queued = false)
    {
        if (units.Length == 0) return;
        Answer(units);
        main.Send(new Command { Player = main.Human, Type = type, Units = units, Pos = ToSim(at), Target = target, Queued = queued });
    }

    /// <summary>Units say yes to an order, and so do those who carry a building. Other buildings only click.</summary>
    private void Answer(IEnumerable<int> who)
    {
        if (Loudest(who) is { Roams: true } e) Sound.Speak(e.IsUnit ? e.Def : main.Data.Entities.First(d => d.Id == "chattini_wraith"), true);
        else Sound.Play("click", 0.6f);
    }

    /// <summary>Who speaks for a group: the strongest.</summary>
    private Entity? Loudest(IEnumerable<int> who) => who.Select(id => Sim.Get(id)).Where(e => e != null).MaxBy(e => (e!.Def.SupplyHalves, -e.Id));

    /// <summary>What is selected makes itself heard.</summary>
    private void Hello()
    {
        if (Loudest(Selection) is not { } e) return;
        if (Mine(e) && (e.Complete || e.IsUnit)) Sound.Speak(e.Def, false);
        else Sound.Play("click", 0.6f);
    }

    /// <summary>Shows where an order went: a ring closing in on the ground.</summary>
    private void Ping(Vector3 at, Color c) { _pingAt = at; _pingColor = c; _ping = 1; _marked = 0; }

    /// <summary>The same for an order that has a target: a ring blinks around its feet, red for enemies, yellow for resources, green for your own.</summary>
    private void Ping(Vector3 at, Entity? target, Color ground)
    {
        if (target == null) { Ping(at, ground); return; }
        _marked = target.Id;
        _markTime = MarkTime * 0.999f;
        _ping = 0;
    }

    /// <summary>The colour of the blinking ring under this unit or building right now, if it has one.</summary>
    public Color? MarkOn(Entity e) => e.Id != _marked || _markTime <= 0 || _markTime / MarkTime * 4 % 1 < 0.4f ? null
        : e.IsResource ? new Color(1, 0.9f, 0.3f) : Sim.Allied(main.Human, e.Owner) ? new Color(0.45f, 1, 0.5f) : new Color(1, 0.25f, 0.15f);

    public int Marked => _markTime > 0 ? _marked : 0;

    public void SmartOrder(Vector3 at, Entity? target, bool queued)
    {
        Prune();
        int[] units = MyUnits();
        if (units.Length == 0)
        {
            int[] buildings = Selected().Where(e => Mine(e) && e.IsBuilding && e.Def.Trains.Length > 0).Select(e => e.Id).ToArray();
            if (buildings.Length == 0) return;
            bool mines = buildings.Any(id => Sim.CanRallyWorkers(Sim.Get(id)!, target)), itself = target != null && buildings.Contains(target.Id);
            if (target is { Def.IsGeyser: true } && buildings.Any(id => Sim.Get(id)!.Def.IsHq)) { NeedsRefinery(); return; }
            Order(CommandType.Rally, buildings, target is { IsResource: true } or { Def.IsRefinery: true } ? main.World.At(target.Pos) : at, target?.Id ?? 0);
            Ping(at, mines || itself || target is { IsResource: true } ? target : null, new Color(0.4f, 1, 0.5f));
            return;
        }
        int[] workers = units.Where(id => Sim.Get(id)!.Def.IsWorker).ToArray(), others = units.Except(workers).ToArray();
        int[] boarding = target is { Def.Cargo: > 0 } or { Def.IsTunnel: true } && Mine(target) ? units.Where(id => Sim.CanBoard(Sim.Get(id)!, target) || Sim.CanEnter(Sim.Get(id)!, target)).ToArray() : [];
        if (target is { Def.IsTunnel: true, Complete: true } && Mine(target) && Sim.Get(target.Exit) is not { Complete: true }) main.Hud.Refuse(Sim.CanDig(target) ? "This tunnel has no exit yet" : "The exit is still being dug");
        if (boarding.Length > 0)
        {
            Order(CommandType.Load, boarding, at, target!.Id, queued);
            Order(CommandType.Move, units.Except(boarding).ToArray(), at, 0, queued);
        }
        else if (target is { Def.IsGeyser: true } && workers.Length > 0)
        {
            NeedsRefinery();
            Order(CommandType.Move, units, at, 0, queued);
        }
        else if (GameSim.Harvestable(target, main.Human) && (workers.Length > 0 || target!.IsResource))
        {
            Order(CommandType.Gather, workers, at, target!.Id, queued);
            Order(CommandType.Move, others, at, 0, queued);
        }
        else if (units.Where(id => Sim.CanRecharge(Sim.Get(id)!, target)).ToArray() is { Length: > 0 } worn)
        {
            Order(CommandType.Recharge, worn, at, target!.Id, queued);
            Order(CommandType.Move, units.Except(worn).ToArray(), at, 0, queued);
        }
        else if (Repairers(workers, target) is { Length: > 0 } menders)
        {
            main.Send(new Command { Player = main.Human, Type = CommandType.Cast, Def = Sim.Get(menders[0])!.Def.Abilities[0], Units = menders, Target = target!.Id, Queued = queued });
            Order(CommandType.Move, units.Except(menders).ToArray(), at, 0, queued);
        }
        else if (target != null && Sim.Attackable(main.Human, target)) Order(CommandType.Attack, units, at, target.Id, queued);
        else if (target is { IsBuilding: true, Complete: false } && Mine(target) && workers.Length > 0) Order(CommandType.Resume, workers, at, target.Id, queued);
        else if (target is { Def.IsHq: true } && Mine(target) && workers.Any(id => Sim.Get(id)!.Carry > 0))
            Order(CommandType.Gather, workers, at, 0, queued);
        else Order(CommandType.Move, units, at, target is { IsUnit: true } && Sim.Allied(main.Human, target.Owner) ? target.Id : 0, queued);
        Ping(at, target, new Color(0.4f, 1, 0.5f));
    }

    private void NeedsRefinery() => main.Hud.Refuse($"Build a {main.Data.Entities[Sim.FactionOf(main.Human).Refinery].Name} on the Kirameki Spring first");

    /// <summary>The workers that can repair this.</summary>
    private int[] Repairers(int[] workers, Entity? target) => target == null || !Mine(target) ? [] : [.. workers.Where(id =>
        Sim.Get(id) is { } w && w.Def.Abilities.Any(a => main.Data.Abilities[a] is { Kind: AbilityKind.Repair } r && Sim.ValidTarget(w, r, target)))];

    /// <summary>Is the next click the target of an ability, and could it be a spot on the map?</summary>
    public bool CastingOnGround => Mode == InputMode.Cast && _casting[0].Target == AbilityTarget.Point;

    public void CastAt(Vector3 at, Entity? target, bool queued)
    {
        bool sent = false;
        foreach (AbilityDef a in _casting)
        {
            Entity[] able = [.. Selected().Where(e => Mine(e) && Sim.Knows(e, a))];
            if (able.Length == 0) continue;
            if (a.Target == AbilityTarget.Unit && !able.Any(e => Sim.ValidTarget(e, a, target))) continue;
            Send(a, able, at, target?.Id ?? 0, queued);
            sent = true;
        }
        if (!sent) { main.Hud.Refuse($"{_casting[0].Name}: {Wanted(_casting[0])}"); return; }
        Ping(at, CastingOnGround ? null : target, new Color(0.75f, 0.55f, 1));
        Answer(MyUnits());
        if (!queued) SetMode(InputMode.Normal);
    }

    private void Send(AbilityDef a, IEnumerable<Entity> who, Vector3 at = default, int target = 0, bool queued = false, bool off = false) =>
        main.Send(new Command { Player = main.Human, Type = CommandType.Cast, Def = a.Index, Units = [.. who.Select(e => e.Id)], Pos = ToSim(at), Target = target, Queued = queued, Off = off });

    private static string Wanted(AbilityDef a) => a.Kind switch
    {
        AbilityKind.Parasite or AbilityKind.Blind or AbilityKind.MindControl => "select an enemy unit",
        AbilityKind.Feedback => "select an enemy unit with energy",
        AbilityKind.Broodling => "select an enemy ground unit",
        AbilityKind.Lockdown => "select an enemy machine",
        AbilityKind.Infest => "select a Hall of Justice below 50% health",
        AbilityKind.Consume => "select one of your own ground units",
        AbilityKind.Repair => "select a damaged building or machine of yours",
        AbilityKind.Restore or AbilityKind.Matrix => "select a friendly unit",
        AbilityKind.Yamato => "select an enemy",
        _ => "select a unit",
    };

    /// <summary>Is the next left click the target of an order, on the map or on the minimap?</summary>
    public bool Targeting => Mode is InputMode.Attack or InputMode.Move or InputMode.Patrol or InputMode.Rally or InputMode.CallPet || CastingOnGround;

    /// <summary>The next click calls up what this pet has given to the side.</summary>
    public void StartCall(int kind)
    {
        if (main.Demo || !Sim.HasCall(main.Human, kind)) return;
        SetMode(InputMode.CallPet);
        _calling = kind;

    }

    /// <summary>Whether the spot will do, and otherwise why not.</summary>
    private string CallTrouble(FixVec2 at) => Sim.CanCall(main.Human, _calling, at) ? "" : Sim.Players[main.Human].Vision[Sim.CellOf(at)] != 2 ? "The target must be in your sight"
        : Sim.BuiltUp(main.Data.Pets.Kinds[_calling].Effect, at) ? "Too close to a building" : "Not enough open ground here";

    public void TargetClick(Vector3 at, Entity? target, bool queued)
    {
        switch (Mode)
        {
            case InputMode.Attack: AttackOrder(at, target, queued); break;
            case InputMode.Cast: CastAt(at, target, queued); return;
            case InputMode.Rally: SmartOrder(at, target, false); break;
            case InputMode.CallPet:
                if (CallTrouble(ToSim(at)) is { Length: > 0 } why) { main.Hud.Refuse(why); return; }
                main.Send(new Command { Player = main.Human, Type = CommandType.CallPet, Def = _calling, Pos = ToSim(at) });
                Ping(at, new Color(0.75f, 0.45f, 1));
                SetMode(InputMode.Normal);
                return;
            case InputMode.Gather:
                if (!GameSim.Harvestable(target, main.Human)) { main.Hud.Refuse(Harvest); return; }
                SmartOrder(at, target, queued);
                break;
            case InputMode.Patrol:
                if (_patrolFrom is not { } from)
                {
                    _patrolFrom = at;
                    Ping(at, PatrolBlue);
                    Sound.Play("click", 0.6f);
                    return;
                }
                if (new Vector2(at.X - from.X, at.Z - from.Z).Length() < 2) { main.Hud.Refuse("Select a point farther from the first one"); return; }
                int[] guards = MyUnits();
                Answer(guards);
                main.Send(new Command { Player = main.Human, Type = CommandType.Patrol, Units = guards, Pos = ToSim(from), To = ToSim(at), Queued = queued });
                Ping(at, PatrolBlue);
                _patrolFrom = null;   // with Shift another patrol can follow
                break;
            default:
                Entity? friend = target is { IsUnit: true } && Sim.Allied(main.Human, target.Owner) ? target : null;
                Order(CommandType.Move, MyUnits(), at, friend?.Id ?? 0, queued);
                Ping(at, friend, new Color(0.4f, 1, 0.5f));
                break;
        }
        if (!queued) SetMode(InputMode.Normal);
    }

    private static readonly Color PatrolBlue = new(0.36f, 0.75f, 1);

    public void AttackOrder(Vector3 at, Entity? target, bool queued)
    {
        if (target == null || !Sim.Attackable(main.Human, target)) target = null;
        if (target != null) Order(CommandType.Attack, MyUnits(), at, target.Id, queued);
        else Order(CommandType.AttackMove, MyUnits(), at, 0, queued);
        Ping(at, target, new Color(1, 0.3f, 0.2f));
    }

    private (int X, int Y) Site(Vector3 at)
    {
        // A refinery jumps onto the spring close to the mouse.
        if (_placing!.IsRefinery && Sim.Entities.FirstOrDefault(e => e.Alive && e.Def.IsGeyser && (main.World.At(e.Pos) - at).Length() < 3.5f) is { } spring)
            return (spring.CellX, spring.CellY);
        return (Mathf.RoundToInt(at.X - _placing.Width / 2f), Mathf.RoundToInt(at.Z - _placing.Height / 2f));
    }

    /// <summary>Says what is missing if the player cannot pay.</summary>
    private bool Afford(EntityDef d) => Afford(d.Cost, d.Gas);

    private bool Afford(int cost, int gas)
    {
        Player p = Sim.Players[main.Human];
        if (p.Minerals >= cost && p.Gas >= gas) return true;
        main.Hud.Refuse(p.Minerals < cost ? "Not enough Penlight" : "Not enough Kirameki");
        return false;
    }

    private void Place(Vector3 at, bool again)
    {
        (int x, int y) = Site(at);
        if (!Sim.CanPlace(_placing!, main.Human, x, y)) { main.Hud.Refuse(_placing!.IsRefinery ? $"{_placing.Name} must be placed on a Kirameki Spring" : Trouble(_placing, x, y)); return; }
        if (_there == CommandType.Build && !Afford(_placing!)) return;
        int[] who = _there switch
        {
            CommandType.Land => [.. Selected().Where(e => Mine(e) && e.Def.Lands == _placing!.Index).Take(1).Select(e => e.Id)],
            CommandType.Dig => [.. Selected().Where(e => Mine(e) && Sim.CanDig(e)).Take(1).Select(e => e.Id)],
            _ => MyUnits(),
        };
        main.Send(new Command { Player = main.Human, Type = _there, Units = who, Def = _placing!.Index, CellX = x, CellY = y, Queued = again });
        Answer(who);
        if (!again || _there == CommandType.Dig) SetMode(InputMode.Normal);
    }

    /// <summary>Why a building cannot stand here.</summary>
    private string Trouble(EntityDef d, int x0, int y0)
    {
        if (!Sim.HasPower(d, main.Human, x0, y0)) return $"No power here: place it near a {PowerName(d)}";
        int n = Sim.Map.Size;
        for (int y = Math.Max(0, y0); y < Math.Min(n, y0 + d.Height); y++)
            for (int x = Math.Max(0, x0); x < Math.Min(n, x0 + d.Width); x++)
                if (Sim.Occupancy[y * n + x] == 0 && Sim.Players[main.Human].Vision[y * n + x] == 2 && Sim.NeedsCreep(d) != Sim.Creep[y * n + x] && !d.IsHq)
                    return Sim.NeedsCreep(d) ? $"{d.Name} must be placed on Gloom" : "Cannot build on Gloom";
        if (_there == CommandType.Land && d.IsHq && Sim.MineralWithin(d, x0, y0, 3)) return "Too close to Penlight";
        return _there == CommandType.Land ? "Cannot land here" : "Cannot build here";
    }

    /// <summary>Why a building that has everything does nothing, and what helps.</summary>
    public string Idle(EntityDef d) => d.AddonOf >= 0 ? $"Not attached: land a {main.Data.Entities[d.AddonOf].Name} on its left" : $"No power: build a {PowerName(d)} nearby";

    private string PowerName(EntityDef d) => main.Data.Entities[main.Data.Factions[d.Faction].Supply].Name;

    // ---- Command card, shared by the console buttons and the hotkeys ----

    /// <summary>Where a button has no letter of its own, its key is the one in the same place on the keyboard.</summary>
    private static readonly Key[] Grid = [Key.Q, Key.W, Key.E, Key.A, Key.S, Key.D, Key.Z, Key.X, Key.C];

    /// <summary>The key of the button in this place, 0 to 8, unless it has a letter of its own.</summary>
    public static Key KeyAt(int slot) => Grid[slot];

    /// <summary>The first building still missing for something, or "" when nothing is.</summary>
    public string Missing(EntityDef d, Entity? at = null)
    {
        foreach (int r in d.Requires) if (!Sim.Owns(main.Human, r)) return $"Requires {main.Data.Entities[r].Name}";
        if (!Sim.Players[main.Human].Has(d.NeedsUpgrade)) return Unresearched(d.NeedsUpgrade);
        if (at is { Unpowered: true }) return Idle(at.Def);
        if (at != null && at.Def.Launches >= 0 && Sim.Stock(at) + at.TrainQueue.Count >= Sim.StatsOf(at).Hangar) return $"Full: holds {Sim.StatsOf(at).Hangar} at most";
        if (d.IsMissile && at is { Loaded: true }) return $"A {d.Name} is already armed";
        if (d.IsMissile && at is { TrainQueue.Count: > 0 }) return $"Arms one {d.Name} at a time";
        if (at != null && d.NeedsAddon >= 0 && !Sim.CanTrain(at, d)) return $"Requires the add-on {main.Data.Entities[d.NeedsAddon].Name}";
        return "";
    }

    private string Unresearched(int upgrade)
    {
        UpgradeDef u = main.Data.Upgrades[upgrade];
        return $"Requires research: {u.Name} ({main.Data.Entities[u.Building].Name})";
    }

    /// <summary>What a building gives: supply, units, and everything that becomes possible with it.</summary>
    public string Purpose(EntityDef d)
    {
        var parts = new List<string>();
        EntityDef[] defs = main.Data.Entities;
        if (d.IsRefinery) parts.Add("Must be placed on a Kirameki Spring. Workers harvest Kirameki from it");
        if (Sim.NeedsCreep(d) && d.From < 0) parts.Add("Must be placed on Gloom");
        if (d.SpreadsCreep && d.From < 0) parts.Add("Spreads Gloom around it");
        if (d.NeedsPower) parts.Add($"Needs power from a {PowerName(d)} nearby");
        if (d.GivesPower) parts.Add("Gives power to buildings nearby");
        if (d.ProvidesHalves > 0) parts.Add($"+{d.ProvidesHalves / 2} supply");
        if (d.Trains.Length > 0 && d.From < 0) parts.Add("Produces: " + string.Join(", ", d.Trains.Select(t => defs[t].Name)));
        if (d.Armed) parts.Add(d.Weapon == null ? "Defense: hits air units" : d.AirWeapon == null ? "Defense: hits ground units" : "Defense: hits ground and air units");
        if (d.IsTunnel) parts.Add("Connects two places on Gloom. Dig the exit for free, and ground units can travel both ways");
        if (d.Lifts >= 0) parts.Add("Can lift off and land in another place");
        if (d.Cargo > 0) parts.Add($"Holds {d.Cargo} Otomos. They shoot from inside with +2 range");
        string[] opens = [.. defs.Where(x => x.Lands < 0 && (x.Requires.Contains(d.Index) || x.NeedsAddon == d.Index)).Select(x => x.Name)];
        if (opens.Length > 0) parts.Add("Unlocks: " + string.Join(", ", opens));
        if (d.Researches.Length > 0) parts.Add("Researches: " + string.Join(", ", d.Researches.Select(u => main.Data.Upgrades[u].Name)));
        if (d.Detector) parts.Add("Lookout: reveals hidden units");
        foreach (int a in d.Abilities) parts.Add($"{main.Data.Abilities[a].Name}: {main.Data.Abilities[a].Tip}");
        if (d.UpgradesTo.Length > 0) parts.Add("Upgrades to: " + string.Join(", ", d.UpgradesTo.Select(t => defs[t].Name)));
        if (d.Addons.Length > 0) parts.Add("Add-ons: " + string.Join(", ", d.Addons.Select(t => defs[t].Name)));
        return string.Join("\n", parts);
    }

    public void Use(Card c)
    {
        if (c.Enabled) { Sound.Play("click", 0.6f); c.Run(); }
        else main.Hud.Refuse(c.Tip.Split('\n')[0]);
    }

    /// <summary>The three by three buttons for what is selected. No two share a place or a key.</summary>
    public List<Card> Cards()
    {
        if (Mode is InputMode.Normal or InputMode.BuildMenu or InputMode.Larvae) return Orders();
        // While an order waits for its target there is nothing to do but choose or give up.
        return Mode == InputMode.CallPet || Selected().Any(Mine) ? [new Card("Cancel", Key.Escape, () => SetMode(InputMode.Normal), "hud/cancel", 8)] : [];
    }

    private List<Card> Orders()
    {
        List<Entity> mine = [.. Selected().Where(Mine)];
        if (mine.Count == 0) return [];
        var cards = new List<Card>();
        if (Mode == InputMode.BuildMenu) BuildMenu(cards);
        else if (mine.Any(e => e.IsUnit)) UnitCards(cards, mine);
        else BuildingCards(cards, mine);
        return Arrange(cards);
    }

    /// <summary>Gives every card a free place, abilities in the bottom row first, and then a key. The rarest of too many are left out.</summary>
    private static List<Card> Arrange(List<Card> cards)
    {
        int[] order = [6, 7, 8, 5, 3, 4, 2, 1, 0];
        var placed = new List<Card>();
        foreach (Card c in cards.Where(c => c.Slot >= 0)) if (placed.All(p => p.Slot != c.Slot)) placed.Add(c);
        foreach (Card c in cards.Where(c => c.Slot < 0))
        {
            int slot = order.FirstOrDefault(i => placed.All(p => p.Slot != i), -1);
            if (slot >= 0) placed.Add(c with { Slot = slot });
        }
        var done = new List<Card>();
        foreach (Card c in placed)   // letters first, places after them
            if (c.Key != Key.None) done.Add(done.All(p => p.Key != c.Key) ? c : c with { Key = Key.None });
            else done.Add(c);
        for (int i = 0; i < done.Count; i++)
            if (done[i].Key == Key.None) done[i] = done[i] with { Key = Grid.Prepend(Grid[done[i].Slot]).First(k => done.All(p => p.Key != k)) };
        return done;
    }

    private void BuildMenu(List<Card> cards)
    {
        FactionDef f = Sim.FactionOf(main.Human);
        foreach (int b in _advanced ? f.Advanced : f.Basic)
        {
            EntityDef d = main.Data.Entities[b];
            string missing = Missing(d);
            cards.Add(Show(d, cards.Count, () => { if (Afford(d)) SetMode(InputMode.Place, d); }, missing, Purpose(d)));
        }
        cards.Add(new Card("Back", Key.Escape, () => SetMode(InputMode.Normal), "hud/cancel", 8));
    }

    private static Card Show(EntityDef d, int slot, Action run, string missing, string tip) =>
        new($"{d.Name}{(d.Count > 1 ? $" x{d.Count}" : "")}", Key.None, run, Console.PictureOf(d, "small"), slot, missing == "", missing == "" ? tip : missing + "\n" + tip, Cost: d.Cost, Gas: d.Gas, Shows: d.Id);

    private void UnitCards(List<Card> cards, List<Entity> mine)
    {
        if (mine.All(e => e.MorphTo != 0))
        {
            cards.Add(new Card("Cancel", Key.Escape, () => Order(CommandType.CancelBuild, MyUnits()), "hud/cancel", 8, Tip: "Refunds 75% of the cost"));
            return;
        }
        if (mine.All(e => e.Def.IsMine || e.Def.IsLaunched || e.Forming)) return;
        bool workers = mine.All(e => e.Def.IsWorker), awake = mine.Any(e => !e.Burrowed);
        if (awake)
        {
            bool mobile = mine.Any(e => e.Def.SpeedPerTick > Fix.Zero);
            if (mobile) cards.Add(new Card("Move", Key.M, () => SetMode(InputMode.Move), "hud/move", 0, Tip: "Move to a location without stopping to fight"));
            cards.Add(new Card("Stop", Key.S, () => Order(CommandType.Stop, MyUnits()), "hud/stop", 1));
            if (mine.Any(e => e.Def.Armed || e.Def.Heal > Fix.Zero)) cards.Add(new Card("Attack", Key.A, () => SetMode(InputMode.Attack), "hud/attack", 2, Tip: "Attack a target, or move and fight every enemy on the way"));
            if (workers)
            {
                cards.Add(new Card("Harvest", Key.G, () => SetMode(InputMode.Gather), "hud/gather", 4, Tip: "Target Penlight or a building on a Kirameki Spring"));
                cards.Add(new Card("Basic buildings", Key.B, () => { _advanced = false; SetMode(InputMode.BuildMenu); }, "hud/build", 6));
                cards.Add(new Card("Advanced buildings", Key.V, () => { _advanced = true; SetMode(InputMode.BuildMenu); }, "hud/build2", 7));
            }
            else
            {
                if (mobile) cards.Add(new Card("Patrol", Key.P, () => SetMode(InputMode.Patrol), "hud/patrol", 3, Tip: "Select two points. The units move back and forth between them and fight every enemy on the way"));
                cards.Add(new Card("Hold position", Key.H, () => Order(CommandType.Hold, MyUnits()), "hud/hold", 4, Tip: "Stay in place and attack only enemies in range"));
            }
        }
        if (mine.Any(e => Sim.Seats(e) > 0))
            cards.Add(new Card("Unload", Key.D, () => SetMode(InputMode.Unload), "hud/unload", 8, mine.Any(e => Sim.CargoUsed(e) > 0), "Empty: select ground units, then right click the transport to load them"));
        // What it fights with has to be made first.
        if (mine.Find(e => !e.Phantom && e.Def.Launches >= 0) is { } carrier)
        {
            EntityDef d = main.Data.Entities[carrier.Def.Launches];
            Entity[] same = [.. mine.Where(e => !e.Phantom && e.Def == carrier.Def)];
            string full = same.Select(e => Missing(d, e)).FirstOrDefault(m => m == "", Missing(d, carrier));
            cards.Add(Show(d, -1, () => { if (Afford(d)) Train(d); }, full, $"{d.Tip}\nTime: {Seconds(d.BuildTicks)}") with { Text = (d.IsShot ? "Bake " : "Raise ") + d.Name });
            if (mine.Any(e => e.TrainQueue.Count > 0))
                cards.Add(new Card("Cancel", Key.Escape, () => { if (Selected().Where(e => Mine(e) && e.TrainQueue.Count > 0).MaxBy(e => e.TrainQueue.Count) is { } busy) Order(CommandType.CancelTrain, [busy.Id]); }, "hud/cancel", 8, Tip: "Removes the last one from the queue for a full refund"));
        }
        Abilities(cards, mine, workers);
        foreach (int t in mine.SelectMany(e => e.Def.UpgradesTo).Distinct())
        {
            EntityDef d = main.Data.Entities[t];
            cards.Add(Show(d, -1, () => { if (Afford(d)) Order(d, mine.Where(e => e.Def.UpgradesTo.Contains(t) && e.MorphTo == 0)); }, Missing(d), $"{d.Tip}\nTime: {Seconds(d.BuildTicks)}") with { Key = cards.Any(c => c.Key == Key.Z) ? Key.C : Key.Z });
        }
    }

    private void BuildingCards(List<Card> cards, List<Entity> mine)
    {
        EntityDef[] defs = main.Data.Entities;
        Entity first = mine[0];
        void Cancel(CommandType type, string tip) => cards.Add(new Card("Cancel", Key.Escape, () => Order(type, [first.Id]), "hud/cancel", 8, Tip: tip));
        if (!first.Complete) { Cancel(CommandType.CancelBuild, first.Dug ? "Dug for free: no refund" : "Refunds 75% of the cost"); return; }
        if (first.Aloft)
        {
            cards.Add(new Card("Move", Key.M, () => SetMode(InputMode.Move), "hud/move", 0, Tip: "Fly to a location and stay in the air"));
            cards.Add(new Card("Stop", Key.S, () => Order(CommandType.Stop, MyUnits()), "hud/stop", 1));
            cards.Add(new Card("Land", Key.L, () => SetMode(InputMode.Place, defs[first.Def.Lands], CommandType.Land), "hud/land", 8, Tip: first.Def.Lands == Sim.FactionOf(main.Human).Hq ? "Land on free ground, not too close to Penlight" : "Land on free ground. Next to a matching add-on it can use that one"));
            return;
        }

        if (first.Def.Larvae && Mode == InputMode.Larvae)
        {
            Trains(0);
            return;
        }
        if (first.Def.Larvae)
            cards.Add(new Card("Select hatchlings", Key.None, () => SetMode(InputMode.Larvae), "hud/larva", 0, first.Larvae > 0 || mine.Any(e => e.Larvae > 0), "Every Advent unit hatches from one of these. A new hatchling appears every 14 s, up to 3"));
        if (first.MorphTo != 0) { Cancel(CommandType.CancelBuild, "Refunds 75% of the cost"); return; }
        if (first.Research != 0) { Cancel(CommandType.CancelResearch, "Refunds the full cost"); return; }

        if (!first.Def.Larvae) Trains(0);
        if (first.Def.Trains.Any(t => !defs[t].IsMissile))
            cards.Add(new Card("Set rally point", Key.None, () => SetMode(InputMode.Rally), "hud/rally", first.Def.Larvae ? 1 : 5, Tip: first.Def.IsHq ? "New units go there. On Penlight, new workers start harvesting at once. Right click does the same, and a right click on the building clears it" : "New units go there. Right click does the same, and a right click on the building clears it"));
        Researches(first.Def.Larvae ? 2 : 0);
        int below = 6;
        foreach (int t in first.Def.UpgradesTo) Improve(defs[t], Missing(defs[t]));
        if (Sim.AddonOn(first) == null)
            foreach (int t in first.Def.Addons) Improve(defs[t], Missing(defs[t]) is { Length: > 0 } m ? m : Sim.CanAddOn(first, defs[t]) ? "" : "Needs 2x2 cells of free ground on its right side");
        if (first.TrainQueue.Count > 0) Cancel(CommandType.CancelTrain, "Removes the last one from the queue for a full refund");
        Abilities(cards, mine, false, 0);
        if (Sim.CanDig(first)) cards.Add(new Card("Dig the exit", Key.D, () => SetMode(InputMode.Place, first.Def, CommandType.Dig), "hud/dig", 0, Tip: $"Free, anywhere on Gloom\nTime: {Seconds(first.Def.BuildTicks)}"));
        if (first.Def.Lifts >= 0 && first.TrainQueue.Count == 0)
            cards.Add(new Card("Lift off", Key.L, () => Order(CommandType.Lift, [.. mine.Where(Sim.CanLift).Select(e => e.Id)]), "hud/lift", 8, Sim.CanLift(first), (first.Shift > 0 ? "Still landing\n" : Sim.CanLift(first) ? "" : "Add-on under construction\n") + "Four Chattini come and airlift the building. It cannot work in the air, and its add-on stays behind"));
        if (first.Def.Cargo > 0) cards.Add(new Card("Unload all", Key.D, () => Order(CommandType.Unload, [first.Id]), "hud/unload", 0, Sim.CargoUsed(first) > 0, "Empty: select Otomos, then right click the building to send them in"));

        void Trains(int slot)
        {
            foreach (int t in first.Def.Trains)
            {
                EntityDef d = defs[t];
                string supply = d.SupplyHalves * d.Count % 2 == 0 ? $"{d.SupplyHalves * d.Count / 2}" : $"{d.SupplyHalves * d.Count / 2}.5";
                string gives = d.ProvidesHalves > 0 ? $"Provides {d.ProvidesHalves / 2} supply" : $"Supply: {supply}";
                cards.Add(Show(d, slot++, () => { if (Afford(d)) Train(d); }, Missing(d, first), $"{d.Tip}\n{gives}   Time: {Seconds(d.BuildTicks)}"));
            }
        }

        void Improve(EntityDef d, string missing) => cards.Add(Show(d, below++, () =>
        {
            if (first.TrainQueue.Count > 0 && !first.Def.Larvae) main.Hud.Refuse("This building is busy: wait, or cancel its current work");
            else if (Afford(d)) Order(d, [first]);
        }, missing, $"Time: {Seconds(d.BuildTicks)}\n{Purpose(d)}"));

        void Researches(int slot)
        {
            Player p = Sim.Players[main.Human];
            foreach (int id in first.Def.Researches)
            {
                UpgradeDef u = main.Data.Upgrades[id];
                int level = p.Levels[id], place = slot++;
                if (level >= u.Levels) continue;
                int needs = Sim.ResearchNeeds(main.Human, u);
                string missing = first.Unpowered ? Idle(first.Def) : p.Researching[id] ? "Already being researched in another building" : needs >= 0 ? $"Requires {defs[needs].Name}" : "";
                (string icon, string badge) = IconOf(u);
                cards.Add(new Card(u.Levels > 1 ? $"{u.Name} {level + 1}" : u.Name, Key.None, () =>
                {
                    if (!Afford(u.CostAt(level), u.GasAt(level))) return;
                    main.Send(new Command { Player = main.Human, Type = CommandType.Research, Units = [first.Id], Def = id });
                }, icon, place, missing == "", (missing == "" ? "" : missing + "\n") + $"{u.Tip}\nTime: {Seconds(u.TicksAt(level))}", badge, u.CostAt(level), u.GasAt(level)));
            }
        }
    }

    public static string Seconds(int ticks) => $"{ticks / GameSim.TicksPerSecond} s";

    /// <summary>The picture of an ability it teaches, or else a unit it changes with a mark for what gets better.</summary>
    public (string Icon, string Badge) IconOf(UpgradeDef u)
    {
        EntityDef[] defs = main.Data.Entities;
        if (main.Data.Abilities.FirstOrDefault(a => a.Needs == u.Index) is { } taught) return (IconOf(taught), "");
        if (u.Shields) return ("hud/halo", "");
        if (u.Hangar > 0) return (Console.PictureOf(defs[defs[u.Units[0]].Launches], "small"), "cargo");
        bool Arms(EntityDef d) => d.Weapon?.Upgrade == u.Index || d.AirWeapon?.Upgrade == u.Index;
        EntityDef example = u.Units.Length > 0 ? defs[u.Units[0]] : defs.FirstOrDefault(d => d.NeedsUpgrade == u.Index || d.CargoNeeds == u.Index) ?? defs.FirstOrDefault(Arms) ?? defs.FirstOrDefault(d => d.ArmorUpgrade == u.Index) ?? defs[u.Building];
        string badge = u.SpeedPercent > 100 ? "speed" : u.Sight > 0 ? "sight" : u.Energy > 0 ? "energy" : u.Range > Fix.Zero || u.AirRange > Fix.Zero ? "range" : u.CooldownTicks > 0 || defs.Any(Arms) ? "attack"
            : u.Armor > Fix.Zero || defs.Any(d => d.ArmorUpgrade == u.Index) ? "armor" : defs.Any(d => d.CargoNeeds == u.Index) ? "cargo" : "";
        return (Console.PictureOf(example, "small"), badge);
    }

    private static string IconOf(AbilityDef a) => "hud/" + a.Id switch { "burrow_spike" => "burrow", "cloak_ghost" or "cloak_wraith" => "cloak", _ => a.Id };

    /// <summary>One card per ability. Units that share a trick (such as cloaking) also share the card. What most of the group can do comes first.</summary>
    private void Abilities(List<Card> cards, List<Entity> mine, bool workers, int slot = -1)
    {
        foreach (IGrouping<string, AbilityDef> same in mine.SelectMany(e => e.Def.Abilities).GroupBy(i => i).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Select(g => main.Data.Abilities[g.Key]).GroupBy(a => a.Name).ToArray())
        {
            AbilityDef[] all = [.. same];
            AbilityDef a = all[0];
            Entity[] who = [.. mine.Where(e => all.Any(x => e.Def.Abilities.Contains(x.Index)))];
            Key key = Enum.Parse<Key>(a.Key);
            int place = workers && a.Kind == AbilityKind.Repair ? 3 : workers && a.Kind == AbilityKind.Burrow ? 8 : slot;
            int energy = (int)(a.Energy.Raw >> 16);
            if (!who.Any(e => all.Any(x => Sim.Knows(e, x))))
            {
                cards.Add(new Card(a.Name, key, () => { }, IconOf(a), place, false, $"{Unresearched(a.Needs)}\n{a.Tip}", Energy: energy));
                continue;
            }
            bool On(Entity e) => a.Kind == AbilityKind.Cloak ? e.Cloaked : a.Kind == AbilityKind.Burrow && e.Burrowed;
            if (who.All(On))
            {
                bool cloak = a.Kind == AbilityKind.Cloak;
                cards.Add(new Card(cloak ? "Decloak" : "Unburrow", key, () => { foreach (AbilityDef x in all) Send(x, who, off: true); }, cloak ? "hud/decloak" : "hud/unburrow", place, Tip: cloak ? "Become visible and stop using energy" : "Come out of the ground"));
                continue;
            }
            bool merge = a.Kind == AbilityKind.Merge;
            bool ready = who.Count(e => all.Any(x => Sim.Ready(e, x))) >= (merge ? 2 : 1);
            string why = ready ? "" : a.Kind switch
            {
                AbilityKind.Nuke when Sim.LoadedSilo(main.Human) == null => "No Final Verdict is armed. Arm one in a Verdict Silo\n",
                AbilityKind.Mine => "No mines left\n",
                AbilityKind.Stim => "Not enough health\n",
                AbilityKind.Merge => "Select at least two of them\n",
                _ when who.All(e => e.Unpowered) => Idle(who[0].Def) + "\n",
                _ when a.Energy > Fix.Zero && who.All(e => e.Energy < a.Energy) => "Not enough energy\n",
                _ => "Not available right now\n",
            };
            string left = ready && a.Kind == AbilityKind.Mine ? $"\nMines left: {who.Sum(e => e.Mines)}" : "";
            cards.Add(new Card(a.Name, key, () =>
            {
                if (a.Target == AbilityTarget.None) { foreach (AbilityDef x in all) Send(x, who.Where(e => !On(e))); return; }
                SetMode(InputMode.Cast);
                _casting = all;

            }, IconOf(a), place, ready, why + a.Tip + left, Energy: energy));
        }
    }

    private void Order(EntityDef into, IEnumerable<Entity> who) =>
        main.Send(new Command { Player = main.Human, Type = CommandType.Upgrade, Units = [.. who.Select(e => e.Id)], Def = into.Index });

    private void Train(EntityDef d)
    {
        List<Entity> able = [.. Selected().Where(e => Mine(e) && Sim.CanTrain(e, d) && (e.MorphTo == 0 || e.Def.Larvae))];
        if (able.Count == 0) return;
        Entity b = able[0].Def.Larvae ? able.MaxBy(e => e.Larvae)! : able[0].Def.Launches >= 0 ? able.MinBy(e => Sim.Stock(e) + e.TrainQueue.Count)! : able.MinBy(e => e.TrainQueue.Count)!;
        if (b.Def.Larvae && b.Larvae == 0) { main.Hud.Refuse("No hatchlings available"); return; }
        if (b.TrainQueue.Count >= (b.Def.Larvae ? GameSim.MaxEggs : GameSim.MaxQueue)) { main.Hud.Refuse("Queue is full"); return; }
        Player p = Sim.Players[main.Human];
        if (d.SupplyHalves > 0 && p.SupplyUsed + d.SupplyHalves * d.Count > p.SupplyCap)
        {
            EntityDef supply = main.Data.Entities[Sim.FactionOf(main.Human).Supply];
            main.Hud.Refuse(p.SupplyCap >= Sim.MaxSupplyHalves ? $"Supply limit of {Sim.MaxSupplyHalves / 2} reached" : $"Not enough supply: {(supply.Kind == EntityKind.Unit ? "hatch" : "build")} another {supply.Name}");
        }
        main.Send(new Command { Player = main.Human, Type = CommandType.Train, Units = [b.Id], Def = d.Index });
    }

    // ---- Keyboard ----

    public override void _UnhandledKeyInput(InputEvent ev)
    {
        if (ev is not InputEventKey { Pressed: true, Echo: false } k) return;
        Key key = k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode;
        bool menu = main.Paused || main.Online && main.Hud.OverlayShown;   // with others the battle goes on behind it
        bool still = main.Hold.Kind == Game.Net.HoldKind.Paused;   // Esc leads to GO ON then, whatever is selected
        if (key == Key.F10 || (menu || still) && key == Key.Escape) { main.Hud.TogglePause(); return; }
        if (menu) return;
        if (main.Online && key is Key.Enter or Key.KpEnter) { main.Hud.StartTalking(); return; }
        if (key == Key.F5) { main.Hud.QuickSave(); return; }
        if (key == Key.F1) { main.Hud.TogglePets(); return; }
        if (key == Key.F2) { if (Array.FindIndex(main.Data.Pets.Kinds, p => Sim.HasCall(main.Human, p.Index)) is >= 0 and var kind) StartCall(kind); return; }
        if (main.Replay != null && key == Key.Space) { main.HoldReplay(); return; }
        if (key is >= Key.Key0 and <= Key.Key9) { Group((int)(key - Key.Key0), k.CtrlPressed, k.ShiftPressed); return; }
        if (key == Key.Space) { if (main.Hud.NextAlarm() is { } alarm) main.World.Focus(main.World.At(alarm)); else GoHome(); return; }
        if (key == Key.Backspace) { GoHome(); return; }
        Prune();
        if (Cards().Find(c => c.Key == key) is { } shown) { Use(shown); return; }
        // Another order can be given right away while one is still waiting for its target.
        if (Mode is not (InputMode.Normal or InputMode.BuildMenu or InputMode.Larvae) && key != Key.Escape && Orders().Find(c => c.Key == key) is { } other) { Use(other); return; }
        if (key == Key.Escape) { if (Mode != InputMode.Normal) SetMode(InputMode.Normal); else main.Hud.TogglePause(); }
    }

    /// <summary>Who is in the group with this number, some of them perhaps dead by now.</summary>
    public IReadOnlyList<int> GroupOf(int n) => _groups[n];

    /// <summary>The living ones of a group that still belong to the player.</summary>
    public Entity[] Crew(int n) => _groups[n].Count == 0 ? [] : [.. _groups[n].Select(id => Sim.Get(id)).OfType<Entity>().Where(Mine)];

    /// <summary>Who stands for a group in a picture: the kind that takes the most supply in it, or of which there are the most when none takes any.</summary>
    public static EntityDef Face(IEnumerable<Entity> crew) => crew.GroupBy(e => e.Def).OrderByDescending(g => g.Count() * g.Key.SupplyHalves).ThenByDescending(g => g.Count()).ThenBy(g => g.Key.Index).First().Key;

    /// <summary>A group that has just been made or changed. For a moment, so that the player sees where it went.</summary>
    public bool Fresh(int n) => _grouped[n] != 0 && Time.GetTicksMsec() - _grouped[n] < 700;

    /// <summary>The same as its number on the keyboard, with Shift too.</summary>
    public void Call(int n) => Group(n, false, Input.IsKeyPressed(Key.Shift), Way.Picture);

    private void Group(int n, bool assign, bool add, Way way = Way.Number)
    {
        if (assign || add)
        {
            int[] own = [.. Selected().Where(Mine).Select(e => e.Id)];
            if (own.Length == 0 && Selection.Count > 0) return;   // an enemy or a resource is only looked at
            if (assign) _groups[n].Clear();
            _groups[n].AddRange(own.Except(_groups[n]).ToArray());
            _grouped[n] = Time.GetTicksMsec();
            return;
        }
        _groups[n].RemoveAll(id => Sim.Get(id) is not { } e || !Mine(e));
        if (_groups[n].Count == 0) return;
        Used[(int)way]++;
        SetMode(InputMode.Normal);
        Selection.Clear();
        Selection.AddRange(_groups[n]);
        Hello();
        if (_lastGroup == n && Time.GetTicksMsec() - _lastGroupTime < 400) main.World.Focus(main.World.At(Sim.Get(_groups[n][0])!.Pos));
        _lastGroup = n;
        _lastGroupTime = Time.GetTicksMsec();
    }

    /// <summary>For saved games: what is selected, and the groups.</summary>
    public void Remember(System.IO.BinaryWriter w)
    {
        foreach (List<int> l in (List<int>[])[Selection, .. _groups]) { w.Write(l.Count); foreach (int id in l) w.Write(id); }
    }

    public void Recall(System.IO.BinaryReader r)
    {
        foreach (List<int> l in (List<int>[])[Selection, .. _groups]) { l.Clear(); for (int n = r.ReadInt32(); n > 0; n--) l.Add(r.ReadInt32()); }
    }

    public void GoHome()
    {
        Looked[(int)Look.Home]++;
        Entity? hq = Sim.Entities.FirstOrDefault(e => e.Alive && e.Owner == main.Human && (e.Def.IsHq || e.Aloft && main.Data.Entities[e.Def.Lands].IsHq));
        if (hq != null) main.World.Focus(main.World.At(hq.Pos));
    }

    // ---- Per frame ----

    public override void _Process(double delta)
    {
        Prune();
        if (Mode != InputMode.Normal && (Mode == InputMode.CallPet ? !Sim.HasCall(main.Human, _calling) : Mode is InputMode.Cast or InputMode.Rally or InputMode.Larvae || Mode == InputMode.Place && _there == CommandType.Dig ? !Selected().Any(Mine) : MyUnits().Length == 0)) SetMode(InputMode.Normal);
        Vector2 mouse = Pointer ?? GetViewport().GetMousePosition(), pan = Vector2.Zero;
        if (main.Hud is not { Typing: true })
        {
            if (Input.IsPhysicalKeyPressed(Key.Left)) pan.X--;
            if (Input.IsPhysicalKeyPressed(Key.Right)) pan.X++;
            if (Input.IsPhysicalKeyPressed(Key.Up)) pan.Y--;
            if (Input.IsPhysicalKeyPressed(Key.Down)) pan.Y++;
        }
        bool keys = pan != Vector2.Zero;
        if (EdgeScroll && Settings.EdgeScroll && GetWindow().HasFocus() && !_dragging && !_middle && new Rect2(Vector2.Zero, Size).HasPoint(mouse))
        {
            if (mouse.X < 6) pan.X--;
            if (mouse.X > Size.X - 6) pan.X++;
            if (mouse.Y < 6) pan.Y--;
            if (mouse.Y > Size.Y - 6) pan.Y++;
        }
        if (pan != Vector2.Zero)
        {
            pan *= main.World.Camera.Size * 1.1f * Settings.ScrollSpeed / 100 * (float)delta;
            main.World.Pan(pan);
            Looked[(int)(keys ? Look.Keys : Look.Edge)] += pan.Length();
        }
        if (Mode == InputMode.Place)
        {
            (int x, int y) = Site(main.World.GroundAt(mouse));
            main.World.ShowGhost(_placing, x, y, Sim.CanPlace(_placing!, main.Human, x, y));
        }
        MouseDefaultCursorShape = Cursors.ShapeOf(Pointing);
    }

    public void DrawMarkers(Batch markers, float dt)
    {
        // The way of a patrol while its second point is being chosen
        if (_patrolFrom is { } from)
        {
            main.World.Spread(from, 1.4f, PatrolBlue, 1);
            if (Pointer != null || GetViewport().GuiGetHoveredControl() == this)
            {
                Vector3 to = main.World.GroundAt(Pointer ?? GetLocalMousePosition());
                float way = new Vector2(to.X - from.X, to.Z - from.Z).Length();
                for (float k = 1.4f; k < way - 1; k += 1.4f) main.World.Spread(from.Lerp(to, k / way), 0.35f, PatrolBlue with { A = 0.85f });
                main.World.Spread(to, 1.4f, PatrolBlue with { A = way < 2 ? 0.3f : 0.9f }, 1);
            }
        }
        if (CastingOnGround && _casting[0].Radius > Fix.Zero && new Rect2(Vector2.Zero, Size).HasPoint(GetLocalMousePosition()))
        {
            float r = _casting[0].Radius.Raw / 65536f * 2.2f;
            Vector3 at = main.World.GroundAt(GetLocalMousePosition());
            main.World.Spread(at, r, new Color(0.75f, 0.55f, 1, 0.22f));
            main.World.Spread(at, r, new Color(0.85f, 0.7f, 1), 1);
        }
        if (Mode == InputMode.CallPet && new Rect2(Vector2.Zero, Size).HasPoint(Pointer ?? GetLocalMousePosition()))
        {
            Vector3 at = main.World.GroundAt(Pointer ?? GetLocalMousePosition());
            Color c = CallTrouble(ToSim(at)) == "" ? new Color(0.75f, 0.45f, 1) : new Color(1, 0.25f, 0.15f);
            float r = main.Data.Pets.Kinds[_calling].Effect.CallRadius.Raw / 65536f * 2.2f;
            main.World.Spread(at, r, c with { A = 0.2f });
            main.World.Spread(at, r, c, 1);
        }
        // What is ready gets a wave on the ground too
        foreach (Hud.News n in main.Hud?.Ready ?? [])
        {
            float t = (Sim.Tick + main.Alpha - n.Tick) / (0.9f * GameSim.TicksPerSecond), wide = 1 + t * (1.5f + n.Weight * 6);
            if (t is >= 0 and <= 1) main.World.Spread(main.World.At(n.At), wide, n.Color with { A = (1 - t) * 0.9f }, 1);
        }
        // Alarms are marked on the ground as well as on the minimap.
        foreach (Hud.Alarm a in main.Hud?.Alarms ?? [])
        {
            float t = (Sim.Tick + main.Alpha - a.Pinged) / Hud.PingTicks;
            if (t is < 0 or > 1) continue;
            float wave = t * 4 % 1, wide = 1.5f + wave * 5;
            main.World.Spread(main.World.At(a.At), wide, a.Color with { A = (1 - wave) * 0.9f }, 1);
        }
        _markTime -= dt;
        if (_ping <= 0) return;
        _ping -= dt * 2.5f;
        float s = 0.6f + Mathf.Max(0, _ping) * 1.4f;
        markers.Add(_pingAt + Vector3.Up * 0.06f, new Vector3(s, 0, 0), new Vector3(0, 0, -s), _pingColor, 1);
    }

    public override void _Draw()
    {
        if (!_dragging) return;
        Rect2 r = new Rect2(_dragStart, GetLocalMousePosition() - _dragStart).Abs();
        DrawRect(r, new Color(0.4f, 1, 0.5f, 0.12f));
        DrawRect(r, new Color(0.4f, 1, 0.5f), false, 1.5f);
    }
}
