using System;

namespace Game.Sim;

// Creep, called Gloom in the game: the living ground that one faction needs under its buildings and that nobody else can
// build on. Reach, pace and the order in which cells come and go are those of Brood War.
public sealed partial class Sim
{
    /// <summary>A source reaches 10 cells to each side and 6.25 up and down.</summary>
    private const int CreepX = 10, CreepY = 7, CreepTicks = 16;

    /// <summary>Per cell.</summary>
    public readonly bool[] Creep;
    /// <summary>Creep that no building keeps alive any more. It withdraws cell by cell.</summary>
    private readonly bool[] _receding;
    private int _recedingCount, _recedeTimer;

    private bool HoldsCreep(Entity e) => e.Alive && e.IsBuilding && !e.Aloft && Data.Factions[e.Def.Faction].Creep;
    private static bool Spreads(Entity e) => e.Def.SpreadsCreep && e.Complete;

    /// <summary>Everything except the headquarters and the refinery, which may stand anywhere, and what was taken from others.</summary>
    public bool NeedsCreep(EntityDef d) => d.Faction >= 0 && Data.Factions[d.Faction].Creep && !d.IsHq && !d.IsRefinery && d.FormOf < 0;

    private bool CanHaveCreep(int cell) => !Map.Wall[cell] && !Map.Ramp[cell];

    /// <summary>Inside the area that this building feeds: an ellipse for a source, its own footprint for the rest.</summary>
    private static bool Feeds(Entity e, int x, int y)
    {
        if (x >= e.CellX && x < e.CellX + e.Def.Width && y >= e.CellY && y < e.CellY + e.Def.Height) return true;
        if (!Spreads(e)) return false;
        int dx = 2 * x + 1 - 2 * e.CellX - e.Def.Width, dy = 2 * y + 1 - 2 * e.CellY - e.Def.Height;   // in half cells
        return dx * dx * 25 + dy * dy * 64 <= 4 * CreepX * CreepX * 25;
    }

    private (int X0, int Y0, int X1, int Y1) CreepArea(Entity e)
    {
        int cx = e.CellX + e.Def.Width / 2, cy = e.CellY + e.Def.Height / 2;
        return (Math.Max(0, cx - CreepX - 1), Math.Max(0, cy - CreepY - 1), Math.Min(N - 1, cx + CreepX + 1), Math.Min(N - 1, cy + CreepY + 1));
    }

    private int CreepAround(int cell)
    {
        int cx = cell % N, cy = cell / N, n = 0;
        for (int y = Math.Max(0, cy - 1); y <= Math.Min(N - 1, cy + 1); y++)
            for (int x = Math.Max(0, cx - 1); x <= Math.Min(N - 1, cx + 1); x++)
                if (Creep[y * N + x] && y * N + x != cell) n++;
        return n;
    }

    private void SetReceding(int cell, bool on)
    {
        if (_receding[cell] == on) return;
        _receding[cell] = on;
        _recedingCount += on ? 1 : -1;
    }

