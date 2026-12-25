using DTidyRoom.Orders;
using DTidyRoom.Tray;
using Godot;
using TidyRoom.World;

namespace TidyRoom.App;

public partial class StudyRound
{
    private void LoadProgress()
    {
        if (StudyProgress.Load() is not { } progress)
        {
            _home.Hide();
            _trayPanel.Hide();
            _orderPanel.Hide();
            _settings.ShowRecovery(LoadProgress);
            return;
        }
        _settings.ShowSaveStatus(true);
        _progress = progress;
        _economy = new RoundEconomy(progress, new DemoRewardedAds(), SaveProgress);
        if (_progress.TutorialCompleted)
        {
            ShowHome(animate: false);
            if (_progress.Checkpoint is { } checkpoint)
            {
                OfferResume(checkpoint, allowRestart: false);
            }
        }
        else
        {
            StartTutorial();
        }
    }

    private void ShowHome() => ShowHome(animate: true);

    private void ShowHome(bool animate)
    {
        StopPicking();
        _tray.Clear();
        _feedback.ClearCollectionFeedback();
        _orderPanel.Hide();
        _trayPanel.Hide();
        _homePreview.Reset();
        _cameraControls.ResetView(animate ? StudyCameraControls.MaxZoom : HomeZoom);
        ShowRoom(StudyLevel.ForNumber(_progress.LevelIndex));
        _home.ShowLevel(_progress.LevelIndex);
        _settings.SetBalance(_progress.Coins, home: true);
        _settings.ShowOnHome();
        if (animate)
        {
            _homeZoom = CreateTween();
            _homeZoom.TweenMethod(Callable.From<float>(zoom => _cameraControls.SetViewSize(_playingCameraSize / zoom)),
                StudyCameraControls.MaxZoom, HomeZoom, 0.52)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            _homeZoom.Finished += () => _homeZoom = null;
        }
    }

    private void StartFromHome()
    {
        if (_progress == null || _settings.IsOpen)
        {
            return;
        }

        if (_progress.TutorialCompleted && _progress.Checkpoint is { } checkpoint)
        {
            OfferResume(checkpoint, allowRestart: true);
            return;
        }

        EnterFromHome(_progress.LevelIndex);
    }

    private void OfferResume(RoundCheckpoint checkpoint, bool allowRestart)
    {
        _settings.ShowResumePrompt(checkpoint.LevelIndex, () => EnterFromHome(checkpoint.LevelIndex, checkpoint),
            allowRestart ? () => RestartFromHome(checkpoint) : null);
    }

    private void RestartFromHome(RoundCheckpoint checkpoint)
    {
        if (TryResetProgress(checkpoint.LevelIndex, archive: false))
        {
            EnterFromHome(checkpoint.LevelIndex);
            return;
        }
        _settings.ShowWriteFailure(() => RestartFromHome(checkpoint), () => OfferResume(checkpoint, allowRestart: true), "取消");
    }

    private void EnterFromHome(int index, RoundCheckpoint? checkpoint = null)
    {
        ShowRoom(checkpoint is null ? StudyLevel.ForNumber(index) : StudyLevel.ForCheckpoint(checkpoint));
        _home.Hide();
        _settings.Hide();
        _homePreview.ReturnToCenter();
        // A quick tap on Play should not start two camera tweens at once.
        if (_homeZoom is { } returning)
        {
            returning.Finished += () => ZoomIntoLevel(index, checkpoint);
            return;
        }

        ZoomIntoLevel(index, checkpoint);
    }

    private void ZoomIntoLevel(int index, RoundCheckpoint? checkpoint)
    {
        var zoom = CreateTween();
        zoom.TweenMethod(Callable.From<float>(_cameraControls.SetViewSize), _cameraControls.ViewSize, _playingCameraSize, 0.36)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        zoom.TweenCallback(Callable.From(() => EnterSelectedLevel(index, checkpoint)));
    }

    private void EnterSelectedLevel(int index, RoundCheckpoint? checkpoint)
    {
        if (_progress.TutorialCompleted)
        {
            StartChallenge(index, checkpoint);
        }
        else
        {
            StartTutorial();
        }
    }

