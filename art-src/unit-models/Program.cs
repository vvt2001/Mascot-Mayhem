// Draws every sprite sheet of units, buildings and resources from the 3D models in Mascots.cs and Buildings.cs.
//   dotnet run -c Release --project art-src/unit-models -- godot/art [id ...] [--sheet=preview.png]
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;

const int Directions = 8, Space = 150;
// Rows of a sheet: 2 standing, 4 moving or hovering, 1 taking aim, 1 firing.
Pose[] frames =
[
    new(-1, false, false, false), new(-1, true, false, false),
    new(0, false, false, false), new(1, false, false, false), new(2, false, false, false), new(3, false, false, false),
    new(-1, false, true, false), new(-1, false, false, true),
];

string folder = args.FirstOrDefault(a => !a.StartsWith("--")) ?? "godot/art";
string? sheet = args.FirstOrDefault(a => a.StartsWith("--sheet="))?["--sheet=".Length..];
string[] only = [.. args.Where(a => !a.StartsWith("--")).Skip(1)];
if (args.Contains("--pets")) { PetSheets.Draw(Path.Combine(folder, "pets"), only, args.Contains("--draft")); return; }
BuildingSheets.Draw(Path.Combine(folder, "buildings"), only, sheet, WriteInfo);
HudArt.Draw(folder, only);
IconArt.Draw(Path.Combine(folder, ".."), only);   // godot/icon.png and icon.ico
folder = Path.Combine(folder, "units");
Directory.CreateDirectory(folder);
var info = new List<string>();
var previews = new List<(string Id, Picture Atlas, int W, int H, Picture Icon)>();

foreach (Mascots.Unit unit in Mascots.All)
{
    if (only.Length > 0 && !only.Contains(unit.Id)) continue;
    var cells = new Picture[unit.Variants * frames.Length, Directions];
    var muzzles = new List<string>();
    int left = 0, right = 0, up = 0, down = 0;   // extent around the standing point, over all frames
    for (int v = 0; v < unit.Variants; v++)
        for (int f = 0; f < frames.Length; f++)
        {
            var shape = new Shape();
            unit.Build(shape, frames[f], v);
            for (int d = 0; d < Directions; d++)
            {
                Picture p = cells[v * frames.Length + f, d] = Render.Draw(shape, View.Unit(d), Space, Render.PixelsPerCell * unit.Size);
                for (int y = 0; y < Space; y++)
                    for (int x = 0; x < Space; x++)
                    {
                        if (p[x, y] == 0) continue;
                        if (x == 0 || y == 0 || x == Space - 1 || y == Space - 1) throw new Exception($"{unit.Id} does not fit in {Space} pixels");
                        left = Math.Max(left, Space / 2 - x); right = Math.Max(right, x + 1 - Space / 2);
                        up = Math.Max(up, Space / 2 - y); down = Math.Max(down, y + 1 - Space / 2);
                    }
                if (v == 0 && f == frames.Length - 1)
                {
                    Vector2 m = Render.Project(shape.Muzzle, View.Unit(d)) * unit.Size;
                    muzzles.Add($"[{MathF.Round(m.X)},{MathF.Round(m.Y)}]");
                }
            }
        }
    int half = Math.Max(left, right), w = half * 2, h = up + down;
    var atlas = new Picture(w * Directions, h * cells.GetLength(0));
    for (int row = 0; row < cells.GetLength(0); row++)
        for (int d = 0; d < Directions; d++)
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) atlas[d * w + x, row * h + y] = cells[row, d][Space / 2 - half + x, Space / 2 - up + y];
    atlas.SavePng(Path.Combine(folder, unit.Id + ".png"));

    // Portrait for menus and the HUD: three quarters from the front. A unit with several looks shows two of them together.
    Picture icon = new(72, 72), small = new(28, 28);   // small: for the buttons of the command card
    if (unit.Variants == 1) { Portrait(icon, 0, 62, 36, 36); Portrait(small, 0, 26, 14, 14); }
    else { Portrait(icon, 1, 47, 46, 26); Portrait(icon, 0, 47, 26, 46); Portrait(small, 1, 19, 18, 10); Portrait(small, 0, 19, 10, 18); }
    icon.SavePng(Path.Combine(folder, unit.Id + "_icon.png"));
    small.SavePng(Path.Combine(folder, unit.Id + "_small.png"));

    void Portrait(Picture into, int variant, int size, int centerX, int centerY)
    {
        var shape = new Shape();
        unit.Build(shape, frames[0], variant);
        int extent = Bounds(Render.Draw(shape, View.Unit(1), Space)).Extent;
        Picture big = Render.Draw(shape, View.Unit(1), 300, Render.PixelsPerCell * (float)size / extent);
        (int cx, int cy, _) = Bounds(big);
        for (int y = 0; y < into.H; y++)
            for (int x = 0; x < into.W; x++)
                if (big[cx - centerX + x, cy - centerY + y] is not 0 and uint c) into[x, y] = c;
    }

    info.Add($"  \"{unit.Id}\": {{ \"w\": {w}, \"h\": {h}, \"below\": {down}, \"variants\": {unit.Variants}, \"muzzle\": [{string.Join(",", muzzles)}] }}");
    previews.Add((unit.Id, atlas, w, h, icon));
    Console.WriteLine($"{unit.Id}: {w}x{h}");
}
WriteInfo(Path.Combine(folder, "units.json"), info);

