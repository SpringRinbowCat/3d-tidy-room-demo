using TidyRoom.App;
using DTidyRoom.Items;
using Godot;

namespace DTidyRoom.Orders;

/// <summary>
/// Displays the current orders and animates items moving between the room and HUD.
/// </summary>
public partial class OrderPanel : CanvasLayer
{
    internal const int TutorialLayer = 7;
    private const float CardHeight = 84.0f;
    private const float TopMargin = 22.0f;

    private static readonly Color Ink = new("24373b");
    private static readonly Color Progress = new("47655b");
    private static readonly Color Paper = new("fffdf7");

    private readonly HBoxContainer _row = new() { MouseFilter = Control.MouseFilterEnum.Stop };
    private readonly PanelContainer[] _cards = new PanelContainer[OrderBook.MaxSlots];
    private readonly Tween?[] _pulses = new Tween?[OrderBook.MaxSlots];
    private readonly TextureRect[] _icons = new TextureRect[OrderBook.MaxSlots];
    private readonly Label[] _names = new Label[OrderBook.MaxSlots];
    private readonly Label[] _counts = new Label[OrderBook.MaxSlots];
    private readonly Control _flights = new() { Name = "PickupFlights", MouseFilter = Control.MouseFilterEnum.Ignore };
    private TextureRect _hand = null!;
    private TextureRect _mouse = null!;
    private CanvasLayer _backdrop = null!;
    private Button _orderTarget = null!;
    internal event Action? OrderInspected;
    internal Control PreviewButton => _preview;
    private ColorRect _spotlight = null!;
    private ShaderMaterial _spotlightMaterial = null!;
    private CenterContainer _hintRoot = null!;
    private Label _hint = null!;

    private UnlockButton _preview = null!;
    internal event Action? UnlockRequested;

    internal void Preview(OrderProgress? next, ItemImageCatalog images, long coins, bool blocked, bool free = false)
    {
        bool locked = next != null;
        _cards[^1].GetParent<Control>().Visible = !locked && _cards[^1].Visible;
        _preview.Visible = locked;
        _preview.Refresh(coins, blocked && !free, next == null ? null : images.GetImage(next.CategoryId), free);
    }

    internal bool ContainsPoint(Vector2 point) =>
        _row.IsVisibleInTree() && (_row.GetGlobalRect().HasPoint(point) ||
            _cards.Any(card => card.IsVisibleInTree() && card.GetGlobalRect().HasPoint(point)));

    internal Control ExtraSlot => _cards[^1];

