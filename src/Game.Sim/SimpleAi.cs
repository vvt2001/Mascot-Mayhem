using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Sim;

public enum AiLevel { Easy, Normal, Hard, Insane }

/// <summary>
/// Prototype opponent. Plays by issuing commands like a person does.
/// It does cheat on information: it always knows where the nearest enemy building is.
/// Easy and Normal play the same game more slowly and more modestly, and Easy sends ones and twos for a long time before its first real attack.
/// Only Insane gets extra income, see Handicap.
/// </summary>
public sealed partial class SimpleAi(int player, AiLevel level = AiLevel.Hard)
{
    private int N;
    /// <summary>Where to put bases, in this order. Empty until the first look at the map.</summary>
    /// <summary>Places for bases. The first of them, up to _own, are on this side of the map.</summary>
    private int[] _sites = [];
    private int _own;
    /// <summary>Whom this wave goes against, when there is more than one enemy.</summary>
    private int _prey = -1;
    private readonly int _player = player;
    /// <summary>The order of the buildings in this match, and whether it is one made for the faction of the enemies.</summary>
    private int[] _plan = [];
    private bool _special;
    private readonly Skill _skill = level switch
    {
        AiLevel.Easy => new(40, 9, 13, 1, 1, 36, 6, 3, 15, false, 5, 4),
        AiLevel.Normal => new(20, 12, 20, 1, 2, 90, 30, 10, 7, true),
        _ => new(10, 18, 48, 9, 3, int.MaxValue, 50, 20, 0, true),   // as many as the supply of the map allows
    };

    /// <summary>Every: ticks between two looks at the game. ArmyCap: in half supply. FirstWave, WaveStep: supply of the first attack
    /// and how much each later one grows. Peace: minutes before it. Tricks: uses abilities. Raids: the minute from which single fighters come before
    /// the first attack (0: none), and then the army is never larger than the next attack. Rest: minutes between two attacks.</summary>
    private readonly record struct Skill(int Every, int WorkersPerBase, int Workers, int ExtraBases, int UpgradeLevels, int ArmyCap, int FirstWave, int WaveStep, int Peace, bool Tricks, int Raids = 0, int Rest = 0);

    /// <summary>For those who warp in or hatch: the army (in half supply) that comes before the Kirameki for tech, and how much of it may be units that cost no Kirameki (in %).</summary>
    private const int Guard = 60, Cheap = 40;
    /// <summary>Those who warp in have few and expensive units: so much more supply comes together for an attack.</summary>
    private const int Gathering = 6;

    /// <summary>A raid: two minutes after the last one, one fighter for the first two times and then two (but only one of a strong kind), for so many seconds of fighting.</summary>
    private const int RaidEvery = 2, RaidAlone = 2, RaidSeconds = 7;
    private readonly List<int> _raiders = [];
    private int _raids, _nextRaid, _raidEnd;

    /// <summary>What a player of this level gets on top of every trip of its workers, in percent.</summary>
    public static int Handicap(AiLevel level) => level == AiLevel.Insane ? 50 : 0;

    private int _wave, _lastWave;
    private bool _attacking;
    private int _attackSupply;
    private readonly List<int> _army = [], _idle = [], _workers = [], _picks = [], _refineries = [], _producers = [], _hatching = [];
    /// <summary>Units that make what they fight with, and everything that gives power.</summary>
    private readonly List<int> _makers = [];
    private readonly List<FixVec2> _power = [];
    private int _larvae;

