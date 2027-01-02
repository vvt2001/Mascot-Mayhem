using System;
using System.Collections.Generic;

namespace Game.Sim;

/// <summary>
/// The whole game rules, deterministic and free of Godot. Drive it with Step(commands).
/// Same data, seed and commands give the same Hash() on every machine.
/// </summary>
public sealed partial class Sim
{
    // One tick is one frame of Brood War at its fastest speed and one cell is one of its tiles, so its numbers can be used as they are.
    public const int TicksPerSecond = 24, MaxQueue = 5;
    /// <summary>Room for everything on any map: 8 players with 1000 supply of the smallest units are 16000. Maps for 200 supply get a quarter of it.</summary>
    public const int MaxEntities = 1 << SlotBits;
    private const int SlotBits = 15;
    /// <summary>The supply limit of this map.</summary>
    public int MaxSupplyHalves => Map.MaxSupplyHalves;
    /// <summary>Cells along one edge of the map.</summary>
    private readonly int N;
    /// <summary>What every mineral patch and spring holds on the maps with endless resources.</summary>
    public const int EndlessAmount = 50000;
    private const int MineTicks = 80, RefineTicks = 37, CarryAmount = 8, DepletedCarry = 2;
    /// <summary>One refinery keeps this many workers busy.</summary>
    public const int RefineryWorkers = 3;
    public const int MaxLarvae = 3, StartWorkers = 4, LarvaTicks = 342, MaxEggs = 12;

    public readonly GameData Data;
    public readonly MapData Map;
    public readonly Player[] Players;
    public readonly Entity[] Entities;
    public int SlotCount { get; private set; }
    public int Tick { get; private set; }
    /// <summary>-1 while playing, -2 for a draw.</summary>
    public int Winner { get; private set; } = -1;
    public SimRng Rng;
    public readonly List<SimEvent> Events = [];

    /// <summary>Per cell: 0 free, -1 wall, otherwise the id of the building or mineral on it.</summary>
    public readonly int[] Occupancy;
    private int _mapVersion = 1;
    private readonly byte[] _level;
    private readonly int[] _generation;
    private readonly FlowFields _flow;

    /// <summary>teams: a number for each player, those with the same number are allies. Without it everybody plays alone. pets: see Sim.Pets.cs.</summary>
    public Sim(GameData data, MapData map, int[] factions, ulong seed, bool startingBases = true, int[]? teams = null, bool pets = false)
    {
        if (startingBases && factions.Length > map.Starts) throw new ArgumentException($"{factions.Length} players on a map for {map.Starts}");
        Data = data; Map = map; Rng = new SimRng(seed);
        N = map.Size; B = N / Bucket;
        Occupancy = new int[N * N]; _level = new byte[N * N]; Creep = new bool[N * N]; _receding = new bool[N * N]; _bucketHead = new int[B * B];
        Entities = new Entity[map.Endless ? MaxEntities : MaxEntities / 4];
        _generation = new int[Entities.Length]; _drift = new FixVec2[Entities.Length]; _bucketNext = new int[Entities.Length]; _damage = new Fix[Entities.Length]; _push = new FixVec2[Entities.Length];
        for (int i = 0; i < Entities.Length; i++) Entities[i] = new Entity();
        for (int i = 0; i < N * N; i++) { Occupancy[i] = map.Wall[i] ? -1 : 0; _level[i] = (byte)MapData.Level(map.Height[i]); }
        _flow = new FlowFields(Occupancy, N, factions.Length);
        Players = new Player[factions.Length];
        for (int p = 0; p < factions.Length; p++)
            Players[p] = new Player { Id = p, Faction = factions[p], Minerals = 50, Vision = new byte[N * N], Levels = new int[data.Upgrades.Length], Researching = new bool[data.Upgrades.Length], Stats = new Stats[data.Entities.Length], Gifts = new int[data.Pets.Kinds.Length], Calls = new int[data.Pets.Kinds.Length] };
        _wild = WildStats(data);
        foreach (Player p in Players) Recalculate(p);
        Seat(teams);
        WithPets = pets;
        _nextSmall = data.Pets.First;
        _nextGiant = data.Pets.GiantFirst;
        if (pets) DrawPets();
        _hadBuildings = startingBases;
        if (!startingBases) return;

        foreach ((int x, int y) in map.Minerals) PlaceStatic(data.Entities[data.Mineral], -1, x, y);
        foreach ((int x, int y) in map.Geysers) PlaceStatic(data.Entities[data.Geyser], -1, x, y);
        if (map.Endless) for (int i = 0; i < SlotCount; i++) Entities[i].Amount = EndlessAmount;
        for (int p = 0; p < Players.Length; p++)
        {
            FactionDef f = data.Factions[factions[p]];
            (int hx, int hy) = map.Bases[Players[p].Start];
            Entity hq = PlaceStatic(data.Entities[f.Hq], p, hx, hy);
            EntityDef supply = data.Entities[f.Supply];
            if (supply.Kind == EntityKind.Unit) SpawnNear(supply, p, CellCenter(hx + 5, hy + 1));
            for (int i = 0; i < StartWorkers; i++)
            {
                Entity w = SpawnNear(data.Entities[f.Worker], p, FrontOf(hq, data.Entities[f.Worker]));
                w.Order = new Order { Type = OrderType.Gather, Target = NearestMineral(w.Pos, true)?.Id ?? 0 };
            }
        }
        RecountSupply();
        UpdateVision();
    }

    /// <summary>Who plays with whom, and where. Allies start side by side; on the big maps the whole ring is turned by chance.</summary>
    private void Seat(int[]? teams)
    {
        int n = Players.Length, seats = Map.Starts, spin = seats > 2 && n > 1 ? Rng.Next(seats) : 0;
        foreach (Player p in Players) p.Team = teams?[p.Id] ?? p.Id;
        foreach (Player p in Players)
        {
            int rank = 0;
            foreach (Player o in Players)
            {
                if (o.Team < p.Team || o.Team == p.Team && o.Id < p.Id) rank++;
                if (o.Team == p.Team) p.Allies |= 1 << o.Id;
                if (o.Team == p.Team && o.Id < p.Id) p.Vision = o.Vision;   // allies see the same
            }
            p.Start = (spin + rank * seats / Math.Max(n, 1)) % seats;
        }
    }

    /// <summary>On the same side, or the same player. Resources belong to nobody.</summary>
    public bool Allied(int a, int b) => a == b || a >= 0 && b >= 0 && (Players[a].Allies & 1 << b) != 0;

