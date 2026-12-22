using Godot;

namespace TidyRoom.App;

/// <summary>
/// Handles taps and camera gestures that start in the play area.
/// </summary>
internal sealed class StudyCameraControls(Camera3D camera)
{
    private const float DragThreshold = 9.0f;
    private const float PinchMinimumDistance = 12.0f;
    private const float WheelZoomStep = 1.12f;
    private const double ReturnDuration = 0.20;

    private readonly Vector3 _defaultPosition = camera.GlobalPosition;
    private readonly float _defaultSize = camera.Size;
    private readonly Dictionary<int, Vector2> _touches = new();
    private Vector2 _touchStart;
    private bool _touchGesture;
    private Vector2 _mouseStart;
    private Vector2 _mousePosition;
    private bool _mouseDown;
    private bool _mouseDragged;
    private Tween? _returnTween;

    private bool AtDefaultScaleOrWider =>
        camera.Size >= _defaultSize || Mathf.IsEqualApprox(camera.Size, _defaultSize);

    public void ResetView(float zoom = 1.0f)
    {
        ClearPointers();
        StopReturn();
        camera.GlobalPosition = _defaultPosition;
        camera.Size = _defaultSize / zoom;
    }

    public void CancelGesture()
    {
        if (_touches.Count > 0 || _mouseDown)
        {
            ClearPointers();
            ReturnToCenter();
        }
    }

    private void ClearPointers()
    {
        _touches.Clear();
        _touchGesture = false;
        _mouseDown = false;
    }

    public bool Begin(InputEvent input)
    {
        switch (input)
        {
            case InputEventScreenTouch { Pressed: true, Canceled: false } touch when _touches.Count == 0 && !_mouseDown:
                StopReturn();
                _touchStart = touch.Position;
                _touchGesture = false;
                _touches.Add(touch.Index, touch.Position);
                return true;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mouse when _touches.Count == 0 && !_mouseDown:
                StopReturn();
                _mouseStart = _mousePosition = mouse.Position;
                _mouseDown = true;
                _mouseDragged = false;
                return true;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel
                when _touches.Count == 0 && !_mouseDown:
                StopReturn();
                float direction = wheel.ButtonIndex == MouseButton.WheelUp ? -1.0f : 1.0f;
                float steps = wheel.Factor > 0.0f ? wheel.Factor : 1.0f;
                MoveView(wheel.Position, wheel.Position, Mathf.Pow(WheelZoomStep, direction * steps));
                return true;
            default:
                return false;
        }
    }

    public bool Continue(InputEvent input, out Vector2? tap)
    {
        tap = null;
        switch (input)
        {
            case InputEventScreenTouch touch when _touches.Count > 0:
                if (touch.Pressed && !touch.Canceled)
                {
                    if (_touches.TryAdd(touch.Index, touch.Position))
                    {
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
                    if (!_touchGesture && !touch.Canceled && IsTap(_touchStart, touch.Position))
                    {
                        tap = touch.Position;
                    }

                    ReturnToCenter();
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
                _mouseDown = false;
                if (!_mouseDragged && !mouse.Canceled && IsTap(_mouseStart, mouse.Position))
                {
                    tap = mouse.Position;
                }

                ReturnToCenter();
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

        MoveView(previous, current);
    }

    private void MoveView(Vector2 previous, Vector2 current, float? sizeScale = null)
    {
        // Orthographic projection preserves the pointed-at part of the room while the gesture moves.
        const float projectionDepth = 1.0f;
        Vector3 anchor = camera.ProjectPosition(previous, projectionDepth);
        if (sizeScale is { } scale)
        {
            camera.Size = Mathf.Clamp(camera.Size * scale, _defaultSize * 0.5f, _defaultSize * 1.15f);
            if (AtDefaultScaleOrWider)
            {
                camera.GlobalPosition = _defaultPosition;
                return;
            }
        }

        Vector3 desiredPosition = camera.GlobalPosition + anchor - camera.ProjectPosition(current, projectionDepth);
        Vector3 offset = desiredPosition - _defaultPosition;
        Basis basis = camera.GlobalBasis;
        Vector2 viewport = camera.GetViewport().GetVisibleRect().Size;
        float aspect = viewport.X / Mathf.Max(1.0f, viewport.Y);
        float extraTravel = Mathf.Max(0.0f, _defaultSize - camera.Size) * 0.5f;
        float limitX = 1.6f + extraTravel * aspect;
        float limitY = 1.25f + extraTravel;
        float x = Mathf.Clamp(offset.Dot(basis.X), -limitX, limitX);
        float y = Mathf.Clamp(offset.Dot(basis.Y), -limitY, limitY);
        camera.GlobalPosition = _defaultPosition + basis.X * x + basis.Y * y;
    }

    private void ReturnToCenter()
    {
        if (!AtDefaultScaleOrWider || camera.GlobalPosition.IsEqualApprox(_defaultPosition))
        {
            return;
        }

        StopReturn();
        _returnTween = camera.CreateTween();
        _returnTween.TweenProperty(camera, "global_position", _defaultPosition, ReturnDuration)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }

    private void StopReturn()
    {
        _returnTween?.Kill();
        _returnTween = null;
    }

    private static bool IsTap(Vector2 start, Vector2 end) =>
        start.DistanceSquaredTo(end) < DragThreshold * DragThreshold;
}
