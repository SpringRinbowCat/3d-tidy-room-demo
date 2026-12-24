using DTidyRoom.Art;
using Godot;
using static TidyRoom.App.DialogStyle;

namespace TidyRoom.App;

public partial class SettingsPanel
{
    private PanelContainer _wallet = null!;
    private CoinLabel _balance = null!;
    private int _pendingCoinSounds;
    private PanelContainer _rewardPill = null!;
    private CoinLabel _reward = null!;
    private HBoxContainer _payment = null!;
    private Control? _coins;
    private long _total;
    private Button _adAlternative = null!;
    private Label _duration = null!;
    private TextureRect _nextItem = null!;
    private Action? _watchInstead;

    private void BuildUnlockHint(VBoxContainer content)
    {
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 12);
        content.AddChild(row);
        _nextItem = new TextureRect
        {
            CustomMinimumSize = new Vector2(52, 52),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered
        };
        row.AddChild(_nextItem);
        _duration = CreateLabel("", 20, new Color("925313"));
        row.AddChild(_duration);
        row.Hide();
    }

    private Button _doubleReward = null!;
    private HBoxContainer _doubleOffer = null!;
    private Action? _onDoubleReward;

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

    internal void ConfirmUnlock(Unlock kind, bool ad, Texture2D? preview, Action<bool> confirm)
    {
        string title = kind == Unlock.Order ? "解锁新的订单栏" : "解锁新的暂存格";
        ShowChoice(title, "", "", "取消", yes =>
        {
            if (yes) confirm(ad);
        }, hideFocus: true);
        _duration.Text = "仅本局有效";
        _nextItem.Visible = preview != null;
        _nextItem.Texture = preview;
        _duration.GetParent<Control>().Show();
        if (!ad)
        {
            _adAlternative.Show();
            _watchInstead = () =>
            {
                CloseDialog();
                confirm(true);
            };
            SetFocusLoop(_primaryChoice, _adAlternative, _secondaryChoice);
        }
        _primaryChoice.AccessibilityName = ad ? "观看广告解锁" : $"花费 {RoundUnlocks.Price(kind)} 金币确认解锁";
        _primaryChoice.SizeFlagsStretchRatio = 2;
        ShowPayment(ad, ad ? "观看广告解锁" : "确认解锁", RoundUnlocks.Price(kind));
    }

    internal void ShowRevive(Action<bool> choose)
    {
        _gear.Hide();
        Show();
        ShowChoice("暂存区已满", "", "", "算了吧", choose, hideFocus: true, cancel: CancelAction.Block);
        _duration.Text = "临时暂存格 +3   ·   本局仅一次";
        _nextItem.Hide();
        _duration.GetParent<Control>().Show();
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

    private HBoxContainer _rewards = null!;
    private const int CountHeight = 26;

    private List<(Control Strip, int Amount)> ShowTools(Stock stock)
    {
        List<(Control, int)> counters = [];
        foreach (var node in _rewards.GetChildren().Where(n => n != _reward))
        {
            _rewards.RemoveChild(node);
            node.QueueFree();
        }
        foreach (var kind in Stock.Kinds.Where(kind => stock[kind] > 0))
        {
            var column = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            column.AddThemeConstantOverride("separation", 0);
            _rewards.AddChild(column);
            column.AddChild(new TextureRect
            {
                Texture = Stock.Icon(kind), CustomMinimumSize = new Vector2(51, 40),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered
            });
            var window = new Control { ClipContents = true, CustomMinimumSize = new Vector2(51, CountHeight) };
            column.AddChild(window);
            var strip = new Control { Name = $"{kind}RewardCount", Size = window.CustomMinimumSize };
            window.AddChild(strip);
            AddCount(strip, stock[kind], 0);
            counters.Add((strip, stock[kind]));
        }
        return counters;
    }

    private static void AddCount(Control strip, int amount, int row)
    {
        var count = CreateLabel($"×{amount}", 17, Ink);
        count.HorizontalAlignment = HorizontalAlignment.Center;
        count.VerticalAlignment = VerticalAlignment.Center;
        count.Size = new Vector2(51, CountHeight);
        count.Position = Vector2.Down * (row * CountHeight);
        strip.AddChild(count);
    }

    private void AnimateDoubleReward(Control flights, int reward, List<(Control Strip, int Amount)> counters)
    {
        // Keep the count-up on the same lifetime as the coin flights when leaving early.
        const double duration = 0.85;
        int shown = reward;
        flights.CreateTween().TweenMethod(Callable.From<float>(value =>
        {
            int next = Mathf.FloorToInt(value);
            if (next == shown) return;
            shown = next;
            _reward.SetValue(next);
        }), (float)reward, 2f * reward, duration);

        foreach (var (strip, amount) in counters)
        {
            var roll = flights.CreateTween().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
            double step = duration / amount;
            double motion = Math.Min(.32, step * .75);
            for (int i = 1; i <= amount; i++)
            {
                AddCount(strip, amount + i, i);
                roll.TweenInterval((step - motion) / 2);
                roll.TweenProperty(strip, "position:y", -i * CountHeight, motion);
                roll.TweenInterval((step - motion) / 2);
            }
        }
    }

    internal void ShowRoundResult(bool cleared, string title, string primary, Action onPrimary,
        Action? returnHome = null, int reward = 0, Func<bool>? claimDouble = null, Stock tools = default)
    {
        _gear.Hide();
        Show();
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
        }, hideFocus: true, cancel: CancelAction.Block);
        if (cleared)
        {
            _fireworks.Play();
            if (reward > 0)
            {
                var counters = ShowTools(tools);
                _reward.SetValue(reward);
                _rewardPill.Show();
                long displayed = _total - reward;
                _balance.SetValue(displayed);
                void Credit(int amount, bool first)
                {
                    _balance.SetValue(displayed += amount);
                    if (first) _pendingCoinSounds--;
                    SoundRequested?.Invoke(StudySound.Coins);
                }
                MoveChild(_wallet, -1);
                _coins = new Control { Name = "RewardFlights", MouseFilter = Control.MouseFilterEnum.Ignore };
                AddChild(_coins);
                _pendingCoinSounds = 1;
                CoinEffects.FlyReward(_coins, _reward, _balance, reward, Credit);
                if (claimDouble != null)
                {
                    ShowDoubleOffer(() =>
                    {
                        if (!claimDouble()) return false;
                        _total += reward;
                        AnimateDoubleReward(_coins, reward, counters);
                        _pendingCoinSounds++;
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
        _doubleReward.AccessibilityName = "观看广告双倍领取金币和道具";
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
}
