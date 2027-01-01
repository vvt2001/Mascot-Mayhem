using System.Collections.Generic;
using System.Linq;
using Game.Sim;
using Godot;
using GameSim = Game.Sim.Sim;

namespace HoloRts;

/// <summary>The pets of this match, in the upper left corner: who comes next and when, the gifts that every side has, and on request a list of all of them.</summary>
public partial class Console
{
    /// <summary>The first look at the pets of the match goes away by itself.</summary>
    private const int Greeting = 30 * GameSim.TicksPerSecond;
    private const int PetRow = 32, BoxHeight = Slot + 11;
    private const string HowTo = "Beat it, then pick up the box it drops";
    private bool _petList, _tipBelow;
    /// <summary>What lies over the game there and keeps clicks from going through.</summary>
    private readonly List<Rect2> _petAreas = [];
    /// <summary>For the self-test: the words below the pictures, from left to right.</summary>
    public readonly List<string> PetWords = [];

    public void TogglePets() { if (Sim.WithPets) { _petList = !_petList; Sound.Play("click", 0.6f); } }
    public bool PetListShown => _petList;
    /// <summary>Middle of the button that opens the list, in window coordinates.</summary>
    public Vector2 PetTabAt => GetGlobalTransformWithCanvas() * PetTab.GetCenter();

    private float PetTop => main.Replay == null ? 3 : (Size.X < 740 ? 58 : 2) + Sim.Players.Length * 13 + 24;   // below what everybody has
    private Rect2 PetTab => new(3, PetTop, 86, 15);

    /// <summary>Where the list of all pets goes, below the row of pictures.</summary>
    private Rect2 ListArea => new(3, PetTop + 20 + BoxHeight, Mathf.Floor(Mathf.Min(330, (Size.X - 6) / 2)) * 2, 21 + Mathf.Max(Sim.SmallKinds.Count, Sim.GiantKinds.Count) * PetRow);
    /// <summary>In a small window the list needs the place of the groups; they come back when it is closed, and their keys work all the time.</summary>
    private bool ListOverGroups => _petList && Sim.WithPets && ListArea.End.Y > GroupTop;

    private bool OnPets(Vector2 p) => _petAreas.Any(r => r.HasPoint(p));

    private static string PetPicture(PetDef p) => $"pets/{p.Id}_small";
    /// <summary>Rounded up, so that it says 0:00 only when it is over.</summary>
    private static string Countdown(int ticks) => Archive.Clock(System.Math.Max(0, ticks) + GameSim.TicksPerSecond - 1);

    private void PointBelow(Tip tip, Rect2 at) { (_tip, _tipAt) = (tip, new Vector2(at.Position.X, at.End.Y + 2)); _tipBelow = true; }

    private void DrawPets()
    {
        _petAreas.Clear();
        PetWords.Clear();
        if (!Sim.WithPets) return;
        Frame(_look + (_petList || Hover(PetTab) ? "_slot_on" : "_slot"), PetTab);
        Write("CREATURES  F1", PetTab.Position.X, PetTab.Position.Y + 2, Text, PetTab.Size.X, HorizontalAlignment.Center);
        _buttons.Add((PetTab, TogglePets));
        _petAreas.Add(PetTab);

        float y = PetTop + 17, x = NextPets(3, y);
        if (!main.Demo) OwnGifts(x + 6, y);
        y += BoxHeight + 3;
        if (_petList) WholeList();
        else if (!main.Demo && Sim.Tick < Greeting && !main.Learning) FirstLook(y);   // a lesson needs the room
        else OtherGifts(y);
    }

    /// <summary>A picture in a frame with a word below it.</summary>
    private Rect2 PetBox(float x, float y, string icon, string word, Color color, bool lit = false, bool dark = false)
    {
        var at = new Rect2(x, y, Slot, Slot);
        Frame(_look + (lit || Hover(at) ? "_slot_on" : "_slot"), at);
        DrawTextureRect(Picture(icon), new Rect2(at.Position + new Vector2(3, 3), 28, 28), false, dark ? new Color(0.55f, 0.52f, 0.7f) : Colors.White);
        DrawRect(new Rect2(x, y + Slot, Slot, 11), new Color(Ui.Ink, 0.72f));
        Write(word, x, y + Slot + 1, color, Slot, HorizontalAlignment.Center);
        _petAreas.Add(at.GrowSide(Side.Bottom, 11));
        PetWords.Add(word);
        return at;
    }

