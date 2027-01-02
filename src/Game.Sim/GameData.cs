using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Game.Sim;

public enum EntityKind : byte { Unit, Building, Resource }

/// <summary>Hover: too light to set off mines. Robotic: nothing in it that could be turned into pages.</summary>
[Flags]
public enum Tags { None = 0, Organic = 1, Mechanical = 2, Hover = 4, Robotic = 8 }

public enum UnitSize : byte { Small, Medium, Large }

/// <summary>Explosive is weak against small units, Concussive against big ones.</summary>
public enum DamageType : byte { Normal, Explosive, Concussive }

public sealed class WeaponDef
{
    public Fix Damage, Range, MinRange;
    public DamageType Type;
    /// <summary>Radius of full, half and quarter damage. Empty: only the target is hit.</summary>
    public Fix[] Splash = [];
    /// <summary>Splash also hurts the own side.</summary>
    public bool FriendlyFire;
    public int Hits, Cooldown, Windup;
    /// <summary>How long a shot is in the air before it does its damage. 0: at once.</summary>
    public int Flight;
    /// <summary>Suicide: the attacker dies with the hit. Line: everything between the attacker and full range is hit.</summary>
    public bool Suicide, Line;
    /// <summary>How often a shot jumps on to another enemy, with a third of the damage each time.</summary>
    public int Bounces;
    /// <summary>Within this radius targets lose armor and attack slower.</summary>
    public Fix Acid;
    /// <summary>The upgrade that makes it stronger (-1 = none) and by how much per level.</summary>
    public int Upgrade = -1;
    public Fix PerLevel;
    public bool Ranged => Range > Fix.FromInt(1);
}

/// <summary>Something a building can research, once or in several levels.</summary>
public sealed class UpgradeDef
{
    public int Index;
    public string Id = "", Name = "", Tip = "";
    public int Building, Levels, Cost, Gas, CostStep, Ticks, TicksStep;
    /// <summary>Per level: the building needed for it, or -1.</summary>
    public int[] Requires = [];
    /// <summary>The units it changes, and how.</summary>
    public int[] Units = [];
    public int SpeedPercent, Sight, Energy, CooldownTicks;
    /// <summary>More room for interceptors or scarabs. Shields: every level takes 1 off each hit on any shield of the faction.</summary>
    public int Hangar;
    public bool Shields;
    public Fix Range, AirRange, Armor;
    public int CostAt(int level) => Cost + CostStep * level;
    public int GasAt(int level) => Gas + CostStep * level;
    public int TicksAt(int level) => Ticks + TicksStep * level;
}

public enum AbilityKind : byte { Burrow, Parasite, Broodling, Ensnare, Infest, Swarm, Plague, Consume, Repair, Stim, Restore, Blind, Cloak, Lockdown, Nuke, Mine, Siege, Matrix, Emp, Irradiate, Yamato, Scan,
    Storm, Hallucinate, Merge, Feedback, MindControl, Maelstrom, Web, Recall, Stasis, Recharge }
public enum AbilityTarget : byte { None, Unit, Point }

public sealed class AbilityDef
{
    public int Index;
    public string Id = "", Name = "", Tip = "", Key = "";
    public AbilityKind Kind;
    public AbilityTarget Target;
    public Fix Energy, Range, Radius, Amount, Health, Drain;
    public int Ticks;
    /// <summary>The upgrade that has to be researched first, or -1.</summary>
    public int Needs = -1;
    /// <summary>What it creates, and what it turns its user or target into.</summary>
    public int Spawns = -1, Into = -1;
}