    /// <summary>A building starts to feed the creep in its area, which stops withdrawing there.</summary>
    private void FeedCreep(Entity e)
    {
        if (!HoldsCreep(e)) return;
        (int x0, int y0, int x1, int y1) = CreepArea(e);
        for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) if (_receding[y * N + x] && Feeds(e, x, y)) SetReceding(y * N + x, false);
    }

    /// <summary>A building is gone: what no other building feeds starts to withdraw.</summary>
    private void StarveCreep(Entity gone)
    {
        if (!Data.Factions[gone.Def.Faction].Creep) return;
        (int x0, int y0, int x1, int y1) = CreepArea(gone);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                if (Creep[y * N + x] && Feeds(gone, x, y) && !IsFed(x, y)) SetReceding(y * N + x, true);
    }

    private bool IsFed(int x, int y)
    {
        for (int i = 0; i < SlotCount; i++) if (HoldsCreep(Entities[i]) && Feeds(Entities[i], x, y)) return true;
        return false;
    }

    /// <summary>A finished headquarters or refinery makes its own first cells, with a rim around a headquarters.</summary>
    private void SeedCreep(Entity e)
    {
        if (!HoldsCreep(e)) return;
        FeedCreep(e);
        if (NeedsCreep(e.Def)) return;
        int rx = e.Def.IsHq ? 2 : 0, ry = e.Def.IsHq ? 1 : 0, x0 = e.CellX - rx, y0 = e.CellY - ry, x1 = e.CellX + e.Def.Width - 1 + rx, y1 = e.CellY + e.Def.Height - 1 + ry;
        for (int y = Math.Max(0, y0); y <= Math.Min(N - 1, y1); y++)
            for (int x = Math.Max(0, x0); x <= Math.Min(N - 1, x1); x++)
                if (!(rx > 0 && (x == x0 || x == x1) && (y == y0 || y == y1)) && (Occupancy[y * N + x] == 0 || Occupancy[y * N + x] == e.Id) && CanHaveCreep(y * N + x)) Creep[y * N + x] = true;
    }

    /// <summary>All of it at once, for buildings that are there from the start.</summary>
    private void SpreadCreepCompletely(Entity e)
    {
        if (!HoldsCreep(e)) return;
        for (int y = e.CellY; y < e.CellY + e.Def.Height; y++) for (int x = e.CellX; x < e.CellX + e.Def.Width; x++) if (CanHaveCreep(y * N + x)) Creep[y * N + x] = true;
        SeedCreep(e);
        while (Spreads(e) && SpreadCreep(e)) { }
    }

    /// <summary>One more cell: one of those with the most creep around them. False when there is nothing left to cover.</summary>
    private bool SpreadCreep(Entity e)
    {
        (int x0, int y0, int x1, int y1) = CreepArea(e);
        Span<int> cells = stackalloc int[(2 * CreepX + 3) * (2 * CreepY + 3)];
        int most = 1, found = 0;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                int c = y * N + x;
                if (Creep[c] || Occupancy[c] != 0 || !CanHaveCreep(c) || !Feeds(e, x, y)) continue;
                int n = CreepAround(c);
                if (n < most) continue;
                if (n > most) { most = n; found = 0; }
                cells[found++] = c;
            }
        if (found == 0) return false;
        Creep[cells[Rng.Next(found)]] = true;
        return true;
    }

    private void UpdateCreep()
    {
        for (int i = 0; i < SlotCount; i++)
        {
            Entity e = Entities[i];
            if ((Tick + i) % CreepTicks == 0 && HoldsCreep(e) && Spreads(e)) SpreadCreep(e);
        }
        if (_recedingCount == 0) return;
        if (_recedeTimer > 0) { _recedeTimer--; return; }
        // The more there is to lose, the faster it goes. Loose ends first.
        _recedeTimer = Math.Clamp(1024 - _recedingCount >> 7, 0, 8) switch { 0 => 1, 1 => 3, 2 => 5, 3 => 6, 4 => 7, 5 => 8, _ => 9 };
        int least = 9, found = 0;
        for (int c = 0; c < N * N; c++)
        {
            if (!_receding[c]) continue;
            int n = CreepAround(c);
            if (n < least) { least = n; found = 0; }
            if (n == least) found++;
        }
        int pick = Rng.Next(found);
        for (int c = 0; c < N * N; c++)
            if (_receding[c] && CreepAround(c) == least && pick-- == 0) { SetReceding(c, false); Creep[c] = false; return; }
    }

    private void HashCreep(ref StateHash h)
    {
        h.Add(_recedeTimer);
        for (int i = 0; i < N * N; i += 32)
        {
            long bits = 0;
            for (int k = 0; k < 32; k++) bits = bits << 2 | (Creep[i + k] ? 1L : 0) | (_receding[i + k] ? 2L : 0);
            h.Add(bits);
        }
    }
}
