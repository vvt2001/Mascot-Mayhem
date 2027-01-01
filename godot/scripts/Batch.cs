using Godot;

namespace HoloRts;

/// <summary>Many quads in one draw call. Refilled from scratch every frame. Starts small and grows, because the whole buffer is sent every time.</summary>
public sealed class Batch
{
    private const int Stride = 20;   // 12 transform + 4 color + 4 custom
    private readonly MultiMesh _mesh;
    private float[] _buffer;
    private readonly int _capacity;
    private int _count;

    /// <summary>With folds, every picture is a cloth with that many of them per side, for a shader that bends it. Later: drawn after the others of the same priority, for pictures that are partly see-through.</summary>
    public Batch(Node3D parent, Material material, int capacity, int priority = 0, int folds = 1, bool later = false)
    {
        _capacity = capacity;
        int start = System.Math.Min(capacity, 32);
        _buffer = new float[start * Stride];
        material.RenderPriority = priority;
        _mesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true,
            Mesh = new QuadMesh { Material = material, SubdivideWidth = folds - 1, SubdivideDepth = folds - 1 }, InstanceCount = start, VisibleInstanceCount = 0,
        };
        parent.AddChild(new MultiMeshInstance3D
        {
            Multimesh = _mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(new Vector3(-20, -10, -20), new Vector3(300, 60, 300)),   // any map
            SortingOffset = later ? 1 : 0,
        });
    }

    public void Begin() => _count = 0;

    public void Add(Vector3 center, Vector3 right, Vector3 up, Color color, float customX = 0, float customY = 0, float customZ = 0, float customW = 0)
    {
        if (_count >= _capacity) return;
        int o = _count++ * Stride;
        if (o == _buffer.Length) System.Array.Resize(ref _buffer, System.Math.Min(_buffer.Length * 2, _capacity * Stride));
        float[] b = _buffer;
        b[o] = right.X; b[o + 1] = up.X; b[o + 2] = 0; b[o + 3] = center.X;
        b[o + 4] = right.Y; b[o + 5] = up.Y; b[o + 6] = 0; b[o + 7] = center.Y;
        b[o + 8] = right.Z; b[o + 9] = up.Z; b[o + 10] = 1; b[o + 11] = center.Z;
        b[o + 12] = color.R; b[o + 13] = color.G; b[o + 14] = color.B; b[o + 15] = color.A;
        b[o + 16] = customX; b[o + 17] = customY; b[o + 18] = customZ; b[o + 19] = customW;
    }

    public void End()
    {
        if (_mesh.InstanceCount * Stride != _buffer.Length) _mesh.InstanceCount = _buffer.Length / Stride;
        if (_count > 0) _mesh.Buffer = _buffer;
        _mesh.VisibleInstanceCount = _count;
    }
}
