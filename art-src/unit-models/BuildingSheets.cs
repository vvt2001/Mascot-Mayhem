using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

/// <summary>
/// Writes one sheet per building: a row per variant, with the loop frames first and then, for things that get built,
/// three construction stages, and for some the frames of an attack.
/// </summary>
public static class BuildingSheets
{
    private const int Space = 170, Stages = 3;

    public static void Draw(string folder, string[] only, string? sheet, Action<string, List<string>> writeInfo)
    {
        Directory.CreateDirectory(folder);
        var info = new List<string>();
        var previews = new List<Picture>();
        foreach (Buildings.Building b in Buildings.All)
        {
            if (only.Length > 0 && !only.Contains(b.Id)) continue;
            int built = b.Frames + (b.Built ? Stages : 0), columns = built + b.Strike, left = 0, up = 0, down = 0;
            var cells = new Picture[b.Variants, columns];
            for (int v = 0; v < b.Variants; v++)
                for (int c = 0; c < columns; c++)
                {
                    var shape = new Shape();
                    b.Make(shape, c < b.Frames ? c : c < built ? 0 : c - built + b.Frames, v);
                    if (c >= b.Frames && c < built) Buildings.Unfinished(shape, b, c - b.Frames);
                    Picture p = cells[v, c] = Render.Draw(shape, View.Building, Space);
                    for (int y = 0; y < Space; y++)
                        for (int x = 0; x < Space; x++)
                            if (p[x, y] != 0) { left = Math.Max(left, Math.Max(Space / 2 - x, x + 1 - Space / 2)); up = Math.Max(up, Space / 2 - y); down = Math.Max(down, y + 1 - Space / 2); }
                }
            if (left >= Space / 2 || up >= Space / 2) throw new Exception($"{b.Id} does not fit in {Space} pixels");
            int w = left * 2, h = up + down;
            var atlas = new Picture(w * columns, h * b.Variants);
            for (int v = 0; v < b.Variants; v++)
                for (int c = 0; c < columns; c++)
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++) atlas[c * w + x, v * h + y] = cells[v, c][Space / 2 - left + x, Space / 2 - up + y];
            atlas.SavePng(Path.Combine(folder, b.Id + ".png"));
            // Whole pictures for the HUD, drawn at their size instead of shrunk
            foreach ((string name, int size) in ((string, int)[])[("icon", 72), ("small", 28)])
                {
                    var shape = new Shape();
                    b.Make(shape, 0, 0);
                    Picture big = Render.Draw(shape, View.Building, 260, Render.PixelsPerCell * (size - 2f) / Math.Max(w, h));
                    int x0 = 260, x1 = 0, y0 = 260, y1 = 0;
                    for (int y = 0; y < 260; y++) for (int x = 0; x < 260; x++) if (big[x, y] != 0) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
                    var cut = new Picture(size, size);
                    for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) cut[x, y] = big[(x0 + x1 + 1) / 2 - size / 2 + x, (y0 + y1 + 1) / 2 - size / 2 + y];
                    cut.SavePng(Path.Combine(folder, $"{b.Id}_{name}.png"));
                }
            info.Add($"  \"{b.Id}\": {{ \"w\": {w}, \"h\": {h}, \"below\": {down}, \"frames\": {b.Frames}, \"stages\": {(b.Built ? Stages : 0)}, \"variants\": {b.Variants}, \"strike\": {b.Strike} }}");
            previews.Add(atlas);
            Console.WriteLine($"{b.Id}: {w}x{h}");
        }
        writeInfo(Path.Combine(folder, "buildings.json"), info);
        if (only.Length == 0)
        {
            Icon("penlight", Buildings.PenlightIcon);
            Icon("kirameki", Buildings.KiramekiIcon);
        }
        if (sheet == null || previews.Count == 0) return;
        const int zoom = 3;
        var all = new Picture(previews.Max(p => p.W) * zoom, previews.Sum(p => p.H + 2) * zoom);
        Array.Fill(all.Pixels, 0xff4fb573);
        int top = 0;
        foreach (Picture p in previews)
        {
            for (int y = 0; y < p.H * zoom; y++) for (int x = 0; x < p.W * zoom; x++) if (p[x / zoom, y / zoom] is var c && c != 0) all[x, top * zoom + y] = c | 0xff000000;
            top += p.H + 2;
        }
        all.SavePng(sheet);

        void Icon(string name, Action<Shape> make)
        {
            var shape = new Shape();
            make(shape);
            Render.Draw(shape, new View(0, 0), 24, 14).SavePng(Path.Combine(folder, name + "_icon.png"));
        }
    }
}
