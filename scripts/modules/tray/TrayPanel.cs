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
    private readonly Label[] _slotLabels = new Label[TrayInventory.DefaultCapacity];

    private Label? _counter;
    private Label? _status;

    /// <inheritdoc />
    public override void _Ready()
    {
        Layer = 8;
        BuildPanel();
        Render(new TrayItem?[TrayInventory.DefaultCapacity]);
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
                _slotLabels[slotIndex].Text = item.DisplayName;
                _slotLabels[slotIndex].AddThemeColorOverride("font_color", Ink);
                _slotPanels[slotIndex].AddThemeStyleboxOverride("panel", CreateSlotStyle(Paper));
            }
            else
            {
                _slotLabels[slotIndex].Text = $"0{slotIndex + 1}";
                _slotLabels[slotIndex].AddThemeColorOverride("font_color", Muted);
                _slotPanels[slotIndex].AddThemeStyleboxOverride("panel", CreateSlotStyle(new Color("fbfaf5")));
            }
        }

        Label counter = _counter ?? throw new InvalidOperationException("The tray counter has not been created.");
        Label status = _status ?? throw new InvalidOperationException("The tray status has not been created.");
        counter.Text = $"{occupiedCount} / {TrayInventory.DefaultCapacity}";
        status.Text = occupiedCount == TrayInventory.DefaultCapacity
            ? "托盘已满"
            : "未匹配当前订单的物品会先放在这里";
        counter.AddThemeColorOverride(
            "font_color",
            occupiedCount == TrayInventory.DefaultCapacity ? Danger : Green);
    }

    /// <summary>
    /// Shows a short, caller-provided response beside the occupied-slot count.
    /// </summary>
    /// <param name="message">The latest storage or matching outcome.</param>
    public void SetStatus(string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        Label status = _status ?? throw new InvalidOperationException("The tray status has not been created.");
        status.Text = message;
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
            Text = "暂放托盘"
        };
        title.AddThemeFontSizeOverride("font_size", 14);
        title.AddThemeColorOverride("font_color", Ink);
        heading.AddChild(title);

        _status = new Label
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Text = "未匹配当前订单的物品会先放在这里"
        };
        _status.AddThemeFontSizeOverride("font_size", 12);
        _status.AddThemeColorOverride("font_color", Muted);
        heading.AddChild(_status);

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

            var slotLabel = new Label
            {
                Name = $"SlotLabel{slotIndex + 1}",
                Text = $"0{slotIndex + 1}",
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                ClipText = true,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            slotLabel.AddThemeFontSizeOverride("font_size", 12);
            slotLabel.AddThemeColorOverride("font_color", Muted);
            slotPanel.AddChild(slotLabel);
            _slotLabels[slotIndex] = slotLabel;
        }
    }

    private static StyleBoxFlat CreatePanelStyle()
    {
        var style = new StyleBoxFlat
        {
            BgColor = new Color("fffdf7"),
            BorderColor = Border,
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
}
