using System;
using System.Collections.Generic;
using System.Linq;
using Game.Sim;
using Godot;
using GameSim = Game.Sim.Sim;

namespace HoloRts;

/// <summary>What the lessons about the factions and about pets have that the first tutorial has not: they begin with a base that stands already, units are lent for a trial, and a trial that is lost begins again.
/// Everything here runs in step with the match and not with the picture, so that it also holds when the match is fast.</summary>
public partial class Tutorial
{
    public const int PetCourse = 4;
    /// <summary>The lessons in the order of the menu: the name for saved games, the player's faction and the enemy's.</summary>
    public static readonly (string Name, int Mine, int Theirs)[] Sides =
        [("Tutorial", 1, 0), ("Tutorial: Advent", 0, 1), ("Tutorial: Justice", 1, 0), ("Tutorial: Promise", 2, 0), ("Tutorial: Creatures", 1, 0)];

    public static bool IsFinished(int course) => (Settings.Get("tutorial", "done", 0) & 1 << course) != 0;
    public static void Finished(int course) { if (!IsFinished(course)) Settings.Set("tutorial", "done", Settings.Get("tutorial", "done", 0) | 1 << course); }

    /// <summary>How long the reason why it worked can be read, in seconds. NEXT is faster.</summary>
    private const double Reading = 4;
    /// <summary>Without any progress the hint comes by itself. Failed: how long the player reads that it did not work. Waiting: a trial whose player does nothing begins after that.</summary>
    private const int Patience = 45 * GameSim.TicksPerSecond, FailedFor = 4 * GameSim.TicksPerSecond, Waiting = 60 * GameSim.TicksPerSecond;
    /// <summary>Buildings, training and research are so many times as fast as in a match.</summary>
    private const int Haste = 3;

    private Stage _stage = null!;
    private bool _entering, _hinted, _won, _moved, _follow;
    /// <summary>How long the effect of the last ability of a practice stays in view, and since when.</summary>
    private const int Seen = 3 * GameSim.TicksPerSecond;
    private int _shownFrom;
    private int _failed, _quiet, _held, _seen, _foes;
    /// <summary>The abilities that the player has used in this task, by id.</summary>
    private readonly HashSet<string> _casts = [];
    private readonly Dictionary<int, (int Build, int Train, int Research, int Morph)> _was = [];

    /// <summary>For the self-test: the situation on the map, whether it was lost a moment ago, and whether the hint is shown.</summary>
    public Stage Stage => _stage;
    public Trial? Trial => _steps[_step].Trial;
    public bool Lost => _failed > 0;
    public bool Hinted => _hinted;
    public bool Settled => !_entering;
    public bool Won => _won;
    /// <summary>The first thing that is still to do, for the self-test.</summary>
    public (string Keys, string Does)? Todo => Array.Find(_now, r => r.Done == false) is { } r ? (r.Keys, r.Does) : null;

    private Step[] Lesson(int course)
    {
        _stage = new Stage(Sim);
        return course switch { 1 => Advent(), 2 => Justice(), 3 => Promise(), _ => Pets() };
    }

    /// <summary>A lesson that was saved begins its task again, and takes away what was lent for it before.</summary>
    private void Return()
    {
        _stage.Lent.AddRange(main.LessonLent);
        Begin(Math.Clamp(main.LessonStep - 1, 0, _steps.Length - 1));
    }

    private void Anew()
    {
        _entering = main.Course > 0;
        _hinted = _won = _moved = false;
        _failed = _quiet = _held = 0;
        if (main.Course > 0) Count();
    }

    private void Finish()
    {
        Finished(main.Course);
        main.ShowMenu("lessons");
    }

    /// <summary>The corner with the pets is on the left, so this lesson writes on the right, and makes room for the list of all pets.</summary>
    private void Place()
    {
        if (main.Course != PetCourse) return;
        // Setting the position also fixes the size, so the panel first has to be as small as its text again.
        // It moves out of sight instead of being hidden, because hidden text loses its width and comes back far too tall.
        _panel.Size = Vector2.Zero;
        _panel.Position = new Vector2(main.Hud.PetListShown ? Size.X + 20 : Size.X - _panel.Size.X - 3, Top);
    }