if (sheet != null && previews.Count > 0)
{
    // For checking by eye: some directions, then moving, aiming and firing, on grass, 4 times bigger.
    (int Row, int Dir)[] shown = [(0, 0), (0, 1), (0, 2), (0, 4), (0, 5), (2, 1), (4, 1), (6, 0), (7, 0)];
    const int zoom = 4;
    int wide = previews.Max(p => p.W) * shown.Length + 72, high = previews.Sum(p => Math.Max(p.H * (p.Atlas.H / p.H / 8), 0) + 4);
    var all = new Picture(wide * zoom, high * zoom);
    Array.Fill(all.Pixels, 0xff4fb573);
    int top = 0;
    foreach ((_, Picture a, int w, int h, Picture icon) in previews)
        for (int v = 0; v < a.H / h / 8; v++)
        {
            for (int i = 0; i < shown.Length; i++) Blit(a, shown[i].Dir * w, (shown[i].Row + v * 8) * h, w, h, i * w, top);
            if (v == 0) Blit(icon, 0, 0, 72, Math.Min(72, h), shown.Length * w, top);
            top += h + (v == a.H / h / 8 - 1 ? 4 : 0);
        }
    all.SavePng(sheet);

    void Blit(Picture from, int sx, int sy, int w, int h, int tx, int ty)
    {
        for (int y = 0; y < h * zoom; y++)
            for (int x = 0; x < w * zoom; x++)
            {
                uint c = from[sx + x / zoom, sy + y / zoom];
                if (c != 0 && tx * zoom + x < all.W && ty * zoom + y < all.H) all[tx * zoom + x, ty * zoom + y] = c;
            }
    }
}

// Replaces the lines of what was drawn just now and keeps the others.
static void WriteInfo(string path, List<string> lines)
{
    static string Id(string line) => line.Split('"')[1];
    List<string> all = File.Exists(path) ? [.. File.ReadAllLines(path).Where(l => l.StartsWith("  \"")).Select(l => l.TrimEnd(','))] : [];
    foreach (string line in lines)
        if (all.FindIndex(l => Id(l) == Id(line)) is >= 0 and int i) all[i] = line;
        else all.Add(line);
    File.WriteAllText(path, "{\n" + string.Join(",\n", all) + "\n}\n", new UTF8Encoding(false));
}

static (int CenterX, int CenterY, int Extent) Bounds(Picture p)
{
    int x0 = p.W, x1 = 0, y0 = p.H, y1 = 0;
    for (int y = 0; y < p.H; y++)
        for (int x = 0; x < p.W; x++)
            if (p[x, y] != 0) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
    return ((x0 + x1 + 1) / 2, (y0 + y1 + 1) / 2, Math.Max(x1 - x0, y1 - y0) + 1);
}
