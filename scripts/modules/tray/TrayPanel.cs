using DTidyRoom.Items;
using DTidyRoom.Tray;
using Godot;

namespace DTidyRoom.Presentation;

/// <summary>
/// Renders five ordered tray slots and their occupied count.
/// </summary>
public partial class TrayPanel : CanvasLayer
{
    private static readonly Color Ink = new("24373b");
    private static readonly Color Muted = new("748285");
    private static readonly Color Paper = new("f7f3e9");
    private static readonly Color Border = new("e7dece");
    private static readonly Color Green = new("6a8270");
    private static readonly Color Danger = new("a65d50");

    private readonly PanelContainer[] _slotPanels = new PanelContainer[TrayInventory.DefaultCapacity];
    private readonly TextureRect[] _slotImages = new TextureRect[TrayInventory.DefaultCapacity];

    private ItemImageCatalog? _itemImageCatalog;
    private PanelContainer? _panel;
    private Label? _counter;

    /// <inheritdoc />
    public override void _Ready()
    {
        Layer = 8;
        BuildPanel();
        Render(new TrayItem?[TrayInventory.DefaultCapacity]);
    }

    /// <summary>
    /// Sets the shared image source used by room items and tray slots before the panel enters the tree.
    /// </summary>
    /// <param name="itemImageCatalog">The catalog shared with the room-item presenter.</param>
    public void ConfigureItemImages(ItemImageCatalog itemImageCatalog)
    {
        ArgumentNullException.ThrowIfNull(itemImageCatalog);
        if (IsInsideTree())
        {
            throw new InvalidOperationException("Item images must be configured before adding the tray panel to the scene tree.");
        }

        _itemImageCatalog = itemImageCatalog;
    }

    /// <summary>
    /// Draws a stable five-slot snapshot and the corresponding full-state feedback.
    /// </summary>
    /// <param name="slots">The current tray contents in display order.</param>
    public void Render(IReadOnlyList<TrayItem?> slots)
    {
        ArgumentNullException.ThrowIfNull(slots);
        if (slots.Count != TrayInventory.DefaultCapacity)
        {
            throw new ArgumentException("The tray panel requires exactly five slots.", nameof(slots));
        }

        int occupiedCount = 0;
        for (int slotIndex = 0; slotIndex < _slotPanels.Length; slotIndex++)
        {
            TrayItem? item = slots[slotIndex];
            if (item is not null)
            {
                occupiedCount++;
                _slotImages[slotIndex].Texture = GetItemImageCatalog().GetImage(item.CategoryId);
                _slotImages[slotIndex].TooltipText = item.DisplayName;
                _slotImages[slotIndex].Visible = true;
                _slotPanels[slotIndex].AddThemeStyleboxOverride("panel", CreateSlotStyle(Paper));
            }
            else
            {
                _slotImages[slotIndex].Texture = null;
                _slotImages[slotIndex].TooltipText = string.Empty;
                _slotImages[slotIndex].Visible = false;
                _slotPanels[slotIndex].AddThemeStyleboxOverride("panel", CreateSlotStyle(new Color("fbfaf5")));
            }
        }

        Label counter = _counter ?? throw new InvalidOperationException("The tray counter has not been created.");
        PanelContainer panel = _panel ?? throw new InvalidOperationException("The tray panel has not been created.");
        counter.Text = $"{occupiedCount} / {TrayInventory.DefaultCapacity}";
        panel.AddThemeStyleboxOverride("panel", CreatePanelStyle(occupiedCount == TrayInventory.DefaultCapacity));
        counter.AddThemeColorOverride(
            "font_color",
            occupiedCount == TrayInventory.DefaultCapacity ? Danger : Green);
    }

    /// <summary>
    /// Briefly animates a slot after an item is added.
    /// </summary>
    /// <param name="slotIndex">The slot that now contains the item.</param>
    public void PlayStoredFeedback(int slotIndex)
    {
        ValidateSlotIndex(slotIndex);
        PanelContainer slot = _slotPanels[slotIndex];
        slot.Scale = new Vector2(0.88f, 0.88f);
        var tween = CreateTween();
        tween.TweenProperty(slot, "scale", Vector2.One, 0.18)
            .SetTrans(Tween.TransitionType.Back)
            .SetEase(Tween.EaseType.Out);
    }

    /// <summary>
    /// Briefly highlights the tray when an item cannot fit.
    /// </summary>
    public void PlayFullFeedback()
    {
        PanelContainer panel = _panel ?? throw new InvalidOperationException("The tray panel has not been created.");
        panel.Modulate = new Color("f2c9c1");
        var tween = CreateTween();
        tween.TweenProperty(panel, "modulate", Colors.White, 0.3);
    }

