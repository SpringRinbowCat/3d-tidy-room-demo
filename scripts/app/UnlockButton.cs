using Godot;

namespace TidyRoom.App;

internal sealed partial class UnlockButton : Button
{
    private CoinLabel? _price;
    private TextureRect? _preview;
    private int _cost;

    public static UnlockButton Create(Unlock kind, Action pressed)
    {
        bool order = kind == Unlock.Order;
        bool ad = kind == Unlock.AdTray;
        string style = order ? "order" : ad ? "ad" : "tray";
        var button = new UnlockButton
        {
            Name = "Unlock" + kind, _cost = RoundUnlocks.Price(kind),
            TextureFilter = TextureFilterEnum.LinearWithMipmaps,
            CustomMinimumSize = order ? new Vector2(173, 84) : new Vector2(72, 72),
            AccessibilityName = order ? "解锁新的订单栏" : ad ? "观看广告解锁暂存格" : "金币解锁暂存格"
        };
        var art = new StyleBoxTexture { Texture = Load("unlock-" + style) };
        foreach (string state in new[] { "normal", "hover", "pressed", "disabled", "hover_pressed" })
            button.AddThemeStyleboxOverride(state, art);
        button.Pressed += pressed;
        if (order)
        {
            button._preview = button.ImageAt(9, 15, 54);
            button._preview.Modulate = new Color(1, 1, 1, .6f);
            button.ImageAt(78, 14, 16).Texture = Load("lock");
            button.TextAt("下一单", 94, 10, 62, "736047");
        }
        else
        {
            int size = ad ? 30 : 26;
            button.ImageAt((72 - size) / 2, 9, size).Texture = Load(ad ? "video" : "lock");
            if (ad) button.TextAt("广告", 0, 38, 72, "3c7152");
        }

        if (!ad)
        {
            var price = CoinLabel.Create(order ? 16 : 15, order ? 23 : 20, "815020");
            price.Position = order ? new Vector2(69, 39) : new Vector2(0, 38);
            price.Size = new Vector2(order ? 80 : 72, 26);
            if (order)
            {
                var pill = new Panel { Position = price.Position, Size = price.Size, MouseFilter = MouseFilterEnum.Ignore };
                var fill = new StyleBoxFlat { BgColor = new Color("ffedbd") };
                fill.SetCornerRadiusAll(12);
                pill.AddThemeStyleboxOverride("panel", fill);
                button.AddChild(pill);
            }
            button.AddChild(price);
            button._price = price;
        }
        return button;
    }

    public void Refresh(long coins, bool blocked, Texture2D? preview = null)
    {
        Disabled = blocked;
        Modulate = new Color(1, 1, 1, blocked ? .48f : 1f);
        FocusMode = blocked ? FocusModeEnum.None : FocusModeEnum.All;
        _price?.SetValue(_cost, coins >= _cost);
        if (_preview != null) _preview.Texture = preview;
    }

    private static Texture2D Load(string style) => GD.Load<Texture2D>($"res://assets/art/ui/{style}.svg");

    private TextureRect ImageAt(int x, int y, int size)
    {
        var icon = new TextureRect
        {
            Position = new Vector2(x, y), Size = Vector2.One * size,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = MouseFilterEnum.Ignore,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered
        };
        AddChild(icon);
        return icon;
    }

    private void TextAt(string text, int x, int y, int width, string color)
    {
        var label = new Label
        {
            Text = text, Position = new Vector2(x, y), Size = new Vector2(width, 24),
            HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore
        };
        label.AddThemeFontSizeOverride("font_size", 15);
        label.AddThemeColorOverride("font_color", new Color(color));
        AddChild(label);
    }
}
