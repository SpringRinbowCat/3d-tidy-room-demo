using Godot;

namespace TidyRoom.App;

internal sealed partial class UnlockButton : Button
{
    private Unlock _kind;
    private Panel? _coinOffer;
    private Panel? _freeOffer;
    private Panel _adOffer = null!;
    private TextureRect? _preview;

    public static UnlockButton Create(Unlock kind, Action pressed)
    {
        bool order = kind == Unlock.Order;
        var button = new UnlockButton
        {
            Name = "Unlock" + kind, _kind = kind,
            TextureFilter = TextureFilterEnum.LinearWithMipmaps,
            CustomMinimumSize = order ? new Vector2(173, 84) : new Vector2(72, 72)
        };
        StyleBox art = order ? new StyleBoxTexture { Texture = Load("unlock-order") } : new StyleBoxEmpty();
        foreach (string state in new[] { "normal", "hover", "pressed", "disabled", "hover_pressed" })
            button.AddThemeStyleboxOverride(state, art);
        button.Pressed += pressed;
        if (order)
        {
            button._preview = ImageAt(button, 9, 15, 54);
            button._preview.Modulate = new Color(1, 1, 1, .6f);
            ImageAt(button, 78, 14, 16).Texture = Load("lock");
            TextAt(button, "下一单", 94, 10, 62, "736047", 15);
        }

        if (kind != Unlock.AdTray)
        {
            var coin = button.MakeOffer(order, false);
            if (!order) ImageAt(coin, 23, 9, 26).Texture = Load("lock");
            var price = CoinLabel.Create(order ? 16 : 15, order ? 23 : 20, "815020");
            price.Position = order ? Vector2.Zero : new Vector2(0, 38);
            price.Size = new Vector2(order ? 80 : 72, 26);
            price.SetValue(RoundUnlocks.Price(kind));
            coin.AddChild(price);
            button._coinOffer = coin;
            var free = button.MakeOffer(order, false);
            free.Name = "FreeOffer";
            free.Hide();
            if (!order) ImageAt(free, 23, 9, 26).Texture = Load("lock");
            TextAt(free, "免费", 0, order ? 0 : 38, order ? 80 : 72, "326144", 17);
            button._freeOffer = free;
        }

        var ad = button.MakeOffer(order, true);
        ImageAt(ad, order ? 6 : 21, order ? 1 : 9, order ? 23 : 30).Texture = Load("video");
        TextAt(ad, "广告解锁", order ? 30 : 0, order ? 1 : 38, order ? 60 : 72, "3c7152", 14);
        button._adOffer = ad;
        return button;
    }

    private Panel MakeOffer(bool order, bool ad)
    {
        var panel = new Panel { Name = ad ? "AdOffer" : "CoinOffer", MouseFilter = MouseFilterEnum.Ignore };
        if (order)
        {
            panel.Position = new Vector2(ad ? 66 : 69, 39);
            panel.Size = new Vector2(ad ? 96 : 80, 26);
            var fill = new StyleBoxFlat { BgColor = new Color(ad ? "e0efd6" : "ffedbd") };
            fill.SetCornerRadiusAll(12);
            panel.AddThemeStyleboxOverride("panel", fill);
        }
        else
        {
            panel.Size = CustomMinimumSize;
            panel.AddThemeStyleboxOverride("panel", new StyleBoxTexture { Texture = Load(ad ? "unlock-ad" : "unlock-tray") });
        }
        AddChild(panel);
        return panel;
    }

    public void Refresh(long coins, bool blocked, Texture2D? preview = null, bool free = false)
    {
        Disabled = blocked;
        Modulate = new Color(1, 1, 1, blocked ? .48f : 1f);
        FocusMode = blocked ? FocusModeEnum.None : FocusModeEnum.All;
        bool ad = RoundUnlocks.RequiresAd(_kind, coins);
        _adOffer.Visible = !free && ad;
        if (_freeOffer != null) _freeOffer.Visible = free;
        if (_coinOffer != null) _coinOffer.Visible = !free && !ad;
        string target = _kind == Unlock.Order ? "订单栏" : "暂存格";
        AccessibilityName = free ? $"免费解锁{target}" : ad ? $"观看广告解锁{target}" : $"解锁{target}，{RoundUnlocks.Price(_kind)} 金币";
        if (_preview != null) _preview.Texture = preview;
    }

    private static Texture2D Load(string style) => GD.Load<Texture2D>($"res://assets/art/ui/{style}.svg");

    private static TextureRect ImageAt(Control parent, int x, int y, int size)
    {
        var icon = new TextureRect
        {
            Position = new Vector2(x, y), Size = Vector2.One * size,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = MouseFilterEnum.Ignore,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered
        };
        parent.AddChild(icon);
        return icon;
    }

    private static void TextAt(Control parent, string text, int x, int y, int width, string color, int fontSize)
    {
        var label = new Label
        {
            Text = text, Position = new Vector2(x, y),
            HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore
        };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", new Color(color));
        label.Size = new Vector2(width, 24);
        parent.AddChild(label);
    }
}