    // ---- In step with the match ----

    private static readonly string[] SmallOnes = ["squeaks", "geow", "pero", "popo"], BigOnes = ["bloop", "kotori", "takodachi"];

    /// <summary>Before every tick: what the enemy does.</summary>
    private void Direct(List<Command> orders)
    {
        Sim.SmallKinds.Clear();   // or pets would come by themselves
        Sim.GiantKinds.Clear();
        if (!_entering) _steps[_step].Always?.Invoke();
        if (!_entering && _failed == 0 && (_won || !_moved)) _steps[_step].Trial?.Calm?.Invoke(_stage);
        if (Sim.Winner != -1 || _entering || _won || _failed > 0 || _steps[_step].Trial is not { } trial) return;
        if (!_moved)
        {
            // Nothing happens while the player is still reading
            _moved = orders.Any(c => c.Player == main.Human && c.Units.Length > 0) || ++_held > Waiting;
            if (!_moved) _stage.Began = Sim.Tick;
        }
        trial.Drive?.Invoke(_stage, orders);
    }

    /// <summary>After every tick, and before anybody gets to see it.</summary>
    public void After()
    {
        if (main.Course == 0 || Sim.Winner != -1) return;
        if (main.Course == PetCourse)
        {
            Sim.SmallKinds.AddRange(SmallOnes.Select(p => Trial.Kind(_stage, p)));
            Sim.GiantKinds.AddRange(BigOnes.Select(p => Trial.Kind(_stage, p)));
        }
        if (main.LessonStep == 0) Prepare();
        foreach (SimEvent e in Sim.Events) if (e.Type == SimEventType.Cast && e.Owner == main.Human) _casts.Add(main.Data.Abilities[e.What].Id);
        Hasten();
        if (_entering) { Enter(); return; }
        Step now = _steps[_step];
        if (now.Trial is { } trial)
        {
            if (_failed > 0) { if (--_failed == 0) { _entering = true; _moved = false; _held = 0; } return; }
            if (_won) return;
            trial.Watch?.Invoke(_stage);
            if (trial.Won(_stage)) { _won = true; return; }
            if (trial.Lost(_stage))
            {
                _failed = FailedFor;
                _hinted = true;
                Sound.Play("error");
                return;
            }
            int seen = _stage.Left(Stage.Foe).Count() * 100 + _stage.Part;
            if (seen != _seen) { _seen = seen; _quiet = 0; }
        }
        if (now.Hint != "" && (_moved || now.Trial == null) && ++_quiet > Patience) _hinted = true;
    }

    private void Enter()
    {
        _entering = false;
        Step now = _steps[_step];
        _casts.Clear();
        _shownFrom = Sim.Tick;
        if (_given != null) { _given(); _given = null; Count(); }
        bool follow = _follow;
        _follow = false;   // whoever loses, or comes back later, begins with a fresh map
        if (follow)
        {
            (_stage.Part, _stage.Began) = (0, Sim.Tick);
            now.Trial?.Join?.Invoke(_stage);
            _moved = now.Trial is { Rush: true };
            // The view stays as well, unless most of the squad is out of sight
            Entity[] squad = [.. _stage.Left(Stage.Me).Where(e => e.IsUnit)];
            if (now.Trial is { } next && squad.Count(e => !main.World.OnScreen(e.Pos) || _panel.GetRect().HasPoint(Local(main.World.ToScreen(main.World.At(e.Pos))))) * 4 > squad.Length)
                Show(Stage.At((squad.Average(e => e.Pos.X.Raw / 65536.0) + next.Goal.X) / 2, (squad.Average(e => e.Pos.Y.Raw / 65536.0) + next.Goal.Y) / 2));
            Settle();
            return;
        }
        int before = Sim.Events.Count;
        _stage.Clear();
        // Only those who are lent take part, unless the trial is about bringing more
        if (now.Trial is { Alone: true })
            foreach (Entity e in Mine(e => e.IsUnit && !e.Def.IsWorker && e.Def.ProvidesHalves == 0).ToArray()) if (e.Alive) Sim.Remove(e);
        Sim.Events.RemoveRange(before, Sim.Events.Count - before);   // nobody has fallen
        Player p = Me();
        p.Minerals = Math.Max(p.Minerals, 2000);
        p.Gas = Math.Max(p.Gas, 2000);
        now.Enter?.Invoke();
        if (now.Trial is { } trial)
        {
            trial.Set(_stage);
            FixVec2 look = trial.Uses != "" && Mine(e => e.Def.Id == trial.About[0]).FirstOrDefault() is { } first ? first.Pos : Stage.At(trial.Look.X, trial.Look.Y);
            Show(look);
        }
        Settle();
    }

