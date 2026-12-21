using System.Collections.ObjectModel;
using DTidyRoom.Items;
using Godot;

using DTidyRoom.Presentation;

namespace DTidyRoom.Tray;

/// <summary>
/// Provides a small interactive harness for validating the tray module in Godot.
/// </summary>
public partial class TrayDebugPanel : CanvasLayer
{
    private static readonly Color Ink = new("24373b");
    private static readonly Color Muted = new("748285");
    private static readonly Color Paper = new("fffdf7");
    private static readonly Color Green = new("6a8270");

    private readonly TrayInventory _inventory = new();
    private readonly Dictionary<string, int> _remainingByCategory = new(StringComparer.Ordinal);

    private ItemImageCatalog? _itemImageCatalog;
    private TrayPanel _trayPanel = null!;
    private Label _status = null!;
    private int _nextItemId = 1;
    private int _lastMatchedSlot = -1;

    /// <inheritdoc />
    public override void _Ready()
    {
        Layer = 7;
        BuildControls();

        _trayPanel = new TrayPanel();
        _trayPanel.ConfigureItemImages(GetItemImageCatalog());
        AddChild(_trayPanel);
        RenderTray();
    }

    /// <summary>
    /// Sets the same item-image source that the room-item presenter uses.
    /// </summary>
    /// <param name="itemImageCatalog">The shared image catalog for world and tray items.</param>
    public void ConfigureItemImages(ItemImageCatalog itemImageCatalog)
    {
        ArgumentNullException.ThrowIfNull(itemImageCatalog);
        if (IsInsideTree())
        {
            throw new InvalidOperationException("Item images must be configured before adding the debug panel to the scene tree.");
        }

        _itemImageCatalog = itemImageCatalog;
    }

    private void BuildControls()
    {
        var root = new Control
        {
            Name = "TrayPreviewRoot",
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);

        var panel = new PanelContainer
        {
            Name = "TrayPreviewControls",
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        panel.OffsetLeft = 26.0f;
        panel.OffsetTop = 21.0f;
        panel.OffsetRight = -26.0f;
        panel.OffsetBottom = 145.0f;
        panel.AddThemeStyleboxOverride("panel", CreatePanelStyle());
        root.AddChild(panel);

        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 7);
        panel.AddChild(content);

        var heading = new HBoxContainer();
        heading.AddThemeConstantOverride("separation", 12);
        content.AddChild(heading);

        var title = new Label
        {
            Text = "托盘模块"
        };
        title.AddThemeFontSizeOverride("font_size", 17);
        title.AddThemeColorOverride("font_color", Ink);
        heading.AddChild(title);

        _status = new Label
        {
            Text = "先把物品放进托盘，再让对应订单出现。",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center
        };
        _status.AddThemeFontSizeOverride("font_size", 12);
        _status.AddThemeColorOverride("font_color", Muted);
        heading.AddChild(_status);

        var actions = new HBoxContainer();
        actions.AddThemeConstantOverride("separation", 7);
        content.AddChild(actions);

        AddButton(actions, "加 2 本课本", () => StoreItems("book", "课本"));
        AddButton(actions, "加 2 本笔记本", () => StoreItems("notebook", "笔记本"));
        AddButton(actions, "加 2 支钢笔", () => StoreItems("pen", "钢笔"));
        AddButton(actions, "加 2 个马克杯", () => StoreItems("mug", "马克杯"));
        AddButton(actions, "课本订单出现 · 2 件", RevealBookOrder);
        AddButton(actions, "重置托盘", ClearTray, true);
    }

    private void StoreItems(string categoryId, string displayName)
    {
        var storedSlots = new List<int>(2);
        bool trayBecameFull = false;
        for (int itemIndex = 0; itemIndex < 2; itemIndex++)
        {
            string itemId = $"preview_{_nextItemId:D3}";
            _nextItemId++;

            var item = new TrayItem(itemId, categoryId, displayName);
            TrayStoreResult result = _inventory.TryStore(item, out int slotIndex);
            if (result == TrayStoreResult.Full)
            {
                trayBecameFull = true;
                break;
            }

            if (result == TrayStoreResult.Stored)
            {
                storedSlots.Add(slotIndex);
            }
        }

        RenderTray();
        foreach (int slotIndex in storedSlots)
        {
            _trayPanel.PlayStoredFeedback(slotIndex);
        }

        if (trayBecameFull)
        {
            _status.Text = storedSlots.Count == 0
                ? "托盘已满。"
                : $"加入了 {storedSlots.Count} 件{displayName}，托盘现在已满。";
            _trayPanel.PlayFullFeedback();
            return;
        }

        _status.Text = $"已加入两件{displayName}。";
    }

