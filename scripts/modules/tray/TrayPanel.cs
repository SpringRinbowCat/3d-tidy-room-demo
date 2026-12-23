using DTidyRoom.Items;
using DTidyRoom.Tray;
using Godot;

namespace DTidyRoom.Presentation;

/// <summary>
/// Renders five ordered tray slots and their feedback.
/// </summary>
public partial class TrayPanel : CanvasLayer
{
    private const float SlotSize = 64.0f;
    private const float PanelVerticalPadding = 11.0f;
    private const float BottomMargin = 22.0f;

    private static readonly Color Paper = new("f7f3e9");
    private static readonly Color Border = new("e7dece");

    private readonly PanelContainer[] _slotPanels = new PanelContainer[TrayInventory.DefaultCapacity];
    private readonly TextureRect[] _slotImages = new TextureRect[TrayInventory.DefaultCapacity];
    private readonly string?[] _renderedIds = new string?[TrayInventory.DefaultCapacity];
    private readonly Tween?[] _shifts = new Tween?[TrayInventory.DefaultCapacity];

    private ItemImageCatalog? _itemImageCatalog;
    private PanelContainer? _panel;
    private Label _warning = null!;
    private Tween? _warningPulse;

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
    /// <param name="animateMoves">Whether existing items slide into their new slots.</param>
    /// <param name="occupied">Logical occupancy excludes items waiting for their next order animation.</param>
    public void Render(IReadOnlyList<TrayItem?> slots, bool animateMoves = false, int? occupied = null)
    {
        ArgumentNullException.ThrowIfNull(slots);
        if (slots.Count != TrayInventory.DefaultCapacity)
        {
            throw new ArgumentException("The tray panel requires exactly five slots.", nameof(slots));
        }

        var previousCenters = new Dictionary<string, Vector2>(_slotImages.Length);
        if (animateMoves)
        {
            for (int slot = 0; slot < _renderedIds.Length; slot++)
            {
                if (_renderedIds[slot] is { } id)
                {
                    previousCenters[id] = _slotImages[slot].GetGlobalRect().GetCenter();
                }
            }
        }

        int occupiedCount = occupied ?? slots.Count(item => item != null);
        int remaining = slots.Count - occupiedCount;
        for (int slotIndex = 0; slotIndex < _slotPanels.Length; slotIndex++)
        {
            TrayItem? item = slots[slotIndex];
            TextureRect image = _slotImages[slotIndex];
            if (!animateMoves || _renderedIds[slotIndex] != item?.ItemId)
            {
                _shifts[slotIndex]?.Kill();
                _shifts[slotIndex] = null;
                image.Position = Vector2.Zero;
                if (item is not null && previousCenters.TryGetValue(item.ItemId, out Vector2 previous))
                {
                    image.Position = previous - image.GetGlobalRect().GetCenter();
                    Tween shift = image.CreateTween();
                    shift.TweenProperty(image, "position", Vector2.Zero, 0.20)
                        .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
                    _shifts[slotIndex] = shift;
                }
            }

            _renderedIds[slotIndex] = item?.ItemId;
            if (item is not null)
            {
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
                var style = CreateSlotStyle(new Color("fbfaf5"));
                if (remaining is 1 or 2)
                {
                    style.BgColor = new Color(remaining == 1 ? "ffe4da" : "fff2d1");
                    style.BorderColor = new Color(remaining == 1 ? "d36345" : "dda651");
                    style.SetBorderWidthAll(2);
                }
                _slotPanels[slotIndex].AddThemeStyleboxOverride("panel", style);
            }
        }

        PanelContainer panel = _panel ?? throw new InvalidOperationException("The tray panel has not been created.");
        panel.AddThemeStyleboxOverride("panel", CreatePanelStyle(occupiedCount == TrayInventory.DefaultCapacity));
        ShowWarning(remaining == 1);
    }