    /// <summary>The small one near the own base and the giant: here, or on the way. Returns where the next box goes.</summary>
    private float NextPets(float x, float y)
    {
        PetDef[] kinds = main.Data.Pets.Kinds;
        if (!main.Learning && Sim.NextSmall is >= 0 and var next)
        {
            int own = Sim.Camps.FindIndex(c => c.Side >= 0 && (main.Demo || c.Side == Sim.Players[main.Human].Start));
            PetDef p = kinds[own >= 0 ? Sim.Camps[own].Kind : next];
            string body = $"{p.Gift}: {p.Tip}\n{HowTo}";
            if (own >= 0) One(p, "here", Good, $"{(main.Demo ? "Familiar, asleep near every base" : "Familiar, asleep near your base")}\n{body}\nNext: {kinds[next].Name} in {Countdown(Sim.NextSmallIn)}", Sim.Camps[own].At);
            else One(p, Countdown(Sim.NextSmallIn), Text, $"Next Familiar, near every base\n{body}");
        }
        if (Sim.GiantKinds.Count == 0) return x;
        int here = Sim.Camps.FindIndex(c => c.Side < 0), box = Sim.Boxes.FindIndex(b => kinds[b.Kind].Giant);
        if (box >= 0) One(kinds[Sim.Boxes[box].Kind], "box!", Fair, $"Its box is unclaimed\nStand at it for {main.Data.Pets.BoxOpens / GameSim.TicksPerSecond} s with no enemy next to it", Sim.Boxes[box].At);
        else if (here >= 0) One(kinds[Sim.Camps[here].Kind], "here", Good, $"Myth, open to all sides\n{Gift(Sim.Camps[here].Kind)}\n{HowTo}", Sim.Camps[here].At);
        else if (Sim.Coming >= 0) One(kinds[Sim.Coming], Countdown(Sim.ComingIn), Fair, $"Myth, arriving at the marked place\n{Gift(Sim.Coming)}\n{HowTo}", Sim.ComingAt);
        else if (!main.Learning && Sim.ComingIn is > 0 and < int.MaxValue / 2)
        {
            Rect2 at = PetBox(x, y, "pets/box_big_small", Countdown(Sim.ComingIn), Text, dark: true);
            if (Hover(at)) PointBelow(new Tip("Next Myth", $"{string.Join(", ", Sim.GiantKinds.Select(k => kinds[k].Name))}\nAnnounced {main.Data.Pets.Notice / GameSim.TicksPerSecond} s before it arrives"), at);
            x += Slot + 2;
        }
        return x;

        string Gift(int kind) => $"{kinds[kind].Gift}: {kinds[kind].Tip}\nSkills: {string.Join(", ", kinds[kind].Skills.Select(s => s.Name))}";
        void One(PetDef p, string word, Color color, string tip, FixVec2? place = null)
        {
            Rect2 at = PetBox(x, y, PetPicture(p), word, color, dark: place == null);
            if (Hover(at)) PointBelow(new Tip(p.Name, tip + (place == null ? "" : "\nClick to look there")), at);
            if (place is { } there) _buttons.Add((at, () => main.World.Focus(main.World.At(there))));
            x += Slot + 2;
        }
    }

    /// <summary>What the own side has from pets: how long it still lasts, and what waits to be used.</summary>
    private void OwnGifts(float x, float y)
    {
        Player me = Sim.Players[main.Human];
        foreach (PetDef p in main.Data.Pets.Kinds)
        {
            if (Sim.HasCall(main.Human, p.Index))
            {
                Rect2 at = PetBox(x, y, PetPicture(p), "ready", Good, true);
                Write("F2", at.Position.X + 3, at.Position.Y + 1, Fair);
                if (Hover(at)) PointBelow(new Tip(p.Gift, p.Tip, "F2"), at);
                _buttons.Add((at, () => main.Control.StartCall(p.Index)));
                x += Slot + 2;
            }
            if (me.Gifts[p.Index] == 0) continue;
            int left = me.Gifts[p.Index];
            bool kept = left == GameSim.ForGood;
            Rect2 box = PetBox(x, y, PetPicture(p), kept ? "always" : Countdown(left), kept ? Fair : left < 10 * GameSim.TicksPerSecond ? Poor : Good, kept);
            if (Hover(box)) PointBelow(new Tip(p.Gift, GiftText(p, left)), box);
            x += Slot + 2;
        }
    }

    /// <summary>What a gift does and how long it still lasts. The text of one that stays already says so.</summary>
    internal static string GiftText(PetDef p, int left) => left == GameSim.ForGood ? p.Tip : $"{p.Tip}\n{(left != 0 ? $"{Countdown(left)} left" : "Not used yet")}";

