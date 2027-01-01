using System.Collections.Generic;
using System.Linq;
using Game.Sim;
using Godot;
using GameSim = Game.Sim.Sim;

namespace HoloRts;

/// <summary>The pets of the talents, the boxes they leave, and what their gifts look like on the map.</summary>
public partial class WorldView
{
    /// <summary>Rows of the sheet of a pet: 4 resting, 6 moving, 5 striking. The blow lands with the third of those.</summary>
    private const int PetWalk = 4, PetStrike = 10, PetRows = 15;
    private static readonly Color PetGold = new(1, 0.8f, 0.32f);
    /// <summary>How high the picture of a resting pet reaches above its feet, in cells, by unit. The sheet has room for much wilder things.</summary>
    private readonly Dictionary<int, float> _petHeight = [];
    private Batch[] _boxes = [];
    private readonly Vector3I[] _boxSize = new Vector3I[2];

    private static Godot.Collections.Dictionary PetSheet(string id) => Json.ParseString(FileAccess.GetFileAsString($"res://art/pets/{id}.json")).AsGodotDictionary();

    private Batch PetBatch(string id, int columns, int rows, int capacity, out Texture2D sprite)
    {
        ShaderMaterial m = Shaded("unit");
        m.SetShaderParameter("sprite", sprite = GD.Load<Texture2D>($"res://art/pets/{id}.png"));
        m.SetShaderParameter("sheet", new Vector2(columns, rows));
        m.SetShaderParameter("sides", Ui.SideRims);
        return new Batch(this, m, capacity, later: true);
    }

    private void LoadPet(EntityDef d)
    {
        LoadPet(d, d.Index, Console.PetArt(d));
        if (d.Id == "pet_bloop") LoadPet(d, Bare, "bloop_bare");
    }

    private void LoadPet(EntityDef d, int key, string id)
    {
        Godot.Collections.Dictionary a = PetSheet(id);
        (int w, int h, int below) = ((int)a["w"], (int)a["h"], (int)a["below"]);
        _unitBatches[key] = PetBatch(id, 8, PetRows, 64, out Texture2D sprite);
        ShaderMaterial hidden = Shaded("hidden_unit");
        hidden.SetShaderParameter("sprite", sprite);
        hidden.SetShaderParameter("sheet", new Vector2(8, PetRows));
        _hiddenBatches[key] = new Batch(this, hidden, 64, 1);
        Rect2I used = sprite.GetImage().GetRegion(new Rect2I(0, 0, w * 8, h)).GetUsedRect();
        _petHeight[key] = (h - below - used.Position.Y) / ArtPixels * Tall;
        float reach = d.Radius.Raw / 65536f * ArtPixels;
        // Those that shoot say where from; for the others somewhere at the front will do
        Vector2[] mouth = a.ContainsKey("muzzle") ? [.. a["muzzle"].AsGodotArray<float[]>().Select(v => new Vector2(v[0], v[1]))]
            : [.. Enumerable.Range(0, 8).Select(k => new Vector2(Mathf.Cos(k * Mathf.Pi / 4) * reach, reach * 0.8f - Mathf.Sin(k * Mathf.Pi / 4) * reach * 0.6f))];
        _art[key] = new UnitArt { W = w, H = h, Below = below, Variants = 1, Muzzle = mouth };
    }

    private void LoadBoxes()
    {
        _boxes = [PetBatch("box", 1, 4, 64, out _), PetBatch("box_big", 1, 4, 64, out _)];
        foreach ((string id, int i) in new[] { ("box", 0), ("box_big", 1) }) { Godot.Collections.Dictionary a = PetSheet(id); _boxSize[i] = new Vector3I((int)a["w"], (int)a["h"], (int)a["below"]); }
    }

    private bool Sees(FixVec2 at) => main.Demo || Sim.Players[main.Human].Vision[Sim.CellOf(at)] == 2;

    /// <summary>Half as big as its picture: that has room for wings and arms.</summary>
    private float PetClick(Entity e) => e.Def.Radius.Raw / 65536f * 2.1f;

