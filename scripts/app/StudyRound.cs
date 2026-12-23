using DTidyRoom.Items;
using DTidyRoom.Orders;
using DTidyRoom.Presentation;
using DTidyRoom.Tray;
using Godot;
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
    private readonly IRewardedAds _ads = new DemoRewardedAds();
    private readonly Queue<string> _pendingPicks = new();
    private string? _pressedId;
    private readonly List<string> _roundPickups = [];
    private readonly List<int> _revivals = [];
    private readonly List<OrderDelivery> _deliveries = [];
    private readonly List<TrayItem> _trayPresentation = [];
    private readonly Dictionary<TrayItem, Vector2> _pendingTrayArrivals = [];
    private readonly Dictionary<string, Action?> _incoming = [];
    private readonly Queue<OrderCelebration>[] _celebrations = Enumerable.Range(0, OrderQueue.MaxSlots)
        .Select(_ => new Queue<OrderCelebration>()).ToArray();
    private readonly OrderProgress?[] _displayedOrders = new OrderProgress?[OrderQueue.MaxSlots];

    private readonly record struct OrderDelivery(int Slot, Vector2 From, OrderProgress Order, OrderProgress? Replacement, TrayItem? TrayItem)
    {
        public bool Completed => Order.Collected + 1 == Order.Quantity;
    }

    private sealed class OrderCelebration(OrderProgress? replacement)
    {
        public OrderProgress? Replacement { get; } = replacement;
        public List<Action> FollowUps { get; } = [];
    }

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
    private OrderQueue _orders = null!;
    private float _playingCameraSize;
    private Tween? _homeZoom;
    private int _levelIndex;
    private int _tutorialStepIndex;
    private IReadOnlyList<StudyLevel.TutorialStep> _activeGuide = [];
    private RoomItem? _guidedItem;
    private Marker3D? _tutorialFocus;
    private bool _playing;
    private int _activeFeedback;
    private int _trayFlights;
    private Action? _pendingResult;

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
        _playingCameraSize = _cameraControls.ViewSize;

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
            _settings.ShowRecovery(LoadProgress);
            return;
        }
        _progress = progress;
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
        if (what == NotificationApplicationFocusOut)
        {
            _homePreview?.EndDrag();
            _cameraControls?.CancelGesture();
            _pendingPicks.Clear();
        }
    }

    private bool CanControl(InputEvent input) =>
        _playing && !_settings.IsOpen && input.Device != InputEvent.DeviceIdEmulation;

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
        _tray.Count == _tray.Capacity - 1 && (_trayFlights > 0 || _trayPanel.IsShifting || _pendingTrayArrivals.Count > 0);

    public override void _Process(double delta)
    {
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
        if (!CurrentLevel.IsTutorial)
        {
            // Frame the wide lid and then the narrow visible strip of the book.
            Vector2 focus = _tutorialFocus == null ? center : _camera.UnprojectPosition(_tutorialFocus.GlobalPosition);
            _orderPanel.FocusTutorial(focus, radius * 0.46f, horizontalScale: 2.1f);
            return;
        }
        if (_tutorialFocus is { } marker)
        {
            // A covered item's center may point at the pickup resting on top of it.
            _orderPanel.FocusTutorial(_camera.UnprojectPosition(marker.GlobalPosition), radius * 0.38f);
            return;
        }

        _orderPanel.FocusTutorial(center, radius + SpotlightPadding);
    }

    private void ShowHome() => ShowHome(animate: true);

    private void ShowHome(bool animate)
    {
        StopPicking();
        _tray.Clear();
        ClearCollectionFeedback();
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
        if (_settings.IsOpen)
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
                _progress.Checkpoint = null;
                SaveProgress();
                return;
            }

            EnterFromHome(checkpoint.LevelIndex, checkpoint);
        });
    }

    private void EnterFromHome(int index, RoundCheckpoint? checkpoint = null)
    {
        ShowRoom(checkpoint is null ? StudyLevel.ForNumber(index) : StudyLevel.ForCheckpoint(index, checkpoint.Theme));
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
        StudyLevel level = checkpoint is null ? StudyLevel.ForNumber(index) : StudyLevel.ForCheckpoint(index, checkpoint.Theme);
        PrepareRound(index, level);
        if (checkpoint is not null)
        {
            _room.ShowItems(CurrentLevel.Orders);
            _unlocks = checkpoint.Unlocks;
            _revivals.AddRange(checkpoint.Revivals);
            _tray = new TrayInventory(_unlocks.Capacity);
            if (RestoreRound(checkpoint.Pickups))
            {
                BeginPicking();
                return;
            }

            _progress.Checkpoint = null;
            SaveProgress();
            PrepareRound(index, level);
        }

        AnimateChallengeArrival();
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
        if (pickups.Length >= CurrentLevel.Orders.Sum(order => order.Quantity))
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
            if (_unlocks.OrderAt == index)
            {
                if (!_orders.TryExpand()) return false;
                DrainMatchingTrayItems(animate: false);
            }
            if (index == pickups.Length) break;
            string id = pickups[index];
            if (_room.FindItem(id) is not { } item || !TryCollect(item, animate: false) || _orders.IsComplete)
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
        _unlocks = default;
        _tray = new TrayInventory();
        ClearCollectionFeedback();
        _orders = new OrderQueue(CurrentLevel.Orders);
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
        _trayPresentation.AddRange(_tray.GetSnapshot().OfType<TrayItem>());
        for (int slot = 0; slot < OrderQueue.MaxSlots; slot++)
            DisplayOrder(slot, _orders.GetOrder(slot));
        _activeGuide = CurrentLevel.OpeningGuide(_levelIndex, _progress.HiddenItemGuideCompleted, _roundPickups);
        if (_activeGuide.Count > 0) ShowTutorialStep();
        RenderTray(animateMoves: false);
        _orderPanel.Show();
        _trayPanel.Show();
        _settings.SetBalance(_progress.Coins);
        _settings.ShowInLevel(CurrentLevel.IsTutorial);
        RefreshOffers();
        _playing = true;
        if (_tray.IsFull)
        {
            StopPicking();
            OfferRevive();
        }
    }

    private void StopPicking()
    {
        _playing = false;
        _settings.Hide();
        _cameraControls.CancelGesture();
        _pendingPicks.Clear();
        ClearTutorial();
    }

    private void ClearTutorial()
    {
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

        if (_guidedItem == target)
        {
            _tutorialStepIndex++;
            if (!CurrentLevel.IsTutorial && _tutorialStepIndex == _activeGuide.Count)
            {
                // Persist together with this pick, even if the player exits before winning.
                _progress.HiddenItemGuideCompleted = true;
            }
            ShowTutorialStep();
        }

        bool cleared = _orders.IsComplete;
        if (cleared || (_tray.IsFull && !CanRevive))
        {
            _pendingResult = FinishRound(cleared);
        }
        else if (!CurrentLevel.IsTutorial)
        {
            _roundPickups.Add(target.Item.ItemId);
            _progress.Checkpoint = Checkpoint(_unlocks);
            SaveProgress();
            if (_tray.IsFull)
            {
                StopPicking();
                _pendingResult = OfferRevive;
            }
        }

        foreach (OrderDelivery delivery in _deliveries)
        {
            PresentDelivery(delivery);
        }

        RefreshOffers();
        RenderTray(animateMoves: true);
        ShowPendingResult();
    }

    private RoundCheckpoint Checkpoint(RoundUnlocks unlocks) =>
        new(_levelIndex, _roundPickups.ToArray(), CurrentLevel.Theme, unlocks, _revivals.ToArray());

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

            if (!_ads.Watch(Unlock.Revive))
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
            _trayPanel.AddTemporary(() => RenderTray(animateMoves: true), () =>
            {
                _playing = true;
                _settings.ShowInLevel(false);
            });
        });
    }

    private void RefreshOffers()
    {
        bool guided = _guidedItem != null;
        // A replacement is reserved on pickup but isn't an active card on screen yet.
        // Preserve the queue order even when two slots finish back to back.
        OrderProgress? pending = null;
        if (!CurrentLevel.IsTutorial && !_orders.Expanded && HasPendingReplacement)
        {
            pending = CurrentLevel.Orders.First(order => _celebrations.Any(queue =>
                queue.Any(entry => ReferenceEquals(entry.Replacement, order))));
        }
        _orderPanel.Preview(CurrentLevel.IsTutorial ? null : pending ?? _orders.Preview,
            _itemImages, _progress.Coins, guided || pending != null);
        _trayPanel.ShowOffers(_unlocks, _progress.Coins, CurrentLevel.IsTutorial, guided);
    }

    private bool HasPendingReplacement => _celebrations.Any(queue => queue.Any(entry => entry.Replacement != null));

    private void RequestOrder() => RequestUnlock(Unlock.Order);

    private void RequestUnlock(Unlock kind)
    {
        if (!_playing || CurrentLevel.IsTutorial || _guidedItem != null || _settings.IsOpen) return;
        if (kind == Unlock.Order && (_orders.Preview == null || HasPendingReplacement)) return;
        var next = _unlocks.Grant(kind, _roundPickups.Count);
        if (next == _unlocks) return;
        int price = RoundUnlocks.Price(kind);
        bool insufficient = _progress.Coins < price;
        _pendingPicks.Clear();
        _cameraControls.CancelGesture();
        _settings.ConfirmUnlock(kind, insufficient, () =>
        {
            if (!_playing || next == _unlocks) return;
            bool ad = insufficient || kind == Unlock.AdTray;
            if (ad && !_ads.Watch(kind)) return;
            int cost = ad ? 0 : price;
            var previous = _progress.Checkpoint;
            _progress.Coins -= cost;
            _progress.Checkpoint = Checkpoint(next);
            if (!SaveProgress())
            {
                _progress.Coins += cost;
                _progress.Checkpoint = previous;
                _audio.Play(StudySound.Blocked);
                return;
            }

            _unlocks = next;
            _settings.SetBalance(_progress.Coins);
            _deliveries.Clear();
            if (kind == Unlock.Order)
            {
                _orders.TryExpand();
                const int slot = OrderQueue.DefaultSlots;
                var opening = new OrderCelebration(_orders.GetOrder(slot));
                DisplayOrder(slot, opening.Replacement);
                // Queue matches behind the real unlock effect, just like a card replacement.
                _celebrations[slot].Enqueue(opening);
                _activeFeedback++;
                CoinEffects.UnlockSlot(_orderPanel.ExtraSlot, () =>
                {
                    if (_celebrations[slot].TryPeek(out var current) && current == opening)
                        CompleteCelebration(slot);
                });
                DrainMatchingTrayItems(animate: true);
            }
            else
            {
                _tray.Expand();
            }

            RefreshOffers();
            foreach (OrderDelivery delivery in _deliveries) PresentDelivery(delivery);
            RenderTray(animateMoves: true);
            if (kind != Unlock.Order)
                CoinEffects.UnlockSlot(_trayPanel.Slot(DisplayedTrayCapacity - 1));
            _audio.Play(StudySound.Delivered);
        });
    }

    private void PresentDelivery(OrderDelivery delivery)
    {
        // Both hand-picked and automatically delivered items need their own card on screen.
        OrderCelebration? preceding = _celebrations[delivery.Slot].LastOrDefault();
        if (delivery.Completed)
        {
            _celebrations[delivery.Slot].Enqueue(new OrderCelebration(delivery.Replacement));
            _activeFeedback++;
        }

        if (preceding is not null)
        {
            // A manual pick stays visible above its source until the next card is shown.
            // Automatic matches instead stay in their tray slots.
            var waiting = delivery.TrayItem == null
                ? _orderPanel.HoldPickup(_itemImages.GetImage(delivery.Order.CategoryId), delivery.From)
                : null;
            preceding.FollowUps.Add(() => StartDelivery(delivery, waiting));
        }
        else
        {
            StartDelivery(delivery, null);
        }
    }

    private void DisplayOrder(int slot, OrderProgress? order)
    {
        _displayedOrders[slot] = order;
        _orderPanel.RenderSlot(slot, order, _itemImages);
    }

    private void StartDelivery(OrderDelivery delivery, TextureRect? waiting)
    {
        int slot = delivery.Slot;
        if (_displayedOrders[slot]?.CategoryId != delivery.Order.CategoryId)
            throw new InvalidOperationException($"Wrong card for {delivery.Order.CategoryId} in slot {slot}.");
        bool fromTray = delivery.TrayItem is not null;
        Vector2 from = delivery.From;
        if (delivery.TrayItem is { } trayItem)
        {
            if (_incoming.ContainsKey(trayItem.ItemId))
            {
                _incoming[trayItem.ItemId] = () => StartDelivery(delivery, null);
                return;
            }
            int index = _trayPresentation.IndexOf(trayItem);
            if (_pendingTrayArrivals.Remove(trayItem, out Vector2 pendingOrigin))
            {
                // A rapid pickup can be accepted before a visible tray slot is available.
                from = pendingOrigin;
            }
            else if (index >= 0 && index < DisplayedTrayCapacity)
            {
                from = _trayPanel.GetItemCenter(trayItem.ItemId, index);
                _trayPanel.PlayMatchedFeedback(index);
            }

            if (index >= 0 && index < _trayPanel.TemporaryCount)
                _trayPanel.RemoveTemporary(index);
            _trayPresentation.Remove(trayItem);
        }

        FlyPickup(_itemImages.GetImage(delivery.Order.CategoryId), from,
            () => _orderPanel.GetSlotCenter(slot), fromTray, () =>
        {
            // Logical orders can be several cards ahead. Advance this card only on landing,
            // including when a hand pickup and a tray delivery arrive in the same frame.
            var shown = _displayedOrders[slot]!;
            var after = shown with { Collected = shown.Collected + 1 };
            DisplayOrder(slot, after);
            _orderPanel.PulseOrder(slot);
            if (after.Collected == after.Quantity) PlayCelebration(slot);
            else _audio.Play(StudySound.Delivered);
        }, waiting);
    }

    private void PlayCelebration(int slot)
    {
        _audio.Play(StudySound.OrderCompleted);
        _orderPanel.CelebrateOrder(slot, () => CompleteCelebration(slot));
    }

    private void CompleteCelebration(int slot)
    {
        OrderCelebration celebration = _celebrations[slot].Dequeue();
        _activeFeedback--;
        DisplayOrder(slot, celebration.Replacement);
        RefreshOffers();
        foreach (Action start in celebration.FollowUps) start();
        if (celebration.FollowUps.Count > 0) RenderTray(animateMoves: true);
        ShowPendingResult();
    }

    private void FlyPickup(Texture2D texture, Vector2 from, Func<Vector2> destination, bool usesTray,
        Action? landed = null, TextureRect? waiting = null)
    {
        _activeFeedback++;
        if (usesTray)
        {
            _trayFlights++;
        }

        _orderPanel.FlyItem(texture, from, destination, () =>
        {
            landed?.Invoke();
            _activeFeedback--;
            if (usesTray)
            {
                _trayFlights--;
            }

            ShowPendingResult();
        }, waiting);
    }

    private void ShowPendingResult()
    {
        if (_activeFeedback == 0 && _pendingResult is { } showResult)
        {
            _pendingResult = null;
            showResult();
        }
    }

    private void ClearCollectionFeedback()
    {
        _orderPanel.ClearFlights();
        _activeFeedback = 0;
        _trayFlights = 0;
        _trayPresentation.Clear();
        _pendingTrayArrivals.Clear();
        _incoming.Clear();
        Array.Clear(_displayedOrders);
        _pendingResult = null;
        foreach (Queue<OrderCelebration> queue in _celebrations)
        {
            queue.Clear();
        }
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
            _trayPresentation.Add(item);
            _pendingTrayArrivals.Add(item, from);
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
                CurrentLevel.IsTutorial ? null : ClaimDoubleReward);
        }));
    }

    private bool ClaimDoubleReward()
    {
        if (CurrentLevel.IsTutorial || !_ads.Watch(Unlock.DoubleReward)) return false;

        // FinishRound has already paid the base reward.
        _progress.Coins += StudyProgress.LevelReward;
        if (SaveProgress())
        {
            _audio.Play(StudySound.Delivered);
            return true;
        }
        _progress.Coins -= StudyProgress.LevelReward;
        _audio.Play(StudySound.Blocked);
        return false;
    }

    private int DisplayedTrayCapacity => _tray.RegularCapacity + _trayPanel.TemporaryCount;

    private void RenderTray(bool animateMoves)
    {
        // Keep accepted departures on screen until their flights actually begin.
        var slots = new TrayItem?[DisplayedTrayCapacity];
        int visible = Math.Min(slots.Length, _trayPresentation.Count);
        for (int slot = 0; slot < visible; slot++)
        {
            slots[slot] = _trayPresentation[slot];
        }
        int remaining = _tray.Capacity - _tray.Count;
        for (int slot = 0; slot < visible; slot++)
        {
            TrayItem item = _trayPresentation[slot];
            if (_pendingTrayArrivals.ContainsKey(item)) _incoming.TryAdd(item.ItemId, null);
        }
        _trayPanel.Render(slots, animateMoves, slots.Length - remaining, _incoming.Keys);
        for (int slot = 0; slot < visible; slot++)
        {
            TrayItem item = _trayPresentation[slot];
            if (_pendingTrayArrivals.Remove(item, out Vector2 from))
            {
                int initialSlot = slot;
                FlyPickup(_itemImages.GetImage(item.CategoryId), from,
                    () => _trayPanel.GetItemCenter(item.ItemId, initialSlot), usesTray: true,
                    landed: () => LandInTray(item));
            }
        }
    }

    private void LandInTray(TrayItem item)
    {
        _incoming.Remove(item.ItemId, out Action? onward);
        onward?.Invoke();
        RenderTray(animateMoves: true);
        int index = _trayPresentation.IndexOf(item);
        if (index >= 0) _trayPanel.PlayStoredFeedback(index);
    }
}
