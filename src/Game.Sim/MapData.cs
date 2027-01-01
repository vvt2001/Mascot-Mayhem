using System;
using System.Collections.Generic;

namespace Game.Sim;

/// <summary>The maps to choose from. Encore is Grand Live with resources that practically never run out.</summary>
public enum MapKind { Duet, Quartet, GrandLive, Encore }

/// <summary>
/// Terrain: height per cell, what blocks walking, and base locations. Integer-only, like the rest of the sim.
/// Levels: 0 water, 1 low ground, 2 natural and third bases, 3 main bases. One level is 16 height steps.
/// </summary>
public sealed partial class MapData
{
    public const int LevelStep = 16;
    /// <summary>Neighbouring cells further apart than this form a cliff. Ramps stay well below it.</summary>
    private const int CliffStep = 8;
    /// <summary>Where the minerals of a base are.</summary>
    private enum Side { Left, Above, Below }

    /// <summary>Cells along one edge. Even, and a multiple of 32.</summary>
    public readonly int Size;
    /// <summary>How often the terrain repeats: 2 = turned half way round, 4 = mirrored left to right and top to bottom,
    /// 8 = along the diagonals as well.</summary>
    private readonly int _folds;

    public readonly byte[] Height;
    /// <summary>Not walkable: water, forest, or the foot of a cliff.</summary>
    public readonly bool[] Wall;
    public readonly bool[] Forest;
    public readonly bool[] Ramp;
    /// <summary>Top-left cells of 4x4 HQ sites.</summary>
    public readonly List<(int X, int Y)> Bases = [];
    public readonly List<(int X, int Y)> Minerals = [];
    /// <summary>Top-left cells of the 3x2 springs, one per base in the same order.</summary>
    public readonly List<(int X, int Y)> Geysers = [];
    /// <summary>How many of the bases, counted from the first, are starting places. In order around the map, so neighbours are next to each other.</summary>
    public int Starts { get; private set; } = 2;
    /// <summary>Where the army of each starting place gathers.</summary>
    public readonly List<(int X, int Y)> Gather = [];
    /// <summary>The ways that armies use, for the picture. They repeat like the terrain.</summary>
    public readonly List<(int X, int Y)[]> Lanes = [];
    /// <summary>Resources are so rich that they last for the whole match.</summary>
    public bool Endless { get; private set; }
    /// <summary>How much supply a player can have at most, in halves: 200 as in Brood War, and 1000 where the resources never run out.</summary>
    public int MaxSupplyHalves => Endless ? 2000 : 400;

    private MapData(int size, int folds)
    {
        Size = size;
        _folds = folds;
        Height = new byte[size * size];
        Wall = new bool[size * size];
        Forest = new bool[size * size];
        Ramp = new bool[size * size];
    }

    public static int Level(int height) => (height + 4) / LevelStep;

    /// <summary>Whole footprint on one level, off the ramps and not blocked by terrain.</summary>
    public bool Buildable(int cx, int cy, int w, int h)
    {
        int first = Height[cy * Size + cx];
        for (int y = cy; y < cy + h; y++)
            for (int x = cx; x < cx + w; x++)
            {
                int c = y * Size + x;
                if (Wall[c] || Ramp[c] || Height[c] != first) return false;
            }
        return true;
    }

    private static readonly Dictionary<MapKind, MapData> Made = [];

    /// <summary>Maps never change, so each is made only once. Any thread may ask.</summary>
    public static MapData Of(MapKind kind)
    {
        lock (Made) { if (!Made.TryGetValue(kind, out MapData? m)) Made[kind] = m = Create(kind); return m; }
    }

    public static MapData Create(MapKind kind)
    {
        MapData m = kind switch
        {
            MapKind.Quartet => CreateQuartet(),
            MapKind.GrandLive => CreateGrandLive(false),
            MapKind.Encore => CreateGrandLive(true),
            _ => CreateLadder(),
        };
        m.FindCamps();
        return m;
    }

    /// <summary>How many can play on it.</summary>
    public static int PlayersOn(MapKind kind) => kind switch { MapKind.Duet => 2, MapKind.Quartet => 4, _ => 8 };