    private void Settle()
    {
        _foes = _stage.Units(Stage.Foe);
        _seen = -1;
        main.KeepStep(_step + 1, [.. _stage.Lent]);
    }

    /// <summary>Moves the view, so that this is in the middle of what the text leaves free.</summary>
    private void Show(FixVec2 look)
    {
        float free = main.Course == PetCourse ? _panel.Position.X / 2 : (_panel.GetRect().End.X + Size.X) / 2;
        Vector3 aside = main.World.GroundAt(GetGlobalTransformWithCanvas() * new Vector2(Size.X / 2, 100)) - main.World.GroundAt(GetGlobalTransformWithCanvas() * new Vector2(free, 100));
        main.World.Focus(main.World.At(look) + new Vector3(aside.X, 0, aside.Z));
    }

    /// <summary>The base that stands at the beginning, and the same for everybody who comes back to this lesson.</summary>
    private void Prepare()
    {
        (string Id, int X, int Y)[] base_ = main.Course switch
        {
            1 => [("adv_pool", 26, 103)],
            2 => [("jus_barracks", 25, 105), ("jus_factory", 32, 105), ("jus_academy", 25, 111), ("jus_supply", 20, 110), ("jus_supply", 17, 110), ("jus_supply", 14, 110), ("jus_supply", 11, 110)],
            3 => [("pro_pylon", 25, 104), ("pro_pylon", 33, 106), ("pro_gate", 28, 103), ("pro_forge", 28, 108), ("pro_core", 33, 109), ("pro_pylon", 17, 110), ("pro_pylon", 13, 110)],
            _ => [("jus_barracks", 25, 105)],
        };
        foreach ((string id, int x, int y) in base_) _stage.Raise(id, main.Human, x, y, false);
        FactionDef f = Side;
        foreach (Entity w in _stage.Give(main.Data.Entities[f.Worker].Id, main.Human, 17, 97, 6)) { _stage.Harvest([w]); }
        if (main.Data.Entities[f.Supply].Kind == EntityKind.Unit) _stage.Give(main.Data.Entities[f.Supply].Id, main.Human, 9, 98, 4);   // in nobody's way
        _stage.Lent.Clear();   // all of this stays
    }

    /// <summary>What the player has under way goes on for two more ticks with every tick that it goes on.</summary>
    private void Hasten()
    {
        foreach (Entity e in Mine(e => e.IsBuilding || e.MorphTo != 0 || e.Def.Id == "sanallite_big"))
        {
            _was.TryGetValue(e.Id, out var was);
            int more = Haste - 1;
            if (!e.Complete)
            {
                int all = e.Def.BuildTicks, add = Math.Min(more, all - 1 - e.Progress);
                if (e.Progress > was.Build && add > 0)
                {
                    Fix n = Fix.FromInt(add), ten = Fix.FromInt(10), ticks = Fix.FromInt(all);
                    e.Progress += add;
                    e.Hp += (e.Def.MaxHp - e.Def.MaxHp / ten) / ticks * n;
                    e.Shield = Fix.Min(e.Def.MaxShield, e.Shield + (e.Def.MaxShield - e.Def.MaxShield / ten) / ticks * n);
                }
            }
            else
            {
                if (e.TrainStarted && e.TrainProgress > was.Train) e.TrainProgress = Math.Max(e.TrainProgress, Math.Min(e.TrainProgress + more, main.Data.Entities[e.TrainQueue[0]].BuildTicks - 1));
                if (e.Def.Larvae)
                {
                    for (int k = 0; k < e.Eggs.Count; k++) e.Eggs[k] = Math.Max(e.Eggs[k], Math.Min(e.Eggs[k] + more, main.Data.Entities[e.TrainQueue[k]].BuildTicks - 1));
                    if (e.Larvae < GameSim.MaxLarvae) e.LarvaTimer = Math.Min(e.LarvaTimer + more, GameSim.LarvaTicks - 1);
                }
                if (e.Research > 0 && e.ResearchProgress > was.Research) e.ResearchProgress += more;
                if (e.MorphTo != 0 && e.MorphProgress > was.Morph) e.MorphProgress = Math.Max(e.MorphProgress, Math.Min(e.MorphProgress + more, main.Data.Entities[e.MorphTo].BuildTicks - 1));
            }
            _was[e.Id] = (e.Progress, e.TrainStarted ? e.TrainProgress : 0, e.Research > 0 ? e.ResearchProgress : 0, e.MorphTo != 0 ? e.MorphProgress : 0);
        }
    }

