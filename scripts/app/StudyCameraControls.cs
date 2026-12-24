using Godot;

namespace TidyRoom.App;

/// <summary>
/// Handles taps and camera gestures that start in the play area.
/// </summary>
internal sealed class StudyCameraControls
{
    public const float MaxZoom = 2.0f;
    private const float DragThreshold = 9.0f;
    private const float PinchMinimumDistance = 12.0f;
    private const float WheelZoomStep = 1.12f;
    private const double ReturnDuration = 0.20;

    private readonly Camera3D _camera;
    private readonly Vector3 _defaultPosition;
    private readonly float _projectionDepth;
    private readonly float _defaultSize;
    private readonly float _referenceAspect;
    private readonly Dictionary<int, Vector2> _touches = new();
    private float _viewportAspect = 1.0f;
    private float _projectionScale = 1.0f;
    private Vector2 _touchStart;
    private bool _touchGesture;
    private Vector2 _mouseStart;
    private Vector2 _mousePosition;
    private bool _mouseDown;
    private bool _mouseDragged;
    private bool _holdingItem;
    private Tween? _viewTween;
    private float? _sizeBeforeHint;

    public StudyCameraControls(Camera3D camera)
    {
        _camera = camera;
        _defaultPosition = camera.GlobalPosition;
        _referenceAspect = AspectRatio(camera.GetWindow().ContentScaleSize);
        // Keep zoom and pan in world units on a camera-facing plane through the room origin.
        _projectionDepth = -camera.ToLocal(Vector3.Zero).Z;
        _defaultSize = 2f * _projectionDepth * Mathf.Tan(Mathf.DegToRad(camera.Fov) * 0.5f);
        ViewSize = _defaultSize;
    }

    public float ViewSize { get; private set; }
    public bool CanStillTap => (_mouseDown && !_mouseDragged) || (_touches.Count == 1 && !_touchGesture);
    public bool GestureLocked { get; set; }
    public bool PracticingZoom { get; set; }

    // Once the outline appears, this press can only collect or cancel.
    // Keep that decision after dragging removes the outline, until release or pinch.
    public void BeginItemHold() => _holdingItem = true;

    public void PracticeZoom()
    {
        PracticingZoom = false;
        // Zoom around the room center, even when the wheel is at a screen edge.
        SetViewSize(_defaultSize / 1.2f);
    }

    public void RestoreTutorialView()
    {
        var tween = _camera.CreateTween();
        tween.TweenMethod(Callable.From<float>(SetViewSize), ViewSize, _defaultSize, .24)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
    }

    private bool AtDefaultScaleOrWider =>
        ViewSize >= _defaultSize || Mathf.IsEqualApprox(ViewSize, _defaultSize);

    public void ResizeViewport()
    {
        Vector2 viewportSize = _camera.GetViewport().GetVisibleRect().Size;
        if (viewportSize.X <= 0.0f || viewportSize.Y <= 0.0f)
        {
            return;
        }

        _viewportAspect = AspectRatio(viewportSize);
        // Keep the reference width visible as extra space is added above and below.
        _projectionScale = Mathf.Max(1.0f, _referenceAspect / _viewportAspect);
        SetViewSize(ViewSize);
    }

    public void SetViewSize(float size)
    {
        ViewSize = size;
        _camera.Fov = Mathf.RadToDeg(2f * Mathf.Atan(size * _projectionScale / (2f * _projectionDepth)));
    }

    public void ResetView(float zoom = 1.0f)
    {
        ClearPointers();
        StopViewTween();
        _sizeBeforeHint = null;
        _camera.GlobalPosition = _defaultPosition;
        SetViewSize(_defaultSize / zoom);
    }

    public void FocusHint(Vector3 target)
    {
        _sizeBeforeHint ??= ViewSize;
        float size = Mathf.Min(ViewSize, _defaultSize / 1.7f);
        AnimateView(ClampPosition(target, size), size, .32);
    }

    // Hand placement for subsequent mandatory picks requires the full authored frame.
    public void FrameLesson() => AnimateView(_defaultPosition, _defaultSize, .26);