    /// <summary>An empty plain for tests and balance duels.</summary>
    public static MapData CreateFlat(int size = 128)
    {
        var m = new MapData(size, 2);
        Array.Fill(m.Height, (byte)LevelStep);
        for (int i = 0; i < size; i++) m.Wall[i] = m.Wall[(size - 1) * size + i] = m.Wall[i * size] = m.Wall[i * size + size - 1] = true;
        m.Gather.AddRange([(30, size / 2), (size - 1 - 30, size - 1 - size / 2)]);
        return m;
    }

    /// <summary>
    /// 1v1 ladder-style map with 180-degree rotational symmetry and five bases per player:
    /// main on high ground with one narrow ramp, natural below it with one wide ramp, then a third,
    /// a fourth on low ground and a pocket base in the corner. A hill holds the centre.
    /// </summary>
    public static MapData CreateLadder()
    {
        var m = new MapData(128, 2);
        // Side 0 only; Mirror() completes the other half.
        m.Land(1, 36, 50, 44, 38, 62, 35, 80, 39, 90, 52, 92, 74, 85, 91, 66, 95, 50, 92, 42, 82, 38, 66);
        m.Land(1, 6, 27, 28, 27, 44, 31, 50, 44, 42, 52, 6, 53);
        m.Land(2, 56, 55, 66, 53, 73, 60, 71, 71, 60, 74, 53, 67);
        m.Land(2, 5, 53, 20, 50, 33, 53, 39, 60, 38, 73, 33, 84, 6, 85);
        m.Land(2, 50, 99, 60, 95, 75, 97, 81, 106, 77, 124, 53, 124, 50, 112);
        m.Land(2, 5, 4, 33, 4, 38, 13, 33, 23, 8, 25);
        m.Land(3, 5, 87, 18, 83, 34, 84, 44, 90, 47, 102, 43, 114, 36, 124, 5, 124);

        m.Trees(47, 51, 3); m.Trees(60, 43, 3); m.Trees(50, 83, 3); m.Trees(31, 41, 2);
        m.Trees(41, 116, 4); m.Trees(33, 55, 2); m.Trees(75, 118, 3); m.Trees(33, 9, 3); m.Trees(8, 91, 3); m.Trees(8, 81, 2);
        m.Rim();
        m.Mirror();

        m.AddRamp(28, 89, 28, 80, 4);     // main to natural
        m.AddRamp(34, 66, 43, 66, 6);     // natural to centre
        m.AddRamp(61, 100, 61, 91, 6);    // third to centre
        m.AddRamp(76, 102, 85, 96, 5);    // third to the enemy side
        m.AddRamp(25, 21, 25, 30, 5);     // pocket to fourth
        m.AddRamp(58, 67, 49, 71, 5);     // centre hill
        m.Cliffs();

        foreach ((int x, int y, Side side) in new[] { (18, 100, Side.Left), (16, 63, Side.Left), (62, 108, Side.Below), (14, 37, Side.Left), (17, 12, Side.Above) }) m.Turned(x, y, side);
        m.Gather.AddRange([(30, 64), (m.Size - 1 - 30, m.Size - 1 - 64)]);
        m.Lanes.AddRange(
        [
            [(28, 90), (28, 80), (28, 70), (34, 66), (43, 66), (49, 71), (58, 67)], [(43, 66), (47, 58), (54, 50), (66, 40)],
            [(43, 66), (47, 77), (58, 88), (61, 100)], [(76, 102), (85, 96)], [(25, 21), (25, 30), (30, 36), (47, 45), (54, 50)], [(17, 41), (30, 36)],
        ]);
        return m;
    }

