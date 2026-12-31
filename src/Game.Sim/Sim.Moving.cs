using System;

namespace Game.Sim;

// Buildings that go somewhere else, buildings that burn, and tunnels that take units somewhere else.
// Numbers and the order in which things happen are those of Brood War.
public sealed partial class Sim
{
    /// <summary>How long it takes to get off the ground, and to settle down again.</summary>
    public const int LiftTicks = 42;
    private static readonly Fix BurnPerTick = Fix.FromRaw(5120);

    // ---- Buildings in the air ----

    /// <summary>Whoever works stays on the ground.</summary>
    public bool CanLift(Entity b) =>
        b is { Alive: true, IsBuilding: true, Complete: true, MorphTo: 0, Research: 0, Shift: 0, Def.Lifts: >= 0 } && b.TrainQueue.Count == 0 && AddonOn(b) is not { Complete: false };

    /// <summary>The add-on stays behind. From now on the building is a flyer that happens to be a building.</summary>
    private void Lift(Entity b)
    {
        if (!CanLift(b)) return;
        FillFootprint(b, 0);
        b.Def = Data.Entities[b.Def.Lifts];
        StarveCreep(b);
        b.HasRally = false;
        b.RallyTarget = 0;
        b.Shift = LiftTicks;
        b.OrderQueue.Clear();
        Begin(b, default);
        Events.Add(new SimEvent { Type = SimEventType.Lifted, Entity = b.Id, Owner = b.Owner, Def = b.Def, From = b.Pos, To = b.Pos });
    }

    /// <summary>Flies to its new place and settles down there, if that is still free.</summary>
    private void Land(Entity b)
    {
        ref Order o = ref b.Order;
        EntityDef d = Data.Entities[b.Def.Lands];
        FixVec2 site = SiteCenter(d, o.CellX, o.CellY);
        if ((site - b.Pos).LengthSquared > Fix.FromMilli(5)) { Steer(b, site, site, Fix.Zero, 0); return; }
        if (!CanPlace(d, b.Owner, o.CellX, o.CellY))
        {
            Events.Add(new SimEvent { Type = SimEventType.BuildFailed, Entity = b.Id, Owner = b.Owner, Def = d, From = b.Pos, To = site });
            NextOrder(b);
            return;
        }
        b.Pos = site;
        b.CellX = o.CellX; b.CellY = o.CellY;
        b.Def = d;
        b.Shift = LiftTicks;
        b.OrderQueue.Clear();
        Begin(b, default);
        FillFootprint(b, b.Id);
        FeedCreep(b);
        Events.Add(new SimEvent { Type = SimEventType.Landed, Entity = b.Id, Owner = b.Owner, Def = d, From = site, To = site });
    }

    /// <summary>The building an add-on belongs to. Without one it does nothing, until another of the same kind comes down next to it.</summary>
    private Entity? HostOf(Entity addon) =>
        addon.CellX > 0 && Get(Occupancy[addon.CellY * N + addon.CellX - 1]) is { } h && h.Def.Index == addon.Def.AddonOf && h.Owner == addon.Owner && AddonSite(h) == (addon.CellX, addon.CellY) ? h : null;

    // ---- Fire ----

    /// <summary>Badly damaged buildings of one faction burn down unless somebody repairs them.</summary>
    public bool Burns(Entity e) => e is { IsBuilding: true, Complete: true } && Data.Factions[e.Def.Faction].Burns && e.Hp + e.Hp + e.Hp <= e.Def.MaxHp;

    // ---- Tunnels ----

    /// <summary>Has only one end so far.</summary>
    public bool CanDig(Entity t) => t is { Alive: true, Complete: true, Def.IsTunnel: true } && Get(t.Exit) == null;

    /// <summary>Starts the other end. It costs nothing and grows by itself.</summary>
    private void Dig(Entity t, int cx, int cy)
    {
        if (!CanDig(t) || !CanPlace(t.Def, t.Owner, cx, cy)) return;
        Entity end = PlaceStatic(t.Def, t.Owner, cx, cy, false);
        end.Hp = t.Def.MaxHp / Fix.FromInt(10);
        end.Dug = true;
        end.Exit = t.Id;
        t.Exit = end.Id;
    }

    public bool CanEnter(Entity e, Entity? t) =>
        t is { Complete: true, Def.IsTunnel: true } && t.Owner == e.Owner && Get(t.Exit) is { Complete: true }
        && e is { IsUnit: true, Container: 0, Burrowed: false, MorphTo: 0, Phantom: false, Def: { Flying: false, IsMine: false, IsLaunched: false } } && e.Def.SpeedPerTick != Fix.Zero;

    /// <summary>In at one end, out at the other in the same moment.</summary>
    private void Crawl(Entity e, Entity t)
    {
        if (!CanEnter(e, t)) { NextOrder(e); return; }
        if (EdgeDistance(e, t) > Reach) { Chase(e, t); return; }
        // Out on the side that faces the middle of the map, one next to the other.
        Entity end = Get(t.Exit)!;
        int x = Math.Clamp(end.CellX - 1 + e.Slot % (end.Def.Width + 2), 0, N - 1), y = end.CellY > N / 2 ? end.CellY - 1 : end.CellY + end.Def.Height;
        int cell = y * N + x, open = NearestOpenCell(cell);
        if (Math.Max(Math.Abs(open % N - x), Math.Abs(open / N - y)) > 4) return;   // walled in: wait
        FixVec2 from = e.Pos;
        e.Pos = e.PrevPos = CellCenter(open % N, open / N);
        Events.Add(new SimEvent { Type = SimEventType.Tunneled, Entity = e.Id, Target = end.Id, Owner = e.Owner, Def = e.Def, From = from, To = e.Pos });
        NextOrder(e);
    }
}