    public void Think(Sim sim, List<Command> output)
    {
        if (sim.Tick % _skill.Every != _player * 5 % 10 || sim.Winner != -1) return;
        Player p = sim.Players[_player];
        if (p.Defeated) return;
        N = sim.Map.Size;
        if (_sites.Length == 0)
        {
            int[] own = sim.Map.Expansions(p.Start);
            _own = own.Length;
            _sites = [.. own, .. Enumerable.Range(0, sim.Map.Bases.Count).Except(own).Reverse()];
        }
        FactionDef f = sim.FactionOf(_player);
        EntityDef Def(int i) => sim.Data.Entities[i];
        if (_plan.Length == 0) ChoosePlan(sim, f);

        _army.Clear(); _idle.Clear(); _workers.Clear(); _refineries.Clear(); _producers.Clear(); _hatching.Clear(); _casters.Clear(); _makers.Clear(); _power.Clear();
        _larvae = 0;
        int minerals = p.Minerals, gas = p.Gas, gasKept = 0, armySupply = 0, workersComing = 0, coming = 0, recruits = 0;   // coming: more places to train at, recruits: supply of the fighters on their way
        Entity? hq = null, dark = null;
        Span<int> count = stackalloc int[sim.Data.Entities.Length];
        Span<int> done = stackalloc int[sim.Data.Entities.Length];
        for (int i = 0; i < sim.SlotCount; i++)
        {
            Entity e = sim.Entities[i];
            if (!e.Alive || e.Owner != _player) continue;
            count[e.MorphTo != 0 ? e.MorphTo : e.Def.Index]++;
            if (e.MorphTo != 0 && Def(e.MorphTo).Armed && e.IsUnit) recruits += Def(e.MorphTo).SupplyHalves;
            if (e.IsBuilding)
            {
                if (e.Complete) done[e.Def.Index]++;
                if (e.Def.GivesPower) _power.Add(e.Pos);
                if (e.Complete && e.Unpowered) dark ??= e;
                if (e.Complete && e.Def.IsRefinery) _refineries.Add(e.Id);
                if (e.Def.IsHq && e.Complete) hq ??= e;
                if (e.Def.IsHq && e.RallyTarget == 0 && Patch(sim, e) is { } patch) output.Add(new Command { Player = _player, Type = CommandType.Rally, Units = [e.Id], Target = patch.Id, Pos = patch.Pos });
                if (e.Complete && e.Def.Trains.Length > 0) { _producers.Add(e.Id); _larvae += e.Larvae; }
                else if (e.Def.Trains.Length > 0 && !e.Def.IsHq) coming++;
                if (e.Complete && e.Hp + e.Hp < e.Def.MaxHp && f.BuilderStays && sim.Tick % 40 < 10 && Helper(sim, e.Pos) is { } fixer)
                    output.Add(new Command { Player = _player, Type = CommandType.Cast, Def = sim.Data.Entities[f.Worker].Abilities[0], Units = [fixer.Id], Target = e.Id });
                foreach (int t in e.TrainQueue)
                {
                    if (t == f.Worker) workersComing++;
                    else if (t == f.Supply) count[t]++;
                    else if (Def(t).Armed) recruits += Def(t).SupplyHalves * Def(t).Count;
                }
                if (!e.Complete && f.BuilderStays && e.Def.AddonOf < 0 && !HasBuilder(sim, e) && Helper(sim, e.Pos) is { } h)
                    output.Add(new Command { Player = _player, Type = CommandType.Resume, Units = [h.Id], Target = e.Id });
            }
            else if (e.Def.IsWorker)
            {
                if (e.Def.Faction == p.Faction) _workers.Add(e.Id);   // others can dig, but build something else
                if (e.Order.Type == OrderType.Build && e.Order.Target == 0) { count[e.Order.Def]++; minerals -= Def(e.Order.Def).Cost; gas -= Def(e.Order.Def).Gas; }
                if (e.Order.Type == OrderType.None) output.Add(new Command { Player = _player, Type = CommandType.Gather, Units = [e.Id] });
            }
            else if (e.Def.Index == f.Supply) done[e.Def.Index]++;   // stays at home
            else if (e.Def.IsMine || e.MorphTo != 0 || e.Def.IsLaunched || e.Phantom || e.Forming || e.Def.LifeTicks > 0 && e.Def.SpeedPerTick == Fix.Zero) { }
            else if (!e.Def.Armed && (e.Def.Energy || e.Def.Detector) && e.Def.Heal == Fix.Zero) { _casters.Add(e.Id); }
            else if (e.Def.Armed || e.Def.Heal > Fix.Zero)
            {
                if (e.Charge == 0) _army.Add(e.Id);   // another order would stop the Giga Cannon
                armySupply += e.Def.SupplyHalves;
                if (e.Def.Launches >= 0) _makers.Add(e.Id);
                if (e.Order.Type == OrderType.None && e.Target == 0) _idle.Add(e.Id);
            }
        }

        // A power source on its way: wait for it before deciding where the next one has to be.
        bool powering = count[f.Supply] > done[f.Supply];
        Arm();
        if (hq != null) Economy(count, done);
        if (_workers.Count == 0 && workersComing == 0 && p.Minerals < Def(f.Worker).Cost && !_army.Exists(id => sim.Get(id)?.Def.Weapon != null) && _casters.Count == 0) LastResort();
        Army();
        Follow();
        Micro(sim, output);
        if (f.Burns) Haul(sim, output);
        if (f.Creep) Tunnel(sim, output);
        return;

        // Not even a worker can be paid for. Something unfinished may still bring the money back; if not, that was it.
        void LastResort()
        {
            bool hope = false;
            for (int i = 0; i < sim.SlotCount; i++)
            {
                Entity e = sim.Entities[i];
                if (!e.Alive || e.Owner != _player) continue;
                if (e.IsBuilding && !e.Complete && !e.Dug && e.Def.Cost > 0 && hq != null) output.Add(new Command { Player = _player, Type = CommandType.CancelBuild, Units = [e.Id] });
                else if (e.TrainQueue.Count == 0 && e.MorphTo == 0 && e.Container == 0 && !(e.IsUnit && (e.Def.IsWorker || e.Order.Type == OrderType.Cast))) continue;
                hope = true;
            }
            if (!hope) output.Add(new Command { Player = _player, Type = CommandType.Resign });
        }

        // Those that fight with what they make always have the next one or two on the way.
        void Arm()
        {
            foreach (int id in _makers)
                if (sim.Get(id) is { TrainQueue.Count: < 2 } e && minerals >= Def(e.Def.Launches).Cost && sim.CanTrain(e, Def(e.Def.Launches))) Train(e, e.Def.Launches);
        }

        // Casters and detectors stay close behind the front, or at home while there is none.
        void Follow()
        {
            if (_casters.Count == 0 || sim.Tick % 40 >= 10) return;
            (int gx, int gy) = sim.Map.Gather[p.Start];
            FixVec2 to = Sim.CellCenter(gx, gy);
            if (_attacking)
                foreach (int id in _army) if (sim.Get(id) is { Target: not 0 } front) { to = front.Pos; break; }
            _casters.RemoveAll(id => sim.Get(id) is not { Order.Type: OrderType.None or OrderType.Move } c || (c.Pos - to).LengthSquared < Fix.FromInt(36));
            if (_casters.Count > 0) output.Add(new Command { Player = _player, Type = CommandType.Move, Units = [.. _casters], Pos = to });
        }

        // Everything of this kind, including what it was upgraded into or is turning into.
        int Have(Span<int> count, int def)
        {
            int n = 0;
            for (int i = 0; i < count.Length; i++) if (count[i] > 0 && sim.CountsAs(Def(i), def)) n += count[i];
            return n;
        }

        void Economy(Span<int> count, Span<int> done)
        {
            int bases = Have(count, f.Hq), readyBases = Have(done, f.Hq), workers = _workers.Count + workersComing, workerGoal = Math.Min(_skill.Workers, _skill.WorkersPerBase * bases);
            int opener = Array.Find(_plan, x => x != f.Hq);   // the building that brings the first fighters
            int reserve = 0;
            bool saving = false, hatchery = Def(f.Hq).Larvae, many = f.WarpsIn || hatchery;
            if (workers >= 8 || p.Gas > 300) SendToRefineries();

            EntityDef supply = Def(f.Supply);
            int slack = p.SupplyCap - p.SupplyUsed, incoming = (count[f.Supply] - done[f.Supply]) * supply.ProvidesHalves;
            bool cramped = p.SupplyCap + incoming < sim.MaxSupplyHalves && slack + incoming < (workers < 13 ? 6 : hatchery ? 4 + 8 * readyBases : 4 + 4 * _producers.Count + 6 * readyBases);
            if (dark != null && !powering && FindPower(sim, dark, supply, out int px, out int py)) { saving |= !Place(supply, px, py); powering = true; }
            else if (cramped) saving |= supply.Kind == EntityKind.Building ? !TryBuild(f.Supply) : !Hatch(f.Supply);

            // Larvae are shared between workers and fighters, so once it can train fighters it keeps a guard first.
            if (hatchery && Have(done, opener) > 0) workerGoal = Math.Min(workerGoal, 22 + armySupply / 3);
            while (workers < workerGoal && minerals >= 50 && Idle(f.Worker) is { } home) { Train(home, f.Worker); workers++; }

            // The tech tree, one step at a time, with fighters in between.
            Span<int> wanted = stackalloc int[count.Length];
            for (int i = 0; i < _plan.Length; i++)
            {
                int step = _plan[i];
                if (step == f.Hq && i > 0 && wanted[step] == 0) wanted[step] = 1;   // the base it started with
                if (Have(count, step) >= ++wanted[step]) continue;
                bool guard = Def(step).Armed || Array.Exists(Def(step).UpgradesTo, u => Def(u).Armed);
                // Lower levels want fewer workers than a second base would ask for. Easy levels stay behind on purpose.
                int hands = (hatchery ? 7 : 9) + Math.Min(i, 5);
                if (workers < (_skill.Raids > 0 ? hands : Math.Min(hands, workerGoal)) || i > 2 && armySupply < (_special ? 6 : 4) * i && minerals < 350 && !guard) break;
                if (sim.HasTech(_player, Def(step)))
                {
                    if (Def(step).From < 0 && Def(step).AddonOf < 0 && !FindSite(sim, hq!, Def(step), out _, out _))
                    {
                        // No room now: go on with the rest. Unless all it takes is some more power.
                        if (!Def(step).NeedsPower || !Extend(Def(step))) continue;
                        saving = true;
                        gasKept = Def(step).Gas;
                        break;
                    }
                    if (!TryBuild(step)) { saving = true; reserve = Def(step).Cost; }
                }
                gasKept = Def(step).Gas;
                break;
            }
            if ((workers >= Math.Min(14, _skill.WorkersPerBase - 1) * bases || hatchery && armySupply > 16) && count[f.Refinery] < readyBases && Have(count, opener) > 0) saving |= !TryBuild(f.Refinery);
            // Another hatchery is also the way to get more larvae when money piles up.
            if (minerals >= Def(f.Hq).Cost && bases < 1 + _skill.ExtraBases + (hatchery && _skill.Raids == 0 ? 2 : 0) && (bases < 4 && workers >= (_skill.WorkersPerBase - 1) * bases && _wave > 0 || hatchery && (bases < 3 + _wave + armySupply / 16 || minerals >= 450) && bases < 9 && Have(done, f.Refinery) > 0 && count[f.Hq] - done[f.Hq] < 2 && _larvae <= 1 && workers >= 7)) TryBuild(f.Hq);
            if (!hatchery && minerals >= 350 && _producers.Count + (f.WarpsIn ? coming : 0) < 3 + 2 * bases) TryBuild(_producers.Count % 3 == 2 ? f.Advanced[0] : f.Basic[3]);
            foreach (int u in f.Research)
            {
                UpgradeDef up = sim.Data.Upgrades[u];
                int level = p.Levels[u];
                if (Grounded(u, count)) continue;
                if (armySupply < 12 || level >= Math.Min(up.Levels, _skill.UpgradeLevels) || p.Researching[u] || level > 0 && armySupply < 50 * level || minerals < up.CostAt(level) || gas - gasKept < up.GasAt(level)) continue;
                for (int i = 0; i < sim.SlotCount; i++)
                    if (sim.Entities[i] is { Alive: true, IsBuilding: true } lab && lab.Owner == _player && sim.CanResearch(lab, up) && !_hatching.Contains(lab.Id))
                    {
                        minerals -= up.CostAt(level);
                        gas -= up.GasAt(level);
                        _hatching.Add(lab.Id);
                        output.Add(new Command { Player = _player, Type = CommandType.Research, Units = [lab.Id], Def = u });
                        break;
                    }
            }

            // Warping in leaves workers free and larvae cost nothing, so the tech tree would take all the Kirameki and leave an army of Brats or Ruffians:
            // the first strong units go before it.
            if (many && armySupply < (_special ? 80 : Guard)) gasKept = 0;

            // Keep money for the next building, but never stop producing fighters completely.
            if (saving && minerals < 200 && armySupply > 8) return;
            if (armySupply < 12 || Threat(sim) != null) reserve = 0;

            bool small = _skill.Raids > 0;
            int room = small ? Math.Min(_skill.ArmyCap, 2 * (_skill.FirstWave + _skill.WaveStep * _wave)) - recruits : _skill.ArmyCap;
            if (armySupply >= room) return;

            // Factories before barracks: the cheap ones would eat all the money.
            for (int k = _producers.Count - 1; k >= 0; k--)
            {
                Entity e = sim.Get(_producers[k])!;
                while (e.Def.Larvae ? Larvae(e) > 0 : e.TrainQueue.Count == 0)
                {
                    // Support units only with an army to support.
                    _picks.Clear();
                    foreach (int t in e.Def.Trains)
                        if (t != f.Worker && !Def(t).IsMissile && (Def(t).Armed && !(Def(t).Veils && count[t] > 1) && !((Def(t).Energy || Def(t).AirWeapon != null) && Def(t).Weapon == null && count[t] > 1 + Flyers(sim)) || Def(t).Heal > Fix.Zero && count[t] < armySupply / 12 || Def(t).Energy && armySupply > 30 && count[t] < 3
                            || Def(t).Detector && !Def(t).Armed && !Def(t).Energy && t != f.Supply && armySupply > 20 && count[t] < 2) && sim.CanTrain(e, Def(t)) && (Def(t).Gas == 0 || Def(t).Gas <= gas - gasKept)) _picks.Add(t);
                    // Units that cost no Kirameki should not be most of such an army: splash damage clears them away.
                    for (int i = _picks.Count - 1; many && _picks.Count > 1 && i >= 0; i--)
                        if (Def(_picks[i]) is { Gas: 0 } cheap && count[cheap.Index] * cheap.SupplyHalves * 100 > Cheap * Math.Max(armySupply, 12)) _picks.RemoveAt(i);
                    if (_picks.Count == 0) break;
                    // Kirameki is there to be used.
                    if (gas - gasKept > (e.Def.Larvae ? 40 : 200) && _picks.Exists(t => Def(t).Gas > 0)) _picks.RemoveAll(t => Def(t).Gas == 0);
                    // The better of two random choices: a mixed army that still answers what the enemy has, but never of one kind alone.
                    int pick = _picks[sim.Rng.Next(_picks.Count)], other = _picks[sim.Rng.Next(_picks.Count)];
                    if (Def(pick).Armed && Def(other).Armed && Answer(sim, Def(other)) > Answer(sim, Def(pick)) && count[other] <= 3 + 2 * count[pick]) pick = other;
                    if (minerals - reserve < Def(pick).Cost) { if (!e.Def.Larvae && Def(pick).Cost > 75) reserve += Def(pick).Cost; break; }
                    Train(e, pick);
                    if (small && armySupply >= (room -= Def(pick).SupplyHalves * Def(pick).Count)) return;
                    if (!e.Def.Larvae) break;
                }
            }

            // Now and then a unit evolves.
            if (_idle.Count == 0 || sim.Rng.Next(2) != 0) return;
            Entity unit = sim.Get(_idle[sim.Rng.Next(_idle.Count)])!;
            if (unit.Def.UpgradesTo.Length == 0) return;
            EntityDef next = Def(unit.Def.UpgradesTo[sim.Rng.Next(unit.Def.UpgradesTo.Length)]);
            if (minerals < next.Cost || gas - gasKept < next.Gas || !sim.HasTech(_player, next) || !p.Has(next.NeedsUpgrade)) return;
            minerals -= next.Cost;
            gas -= next.Gas;
            output.Add(new Command { Player = _player, Type = CommandType.Upgrade, Units = [unit.Id], Def = next.Index });
        }

        // Larvae left after the orders given in this turn.
        int Larvae(Entity e) { int used = 0; foreach (int id in _hatching) if (id == e.Id) used++; return e.Larvae - used; }

        Entity? Idle(int def)
        {
            foreach (int id in _producers)
                if (sim.Get(id) is { } e && !_hatching.Contains(e.Id) && sim.CanTrain(e, Def(def)) && (e.Def.Larvae ? Larvae(e) > 0 : e.TrainQueue.Count == 0)) return e;
            return null;
        }

        // Better weapons or armor for flyers, and nobody who flies and fights.
        bool Grounded(int upgrade, Span<int> count)
        {
            bool helps = false;
            foreach (EntityDef d in sim.Data.Entities)
            {
                if (d.ArmorUpgrade != upgrade && d.Weapon?.Upgrade != upgrade && d.AirWeapon?.Upgrade != upgrade) continue;
                if (!d.Flying || d.Armed && count[d.Index] > 0) return false;
                helps = true;
            }
            return helps;
        }

        // Returns false when it is wanted but not affordable yet.
        bool Hatch(int def)
        {
            if (minerals < Def(def).Cost) return false;
            if (Idle(def) is { } e) Train(e, def);
            return true;
        }

        // One worker at a time, so the mineral line never empties at once.
        void SendToRefineries()
        {
            // Back to Penlight when there is far more Kirameki than can be spent.
            bool plenty = p.Gas > 300 && p.Gas > 2 * p.Minerals;
            int patch = 0;
            foreach (int w in _workers) if (sim.Get(w) is { Order.Type: OrderType.Gather } e && !_refineries.Contains(e.Order.Target)) { patch = e.Order.Target; break; }
            // Everybody is at the springs: then to any base that still has some.
            for (int i = 0; patch == 0 && i < sim.SlotCount; i++) if (sim.Entities[i] is { Alive: true, Complete: true, Def.IsHq: true } b && b.Owner == _player) patch = Patch(sim, b)?.Id ?? 0;
            if (plenty && sim.Tick % 40 < 10)
                foreach (int w in _workers)
                    if (sim.Get(w) is { Order.Type: OrderType.Gather, Inside: false, Carry: 0 } e && _refineries.Contains(e.Order.Target))
                    {
                        output.Add(new Command { Player = _player, Type = CommandType.Gather, Units = [w], Target = patch });
                        break;
                    }
            if (plenty || p.Gas > 300) return;
            foreach (int id in _refineries)
            {
                int there = 0;
                foreach (int w in _workers) if (sim.Get(w) is { Order.Type: OrderType.Gather } e && e.Order.Target == id) there++;
                if (there >= Math.Min(Sim.RefineryWorkers, _workers.Count / 4) || Helper(sim, sim.Get(id)!.Pos) is not { } next) continue;
                output.Add(new Command { Player = _player, Type = CommandType.Gather, Units = [next.Id], Target = id });
                return;
            }
        }

        void Train(Entity b, int def)
        {
            minerals -= Def(def).Cost;
            gas -= Def(def).Gas;
            _hatching.Add(b.Id);
            output.Add(new Command { Player = _player, Type = CommandType.Train, Units = [b.Id], Def = def });
        }

        bool TryBuild(int defIndex)
        {
            EntityDef d = Def(defIndex);
            if (minerals < d.Cost) return false;
            if (gas < d.Gas) return true;   // waiting for Kirameki is no reason to stop spending Penlight
            if (d.AddonOf >= 0 || d.From >= 0)
            {
                for (int i = 0; i < sim.SlotCount; i++)
                {
                    Entity b = sim.Entities[i];
                    if (!b.Alive || b.Owner != _player || !b.Complete || b.MorphTo != 0) continue;
                    if (d.AddonOf >= 0 ? !sim.CanAddOn(b, d) || b.TrainQueue.Count > 0 : b.Def.Index != d.From) continue;
                    minerals -= d.Cost;
                    gas -= d.Gas;
                    _hatching.Add(b.Id);   // busy from now on
                    output.Add(new Command { Player = _player, Type = CommandType.Upgrade, Units = [b.Id], Def = defIndex });
                    break;
                }
                return true;
            }
            if (!FindSite(sim, hq!, d, out int x, out int y)) return !d.NeedsPower || !Extend(d);
            return Place(d, x, y);
        }

        // Returns false when there is not enough money yet.
        bool Place(EntityDef d, int x, int y)
        {
            if (minerals < d.Cost) return false;
            if (Helper(sim, Sim.CellCenter(x, y)) is not { } w) return true;
            minerals -= d.Cost;
            gas -= d.Gas;
            output.Add(new Command { Player = _player, Type = CommandType.Build, Units = [w.Id], Def = d.Index, CellX = x, CellY = y });
            return true;
        }

        // Power where this building should go. Returns false when there is no room for that either.
        bool Extend(EntityDef d)
        {
            if (powering) return true;
            EntityDef supply = Def(f.Supply);
            if (!FindSite(sim, Home(sim, hq!, d), supply, out int x, out int y, true)) return false;
            powering = Place(supply, x, y);
            return true;
        }

        void Army()
        {
            // Nothing left to harvest or to pay with: the workers go themselves.
            if (armySupply < 4 && _workers.Count > 0 && minerals < 50 && sim.Tick % 240 < 10 && sim.Tick > 5 * 60 * Sim.TicksPerSecond && Dry(sim) && Objective(sim, _workers) is { } last) AttackMove(_workers, last.Pos);
            _picks.Clear();
            Fetch(sim, output);
            Summon(sim, output);
            if (_army.Count == 0) { _attacking = false; return; }
            if (hq != null && Threat(sim) is { } threat)
            {
                List<int> free = _quarry != 0 ? _army : _idle;   // a pet can wait
                _quarry = 0;
                if (free.Count > 0) AttackMove(free, threat.Pos);
                return;
            }
            if (_skill.Raids > 0) Raid();
            // With no economy left the army will never grow, so waiting for a bigger wave would stall the match.
            if (_attacking && _army.Count > 0 && Objective(sim) == null) _attacking = false;
            int goal = hq == null || _workers.Count == 0 ? 1 : Math.Min(2 * (_skill.FirstWave + (f.WarpsIn && _skill.Raids == 0 ? Gathering : 0) + _skill.WaveStep * _wave), Math.Min(280, _skill.ArmyCap));
            // An army that waited for minutes will not get much bigger any more.
            if (sim.Tick - _lastWave > (armySupply >= 16 ? 10 : 16) * 60 * Sim.TicksPerSecond) goal = Math.Min(goal, armySupply);
            if (_attacking) _lastWave = sim.Tick;
            if (!_attacking && sim.Tick >= _skill.Peace * 60 * Sim.TicksPerSecond && (_wave == 0 || sim.Tick - _lastWave >= _skill.Rest * 60 * Sim.TicksPerSecond) && (armySupply >= goal || p.SupplyUsed >= sim.MaxSupplyHalves - 12))
            {
                _attacking = true;
                _quarry = 0;
                _attackSupply = armySupply;
                _wave++;
                ChoosePrey(sim);
                if (Objective(sim) is { } o) AttackMove(_army, o.Pos);
            }
            else if (_attacking)
            {
                if (armySupply * 3 < _attackSupply) _attacking = false;
                else if (_idle.Count > 0 && Objective(sim) is { } o) AttackMove(_idle, o.Pos);
            }
            else if (_idle.Count > 0 && Threat(sim, true) is { } trouble) AttackMove(_idle, trouble.Pos);
            else if (!Hunt(sim, armySupply, output))
            {
                (int gx, int gy) = sim.Map.Gather[p.Start];
                FixVec2 g = Sim.CellCenter(gx, gy);
                _idle.RemoveAll(id => (sim.Get(id)!.Pos - g).LengthSquared < Fix.FromInt(64));
                if (_idle.Count > 0) AttackMove(_idle, g);
            }
        }

        // One or two of the cheapest fighters look for trouble and go home again. Somebody new learns what they do, and loses little.
        void Raid()
        {
            int minute = 60 * Sim.TicksPerSecond;
            _raiders.RemoveAll(id => sim.Get(id) == null);
            if (_raiders.Count > 0)
            {
                if (_raidEnd == 0 && _raiders.Exists(id => sim.Get(id)!.Target != 0)) _raidEnd = sim.Tick + RaidSeconds * Sim.TicksPerSecond;
                bool over = _raidEnd != 0 && sim.Tick >= _raidEnd;
                if (!over && _raiders.Exists(id => sim.Get(id)!.Order.Type != OrderType.None)) return;
                (int gx, int gy) = sim.Map.Gather[p.Start];
                output.Add(new Command { Player = _player, Type = CommandType.Move, Units = [.. _raiders], Pos = Sim.CellCenter(gx, gy) });
                _idle.RemoveAll(_raiders.Contains);
                _raiders.Clear();
                return;
            }
            if (_attacking || _wave > 0 || sim.Tick < Math.Max(_skill.Raids * minute, _nextRaid) || sim.Tick >= (_skill.Peace - 1) * minute) return;
            _picks.Clear();
            foreach (int id in _idle) if (sim.Get(id) is { Def: { Weapon: not null, Flying: false, Energy: false, Veils: false, SupplyHalves: <= 4 } }) _picks.Add(id);
            if (_picks.Count == 0) return;
            _picks.Sort((a, b) => (Price(a), a).CompareTo((Price(b), b)));
            _raiders.Add(_picks[0]);
            if (_raids >= RaidAlone && _picks.Count > 1 && sim.Get(_picks[0])!.Def.SupplyHalves + sim.Get(_picks[1])!.Def.SupplyHalves <= 4) _raiders.Add(_picks[1]);
            _picks.Clear();
            _raids++;
            _nextRaid = sim.Tick + RaidEvery * minute;
            _raidEnd = 0;
            ChoosePrey(sim);
            if (Objective(sim) is { } at) AttackMove(_raiders, at.Pos);
            _idle.RemoveAll(_raiders.Contains);
            int Price(int id) => sim.Get(id)!.Def is var d ? d.Cost + d.Gas : 0;
        }

        void AttackMove(List<int> units, FixVec2 pos)
        {
            if (f.Creep) Shortcut(sim, units, pos, output);
            if (units.Count > 0) output.Add(new Command { Player = _player, Type = CommandType.AttackMove, Units = units.ToArray(), Pos = pos });
        }
    }