    private void StartChallenge(int index, RoundCheckpoint? checkpoint = null, bool resumeAfterPractice = false)
    {
        checkpoint = LessonLayout(index, checkpoint);
        StudyLevel level = checkpoint != null ? StudyLevel.ForCheckpoint(checkpoint)
            : index == 1 && _progress.Lesson != ToolLesson.Complete ? StudyLevel.LensPractice
            : StudyLevel.ForNumber(index);
        PrepareRound(index, level);
        if (checkpoint is not null)
        {
            _room.ShowItems(CurrentLevel.Orders, inactive: CurrentLevel.InactiveItems);
            _unlocks = checkpoint.Unlocks;
            _revivals.AddRange(checkpoint.Revivals);
            _expansions.AddRange(checkpoint.Expansions ?? []);
            _tray = new TrayInventory(_unlocks.Capacity);
            if (RestoreRound(checkpoint.Pickups))
            {
                if (!resumeAfterPractice) _audio.Play(StudySound.EnterLevel);
                RestoreHints(checkpoint);
                BeginPicking();
                return;
            }

            ShowHome(animate: false);
            _settings.ShowInvalidRound(ResetInvalidRound);
            return;
        }

        AnimateChallengeArrival();
    }

    private bool TryResetProgress(int number, bool archive)
    {
        var original = (_progress.Checkpoint, _progress.Tools, _progress.Lesson, _progress.ExpansionLearned);
        _progress.Checkpoint = null;
        _progress.ResetUnclearedLesson(number);
        if (archive ? ProgressStorage.ArchiveAndSave(_progress) : SaveProgress()) return true;
        (_progress.Checkpoint, _progress.Tools, _progress.Lesson, _progress.ExpansionLearned) = original;
        return false;
    }

    private void ResetInvalidRound()
    {
        if (TryResetProgress(_progress.LevelIndex, archive: true))
        {
            _settings.ShowSaveStatus(true);
            EnterFromHome(_progress.LevelIndex);
            return;
        }
        _settings.ShowWriteFailure(ResetInvalidRound, () => { });
    }

    private void AnimateChallengeArrival()
    {
        _audio.Play(StudySound.EnterLevel);
        _trayPanel.Hide();
        var arrival = CreateTween().SetParallel().SetSpeedScale(1.6f);
        _room.ShowItems(CurrentLevel.Orders, arrival, CurrentLevel.InactiveItems);
        DisplayOrders();
        _orderPanel.Preview(_orders.Preview, _itemImages, _progress.Coins, blocked: true);
        _orderPanel.Show();

        // Capture a visible target at press time. The normal physics queue only
        // drains after landing so support changes cannot race the arrival tween.
        _acceptArrivalTaps = (_levelIndex != 1 || (_progress.Lesson == ToolLesson.Complete && _progress.HiddenItemGuideCompleted))
            && (_levelIndex != 2 || _progress.ExpansionLearned);
        arrival.Chain().TweenCallback(Callable.From(BeginPicking));
    }

    private void StartTutorial()
    {
        _home.Hide();
        PrepareRound(0, StudyLevel.ForNumber(0));
        _audio.Play(StudySound.EnterLevel);
        _room.ShowItems(CurrentLevel.Orders, inactive: CurrentLevel.InactiveItems);
        BeginPicking();
    }

    private bool RestoreRound(string[] pickups)
    {
        // Replaying accepted picks reconstructs both order replacements and the exact tray slots.
        if (pickups.Length >= CurrentLevel.Orders.Sum(order => order.Quantity) ||
            _revivals.Any(i => i < 1 || i > pickups.Length) || _revivals.Distinct().Count() != _revivals.Count ||
            _expansions.Any(i => (i < 0 ? ~i : i) > pickups.Length))
        {
            return false;
        }

        for (int index = 0; index <= pickups.Length; index++)
        {
            // A full tray must be revived before an order can be bought at the same pick.
            if (_revivals.Contains(index))
            {
                if (_tray.Count - _tray.TemporaryCount < TrayInventory.RevivalSlots) return false;
                _tray.Revive();
            }
            if (_tray.IsFull && index < pickups.Length) return false;
            if (_expansions.Contains(~index)) _tray.FillTemporaryCapacity();
            if (_unlocks.OrderAt == index)
            {
                if (!_orders.TryExpand()) return false;
                DrainMatchingTrayItems(animate: false);
            }
            if (_expansions.Contains(index)) _tray.FillTemporaryCapacity();
            if (index == pickups.Length) break;
            string id = pickups[index];
            if (_room.FindItem(id) is not { IsConcealed: false } item || !TryCollect(item, animate: false) || _orders.IsComplete)
            {
                return false;
            }

            _roundPickups.Add(id);
        }

        return true;
    }

