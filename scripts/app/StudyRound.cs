using DTidyRoom.Items;
using DTidyRoom.Orders;
using DTidyRoom.Presentation;
using DTidyRoom.Tray;
using Godot;
using OrderDelivery = TidyRoom.App.CollectionFeedback.OrderDelivery;
using TidyRoom.World;

namespace TidyRoom.App;

/// <summary>
/// Runs the home transition, tutorial restoration, and study room rounds.
/// </summary>
public partial class StudyRound : Node
{
    private const float SpotlightPadding = 10.0f;
    private const float HomeZoom = 0.85f;

    private TrayInventory _tray = new();
    private RoundUnlocks _unlocks;
    private Stock _toolReward;
    private RoundEconomy _economy = null!;
    private readonly Queue<string> _pendingPicks = new();
    private string? _pressedId;
    private readonly List<string> _roundPickups = [];
    // A complemented index records expansion before an order unlock at the same pick.
    private readonly List<int> _expansions = [];
    private readonly List<int> _revivals = [];
    private readonly List<OrderDelivery> _deliveries = [];
    private CollectionFeedback _feedback = null!;

    private Camera3D _camera = null!;
    private StudyCameraControls _cameraControls = null!;
    private HomeRoomPreview _homePreview = null!;
    private RoomStage _room = null!;
    private TrayPanel _trayPanel = null!;
    private OrderPanel _orderPanel = null!;
    private HomePanel _home = null!;
    private SettingsPanel _settings = null!;
    private ItemImageCatalog _itemImages = null!;
    private StudyAudio _audio = null!;
    private StudyProgress _progress = null!;
    private OrderBook _orders = null!;
    private float _playingCameraSize;
    private Tween? _homeZoom;
    private int _levelIndex;
    private int _tutorialStepIndex;
    private IReadOnlyList<StudyLevel.TutorialStep> _activeGuide = [];
    private RoomItem? _guidedItem;
    private Marker3D? _tutorialFocus;
    private bool _waitingForTutorialDelivery;
    private double _unlockHintSeconds;
    private bool _playing;


    private StudyLevel CurrentLevel { get; set; } = null!;

    public void Start(Camera3D camera, RoomStage room, TrayPanel trayPanel, OrderPanel orderPanel, HomePanel home,
        SettingsPanel settings, ItemImageCatalog itemImages, StudyAudio audio)
    {
        _camera = camera;
        _cameraControls = new StudyCameraControls(camera);
        GetViewport().SizeChanged += _cameraControls.ResizeViewport;
        _cameraControls.ResizeViewport();
        _homePreview = new HomeRoomPreview(camera, room.Interior);
        _room = room;
        _trayPanel = trayPanel;
        _orderPanel = orderPanel;
        _home = home;
        _settings = settings;
        _itemImages = itemImages;
        _audio = audio;
        _feedback = new CollectionFeedback(orderPanel, trayPanel, itemImages, audio, () => _tray, RefreshOffers);
        _playingCameraSize = _cameraControls.ViewSize;

        AddChild(_outline);
        AddChild(_bar);
        _bar.Requested += RequestTool;
        _orderPanel.UnlockRequested += RequestOrder;
        _trayPanel.UnlockRequested += RequestUnlock;
        _home.PlayRequested += StartFromHome;
        _settings.ExitLevelRequested += ShowHome;
        LoadProgress();
    }

