using System.Collections.Generic;

namespace Game.Sim;

public enum OrderType : byte { None, Move, AttackMove, Attack, Hold, Gather, Build, Load, Unload, Cast, Nuke, Repair, Patrol, Merge, Recharge, Land }

public struct Order
{
    public OrderType Type;
    /// <summary>Shared by the whole group, so the group shares one flow field.</summary>
    public FixVec2 Goal;
    /// <summary>This unit's own place in the formation around Goal.</summary>
    public FixVec2 Slot;
    public Fix GroupRadius;
    /// <summary>Patrols only: the point to go to after this one, as Goal and Slot are for this one.</summary>
    public FixVec2 Home, HomeSlot;
    public int Target;
    /// <summary>What to build, or the ability to use.</summary>
    public int Def, CellX, CellY;
}

public sealed class Entity
{
    public int Id, Slot, Owner;
    public bool Alive;
    public EntityDef Def = null!;
    public FixVec2 Pos, PrevPos;
    public Fix Hp;
    /// <summary>Promise only: takes damage before health does, and comes back by itself.</summary>
    public Fix Shield;

    public Order Order;
    public readonly List<Order> OrderQueue = [];
    public int Target, Cooldown, Windup;
    public FixVec2 Step, StuckPos;
    public int StuckCount;

    public int Carry, MineTimer;
    /// <summary>The load is Kirameki instead of Penlight.</summary>
    public bool CarryGas;
    /// <summary>Working inside a refinery: cannot be seen or hit.</summary>
    public bool Inside;
    /// <summary>The transport or bunker this unit sits in.</summary>
    public int Container;

    /// <summary>What it is turning into (0 = nothing) and for how many ticks it has been.</summary>
    public int MorphTo, MorphProgress;

    // Abilities. All times are ticks left; 0 means not affected.
    public Fix Energy;
    public int Stim, Lockdown, Ensnare, Plague, Irradiate, MatrixTime, AcidTime;
    /// <summary>Stasis: frozen in time, and nothing can hurt it. Stun: cannot do anything.</summary>
    public int Stasis, Stun;
    /// <summary>Until the Giga Cannon fires. Any other order, or being disabled, stops it, and then it costs nothing.</summary>
    public int Charge;
    public bool Disabled => Lockdown > 0 || Stasis > 0 || Stun > 0;
    /// <summary>A copy made by a spell: hits like air, breaks twice as easily and is gone after a while.</summary>
    public bool Phantom;
    /// <summary>Under the field of a friend that hides everyone around it.</summary>
    public bool Veiled;
    /// <summary>Two have become one, but it is still taking shape (see Shift).</summary>
    public bool Forming;
    /// <summary>Who launched this one (interceptors and scarabs), and which part of its flight it is on.</summary>
    public int Mother, Pass;
    public FixVec2 Way;
    /// <summary>Scarabs ready to be fired.</summary>
    public int Ammo;
    /// <summary>A building that needs a power field and has none: it does nothing at all.</summary>
    public bool Unpowered;
    /// <summary>The player who hurt it last (-1: nobody), and the one whose radiation it carries. Mostly for the table at the end.</summary>
    public int Bane, Irradiator;
    /// <summary>For a pet: the players it is angry with, one bit each, and for how many ticks still. Way is its place.</summary>
    public int Grudge, Anger;
    /// <summary>For a giant (see Sim.Skills.cs): the skill it is busy with, plus one (0 = none), and since when; ticks until the next one, the one before it, plus one,
    /// and whether it has used its last one.</summary>
    public int Skill, SkillTime, SkillNext, SkillBefore;
    public bool LastDone;
    /// <summary>Ticks left without its bubble, and in another shape.</summary>
    public int Bare, Shaped;
    /// <summary>Its health when the skill began, where the skill points to and where it began.</summary>
    public Fix Mark;
    public FixVec2 Aim, From;
    /// <summary>For those who help a giant: whom this one holds. Held, on the other side: by whom.</summary>
    public int Holds, Held;
    /// <summary>Carried away for so many ticks, this far in each of them. Afraid: runs by itself.</summary>
    public int Shoved;
    public FixVec2 ShoveStep;
    public bool Afraid;
    /// <summary>Gifts of pets: damage its crystal can still take, and whether it has come back from the dead before.</summary>
    public Fix Shell;
    public bool Revived;
    /// <summary>Damage the barrier can still absorb.</summary>
    public Fix Matrix;
    /// <summary>Number of acid spores, up to 9.</summary>
    public int Acid;
    public bool Cloaked, Burrowed, Blind;
    /// <summary>Digging in or packing up: cannot do anything for this many ticks.</summary>
    public int Shift;
    /// <summary>Players that see through this unit's eyes, one bit each.</summary>
    public int Parasites;
    /// <summary>Players that have a detector close enough to see it while it is hidden, one bit each.</summary>
    public int Detected;
    public int Mines, Life;
    /// <summary>Not visible without a detector.</summary>
    public bool Hidden => Hides && Ensnare == 0 && Plague == 0 && AcidTime == 0;
    /// <summary>Would be hidden if nothing gave it away.</summary>
    public bool Hides => Cloaked || Burrowed || Veiled || Def.AlwaysCloaked;
    /// <summary>Part of a repair bill that does not add up to a whole unit yet.</summary>
    public Fix BillMinerals, BillGas;

