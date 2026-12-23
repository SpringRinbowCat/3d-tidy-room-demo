using Godot;
using TidyRoom.World;

namespace TidyRoom.App;

// Render only the selected authored model into an alpha mask. No changes to
// item materials, physics layers or occlusion rules, even for a concealed hint.
internal sealed partial class BoosterOutline : CanvasLayer
{
    private const int MaskLayer = 20;
    private SubViewport? _mask;
    private Control _clip = null!;
    private TextureRect _outline = null!;
    private Camera3D _view = null!;
    private Camera3D _source = null!;
    private RoomItem? _target;
    private Transform3D _pose;

    public void Track(Camera3D camera, RoomItem item, bool inspecting = false)
    {
        Clear();
        _target = item;
        _source = camera;
        if (DisplayServer.GetName() == "headless") return;
        if (_mask == null)
        {
            Layer = 5;
            _mask = new SubViewport
            {
                TransparentBg = true, GuiDisableInput = true,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled
            };
            AddChild(_mask);
            _view = new Camera3D { CullMask = 1u << (MaskLayer - 1), Near = camera.Near, Far = camera.Far };
            _mask.AddChild(_view);
            _clip = new Control { ClipContents = true, MouseFilter = Control.MouseFilterEnum.Ignore };
            AddChild(_clip);
            _outline = new TextureRect
            {
                Texture = _mask.GetTexture(), MouseFilter = Control.MouseFilterEnum.Ignore,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/art/ui/boosters/outline.gdshader") }
            };
            _clip.AddChild(_outline);
        }
        ((ShaderMaterial)_outline.Material).SetShaderParameter("inspecting", inspecting);
        item.SetHintLayer(MaskLayer, true);
        _pose = default;
        Show();
        UpdateView();
    }

    public void Clear()
    {
        if (_target != null && _mask != null) _target.SetHintLayer(MaskLayer, false);
        _target = null;
        Hide();
    }

    public override void _Process(double delta) => UpdateView();

    private void UpdateView()
    {
        if (_target == null || _mask == null) return;
        var size = (Vector2I)GetViewport().GetVisibleRect().Size;
        if (_pose == _target.GlobalTransform && _mask.Size == size &&
            _view.Transform == _source.GlobalTransform && _view.Fov == _source.Fov) return;
        // Limit the per-frame outline shader to a small rectangle around the target.
        var center = _source.UnprojectPosition(_target.FocusPosition);
        float radius = Mathf.Ceil(_target.GetFocusRadius(_source, center)) + 12;
        _clip.Position = center.Floor() - Vector2.One * radius;
        _clip.Size = Vector2.One * (2 * radius);
        _outline.Position = -_clip.Position;
        _outline.Size = size;
        _mask.Size = size;
        _view.Transform = _source.GlobalTransform;
        _view.Fov = _source.Fov;
        _pose = _target.GlobalTransform;
        _mask.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }
}
