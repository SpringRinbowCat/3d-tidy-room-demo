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
    private RoomItem? _above;
    private Tween? _fall;
    private float _landingY;
    private Aabb _collisionBounds;

    /// <summary>Stable per-level identifier used by checkpoints and tutorial steps.</summary>
    [Export] public string ItemId { get; set; } = "";

    /// <summary>Order category assigned in the reusable item scene.</summary>
    [Export] public string CategoryId { get; set; } = "";

    /// <summary>Time in seconds before this item starts to drop into the level.</summary>
    [Export] public float ArrivalDelay { get; set; }

    /// <summary>Mouse tap margin around the visible outline, in viewport pixels.</summary>
    [Export(PropertyHint.Range, "0,24,2")] public float PickPadding { get; set; } = 8f;

    /// <summary>Immediate physical support, independent of which surfaces can be picked.</summary>
    [Export] public RoomItem? Support { get; set; }

    public TrayItem Item { get; private set; } = null!;

    public Vector3 FocusPosition => _model.ToGlobal(_bounds.GetCenter());

    internal void Activate(TrayItem item, Tween? arrival)
    {
        Item = item;
        _model = GetNode<Node3D>("ItemModel");
        MeasureCollision();
        _landingY = Position.Y;

        // Only the bottom item casts a contact shadow on the furniture.
        var contact = GetNode<MeshInstance3D>("TableContact");
        contact.Visible = Support is null;
        if (arrival != null)
        {
            AnimateArrival(arrival, contact.Visible ? contact : null);
        }
    }

    private void MeasureCollision()
    {
        var collision = GetNode<CollisionShape3D>("Collision");
        if (collision.Shape is not ConcavePolygonShape3D shape || shape.GetFaces() is not { Length: > 0 } vertices)
        {
            throw new InvalidOperationException($"Missing pickup collision mesh at '{GetPath()}'.");
        }

        // Transform the actual vertices so a tilted pickup lands on its lowest point.
        Transform3D local = collision.Transform;
        Basis basis = Basis;
        Vector3 first = local * vertices[0];
        _bounds = new Aabb(first, Vector3.Zero);
        _collisionBounds = new Aabb(basis * first, Vector3.Zero);
        foreach (Vector3 vertex in vertices)
        {
            Vector3 point = local * vertex;
            _bounds = _bounds.Expand(point);
            _collisionBounds = _collisionBounds.Expand(basis * point);
        }
    }

    internal void BindSupport()
    {
        if (Support is not { } lower)
        {
            return;
        }

        if (lower.GetParent() != GetParent() || lower._above != null || lower.Support?.Support != null
            || Mathf.Abs(Bottom - lower.Top) > 0.01f || !LandingBounds.Grow(0.01f).Intersects(lower.LandingBounds))
        {
            throw new InvalidOperationException($"Invalid pickup support at '{GetPath()}'.");
        }

        lower._above = this;
    }

    private float Bottom => _landingY + _collisionBounds.Position.Y;
    private float Top => _landingY + _collisionBounds.End.Y;
    private Aabb LandingBounds => new(_collisionBounds.Position + new Vector3(Position.X, _landingY, Position.Z), _collisionBounds.Size);

    internal void ReleaseSupport(bool animate)
    {
        _fall?.Kill();
        if (Support is { } lower)
        {
            lower._above = _above;
        }

        if (_above is null)
        {
            return;
        }

        // Resolve the full stack immediately. A second pickup during the tween
        // must use the final surface, never an intermediate animation frame.
        _above.Support = Support;
        float surface = Support?.Top ?? Bottom;
        float drop = _above.Position.Y + _above._collisionBounds.Position.Y - surface;
        float duration = animate && drop > 0 ? Mathf.Clamp(Mathf.Sqrt(2f * drop / 9.8f), 0.12f, 0.32f) : 0f;
        for (RoomItem? item = _above; item != null; item = item._above)
        {
            item.LandOn(surface, duration);
            surface = item.Top;
        }
    }

    private void LandOn(float surface, float duration)
    {
        _fall?.Kill();
        _landingY = surface - _collisionBounds.Position.Y;
        if (duration == 0)
        {
            FinishLanding();
            return;
        }

        _fall = CreateTween();
        _fall.TweenProperty(this, "position:y", _landingY, duration)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        _fall.TweenCallback(Callable.From(FinishLanding));
    }

    private void FinishLanding()
    {
        Position = new Vector3(Position.X, _landingY, Position.Z);
        GetNode<MeshInstance3D>("TableContact").Visible = Support is null;
        _fall = null;
    }

    internal bool HasItemAbove => _above != null;

    internal bool IsAbove(RoomItem lower) => Support == lower || Support?.Support == lower;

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
