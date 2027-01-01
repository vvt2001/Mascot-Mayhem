using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Sim;
using Godot;

namespace HoloRts;

/// <summary>
/// Turns MapData into a 3D landscape: cliffs, ramps, water, trees and flowers. Decoration only;
/// where units can walk is decided by MapData alone.
/// </summary>
public partial class Terrain : Node3D
{
    /// <summary>Cells along one edge of the map.</summary>
    private readonly int N;
    /// <summary>Forest drawn beyond the playable map, in cells.</summary>
    private const int Outside = 16;
    /// <summary>Height samples per cell.</summary>
    private const int Fine = 4;
    /// <summary>Height samples along one edge.</summary>
    private readonly int Side;
    public const float LevelHeight = 3f, WaterLevel = -LevelHeight * 0.5f;

    private readonly MapData _map;
    private readonly ImageTexture _fog;
    private readonly float _tall;
    private readonly float[] _height, _worn, _shade, _shore;
    private readonly Random _random = new(7);
    private readonly Image _built;
    private ImageTexture _builtTexture = null!;

    private readonly ImageTexture _creep;

    /// <summary>How much Gloom lies on each cell, 0 to 255.</summary>
    public void SetCreep(byte[] cells) => _creep.Update(Image.CreateFromData(N, N, false, Image.Format.R8, cells));

    /// <summary>Clears plants off a building's footprint, or lets them grow back.</summary>
    private ImageTexture _heights = null!;

    public void SetBuilt(Rect2I cells, bool built)
    {
        _built.FillRect(cells, built ? Colors.White : Colors.Black);
        _builtTexture.Update(_built);
    }

    public Terrain() : this(null!, null!, 1) { }

    public Terrain(MapData map, ImageTexture fog, float tall)
    {
        _map = map; _fog = fog; _tall = tall;
        N = map?.Size ?? 32;
        Side = (N + 2 * Outside) * Fine + 1;
        _height = new float[Side * Side];
        _worn = new float[N * N]; _shade = new float[N * N]; _shore = new float[N * N];
        _built = Image.CreateEmpty(N, N, false, Image.Format.R8);
        _creep = ImageTexture.CreateFromImage(_built);
        if (map != null) Parallel.For(0, Side, y => { for (int x = 0; x < Side; x++) _height[y * Side + x] = Sample(x / (float)Fine - Outside, y / (float)Fine - Outside); });
    }

    public override void _Ready()
    {
        PaintCover();
        var bytes = new byte[N * N * 3];
        for (int i = 0; i < N * N; i++) { bytes[i * 3] = Byte(_worn[i]); bytes[i * 3 + 1] = Byte(_shade[i]); bytes[i * 3 + 2] = Byte(_shore[i]); }
        ImageTexture cover = ImageTexture.CreateFromImage(Image.CreateFromData(N, N, false, Image.Format.Rgb8, bytes));

        ShaderMaterial ground = Material("terrain");
        ground.SetShaderParameter("cover", cover);
        ground.SetShaderParameter("level_height", LevelHeight);
        var heights = new byte[_height.Length * 4];
        Buffer.BlockCopy(_height, 0, heights, 0, heights.Length);
        _heights = ImageTexture.CreateFromImage(Image.CreateFromData(Side, Side, false, Image.Format.Rf, heights));
        ShowHeights(ground);
        foreach (string t in new[] { "grass", "grass_high", "dirt", "cliff", "gloom" }) ground.SetShaderParameter(t, Mipmapped($"res://art/env/{t}.png"));
        ground.SetShaderParameter("creep", _creep);
        AddChild(new MeshInstance3D { Mesh = BuildMesh(), MaterialOverride = ground });

        ShaderMaterial water = Material("water");
        water.SetShaderParameter("cover", cover);
        AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(N, N), Material = water }, Position = new Vector3(N / 2f, WaterLevel, N / 2f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        _builtTexture = ImageTexture.CreateFromImage(_built);
        PlantProps();

        static byte Byte(float v) => (byte)(Mathf.Clamp(v, 0, 1) * 255);
    }

    /// <summary>Gives a shader the picture of the ground's height.</summary>
    public void ShowHeights(ShaderMaterial m)
    {
        m.SetShaderParameter("heights", _heights);
        m.SetShaderParameter("margin", (float)Outside);
        m.SetShaderParameter("fine", (float)Fine);
    }

