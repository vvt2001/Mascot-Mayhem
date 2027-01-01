using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

/// <summary>Sheets of the pets. Columns: 8 directions. Rows: 4 resting, 6 moving, 5 attacking. Next to each a portrait for the console and
/// a small one for lists. The gift boxes are drawn from one side only, in 4 rows.
///   dotnet run -c Release --project art-src/unit-models -- godot/art --pets [id ...] [--draft]
/// --draft: only some frames from some sides, side by side on grass, for checking by eye.</summary>
public static class PetSheets
{
    public static readonly (Act Act, int Frames)[] Rows = [(Act.Idle, 4), (Act.Walk, 6), (Act.Attack, 5)];

    public static void Draw(string folder, string[] only, bool draft)
    {
        Directory.CreateDirectory(folder);
        foreach (Mascots.Pet box in Mascots.Boxes.Where(p => only.Length == 0 || only.Contains(p.Id))) if (!draft) Box(folder, box);
        Motion[] frames = [.. Rows.SelectMany(r => Enumerable.Range(0, r.Frames).Select(i => new Motion(r.Act, i / (float)r.Frames)))];
        int[] sides = draft ? [0, 1, 2, 4, 5, 6] : [0, 1, 2, 3, 4, 5, 6, 7], shown = draft ? [0, 4, 6, 11, 12] : [.. Enumerable.Range(0, frames.Length)];
        foreach (Mascots.Pet pet in Mascots.Pets.Concat(Mascots.Helpers).Where(p => only.Length == 0 || only.Contains(p.Id)))
        {
            const int space = 260;
            var cells = new Picture[shown.Length, sides.Length];
            int left = 0, right = 0, up = 0, down = 0;
            for (int r = 0; r < shown.Length; r++)
            {
                var shape = new Shape();
                pet.Build(shape, frames[shown[r]]);
                for (int d = 0; d < sides.Length; d++)
                {
                    Picture p = cells[r, d] = Render.Draw(shape, View.Unit(sides[d]), space, Render.PixelsPerCell * pet.Size, true);
                    for (int y = 0; y < space; y++)
                        for (int x = 0; x < space; x++)
                        {
                            if (p[x, y] == 0) continue;
                            if (x == 0 || y == 0 || x == space - 1 || y == space - 1) throw new Exception($"{pet.Id} does not fit in {space} pixels: picture {shown[r]} from side {sides[d]} reaches {x}, {y}");
                            left = Math.Max(left, space / 2 - x); right = Math.Max(right, x + 1 - space / 2);
                            up = Math.Max(up, space / 2 - y); down = Math.Max(down, y + 1 - space / 2);
                        }
                }
            }
            int half = Math.Max(left, right), w = half * 2, h = up + down, zoom = draft ? 2 : 1;
            var sheet = new Picture(w * sides.Length * zoom, h * shown.Length * zoom);
            if (draft) Array.Fill(sheet.Pixels, 0xff4fb573);
            for (int r = 0; r < shown.Length; r++)
                for (int d = 0; d < sides.Length; d++)
                    for (int y = 0; y < h * zoom; y++)
                        for (int x = 0; x < w * zoom; x++)
                            if (cells[r, d][space / 2 - half + x / zoom, space / 2 - up + y / zoom] is not 0 and uint c) sheet[d * w * zoom + x, r * h * zoom + y] = draft ? Lay(c, 0xff4fb573) : c;
            sheet.SavePng(Path.Combine(folder, pet.Id + ".png"));
            if (!draft) Portraits(folder, pet);
            // One file per pet, so that several can be drawn at the same time
            File.WriteAllText(Path.Combine(folder, pet.Id + ".json"), $"{{ \"name\": \"{pet.Name}\", \"w\": {w}, \"h\": {h}, \"below\": {down}, \"idle\": 4, \"walk\": 6, \"attack\": 5{(pet.Shoots ? $", \"muzzle\": [{Muzzles(pet)}]" : "")} }}\n", new UTF8Encoding(false));
            Console.WriteLine($"{pet.Id}: {w}x{h}");
        }
    }

    /// <summary>Where the shots of a pet leave its picture when they do: pixels right of and above its feet, for every direction.</summary>
    private static string Muzzles(Mascots.Pet pet)
    {
        var shape = new Shape();
        pet.Build(shape, new Motion(Act.Attack, 0.4f));
        return string.Join(", ", Enumerable.Range(0, 8).Select(d => Render.Project(shape.Muzzle, View.Unit(d)) * pet.Size).Select(p => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"[{p.X:0.0}, {p.Y:0.0}]")));
    }

    /// <summary>A colour that may be see-through on top of a full one.</summary>
    private static uint Lay(uint c, uint under)
    {
        uint a = c >> 24, sum = 0xff000000;
        if (a >= 0xf0) return c;
        for (int k = 0; k < 24; k += 8) sum |= ((c >> k & 255) * a + (under >> k & 255) * (255 - a)) / 255 << k;
        return sum;
    }

    private static void Portraits(string folder, Mascots.Pet pet)
    {
        foreach ((string name, int room, int size) in new[] { ("_icon", 72, 64), ("_small", 28, 26) })
        {
            var shape = new Shape();
            pet.Build(shape, new Motion(Act.Idle, 0));
            (int x0, int y0, int x1, int y1) = Edges(Render.Draw(shape, View.Unit(1), 200, 24, true));
            Picture big = Render.Draw(shape, View.Unit(1), 200, 24f * size / Math.Max(x1 - x0 + 1, y1 - y0 + 1), true);
            (x0, y0, x1, y1) = Edges(big);
            var into = new Picture(room, room);
            int dx = (x0 + x1 + 1) / 2 - room / 2, dy = (y0 + y1 + 1) / 2 - room / 2;
            for (int y = 0; y < room; y++) for (int x = 0; x < room; x++) into[x, y] = big[x + dx, y + dy];
            into.SavePng(Path.Combine(folder, pet.Id + name + ".png"));
        }
    }

    private static void Box(string folder, Mascots.Pet box)
    {
        const int space = 120, rows = 4;
        Picture[] cells = [.. Enumerable.Range(0, rows).Select(i => { var shape = new Shape(); box.Build(shape, new Motion(Act.Idle, i / (float)rows)); return Render.Draw(shape, new View(28, 32), space, Render.PixelsPerCell * box.Size, true); })];
        var edges = cells.Select(Edges).ToArray();
        int half = Math.Max(space / 2 - edges.Min(e => e.Left), edges.Max(e => e.Right) + 1 - space / 2), top = edges.Min(e => e.Top), h = edges.Max(e => e.Bottom) + 1 - top, w = half * 2;
        var sheet = new Picture(w, h * rows);
        for (int r = 0; r < rows; r++) for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) sheet[x, r * h + y] = cells[r][space / 2 - half + x, top + y];
        sheet.SavePng(Path.Combine(folder, box.Id + ".png"));
        File.WriteAllText(Path.Combine(folder, box.Id + ".json"), $"{{ \"name\": \"{box.Name}\", \"w\": {w}, \"h\": {h}, \"below\": {top + h - space / 2}, \"idle\": {rows} }}\n", new UTF8Encoding(false));
        Portraits(folder, box);
        Console.WriteLine($"{box.Id}: {w}x{h}");
    }

    private static (int Left, int Top, int Right, int Bottom) Edges(Picture p)
    {
        int x0 = p.W, x1 = 0, y0 = p.H, y1 = 0;
        for (int y = 0; y < p.H; y++)
            for (int x = 0; x < p.W; x++)
                if (p[x, y] != 0) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
        return (x0, y0, x1, y1);
    }
}