    /// <summary>Two players who fight each other.</summary>
    public bool Hostile(int a, int b) => a >= 0 && b >= 0 && (Players[a].Allies & 1 << b) == 0;

    public Entity? Get(int id)
    {
        if (id <= 0) return null;
        int slot = id & (MaxEntities - 1);
        return slot < Entities.Length && Entities[slot] is { Alive: true } e && e.Id == id ? e : null;
    }

    public FactionDef FactionOf(int player) => Data.Factions[Players[player].Faction];

    public static FixVec2 CellCenter(int x, int y) => new(Fix.FromInt(x) + Half, Fix.FromInt(y) + Half);
    private static readonly Fix Half = Fix.FromMilli(500);

    public int CellOf(FixVec2 p)
    {
        int x = Math.Clamp((int)(p.X.Raw >> Fix.Shift), 0, N - 1), y = Math.Clamp((int)(p.Y.Raw >> Fix.Shift), 0, N - 1);
        return y * N + x;
    }

    public void Step(IReadOnlyList<Command> commands)
    {
        Events.Clear();
        _flow.BeginTick();
        for (int i = 0; i < SlotCount; i++) Entities[i].PrevPos = Entities[i].Pos;
        // Stable by player so the network's arrival order cannot matter.
        for (int p = 0; p < Players.Length; p++)
            for (int i = 0; i < commands.Count; i++)
                if (commands[i].Player == p && !Players[p].Defeated) Apply(commands[i]);

        RecountSupply();
        UpdateBuildings();
        UpdateCreep();
        BuildSpatialGrid();
        Veil();
        Statuses();
        UpdateZones();
        UpdateShells();
        WearOff();
        UpdatePets();
        UpdateSkills();
        for (int i = 0; i < SlotCount; i++)
        {
            Entity e = Entities[i];
            if (!e.Alive) continue;
            if (e.Roams) UpdateUnit(e);
            else if (e.Def.Armed && e.Complete && e.MorphTo == 0) Defend(e);   // here and not with the other buildings: it needs the grid
        }
        MoveUnits();
        ApplyDamage();
        if (Tick % 4 == 0) UpdateVision();
        CheckWinner();
        Tick++;
    }

    // ---- Creation and removal ----

    private Entity Create(EntityDef def, int owner, FixVec2 pos)
    {
        int slot = 0;
        while (slot < Entities.Length && Entities[slot].Alive) slot++;
        if (slot == Entities.Length) throw new InvalidOperationException("Entity limit reached");
        if (slot >= SlotCount) SlotCount = slot + 1;
        _generation[slot]++;
        Entities[slot].Reset((_generation[slot] << SlotBits) | slot, slot, owner, def, pos);
        if (Entities[slot].IsBuilding) _standing.Add(slot);
        return Entities[slot];
    }

    /// <summary>Puts a building or a resource on the map. Public for tests and tools; players go through commands.</summary>
    public Entity PlaceStatic(EntityDef def, int owner, int cx, int cy, bool complete = true)
    {
        var pos = new FixVec2(Fix.FromInt(cx) + Fix.FromInt(def.Width) / Fix.FromInt(2), Fix.FromInt(cy) + Fix.FromInt(def.Height) / Fix.FromInt(2));
        Entity e = Create(def, owner, pos);
        e.CellX = cx; e.CellY = cy; e.Amount = def.Amount;
        e.Complete = complete;
        FillFootprint(e, e.Id);
        if (complete) SpreadCreepCompletely(e);
        else FeedCreep(e);
        return e;
    }

    /// <summary>What is under construction, or turning into something else, is ready at once. For the lessons.</summary>
    public void FinishNow(Entity b)
    {
        if (b.MorphTo != 0) b.MorphProgress = Math.Max(b.MorphProgress, Data.Entities[b.MorphTo].BuildTicks - 1);
        if (b.Complete) return;
        b.Complete = true;
        b.Progress = b.Def.BuildTicks;
        b.Hp = b.Def.MaxHp;
        b.Shield = b.Def.MaxShield;
        SeedCreep(b);
        Events.Add(new SimEvent { Type = SimEventType.BuildingDone, Entity = b.Id, Owner = b.Owner, Def = b.Def, From = b.Pos, To = b.Pos });
    }

    private void FillFootprint(Entity e, int value)
    {
        for (int y = 0; y < e.Def.Height; y++)
            for (int x = 0; x < e.Def.Width; x++) Occupancy[(e.CellY + y) * N + e.CellX + x] = value;
        _mapVersion++;
    }

    /// <summary>Places a unit on the closest free cell; flyers may be anywhere. Public so tests and tools can set up fights.</summary>
    public Entity SpawnNear(EntityDef def, int owner, FixVec2 pos)
    {
        if (def.Flying) return Create(def, owner, Clamp(pos));
        int cell = CellOf(pos), open = NearestOpenCell(cell);
        return Create(def, owner, open == cell ? pos : CellCenter(open % N, open / N));
    }

    /// <summary>Destroyed, not just taken away: one more lost, and one more for the enemy who struck last. Mines, shots, small craft and
    /// what a spell calls up for a while are not worth counting.</summary>
    private void Fall(Entity e)
    {
        if (e.Def.IsPet && e.Mother != 0) { Leave(e); return; }
        if (e.Def.IsPet) { if (!TurnsToEgg(e)) Beaten(e); return; }
        if (Camps.Count > 0) Bury(e);
        if (Revive(e)) return;
        Player p = Players[e.Owner];
        if (!p.Defeated && !e.Phantom && !e.Def.IsMine && !e.Def.IsShot && !e.Def.IsLaunched && e.Def.LifeTicks == 0)
        {
            Tally? foe = Hostile(e.Bane, e.Owner) ? Players[e.Bane].Done : null;
            if (e.IsBuilding) { p.Done.Ruined++; if (foe != null) foe.Razed++; }
            else { p.Done.Lost++; if (foe != null) foe.Killed++; }
        }
        Remove(e);
    }

