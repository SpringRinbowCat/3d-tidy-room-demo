using Godot;

namespace TidyRoom.App;

public partial class StudyRound
{
    private readonly CanvasLayer _tapLayer = new() { Name = "TapFeedback", Layer = 20 };
    private readonly HashSet<int> _tapTouches = [];
    private Vector2? _tapStart;

    private void SetupTapFeedback()
    {
        AddChild(_tapLayer);
        // Let Godot resolve overlapping controls. Only an active control receiving
        // the press consumes its feedback, so disabled buttons count as empty.
        foreach (Node panel in new Node[] { _home, _settings, _orderPanel, _trayPanel, _bar })
        {
            foreach (BaseButton button in panel.FindChildren("*", "BaseButton", true, false))
                button.ButtonDown += CancelEmptyTap;
        }
        foreach (Slider slider in _settings.FindChildren("*", "Slider", true, false))
            slider.DragStarted += CancelEmptyTap;
    }

    private void CancelEmptyTap() => _tapStart = null;

    // Observe without consuming input, including taps intercepted by the HUD.
    private void ObserveTap(InputEvent input)
    {
        if (input.Device == InputEvent.DeviceIdEmulation) return;
        switch (input)
        {
            case InputEventScreenTouch touch:
                if (touch.Pressed && !touch.Canceled)
                {
                    _tapTouches.Add(touch.Index);
                    _tapStart = _tapTouches.Count == 1 ? touch.Position : null;
                }
                else if (_tapTouches.Remove(touch.Index)) FinishTap(touch.Position, touch.Canceled);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } mouse when _tapTouches.Count == 0:
                if (mouse.Pressed && !mouse.Canceled) _tapStart = mouse.Position;
                else FinishTap(mouse.Position, mouse.Canceled);
                break;
            case InputEventMouseMotion motion when _tapTouches.Count == 0:
                CheckDragDistance(motion.Position);
                break;
            case InputEventScreenDrag drag:
                CheckDragDistance(drag.Position);
                break;
        }
    }

    private void CheckDragDistance(Vector2 point)
    {
        if (_tapStart is { } start && !StudyCameraControls.IsTap(start, point)) CancelEmptyTap();
    }

    private void FinishTap(Vector2 point, bool canceled)
    {
        if (!canceled && _tapStart is { } start && StudyCameraControls.IsTap(start, point))
            ShowEmptyTap(point);
        CancelEmptyTap();
    }

    private void ShowEmptyTap(Vector2 point)
    {
        _audio.Play(StudySound.EmptyTap);
        var ripple = new Control
        {
            Name = "EmptyTapRing", Position = point, Scale = Vector2.One * .3f,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        ripple.Draw += () =>
        {
            ripple.DrawCircle(Vector2.Zero, 22f, new Color("cb883e"), false, 4f, true);
            ripple.DrawCircle(Vector2.Zero, 22f, new Color("fff5d6"), false, 2.5f, true);
            for (int i = 0; i < 3; i++)
            {
                var offset = Vector2.Up.Rotated(.4f + i * Mathf.Tau / 3) * 29;
                ripple.DrawCircle(offset, 2.8f, new Color("efac48"), true, -1, true);
            }
        };
        _tapLayer.AddChild(ripple);
        var tween = ripple.CreateTween().SetParallel();
        tween.TweenProperty(ripple, "scale", Vector2.One * 1.2f, .3).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(ripple, "modulate:a", 0f, .24).SetDelay(.06);
        tween.Chain().TweenCallback(Callable.From(ripple.QueueFree));
    }
}
