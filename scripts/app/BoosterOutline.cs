using Godot;
using TidyRoom.World;

namespace TidyRoom.App;

// All lens targets share one mask. Holding an item uses a separate, steady outline.
internal sealed partial class BoosterOutline : CanvasLayer
{
    public bool Inspecting { get; init; }
    private int MaskLayer => Inspecting ? 19 : 20;
    private SubViewport? _mask;
    private Control _clip = null!;
    private TextureRect _outline = null!;
    private Camera3D _view = null!;
    private Camera3D _source = null!;
    private readonly List<(RoomItem Item, Transform3D Pose)> _targets = [];

    public void Track(Camera3D camera, IReadOnlyCollection<RoomItem> items)
    {
        Clear();
        if (items.Count == 0 || DisplayServer.GetName() == "headless") return;
        _source = camera;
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
            ((ShaderMaterial)_outline.Material).SetShaderParameter("inspecting", Inspecting);
        }
        foreach (var item in items)
        {
            item.SetHintLayer(MaskLayer, true);
            _targets.Add((item, default));
        }
        Show();
        UpdateView(force: true);
    }

    public void Clear()
    {
        foreach (var (item, _) in _targets) item.SetHintLayer(MaskLayer, false);
        _targets.Clear();
        Hide();
    }

    public override void _Process(double delta) => UpdateView();

    private void UpdateView(bool force = false)
    {
        if (_targets.Count == 0 || _mask == null) return;
        var size = (Vector2I)GetViewport().GetVisibleRect().Size;
        if (!force && _mask.Size == size && _view.Transform == _source.GlobalTransform &&
            _view.Fov == _source.Fov && !_targets.Exists(static t => t.Pose != t.Item.GlobalTransform)) return;
        Rect2 bounds = default;
        for (int i = 0; i < _targets.Count; i++)
        {
            var item = _targets[i].Item;
            var center = _source.UnprojectPosition(item.FocusPosition);
            float radius = Mathf.Ceil(item.GetFocusRadius(_source, center)) + 12;
            var rect = new Rect2(center.Floor() - Vector2.One * radius, Vector2.One * (2 * radius));
            bounds = i == 0 ? rect : bounds.Merge(rect);
            _targets[i] = (item, item.GlobalTransform);
        }
        _clip.Position = bounds.Position;
        _clip.Size = bounds.Size;
        _outline.Position = -_clip.Position;
        _outline.Size = size;
        _mask.Size = size;
        _view.Transform = _source.GlobalTransform;
        _view.Fov = _source.Fov;
        _mask.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }
}