    public void Remove(Entity e)
    {
        Events.Add(new SimEvent { Type = SimEventType.Death, Entity = e.Id, Owner = e.Owner, Def = e.Def, From = e.Pos, To = e.Pos });
        if (e.IsBuilding) StopResearch(e, false);
        e.Alive = false;
        if (!e.Roams) FillFootprint(e, 0);
        if (e.IsBuilding) StarveCreep(e);
        if (Get(e.Exit) is { } end) end.Exit = 0;
        // Small craft are lost without their carrier. Shots already on their way go on.
        if (e.Def.Launches >= 0)
            for (int i = 0; i < SlotCount; i++)
                if (Entities[i] is { Alive: true, Def.IsShot: false } craft && craft.Mother == e.Id) Remove(craft);
        // New workers go on with the next patch when the one they are sent to is used up.
        if (e.IsResource || e.Def.IsRefinery)
            for (int i = 0; i < SlotCount; i++)
                if (Entities[i].Alive && Entities[i].RallyTarget == e.Id) Entities[i].RallyTarget = NearestMineral(e.Pos, true)?.Id ?? 0;
        // Passengers go down with a transport but climb out of a wrecked bunker.
        if (e.Def.Cargo > 0)
            for (int i = 0; i < SlotCount; i++)
                if (Entities[i].Alive && Entities[i].Container == e.Id)
                {
                    if (e.IsUnit) { Entities[i].Bane = e.Bane; Fall(Entities[i]); }
                    else LetOut(Entities[i], NearestOpenCell(CellOf(e.Pos)));
                }
        if (!e.Def.IsRefinery) return;
        // The spring under a refinery outlives it. It may take over the same slot, so read the amount first.
        int left = e.Amount;
        PlaceStatic(Data.Entities[Data.Geyser], -1, e.CellX, e.CellY).Amount = left;
    }

    /// <summary>Where a unit leaves a building: in front of it, on the side of the camera, where the player sees it. The first one comes out a little to
    /// the right, so that five have room in front. While they stand there, the next ones appear clockwise all around the building, and then in a wider ring.
    /// Always on the level of the building, and never in a hole without a way out.</summary>
    private FixVec2 FrontOf(Entity b, EntityDef def)
    {
        int level = Map.Height[b.CellY * N + b.CellX], open = -1;
        for (int ring = 1; ring <= 4; ring++)
        {
            int left = b.CellX - ring, top = b.CellY - ring, right = b.CellX + b.Def.Width - 1 + ring, bottom = b.CellY + b.Def.Height - 1 + ring;
            int x = Math.Min(right, b.CellX + b.Def.Width / 2 + 2), y = bottom;
            for (int k = 2 * (right - left + bottom - top); k > 0; k--)
            {
                if (x >= 1 && y >= 1 && x < N - 1 && y < N - 1)
                {
                    FixVec2 at = CellCenter(x, y);
                    bool free = NobodyAt(at, def);
                    if (def.Flying ? free : (free || open < 0) && Occupancy[y * N + x] == 0 && Math.Abs(Map.Height[y * N + x] - level) < 8 && HasWayOut(y * N + x))
                    {
                        if (free) return at;
                        open = y * N + x;
                    }
                }
                if (y == bottom && x > left) x--;
                else if (x == left && y > top) y--;
                else if (y == top && x < right) x++;
                else y++;
            }
        }
        // A crowd everywhere: they make room for each other.
        if (open < 0) open = NearestOpenCell(Math.Min(N - 1, b.CellY + b.Def.Height) * N + b.CellX + b.Def.Width / 2);
        return CellCenter(open % N, open / N);
    }

    /// <summary>Room for a unit of this kind next to all others that walk, or fly, like it.</summary>
    private bool NobodyAt(FixVec2 at, EntityDef def)
    {
        for (int i = 0; i < SlotCount; i++)
        {
            Entity o = Entities[i];
            if (!o.Alive || !o.IsUnit || o.Def.Flying != def.Flying || o.Container != 0 || o.Def.IsShot || o.Def.IsLaunched || o.Def.IsMine) continue;
            Fix room = o.Def.Radius + def.Radius;
            if ((o.Pos - at).LengthSquared < room * room) return false;
        }
        return true;
    }

    /// <summary>More ground around this cell than a small hole between buildings and cliffs.</summary>
    private bool HasWayOut(int cell)
    {
        Span<int> hole = stackalloc int[60];
        int n = 1;
        hole[0] = cell;
        for (int k = 0; k < n; k++)
            for (int way = 0; way < 4; way++)
            {
                int next = hole[k] + (way == 0 ? 1 : way == 1 ? -1 : way == 2 ? N : -N);
                if (next < 0 || next >= N * N || Occupancy[next] != 0 || hole[..n].Contains(next)) continue;
                if (n == hole.Length) return true;
                hole[n++] = next;
            }
        return false;
    }

    /// <summary>Prefers cells on the same level, so nothing gets pushed off a cliff.</summary>
    private int NearestOpenCell(int cell)
    {
        if (Occupancy[cell] == 0) return cell;
        int same = NearestOpenCell(cell, 8, Map.Height[cell]);
        return same >= 0 ? same : NearestOpenCell(cell, N, -1) is >= 0 and var any ? any : cell;
    }

    private int NearestOpenCell(int cell, int maxRadius, int height)
    {
        int cx = cell % N, cy = cell / N;
        for (int r = 1; r < maxRadius; r++)
        {
            int best = -1, bestD = int.MaxValue;
            for (int y = Math.Max(0, cy - r); y <= Math.Min(N - 1, cy + r); y++)
                for (int x = Math.Max(0, cx - r); x <= Math.Min(N - 1, cx + r); x++)
                {
                    if (Math.Max(Math.Abs(x - cx), Math.Abs(y - cy)) != r || Occupancy[y * N + x] != 0) continue;
                    if (height >= 0 && Math.Abs(Map.Height[y * N + x] - height) >= 8) continue;
                    int d = (x - cx) * (x - cx) + (y - cy) * (y - cy);
                    if (d < bestD) { bestD = d; best = y * N + x; }
                }
            if (best >= 0) return best;
        }
        return -1;
    }

    // ---- Supply, tech, placement (also used by the UI and AI to explain a refusal) ----

    private void RecountSupply()
    {
        foreach (Player p in Players) { p.SupplyUsed = 0; p.SupplyCap = 0; }
        for (int i = 0; i < SlotCount; i++)
        {
            Entity e = Entities[i];
            if (!e.Alive || e.Owner < 0 || e.Phantom) continue;
            Player p = Players[e.Owner];
            if (e.IsUnit) p.SupplyUsed += Math.Max(e.Def.SupplyHalves, e.MorphTo == 0 ? 0 : Data.Entities[e.MorphTo].SupplyHalves);
            if (e.Complete) p.SupplyCap += e.Def.ProvidesHalves;
            foreach (int d in e.Def.Larvae ? e.TrainQueue : []) p.SupplyUsed += TrainSupply(Data.Entities[d]);
            if (e.Loaded) p.SupplyUsed += Data.Entities[e.Def.Trains[0]].SupplyHalves;
            if (e.TrainStarted) p.SupplyUsed += TrainSupply(Data.Entities[e.TrainQueue[0]]);
        }
        foreach (Player p in Players) p.SupplyCap = Math.Min(p.SupplyCap, MaxSupplyHalves);
    }

