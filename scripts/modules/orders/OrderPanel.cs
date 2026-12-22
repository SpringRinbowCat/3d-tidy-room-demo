using DTidyRoom.Items;
using Godot;

namespace DTidyRoom.Orders;

/// <summary>
/// Displays the current orders and animates items moving between the room and HUD.
/// </summary>
public partial class OrderPanel : CanvasLayer
{
    private const float CardHeight = 76.0f;
    private const float TopMargin = 22.0f;

    private static readonly Color Ink = new("24373b");
    private static readonly Color Progress = new("47655b");
    private static readonly Color Paper = new("fffdf7");

    private readonly PanelContainer[] _cards = new PanelContainer[OrderQueue.SlotCount];
    private readonly TextureRect[] _icons = new TextureRect[OrderQueue.SlotCount];
    private readonly Label[] _names = new Label[OrderQueue.SlotCount];
    private readonly Label[] _counts = new Label[OrderQueue.SlotCount];
    private readonly Control _flights = new() { Name = "PickupFlights", MouseFilter = Control.MouseFilterEnum.Ignore };
    private ColorRect _spotlight = null!;
    private ShaderMaterial _spotlightMaterial = null!;
    private CenterContainer _hintRoot = null!;
    private Label _hint = null!;

    public override void _Ready()
    {
        Layer = 9;
        BuildTutorialSpotlight();
        var root = new CenterContainer { Name = "OrderPanelRoot", MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(root);
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        root.OffsetTop = TopMargin;
        root.OffsetBottom = TopMargin + CardHeight;

        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 12);
        root.AddChild(row);
        for (int slot = 0; slot < OrderQueue.SlotCount; slot++)
        {
            BuildCard(row, slot);
        }

        BuildTutorialHint();
        AddChild(_flights);
    }

    public void Render(OrderQueue orders, ItemImageCatalog itemImages)
    {
        for (int slot = 0; slot < OrderQueue.SlotCount; slot++)
        {
            RenderSlot(slot, orders.GetOrder(slot), itemImages);
        }
    }

    public void RenderSlot(int slot, OrderProgress? order, ItemImageCatalog itemImages)
    {
        _cards[slot].Visible = order is not null;
        if (order is not null)
        {
            _icons[slot].Texture = itemImages.GetImage(order.CategoryId);
            _names[slot].Text = order.DisplayName;
            _counts[slot].Text = $"{order.Collected} / {order.Quantity}";
        }
    }

    public Vector2 GetSlotCenter(int slot) => _icons[slot].GetGlobalRect().GetCenter();

    public void SetTutorialHint(string? text)
    {
        _hint.Text = text ?? string.Empty;
        _hintRoot.Visible = text is not null;
    }

    public void FocusTutorial(Vector2 center, float radius)
    {
        _spotlightMaterial.SetShaderParameter("viewport_size", _spotlight.Size);
        _spotlightMaterial.SetShaderParameter("focus_point", center);
        _spotlightMaterial.SetShaderParameter("focus_radius", radius);
        _spotlight.Show();
    }

    public void ClearTutorialFocus() => _spotlight.Hide();

    public void FlyItem(Texture2D texture, Vector2 from, Vector2 to, Action? landed = null)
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

        Vector2 direction = (to - from).Normalized();
        Vector2 start = from - iconSize / 2.0f;
        Vector2 recoil = start - direction * Mathf.Clamp(from.DistanceTo(to) * 0.16f, 18.0f, 33.0f);
        Vector2 destination = to - iconSize / 2.0f;
        Vector2 bend = recoil.Lerp(destination, 0.45f) + Vector2.Up * 34.0f;
        var tween = icon.CreateTween();
        tween.TweenProperty(icon, "position", recoil, 0.10)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(icon, "scale", Vector2.One * 1.14f, 0.10);
        tween.TweenMethod(Callable.From<float>(t =>
        {
            icon.Position = recoil.Lerp(bend, t).Lerp(bend.Lerp(destination, t), t);
        }), 0.0f, 1.0f, 0.25).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tween.Parallel().TweenProperty(icon, "scale", Vector2.One * 0.62f, 0.25);
        tween.Parallel().TweenProperty(icon, "modulate:a", 0.0f, 0.06).SetDelay(0.19);
        tween.TweenCallback(Callable.From(() =>
        {
            icon.QueueFree();
            landed?.Invoke();
        }));
    }

    public void ClearFlights()
    {
        foreach (Node icon in _flights.GetChildren())
        {
            _flights.RemoveChild(icon);
            icon.QueueFree();
        }
    }

    public void CelebrateOrder(int slot, Action finished)
    {
        Rect2 card = _cards[slot].GetGlobalRect();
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

    public void ShowResult(string titleText, string buttonText, Action onPressed, Action? returnHome = null)
    {
        var overlay = new ColorRect
        {
            Name = "RoundResult",
            Color = new Color(0.08f, 0.12f, 0.14f, 0.60f),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        AddChild(overlay);
        overlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        overlay.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var panel = new PanelContainer { CustomMinimumSize = new Vector2(280.0f, 0.0f) };
        panel.AddThemeStyleboxOverride("panel", CreatePaperStyle(22.0f));
        center.AddChild(panel);

        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 14);
        panel.AddChild(content);

        Label title = CreateLabel(titleText, 24, Ink);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        content.AddChild(title);

        var button = new Button { Name = "RoundAction", Text = buttonText };
        button.CustomMinimumSize = new Vector2(0.0f, 40.0f);
        button.AddThemeFontSizeOverride("font_size", 16);
        button.Pressed += () => CloseResult(onPressed);
        content.AddChild(button);
        button.GrabFocus();

        if (returnHome is not null)
        {
            var home = new Button
            {
                Name = "ReturnHome",
                Text = "返回主页",
                CustomMinimumSize = new Vector2(0.0f, 40.0f)
            };
            home.AddThemeFontSizeOverride("font_size", 16);
            home.Pressed += () => CloseResult(returnHome);
            content.AddChild(home);
        }

        void CloseResult(Action action)
        {
            overlay.Hide();
            overlay.QueueFree();
            action();
        }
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
        AddChild(_spotlight);
        _spotlight.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    private void BuildTutorialHint()
    {
        _hintRoot = new CenterContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(_hintRoot);
        _hintRoot.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        _hintRoot.OffsetTop = TopMargin + CardHeight + 10.0f;
        _hintRoot.OffsetBottom = _hintRoot.OffsetTop + 36.0f;

        var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", CreatePaperStyle(8.0f));
        _hintRoot.AddChild(panel);

        _hint = CreateLabel(string.Empty, 16, Ink);
        _hint.Name = "TutorialHint";
        panel.AddChild(_hint);
    }

    private void BuildCard(HBoxContainer row, int slot)
    {
        var holder = new Control
        {
            CustomMinimumSize = new Vector2(158.0f, CardHeight),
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

        _names[slot] = CreateLabel(string.Empty, 15, Ink);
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
        style.SetCornerRadiusAll(14);
        return style;
    }
}
