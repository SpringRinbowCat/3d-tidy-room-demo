using DTidyRoom.Presentation;
using Godot;
using static TidyRoom.App.DialogStyle;

namespace TidyRoom.App;

internal sealed partial class BoosterBar : CanvasLayer
{
    private const float Edge = TrayPanel.SlotSize * 5 / 6;
    internal const float FocusRadius = Edge * 0.8f;
    private const float Pitch = Edge + 16;
    private const float Left = -375;
    private const float Top = -TrayPanel.TrayTop - Edge - 14;
    internal static Rect2 Backplate => new(Left - 68, Top - 10, 292, 80);
    private readonly Panel _plate = new() { Name = "ToolPlate", MouseFilter = Control.MouseFilterEnum.Stop };
    private Button _toggle = null!;
    internal bool Folded { get; private set; }
    internal event Action? Toggled;
    internal Vector2 ToggleCenter => _toggle.GetGlobalRect().GetCenter();

    // All coordinates use the same bottom-center anchor as the tray.
    internal static Rect2 Bounds(Booster kind) => new(Left + (int)kind * Pitch, Top, Edge, Edge);
    internal static Rect2 ToggleBounds => new(Left - 56, Top + 8, 44, 44);

    private static void Place(Control button, Rect2 bounds)
    {
        button.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom);
        button.OffsetLeft = bounds.Position.X;
        button.OffsetRight = bounds.End.X;
        button.OffsetTop = bounds.Position.Y;
        button.OffsetBottom = bounds.End.Y;
    }

    internal void SetFolded(bool folded)
    {
        Folded = folded;
        _plate.Visible = !folded;
        _toggle.Text = folded ? "›" : "‹";
        _toggle.AccessibilityName = _toggle.TooltipText = folded ? "展开道具栏" : "收起道具栏";
        foreach (var cell in _cells.Values) cell.Button.Visible = !folded;
    }

    internal void AllowToggle(bool enabled)
    {
        _toggle.Disabled = !enabled;
        _toggle.FocusMode = enabled ? Control.FocusModeEnum.All : Control.FocusModeEnum.None;
    }

    private sealed record Cell(Button Button, TextureRect Icon, Label Badge, CoinLabel Price, TextureRect Ad);
    private readonly Dictionary<Booster, Cell> _cells = [];
    internal event Action<Booster>? Requested;

    public override void _Ready()
    {
        Layer = 8;
        Hide();
        var paper = RoundedStyle(new Color("fffaf0"), new Color("dfcbaa"), 19);
        paper.ShadowColor = new Color("654d2826");
        paper.ShadowSize = 5;
        paper.ShadowOffset = Vector2.Down * 3;
        _plate.AddThemeStyleboxOverride("panel", paper);
        AddChild(_plate);
        Place(_plate, Backplate);
        _toggle = MakeButton("", "ToolToggle", new Color("fffaf0"), new Color("c79f68"), new Color("395438"));
        _toggle.CustomMinimumSize = ToggleBounds.Size;
        _toggle.AddThemeFontSizeOverride("font_size", 28);
        _toggle.Pressed += () => Toggled?.Invoke();
        AddChild(_toggle);
        Place(_toggle, ToggleBounds);
        foreach (var kind in Stock.Kinds)
        {
            var button = MakeButton("", "Use" + kind, new Color("fffaf0"), new Color("c79f68"), new Color("395438"));
            button.CustomMinimumSize = Vector2.One * Edge;
            button.AddThemeStyleboxOverride("disabled", RoundedStyle(new Color("f4f0e6"), new Color("c7bda9"), 13));
            foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
                ((StyleBoxFlat)button.GetThemeStylebox(state)).SetBorderWidthAll(3);
            var normal = (StyleBoxFlat)button.GetThemeStylebox("normal");
            normal.ShadowColor = new Color("62442944");
            normal.ShadowSize = 4;
            normal.ShadowOffset = Vector2.Down * 3;
            AddChild(button);
            Place(button, Bounds(kind));
            button.Pressed += () => Requested?.Invoke(kind);
            var icon = new TextureRect
            {
                Name = "ToolIcon", Texture = Stock.Icon(kind), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = Control.TextureFilterEnum.LinearWithMipmaps, MouseFilter = Control.MouseFilterEnum.Ignore
            };
            button.AddChild(icon);
            var badge = CreateLabel("", 14, Colors.White);
            badge.Name = "Stock";
            badge.MouseFilter = Control.MouseFilterEnum.Ignore;
            badge.HorizontalAlignment = HorizontalAlignment.Center;
            badge.VerticalAlignment = VerticalAlignment.Center;
            var green = RoundedStyle(new Color("25553c"), new Color("fffdf5"), 12);
            green.ContentMarginLeft = green.ContentMarginRight = 4;
            badge.AddThemeStyleboxOverride("normal", green);
            button.AddChild(badge);
            var price = CoinLabel.Create(14, 17, "80501d");
            price.Name = "Price";
            price.SetValue(Stock.Cost);
            price.Position = new Vector2(0, Edge - 22);
            price.Size = new Vector2(Edge, 18);
            button.AddChild(price);
            var ad = new TextureRect
            {
                Name = "AdIcon", Texture = GD.Load<Texture2D>("res://assets/art/ui/video.svg"),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = Control.MouseFilterEnum.Ignore,
                Position = new Vector2((Edge - 21) / 2, Edge - 23), Size = Vector2.One * 21,
                TextureFilter = Control.TextureFilterEnum.LinearWithMipmaps
            };
            button.AddChild(ad);
            _cells[kind] = new Cell(button, icon, badge, price, ad);
        }
        SetFolded(false);
    }

    internal Vector2 Center(Booster kind) => _cells[kind].Button.GetGlobalRect().GetCenter();

    internal void Refresh(Stock tools, long coins, Func<Booster, bool> allowed, bool guided)
    {
        foreach (var (kind, cell) in _cells)
        {
            int count = tools[kind];
            cell.Button.Disabled = !allowed(kind);
            cell.Button.TooltipText = guided ? "" : !cell.Button.Disabled ? Stock.Description(kind) : kind switch
            {
                Booster.Undo => "当前没有可撤回的物件",
                Booster.Space => "临时暂存格已达上限",
                _ => "已有高亮提示"
            };
            cell.Button.FocusMode = cell.Button.Disabled ? Control.FocusModeEnum.None : Control.FocusModeEnum.All;
            cell.Button.Modulate = cell.Button.Disabled ? new Color(.77f, .77f, .77f, .76f) : Colors.White;
            bool ad = tools.RequiresAd(kind, coins);
            cell.Button.AccessibilityName = ad ? $"观看广告使用{Stock.Title(kind)}" : Stock.Title(kind);
            cell.Ad.Visible = ad;
            cell.Price.Visible = count == 0 && !ad;
            cell.Badge.Visible = count > 0;
            cell.Badge.Text = count.ToString(System.Globalization.CultureInfo.InvariantCulture);
            cell.Badge.Size = new Vector2(23, 23);
            float fit = Math.Min(1f, (Edge + 8) / cell.Badge.Size.X);
            cell.Badge.Scale = Vector2.One * fit;
            cell.Badge.Position = new Vector2(Edge + 8 - cell.Badge.Size.X * fit, -8);
            cell.Icon.Size = Vector2.One * (count > 0 ? 42 : 34);
            cell.Icon.Position = count > 0 ? new Vector2(7, 10) : new Vector2((Edge - cell.Icon.Size.X) / 2, 4);
        }
    }
}