    // ---- Words and rows that the lessons share ----

    private static string Loud(string text) => $"[color=#{Orange.ToHtml(false)}]{text}[/color]";
    private int Have(string id) => Mine(e => e.Def.Id == id && e.Complete).Count();
    private static Row Note(string keys, string does) => new(keys, does, null);
    private string KeyOf(string ability) => _stage.Ability(ability).Key;
    /// <summary>The seconds until something of a trial happens. The clock only runs once the player has done something.</summary>
    private string In(int second) => _won || _failed > 0 ? "" : Math.Max(0, second - _stage.Time / GameSim.TicksPerSecond) is > 0 and var left ? $" They come in {left} s." : " They are on the way!";

    /// <summary>A page to read. NEXT goes on.</summary>
    private static Step Page(string title, string text, Func<Row[]> rows, string tip = "") => new(title, () => text, rows, () => false, Tip: tip);

    /// <summary>A situation to win in any way. Keys: what the player may need for it.</summary>
    private Step Try(string title, Func<string> text, Trial trial, Func<Row[]> keys, string goal, string hint, string why, Func<(int, int)>? count = null, string tip = "", Action? enter = null) =>
        new(title, text, () => [.. keys(), new Row("", goal, _won)], () => _won,
            () => _moved || _failed > 0 ? null : trial.Into != "" ? Over(_stage.Left(Stage.Me, trial.Into).FirstOrDefault()) : Over(_stage.Left(Stage.Foe).Where(main.World.Visible_).FirstOrDefault()),
            count ?? (() => (_foes - _stage.Units(Stage.Foe), _foes)), tip, Mark: () => trial.Place?.Invoke(_stage) ?? Stage.At(trial.Goal.X, trial.Goal.Y))
        { Trial = trial, Follows = trial.Join != null, Hint = hint, Why = why, Enter = enter, Crowd = () => _won || _failed > 0 || _entering ? [] : Meet(trial), First = () => _won || _failed > 0 ? null : ToUse(trial) };

    private bool HasUsed(Trial trial) => _casts.Contains(trial.Uses);

    /// <summary>Over somebody in sight, and otherwise the place on the small map.</summary>
    private Vector2? Near(Entity e) => main.World.OnScreen(e.Pos) ? Over(e) : OnMap(e.Pos);

    /// <summary>On the ground if the place is in sight, and otherwise on the small map.</summary>
    private Vector2? Spot(FixVec2 at) => main.World.OnScreen(at) && Local(main.World.ToScreen(main.World.At(at))) is var p && Clear(p) ? p : OnMap(at);

    /// <summary>One ability to try out: who uses it on whom. Without an aim it works on the one who uses it.</summary>
    private sealed record Drill(string Ability, string By, string On, Row Row);

