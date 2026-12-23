using DTidyRoom.Art;
using Godot;

namespace TidyRoom.App;

public partial class SettingsPanel : CanvasLayer
{
    private const string SavePath = "user://settings.cfg";
    private const string AudioSection = "audio";
    private const string VolumeKey = "master_volume";
    private const int MasterBus = 0;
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

    private PanelContainer _wallet = null!;
    private CoinLabel _balance = null!;
    private PanelContainer _rewardPill = null!;
    private CoinLabel _reward = null!;
    private Button _dismiss = null!;
    private HBoxContainer _payment = null!;
    private Control? _coins;
    private long _total;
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
    private Button _doubleReward = null!;
    private HBoxContainer _doubleOffer = null!;
    private Action? _onDoubleReward;
    private Button _close = null!;
    private string _exitMessage = string.Empty;
    private Action<bool>? _onChoice;
    private HSlider _volume = null!;
    private Label _volumePercent = null!;
    private CheckButton _fullScreen = null!;
    private Button _exitLevel = null!;
    private bool _volumeChanged;
    private bool _roundResult;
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

    public override void _ExitTree() => SaveVolume();

    internal void SetTutorialBlocked(bool blocked)
    {
        // The tutorial mask is on layer 7. Its transparent holes only guide room taps.
        Layer = blocked ? 6 : DialogLayer;
        _gear.Disabled = blocked;
        _gear.FocusMode = blocked ? Control.FocusModeEnum.None : Control.FocusModeEnum.All;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (IsOpen && @event.IsActionPressed("ui_cancel"))
        {
            GetViewport().SetInputAsHandled();
            if (!_roundResult)
            {
                CloseDialog();
            }
        }
    }

    private void BuildWallet()
    {
        _wallet = new PanelContainer { Name = "Wallet", MouseFilter = Control.MouseFilterEnum.Ignore };
        var paper = RoundedStyle(new Color("fffdf7"), new Color("e6daca"), 27);
        paper.ShadowSize = 5;
        paper.ShadowOffset = Vector2.Down * 4;
        paper.ShadowColor = new Color("654d2830");
        paper.ContentMarginLeft = 5;
        _wallet.AddThemeStyleboxOverride("panel", paper);
        _balance = CoinLabel.Create(23, 46, "385440");
        _wallet.AddChild(_balance);
        AddChild(_wallet);
        _wallet.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        _wallet.GrowHorizontal = Control.GrowDirection.Begin;
    }

    internal void SetBalance(long coins, bool home = false)
    {
        _total = coins;
        _balance.SetValue(coins);
        _wallet.OffsetRight = home ? -138 : -43;
        _wallet.OffsetLeft = _wallet.OffsetRight - 161;
        _wallet.OffsetTop = home ? 66 : 36;
        _wallet.OffsetBottom = _wallet.OffsetTop + 52;
        _wallet.Show();
    }

    internal void ConfirmUnlock(Unlock kind, bool insufficient, Action confirm)
    {
        bool ad = insufficient || kind == Unlock.AdTray;
        string title = insufficient ? "金币不足" : kind == Unlock.Order ? "解锁新的订单栏" : "解锁新的暂存格";
        ShowChoice(title, "", "", insufficient ? null : "取消", yes =>
        {
            if (yes) confirm();
        }, hideFocus: true);
        _dismiss.Visible = insufficient;
        _primaryChoice.AccessibilityName = ad ? "观看广告解锁" : $"花费 {RoundUnlocks.Price(kind)} 金币确认解锁";
        _primaryChoice.SizeFlagsStretchRatio = 2;
        ShowPayment(ad, ad ? "观看广告解锁" : "确认解锁", RoundUnlocks.Price(kind));
    }

    internal void ShowRevive(Action<bool> choose)
    {
        _gear.Hide();
        Show();
        _roundResult = true;
        ShowChoice("暂存区已满", "", "", "算了吧", choose, hideFocus: true);
        _primaryChoice.AccessibilityName = "观看广告复活";
        _primaryChoice.SizeFlagsStretchRatio = 2;
        ShowPayment(true, "观看广告复活", 0);
    }

    private static TextureRect VideoIcon() => new()
    {
        CustomMinimumSize = new Vector2(30, 30),
        Texture = GD.Load<Texture2D>("res://assets/art/ui/video.svg"),
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        MouseFilter = Control.MouseFilterEnum.Ignore
    };

