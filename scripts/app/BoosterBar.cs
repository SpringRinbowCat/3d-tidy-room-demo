using DTidyRoom.Presentation;
using Godot;
using static TidyRoom.App.DialogStyle;

namespace TidyRoom.App;

internal sealed partial class BoosterBar : CanvasLayer
{
    private const float Edge = TrayPanel.SlotSize * 2 / 3;
    private const float Pitch = Edge + 16;
    private sealed record Cell(Button Button, TextureRect Icon, Label Badge, CoinLabel Price);
    private readonly Dictionary<Booster, Cell> _cells = [];
    internal event Action<Booster>? Requested;

    public override void _Ready()
    {
        Layer = 8;
        Hide();
        foreach (var kind in Stock.Kinds)
        {
            var button = MakeButton("", "Use" + kind, new Color("fffaf0"), new Color("dacaae"), new Color("395438"));
            button.AccessibilityName = Stock.Title(kind);
            button.CustomMinimumSize = Vector2.One * Edge;
            button.AddThemeStyleboxOverride("disabled", RoundedStyle(new Color("f4f0e6"), new Color("d4cebf"), 13));
            var normal = (StyleBoxFlat)button.GetThemeStylebox("normal");
            normal.ShadowColor = new Color("62442944");
            normal.ShadowSize = 4;
            normal.ShadowOffset = Vector2.Down * 3;
            AddChild(button);
            button.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom);
            button.OffsetLeft = ((int)kind - 1) * Pitch - Edge / 2;
            button.OffsetRight = button.OffsetLeft + Edge;
            button.OffsetBottom = -TrayPanel.TrayTop - 10;
            button.OffsetTop = button.OffsetBottom - Edge;
            button.Pressed += () => Requested?.Invoke(kind);
            var icon = new TextureRect
            {
                Texture = Stock.Icon(kind), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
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
            var price = CoinLabel.Create(12, 16, "80501d");
            price.Position = new Vector2(0, 29);
            price.Size = new Vector2(Edge, 17);
            button.AddChild(price);
            _cells[kind] = new Cell(button, icon, badge, price);
        }
    }

    internal Vector2 Center(Booster kind) => _cells[kind].Button.GetGlobalRect().GetCenter();

    internal void Refresh(Stock tools, long coins, Func<Booster, bool> allowed, bool guided)
    {
        foreach (var (kind, cell) in _cells)
        {
            int count = tools[kind];
            cell.Button.Disabled = !allowed(kind);
            cell.Button.TooltipText = guided ? "" : !cell.Button.Disabled ? Stock.Title(kind) : kind switch
            {
                Booster.Undo => "当前没有可撤回的物件",
                Booster.Space => "临时暂存格已达上限",
                _ => "已有高亮提示"
            };
            cell.Button.FocusMode = cell.Button.Disabled ? Control.FocusModeEnum.None : Control.FocusModeEnum.All;
            cell.Button.Modulate = cell.Button.Disabled ? new Color(.77f, .77f, .77f, .76f) : Colors.White;
            cell.Price.Visible = count == 0;
            cell.Price.SetValue(Stock.Cost, coins >= Stock.Cost);
            cell.Badge.Visible = count > 0;
            cell.Badge.Text = count.ToString(System.Globalization.CultureInfo.InvariantCulture);
            cell.Badge.Size = new Vector2(23, 23);
            float fit = Math.Min(1f, (Edge + 8) / cell.Badge.Size.X);
            cell.Badge.Scale = Vector2.One * fit;
            cell.Badge.Position = new Vector2(Edge + 8 - cell.Badge.Size.X * fit, -8);
            cell.Icon.Size = Vector2.One * (count > 0 ? 32 : 26);
            cell.Icon.Position = count > 0 ? new Vector2(7, 9) : new Vector2(11, 3);
        }
    }
}
