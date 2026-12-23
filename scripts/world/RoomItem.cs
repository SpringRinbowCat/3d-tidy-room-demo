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
    private readonly List<RoomItem> _above = [];
    private Tween? _fall;
    private float _landingY;
    private Aabb _collisionBounds;
    private Aabb _visualBounds;
    private readonly List<(MeshInstance3D Part, TriangleMesh Surface)> _surfaces = [];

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

    // Either a standing object or a stack blocks this independent pickup.
    // Removing either layer breaks the sight line.
    [Export] public RoomItem? BehindStack { get; set; }
    private RoomItem? _occluder;
    internal bool IsConcealed => _occluder != null;

    // Angled objects use authored poses in RoomItems space. Ordinary stacks
    // continue to derive their landing heights from the collision geometry.
    [Export] public Marker3D? RestPose { get; set; }
    [Export] public RoomItem? SecondarySupport { get; set; }
    [Export] public Marker3D? PrimaryOnlyPose { get; set; }
    [Export] public Marker3D? SecondaryOnlyPose { get; set; }
    [Export] public Vector3 Hinge { get; set; }
    [Export] public ShaderMaterial? CompressionMaterial { get; set; }

    public TrayItem Item { get; private set; } = null!;

    public Vector3 FocusPosition => ToGlobal(_bounds.GetCenter());

    private Vector3 _modelScale;
    private Transform3D _initialPose;
    private RoomItem? _initialSupport;
    private RoomItem? _initialSecondary;
    private RoomItem? _initialBehind;

    internal void Retire()
    {
        Hide();
        SetCollisionLayerValue(2, false);
        _highlight?.Kill();
    }

    private void ResetPose()
    {
        _fall?.Kill();
        _highlight?.Kill();
        CompressionMaterial?.SetShaderParameter("compression", Vector2.Zero);
        _model.Scale = _modelScale;
        Transform = _initialPose;
        Support = _initialSupport;
        SecondarySupport = _initialSecondary;
        BehindStack = _initialBehind;
        SetOccluder(null);
        _above.Clear();
        Show();
    }

    internal void Activate(TrayItem item, Tween? arrival)
    {
        Item = item;
        if (_surfaces.Count == 0) CaptureModel();
        else ResetPose();
        _landingY = Position.Y;
        var contact = GetNode<MeshInstance3D>("TableContact");
        contact.Visible = Support is null;
        if (arrival != null) AnimateArrival(arrival, contact.Visible ? contact : null);
    }

    internal void WarmPicking()
    {
        if (_surfaces.Count == 0) CaptureModel();
    }

    private void CaptureModel()
    {
        _initialPose = Transform;
        _initialSupport = Support;
        _initialSecondary = SecondarySupport;
        _initialBehind = BehindStack;
        _model = GetNode<Node3D>("ItemModel");
        _modelScale = _model.Scale;
        MeasureCollision();
        // Read the existing model's triangles for picking. The contact shadow is a sibling.
        Transform3D inverse = _model.GlobalTransform.AffineInverse();
        foreach (var part in _model.FindChildren("*", "MeshInstance3D", owned: false).Cast<MeshInstance3D>())
        {
            Aabb bounds = (inverse * part.GlobalTransform) * part.GetAabb();
            _visualBounds = _surfaces.Count == 0 ? bounds : _visualBounds.Merge(bounds);
            _surfaces.Add((part, part.Mesh.GenerateTriangleMesh()));
        }
    }

    internal Vector3[] HullVertices()
    {
        var collision = GetNode<CollisionShape3D>("Collision");
        if (collision.Shape is ConcavePolygonShape3D mesh && mesh.GetFaces() is { Length: > 0 } vertices)
            return vertices;
        if (collision.Shape is BoxShape3D box)
        {
            var bounds = new Aabb(-box.Size / 2, box.Size);
            return Enumerable.Range(0, 8).Select(bounds.GetEndpoint).ToArray();
        }
        throw new InvalidOperationException($"Missing pickup collision mesh at '{GetPath()}'.");
    }

    private void MeasureCollision()
    {
        var collision = GetNode<CollisionShape3D>("Collision");
        var vertices = HullVertices();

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
            if (RestPose != null || SecondarySupport != null) throw InvalidSupport();
            BindSightLine();
            return;
        }

        if (lower == this || lower.GetParent() != GetParent() || lower.Support == this ||
            lower.Support?.Support != null || lower.RestPose != null || lower.IsConcealed || lower.BehindStack != null)
        {
            throw InvalidSupport();
        }

        if (RestPose != null)
        {
            if (RestPose.GetParent() != GetParent() || lower.Support != null)
                throw InvalidSupport();
            if (SecondarySupport is { } other)
            {
                if (other == this || other == lower || other.CategoryId == lower.CategoryId || other.GetParent() != GetParent() ||
                    other.Support != null || other.IsConcealed ||
                    PrimaryOnlyPose?.GetParent() != GetParent() || SecondaryOnlyPose?.GetParent() != GetParent())
                    throw InvalidSupport();
                other._above.Add(this);
            }
        }
        else if (SecondarySupport != null || Mathf.Abs(Bottom - lower.Top) > 0.01f ||
                 !LandingBounds.Grow(0.01f).Intersects(lower.LandingBounds))
        {
            throw InvalidSupport();
        }

        BindSightLine();
        lower._above.Add(this);
    }

    private void BindSightLine()
    {
        if (BehindStack is { } behind)
        {
            if (RestPose != null || Support?.Support != null || behind.Support != null || behind.BehindStack != null ||
                behind._above.Count != 0 ||
                behind == Support || behind == this || behind.GetParent() != GetParent() || behind.IsConcealed)
                throw InvalidSupport();
            behind.SetOccluder(this);
        }
    }

    private void SetOccluder(RoomItem? owner)
    {
        _occluder = owner;
        SetCollisionLayerValue(2, owner == null);
    }

    private void RevealBehind()
    {
        BehindStack?.SetOccluder(null);
        BehindStack = null;
    }

    private InvalidOperationException InvalidSupport() => new($"Invalid pickup support at '{GetPath()}'.");

    private float Bottom => _landingY + _collisionBounds.Position.Y;
    private float Top => _landingY + _collisionBounds.End.Y;
    private Aabb LandingBounds => new(_collisionBounds.Position + new Vector3(Position.X, _landingY, Position.Z), _collisionBounds.Size);

    internal void ReleaseSupport(bool animate)
    {
        _fall?.Kill();
        // Older checkpoints can contain a pick that now starts behind a stack.
        if (_occluder?.BehindStack == this) _occluder.BehindStack = null;
        RevealBehind();
        Support?._above.Remove(this);
        SecondarySupport?._above.Remove(this);

        foreach (RoomItem upper in _above)
        {
            upper.RevealBehind();
            if (upper.RestPose != null)
            {
                upper.LoseContact(this, animate);
                continue;
            }

            upper.Support = Support;
            Support?._above.Add(upper);
            float surface = Support?.Top ?? Bottom;
            float drop = upper.Position.Y + upper._collisionBounds.Position.Y - surface;
            float duration = animate && drop > 0 ? Mathf.Clamp(Mathf.Sqrt(2f * drop / 9.8f), 0.12f, 0.32f) : 0f;
            upper.LandOn(surface, duration);
        }
        _above.Clear();
    }

    private void LoseContact(RoomItem removed, bool animate)
    {
        Vector2 side = Support == removed ? new Vector2(1, 0) : new Vector2(0, 1);
        if (Support == removed) Support = null;
        if (SecondarySupport == removed) SecondarySupport = null;
        Marker3D pose = Support != null ? PrimaryOnlyPose! : SecondarySupport != null ? SecondaryOnlyPose! : RestPose!;
        _fall?.Kill();
        CompressionMaterial?.SetShaderParameter("compression", Vector2.Zero);
        Transform3D from = Transform;
        Transform3D to = pose.Transform;
        _landingY = to.Origin.Y;
        if (!animate)
        {
            Transform = to;
            FinishLanding();
            return;
        }

        // Interpolate the contact point so a book rotates around its resting edge.
        // A second tap starts at the current pose but resolves the remaining supports immediately.
        // Slerp requires a pure rotation. A scaled book must keep its size throughout the fall.
        Quaternion startRotation = from.Basis.GetRotationQuaternion();
        Quaternion endRotation = to.Basis.GetRotationQuaternion();
        Vector3 start = from * Hinge;
        Vector3 end = to * Hinge;
        float duration = Mathf.Clamp(Mathf.Sqrt(2f * Mathf.Abs(from.Origin.Y - _landingY) / 9.8f), 0.12f, 0.32f);
        _fall = CreateTween();
        _fall.TweenMethod(Callable.From<float>(t =>
        {
            var rotation = new Basis(startRotation.Slerp(endRotation, t));
            Basis basis = rotation * Basis.FromScale(from.Basis.Scale.Lerp(to.Basis.Scale, t));
            Transform = new Transform3D(basis, start.Lerp(end, t) - basis * Hinge);
        }), 0f, 1f, duration).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        _fall.TweenCallback(Callable.From(() => Transform = to));
        if (CompressionMaterial is { } cushion)
        {
            var compress = Callable.From<float>(amount => cushion.SetShaderParameter("compression", side * amount));
            _fall.TweenMethod(compress, 0f, 0.18f, 0.045);
            _fall.TweenMethod(compress, 0.18f, 0f, 0.14).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        }
        _fall.TweenCallback(Callable.From(FinishLanding));
    }

    private void LandOn(float surface, float duration)
    {
        _fall?.Kill();
        _landingY = surface - _collisionBounds.Position.Y;
        foreach (RoomItem upper in _above)
        {
            upper.LandOn(Top, duration);
        }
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
        GetNode<MeshInstance3D>("TableContact").Visible = Support is null && SecondarySupport is null;
        _fall = null;
    }

    // Test the visible surface, including gaps such as a mug handle over a book.
    // Support collision hulls are intentionally simpler than the rendered outlines.
    internal Aabb VisualBounds => _model.GlobalTransform * _visualBounds;

    internal float HitDistanceSquared(Vector3 start, Vector3 end)
    {
        Transform3D inverse = _model.GlobalTransform.AffineInverse();
        if (!_visualBounds.IntersectsSegment(inverse * start, inverse * end))
            return float.PositiveInfinity;

        float closest = float.PositiveInfinity;
        foreach (var (part, surface) in _surfaces)
        {
            if (!part.IsVisibleInTree()) continue;
            Transform3D transform = part.GlobalTransform;
            inverse = transform.AffineInverse();
            Vector3 a = inverse * start, b = inverse * end;
            if (!part.GetAabb().IntersectsSegment(a, b)) continue;
            using var hit = surface.IntersectSegment(a, b);
            if (hit.TryGetValue("position", out Variant point))
                closest = Math.Min(closest, start.DistanceSquaredTo(transform * point.AsVector3()));
        }
        return closest;
    }

    public float GetFocusRadius(Camera3D camera, Vector2 center)
    {
        float radius = 0.0f;
        for (int corner = 0; corner < 8; corner++)
        {
            Vector2 point = camera.UnprojectPosition(ToGlobal(_bounds.GetEndpoint(corner)));
            radius = Math.Max(radius, center.DistanceTo(point));
        }

        return radius;
    }

    internal void SetHintLayer(int layer, bool enabled)
    {
        foreach (var (part, _) in _surfaces) part.SetLayerMaskValue(layer, enabled);
    }

    public void Highlight()
    {
        _highlight?.Kill();
        _model.Scale = _modelScale * 1.12f;
        _highlight = CreateTween();
        _highlight.TweenProperty(_model, "scale", _modelScale, 0.24)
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