    private bool SaveProgress()
    {
        bool saved = _progress.Save();
        _settings.ShowSaveStatus(saved);
        return saved;
    }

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
        _progress = progress;
        _economy = new RoundEconomy(progress, new DemoRewardedAds(), SaveProgress);
        if (_progress.TutorialCompleted)
        {
            ShowHome(animate: false);
            if (_progress.Checkpoint is { } checkpoint)
            {
                OfferResume(checkpoint);
            }
        }
        else
        {
            StartTutorial();
        }
    }

    public override void _ExitTree()
    {
        ProgressStorage.FlushBackup();
        if (_home is not null)
        {
            GetViewport().SizeChanged -= _cameraControls.ResizeViewport;
            _orderPanel.UnlockRequested -= RequestOrder;
            _trayPanel.UnlockRequested -= RequestUnlock;
            _home.PlayRequested -= StartFromHome;
            _settings.ExitLevelRequested -= ShowHome;
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (CanOrbitHome(@event) && _homePreview.Continue(@event))
        {
            GetViewport().SetInputAsHandled();
            return;
        }

        if (CanControl(@event) && _cameraControls.Continue(@event, out bool tapped))
        {
            if (tapped)
            {
                if (_pressedId != null) _pendingPicks.Enqueue(_pressedId);
                else _guidedItem?.Highlight();
            }

            GetViewport().SetInputAsHandled();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (CanOrbitHome(@event) && _homePreview.Begin(@event))
        {
            GetViewport().SetInputAsHandled();
        }
        else if (@event is InputEventScreenTouch { Pressed: true } touchStart && _bar.Blocks(touchStart.Position) ||
                 @event is InputEventMouseButton { Pressed: true } mouseStart && _bar.Blocks(mouseStart.Position))
        {
            GetViewport().SetInputAsHandled();
        }
        else if (CanControl(@event) && _cameraControls.Begin(@event))
        {
            // Resolve at press time. A slight finger slip or a later collapse must not
            // redirect the tap to another item while the last tray slot is busy.
            _pressedId = @event switch
            {
                InputEventScreenTouch touch => _room.PickItem(_camera, touch.Position, true)?.ItemId,
                InputEventMouseButton { ButtonIndex: MouseButton.Left } mouse =>
                    _room.PickItem(_camera, mouse.Position, false)?.ItemId,
                _ => null
            };
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut || what == NotificationApplicationPaused)
        {
            ProgressStorage.FlushBackup();
            _pressedId = null;
            _homePreview?.EndDrag();
            _cameraControls?.CancelGesture();
            _pendingPicks.Clear();
        }
    }

    private bool CanControl(InputEvent input) =>
        _playing && !_waitingForTutorialDelivery && !BoosterBusy && (!InLesson || _guidedItem != null)
        && !_settings.IsOpen && input.Device != InputEvent.DeviceIdEmulation;

    private bool HomePreviewActive => _home is { Visible: true } && _homeZoom is null && !_settings.IsOpen;

    private bool CanOrbitHome(InputEvent input) =>
        HomePreviewActive && input.Device != InputEvent.DeviceIdEmulation;

    public override void _PhysicsProcess(double delta)
    {
        if (_settings.IsOpen)
        {
            _homePreview.EndDrag();
            _cameraControls.CancelGesture();
            _pendingPicks.Clear();
            return;
        }

        while (_playing && !WaitingForLastTraySlot && _pendingPicks.TryDequeue(out string? id))
        {
            if (_room.FindItem(id) is not { IsConcealed: false } item) continue;
            if (_guidedItem is { } guided && item != guided)
            {
                guided.Highlight();
            }
            else
            {
                PickUp(item);
            }
        }
    }

    private bool WaitingForLastTraySlot =>
        _tray.Count == _tray.Capacity - 1 && (_feedback.TrayBusy);

    public override void _Process(double delta)
    {
        UpdateTutorialOrder(delta);
        UpdateLesson();
        ApplyRequestedTool();
        if (HomePreviewActive)
        {
            _homePreview.UpdateIdle((float)delta);
            return;
        }

        if (_guidedItem is not { } target)
        {
            return;
        }

        Vector2 center = _camera.UnprojectPosition(target.FocusPosition);
        float radius = target.GetFocusRadius(_camera, center);
        if (target.BehindStack != null || _tutorialFocus != null)
        {
            // Frame the wide lid and then the narrow visible strip of the book.
            Vector2 focus = _tutorialFocus == null ? center : _camera.UnprojectPosition(_tutorialFocus.GlobalPosition);
            _orderPanel.FocusTutorial(focus, radius * 0.46f, horizontalScale: 2.1f);
            return;
        }
        _orderPanel.FocusTutorial(center, radius + SpotlightPadding);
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
            OfferResume(checkpoint);
            return;
        }

        EnterFromHome(_progress.LevelIndex);
    }

    private void OfferResume(RoundCheckpoint checkpoint)
    {
        _settings.ShowResumePrompt(checkpoint.LevelIndex, resume =>
        {
            if (!resume)
            {
                DiscardCheckpoint(checkpoint);
                return;
            }

            EnterFromHome(checkpoint.LevelIndex, checkpoint);
        });
    }

    private void DiscardCheckpoint(RoundCheckpoint checkpoint)
    {
        _progress.Checkpoint = null;
        if (SaveProgress()) return;
        _progress.Checkpoint = checkpoint;
        _settings.ShowWriteFailure(() => DiscardCheckpoint(checkpoint), () => OfferResume(checkpoint), "取消");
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

    private void StartChallenge(int index, RoundCheckpoint? checkpoint = null)
    {
        StudyLevel level = checkpoint is null ? StudyLevel.ForNumber(index) : StudyLevel.ForCheckpoint(checkpoint);
        PrepareRound(index, level);
        checkpoint = LessonLayout(checkpoint);
        if (checkpoint is not null)
        {
            _room.ShowItems(CurrentLevel.Orders);
            _unlocks = checkpoint.Unlocks;
            _revivals.AddRange(checkpoint.Revivals);
            _expansions.AddRange(checkpoint.Expansions ?? []);
            _tray = new TrayInventory(_unlocks.Capacity);
            if (RestoreRound(checkpoint.Pickups))
            {
                if (checkpoint.Hint is { } id && _room.FindItem(id) is { } hint && _orders.FindSlot(hint.CategoryId) >= 0)
                    SetHint(hint);
                BeginPicking();
                return;
            }

            ShowHome(animate: false);
            _settings.ShowInvalidRound(ResetInvalidRound);
            return;
        }

        AnimateChallengeArrival();
    }

    private void ResetInvalidRound()
    {
        var original = _progress.Checkpoint;
        _progress.Checkpoint = null;
        if (ProgressStorage.ArchiveAndSave(_progress))
        {
            _settings.ShowSaveStatus(true);
            EnterFromHome(_progress.LevelIndex);
            return;
        }
        _progress.Checkpoint = original;
        _settings.ShowWriteFailure(ResetInvalidRound, () => { });
    }

    private void AnimateChallengeArrival()
    {
        _orderPanel.Hide();
        _trayPanel.Hide();
        var arrival = CreateTween().SetParallel();
        _room.ShowItems(CurrentLevel.Orders, arrival);
        arrival.Chain().TweenCallback(Callable.From(BeginPicking));
    }

    private void StartTutorial()
    {
        _home.Hide();
        PrepareRound(0, StudyLevel.ForNumber(0));
        _room.ShowItems(CurrentLevel.Orders);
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

    private void BeginPicking()
    {
        _trayPanel.RestoreTemporary(_tray.TemporaryCount);
        _feedback.RestoreTray();
        for (int slot = 0; slot < OrderBook.MaxSlots; slot++)
            _feedback.DisplayOrder(slot, _orders.GetOrder(slot));
        _activeGuide = CurrentLevel.OpeningGuide(_levelIndex, _progress.HiddenItemGuideCompleted, _roundPickups);
        if (_activeGuide.Count > 0) ShowTutorialStep();
        PrepareLesson();
        _feedback.RenderTray(animateMoves: false);
        _orderPanel.Show();
        _trayPanel.Show();
        _settings.SetBalance(_progress.Coins);
        _settings.ShowInLevel(CurrentLevel.IsTutorial);
        _playing = true;
        RefreshOffers();
        if (_tray.IsFull)
        {
            StopPicking();
            OfferRevive();
        }
    }

    private void StopPicking()
    {
        _playing = false;
        _lessonPending = false;
        _requested = null;
        _bar.Hide();
        SetHint(null);
        _settings.Hide();
        _cameraControls.CancelGesture();
        _pendingPicks.Clear();
        ClearTutorial();
    }

    private void ClearTutorial()
    {
        _waitingForTutorialDelivery = false;
        _unlockHintSeconds = 0;
        _cameraControls.GestureLocked = false;
        _guidedItem = null;
        _tutorialFocus = null;
        _orderPanel.ClearTutorialFocus();
        _orderPanel.SetTutorialHint(null);
        _settings.SetTutorialBlocked(false);
    }

    private void PickUp(RoomItem target)
    {
        _deliveries.Clear();
        if (!TryCollect(target, animate: true))
        {
            return;
        }

        if (_hint != null && (_hint == target || _orders.FindSlot(_hint.CategoryId) < 0))
            SetHint(null);
        if (_guidedItem == target && InLesson && _tutorialStepIndex >= _activeGuide.Count)
        {
            AfterPracticePickup();
        }
        else if (_guidedItem == target)
        {
            _tutorialStepIndex++;
            if (!CurrentLevel.IsTutorial && _tutorialStepIndex == _activeGuide.Count)
            {
                // Persist together with this pick, even if the player exits before winning.
                _progress.HiddenItemGuideCompleted = true;
            }
            if (CurrentLevel.IsTutorial && (_deliveries.Count == 0 || _tutorialStepIndex == _activeGuide.Count))
            {
                // Show the stored cover and the new card before accepting the next tap.
                _waitingForTutorialDelivery = true;
                _pendingPicks.Clear();
                _cameraControls.CancelGesture();
                _guidedItem = null;
                _orderPanel.ClearTutorialFocus();
                _orderPanel.SetTutorialHint(null);
            }
            else if (InLesson && _tutorialStepIndex == _activeGuide.Count) QueueLessonStep();
            else ShowTutorialStep();
        }

        bool cleared = _orders.IsComplete;
        if (cleared || (_tray.IsFull && !CanRevive))
        {
            _feedback.PendingResult = FinishRound(cleared);
        }
        else if (!CurrentLevel.IsTutorial)
        {
            _roundPickups.Add(target.Item.ItemId);
            _progress.Checkpoint = _pausedRound ?? Checkpoint(_unlocks);
            // Commit the main file immediately. Guided steps and full trays also need a synchronous mirror.
            _settings.ShowSaveStatus(_progress.Save(deferBackup: !InLesson && !_tray.IsFull));
            if (_tray.IsFull)
            {
                StopPicking();
                _feedback.PendingResult = OfferRevive;
            }
        }

        foreach (OrderDelivery delivery in _deliveries)
        {
            _feedback.PresentDelivery(delivery);
        }

        RefreshOffers();
        _feedback.RenderTray(animateMoves: true);
        _feedback.ShowPendingResult();
    }

    private RoundCheckpoint Checkpoint(RoundUnlocks unlocks) =>
        new(_levelIndex, _roundPickups.ToArray(), CurrentLevel.Theme, unlocks, _revivals.ToArray(), CurrentLevel.ScenePath, _expansions.ToArray(), _hint?.ItemId);

    private bool CanRevive => !CurrentLevel.IsTutorial && _revivals.Count == 0;

    private void OfferRevive()
    {
        // A checkpoint from an older version can already contain multiple revivals.
        if (!CanRevive)
        {
            FinishRound(false).Invoke();
            return;
        }
        _settings.ShowRevive(accept =>
        {
            if (!accept)
            {
                FinishRound(false).Invoke();
                return;
            }

            if (!_economy.Revive())
            {
                OfferRevive();
                return;
            }

            var previous = _progress.Checkpoint;
            _revivals.Add(_roundPickups.Count);
            _progress.Checkpoint = Checkpoint(_unlocks);
            if (!SaveProgress())
            {
                _revivals.RemoveAt(_revivals.Count - 1);
                _progress.Checkpoint = previous;
                _audio.Play(StudySound.Blocked);
                OfferRevive();
                return;
            }

            _tray.Revive();
            _audio.Play(StudySound.Delivered);
            _trayPanel.AddTemporary(() => _feedback.RenderTray(animateMoves: true), () =>
            {
                _playing = true;
                _settings.ShowInLevel(false);
                RefreshOffers();
            });
        });
    }

    private void RefreshOffers()
    {
        RefreshTools();
        bool guided = _guidedItem != null || InLesson || BoosterBusy;
        // A replacement is reserved on pickup but isn't an active card on screen yet.
        // Preserve the queue order even when two slots finish back to back.
        OrderProgress? pending = null;
        if (!CurrentLevel.IsTutorial && !_orders.Expanded && _feedback.HasPendingReplacement)
        {
            pending = _feedback.PendingOrder(CurrentLevel.Orders);
        }
        _orderPanel.Preview(CurrentLevel.IsTutorial ? null : pending ?? _orders.Preview,
            _itemImages, _progress.Coins, guided || pending != null);
        _trayPanel.ShowOffers(_unlocks, _progress.Coins, CurrentLevel.IsTutorial, guided);
    }

    private void RequestOrder() => RequestUnlock(Unlock.Order);

    private void RequestUnlock(Unlock kind)
    {
        if (!_playing || InLesson || BoosterBusy || CurrentLevel.IsTutorial || _guidedItem != null || _settings.IsOpen) return;
        if (kind == Unlock.Order && (_orders.Preview == null || _feedback.HasPendingReplacement)) return;
        var next = _unlocks.Grant(kind, _roundPickups.Count);
        if (next == _unlocks) return;
        _pendingPicks.Clear();
        _cameraControls.CancelGesture();
        var preview = kind == Unlock.Order ? _itemImages.GetImage(_orders.Preview!.CategoryId) : null;
        _settings.ConfirmUnlock(kind, RoundUnlocks.RequiresAd(kind, _progress.Coins), preview, ad =>
        {
            if (!_playing || next == _unlocks) return;
            if (!_economy.TryPurchase(kind, ad, Checkpoint(next)))
            {
                _audio.Play(StudySound.Blocked);
                return;
            }

            _unlocks = next;
            _settings.SetBalance(_progress.Coins);
            _deliveries.Clear();
            if (kind == Unlock.Order)
            {
                _orders.TryExpand();
                _feedback.OpenSlot(_orders.GetOrder(OrderBook.DefaultSlots));
                DrainMatchingTrayItems(animate: true);
            }
            else
            {
                _tray.Expand();
            }

            RefreshOffers();
            foreach (OrderDelivery delivery in _deliveries) _feedback.PresentDelivery(delivery);
            _feedback.RenderTray(animateMoves: true);
            if (kind != Unlock.Order)
                CoinEffects.UnlockSlot(_trayPanel.Slot(_feedback.DisplayedTrayCapacity - 1));
            _audio.Play(StudySound.Delivered);
        });
    }

    private bool TryCollect(RoomItem target, bool animate)
    {
        TrayItem item = target.Item;
        Vector2 from = animate ? _camera.UnprojectPosition(target.FocusPosition) : Vector2.Zero;
        int orderSlot = _orders.FindSlot(item.CategoryId);
        if (orderSlot >= 0)
        {
            _room.RemoveItem(target, animate);
            bool orderCompleted = Deliver(from, orderSlot, animate);
            if (orderCompleted)
            {
                DrainMatchingTrayItems(animate);
            }

            return true;
        }

        if (_tray.TryStore(item, out _) != TrayStoreResult.Stored)
        {
            return false;
        }

        _room.RemoveItem(target, animate);
        if (animate)
        {
            _feedback.Store(item, from);
            if (_tray.IsFull)
            {
                _trayPanel.PlayFullFeedback();
            }
            else
            {
                _audio.Play(StudySound.Stored);
            }
        }

        return true;
    }

    private bool Deliver(Vector2 from, int orderSlot, bool animate, TrayItem? trayItem = null)
    {
        OrderProgress? order = _orders.GetOrder(orderSlot);
        bool completed = _orders.Deliver(orderSlot);
        if (animate)
        {
            OrderProgress? replacement = completed ? _orders.GetOrder(orderSlot) : null;
            _deliveries.Add(new OrderDelivery(orderSlot, from, order!, replacement, trayItem));
        }

        return completed;
    }

    private void DrainMatchingTrayItems(bool animate)
    {
        IReadOnlyDictionary<string, int> remaining = _orders.GetRemainingByCategory();
        while (_tray.TryRemoveFirstOrderMatch(remaining) is { } match)
        {
            int orderSlot = _orders.FindSlot(match.Item.CategoryId);
            Deliver(Vector2.Zero, orderSlot, animate, match.Item);

            remaining = _orders.GetRemainingByCategory();
        }
    }

    private void UpdateTutorialOrder(double delta)
    {
        if (_waitingForTutorialDelivery)
        {
            if (_feedback.HasPendingReplacement) return;
            if (_tutorialStepIndex < _activeGuide.Count)
            {
                if (_feedback.TrayBusy) return;
                _waitingForTutorialDelivery = false;
                ShowTutorialStep();
                return;
            }
            // The replacement card is visible and the stored box is flying to it.
            ClearTutorial();
            _orderPanel.SetTutorialHint("课本订单完成！已解锁档案盒订单，暂存的档案盒会自动入箱。");
            _unlockHintSeconds = 3.5;
        }
        else if (_unlockHintSeconds > 0 && !_settings.IsOpen)
        {
            _unlockHintSeconds -= delta;
            if (_unlockHintSeconds <= 0) _orderPanel.SetTutorialHint(null);
        }
    }

    private void ShowTutorialStep()
    {
        if (_tutorialStepIndex >= _activeGuide.Count)
        {
            ClearTutorial();
            return;
        }

        StudyLevel.TutorialStep step = _activeGuide[_tutorialStepIndex];
        _guidedItem = _room.FindItem(step.ItemId)
            ?? throw new InvalidOperationException($"Missing tutorial target '{step.ItemId}' in '{CurrentLevel.ScenePath}'.");
        _tutorialFocus = _guidedItem.GetNodeOrNull<Marker3D>("TutorialFocus");
        _cameraControls.GestureLocked = true;
        _settings.SetTutorialBlocked(true);
        _orderPanel.SetTutorialHint(step.Hint);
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
                _progress.Coins += StudyProgress.TutorialReward;
                SaveProgress();
                return () => ShowResult(true, "恭喜过关！", "返回主页", ShowHome);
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

        SaveProgress();
        StudyLevel playedLevel = CurrentLevel;
        return cleared
            ? () => ShowResult(true, "恭喜过关！", "下一关", () => StartChallenge(nextLevel), ShowHome)
            : () => ShowResult(false, "游戏失败", "重新开始", () => RestartChallenge(currentLevel, playedLevel), ShowHome);
    }

    private void RestartChallenge(int number, StudyLevel level)
    {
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
        reveal.TweenCallback(Callable.From(() =>
        {
            _settings.SetBalance(_progress.Coins);
            _settings.ShowRoundResult(true, title, button, action, returnHome,
                CurrentLevel.IsTutorial ? StudyProgress.TutorialReward : StudyProgress.LevelReward,
                CurrentLevel.IsTutorial ? null : ClaimDoubleReward, _toolReward);
        }));
    }

    private bool ClaimDoubleReward()
    {
        if (CurrentLevel.IsTutorial) return false;
        if (_economy.DoubleReward(_toolReward))
        {
            _audio.Play(StudySound.Delivered);
            return true;
        }
        _audio.Play(StudySound.Blocked);
        return false;
    }

}
