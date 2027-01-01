using System;
using System.Collections.Generic;
using System.Linq;
using Game.Sim;
using Godot;
using GameSim = Game.Sim.Sim;

namespace HoloRts;

/// <summary>Draws the simulation. Reads it, never changes it.</summary>
public partial class WorldView(Main main) : Node3D
{
    /// <summary>Cells along one edge of the map.</summary>
    private int N => Sim.Map.Size;
    private const float Pitch = 55f;
    /// <summary>How high flyers hover above the ground, in cells.</summary>
    private const float FlyHeight = 2.6f;
    private const float ArtPixels = 16f;
    /// <summary>Screen pixels (of the low-resolution picture) per map cell. Art is drawn for 16.</summary>
    private static readonly float[] ZoomSteps = [32, 24, 16, 12, 9];
    /// <summary>Sprites stand upright; this undoes the squash from the tilted camera.</summary>
    private static readonly float Tall = 1f / Mathf.Cos(Mathf.DegToRad(Pitch));

    public Camera3D Camera = null!;
    private Image _fogImage = null!;
    private ImageTexture _fogTexture = null!;
    private float[] _fog = [];
    private byte[] _fogBytes = [];

    private readonly Dictionary<int, Batch> _unitBatches = [], _hiddenBatches = [];
    private readonly Dictionary<int, UnitArt> _art = [];
    private Batch _markers = null!, _spread = null!, _bars = null!, _shots = null!, _beams = null!;
    private readonly Dictionary<int, StaticView> _statics = [];   // by entity id
    private readonly Dictionary<int, Batch> _staticBatches = [];
    private readonly Dictionary<int, StaticArt> _staticArt = [];
    /// <summary>Larvae in front of a hatchery, and the cocoons things grow in.</summary>
    private Batch _larva = null!, _egg = null!, _mound = null!;
    private StaticArt _larvaArt = null!, _eggArt = null!, _moundArt = null!;
    private int _verdict = -1;
    private readonly float[] _attack = new float[GameSim.MaxEntities], _hit = new float[GameSim.MaxEntities], _altitude = new float[GameSim.MaxEntities];
    /// <summary>1 when a shield has just taken a hit, fading to 0.</summary>
    private readonly float[] _shell = new float[GameSim.MaxEntities];
    /// <summary>Velocity in cells a second: smoothed a little for the speed of the legs, and smoothed more to see whether a unit gets anywhere.</summary>
    private readonly Vector2[] _pace = new Vector2[GameSim.MaxEntities], _drift = new Vector2[GameSim.MaxEntities];
    /// <summary>How far the legs are in their walk, how long they still go on, and for how long they have been moving or standing.</summary>
    private readonly float[] _stride = new float[GameSim.MaxEntities], _rest = new float[GameSim.MaxEntities], _lasted = new float[GameSim.MaxEntities];
    /// <summary>Seconds: before the next small turn, without anything to do, and since it wants to turn around.</summary>
    private readonly float[] _keep = new float[GameSim.MaxEntities], _calm = new float[GameSim.MaxEntities], _swing = new float[GameSim.MaxEntities];
    /// <summary>Do the legs move, did it want to go somewhere in the last frame, does it catch up with where it was pushed?</summary>
    private readonly bool[] _walks = new bool[GameSim.MaxEntities], _went = new bool[GameSim.MaxEntities], _shuffles = new bool[GameSim.MaxEntities];
    /// <summary>Where a unit was drawn last, and how far that is from where it is. See Settle.</summary>
    private readonly Vector2[] _shown = new Vector2[GameSim.MaxEntities], _off = new Vector2[GameSim.MaxEntities];
    /// <summary>How far a building was off the ground in the last frame.</summary>
    private readonly float[] _raised = new float[GameSim.MaxEntities];
    /// <summary>The Chattini who carry buildings.</summary>
    private Batch _porter = null!;
    private UnitArt _porterArt = null!;
    private readonly int[] _slotId = new int[GameSim.MaxEntities], _direction = new int[GameSim.MaxEntities];
    private readonly int[] _foe = new int[GameSim.MaxEntities], _looked = new int[GameSim.MaxEntities];   // the nearest enemy of somebody with nothing to do, and when it looked for one
    private readonly List<Shot> _live = [];
    private readonly List<Puff> _puffs = [];
    private readonly List<Claw> _claws = [];
    private Batch _claw = null!, _pictures = null!;
    private StaticArt _clawArt = null!;
    /// <summary>Row and number of frames in shots.png.</summary>
    private readonly Dictionary<string, (int Row, int Frames)> _pics = [];
    /// <summary>Seconds since a building with an attack of its own last struck.</summary>
    private readonly float[] _struck = new float[GameSim.MaxEntities];
    private readonly List<Beam> _lasers = [];
    public bool HasLaser => _lasers.Count > 0;
    private Batch _ghost = null!;
    private ShaderMaterial _ghostMaterial = null!;
    private (EntityDef Def, Vector3 At, bool Ok)? _placing;
    private Vector3 _focus;
    private float _clock;

    /// <summary>A building or resource as last seen. Stage: how far construction is, or -1 when finished. Looks: whose
    /// picture is shown, which differs from Def while it is being upgraded.</summary>
    private sealed record StaticView(int Id, int Owner, EntityDef Def, Rect2I Footprint, Vector3 At, Node3D Shadow) { public int Stage = -1, Row, Looks = Def.Index; }
    /// <summary>Something that flies, or stays where it is when From and To are the same. Without a picture it is a soft dot.
    /// Frame: which one, or Loop, or Once for all of them during its life. Angle and Spin (turns per second) turn it;
    /// what flies also points ahead.</summary>
    private struct Shot { public Vector3 From, To; public float Age, Life, Size, Arc, Angle, Spin; public Color Color; public string? Pic; public int Frame, Follow; public bool Air; public Vector3 Aside; }
    private const int Loop = -1, Once = -2;
    /// <summary>What _attack starts with when a Medic turns her key: above 1 she shows her two winding pictures in turn.</summary>
    private const float Wound = 2.8f;
    /// <summary>The claw of an Abyss Tentacle that comes up under its target.</summary>
    private struct Claw { public Vector3 At; public float Age; }
    private struct Puff { public Vector3 At; public float Age, Life, Size; public Color Color; }
    private struct Beam { public Vector3 From, To; public float Age, Life, Width; public Color Color; public Color? Core; }

    /// <summary>
    /// A sheet made by art-src/unit-models. Columns are 8 directions, starting at right and turning clockwise.
    /// Rows: 0-1 standing, 2-5 moving or hovering, 6 taking aim, 7 firing; then the same again for each variant.
    /// </summary>
    private sealed class UnitArt
    {
        public int W, H, Below, Variants;
        public Vector2[] Muzzle = [];
    }

    /// <summary>A sheet from the same tool: looping frames, then construction stages, then an attack. One row per variant.</summary>
    private sealed record StaticArt(int W, int H, int Below, int Frames, int Stages, int Variants, int Strike);

    public WorldView() : this(null!) { }

    private GameSim Sim => main.Sim;
    public Terrain Terrain = null!;
    /// <summary>World position on the ground for a sim position.</summary>
    public Vector3 At(FixVec2 p) { float x = p.X.Raw / 65536f, z = p.Y.Raw / 65536f; return new Vector3(x, Terrain.HeightAt(x, z), z); }
    /// <summary>What flyers keep their distance from. Looking a little to all sides makes them rise before they reach a cliff.</summary>
    private float AirFloor(Vector3 p)
    {
        const float around = 1.4f;
        float High(float dx, float dz) => Terrain.AirHeightAt(p.X + dx, p.Z + dz);
        return Mathf.Max(High(0, 0), Mathf.Max(Mathf.Max(High(-around, 0), High(around, 0)), Mathf.Max(High(0, -around), High(0, around))));
    }
    /// <summary>The same place up in the air, where flyers are.</summary>
    private Vector3 Aloft(FixVec2 p) { Vector3 at = At(p); return at with { Y = AirFloor(at) + FlyHeight }; }
    public bool Visible_(Entity e) => main.Demo || e.IsResource || Sim.IsVisible(main.Human, e);

    public override void _Ready()
    {
        int cells = N * N;
        _fog = new float[cells]; _fogBytes = new byte[cells]; _creepSeen = new bool[cells]; _creepShown = new float[cells]; _creepBytes = new byte[cells];
        _fogImage = Image.CreateEmpty(N, N, false, Image.Format.L8);
        _fogTexture = ImageTexture.CreateFromImage(_fogImage);
        UpdateFog(1000);

        AddChild(Terrain = new Terrain(Sim.Map, _fogTexture, Tall));
        UpdateCreep(1000);
        AddChild(Camera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = 28, Near = 1, Far = 200, Current = true, RotationDegrees = new Vector3(-Pitch, 0, 0) });
        Entity? hq = null;
        foreach (Entity e in Sim.Entities) if (e.Alive && e.Owner == main.Human && e.IsBuilding) { hq = e; break; }
        Focus(hq != null ? At(hq.Pos) : new Vector3(48, 0, 48));

