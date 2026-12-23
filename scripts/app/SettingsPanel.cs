using DTidyRoom.Art;
using Godot;
using static TidyRoom.App.DialogStyle;

namespace TidyRoom.App;

public partial class SettingsPanel : CanvasLayer
{
    private const string SavePath = "user://settings.cfg";
    private const string AudioSection = "audio";
    private const int DialogLayer = 11;
    private const float ButtonSize = 56.0f;
    private static readonly Color Ink = new("2c4536");
    private static readonly Color MutedInk = new("526451");

    private Label? _saveWarning;

    internal void ShowSaveStatus(bool saved)
    {
        if (!saved && _saveWarning == null)
        {
            _saveWarning = CreateLabel("本机存档写入失败，请检查存储空间", 17, new Color("a52c24"));
            _saveWarning.MouseFilter = Control.MouseFilterEnum.Ignore;
            AddChild(_saveWarning);
            _saveWarning.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop);
        }
        if (_saveWarning != null) _saveWarning.Visible = !saved;
    }

    private Button _gear = null!;
    private ColorRect _overlay = null!;
    private CenterContainer _dialogCenter = null!;
    private VictoryFireworks _fireworks = null!;
    private PanelContainer _dialog = null!;
    private Button _close = null!;
    private string _exitMessage = string.Empty;
    private HSlider _music = null!;
    private HSlider _effects = null!;
    private CheckButton _maximize = null!;
    private CheckButton _fullScreen = null!;
    private Button _exitLevel = null!;
    private bool _volumeChanged;
    private Tween? _gearAnimation;
    public event Action? ExitLevelRequested;

    public bool IsOpen => _overlay.IsVisibleInTree();

    public override void _Ready()
    {
        Layer = DialogLayer;
        BuildEntrance();
        BuildWallet();
        BuildDialogs();
        Hide();
    }

    public override void _ExitTree()
    {
        GetWindow().SizeChanged -= SyncWindowMode;
        SaveVolume();
    }

    internal void SetTutorialBlocked(bool blocked)
    {
        // The tutorial mask is on layer 7. Its transparent holes only guide room taps.
        Layer = blocked && !IsOpen ? 6 : DialogLayer;
        _gear.Disabled = blocked;
        _gear.FocusMode = blocked ? Control.FocusModeEnum.None : Control.FocusModeEnum.All;
    }

    public void ShowOnHome()
    {
        _gear.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        _gear.OffsetLeft = -64.0f - ButtonSize;
        _gear.OffsetRight = -64.0f;
        _gear.OffsetTop = 64.0f;
        _gear.OffsetBottom = 64.0f + ButtonSize;
        _maximize.Hide();
        _exitLevel.Hide();
        ShowGear();
    }

    public void ShowInLevel(bool tutorial)
    {
        _gear.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft);
        _gear.OffsetLeft = 24.0f;
        _gear.OffsetRight = 24.0f + ButtonSize;
        _gear.OffsetTop = 24.0f;
        _gear.OffsetBottom = 24.0f + ButtonSize;
        _maximize.Visible = OperatingSystem.IsWindows() && !Engine.IsEmbeddedInEditor();
        _exitLevel.Show();
        _exitMessage = tutorial
            ? "退出后，下次进入时将重新开始教学。"
            : "返回主页后，可以继续这个关卡。";
        ShowGear();
    }

    private void ShowGear()
    {
        _gear.Show();
        Show();
        _gearAnimation?.Kill();
        _gear.PivotOffset = _gear.Size * 0.5f;
        _gear.Scale = Vector2.One * 0.55f;
        _gearAnimation = _gear.CreateTween();
        _gearAnimation.TweenProperty(_gear, "scale", Vector2.One, 0.25)
            .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }

    private void BuildEntrance()
    {
        var root = new Control { Name = "SettingsRoot", MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(root);
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        _gear = new Button
        {
            Name = "SettingsButton",
            Icon = ArtTexture.Load("res://assets/art/ui/settings-gear.svg", 24),
            IconAlignment = HorizontalAlignment.Center,
            CustomMinimumSize = new Vector2(ButtonSize, ButtonSize),
            AccessibilityName = "设置"
        };
        var gearStyle = CreateGearStyle(new Color("f9faf3"));
        _gear.AddThemeStyleboxOverride("normal", gearStyle);
        _gear.AddThemeStyleboxOverride("disabled", gearStyle);
        _gear.AddThemeStyleboxOverride("hover", CreateGearStyle(new Color("e9f0e5")));
        _gear.AddThemeStyleboxOverride("pressed", CreateGearStyle(new Color("e0e9dc")));
        _gear.Pressed += OpenSettings;
        root.AddChild(_gear);
    }

    private void BuildDialogs()
    {
        _overlay = new ColorRect
        {
            Name = "SettingsOverlay",
            Color = new Color("27382e77"),
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
            Visible = false
        };
        AddChild(_overlay);
        _overlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        _fireworks = new VictoryFireworks { Name = "VictoryFireworks", MouseFilter = Control.MouseFilterEnum.Ignore };
        _overlay.AddChild(_fireworks);
        _fireworks.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        _dialogCenter = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _overlay.AddChild(_dialogCenter);
        _dialogCenter.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        _dialog = CreateCard();
        _dialog.Name = "SettingsDialog";
        _dialogCenter.AddChild(_dialog);
        _choiceDialog = CreateCard();
        _choiceDialog.Name = "GameChoiceDialog";
        _choiceDialog.Hide();
        _dialogCenter.AddChild(_choiceDialog);
        BuildSettingsContent();
        BuildChoiceContent();
    }

    private void BuildSettingsContent()
    {
        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 18);
        _dialog.AddChild(content);

        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 12);
        content.AddChild(header);

        var iconTile = new PanelContainer { CustomMinimumSize = new Vector2(44.0f, 44.0f) };
        iconTile.AddThemeStyleboxOverride("panel", RoundedStyle(new Color("e7eddd"), new Color("d3dec8"), 13));
        header.AddChild(iconTile);
        var icon = new TextureRect
        {
            Texture = _gear.Icon,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepCentered,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        iconTile.AddChild(icon);

        Label title = CreateLabel("设置", 27, Ink);
        title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        header.AddChild(title);

        _close = MakeButton("×", "CloseSettings", new Color("f2ead9"), new Color("dccdb4"), Ink);
        _close.AccessibilityName = "关闭设置";
        _close.CustomMinimumSize = new Vector2(42.0f, 42.0f);
        _close.AddThemeFontSizeOverride("font_size", 24);
        _close.Pressed += CloseDialog;
        header.AddChild(_close);

        using var config = new ConfigFile();
        config.Load(SavePath);
        double legacy = config.GetValue(AudioSection, "master_volume", 100.0).AsDouble();
        double Load(string key)
        {
            double value = config.GetValue(AudioSection, key, legacy).AsDouble();
            return double.IsFinite(value) ? Math.Clamp(value, 0, 100) : 100;
        }
        _music = AddSlider(content, "Music", "音乐音量", Load("music_volume"));
        _effects = AddSlider(content, "Effects", "音效音量", Load("effects_volume"));

        _maximize = AddMode(content, "窗口最大化", "MaximizeWindow", Window.ModeEnum.Maximized);
        _fullScreen = AddMode(content, "全屏", "FullScreen", Window.ModeEnum.Fullscreen);
        GetWindow().SizeChanged += SyncWindowMode;
        content.AddChild(CreateLabel("游戏进度仅保存在本机", 16, Ink));

        _exitLevel = MakeButton("退出关卡", "ExitLevel", new Color("f6e7dc"), new Color("e2c4b0"), new Color("805441"));
        _exitLevel.Pressed += () => ShowChoice("退出关卡", _exitMessage, "继续游戏", "返回主页", stay =>
        {
            if (!stay)
            {
                ExitLevelRequested?.Invoke();
            }
        }, hideFocus: !_exitLevel.HasFocus(ignoreHiddenFocus: true));
        content.AddChild(_exitLevel);
    }

    private CheckButton AddMode(VBoxContainer content, string caption, string name, Window.ModeEnum mode)
    {
        var toggle = new CheckButton { Name = name, Text = caption, CustomMinimumSize = new Vector2(0, 46) };
        ApplyButtonStyle(toggle, new Color("f5eddd"), new Color("e3d5bb"), Ink);
        toggle.AddThemeIconOverride("unchecked", ArtTexture.Load("res://assets/art/ui/settings-toggle-off.svg", 42));
        toggle.AddThemeIconOverride("checked", ArtTexture.Load("res://assets/art/ui/settings-toggle-on.svg", 42));
        toggle.Toggled += enabled =>
        {
            var window = GetWindow();
            if (window.Mode != Window.ModeEnum.Windowed) window.Mode = Window.ModeEnum.Windowed;
            if (enabled) window.Mode = mode;
            SyncWindowMode();
        };
        content.AddChild(toggle);
        return toggle;
    }

    private void SyncWindowMode()
    {
        _maximize.SetPressedNoSignal(GetWindow().Mode == Window.ModeEnum.Maximized);
        _fullScreen.SetPressedNoSignal(GetWindow().Mode == Window.ModeEnum.Fullscreen);
    }

    private void OpenSettings()
    {
        if (_gear.Disabled)
        {
            return;
        }

        SyncWindowMode();
        DropDialog(_dialog);
        Control[] options = [_close, _music, _effects, _maximize, _fullScreen, _exitLevel];
        SetFocusLoop(options.Where(option => option.Visible).ToArray());
        _close.GrabFocus(hideFocus: !_gear.HasFocus(ignoreHiddenFocus: true));
    }

    private HSlider AddSlider(VBoxContainer content, string busName, string caption, double initial)
    {
        var volumeCard = new PanelContainer();
        var volumeStyle = RoundedStyle(new Color("edf0e5"), new Color("dbe3d1"), 16);
        volumeStyle.ContentMarginLeft = volumeStyle.ContentMarginRight = 18.0f;
        volumeStyle.ContentMarginTop = 13.0f;
        volumeStyle.ContentMarginBottom = 15.0f;
        volumeCard.AddThemeStyleboxOverride("panel", volumeStyle);
        content.AddChild(volumeCard);

        var volumeContent = new VBoxContainer();
        volumeContent.AddThemeConstantOverride("separation", 9);
        volumeCard.AddChild(volumeContent);

        var volumeHeader = new HBoxContainer();
        volumeContent.AddChild(volumeHeader);
        Label volumeTitle = CreateLabel(caption, 18, Ink);
        volumeTitle.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        volumeHeader.AddChild(volumeTitle);
        var percent = CreateLabel(string.Empty, 16, MutedInk);
        volumeHeader.AddChild(percent);

        var volume = new HSlider
        {
            Name = busName + "Volume",
            AccessibilityName = caption,
            CustomMinimumSize = new Vector2(0.0f, 28.0f),
            MaxValue = 100.0,
            Step = 1.0,
            Value = initial
        };
        Texture2D thumb = ArtTexture.Load("res://assets/art/ui/settings-slider-thumb.svg", 22);
        volume.AddThemeIconOverride("grabber", thumb);
        volume.AddThemeIconOverride("grabber_highlight", thumb);
        volume.AddThemeStyleboxOverride("slider", SliderTrack(new Color("ced8c7")));
        volume.AddThemeStyleboxOverride("grabber_area", SliderTrack(new Color("65836a")));
        volume.AddThemeStyleboxOverride("grabber_area_highlight", SliderTrack(new Color("4c7055")));
        volume.AddThemeStyleboxOverride("focus", FocusStyle());
        volumeContent.AddChild(volume);
        void ApplyVolume(double value)
        {
            percent.Text = $"{value:0}%";
            int index = AudioServer.GetBusIndex(busName);
            AudioServer.SetBusMute(index, value == 0);
            AudioServer.SetBusVolumeLinear(index, Math.Max(.0001f, (float)(value / 100)));
        }
        ApplyVolume(volume.Value);
        volume.ValueChanged += value =>
        {
            ApplyVolume(value);
            _volumeChanged = true;
        };
        return volume;
    }

    private void SaveVolume()
    {
        if (!_volumeChanged)
        {
            return;
        }

        using var config = new ConfigFile();
        config.SetValue(AudioSection, "music_volume", _music.Value);
        config.SetValue(AudioSection, "effects_volume", _effects.Value);
        string temporary = SavePath + ".tmp";
        Error result = config.Save(temporary);
        if (result == Error.Ok)
        {
            result = DirAccess.RenameAbsolute(temporary, SavePath);
        }

        _volumeChanged = result != Error.Ok;
        if (_volumeChanged)
        {
            GD.PushWarning($"Could not save game volume: {result}");
        }
    }

}
