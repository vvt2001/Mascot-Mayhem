using System;
using System.Collections.Generic;
using System.Linq;
using Game.Sim;
using Godot;
using GameSim = Game.Sim.Sim;

namespace HoloRts;

/// <summary>The console at the bottom of the screen: minimap, what is selected, and a command card of three by three buttons.
/// Drawn by hand in the big pixels of the game picture, in the style of the player's faction.</summary>
public partial class Console(Main main) : Control
{
    private const int Edge = 8, Crest = 14, Slot = 34, Gap = 2, Post = 28, PostHeight = 156, Page = 12;
    private const int CardSide = Slot * 3 + Gap * 2, LeftWidth = Minimap.Pixels + Edge * 2, RightWidth = CardSide + Edge * 2, MiddleHeight = 98 + Crest + Edge;
    private static readonly Color Text = new("f1ecff"), Good = new("6ee86a"), Fair = new("ffd84f"), Poor = new("ff6a55"), EnergyColor = new("d79bff"), ShieldColor = new("6fe0ff");

    public Console() : this(null!) { }

    /// <summary>What to show about the thing under the mouse.</summary>
    private sealed record Tip(string Title, string Body = "", string Key = "", int Cost = 0, int Gas = 0, int Energy = 0, bool Warn = false);

    private readonly Dictionary<string, Texture2D> _textures = [];
    private readonly Dictionary<string, StyleBoxTexture> _frames = [];
    private static Font Letters => Ui.Theme.DefaultFont;
    private Minimap _minimap = null!;
    private string _look = "advent";
    private List<Entity> _selected = [];
    private readonly List<(Rect2 At, Action Run)> _buttons = [];
    private int _page, _down = -1;
    private Tip? _tip;
    private Vector2 _tipAt;

    private GameSim Sim => main.Sim;
    /// <summary>The minimap as it is now, as a PNG.</summary>
    public byte[] MapPicture() => _minimap.Png();
    public Rect2 MinimapArea => _minimap.GetGlobalTransformWithCanvas() * new Rect2(Vector2.Zero, _minimap.Size);
    /// <summary>Middle of a button of the command card, 0 to 8, in window coordinates.</summary>
    public Vector2 ButtonAt(int slot) => GetGlobalTransformWithCanvas() * SlotRect(slot).GetCenter();
    public Vector2? GroupAt(int n) => Groups().Where(g => g.Number == n).Select(g => (Vector2?)(GetGlobalTransformWithCanvas() * g.At.GetCenter())).FirstOrDefault();
    public readonly List<Word> Explained = [];

    // ---- Layout ----

    private Rect2 Left => new(0, Size.Y - Minimap.Pixels - Crest - Edge, LeftWidth, Minimap.Pixels + Crest + Edge);
    private Rect2 Right => new(Size.X - RightWidth, Size.Y - CardSide - Crest - Edge, RightWidth, CardSide + Crest + Edge);
    /// <summary>On a wide window the middle block keeps its size, and a low wall joins it to the other two.</summary>
    private Rect2 Middle
    {
        get
        {
            float free = Size.X - LeftWidth - RightWidth + 4, width = Mathf.Min(free, 390);
            return new Rect2(Mathf.Round(LeftWidth - 2 + (free - width) / 2), Size.Y - MiddleHeight, width, MiddleHeight);
        }
    }
    private Rect2 Wall => new(LeftWidth - 2, Size.Y - Crest - Edge, Size.X - LeftWidth - RightWidth + 4, Crest + Edge);
    private Rect2 MenuTab => new(Size.X - RightWidth + 26, Right.Position.Y - 13, 74, 15);
    private Rect2 SlotRect(int i) => new(Right.Position + new Vector2(Edge + i % 3 * (Slot + Gap), Crest + i / 3 * (Slot + Gap)), new Vector2(Slot, Slot));

    private const int GroupSide = 32;
    private float GroupTop => Left.Position.Y - GroupSide - 3;
    /// <summary>The groups that have somebody in them, side by side above the minimap, in the order of the keys.</summary>
    private IEnumerable<(int Number, Entity[] Crew, Rect2 At)> Groups()
    {
        if (ListOverGroups) yield break;
        float x = 4;
        for (int i = 1; i <= 10; i++)
        {
            if (main.Control.Crew(i % 10) is not { Length: > 0 } crew) continue;
            yield return (i % 10, crew, new Rect2(x, GroupTop, GroupSide, GroupSide));
            x += GroupSide + 2;
        }
    }

    public override void _Ready()
    {
        Ui.Cover(this);
        _look = main.Data.Factions[Sim.Players[main.Human].Faction].Id;
        AddChild(_minimap = new Minimap(main) { Size = new Vector2(Minimap.Pixels, Minimap.Pixels) });
        MouseExited += () => _down = -1;
    }

    /// <summary>Clicks beside the console go to the game.</summary>
    public override bool _HasPoint(Vector2 p) => Left.HasPoint(p) || Right.HasPoint(p) || Middle.HasPoint(p) || Wall.HasPoint(p) || !main.Demo && MenuTab.HasPoint(p) || Groups().Any(g => g.At.HasPoint(p)) || OnPets(p);

    public override void _Process(double delta)
    {
        _minimap.Position = Left.Position + new Vector2(Edge, Crest);
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent ev)
    {
        AcceptEvent();
        if (ev is not InputEventMouseButton { ButtonIndex: MouseButton.Left } b) return;
        int slot = Enumerable.Range(0, 9).FirstOrDefault(i => SlotRect(i).HasPoint(b.Position), -1);
        if (b.Pressed)
        {
            _down = slot;
            if (slot < 0 && _buttons.FirstOrDefault(x => x.At.HasPoint(b.Position)).Run is { } run) run();
            return;
        }
        if (slot >= 0 && slot == _down && main.Control.Cards().Find(c => c.Slot == slot) is { } card) main.Control.Use(card);
        _down = -1;
    }