    /// <summary>When all enemies are of one faction there may be a plan against that one. It is made for few workers: with many, the usual plan does better.</summary>
    private void ChoosePlan(Sim sim, FactionDef f)
    {
        int foe = -1;
        foreach (Player o in sim.Players)
        {
            if (!sim.Hostile(_player, o.Id)) continue;
            if (foe >= 0 && foe != o.Faction) { foe = -1; break; }
            foe = o.Faction;
        }
        _special = foe >= 0 && _skill.Workers <= 20 && f.PlanAgainst[foe].Length > 0;
        _plan = _special ? f.PlanAgainst[foe] : f.Plan;
    }

    /// <summary>How well a kind of unit does against the enemy army, for the same money.</summary>
    private Fix Answer(Sim sim, EntityDef d)
    {
        Fix sum = Fix.Zero;
        foreach (Entity t in sim.Entities)
        {
            // Buildings in the air have to be shot down by somebody.
            if (t is { Alive: true, Aloft: true } && d.AirWeapon != null && sim.Hostile(_player, t.Owner)) sum += Fix.FromInt(16);
            if (t == null || !t.Alive || !t.IsUnit || !t.Def.Armed || t.Def.IsWorker || t.Def.IsMine || !sim.Hostile(_player, t.Owner)) continue;
            Fix cost = Fix.FromInt(t.Def.Cost + t.Def.Gas) / Fix.FromInt(d.Cost + d.Gas);
            Fix mine = Rate(d, t.Def) * d.Toughness, theirs = Rate(t.Def, d) * t.Def.Toughness;
            Fix score = theirs == Fix.Zero ? Fix.FromInt(4) : Fix.Min(Fix.FromInt(4), mine / theirs * cost * cost);
            sum += mine == Fix.Zero ? Fix.Zero : score * Fix.FromInt(t.Def.SupplyHalves);
        }
        return sum;
    }