    private int PetFrame(Entity e, bool moving)
    {
        int i = e.Slot;
        if (e.Windup > 0) return PetStrike + (1 - (e.Windup - main.Alpha) / (e.Def.Weapon!.Windup + 1f) < 0.4f ? 0 : 1);
        return _struck[i] switch
        {
            < 0.09f => PetStrike + 2, < 0.21f => PetStrike + 3, < 0.34f => PetStrike + 4,
            _ => moving ? PetWalk + (int)_stride[i] % 6 : (int)(_clock / 0.26f + i * 0.7f) % 4,
        };
    }

    private void DrawPet(Entity e, bool selected, float dt)
    {
        if (e.Mother != 0) { DrawHelper(e, selected, dt); return; }
        int i = e.Slot, sheet = e.Bare > 0 ? Bare : e.Def.Index;
        float radius = e.Def.Radius.Raw / 65536f;
        bool wants = Settle(e, dt), moving = Walks(e, wants, dt), giant = radius > 0.8f, fly = e.Def.Flying;
        SkillDef? skill = Sim.Performs(e);
        _keep[i] -= dt;
        _struck[i] += dt;
        _hit[i] = Mathf.Max(0, _hit[i] - dt * 6);
        if (skill != null && skill.Kind != SkillKind.Egg) Turn(i, skill.Kind == SkillKind.Fetch && e.SkillTime >= skill.Warn + skill.Lasts ? e.From - e.Pos : e.Aim, 23);
        else if (wants && e.Windup == 0) Follow(i, Flat(e.Step), false, dt);
        else if (Sim.Get(e.Target) is { } foe && foe != e) Turn(i, foe.Pos - e.Pos, 26);
        Raise(e, dt);
        Vector3 ground = Ground(e, main.Alpha);
        _altitude[i] = fly ? Mathf.Lerp(_altitude[i], AirFloor(ground), 1 - Mathf.Exp(-dt * 7)) : ground.Y;

        Vector3 p = Stand(e, main.Alpha), flat = ground + Vector3.Up * (Sim.Map.Ramp[Sim.CellOf(e.Pos)] ? 0.25f : 0.05f);
        if (skill != null && !DrawBusy(e, skill, p, _petHeight[sheet], selected)) return;
        void Flat_(float wide, Color c, float ring = 0, float lift = 0)
        {
            if (giant) Spread(ground, wide, c, ring, 0.07f + lift);
            else _markers.Add(flat + Vector3.Up * lift, new Vector3(wide, 0, 0), new Vector3(0, 0, -wide), c, ring);
        }
        Flat_(radius * 2.9f, new Color(0.03f, 0.06f, 0.1f, 0.42f));
        Flat_(radius * 3.1f, PetGold with { A = 0.55f + 0.2f * Mathf.Sin(_clock * 2 + i) }, 1, 0.01f);
        if (selected) Flat_(radius * 3.6f, new Color(0.4f, 1, 0.5f), 1, 0.02f);
        if (main.Control.MarkOn(e) is { } blink) Blink(flat, radius * 4f, radius * 4f, blink);

        int row = skill != null && Acts(e, skill) is >= 0 and var acts ? acts : PetFrame(e, moving || fly);
        PetPicture(sheet, p, skill?.Kind == SkillKind.Call && e.Stasis > 0 ? new Color(0.7f, 0.6f, 1.05f) : Tint(e), _direction[i], row, _hit[i] * 0.35f, !fly, 1, fly);
        float high = _petHeight[sheet];
        if (e.Def.Id == "pet_takodachi" && row >= PetStrike)
        {
            // Its halo gives off a soft white light
            Vector3 halo = p + Vector3.Up * (high - 0.35f) + ToCamera * 15;
            for (int k = 0; k < 2; k++) _shots.Add(halo, new Vector3(3.4f - k * 1.3f, 0, 0), new Vector3(0, (2.2f - k * 0.8f) * Tall, 0), new Color(1.3f, 1.27f, 1.2f, 0.2f));
        }
        if (e.Stun > 0) Dazed(p + Vector3.Up * (high + 0.1f), radius * 1.1f);
        DrawConditions(e, p + Vector3.Up * (high * 0.45f), radius * 2.6f);
        if (selected || e.Hp < e.Def.MaxHp) Bar(p + Vector3.Up * (high + 0.35f), radius * 2.8f, Ratio(e), HpColor(Ratio(e)));
        // Fast asleep until somebody wakes it
        if (e.Anger == 0 && e.Order.Type == OrderType.None)
            for (int k = 0; k < 2; k++)
            {
                float t = (_clock * 0.4f + k * 0.5f + i * 0.13f) % 1;
                Show("sleep", p + new Vector3(radius * (0.5f + 0.5f * t), high * 0.85f + t * 1.2f, 0) + ToCamera * 15, (giant ? 0.9f : 0.6f) + 0.3f * t, k, Colors.White with { A = Mathf.Min(1, 2 * (1 - t)) });
            }
    }