    private static int TrainSupply(EntityDef d) => d.SupplyHalves * d.Count;

    public bool HasTech(int player, EntityDef def)
    {
        foreach (int r in def.Requires) if (!Owns(player, r)) return false;
        return true;
    }

    /// <summary>Has a finished building of this kind, or one that it was upgraded into. It may be up in the air.</summary>
    public bool Owns(int player, int building)
    {
        for (int i = 0; i < SlotCount; i++)
        {
            Entity e = Entities[i];
            if (e.Alive && e.Owner == player && e.Complete && CountsAs(e.Def, building)) return true;
        }
        return false;
    }

    public bool CountsAs(EntityDef d, int building)
    {
        for (int i = d.Lands >= 0 ? d.Lands : d.Index; i >= 0; i = Data.Entities[i].From) if (i == building) return true;
        return false;
    }

    /// <summary>The add-on attached to a building, finished or not. Found by position, so an abandoned one can be taken over.</summary>
    public Entity? AddonOn(Entity b)
    {
        if (b.Def.Addons.Length == 0) return null;
        (int x, int y) = AddonSite(b);
        return x < N && Get(Occupancy[y * N + x]) is { } a && a.Def.AddonOf == b.Def.Index && a.Owner == b.Owner && a.CellX == x && a.CellY == y ? a : null;
    }

    /// <summary>Add-ons are 2x2 and stand to the right of the building, along its lower edge.</summary>
    public static (int X, int Y) AddonSite(Entity b) => (b.CellX + b.Def.Width, b.CellY + b.Def.Height - 2);

    public bool CanTrain(Entity b, EntityDef d) =>
        b.Complete && Array.IndexOf(b.Def.Trains, d.Index) >= 0 && HasTech(b.Owner, d) && (d.NeedsAddon < 0 || AddonOn(b) is { Complete: true } a && a.Def.Index == d.NeedsAddon)
        && (!d.IsMissile || !b.Loaded && b.TrainQueue.Count == 0)
        && !b.Unpowered && !b.Phantom && (b.IsUnit || b.Shift == 0) && (b.Def.Launches < 0 || Stock(b) + b.TrainQueue.Count < StatsOf(b).Hangar);

    // ---- Passengers ----

    public int CargoUsed(Entity carrier)
    {
        int used = 0;
        for (int i = 0; i < SlotCount; i++) if (Entities[i].Alive && Entities[i].Container == carrier.Id) used += Entities[i].Def.CargoSize;
        return used;
    }

    /// <summary>Bunkers only take infantry.</summary>
    public int Seats(Entity carrier) => carrier.Def.Cargo == 0 ? 0 : StatsOf(carrier).Cargo;

    public bool CanBoard(Entity e, Entity? carrier) =>
        carrier is { Complete: true, Def.Cargo: > 0, Disabled: false, Phantom: false } && !e.Phantom && !e.Burrowed && e.Shift == 0 && carrier != e && carrier.Owner == e.Owner && e.IsUnit && !e.Def.Flying && e.Def.CargoSize > 0 && e.MorphTo == 0
        && (carrier.IsUnit || e.Def.CargoSize == 1) && CargoUsed(carrier) + e.Def.CargoSize <= Seats(carrier);

    private void LetOut(Entity e, int cell)
    {
        e.Container = 0;
        e.Pos = e.PrevPos = CellCenter(cell % N, cell / N);
        Begin(e, default);
    }

    /// <summary>Everyone out, unless there is no ground close by.</summary>
    private void Unload(Entity carrier)
    {
        int cell = CellOf(carrier.Pos), open = NearestOpenCell(cell);
        if (Math.Max(Math.Abs(open % N - cell % N), Math.Abs(open / N - cell / N)) > 3) return;
        for (int i = 0; i < SlotCount; i++)
            if (Entities[i].Alive && Entities[i].Container == carrier.Id) LetOut(Entities[i], open);
    }

    public bool CanPlace(EntityDef def, int player, int cx, int cy)
    {
        if (cx < 1 || cy < 1 || cx + def.Width >= N || cy + def.Height >= N) return false;
        byte[] vision = Players[player].Vision;
        if (def.IsRefinery) return vision[cy * N + cx] != 0 && Get(Occupancy[cy * N + cx]) is { Def.IsGeyser: true } g && g.CellX == cx && g.CellY == cy;
        for (int y = cy; y < cy + def.Height; y++)
            for (int x = cx; x < cx + def.Width; x++)
                if (!CanPlaceOn(def, player, x, y)) return false;
        if (!Map.Buildable(cx, cy, def.Width, def.Height) || !HasPower(def, player, cx, cy)) return false;
        return !def.IsHq || !MineralWithin(def, cx, cy, 3);
    }

    /// <summary>One cell of a footprint: free, seen before, and with or without creep as the building needs it.
    /// Creep that the player does not see right now is no obstacle yet, or trying would give it away.</summary>
    public bool CanPlaceOn(EntityDef def, int player, int x, int y)
    {
        int c = y * N + x;
        byte seen = Players[player].Vision[c];
        return Occupancy[c] == 0 && !Map.Wall[c] && !Map.Ramp[c] && (seen != 0 || def.IsHq)
            && (NeedsCreep(def) ? Creep[c] : !Creep[c] || seen != 2 || Data.Factions[def.Faction].Creep);
    }

    public bool MineralWithin(EntityDef def, int cx, int cy, int margin)
    {
        for (int y = Math.Max(0, cy - margin); y < Math.Min(N, cy + def.Height + margin); y++)
            for (int x = Math.Max(0, cx - margin); x < Math.Min(N, cx + def.Width + margin); x++)
                if (Get(Occupancy[y * N + x]) is { } e && (e.IsResource || e.Def.IsRefinery)) return true;
        return false;
    }

    /// <summary>Can this player's workers harvest here? Springs need a finished refinery on top first.</summary>
    /// <summary>Can workers trained here be sent straight to work there? A refinery may still be under construction.</summary>
    public bool CanRallyWorkers(Entity b, Entity? t) =>
        (Harvestable(t, b.Owner) || t is { Def.IsRefinery: true } && t.Owner == b.Owner) && Array.Exists(b.Def.Trains, d => Data.Entities[d].IsWorker);

    public static bool Harvestable(Entity? t, int player) =>
        t is { IsResource: true, Def.IsGeyser: false } || t is { Def.IsRefinery: true, Complete: true } && t.Owner == player;

