using Godot;

namespace TidyRoom.App;

public partial class HomePanel : CanvasLayer
{
    private static readonly Color Ink = new("2c4536");
    private Button _play = null!;

    public event Action? PlayRequested;

    public override void _Ready()
    {
        Layer = 10;
        var root = new Control { Name = "HomeRoot", MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(root);
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var title = new Label { Text = "3D Tidy Room", MouseFilter = Control.MouseFilterEnum.Ignore };
        title.AddThemeFontOverride("font", new SystemFont { FontNames = ["Arial Rounded MT Bold", "Trebuchet MS", "sans-serif"], FontWeight = 700 });
        title.AddThemeFontSizeOverride("font_size", 31);
        title.AddThemeColorOverride("font_color", Ink);
        root.AddChild(title);
        title.Position = new Vector2(64.0f, 71.0f);

        _play = new Button { Name = "PlayLevel", CustomMinimumSize = new Vector2(276.0f, 63.0f) };
        _play.AddThemeFontSizeOverride("font_size", 23);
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
        _play.OffsetTop = -131.0f;
        _play.OffsetBottom = -68.0f;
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
        style.SetCornerRadiusAll(13);
        return style;
    }
}