    private void PetPicture(int sheet, Vector3 p, Color tint, int direction, int row, float flash, bool silhouette, float scale = 1, bool fly = false)
    {
        UnitArt art = _art[sheet];
        float w = art.W / ArtPixels * scale, h = art.H / ArtPixels * Tall * scale, below = art.Below / ArtPixels * Tall * scale;
        Vector3 at = Snap(p) + ToCamera * (fly ? 14 : below / ToCamera.Y + 0.1f) + Vector3.Up * (h / 2 - below);
        _unitBatches[sheet].Add(at, new Vector3(w, 0, 0), new Vector3(0, h, 0), tint, direction, flash, row);
        if (silhouette) _hiddenBatches[sheet].Add(at, new Vector3(w, 0, 0), new Vector3(0, h, 0), PetGold, direction, 0, row);
    }

    /// <summary>Everybody is told where the pets are, so those in the dark are drawn as well, only faintly. The boxes and the place where a giant is about to come are for everybody too.</summary>
    private void DrawCamps()
    {
        foreach (Camp c in Sim.Camps)
            if (!Sees(c.At) && InView(Flat(c.At)) && Sim.Get(c.Pet) is { } pet && !Visible_(pet))
                PetPicture(pet.Def.Index, At(c.At), new Color(0.45f, 0.5f, 0.75f, 0.5f), 1, 0, 0, false);

        foreach (GiftBox b in Sim.Boxes)
        {
            if (!InView(Flat(b.At))) continue;
            bool giant = main.Data.Pets.Kinds[b.Kind].Giant, seen = Sees(b.At);
            Vector3 p = At(b.At);
            Vector3I size = _boxSize[giant ? 1 : 0];
            float w = size.X / ArtPixels, h = size.Y / ArtPixels * Tall, below = size.Z / ArtPixels * Tall, shine = 0.5f + 0.5f * Mathf.Sin(_clock * 4 + b.Id), beat = _clock * 7 % 11;
            // Towards the end it blinks
            if (b.Left < 10 * GameSim.TicksPerSecond && _clock * 4 % 1 < 0.3f) continue;
            Spread(p, giant ? 4.4f : 2.4f, PetGold with { A = seen ? 0.22f + 0.16f * shine : 0.12f });
            Spread(p, (giant ? GameSim.GiantBoxReach : GameSim.BoxReach).Raw / 65536f * 2.2f + 0.8f, PetGold with { A = seen ? 0.9f : 0.4f }, 1);
            Vector3 at = Snap(p) + ToCamera * (below / ToCamera.Y + 0.1f) + Vector3.Up * (h / 2 - below);
            _boxes[giant ? 1 : 0].Add(at, new Vector3(w, 0, 0), new Vector3(0, h, 0), seen ? Colors.White : new Color(0.5f, 0.55f, 0.8f, 0.6f), 0, 0, beat switch { < 7 => 0, < 8 => 1, < 9 => 2, < 10 => 1, _ => 3 });
            if (!seen) continue;
            for (int k = 0; k < (giant ? 4 : 2); k++)
            {
                float t = (_clock * 0.5f + k * 0.27f + b.Id * 0.1f) % 1, a = k * 2.4f + b.Id;
                Show("star", p + new Vector3(Mathf.Cos(a) * w * 0.55f, 0.3f + t * h * 0.9f, 0) + ToCamera * 14, 0.45f, 0, new Color(1.5f, 1.2f, 0.6f, Mathf.Min(1, 3 * (1 - t))));
            }
            Vector3 top = p + Vector3.Up * (h - below + 0.3f);
            if (giant && b.Opening > 0)
            {
                bool ours = !main.Demo && (b.Opener & 1 << main.Human) != 0;
                Bar(top + Vector3.Up * 0.42f, 3.2f, (float)b.Opening / main.Data.Pets.BoxOpens, ours ? new Color(0.45f, 1, 0.5f) : new Color(1, 0.4f, 0.3f));
            }
            Bar(top, giant ? 3.2f : 1.8f, (float)b.Left / main.Data.Pets.BoxLasts, PetGold);
        }

        if (Sim.Coming >= 0 && InView(Flat(Sim.ComingAt)))
        {
            Vector3 p = At(Sim.ComingAt);
            float left = (Sim.ComingIn - main.Alpha) / main.Data.Pets.Notice, turn = 1 - (_clock * 0.7f) % 1;
            Spread(p, 6.5f, PetGold with { A = 0.18f + 0.08f * Mathf.Sin(_clock * 3) });
            Spread(p, 6.5f, PetGold, 1);
            Spread(p, 6.5f * turn, PetGold with { A = 0.7f * (1 - turn) + 0.2f }, 1);
            PetPicture(main.Data.Pets.Kinds[Sim.Coming].Unit, p, new Color(1, 0.85f, 0.5f, 0.15f + 0.45f * (1 - left)), 1, 0, 0, false);
            Bar(p + Vector3.Up * 1.2f + ToCamera * 16, 4, 1 - left, PetGold);
        }
    }