    private void PrepareRound(int index, StudyLevel level)
    {
        StopPicking();
        _homePreview.Reset();
        _cameraControls.ResetView();
        ShowRoom(level);
        _levelIndex = index;
        CurrentLevel = level;
        _tutorialStepIndex = 0;
        _roundPickups.Clear();
        _revivals.Clear();
        _expansions.Clear();
        _unlocks = default;
        _toolReward = default;
        _tray = new TrayInventory();
        _feedback.ClearCollectionFeedback();
        _orders = new OrderBook(CurrentLevel.Orders);
    }

    private void ShowRoom(StudyLevel level)
    {
        if (_room.PrepareLevel(level.ScenePath))
        {
            _homePreview.Reset();
            _homePreview = new HomeRoomPreview(_camera, _room.Interior);
        }
    }

    private Action FinishRound(bool cleared)
    {
        StopPicking();

        if (CurrentLevel.IsTutorial)
        {
            if (cleared)
            {
                _room.Prefetch(StudyLevel.ForNumber(1).ScenePath);
                _progress.TutorialCompleted = true;
                // The player has already uncovered and collected the fourth book.
                _progress.HiddenItemGuideCompleted = true;
                _progress.Coins += StudyProgress.TutorialReward;
                return SaveResult(() => ShowResult(true, "恭喜过关！", "返回主页", ShowHome));
            }

            return () => ShowResult(false, "游戏失败", "重新开始", StartTutorial);
        }

        int currentLevel = _levelIndex;
        int nextLevel = currentLevel == int.MaxValue ? currentLevel : currentLevel + 1;
        _progress.Checkpoint = null;
        if (cleared)
        {
            _room.Prefetch(StudyLevel.ForNumber(nextLevel).ScenePath);
            _toolReward = Stock.Reward(currentLevel == 1 && _progress.HighestClearedLevel == 0);
            _progress.Tools += _toolReward;
            _progress.Coins += StudyProgress.LevelReward;
            _progress.HighestClearedLevel = Math.Max(_progress.HighestClearedLevel, currentLevel);
            _progress.LevelIndex = Math.Max(_progress.LevelIndex, nextLevel);
        }
        else
        {
            _progress.ResetUnclearedLesson(currentLevel);
        }

        StudyLevel playedLevel = CurrentLevel;
        return SaveResult(cleared
            ? () => ShowResult(true, "恭喜过关！", "下一关", () => StartChallenge(nextLevel), ShowHome)
            : () => ShowResult(false, "游戏失败", "重新开始", () => RestartChallenge(currentLevel, playedLevel), ShowHome));
    }

    private Action? _awaitSettlement;

    // Overlap disk I/O with the last delivery. The result is actionable only
    // after both finish, including when a pause already flushed the writer.
    private Action SaveResult(Action present)
    {
        var write = _progress.QueueSettlement();
        return WhenDelivered;

        void WhenDelivered()
        {
            if (!write.IsCompleted)
            {
                _awaitSettlement = WhenDelivered;
                return;
            }
            _awaitSettlement = null;
            if (write.GetAwaiter().GetResult().Saved) present();
            else Prompt();
        }

        void Prompt() => _settings.ShowSettlementFailure(() =>
        {
            if (!SaveProgress()) { Prompt(); return; }
            _settings.Hide();
            present();
        }, LoadProgress);
    }

    private void RestartChallenge(int number, StudyLevel level)
    {
        if (number == 1 && _progress.Lesson != ToolLesson.Complete) level = StudyLevel.LensPractice;
        PrepareRound(number, level);
        AnimateChallengeArrival();
    }

    private void ShowResult(bool cleared, string title, string button, Action action, Action? returnHome = null)
    {
        _audio.Play(cleared ? StudySound.RoundCleared : StudySound.RoundEnded);
        if (!cleared)
        {
            _settings.ShowRoundResult(false, title, button, action, returnHome);
            return;
        }

        // All deliveries have landed. Let the player see the whole room even after a close-up.
        _orderPanel.Hide();
        _trayPanel.Hide();
        var reveal = CreateTween();
        _cameraControls.FrameCleanRoom(reveal);
        reveal.TweenInterval(0.85);
        reveal.TweenCallback(Callable.From(() => _room.WhenLoaded(() =>
        {
            _settings.SetBalance(_progress.Coins);
            _settings.ShowRoundResult(true, title, button, action, returnHome,
                CurrentLevel.IsTutorial ? StudyProgress.TutorialReward : StudyProgress.LevelReward,
                CurrentLevel.IsTutorial ? null : ClaimDoubleReward, _toolReward);
        })));
    }

    private bool ClaimDoubleReward()
    {
        if (CurrentLevel.IsTutorial) return false;
        if (_economy.DoubleReward(_toolReward)) return true;
        _audio.Play(StudySound.Blocked);
        return false;
    }
}