    // ---- Drawing helpers ----

    private Texture2D Picture(string path)
    {
        if (!_textures.TryGetValue(path, out Texture2D? t)) _textures[path] = t = GD.Load<Texture2D>($"res://art/{path}.png");
        return t;
    }

    /// <summary>The file with the pictures of a pet. In the air Kotori has the same ones.</summary>
    public static string PetArt(EntityDef d) => d.Id == "pet_kotori_air" ? "kotori" : d.Id["pet_".Length..];

    public static string PictureOf(EntityDef d, string size) => d.IsPet ? $"pets/{PetArt(d)}_{size}" : $"{(d.Kind == EntityKind.Unit ? "units" : "buildings")}/{(d.Lands >= 0 ? d.Id[..^4] : d.Id)}_{size}";   // in the air they look the same

    private void Frame(string name, Rect2 at)
    {
        if (!_frames.TryGetValue(name, out StyleBoxTexture? s))
        {
            _frames[name] = s = new StyleBoxTexture { Texture = Picture("ui/" + name), AxisStretchHorizontal = StyleBoxTexture.AxisStretchMode.Tile, AxisStretchVertical = StyleBoxTexture.AxisStretchMode.Tile };
            s.SetTextureMarginAll(name.EndsWith("block") ? Edge : 4);
            if (name.EndsWith("block")) s.TextureMarginTop = Crest;
        }
        DrawStyleBox(s, at);
    }

    /// <summary>One line, in the language of the player. y is the top of the letters.</summary>
    private void Write(string text, float x, float y, Color color, float width = -1, HorizontalAlignment align = HorizontalAlignment.Left, int size = 1) => Put(Speech.In(text), x, y, color, width, align, size);

    /// <summary>The same for what is in that language already, such as a part of a longer text.</summary>
    private void Put(string text, float x, float y, Color color, float width = -1, HorizontalAlignment align = HorizontalAlignment.Left, int size = 1)
    {
        x = Mathf.Round(x); y = Mathf.Round(y);
        DrawString(Letters, new Vector2(x + size, y + size + 8 * size), text, align, width, 10 * size, Ui.Ink);
        DrawString(Letters, new Vector2(x, y + 8 * size), text, align, width, 10 * size, color);
    }

    private static float Wide(string text) => Letters.GetStringSize(text, HorizontalAlignment.Left, -1, 10).X;

    private List<string> Wrap(string text, float width)
    {
        var lines = new List<string>();
        foreach (string part in Speech.In(text).Split('\n'))
        {
            string line = "";
            foreach (string word in part.Split(' '))
            {
                if (line != "" && Wide(line + " " + word) > width) { lines.Add(line); line = word; }
                else line = line == "" ? word : line + " " + word;
            }
            lines.Add(line);
        }
        return lines;
    }

    /// <summary>The same for the line that begins at this place of a longer text, with its names and words in their colours. Some of them go on in the next line.</summary>
    private void WriteLit(string text, int start, List<(int From, int Length, Color Tint)> marks, float x, float y, Color color)
    {
        Put(text, x, y, color);
        foreach ((int from, int length, Color tint) in marks)
        {
            int a = Mathf.Max(from - start, 0), b = Mathf.Min(from + length - start, text.Length);
            if (a < b) Put(text[a..b], x + Wide(text[..a]), y, tint);
        }
    }

    /// <summary>The marks in the tooltip that is open, and for what text: it stays the same for many frames.</summary>
    private (string Text, List<(int From, int Length, Color Tint)> Marks) _lit = ("", []);

    private void Bar(Rect2 at, float part, Color color)
    {
        DrawRect(at.Grow(1), Ui.Ink);
        DrawRect(at, new Color(color, 0.18f));
        var full = new Rect2(at.Position, Mathf.Round(at.Size.X * Mathf.Clamp(part, 0, 1)), at.Size.Y);
        DrawRect(full, color);
        DrawRect(new Rect2(full.Position, full.Size.X, 1), color.Lightened(0.45f));
    }

    /// <summary>For screenshots: takes the place of the mouse.</summary>
    public Vector2? Pointer;
    public void PointAt(int slot) => Pointer = SlotRect(slot).GetCenter();
    private bool Hover(Rect2 r) => r.HasPoint(Pointer ?? GetLocalMousePosition());

    private static Color HealthColor(float part) => part > 0.66f ? Good : part > 0.33f ? Fair : Poor;

    // ---- The three blocks ----