    private void ShowPayment(bool ad, string text, int price)
    {
        _payment.Show();
        if (ad)
        {
            _payment.AddChild(VideoIcon());
        }
        else
        {
            var cost = CoinLabel.Create(20, 34, "fff3be");
            cost.SetValue(price);
            _payment.AddChild(cost);
        }
        var caption = CreateLabel(text, 20, new Color("fffdf3"));
        caption.MouseFilter = Control.MouseFilterEnum.Ignore;
        _payment.AddChild(caption);
    }

    public void ShowOnHome()
    {
        _gear.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        _gear.OffsetLeft = -64.0f - ButtonSize;
        _gear.OffsetRight = -64.0f;
        _gear.OffsetTop = 64.0f;
        _gear.OffsetBottom = 64.0f + ButtonSize;
        _fullScreen.Show();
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
        _fullScreen.Hide();
        _exitLevel.Show();
        _exitMessage = tutorial
            ? "退出后，下次进入时将重新开始教学。"
            : "返回主页后，可以继续这个关卡。";
        ShowGear();
    }

    public void ShowRoundResult(bool cleared, string title, string primary, Action onPrimary,
        Action? returnHome = null, int reward = 0, Func<bool>? claimDouble = null)
    {
        _gear.Hide();
        Show();
        _roundResult = true;
        ShowChoice(title, string.Empty, primary, returnHome is null ? null : "返回主页", advance =>
        {
            if (advance)
            {
                onPrimary();
            }
            else
            {
                returnHome?.Invoke();
            }
        }, hideFocus: true);
        if (cleared)
        {
            _fireworks.Play();
            if (reward > 0)
            {
                _reward.SetValue(reward);
                _rewardPill.Show();
                long displayed = _total - reward;
                _balance.SetValue(displayed);
                void Credit(int amount) => _balance.SetValue(displayed += amount);
                MoveChild(_wallet, -1);
                _coins = new Control { Name = "RewardFlights", MouseFilter = Control.MouseFilterEnum.Ignore };
                AddChild(_coins);
                CoinEffects.FlyReward(_coins, _reward, _balance, reward, Credit);
                if (claimDouble != null)
                {
                    ShowDoubleOffer(() =>
                    {
                        if (!claimDouble()) return false;
                        _total += reward;
                        _reward.SetValue(2 * reward);
                        CoinEffects.FlyReward(_coins, _reward, _balance, reward, Credit, delay: .08);
                        return true;
                    });
                }
            }
        }
    }