    /// <summary>
    /// Marks a freed slot after an order accepts its stored item.
    /// </summary>
    /// <param name="slotIndex">The slot vacated by the matching item.</param>
    public void PlayMatchedFeedback(int slotIndex)
    {
        ValidateSlotIndex(slotIndex);
        PanelContainer slot = _slotPanels[slotIndex];
        slot.Modulate = new Color("bed2c0");
        var tween = CreateTween();
        tween.TweenProperty(slot, "modulate", Colors.White, 0.32);
    }

    private void BuildPanel()
    {
        var root = new Control
        {
            Name = "TrayPanelRoot",
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);

        var panel = new PanelContainer
        {
            Name = "TrayPanel",
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);
        panel.OffsetLeft = 28.0f;
        panel.OffsetTop = -136.0f;
        panel.OffsetRight = -28.0f;
        panel.OffsetBottom = -22.0f;
        panel.AddThemeStyleboxOverride("panel", CreatePanelStyle());
        root.AddChild(panel);
        _panel = panel;

        var content = new VBoxContainer
        {
            Name = "TrayContent",
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        content.AddThemeConstantOverride("separation", 7);
        panel.AddChild(content);

        var heading = new HBoxContainer
        {
            Name = "TrayHeading",
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        heading.AddThemeConstantOverride("separation", 12);
        content.AddChild(heading);

        var title = new Label
        {
            Text = "暂放托盘",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        title.AddThemeFontSizeOverride("font_size", 14);
        title.AddThemeColorOverride("font_color", Ink);
        heading.AddChild(title);

        _counter = new Label
        {
            Text = $"0 / {TrayInventory.DefaultCapacity}",
            HorizontalAlignment = HorizontalAlignment.Right
        };
        _counter.AddThemeFontSizeOverride("font_size", 14);
        _counter.AddThemeColorOverride("font_color", Green);
        heading.AddChild(_counter);

        var slots = new HBoxContainer
        {
            Name = "TraySlots",
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        slots.AddThemeConstantOverride("separation", 8);
        content.AddChild(slots);

        for (int slotIndex = 0; slotIndex < _slotPanels.Length; slotIndex++)
        {
            var slotPanel = new PanelContainer
            {
                Name = $"TraySlot{slotIndex + 1}",
                CustomMinimumSize = new Vector2(64.0f, 49.0f),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            slotPanel.AddThemeStyleboxOverride("panel", CreateSlotStyle(new Color("fbfaf5")));
            slots.AddChild(slotPanel);
            _slotPanels[slotIndex] = slotPanel;

            var slotImage = new TextureRect
            {
                Name = $"SlotImage{slotIndex + 1}",
                CustomMinimumSize = new Vector2(34.0f, 34.0f),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            slotPanel.AddChild(slotImage);
            _slotImages[slotIndex] = slotImage;
        }
    }

    private static StyleBoxFlat CreatePanelStyle(bool isFull = false)
    {
        var style = new StyleBoxFlat
        {
            BgColor = isFull ? new Color("fff7f3") : new Color("fffdf7"),
            BorderColor = isFull ? new Color("d7a196") : Border,
            ShadowColor = new Color(0.17f, 0.14f, 0.1f, 0.1f),
            ShadowSize = 7,
            ShadowOffset = new Vector2(0.0f, 3.0f),
            ContentMarginLeft = 18.0f,
            ContentMarginRight = 18.0f,
            ContentMarginTop = 11.0f,
            ContentMarginBottom = 11.0f
        };
        style.SetBorderWidthAll(1);
        style.SetCornerRadiusAll(17);
        return style;
    }

    private void ValidateSlotIndex(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= _slotPanels.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(slotIndex));
        }
    }

    private static StyleBoxFlat CreateSlotStyle(Color background)
    {
        var style = new StyleBoxFlat
        {
            BgColor = background,
            BorderColor = Border,
            ContentMarginLeft = 8.0f,
            ContentMarginRight = 8.0f,
            ContentMarginTop = 5.0f,
            ContentMarginBottom = 5.0f
        };
        style.SetBorderWidthAll(1);
        style.SetCornerRadiusAll(10);
        return style;
    }

    private ItemImageCatalog GetItemImageCatalog()
    {
        return _itemImageCatalog
            ?? throw new InvalidOperationException("The tray panel requires the shared room item image catalog.");
    }
}
