using TidyRoom.App;
using DTidyRoom.Items;
using DTidyRoom.Tray;
using Godot;

namespace DTidyRoom.Presentation;

/// <summary>
/// Renders ordered tray slots and their feedback.
/// </summary>
public partial class TrayPanel : CanvasLayer
{
    internal const float SlotSize = 72.0f;
    private const float PanelVerticalPadding = 11.0f;
    private const float BottomMargin = 22.0f;
    internal const float TrayTop = BottomMargin + SlotSize + 2 * PanelVerticalPadding;

    private static readonly Color Paper = new("f7f3e9");
    private static readonly Color Border = new("e7dece");

    private const int Gap = 10;
    private const double ShiftTime = 0.20;

    private sealed class SlotView(PanelContainer panel, TextureRect image)
    {
        public PanelContainer Panel { get; } = panel;
        public TextureRect Image { get; } = image;
        public string? ItemId;
        public Tween? Shift;
    }

    private readonly List<SlotView> _slots = [];
    private HBoxContainer _strip = null!;
    internal int TemporaryCount => _slots.Count - TrayInventory.MaxCapacity;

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
    /// Draws a stable snapshot and the corresponding full-state feedback.
    /// </summary>
    /// <param name="slots">The current tray contents in display order.</param>
    /// <param name="animateMoves">Whether existing items slide into their new slots.</param>
    /// <param name="occupied">Logical occupancy excludes items waiting for their next order animation.</param>
    /// <param name="incoming">Reserved slots show their item only after it lands.</param>
    public void Render(IReadOnlyList<TrayItem?> slots, bool animateMoves = false, int? occupied = null,
        ICollection<string>? incoming = null)
    {
        ArgumentNullException.ThrowIfNull(slots);
        if (slots.Count - TemporaryCount is < TrayInventory.DefaultCapacity or > TrayInventory.MaxCapacity)
        {
            throw new ArgumentException("Invalid tray capacity.", nameof(slots));
        }

        var previousCenters = new Dictionary<string, Vector2>(_slots.Count);
        if (animateMoves)
        {
            for (int slot = 0; slot < _slots.Count; slot++)
            {
                if (_slots[slot].ItemId is { } id)
                {
                    previousCenters[id] = _slots[slot].Image.GetGlobalRect().GetCenter();
                }
            }
        }

        int occupiedCount = occupied ?? slots.Count(item => item != null);
        int remaining = slots.Count - occupiedCount;
        for (int slotIndex = 0; slotIndex < _slots.Count; slotIndex++)
        {
            bool active = slotIndex < slots.Count;
            _slots[slotIndex].Panel.Visible = active;
            TrayItem? item = active ? slots[slotIndex] : null;
            TextureRect image = _slots[slotIndex].Image;
            if (!animateMoves || _slots[slotIndex].ItemId != item?.ItemId)
            {
                _slots[slotIndex].Shift?.Kill();
                _slots[slotIndex].Shift = null;
                image.Position = Vector2.Zero;
                if (item is not null && previousCenters.TryGetValue(item.ItemId, out Vector2 previous))
                {
                    image.Position = previous - image.GetGlobalRect().GetCenter();
                    Tween shift = image.CreateTween();
                    shift.TweenProperty(image, "position", Vector2.Zero, ShiftTime)
                        .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
                    _slots[slotIndex].Shift = shift;
                }
            }

            _slots[slotIndex].ItemId = item?.ItemId;
            if (item is not null)
            {
                _slots[slotIndex].Image.Texture = GetItemImageCatalog().GetImage(item.CategoryId);
                _slots[slotIndex].Image.TooltipText = item.DisplayName;
                image.Visible = incoming?.Contains(item.ItemId) != true;
                if (slotIndex >= TemporaryCount)
                    _slots[slotIndex].Panel.AddThemeStyleboxOverride("panel", CreateSlotStyle(Paper));
            }
            else
            {
                _slots[slotIndex].Image.Texture = null;
                _slots[slotIndex].Image.TooltipText = string.Empty;
                _slots[slotIndex].Image.Visible = false;
                if (slotIndex < TemporaryCount) continue;
                var style = CreateSlotStyle(new Color("fbfaf5"));
                if (remaining is 1 or 2)
                {
                    style.BgColor = new Color(remaining == 1 ? "ffe4da" : "fff2d1");
                    style.BorderColor = new Color(remaining == 1 ? "d36345" : "dda651");
                    style.SetBorderWidthAll(2);
                }
                _slots[slotIndex].Panel.AddThemeStyleboxOverride("panel", style);
            }
        }

        PanelContainer panel = _panel ?? throw new InvalidOperationException("The tray panel has not been created.");
        panel.AddThemeStyleboxOverride("panel", CreatePanelStyle(remaining == 0));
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

    internal bool ContainsPoint(Vector2 point) =>
        (_panel?.IsVisibleInTree() == true && _panel.GetGlobalRect().HasPoint(point)) ||
        (_warning.IsVisibleInTree() && _warning.GetGlobalRect().HasPoint(point));

    public Vector2 GetSlotCenter(int slotIndex) => _slots[slotIndex].Panel.GetGlobalRect().GetCenter();

    public bool IsShifting => _slots.Any(slot => slot.Shift?.IsRunning() == true);

    internal TextureRect StoredIcon(string itemId) => _slots.First(slot => slot.ItemId == itemId).Image;

    public Vector2 GetItemCenter(string itemId, int fallbackSlot)
    {
        int slot = _slots.FindIndex(view => view.ItemId == itemId);
        return slot >= 0 ? _slots[slot].Image.GetGlobalRect().GetCenter() : GetSlotCenter(fallbackSlot);
    }

    /// <summary>
    /// Briefly animates a slot after an item is added.
    /// </summary>
    /// <param name="slotIndex">The slot that now contains the item.</param>
    public void PlayStoredFeedback(int slotIndex)
    {
        ValidateSlotIndex(slotIndex);
        PanelContainer slot = _slots[slotIndex].Panel;
        slot.PivotOffset = slot.Size / 2.0f;
        slot.Scale = new Vector2(0.88f, 0.88f);
        var tween = slot.CreateTween();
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
        if (slotIndex < TemporaryCount) return;
        PanelContainer slot = _slots[slotIndex].Panel;
        slot.Modulate = new Color("bed2c0");
        var tween = slot.CreateTween();
        tween.TweenProperty(slot, "modulate", Colors.White, 0.32);
    }

    private UnlockButton _coinButton = null!;
    private UnlockButton _adButton = null!;
    internal event Action<Unlock>? UnlockRequested;
    internal Control CoinButton => _coinButton;
    internal Control Slot(int index) => _slots[index].Panel;

    internal void ShowOffers(RoundUnlocks unlocked, long coins, bool tutorial, bool blocked, bool free = false)
    {
        // HBox lays out all usable squares first, regardless of purchase order.
        _coinButton.Visible = !tutorial && !unlocked.CoinTray;
        _adButton.Visible = !tutorial && !unlocked.AdTray;
        _coinButton.Refresh(coins, blocked && !free, free: free);
        _adButton.Refresh(coins, blocked);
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
        root.OffsetTop = -TrayTop;
        root.OffsetBottom = -BottomMargin;

        _warning = new Label
        {
            Name = "LastSlotWarning",
            Text = "暂存区只剩一格",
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
        _warning.OffsetLeft = -298;
        _warning.OffsetRight = -107;
        _warning.OffsetBottom = root.OffsetTop - 8;
        _warning.OffsetTop = _warning.OffsetBottom - 34;

        var panel = new PanelContainer
        {
            Name = "TrayPanel",
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        panel.AddThemeStyleboxOverride("panel", CreatePanelStyle());
        root.AddChild(panel);
        _panel = panel;

        var slots = new HBoxContainer
        {
            Name = "TraySlots",
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        slots.AddThemeConstantOverride("separation", Gap);
        _strip = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _strip.AddThemeConstantOverride("separation", 0);
        panel.AddChild(_strip);
        _strip.AddChild(slots);
        for (int i = 0; i < TrayInventory.MaxCapacity; i++)
            _slots.Add(CreateSlot(slots, i));

        _coinButton = UnlockButton.Create(Unlock.CoinTray, () => UnlockRequested?.Invoke(Unlock.CoinTray));
        _adButton = UnlockButton.Create(Unlock.AdTray, () => UnlockRequested?.Invoke(Unlock.AdTray));
        slots.AddChild(_coinButton);
        slots.AddChild(_adButton);
    }

    private static SlotView CreateSlot(Control parent, int slotIndex)
    {
        var slotPanel = new PanelContainer
        {
            Name = $"TraySlot{slotIndex + 1}",
            CustomMinimumSize = new Vector2(SlotSize, SlotSize),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        slotPanel.AddThemeStyleboxOverride("panel", CreateSlotStyle(new Color("fbfaf5")));
        parent.AddChild(slotPanel);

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
        return new SlotView(slotPanel, slotImage);
    }

    // Animate layout width, so the center container recenters even mid-transition.
    private static void SetOpening(SlotView view, float amount)
    {
        Control wrapper = view.Panel.GetParent<Control>();
        wrapper.CustomMinimumSize = new Vector2((SlotSize + Gap) * amount, SlotSize);
        view.Panel.Scale = Vector2.One * amount;
        view.Panel.Position = new Vector2(0, SlotSize * (1 - amount) / 2);
    }

    private SlotView InsertTemporary(float opening)
    {
        int index = TemporaryCount;
        var wrapper = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _strip.AddChild(wrapper);
        _strip.MoveChild(wrapper, index);
        SlotView view = CreateSlot(wrapper, _slots.Count);
        view.Panel.Size = Vector2.One * SlotSize;
        view.Panel.TextureFilter = Control.TextureFilterEnum.LinearWithMipmaps;
        view.Panel.AddThemeStyleboxOverride("panel", new StyleBoxTexture
        {
            Texture = GD.Load<Texture2D>("res://assets/art/ui/temporary-tray.svg"),
            ContentMarginLeft = 8, ContentMarginRight = 8, ContentMarginTop = 8, ContentMarginBottom = 8
        });
        _slots.Insert(index, view);
        SetOpening(view, opening);
        return view;
    }

    internal void RestoreTemporary(int count)
    {
        // The regular row is always last. Include any departing wrappers still closing.
        while (_strip.GetChildCount() > 1)
        {
            Node child = _strip.GetChild(0);
            _strip.RemoveChild(child);
            child.QueueFree();
        }
        _slots.RemoveRange(0, TemporaryCount);
        for (int i = 0; i < count; i++) InsertTemporary(1);
    }

    internal void AddTemporary(Action moveItems, Action finished, int count = TrayInventory.RevivalSlots)
    {
        ShowWarning(false);
        _panel!.AddThemeStyleboxOverride("panel", CreatePanelStyle());
        var added = new SlotView[count];
        for (int i = 0; i < added.Length; i++) added[i] = InsertTemporary(0);
        Tween tween = CreateTween();
        tween.TweenMethod(Callable.From<float>(opening =>
        {
            foreach (SlotView view in added) SetOpening(view, opening);
        }), 0f, 1f, 0.28).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        // Allow container sorting to finish before measuring slide origins.
        tween.TweenCallback(Callable.From(moveItems)).SetDelay(0.035);
        tween.TweenCallback(Callable.From(finished)).SetDelay(ShiftTime);
    }

    internal void RemoveTemporary(int index)
    {
        SlotView view = _slots[index];
        _slots.RemoveAt(index);
        view.Shift?.Kill();
        view.Image.Hide();
        var wrapper = view.Panel.GetParent<Control>();
        Tween tween = wrapper.CreateTween();
        tween.TweenMethod(Callable.From<float>(opening => SetOpening(view, opening)), 1f, 0f, ShiftTime)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.InOut);
        tween.TweenCallback(Callable.From(wrapper.QueueFree));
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
        if (slotIndex < 0 || slotIndex >= _slots.Count)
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
        style.SetCornerRadiusAll(16);
        return style;
    }

    private ItemImageCatalog GetItemImageCatalog()
    {
        return _itemImageCatalog
            ?? throw new InvalidOperationException("The tray panel requires the shared room item image catalog.");
    }
}