    // ---- Commands ----

    private readonly List<Entity> _group = [];

    private void Apply(Command c)
    {
        Player p = Players[c.Player];
        if (c.Type is CommandType.Resign or CommandType.Leave) { p.Resigned = true; return; }
        if (c.Type == CommandType.CallPet) { Call(c.Player, c.Def, Clamp(c.Pos)); return; }
        if (c.Type == CommandType.Upgrade)
        {
            if (c.Def <= 0 || c.Def >= Data.Entities.Length) return;
            foreach (int id in c.Units) if (Get(id) is { } e && e.Owner == c.Player) Upgrade(p, e, Data.Entities[c.Def]);
            return;
        }
        if (c.Type == CommandType.Cast) { Cast(c); return; }
        if (c.Type is CommandType.Research or CommandType.CancelResearch)
        {
            foreach (int id in c.Units)
            {
                if (Get(id) is not { IsBuilding: true } lab || lab.Owner != c.Player) continue;
                if (c.Type == CommandType.CancelResearch) StopResearch(lab, true);
                else if ((uint)c.Def < Data.Upgrades.Length) Research(p, lab, Data.Upgrades[c.Def]);
            }
            return;
        }
        if (c.Type is CommandType.CancelBuild)
        {
            foreach (int id in c.Units) if (Get(id) is { MorphTo: not 0 } e && e.Owner == c.Player) CancelMorph(p, e);
                else if (Get(id) is { IsBuilding: true, Complete: false } b && b.Owner == c.Player) ApplyBuilding(p, b, c);
            return;
        }
        if (c.Type is CommandType.Lift or CommandType.Dig)
        {
            foreach (int id in c.Units)
            {
                if (Get(id) is not { IsBuilding: true } b || b.Owner != c.Player) continue;
                if (c.Type == CommandType.Lift) Lift(b);
                else if (CanDig(b)) { Dig(b, c.CellX, c.CellY); return; }
            }
            return;
        }
        if (c.Type is CommandType.Train or CommandType.CancelTrain or CommandType.Rally)
        {
            foreach (int id in c.Units)
                if (Get(id) is { } b && b.Owner == c.Player && (b.IsBuilding || b.Def.Launches >= 0 && c.Type != CommandType.Rally)) ApplyBuilding(p, b, c);
            return;
        }

        _group.Clear();
        foreach (int id in c.Units)
            if (Get(id) is { Roams: true, Container: 0, MorphTo: 0, Burrowed: false, Forming: false, Def: { IsMine: false, IsLaunched: false } } u && u.Owner == c.Player && !_group.Contains(u)) _group.Add(u);
        if (c.Type == CommandType.Unload)
            foreach (int id in c.Units) if (Get(id) is { IsBuilding: true, Def.Cargo: > 0 } bunker && bunker.Owner == c.Player) Unload(bunker);
        if (_group.Count == 0) return;
        Entity? target = Get(c.Target);
        FixVec2 pos = Clamp(c.Pos);
        // Whoever is dug in stays where it is.
        if (c.Type is CommandType.Move or CommandType.AttackMove or CommandType.Patrol or CommandType.Load) _group.RemoveAll(e => e.Def.SpeedPerTick == Fix.Zero);
        if (_group.Count == 0) return;

        switch (c.Type)
        {
            case CommandType.Move:
            case CommandType.AttackMove:
            case CommandType.Patrol:
                // A click on one of your own means: go with it.
                if (c.Type == CommandType.Move && target is { IsUnit: true, Container: 0, Def.IsMine: false } && Allied(c.Player, target.Owner))
                {
                    foreach (Entity e in _group) if (e != target) Give(e, new Order { Type = OrderType.Move, Target = target.Id, Goal = target.Pos, Slot = target.Pos }, c.Queued);
                    break;
                }
                GroupMove(pos, c.Type switch { CommandType.Move => OrderType.Move, CommandType.Patrol => OrderType.Patrol, _ => OrderType.AttackMove }, c.Queued, Clamp(c.To));
                break;
            case CommandType.Attack:
                if (target == null || !Attackable(c.Player, target) || !IsVisible(c.Player, target)) return;
                foreach (Entity e in _group)
                    if (CanHit(e, target)) Give(e, new Order { Type = OrderType.Attack, Target = target.Id }, c.Queued);
                // Whoever cannot hurt the target goes along with the others.
                _group.RemoveAll(e => CanHit(e, target) || e.Def.SpeedPerTick == Fix.Zero);
                if (_group.Count > 0) GroupMove(target.Pos, OrderType.Move, c.Queued);
                break;
            case CommandType.Load:
                foreach (Entity e in _group)
                    if (CanBoard(e, target) || CanEnter(e, target)) Give(e, new Order { Type = OrderType.Load, Target = target!.Id }, c.Queued);
                break;
            case CommandType.Unload:
                foreach (Entity e in _group)
                    if (e.Def.Cargo > 0) Give(e, new Order { Type = OrderType.Unload, Goal = pos, Slot = pos }, c.Queued);
                break;
            case CommandType.Stop:
                foreach (Entity e in _group) { Give(e, default, false); if (e.Def.Launches >= 0) CallHome(e); }
                break;
            case CommandType.Recharge:
                foreach (Entity e in _group)
                    if (CanRecharge(e, target)) Give(e, new Order { Type = OrderType.Recharge, Target = target!.Id, Goal = target.Pos }, c.Queued);
                break;
            case CommandType.Land:
                // One place is for one building.
                if (_group.Find(e => e.Aloft) is { } ship && CanPlace(Data.Entities[ship.Def.Lands], c.Player, c.CellX, c.CellY))
                    Give(ship, new Order { Type = OrderType.Land, CellX = c.CellX, CellY = c.CellY, Goal = SiteCenter(ship.Def, c.CellX, c.CellY) }, c.Queued);
                break;
            case CommandType.Hold:
                foreach (Entity e in _group) Give(e, new Order { Type = OrderType.Hold }, c.Queued);
                break;
            case CommandType.Gather:
                foreach (Entity e in _group)
                    if (e.Def.IsWorker && !e.Phantom) Give(e, new Order { Type = OrderType.Gather, Target = Harvestable(target, c.Player) ? target!.Id : e.Order.Type == OrderType.Gather ? e.Order.Target : 0 }, c.Queued);
                break;
            case CommandType.Resume:
                if (target is not { IsBuilding: true, Complete: false } || target.Owner != c.Player) return;
                foreach (Entity e in _group)
                    if (e.Def.IsWorker && !e.Phantom && e.Def.Faction == target.Def.Faction) { Give(e, new Order { Type = OrderType.Build, Target = target.Id, Goal = target.Pos }, c.Queued); break; }
                break;
            case CommandType.Build:
                if (c.Def < 0 || c.Def >= Data.Entities.Length) return;
                EntityDef def = Data.Entities[c.Def];
                if (def.Kind != EntityKind.Building || def.AddonOf >= 0 || def.From >= 0 || !HasTech(c.Player, def) || !CanPlace(def, c.Player, c.CellX, c.CellY)) return;
                Entity? builder = null;
                Fix best = Fix.Zero;
                FixVec2 site = SiteCenter(def, c.CellX, c.CellY);
                foreach (Entity e in _group)
                {
                    // A worker taken from an enemy still builds what it knows.
                    if (!e.Def.IsWorker || e.Phantom || e.Def.Faction != def.Faction || Array.IndexOf(Data.Factions[def.Faction].Basic, c.Def) < 0 && Array.IndexOf(Data.Factions[def.Faction].Advanced, c.Def) < 0) continue;
                    Fix d = (e.Pos - site).LengthSquared;
                    if (builder == null || d < best) { builder = e; best = d; }
                }
                if (builder != null)
                    Give(builder, new Order { Type = OrderType.Build, Def = c.Def, CellX = c.CellX, CellY = c.CellY, Goal = site }, c.Queued);
                break;
        }
    }

