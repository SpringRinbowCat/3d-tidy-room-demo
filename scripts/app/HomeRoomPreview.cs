using Godot;

namespace TidyRoom.App;

/// <summary>
/// Orbits the home preview within the room's open, upper corner.
/// </summary>
internal sealed class HomeRoomPreview
{
    // This arc stays in front of both walls and above the base.
    private const float MaxYaw = 12.0f;
    private const float MaxTilt = 3.0f;
    private const float TurnPerViewport = 72.0f;
    private const int MousePointer = -1;

    private readonly Camera3D _camera;
    private readonly Transform3D _restPose;
    private readonly Aabb _roomBounds;
    private readonly Vector3 _pivot;
    private Tween? _returnTween;
    private Vector2 _angles;
    private Vector2 _lastPoint;
    private int? _pointer;

    public HomeRoomPreview(Camera3D camera, Node3D interior)
    {
        _camera = camera;
        _restPose = camera.GlobalTransform;
        _roomBounds = new Aabb(interior.GlobalPosition, Vector3.Zero);
        foreach (Node child in interior.FindChildren("*", "MeshInstance3D", recursive: true, owned: false))
        {
            if (child is MeshInstance3D { Mesh: not null } mesh)
            {
                _roomBounds = _roomBounds.Merge(mesh.GlobalTransform * mesh.GetAabb());
            }
        }

        Vector3 back = _restPose.Basis.Z;
        _pivot = _restPose.Origin + back * (_roomBounds.GetCenter() - _restPose.Origin).Dot(back);
    }

    public bool Begin(InputEvent input)
    {
        if (_pointer.HasValue)
        {
            return false;
        }

        switch (input)
        {
            case InputEventScreenTouch { Pressed: true, Canceled: false } touch:
                return StartDrag(touch.Index, touch.Position);
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mouse:
                return StartDrag(MousePointer, mouse.Position);
            default:
                return false;
        }
    }

    public bool Continue(InputEvent input)
    {
        switch (input)
        {
            case InputEventScreenDrag drag when _pointer == drag.Index:
                Drag(drag.Position);
                return true;
            case InputEventScreenTouch touch when _pointer == touch.Index && (!touch.Pressed || touch.Canceled):
            case InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left } when _pointer == MousePointer:
                EndDrag();
                return true;
            case InputEventMouseMotion mouse when _pointer == MousePointer:
                Drag(mouse.Position);
                return true;
            default:
                return false;
        }
    }

    public void EndDrag()
    {
        if (!_pointer.HasValue)
        {
            return;
        }

        _pointer = null;
        // A stationary press has no camera movement to return from.
        if (!_angles.IsZeroApprox())
        {
            _returnTween = _camera.CreateTween();
            _returnTween.TweenMethod(Callable.From<Vector2>(ApplyAngles), _angles, Vector2.Zero, 0.28)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        }
    }

    public void Reset()
    {
        _pointer = null;
        StopReturn();
        ApplyAngles(Vector2.Zero);
    }

    private bool StartDrag(int pointer, Vector2 point)
    {
        Vector2 first = _camera.UnprojectPosition(_roomBounds.Position);
        var bounds = new Rect2(first, Vector2.Zero);
        for (int corner = 1; corner < 8; corner++)
        {
            bounds = bounds.Expand(_camera.UnprojectPosition(_roomBounds.GetEndpoint(corner)));
        }

        if (!bounds.HasPoint(point))
        {
            return false;
        }

        StopReturn();
        _pointer = pointer;
        _lastPoint = point;
        return true;
    }

    private void Drag(Vector2 point)
    {
        float height = Mathf.Max(1.0f, _camera.GetViewport().GetVisibleRect().Size.Y);
        Vector2 movement = (_lastPoint - point) * (TurnPerViewport / height);
        _lastPoint = point;
        ApplyAngles(new Vector2(
            Mathf.Clamp(_angles.X + movement.X, -MaxYaw, MaxYaw),
            Mathf.Clamp(_angles.Y + movement.Y * 0.45f, -MaxTilt, MaxTilt)));
    }

    private void ApplyAngles(Vector2 angles)
    {
        _angles = angles;
        if (angles.IsZeroApprox())
        {
            _camera.GlobalTransform = _restPose;
            return;
        }

        var yaw = new Basis(Vector3.Up, Mathf.DegToRad(angles.X));
        var tilt = new Basis(yaw * _restPose.Basis.X, Mathf.DegToRad(angles.Y));
        Basis orbit = tilt * yaw;
        _camera.GlobalTransform = new Transform3D(
            orbit * _restPose.Basis, _pivot + orbit * (_restPose.Origin - _pivot));
    }

    private void StopReturn()
    {
        _returnTween?.Kill();
        _returnTween = null;
    }
}
