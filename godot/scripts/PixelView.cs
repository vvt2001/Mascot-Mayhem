using Godot;

namespace HoloRts;

/// <summary>Renders the 3D world at low resolution and scales it up by a whole number, so everything shares one pixel grid.</summary>
public partial class PixelView : TextureRect
{
    /// <summary>Rows of the low-resolution picture to aim for; the real number depends on the window.</summary>
    private const int TargetRows = 450;
    public readonly SubViewport Port = new() { RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Msaa3D = Viewport.Msaa.Disabled };

    /// <summary>Screen pixels to one pixel of the picture.</summary>
    public static int ScaleFor(int rows) => Mathf.Max(1, Mathf.RoundToInt(rows / (float)TargetRows));

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest;
        ExpandMode = ExpandModeEnum.IgnoreSize;
        StretchMode = StretchModeEnum.Scale;
        Fit();
        AddChild(Port);
        Texture = Port.GetTexture();
        var rays = new ColorRect { Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/sunrays.gdshader") }, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(rays);
        rays.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    public override void _Process(double delta) => Fit();

    private void Fit()
    {
        Vector2I window = GetWindow().Size;
        int scale = ScaleFor(window.Y);
        var size = new Vector2I(Mathf.Max(2, window.X / scale), Mathf.Max(2, window.Y / scale));
        if (Port.Size != size) Port.Size = size;
    }
}