    private ShaderMaterial Material(string shader)
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>($"res://shaders/{shader}.gdshader") };
        m.SetShaderParameter("fog", _fog);
        m.SetShaderParameter("map_size", (float)N);
        return m;
    }

    private static ImageTexture Mipmapped(string path)
    {
        Image image = GD.Load<Texture2D>(path).GetImage();
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    // ---- Height ----

    private float Level(int x, int y) => (uint)x < N && (uint)y < N ? _map.Height[y * N + x] / (float)MapData.LevelStep : 3;

    private static float Noise(float x, float y, int seed) => MapData.Noise((int)((x + 40) * 16), (int)((y + 40) * 16), 11, seed) / 256f;

    /// <summary>Ground height at any point: flat levels, straight ramps, and cliffs that fall inside the blocked cell at their foot.</summary>
    private float Sample(float px, float py)
    {
        int cx = Mathf.FloorToInt(px), cy = Mathf.FloorToInt(py);
        float own = Level(cx, cy), h = own;

        bool slope = false;
        for (int y = cy - 1; y <= cy + 1; y++)
            for (int x = cx - 1; x <= cx + 1; x++) { float d = Mathf.Abs(Level(x, y) - own); slope |= d > 0 && d < 0.5f; }
        if (slope)
        {
            float fx = px - 0.5f, fy = py - 0.5f;
            int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
            float Near(int x, int y) { float v = Level(x, y); return Mathf.Abs(v - own) < 0.5f ? v : own; }
            h = Mathf.Lerp(Mathf.Lerp(Near(x0, y0), Near(x0 + 1, y0), fx - x0), Mathf.Lerp(Near(x0, y0 + 1), Near(x0 + 1, y0 + 1), fx - x0), fy - y0);
        }

        float ledge = 0.06f + 0.16f * (Noise(px, py, 11) + 1), result = h;
        for (int y = cy - 1; y <= cy + 1; y++)
            for (int x = cx - 1; x <= cx + 1; x++)
            {
                float top = Level(x, y);
                if (top - own < 0.5f) continue;
                float dx = Mathf.Max(0, Mathf.Max(x - px, px - x - 1)), dy = Mathf.Max(0, Mathf.Max(y - py, py - y - 1));
                float away = Mathf.Sqrt(dx * dx + dy * dy);
                result = Mathf.Max(result, Mathf.Lerp(top, h, Mathf.SmoothStep(ledge, ledge + 0.3f, away)));
            }
        return (result - 1) * LevelHeight;
    }

    public float HeightAt(float x, float z)
    {
        float fx = Mathf.Clamp((x + Outside) * Fine, 0, Side - 1.01f), fz = Mathf.Clamp((z + Outside) * Fine, 0, Side - 1.01f);
        int ix = (int)fx, iz = (int)fz, i = iz * Side + ix;
        return Mathf.Lerp(Mathf.Lerp(_height[i], _height[i + 1], fx - ix), Mathf.Lerp(_height[i + Side], _height[i + Side + 1], fx - ix), fz - iz);
    }

    private float[] _banks = [];

    /// <summary>Height for things in the air: the ground, and over the river a smooth passage from bank to bank instead of
    /// the river bed far below.</summary>
    public float AirHeightAt(float x, float z)
    {
        if (_banks.Length == 0) _banks = Banks();
        float fx = Mathf.Clamp(x - 0.5f, 0, N - 1.01f), fz = Mathf.Clamp(z - 0.5f, 0, N - 1.01f);
        int ix = (int)fx, iz = (int)fz, i = iz * N + ix;
        return Mathf.Lerp(Mathf.Lerp(_banks[i], _banks[i + 1], fx - ix), Mathf.Lerp(_banks[i + N], _banks[i + N + 1], fx - ix), fz - iz);
    }

    private float[] Banks()
    {
        var h = new float[N * N];
        var water = new List<int>();
        for (int i = 0; i < h.Length; i++)
        {
            h[i] = Mathf.Max(0, (_map.Height[i] / 16f - 1) * LevelHeight);
            if (_map.Height[i] == 0) { water.Add(i); h[i] = -1; }
        }
        // First every water cell takes the height of the closest bank, then neighbours are averaged until it is smooth.
        int[] left = [.. water];
        while (left.Length > 0)
        {
            float[] next = [.. left.Select(i => Around(i).Select(k => h[k]).Where(v => v >= 0).DefaultIfEmpty(-1).Average())];
            for (int k = 0; k < left.Length; k++) h[left[k]] = next[k];
            if (next.All(v => v < 0)) { foreach (int i in left) h[i] = 0; break; }
            left = [.. left.Where(i => h[i] < 0)];
        }
        for (int pass = 0; pass < 60; pass++)
            foreach (int i in water) h[i] = Around(i).Average(k => h[k]);
        return h;

        IEnumerable<int> Around(int i)
        {
            if (i % N > 0) yield return i - 1;
            if (i % N < N - 1) yield return i + 1;
            if (i >= N) yield return i - N;
            if (i < N * (N - 1)) yield return i + N;
        }
    }

    private ArrayMesh BuildMesh()
    {
        var points = new List<Vector3>();
        var normals = new List<Vector3>();
        var indices = new List<int>();
        for (int cy = -Outside; cy < N + Outside; cy++)
            for (int cx = -Outside; cx < N + Outside; cx++)
            {
                int ox = (cx + Outside) * Fine, oz = (cy + Outside) * Fine;
                float first = _height[oz * Side + ox];
                bool flat = true;
                for (int z = 0; z <= Fine && flat; z++) for (int x = 0; x <= Fine; x++) flat &= Mathf.Abs(_height[(oz + z) * Side + ox + x] - first) < 0.001f;
                if (flat && first < 0) continue;   // lake bed, never seen
                int step = flat ? Fine : 1, row = Fine / step + 1, start = points.Count;
                for (int z = 0; z <= Fine; z += step)
                    for (int x = 0; x <= Fine; x += step)
                    {
                        int ix = ox + x, iz = oz + z;
                        points.Add(new Vector3(ix / (float)Fine - Outside, _height[iz * Side + ix], iz / (float)Fine - Outside));
                        normals.Add(flat ? Vector3.Up : new Vector3(H(ix - 1, iz) - H(ix + 1, iz), 2f / Fine, H(ix, iz - 1) - H(ix, iz + 1)).Normalized());
                    }
                for (int z = 0; z < row - 1; z++)
                    for (int x = 0; x < row - 1; x++)
                    {
                        int a = start + z * row + x;
                        indices.AddRange([a, a + 1, a + row, a + 1, a + row + 1, a + row]);
                    }
            }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;

        float H(int x, int z) => _height[Math.Clamp(z, 0, Side - 1) * Side + Math.Clamp(x, 0, Side - 1)];
    }

    // ---- Ground cover ----

    private void PaintCover()
    {
        // Worn paths: base sites, ramps and the lanes that armies use, everywhere they repeat.
        Parallel.For(0, N, row =>
        {
            for (int i = row * N; i < row * N + N; i++)
            {
                float x = i % N + .5f, y = row + .5f, worn = _map.Ramp[i] ? 0.62f : 0;
                foreach ((int hx, int hy) in _map.Bases) worn = Mathf.Max(worn, 1.05f - new Vector2(x - hx - 2, y - hy - 2).Length() / 11f);
                foreach ((float ix, float iy) in _map.Images(x, y))
                    foreach ((int X, int Y)[] lane in _map.Lanes)
                        for (int k = 1; k < lane.Length; k++) worn = Mathf.Max(worn, 0.72f - 0.16f * ToSegment(ix, iy, lane[k - 1], lane[k]));
                _worn[i] = worn;
            }
        });
        for (int i = 0; i < N * N; i++)
        {
            int cx = i % N, cy = i / N, trees = 0, land = 0, total = 0;
            for (int y = cy - 2; y <= cy + 2; y++)
                for (int x = cx - 2; x <= cx + 2; x++)
                {
                    int c = Math.Clamp(y, 0, N - 1) * N + Math.Clamp(x, 0, N - 1);
                    total++;
                    if (_map.Forest[c]) trees++;
                    if (_map.Height[c] > 0) land++;
                }
            _shade[i] = trees / (float)total * 1.1f;
            _shore[i] = _map.Height[i] > 0 ? 1 : land / (float)total * 1.4f;
        }

        static float ToSegment(float x, float y, (float X, float Y) a, (float X, float Y) b)
        {
            Vector2 p = new(x, y), s = new(a.X, a.Y), d = new Vector2(b.X, b.Y) - s;
            return p.DistanceTo(s + d * Mathf.Clamp((p - s).Dot(d) / d.LengthSquared(), 0, 1));
        }
    }

    /// <summary>Where the foot of each tree is, and how wide and tall its picture is.</summary>
    public readonly List<(Vector3 Foot, float Wide, float Tall)> Trees = [];

    private void PlantProps()
    {
        var atlas = GD.Load<Texture2D>("res://art/env/props.png");
        var regions = Json.ParseString(FileAccess.GetFileAsString("res://art/env/props.json")).AsGodotDictionary<string, Godot.Collections.Array<int[]>>();
        var plants = new List<float>();   // one after the other as a MultiMesh wants them: transform by rows, colour, custom data

        for (int y = -Outside; y < N + Outside; y++)
            for (int x = -Outside; x < N + Outside; x++)
            {
                bool inside = (uint)x < N && (uint)y < N;
                int c = y * N + x;
                float roll = _random.NextSingle(), px = x + _random.NextSingle(), pz = y + _random.NextSingle();
                if (!inside || _map.Forest[c])
                {
                    // Tall trees hide what is north of them, so ground next to a playable area gets bushes instead.
                    bool open = Walkable(x, y - 1) || Walkable(x, y - 2) || Walkable(x - 1, y - 1) || Walkable(x + 1, y - 1);
                    bool rim = !inside || Math.Min(Math.Min(x, y), Math.Min(N - 1 - x, N - 1 - y)) < 6;
                    for (int k = 3; rim && k <= 8 && !open; k++) open = Walkable(x, y - k);
                    if (open) { if (roll < 0.5f) Add("bush", px, pz, 0.02f); else if (roll < 0.58f) Add("rock", px, pz, 0); }
                    else if (roll < 0.34f) Tree(px, pz);
                    else if (roll < 0.5f) Add("bush", px, pz, 0.02f);
                    continue;
                }
                if (_map.Height[c] == 0)
                {
                    if (roll < 0.05f && _shore[c] > 0.25f && _shore[c] < 0.7f) Add("lily", x + .5f, y + .5f, 0);
                    continue;
                }
                if (_map.Wall[c])
                {
                    if (roll < 0.10f) Add("rock", px, y + 0.95f, 0);
                    else if (roll < 0.22f) Add("bush", px, y + 0.95f, 0.02f);
                    continue;
                }
                float meadow = MapData.Noise(x, y, 6, 21) / 256f, worn = _worn[c];
                if (worn > 0.62f) { if (roll < 0.05f) Add("tuft", px, pz, 0.05f); else if (roll < 0.06f) Add("rock", px, pz, 0, 3); continue; }
                if (roll < 0.42f) Add("tuft", px, pz, 0.05f);
                // Flowers grow in patches, mostly one colour per patch.
                int kind = Math.Abs(MapData.Noise(x, y, 14, 22)) / 22 % 6;
                if (meadow > 0.12f && _random.NextSingle() < 0.15f + meadow) Add("flower", x + _random.NextSingle(), y + _random.NextSingle(), 0.04f, _random.NextSingle() < 0.8f ? kind : _random.Next(6));
                if (roll > 0.9993f) Add("stump", px, pz, 0);
            }

        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = new QuadMesh(), InstanceCount = plants.Count / 20 };
        mm.Buffer = plants.ToArray();
        ShaderMaterial material = Material("prop");
        material.SetShaderParameter("atlas", atlas);
        material.SetShaderParameter("built", _builtTexture);
        material.SetShaderParameter("creep", _creep);
        AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });

        bool Walkable(int x, int y) => (uint)x < N && (uint)y < N && !_map.Wall[y * N + x];

        // Groves of one colour, with a few strays.
        void Tree(float x, float z)
        {
            float grove = Noise(x / 9, z / 9, 31), accent = Noise(x / 6 + 9, z / 6, 32);
            int pick = accent > 0.42f ? 8 + _random.Next(2) : accent < -0.42f ? 6 + _random.Next(2) : grove > 0.1f ? 2 + _random.Next(2) : grove < -0.35f ? 4 + _random.Next(2) : _random.Next(2);
            if (_random.NextSingle() < 0.1f) pick = _random.Next(10);
            Add("tree", x, z, 0.012f, pick);
        }

        void Add(string kind, float x, float z, float sway, int pick = -1)
        {
            Godot.Collections.Array<int[]> options = regions[kind];
            int[] r = options[pick < 0 ? _random.Next(options.Count) : pick];
            float w = r[2] / 16f, h = r[3] / 16f * _tall, y = kind == "lily" ? WaterLevel + 0.05f : HeightAt(x, z) - 0.05f;
            if (kind == "tree") Trees.Add((new Vector3(x, y, z), w, h));
            plants.AddRange([w, 0, 0, x, 0, h, 0, y + h / 2, 0, 0, 1, z, sway, 0.93f + 0.12f * _random.NextSingle(), kind == "tree" ? 0 : 1, 1, r[0], r[1], r[2], r[3]]);
        }
    }
}
