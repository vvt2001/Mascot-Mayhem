using System;
using System.Collections.Generic;

namespace Game.Sim;

// Places for pets. They are found by measuring how far everybody has to walk, so every map has them and nobody is better off.
public sealed partial class MapData
{
    /// <summary>For every starting place: where a small pet may settle, on that player's side of the map. The same number stands for the same place on every side.</summary>
    public readonly List<(int X, int Y)[]> Camps = [];
    /// <summary>Where a giant may turn up: all players have the same way to go.</summary>
    public readonly List<(int X, int Y)> Stages = [];

    private const int CampsPerSide = 4, MostStages = 3, Far = int.MaxValue / 4;
    /// <summary>Cells between a pet and the middle of any base, and between two of its places.</summary>
    private const int FromBases = 13, Apart = 15;

    private void FindCamps()
    {
        var walk = new int[Starts][];
        for (int s = 0; s < Starts; s++) walk[s] = Walk(Bases[s].X + 2, Bases[s].Y + 2);
        var open = new List<int>();
        for (int y = 6; y < Size - 6; y++) for (int x = 6; x < Size - 6; x++) if (Roomy(x, y)) open.Add(y * Size + x);

        // Starting places that are images of each other share their camps. On the biggest map there are two kinds: corners and sides.
        var camps = new (int, int)[Starts][];
        Span<int> images = stackalloc int[8];
        for (int s = 0; s < (_folds == 8 ? 2 : 1); s++)
        {
            int home = Level(Height[Bases[s].Y * Size + Bases[s].X]);   // nothing settles on the plateau of the main base, where all the buildings go
            List<int> own = Spread(open.FindAll(c => Level(Height[c]) < home && Nearest(c, walk) is var (first, second) && first == walk[s][c] && first * 5 < second * 4), CampsPerSide, walk[s]);
            for (int t = s; t < Starts; t += _folds == 8 ? 2 : 1)
            {
                // One and the same turn or mirroring for all of them, the one that brings them closest to this start.
                int turn = 0, least = int.MaxValue;
                for (int i = 0; i < _folds; i++)
                {
                    int sum = 0;
                    foreach (int c in own) { Images(c, images); sum += Math.Min(Far / 8, walk[t][images[i]]); }
                    if (sum + 20 * own.Count < least) (turn, least) = (i, sum);
                }
                camps[t] = new (int, int)[own.Count];
                for (int k = 0; k < own.Count; k++) { Images(own[k], images); camps[t][k] = (images[turn] % Size, images[turn] / Size); }
            }
        }
        Camps.AddRange(camps);

        // The middle of the map comes first if there is room; the others lie on the line between the sides.
        // On the biggest map corners always have a little farther to go than sides, so there it is as even as it can be.
        int Uneven(int c)
        {
            int low = Far, high = 0;
            foreach (int[] w in walk) { low = Math.Min(low, w[c]); high = Math.Max(high, w[c]); }
            return high - low;
        }
        int smallest = Far;
        foreach (int c in open) smallest = Math.Min(smallest, Uneven(c));
        List<int> even = open.FindAll(c => Uneven(c) <= Math.Max(30, smallest + 10));
        int middle = Size / 2;
        foreach (int c in Spread(even, MostStages, null, c => (c % Size - middle) * (c % Size - middle) + (c / Size - middle) * (c / Size - middle))) Stages.Add((c % Size, c / Size));

        static (int First, int Second) Nearest(int c, int[][] walk)
        {
            int first = Far, second = Far;
            foreach (int[] w in walk) if (w[c] < first) (first, second) = (w[c], first); else if (w[c] < second) second = w[c];
            return (first, second);
        }
    }

    /// <summary>Flat, free ground all around, and no base close by.</summary>
    private bool Roomy(int x, int y)
    {
        int high = Height[y * Size + x];
        for (int dy = -4; dy <= 4; dy++)
            for (int dx = -4; dx <= 4; dx++)
            {
                int c = (y + dy) * Size + x + dx;
                if (dx * dx + dy * dy <= 18 && (Wall[c] || Ramp[c] || Height[c] != high)) return false;
            }
        foreach ((int bx, int by) in Bases) if ((bx + 2 - x) * (bx + 2 - x) + (by + 2 - y) * (by + 2 - y) < FromBases * FromBases) return false;
        return true;
    }

    /// <summary>Picks some of these cells that are far from each other. The first is the one with the lowest cost, or in the middle of the way to the farthest.</summary>
    private List<int> Spread(List<int> from, int most, int[]? walk, Func<int, int>? cost = null)
    {
        var picked = new List<int>();
        if (from.Count == 0) return picked;
        if (cost == null)
        {
            var byWay = new List<int>(from);
            byWay.Sort((a, b) => walk![a] != walk[b] ? walk[a].CompareTo(walk[b]) : a.CompareTo(b));
            int half = walk![byWay[byWay.Count / 2]];
            cost = c => Math.Abs(walk[c] - half);
        }
        int best = from[0];
        foreach (int c in from) if (cost(c) < cost(best)) best = c;
        picked.Add(best);
        while (picked.Count < most)
        {
            int next = -1, gap = Apart * Apart - 1;
            foreach (int c in from)
            {
                int near = int.MaxValue;
                foreach (int p in picked) near = Math.Min(near, (c % Size - p % Size) * (c % Size - p % Size) + (c / Size - p / Size) * (c / Size - p / Size));
                if (near > gap) { gap = near; next = c; }
            }
            if (next < 0) break;
            picked.Add(next);
        }
        return picked;
    }

    /// <summary>How far it is from here to every cell, 10 for a step and 14 across.</summary>
    private int[] Walk(int sx, int sy)
    {
        var far = new int[Size * Size];
        Array.Fill(far, Far);
        var rings = new List<int>[15];   // no step is longer than 14
        for (int i = 0; i < rings.Length; i++) rings[i] = [];
        far[sy * Size + sx] = 0;
        rings[0].Add(sy * Size + sx);
        for (int d = 0, empty = 0; empty < rings.Length; d++)
        {
            List<int> ring = rings[d % rings.Length];
            empty = ring.Count == 0 ? empty + 1 : 0;
            foreach (int c in ring)
            {
                if (far[c] != d) continue;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        int n = c + dy * Size + dx, to = d + (dx != 0 && dy != 0 ? 14 : 10);
                        if (Wall[n] || far[n] <= to || dx != 0 && dy != 0 && (Wall[c + dx] || Wall[c + dy * Size])) continue;
                        far[n] = to;
                        rings[to % rings.Length].Add(n);
                    }
            }
            ring.Clear();
        }
        return far;
    }
}
