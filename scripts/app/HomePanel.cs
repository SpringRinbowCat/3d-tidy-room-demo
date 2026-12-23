using Godot;

namespace TidyRoom.App;

public partial class HomePanel : CanvasLayer
{
    private Button _play = null!;

    public event Action? PlayRequested;

    public override void _Ready()
    {
        Layer = 10;
        var root = new Control { Name = "HomeRoot", MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(root);
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        root.AddChild(new TextureRect
        {
            Name = "Wordmark", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
            Texture = GD.Load<Texture2D>("res://assets/art/ui/wordmark.png"),
            Size = new Vector2(380, 122), Position = new Vector2(37, 23),
            MouseFilter = Control.MouseFilterEnum.Ignore
        });

        _play = new Button { Name = "PlayLevel", CustomMinimumSize = new Vector2(278.0f, 72.0f) };
        _play.AddThemeFontSizeOverride("font_size", 28);
        _play.AddThemeColorOverride("font_color", new Color("fff9e8"));
        _play.AddThemeColorOverride("font_hover_color", Colors.White);
        _play.AddThemeColorOverride("font_pressed_color", Colors.White);
        _play.AddThemeStyleboxOverride("normal", CreateButtonStyle(new Color("41654e"), new Color("294735")));
        _play.AddThemeStyleboxOverride("hover", CreateButtonStyle(new Color("4e775c"), new Color("294735")));
        _play.AddThemeStyleboxOverride("pressed", CreateButtonStyle(new Color("345742"), new Color("294735")));
        root.AddChild(_play);
        _play.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom);
        _play.OffsetLeft = -138.0f;
        _play.OffsetRight = 138.0f;
        _play.OffsetTop = -115.0f;
        _play.OffsetBottom = -43.0f;
        _play.Pressed += () => PlayRequested?.Invoke();
    }

    public void ShowLevel(int number)
    {
        _play.Text = $"第 {number} 关";
        Show();
    }

    private static StyleBoxFlat CreateButtonStyle(Color background, Color border)
    {
        var style = new StyleBoxFlat
        {
            BgColor = background,
            BorderColor = border,
            ShadowColor = border,
            ShadowOffset = new Vector2(0.0f, 3.0f),
            ShadowSize = 3
        };
        style.SetBorderWidthAll(1);
        style.SetCornerRadiusAll(25);
        return style;
    }
}