    // Buildings and resources
    public int CellX, CellY, Progress, Builder;
    public bool Complete;
    public readonly List<int> TrainQueue = [];
    /// <summary>For buildings with larvae: progress of each entry in TrainQueue, since they all grow at the same time.</summary>
    public readonly List<int> Eggs = [];
    public int Larvae, LarvaTimer;
    public bool TrainStarted;
    public int TrainProgress;
    /// <summary>The upgrade being researched, plus one (0 = none).</summary>
    public int Research;
    public int ResearchProgress;
    /// <summary>A silo with its missile ready.</summary>
    public bool Loaded;
    /// <summary>Who hurt a friend close by: an idle unit goes after it (0 = nobody).</summary>
    public int Foe;
    /// <summary>Where new units walk to.</summary>
    public bool HasRally;
    public FixVec2 Rally;
    /// <summary>The Penlight or refinery that new workers start harvesting (0 = none: they do not start by themselves).</summary>
    public int RallyTarget;
    /// <summary>What is left in a resource, or in the spring under a refinery.</summary>
    public int Amount;
    public int Miner;
    /// <summary>For a tunnel: its other end (0 = none yet). Dug: made from the other end, for free.</summary>
    public int Exit;
    public bool Dug;

    public bool IsUnit => Def.Kind == EntityKind.Unit;
    public bool IsBuilding => Def.Kind == EntityKind.Building;
    public bool IsResource => Def.Kind == EntityKind.Resource;
    /// <summary>A building that has taken off: it stands on no cells and moves like a flyer, but is still no unit.</summary>
    public bool Aloft => Def.Lands >= 0;
    /// <summary>Goes from place to place.</summary>
    public bool Roams => IsUnit || Aloft;

    public void Reset(int id, int slot, int owner, EntityDef def, FixVec2 pos)
    {
        Id = id; Slot = slot; Owner = owner; Def = def; Pos = PrevPos = StuckPos = pos; Hp = def.MaxHp; Shield = def.MaxShield; Alive = true;
        Order = default; OrderQueue.Clear();
        Target = Cooldown = Windup = StuckCount = Carry = MineTimer = 0;
        CarryGas = Inside = false;
        Container = MorphTo = MorphProgress = LarvaTimer = 0;
        Larvae = def.Larvae ? Sim.MaxLarvae : 0;
        Eggs.Clear();
        Energy = def.Energy ? Fix.FromInt(50) : Fix.Zero;
        Stim = Lockdown = Ensnare = Plague = Irradiate = MatrixTime = AcidTime = Acid = Shift = Parasites = Detected = Research = ResearchProgress = 0;
        Matrix = BillMinerals = BillGas = Fix.Zero;
        Stasis = Stun = Charge = Mother = Pass = Ammo = Grudge = Anger = 0;
        Skill = SkillTime = SkillNext = SkillBefore = Bare = Shaped = Holds = Held = Shoved = 0;
        LastDone = Afraid = false; Mark = Fix.Zero; Aim = From = ShoveStep = default;
        Shell = Fix.Zero; Revived = false;
        Way = default;
        Bane = -1; Irradiator = 0;
        Cloaked = Burrowed = Blind = Loaded = Phantom = Veiled = Forming = Unpowered = Dug = false;
        Mines = def.Mines; Life = def.LifeTicks;
        Step = default;
        Foe = Exit = CellX = CellY = Progress = Builder = TrainProgress = RallyTarget = Amount = Miner = 0;
        Complete = true; TrainQueue.Clear(); TrainStarted = HasRally = false; Rally = default;
    }
}

public sealed class Player
{
    public int Id, Faction, Minerals, Gas, SupplyUsed, SupplyCap;
    /// <summary>Players of one team are allies. Start: which of the starting places of the map it got.</summary>
    public int Team, Start;
    /// <summary>One bit for every player on the same side, itself included.</summary>
    public int Allies;
    /// <summary>Extra income in percent, for the strongest computer player.</summary>
    public int Handicap;
    public bool CanAfford(EntityDef d) => Minerals >= d.Cost && Gas >= d.Gas;
    public void Pay(EntityDef d) { Minerals -= d.Cost; Gas -= d.Gas; }
    /// <summary>Per upgrade: finished levels, and whether some building is working on the next one.</summary>
    public int[] Levels = [];
    public bool[] Researching = [];
    /// <summary>Per entity type: what it is like with this player's upgrades.</summary>
    public Stats[] Stats = [];
    public bool Has(int upgrade) => upgrade < 0 || Levels[upgrade] > 0;
    /// <summary>Per kind of pet: ticks that its gift still lasts (Sim.ForGood: always), and how often it can still be called up.</summary>
    public int[] Gifts = [], Calls = [];
    public Boon Boon;
    /// <summary>All buildings are gone. The player is out for good and so are the units, unless the match is over.</summary>
    public bool Defeated;
    /// <summary>Has given up.</summary>
    public bool Resigned;
    public Tally Done = new();
    /// <summary>Per cell: 0 unexplored, 1 explored, 2 visible now. Allies share one.</summary>
    public byte[] Vision = [];
}