    public override void _Draw()
    {
        _tip = null;
        _tipBelow = false;
        _buttons.Clear();
        _selected = [.. main.Control.Selected()];
        DrawPets();
        if (!main.Demo)
        {
            Frame(_look + (Hover(MenuTab) ? "_slot_on" : "_slot"), MenuTab);
            Write("MENU  F10", MenuTab.Position.X, MenuTab.Position.Y + 2, Text, MenuTab.Size.X, HorizontalAlignment.Center);
            _buttons.Add((MenuTab, main.Hud.TogglePause));
        }
        Frame(_look + "_block", Wall);
        Frame(_look + "_block", Middle);
        Frame(_look + "_block", Left);
        Frame(_look + "_block", Right);
        Texture2D post = Picture($"hud/{_look}_post");
        float leftPost = Middle.Position.X - 8, rightPost = Middle.End.X - Post + 8;
        DrawTexture(post, new Vector2(leftPost, Size.Y - PostHeight + 6));
        DrawTexture(post, new Vector2(rightPost, Size.Y - PostHeight + 6));

        var inside = new Rect2(leftPost + Post + 3, Middle.Position.Y + Crest, rightPost - leftPost - Post - 6, 98);
        if (_selected.Count == 1) One(_selected[0], inside);
        else if (_selected.Count > 1) Many(inside);
        else if (main.Demo) Write(main.Replay != null ? "REPLAY" : "WATCHING AI VS AI", inside.Position.X, inside.Position.Y + 44, Ui.Dim, inside.Size.X, HorizontalAlignment.Center);
        CommandCard();
        GroupBar();
        Explained.Clear();
        if (_tip != null) ShowTip(_tip);
        else if (!main.Paused) Ask();
    }

    /// <summary>A click on a picture picks the group, just like its number on the keyboard. Two clicks go there.</summary>
    private void GroupBar()
    {
        foreach ((int n, Entity[] crew, Rect2 at) in Groups())
        {
            bool hot = Hover(at), chosen = crew.Length == _selected.Count && crew.All(e => main.Control.IsSelected(e.Id));
            Frame(_look + (hot || chosen || main.Control.Fresh(n) ? "_slot_on" : "_slot"), at);
            DrawTexture(Picture(PictureOf(PlayerControl.Face(crew), "small")), at.Position + new Vector2(2, 2));
            DrawRect(new Rect2(at.Position + new Vector2(2, 2), Wide($"{n}") + 3, 10), new Color(Ui.Ink, 0.75f));
            Write($"{n}", at.Position.X + 3, at.Position.Y + 2, Fair);
            DrawRect(new Rect2(at.End - new Vector2(Wide($"{crew.Length}") + 5, 12), Wide($"{crew.Length}") + 3, 10), new Color(Ui.Ink, 0.75f));
            Write($"{crew.Length}", at.Position.X, at.End.Y - 12, Text, 28, HorizontalAlignment.Right);
            _buttons.Add((at, () => main.Control.Call(n)));
            if (hot) Point(new Tip($"Group {n}", string.Join("\n", crew.GroupBy(e => e.Def).OrderByDescending(g => g.Count() * g.Key.SupplyHalves).Select(g => $"{g.Count()} {g.Key.Name}")) + "\nClick: select them. Double click: go to them", $"{n}"), new Vector2(at.Position.X + 180, at.Position.Y - 3));
        }
    }

    // ---- What the words mean ----

    private const int WordWidth = 166;
    private int Faction => Sim.Players[main.Human].Faction;

    /// <summary>A box for a word, like those next to a playing card. Returns how high it is. up: the corner is the lower left one.</summary>
    private float Explain(Word w, Vector2 corner, bool up = false)
    {
        const int pad = 6;
        List<string> lines = Wrap(Words.About(w, main.Data, Faction), WordWidth - pad * 2);
        float height = pad * 2 + 10 + lines.Count * Ui.Pitch;
        if (up) corner.Y -= height;
        if (corner.Y < 1) return 0;
        Explained.Add(w);
        corner = new Vector2(Mathf.Clamp(corner.X, 2, Size.X - WordWidth - 2), corner.Y).Round();
        Frame(_look + "_screen", new Rect2(corner, WordWidth, height));
        float x = corner.X + pad, y = corner.Y + pad - 1;
        Write(w.Name, x, y, Words.Lit);
        for (int i = 0; i < lines.Count; i++) Put(lines[i], x, y + 1 + (i + 1) * Ui.Pitch, Text);
        return height;
    }

    /// <summary>The words in a text, in boxes next to it that pile up from its lower edge.</summary>
    private void Explain(string text, Rect2 beside)
    {
        if (!Settings.WordHelp) return;
        float x = beside.Position.X - WordWidth - 2, y = _tipBelow ? beside.Position.Y : beside.End.Y;
        if (x < 2) x = beside.End.X + 2;
        foreach (Word w in Words.In(text).Take(3)) y += _tipBelow ? Explain(w, new Vector2(x, y)) + 1 : -Explain(w, new Vector2(x, y), true) - 1;
    }

    /// <summary>The mouse rests on the bar in the upper right corner, or on a word in the tutorial.</summary>
    private void Ask()
    {
        if (main.Hud?.Asked is { } asked) { Explain(asked.Word, asked.At); return; }
        foreach ((string word, Control[] parts) in main.Hud?.Purse ?? [])
            if (parts[0].IsVisibleInTree() && parts.Select(p => p.GetGlobalRect()).Aggregate((a, b) => a.Merge(b)) is var at && Hover(at.Grow(2))) Explain(Words.Find(word)!, new Vector2(at.Position.X - 60, at.End.Y + 8));
    }