    /// <summary>How much an arm of the Ancient One that somebody has called shows of itself: its gate opens and it grows out of it, and at the end both are gone again.</summary>
    private float Risen(Entity e) => e.Def.LifeTicks == 0 || e.Def.SpeedPerTick > Fix.Zero ? 1
        : Mathf.Clamp(Mathf.Min((e.Def.LifeTicks - e.Life + main.Alpha) / 9f, (e.Life - main.Alpha) / 12f), 0.06f, 1);

    // ---- News of the simulation ----

    private void Burst(string pic, Vector3 at, int n, float size, float far, float life, Color c, float spin = 1, float delay = 0) { for (int k = 0; k < n; k++) Fling(pic, at, k * Mathf.Tau / n + 0.4f, size, far * (0.7f + k % 3 * 0.2f), life + k % 2 * 0.1f, delay, c, spin, k); }
    private void Cloud(Vector3 at, float size, float life, Color c, float delay = 0) => _puffs.Add(new Puff { At = at, Age = -delay, Life = life, Size = size, Color = c });
    private void Stay(string pic, Vector3 at, float size, float life, int frame, Color c, float angle = 0, float rise = 0, float delay = 0) => _live.Add(new Shot { From = at, To = at + Vector3.Up * rise, Age = -delay, Life = life, Size = size, Color = c, Pic = pic, Frame = frame, Angle = rise != 0 ? angle - Mathf.Pi / 2 : angle });