    public override void _Ready()
    {
        Layer = 9;
        BuildTutorialSpotlight();
        var root = new CenterContainer { Name = "OrderPanelRoot", MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(root);
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        root.OffsetTop = TopMargin;
        root.OffsetBottom = TopMargin + CardHeight;

        _row.AddThemeConstantOverride("separation", 16);
        root.AddChild(_row);
        for (int slot = 0; slot < OrderBook.MaxSlots; slot++)
        {
            BuildCard(_row, slot);
        }

        _preview = UnlockButton.Create(Unlock.Order, () => UnlockRequested?.Invoke());
        _row.AddChild(_preview);
        BuildTutorialHint();
        AddChild(_flights);
    }

    public void RenderSlot(int slot, OrderProgress? order, ItemImageCatalog itemImages)
    {
        _cards[slot].Visible = order is not null;
        _cards[slot].GetParent<Control>().Visible = order != null;
        if (order is not null)
        {
            _icons[slot].Texture = itemImages.GetImage(order.CategoryId);
            _names[slot].Text = order.DisplayName;
            _counts[slot].Text = $"{order.Collected} / {order.Quantity}";
        }
    }

    public Vector2 GetSlotCenter(int slot)
    {
        // Aim at the resting icon even if the previous pickup is still pulsing.
        PanelContainer card = _cards[slot];
        Vector2 iconCenter = _icons[slot].GetGlobalRect().GetCenter();
        return card.GetParent<Control>().GlobalPosition + card.GetGlobalTransform().AffineInverse() * iconCenter;
    }

    public void PulseOrder(int slot)
    {
        PanelContainer card = _cards[slot];
        _pulses[slot]?.Kill();
        card.PivotOffset = card.Size * 0.5f;
        var pulse = card.CreateTween();
        _pulses[slot] = pulse;
        pulse.TweenProperty(card, "scale", Vector2.One * 1.09f, 0.09)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        pulse.TweenProperty(card, "scale", Vector2.One, 0.18)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
    }

    public void SetTutorialHint(string? text)
    {
        _hint.Text = text ?? string.Empty;
        _hintRoot.Visible = text is not null;
    }

    public void FocusTutorial(Vector2 center, float radius, float horizontalScale = 1f, bool wheel = false)
    {
        SetSpotlight(center, radius, horizontalScale, TutorialLayer, wheel);
    }

    private void SetSpotlight(Vector2 center, float radius, float horizontalScale, int layer, bool wheel = false)
    {
        _backdrop.Layer = layer;
        _spotlightMaterial.SetShaderParameter("viewport_size", _spotlight.Size);
        _spotlightMaterial.SetShaderParameter("focus_point", center);
        _spotlightMaterial.SetShaderParameter("focus_radius", radius);
        _spotlightMaterial.SetShaderParameter("horizontal_scale", horizontalScale);
        _spotlight.Show();

        _mouse.Visible = wheel;
        _hand.Visible = !wheel;
        if (wheel)
        {
            _mouse.Position = center + new Vector2(radius * horizontalScale + 20, -_mouse.Size.Y / 2);
            return;
        }

        // Keep the entire pulsing hand outside the ellipse, including the gold rim.
        const float gap = 9;
        Vector2 offset;
        if (center.Y > 680)
            offset = Vector2.Up * (radius + gap);
        else
        {
            float edge = radius * horizontalScale + gap;
            bool fitsRight = center.X + edge + _hand.Size.Y <= _spotlight.Size.X;
            offset = (fitsRight ? Vector2.Right : Vector2.Left) * edge;
        }
        _hand.Rotation = Vector2.Down.AngleTo(offset);
        _hand.Position = center + offset - _hand.PivotOffset;
    }

    internal void FocusControl(Control target)
    {
        Rect2 rect = target.GetGlobalRect();
        SetSpotlight(rect.GetCenter(), rect.Size.Y * .70f, rect.Size.X / rect.Size.Y, TutorialLayer + 3);
    }

    internal void FocusHiddenOrder()
    {
        _orderTarget.Show();
        FocusControl(_cards[1]);
    }

    public void ClearTutorialFocus()
    {
        _spotlight.Hide();
        _mouse.Hide();
        _orderTarget.Hide();
        _hand.Hide();
    }

    // Keep the room dimmed between tool steps without lighting up the old button.
    internal void DimTutorial()
    {
        FocusTutorial(new Vector2(-100, -100), 1);
        _orderTarget.Hide();
        _hand.Hide();
    }

    public TextureRect HoldPickup(Texture2D texture, Vector2 from)
    {
        // Leave the exposed lower item clear while the previous card is celebrating.
        var icon = CreatePickupIcon(texture, from + Vector2.Up * 34f);
        icon.Scale = Vector2.One * 0.72f;
        icon.Modulate = new Color(1f, 1f, 1f, 0.82f);
        return icon;
    }

    private TextureRect CreatePickupIcon(Texture2D texture, Vector2 from)
    {
        Vector2 iconSize = new(54.0f, 54.0f);
        var icon = new TextureRect
        {
            Texture = texture,
            TextureFilter = Control.TextureFilterEnum.LinearWithMipmaps,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Size = iconSize,
            PivotOffset = iconSize / 2.0f,
            Position = from - iconSize / 2.0f,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _flights.AddChild(icon);
        return icon;
    }

    public void FlyItem(Texture2D texture, Vector2 from, Func<Vector2> target, Action landed, TextureRect? waiting)
    {
        TextureRect icon = waiting ?? CreatePickupIcon(texture, from);
        icon.Modulate = Colors.White;
        Vector2 to = target();
        Vector2 direction = (to - from).Normalized();
        Vector2 start = icon.Position;
        Vector2 recoil = start - direction * Mathf.Clamp(from.DistanceTo(to) * 0.16f, 18.0f, 33.0f);
        var tween = icon.CreateTween();
        tween.TweenProperty(icon, "position", recoil, 0.10)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(icon, "scale", Vector2.One * 1.14f, 0.10);
        tween.TweenMethod(Callable.From<float>(t =>
        {
            Vector2 destination = target() - icon.PivotOffset;
            Vector2 bend = recoil.Lerp(destination, 0.45f) + Vector2.Up * 34.0f;
            icon.Position = recoil.Lerp(bend, t).Lerp(bend.Lerp(destination, t), t);
        }), 0.0f, 1.0f, 0.25).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tween.Parallel().TweenProperty(icon, "scale", Vector2.One * 0.62f, 0.25);
        tween.Parallel().TweenProperty(icon, "modulate:a", 0.0f, 0.06).SetDelay(0.19);
        tween.TweenCallback(Callable.From(() =>
        {
            icon.QueueFree();
            landed();
        }));
    }

    internal void ReturnItem(TextureRect source, Vector2 destination, Action landed)
    {
        // Match the actual slot, including a temporary slot or a just-landed pulse.
        Rect2 rect = source.GetGlobalRect();
        var icon = CreatePickupIcon(source.Texture, rect.GetCenter());
        icon.Name = "UndoFlight";
        icon.Scale = rect.Size / icon.Size;
        source.Hide();

        const double duration = .28;
        var tween = icon.CreateTween().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        tween.TweenProperty(icon, "position", destination - icon.PivotOffset, duration);
        tween.Parallel().TweenProperty(icon, "scale", Vector2.One * .75f, duration);
        tween.TweenCallback(Callable.From(() =>
        {
            icon.Hide();
            icon.QueueFree();
            landed();
        }));
    }

    public void ClearFlights()
    {
        for (int slot = 0; slot < _cards.Length; slot++)
        {
            _pulses[slot]?.Kill();
            _pulses[slot] = null;
            _cards[slot].Scale = Vector2.One;
        }

        foreach (Node icon in _flights.GetChildren())
        {
            _flights.RemoveChild(icon);
            icon.QueueFree();
        }
    }

    public void CelebrateOrder(int slot, Action finished)
    {
        Rect2 card = _cards[slot].GetParent<Control>().GetGlobalRect();
        var effect = new Control
        {
            Name = "OrderCelebration",
            Position = card.Position,
            Size = card.Size,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _flights.AddChild(effect);
        var ring = new Panel
        {
            Size = card.Size,
            PivotOffset = card.Size * 0.5f,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        var gold = new Color("d9a441");
        var outline = new StyleBoxFlat { BgColor = new Color("f4d18235"), BorderColor = gold };
        outline.SetBorderWidthAll(2);
        outline.SetCornerRadiusAll(14);
        ring.AddThemeStyleboxOverride("panel", outline);
        effect.AddChild(ring);

        Label check = CreateLabel("✓", 26, new Color("527046"));
        check.Position = new Vector2(card.Size.X - 32.0f, -14.0f);
        check.Scale = Vector2.One * 0.55f;
        effect.AddChild(check);
        var tween = effect.CreateTween().SetParallel();
        tween.TweenProperty(check, "scale", Vector2.One, 0.22).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(ring, "scale", new Vector2(1.11f, 1.19f), 0.41).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(ring, "modulate:a", 0.0f, 0.29).SetDelay(0.12);
        for (int index = 0; index < 8; index++)
        {
            float angle = (index + 0.5f) * Mathf.Tau / 8.0f;
            Vector2 direction = Vector2.FromAngle(angle);
            Vector2 origin = card.Size * 0.5f + direction * card.Size * 0.46f;
            float size = index % 2 == 0 ? 8.0f : 5.0f;
            var spark = new ColorRect
            {
                Color = index % 2 == 0 ? gold : new Color("f3ce75"),
                Position = origin,
                Size = Vector2.One * size,
                PivotOffset = Vector2.One * size * 0.5f,
                Rotation = Mathf.Pi / 4.0f,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            effect.AddChild(spark);
            tween.TweenProperty(spark, "position", origin + direction * 27.0f, 0.41)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            tween.TweenProperty(spark, "modulate:a", 0.0f, 0.24).SetDelay(0.17);
        }

        tween.Chain().TweenInterval(0.12);
        tween.TweenCallback(Callable.From(() =>
        {
            effect.QueueFree();
            finished();
        }));
    }

    private void BuildTutorialSpotlight()
    {
        _spotlightMaterial = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://scripts/modules/orders/tutorial_spotlight.gdshader")
        };
        _spotlight = new ColorRect
        {
            Name = "TutorialSpotlight",
            Visible = false,
            Material = _spotlightMaterial,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        // Keep the tray and order counters visible while the room is dimmed.
        _backdrop = new CanvasLayer { Name = "TutorialBackdrop", Layer = TutorialLayer };
        AddChild(_backdrop);
        _backdrop.AddChild(_spotlight);
        _spotlight.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    private void BuildTutorialHint()
    {
        _hintRoot = new CenterContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        var guide = new CanvasLayer { Name = "TutorialGuide", Layer = TutorialLayer + 4 };
        AddChild(guide);
        _orderTarget = new Button { Name = "InspectOrder", Flat = true, Visible = false,
            AccessibilityName = "点击任意位置继续" };
        foreach (string state in new[] { "normal", "hover", "pressed", "focus" })
            _orderTarget.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        _orderTarget.Pressed += () => OrderInspected?.Invoke();
        guide.AddChild(_orderTarget);
        _orderTarget.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        guide.AddChild(_hintRoot);
        _hand = DialogStyle.AddTutorialHand(guide, "TutorialHand");
        _mouse = DialogStyle.AddWheelGuide(guide);
        _hintRoot.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        _hintRoot.OffsetTop = TopMargin + CardHeight + 10.0f;
        _hintRoot.OffsetBottom = _hintRoot.OffsetTop + 36.0f;

        var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", CreatePaperStyle(8.0f));
        _hintRoot.AddChild(panel);

        _hint = CreateLabel(string.Empty, 19, Ink);
        _hint.Name = "TutorialHint";
        panel.AddChild(_hint);
    }

    private void BuildCard(HBoxContainer row, int slot)
    {
        var holder = new Control
        {
            CustomMinimumSize = new Vector2(173.0f, CardHeight),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        row.AddChild(holder);

        var card = new PanelContainer { Name = $"OrderBox{slot + 1}", MouseFilter = Control.MouseFilterEnum.Ignore };
        card.AddThemeStyleboxOverride("panel", CreatePaperStyle(10.0f));
        holder.AddChild(card);
        card.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _cards[slot] = card;

        var contents = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        contents.AddThemeConstantOverride("separation", 9);
        card.AddChild(contents);

        var icon = new TextureRect
        {
            CustomMinimumSize = new Vector2(50.0f, 50.0f),
            TextureFilter = Control.TextureFilterEnum.LinearWithMipmaps,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        contents.AddChild(icon);
        _icons[slot] = icon;

        var details = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        details.AddThemeConstantOverride("separation", 1);
        contents.AddChild(details);

        _names[slot] = CreateLabel(string.Empty, 18, Ink);
        _names[slot].Name = $"OrderName{slot + 1}";
        details.AddChild(_names[slot]);

        _counts[slot] = CreateLabel(string.Empty, 20, Progress);
        _counts[slot].Name = $"OrderCount{slot + 1}";
        details.AddChild(_counts[slot]);
    }

    private static Label CreateLabel(string text, int size, Color color)
    {
        var label = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }

    private static StyleBoxFlat CreatePaperStyle(float padding)
    {
        var style = new StyleBoxFlat
        {
            BgColor = Paper,
            BorderColor = new Color("e7dece"),
            ShadowColor = new Color(0.17f, 0.14f, 0.10f, 0.18f),
            ShadowSize = 7,
            ShadowOffset = new Vector2(0.0f, 3.0f),
            ContentMarginLeft = padding,
            ContentMarginRight = padding,
            ContentMarginTop = padding,
            ContentMarginBottom = padding
        };
        style.SetBorderWidthAll(1);
        style.SetCornerRadiusAll(19);
        return style;
    }
}