        const float height = 40, sunEnergy = 1.15f, skyEnergy = 0.55f;
        Color sun = new("fff3d6"), sky = new("b9d0ff");
        bool old = RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility";
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-height, -32, 0), LightColor = old ? SunForOpenGl(sun, sunEnergy, sky, skyEnergy, height) : sun, LightEnergy = old ? 1 : sunEnergy, ShadowEnabled = true, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal, DirectionalShadowMaxDistance = 130, ShadowOpacity = 0.75f });
        AddChild(new WorldEnvironment { Environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color("0a2a24"),
            AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = sky, AmbientLightEnergy = skyEnergy,
            AdjustmentEnabled = true, AdjustmentSaturation = 1.15f, AdjustmentContrast = 1.04f,
            GlowEnabled = true, GlowIntensity = 0.5f, GlowBloom = 0, GlowHdrThreshold = 1.0f,
        } });

        _markers = new Batch(this, Shaded("marker"), 16384, 1);
        ShaderMaterial cloth = Shaded("spread");
        Terrain.ShowHeights(cloth);
        cloth.SetShaderParameter("water", Terrain.WaterLevel);
        cloth.SetShaderParameter("folds", (float)Folds);
        _spread = new Batch(this, cloth, 256, 1, Folds);
        var sheets = Json.ParseString(FileAccess.GetFileAsString("res://art/units/units.json")).AsGodotDictionary<string, Godot.Collections.Dictionary>();
        foreach (EntityDef d in main.Data.Entities)
        {
            if (d.Kind != EntityKind.Unit) continue;
            if (d.IsPet) { LoadPet(d); continue; }
            _unitBatches[d.Index] = Mascot(d.Id, 4096, out Texture2D sprite, out UnitArt art);
            _art[d.Index] = art;
            ShaderMaterial hidden = Shaded("hidden_unit");
            hidden.SetShaderParameter("sprite", sprite);
            hidden.SetShaderParameter("sheet", new Vector2(8, 8 * art.Variants));
            _hiddenBatches[d.Index] = new Batch(this, hidden, 4096, 1);
        }
        _porter = Mascot("chattini_porter", 256, out _, out _porterArt);
        LoadBoxes();
        sheets = Json.ParseString(FileAccess.GetFileAsString("res://art/buildings/buildings.json")).AsGodotDictionary<string, Godot.Collections.Dictionary>();
        foreach (EntityDef d in main.Data.Entities)
        {
            if (d.Kind == EntityKind.Unit || d.Lands >= 0) continue;   // in the air they look the same
            _staticBatches[d.Index] = Load(d.Id, 1024, out StaticArt art);
            _staticArt[d.Index] = art;
        }
        _larva = Load("larva", 1024, out _larvaArt);
        _egg = Load("egg", 2048, out _eggArt);
        _mound = Load("mound", 2048, out _moundArt);
        _claw = Load("adv_sunken_arm", 64, out _clawArt);
        Array.Fill(_struck, 100);
        _verdict = Array.Find(main.Data.Entities, d => d.IsMissile)!.Index;

        Batch Mascot(string id, int capacity, out Texture2D sprite, out UnitArt art)
        {
            ShaderMaterial m = Shaded("unit");
            sprite = GD.Load<Texture2D>($"res://art/units/{id}.png");
            Godot.Collections.Dictionary a = sheets[id];
            art = new UnitArt { W = (int)a["w"], H = (int)a["h"], Below = (int)a["below"], Variants = (int)a["variants"] };
            art.Muzzle = [.. a["muzzle"].AsGodotArray<float[]>().Select(v => new Vector2(v[0], v[1]))];
            m.SetShaderParameter("sprite", sprite);
            m.SetShaderParameter("sheet", new Vector2(8, 8 * art.Variants));
            m.SetShaderParameter("sides", Ui.SideRims);
            return new Batch(this, m, capacity);
        }

        Batch Load(string id, int capacity, out StaticArt art)
        {
            Godot.Collections.Dictionary a = sheets[id];
            art = new StaticArt((int)a["w"], (int)a["h"], (int)a["below"], (int)a["frames"], (int)a["stages"], (int)a["variants"], (int)a["strike"]);
            ShaderMaterial m = Shaded("building");
            Sheet(m, id, art);
            m.SetShaderParameter("fog", _fogTexture);
            m.SetShaderParameter("map_size", (float)N);
            m.SetShaderParameter("sides", Ui.SideRims);
            return new Batch(this, m, capacity);
        }

        foreach ((string name, Variant at) in Json.ParseString(FileAccess.GetFileAsString("res://art/fx/shots.json")).AsGodotDictionary<string, Variant>())
            _pics[name] = at.AsInt32Array() is [var row, var frames] ? (row, frames) : default;
        ShaderMaterial pictures = Shaded("shot");
        pictures.SetShaderParameter("sprite", GD.Load<Texture2D>("res://art/fx/shots.png"));
        pictures.SetShaderParameter("sheet", new Vector2(4, _pics.Count));
        _pictures = new Batch(this, pictures, 2048, 3);
        _shots = new Batch(this, Shaded("marker"), 4096, 2);
        _beams = new Batch(this, Shaded("bar"), 4096, 2);
        _bars = new Batch(this, Shaded("bar"), 16384, 4);   // in front of what flies around

        _ghost = new Batch(this, _ghostMaterial = Shaded("ghost"), 1, 3);
        SyncStatics();
    }

    /// <summary>For saved games: where the player looks, and the buildings and the gloom as last seen in places that are dark now.</summary>
    public void Remember(System.IO.BinaryWriter w)
    {
        w.Write(_focus.X); w.Write(_focus.Z); w.Write(_zoom);
        w.Write(_statics.Count);
        foreach (StaticView v in _statics.Values)
            foreach (int n in (int[])[v.Id, v.Owner, v.Def.Index, v.Footprint.Position.X, v.Footprint.Position.Y, v.Stage, v.Row, v.Looks]) w.Write(n);
        w.Write(_creepSeen.Length);
        foreach (bool b in _creepSeen) w.Write(b);
    }

    public void Recall(System.IO.BinaryReader r)
    {
        var at = new Vector3(r.ReadSingle(), 0, r.ReadSingle());
        LookAt(at, r.ReadInt32());
        for (int i = r.ReadInt32(); i > 0; i--)
        {
            (int id, int owner, EntityDef d) = (r.ReadInt32(), r.ReadInt32(), main.Data.Entities[r.ReadInt32()]);
            var spot = new Rect2I(r.ReadInt32(), r.ReadInt32(), d.Width, d.Height);
            (int stage, int row, int looks) = (r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
            if (_statics.Values.Any(v => v.Id == id || v.Footprint.Intersects(spot))) continue;   // in sight anyway
            var middle = new FixVec2(Fix.FromMilli(spot.Position.X * 1000 + d.Width * 500), Fix.FromMilli(spot.Position.Y * 1000 + d.Height * 500));
            _statics[id] = new StaticView(id, owner, d, spot, At(middle), Shade(d, middle)) { Stage = stage, Row = row, Looks = looks };
            Terrain.SetBuilt(spot, true);
        }
        _creepSeen = [.. Enumerable.Range(0, r.ReadInt32()).Select(_ => r.ReadBoolean())];
        UpdateCreep(1000);
    }

    /// <summary>The camera, to put it back later.</summary>
    public (Vector3 At, int Zoom) Where => (_focus, _zoom);
    public void LookAt(Vector3 at, int zoom) { _zoom = Mathf.Clamp(zoom, 0, ZoomSteps.Length - 1); MoveTo(at.X, at.Z); }

    /// <summary>The OpenGL renderer, for old graphics cards, turns the light of the sky and of the sun into picture colours first and adds them up
    /// afterwards, which is far too bright. This is the weaker sun that makes flat ground look the same as with the other renderers.</summary>
    private static Color SunForOpenGl(Color sun, float sunEnergy, Color sky, float skyEnergy, float height)
    {
        (sun, sky) = (sun.SrgbToLinear(), sky.SrgbToLinear());
        float slant = Mathf.Sin(Mathf.DegToRad(height));
        return new Color(Weaker(sun.R, sky.R), Weaker(sun.G, sky.G), Weaker(sun.B, sky.B)).LinearToSrgb();

        float Weaker(float s, float a) => Mathf.Pow(Mathf.Pow(a * skyEnergy + s * sunEnergy * slant, 1 / 2.2f) - Mathf.Pow(a * skyEnergy, 1 / 2.2f), 2.2f) / slant;
    }

    private static ShaderMaterial Shaded(string name) => new() { Shader = GD.Load<Shader>($"res://shaders/{name}.gdshader") };

    private static void Sheet(ShaderMaterial m, string id, StaticArt art)
    {
        m.SetShaderParameter("sprite", GD.Load<Texture2D>($"res://art/buildings/{id}.png"));
        m.SetShaderParameter("sheet", new Vector2(art.Frames + art.Stages + art.Strike, art.Variants));
    }

    // ---- Camera ----

    /// <summary>Centres the camera on a point, whatever its height.</summary>
    public void Focus(Vector3 at) => MoveTo(at.X, at.Z - at.Y / Mathf.Tan(Mathf.DegToRad(Pitch)));

    private void MoveTo(float x, float z)
    {
        _focus = new Vector3(Mathf.Clamp(x, 10, N - 10), 0, Mathf.Clamp(z, 4, N - 6));
        float p = Mathf.DegToRad(Pitch), pixel = 1 / ZoomSteps[_zoom];
        Camera.Size = PortSize.Y * pixel;
        // Moving only by whole pixels keeps the picture from shimmering. The shift keeps the focus above the HUD.
        float snappedX = Mathf.Round(_focus.X / pixel) * pixel, rowDepth = pixel / Mathf.Sin(p);
        float snappedZ = Mathf.Round((_focus.Z + Camera.Size * 0.15f) / rowDepth) * rowDepth;
        Camera.Position = new Vector3(snappedX, Mathf.Sin(p) * 60, snappedZ + Mathf.Cos(p) * 60);
    }

    private int _zoom = 2;
    private Vector2I _lastPort;
    private Vector2I PortSize => ((SubViewport)GetViewport()).Size;
    public void Pan(Vector2 d) => MoveTo(_focus.X + d.X, _focus.Z + d.Y);
    /// <summary>Pulls the ground along with the mouse, which has moved by so much in the window.</summary>
    public void Drag(Vector2 moved) => Pan(-moved / ScreenScale / new Vector2(1, Mathf.Sin(Mathf.DegToRad(Pitch))));
    public void Zoom(int step) { _zoom = Mathf.Clamp(_zoom + step, 0, ZoomSteps.Length - 1); Pan(Vector2.Zero); }
    /// <summary>Window (UI) units per map cell.</summary>
    public float ScreenScale => main.Control.Size.Y / Camera.Size;

    /// <summary>In the part of the window that the console does not cover.</summary>
    public bool OnScreen(FixVec2 at) => new Rect2(Vector2.Zero, main.Control.Size * new Vector2(1, 0.76f)).HasPoint(ToScreen(At(at)));

    public Vector2 ToScreen(Vector3 world) => Camera.UnprojectPosition(world) * main.Control.Size / PortSize;

    /// <summary>The spot on the terrain under a screen position, taking cliffs and hills into account.</summary>
    public Vector3 GroundAt(Vector2 screen)
    {
        Vector2 at = screen * PortSize / main.Control.Size;
        Vector3 o = Camera.ProjectRayOrigin(at), n = Camera.ProjectRayNormal(at);
        Vector3 p = o + n * ((Terrain.LevelHeight * 2 + 0.1f - o.Y) / n.Y), step = n * (0.05f / -n.Y);
        while (p.Y > -Terrain.LevelHeight && p.Y > Terrain.HeightAt(p.X, p.Z)) p += step;
        return p;
    }

    // ---- Per tick ----

    public void OnTick()
    {
        foreach (SimEvent e in Sim.Events)
        {
            Entity? source = Sim.Get(e.Entity), target = Sim.Get(e.Target);
            byte[] vision = Sim.Players[main.Human].Vision;
            bool seen = main.Demo || vision[Sim.CellOf(e.To)] == 2 || e.Type == SimEventType.SkillNear && vision[Sim.CellOf(e.From)] == 2;
            if (seen || e.Type == SimEventType.NukeLanded) Sound.Event(main, e, At(e.To));
            seen &= InView(new Vector2(e.To.X.Raw / 65536f, e.To.Y.Raw / 65536f));
            if (e.Type >= SimEventType.PetNear) { PetEvent(e, seen, source); continue; }
            if (e.Type == SimEventType.Attack)
            {
                Vector3 to = target != null ? Center(target) : (e.Air ? Aloft(e.To) : At(e.To)) + Vector3.Up * 0.8f, from = At(e.From);
                if (target != null && FlightOf(e) == 0) Struck(target);
                if (source != null)
                {
                    if (_slotId[source.Slot] != source.Id) Meet(source);
                    _attack[source.Slot] = 1;
                    _struck[source.Slot] = 0;
                    Turn(source.Slot, e.To - e.From, 23);
                    from = Muzzle(source);
                }
                if (seen) ShootEffect(e, from, to);
            }
            else if (e.Type == SimEventType.Impact)
            {
                if (target != null) Struck(target);
                if (seen && e.What == 0) ShotLands(e, target != null ? Center(target) : (e.Air ? Aloft(e.To) : At(e.To)) + Vector3.Up * 0.8f);
            }
            else if (e.Type == SimEventType.Heal && e.Def.IsBattery)
            {
                if (!seen || target == null || source == null) continue;
                Vector3 mouth = Muzzle(source), chest = Center(target);
                _lasers.Add(new Beam { From = mouth, To = chest, Life = 0.22f, Width = 0.8f, Color = new Color(0.4f, 1.1f, 1.5f), Core = new Color(1.2f, 1.6f, 1.7f) });
                _live.Add(new Shot { From = chest + Vector3.Down * 0.4f, To = chest + Vector3.Up * 0.8f, Life = 0.4f, Size = 0.6f, Color = new Color(0.6f, 1.4f, 1.6f), Pic = "star" });
                _shell[target.Slot] = Mathf.Max(_shell[target.Slot], 0.7f);
            }
            else if (e.Type == SimEventType.Heal && e.Def.IsWorker && target != null && source != null)
            {
                // One blow with the wrench, and sparks where it lands. Between two blows the wrench is up (see DrawUnit)
                _attack[source.Slot] = 1;
                Turn(source.Slot, e.To - e.From, 23);
                if (!seen) continue;
                Vector3 at = Center(source), way = At(e.To) - At(e.From);
                way = new Vector3(way.X, 0, way.Z).Normalized();
                at += way * 0.75f;
                _live.Add(new Shot { From = at, To = at, Life = 0.12f, Size = 0.8f, Color = new Color(1.7f, 1.4f, 0.7f), Pic = "star" });
                for (int k = -2; k <= 2; k++)
                {
                    Vector3 side = new Vector3(-way.Z, 0, way.X) * (k * 0.32f);
                    _live.Add(new Shot { From = at, To = at - way * (0.25f + k * k * 0.05f) + side + Vector3.Down * 0.35f, Life = 0.28f + k * k * 0.03f, Size = 0.2f, Arc = 0.5f, Color = new Color(1.8f, 1.1f, 0.35f) });
                }
            }
            else if (e.Type == SimEventType.Heal && target != null && source != null)
            {
                // The key goes round for as long as she is at it, and one more turns above the head of the patient.
                _attack[source.Slot] = Wound;
                Turn(source.Slot, e.To - e.From, 23);
                if (!seen) continue;
                Vector3 head = Stand(target, 1) + Vector3.Up * ((_art[target.Def.Index].H - _art[target.Def.Index].Below) / ArtPixels * Tall + 0.6f);
                _live.Add(new Shot { From = head, To = head, Life = 0.35f, Size = 1.15f, Color = Colors.White, Pic = "key", Frame = Loop });
                for (int k = -1; k <= 1; k += 2) _live.Add(new Shot { From = Center(target) + new Vector3(k * 0.45f, 0.2f, 0), To = Center(target) + new Vector3(k * 0.75f, 1.2f, 0), Age = -(k + 1) * 0.06f, Life = 0.45f, Size = 0.8f, Color = Colors.White, Pic = "cog", Frame = Loop, Angle = -Mathf.Pi / 2 });
            }
            else if (e.Type == SimEventType.Launch && source != null)
            {
                // Whoever sends it out makes the face for it
                if (Sim.Get(source.Mother) is not { } mother) continue;
                _attack[mother.Slot] = 1;
                Turn(mother.Slot, e.To - e.From, 23);
                if (seen) _puffs.Add(new Puff { At = Muzzle(mother), Life = 0.3f, Size = e.Def.IsShot ? 1.5f : 1.1f, Color = e.Def.IsShot ? new Color(1, 0.95f, 0.85f, 0.8f) : new Color(1, 0.7f, 0.95f, 0.7f) });
            }
            else if (e.Type == SimEventType.Recalled)
            {
                foreach ((FixVec2 place, float late) in new[] { (e.From, 0f), (e.To, 0.06f) })
                {
                    if (!main.Demo && Sim.Players[main.Human].Vision[Sim.CellOf(place)] != 2) continue;
                    Vector3 at = (e.Def.Flying ? Aloft(place) : At(place)) + Vector3.Up * 0.4f;
                    _puffs.Add(new Puff { At = at, Age = -late, Life = 0.5f, Size = 2.4f, Color = new Color(0.45f, 0.8f, 1.5f, 0.9f) });
                    for (int k = 0; k < 4; k++) _live.Add(new Shot { From = at + new Vector3((k - 1.5f) * 0.35f, -0.4f, 0), To = at + new Vector3((k - 1.5f) * 0.35f, 1.6f, 0), Age = -late - k % 2 * 0.06f, Life = 0.45f, Size = 0.28f, Color = new Color(0.7f, 1.2f, 1.7f) });
                }
                if (source != null && source.IsUnit) Meet(source);   // it did not fly there
            }
            else if (e.Type == SimEventType.Bounce)
            {
                Vector3 a = (e.Air ? Aloft(e.From) : At(e.From)) + Vector3.Up * 0.6f, b = target != null ? Center(target) : At(e.To);
                if (seen) _live.Add(new Shot { From = a, To = b, Life = 4f / GameSim.TicksPerSecond, Size = 0.85f, Arc = 0.4f, Color = Colors.White, Pic = "feather", Frame = Loop, Follow = e.Target, Air = e.Air });
            }
            else if (e.Type == SimEventType.Tunneled)
            {
                // Down the hole here, out of the other one there, both with a shower of earth
                foreach ((FixVec2 place, float late) in new[] { (e.From, 0f), (e.To, 0.05f) })
                {
                    if (!main.Demo && Sim.Players[main.Human].Vision[Sim.CellOf(place)] != 2) continue;
                    Vector3 at = At(place) + Vector3.Up * 0.3f;
                    _puffs.Add(new Puff { At = at, Age = -late, Life = 0.35f, Size = 1.3f, Color = new Color(0.55f, 0.42f, 0.3f, 0.7f) });
                    for (int k = 0; k < 4; k++) Fling("clod", at, k * Mathf.Tau / 4 + e.Entity, 0.55f, 0.8f, 0.35f, late, new Color(1, 0.85f, 0.65f), 1.5f, k);
                }
                if (source != null) Meet(source);   // it did not walk there
            }
            else if (e.Type == SimEventType.Cast) CastEffect(e, source, target, seen);
            else if (e.Type == SimEventType.NukeLanded) VerdictLands(At(e.To));
            else if (e.Type == SimEventType.Death && seen && e.Def.IsPet && e.Def.FormOf < 0 && !Array.Exists(main.Data.Pets.Kinds, k => k.Unit == e.Def.Index)) HelperGone(e);
            else if (e.Type == SimEventType.Death && seen)
                _puffs.Add(new Puff { At = e.Def.Flying ? Aloft(e.To) : At(e.To), Life = e.Def.Kind == EntityKind.Unit ? 0.45f : 1.1f, Size = e.Def.Kind == EntityKind.Unit ? 1.8f : e.Def.Width * 2.2f, Color = new Color(1, 1, 1, 0.8f) });
        }
        if (Sim.Omens.Count > 0) WatchStars();
        if (Sim.Tick % 4 == 0) SyncStatics();
    }

    /// <summary>A hit makes the target flash, or the shield around it.</summary>
    private void Struck(Entity e)
    {
        if (e.Shield >= Fix.One && e.Matrix == Fix.Zero && !e.Unpowered) _shell[e.Slot] = 1;
        else _hit[e.Slot] = 1;
    }

    /// <summary>What every mascot shoots or hits with. The pictures come from art-src/fx/make_shots.py.</summary>
    private void ShootEffect(SimEvent e, Vector3 from, Vector3 to)
    {
        float flight = FlightOf(e);   // what flies arrives exactly when the rules say that it has hit: see ShotLands
        int follow = flight > 0 ? e.Target : 0;
        void Laser(float width, float life, Color c, float delay = 0, float aside = 0) => _lasers.Add(new Beam { From = from + Vector3.Up * aside, To = to + Vector3.Up * aside, Age = -delay, Life = life, Width = width, Color = c });
        void Flash(Vector3 at, float size, float life, Color c, float delay = 0) => _puffs.Add(new Puff { At = at, Age = -delay, Life = life, Size = size, Color = c });
        void Dot(float size, float life, Color c, float arc = 0, float delay = 0) => _live.Add(new Shot { From = from, To = to, Age = -delay, Life = life, Size = size, Arc = arc, Color = c, Follow = follow, Air = e.Air });
        void Throw(string pic, float size, float life, float arc = 0, float delay = 0, float spin = 0, int frame = Loop, Vector3 aside = default) =>
            _live.Add(new Shot { From = from + aside, To = to + aside * 0.6f, Age = -delay, Life = life, Size = size, Arc = arc, Spin = spin, Color = Colors.White, Pic = pic, Frame = frame, Follow = follow, Air = e.Air, Aside = aside * 0.6f });
        void Mark(string pic, float size, float life, int frame, float angle = 0, float delay = 0, Color? c = null, Vector3 aside = default) =>
            _live.Add(new Shot { From = to + aside, To = to + aside, Age = -delay, Life = life, Size = size, Angle = angle, Color = c ?? Colors.White, Pic = pic, Frame = frame });
        void Scatter(string pic, int n, float size, float far, float life, float delay = 0, Color? c = null, float spin = 1.5f) { for (int k = 0; k < n; k++) Fling(pic, to, k * Mathf.Tau / n + 0.4f, size, far, life, delay, c ?? Colors.White, spin, k); }
        if (e.Def.IsPet) { PetBlow(e, from, to); return; }
        float toward = Mathf.Atan2(-(to.Z - from.Z) * ToCamera.Y + (to.Y - from.Y) / Tall, to.X - from.X);
        switch (e.Def.Id)
        {
            // ---- Advent ----
            case "novelite":   // a slap of ink
                Mark("ink", 0.9f, 0.18f, e.Entity % 2, toward, 0, new Color(0.62f, 0.48f, 1.05f));
                break;
            case "ruffian":   // claws, blue or pink like the pup
                Mark("scratch", 0.95f, 0.16f, (e.Entity & Sim.Entities.Length - 1) % 2, toward * 0.3f);
                break;
            case "pebble":   // a thin, light laser out of its gem
                _lasers.Add(new Beam { From = from, To = to, Life = 0.16f, Width = 0.6f, Color = new Color(0.8f, 0.4f, 1.7f), Core = new Color(1.25f, 0.8f, 1.9f) });
                Mark("star", 0.7f, 0.14f, 0, 0, 0.02f, new Color(1.3f, 1.05f, 1.6f));
                break;
            case "pebble_spike":   // crystals break out of the ground in a line
            {
                Vector3 ahead = (to - from) with { Y = 0 };
                float far = e.Def.Weapon!.Range.Raw / 65536f + e.Def.Radius.Raw / 65536f;
                ahead = ahead.LengthSquared() < 0.01f ? Vector3.Right : ahead.Normalized();
                int n = 0;
                for (float d = 0.6f; d <= far; d += 0.55f, n++)
                {
                    Vector3 at = At(e.From) + ahead * d;
                    at.Y = Terrain.HeightAt(at.X, at.Z);
                    var spike = new Shot { From = at, To = at + Vector3.Up * 0.85f, Age = -d * 0.035f, Life = 0.24f, Size = 1.15f, Color = Colors.White, Pic = "shard", Frame = n };
                    _live.Add(spike);
                    _live.Add(spike with { From = at + new Vector3(0.28f, 0, 0.1f), To = at + new Vector3(0.42f, 0.55f, 0.1f), Size = 0.75f, Frame = n + 1 });
                }
                break;
            }
            case "jailbird":   // sharp feathers
                Throw("feather", 1, flight, 0.4f); Throw("feather", 0.75f, flight - 0.05f, 0.7f, 0.05f);
                break;
            case "jailbird_chick":   // the bomb goes off in a cloud of down
                Flash(to, 2.6f, 0.4f, new Color(1, 0.55f, 0.2f, 0.9f));
                Flash(to, 1.5f, 0.3f, new Color(1, 0.95f, 0.7f, 0.95f), 0.03f);
                Scatter("feather", 6, 0.8f, 1.7f, 0.5f);
                break;
            case "jailbird_warden":   // drops its ball and chain
                Throw("ball", 1.15f, flight, 1.2f, 0, 0, 0);
                break;
            case "jailbird_storm":   // forked lightning and the feathers it tears loose
                Lightning(from, to, 1.1f, new Color(1.7f, 1.55f, 0.5f));
                Lightning(from, to, 0.7f, new Color(1.2f, 0.7f, 1.8f));
                Flash(to, 2.4f, 0.3f, new Color(0.85f, 0.7f, 1, 0.8f), 0.04f);
                Scatter("feather_storm", 4, 0.8f, 1.3f, 0.45f, 0.05f);
                break;
            case "novelknight":   // the swing of a sword
                Mark("slash", 1.9f, 0.2f, Once, toward);
                Flash(to, 1.1f, 0.16f, new Color(0.65f, 0.8f, 1, 0.5f), 0.06f);
                break;
            case "living_page":   // paper cuts
                Mark("page", 0.6f, 0.16f, e.Entity % 2, toward + 0.5f);
                break;
            case "otomo_corrupt":   // bursts into cursed ink
                Blast(to + Vector3.Down * 0.4f, 6f, 0, new Color(0.62f, 0.28f, 1, 0.9f), new Color(1.1f, 0.85f, 1.3f, 0.95f));
                Scatter("ink", 9, 1.2f, 2.7f, 0.55f, 0, new Color(0.75f, 0.45f, 1.3f), 0.6f);
                break;
            case "adv_sunken":   // its arm dives under the ground and comes up below the target
                _claws.Add(new Claw { At = At(e.To) });
                Flash(to + Vector3.Down * 0.5f, 1.7f, 0.3f, new Color(0.75f, 0.62f, 0.5f, 0.7f), 0.03f);
                break;
            case "adv_spore":   // an eye that has seen enough
                Throw("eye", 1, flight, 0.4f, 0, 2);
                break;

            // ---- Justice ----
            case "otomo_worker":
                Mark("star", 0.8f, 0.14f, 0, 0.4f, 0, new Color(1.4f, 1.15f, 0.5f));
                break;
            case "otomo_marine":   // little red triangles, like the one on its belly
                Throw("dart", 1, 0.1f); Throw("dart", 1, 0.1f, 0, 0.05f);
                break;
            case "otomo_hellbat":
                for (int k = 0; k < 7; k++) Throw("fire", 0.65f + k * 0.09f, flight, 0.05f * (k % 3), k * 0.022f, 0, k, new Vector3(0, (k % 3 - 1) * 0.14f, 0));
                break;
            case "otomo_ghost":
                Laser(0.7f, 0.16f, new Color(0.5f, 1.7f, 1.6f));
                Mark("star", 0.8f, 0.14f, 0, 0.8f, 0.02f, new Color(0.6f, 1.6f, 1.5f));
                break;
            case "grem":   // embers off the glowing tip of its tail
                Dot(0.4f, flight - 0.03f, new Color(1, 0.55f, 0.15f, 0.6f), 0.5f, 0.03f);
                Throw("ember", 1, flight, 0.5f, 0, 1.5f); Throw("ember", 0.75f, flight - 0.05f, 0.5f, 0.05f, 1.5f);
                break;
            case "grem_mine":
                Blast(to + Vector3.Down * 0.4f, 5f, 0);
                Scatter("gear", 6, 0.8f, 2.2f, 0.5f);
                break;
            case "rosarian":   // a ball of the blue fire of its tail
                Fly(1.3f, flight, 1.4f);
                break;
            case "rosarian_siege":   // a big one, high up and down again. It bursts when the rules say that it has landed
                Fly(2f, flight, 5.5f);
                break;
            case "grem_mech":   // spare parts
                if (e.Air) { Throw("gear", 1, flight, 0.7f, 0, 4); Throw("gear", 0.8f, flight - 0.05f, 1.1f, 0.05f, 4); }
                else { Throw("gear", 0.9f, flight, 0, 0, 5); Throw("gear", 0.75f, flight - 0.04f, 0, 0.04f, 5); }
                break;
            case "chattini_wraith":   // a burst of two laser beams, thicker against flyers
                var red = new Color(1.9f, 0.35f, 0.5f);
                float w = e.Air ? 1.4f : 1f;
                Laser(w, 0.13f, red);
                Laser(w, 0.15f, red, 0.09f, 0.16f);
                Mark("paw", 0.9f, 0.24f, 0, 0, 0.04f);
                break;
            case "chattini_valkyrie":   // a school of fish rockets
                for (int k = 0; k < 6; k++) Throw("fish", 1, flight - k * 0.025f, k % 3 * 0.9f - 0.3f, k * 0.025f, 0, Loop, new Vector3(0, (k % 3 - 1) * 0.35f, 0));
                break;
            case "chattini_cruiser":
                Laser(2.4f, 0.2f, new Color(1.9f, 0.7f, 1.0f));
                Flash(to, 1.8f, 0.28f, new Color(1, 0.6f, 0.75f, 0.9f), 0.04f);
                Mark("paw", 1.6f, 0.34f, 0, 0, 0.05f);
                break;
            case "jus_turret":   // real fireworks
                Throw("dart", 0.9f, flight, 0.5f);
                break;

            // ---- Promise ----
            case "sapling":   // spits a seed
                Throw("seed", 0.85f, flight, 0.1f);
                break;
            case "brat":   // the sword, there and back
                Mark("swing", 1.5f, 0.14f, Once, toward - 0.35f);
                Mark("swing", 1.5f, 0.14f, Once, toward + 0.75f, 0.12f);
                break;
            case "kronie":   // a ball of time off its clock face
                Dot(0.75f, flight, new Color(0.35f, 0.65f, 1.4f, 0.5f), 0, 0.035f);
                Throw("orb", 1.05f, flight);
                break;
            case "hooman":   // Mumei's knife, twice, too fast to see
                Mark("cut", 1.8f, 0.17f, Once, toward);
                Mark("cut", 1.5f, 0.16f, Once, toward + 1.9f, 0.06f);
                Flash(to, 0.9f, 0.14f, new Color(1, 0.75f, 0.35f, 0.5f), 0.05f);
                break;
            case "irystocrat_seraph":   // a chord that burns everyone around
                Lightning(from, to, 1.1f, new Color(0.55f, 1.0f, 1.9f));
                Lightning(from, to, 1.1f, new Color(1.9f, 0.6f, 1.2f));
                Flash(to, 2.2f, 0.26f, new Color(1, 0.92f, 1.1f, 0.8f), 0.03f);
                Scatter("note", 4, 0.8f, 1.2f, 0.45f, 0.03f, null, 0);
                break;
            case "bun":   // straight out of the oven and far too hot
                Blast(to + Vector3.Down * 0.4f, 4f, 0, new Color(1, 0.6f, 0.25f, 0.95f), new Color(1.2f, 1.05f, 0.7f, 1));
                Scatter("crumb", 8, 0.8f, 1.9f, 0.5f);
                for (int k = 0; k < 6; k++) Fling("star", to, k * 1.05f, 0.8f, 1.5f, 0.45f, 0.03f, (k % 3) switch { 0 => new Color(1.6f, 0.6f, 1.2f), 1 => new Color(0.9f, 0.7f, 1.8f), _ => new Color(0.6f, 1.2f, 1.8f) }, 1, 0);
                break;
            case "brat_pilot":   // cannons for the ground, cheese for the sky
                if (e.Air)
                    for (int k = 0; k < 2; k++) Throw("cheese", 0.95f, flight - k * 0.05f, 0.5f, k * 0.05f, 1.2f, Loop, new Vector3(0, (k - 0.5f) * 0.4f, 0));
                else
                    for (int k = 0; k < 2; k++) Laser(0.8f, 0.12f, new Color(0.5f, 1.6f, 1.5f), k * 0.05f, (k - 0.5f) * 0.3f);
                break;
            case "brat_dicer":   // a handful of dice
                Throw("dice", 0.8f, flight, 0.25f, 0, 2.5f, e.Entity % 4); Throw("dice", 0.65f, flight - 0.04f, 0.45f, 0.04f, 2.5f, (e.Entity + 2) % 4);
                break;
            case "sanallite_pup":   // a star with a tail
                Throw("comet", 0.9f, flight);
                break;
            case "kronie_timekeeper":
                Laser(0.9f, 0.18f, new Color(0.45f, 0.8f, 1.9f));
                Throw("orb", 0.85f, flight);
                break;
            case "pro_cannon":   // the sun strikes the hour
                Dot(1.1f, flight, new Color(1, 0.75f, 0.3f, 0.5f), 0, 0.03f);
                Throw("sun", 1.15f, flight, 0, 0, 1);
                break;
            case "ancient_arm":   // comes down like a tree
                Mark("swing", 2.2f, 0.2f, Once, toward, 0, new Color(0.85f, 0.55f, 1.5f));
                Flash(to, 1.8f, 0.28f, new Color(0.6f, 0.35f, 1.1f, 0.8f));
                Scatter("ink", 5, 0.6f, 1.1f, 0.35f, 0, new Color(0.5f, 0.3f, 0.95f), 0.4f);
                break;
            default:
                Flash(to, 0.7f, 0.14f, new Color(1, 1, 0.9f, 0.7f));
                break;
        }

        void Fly(float size, float life, float arc)
        {
            for (int k = 3; k > 0; k--) Dot(size * (0.62f - k * 0.13f), life, new Color(0.25f, 0.6f, 1.3f, 0.65f - k * 0.13f), arc, k * 0.028f);   // sparks behind it
            Throw("fire_blue", size, life, arc);
        }
    }

    /// <summary>How long what this one shoots is in the air, in seconds. 0: it hits at once.</summary>
    private static float FlightOf(SimEvent e) => ((e.Air ? e.Def.AirWeapon : e.Def.Weapon)?.Flight ?? 0) / (float)GameSim.TicksPerSecond;

    /// <summary>What was in the air has arrived. The damage is done in the same moment.</summary>
    private void ShotLands(SimEvent e, Vector3 to)
    {
        void Flash(float size, float life, Color c) => _puffs.Add(new Puff { At = to, Life = life, Size = size, Color = c });
        void Spark(float size, float life, Color c) => _live.Add(new Shot { From = to, To = to, Life = life, Size = size, Angle = 0.4f, Color = c, Pic = "star" });
        void BlueFire(float size, float blast)
        {
            for (int k = 0; k < 6; k++) Fling("fire_blue", to, k * Mathf.Tau / 6 + 0.4f, size * 0.6f, blast * 0.42f, 0.36f, 0, Colors.White, 0, k);
            Flash(blast * 0.45f, 0.22f, new Color(0.55f, 0.85f, 1.4f, 0.8f));
            Blast(to + Vector3.Down * 0.6f, blast, 0, new Color(0.2f, 0.5f, 1.25f, 0.9f), new Color(0.85f, 1.1f, 1.3f, 0.95f));
        }
        switch (e.Def.Id)
        {
            case "jailbird_warden":
                _puffs.Add(new Puff { At = to + Vector3.Down * 0.5f, Life = 0.3f, Size = 1.9f, Color = new Color(0.9f, 0.85f, 0.7f, 0.85f) });
                for (int k = 0; k < 5; k++) Fling("clod", to, k * Mathf.Tau / 5 + 0.4f, 0.7f, 1.1f, 0.32f, 0, new Color(1, 0.85f, 0.65f), 1.5f, k);
                break;
            case "adv_spore": Flash(1.3f, 0.22f, new Color(0.5f, 0.95f, 1, 0.85f)); break;
            case "otomo_hellbat": Flash(1.6f, 0.25f, new Color(1, 0.5f, 0.15f, 0.8f)); break;
            case "grem": Flash(1.2f, 0.22f, new Color(1, 0.7f, 0.3f, 0.85f)); break;
            case "rosarian": BlueFire(1.3f, 3.2f); break;
            case "rosarian_siege": BlueFire(2, 4.8f); break;
            case "grem_mech": Spark(0.9f, 0.14f, new Color(1.4f, 1.1f, 0.6f)); break;
            case "chattini_valkyrie":
                for (int k = 0; k < 6; k++) _puffs.Add(new Puff { At = to + new Vector3(Mathf.Cos(k * 1.05f) * 0.9f, 0, Mathf.Sin(k * 1.05f) * 0.9f), Age = -k * 0.03f, Life = 0.25f, Size = 1.1f, Color = new Color(1, 0.65f, 0.35f, 0.85f) });
                break;
            case "jus_turret":
                for (int k = 0; k < 10; k++)
                    _live.Add(new Shot { From = to, To = to + new Vector3(Mathf.Cos(k * 0.63f) * 1.4f, Mathf.Sin(k * 0.63f) * 1.4f, 0), Life = 0.4f, Size = 0.6f, Spin = 1, Pic = "star", Color = (k % 3) switch { 0 => new Color(1.6f, 0.5f, 0.7f), 1 => new Color(1.6f, 1.3f, 0.5f), _ => new Color(0.55f, 1.2f, 1.7f) } });
                Flash(1.6f, 0.25f, new Color(1, 0.8f, 0.9f, 0.8f));
                break;
            case "sapling": Spark(0.6f, 0.12f, new Color(0.9f, 1.5f, 0.6f)); break;
            case "kronie": Flash(1.5f, 0.24f, new Color(0.5f, 0.85f, 1.5f, 0.85f)); break;
            case "brat_pilot": Flash(1.3f, 0.24f, new Color(1, 0.8f, 0.35f, 0.85f)); break;
            case "brat_dicer": Flash(1.7f, 0.2f, new Color(1, 0.55f, 0.5f, 0.55f)); break;
            case "sanallite_pup": Spark(0.7f, 0.14f, new Color(1.5f, 1.2f, 0.6f)); break;
            case "kronie_timekeeper": Flash(1.4f, 0.26f, new Color(0.5f, 0.8f, 1.5f, 0.8f)); break;
            case "pro_cannon":
                Flash(1.8f, 0.28f, new Color(1, 0.8f, 0.35f, 0.9f));
                for (int k = 0; k < 5; k++) Fling("star", to, k * 1.26f + 0.3f, 0.6f, 1.1f, 0.3f, 0, new Color(1.6f, 1.2f, 0.45f), 1, 0);
                break;
            case "pet_bloop":
                Cloud(to, 3.2f, 0.4f, new Color(0.55f, 0.85f, 1.3f, 0.8f));
                Burst("drop", to, 9, 0.85f, 1.8f, 0.42f, Colors.White, 0);
                Burst("drop", to, 6, 0.6f, 1.0f, 0.36f, Colors.White, 0, 0.1f);
                break;
        }
    }

    /// <summary>A bit that flies away from a place in a low bow.</summary>
    private void Fling(string pic, Vector3 at, float angle, float size, float far, float life, float delay, Color c, float spin, int frame) =>
        _live.Add(new Shot { From = at, To = at + new Vector3(Mathf.Cos(angle) * far, 0.1f, Mathf.Sin(angle) * far * 0.9f), Age = -delay, Life = life, Size = size, Arc = 0.6f, Spin = spin, Color = c, Pic = pic, Frame = frame });

    /// <summary>Fire, a white core, flying sparks and smoke. Size is the width in cells.</summary>
    private void Blast(Vector3 at, float size, float delay, Color? fire = null, Color? core = null)
    {
        _puffs.Add(new Puff { At = at, Age = -delay, Life = 0.45f, Size = size, Color = fire ?? new Color(1, 0.55f, 0.18f, 0.9f) });
        _puffs.Add(new Puff { At = at + Vector3.Up * 0.1f, Age = -delay, Life = 0.28f, Size = size * 0.6f, Color = core ?? new Color(1, 0.96f, 0.75f, 0.95f) });
        _puffs.Add(new Puff { At = at + Vector3.Up * 0.2f, Age = -delay - 0.2f, Life = 0.8f, Size = size * 0.8f, Color = new Color(0.25f, 0.22f, 0.28f, 0.5f) });
        for (int k = 0; k < 7; k++)
            _live.Add(new Shot { From = at, To = at + new Vector3(Mathf.Cos(k * 0.9f) * size * 0.45f, 0.3f, Mathf.Sin(k * 0.9f) * size * 0.4f), Age = -delay, Life = 0.36f, Size = 0.3f, Arc = 0.5f, Color = k % 2 == 0 ? core ?? new Color(1.2f, 0.85f, 0.35f) : fire ?? new Color(1.1f, 0.45f, 0.2f) });
    }

    private void VerdictLands(Vector3 at)
    {
        void Puff(float dx, float up, float size, float life, float delay, Color c) => _puffs.Add(new Puff { At = at + new Vector3(dx, up, 0), Age = -delay, Life = life, Size = size, Color = c });
        Puff(0, 0.2f, 40, 0.35f, 0, new Color(1.6f, 1.6f, 1.4f, 1));
        Puff(0, 0.3f, 17, 1.4f, 0.05f, new Color(1, 0.45f, 0.12f, 1));
        Puff(0, 0.4f, 11, 1.1f, 0.1f, new Color(1, 0.85f, 0.4f, 1));
        Puff(0, 0.5f, 20, 2.6f, 0.5f, new Color(0.22f, 0.18f, 0.24f, 0.75f));
        for (int ring = 0; ring < 2; ring++)
            for (int k = 0; k < 22; k++)
            {
                (float s, float c) = Mathf.SinCos(k * Mathf.Tau / 22);
                float far = ring == 0 ? 8.5f : 5;
                _live.Add(new Shot { From = at, To = at + new Vector3(c * far, 0.4f + ring * 2, s * far), Age = -ring * 0.12f, Life = 0.8f + ring * 0.25f, Size = 0.9f + ring * 0.4f, Arc = 0.5f + ring, Color = k % 3 == 0 ? new Color(1.4f, 1.1f, 0.5f) : k % 3 == 1 ? new Color(1.3f, 0.5f, 0.2f) : new Color(0.5f, 0.42f, 0.5f) });
            }
        // The pillar of smoke and its cap
        for (int k = 0; k < 26; k++)
        {
            float a = k * 2.4f, cap = k >= 12 ? 1 : 0, w = cap > 0 ? 1.2f + k % 7 * 0.42f : 0.5f;
            _live.Add(new Shot { From = at + new Vector3(Mathf.Cos(a) * 0.4f, 0.5f, 0), To = at + new Vector3(Mathf.Cos(a) * w, cap > 0 ? 6.5f + Mathf.Sin(a) * 1.1f : 1 + k * 0.45f, 0.2f), Age = -0.12f - k % 5 * 0.06f, Life = 1.9f, Size = cap > 0 ? 2.1f : 1.3f, Color = k % 4 == 0 ? new Color(1.2f, 0.55f, 0.2f, 0.9f) : new Color(0.42f, 0.34f, 0.40f, 0.9f) });
        }
    }

    private void CastEffect(SimEvent e, Entity? source, Entity? target, bool seen)
    {
        AbilityDef a = main.Data.Abilities[e.What];
        if (source != null && a.Target != AbilityTarget.None) { _attack[source.Slot] = 1; if (source.IsUnit) Turn(source.Slot, e.To - e.From, 23); }
        if (!seen) return;
        Vector3 ground = At(e.To), to = target != null ? Center(target) : ground + Vector3.Up * 0.5f, from = source != null ? Muzzle(source) : At(e.From) + Vector3.Up;
        float r = a.Radius.Raw / 65536f;
        void Beam(Color c, float width, float life = 0.35f) => _lasers.Add(new Beam { From = from, To = to, Life = life, Width = width, Color = c });
        void Ring(Color c, float size, float life = 0.5f) => _puffs.Add(new Puff { At = ground, Life = life, Size = size, Color = c });
        void Rise(Vector3 at, Color c, int n, float wide = 0.6f, string? pic = null) { for (int k = 0; k < n; k++) _live.Add(new Shot { From = at + new Vector3((k - (n - 1) / 2f) / n * 2 * wide, -0.3f, 0), To = at + new Vector3((k - (n - 1) / 2f) / n * 2.4f * wide, 0.9f, 0), Age = -k % 3 * 0.07f, Life = pic == null ? 0.5f : 0.6f, Size = pic == null ? 0.24f : 0.8f, Color = c, Pic = pic, Frame = k, Angle = -Mathf.Pi / 2 }); }
        Color Ink(Color c) => new(c.R * 1.5f, c.G * 1.5f, c.B * 1.5f);   // the picture is grey
        void Splat(Color a1, Color a2)
        {
            for (int k = 0; k < 4; k++) _live.Add(new Shot { From = from, To = to, Age = -k * 0.03f, Life = 0.3f, Size = 1.1f - k * 0.18f, Arc = 1, Color = Ink(k % 2 == 0 ? a1 : a2), Pic = "ink", Frame = k });
            _puffs.Add(new Puff { At = ground, Age = -0.28f, Life = 0.8f, Size = r * 2.2f, Color = a1 with { A = 0.85f } });
            for (int k = 0; k < 10; k++) _live.Add(new Shot { From = ground, To = ground + new Vector3(Mathf.Cos(k * 0.63f) * r, 0.2f, Mathf.Sin(k * 0.63f) * r), Age = -0.28f, Life = 0.45f, Size = 0.9f, Arc = 0.5f, Color = Ink(k % 2 == 0 ? a1 : a2), Pic = "ink", Frame = k });
        }
        switch (a.Kind)
        {
            case AbilityKind.Burrow:
                Ring(new Color(0.55f, 0.38f, 0.22f, 0.8f), 1.8f);
                for (int k = 0; k < 6; k++) Fling("clod", ground + Vector3.Up * 0.2f, k * 1.05f, 0.6f, 0.9f, 0.35f, 0, new Color(1, 0.85f, 0.65f), 1, k);
                break;
            case AbilityKind.Siege: Ring(new Color(0.75f, 0.7f, 0.6f, 0.7f), 3f, 0.7f); break;
            case AbilityKind.Stim: Rise(to, new Color(1.5f, 0.35f, 0.3f), 3); break;
            case AbilityKind.Cloak: Rise(to, new Color(0.5f, 1.3f, 1.6f), 5); break;
            case AbilityKind.Parasite: Beam(new Color(1.2f, 0.9f, 0.4f), 0.8f); Rise(to, Colors.White, 2, 0.4f, "page"); break;
            case AbilityKind.Broodling: Beam(new Color(0.9f, 0.5f, 1.4f), 1.2f); Rise(ground + Vector3.Up * 0.6f, Colors.White, 9, 1.1f, "page"); break;
            case AbilityKind.Ensnare: Splat(new Color(0.35f, 0.75f, 0.35f), new Color(0.7f, 1.1f, 0.4f)); break;
            case AbilityKind.Plague: Splat(new Color(0.6f, 0.12f, 0.2f), new Color(1, 0.35f, 0.3f)); break;
            case AbilityKind.Swarm: Splat(new Color(0.32f, 0.2f, 0.5f), new Color(0.55f, 0.4f, 0.75f)); break;
            case AbilityKind.Infest: Ring(new Color(0.7f, 0.35f, 1, 0.9f), 9, 1.2f); Rise(ground + Vector3.Up, new Color(1.1f, 0.6f, 1.6f), 12, 2.4f, "ink"); break;
            case AbilityKind.Consume: Beam(new Color(0.5f, 1.4f, 1.1f), 1f); Rise(to, new Color(0.5f, 1.4f, 1.1f), 5); break;
            case AbilityKind.Restore: Rise(to, new Color(1.2f, 1.2f, 1.2f), 5, 0.7f, "cog"); Ring(new Color(1, 1, 1, 0.7f), 1.8f); break;
            case AbilityKind.Blind: _puffs.Add(new Puff { At = to, Life = 0.35f, Size = 4, Color = new Color(1.6f, 1.6f, 1.6f, 1) }); Beam(new Color(1.5f, 1.5f, 1.3f), 1.4f, 0.2f); break;
            case AbilityKind.Lockdown:
                _live.Add(new Shot { From = from, To = to, Life = 0.25f, Size = 1, Arc = 0.5f, Spin = 2, Color = Colors.White, Pic = "padlock" });
                _live.Add(new Shot { From = to, To = to, Age = -0.25f, Life = 0.7f, Size = 1.5f, Color = Colors.White, Pic = "padlock" }); Ring(new Color(0.7f, 0.85f, 1.2f, 0.8f), 2.6f); break;
            case AbilityKind.Matrix: Beam(new Color(0.4f, 1.1f, 1.6f), 1f); break;
            case AbilityKind.Emp: Beam(new Color(0.6f, 0.8f, 1.8f), 1.2f); Ring(new Color(0.5f, 0.7f, 1.4f, 0.9f), r * 2.4f, 0.7f); for (int k = 0; k < 4; k++) Lightning(to + new Vector3((k - 1.5f) * r * 0.6f, 1.5f, 0), ground + new Vector3((k - 1.5f) * r * 0.9f, 0, 0), 0.6f, new Color(0.8f, 1, 1.9f)); break;
            case AbilityKind.Irradiate: Beam(new Color(0.6f, 1.6f, 0.4f), 1.2f, 0.45f); break;
            case AbilityKind.Yamato:
                Beam(new Color(1.9f, 0.7f, 0.3f), 5, 0.5f);
                _lasers.Add(new Beam { From = from, To = to, Life = 0.6f, Width = 2.6f, Color = new Color(1.8f, 1.5f, 0.7f) });
                Blast(to, 4.5f, 0.1f);
                break;
            case AbilityKind.Scan: Ring(new Color(1.2f, 1.1f, 0.6f, 0.8f), 20, 0.6f); break;
            case AbilityKind.Storm: Rise(from, new Color(1.4f, 0.8f, 1.4f), 5); Ring(new Color(0.8f, 0.9f, 1.5f, 0.8f), r * 3f, 0.4f); break;
            case AbilityKind.Hallucinate: Beam(new Color(0.7f, 1.1f, 1.8f), 0.8f); Rise(to, new Color(0.8f, 1.2f, 1.8f), 5, 1f, "star"); Ring(new Color(0.7f, 1f, 1.6f, 0.8f), 2.8f); break;
            case AbilityKind.Merge:
            {
                bool dark = e.Def.Id == "hooman_nightmare";
                Color one = dark ? new Color(1.5f, 0.3f, 0.5f) : new Color(0.5f, 1f, 1.8f), two = dark ? new Color(0.6f, 0.4f, 1.3f) : new Color(1.7f, 0.6f, 1.2f);
                Ring(one with { A = 0.9f }, 4f, 0.8f);
                for (int k = 0; k < 10; k++) _live.Add(new Shot { From = ground + new Vector3(Mathf.Cos(k * 0.63f) * 2, 0.3f, Mathf.Sin(k * 0.63f) * 1.8f), To = ground + Vector3.Up * 1.1f, Age = -k % 3 * 0.08f, Life = 0.55f, Size = 0.5f, Arc = 0.5f, Color = k % 2 == 0 ? one : two });
                break;
            }
            case AbilityKind.Feedback:   // its own energy goes off inside the target
                Beam(new Color(1.8f, 0.6f, 0.4f), 1f, 0.2f);
                for (int k = 0; k < 3; k++) Lightning(to + new Vector3(Mathf.Cos(k * 2.1f), 0.9f, Mathf.Sin(k * 2.1f)), to, 0.8f, k % 2 == 0 ? new Color(1.9f, 0.8f, 0.4f) : new Color(1.3f, 0.6f, 1.9f));
                Blast(to, 2.6f, 0.05f, new Color(1, 0.4f, 0.35f, 0.9f), new Color(1.3f, 1f, 0.8f, 1));
                break;
            case AbilityKind.MindControl:
                for (int k = 0; k < 3; k++) _lasers.Add(new Beam { From = from + Vector3.Up * (k - 1) * 0.2f, To = to, Age = -k * 0.08f, Life = 0.6f, Width = 1f, Color = new Color(1.9f, 0.3f, 0.5f) });
                for (int k = 0; k < 3; k++) _puffs.Add(new Puff { At = to, Age = -k * 0.16f, Life = 0.5f, Size = 2.8f, Color = new Color(1.5f, 0.3f, 0.6f, 0.7f) });
                _live.Add(new Shot { From = to + Vector3.Up * 0.8f, To = to + Vector3.Up * 1.6f, Life = 0.9f, Size = 1.3f, Color = new Color(1.4f, 0.5f, 0.6f), Pic = "eye" });
                break;
            case AbilityKind.Maelstrom:
                for (int k = 0; k < 7; k++) _live.Add(new Shot { From = from, To = ground + new Vector3(Mathf.Cos(k * 0.9f) * r * 0.7f, 0.4f, Mathf.Sin(k * 0.9f) * r * 0.7f), Age = -k * 0.03f, Life = 0.3f, Size = 0.7f, Arc = 1, Color = new Color(0.65f, 0.45f, 1.3f) });
                _puffs.Add(new Puff { At = ground, Age = -0.25f, Life = 1f, Size = r * 3f, Color = new Color(0.4f, 0.25f, 0.85f, 0.9f) });
                for (int k = 0; k < 6; k++) _live.Add(new Shot { From = ground + new Vector3(Mathf.Cos(k * 1.05f) * r * 0.8f, 0.3f, Mathf.Sin(k * 1.05f) * r * 0.8f), To = ground + new Vector3(Mathf.Cos(k * 1.05f) * r * 1.1f, 2f, Mathf.Sin(k * 1.05f) * r * 0.9f), Age = -0.28f - k % 3 * 0.12f, Life = 0.9f, Size = 1, Color = Colors.White, Pic = "sleep", Frame = k });
                break;
            case AbilityKind.Web:   // a big die comes rolling, and it is a one
                _live.Add(new Shot { From = from, To = ground + Vector3.Up * 0.4f, Life = 0.45f, Size = 2.2f, Arc = 2, Spin = 3, Color = Colors.White, Pic = "dice", Frame = Loop });
                _puffs.Add(new Puff { At = ground, Age = -0.42f, Life = 0.6f, Size = r * 2.6f, Color = new Color(1, 0.35f, 0.35f, 0.9f) });
                break;
            case AbilityKind.Recall:
                Ring(new Color(0.5f, 0.85f, 1.6f, 0.9f), r * 3f, 0.9f);
                Rise(from, new Color(0.7f, 1.2f, 1.8f), 5);
                break;
            case AbilityKind.Stasis:
                Beam(new Color(0.6f, 1f, 1.9f), 1.4f);
                _puffs.Add(new Puff { At = ground, Life = 0.9f, Size = r * 3f, Color = new Color(0.55f, 0.85f, 1.5f, 1) });
                _live.Add(new Shot { From = ground + Vector3.Up * 1.4f, To = ground + Vector3.Up * 1.4f, Life = 1.1f, Size = 2.6f, Color = Colors.White, Pic = "clock", Frame = 0 });
                for (int k = 0; k < 12; k++) _live.Add(new Shot { From = ground + Vector3.Up * 0.3f, To = ground + new Vector3(Mathf.Cos(k * 0.52f) * r * 1.2f, 0.3f, Mathf.Sin(k * 0.52f) * r * 1.2f), Life = 0.5f, Size = 0.4f, Color = new Color(0.8f, 1.2f, 1.8f) });
                break;
            case AbilityKind.Recharge: Ring(new Color(0.4f, 1.1f, 1.4f, 0.8f), 8, 0.6f); Rise(from, new Color(0.6f, 1.4f, 1.6f), 7, 0.9f, "star"); break;
        }
    }

    private void Lightning(Vector3 a, Vector3 b, float width, Color c)
    {
        Vector3 last = a, side = new(0, 1, 0);
        for (int k = 1; k <= 5; k++)
        {
            Vector3 next = a.Lerp(b, k / 5f) + (k == 5 ? Vector3.Zero : side * (GD.Randf() - 0.5f) * 1.3f + new Vector3((GD.Randf() - 0.5f) * 0.5f, 0, 0));
            _lasers.Add(new Beam { From = last, To = next, Life = 0.2f, Width = width, Color = c });
            last = next;
        }
    }

    /// <summary>Buildings appear when first seen and stay as last seen until their spot is looked at again.</summary>
    private void SyncStatics()
    {
        for (int i = 0; i < Sim.SlotCount; i++)
        {
            Entity e = Sim.Entities[i];
            if (!e.Alive || e.Roams || !Visible_(e)) continue;
            if (_statics.TryGetValue(e.Id, out StaticView? v) && (v.Def != e.Def || v.Footprint.Position != new Vector2I(e.CellX, e.CellY))) { Forget(v); v = null; }   // it was upgraded, or it has flown here
            if (v == null)
            {
                var spot = new Rect2I(e.CellX, e.CellY, e.Def.Width, e.Def.Height);
                // Something else is there now, for example a refinery on a spring.
                foreach (StaticView old in _statics.Values.Where(o => o.Footprint.Intersects(spot)).ToArray()) Forget(old);
                _statics[e.Id] = v = new StaticView(e.Id, e.Owner, e.Def, spot, At(e.Pos), Shade(e.Def, e.Pos));
                Terrain.SetBuilt(spot, true);
                if (!e.Complete && e.Progress < 24) Sound.Placed(main, e.Def, v.At);
            }
            // Upgrades grow like new buildings, but a base never sinks back to its foundations.
            EntityDef looks = e.MorphTo == 0 ? e.Def : main.Data.Entities[e.MorphTo];
            StaticArt art = _staticArt[v.Looks = looks.Index];
            v.Stage = e.MorphTo != 0 ? looks.IsHq ? art.Stages - 1 : Math.Min(art.Stages - 1, e.MorphProgress * art.Stages / looks.BuildTicks)
                : e.Complete ? -1 : Math.Min(art.Stages - 1, e.Progress * art.Stages / e.Def.BuildTicks);
            int full = Sim.Map.Endless ? GameSim.EndlessAmount : e.Def.Amount;
            v.Row = e.Def.IsGeyser ? e.Amount > 0 ? 0 : 1
                : e.IsResource ? (e.CellX * 7 + e.CellY * 3) % (art.Variants / 3) * 3 + (e.Amount * 3 > full * 2 ? 0 : e.Amount * 3 > full ? 1 : 2) : 0;
            v.Shadow.Scale = new Vector3(1, v.Stage < 0 ? 1 : (v.Stage + 1f) / (art.Stages + 1), 1);
            if (Landing(e)) v.Shadow.Visible = false;
        }
        foreach (StaticView v in _statics.Values.ToArray())
            if ((Sim.Get(v.Id) is not { Aloft: false } now || v.Footprint.Position != new Vector2I(now.CellX, now.CellY)) && (main.Demo || Sim.Players[main.Human].Vision[(int)v.At.Z * N + (int)v.At.X] == 2)) Forget(v);
    }

    private void Forget(StaticView v)
    {
        v.Shadow.QueueFree();
        Terrain.SetBuilt(v.Footprint, false);
        _statics.Remove(v.Id);
    }

    /// <summary>The sprites cast no shadow themselves, so an invisible block does it for them.</summary>
    private Node3D Shade(EntityDef def, FixVec2 pos)
    {
        float w = def.Width, d = def.Height, high = def.IsGeyser ? 0.5f : def.Kind == EntityKind.Resource ? 0.9f : 0.7f + w * 0.45f;
        var root = new Node3D { Position = At(pos) };
        root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(w * 0.86f, high, d * 0.8f) }, Position = new Vector3(0, high / 2, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly });
        AddChild(root);
        return root;
    }

    /// <summary>Does higher ground or a tree in front of this place hide whoever stands there? From this height up: 0.5 is the middle of a small unit, 0.1 its feet.</summary>
    public bool Covered(FixVec2 pos, float from = 0.5f)
    {
        Vector3 p = At(pos);
        for (float d = 0.25f; d <= 4; d += 0.25f) if (Terrain.HeightAt(p.X, p.Z + d) > p.Y + from + d * ToCamera.Y / ToCamera.Z) return true;
        foreach (var (foot, wide, tall) in Terrain.Trees)
            if (foot.Z > p.Z && Mathf.Abs(foot.X - p.X) < wide * 0.42f && p.Y + from + (foot.Z - p.Z) * ToCamera.Y / ToCamera.Z is var line && line > foot.Y && line < foot.Y + tall * 0.95f) return true;
        return false;
    }

    /// <summary>Is this picture flying around somewhere? For the self-test.</summary>
    public bool Flies(string pic) => _live.Any(s => s.Pic == pic);
    public bool Knows(Entity e) => _statics.ContainsKey(e.Id);

    private void DrawStatics(float dt)
    {
        foreach (StaticView v in _statics.Values)
        {
            if (!InView(new Vector2(v.At.X, v.At.Z))) continue;
            StaticArt art = _staticArt[v.Looks];
            float flash = 0;
            if (Sim.Get(v.Id) is { IsBuilding: true } e)
            {
                if (e.Def == v.Def && Landing(e)) continue;   // DrawCarried does it until it is down
                _hit[e.Slot] = Mathf.Max(0, _hit[e.Slot] - dt * 6);
                _shell[e.Slot] = Mathf.Max(0, _shell[e.Slot] - dt * 4);
                flash = _hit[e.Slot] * 0.25f;
                if (e.Unpowered && v.Stage < 0) flash = -0.5f;   // out of power: grey and dark
            }
            int frame = v.Stage >= 0 ? art.Frames + v.Stage : flash < 0 ? 0 : (int)(_clock * (art.Frames > 4 ? 7 : 3.5f) + v.Id * 0.7f) % art.Frames;
            if (art.Strike > 0 && v.Stage < 0 && Sim.Get(v.Id) is { Complete: true } fighter && StrikeFrame(fighter, dt) is var strike and >= 0) frame = art.Frames + art.Stages + strike;
            Upright(v.At, art, out Vector3 at, out Vector3 right, out Vector3 up);
            _staticBatches[v.Looks].Add(at, right, up, new Color(v.At.X / 128, v.At.Z / 128, 0), frame, flash, v.Row, Side(v.Owner));
        }
    }

    /// <summary>The Abyss Tentacle dives while it aims, stays under the ground while its claw is at the target, and comes back. -1: at rest.</summary>
    private int StrikeFrame(Entity e, float dt)
    {
        float since = _struck[e.Slot] += dt;
        if (e.Windup == 0 && since < 0) since = _struck[e.Slot] = 100;   // the target got away
        if (e.Windup > 0 && since >= 0) { _struck[e.Slot] = -10; Sound.Dives(main, At(e.Pos)); }
        if (e.Windup > 0) return Mathf.Clamp((int)((1 - (e.Windup - main.Alpha) / (e.Def.Weapon!.Windup + 1f)) * 3), 0, 2);
        return since switch { < 0.07f => 3, < 0.42f => 4, < 0.54f => 5, < 0.66f => 6, _ => -1 };
    }

    /// <summary>The picture stands on the front edge of the footprint, so it covers what is behind the building and
    /// never what is in front of it.</summary>
    private void Upright(Vector3 ground, StaticArt art, out Vector3 at, out Vector3 right, out Vector3 up, float size = 1)
    {
        float w = art.W / ArtPixels * size, h = art.H / ArtPixels * Tall * size, below = art.Below / ArtPixels * Tall * size;
        at = Snap(ground) + ToCamera * (below / ToCamera.Y + 0.05f) + Vector3.Up * (h / 2 - below);
        right = new Vector3(w, 0, 0);
        up = new Vector3(0, h, 0);
    }

    /// <summary>The building or resource whose picture is under a screen position. The one in front wins.</summary>
    public Entity? StaticAt(Vector2 screen)
    {
        StaticView? best = null;
        foreach (StaticView v in _statics.Values)
        {
            StaticArt art = _staticArt[v.Looks];
            Vector2 d = (screen - ToScreen(v.At)) / ScreenScale * ArtPixels;   // art pixels right of and below the footprint's centre
            if (!Covers(art, v.Def, d)) continue;
            if (best == null || v.Footprint.End.Y > best.Footprint.End.Y) best = v;
        }
        return best == null ? null : Sim.Get(best.Id);
    }

    private static bool Covers(StaticArt art, EntityDef def, Vector2 d) => Mathf.Abs(d.X) <= def.Width * ArtPixels / 2 && d.Y <= art.Below - 3 && d.Y >= art.Below - art.H * 0.92f;

    /// <summary>Is the picture of this flying building under a screen position?</summary>
    public bool Covers(Entity b, Vector2 screen) => Covers(_staticArt[b.Def.Lands], b.Def, (screen - ToScreen(Stand(b, main.Alpha))) / ScreenScale * ArtPixels);

    // ---- Per frame ----

    /// <summary>For Main.Stress: milliseconds spent below.</summary>
    public double DrawTime;

    public override void _Process(double delta)
    {
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        // Nobody walks on the spot while the match is held, and a replay that runs faster is drawn faster. What still flies when a match ends may land.
        float real = (float)delta, dt = real * main.Pace, effects = main.Paused || main.Held ? 0 : Mathf.Max(real, dt);
        if (_lastPort != PortSize) { _lastPort = PortSize; Pan(Vector2.Zero); }
        _clock += dt;
        // Tall pictures and flyers reach into the screen from below its lower edge.
        Vector2 half = new Vector2(PortSize.X, PortSize.Y / ToCamera.Y) / ZoomSteps[_zoom] / 2, middle = new(Camera.Position.X, Camera.Position.Z - Camera.Position.Y / Mathf.Tan(Mathf.DegToRad(Pitch)));
        _inView = new Rect2(middle - half, half * 2).GrowIndividual(5, 8, 5, 14);
        UpdateFog(real);
        UpdateCreep(real);
        _markers.Begin(); _spread.Begin(); _bars.Begin(); _shots.Begin(); _beams.Begin(); _pictures.Begin(); _claw.Begin();
        foreach (Batch b in _unitBatches.Values) b.Begin();
        foreach (Batch b in _hiddenBatches.Values) b.Begin();
        foreach (Batch b in _staticBatches.Values) b.Begin();
        _larva.Begin(); _egg.Begin(); _mound.Begin(); _porter.Begin();
        foreach (Batch b in _boxes) b.Begin();
        DrawStatics(dt);
        DrawGhost();

        for (int i = 0; i < Sim.SlotCount; i++)
        {
            Entity e = Sim.Entities[i];
            if (!e.Alive || e.IsResource) continue;
            if (_slotId[i] != e.Id) Meet(e);
            if (e.Inside || !InView(e) || !Visible_(e)) continue;
            bool selected = main.Control.IsSelected(e.Id);
            if (e.IsBuilding && main.Control.MarkOn(e) is { } blink) Blink(At(e.Pos), e.Def.Width * 1.75f, (e.Def.Width + e.Def.Height) * 0.875f, blink);
            Color team = main.ColorOf(e.Owner);
            if (e.Def.IsPet) DrawPet(e, selected, dt);
            else if (e.IsUnit) DrawUnit(e, team, selected, dt);
            else if (e.Aloft || Landing(e)) DrawCarried(e, team, selected, dt);
            else DrawBuildingOverlay(e, team, selected);
        }

        if (Sim.Get(main.Control.Marked) is { IsResource: true } resource && main.Control.MarkOn(resource) is { } c)
            Blink(At(resource.Pos) + ToCamera * 3, resource.Def.Width * 1.7f, (resource.Def.Width + resource.Def.Height) * 0.8f, c);
        foreach (int id in main.Control.Selection)
            if (Sim.Get(id) is { IsBuilding: true } b && b.Owner == main.Human && b.Def.Trains.Length > 0) DrawRally(b);
        DrawZones();
        DrawCamps();
        DrawSkills();
        main.Control.DrawMarkers(_markers, real);
        DrawEffects(effects);
        DrawFlashes(effects);

        _markers.End(); _spread.End(); _bars.End(); _shots.End(); _beams.End(); _pictures.End(); _claw.End();
        foreach (Batch b in _unitBatches.Values) b.End();
        foreach (Batch b in _hiddenBatches.Values) b.End();
        foreach (Batch b in _staticBatches.Values) b.End();
        _larva.End(); _egg.End(); _mound.End(); _porter.End();
        foreach (Batch b in _boxes) b.End();
        DrawTime += System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }

    private const int Folds = 64;

    /// <summary>A wide disc or ring that follows the ground over ramps and edges. The small markers are simply flat.</summary>
    public void Spread(Vector3 at, float wide, Color c, float ring = 0, float lift = 0.07f) => _spread.Add(at, new Vector3(wide, 0, 0), new Vector3(0, 0, -wide), c, ring, lift);

    /// <summary>One flash of the ring around what an order was aimed at. Rings of resources are pulled towards the camera, or the patches in front would hide them.</summary>
    private void Blink(Vector3 at, float wide, float deep, Color c)
    {
        _markers.Add(at + Vector3.Up * 0.07f, new Vector3(wide, 0, 0), new Vector3(0, 0, -deep), c with { A = 0.3f });
        _markers.Add(at + Vector3.Up * 0.08f, new Vector3(wide, 0, 0), new Vector3(0, 0, -deep), c, 1);
    }

    /// <summary>Faint dashes from a building to where its new units go, green, and to where its new workers go to work, yellow.</summary>
    private void DrawRally(Entity b)
    {
        if (b.HasRally)
        {
            Color c = new(0.45f, 1, 0.55f);
            Dashes(b, At(b.Rally), c);
            _markers.Add(At(b.Rally) + Vector3.Up * 0.05f, new Vector3(1.2f, 0, 0), new Vector3(0, 0, -1.2f), c, 1);
        }
        if (Sim.Get(b.RallyTarget) is { } work)
        {
            Color c = new(1, 0.9f, 0.4f);
            Dashes(b, At(work.Pos), c);
            _markers.Add(At(work.Pos) + Vector3.Up * 0.05f + ToCamera * 3, new Vector3(work.Def.Width * 1.6f, 0, 0), new Vector3(0, 0, -(work.Def.Width + work.Def.Height) * 0.75f), c with { A = 0.7f }, 1);
        }
    }

    private void Dashes(Entity b, Vector3 to, Color c)
    {
        const float Step = 1.1f, Dash = 0.6f;
        Vector3 from = At(b.Pos);
        var way = new Vector2(to.X - from.X, to.Z - from.Z);
        float length = way.Length();
        if (length < 0.5f) return;
        way /= length;
        // From the edge of the building, creeping towards the goal
        float edge = Mathf.Min(b.Def.Width / 2f / Mathf.Max(0.01f, Mathf.Abs(way.X)), b.Def.Height / 2f / Mathf.Max(0.01f, Mathf.Abs(way.Y)));
        for (float s = edge + _clock * 0.8f % Step - Step; s < length - 0.4f; s += Step)
        {
            float a = Mathf.Max(s, edge), z = Mathf.Min(s + Dash, length - 0.4f);
            if (z - a > 0.05f) Line(Spot(a), Spot(z), 0.16f, c with { A = 0.6f });
        }
        Vector3 Spot(float s)
        {
            float x = from.X + way.X * s, z = from.Z + way.Y * s;
            return new Vector3(x, Mathf.Max(Terrain.HeightAt(x, z), Terrain.WaterLevel) + 0.08f, z);
        }
    }

    /// <summary>First sight of a unit in this slot.</summary>
    private void Meet(Entity e)
    {
        int i = e.Slot;
        _slotId[i] = e.Id;
        _attack[i] = _hit[i] = _shell[i] = 0;
        _struck[i] = 100;
        (_born[i], _starry[i], _lift[i], _flew[i]) = (_clock, 0, 0, e.Def.Flying);
        _direction[i] = Lines ? Across(e) : e.Pos.X.Raw >> 16 < N / 2 ? 1 : 3;   // towards the middle, face to the camera, until it sees an enemy
        (_foe[i], _looked[i]) = (0, -100);
        _altitude[i] = e.Def.Flying ? AirFloor(At(e.Pos)) : At(e.Pos).Y;
        _raised[i] = e.IsBuilding ? Carried(e).Up : 0;
        (_pace[i], _drift[i], _walks[i], _stride[i], _keep[i], _rest[i]) = (default, default, false, i * 0.7f, 0, 0);
        (_went[i], _shuffles[i], _shown[i], _off[i], _lasted[i], _calm[i], _swing[i]) = (false, false, Flat(e.Pos), default, 1, 1, 0);
    }

    /// <summary>Turns to one of 8 directions. The margin keeps units from flickering between two of them.</summary>
    private void Turn(int slot, FixVec2 to, float margin = 30)
    {
        float angle = Mathf.RadToDeg(Mathf.Atan2(to.Y.Raw, to.X.Raw));
        if (Mathf.Abs(Mathf.Wrap(angle - _direction[slot] * 45, -180, 180)) > margin) _direction[slot] = Mathf.PosMod(Mathf.RoundToInt(angle / 45), 8);
    }

    /// <summary>The direction a unit is drawn in, from right (0) and on with the clock.</summary>
    public int Direction(Entity e) => _direction[e.Slot];

    /// <summary>Two lines face each other, as behind the menu: the first player on the left, the second on the right. Whoever has nobody to fight looks straight across.</summary>
    public bool Lines;
    private static int Across(Entity e) => e.Owner == 0 ? 0 : 4;

    /// <summary>Nothing to do, but an enemy close by: keeps its face to the nearest one.</summary>
    private void Watches(Entity e)
    {
        int i = e.Slot;
        if (Lines) { if (_keep[i] <= 0 && _direction[i] != Across(e)) (_direction[i], _keep[i]) = (Across(e), 0.35f); return; }
        if (e.Owner < 0 || e.Burrowed || e.Order.Type is not (OrderType.None or OrderType.Hold)) return;
        if (Sim.Tick < _looked[i] || Sim.Tick - _looked[i] >= 6)
        {
            _looked[i] = Sim.Tick;
            long best = (long)e.Def.Sight * e.Def.Sight << 16;
            _foe[i] = 0;
            for (int k = 0; k < Sim.SlotCount; k++)
            {
                Entity o = Sim.Entities[k];
                if (!o.Alive || !o.IsUnit || o.Inside || !Sim.Fights(e.Owner, o)) continue;
                long far = (o.Pos - e.Pos).LengthSquared.Raw;
                if (far >= best || !Visible_(o) || !Sim.IsVisible(e.Owner, o)) continue;   // it gives nobody away that the player does not see
                (best, _foe[i]) = (far, o.Id);
            }
        }
        if (_keep[i] > 0 || Sim.Get(_foe[i]) is not { } foe) return;
        int before = _direction[i];
        Turn(i, foe.Pos - e.Pos, 50);
        if (_direction[i] != before) _keep[i] = 0.35f;
    }

    private static Vector2 Flat(FixVec2 p) => new(p.X.Raw / 65536f, p.Y.Raw / 65536f);
    private static float Usual(Entity e) => Mathf.Max(0.3f, e.Def.SpeedPerTick.Raw / 65536f * GameSim.TicksPerSecond);

    /// <summary>In a crowd everybody is pushed a little all the time. Whoever has nowhere to go is drawn standing still until it is this far from
    /// where it should be, and then takes a step.</summary>
    private const float Nudge = 0.22f;

    /// <summary>Finds the place where a unit is drawn. Returns whether it wants to go somewhere by itself.</summary>
    private bool Settle(Entity e, float dt)
    {
        int i = e.Slot;
        Vector2 real = Flat(e.PrevPos).Lerp(Flat(e.Pos), main.Alpha), gap = real - _shown[i];
        if (e.Def.Flying || e.Def.IsShot || e.Def.IsLaunched || gap.Length() > 1.5f) (_shown[i], gap) = (real, default);   // drifting is natural in the air
        // A worker at a building is pushed off by the others and steps up again: not worth walking for
        bool wants = (e.Step.X.Raw | e.Step.Y.Raw) != 0 && (!Busy(e) || _walks[i] || gap.Length() > Nudge);
        if (wants)
        {
            _shuffles[i] = false;
            _off[i] *= Mathf.Exp(-dt * 8);
            _shown[i] = real + _off[i];
            return true;
        }
        bool ready = _walks[i] || _lasted[i] > 0.15f || gap.Length() > Nudge * 2;   // and not one step right after the other
        _shuffles[i] = gap.Length() > (_shuffles[i] ? 0.03f : ready ? Nudge : 1) || _shuffles[i] && _drift[i].Length() > 0.2f * Usual(e);
        if (_shuffles[i]) _shown[i] += gap.LimitLength(dt * Mathf.Max(Usual(e) * 0.5f, gap.Length() * 5));
        _shown[i] = real + (_shown[i] - real).LimitLength(0.6f);
        _off[i] = _shown[i] - real;
        return false;
    }

    private static bool Busy(Entity e) => e.MineTimer > 0 || e.Order.Type is OrderType.Build or OrderType.Repair && e.Order.Target != 0;

    /// <summary>Do its legs move? As fast as it gets on; not when it is stuck for a while, and not when others only push it.</summary>
    private bool Walks(Entity e, bool wants, float dt)
    {
        int i = e.Slot;
        bool before = _walks[i];
        Vector2 speed = (Flat(e.Pos) - Flat(e.PrevPos)) * GameSim.TicksPerSecond;
        _pace[i] = _pace[i].Lerp(speed, 1 - Mathf.Exp(-dt * 12));
        _drift[i] = _drift[i].Lerp(speed, 1 - Mathf.Exp(-dt * 5));   // two who press against each other tremble but do not get anywhere
        float share = _pace[i].Length() / Usual(e), gain = _drift[i].Length() / Usual(e);
        if (wants)
        {
            _rest[i] = gain > 0.2f || !_went[i] ? 0.3f : _rest[i] - dt;
            _walks[i] = _walks[i] ? _rest[i] > 0 : gain > 0.25f || !_went[i];
        }
        else
        {
            // Turning around on the spot is no reason to stand still in between
            if (_went[i]) _rest[i] = _walks[i] ? Pause(e) : 0;
            _rest[i] -= dt;
            _walks[i] = _shuffles[i] || _walks[i] && (_rest[i] > 0 || _lasted[i] < 0.2f);   // no half steps
        }
        _went[i] = wants;
        _lasted[i] = _walks[i] == before ? _lasted[i] + dt : 0;
        if (_walks[i]) _stride[i] = (_stride[i] + dt * 9 * Mathf.Clamp(share, 0.5f, 1.4f)) % 1000;
        return _walks[i];
    }

    /// <summary>Goes after enemies or patients of its own choice, and may think better of it in the next moment.</summary>
    private static bool Fights(Entity e) => !e.Def.IsWorker && (e.Target != 0 || e.Def.Heal > Fix.Zero || e.Order.Type is OrderType.AttackMove or OrderType.Attack or OrderType.Patrol);

    /// <summary>How long the legs go on after the last step. Somebody who finds a mine taken looks for another one every 8 ticks: when that is
    /// about to happen it just keeps going, otherwise it stands and waits.</summary>
    private float Pause(Entity e)
    {
        if (Fights(e)) return 0.25f;   // the next one to go for is not far
        if (e.Order.Type != OrderType.Gather || e.Carry > 0 || e.MineTimer > 0 || Sim.Get(e.Order.Target) is not { Def.IsRefinery: false } mine || GameSim.EdgeDistance(e, mine) > Fix.FromMilli(300)) return 0.1f;
        int left = (8 - (Sim.Tick + e.Slot) % 8) % 8;
        return left > 3 ? 0 : (left + 2.5f) / GameSim.TicksPerSecond;
    }

    /// <summary>Turns to where it wants to go: at once around a corner, after a moment for a small change of course.</summary>
    private void Follow(int slot, Vector2 way, bool hesitates, float dt)
    {
        float angle = Mathf.RadToDeg(way.Angle()), off = Mathf.Abs(Mathf.Wrap(angle - _direction[slot] * 45, -180, 180));
        _swing[slot] = off < 80 ? 0 : _swing[slot] + dt;
        if (off < 80 ? off < 32 || _keep[slot] > 0 : hesitates && _swing[slot] < (_keep[slot] > -0.1f ? 0.15f : 0.04f)) return;
        _direction[slot] = Mathf.PosMod(Mathf.RoundToInt(angle / 45), 8);
        (_keep[slot], _swing[slot]) = (0.25f, 0);
    }

    /// <summary>Pushed away by others: looks where it is going, but not left and right with every push.</summary>
    private void Yield(int slot, Vector2 way)
    {
        float angle = Mathf.RadToDeg(way.Angle());
        if (_keep[slot] > 0 || _calm[slot] < 0.25f || Mathf.Abs(Mathf.Wrap(angle - _direction[slot] * 45, -180, 180)) < 50) return;
        _direction[slot] = Mathf.PosMod(Mathf.RoundToInt(angle / 45), 8);
        _keep[slot] = 0.35f;
    }

    /// <summary>The ground below the feet of a unit, as it is drawn.</summary>
    private Vector3 Ground(Entity e, float alpha)
    {
        Vector3 p = At(e.PrevPos).Lerp(At(e.Pos), alpha);
        if (!e.IsUnit || _slotId[e.Slot] != e.Id || _off[e.Slot] == default) return p;
        float x = p.X + _off[e.Slot].X, z = p.Z + _off[e.Slot].Y;
        return new Vector3(x, p.Y + Terrain.HeightAt(x, z) - Terrain.HeightAt(p.X, p.Z), z);
    }

    private static readonly Vector3 ToCamera = new(0, Mathf.Sin(Mathf.DegToRad(Pitch)), Mathf.Cos(Mathf.DegToRad(Pitch)));

    /// <summary>Where the unit's feet are drawn. Flyers glide over cliffs and bob gently.</summary>
    private Vector3 Stand(Entity e, float alpha)
    {
        Vector3 p = Ground(e, alpha);
        float up = e.IsBuilding ? Carried(e).Up : e.Def.Flying ? 1 : 0;
        if (up > 0) p.Y = Mathf.Lerp(p.Y, _altitude[e.Slot] + FlyHeight + (e.Stasis > 0 ? 0 : 0.24f * Mathf.Sin(_clock * 2.4f + e.Slot * 1.7f)), up);
        if (e.IsUnit) p.Y += _lift[e.Slot];
        return p;
    }

    /// <summary>Middle of what is drawn, for clicking and as the target of shots.</summary>
    public Vector3 Center(Entity e)
    {
        if (!e.IsUnit) return e.IsBuilding ? Stand(e, main.Alpha) + Vector3.Up * 1.2f : At(e.Pos);
        if (e.Def.IsPet) return Stand(e, main.Alpha) + Vector3.Up * (_petHeight[e.Def.Index] * 0.45f);
        UnitArt art = _art[e.Def.Index];
        return Stand(e, main.Alpha) + Vector3.Up * ((art.H * 0.45f - art.Below) / ArtPixels * Tall);
    }

    /// <summary>How far from Center a click still counts, in cells.</summary>
    public float ClickRadius(Entity e) => e.Def.IsPet ? PetClick(e) : Mathf.Max(e.Def.Radius.Raw / 65536f * 2, (_art[e.Def.Index].W + _art[e.Def.Index].H) / 2 / ArtPixels * 0.45f);

    private Vector3 Muzzle(Entity e)
    {
        if (e.IsBuilding) return At(e.Pos) + Vector3.Up * (_staticArt[e.Def.Index].H * 0.5f / ArtPixels * Tall);
        if (e.Container != 0) return At(e.Pos) + Vector3.Up * 0.8f;   // through a slit of the bunker
        Vector2 m = _art[e.Def.Index].Muzzle[_direction[e.Slot]] / ArtPixels;
        return Stand(e, main.Alpha) + new Vector3(m.X, m.Y * Tall, 0);
    }

    /// <summary>Moves a point to the closest whole screen pixel, so sprites are never resampled.</summary>
    private Vector3 Snap(Vector3 p)
    {
        float pixel = 1 / ZoomSteps[_zoom], oddX = PortSize.X % 2 * 0.5f, oddY = PortSize.Y % 2 * 0.5f, cos = 1 / Tall, sin = ToCamera.Y;
        float x = (p.X - Camera.Position.X) / pixel, y = ((p.Y - Camera.Position.Y) * cos - (p.Z - Camera.Position.Z) * sin) / pixel;
        p.X += (Mathf.Round(x - oddX) + oddX - x) * pixel;
        p.Y += (Mathf.Round(y - oddY) + oddY - y) * pixel * Tall;
        return p;
    }

    /// <summary>Ink clouds, searchlights and missiles on their way.</summary>
    private void DrawZones()
    {
        foreach (Zone z in Sim.Zones)
        {
            Vector3 at = At(z.Pos);
            float r = z.Radius.Raw / 65536f, age = Mathf.Min(1, z.Left / 24f);
            bool seen = main.Demo || z.Owner == main.Human || Sim.Players[main.Human].Vision[Sim.CellOf(z.Pos)] == 2;
            if (z.Type == ZoneType.Swarm && seen)
            {
                Spread(at, r * 2.1f, new Color(0.12f, 0.06f, 0.2f, 0.45f * age));
                for (int k = 0; k < 26; k++)
                {
                    float a = k * 2.4f + _clock * (k % 2 == 0 ? 0.25f : -0.2f), d = r * 0.92f * Mathf.Sqrt((k + 0.5f) / 26), size = 1.7f + 0.35f * Mathf.Sin(_clock * 1.7f + k * 1.3f);
                    Vector3 p = at + new Vector3(Mathf.Cos(a) * d, 0.55f + 0.35f * Mathf.Sin(_clock + k), Mathf.Sin(a) * d);
                    Color c = (k % 3) switch { 0 => new Color(0.17f, 0.11f, 0.27f), 1 => new Color(0.30f, 0.20f, 0.46f), _ => new Color(0.46f, 0.34f, 0.64f) };
                    _shots.Add(p + ToCamera * 6, new Vector3(size, 0, 0), new Vector3(0, size * 0.72f * Tall, 0), c with { A = 0.50f * age });
                }
            }
            else if (z.Type == ZoneType.Storm && seen && InView(new Vector2(at.X, at.Z)))
            {
                // A small dark cloud from which hope pours down in blue and pink
                Spread(at, r * 2.3f, new Color(0.16f, 0.12f, 0.4f, 0.5f * age));
                int beat = (int)(_clock * 16);
                for (int k = 0; k < 5; k++)
                {
                    uint h = Mix(beat * 7 + k * 131 + z.Pos.X.Raw.GetHashCode());
                    float a = (h & 255) / 255f * Mathf.Tau, d = r * Mathf.Sqrt((h >> 8 & 255) / 255f), lean = ((h >> 16 & 255) / 255f - 0.5f) * 1.2f;
                    Vector3 foot = at + new Vector3(Mathf.Cos(a) * d, 0.1f, Mathf.Sin(a) * d), knee = foot + new Vector3(lean, 1.1f, 0), top = foot + new Vector3(lean * 0.2f, 2.5f, 0);
                    Color c = (k % 3) switch { 0 => new Color(0.55f, 1.1f, 2f), 1 => new Color(2f, 0.7f, 1.4f), _ => new Color(1.7f, 1.7f, 2f) };
                    foreach ((Vector3 p, Vector3 q) in new[] { (top, knee), (knee, foot) }) { Line(p + ToCamera * 8, q + ToCamera * 8, 0.24f, c with { A = 0.35f }); Line(p + ToCamera * 8, q + ToCamera * 8, 0.09f, c); }
                    _shots.Add(foot + ToCamera * 8, new Vector3(0.8f, 0, 0), new Vector3(0, 0.6f * Tall, 0), c with { A = 0.5f });
                }
                for (int k = 0; k < 9; k++)
                {
                    float a = k * 2.4f + _clock * 0.8f, d = r * 0.8f * Mathf.Sqrt((k + 0.5f) / 9), size = 1.5f + 0.2f * Mathf.Sin(_clock * 3 + k);
                    _shots.Add(at + new Vector3(Mathf.Cos(a) * d, 2.7f + 0.2f * Mathf.Sin(k * 1.7f), Mathf.Sin(a) * d * 0.6f) + ToCamera * 9, new Vector3(size, 0, 0), new Vector3(0, size * 0.6f * Tall, 0), (k % 3 == 0 ? new Color(0.62f, 0.55f, 0.85f) : new Color(0.36f, 0.32f, 0.6f)) with { A = 0.7f * age });
                }
            }
            else if (z.Type == ZoneType.Web && seen && InView(new Vector2(at.X, at.Z)))
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(_clock * 4);
                Spread(at, r * 2.1f, new Color(0.9f, 0.12f, 0.2f, (0.28f + 0.08f * pulse) * age));
                Spread(at, r * 2.1f, new Color(1.4f, 0.4f, 0.4f, 0.8f * age), 1);
                for (int k = 0; k < 7; k++)
                {
                    float a = k * 0.9f + _clock * 0.5f, d = k == 0 ? 0 : r * 0.82f, hop = Mathf.Abs(Mathf.Sin(_clock * 3.2f + k * 1.3f));
                    Show("dice", at + new Vector3(Mathf.Cos(a) * d, 0.35f + hop * 0.5f, Mathf.Sin(a) * d) + ToCamera * 4, k == 0 ? 1.5f : 0.8f, k == 0 ? 1 : (int)(_clock * 3 + k), Colors.White with { A = age });
                }
            }
            else if (z.Type == ZoneType.Recall)
            {
                Rewinds(at);
                if (Sim.Get(z.Caller) is { } caller && Visible_(caller)) Rewinds(At(caller.Pos));

                void Rewinds(Vector3 spot)
                {
                    if (!InView(new Vector2(spot.X, spot.Z)) || !main.Demo && Sim.Players[main.Human].Vision[(int)spot.Z * N + (int)spot.X] != 2) return;
                    Spread(spot, r * 2.2f, new Color(0.3f, 0.6f, 1.3f, 0.45f));
                    for (int k = 0; k < 3; k++) { float s = 1 - (_clock * 1.6f + k / 3f) % 1; Spread(spot, r * 2.4f * s, new Color(0.7f, 1.1f, 1.8f, 0.8f), 1); }
                    Show("clock", spot + Vector3.Up * 1.6f + ToCamera * 10, 2.2f, (int)(_clock * 12), Colors.White);
                }
            }
            else if (z.Type == ZoneType.Scan && (main.Demo || z.Owner == main.Human))
            {
                float pulse = 0.10f + 0.03f * Mathf.Sin(_clock * 5);
                Spread(at, r * 2, new Color(1, 0.95f, 0.55f, pulse * age));
                Spread(at, r * 2, new Color(1, 0.95f, 0.6f, 0.5f * age), 1);
            }
            else if (z.Type == ZoneType.Nuke)
            {
                float blink = 0.5f + 0.5f * Mathf.Sin(_clock * 12), size = 1.2f + blink * 0.5f;
                if (seen) _markers.Add(at + Vector3.Up * 0.09f, new Vector3(size, 0, 0), new Vector3(0, 0, -size), new Color(1.6f, 0.2f, 0.15f, 0.9f), 1);
                if (seen) _markers.Add(at + Vector3.Up * 0.09f, new Vector3(0.4f, 0, 0), new Vector3(0, 0, -0.4f), new Color(1.8f, 0.3f, 0.2f, 0.9f));
                float left = (z.Left - main.Alpha) / GameSim.TicksPerSecond;
                if (z.Owner == main.Human || main.Demo) Spread(at, r * 2, new Color(1, 0.3f, 0.25f, 0.6f), 1);
                if (left > 1.4f || !seen) continue;
                UnitArt art = _art[_verdict];
                float big = 2.6f, w = art.W / ArtPixels * big, h = art.H / ArtPixels * Tall * big;
                _unitBatches[_verdict].Add(at + Vector3.Up * (h / 2 + left * left * 14) + ToCamera * 20, new Vector3(w, 0, 0), new Vector3(0, h, 0), Colors.White, 2, 0, 2 + (int)(_clock * 14) % 4);
            }
        }
    }

    /// <summary>A picture of shots.png that something other than a shot puts on screen for this frame.</summary>
    private void Show(string pic, Vector3 at, float size, int frame, Color c)
    {
        (int row, int frames) = _pics[pic];
        _pictures.Add(at, new Vector3(size, 0, 0), new Vector3(0, size * Tall, 0), c, frame % frames, row);
    }

    private static uint Mix(int n) { unchecked { uint h = (uint)n * 2654435761u; h ^= h >> 15; h *= 2246822519u; return h ^ h >> 13; } }

    /// <summary>For the shaders: the outline of the picture takes this colour, counted from 1. Only needed when armies look the same.</summary>
    private float Side(int owner) => owner < 0 || !main.Mirror ? 0 : main.SideOf(owner) + 1;

    private Rect2 _inView;
    /// <summary>Close enough to the camera to be drawn. Big maps hold a thousand things of which a few dozen are on screen.</summary>
    private bool InView(Vector2 at) => _inView.HasPoint(at) || Audit != null;
    /// <summary>Set by --audit: looks at every unit that is drawn.</summary>
    public Audit? Audit;
    private bool InView(Entity e) => InView(new Vector2(e.Pos.X.Raw / 65536f, e.Pos.Y.Raw / 65536f));

    /// <summary>What a unit is going through, as a colour to multiply its picture with.</summary>
    private Color Tint(Entity e)
    {
        Color c = Colors.White;
        float pulse = 0.5f + 0.5f * Mathf.Sin(_clock * 6 + e.Slot);
        if (e.Lockdown > 0) c *= new Color(0.62f, 0.72f, 0.95f);
        if (e.Ensnare > 0) c *= new Color(0.68f, 1.05f, 0.55f);
        if (e.Plague > 0) c *= new Color(1.05f, 0.50f, 0.48f);
        if (e.Irradiate > 0) c *= new Color(0.75f + 0.2f * pulse, 1.25f, 0.65f);
        if (e.Acid > 0) c *= new Color(1, 1 - 0.05f * e.Acid, 0.95f);
        if (e.Stim > 0) c *= new Color(1.12f + 0.12f * pulse, 0.88f, 0.85f);
        if (e.Stun > 0 && e.Held == 0 && _starry[e.Slot] <= _clock) c *= new Color(0.72f, 0.62f, 1.0f);
        if (e.Stasis > 0 && e.Held == 0) return new Color(0.55f, 0.85f, 1.35f);
        if (Sim.Omens.Count > 0 && Sim.Inked(e) != null) c *= new Color(0.55f, 0.48f, 0.75f);
        if (IsCopy(e)) c *= new Color(0.6f, 0.85f, 1.4f, 0.8f);
        if (e.Burrowed) c.A = 0.6f;
        else if (e.Hides) c = new Color(c.R * 0.8f, c.G * 1.05f, c.B * 1.2f, 0.42f + 0.08f * pulse);
        return c;
    }

    /// <summary>A copy, and the player may know that it is one: his side made it, or he only looks on.</summary>
    private bool IsCopy(Entity e) => e.Phantom && (main.Demo || Sim.Allied(main.Human, e.Owner));

    /// <summary>A strap across an impounded machine: the picture of 12 of its 16 points, one after the other along a slanted line.</summary>
    private void Strap(string pic, Vector3 middle, float length, float angle)
    {
        int n = Mathf.Max(2, Mathf.RoundToInt(length / 0.75f));
        float step = length / n, size = step * 16 / 12;
        (float sin, float cos) = Mathf.SinCos(angle);
        for (int k = 0; k < n; k++)
        {
            float along = (k - (n - 1) / 2f) * step;
            _pictures.Add(middle + new Vector3(cos * along, sin * along * Tall, 0), new Vector3(cos * size, sin * size * Tall, 0), new Vector3(-sin * size, cos * size * Tall, 0), Colors.White, 0, _pics[pic].Row);
        }
    }

    /// <summary>Barriers, chains, toxic clouds and the like, in front of the unit.</summary>
    private void DrawConditions(Entity e, Vector3 middle, float size)
    {
        Vector3 p = middle + ToCamera * 15;
        void Disc(Vector3 at, float wide, Color c, float ring = 0) => _shots.Add(at, new Vector3(wide, 0, 0), new Vector3(0, wide * Tall, 0), c, ring);
        if (e.Charge > 0) DrawCharge(e);
        if (_shell[e.Slot] > 0)
        {
            float t = _shell[e.Slot];
            Disc(p, size * 1.15f, new Color(0.35f, 1.0f, 1.3f, 0.30f * t));
            Disc(p, size * 1.15f, new Color(0.7f, 1.4f, 1.6f, 0.85f * t), 1);
        }
        if (!e.Def.IsPet) DrawTroubles(e, middle, size);
        if (e.Stasis > 0 && e.Held == 0 && !e.Def.IsPet)
        {
            Disc(p, size * 1.2f, new Color(0.45f, 0.8f, 1.4f, 0.32f));
            Disc(p, size * 1.2f, new Color(0.9f, 1.3f, 1.7f, 0.9f), 1);
            Show("clock", p + Vector3.Up * (size * 0.62f + 0.4f) + ToCamera, 0.85f, 0, Colors.White);
        }
        if (e.Stun > 0 && e.Held == 0 && !e.Def.IsPet && _starry[e.Slot] <= _clock)
            for (int k = 0; k < 2; k++) { float t = (_clock * 0.6f + k * 0.5f + e.Slot * 0.13f) % 1; Show("sleep", p + new Vector3(size * (0.25f + 0.2f * t), (0.35f + t * 0.5f) * size, 0) + ToCamera, 0.55f + 0.35f * t, k, Colors.White with { A = Mathf.Min(1, 2 * (1 - t)) }); }
        if (e.Matrix > Fix.Zero)
        {
            float shine = 0.16f + 0.05f * Mathf.Sin(_clock * 4 + e.Slot);
            Disc(p, size * 1.25f, new Color(0.35f, 0.85f, 1.2f, shine));
            Disc(p, size * 1.25f, new Color(0.6f, 1.2f, 1.5f, 0.75f), 1);
        }
        if (e.Shell > Fix.Zero)
        {
            Disc(p, size * 1.2f, new Color(0.5f, 1.1f, 0.95f, 0.14f));
            Disc(p, size * 1.2f, new Color(0.8f, 1.5f, 1.3f, 0.55f), 1);
        }
        if (e.Lockdown > 0)
        {
            Strap("chain", p, size * 1.15f, -0.6f);
            Strap("tape", p + ToCamera * 0.5f, size * 1.15f, 0.6f);
            Show("padlock", p + ToCamera, Mathf.Clamp(size * 0.35f, 0.75f, 1.2f), 0, Colors.White);
        }
        if (e.Irradiate > 0)
            for (int k = 0; k < 4; k++) { float t = (_clock * 0.9f + k * 0.25f) % 1; Disc(p + new Vector3(Mathf.Sin(k * 2.1f + _clock) * size * 0.4f, (t - 0.4f) * size, 0), 0.34f * (1.2f - t), new Color(0.6f, 1.6f, 0.4f, 0.8f * (1 - t))); }
        if (e.Plague > 0)
            for (int k = 0; k < 4; k++) { float t = (_clock * 0.7f + k * 0.25f) % 1; Disc(p + new Vector3(Mathf.Sin(k * 1.9f) * size * 0.4f, (0.4f - t) * size, 0), 0.26f, new Color(0.75f, 0.1f, 0.18f, 0.85f * (1 - t))); }
        if (e.Ensnare > 0)
            for (int k = 0; k < 4; k++) Disc(p + new Vector3(Mathf.Sin(k * 1.7f + 1) * size * 0.4f, Mathf.Cos(k * 2.3f) * size * 0.3f, 0), 0.32f, new Color(0.45f, 0.85f, 0.35f, 0.7f));
        for (int k = 0; k < e.Acid; k++) Disc(p + new Vector3(Mathf.Cos(k * 0.7f + _clock) * size * 0.45f, Mathf.Sin(k * 0.7f + _clock) * size * 0.35f, 0), 0.22f, new Color(1.0f, 0.5f, 1.3f, 0.9f));
        if (e.Blind) for (int k = 0; k < 3; k++) Disc(p + new Vector3(Mathf.Cos(_clock * 4 + k * 2.1f) * size * 0.35f, size * 0.52f + Mathf.Sin(_clock * 4 + k * 2.1f) * 0.12f, 0), 0.2f, new Color(1.6f, 1.5f, 0.7f));
        if ((e.Parasites & 1 << main.Human) != 0 && e.Owner != main.Human) Disc(p + new Vector3(size * 0.45f, size * 0.45f, 0), 0.3f, new Color(1.5f, 1.1f, 0.35f));
    }

    /// <summary>The Giga Cannon gathers light at the muzzle: sparks fly in, and the ball grows until it fires.</summary>
    private void DrawCharge(Entity e)
    {
        float all = Sim.Data.Abilities[e.Order.Def].Ticks, t = Mathf.Clamp(1 - (e.Charge - main.Alpha) / all, 0, 1);
        if (e.Charge >= all - 1 && _clock - _chargeHeard.GetValueOrDefault(e.Id, -9) > 1) { _chargeHeard[e.Id] = _clock; Sound.Charges(main, At(e.Pos)); }
        Vector3 at = Muzzle(e) + ToCamera * 15;
        void Disc(Vector3 where, float wide, Color c, float ring = 0) => _shots.Add(where, new Vector3(wide, 0, 0), new Vector3(0, wide * Tall, 0), c, ring);
        float beat = 1 + 0.12f * Mathf.Sin(_clock * (18 + 30 * t)), wide = (0.35f + 1.35f * t) * beat;
        for (int k = 0; k < 10; k++)
        {
            float u = (_clock * (1.1f + t) + k * 0.37f) % 1, far = (1 - u) * (1.3f + 1.2f * t), a = k * 2.4f + u * 1.6f;
            Disc(at + new Vector3(Mathf.Cos(a) * far, Mathf.Sin(a) * far * Tall, 0), 0.16f + 0.16f * u, new Color(1.8f, 0.9f + 0.5f * u, 0.35f, 0.35f + 0.6f * u));
        }
        Disc(at, wide * 1.9f, new Color(1.5f, 0.45f, 0.15f, 0.22f + 0.25f * t));
        Disc(at, wide * 1.2f, new Color(1.8f, 0.85f, 0.3f, 0.75f));
        Disc(at, wide * 0.65f, new Color(2f, 1.8f, 1.2f, 0.95f));
        Disc(at, (1 - _clock * 1.5f % 1) * (1.6f + 1.4f * t), new Color(1.8f, 0.8f, 0.3f, 0.5f * t), 1);
    }
    private readonly Dictionary<int, float> _chargeHeard = [];

    private void DrawUnit(Entity e, Color team, bool selected, float dt)
    {
        int i = e.Slot;
        UnitArt art = _art[e.Def.Index];
        float radius = e.Def.Radius.Raw / 65536f;
        bool fly = e.Def.Flying, wants = Settle(e, dt), moving = Walks(e, wants, dt);
        Entity? foe = Sim.Get(e.Target);
        _keep[i] -= dt;
        _calm[i] = wants || foe != null ? 0 : _calm[i] + dt;
        if (e.Charge > 0) { if (Sim.Get(e.Order.Target) is { } aim) Turn(i, aim.Pos - e.Pos, 12); }
        else if (e.Windup > 0) { if (foe != null && foe != e) Turn(i, foe.Pos - e.Pos, 23); }
        else if (_attack[i] > 0.3f) { }   // the end of a blow
        else if (wants) Follow(i, Flat(e.Step), Fights(e), dt);
        else if (foe != null && foe != e) Turn(i, foe.Pos - e.Pos, 35);   // waits for its next blow, whoever may push it
        else if (fly && _drift[i].Length() > 0.06f * Usual(e)) Yield(i, _drift[i]);
        else if (_shuffles[i] && !Busy(e) && _off[i].Length() > 0.05f) Yield(i, -_off[i]);
        else if (_calm[i] > 0.5f) Watches(e);   // not between two blows
        // Whoever has to go on does not finish the gesture
        _attack[i] = Mathf.Max(0, (wants ? Mathf.Min(_attack[i], 1) : _attack[i]) - dt * (wants ? 12 : 5));
        _hit[i] = Mathf.Max(0, _hit[i] - dt * 6);
        _shell[i] = Mathf.Max(0, _shell[i] - dt * 4);
        Vector3 ground = Ground(e, main.Alpha);
        _altitude[i] = fly ? Mathf.Lerp(_altitude[i], AirFloor(ground), 1 - Mathf.Exp(-dt * 7)) : ground.Y;
        Raise(e, dt);
        if (fly) ground.Y = Mathf.Max(ground.Y, Terrain.WaterLevel);   // its shadow falls on the water, not on the river bed
        Vector3 p = Stand(e, main.Alpha);

        bool working = !moving && (e.MineTimer > 0 || e.Order.Type == OrderType.Build && e.Order.Target != 0);
        int frame = e.Windup > 0 || e.Charge > 0 ? 6 : _attack[i] > 1 ? (_attack[i] > 1 + (Wound - 1) / 2 ? 7 : 6) : _attack[i] > 0.3f ? 7
            : e.Stasis > 0 ? 0 : !wants && e.Order.Type == OrderType.Repair && e.Order.Target != 0 ? 6 : working ? 6 + (int)(_clock * 4 + i * 0.3f) % 2
            : fly ? 2 + (int)(_clock * (e.Def.Id == "jailbird" ? 13 : 7) + i) % 4 : moving ? 2 + (int)_stride[i] % 4
            : (int)(_clock * 1.6f + i * 0.37f) % 2;
        int row = frame + i % art.Variants * 8;
        if (e.MorphTo == 0 && !e.Burrowed && !e.Forming && !e.Disabled) Audit?.Note(e, frame, _direction[i], p);

        Vector3 flat = ground + Vector3.Up * (Sim.Map.Ramp[Sim.CellOf(e.Pos)] ? 0.25f : 0.05f);
        _markers.Add(flat, new Vector3(radius * 2.7f, 0, 0), new Vector3(0, 0, -radius * 2.7f), team with { A = fly ? 0.35f : 0.55f });
        if (fly) _markers.Add(flat + Vector3.Up * 0.01f, new Vector3(radius * 2.1f, 0, 0), new Vector3(0, 0, -radius * 2.1f), new Color(0.02f, 0.05f, 0.12f, 0.45f));
        if (selected) _markers.Add(flat + Vector3.Up * 0.02f, new Vector3(radius * 3.4f, 0, 0), new Vector3(0, 0, -radius * 3.4f), new Color(0.4f, 1, 0.5f), 1);

        if (main.Control.MarkOn(e) is { } blink) Blink(flat, radius * 4f, radius * 4f, blink);

        // Pulled towards the camera (which does not move it on screen): walkers just enough to keep their feet above
        // the ground, flyers in front of everything that stands on it.
        if (e.MorphTo != 0)
        {
            float size = Mathf.Max(1.1f, radius * 2.4f);
            Upright(p, _eggArt, out Vector3 spot, out Vector3 wide, out Vector3 high, size);
            _egg.Add(spot + (fly ? ToCamera * 12 : Vector3.Zero), wide, high, new Color(p.X / 128, ground.Z / 128, 0), (int)(_clock * 4 + i) % _eggArt.Frames, _hit[i] * 0.3f);
            Vector3 over = p + Vector3.Up * (size * 1.6f);
            if (selected || e.Hp < e.Def.MaxHp) Bar(over, 1.6f, Ratio(e), HpColor(Ratio(e)));
            Bar(over + Vector3.Up * 0.4f, 1.6f, (float)e.MorphProgress / main.Data.Entities[e.MorphTo].BuildTicks, new Color(0.4f, 0.8f, 1));
            return;
        }
        if (e.Burrowed && !e.Def.IsMine)
        {
            float size = Mathf.Max(1, radius * 2);
            Upright(p, _moundArt, out Vector3 spot, out Vector3 wide, out Vector3 high, size);
            _mound.Add(spot, wide, high, new Color(p.X / 128, p.Z / 128, 0), (int)(_clock * 2.5f + i) % _moundArt.Frames, _hit[i] * 0.3f);
            Vector3 over = p + Vector3.Up * (size * 1.1f);
            if (selected || e.Hp < e.Def.MaxHp) Bar(over, 1.4f, Ratio(e), HpColor(Ratio(e)));
            DrawConditions(e, p + Vector3.Up * 0.4f, size * 1.4f);
            return;
        }
        float grown = Risen(e), w = art.W / ArtPixels * Mathf.Min(1, 0.3f + grown), h = art.H / ArtPixels * Tall * grown, below = art.Below / ArtPixels * Tall * grown;
        Vector3 at = Snap(p) + ToCamera * (fly ? 14 : below / ToCamera.Y + 0.1f) + Vector3.Up * (h / 2 - below);
        var right = new Vector3(w, 0, 0);
        var up = new Vector3(0, h, 0);
        if (e.Forming)
        {
            // Two lights circle each other, faster and closer, and what comes out of them fills in
            float done = 1 - (e.Shift - main.Alpha) / Mathf.Max(1, e.Def.BuildTicks), wide = 1.5f - done * 0.9f, turn = _clock * (3 + done * 7);
            bool dark = e.Def.Energy;
            Vector3 heart = p + Vector3.Up * (h / 2 - below) + ToCamera * 15;
            _unitBatches[e.Def.Index].Add(at, right, up, new Color(1.2f, 1.2f, 1.3f, 0.15f + 0.6f * done), 1, 0.5f + 0.3f * Mathf.Sin(_clock * 9), i % art.Variants * 8, Side(e.Owner));
            for (int k = 0; k < 2; k++)
            {
                Color c = dark ? k == 0 ? new Color(1.7f, 0.3f, 0.5f) : new Color(0.7f, 0.5f, 1.6f) : k == 0 ? new Color(0.5f, 1.1f, 2f) : new Color(2f, 0.7f, 1.4f);
                for (int n = 0; n < 5; n++)
                {
                    float a = turn + k * Mathf.Pi - n * 0.28f, size = 0.75f - n * 0.12f;
                    _shots.Add(heart + new Vector3(Mathf.Cos(a) * wide, Mathf.Sin(a) * wide * 0.5f, 0), new Vector3(size, 0, 0), new Vector3(0, size * Tall, 0), c with { A = 0.9f - n * 0.16f });
                }
            }
            Bar(p + Vector3.Up * (h - below + 0.15f), 1.8f, done, new Color(0.4f, 0.8f, 1));
            return;
        }
        _unitBatches[e.Def.Index].Add(at, right, up, Tint(e), _direction[i], _hit[i] * 0.45f, row, Side(e.Owner));
        DrawConditions(e, p + Vector3.Up * (h / 2 - below), Mathf.Max(w * 0.8f, radius * 2.6f));
        if (!fly && !e.Hidden) _hiddenBatches[e.Def.Index].Add(at, right, up, team, _direction[i], 0, row);
        if (e.Carry > 0)
            _shots.Add(p + new Vector3(0, 0.5f, 0) + ToCamera * 2 + new Vector3(_direction[i] is 0 or 1 or 7 ? 0.7f : _direction[i] is 3 or 4 or 5 ? -0.7f : 0, 0, 0), new Vector3(0.45f, 0, 0), new Vector3(0, 0.45f * Tall, 0), e.CarryGas ? new Color(1.2f, 0.5f, 0.95f) : new Color(0.4f, 1f, 0.95f));
        if (e.Def.IsShot) return;
        float above = h - below + 0.15f, wideBar = Mathf.Max(1.1f, radius * 2.8f);
        bool shield = e.Def.MaxShield > Fix.Zero;
        if (selected || e.Hp < e.Def.MaxHp || e.Shield < e.Def.MaxShield)
        {
            Bar(p + Vector3.Up * above, wideBar, Ratio(e), HpColor(Ratio(e)));
            if (shield) Bar(p + Vector3.Up * (above += 0.34f), wideBar, ShieldRatio(e), ShieldColor);
        }
        if (e.Def.Energy && selected) Bar(p + Vector3.Up * (above += 0.37f), wideBar, Charge(e), new Color(0.75f, 0.5f, 1));
        if (Sim.Seats(e) > 0 && e.Owner == main.Human) Squares(Sim.CargoUsed(e), Sim.Seats(e), p + Vector3.Up * (above + 0.4f));
        if (e.Def.Launches >= 0 && selected && !e.Phantom && (main.Demo || e.Owner == main.Human)) Squares(Sim.Stock(e), Sim.StatsOf(e).Hangar, p + Vector3.Up * (above + 0.4f), new Color(1, 0.75f, 0.3f), true);
    }

    private static readonly Color ShieldColor = new(0.35f, 0.85f, 1);
    private static float ShieldRatio(Entity e) => Mathf.Clamp((float)e.Shield.Raw / e.Def.MaxShield.Raw, 0, 1);

    /// <summary>One small square per seat or bun, lit when there is one.</summary>
    private void Squares(int used, int seats, Vector3 at, Color? lit = null, bool always = false)
    {
        if (used == 0 && !always) return;
        for (int k = 0; k < seats; k++)
            _bars.Add(at + new Vector3((k - (seats - 1) / 2f) * 0.32f, 0, 0), new Vector3(0.24f, 0, 0), new Vector3(0, 0.3f, 0), k < used ? lit ?? new Color(0.45f, 1, 0.5f) : new Color(0.1f, 0.12f, 0.18f, 0.85f));
    }

    private void DrawBuildingOverlay(Entity e, Color team, bool selected)
    {
        Vector3 p = At(e.Pos);
        float w = e.Def.Width;
        _markers.Add(p + Vector3.Up * 0.03f, new Vector3(w * 1.45f, 0, 0), new Vector3(0, 0, -w * 1.45f), team with { A = 0.4f });
        if (selected) _markers.Add(p + Vector3.Up * 0.05f, new Vector3(w * 1.6f, 0, 0), new Vector3(0, 0, -w * 1.6f), new Color(0.4f, 1, 0.5f), 1);
        StaticArt art = _staticArt[e.MorphTo != 0 ? e.MorphTo : e.Def.Index];
        Vector3 top = p + Vector3.Up * ((art.H - art.Below) / ArtPixels * Tall + 0.2f);
        if (selected || (e.Hp < e.Def.MaxHp || e.Shield < e.Def.MaxShield) && e.Complete)
        {
            Bar(top, w * 0.9f, Ratio(e), HpColor(Ratio(e)));
            if (e.Def.MaxShield > Fix.Zero) Bar(top += Vector3.Up * 0.34f, w * 0.9f, ShieldRatio(e), ShieldColor);
        }
        if (!e.Complete && main.Data.Factions[e.Def.Faction].WarpsIn)
        {
            // It comes from somewhere else, by itself: light falls into place
            float left = 1 - (float)e.Progress / e.Def.BuildTicks, ring = (_clock * 0.8f + e.Slot * 0.3f) % 1;
            _markers.Add(p + Vector3.Up * 0.06f, new Vector3(w * (1.7f - ring), 0, 0), new Vector3(0, 0, -w * (1.7f - ring)), new Color(0.6f, 1.2f, 1.5f, 0.8f * ring), 1);
            for (int k = 0; k < 6; k++)
            {
                float t = (_clock * 0.7f + k / 6f) % 1, x = Mathf.Sin(k * 2.4f + e.Slot) * w * 0.45f;
                Color c = (k % 3) switch { 0 => new Color(0.5f, 1.1f, 1.8f), 1 => new Color(1.8f, 0.8f, 1.4f), _ => new Color(1.6f, 1.6f, 1.7f) };
                Show("star", p + new Vector3(x, (1 - t) * (w * 0.7f + 1), w * 0.3f) + ToCamera * 8, 0.45f + 0.3f * left, 0, c with { A = Mathf.Min(1, 3 * t) });
            }
        }
        Burn(e, p, 0);
        if (e.Unpowered && e.Complete && (e.Owner == main.Human || main.Demo) && _clock % 1.2f < 0.85f) Show("dark", p + Vector3.Up * (w * 0.35f + 0.5f) + ToCamera * 9, 1.1f, 0, Colors.White);
        if (_shell[e.Slot] > 0) DrawConditions(e, p + Vector3.Up * (0.3f + w * 0.25f), w * 1.1f);
        if (!e.Complete) Bar(top + Vector3.Up * 0.4f, w * 0.9f, (float)e.Progress / e.Def.BuildTicks, new Color(0.4f, 0.8f, 1));
        else if (e.MorphTo != 0) Bar(top + Vector3.Up * 0.4f, w * 0.9f, (float)e.MorphProgress / main.Data.Entities[e.MorphTo].BuildTicks, new Color(0.4f, 0.8f, 1));
        else if (e.TrainStarted && e.Owner == main.Human) Bar(top + Vector3.Up * 0.4f, w * 0.9f, (float)e.TrainProgress / main.Data.Entities[e.TrainQueue[0]].BuildTicks, new Color(0.4f, 0.8f, 1));
        if (e.Research != 0 && e.Owner == main.Human && main.Data.Upgrades[e.Research - 1] is var u) Bar(top + Vector3.Up * 0.8f, w * 0.9f, (float)e.ResearchProgress / u.TicksAt(Sim.Players[e.Owner].Levels[u.Index]), new Color(0.75f, 0.5f, 1));
        if (e.Def.Energy && selected && e.Complete) Bar(top + Vector3.Up * 0.4f, w * 0.9f, Charge(e), new Color(0.75f, 0.5f, 1));
        if (e.Plague > 0) DrawConditions(e, p + Vector3.Up * w * 0.4f, w * 0.8f);
        if (e.Def.Cargo > 0 && e.Owner == main.Human) Squares(Sim.CargoUsed(e), Sim.Seats(e), top + Vector3.Up * 0.8f);
        if (!e.Def.Larvae || !e.Complete) return;
        // Along the front edge: larvae crawling about, and below them what is growing
        for (int k = 0; k < e.Larvae + e.TrainQueue.Count; k++)
        {
            bool larva = k < e.Larvae;
            int n = larva ? k : k - e.Larvae, column = larva ? n : n % 6, line = larva ? 0 : 1 + n / 6;
            float x = e.CellX - 0.3f + (larva ? 0.7f + column * 1.6f : column * 0.92f) + (larva ? 0.18f * Mathf.Sin(_clock * 0.8f + k * 2 + e.Slot) : 0), z = e.CellY + e.Def.Height + 0.55f + line * 0.85f;
            var spot = new Vector3(x, Terrain.HeightAt(x, z), z);
            Upright(spot, larva ? _larvaArt : _eggArt, out Vector3 at, out Vector3 right, out Vector3 up, larva ? 1 : 0.85f);
            if (larva) { _larva.Add(at, right, up, new Color(x / 128, z / 128, 0), (int)(_clock * 5 + k) % _larvaArt.Frames); continue; }
            _egg.Add(at, right, up, new Color(x / 128, z / 128, 0), (int)(_clock * 4 + k) % _eggArt.Frames);
            if (selected) Bar(spot + Vector3.Up * 1.35f, 0.7f, (float)e.Eggs[n] / main.Data.Entities[e.TrainQueue[n]].BuildTicks, new Color(0.4f, 0.8f, 1));
        }
    }

    // ---- Buildings in the air ----

    /// <summary>On the ground again as far as the rules go, but still coming down.</summary>
    private static bool Landing(Entity e) => e is { IsBuilding: true, Complete: true, Aloft: false, Shift: > 0 };

    /// <summary>Up: how far the building is off the ground, 0 to 1. Away: how far those who carry it are, 0 at their ropes and 1 out of sight.
    /// They come first and leave last.</summary>
    private (float Up, float Away) Carried(Entity e)
    {
        if (!e.Aloft && !Landing(e)) return (0, 1);
        if (e.Shift == 0) return (1, 0);
        float t = 1 - Mathf.Clamp((e.Shift + 1 - main.Alpha) / GameSim.LiftTicks, 0, 1);
        return e.Aloft ? (Mathf.SmoothStep(0, 1, Mathf.Clamp((t - 0.35f) / 0.65f, 0, 1)), Mathf.Clamp(1 - t / 0.32f, 0, 1)) : (1 - Mathf.SmoothStep(0, 1, Mathf.Clamp(t / 0.62f, 0, 1)), Mathf.Clamp((t - 0.68f) / 0.32f, 0, 1));
    }

    /// <summary>A building on four ropes. Its shadow stays on the grass below.</summary>
    private void DrawCarried(Entity e, Color team, bool selected, float dt)
    {
        int i = e.Slot;
        EntityDef d = e.Aloft ? main.Data.Entities[e.Def.Lands] : e.Def;
        StaticArt art = _staticArt[d.Index];
        (float up, float away) = Carried(e);
        FixVec2 step = e.Pos - e.PrevPos;
        if (step.LengthSquared > Fix.FromMilli(1) / Fix.FromInt(10)) Turn(i, step);
        _hit[i] = Mathf.Max(0, _hit[i] - dt * 6);
        _shell[i] = Mathf.Max(0, _shell[i] - dt * 4);
        Vector3 ground = At(e.PrevPos).Lerp(At(e.Pos), main.Alpha);
        _altitude[i] = Mathf.Lerp(_altitude[i], AirFloor(ground), 1 - Mathf.Exp(-dt * 5));
        float w = d.Width, h = d.Height, low = Terrain.WaterLevel;
        // The shadow is as wide as the building, so it lies on the highest ground below
        for (int k = 0; k < 9; k++) low = Mathf.Max(low, Terrain.HeightAt(ground.X + (k % 3 - 1) * w * 0.6f, ground.Z + (k / 3 - 1) * w * 0.6f));
        Vector3 p = Stand(e, main.Alpha), flat = ground with { Y = low + 0.05f };
        float high = (art.H - art.Below) / ArtPixels;   // high: of the picture above the middle of the footprint
        _markers.Add(flat, new Vector3(w * 1.45f, 0, 0), new Vector3(0, 0, -w * 1.45f), team with { A = 0.35f });
        _markers.Add(flat + Vector3.Up * 0.01f, new Vector3(w * 1.2f, 0, 0), new Vector3(0, 0, -h * 1.2f), new Color(0.02f, 0.05f, 0.12f, 0.5f * Mathf.Min(1, 0.3f + up)));
        if (selected) _markers.Add(flat + Vector3.Up * 0.02f, new Vector3(w * 1.6f, 0, 0), new Vector3(0, 0, -w * 1.6f), new Color(0.4f, 1, 0.5f), 1);
        if (main.Control.MarkOn(e) is { } blink) Blink(flat, w * 1.7f, w * 1.7f, blink);

        // In the air it is in front of everything on the ground and behind the fighters who fly.
        Upright(p, art, out Vector3 at, out Vector3 right, out Vector3 tall);
        float near = Mathf.Lerp(0, 9, Mathf.Min(1, up * 4));
        _staticBatches[d.Index].Add(at + ToCamera * near, right, tall, new Color(ground.X / 128, ground.Z / 128, 0), (int)(_clock * (art.Frames > 4 ? 7 : 3.5f) + e.Id * 0.7f) % art.Frames, _hit[i] * 0.25f, 0, Side(e.Owner));
        if (_raised[i] > 0 && up <= 0) Dust(1);
        else if (_raised[i] <= 0 && up > 0) Dust(0.6f);
        if (_raised[i] > 0 && up <= 0) { Sound.SetDown(main, ground); if (_statics.TryGetValue(e.Id, out StaticView? v)) v.Shadow.Visible = true; }
        _raised[i] = up;
        Burn(e, p, near);

        for (int k = 0; k < 4 && away < 1; k++)
        {
            int side = k % 2 == 0 ? -1 : 1;
            bool front = k >= 2;
            // Places on the picture, in cells right of and above the middle of the footprint
            var hold = front ? new Vector2(side * w * 0.42f, -0.1f) : new Vector2(side * w * 0.27f, high * 0.80f);
            var post = front ? new Vector2(side * (w * 0.5f + 0.75f), high * 0.55f + 0.5f) : new Vector2(side * (w * 0.30f + 0.2f), high + 0.55f);
            post += new Vector2(side * 0.10f * Mathf.Sin(_clock * 1.9f + k * 2), 0.12f * Mathf.Sin(_clock * 3.1f + k * 1.7f + i));
            post += new Vector2(side * away * away * 7, away * 5);
            Vector3 foot = Snap(p + new Vector3(post.X, post.Y * Tall, 0)) + ToCamera * (14 + (front ? 0.6f : 0.4f)), tie = p + new Vector3(hold.X, hold.Y * Tall, 0) + ToCamera * 14.5f;
            float pw = _porterArt.W / ArtPixels, ph = _porterArt.H / ArtPixels * Tall, below = _porterArt.Below / ArtPixels * Tall;
            // They look where they fly to; hovering, at what they carry
            int look = away > 0 ? e.Aloft ? side < 0 ? 1 : 3 : side < 0 ? 5 : 7 : step.LengthSquared > Fix.Zero ? _direction[i] : side < 0 ? 1 : 3;
            _porter.Add(foot + Vector3.Up * (ph / 2 - below), new Vector3(pw, 0, 0), new Vector3(0, ph, 0), new Color(1, 1, 1, Mathf.Min(1, 3.3f * (1 - away))), look, 0, 2 + (int)(_clock * 9 + k * 1.3f) % 4, Side(e.Owner));
            if (away > 0) continue;
            Vector2 hand = _porterArt.Muzzle[look] / ArtPixels;
            Line(foot + new Vector3(hand.X, hand.Y * Tall, 0), tie, 0.11f, new Color(0.30f, 0.19f, 0.10f));
            Line(foot + new Vector3(hand.X, hand.Y * Tall, 0), tie, 0.055f, new Color(0.86f, 0.68f, 0.42f));
        }

        Vector3 top = p + Vector3.Up * (high * Tall + 0.2f);
        if (selected || e.Hp < e.Def.MaxHp) Bar(top, w * 0.9f, Ratio(e), HpColor(Ratio(e)));
        if (_shell[i] > 0 || e.Plague > 0) DrawConditions(e, p + Vector3.Up * w * 0.4f, w * 0.9f);

        void Dust(float much)
        {
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.Tau / 8 + 0.3f;
                _puffs.Add(new Puff { At = ground + new Vector3(Mathf.Cos(a) * w * 0.55f, 0.1f, Mathf.Sin(a) * h * 0.55f), Age = -k % 3 * 0.03f, Life = 0.55f, Size = 1.9f * much, Color = new Color(0.86f, 0.80f, 0.66f, 0.6f * much) });
            }
        }
    }

    /// <summary>Smoke over a damaged building of those who burn down, and flames once it does. near: how far the picture is pulled towards the camera.</summary>
    private void Burn(Entity e, Vector3 p, float near)
    {
        if (!e.Complete || !main.Data.Factions[e.Def.Faction].Burns || Ratio(e) > 2 / 3f) return;
        bool burns = Sim.Burns(e);
        EntityDef d = e.Aloft ? main.Data.Entities[e.Def.Lands] : e.Def;
        float w = d.Width, high = (_staticArt[d.Index].H - _staticArt[d.Index].Below) / ArtPixels * Tall;
        int fires = burns ? d.Width + 1 : 1;
        for (int k = 0; k < fires; k++)
        {
            uint h = Mix(e.Slot * 31 + k * 7);
            var spot = new Vector3(((k + 0.5f) / fires - 0.5f) * w * 0.75f + ((h & 63) / 63f - 0.5f) * 0.3f, high * (0.18f + 0.45f * (h >> 6 & 63) / 63f), 0);
            Vector3 at = p + spot + ToCamera * (near + 6);
            for (int n = 0; n < 3; n++)
            {
                float t = (_clock * 0.45f + n / 3f + k * 0.37f) % 1;
                Show("smoke", at + new Vector3(0.3f * t * Mathf.Sin(k * 2 + n) + 0.45f * t, (burns ? 0.9f : 0.3f) + t * 2.4f, 0), 1 + 0.35f * t, (int)(t * 4), new Color(1, 1, 1, Mathf.Min(1, 6 * t) * (1 - t * t) * (burns ? 0.9f : 0.8f)));
            }
            if (!burns) continue;
            _shots.Add(at + Vector3.Up * 0.2f, new Vector3(1.9f, 0, 0), new Vector3(0, 1.9f * Tall, 0), new Color(1, 0.45f, 0.12f, 0.13f + 0.04f * Mathf.Sin(_clock * 13 + k * 2.3f)));
            Show("blaze", at + Vector3.Up * 0.35f + ToCamera, 1, (int)(_clock * 9 + k * 1.7f), Colors.White);
        }
    }

    private static float Ratio(Entity e) => Mathf.Clamp((float)e.Hp.Raw / e.Def.MaxHp.Raw, 0, 1);
    private float Charge(Entity e) => Mathf.Clamp((float)e.Energy.Raw / Sim.StatsOf(e).MaxEnergy.Raw, 0, 1);
    private static Color HpColor(float r) => r > 0.6f ? new Color(0.35f, 0.9f, 0.35f) : r > 0.3f ? new Color(1, 0.8f, 0.2f) : new Color(1, 0.3f, 0.25f);

    private void Bar(Vector3 at, float width, float ratio, Color c)
    {
        _bars.Add(at, new Vector3(width + 0.08f, 0, 0), new Vector3(0, 0.3f, 0), new Color(0.05f, 0.05f, 0.08f, 0.85f));
        _bars.Add(at + new Vector3(-width * (1 - ratio) / 2, 0, 0.01f), new Vector3(width * ratio, 0, 0), new Vector3(0, 0.18f, 0), c);
    }

    private void DrawEffects(float dt)
    {
        for (int i = _live.Count - 1; i >= 0; i--)
        {
            Shot s = _live[i];
            s.Age += dt;
            if (s.Age >= s.Life) { _live.RemoveAt(i); continue; }
            if (s.Follow != 0)   // the same rule as in Sim.UpdateShells
            {
                if (Sim.Get(s.Follow) is { Inside: false } prey && prey.Def.Flying == s.Air && Visible_(prey) && Center(prey) + s.Aside is var heart && heart.DistanceSquaredTo(s.To) < 4) s.To = heart;
                else s.Follow = 0;
            }
            _live[i] = s;
            if (s.Age < 0) continue;
            float t = s.Age / s.Life;
            Vector3 at = s.From.Lerp(s.To, t) + Vector3.Up * (s.Arc * 4 * t * (1 - t)) + ToCamera * 14;
            if (s.Pic == null) { _shots.Add(at, new Vector3(s.Size, 0, 0), new Vector3(0, s.Size * Tall, 0), s.Color); continue; }
            Vector3 way = s.To - s.From + Vector3.Up * (s.Arc * 4 * (1 - 2 * t));
            float angle = s.Angle + s.Spin * s.Age * Mathf.Tau;
            if (s.From != s.To) angle += Mathf.Atan2(way.Y / Tall - way.Z * ToCamera.Y, way.X);
            (float sin, float cos) = Mathf.SinCos(angle);
            float over = s.Spin == 0 && cos < -0.01f ? -s.Size : s.Size;   // what flies to the left is not upside down
            (int row, int frames) = _pics[s.Pic];
            int frame = s.Frame == Loop ? (int)(s.Age * 14) % frames : s.Frame == Once ? (int)(t * frames) : s.Frame % frames;
            _pictures.Add(at + ToCamera, new Vector3(cos * s.Size, sin * s.Size * Tall, 0), new Vector3(-sin * over, cos * over * Tall, 0), s.Color, frame, row);
        }
        for (int i = _claws.Count - 1; i >= 0; i--)
        {
            Claw c = _claws[i];
            c.Age += dt;
            int frame = c.Age switch { < 0.03f => 0, < 0.07f => 1, < 0.17f => 2, < 0.27f => 3, < 0.34f => 4, < 0.40f => 5, _ => 6 };
            if (c.Age >= 0.6f) { _claws.RemoveAt(i); continue; }
            _claws[i] = c;
            Upright(c.At, _clawArt, out Vector3 at, out Vector3 right, out Vector3 up, 1.25f);
            _claw.Add(at, right, up, new Color(c.At.X / 128, c.At.Z / 128, 0), frame);
        }
        for (int i = _puffs.Count - 1; i >= 0; i--)
        {
            Puff p = _puffs[i];
            p.Age += dt;
            if (p.Age >= p.Life) { _puffs.RemoveAt(i); continue; }
            _puffs[i] = p;
            if (p.Age < 0) continue;
            float t = p.Age / p.Life, size = p.Size * (0.4f + 0.6f * t), above = p.At.Y + 0.3f - Mathf.Max(Terrain.HeightAt(p.At.X, p.At.Z), Terrain.WaterLevel);
            Color c = p.Color with { A = p.Color.A * (1 - t) };
            if (p.Size >= 3 && above is > 0 and < 1.5f) Spread(p.At, size, c, 0, above);
            else _shots.Add(p.At + Vector3.Up * 0.3f, new Vector3(size, 0, 0), new Vector3(0, 0, -size), c);
        }
        for (int i = _lasers.Count - 1; i >= 0; i--)
        {
            Beam l = _lasers[i];
            l.Age += dt;
            if (l.Age >= l.Life) { _lasers.RemoveAt(i); continue; }
            _lasers[i] = l;
            if (l.Age < 0) continue;
            float fade = 1 - l.Age / l.Life;
            Line(l.From, l.To, l.Width * 0.19f, l.Color with { A = 0.45f * fade });
            Line(l.From, l.To, l.Width * 0.12f, l.Color with { A = 0.6f + 0.4f * fade });
            Line(l.From, l.To, l.Width * 0.05f, l.Core ?? new Color(1.6f, 1.45f, 1.5f));
        }
    }

    /// <summary>A straight line with the given width on screen, in cells.</summary>
    private void Line(Vector3 a, Vector3 b, float width, Color c)
    {
        Vector3 along = b - a;
        var flat = new Vector2(along.X, along.Y / Tall - along.Z * ToCamera.Y);
        if (flat.LengthSquared() < 0.0001f) return;
        flat = flat.Normalized() * width;
        _beams.Add((a + b) / 2, along, new Vector3(-flat.Y, flat.X * Tall, 0), c);
    }

    private bool[] _creepSeen = [];
    private float[] _creepShown = [];
    private byte[] _creepBytes = [];

    /// <summary>Gloom as the player last saw it.</summary>
    public bool CreepSeen(int cell) => _creepSeen[cell];

    /// <summary>New cells swell up and lost ones fade; places out of sight stay as they were.</summary>
    private void UpdateCreep(float dt)
    {
        byte[] vision = Sim.Players[main.Human].Vision;
        bool changed = false;
        for (int i = 0; i < _creepSeen.Length; i++)
        {
            if (main.Demo || vision[i] == 2) _creepSeen[i] = Sim.Creep[i];
            float goal = _creepSeen[i] ? 1 : 0;
            if (_creepShown[i] == goal) continue;
            _creepShown[i] = Mathf.MoveToward(_creepShown[i], goal, dt * 1.2f);
            _creepBytes[i] = (byte)(_creepShown[i] * 255);
            changed = true;
        }
        if (changed) Terrain.SetCreep(_creepBytes);
    }

    private void UpdateFog(float dt)
    {
        byte[] vision = Sim.Players[main.Human].Vision;
        float step = Mathf.Min(1, dt * 6);
        for (int i = 0; i < _fog.Length; i++)
        {
            float goal = main.Demo ? 1 : vision[i] switch { 2 => 1f, 1 => 0.5f, _ => 0f };
            _fog[i] += (goal - _fog[i]) * step;
            _fogBytes[i] = (byte)(_fog[i] * 255);
        }
        _fogImage.SetData(N, N, false, Image.Format.L8, _fogBytes);
        _fogTexture.Update(_fogImage);
    }

    public void ShowGhost(EntityDef? def, int cx = 0, int cy = 0, bool ok = false)
    {
        if (def != null && _placing?.Def != def) Sheet(_ghostMaterial, def.Id, _staticArt[def.Index]);
        float x = cx + (def?.Width ?? 0) / 2f, z = cy + (def?.Height ?? 0) / 2f;
        _placing = def == null ? null : (def, new Vector3(x, Terrain.HeightAt(x, z), z), ok);
    }

    private readonly HashSet<int> _lit = [];

    private void DrawGhost()
    {
        _ghost.Begin();
        // Where there is power: while placing something that needs or gives it, and around a chosen crystal
        _lit.Clear();
        if (_placing is { Def: { NeedsPower: true } or { GivesPower: true } } )
            for (int i = 0; i < Sim.SlotCount; i++) if (Sim.Entities[i] is { Alive: true, Complete: true, Def.GivesPower: true } s && s.Owner == main.Human) Light(s.CellX + s.Def.Width / 2, s.CellY + s.Def.Height / 2);
        if (_placing is { Def.GivesPower: true } next) Light((int)Mathf.Round(next.At.X), (int)Mathf.Round(next.At.Z));
        foreach (int id in main.Control.Selection) if (Sim.Get(id) is { Def.GivesPower: true } s && (s.Owner == main.Human || main.Demo)) Light(s.CellX + s.Def.Width / 2, s.CellY + s.Def.Height / 2);
        foreach (int cell in _lit)
        {
            float x = cell % N + 0.5f, z = cell / N + 0.5f;
            if (!InView(new Vector2(x, z))) continue;
            Color c = new(0.35f, 0.85f, 1, 0.16f + 0.05f * Mathf.Sin(_clock * 2.5f + x * 0.8f + z * 0.8f));
            _beams.Add(new Vector3(x, Terrain.HeightAt(x, z) + 0.04f, z), new Vector3(0.88f, 0, 0), new Vector3(0, 0, -0.88f), c);
        }
        void Light(int cx, int cy)
        {
            for (int dy = -5; dy < 5; dy++)
                for (int dx = -8; dx < 8; dx++)
                    if (cx + dx >= 0 && cx + dx < N && cy + dy >= 0 && cy + dy < N && GameSim.InPowerField(new FixVec2(Fix.FromMilli(dx * 1000 + 500), Fix.FromMilli(dy * 1000 + 500)))) _lit.Add((cy + dy) * N + cx + dx);
        }
        if (_placing is { } p)
        {
            Color c = p.Ok ? new Color(0.35f, 1, 0.45f) : new Color(1, 0.25f, 0.2f);
            Vector3 flat = p.At + Vector3.Up * 0.05f;
            bool power = !p.Def.NeedsPower || Sim.HasPower(main.Human, new FixVec2(Fix.FromMilli((long)(p.At.X * 1000)), Fix.FromMilli((long)(p.At.Z * 1000))));
            // The cells it will take, each in the colour that says whether it is the problem
            for (int y = 0; y < p.Def.Height; y++)
                for (int x = 0; x < p.Def.Width; x++)
                {
                    Vector3 cell = flat + new Vector3(x + 0.5f - p.Def.Width / 2f, 0, y + 0.5f - p.Def.Height / 2f);
                    bool free = p.Def.IsRefinery ? p.Ok : cell.X >= 0 && cell.X < N && cell.Z >= 0 && cell.Z < N && power && Sim.CanPlaceOn(p.Def, main.Human, (int)cell.X, (int)cell.Z);
                    _bars.Add(cell, new Vector3(0.92f, 0, 0), new Vector3(0, 0, -0.92f), (free ? new Color(0.35f, 1, 0.45f) : new Color(1, 0.25f, 0.2f)) with { A = 0.4f });
                }
            // and the ones its add-on will need later
            if (p.Def.Addons.Length > 0) _bars.Add(flat + new Vector3(p.Def.Width / 2f + 1, 0, p.Def.Height / 2f - 1), new Vector3(1.9f, 0, 0), new Vector3(0, 0, -1.9f), new Color(1, 0.85f, 0.3f, 0.3f));
            Upright(p.At, _staticArt[p.Def.Index], out Vector3 at, out Vector3 right, out Vector3 up);
            _ghost.Add(at, right, up, c with { A = 0.72f });
        }
        _ghost.End();
    }
}
