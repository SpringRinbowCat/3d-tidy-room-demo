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
    private PanelContainer _choiceDialog = null!;
    private Label _choiceTitle = null!;
    private Label _choiceMessage = null!;
    private Button _primaryChoice = null!;
    private Button _secondaryChoice = null!;
    private Button _close = null!;
    private string _exitMessage = string.Empty;
    private Action<bool>? _onChoice;
    private HSlider _music = null!;
    private HSlider _effects = null!;
    private CheckButton _maximize = null!;
    private CheckButton _fullScreen = null!;
    private Button _exitLevel = null!;
    private bool _volumeChanged;
    private enum CancelAction { Dismiss, Secondary, Block }
    private CancelAction _cancelAction;
    private Tween? _gearAnimation;
    private Tween? _dialogAnimation;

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

    public override void _UnhandledInput(InputEvent @event)
    {
        if (IsOpen && @event.IsActionPressed("ui_cancel"))
        {
            GetViewport().SetInputAsHandled();
            if (_cancelAction == CancelAction.Secondary) Choose(false);
            else if (_cancelAction == CancelAction.Dismiss) CloseDialog();
        }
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

    internal void ShowRecovery(Action retry)
    {
        _gear.Hide();
        Show();
        ShowChoice("无法读取存档", "请检查本机存储后重试。原存档将保留。", "重试", "新建存档", again =>
        {
            if (again) retry();
            else ShowChoice("新建存档", "将原文件另存备份，并从教学关重新开始。", "确认新建", "取消", reset =>
            {
                if (reset) ProgressStorage.Reset();
                retry();
            }, true, CancelAction.Secondary);
        }, true, CancelAction.Block);
    }

    internal void ShowInvalidRound(Action restart)
    {
        ShowChoice("无法继续本关", "关卡进度与当前场景不匹配。重新开始会备份原存档，保留金币和道具。",
            "重新开始", "返回主页", start => { if (start) restart(); }, true);
    }

    internal void ShowWriteFailure(Action retry, Action cancel, string cancelText = "返回主页")
    {
        Show();
        ShowChoice("进度未保存", "请检查存储空间和写入权限后重试。", "重试", cancelText,
            again => { if (again) retry(); else cancel(); }, true, CancelAction.Secondary);
    }

    public void ShowResumePrompt(int levelNumber, Action<bool> onChoice)
    {
        ShowChoice("继续游戏", $"第 {levelNumber} 关尚未完成。要继续上次的进度吗？",
            "继续游戏", "不再继续", onChoice, hideFocus: true);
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

    private void BuildChoiceContent()
    {
        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 16);
        _choiceDialog.AddChild(content);
        _choiceTitle = CreateLabel(string.Empty, 27, Ink);
        _choiceTitle.HorizontalAlignment = HorizontalAlignment.Center;
        content.AddChild(_choiceTitle);
        BuildUnlockHint(content);

        _choiceMessage = CreateLabel(string.Empty, 17, MutedInk);
        _choiceMessage.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _choiceMessage.CustomMinimumSize = new Vector2(0.0f, 48.0f);
        // Give wrapping a real width before the first layout pass on startup.
        float padding = _choiceDialog.GetThemeStylebox("panel").GetMinimumSize().X;
        _choiceMessage.Size = new Vector2(_choiceDialog.CustomMinimumSize.X - padding, _choiceMessage.CustomMinimumSize.Y);
        content.AddChild(_choiceMessage);

        _rewardPill = new PanelContainer
        {
            Name = "Reward", SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            CustomMinimumSize = new Vector2(205, 70), Visible = false
        };
        var gold = RoundedStyle(new Color("fff1ca"), new Color("f5d899"), 36);
        gold.SetBorderWidthAll(2);
        gold.ContentMarginRight = 24;
        _rewardPill.AddThemeStyleboxOverride("panel", gold);
        _reward = CoinLabel.Create(33, 54, "a65916", reward: true);
        _rewards = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        _rewards.AddThemeConstantOverride("separation", 12);
        _rewardPill.AddChild(_rewards);
        _rewards.AddChild(_reward);
        content.AddChild(_rewardPill);

        var actions = new HBoxContainer();
        actions.AddThemeConstantOverride("separation", 14);
        content.AddChild(actions);
        _primaryChoice = MakeButton(string.Empty, "PrimaryChoice", new Color("41654e"), new Color("385742"), new Color("fff9ec"));
        _primaryChoice.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _primaryChoice.Pressed += () => Choose(true);

        _secondaryChoice = MakeButton(string.Empty, "SecondaryChoice", new Color("f6e7dc"), new Color("e2c4b0"), new Color("805441"));
        _secondaryChoice.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _secondaryChoice.Pressed += () => Choose(false);
        actions.AddChild(_secondaryChoice);
        actions.AddChild(_primaryChoice);
        _doubleReward = MakeButton("", "DoubleReward", new Color("ffdf91"), new Color("e7b354"), Ink);
        _doubleReward.Visible = false;
        _doubleReward.Pressed += () => _onDoubleReward?.Invoke();
        _doubleReward.AddThemeStyleboxOverride("disabled", RoundedStyle(new Color("f3ecdd"), new Color("e3d9c5"), 19));
        _doubleReward.AddThemeColorOverride("font_disabled_color", MutedInk);
        content.AddChild(_doubleReward);
        _adAlternative = MakeButton("观看广告解锁", "AdInstead", new Color("ffdf91"), new Color("e7b354"), Ink);
        _adAlternative.AccessibilityName = _adAlternative.Text;
        _adAlternative.Text = "";
        _adAlternative.CustomMinimumSize = new Vector2(0, 54);
        var adContent = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        _adAlternative.AddChild(adContent);
        adContent.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        adContent.AddThemeConstantOverride("separation", 10);
        adContent.AddChild(VideoIcon());
        adContent.AddChild(CreateLabel(_adAlternative.AccessibilityName, 20, Ink));
        _adAlternative.Pressed += () => _watchInstead?.Invoke();
        content.AddChild(_adAlternative);
        _doubleOffer = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        _doubleOffer.AddThemeConstantOverride("separation", 10);
        _doubleReward.AddChild(_doubleOffer);
        _doubleOffer.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _doubleOffer.AddChild(VideoIcon());
        _doubleOffer.AddChild(CreateLabel("双倍领取", 21, new Color("704415")));
        _choiceDialog.CustomMinimumSize = new Vector2(476, 0);
        var paper = (StyleBoxFlat)_choiceDialog.GetThemeStylebox("panel");
        paper.ContentMarginLeft = paper.ContentMarginRight = 36;
        paper.ContentMarginTop = paper.ContentMarginBottom = 33;
        paper.SetCornerRadiusAll(32);
        paper.BgColor = new Color("fffaf0");
        _choiceTitle.AddThemeFontSizeOverride("font_size", 32);
        content.AddThemeConstantOverride("separation", 24);
        foreach (var button in new[] { _primaryChoice, _secondaryChoice, _doubleReward })
        {
            button.CustomMinimumSize = new Vector2(0, 60);
            button.AddThemeFontSizeOverride("font_size", 21);
            foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed" })
            {
                var style = (StyleBoxFlat)button.GetThemeStylebox(state);
                style.SetCornerRadiusAll(19);
                style.ShadowColor = new Color(button == _primaryChoice ? "2d503d" : button == _doubleReward ? "d8a044" : "d7c5a7");
                style.ShadowSize = 1;
                style.ShadowOffset = Vector2.Down * (state.Contains("pressed") ? 1 : 4);
            }
        }
        _payment = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        _payment.AddThemeConstantOverride("separation", 10);
        _primaryChoice.AddChild(_payment);
        _payment.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    private void ShowChoice(string title, string message, string primary, string? secondary, Action<bool> onChoice,
        bool hideFocus, CancelAction cancel = CancelAction.Dismiss)
    {
        _cancelAction = cancel;
        _duration.GetParent<Control>().Hide();
        _adAlternative.Hide();
        _rewardPill.Hide();
        _doubleReward.Hide();
        _payment.Hide();
        foreach (Node child in _payment.GetChildren())
        {
            _payment.RemoveChild(child);
            child.QueueFree();
        }
        _primaryChoice.AccessibilityName = primary;
        _primaryChoice.SizeFlagsStretchRatio = 1;
        _choiceTitle.Text = title;
        _choiceMessage.Text = message;
        _choiceMessage.Visible = message.Length > 0;
        _primaryChoice.Text = primary;
        _secondaryChoice.Text = secondary ?? string.Empty;
        _secondaryChoice.Visible = secondary is not null;
        SetFocusLoop(secondary is null ? [_primaryChoice] : [_primaryChoice, _secondaryChoice]);
        _onChoice = onChoice;
        DropDialog(_choiceDialog);
        _primaryChoice.GrabFocus(hideFocus);
    }

    private void Choose(bool primary)
    {
        Action<bool>? onChoice = _onChoice;
        CloseDialog();
        onChoice?.Invoke(primary);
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

    private void CloseDialog()
    {
        Control? focus = GetViewport().GuiGetFocusOwner();
        bool hideFocus = focus is null || !focus.HasFocus(ignoreHiddenFocus: true);
        _dialogAnimation?.Kill();
        _dialogAnimation = null;
        _fireworks.Stop();
        if (_coins != null)
        {
            RemoveChild(_coins);
            _coins.QueueFree();
            _coins = null;
            _balance.SetValue(_total);
            _wallet.Scale = Vector2.One;
            MoveChild(_wallet, 0);
        }
        _overlay.Hide();
        Layer = _gear.Disabled ? 6 : DialogLayer;
        _cancelAction = CancelAction.Dismiss;
        _watchInstead = null;
        _onDoubleReward = null;
        _onChoice = null;
        SaveVolume();
        if (!_gear.Disabled && _gear.IsVisibleInTree())
        {
            _gear.GrabFocus(hideFocus);
        }
    }

    private void DropDialog(PanelContainer dialog)
    {
        _dialogAnimation?.Kill();
        Layer = DialogLayer;
        _dialog.Visible = dialog == _dialog;
        _choiceDialog.Visible = dialog == _choiceDialog;
        _overlay.Show();

        // Start with the card's bottom edge at the top of the viewport.
        float distance = (_overlay.Size.Y + dialog.GetCombinedMinimumSize().Y) * 0.5f;
        _dialogCenter.Position = Vector2.Up * distance;
        _dialogAnimation = _dialogCenter.CreateTween();
        _dialogAnimation.TweenProperty(_dialogCenter, "position:y", 10f, 0.20)
            .SetTrans(Tween.TransitionType.Linear);
        _dialogAnimation.TweenProperty(_dialogCenter, "position:y", 0f, 0.10)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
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
