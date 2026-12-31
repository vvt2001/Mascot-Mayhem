using System;
using System.IO;

// Draws the title of the game and the logos of the factions.
// Run:  dotnet run -c Release -- <folder with ref_*.png> <godot/art folder> <output folder>
// The references are the pictures in "ref images/faction title logo", saved as PNG by to_png.gd.
(string refs, string art, string to) = (args[0], args[1], args[2]);
Directory.CreateDirectory(to);
foreach ((string id, Func<Canvas, int, Canvas> draw, int width) in new (string, Func<Canvas, int, Canvas>, int)[] { ("advent", Factions.Advent, 172), ("justice", Factions.Justice, 172), ("promise", Factions.Promise, 172) })
{
    Canvas c = draw(Canvas.Load(Path.Combine(refs, $"ref_{id}.png")), width);
    c.Save(Path.Combine(to, $"logo_{id}.png"));
    Console.WriteLine($"{id} {c.W}x{c.H}");
}
Canvas title = Title.Draw(Path.Combine(art, "units"));
title.Save(Path.Combine(to, "logo.png"));
Console.WriteLine($"title {title.W}x{title.H}");