    public static FixVec2 SiteCenter(EntityDef d, int cx, int cy) =>
        new(Fix.FromInt(cx) + Fix.FromInt(d.Width) / Fix.FromInt(2), Fix.FromInt(cy) + Fix.FromInt(d.Height) / Fix.FromInt(2));

    private FixVec2 Clamp(FixVec2 p)
    {
        Fix lo = Fix.One, hi = Fix.FromInt(N - 1);
        return new FixVec2(Fix.Max(lo, Fix.Min(hi, p.X)), Fix.Max(lo, Fix.Min(hi, p.Y)));
    }

    private void ApplyBuilding(Player p, Entity b, Command c)
    {
        switch (c.Type)
        {
            case CommandType.Train:
                if (c.Def <= 0 || c.Def >= Data.Entities.Length) return;
                EntityDef d = Data.Entities[c.Def];
                if (!CanTrain(b, d) || !p.CanAfford(d) || b.MorphTo != 0 && !b.Def.Larvae) return;
                if (b.Def.Larvae)
                {
                    // Eggs take their supply right away.
                    if (b.Larvae == 0 || b.TrainQueue.Count >= MaxEggs || TrainSupply(d) > 0 && p.SupplyUsed + TrainSupply(d) > p.SupplyCap) return;
                    b.Larvae--;
                    b.Eggs.Add(0);
                    p.SupplyUsed += TrainSupply(d);
                }
                else if (b.TrainQueue.Count >= MaxQueue) return;
                p.Pay(d);
                b.TrainQueue.Add(c.Def);
                break;
            case CommandType.CancelTrain:
                if (b.TrainQueue.Count == 0) return;
                int last = b.TrainQueue.Count - 1;
                EntityDef cancelled = Data.Entities[b.TrainQueue[last]];
                p.Minerals += cancelled.Cost;
                p.Gas += cancelled.Gas;
                b.TrainQueue.RemoveAt(last);
                if (b.Def.Larvae)
                {
                    b.Eggs.RemoveAt(last);
                    b.Larvae = Math.Min(MaxLarvae, b.Larvae + 1);
                    p.SupplyUsed -= TrainSupply(cancelled);
                    break;
                }
                if (last == 0) { b.TrainStarted = false; b.TrainProgress = 0; }
                break;
            case CommandType.CancelBuild:
                if (b.Complete) return;
                if (b.Dug) { Remove(b); break; }   // it was free, and nobody turned into it
                p.Minerals += b.Def.Cost * 3 / 4;
                p.Gas += b.Def.Gas * 3 / 4;
                FixVec2 at = b.Pos;
                Remove(b);
                // Where the worker turned into the building, it turns back.
                if (Data.Factions[b.Def.Faction] is { BuilderStays: false, WarpsIn: false } f) SpawnNear(Data.Entities[f.Worker], p.Id, at);
                break;
            case CommandType.Rally:
                // On itself: no rally at all. On a resource: that is for the workers, and fighters from the same place keep theirs.
                bool both = b.Def.Larvae;
                if (c.Target == b.Id) { b.HasRally = false; b.RallyTarget = 0; }
                else if (CanRallyWorkers(b, Get(c.Target)))
                {
                    b.RallyTarget = c.Target;
                    b.HasRally &= both;
                }
                else
                {
                    b.HasRally = true;
                    b.Rally = Clamp(c.Pos);
                    if (!both) b.RallyTarget = 0;
                }
                break;
        }
    }

    /// <summary>Turns a building or unit into a better one, or starts an add-on next to a building.</summary>
    private void Upgrade(Player p, Entity e, EntityDef d)
    {
        if (!e.Complete || e.MorphTo != 0 || e.Research != 0 || e.Burrowed || e.Aloft || e.Shift > 0 || e.Disabled || e.Phantom || !p.Has(d.NeedsUpgrade) || e.Container != 0 || !p.CanAfford(d) || !HasTech(p.Id, d) || e.TrainQueue.Count > 0 && !e.Def.Larvae) return;
        if (d.AddonOf >= 0)
        {
            if (!CanAddOn(e, d)) return;
            p.Pay(d);
            (int x, int y) = AddonSite(e);
            Entity site = PlaceStatic(d, p.Id, x, y, false);
            site.Hp = d.MaxHp / Fix.FromInt(10);
            return;
        }
        if (Array.IndexOf(e.Def.UpgradesTo, d.Index) < 0) return;
        int more = e.IsUnit ? Math.Max(0, d.SupplyHalves - e.Def.SupplyHalves) : 0;
        if (more > 0 && p.SupplyUsed + more > p.SupplyCap) return;
        p.Pay(d);
        p.SupplyUsed += more;
        e.OrderQueue.Clear();
        Begin(e, default);
        e.MorphTo = d.Index;
        e.MorphProgress = 0;
    }

    /// <summary>Is there room for this add-on, and none attached yet?</summary>
    public bool CanAddOn(Entity b, EntityDef d)
    {
        (int x, int y) = AddonSite(b);
        return b.Complete && b.Shift == 0 && b.Def.Index == d.AddonOf && AddonOn(b) == null && CanPlace(d, b.Owner, x, y);
    }