    private void CommandCard()
    {
        List<Card> cards = main.Control.Cards();
        for (int i = 0; i < 9; i++)
        {
            Rect2 at = SlotRect(i);
            if (cards.Find(c => c.Slot == i) is not { } c) { Frame(_look + "_slot_empty", at); continue; }
            bool hot = Hover(at), down = hot && _down == i && c.Enabled;
            Frame(_look + (down ? "_slot_down" : hot && c.Enabled || c.Lit ? "_slot_on" : "_slot"), at);
            Texture2D picture = Picture(c.Icon);
            Vector2 where = (at.Position + (at.Size - picture.GetSize()) / 2).Round() + (down ? Vector2.One : Vector2.Zero);
            DrawTexture(picture, where, c.Enabled ? Colors.White : new Color(0.45f, 0.42f, 0.55f));
            if (c.Badge != "") DrawTexture(Picture("ui/badge_" + c.Badge), at.End - new Vector2(13, 14), c.Enabled ? Colors.White : new Color(0.45f, 0.42f, 0.5f));
            string key = c.Key == Key.Escape ? "Esc" : c.Key.ToString();
            Write(key, at.Position.X + 3, at.Position.Y + 1, c.Enabled ? Fair : Ui.Dim);
            if (hot) Point(new Tip(c.Text, c.Tip, key, c.Cost, c.Gas, c.Energy, !c.Enabled), new Vector2(Size.X - 3, Right.Position.Y - 16));
        }
    }

    private void Point(Tip tip, Vector2 bottomRight) => (_tip, _tipAt) = (tip, bottomRight);

    private void ShowTip(Tip t)
    {
        const int pad = 6;
        string title = Speech.In(t.Title) + (t.Key == "" ? "" : $"  [{t.Key}]");
        List<string> lines = t.Body == "" ? [] : Wrap(t.Body, 196);
        bool priced = t.Cost + t.Gas + t.Energy > 0;
        float width = Mathf.Max(priced ? 120 : 0, Mathf.Max(Wide(title), lines.Count == 0 ? 0 : lines.Max(Wide))) + pad * 2, height = pad * 2 + 9 + (priced ? 16 : 0) + (lines.Count > 0 ? lines.Count * Ui.Pitch + 3 : 0);
        Vector2 at = new Vector2(Mathf.Clamp(_tipAt.X - (_tipBelow ? 0 : width), 2, Size.X - width - 2), _tipAt.Y - (_tipBelow ? 0 : height)).Round();
        Frame(_look + "_screen", new Rect2(at, width, height));
        float x = at.X + pad, y = at.Y + pad - 1;
        Put(title, x, y, Fair);
        y += 11;
        if (priced)
        {
            Price("hud/res_penlight", t.Cost, Text); Price("hud/res_kirameki", t.Gas, Text);
            if (t.Energy > 0) { DrawTexture(Picture("ui/badge_energy"), new Vector2(x, y + 1)); Write($"{t.Energy}", x + 13, y + 3, EnergyColor); }
            x = at.X + pad;
            y += 16;
        }
        y += 2;
        string body = Speech.In(t.Body);
        if (_lit.Text != body) _lit = (body, Words.Marks(body));
        for (int i = 0, from = 0; i < lines.Count; from += lines[i++].Length, y += Ui.Pitch)
        {
            from = body.IndexOf(lines[i], from, StringComparison.Ordinal);
            WriteLit(lines[i], from, _lit.Marks, x, y, t.Warn && i == 0 ? Poor : Text);
        }
        Explain($"{Speech.In(t.Title)}\n{Speech.In(t.Body)}\n{(t.Cost > 0 ? "Penlight " : "")}{(t.Gas > 0 ? "Kirameki " : "")}{(t.Energy > 0 ? Speech.In("Energy") : "")}", new Rect2(at, width, height));

        void Price(string icon, int n, Color c)
        {
            if (n == 0) return;
            DrawTexture(Picture(icon), new Vector2(x, y));
            Write($"{n}", x + 16, y + 3, c);
            x += 22 + Wide($"{n}");
        }
    }

    // ---- What is selected ----

    private static string Points(Fix now, Fix full) => $"{Mathf.CeilToInt(now.Raw / 65536f)}/{full.Raw >> 16}";

    /// <summary>One thing: its picture with shield, health and energy below, its name, and what it is up to.</summary>
    private void One(Entity e, Rect2 room)
    {
        float width = Mathf.Min(room.Size.X, 330), x = Mathf.Round(room.Position.X + (room.Size.X - width) / 2), y = room.Position.Y;
        bool own = (e.Owner == main.Human || main.Demo) && !e.Def.IsPet;
        var portrait = new Rect2(x, y, 76, 76);
        Frame(_look + "_screen", portrait);
        DrawTexture(Picture(PictureOf(e.Def, "icon")), portrait.Position + new Vector2(2, 2), !e.Complete || e.Unpowered || e.Forming ? new Color(0.6f, 0.6f, 0.75f) : own && e.Phantom ? new Color(0.6f, 0.85f, 1.25f) : Colors.White);
        if (e.Owner >= 0 && Sim.Players.Length > 2) { DrawRect(new Rect2(portrait.Position + new Vector2(3, 3), 9, 9), Ui.Ink); DrawRect(new Rect2(portrait.Position + new Vector2(4, 4), 7, 7), Ui.Sides[main.SideOf(e.Owner)]); }
        if (Hover(portrait))
        {
            string health = $"Health: {Points(e.Hp, e.Def.MaxHp)}", shield = e.Def.MaxShield > Fix.Zero ? $"Shield: {Points(e.Shield, e.Def.MaxShield)}\n" : "", energy = e.Def.Energy && e.Complete && own ? $"\nEnergy: {e.Energy.Raw >> 16}/{Sim.StatsOf(e).MaxEnergy.Raw >> 16}" : "";
            Point(new Tip(e.Def.Name, e.IsResource ? $"{e.Amount} left" : shield + health + energy), new Vector2(portrait.End.X + 90, Middle.Position.Y - 2));
        }
        if (e.IsResource) Write($"{e.Amount}", x, y + 78, Text, 76, HorizontalAlignment.Center);
        else
        {
            float part = (float)e.Hp.Raw / e.Def.MaxHp.Raw, line = y + 78;
            bool charged = e.Def.Energy && e.Complete && own;
            if (e.Def.MaxShield > Fix.Zero)
            {
                // Three numbers do not fit below the picture, so the shield goes to its lower edge then.
                if (charged) { DrawRect(new Rect2(x + 3, y + 63, 70, 10), new Color(Ui.Ink, 0.7f)); Write(Points(e.Shield, e.Def.MaxShield), x, y + 64, ShieldColor, 76, HorizontalAlignment.Center); }
                else { Write(Points(e.Shield, e.Def.MaxShield), x, line, ShieldColor, 76, HorizontalAlignment.Center); line += 10; }
            }
            Write(Points(e.Hp, e.Def.MaxHp), x, line, HealthColor(part), 76, HorizontalAlignment.Center);
            if (charged) Write($"{e.Energy.Raw >> 16}/{Sim.StatsOf(e).MaxEnergy.Raw >> 16}", x, line + 10, EnergyColor, 76, HorizontalAlignment.Center);
        }

        x += 82; width -= 82;
        Write(e.Def.Name, x, y, Text, width, HorizontalAlignment.Center);
        y += 14;
        if (own && !e.Unpowered && Work(e) is { } work) { Production(e, work, x, y, width); return; }
        foreach (string line in Status(e, own).SelectMany(l => Wrap(l, width)).Take(5)) { Put(line, x, y, Ui.Dim, width, HorizontalAlignment.Center); y += Ui.Pitch == 10 ? 10 : 11; }
        if (own && Sim.Seats(e) > 0 && e.Complete) Passengers(e, x, room.End.Y - 30, width);
        else if (e.Owner >= 0) Boxes(e, x, room.End.Y - 30, width);
    }