    /// <summary>
    /// Four players, one in each corner, mirrored both ways. Every corner is like a corner of the ladder map: main on
    /// high ground, natural below it, a third along the edge. Two neighbours share a base half way between them, and
    /// four open bases lie around the hill in the middle.
    /// </summary>
    private static MapData CreateQuartet()
    {
        var m = new MapData(192, 4);
        // The top left quarter; Mirror() completes the others.
        m.Land(1, 42, 46, 52, 36, 97, 34, 97, 97, 34, 97, 38, 80);
        m.Land(1, 2, 82, 40, 82, 40, 97, 2, 97);
        m.Land(1, 86, 2, 97, 2, 97, 40, 84, 40);
        m.Land(2, 2, 40, 30, 40, 41, 47, 45, 58, 41, 71, 31, 79, 2, 78);
        m.Land(2, 53, 2, 83, 2, 86, 19, 80, 30, 64, 32, 54, 24);
        m.Land(2, 97, 81, 88, 83, 82, 89, 80, 97, 97, 97);
        m.Land(3, 2, 2, 40, 2, 46, 13, 46, 29, 40, 41, 28, 46, 2, 45);

        m.Trees(41, 9, 3); m.Trees(8, 42, 3); m.Trees(57, 27, 2); m.Trees(82, 8, 2); m.Trees(36, 76, 2); m.Trees(38, 51, 2);
        m.Trees(56, 44, 3); m.Trees(46, 76, 3); m.Trees(84, 48, 3); m.Trees(54, 88, 3); m.Trees(74, 74, 3); m.Trees(33, 87, 3); m.Trees(87, 33, 2);
        m.Rim();
        m.Mirror();
        m.Lake(1, 66, 40, 78, 42, 76, 50, 66, 52, 60, 47);
        m.Lake(1, 48, 66, 54, 70, 53, 81, 45, 84, 43, 74);

        m.AddRamp(26, 41, 26, 50, 4);     // main to natural
        m.AddRamp(40, 60, 49, 60, 6);     // natural to centre
        m.AddRamp(72, 27, 72, 36, 6);     // third to centre
        m.AddRamp(96, 85, 96, 76, 5);     // centre hill, all four sides
        m.AddRamp(85, 96, 76, 96, 5);
        m.Cliffs();

        m.Mirrored(15, 17, Side.Left);     // starts, clockwise from the top left
        m.Starts = 4;
        m.Mirrored(14, 59, Side.Left);
        m.Mirrored(67, 13, Side.Above);
        m.Mirrored(62, 62, Side.Left);
        m.Turned(12, 94, Side.Left);
        m.Turned(94, 11, Side.Above);
        m.Muster(32, 62);
        m.Lanes.AddRange([[(26, 40), (26, 50), (30, 60), (40, 60), (49, 60), (58, 57), (72, 60), (86, 72), (96, 76), (96, 85)], [(72, 27), (72, 36), (84, 44), (90, 60), (86, 72)], [(49, 60), (58, 80), (76, 96), (85, 96)], [(16, 96), (36, 94), (60, 92)], [(96, 16), (95, 36), (90, 60)]]);
        return m;
    }