    private void ShowDoubleOffer(Func<bool> claim)
    {
        _doubleReward.Text = "";
        _doubleReward.AccessibilityName = "观看广告双倍领取金币";
        _doubleReward.Disabled = false;
        _doubleOffer.Show();
        _doubleReward.Show();
        SetFocusLoop(_primaryChoice, _doubleReward, _secondaryChoice);
        _onDoubleReward = () =>
        {
            if (_doubleReward.Disabled) return;
            _doubleReward.Disabled = true;
            if (!claim())
            {
                _doubleReward.Disabled = false;
                return;
            }
            _onDoubleReward = null;
            _doubleOffer.Hide();
            _doubleReward.Text = _doubleReward.AccessibilityName = "已双倍领取";
            SetFocusLoop(_primaryChoice, _secondaryChoice);
            _primaryChoice.GrabFocus(hideFocus: true);
        };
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
        _roundResult = true;
        ShowChoice("无法读取存档", "请检查本机存储后重试。原存档将保留。", "重试", "新建存档", again =>
        {
            if (again) retry();
            else ShowChoice("新建存档", "将原文件另存备份，并从教学关重新开始。", "确认新建", "取消", reset =>
            {
                if (reset) ProgressStorage.Reset();
                retry();
            }, true);
        }, true);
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
        Label volumeTitle = CreateLabel("游戏音量", 18, Ink);
        volumeTitle.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        volumeHeader.AddChild(volumeTitle);
        _volumePercent = CreateLabel(string.Empty, 16, MutedInk);
        volumeHeader.AddChild(_volumePercent);

        _volume = new HSlider
        {
            Name = "GameVolume",
            AccessibilityName = "游戏音量",
            CustomMinimumSize = new Vector2(0.0f, 28.0f),
            MaxValue = 100.0,
            Step = 1.0,
            Value = LoadVolume()
        };
        Texture2D thumb = ArtTexture.Load("res://assets/art/ui/settings-slider-thumb.svg", 22);
        _volume.AddThemeIconOverride("grabber", thumb);
        _volume.AddThemeIconOverride("grabber_highlight", thumb);
        _volume.AddThemeStyleboxOverride("slider", SliderTrack(new Color("ced8c7")));
        _volume.AddThemeStyleboxOverride("grabber_area", SliderTrack(new Color("65836a")));
        _volume.AddThemeStyleboxOverride("grabber_area_highlight", SliderTrack(new Color("4c7055")));
        _volume.AddThemeStyleboxOverride("focus", FocusStyle());
        volumeContent.AddChild(_volume);
        ApplyVolume(_volume.Value);
        _volume.ValueChanged += value =>
        {
            ApplyVolume(value);
            _volumeChanged = true;
        };

        _fullScreen = new CheckButton { Text = "全屏", CustomMinimumSize = new Vector2(0.0f, 46.0f) };
        ApplyButtonStyle(_fullScreen, new Color("f5eddd"), new Color("e3d5bb"), Ink);
        Texture2D toggleOff = ArtTexture.Load("res://assets/art/ui/settings-toggle-off.svg", 42);
        Texture2D toggleOn = ArtTexture.Load("res://assets/art/ui/settings-toggle-on.svg", 42);
        _fullScreen.AddThemeIconOverride("unchecked", toggleOff);
        _fullScreen.AddThemeIconOverride("checked", toggleOn);
        _fullScreen.Toggled += enabled => GetWindow().Mode = enabled ? Window.ModeEnum.Fullscreen : Window.ModeEnum.Windowed;
        content.AddChild(_fullScreen);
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

    private void BuildChoiceContent()
    {
        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 16);
        _choiceDialog.AddChild(content);
        _choiceTitle = CreateLabel(string.Empty, 27, Ink);
        _choiceTitle.HorizontalAlignment = HorizontalAlignment.Center;
        content.AddChild(_choiceTitle);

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
        _rewardPill.AddChild(_reward);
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
        _doubleOffer = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        _doubleOffer.AddThemeConstantOverride("separation", 10);
        _doubleReward.AddChild(_doubleOffer);
        _doubleOffer.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _doubleOffer.AddChild(VideoIcon());
        _doubleOffer.AddChild(CreateLabel("观看广告双倍领取金币", 21, new Color("704415")));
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
        var corner = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _choiceDialog.AddChild(corner);
        _dismiss = MakeButton("×", "DismissOffer", new Color("f6ebd6"), new Color("e4d4b8"), new Color("72593d"));
        _dismiss.Pressed += () => Choose(false);
        _dismiss.CustomMinimumSize = new Vector2(38, 38);
        _dismiss.AddThemeFontSizeOverride("font_size", 25);
        corner.AddChild(_dismiss);
        _dismiss.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        _dismiss.Position += new Vector2(16, -14);
    }

    private void ShowChoice(string title, string message, string primary, string? secondary, Action<bool> onChoice, bool hideFocus)
    {
        _rewardPill.Hide();
        _doubleReward.Hide();
        _dismiss.Hide();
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

        _fullScreen.SetPressedNoSignal(GetWindow().Mode == Window.ModeEnum.Fullscreen);
        DropDialog(_dialog);
        SetFocusLoop(_close, _volume, _fullScreen.Visible ? _fullScreen : _exitLevel);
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
        _roundResult = false;
        _onDoubleReward = null;
        _onChoice = null;
        SaveVolume();
        if (_gear.IsVisibleInTree())
        {
            _gear.GrabFocus(hideFocus);
        }
    }

