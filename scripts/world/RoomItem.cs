using DTidyRoom.Art;
using DTidyRoom.Tray;
using Godot;

namespace TidyRoom.World;

public partial class RoomItem : StaticBody3D
{
    private readonly Node3D _model = new() { Name = "ItemModel" };
    private Aabb _bounds;
    private Tween? _highlight;

    public TrayItem Item { get; init; } = null!;
    public RoomItem? CoveredItem { get; init; }
    public RoomItem? BlockedBy { get; internal set; }

    public Vector3 FocusPosition => _model.ToGlobal(_bounds.GetCenter());

    internal void SetModel(StudyItemModels.Model model)
    {
        _bounds = model.Bounds;
        AddChild(_model);
        model.Attach(this, _model);
    }

    public float GetFocusRadius(Camera3D camera, Vector2 center)
    {
        float radius = 0.0f;
        for (int corner = 0; corner < 8; corner++)
        {
            Vector2 point = camera.UnprojectPosition(_model.ToGlobal(_bounds.GetEndpoint(corner)));
            radius = Math.Max(radius, center.DistanceTo(point));
        }

        return radius;
    }

    public void Highlight()
    {
        _highlight?.Kill();
        _model.Scale = Vector3.One * 1.12f;
        _highlight = CreateTween();
        _highlight.TweenProperty(_model, "scale", Vector3.One, 0.24)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
    }

    internal void AnimateArrival(Tween arrival, float delay)
    {
        const float fallTime = 0.30f;
        Vector3 landing = Position;
        Position += Vector3.Up * 0.67f;
        Hide();
        MeshInstance3D? contact = GetNodeOrNull<MeshInstance3D>("TableContact");
        contact?.Hide();
        arrival.TweenCallback(Callable.From(Show)).SetDelay(delay);
        arrival.TweenProperty(this, "position", landing, fallTime)
            .SetDelay(delay).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        if (contact is not null)
        {
            arrival.TweenCallback(Callable.From(contact.Show)).SetDelay(delay + fallTime);
        }
    }
}