    /// <summary>A line for every other side that has something.</summary>
    private void OtherGifts(float y)
    {
        var done = new HashSet<int>();
        foreach (Player p in Sim.Players)
        {
            if (!main.Demo && Sim.Allied(main.Human, p.Id) || !done.Add(p.Allies)) continue;
            Player[] side = [.. Sim.Players.Where(o => Sim.Allied(o.Id, p.Id))];
            PetDef[] has = [.. main.Data.Pets.Kinds.Where(k => side.Any(o => !o.Defeated && (o.Gifts[k.Index] != 0 || o.Calls[k.Index] > 0)))];
            if (has.Length == 0 || y + 18 > (Groups().Any() ? GroupTop : Left.Position.Y)) continue;
            var line = new Rect2(3, y, side.Length * 9 + has.Length * 17 + 5, 18);
            DrawRect(line, new Color(Ui.Ink, 0.72f));
            _petAreas.Add(line);
            float x = 6;
            foreach (Player o in side) { DrawRect(new Rect2(x, y + 5, 8, 8), Ui.Sides[main.SideOf(o.Id)].Darkened(o.Defeated ? 0.7f : 0)); x += 9; }
            x += 2;
            foreach (PetDef k in has)
            {
                Player owner = side.First(o => !o.Defeated);
                int left = owner.Gifts[k.Index];
                var at = new Rect2(x, y + 1, 16, 16);
                if (left == GameSim.ForGood) DrawRect(at, Fair, false, 1);
                DrawTextureRect(Picture(PetPicture(k)), new Rect2(x + 1, y + 2, 14, 14), false, left > 0 && left < 10 * GameSim.TicksPerSecond && left / 6 % 2 == 0 ? new Color(0.5f, 0.45f, 0.6f) : Colors.White);
                if (Hover(at)) PointBelow(new Tip($"{main.NameOf(owner.Id)}: {k.Gift}", GiftText(k, left)), at);
                x += 17;
            }
            y += 20;
        }
    }

    /// <summary>For the first moments: the pictures only.</summary>
    private void FirstLook(float y)
    {
        int n = Sim.SmallKinds.Count + Sim.GiantKinds.Count;
        var panel = new Rect2(3, y, n * 31 + 19, 55);
        Frame(_look + "_screen", panel);
        _petAreas.Add(panel);
        Write("FAMILIARS", panel.Position.X + 6, y + 6, Fair);
        Write("MYTHS", panel.Position.X + 13 + Sim.SmallKinds.Count * 31, y + 6, Fair);
        float x = panel.Position.X + 6;
        foreach (List<int> group in new[] { Sim.SmallKinds, Sim.GiantKinds })
        {
            foreach (int k in group)
            {
                PetDef p = main.Data.Pets.Kinds[k];
                var at = new Rect2(x, y + 19, 30, 30);
                Frame(_look + (Hover(at) ? "_slot_on" : "_slot"), at);
                DrawTextureRect(Picture(PetPicture(p)), new Rect2(at.Position + Vector2.One, 28, 28), false);
                if (Hover(at)) PointBelow(new Tip(p.Name, $"{p.Gift}: {p.Tip}"), at);
                x += 31;
            }
            x += 7;
        }
    }

    /// <summary>All of them with what they give, Familiars on the left and Myths on the right.</summary>
    private void WholeList()
    {
        Rect2 panel = ListArea;
        float half = panel.Size.X / 2;
        Frame(_look + "_screen", panel);
        _petAreas.Add(panel);
        Column(3, "FAMILIARS", $"near every base, every {main.Data.Pets.Every / GameSim.TicksPerSecond / 60} min", Sim.SmallKinds, Sim.NextSmall);
        Column(3 + half, "MYTHS", "point at one for its skills", Sim.GiantKinds, Sim.Coming);

        void Column(float left, string title, string when, List<int> list, int next)
        {
            float y = panel.Position.Y;
            Write(title, left + 6, y + 5, Fair);
            Write(when, left + 6, y + 5, Ui.Dim, half - 12, HorizontalAlignment.Right);
            for (int i = 0; i < list.Count; i++)
            {
                PetDef p = main.Data.Pets.Kinds[list[i]];
                float top = y + 17 + i * PetRow;
                var row = new Rect2(left + 5, top, half - 8, PetRow - 1);
                bool hot = p.Skills.Length > 0 && Hover(row);
                Frame(_look + (hot ? "_slot_on" : "_slot"), new Rect2(left + 5, top, 30, 30));
                if (hot) PointBelow(new Tip($"Skills of {p.Name}", string.Join("\n", p.Skills.Select(s => $"{s.Name.ToUpperInvariant()}{(s.Last ? " (final skill)" : "")}\n{s.Tip}\n> {s.Counter}"))), new Rect2(left + 5, y - 2, 10, 0));
                DrawTextureRect(Picture(PetPicture(p)), new Rect2(left + 6, top + 1, 28, 28), false);
                Write(p.Name, left + 40, top, Text);
                Write(p.Gift, left + 46 + Wide(p.Name), top, Good);
                if (list[i] == next) Write("next", left + 40, top, Fair, half - 46, HorizontalAlignment.Right);
                List<string> lines = Wrap(p.Tip, half - 46);
                for (int k = 0; k < lines.Count && k < 2; k++) Write(lines[k], left + 40, top + 10 + k * 10, Ui.Dim);
            }
        }
    }
}