    public void ReleaseHint()
    {
        if (_sizeBeforeHint is not { } size) return;
        _sizeBeforeHint = null;
        StopViewTween();
        if (Mathf.IsEqualApprox(size, ViewSize)) return;
        _viewTween = _camera.CreateTween();
        _viewTween.TweenMethod(Callable.From<float>(SetViewSize), ViewSize, size, .26)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
    }

    private void AnimateView(Vector3 position, float size, double duration)
    {
        StopViewTween();
        _viewTween = _camera.CreateTween().SetParallel()
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        _viewTween.TweenProperty(_camera, "global_position", position, duration);
        _viewTween.TweenMethod(Callable.From<float>(SetViewSize), ViewSize, size, duration);
    }

    public Vector2 FrameReturn(Vector3 target)
    {
        StopViewTween();
        Vector2 point = _camera.UnprojectPosition(target);
        Vector2 viewport = _camera.GetViewport().GetVisibleRect().Size;
        if (AtDefaultScaleOrWider || new Rect2(60, 130, viewport.X - 120, viewport.Y - 350).HasPoint(point))
            return point;

        // After a pan the original location can be offscreen. Move the view during
        // the flight, aiming at the final projection so the icon follows a straight line.
        var position = ClampPosition(target, ViewSize);
        Vector2 landing = _camera.UnprojectPosition(target + _camera.GlobalPosition - position);
        AnimateView(position, ViewSize, .22);
        return landing;
    }

    public void FrameCleanRoom(Tween tween)
    {
        StopViewTween();
        tween.TweenProperty(_camera, "global_position", _defaultPosition, 0.48)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenMethod(Callable.From<float>(SetViewSize), ViewSize, _defaultSize * 1.06f, 0.48)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }

    public void CancelGesture()
    {
        if (_touches.Count > 0 || _mouseDown) EndGesture();
    }

    private void EndGesture()
    {
        // At default zoom the lens can leave the view off-center. Only a drag should recenter it.
        if ((_touchGesture || _mouseDragged) && !_holdingItem) ReturnToCenter();
        ClearPointers();
    }

    private void ClearPointers()
    {
        _touches.Clear();
        _touchGesture = false;
        _mouseDown = false;
        _holdingItem = false;
    }

    public bool Begin(InputEvent input)
    {
        switch (input)
        {
            case InputEventScreenTouch { Pressed: true, Canceled: false } touch when _touches.Count == 0 && !_mouseDown:
                StopViewTween();
                _touchStart = touch.Position;
                _touchGesture = false;
                _touches.Add(touch.Index, touch.Position);
                return true;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mouse when _touches.Count == 0 && !_mouseDown:
                StopViewTween();
                _mouseStart = _mousePosition = mouse.Position;
                _mouseDown = true;
                _mouseDragged = false;
                return true;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel
                when (!GestureLocked || PracticingZoom) && _touches.Count == 0 && !_mouseDown:
                StopViewTween();
                float direction = wheel.ButtonIndex == MouseButton.WheelUp ? -1.0f : 1.0f;
                float steps = wheel.Factor > 0.0f ? wheel.Factor : 1.0f;
                MoveView(wheel.Position, wheel.Position, Mathf.Pow(WheelZoomStep, direction * steps));
                return true;
            default:
                return false;
        }
    }