public sealed class EntityDef
{
    public int Index;
    /// <summary>Tip: what a unit is for, in one line, shown before it is trained.</summary>
    public string Id = "", Name = "", Tip = "";
    public EntityKind Kind;
    public int Faction = -1;
    /// <summary>Price in Penlight and in Kirameki.</summary>
    public int Cost, Gas;
    public int SupplyHalves, ProvidesHalves, BuildTicks, Count;
    public Fix MaxHp, MaxShield, Armor, SpeedPerTick, Radius;
    /// <summary>Everything it can take before it breaks.</summary>
    public Fix Toughness => MaxHp + MaxShield;
    public Tags Tags;
    public int Width, Height, Sight;
    /// <summary>How much a fresh resource holds.</summary>
    public int Amount;
    /// <summary>Buildings the player must own first. An upgraded building still counts as what it was before.</summary>
    public int[] Requires = [];
    public int[] Trains = [];
    /// <summary>What it can turn into, and what it was before.</summary>
    public int[] UpgradesTo = [];
    public int From = -1;
    /// <summary>For add-ons: the building it is attached to. Addons: the ones this building can get, one at a time.</summary>
    public int AddonOf = -1;
    public int[] Addons = [];
    /// <summary>For units: the add-on that has to be attached to the building that trains it.</summary>
    public int NeedsAddon = -1;
    /// <summary>Produces from larvae, several at once, instead of a queue.</summary>
    public bool Larvae;
    /// <summary>Creep grows around it once it is finished.</summary>
    public bool SpreadsCreep;
    /// <summary>Room for passengers, and how much room this unit takes up. 0 = cannot be carried.</summary>
    public int Cargo, CargoSize;
    /// <summary>Health per tick given to wounded organic friends.</summary>
    public Fix Heal;
    public UnitSize Size;
    /// <summary>Has energy for its abilities. Energy starts at 50 and grows to 200.</summary>
    public bool Energy;
    /// <summary>Sees cloaked and burrowed units within its sight.</summary>
    public bool Detector;
    public int[] Abilities = [];
    /// <summary>The upgrade that gives it more armor.</summary>
    public int ArmorUpgrade = -1;
    /// <summary>Upgrades needed before it can carry anyone, and before anything can turn into it.</summary>
    public int CargoNeeds = -1, NeedsUpgrade = -1;
    /// <summary>Never seen without a detector.</summary>
    public bool AlwaysCloaked;
    /// <summary>Hides all other units of its owner within the range of its weapon.</summary>
    public bool Veils;
    /// <summary>Its field powers buildings around it, and a building that does nothing outside such a field.</summary>
    public bool GivesPower, NeedsPower;
    /// <summary>What it fights with instead of its own hands: small craft that come back, or shots that run to the target.
    /// It has to make them itself, and has room for this many.</summary>
    public int Launches = -1, Hangar;
    /// <summary>Is one of those, and one that blows up on the target. Nobody gives them orders.</summary>
    public bool IsLaunched, IsShot;
    /// <summary>Fills up the shields of units with its energy.</summary>
    public bool IsBattery;
    /// <summary>Can only attack while burrowed.</summary>
    public bool AttacksBurrowed;
    /// <summary>A mine: waits underground and jumps at whoever comes near.</summary>
    public bool IsMine;
    /// <summary>Ammunition for the silo it is trained in, not a unit of its own.</summary>
    public bool IsMissile;
    /// <summary>Only comes into being through an ability.</summary>
    public bool Summoned;
    /// <summary>Another shape of this unit or building, which is what production lists show.</summary>
    public int FormOf = -1;
    /// <summary>For buildings that can fly: what they are in the air, and there: what they are on the ground.</summary>
    public int Lifts = -1, Lands = -1;
    /// <summary>Two of them belong together, and units walk in at one and out at the other.</summary>
    public bool IsTunnel;
    public int Mines, LifeTicks;
    /// <summary>Upgrades researched here.</summary>
    public int[] Researches = [];
    /// <summary>Weapon is for ground targets, AirWeapon for flying ones. Null means it cannot hit them.</summary>
    public WeaponDef? Weapon, AirWeapon;
    public bool IsWorker, IsHq, Flying;
    /// <summary>A Kirameki spring, and the building that goes on top of one.</summary>
    public bool IsGeyser, IsRefinery;
    /// <summary>One of the pets: see Sim.Pets.cs.</summary>
    public bool IsPet;
    public bool Armed => Weapon != null || AirWeapon != null;
    public WeaponDef? WeaponAgainst(EntityDef target) => target.Flying ? AirWeapon : Weapon;

    /// <summary>The same building in the air: it moves, and does nothing else.</summary>
    internal EntityDef InAir(int index, string name, Fix speed)
    {
        var d = (EntityDef)MemberwiseClone();
        d.Index = index; d.Id = Id + "_air"; d.Name = name; d.Lands = d.FormOf = Index;
        d.Flying = true;
        d.SpeedPerTick = speed;
        d.Radius = Fix.FromInt(Math.Min(Width, Height)) / Fix.FromInt(2);
        d.IsHq = false;
        d.Trains = d.Researches = d.Addons = d.UpgradesTo = d.Abilities = [];
        Lifts = index;
        return d;
    }
}

