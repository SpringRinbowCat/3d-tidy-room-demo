using System.Globalization;
using Godot;

namespace TidyRoom.App;

// The digit strip uses the same rounded outlines as the price and reward artwork.
internal sealed partial class CoinLabel : Control
{
    private readonly Texture2D _digits = GD.Load<Texture2D>("res://assets/art/ui/coin-digits.svg");
    private readonly Texture2D _coin = GD.Load<Texture2D>("res://assets/art/ui/coin.svg");
    private string _text = "";
    private float _height;
    private float _icon;
    private Color _ink;
    private bool _reward;
    private bool _affordable = true;
    private Vector2 _center;

    public Vector2 CoinCenter => GlobalPosition + _center;

    public static CoinLabel Create(float height, float icon, string color, bool reward = false)
    {
        var label = new CoinLabel
        {
            _height = height, _icon = icon, _ink = new Color(color), _reward = reward,
            MouseFilter = MouseFilterEnum.Ignore, TextureFilter = TextureFilterEnum.LinearWithMipmaps
        };
        label.SetValue(0);
        return label;
    }

    private static int Advance(char c) => c switch { ',' => 9, '1' => 18, _ => 23 };

    public void SetValue(long value, bool affordable = true)
    {
        _text = (_reward ? "+" : "") + value.ToString(_reward ? "0" : "N0", CultureInfo.InvariantCulture);
        AccessibilityName = $"{_text} 金币";
        float width = _icon + _height * (0.35f + _text.Sum(Advance) / 28f);
        CustomMinimumSize = new Vector2(width, Math.Max(_height * 1.15f, _icon));
        _affordable = affordable;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float x = (Size.X - CustomMinimumSize.X) / 2;
        _center = new Vector2(x + _icon / 2, Size.Y / 2);
        DrawTextureRect(_coin, new Rect2(_center - Vector2.One * (_icon / 2), Vector2.One * _icon), false);
        x += _icon + _height * 0.35f;
        float unit = _height / 28;
        foreach (char c in _text)
        {
            int index = "0123456789+,".IndexOf(c);
            var target = new Rect2(x, Size.Y / 2 - 14 * unit, 24 * unit, 32 * unit);
            DrawTextureRectRegion(_digits, target, new Rect2(index * 96, 0, 96, 128),
                _affordable ? _ink : new Color("c63e2c"));
            x += Advance(c) * unit;
        }
    }
}
