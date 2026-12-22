using Godot;

namespace TidyRoom.App;

public partial class HomePanel : CanvasLayer
{
    private static readonly Color Ink = new("2c4536");
    private Button _play = null!;
    private AcceptDialog? _settings;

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

        var settingsButton = new Button { Name = "SettingsButton", Text = "设置", CustomMinimumSize = new Vector2(60.0f, 44.0f) };
        settingsButton.AddThemeFontSizeOverride("font_size", 15);
        settingsButton.AddThemeColorOverride("font_color", Ink);
        settingsButton.AddThemeColorOverride("font_hover_color", Ink);
        settingsButton.AddThemeColorOverride("font_pressed_color", Ink);
        settingsButton.AddThemeStyleboxOverride("normal", CreateButtonStyle(new Color("f9faf3"), new Color("bbcab8")));
        settingsButton.AddThemeStyleboxOverride("hover", CreateButtonStyle(new Color("e9f0e5"), new Color("bbcab8")));
        settingsButton.AddThemeStyleboxOverride("pressed", CreateButtonStyle(new Color("e0e9dc"), new Color("bbcab8")));
        root.AddChild(settingsButton);
        settingsButton.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        settingsButton.OffsetLeft = -124.0f;
        settingsButton.OffsetRight = -64.0f;
        settingsButton.OffsetTop = 66.0f;
        settingsButton.OffsetBottom = 110.0f;
        settingsButton.Pressed += OpenSettings;
    }

    public void ShowLevel(int number)
    {
        _play.Text = $"第 {number} 关";
        Show();
    }

    private void OpenSettings()
    {
        _settings ??= CreateSettings();
        _settings.PopupCentered(new Vector2I(280, 120));
    }

    private AcceptDialog CreateSettings()
    {
        var dialog = new AcceptDialog { Title = "设置", OkButtonText = "关闭" };
        var fullScreen = new CheckButton
        {
            Text = "全屏",
            ButtonPressed = GetWindow().Mode == Window.ModeEnum.Fullscreen
        };
        fullScreen.Toggled += enabled => GetWindow().Mode = enabled ? Window.ModeEnum.Fullscreen : Window.ModeEnum.Windowed;
        dialog.AddChild(fullScreen);
        AddChild(dialog);
        return dialog;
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