    /// <summary>
    /// Eight players around the edge, as on the big melee maps of old: one in each corner and one in the middle of each
    /// side, each on a plateau with a single way down to a natural base. Between any two neighbours lies a base for
    /// whoever takes it first, and the middle is one big open stage.
    /// </summary>
    private static MapData CreateGrandLive(bool endless)
    {
        var m = new MapData(256, 8) { Endless = endless };
        // One eighth and a bit: the corner and the half of the top side next to it. Mirror() completes the rest.
        m.Land(1, 52, 33, 100, 32, 129, 40, 129, 129, 70, 129, 40, 60);
        m.Land(2, 38, 38, 57, 36, 72, 41, 81, 55, 82, 68, 68, 82, 55, 81, 41, 72, 36, 57);
        m.Land(2, 56, 2, 95, 2, 97, 20, 91, 31, 66, 33, 57, 25);
        m.Land(2, 129, 39, 108, 39, 100, 48, 101, 62, 112, 73, 129, 75);
        m.Land(2, 129, 111, 119, 113, 113, 119, 111, 129, 129, 129);
        m.Land(3, 2, 2, 40, 2, 47, 14, 46, 32, 40, 40, 32, 46, 14, 47, 2, 40);
        m.Land(3, 129, 2, 110, 2, 103, 13, 104, 31, 113, 42, 129, 43);

        m.Trees(41, 9, 3); m.Trees(59, 29, 2); m.Trees(92, 9, 3); m.Trees(107, 9, 3); m.Trees(108, 34, 2); m.Trees(76, 47, 2); m.Trees(105, 66, 2);
        m.Trees(92, 46, 3); m.Trees(88, 66, 3); m.Trees(104, 82, 3); m.Trees(118, 96, 3); m.Trees(44, 51, 2); m.Trees(94, 58, 2);
        m.Rim();
        m.Mirror();
        m.Lake(1, 90, 80, 99, 84, 100, 92, 93, 95, 86, 88);
        m.Lake(1, 112, 86, 123, 84, 126, 91, 116, 95, 109, 92);

        m.AddRamp(36, 36, 43, 43, 5);     // corner main to its natural
        m.AddRamp(74, 74, 81, 81, 7);     // that natural to the centre
        m.AddRamp(128, 38, 128, 47, 4);   // side main to its natural
        m.AddRamp(128, 71, 128, 80, 7);   // that natural to the centre
        m.AddRamp(80, 28, 80, 37, 6);     // the bases between two neighbours
        m.AddRamp(128, 115, 128, 106, 5); // the stage in the middle
        m.Cliffs();

        // Starts, clockwise from the top left
        int far = m.Size - 4;
        m.AddBase(14, 14, Side.Left); m.AddBase(126, 12, Side.Above); m.AddBase(14, 14, Side.Left, true); m.AddBase(12, 126, Side.Left, true);
        m.AddBase(14, 14, Side.Left, true, true); m.AddBase(126, 12, Side.Above, false, true); m.AddBase(14, 14, Side.Left, false, true); m.AddBase(12, 126, Side.Left);
        m.Starts = 8;
        m.Mirrored(56, 55, Side.Above);
        m.Turned(118, 55, Side.Left);
        m.Turned(55, 118, Side.Above);
        m.Mirrored(75, 13, Side.Above);
        m.Mirrored(13, 75, Side.Left);
        m.Mirrored(100, 104, Side.Left);
        foreach ((int x, int y) in new[] { (67, 67), (128, 66), (far + 3 - 67, 67), (far + 3 - 66, 128), (far + 3 - 67, far + 3 - 67), (128, far + 3 - 66), (67, far + 3 - 67), (66, 128) }) m.Gather.Add((x, y));
        m.Lanes.AddRange([[(20, 20), (36, 36), (43, 43), (62, 64), (74, 74), (81, 81), (100, 101), (116, 120), (128, 128)], [(128, 38), (128, 47), (128, 71), (128, 80), (106, 100), (100, 101)], [(128, 80), (128, 106)], [(80, 28), (80, 37), (90, 52), (92, 74), (81, 81)]]);
        return m;
    }

    // ---- Symmetry ----

    /// <summary>All the places where this cell turns up under the symmetry of the map, itself first.</summary>
    private int Images(int c, Span<int> into)
    {
        int x = c % Size, y = c / Size, n = 0;
        into[n++] = c;
        into[n++] = Size * Size - 1 - c;
        if (_folds < 4) return n;
        into[n++] = y * Size + Size - 1 - x;
        into[n++] = (Size - 1 - y) * Size + x;
        if (_folds < 8) return n;
        for (int k = 0; k < 4; k++) into[n++] = into[k] % Size * Size + into[k] / Size;
        return n;
    }

    /// <summary>The same for a point, for the picture.</summary>
    public IEnumerable<(float X, float Y)> Images(float x, float y)
    {
        yield return (x, y);
        yield return (Size - x, Size - y);
        if (_folds < 4) yield break;
        yield return (Size - x, y);
        yield return (x, Size - y);
        if (_folds < 8) yield break;
        yield return (y, x);
        yield return (Size - y, Size - x);
        yield return (y, Size - x);
        yield return (Size - y, x);
    }

    private void Mirror()
    {
        Span<int> images = stackalloc int[8];
        for (int c = 0; c < Size * Size; c++)
        {
            int n = Images(c, images);
            byte high = 0;
            bool trees = false;
            for (int k = 0; k < n; k++) { high = Math.Max(high, Height[images[k]]); trees |= Forest[images[k]]; }
            for (int k = 0; k < n; k++) { Height[images[k]] = high; Forest[images[k]] = trees; }
        }
    }

