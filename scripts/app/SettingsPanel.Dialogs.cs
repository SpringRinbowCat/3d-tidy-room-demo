using DTidyRoom.Art;
using Godot;
using static TidyRoom.App.DialogStyle;

namespace TidyRoom.App;

public partial class SettingsPanel
{
    private PanelContainer _choiceDialog = null!;
    private Label _choiceTitle = null!;
    private Label _choiceMessage = null!;
    private Button _primaryChoice = null!;
    private Button _secondaryChoice = null!;

    private Action<bool>? _onChoice;

    private enum CancelAction { Dismiss, Secondary, Block }
    private CancelAction _cancelAction;

    private Tween? _dialogAnimation;
    private TextureRect? _tutorialHand;

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!IsOpen && _gear.IsVisibleInTree() && !_gear.Disabled &&
            @event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape })
        {
            GetViewport().SetInputAsHandled();
            OpenSettings();
        }
        else if (IsOpen && @event.IsActionPressed("ui_cancel"))
        {
            GetViewport().SetInputAsHandled();
            if (_cancelAction == CancelAction.Secondary) Choose(false);
            else if (_cancelAction == CancelAction.Dismiss) CloseDialog();
        }
    }

    internal void ShowTutorialMessage(bool opening, Action proceed)
    {
        SetTutorialBlocked(true);
        ShowChoice(opening ? "一起整理房间吧！" : "轮到你来整理了！",
            opening ? "看看上方的订单，点击房间里对应的物件。暂时用不上的物件会放进下方的暂存格。"
                    : "课本订单已完成，已解锁档案盒订单！暂存的物件会自动入箱。收齐所有订单就能过关，记得给暂存区留出空位。",
            opening ? "开始整理" : "继续整理", null, _ => proceed(), true, CancelAction.Block);
        _tutorialHand ??= AddTutorialHand(_primaryChoice, "DialogHand");
        Vector2 size = _tutorialHand.Size;
        _tutorialHand.SetAnchorsPreset(Control.LayoutPreset.CenterRight);
        _tutorialHand.OffsetLeft = 9 - _tutorialHand.PivotOffset.X;
        _tutorialHand.OffsetRight = _tutorialHand.OffsetLeft + size.X;
        _tutorialHand.OffsetTop = -_tutorialHand.PivotOffset.Y;
        _tutorialHand.OffsetBottom = _tutorialHand.OffsetTop + size.Y;
        _tutorialHand.RotationDegrees = -90;
        _tutorialHand.Show();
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

    internal void ShowSettlementFailure(Action retry, Action reload)
    {
        _gear.Hide();
        Show();
        ShowChoice("结算未保存", "请检查存储空间和写入权限后重试。读档会放弃本次未保存的进度。",
            "重试保存", "读取旧存档", save =>
            {
                if (save) retry();
                else ShowChoice("放弃本次进度？", "将恢复到上一次保存的位置。", "确认读档", "取消",
                    confirm => { if (confirm) reload(); else ShowSettlementFailure(retry, reload); },
                    true, CancelAction.Secondary);
            }, true, CancelAction.Block);
    }

    public void ShowResumePrompt(int levelNumber, Action onResume, Action? onRestart)
    {
        string message = onRestart == null ? "要继续上次的进度吗？" : "重新开始将清空本局进度。";
        ShowChoice("继续游戏", $"第 {levelNumber} 关尚未完成。{message}",
            "继续游戏", onRestart == null ? "暂不继续" : "重新开始", resume =>
            {
                if (resume) onResume();
                else onRestart?.Invoke();
            }, hideFocus: true);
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

    private void CloseDialog()
    {
        Control? focus = GetViewport().GuiGetFocusOwner();
        bool hideFocus = focus is null || !focus.HasFocus(ignoreHiddenFocus: true);
        _dialogAnimation?.Kill();
        _dialogAnimation = null;
        _fireworks.Stop();
        _tutorialHand?.Hide();
        if (_coins != null)
        {
            // Closing early credits the remaining coins immediately.
            if (_pendingCoinSounds > 0) SoundRequested?.Invoke(StudySound.Coins);
            _pendingCoinSounds = 0;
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
        _dialogAnimation.TweenCallback(Callable.From(() => SoundRequested?.Invoke(StudySound.Dialog)));
        _dialogAnimation.TweenProperty(_dialogCenter, "position:y", 0f, 0.10)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
    }
}