    private void PetEvent(SimEvent e, bool seen, Entity? who)
    {
        if (e.Type is SimEventType.SkillNear or SimEventType.SkillHit or SimEventType.SkillOver) { SkillEvent(e, seen); return; }
        bool giant = e.Type is not (SimEventType.Revived or SimEventType.Finished) && main.Data.Pets.Kinds[e.What].Giant;
        Vector3 at = At(e.To) + Vector3.Up * 0.3f;
        switch (e.Type)
        {
            case SimEventType.Revived:
                // Up in flames where it fell, out of the ashes at home
                foreach ((FixVec2 place, float late) in new[] { (e.From, 0f), (e.To, 0.12f) })
                {
                    if (!Sees(place) || !InView(Flat(place))) continue;
                    Vector3 fire = At(place) + Vector3.Up * 0.3f;
                    Cloud(fire, 2.2f, 0.45f, new Color(1.2f, 0.5f, 0.2f, 0.9f), late);
                    for (int k = 0; k < 5; k++) Stay("fire", fire + new Vector3((k - 2) * 0.32f, 0, 0), 1 - Mathf.Abs(k - 2) * 0.15f, 0.5f, Loop, Colors.White, 0, 1.6f - Mathf.Abs(k - 2) * 0.3f, late + k % 2 * 0.06f);
                }
                if (who != null) Meet(who);   // it did not walk there
                break;
            case SimEventType.Finished when seen:
                Vector3 heart = at + Vector3.Up * 0.5f;
                Stay("cut", heart, 2.2f, 0.2f, Once, new Color(1.2f, 0.75f, 1.8f), 0.8f);
                Cloud(heart, 1.8f, 0.35f, new Color(0.35f, 0.15f, 0.6f, 0.85f));
                break;
            case SimEventType.PetCame when seen:
            case SimEventType.PetLeft when seen:
                Cloud(at, giant ? 5 : 2.6f, 0.6f, new Color(1, 0.95f, 0.8f, 0.9f));
                Burst("star", at, giant ? 10 : 6, giant ? 0.9f : 0.6f, giant ? 3 : 1.6f, 0.55f, new Color(1.5f, 1.25f, 0.6f));
                break;
            case SimEventType.PetBeaten when seen:
                Cloud(at, giant ? 6 : 3, 0.7f, new Color(1, 1, 1, 0.95f));
                Cloud(at, giant ? 4 : 2, 0.4f, new Color(1.3f, 1.1f, 0.6f, 0.9f), 0.08f);
                Burst("star", at, giant ? 14 : 8, giant ? 1 : 0.7f, giant ? 4 : 2, 0.7f, new Color(1.6f, 1.3f, 0.6f));
                break;
            case SimEventType.GiftTaken when seen:
                Color side = main.ColorOf(e.Owner);
                for (int k = 0; k < (giant ? 18 : 10); k++) Fling("star", at, k * 2.4f, giant ? 0.9f : 0.7f, (giant ? 1.2f : 0.8f) + k % 5 * (giant ? 0.7f : 0.4f), 0.6f + k % 3 * 0.12f, 0, (k % 3) switch { 0 => new Color(1.7f, 1.4f, 0.6f), 1 => new Color(1.6f, 0.7f, 1.2f), _ => new Color(0.6f, 1.3f, 1.7f) }, 1, 0);
                Cloud(at, giant ? 6 : 3.4f, 0.5f, new Color(side.R * 1.5f, side.G * 1.5f, side.B * 1.5f, 0.8f));
                break;
            case SimEventType.GiftLost when seen: Cloud(at, giant ? 4 : 2, 0.5f, new Color(0.9f, 0.8f, 1, 0.8f)); break;
            case SimEventType.Called when seen:
                Cloud(at, 9, 0.9f, new Color(0.35f, 0.16f, 0.6f, 0.95f));
                Cloud(at, 5, 0.5f, new Color(0.8f, 0.45f, 1.5f, 0.9f), 0.05f);
                Sweep(Mark.Swirl, At(e.To), Vector3.Right, 3.8f, 0, 6, 0.9f, Violet);
                Burst("ink", at, 14, 0.9f, 3.4f, 0.55f, new Color(0.5f, 0.3f, 0.95f), 0.4f);
                Burst("star", at, 9, 0.8f, 2.8f, 0.6f, Violet);
                break;
        }
    }