    // ---- Terrain ----

    private static uint Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 974634777);
            h = (h ^ (h >> 13)) * 1274126177u;
            return h ^ (h >> 16);
        }
    }

    /// <summary>Smooth noise from -256 to 256.</summary>
    public static int Noise(int x, int y, int cell, int seed)
    {
        int gx = x / cell, gy = y / cell, fx = x % cell, fy = y % cell;
        int V(int i, int j) => (int)(Hash(i, j, seed) % 513) - 256;
        int top = V(gx, gy) * (cell - fx) + V(gx + 1, gy) * fx, bottom = V(gx, gy + 1) * (cell - fx) + V(gx + 1, gy + 1) * fx;
        return (top * (cell - fy) + bottom * fy) / (cell * cell);
    }

    /// <summary>Is the cell inside the polygon? Its outline is bent by noise so cliffs and shores look natural.</summary>
    private static bool Inside(int x, int y, int[] points)
    {
        int px = x * 256 + 128 + Noise(x, y, 5, 1) * 3 / 2, py = y * 256 + 128 + Noise(x, y, 5, 2) * 3 / 2;
        bool inside = false;
        for (int i = 0, j = points.Length - 2; i < points.Length; j = i, i += 2)
        {
            long xi = points[i] * 256, yi = points[i + 1] * 256, xj = points[j] * 256, yj = points[j + 1] * 256;
            if (yi > py == yj > py) continue;
            long side = (xj - xi) * (py - yi) - (px - xi) * (yj - yi);
            if (yj > yi == side > 0) inside = !inside;
        }
        return inside;
    }

    /// <summary>Raises a polygon to a level.</summary>
    private void Land(int level, params int[] points)
    {
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                if (Inside(x, y, points)) Height[y * Size + x] = (byte)Math.Max(Height[y * Size + x], level * LevelStep);
    }

    /// <summary>Digs a lake into this level of the finished terrain, everywhere it repeats. Trees in it go under.</summary>
    private void Lake(int level, params int[] points)
    {
        Span<int> images = stackalloc int[8];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int c = y * Size + x;
                if (Height[c] != level * LevelStep || !Inside(x, y, points)) continue;
                int n = Images(c, images);
                for (int k = 0; k < n; k++) { Height[images[k]] = 0; Forest[images[k]] = false; }
            }
    }

    private void Trees(int cx, int cy, int r)
    {
        for (int y = Math.Max(0, cy - r - 1); y <= Math.Min(Size - 1, cy + r + 1); y++)
            for (int x = Math.Max(0, cx - r - 1); x <= Math.Min(Size - 1, cx + r + 1); x++)
                if (((x - cx) * (x - cx) + (y - cy) * (y - cy)) * 256 <= r * r * 256 + Noise(x, y, 3, 3) * r) Forest[y * Size + x] = true;
    }

    /// <summary>Forested edge around the whole map.</summary>
    private void Rim()
    {
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int edge = Math.Min(Math.Min(x, y), Math.Min(Size - 1 - x, Size - 1 - y)), c = y * Size + x;
                if (edge * 256 >= 4 * 256 + Noise(x, y, 7, 4) * 2) continue;
                Forest[c] = true;
                Height[c] = 3 * LevelStep;
            }
    }

    /// <summary>Slope from the centre of the top edge to the centre of the bottom edge, everywhere it repeats.</summary>
    private void AddRamp(int topX, int topY, int bottomX, int bottomY, int halfWidth)
    {
        int dx = bottomX - topX, dy = bottomY - topY, len2 = dx * dx + dy * dy;
        int high = Height[topY * Size + topX], low = Height[bottomY * Size + bottomX];
        if (low < LevelStep || high - low != LevelStep) throw new InvalidOperationException($"Ramp {topX},{topY} must join two neighbouring levels of land, got {high} and {low}");
        Span<int> images = stackalloc int[8];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int along = (x - topX) * dx + (y - topY) * dy, across = (x - topX) * dy - (y - topY) * dx;
                if (along < 0 || along > len2 || across * across > halfWidth * halfWidth * len2) continue;
                int n = Images(y * Size + x, images);
                for (int k = 0; k < n; k++)
                {
                    int c = images[k];
                    Height[c] = (byte)(high + (low - high) * along / len2);
                    Forest[c] = false;
                    Ramp[c] = along > 0 && along < len2;
                }
            }
    }

    /// <summary>
    /// The lower cell of every cliff becomes a wall. That alone keeps units on their level, so
    /// pathfinding and movement only need to know which cells are blocked.
    /// </summary>
    private void Cliffs()
    {
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int c = y * Size + x;
                bool wall = Height[c] == 0 || Forest[c] || x == 0 || y == 0 || x == Size - 1 || y == Size - 1;
                for (int ny = Math.Max(0, y - 1); ny <= Math.Min(Size - 1, y + 1); ny++)
                    for (int nx = Math.Max(0, x - 1); nx <= Math.Min(Size - 1, x + 1); nx++)
                        wall |= Height[ny * Size + nx] - Height[c] >= CliffStep;
                Wall[c] = wall;
            }
    }

    // ---- Bases ----

    /// <summary>This base and the one that takes its place when the map is turned half way round.</summary>
    private void Turned(int hx, int hy, Side side) { AddBase(hx, hy, side); AddBase(hx, hy, side, true, true); }

    /// <summary>This base in all four quarters, clockwise from the top left.</summary>
    private void Mirrored(int hx, int hy, Side side) { AddBase(hx, hy, side); AddBase(hx, hy, side, true); AddBase(hx, hy, side, true, true); AddBase(hx, hy, side, false, true); }

    /// <summary>The army of the first starting place gathers here, those of the others at the same spot in their quarter.</summary>
    private void Muster(int x, int y) => Gather.AddRange([(x, y), (Size - 1 - x, y), (Size - 1 - x, Size - 1 - y), (x, Size - 1 - y)]);

    /// <summary>The spring sits at the end of the mineral line, three cells from the HQ like the minerals. flipX and flipY
    /// put the whole base on the other side of the map.</summary>
    private void AddBase(int hx, int hy, Side side, bool flipX = false, bool flipY = false)
    {
        Bases.Add(At(hx, hy, 4, 4));
        Geysers.Add(side == Side.Left ? At(hx, hy - 5, 3, 2) : At(hx - 6, hy + 1, 3, 2));
        ReadOnlySpan<int> left = [-5, -2, -6, -1, -5, 0, -6, 1, -5, 2, -6, 3, -5, 4, -6, 5];
        ReadOnlySpan<int> below = [-7, 5, -6, 6, -4, 7, -2, 7, 0, 7, 2, 7, 4, 7, 7, 6];
        ReadOnlySpan<int> spots = side == Side.Left ? left : below;
        for (int i = 0; i < spots.Length; i += 2)
            Minerals.Add(At(hx + spots[i], hy + (side == Side.Above ? 3 - spots[i + 1] : spots[i + 1]), 2, 1));

        (int, int) At(int x, int y, int w, int h) => (flipX ? Size - w - x : x, flipY ? Size - h - y : y);
    }

    /// <summary>The bases in the order in which the player from this starting place would take them: its own, then the closest.</summary>
    public int[] Expansions(int start)
    {
        // On the ladder map every second base belongs to the same side, in the order in which they were added.
        if (_folds == 2) { var own = new List<int>(); for (int i = start; i < Bases.Count; i += 2) own.Add(i); return [.. own]; }
        int[] order = new int[Bases.Count], far = new int[Bases.Count];
        for (int i = 0; i < order.Length; i++)
        {
            order[i] = i;
            int dx = Bases[i].X - Bases[start].X, dy = Bases[i].Y - Bases[start].Y;
            far[i] = i == start ? -1 : dx * dx + dy * dy + (i < Starts ? 1 << 20 : 0);   // other starting places come last
        }
        Array.Sort(order, (a, b) => far[a] != far[b] ? far[a].CompareTo(far[b]) : a.CompareTo(b));
        return order;
    }
}