public sealed class FactionDef
{
    public string Id = "", Name = "";
    /// <summary>True: the worker has to stay until the building is up. False: the worker turns into the building.</summary>
    public bool BuilderStays;
    /// <summary>The worker only starts the building and is free again at once.</summary>
    public bool WarpsIn;
    /// <summary>Units and buildings slowly heal by themselves.</summary>
    public bool Regenerates;
    /// <summary>Its buildings need creep and keep it alive.</summary>
    public bool Creep;
    /// <summary>Its buildings catch fire when they are badly damaged.</summary>
    public bool Burns;
    /// <summary>Supply can be a building or a unit.</summary>
    public int Worker, Hq, Supply, Refinery;
    /// <summary>Buildings a worker can place, in menu order: the early ones and the advanced ones.</summary>
    public int[] Basic = [], Advanced = [];
    /// <summary>The order in which the AI puts up its buildings, upgrades and add-ons.</summary>
    public int[] Plan = [];
    /// <summary>Other plans against certain factions, by their index. Empty: the usual one.</summary>
    public int[][] PlanAgainst = [];
    /// <summary>The upgrades the AI goes for, the most useful ones first.</summary>
    public int[] Research = [];
}

/// <summary>Immutable rules data, loaded from integer-only JSON.</summary>
public sealed class GameData
{
    public required EntityDef[] Entities;
    public required FactionDef[] Factions;
    public required UpgradeDef[] Upgrades;
    public required AbilityDef[] Abilities;
    public int Mineral, Geyser;
    public required PetRules Pets;
    /// <summary>Compare between machines before a multiplayer match.</summary>
    public ulong Hash;

    private sealed record WeaponDto(int DamageMilli, int CooldownTicks, int RangeMilli, DamageType Type = DamageType.Normal, int WindupTicks = 1, int Hits = 1,
        int MinRangeMilli = 0, long[]? SplashMilli = null, bool FriendlyFire = false, bool HitsAir = false, bool Suicide = false, bool Line = false,
        int Bounces = 0, int AcidMilli = 0, string? Upgrade = null, int UpgradeMilli = 0, int FlightTicks = 0);
    private sealed record EntityDto(string Id, string Name, EntityKind Kind, string? Faction = null, int Cost = 0, int Gas = 0, int Count = 1,
        int SupplyHalves = 0, int ProvidesHalves = 0, int BuildTicks = 0, int MaxHpMilli = 0, int ArmorMilli = 0, string[]? Tags = null,
        int SpeedMilli = 0, int RadiusMilli = 0, int Sight = 0, int Width = 0, int Height = 0, string[]? Requires = null,
        string[]? Trains = null, WeaponDto? Weapon = null, WeaponDto? AirWeapon = null, bool Flying = false, int Amount = 0,
        string[]? UpgradesTo = null, string? AddonOf = null, string? NeedsAddon = null, bool Larvae = false, bool SpreadsCreep = false, int Cargo = 0, int CargoSize = 0, int HealMilli = 0,
        UnitSize Size = UnitSize.Large, bool Energy = false, bool Detector = false, string[]? Abilities = null, string? ArmorUpgrade = null, string? CargoNeeds = null,
        string? NeedsUpgrade = null, bool AttacksBurrowed = false, bool Mine = false, bool Missile = false, bool Summoned = false, string? FormOf = null, int Mines = 0, int LifeTicks = 0,
        int ShieldMilli = 0, bool Cloaked = false, bool Veils = false, bool GivesPower = false, bool NeedsPower = false, string? Launches = null, int Hangar = 0, AirDto? InAir = null, bool Tunnel = false, string Tip = "");
    private sealed record AirDto(string Name, int SpeedMilli);
    private sealed record UpgradeDto(string Id, string Name, string Building, int Cost, int Gas, int Ticks, string Tip, int Levels = 1, int CostStep = 0, int TicksStep = 0,
        string?[]? Requires = null, string[]? Units = null, int SpeedPercent = 100, int Sight = 0, int Energy = 0, int CooldownTicks = 0, int RangeMilli = 0, int AirRangeMilli = 0, int ArmorMilli = 0, int Hangar = 0, bool Shields = false);
    private sealed record AbilityDto(string Id, string Name, AbilityKind Kind, AbilityTarget Target, string Key, string Tip, int Energy = 0, int RangeMilli = 0, int RadiusMilli = 0,
        int AmountMilli = 0, int HealthMilli = 0, int DrainMilli = 0, int Ticks = 0, string? Needs = null, string? Spawns = null, string? Into = null);
    private sealed record FactionDto(string Id, string Name, bool BuilderStays, string Worker, string Hq, string Supply, string Refinery, string[] Basic, string[] Advanced, string[] Plan, string[] Research, bool Regenerates = false, bool Creep = false, bool WarpsIn = false, bool Burns = false, Dictionary<string, string[]>? PlanAgainst = null);
    private sealed record CallDto(string Unit, int Count, int RadiusMilli, int SpreadMilli);
    private sealed record GiftDto(int Lasts = 0, bool Lasting = false, int Penlight = 0, int Heal = 0, int Energy = 0, int Shell = 0, int Damage = 0, int Speed = 0, int Sight = 0, int Dim = 0, bool Detects = false,
        int Train = 0, int Research = 0, int Mend = 0, int Leech = 0, int Raze = 0, int Thorns = 0, int Finish = 0, bool Revive = false, CallDto? Call = null);
    private sealed record SkillDto(string Id, string Name, SkillKind Kind, string Tip, string Counter, bool Last = false, int Warn = 0, int Lasts = 0, int Stun = 0, int Count = 0, int Percent = 0,
        int DamageMilli = 0, int LengthMilli = 0, int RadiusMilli = 0, int InnerMilli = 0, int ShoveMilli = 0, int CosMilli = 0, string? Unit = null);
    private sealed record PetDto(string Id, string Name, string Unit, string Gift, string Tip, GiftDto Effect, bool Giant = false, bool Late = false, SkillDto[]? Skills = null);
    private sealed record PetsDto(int First, int Every, int GiantFirst, int GiantAgain, int Notice, int Calm, int Early, int Late, int Giants, int BoxLasts, int BoxOpens, int LeashMilli, int MostBlowMilli,
        int SkillFirst, int SkillEvery, int LastAt, PetDto[] Kinds);
    private sealed record RootDto(FactionDto[] Factions, EntityDto[] Entities, UpgradeDto[] Upgrades, AbilityDto[] Abilities, PetsDto Pets, int ExtraSight = 0);

