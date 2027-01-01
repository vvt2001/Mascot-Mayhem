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
    private const double Reading = 12;
    /// <summary>Without any progress the hint comes by itself. Failed: how long the player reads that it did not work. Waiting: a trial whose player does nothing begins after that.</summary>
    private const int Patience = 45 * GameSim.TicksPerSecond, FailedFor = 4 * GameSim.TicksPerSecond, Waiting = 60 * GameSim.TicksPerSecond;
    /// <summary>Buildings, training and research are so many times as fast as in a match.</summary>
    private const int Haste = 3;

    private Stage _stage = null!;
    private bool _entering, _hinted, _won, _moved;
    private int _failed, _quiet, _held, _seen, _foes;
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
        _panel.Position = new Vector2(Size.X - _panel.Size.X - 3, Top);
        _panel.Visible = !main.Hud.PetListShown;
    }

    // ---- In step with the match ----

    private static readonly string[] SmallOnes = ["squeaks", "geow", "pero", "popo"], BigOnes = ["bloop", "kotori", "takodachi"];

    /// <summary>Before every tick: what the enemy does.</summary>
    private void Direct(List<Command> orders)
    {
        Sim.SmallKinds.Clear();   // or pets would come by themselves
        Sim.GiantKinds.Clear();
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
            // To the middle of what the text leaves free
            float free = main.Course == PetCourse ? _panel.Position.X / 2 : (_panel.GetRect().End.X + Size.X) / 2;
            Vector3 aside = main.World.GroundAt(GetGlobalTransformWithCanvas() * new Vector2(Size.X / 2, 100)) - main.World.GroundAt(GetGlobalTransformWithCanvas() * new Vector2(free, 100));
            main.World.Focus(main.World.At(Stage.At(trial.Look.X, trial.Look.Y)) + new Vector3(aside.X, 0, aside.Z));
        }
        _foes = _stage.Units(Stage.Foe);
        _seen = -1;
        main.KeepStep(_step + 1, [.. _stage.Lent]);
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
        foreach (Entity e in Mine(e => e.IsBuilding || e.MorphTo != 0))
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
            () => _moved || _failed > 0 ? null : Over(_stage.Left(Stage.Foe).Where(main.World.Visible_).FirstOrDefault()),
            count ?? (() => (_foes - _stage.Units(Stage.Foe), _foes)), tip, Mark: () => Stage.At(trial.Goal.X, trial.Goal.Y))
        { Trial = trial, Hint = hint, Why = why, Enter = enter };
}

