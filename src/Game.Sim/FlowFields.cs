using System;

namespace Game.Sim;

/// <summary>Cached distance fields, one per goal cell, shared by every unit heading there.</summary>
internal sealed class FlowFields
{
    /// <summary>Fields made in one tick. With many players only a few of them renew old ones, which are still good enough meanwhile.</summary>
    private const int MaxPerTick = 6;
    /// <summary>More players need more ways at the same time.</summary>
    private readonly int N, _maxFields, _maxRenewed;
    public const int Unreachable = int.MaxValue;

    private sealed class Field(int cells) { public int Goal = -1, Version, LastUsed; public readonly int[] Cost = new int[cells]; }

    private readonly Field?[] _fields;
    private readonly int[] _byGoal;   // field index + 1
    /// <summary>Cells by the last digits of their cost: a step costs 10 or 14.</summary>
    private const int Steps = 15;
    private readonly int[][] _buckets = new int[Steps][];
    private readonly int[] _count = new int[Steps];
    private readonly int[] _occ;
    private int _builtThisTick, _renewedThisTick;
    private static readonly int[] Dx = [1, -1, 0, 0, 1, 1, -1, -1];
    private static readonly int[] Dy = [0, 0, 1, -1, 1, -1, 1, -1];

    public FlowFields(int[] occupancy, int size, int players)
    {
        _occ = occupancy;
        N = size;
        _maxFields = players > 2 ? 32 * players : 64;
        _maxRenewed = players > 2 ? 2 : MaxPerTick;
        _fields = new Field?[_maxFields];
        _byGoal = new int[N * N];
        for (int i = 0; i < _buckets.Length; i++) _buckets[i] = new int[1024];
    }

    public void BeginTick() => _builtThisTick = _renewedThisTick = 0;

    /// <summary>Null when this tick's build budget is spent; the unit simply waits a tick.
    /// The budget counts fields, not time, because time differs between machines.</summary>
    public int[]? Get(int goal, int version, int tick)
    {
        int i = _byGoal[goal] - 1;
        Field? f = i >= 0 ? _fields[i] : null;
        if (f == null || f.Version != version)
        {
            if (_builtThisTick >= MaxPerTick || f != null && _renewedThisTick >= _maxRenewed) { if (f != null) f.LastUsed = tick; return f?.Cost; }
            _builtThisTick++;
            if (f != null) _renewedThisTick++;
            else
            {
                i = 0;
                for (int k = 0; k < _maxFields; k++)
                {
                    if (_fields[k] == null) { _fields[k] = new Field(N * N); i = k; break; }
                    if (_fields[k]!.LastUsed < _fields[i]!.LastUsed) i = k;
                }
                f = _fields[i]!;
                if (f.Goal >= 0) _byGoal[f.Goal] = 0;
                f.Goal = goal;
                _byGoal[goal] = i + 1;
            }
            f.Version = version;
            Build(f.Cost, goal);
        }
        f.LastUsed = tick;
        return f.Cost;
    }

    private void Build(int[] cost, int goal)
    {
        Array.Fill(cost, Unreachable);
        int occupant = _occ[goal], pending = 0;
        if (occupant > 0)
        {
            // Goal is a building or mineral: every cell of its footprint is a goal.
            int gx = goal % N, gy = goal / N;
            for (int y = Math.Max(0, gy - 4); y <= Math.Min(N - 1, gy + 4); y++)
                for (int x = Math.Max(0, gx - 4); x <= Math.Min(N - 1, gx + 4); x++)
                    if (_occ[y * N + x] == occupant) { cost[y * N + x] = 0; Push(0, y * N + x); pending++; }
        }
        else { cost[goal] = 0; Push(0, goal); pending = 1; }

        // The edge of the map is always closed, so whoever stands on an open cell has all eight neighbours. Goals may lie on the edge.
        int[] occ = _occ;
        for (int d = 0, b = 0; pending > 0; d++, b = b == Steps - 1 ? 0 : b + 1)
        {
            int straight = d + 10, slanted = d + 14, bs = (b + 10) % Steps, bd = (b + 14) % Steps;
            for (int k = 0; k < _count[b]; k++)
            {
                int c = _buckets[b][k];
                pending--;
                if (cost[c] != d) continue;
                if (d == 0 && (c < N || c >= N * (N - 1) || c % N == 0 || c % N == N - 1)) { pending += FromEdge(cost, c); continue; }
                int up = c - N, down = c + N;
                bool n = occ[up] == 0, s = occ[down] == 0, w = occ[c - 1] == 0, e = occ[c + 1] == 0;
                if (e && straight < cost[c + 1]) { cost[c + 1] = straight; Push(bs, c + 1); pending++; }
                if (w && straight < cost[c - 1]) { cost[c - 1] = straight; Push(bs, c - 1); pending++; }
                if (s && straight < cost[down]) { cost[down] = straight; Push(bs, down); pending++; }
                if (n && straight < cost[up]) { cost[up] = straight; Push(bs, up); pending++; }
                if (s && e && slanted < cost[down + 1] && occ[down + 1] == 0) { cost[down + 1] = slanted; Push(bd, down + 1); pending++; }
                if (n && e && slanted < cost[up + 1] && occ[up + 1] == 0) { cost[up + 1] = slanted; Push(bd, up + 1); pending++; }
                if (s && w && slanted < cost[down - 1] && occ[down - 1] == 0) { cost[down - 1] = slanted; Push(bd, down - 1); pending++; }
                if (n && w && slanted < cost[up - 1] && occ[up - 1] == 0) { cost[up - 1] = slanted; Push(bd, up - 1); pending++; }
            }
            _count[b] = 0;
        }
    }

    private void Push(int bucket, int cell)
    {
        int[] b = _buckets[bucket];
        int n = _count[bucket]++;
        if (n == b.Length) { Array.Resize(ref b, n * 2); _buckets[bucket] = b; }
        b[n] = cell;
    }

    /// <summary>First steps from a goal on the edge of the map, which can only be left inwards.</summary>
    private int FromEdge(int[] cost, int c)
    {
        int cx = c % N, cy = c / N, pushed = 0;
        for (int dir = 0; dir < 8; dir++)
        {
            int x = cx + Dx[dir], y = cy + Dy[dir];
            if ((uint)x >= N || (uint)y >= N) continue;
            int n = y * N + x, nd = dir < 4 ? 10 : 14;
            if (_occ[n] != 0 || dir >= 4 && (_occ[cy * N + x] != 0 || _occ[y * N + cx] != 0) || nd >= cost[n]) continue;
            cost[n] = nd;
            Push(nd, n);
            pushed++;
        }
        return pushed;
    }

    /// <summary>Best neighbour to step to, or the same cell when already at the goal.</summary>
    public int Next(int[] cost, int cell)
    {
        int cx = cell % N, cy = cell / N, best = cell, bestCost = cost[cell];
        for (int dir = 0; dir < 8; dir++)
        {
            int x = cx + Dx[dir], y = cy + Dy[dir];
            if ((uint)x >= N || (uint)y >= N) continue;
            int n = y * N + x;
            if (cost[n] == Unreachable) continue;
            if (dir >= 4 && (_occ[cy * N + x] != 0 || _occ[y * N + cx] != 0)) continue;
            int through = cost[n] + (dir < 4 ? 10 : 14);
            if (cost[n] < cost[cell] && through < (best == cell ? int.MaxValue : bestCost)) { best = n; bestCost = through; }
        }
        return best;
    }
}