    /// <summary>How many fighters of the enemies are up in the air.</summary>
    private int Flyers(Sim sim)
    {
        int n = 0;
        for (int i = 0; i < sim.SlotCount; i++) if (sim.Entities[i] is { Alive: true, IsUnit: true, Def: { Flying: true, Armed: true, IsLaunched: false } } t && sim.Hostile(_player, t.Owner)) n++;
        return n;
    }

    private static Fix Rate(EntityDef by, EntityDef on) =>
        by.WeaponAgainst(on) is { } w ? Sim.DamageOf(w, on) / Fix.FromInt(w.Cooldown) * Fix.FromInt(by.Count) : Fix.Zero;

    private static bool HasBuilder(Sim sim, Entity b)
    {
        for (int i = 0; i < sim.SlotCount; i++)
        {
            Entity e = sim.Entities[i];
            if (e.Alive && e.Order.Type == OrderType.Build && e.Order.Target == b.Id) return true;
        }
        return false;
    }

    /// <summary>The closest Penlight around a base, for its new workers.</summary>
    private static Entity? Patch(Sim sim, Entity hq) => Patch(sim, hq.Pos);

    /// <summary>The closest Penlight that a base here could use.</summary>
    private static Entity? Patch(Sim sim, FixVec2 at)
    {
        Entity? best = null;
        Fix bestD = Fix.FromInt(144);
        for (int i = 0; i < sim.SlotCount; i++)
            if (sim.Entities[i] is { Alive: true, IsResource: true, Def.IsGeyser: false } m && (m.Pos - at).LengthSquared < bestD) { best = m; bestD = (m.Pos - at).LengthSquared; }
        return best;
    }