    private void CancelMorph(Player p, Entity e)
    {
        EntityDef d = Data.Entities[e.MorphTo];
        p.Minerals += d.Cost * 3 / 4;
        p.Gas += d.Gas * 3 / 4;
        e.MorphTo = e.MorphProgress = 0;
    }

    /// <summary>True while it is still changing.</summary>
    private bool Morph(Entity e)
    {
        if (e.MorphTo == 0) return false;
        EntityDef d = Data.Entities[e.MorphTo];
        if (++e.MorphProgress < d.BuildTicks) return true;
        e.Hp += d.MaxHp - e.Def.MaxHp;   // damage taken stays
        e.Shield += d.MaxShield - e.Def.MaxShield;
        e.Def = d;
        e.MorphTo = e.MorphProgress = 0;
        Events.Add(new SimEvent { Type = e.IsUnit ? SimEventType.Spawn : SimEventType.BuildingDone, Entity = e.Id, Owner = e.Owner, Def = d, From = e.Pos, To = e.Pos });
        return false;
    }

    private void Give(Entity e, Order o, bool queued)
    {
        if (queued && e.Order.Type != OrderType.None)
        {
            if (e.OrderQueue.Count < 16) e.OrderQueue.Add(o);
            return;
        }
        e.OrderQueue.Clear();
        Begin(e, o);
    }

    private static void Begin(Entity e, Order o)
    {
        e.Order = o;
        e.Target = e.Foe = e.Windup = e.MineTimer = e.StuckCount = e.Charge = 0;
        e.StuckPos = e.Pos;
        e.Inside = false;
    }

    private void NextOrder(Entity e)
    {
        bool wasBuilding = e.Order.Type == OrderType.Build;
        int refinery = wasBuilding && Get(e.Order.Target) is { Def.IsRefinery: true, Complete: true } r ? r.Id : 0;
        if (e.OrderQueue.Count > 0)
        {
            Order o = e.OrderQueue[0];
            e.OrderQueue.RemoveAt(0);
            Begin(e, o);
        }
        else if (e.Order is { Type: OrderType.Patrol } o)   // turn around
            Begin(e, o with { Goal = o.Home, Slot = o.HomeSlot, Home = o.Goal, HomeSlot = o.Slot });
        else Begin(e, wasBuilding ? new Order { Type = OrderType.Gather, Target = refinery } : default);
    }

    /// <summary>Gives each unit a place in a square block around the goal, keeping left units left and front units front.
    /// Patrols keep the same block at their other point, so everybody shares one way there and one back.</summary>
    private void GroupMove(FixVec2 goal, OrderType type, bool queued, FixVec2 other = default)
    {
        bool walks = !_group.TrueForAll(e => e.Def.Flying);
        goal = Open(goal);
        if (type == OrderType.Patrol) other = Open(other);
        int n = _group.Count, cols = (int)Fix.ISqrt((ulong)(n - 1)) + 1;
        Fix spacing = Fix.Zero;
        foreach (Entity e in _group) spacing = Fix.Max(spacing, e.Def.Radius);
        spacing = spacing * Fix.FromMilli(2200);
        Fix radius = spacing * Fix.FromInt(cols) * Half;
        _group.Sort((a, b) => a.Pos.Y != b.Pos.Y ? a.Pos.Y.CompareTo(b.Pos.Y) : a.Id.CompareTo(b.Id));
        int rows = (n + cols - 1) / cols;
        for (int r = 0; r < rows; r++)
        {
            int start = r * cols, count = Math.Min(cols, n - start);
            _group.Sort(start, count, ByX);
            for (int k = 0; k < count; k++)
            {
                var offset = new FixVec2(spacing * (Fix.FromInt(2 * k - count + 1) * Half), spacing * (Fix.FromInt(2 * r - rows + 1) * Half));
                Entity e = _group[start + k];
                var order = new Order { Type = type, Goal = goal, Slot = Place(e, goal, offset), GroupRadius = radius };
                if (type == OrderType.Patrol) (order.Home, order.HomeSlot) = (other, Place(e, other, offset));
                Give(e, order, queued);
            }
        }

        FixVec2 Open(FixVec2 at)
        {
            if (!walks) return at;
            int open = NearestOpenCell(CellOf(at));
            return open == CellOf(at) ? at : CellCenter(open % N, open / N);
        }
        FixVec2 Place(Entity e, FixVec2 middle, FixVec2 offset)
        {
            FixVec2 slot = Clamp(middle + offset);
            return !e.Def.Flying && (Occupancy[CellOf(slot)] != 0 || !LineClear(middle, slot, 0)) ? middle : slot;
        }
    }

    private static readonly IComparer<Entity> ByX =
        Comparer<Entity>.Create((a, b) => a.Pos.X != b.Pos.X ? a.Pos.X.CompareTo(b.Pos.X) : a.Id.CompareTo(b.Id));

    // ---- Vision and victory ----

    private void UpdateVision()
    {
        foreach (Player p in Players)
            for (int i = 0; i < p.Vision.Length; i++) if (p.Vision[i] == 2) p.Vision[i] = 1;
        for (int i = 0; i < SlotCount; i++)
        {
            Entity e = Entities[i];
            if (!e.Alive || e.Owner < 0 || e.Container != 0) continue;
            int c = CellOf(e.Pos), sight = e.Blind ? 2 : StatsOf(e).Sight, level = e.Def.Flying ? 255 : _level[c];
            Look(Players[e.Owner].Vision, c, sight, level);
            for (int p = 0; p < Players.Length; p++) if ((e.Parasites & 1 << p) != 0) Look(Players[p].Vision, c, sight, level);
        }
        foreach (Zone z in Zones) if (z.Type == ZoneType.Scan) Look(Players[z.Owner].Vision, CellOf(z.Pos), (int)(z.Radius.Raw >> Fix.Shift), 255);
        for (int i = 0; i < SlotCount; i++) if (Entities[i] is { Alive: true } e && e.Hides) e.Detected = Detectors(e);

        void Look(byte[] v, int c, int s, int level)
        {
            int cx = c % N, cy = c / N;
            for (int dy = -s; dy <= s; dy++)
            {
                int y = cy + dy;
                if ((uint)y >= N) continue;
                int w = (int)Fix.ISqrt((ulong)(s * s - dy * dy));
                int x0 = Math.Max(0, cx - w), x1 = Math.Min(N - 1, cx + w);
                // High ground cannot be seen from below, only from the air.
                for (int x = x0; x <= x1; x++) if (_level[y * N + x] <= level) v[y * N + x] = 2;
            }
        }
    }