    private void RevealBookOrder()
    {
        _remainingByCategory["book"] = 2;
        var matchedSlots = new List<int>(2);
        while (TryRemoveFirstVisibleMatch())
        {
            matchedSlots.Add(_lastMatchedSlot);
        }

        _status.Text = matchedSlots.Count == 0
            ? "课本订单已出现，当前托盘没有课本。"
            : $"课本订单自动收走了 {matchedSlots.Count} 本课本。";
        RenderTray();
        foreach (int slotIndex in matchedSlots)
        {
            _trayPanel.PlayMatchedFeedback(slotIndex);
        }
    }

    private bool TryRemoveFirstVisibleMatch()
    {
        TrayRemoval? removal = _inventory.TryRemoveFirstOrderMatch(_remainingByCategory);
        if (removal is null)
        {
            return false;
        }

        int remaining = _remainingByCategory[removal.Item.CategoryId];
        _remainingByCategory[removal.Item.CategoryId] = remaining - 1;
        _lastMatchedSlot = removal.SlotIndex;
        return true;
    }

    private void ClearTray()
    {
        _inventory.Clear();
        _remainingByCategory.Clear();
        _status.Text = "托盘已清空，可以重新测试暂存。";
        RenderTray();
    }

    private void RenderTray()
    {
        ReadOnlyCollection<TrayItem?> snapshot = _inventory.GetSnapshot();
        _trayPanel.Render(snapshot);
    }

    private ItemImageCatalog GetItemImageCatalog()
    {
        return _itemImageCatalog
            ?? throw new InvalidOperationException("The tray debug panel requires the shared room item image catalog.");
    }

    private static void AddButton(Control parent, string label, Action action, bool secondary = false)
    {
        var button = new Button
        {
            Text = label,
            CustomMinimumSize = new Vector2(110.0f, 39.0f),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            FocusMode = Control.FocusModeEnum.None
        };
        button.AddThemeFontSizeOverride("font_size", 12);
        button.AddThemeColorOverride("font_color", secondary ? Ink : Paper);
        button.AddThemeStyleboxOverride("normal", CreateButtonStyle(secondary));
        button.AddThemeStyleboxOverride("hover", CreateButtonStyle(secondary, true));
        button.Pressed += action;
        parent.AddChild(button);
    }

    private static StyleBoxFlat CreatePanelStyle()
    {
        var style = new StyleBoxFlat
        {
            BgColor = Paper,
            BorderColor = new Color("e5ddcb"),
            ShadowColor = new Color(0.17f, 0.14f, 0.1f, 0.1f),
            ShadowSize = 7,
            ShadowOffset = new Vector2(0.0f, 3.0f),
            ContentMarginLeft = 17.0f,
            ContentMarginRight = 17.0f,
            ContentMarginTop = 10.0f,
            ContentMarginBottom = 10.0f
        };
        style.SetBorderWidthAll(1);
        style.SetCornerRadiusAll(16);
        return style;
    }

    private static StyleBoxFlat CreateButtonStyle(bool secondary, bool hovered = false)
    {
        var style = new StyleBoxFlat
        {
            BgColor = secondary
                ? hovered ? new Color("ebe6da") : new Color("f3efe5")
                : hovered ? new Color("7d9381") : Green,
            BorderColor = secondary ? new Color("e4ddce") : new Color("728778"),
            ContentMarginLeft = 9.0f,
            ContentMarginRight = 9.0f,
            ContentMarginTop = 6.0f,
            ContentMarginBottom = 6.0f
        };
        style.SetBorderWidthAll(1);
        style.SetCornerRadiusAll(9);
        return style;
    }
}
