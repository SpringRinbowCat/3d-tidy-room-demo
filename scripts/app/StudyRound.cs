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
    private double _holdSeconds;
    private RoomItem? _inspected;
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
    private bool _zoomLesson;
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
        AddChild(_inspection);
        AddChild(_bar);
        _bar.Requested += RequestTool;
        _orderPanel.OrderInspected += InspectOrder;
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

    public override void _ExitTree()
    {
        ProgressStorage.FlushBackup();
        if (_home is not null)
        {
            GetViewport().SizeChanged -= _cameraControls.ResizeViewport;
            _orderPanel.OrderInspected -= InspectOrder;
            _orderPanel.UnlockRequested -= RequestOrder;
            _trayPanel.UnlockRequested -= RequestUnlock;
            _home.PlayRequested -= StartFromHome;
            _settings.ExitLevelRequested -= ShowHome;
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (_zoomLesson && !_settings.IsOpen &&
            @event is InputEventMouseButton { Pressed: true, Canceled: false, ButtonIndex: MouseButton.WheelUp })
        {
            _cameraControls.PracticeZoom();
            _zoomLesson = false;
            _orderPanel.SetTutorialHint(_activeGuide[_tutorialStepIndex].Hint);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (CanOrbitHome(@event) && _homePreview.Continue(@event))
        {
            GetViewport().SetInputAsHandled();
            return;
        }

        if (CanControl(@event) && _cameraControls.Continue(@event, out bool tapped))
        {
            if (!_cameraControls.CanStillTap) EndInspection();
            if (tapped)
            {
                if (_pressedId != null) _pendingPicks.Enqueue(_pressedId);
                else if (_guidedItem != null) _guidedItem.Highlight();
                else if (@event is InputEventScreenTouch touch) ShowEmptyTap(touch.Position);
                else if (@event is InputEventMouseButton mouse) ShowEmptyTap(mouse.Position);
            }

            GetViewport().SetInputAsHandled();
        }
    }

    private void ShowEmptyTap(Vector2 point)
    {
        if (BlocksRoom(point)) return;
        _audio.Play(StudySound.EmptyTap);
        var ripple = new Control
        {
            Name = "EmptyTapRing", Position = point, Scale = Vector2.One * .3f,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        ripple.Draw += () =>
        {
            ripple.DrawCircle(Vector2.Zero, 22f, new Color("cb883e"), false, 4f, true);
            ripple.DrawCircle(Vector2.Zero, 22f, new Color("fff5d6"), false, 2.5f, true);
            for (int i = 0; i < 3; i++)
            {
                var offset = Vector2.Up.Rotated(.4f + i * Mathf.Tau / 3) * 29;
                ripple.DrawCircle(offset, 2.8f, new Color("efac48"), true, -1, true);
            }
        };
        AddChild(ripple);
        var tween = ripple.CreateTween().SetParallel();
        tween.TweenProperty(ripple, "scale", Vector2.One * 1.2f, .3).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(ripple, "modulate:a", 0f, .24).SetDelay(.06);
        tween.Chain().TweenCallback(Callable.From(ripple.QueueFree));
    }

    private bool BlocksRoom(Vector2 point) =>
        _bar.Blocks(point) || _trayPanel.ContainsPoint(point) || _orderPanel.ContainsPoint(point);

    public override void _UnhandledInput(InputEvent @event)
    {
        if (CanOrbitHome(@event) && _homePreview.Begin(@event))
        {
            GetViewport().SetInputAsHandled();
        }
        else if (@event is InputEventScreenTouch { Pressed: true } touchStart && BlocksRoom(touchStart.Position) ||
                 @event is InputEventMouseButton { Pressed: true } mouseStart && BlocksRoom(mouseStart.Position))
        {
            GetViewport().SetInputAsHandled();
        }
        else if (CanControl(@event) && _cameraControls.Begin(@event))
        {
            // Resolve at press time. A slight finger slip or a later collapse must not
            // redirect the tap to another item while the last tray slot is busy.
            _holdSeconds = 0;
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
            EndInspection();
            _pressedId = null;
            if (_requested != null)
            {
                _requested = null;
                RefreshOffers();
            }
            _homePreview?.EndDrag();
            _cameraControls?.CancelGesture();
            _pendingPicks.Clear();
        }
    }

    private bool CanControl(InputEvent input) =>
        _playing && !_zoomLesson && !FreeLesson && !_waitingForTutorialDelivery && !BoosterBusy && (!InLesson || _guidedItem != null)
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

    private void EndInspection()
    {
        _holdSeconds = 0;
        if (_inspected == null) return;
        _inspected = null;
        _inspection.Clear();
    }

    private void UpdateInspection(double delta)
    {
        if (!_playing || _settings.IsOpen || !_cameraControls.CanStillTap || _pressedId == null ||
            _guidedItem != null || _room.FindItem(_pressedId) is not { IsConcealed: false } item)
        {
            EndInspection();
            return;
        }
        _holdSeconds += delta;
        if (_holdSeconds < .14 || _inspected != null) return;
        _inspected = item;
        _cameraControls.BeginItemHold();
        _inspection.Track(_camera, [item]);
    }

    public override void _Process(double delta)
    {
        UpdateInspection(delta);
        UpdateTutorialOrder();
        UpdateLesson();
        UpdateFreeUnlocks();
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
            _orderPanel.FocusTutorial(GuidedPoint(target, focus, radius), radius * 0.46f, horizontalScale: 2.1f, wheel: _zoomLesson);
            return;
        }
        _orderPanel.FocusTutorial(GuidedPoint(target, center, radius), radius + SpotlightPadding, wheel: _zoomLesson);
    }

    private RoomItem? _aimItem;
    private Vector2 _aimOrigin;
    private Vector2 _aimPoint;
    private float _aimRadius;

    // A visible strip behind a stack may be off the authored marker. Point at
    // frontmost geometry, never at an overlapping neighbor or a padded hit.
    private Vector2 GuidedPoint(RoomItem target, Vector2 origin, float radius)
    {
        if (target == _aimItem && origin == _aimOrigin && _aimRadius == radius) return _aimPoint;
        _aimItem = target;
        _aimOrigin = origin;
        _aimRadius = radius;
        Vector3 start = _camera.ProjectRayOrigin(origin);
        for (float distance = 0; distance <= radius; distance += 3)
        {
            int count = distance == 0 ? 1 : 16;
            for (int i = 0; i < count; i++)
            {
                Vector2 p = origin + Vector2.FromAngle(i * Mathf.Tau / count) * distance;
                Vector3 end = start + _camera.ProjectRayNormal(p) * _camera.Far;
                if (float.IsFinite(target.HitDistanceSquared(start, end)) && _room.PickItem(_camera, p, false) == target)
                    return _aimPoint = p;
            }
        }
        return _aimPoint = origin;
    }

    private void BeginPicking()
    {
        _trayPanel.RestoreTemporary(_tray.TemporaryCount);
        _feedback.RestoreTray();
        for (int slot = 0; slot < OrderBook.MaxSlots; slot++)
            _feedback.DisplayOrder(slot, _orders.GetOrder(slot));
        _activeGuide = SingleNotebook ? [] : CurrentLevel.OpeningGuide(_levelIndex, _progress.HiddenItemGuideCompleted, _roundPickups);
        if (!CurrentLevel.IsTutorial && _activeGuide.Count > 0) ShowTutorialStep();
        PrepareLesson();
        _feedback.RenderTray(animateMoves: false);
        _orderPanel.Show();
        _trayPanel.Show();
        _settings.SetBalance(_progress.Coins);
        _settings.ShowInLevel(CurrentLevel.IsTutorial);
        _playing = true;
        if (CurrentLevel.IsTutorial) _settings.ShowTutorialMessage(true, ShowTutorialStep);
        BeginFreeUnlocks();
        RefreshOffers();
        if (_tray.IsFull)
        {
            StopPicking(awaitingRevive: true);
            OfferRevive();
        }
    }

    private void StopPicking(bool awaitingRevive = false)
    {
        _playing = false;
        _freeStep = null;
        _openingFreeSlot = false;
        _lessonPending = false;
        _returning = false;
        _requested = null;
        _bar.Hide();
        EndInspection();
        if (!awaitingRevive)
        {
            _hints.Clear();
            _outline.Clear();
            _inspection.Clear();
            _inspection.Layer = 5;
            _focusedHint = null;
            _cameraControls.ReleaseHint();
        }
        _settings.Hide();
        _cameraControls.CancelGesture();
        _pendingPicks.Clear();
        ClearTutorial();
    }

    private void ClearTutorial()
    {
        _aimItem = null;
        _waitingForTutorialDelivery = false;
        _zoomLesson = false;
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

        PruneHints();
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
                if (_tutorialStepIndex == _activeGuide.Count) _cameraControls.RestoreTutorialView();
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
                StopPicking(awaitingRevive: true);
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
        new(_levelIndex, _roundPickups.ToArray(), CurrentLevel.Theme, unlocks, _revivals.ToArray(), CurrentLevel.ScenePath,
            _expansions.ToArray(), _hints.Select(item => item.ItemId).ToArray(),
            SingleNotebook: CurrentLevel == StudyLevel.LensPractice);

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
            _audio.Play(StudySound.Revived);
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
        bool guided = _guidedItem != null || InLesson || BoosterBusy || FreeLesson;
        // A replacement is reserved on pickup but isn't an active card on screen yet.
        // Preserve the queue order even when two slots finish back to back.
        OrderProgress? pending = null;
        if (!CurrentLevel.IsTutorial && !_orders.Expanded && _feedback.HasPendingReplacement)
        {
            pending = _feedback.PendingOrder(CurrentLevel.Orders);
        }
        _orderPanel.Preview(CurrentLevel.IsTutorial ? null : pending ?? _orders.Preview,
            _itemImages, _progress.Coins, guided || pending != null, _freeStep == Unlock.Order);
        _trayPanel.ShowOffers(_unlocks, _progress.Coins, CurrentLevel.IsTutorial, guided, _freeStep == Unlock.CoinTray);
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
        if (FreeLesson)
        {
            if (_freeStep == kind) GrantFreeSlot(kind, next);
            return;
        }
        var preview = kind == Unlock.Order ? _itemImages.GetImage(_orders.Preview!.CategoryId) : null;
        _settings.ConfirmUnlock(kind, RoundUnlocks.RequiresAd(kind, _progress.Coins), preview, ad =>
        {
            if (!_playing || next == _unlocks) return;
            if (!_economy.TryPurchase(kind, ad, Checkpoint(next)))
            {
                _audio.Play(StudySound.Blocked);
                return;
            }

            ApplyUnlock(kind, next);
        });
    }

    private void ApplyUnlock(Unlock kind, RoundUnlocks next, Action? onTrayOpened = null)
    {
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
            CoinEffects.UnlockSlot(_trayPanel.Slot(_feedback.DisplayedTrayCapacity - 1), onTrayOpened);
        _audio.Play(kind == Unlock.Order ? StudySound.OrderUnlocked : StudySound.TrayUnlocked);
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
            if (_tray.IsFull) _trayPanel.PlayFullFeedback();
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

    private void UpdateTutorialOrder()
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
            if (!_feedback.IsSettled) return;
            _waitingForTutorialDelivery = false;
            _settings.ShowTutorialMessage(false, ClearTutorial);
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
        _zoomLesson = CurrentLevel.IsTutorial && _tutorialStepIndex == 3;
        if (_zoomLesson)
        {
            _pendingPicks.Clear();
            _cameraControls.CancelGesture();
        }
        _orderPanel.SetTutorialHint(_zoomLesson
            ? "向上滚动鼠标滚轮，放大看看。"
            : step.Hint);
    }

}