    /// <summary>None of the own bases has Penlight around it any more.</summary>
    private bool Dry(Sim sim)
    {
        for (int i = 0; i < sim.SlotCount; i++)
            if (sim.Entities[i] is { Alive: true, Def.IsHq: true } b && b.Owner == _player && Patch(sim, b) != null) return false;
        return true;
    }

    private Entity? Helper(Sim sim, FixVec2 near)
    {
        Entity? best = null;
        Fix bestD = Fix.Zero;
        foreach (int id in _workers)
        {
            Entity? w = sim.Get(id);
            if (w == null || w.Order.Type is not (OrderType.Gather or OrderType.None) || w.Carry > 0 || sim.Get(w.Order.Target) is { Def.IsRefinery: true }) continue;
            Fix d = (w.Pos - near).LengthSquared;
            if (best == null || d < bestD) { best = w; bestD = d; }
        }
        return best;
    }

    /// <summary>With several enemies, mostly one of the closest, but not always the same.</summary>
    private void ChoosePrey(Sim sim)
    {
        _prey = -1;
        var foes = new List<(int Far, int Id)>();
        (int hx, int hy) = sim.Map.Bases[sim.Players[_player].Start];
        foreach (Player o in sim.Players)
        {
            if (o.Defeated || !sim.Hostile(_player, o.Id)) continue;
            (int x, int y) = sim.Map.Bases[o.Start];
            foes.Add(((x - hx) * (x - hx) + (y - hy) * (y - hy), o.Id));
        }
        if (foes.Count < 2) return;
        foes.Sort();
        _prey = foes[Math.Min(foes.Count - 1, sim.Rng.Next(6) switch { < 3 => 0, < 5 => 1, _ => 2 })].Id;
    }