    private void ShowWarning(bool visible)
    {
        if (_warning.Visible == visible) return;
        _warningPulse?.Kill();
        _warning.Visible = visible;
        if (!visible) return;
        _warning.PivotOffset = _warning.Size * 0.5f;
        _warning.Scale = Vector2.One * 0.88f;
        _warningPulse = _warning.CreateTween();
        _warningPulse.TweenProperty(_warning, "scale", Vector2.One, 0.24)
            .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }

    public Vector2 GetSlotCenter(int slotIndex) => _slotPanels[slotIndex].GetGlobalRect().GetCenter();

    public bool IsShifting => _shifts.Any(shift => shift?.IsRunning() == true);

    public Vector2 GetItemCenter(string itemId, int fallbackSlot)
    {
        int slot = Array.IndexOf(_renderedIds, itemId);
        return slot >= 0 ? _slotImages[slot].GetGlobalRect().GetCenter() : GetSlotCenter(fallbackSlot);
    }

    /// <summary>
    /// Briefly animates a slot after an item is added.
    /// </summary>
    /// <param name="slotIndex">The slot that now contains the item.</param>
    public void PlayStoredFeedback(int slotIndex)
    {
        ValidateSlotIndex(slotIndex);
        PanelContainer slot = _slotPanels[slotIndex];
        slot.PivotOffset = slot.Size / 2.0f;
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
        var root = new CenterContainer
        {
            Name = "TrayPanelRoot",
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        AddChild(root);
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);
        root.OffsetTop = -(BottomMargin + SlotSize + 2.0f * PanelVerticalPadding);
        root.OffsetBottom = -BottomMargin;

        _warning = new Label
        {
            Name = "LastSlotWarning",
            Text = "只剩一格，放满就会失败",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Visible = false
        };
        _warning.AddThemeFontSizeOverride("font_size", 16);
        _warning.AddThemeColorOverride("font_color", new Color("983d29"));
        var warningStyle = new StyleBoxFlat { BgColor = new Color("fff4e6"), BorderColor = new Color("e79068") };
        warningStyle.SetBorderWidthAll(1);
        warningStyle.SetCornerRadiusAll(16);
        _warning.AddThemeStyleboxOverride("normal", warningStyle);
        AddChild(_warning);
        _warning.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom);
        _warning.OffsetLeft = -108;
        _warning.OffsetRight = 108;
        _warning.OffsetBottom = root.OffsetTop - 8;
        _warning.OffsetTop = _warning.OffsetBottom - 34;

        var panel = new PanelContainer
        {
            Name = "TrayPanel",
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        panel.AddThemeStyleboxOverride("panel", CreatePanelStyle());
        root.AddChild(panel);
        _panel = panel;

        var slots = new HBoxContainer
        {
            Name = "TraySlots",
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        slots.AddThemeConstantOverride("separation", 8);
        panel.AddChild(slots);

        for (int slotIndex = 0; slotIndex < _slotPanels.Length; slotIndex++)
        {
            var slotPanel = new PanelContainer
            {
                Name = $"TraySlot{slotIndex + 1}",
                CustomMinimumSize = new Vector2(SlotSize, SlotSize),
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            slotPanel.AddThemeStyleboxOverride("panel", CreateSlotStyle(new Color("fbfaf5")));
            slots.AddChild(slotPanel);
            _slotPanels[slotIndex] = slotPanel;

            var imageArea = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
            slotPanel.AddChild(imageArea);
            var slotImage = new TextureRect
            {
                Name = $"SlotImage{slotIndex + 1}",
                ZIndex = 1,
                TextureFilter = Control.TextureFilterEnum.LinearWithMipmaps,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            imageArea.AddChild(slotImage);
            slotImage.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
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
            ContentMarginTop = PanelVerticalPadding,
            ContentMarginBottom = PanelVerticalPadding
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
            ContentMarginTop = 8.0f,
            ContentMarginBottom = 8.0f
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
