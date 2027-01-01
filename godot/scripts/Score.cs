using System;
using System.Linq;
using Game.Sim;
using Godot;

namespace HoloRts;

/// <summary>What everybody has done, for the end of a match: a row for every player.</summary>
public partial class Score(Main main) : Control
{
    private const int Row = 14, Head = 30, Names = 124, Wide = 42, Gap = 8;
    private static readonly string[] Heads = ["MADE", "LOST", "KILLED", "BUILT", "LOST", "RAZED"];
    private Texture2D[] _icons = [];

    public Score() : this(null!) { }

    /// <summary>In the order of the columns.</summary>
    public static int[] Values(Tally t) => [t.Made, t.Lost, t.Killed, t.Built, t.Ruined, t.Razed, t.Minerals, t.Gas];

    /// <summary>Left edge of a column. The three groups stand a little apart.</summary>
    private static int At(int column) => Names + column * Wide + column / 3 * Gap;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        _icons = [.. new[] { "penlight", "kirameki" }.Select(n => GD.Load<Texture2D>($"res://art/hud/res_{n}.png"))];
        CustomMinimumSize = new Vector2(At(8), Head + main.Sim.Players.Length * Row);
        VisibilityChanged += QueueRedraw;
    }

    public override void _Draw()
    {
        Font font = Ui.Theme.DefaultFont;
        void Write(string text, float x, float y, float width, Color color, HorizontalAlignment align = HorizontalAlignment.Right)
        {
            text = Speech.In(text);
            DrawString(font, new Vector2(x + 1, y + 9), text, align, width, 10, Ui.Ink);
            DrawString(font, new Vector2(x, y + 8), text, align, width, 10, color);
        }

        foreach ((int from, int to, string group) in new[] { (0, 3, "UNITS"), (3, 6, "BUILDINGS"), (6, 8, "HARVESTED") })
        {
            DrawRect(new Rect2(At(from) + 4, 0, At(to - 1) + Wide - At(from) - 4, Size.Y), new Color(Ui.Ink, 0.45f));
            Write(group, At(from) + 4, 3, At(to - 1) + Wide - At(from) - 4, Ui.Gold, HorizontalAlignment.Center);
        }
        for (int i = 0; i < Heads.Length; i++) Write(Heads[i] == "LOST" ? "LOST IN BATTLE" : Heads[i], At(i), 16, Wide - 4, Ui.Dim);
        for (int i = 0; i < 2; i++) DrawTexture(_icons[i], new Vector2(At(6 + i) + Wide - 4 - _icons[i].GetWidth(), 14));

        float y = Head;
        foreach (Player p in main.Sim.Players.OrderBy(p => p.Team).ThenBy(p => p.Id))
        {
            bool own = p.Id == main.Human && main.Match.Start.Levels[p.Id] < 0;
            if (own) DrawRect(new Rect2(0, y - 1, Size.X, Row - 1), new Color(1, 1, 1, 0.12f));
            Color side = Ui.Sides[main.SideOf(p.Id)];
            DrawRect(new Rect2(3, y + 1, 8, 8), side);
            string name = main.Sim.FactionOf(p.Id).Name;
            int level = main.Match.Start.Levels[p.Id];
            bool named = !own && level < 0 && main.NameOf(p.Id) != Ui.SideNames[main.SideOf(p.Id)];
            Write(named ? main.NameOf(p.Id) : name, 16, y + 1, 90, Colors.White, HorizontalAlignment.Left);
            Write(own ? "you" : level >= 0 ? $"{(AiLevel)level}".ToLowerInvariant() : "", 16, y + 1, Names - 20, Ui.Dim);
            int[] values = Values(p.Done);
            for (int i = 0; i < values.Length; i++) Write($"{values[i]}", At(i), y + 1, Wide - 4, values[i] == 0 ? Ui.Dim : Colors.White);
            y += Row;
        }
    }
}