    /// <summary>An armed enemy unit close to one of our buildings, or to one of a friend who is not too far away.</summary>
    private Entity? Threat(Sim sim, bool friends = false)
    {
        if (friends && sim.Players[_player].Allies == 1 << _player) return null;
        for (int i = 0; i < sim.SlotCount; i++)
        {
            Entity e = sim.Entities[i];
            if (!e.Alive || !e.IsUnit || !e.Def.Armed || e.Def.IsMine || !sim.Hostile(_player, e.Owner) || !sim.IsVisible(_player, e)) continue;
            // Standing around under flyers that nobody can shoot down helps no one.
            if (_army.Count > 0 && !_army.Exists(id => sim.Get(id)?.Def.WeaponAgainst(e.Def) != null)) continue;
            if (friends && (sim.Get(_army[0])!.Pos - e.Pos).LengthSquared > Fix.FromInt(75 * 75)) continue;
            for (int k = 0; k < sim.SlotCount; k++)
            {
                Entity b = sim.Entities[k];
                if (b.Alive && b.IsBuilding && (friends ? sim.Allied(_player, b.Owner) : b.Owner == _player) && (b.Pos - e.Pos).LengthSquared < Fix.FromInt(144)) return e;
            }
        }
        return null;
    }

    /// <summary>The closest building of the prey that these units can hit, or null when there is none anywhere.</summary>
    private Entity? Objective(Sim sim, List<int>? who = null)
    {
        who ??= _army;
        Entity lead = sim.Get(who[0])!;
        bool upwards = who.Exists(id => sim.Get(id)?.Def.AirWeapon != null), downwards = who.Exists(id => sim.Get(id)?.Def.Weapon != null);
        Entity? best = Closest();
        if (best != null || _prey < 0) return best;
        // That one is finished, or has nothing these could hit. The next is drawn by lot, so the same one can come up again and again:
        // units that hit only flyers find nothing at anybody's place, and this has to end all the same.
        for (int draws = 0; draws < 200; draws++)
        {
            ChoosePrey(sim);
            if (_prey < 0) return null;
            if (Closest() is { } next) return next;
            if (draws > 0) continue;
            int prey = _prey;
            _prey = -1;
            if (Closest() == null) return null;
            _prey = prey;
        }
        _prey = -1;   // only somebody far away is left for them
        return Closest();

        Entity? Closest()
        {
            Entity? found = null;
            Fix near = Fix.Zero;
            for (int i = 0; i < sim.SlotCount; i++)
            {
                Entity b = sim.Entities[i];
                if (!b.Alive || !b.IsBuilding || !sim.Hostile(_player, b.Owner) || _prey >= 0 && b.Owner != _prey || !(b.Aloft ? upwards : downwards)) continue;
                Fix d = (b.Pos - lead.Pos).LengthSquared;
                if (found == null || d < near) { found = b; near = d; }
            }
            return found;
        }
    }