    /// <summary>Abilities to try out in peace, one after the other. The targets stand still and do not fight back, and energy comes back at once.</summary>
    private Step Practice(string title, Func<string> text, Drill[] drills, Action enter, string tip, Func<Row>? last = null)
    {
        bool Done(Drill d) => _casts.Contains(d.Ability);
        Entity? By(Drill d) => _stage.Left(Stage.Me, d.By).FirstOrDefault();
        Entity? On(Drill d) => _stage.Left(Stage.Foe, d.On).Concat(_stage.Left(Stage.Me, d.On)).FirstOrDefault();
        Row[] Rows()
        {
            var rows = new List<Row>();
            string who = "";
            foreach (Drill d in drills)
            {
                if (d.By != who) rows.Add(new("@left", $"Select the {Def(d.By).Name}", drills.Where(o => o.By == d.By).All(Done) || Chosen(e => e.Def.Id == d.By)));
                who = d.By;
                rows.Add(d.Row with { Done = Done(d) });
            }
            if (last != null) rows.Add(last() with { Done = drills.All(Done) && last().Done == true });
            return [.. rows];
        }
        // The effect of the last one has to be seen as well
        bool Over_()
        {
            if (!drills.All(Done)) { _shownFrom = Sim.Tick; return false; }
            return Sim.Tick - _shownFrom >= Seen && last?.Invoke().Done != false;
        }
        return new(title, text, Rows, Over_, () =>
        {
            if (Array.Find(drills, d => !Done(d)) is not { } now) return null;
            if (!Chosen(e => e.Def.Id == now.By)) return Over(By(now));
            return main.Control.Mode != InputMode.Cast ? Button(c => $"{c.Key}" == KeyOf(now.Ability)) : On(now) is not { } on ? null : main.World.OnScreen(on.Pos) ? Over(on) : OnMap(on.Pos);
        }, Tip: tip)
        {
            Crowd = () => Array.Find(drills, d => !Done(d)) is { } now && !Chosen(e => e.Def.Id == now.By) ? _stage.Left(Stage.Me, now.By) : [],
            Enter = () =>
            {
                enter();
                Entity[] all = [.. _stage.Left(Stage.Me).Concat(_stage.Left(Stage.Foe))];
                foreach (Entity e in all) e.Order = new Order { Type = OrderType.Hold };
                Show(all[0].Pos + (all[^1].Pos - all[0].Pos) * Fix.FromMilli(500));
            },
            Always = () =>
            {
                foreach (Entity e in _stage.Left(Stage.Me).Concat(_stage.Left(Stage.Foe)))
                {
                    e.Cooldown = 20;
                    if (e.Owner == main.Human && e.Def.Energy) e.Energy = Fix.FromInt(200);
                    if (e.Ensnare > 0) e.Ensnare = Math.Max(e.Ensnare, 100);
                }
            },
        };
    }

    /// <summary>Once the right one is selected: the button of the ability, and then the place for it.</summary>
    private Vector2? ToUse(Trial trial) => trial.Uses == "" || HasUsed(trial) || !Chosen(e => e.Def.Id == trial.About[0]) ? null
        : main.Control.Mode == InputMode.Cast ? Spot(Stage.At(trial.Goal.X, trial.Goal.Y)) : Button(c => $"{c.Key}" == KeyOf(trial.Uses));

    /// <summary>The units a trial is about, one kind after the other, until the player has selected one of that kind. Without any named, it is the whole army until somebody is selected.</summary>
    private IEnumerable<Entity> Meet(Trial trial)
    {
        if (trial.About.Length == 0) return Did("met", Chosen(e => e.IsUnit && !e.Def.IsWorker)) ? [] : _stage.Left(Stage.Me).Where(e => e.IsUnit && !e.Inside);
        foreach (string id in trial.About)
        {
            if (trial.Uses != "" && id == trial.About[0] && !HasUsed(trial)) return Mine(e => e.Def.Id == id && e.Complete);
            if (Did("met " + id, Chosen(e => e.Def.Id == id))) continue;
            Entity[] all = [.. _stage.Left(Stage.Me, id).Where(e => !e.Inside)];
            if (all.Length == 0) all = [.. Mine(e => e.Def.Id == id && e.Complete && !e.Inside)];   // it stands in the base
            if (all.Length > 0) return all;
        }
        return [];
    }
}