    /// <summary>How a pet hits, each in its own way. The giants shake the ground around the target as well.</summary>
    private void PetBlow(SimEvent e, Vector3 from, Vector3 to)
    {
        float toward = Mathf.Atan2(-(to.Z - from.Z) * ToCamera.Y + (to.Y - from.Y) / Tall, to.X - from.X);
        void Hit(string pic, float size, int frame, Color? c = null, float angle = 0, float life = 0.18f, float delay = 0) => Stay(pic, to, size, life, frame, c ?? Colors.White, angle, 0, delay);
        if (e.Def.Id == "pet_takodachi") Rift(At(e.To) + Vector3.Up * 0.2f, 2.1f, 7);   // its arms come out of a gate, so no earth flies
        else if (e.Def.Radius > Fix.One && e.Def.Id != "pet_bloop")
        {
            Vector3 ground = At(e.To) + Vector3.Up * 0.2f;
            Cloud(ground, 3.4f, 0.4f, new Color(0.85f, 0.75f, 0.6f, 0.75f));
            Burst("clod", ground, 6, 0.7f, 1.7f, 0.4f, new Color(1, 0.9f, 0.75f), 1.5f);
        }
        switch (e.Def.Id)
        {
            case "pet_bloop":   // waves that roll on to the target, each bigger than the last, and break there
                for (int k = 0; k < 3; k++) _live.Add(new Shot { From = from, To = to, Age = -k * 0.07f, Life = 0.22f, Size = 1.5f + k * 0.55f, Color = Colors.White, Pic = "wave", Frame = Loop });
                Cloud(to, 3.2f, 0.4f, new Color(0.55f, 0.85f, 1.3f, 0.8f), 0.2f);
                Burst("drop", to, 9, 0.85f, 1.8f, 0.42f, Colors.White, 0, 0.2f);
                Burst("drop", to, 6, 0.6f, 1.0f, 0.36f, Colors.White, 0, 0.32f);
                break;
            case "pet_bubba": Hit("scratch", 2.4f, 0, new Color(1.2f, 0.9f, 0.7f), toward * 0.3f); break;
            case "pet_kotori":
            case "pet_kotori_air": Blast(to + Vector3.Down * 0.5f, 3, 0); Burst("fire", to, 6, 0.9f, 1.5f, 0.4f, Colors.White, 0); break;
            case "pet_ghost": Hit("fire_blue", 1, Loop, new Color(1.1f, 0.95f, 1.5f), Mathf.Pi / 2, 0.25f); break;
            case "pet_big_arm": Rift(to, 1.5f, 6); break;
            case "pet_takodachi": Hit("ink", 2.2f, 0, new Color(0.8f, 0.5f, 1.4f), toward); Burst("ember", to, 5, 0.7f, 1.4f, 0.35f, new Color(0.9f, 0.6f, 1.6f)); break;
            case "pet_death_sensei": Hit("cut", 3.4f, Once, new Color(1.2f, 0.8f, 1.9f), toward); Hit("cut", 2.8f, Once, new Color(1.2f, 0.8f, 1.9f), toward + 1.7f, 0.18f, 0.06f); break;
            case "pet_nemu": Hit("star", 1.1f, 0, new Color(0.9f, 0.9f, 1.7f)); Hit("sleep", 0.9f, 0, null, 0, 0.35f); break;
            case "pet_hootsie": Burst("feather", to, 4, 0.8f, 0.9f, 0.3f, Colors.White); Hit("scratch", 1.2f, 0, null, toward * 0.3f); break;
            case "pet_immergold": Hit("note", 1, 0, new Color(1.5f, 1.2f, 0.5f), 0, 0.3f); Cloud(to, 1.4f, 0.25f, new Color(1.2f, 1, 0.4f, 0.8f)); break;
            case "pet_geow":   // the laser of a Pebble, only a bit thicker, out of the crystal on its forehead
                _lasers.Add(new Beam { From = from, To = to, Life = 0.18f, Width = 0.85f, Color = new Color(0.8f, 0.4f, 1.7f), Core = new Color(1.25f, 0.8f, 1.9f) });
                Hit("star", 1, 0, new Color(1.3f, 1.05f, 1.6f), 0, 0.16f, 0.02f);
                break;
            case "pet_popo": Hit("cut", 1.6f, Once, new Color(1.3f, 1.2f, 1), toward); break;
            case "pet_yorick": Hit("dart", 1.1f, 0, null, toward); Burst("ink", to, 5, 0.65f, 0.9f, 0.35f, new Color(0.42f, 0.38f, 0.62f), 0.4f); break;
            case "pet_squeaks": Hit("bite", 1.25f, Once, null, 0, 0.24f); break;
            case "pet_boros": Hit("fangs", 1.25f, Once, null, 0, 0.28f); break;
            default: Hit("scratch", 1.2f, e.Entity % 2, null, toward * 0.3f); break;
        }
    }
}