    /// <summary>The base a building should stand at: towers go to the one closest to the enemy.</summary>
    private Entity Home(Sim sim, Entity hq, EntityDef d)
    {
        if (!d.Armed && !Array.Exists(d.UpgradesTo, u => sim.Data.Entities[u].Armed)) return hq;
        FixVec2 enemy = hq.Pos;
        Fix close = Fix.Zero;
        foreach (Player o in sim.Players)
        {
            if (o.Defeated || !sim.Hostile(_player, o.Id)) continue;
            (int ex, int ey) = sim.Map.Bases[o.Start];
            FixVec2 at = Sim.CellCenter(ex, ey);
            if (close == Fix.Zero || (at - hq.Pos).LengthSquared < close) { enemy = at; close = (at - hq.Pos).LengthSquared; }
        }
        for (int i = 0; i < sim.SlotCount; i++)
            if (sim.Entities[i] is { Alive: true, Complete: true, Def.IsHq: true } b && b.Owner == _player && (b.Pos - enemy).LengthSquared < (hq.Pos - enemy).LengthSquared) hq = b;
        return hq;
    }

    /// <summary>The free place closest to a building from where a power source reaches it.</summary>
    private bool FindPower(Sim sim, Entity b, EntityDef source, out int sx, out int sy)
    {
        sx = sy = 0;
        Fix best = Fix.FromInt(1000);
        for (int y = b.CellY - 7; y < b.CellY + b.Def.Height + 7; y++)
            for (int x = b.CellX - 10; x < b.CellX + b.Def.Width + 10; x++)
            {
                FixVec2 at = Sim.SiteCenter(source, x, y);
                if (!Sim.InPowerField(b.Pos - at) || (at - b.Pos).LengthSquared >= best || !Free(sim, x, y, source, 0) || !sim.CanPlace(source, _player, x, y)) continue;
                best = (at - b.Pos).LengthSquared;
                (sx, sy) = (x, y);
            }
        return sx != 0;
    }