    public bool Continue(InputEvent input, out bool tapped)
    {
        tapped = false;
        switch (input)
        {
            case InputEventScreenTouch touch when _touches.Count > 0:
                if (touch.Pressed && !touch.Canceled)
                {
                    if (_touches.TryAdd(touch.Index, touch.Position))
                    {
                        _holdingItem = false;
                        _touchGesture = true;
                    }

                    return true;
                }

                if (!_touches.Remove(touch.Index))
                {
                    return false;
                }

                if (_touches.Count == 0)
                {
                    tapped = !_touchGesture && !touch.Canceled && IsTap(_touchStart, touch.Position);
                    EndGesture();
                }

                return true;
            case InputEventScreenDrag drag when _touches.TryGetValue(drag.Index, out Vector2 previous):
                MoveTouch(drag.Index, previous, drag.Position);
                return true;
            case InputEventMouseMotion motion when _mouseDown:
                Drag(_mouseStart, _mousePosition, motion.Position, ref _mouseDragged);
                _mousePosition = motion.Position;
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } mouse when _mouseDown:
                tapped = !_mouseDragged && !mouse.Canceled && IsTap(_mouseStart, mouse.Position);
                EndGesture();
                return true;
            default:
                return false;
        }
    }

    private void MoveTouch(int index, Vector2 previous, Vector2 current)
    {
        _touches[index] = current;
        if (_touches.Count == 1)
        {
            Drag(_touchStart, previous, current, ref _touchGesture);
        }
        else if (_touches.Count == 2)
        {
            foreach ((int otherIndex, Vector2 other) in _touches)
            {
                if (otherIndex != index)
                {
                    float previousDistance = Mathf.Max(PinchMinimumDistance, previous.DistanceTo(other));
                    float currentDistance = Mathf.Max(PinchMinimumDistance, current.DistanceTo(other));
                    MoveView((previous + other) * 0.5f, (current + other) * 0.5f, previousDistance / currentDistance);
                    break;
                }
            }
        }
    }

    private void Drag(Vector2 start, Vector2 previous, Vector2 current, ref bool dragging)
    {
        if (!dragging)
        {
            if (IsTap(start, current))
            {
                return;
            }

            dragging = true;
            previous = start;
        }

        if (!_holdingItem) MoveView(previous, current);
    }

    private void MoveView(Vector2 previous, Vector2 current, float? sizeScale = null)
    {
        if (GestureLocked)
        {
            if (PracticingZoom && sizeScale is < 1f) PracticeZoom();
            return;
        }
        Vector3 anchor = _camera.ProjectPosition(previous, _projectionDepth);
        if (sizeScale is { } scale)
        {
            // Only a manual zoom overrides the lens's saved magnification.
            if (!Mathf.IsEqualApprox(scale, 1f)) _sizeBeforeHint = null;
            SetViewSize(Mathf.Clamp(ViewSize * scale, _defaultSize / MaxZoom, _defaultSize * 1.15f));
            if (AtDefaultScaleOrWider)
            {
                _camera.GlobalPosition = _defaultPosition;
                return;
            }
        }

        Vector3 desiredPosition = _camera.GlobalPosition + anchor - _camera.ProjectPosition(current, _projectionDepth);
        _camera.GlobalPosition = ClampPosition(desiredPosition, ViewSize);
    }

    private Vector3 ClampPosition(Vector3 desiredPosition, float size)
    {
        // Project onto the camera plane without changing the distance to the room.
        Vector3 offset = desiredPosition - _defaultPosition;
        Basis basis = _camera.GlobalBasis;
        float extraTravel = Mathf.Max(0.0f, _defaultSize - size) * _projectionScale * 0.5f;
        float limitX = 1.6f + extraTravel * _viewportAspect;
        float limitY = 1.25f + extraTravel;
        float x = Mathf.Clamp(offset.Dot(basis.X), -limitX, limitX);
        float y = Mathf.Clamp(offset.Dot(basis.Y), -limitY, limitY);
        return _defaultPosition + basis.X * x + basis.Y * y;
    }

    private void ReturnToCenter()
    {
        if (!AtDefaultScaleOrWider || _camera.GlobalPosition.IsEqualApprox(_defaultPosition))
        {
            return;
        }

        StopViewTween();
        _viewTween = _camera.CreateTween();
        _viewTween.TweenProperty(_camera, "global_position", _defaultPosition, ReturnDuration)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }

    private void StopViewTween()
    {
        _viewTween?.Kill();
        _viewTween = null;
    }

    private static bool IsTap(Vector2 start, Vector2 end) =>
        start.DistanceSquaredTo(end) < DragThreshold * DragThreshold;

    private static float AspectRatio(Vector2 size) => size.X / Mathf.Max(1.0f, size.Y);
}