    public bool IsVisible(int player, Entity e)
    {
        if (Allied(player, e.Owner)) return true;
        if (player < 0) return !e.Inside;   // a pet smells everybody
        if (e.Inside || e.Hidden && (e.Detected & Players[player].Allies) == 0) return false;
        byte[] v = Players[player].Vision;
        if (e.Roams) return v[CellOf(e.Pos)] == 2;
        for (int y = 0; y < e.Def.Height; y++)
            for (int x = 0; x < e.Def.Width; x++)
                if (v[(e.CellY + y) * N + e.CellX + x] == 2) return true;
        return false;
    }

    /// <summary>Whose detectors are close enough to see this hidden unit, one bit per player.</summary>
    private int Detectors(Entity hidden)
    {
        int mask = 0;
        foreach (Zone z in Zones) if (z.Type == ZoneType.Scan && (z.Pos - hidden.Pos).LengthSquared <= z.Radius * z.Radius) mask |= 1 << z.Owner;
        for (int i = 0; i < SlotCount; i++)
        {
            Entity e = Entities[i];
            if (!e.Alive || e.Owner < 0 || !e.Def.Detector && !BoonOf(e).Detects || e.Blind || !e.Complete || e.MorphTo != 0 || e.Disabled || e.Unpowered || e.Phantom || e.Container != 0 || (mask & 1 << e.Owner) != 0) continue;
            Fix reach = Fix.FromInt(e.IsBuilding ? BuildingDetection : StatsOf(e).Sight);
            if ((e.Pos - hidden.Pos).LengthSquared <= reach * reach) mask |= 1 << e.Owner;
        }
        return mask;
    }

    private void CheckWinner()
    {
        if (Winner != -1 || !_hadBuildings) return;
        int alive = 0, last = -2;   // sides, and a player of the last one
        foreach (Player p in Players)
        {
            bool any = false;
            for (int i = 0; i < SlotCount && !any && !p.Resigned; i++) any = Entities[i].Alive && Entities[i].Owner == p.Id && Entities[i].IsBuilding;
            if (!any && !p.Defeated)
            {
                p.Defeated = true;
                Events.Add(new SimEvent { Type = SimEventType.Eliminated, Owner = p.Id, Def = Data.Entities[Data.Factions[p.Faction].Hq] });
            }
            any &= !p.Defeated;
            if (any && (last < 0 || !Allied(last, p.Id))) alive++;
            if (any) last = p.Id;
        }
        if (alive <= 1) { Winner = last; return; }
        // The others go on without the units of those who are out.
        for (int i = 0; i < SlotCount; i++) if (Entities[i].Alive && Entities[i].Owner >= 0 && Players[Entities[i].Owner].Defeated) Remove(Entities[i]);
    }

    private readonly bool _hadBuildings;

    public ulong Hash()
    {
        StateHash h = StateHash.Create();
        h.Add(Tick); h.Add((long)Rng.State); h.Add(Winner);
        foreach (Player p in Players) { h.Add(p.Handicap); h.Add(p.Minerals); h.Add(p.Gas); h.Add(p.SupplyUsed); h.Add(p.SupplyCap); foreach (int l in p.Levels) h.Add(l); }
        foreach (Zone z in Zones) { h.Add((long)z.Type); h.Add(z.Owner); h.Add(z.Left); h.Add(z.Pos); h.Add(z.Caller); }
        foreach (Shell s in Shells) { h.Add(s.Shooter); h.Add(s.Target); h.Add(s.Owner); h.Add(s.Def); h.Add(s.Left); h.Add(s.From); h.Add(s.At); h.Add((s.Harmless ? 1 : 0) | (s.Air ? 2 : 0) | (s.Bounced ? 4 : 0)); h.Add(s.Power); h.Add(s.Jumps); h.Add(s.Last); }
        HashCreep(ref h);
        HashPets(ref h);
        for (int i = 0; i < SlotCount; i++)
        {
            Entity e = Entities[i];
            if (!e.Alive) continue;
            h.Add(e.Id); h.Add(e.Owner); h.Add(e.Def.Index); h.Add(e.Pos); h.Add(e.Hp);
            h.Add((long)e.Order.Type); h.Add(e.Order.Slot); h.Add(e.Order.HomeSlot); h.Add(e.Order.Target); h.Add(e.OrderQueue.Count);
            h.Add(e.Target); h.Add(e.Foe); h.Add(e.Cooldown); h.Add(e.Windup); h.Add(e.Carry); h.Add(e.CarryGas ? 1 : 0); h.Add(e.Inside ? 1 : 0); h.Add(e.Container); h.Add(e.MorphTo); h.Add(e.MorphProgress); h.Add(e.Larvae); h.Add(e.LarvaTimer); foreach (int egg in e.Eggs) h.Add(egg); h.Add(e.MineTimer);
            h.Add(e.Progress); h.Add(e.Complete ? 1 : 0); h.Add(e.TrainQueue.Count); h.Add(e.TrainProgress); h.Add(e.Amount); h.Add(e.Miner); h.Add(e.Exit); h.Add(e.Dug ? 1 : 0);
            h.Add(e.HasRally ? 1 : 0); h.Add(e.Rally); h.Add(e.RallyTarget);
            h.Add(e.Energy); h.Add(e.Matrix); h.Add(e.Stim); h.Add(e.Lockdown); h.Add(e.Ensnare); h.Add(e.Plague); h.Add(e.Irradiate); h.Add(e.MatrixTime); h.Add(e.AcidTime); h.Add(e.Acid);
            h.Add(e.Shift); h.Add(e.Parasites); h.Add(e.Detected); h.Add(e.Mines); h.Add(e.Life); h.Add(e.Research); h.Add(e.ResearchProgress); h.Add(e.BillMinerals); h.Add(e.BillGas);
            h.Add((e.Cloaked ? 1 : 0) | (e.Burrowed ? 2 : 0) | (e.Blind ? 4 : 0) | (e.Loaded ? 8 : 0) | (e.Phantom ? 16 : 0) | (e.Veiled ? 32 : 0) | (e.Forming ? 64 : 0) | (e.Unpowered ? 128 : 0));
            h.Add(e.Shield); h.Add(e.Stasis); h.Add(e.Stun); h.Add(e.Charge); h.Add(e.Mother); h.Add(e.Pass); h.Add(e.Way); h.Add(e.Ammo);
            h.Add(e.Grudge); h.Add(e.Anger); h.Add(e.Shell); h.Add(e.Revived ? 1 : 0);
            HashSkills(ref h, e);
        }
        return h.Value;
    }
}