    /// <summary>apart: only for a power source: not where there is power already.</summary>
    private bool FindSite(Sim sim, Entity hq, EntityDef d, out int sx, out int sy, bool apart = false)
    {
        // Sources of power stand well apart as long as there is room for that.
        if (d.GivesPower && !apart && FindSite(sim, hq, d, out sx, out sy, true)) return true;
        sx = sy = 0;
        if (d.IsHq)
        {
            // The other half of the map is worth the risk once this one is used up.
            for (int k = 0; k < (Dry(sim) ? _sites.Length : _own); k++)
            {
                (sx, sy) = sim.Map.Bases[_sites[k]];
                if (Free(sim, sx, sy, d, 0) && Patch(sim, Sim.SiteCenter(d, sx, sy)) != null) return true;
            }
            if (!d.Larvae) return false;   // hatcheries are also worth having just for their larvae
        }
        if (d.IsRefinery)
        {
            // The closest free spring that belongs to one of our bases.
            Fix best = Fix.FromInt(100);
            for (int i = 0; i < sim.SlotCount; i++)
            {
                Entity g = sim.Entities[i];
                if (!g.Alive || !g.Def.IsGeyser || !sim.CanPlace(d, _player, g.CellX, g.CellY)) continue;
                for (int k = 0; k < sim.SlotCount; k++)
                {
                    Entity b = sim.Entities[k];
                    if (!b.Alive || b.Owner != _player || !b.Def.IsHq || !b.Complete || (b.Pos - g.Pos).LengthSquared >= best) continue;
                    best = (b.Pos - g.Pos).LengthSquared;
                    (sx, sy) = (g.CellX, g.CellY);
                }
            }
            return sx != 0;
        }
        hq = Home(sim, hq, d);
        // Here first, then around the other bases.
        if (Near(sim, hq, d, out sx, out sy, apart)) return true;
        if (d.NeedsPower && d.Armed) return false;   // more power at home is better than a tower elsewhere
        for (int i = 0; i < sim.SlotCount; i++)
            if (sim.Entities[i] is { Alive: true, Complete: true, Def.IsHq: true } other && other.Owner == _player && other != hq && Near(sim, other, d, out sx, out sy, apart)) return true;
        return false;
    }

    /// <summary>
    /// The closest free place around a base, first on the side away from the middle of the map. Without that, the same base would hide its
    /// buildings behind it at one starting place and show them to the enemy at another.
    /// </summary>
    private bool Near(Sim sim, Entity hq, EntityDef d, out int sx, out int sy, bool apart = false)
    {
        sx = sy = 0;
        bool left = 2 * hq.CellX + hq.Def.Width < N, below = 2 * hq.CellY + hq.Def.Height > N;
        for (int r = apart ? 6 : 4; r < 20; r++)
            for (int v = -r; v <= 3 + r; v++)
                for (int u = -r; u <= 3 + r; u++)
                {
                    int x = hq.CellX + (left ? hq.Def.Width - d.Width - u : u), y = hq.CellY + (below ? hq.Def.Height - d.Height - v : v);
                    bool ring = u == -r || u == 3 + r || v == -r || v == 3 + r;
                    if (!ring || (apart || d.NeedsPower) && !Lit(Sim.SiteCenter(d, x, y))) continue;
                    // One free cell all around keeps the base walkable.
                    if (!Free(sim, x, y, d, 1, d.Addons.Length > 0 ? 2 : 0) || !sim.CanPlace(d, _player, x, y) || sim.MineralWithin(d, x, y, 3) || Crowds(x, y)) continue;
                    if (sim.Map.Height[y * N + x] != sim.Map.Height[hq.CellY * N + hq.CellX] || NearRamp(sim, x, y, d)) continue;
                    (sx, sy) = (x, y);
                    return true;
                }
        return false;

        // The room to the right of a building that can still get an add-on stays free.
        bool Crowds(int x, int y)
        {
            for (int i = 0; i < sim.SlotCount; i++)
                if (sim.Entities[i] is { Alive: true, IsBuilding: true, Def.Addons.Length: > 0 } b && b.Owner == _player && sim.AddonOn(b) == null
                    && x < b.CellX + b.Def.Width + 2 && x + d.Width > b.CellX + b.Def.Width && y < b.CellY + b.Def.Height && y + d.Height > b.CellY) return true;
            return false;
        }

        // For a building: is there power? For a source of power: is it far enough from the others?
        bool Lit(FixVec2 at)
        {
            foreach (FixVec2 s in _power)
            {
                FixVec2 way = at - s;
                if (d.NeedsPower ? Sim.InPowerField(way) : Fix.Abs(way.X) < Fix.FromInt(8) && Fix.Abs(way.Y) < Fix.FromInt(6)) return d.NeedsPower;
            }
            return !d.NeedsPower;
        }
    }

    private bool NearRamp(Sim sim, int cx, int cy, EntityDef d)
    {
        for (int y = Math.Max(0, cy - 3); y < Math.Min(N, cy + d.Height + 3); y++)
            for (int x = Math.Max(0, cx - 3); x < Math.Min(N, cx + d.Width + 3); x++)
                if (sim.Map.Ramp[y * N + x]) return true;
        return false;
    }

    /// <summary>right: extra columns kept free for an add-on.</summary>
    private bool Free(Sim sim, int cx, int cy, EntityDef d, int margin, int right = 0)
    {
        for (int y = cy - margin; y < cy + d.Height + margin; y++)
            for (int x = cx - margin; x < cx + d.Width + margin + right; x++)
                if (x < 1 || y < 1 || x >= N - 1 || y >= N - 1 || sim.Occupancy[y * N + x] != 0) return false;
        return true;
    }
}