    private readonly record struct Job(string Verb, string Icon, string Badge, string Name, float Part);

    private static float Part(int done, int all) => all == 0 ? 1 : (float)done / all;

    /// <summary>What it is busy making or becoming.</summary>
    private Job? Work(Entity e)
    {
        EntityDef[] defs = main.Data.Entities;
        if (!e.Complete) return new Job(main.Data.Factions[e.Def.Faction].WarpsIn ? "Arriving" : "Under construction", PictureOf(e.Def, "small"), "", "", Part(e.Progress, e.Def.BuildTicks));
        if (e.Forming) return new Job("Merging", PictureOf(e.Def, "small"), "", "", Part(e.Def.BuildTicks - e.Shift, e.Def.BuildTicks));
        if (e.MorphTo != 0) return new Job(e.IsUnit ? "Evolving" : "Upgrading", PictureOf(defs[e.MorphTo], "small"), "", defs[e.MorphTo].Name, Part(e.MorphProgress, defs[e.MorphTo].BuildTicks));
        if (e.Research != 0)
        {
            UpgradeDef u = main.Data.Upgrades[e.Research - 1];
            (string icon, string badge) = main.Control.IconOf(u);
            return new Job("Researching", icon, badge, u.Name, Part(e.ResearchProgress, u.TicksAt(Sim.Players[e.Owner].Levels[u.Index])));
        }
        if (e.TrainQueue.Count == 0) return null;
        EntityDef d = defs[e.TrainQueue[0]];
        return e.Def.Larvae ? new Job("Hatching", PictureOf(d, "small"), "", d.Name, Part(e.Eggs[0], d.BuildTicks)) : new Job(d.IsMissile ? "Arming" : d.IsShot ? "Baking" : d.IsLaunched ? "Raising" : "Training", PictureOf(d, "small"), "", d.Name, Part(e.TrainProgress, d.BuildTicks));
    }

    private void Production(Entity e, Job job, float x, float y, float width)
    {
        bool queue = e.TrainQueue.Count > 0 && e.Complete && e.MorphTo == 0 && e.Research == 0;
        float bar = Mathf.Min(width - Slot - 6, 130), left = Mathf.Round(x + (width - bar - Slot - 6) / 2);
        Box(left, y + 2, job.Icon, job.Badge);
        Write(job.Verb, left + Slot + 6, y + 2, Ui.Dim);
        if (job.Name != "") Write(job.Name, left + Slot + 6, y + 12, Text);
        Bar(new Rect2(left + Slot + 7, y + 27, bar - 2, 5), job.Part, Good);
        if (!queue) return;
        // The rest of the queue, or the other eggs
        y += Slot + 8;
        int room = Mathf.Min((int)(width / (Slot + 2)), e.Def.Larvae ? 6 : GameSim.MaxQueue - 1), count = e.TrainQueue.Count - 1;
        left = Mathf.Round(x + (width - room * (Slot + 2) + 2) / 2);
        for (int i = 0; i < room; i++)
        {
            var at = new Rect2(left + i * (Slot + 2), y, Slot, Slot);
            if (i >= count) { Frame(_look + "_slot_empty", at); if (!e.Def.Larvae) Write($"{i + 2}", at.Position.X, at.Position.Y + 13, new Color(Ui.Dim, 0.4f), Slot, HorizontalAlignment.Center); continue; }
            EntityDef d = main.Data.Entities[e.TrainQueue[i + 1]];
            Box(at.Position.X, y, PictureOf(d, "small"));
            if (e.Def.Larvae) Bar(new Rect2(at.Position + new Vector2(4, Slot - 5), Slot - 8, 2), Part(e.Eggs[i + 1], d.BuildTicks), Good);
        }
        if (count > room) Write($"+{count - room}", left + room * (Slot + 2), y + 13, Ui.Dim);
    }