    public static GameData Parse(string json)
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };
        options.Converters.Add(new JsonStringEnumConverter());
        RootDto root = JsonSerializer.Deserialize<RootDto>(json, options) ?? throw new FormatException("Empty game data");

        var index = new Dictionary<string, int>();
        for (int i = 0; i < root.Entities.Length; i++)
            if (!index.TryAdd(root.Entities[i].Id, i)) throw new FormatException($"Duplicate id {root.Entities[i].Id}");
        int Find(string id) => index.TryGetValue(id, out int i) ? i : throw new FormatException($"Unknown id {id}");
        int FindOrNone(string? id) => id == null ? -1 : Find(id);
        int FindUpgrade(string? id)
        {
            if (id == null) return -1;
            int i = Array.FindIndex(root.Upgrades, u => u.Id == id);
            return i >= 0 ? i : throw new FormatException($"Unknown upgrade {id}");
        }
        int FindAbility(string id)
        {
            int i = Array.FindIndex(root.Abilities, a => a.Id == id);
            return i >= 0 ? i : throw new FormatException($"Unknown ability {id}");
        }
        WeaponDef? ParseWeapon(WeaponDto? w) => w == null ? null : new WeaponDef
        {
            Damage = Fix.FromMilli(w.DamageMilli), Type = w.Type, Range = Fix.FromMilli(w.RangeMilli), MinRange = Fix.FromMilli(w.MinRangeMilli),
            Splash = w.SplashMilli == null ? [] : w.SplashMilli.Length == 3 ? Array.ConvertAll(w.SplashMilli, Fix.FromMilli) : throw new FormatException("Splash needs three radii"),
            FriendlyFire = w.FriendlyFire, Hits = w.Hits, Cooldown = w.CooldownTicks, Windup = Math.Max(1, w.WindupTicks), Suicide = w.Suicide, Line = w.Line,
            Bounces = w.Bounces, Acid = Fix.FromMilli(w.AcidMilli), Upgrade = FindUpgrade(w.Upgrade), PerLevel = Fix.FromMilli(w.UpgradeMilli), Flight = w.FlightTicks,
        };
        int FindFaction(string? id)
        {
            if (id == null) return -1;
            int i = Array.FindIndex(root.Factions, f => f.Id == id);
            return i >= 0 ? i : throw new FormatException($"Unknown faction {id}");
        }

        var defs = new EntityDef[root.Entities.Length];
        for (int i = 0; i < defs.Length; i++)
        {
            EntityDto d = root.Entities[i];
            if (d.MaxHpMilli <= 0 || d.Cost < 0 || d.Gas < 0 || d.Count < 1) throw new FormatException($"Bad numbers in {d.Id}");
            if (d.Kind == EntityKind.Unit && (d.SupplyHalves < 0 || d.SpeedMilli < 0 || d.RadiusMilli <= 0)) throw new FormatException($"Bad unit {d.Id}");
            if (d.Kind != EntityKind.Unit && (d.Width <= 0 || d.Height <= 0)) throw new FormatException($"Bad footprint {d.Id}");
            if (d.Kind == EntityKind.Resource && d.Amount <= 0) throw new FormatException($"Empty resource {d.Id}");
            WeaponDef? weapon = ParseWeapon(d.Weapon);
            defs[i] = new EntityDef
            {
                Index = i, Id = d.Id, Name = d.Name, Tip = d.Tip, Kind = d.Kind, Faction = FindFaction(d.Faction), Cost = d.Cost, Gas = d.Gas, Count = d.Count,
                SupplyHalves = d.SupplyHalves, ProvidesHalves = d.ProvidesHalves, BuildTicks = d.BuildTicks,
                MaxHp = Fix.FromMilli(d.MaxHpMilli), Armor = Fix.FromMilli(d.ArmorMilli), Tags = ParseTags(d.Tags),
                SpeedPerTick = Fix.FromMilli(d.SpeedMilli) / Fix.FromInt(Sim.TicksPerSecond), Radius = Fix.FromMilli(d.RadiusMilli),
                Width = d.Width, Height = d.Height, Sight = d.Sight > 0 ? d.Sight + root.ExtraSight : 0, Amount = d.Amount,
                Requires = Array.ConvertAll(d.Requires ?? [], Find),
                Size = d.Size, Energy = d.Energy, Detector = d.Detector, Abilities = Array.ConvertAll(d.Abilities ?? [], FindAbility), ArmorUpgrade = FindUpgrade(d.ArmorUpgrade),
                CargoNeeds = FindUpgrade(d.CargoNeeds), NeedsUpgrade = FindUpgrade(d.NeedsUpgrade), AttacksBurrowed = d.AttacksBurrowed, IsMine = d.Mine, IsMissile = d.Missile,
                Summoned = d.Summoned, FormOf = FindOrNone(d.FormOf), Mines = d.Mines, LifeTicks = d.LifeTicks,
                UpgradesTo = Array.ConvertAll(d.UpgradesTo ?? [], Find), AddonOf = d.AddonOf == null ? -1 : Find(d.AddonOf), NeedsAddon = d.NeedsAddon == null ? -1 : Find(d.NeedsAddon),
                MaxShield = Fix.FromMilli(d.ShieldMilli), AlwaysCloaked = d.Cloaked, Veils = d.Veils, GivesPower = d.GivesPower, NeedsPower = d.NeedsPower, Launches = FindOrNone(d.Launches), Hangar = d.Hangar,
                Larvae = d.Larvae, SpreadsCreep = d.SpreadsCreep, IsTunnel = d.Tunnel, Cargo = d.Cargo, CargoSize = d.CargoSize, Heal = Fix.FromMilli(d.HealMilli),
                Trains = Array.ConvertAll(d.Trains ?? [], Find),
                Weapon = weapon, AirWeapon = d.Weapon is { HitsAir: true } ? weapon : ParseWeapon(d.AirWeapon), Flying = d.Flying,
            };
            // Buildings that shoot measure from their edge, like units do.
            if (d.Kind == EntityKind.Building && defs[i].Armed) defs[i].Radius = Fix.FromInt(Math.Min(d.Width, d.Height)) / Fix.FromInt(2);
        }
        foreach (EntityDef d in defs)
        {
            if (d.Launches >= 0)
            {
                EntityDef craft = defs[d.Launches];
                if (d.Hangar < 1 || !craft.Armed || Array.IndexOf(d.Trains, craft.Index) < 0) throw new FormatException($"{d.Id} cannot launch {craft.Id}");
                craft.IsLaunched = true;
                craft.IsShot = craft.Weapon is { Suicide: true };
            }
            foreach (int t in d.UpgradesTo) defs[t].From = d.Index;
            d.Addons = Array.ConvertAll(Array.FindAll(defs, a => a.AddonOf == d.Index), a => a.Index);
        }
        UpgradeDef[] upgrades = [.. root.Upgrades.Select((u, i) => new UpgradeDef
        {
            Index = i, Id = u.Id, Name = u.Name, Tip = u.Tip, Building = Find(u.Building), Levels = u.Levels, Cost = u.Cost, Gas = u.Gas, CostStep = u.CostStep, Ticks = u.Ticks, TicksStep = u.TicksStep,
            Requires = [.. Enumerable.Range(0, u.Levels).Select(n => u.Requires != null && n < u.Requires.Length ? FindOrNone(u.Requires[n]) : -1)],
            Units = Array.ConvertAll(u.Units ?? [], Find), SpeedPercent = u.SpeedPercent, Sight = u.Sight, Energy = u.Energy, CooldownTicks = u.CooldownTicks,
            Range = Fix.FromMilli(u.RangeMilli), AirRange = Fix.FromMilli(u.AirRangeMilli), Armor = Fix.FromMilli(u.ArmorMilli), Hangar = u.Hangar, Shields = u.Shields,
        })];
        AbilityDef[] abilities = [.. root.Abilities.Select((a, i) => new AbilityDef
        {
            Index = i, Id = a.Id, Name = a.Name, Tip = a.Tip, Key = a.Key, Kind = a.Kind, Target = a.Target, Energy = Fix.FromInt(a.Energy), Range = Fix.FromMilli(a.RangeMilli), Radius = Fix.FromMilli(a.RadiusMilli),
            Amount = Fix.FromMilli(a.AmountMilli), Health = Fix.FromMilli(a.HealthMilli), Drain = Fix.FromMilli(a.DrainMilli), Ticks = a.Ticks, Needs = FindUpgrade(a.Needs), Spawns = FindOrNone(a.Spawns), Into = FindOrNone(a.Into),
        })];
        foreach (EntityDef d in defs) d.IsBattery = Array.Exists(d.Abilities, a => abilities[a].Kind == AbilityKind.Recharge);
        foreach (EntityDef d in defs) d.Researches = [.. upgrades.Where(u => u.Building == d.Index).Select(u => u.Index)];

        // Upgraded buildings keep what they could do. Sources come first in the file.
        foreach (EntityDef d in defs)
        {
            if (d.From < 0) continue;
            EntityDef old = defs[d.From];
            if (old.Kind != d.Kind || old.Width != d.Width || old.Height != d.Height || old.Flying != d.Flying) throw new FormatException($"{old.Id} cannot turn into {d.Id}");
            if (d.Trains.Length == 0) d.Trains = old.Trains;
            d.Larvae |= old.Larvae;
            if (d.Kind == EntityKind.Building) d.Researches = [.. old.Researches, .. d.Researches];
        }

        var factions = Array.ConvertAll(root.Factions, f => new FactionDef
        {
            Id = f.Id, Name = f.Name, BuilderStays = f.BuilderStays, WarpsIn = f.WarpsIn, Regenerates = f.Regenerates, Creep = f.Creep, Burns = f.Burns, Worker = Find(f.Worker), Hq = Find(f.Hq),
            Supply = Find(f.Supply), Refinery = Find(f.Refinery),
            Basic = Array.ConvertAll(f.Basic, Find), Advanced = Array.ConvertAll(f.Advanced, Find), Plan = Array.ConvertAll(f.Plan, Find),
            PlanAgainst = Array.ConvertAll(root.Factions, o => f.PlanAgainst?.GetValueOrDefault(o.Id) is { } plan ? Array.ConvertAll(plan, Find) : []), Research = Array.ConvertAll(f.Research, FindUpgrade),
        });
        foreach (FactionDef f in factions) { defs[f.Worker].IsWorker = true; defs[f.Hq].IsHq = true; defs[f.Refinery].IsRefinery = true; }
        foreach (EntityDef d in defs) if (d.From >= 0) d.IsHq |= defs[d.From].IsHq;
        int geyser = Find("geyser");
        defs[geyser].IsGeyser = true;
        if (Array.Exists(factions, f => defs[f.Refinery].Width != defs[geyser].Width || defs[f.Refinery].Height != defs[geyser].Height)) throw new FormatException("A refinery must be as big as a geyser");

        for (int i = 0; i < root.Entities.Length; i++)
            if (root.Entities[i].InAir is { } air) defs = [.. defs, defs[i].InAir(defs.Length, air.Name, Fix.FromMilli(air.SpeedMilli) / Fix.FromInt(Sim.TicksPerSecond))];

        PetsDto r = root.Pets;
        var pets = new PetRules
        {
            First = r.First, Every = r.Every, GiantFirst = r.GiantFirst, GiantAgain = r.GiantAgain, Notice = r.Notice, Calm = r.Calm, Early = r.Early, Late = r.Late, Giants = r.Giants,
            BoxLasts = r.BoxLasts, BoxOpens = r.BoxOpens, Leash = Fix.FromMilli(r.LeashMilli), MostBlow = Fix.FromMilli(r.MostBlowMilli),
            SkillFirst = r.SkillFirst, SkillEvery = r.SkillEvery, LastAt = r.LastAt,
            Kinds = [.. r.Kinds.Select((p, i) => new PetDef { Index = i, Id = p.Id, Name = p.Name, Unit = Find(p.Unit), Giant = p.Giant, Late = p.Late, Gift = p.Gift, Tip = p.Tip, Effect = ParseGift(p.Effect),
                Skills = [.. (p.Skills ?? []).Select(ParseSkill)] })],
        };
        foreach (PetDef p in pets.Kinds)
        {
            if (defs[p.Unit] is not { Kind: EntityKind.Unit, Weapon: not null, AirWeapon: not null }) throw new FormatException($"{p.Id} cannot fight back");
            defs[p.Unit].IsPet = true;
            foreach (SkillDef s in p.Skills) if (s.Unit >= 0) defs[s.Unit].IsPet = true;
        }
        SkillDef ParseSkill(SkillDto s, int i) => new()
        {
            Index = i, Id = s.Id, Name = s.Name, Kind = s.Kind, Tip = s.Tip, Counter = s.Counter, Last = s.Last, Warn = s.Warn, Lasts = s.Lasts, Stun = s.Stun, Count = s.Count, Percent = s.Percent, Unit = FindOrNone(s.Unit),
            Damage = Fix.FromMilli(s.DamageMilli), Length = Fix.FromMilli(s.LengthMilli), Radius = Fix.FromMilli(s.RadiusMilli), Inner = Fix.FromMilli(s.InnerMilli), Shove = Fix.FromMilli(s.ShoveMilli), Cos = Fix.FromMilli(s.CosMilli),
        };
        GiftDef ParseGift(GiftDto g) => new()
        {
            Lasts = g.Lasts, Lasting = g.Lasting, Penlight = g.Penlight, Heal = g.Heal, Energy = g.Energy, Shell = g.Shell, Damage = g.Damage, Speed = g.Speed, Sight = g.Sight, Dim = g.Dim, Detects = g.Detects,
            Train = g.Train, Research = g.Research, Mend = g.Mend, Leech = g.Leech, Raze = g.Raze, Thorns = g.Thorns, Finish = g.Finish, Revive = g.Revive,
            Call = FindOrNone(g.Call?.Unit), CallCount = g.Call?.Count ?? 0, CallRadius = Fix.FromMilli(g.Call?.RadiusMilli ?? 0), CallSpread = Fix.FromMilli(g.Call?.SpreadMilli ?? 0),
        };

        StateHash hash = StateHash.Create();
        foreach (char c in json) if (c != '\r') hash.Add(c);
        return new GameData { Entities = defs, Factions = factions, Upgrades = upgrades, Abilities = abilities, Pets = pets, Mineral = Find("mineral"), Geyser = geyser, Hash = hash.Value };
    }

    private static Tags ParseTags(string[]? names)
    {
        Tags t = Tags.None;
        foreach (string n in names ?? []) t |= Enum.Parse<Tags>(n);
        return t;
    }
}
