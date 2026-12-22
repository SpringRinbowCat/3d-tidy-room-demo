using DTidyRoom.Tray;
using Godot;

namespace TidyRoom.World;

/// <summary>
/// Binds a placed pickup to its order data and drives feedback on its authored model.
/// </summary>
public partial class RoomItem : StaticBody3D
{
    private Node3D _model = null!;
    private Aabb _bounds;
    private Tween? _highlight;

    /// <summary>Stable per-level identifier used by checkpoints and tutorial steps.</summary>
    [Export] public string ItemId { get; set; } = "";

    /// <summary>Order category assigned in the reusable item scene.</summary>
    [Export] public string CategoryId { get; set; } = "";

    /// <summary>Time in seconds before this item starts to drop into the level.</summary>
    [Export] public float ArrivalDelay { get; set; }

    /// <summary>The lower pickup that is inaccessible until this one is taken.</summary>
    [Export] public RoomItem? CoveredItem { get; set; }

    public TrayItem Item { get; private set; } = null!;
    public RoomItem? BlockedBy { get; internal set; }

    public Vector3 FocusPosition => _model.ToGlobal(_bounds.GetCenter());

    internal void Activate(TrayItem item, Tween? arrival)
    {
        Item = item;
        _model = GetNode<Node3D>("ItemModel");
        _bounds = _model.GetChildren().OfType<MeshInstance3D>()
            .Select(mesh => mesh.Transform * mesh.GetAabb())
            .Aggregate((bounds, part) => bounds.Merge(part));

        if (CoveredItem is { } lower)
        {
            if (lower.GetParent() != GetParent() || lower == this || lower.BlockedBy != null || lower.CoveredItem != null)
            {
                throw new InvalidOperationException($"Invalid two-item stack at '{GetPath()}'.");
            }
            lower.BlockedBy = this;
        }

        // Only the bottom item casts a contact shadow on the furniture.
        var contact = GetNode<MeshInstance3D>("TableContact");
        contact.Visible = CoveredItem is null;
        if (arrival != null)
        {
            AnimateArrival(arrival, contact.Visible ? contact : null);
        }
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

    private void AnimateArrival(Tween arrival, MeshInstance3D? contact)
    {
        const float fallTime = 0.30f;
        Vector3 landing = Position;
        Position += Vector3.Up * 0.67f;
        Hide();
        contact?.Hide();
        arrival.TweenCallback(Callable.From(Show)).SetDelay(ArrivalDelay);
        arrival.TweenProperty(this, "position", landing, fallTime)
            .SetDelay(ArrivalDelay).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        if (contact is not null)
        {
            arrival.TweenCallback(Callable.From(contact.Show)).SetDelay(ArrivalDelay + fallTime);
        }
    }
}