    private void Box(float x, float y, string icon, string badge = "")
    {
        var at = new Rect2(x, y, Slot, Slot);
        Frame(_look + "_slot", at);
        Texture2D t = Picture(icon);
        DrawTexture(t, (at.Position + (at.Size - t.GetSize()) / 2).Round());
        if (badge != "") DrawTexture(Picture("ui/badge_" + badge), at.End - new Vector2(13, 14));
    }

    /// <summary>Armor and weapons as little boxes with the level of their upgrade. Point at one for the numbers.</summary>
    private void Boxes(Entity e, float x, float y, float width)
    {
        Player p = Sim.Players[e.Owner];
        Stats now = Sim.StatsOf(e);
        long armor = e.Def.Armor.Raw >> 16, more = (now.Armor.Raw >> 16) - armor;
        var boxes = new List<(string Icon, string Note, Tip Tip)>
        {
            ("hud/hold", $"{(e.Def.ArmorUpgrade < 0 ? "" : p.Levels[e.Def.ArmorUpgrade])}", new Tip(e.Def.ArmorUpgrade < 0 ? "Armor" : main.Data.Upgrades[e.Def.ArmorUpgrade].Name,
                $"Armor: {armor}{Plus(more)}\nSize: {e.Def.Size}{(e.Def.Flying ? ", air unit" : "")}{Nature(e.Def)}")),
        };
        if (e.Def.MaxShield > Fix.Zero && Array.Find(main.Data.Upgrades, u => u.Shields) is { } halo)
            boxes.Add(("hud/halo", $"{now.ShieldLevel}", new Tip(halo.Name, $"Shield: {e.Def.MaxShield.Raw >> 16}\nTakes {now.ShieldLevel} less damage per hit\nAbsorbs damage before health does,\nand recharges by itself")));
        if (e.Def.Launches >= 0 && main.Data.Entities[e.Def.Launches] is { Weapon: { } theirs } craft)
            Weapon(theirs, craft.IsShot ? "Fresh Buns run to the target\nand hit ground units" : theirs == craft.AirWeapon ? "Its Pups hit ground and air units" : "Its Pups hit ground units", "");
        else if (e.Def.Weapon != null && e.Def.Weapon == e.Def.AirWeapon) Weapon(e.Def.Weapon, "Hits ground and air units", "");
        else
        {
            Weapon(e.Def.Weapon, "Hits ground units", e.Def.AirWeapon == null ? "" : "G");
            Weapon(e.Def.AirWeapon, "Hits air units", e.Def.Weapon == null ? "" : "A");
        }
        float left = Mathf.Round(x + (width - boxes.Count * 36 + 6) / 2);
        for (int i = 0; i < boxes.Count; i++)
        {
            var at = new Rect2(left + i * 36, y, 30, 30);
            Frame(_look + (Hover(at) ? "_slot_on" : "_slot"), at);
            DrawTexture(Picture(boxes[i].Icon), at.Position + new Vector2(2, 2));
            if (boxes[i].Note != "") Write(boxes[i].Note, at.Position.X, at.End.Y - 10, Fair, 27, HorizontalAlignment.Right);
            if (Hover(at)) Point(boxes[i].Tip, new Vector2(at.End.X + 90, Middle.Position.Y - 2));
        }

        void Weapon(WeaponDef? w, string hits, string mark)
        {
            if (w == null) return;
            int level = w.Upgrade < 0 ? 0 : p.Levels[w.Upgrade];
            long extra = (w.PerLevel * Fix.FromInt(level)).Raw >> 16;
            string s = $"Damage: {w.Damage.Raw / 65536}{Plus(extra)}{(w.Hits > 1 ? $" x{w.Hits}" : "")}\n{hits}\n{Against(w.Type)}";
            s += e.Def.Launches >= 0 ? $"Range: {Sim.RangeOf(e, e.Def.Weapon!).Raw / 65536f:0.#}" : w.Range > Fix.One ? $"Range: {Sim.RangeOf(e, w).Raw / 65536f:0.#}{(w.MinRange > Fix.Zero ? $", minimum {w.MinRange.Raw / 65536f:0.#}" : "")}" : "Melee";
            if (w.Splash.Length > 0) s += w.FriendlyFire ? "\nSplash, hurts friendly units too" : "\nSplash";
            if (w.Bounces > 0) s += $"\nBounces {w.Bounces} times";
            if (e.Def.AttacksBurrowed) s += "\nAttacks only while burrowed";
            boxes.Add(("hud/attack", mark + (w.Upgrade < 0 ? "" : $"{level}"), new Tip(w.Upgrade < 0 ? "Weapon" : main.Data.Upgrades[w.Upgrade].Name, s)));
        }
    }

    /// <summary>What Repair and Impound, or healing and Toxic Beam, work on.</summary>
    private static string Nature(EntityDef d) => d.Kind == EntityKind.Building ? "" : d.Tags.HasFlag(Tags.Organic) ? d.Tags.HasFlag(Tags.Mechanical) ? "\nMascot and machine" : "\nMascot" : "\nMachine";

    /// <summary>Some hits do less to targets of the wrong size.</summary>
    private static string Against(DamageType type) => type switch
    {
        DamageType.Explosive => "Best against large units:\n50% damage to small, 75% to medium\n",
        DamageType.Concussive => "Best against small units:\n50% damage to medium, 25% to large\n",
        _ => "",
    };

    private static string Plus(long n) => n > 0 ? $" +{n}" : "";

    private void Passengers(Entity e, float x, float y, float width)
    {
        Entity[] inside = [.. Sim.Entities.Where(u => u.Alive && u.Container == e.Id).Take((int)(width / 32))];
        int boxes = Mathf.Min(Sim.Seats(e), (int)(width / 32));
        float left = Mathf.Round(x + (width - boxes * 32 + 2) / 2);
        for (int i = 0; i < boxes; i++)
        {
            var at = new Rect2(left + i * 32, y, 30, 30);
            Frame(_look + (i < inside.Length ? "_slot" : "_slot_empty"), at);
            if (i < inside.Length) DrawTexture(Picture(PictureOf(inside[i].Def, "small")), at.Position + Vector2.One);
        }
    }

    private static string Half(int halves) => halves % 2 == 0 ? $"{halves / 2}" : $"{halves / 2}.5";

    /// <summary>The few lines of text under the name.</summary>
    private IEnumerable<string> Status(Entity e, bool own)
    {
        if (e.Def.IsGeyser) { yield return $"Build {Words.A(main.Data.Entities[Sim.FactionOf(main.Human).Refinery].Name)} on it to harvest Kirameki"; yield break; }
        if (e.IsResource) { yield return "Select workers and right click it to harvest"; yield break; }
        if (e.Def.IsPet && e.Mother != 0)
        {
            // Somebody who helps a giant
            if (Sim.Get(e.Mother) is not { } boss || Sim.KindOf(boss) is not (>= 0 and var whose)) yield break;
            PetDef leader = main.Data.Pets.Kinds[whose];
            yield return $"Fights for {leader.Name}, {e.Life / GameSim.TicksPerSecond + 1} s left";
            if (Array.Find(leader.Skills, s => s.Unit == e.Def.Index && (s.Kind is SkillKind.Ring) == (e.Holds == 0 && Array.Exists(leader.Skills, o => o.Unit == e.Def.Index && o.Kind == SkillKind.Ring))) is { } trick) yield return $"{trick.Name}: {trick.Counter}";
            yield break;
        }
        if (Sim.KindOf(e) is >= 0 and var kind && main.Data.Pets.Kinds[kind] is var pet)
        {
            if (Sim.Performs(e) is { } skill)
            {
                yield return $"{skill.Name}: {skill.Tip}";
                yield return skill.Counter;
                yield break;
            }
            yield return e.Stun > 0 ? $"Stunned for {e.Stun / GameSim.TicksPerSecond + 1} s: strike now" : e.Bare > 0 ? $"No bubble for {e.Bare / GameSim.TicksPerSecond + 1} s: takes more damage" : e.Anger > 0 ? "Awake: fights the side that attacked it" : "Asleep: fights only when attacked";
            yield return $"{pet.Gift}: {pet.Tip}";
            yield return $"Beat it for its box. {main.Data.Pets.MostBlow.Raw >> 16} damage per hit at most";
            yield break;
        }
        if (!own && Sim.Players.Length > 2) yield return $"{main.NameOf(e.Owner)}, {(Sim.Allied(main.Human, e.Owner) ? "your ally" : "enemy")}";
        if (Effects(e, own) is { Length: > 0 } effects) yield return effects;
        if (e.Unpowered && e.Complete) { string why = main.Control.Idle(e.Def); int cut = why.IndexOf(':'); yield return why[..cut]; if (own) yield return char.ToUpper(why[cut + 2]) + why[(cut + 3)..]; }
        if (own && e.Complete && e.Def.ProvidesHalves > 0)
        {
            Player p = Sim.Players[e.Owner];
            yield return $"Supply provided: {e.Def.ProvidesHalves / 2}";
            yield return $"Total: {Half(p.SupplyUsed)}/{Half(p.SupplyCap)}, max {Sim.MaxSupplyHalves / 2}";
        }
        if (own && e.Def.Larvae && e.Complete) yield return $"Hatchlings: {e.Larvae}/{GameSim.MaxLarvae}";
        if (e.Def.IsRefinery && e.Complete)
        {
            yield return e.Amount == 0 ? "Depleted: workers bring back only 2 per trip" : $"Kirameki: {e.Amount}";
            if (own) yield return $"Workers: {Sim.Entities.Count(w => w.Alive && w.Order.Type == OrderType.Gather && w.Order.Target == e.Id)}/{GameSim.RefineryWorkers}";
        }
        if (own && e.Aloft) yield return e.Order.Type == OrderType.Land ? "Landing" : "In the air: cannot work until it lands";
        if (own && e.Def.IsTunnel && e.Complete)
            yield return Sim.CanDig(e) ? "No exit yet: dig one anywhere on Gloom" : Sim.Get(e.Exit) is { Complete: true } ? "Right click it with ground units to send them to the other end" : "The exit is still being dug";
        if (own && e.Loaded) yield return "Final Verdict armed";
        if (own && e.Mines > 0) yield return $"Mines: {e.Mines}";
        if (own && !e.Phantom && e.Def.Launches >= 0) yield return $"{(main.Data.Entities[e.Def.Launches].IsShot ? "Fresh Buns" : "Pups")}: {Sim.Stock(e)}/{Sim.StatsOf(e).Hangar}";
        if (own && e.Def.GivesPower && e.Complete) yield return "Gives power to buildings nearby";
        if (own && e.Def.IsBattery && e.Complete) yield return "Right click it with units to refill their shields";
        if (e.Def.Veils) yield return "Friendly units around it are hidden";
        if (e.Def.Detector) yield return e.Blind ? "Lookout: blinded" : "Lookout: reveals hidden units";
        if (e.IsUnit && e.Def.Heal > Fix.Zero) yield return "Heals hurt mascots by winding them up";
    }

    /// <summary>What it is going through right now.</summary>
    private string Effects(Entity e, bool own)
    {
        var list = new List<string>();
        void Add(bool on, string text) { if (on) list.Add(text); }
        string For(int ticks) => $" {ticks / GameSim.TicksPerSecond + 1} s";
        Add(Sim.Burns(e), own ? "On fire: repair it before it burns down" : "On fire"); Add(e.Burrowed, "Burrowed"); Add(e.Cloaked, "Cloaked"); Add(e.Blind && !e.Def.Detector, "Blinded");
        Add(e.Def.AlwaysCloaked, "Always hidden"); Add(e.Veiled && !e.Cloaked && !e.Def.AlwaysCloaked && own, "Hidden by a Timekeeper");
        if (e.Held != 0) Add(true, (e.Stasis > 0 ? "In a bubble: break it" : "Held by an arm: destroy it") + For(Sim.Get(e.Held)?.Life ?? 0));
        else { Add(e.Stasis > 0, "Frozen in time" + For(e.Stasis)); Add(e.Stun > 0, "Stunned" + For(e.Stun)); }
        Add(e.Shoved > 0, e.Afraid ? "Fleeing" : "Pushed back"); Add(e.IsUnit && Sim.Omens.Count > 0 && Sim.Inked(e) != null, "In Ink Fog: short range");
        foreach (Omen o in Sim.Omens) if (o.Target == e.Id && o.Warn > 0) Add(true, $"Deadline: loses {Sim.SkillOf(o).Percent}% health in" + For(o.Warn));
        Add(own && e.IsUnit && e.Container == 0 && Sim.Webbed(e), "Bad Roll: cannot attack");
        Add(e.Stim > 0, "Energy Drink" + For(e.Stim)); Add(e.Lockdown > 0, "Impounded" + For(e.Lockdown)); Add(e.Ensnare > 0, "Sticky" + For(e.Ensnare));
        Add(e.Plague > 0, "Cursed" + For(e.Plague)); Add(e.Irradiate > 0, "Toxic" + For(e.Irradiate)); Add(e.Acid > 0, $"Shocked x{e.Acid}: less armor, slower attacks");
        Add(e.Matrix > Fix.Zero, $"Barrier {e.Matrix.Raw >> 16}"); Add((e.Parasites & 1 << main.Human) != 0, "Bookmarked"); Add(e.Life > 0 && (!e.Phantom || own), (e.Phantom ? "Copy, expires in" : "Expires in") + For(e.Life));
        return string.Join("  ", list);
    }

    /// <summary>Twelve to a page. Click one to pick it, with Shift to drop it from the group.</summary>
    private void Many(Rect2 room)
    {
        int pages = (_selected.Count + Page - 1) / Page;
        _page = Mathf.Clamp(_page, 0, pages - 1);
        const int step = Slot + 2, high = Slot + 8;
        float x = Mathf.Round(room.Position.X + (room.Size.X - step * 6 + 2) / 2), y = room.Position.Y + 6;
        for (int i = 0; pages > 1 && i < Mathf.Min(pages, 9); i++)
        {
            int page = i;
            var tab = new Rect2(x + i * 20, room.Position.Y - 3, 18, 12);
            Frame(_look + (i == _page || Hover(tab) ? "_slot_on" : "_slot"), tab);
            Write($"{i + 1}", tab.Position.X, tab.Position.Y + 1, i == _page ? Fair : Ui.Dim, 18, HorizontalAlignment.Center);
            _buttons.Add((tab, () => _page = page));
        }
        if (pages > 1) { Write($"{_selected.Count} units", x, room.Position.Y - 1, Ui.Dim, step * 6 - 2, HorizontalAlignment.Right); y += 6; }
        for (int i = 0; i < Page && _page * Page + i < _selected.Count; i++)
        {
            Entity e = _selected[_page * Page + i];
            var at = new Rect2(x + i % 6 * step, y + i / 6 * high, Slot, Slot);
            bool hot = Hover(at);
            Frame(_look + (hot ? "_slot_on" : "_slot"), at);
            DrawTexture(Picture(PictureOf(e.Def, "small")), at.Position + new Vector2(3, 3));
            float part = (float)e.Hp.Raw / e.Def.MaxHp.Raw;
            bool shield = e.Def.MaxShield > Fix.Zero;
            Bar(new Rect2(at.Position + new Vector2(2, Slot + 2), Slot - 4, 2), part, HealthColor(part));
            if (shield) Bar(new Rect2(at.Position + new Vector2(2, Slot - 1), Slot - 4, 2), (float)e.Shield.Raw / e.Def.MaxShield.Raw, ShieldColor);
            if (e.Def.Energy) Bar(new Rect2(at.Position + new Vector2(4, Slot - 5), Slot - 8, 1), (float)e.Energy.Raw / Sim.StatsOf(e).MaxEnergy.Raw, EnergyColor);
            if (hot) Point(new Tip(e.Def.Name, (shield ? $"Shield {Points(e.Shield, e.Def.MaxShield)}\nHealth " : "") + Points(e.Hp, e.Def.MaxHp)), new Vector2(at.End.X + 30, Middle.Position.Y - 2));
            _buttons.Add((at, () => Choose(e.Id)));
        }
    }

    private void Choose(int id)
    {
        if (Input.IsKeyPressed(Key.Shift)) { main.Control.Selection.Remove(id); return; }
        main.Control.Selection.Clear();
        main.Control.Selection.Add(id);
    }
}