    private void DropDialog(PanelContainer dialog)
    {
        _dialogAnimation?.Kill();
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

    private static PanelContainer CreateCard()
    {
        var paper = RoundedStyle(new Color("fff9ec"), new Color("e3d3b5"), 24);
        paper.SetBorderWidthAll(2);
        paper.ContentMarginLeft = paper.ContentMarginRight = 24.0f;
        paper.ContentMarginTop = paper.ContentMarginBottom = 22.0f;
        paper.ShadowColor = new Color("221c1266");
        paper.ShadowOffset = new Vector2(0.0f, 8.0f);
        paper.ShadowSize = 16;
        var card = new PanelContainer { CustomMinimumSize = new Vector2(435.0f, 0.0f) };
        card.AddThemeStyleboxOverride("panel", paper);
        return card;
    }

    private static Label CreateLabel(string text, int size, Color color)
    {
        var label = new Label { Text = text };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }

    private static Button MakeButton(string text, string name, Color background, Color border, Color foreground)
    {
        var button = new Button { Name = name, Text = text, CustomMinimumSize = new Vector2(0.0f, 46.0f) };
        ApplyButtonStyle(button, background, border, foreground);
        return button;
    }

    private static void ApplyButtonStyle(Button button, Color background, Color border, Color foreground)
    {
        button.AddThemeFontSizeOverride("font_size", 17);
        button.AddThemeColorOverride("font_color", foreground);
        button.AddThemeColorOverride("font_focus_color", foreground);
        button.AddThemeColorOverride("font_hover_color", foreground);
        button.AddThemeColorOverride("font_pressed_color", foreground);
        button.AddThemeColorOverride("font_hover_pressed_color", foreground);
        button.AddThemeStyleboxOverride("normal", RoundedStyle(background, border, 13));
        button.AddThemeStyleboxOverride("hover", RoundedStyle(background.Lightened(0.09f), border, 13));
        button.AddThemeStyleboxOverride("pressed", RoundedStyle(background.Darkened(0.045f), border, 13));
        button.AddThemeStyleboxOverride("hover_pressed", RoundedStyle(background.Darkened(0.045f), border, 13));
        button.AddThemeStyleboxOverride("focus", FocusStyle());
    }

    private static StyleBoxFlat RoundedStyle(Color background, Color border, int radius)
    {
        var style = new StyleBoxFlat { BgColor = background, BorderColor = border };
        style.SetBorderWidthAll(1);
        style.SetCornerRadiusAll(radius);
        style.ContentMarginLeft = style.ContentMarginRight = 12.0f;
        return style;
    }

    private static StyleBoxFlat SliderTrack(Color color)
    {
        var track = new StyleBoxFlat { BgColor = color };
        track.SetCornerRadiusAll(4);
        track.ContentMarginTop = track.ContentMarginBottom = 3.5f;
        return track;
    }

    private static StyleBoxFlat FocusStyle()
    {
        var outline = new StyleBoxFlat { BorderColor = new Color("789179"), DrawCenter = false };
        outline.SetBorderWidthAll(2);
        outline.SetCornerRadiusAll(12);
        outline.SetExpandMarginAll(3.0f);
        return outline;
    }

    private static void SetFocusLoop(params Control[] controls)
    {
        for (int index = 0; index < controls.Length; index++)
        {
            Control control = controls[index];
            NodePath previous = control.GetPathTo(controls[(index + controls.Length - 1) % controls.Length]);
            NodePath next = control.GetPathTo(controls[(index + 1) % controls.Length]);
            control.FocusPrevious = control.FocusNeighborTop = control.FocusNeighborLeft = previous;
            control.FocusNext = control.FocusNeighborBottom = control.FocusNeighborRight = next;
        }
    }

    private void ApplyVolume(double percent)
    {
        _volumePercent.Text = $"{percent:0}%";
        AudioServer.SetBusMute(MasterBus, percent == 0.0);
        AudioServer.SetBusVolumeLinear(MasterBus, Math.Max(0.0001f, (float)(percent / 100.0)));
    }

    private static double LoadVolume()
    {
        using var config = new ConfigFile();
        if (config.Load(SavePath) != Error.Ok)
        {
            return 100.0;
        }

        double savedVolume = config.GetValue(AudioSection, VolumeKey, 100.0).AsDouble();
        return double.IsFinite(savedVolume) ? Math.Clamp(savedVolume, 0.0, 100.0) : 100.0;
    }

    private void SaveVolume()
    {
        if (!_volumeChanged)
        {
            return;
        }

        using var config = new ConfigFile();
        config.SetValue(AudioSection, VolumeKey, _volume.Value);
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

    private static StyleBoxFlat CreateGearStyle(Color background)
    {
        var border = new Color("bbcab8");
        var style = new StyleBoxFlat
        {
            BgColor = background,
            BorderColor = border,
            ShadowColor = border,
            ShadowOffset = new Vector2(0.0f, 2.0f),
            ShadowSize = 2
        };
        style.SetBorderWidthAll(1);
        style.SetCornerRadiusAll(13);
        return style;
    }
}