/// <summary>What a player has done so far, for the table at the end of a match. No rule depends on it.</summary>
public sealed class Tally
{
    /// <summary>Units that were trained, that died, and enemy units that died by this player's hand.</summary>
    public int Made, Lost, Killed;
    /// <summary>The same for buildings.</summary>
    public int Built, Ruined, Razed;
    /// <summary>Brought home by workers.</summary>
    public int Minerals, Gas;
}

public struct Stats
{
    public Fix Speed, Armor, Range, AirRange, MaxEnergy;
    public int Sight, WeaponLevel, AirWeaponLevel, ArmorLevel, ShieldLevel, Cooldown, Cargo, Hangar;
}

/// <summary>Something that lies over an area for a while.</summary>
public enum ZoneType : byte { Swarm, Scan, Nuke, Storm, Web, Recall }

/// <summary>A shot that is still in the air.</summary>
public struct Shell
{
    /// <summary>Def: what the shooter was when it fired. Target: 0 once it has got away.</summary>
    public int Shooter, Owner, Def, Target, Left;
    /// <summary>At: where it will come down. This follows the target.</summary>
    public FixVec2 From, At;
    /// <summary>Harmless: fired by a copy. Air: aimed at something that flies.</summary>
    public bool Harmless, Air;
    /// <summary>For a shot that has jumped on from another target: its damage, how often it still jumps and where it came from.</summary>
    public bool Bounced;
    public Fix Power;
    public int Jumps, Last;
}

public struct Zone
{
    public ZoneType Type;
    public int Owner, Left;
    public FixVec2 Pos;
    public Fix Radius;
    /// <summary>For a missile: who calls it down. For a recall: whom they come to.</summary>
    public int Caller;
}

/// <summary>Leave: the person is gone, see Match.</summary>
public enum CommandType : byte { Move, AttackMove, Attack, Stop, Hold, Gather, Build, Resume, Train, CancelTrain, CancelBuild, Rally, Upgrade, Load, Unload, Cast, Research, CancelResearch, Patrol, Recharge, Lift, Land, Dig, Resign, CallPet, Leave }

/// <summary>The only way anything outside the sim changes it. Replays and lockstep will carry these.</summary>
public sealed class Command
{
    public int Player;
    public CommandType Type;
    public int[] Units = [];
    public FixVec2 Pos;
    /// <summary>Patrols only: they walk back and forth between Pos and this point.</summary>
    public FixVec2 To;
    /// <summary>Def: what to build, train, research or cast, or whose gift to use.</summary>
    public int Target, Def, CellX, CellY;
    public bool Queued;
    /// <summary>For cloaking and burrowing: come out again.</summary>
    public bool Off;
}

/// <summary>Taken: an enemy has made this one his own; the owner of the event is the one who lost it. Eliminated: a player has no buildings left.
/// Launch: an interceptor or a scarab leaves. Recalled: a unit was pulled from one place to another. Lifted, Landed: a building starts to rise or to settle down.
/// Tunneled: a unit went in at one end of a tunnel (From) and came out at the other (To).
/// PetNear: a giant will be there soon. PetCame, PetLeft: one is there, or has gone by itself. PetBeaten: it left a box. GiftTaken: the side of the owner opened it. GiftLost: nobody did.
/// GiftOver: one has worn off. Called: a gift was used at a place. What: always the kind of pet. Revived: a unit fell at one place (From) and is back at another (To). Finished: a weak one fell at once.
/// SkillNear: a giant (What) starts one of its skills (Target). SkillHit: it strikes at a place (To). SkillOver: it has come to an end that is worth seeing: the bone is dropped, the arms are cut down, the whirlpool bursts.</summary>
public enum SimEventType : byte { Attack, Death, Spawn, BuildingDone, BuildFailed, Heal, Cast, ResearchDone, NukeLaunched, NukeLanded, Bounce, Taken, Eliminated, Launch, Recalled, Lifted, Landed, Tunneled, Impact,
    PetNear, PetCame, PetLeft, PetBeaten, GiftTaken, GiftLost, GiftOver, Called, Revived, Finished, SkillNear, SkillHit, SkillOver }

public struct SimEvent
{
    public SimEventType Type;
    public int Entity, Target, Owner;
    public EntityDef Def;
    /// <summary>For attacks: the target was flying.</summary>
    public bool Air;
    /// <summary>The ability that was used, or the upgrade that is done.</summary>
    public int What;
    public FixVec2 From, To;
}
