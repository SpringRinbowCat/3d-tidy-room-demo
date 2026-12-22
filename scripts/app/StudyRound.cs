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

    private readonly TrayInventory _tray = new();
    private readonly Queue<(Vector3 Start, Vector3 End)> _pendingPicks = new();
    private readonly List<string> _roundPickups = [];
    private readonly List<OrderDelivery> _deliveries = [];
    private readonly record struct OrderDelivery(int Slot, Vector2 From, OrderProgress Order)
    {
        public OrderProgress After => Order with { Collected = Order.Collected + 1 };
        public bool Completed => Order.Collected + 1 == Order.Quantity;
    }

    private Camera3D _camera = null!;
    private StudyCameraControls _cameraControls = null!;
    private HomeRoomPreview _homePreview = null!;
    private StudyRoom _room = null!;
    private TrayPanel _trayPanel = null!;
    private OrderPanel _orderPanel = null!;
    private HomePanel _home = null!;
    private SettingsPanel _settings = null!;
    private ItemImageCatalog _itemImages = null!;
    private StudyAudio _audio = null!;
    private StudyProgress _progress = null!;
    private OrderQueue _orders = null!;
    private float _playingCameraSize;
    private int _levelIndex;
    private int _guidedPickupIndex;
    private RoomItem? _guidedItem;
    private bool _playing;
    private bool _orderFeedback;

    private StudyLevel CurrentLevel => StudyLevel.ForNumber(_levelIndex);

    public void Start(Camera3D camera, StudyRoom room, TrayPanel trayPanel, OrderPanel orderPanel, HomePanel home,
        SettingsPanel settings, ItemImageCatalog itemImages, StudyAudio audio)
    {
        _camera = camera;
        _cameraControls = new StudyCameraControls(camera);
        GetViewport().SizeChanged += _cameraControls.ResizeViewport;
        _cameraControls.ResizeViewport();
        _homePreview = new HomeRoomPreview(camera, room);
        _room = room;
        _trayPanel = trayPanel;
        _orderPanel = orderPanel;
        _home = home;
        _settings = settings;
        _itemImages = itemImages;
        _audio = audio;
        _playingCameraSize = _cameraControls.ViewSize;
        _progress = StudyProgress.Load();

        _home.PlayRequested += StartFromHome;
        _settings.ExitLevelRequested += ShowHome;
        if (_progress.TutorialCompleted)
        {
            ShowHome();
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

        if (CanControl(@event) && _cameraControls.Continue(@event, out Vector2? tap))
        {
            if (tap is { } point)
            {
                Vector3 start = _camera.ProjectRayOrigin(point);
                _pendingPicks.Enqueue((start, start + _camera.ProjectRayNormal(point) * _camera.Far));
            }

            GetViewport().SetInputAsHandled();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if ((CanOrbitHome(@event) && _homePreview.Begin(@event)) ||
            (CanControl(@event) && _cameraControls.Begin(@event)))
        {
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
        _playing && !_orderFeedback && !_settings.IsOpen && input.Device != InputEvent.DeviceIdEmulation;

    private bool CanOrbitHome(InputEvent input) =>
        _home is { Visible: true } && !_settings.IsOpen && input.Device != InputEvent.DeviceIdEmulation;

    public override void _PhysicsProcess(double delta)
    {
        if (_settings.IsOpen)
        {
            _homePreview.EndDrag();
            _cameraControls.CancelGesture();
            _pendingPicks.Clear();
            return;
        }

        while (_playing && !_orderFeedback && _pendingPicks.TryDequeue(out var ray))
        {
            RoomItem? item = _room.PickItem(ray.Start, ray.End);
            if (_guidedItem is { } guided && item != guided)
            {
                guided.Highlight();
            }
            else if (item is not null)
            {
                PickUp(item);
            }
        }
    }

    public override void _Process(double delta)
    {
        if (_guidedItem is { } target)
        {
            Vector2 center = _camera.UnprojectPosition(target.FocusPosition);
            _orderPanel.FocusTutorial(center, target.GetFocusRadius(_camera, center) + SpotlightPadding);
        }
    }

    private void ShowHome()
    {
        StopPicking();
        _room.ClearItems();
        _tray.Clear();
        _orderPanel.ClearFlights();
        _orderPanel.Hide();
        _trayPanel.Hide();
        _homePreview.Reset();
        _cameraControls.ResetView(HomeZoom);
        _home.ShowLevel(_progress.LevelIndex);
        _settings.ShowOnHome();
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
                _progress.Save();
                return;
            }

            EnterFromHome(checkpoint.LevelIndex, checkpoint.Pickups);
        });
    }

    private void EnterFromHome(int index, string[]? pickups = null)
    {
        _home.Hide();
        _settings.Hide();
        _homePreview.EndDrag();
        var zoom = CreateTween();
        zoom.TweenMethod(Callable.From<float>(_cameraControls.SetViewSize), _cameraControls.ViewSize, _playingCameraSize, 0.36)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        zoom.TweenCallback(Callable.From(() => EnterSelectedLevel(index, pickups)));
    }

    private void EnterSelectedLevel(int index, string[]? pickups)
    {
        if (_progress.TutorialCompleted)
        {
            StartChallenge(index, pickups);
        }
        else
        {
            StartTutorial();
        }
    }

    private void StartChallenge(int index, string[]? pickups = null)
    {
        PrepareRound(index);
        if (pickups is not null)
        {
            _room.ResetItems(CurrentLevel.Rows);
            if (RestoreRound(pickups))
            {
                BeginPicking();
                return;
            }

            _progress.Checkpoint = null;
            _progress.Save();
            PrepareRound(index);
        }

        _orderPanel.Hide();
        _trayPanel.Hide();
        var arrival = CreateTween().SetParallel();
        _room.ResetItems(CurrentLevel.Rows, arrival);
        arrival.Chain().TweenCallback(Callable.From(BeginPicking));
    }

    private void StartTutorial()
    {
        _home.Hide();
        PrepareRound(0);
        _room.ResetItems(CurrentLevel.Rows);
        BeginPicking();
    }

    private bool RestoreRound(string[] pickups)
    {
        // Replaying accepted picks reconstructs both order replacements and the exact tray slots.
        if (pickups.Length >= CurrentLevel.Orders.Sum(order => order.Quantity))
        {
            return false;
        }

        foreach (string id in pickups)
        {
            if (_room.FindItem(id) is not { } item || !TryCollect(item, animate: false) || _tray.IsFull || _orders.IsComplete)
            {
                return false;
            }

            _roundPickups.Add(id);
        }

        return true;
    }

    private void PrepareRound(int index)
    {
        StopPicking();
        _homePreview.Reset();
        _cameraControls.ResetView();
        _levelIndex = index;
        _guidedPickupIndex = 0;
        _roundPickups.Clear();
        _tray.Clear();
        _orderPanel.ClearFlights();
        _orders = new OrderQueue(CurrentLevel.Orders);
    }

    private void BeginPicking()
    {
        UpdateHud();
        ShowTutorialStep();
        _orderPanel.Show();
        _trayPanel.Show();
        _settings.ShowInLevel(CurrentLevel.IsTutorial);
        _playing = true;
    }

    private void StopPicking()
    {
        _playing = false;
        _orderFeedback = false;
        _settings.Hide();
        _cameraControls.CancelGesture();
        _pendingPicks.Clear();
        _guidedItem = null;
        _orderPanel.ClearTutorialFocus();
        _orderPanel.SetTutorialHint(null);
    }

    private void PickUp(RoomItem target)
    {
        _deliveries.Clear();
        if (!TryCollect(target, animate: true))
        {
            return;
        }

        AdvanceTutorialStep();
        bool cleared = _orders.IsComplete;
        Action? showResult = null;
        if (cleared || _tray.IsFull)
        {
            showResult = FinishRound(cleared);
        }
        else if (!CurrentLevel.IsTutorial)
        {
            _roundPickups.Add(target.Item.ItemId);
            _progress.Checkpoint = new RoundCheckpoint(_levelIndex, _roundPickups.ToArray());
            _progress.Save();
        }

        if (showResult is null)
        {
            ShowTutorialStep();
        }

        if (_deliveries.Any(delivery => delivery.Completed))
        {
            _orderFeedback = true;
            _pendingPicks.Clear();
            _cameraControls.CancelGesture();
            _trayPanel.Render(_tray.GetSnapshot());
            PlayOrderFeedback(_deliveries.ToArray(), showResult);
            return;
        }

        foreach (OrderDelivery delivery in _deliveries)
        {
            FlyDelivery(delivery);
            _audio.Play(StudySound.Delivered);
        }

        UpdateHud();
        if (showResult is not null)
        {
            Tween wait = CreateTween();
            wait.TweenInterval(0.36);
            wait.TweenCallback(Callable.From(showResult));
        }
    }

    private void PlayOrderFeedback(OrderDelivery[] deliveries, Action? showResult)
    {
        int index = 0;
        PlayNext();

        void PlayNext()
        {
            if (index == deliveries.Length)
            {
                UpdateHud();
                _orderFeedback = false;
                showResult?.Invoke();
                return;
            }

            OrderDelivery delivery = deliveries[index++];
            _orderPanel.RenderSlot(delivery.Slot, delivery.Order, _itemImages);
            FlyDelivery(delivery, () =>
            {
                _orderPanel.RenderSlot(delivery.Slot, delivery.After, _itemImages);
                _audio.Play(delivery.Completed ? StudySound.OrderCompleted : StudySound.Delivered);
                if (delivery.Completed)
                {
                    _orderPanel.CelebrateOrder(delivery.Slot, PlayNext);
                }
                else
                {
                    PlayNext();
                }
            });
        }
    }

    private void FlyDelivery(OrderDelivery delivery, Action? landed = null)
    {
        _orderPanel.FlyItem(_itemImages.GetImage(delivery.Order.CategoryId), delivery.From,
            _orderPanel.GetSlotCenter(delivery.Slot), landed);
    }

    private bool TryCollect(RoomItem target, bool animate)
    {
        if (target.BlockedBy is { } blocker)
        {
            if (animate)
            {
                blocker.Highlight();
                _audio.Play(StudySound.Blocked);
            }

            return false;
        }

        TrayItem item = target.Item;
        Vector2 from = animate ? _camera.UnprojectPosition(target.FocusPosition) : Vector2.Zero;
        int orderSlot = _orders.FindSlot(item.CategoryId);
        if (orderSlot >= 0)
        {
            _room.RemoveItem(target);
            bool orderCompleted = Deliver(from, orderSlot, animate);
            if (orderCompleted)
            {
                DrainMatchingTrayItems(animate);
            }

            return true;
        }

        if (_tray.TryStore(item, out int traySlot) != TrayStoreResult.Stored)
        {
            return false;
        }

        _room.RemoveItem(target);
        if (animate)
        {
            _orderPanel.FlyItem(_itemImages.GetImage(item.CategoryId), from, _trayPanel.GetSlotCenter(traySlot));
            _trayPanel.PlayStoredFeedback(traySlot);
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

    private bool Deliver(Vector2 from, int orderSlot, bool animate)
    {
        if (animate)
        {
            _deliveries.Add(new OrderDelivery(orderSlot, from, _orders.GetOrder(orderSlot)!));
        }

        return _orders.Deliver(orderSlot);
    }

    private void DrainMatchingTrayItems(bool animate)
    {
        IReadOnlyDictionary<string, int> remaining = _orders.GetRemainingByCategory();
        while (_tray.TryRemoveFirstOrderMatch(remaining) is { } match)
        {
            int orderSlot = _orders.FindSlot(match.Item.CategoryId);
            Vector2 from = animate ? _trayPanel.GetSlotCenter(match.SlotIndex) : Vector2.Zero;
            Deliver(from, orderSlot, animate);
            if (animate)
            {
                _trayPanel.PlayMatchedFeedback(match.SlotIndex);
            }

            remaining = _orders.GetRemainingByCategory();
        }
    }

    private void AdvanceTutorialStep()
    {
        if (_guidedPickupIndex < CurrentLevel.GuidedPickups.Count)
        {
            _guidedPickupIndex++;
        }
    }

    private void ShowTutorialStep()
    {
        IReadOnlyList<StudyLevel.GuidedPickup> steps = CurrentLevel.GuidedPickups;
        if (_guidedPickupIndex < steps.Count)
        {
            StudyLevel.GuidedPickup step = steps[_guidedPickupIndex];
            _guidedItem = _room.FindItem(step.Item.ItemId);
            _orderPanel.SetTutorialHint(step.Hint);
            return;
        }

        _guidedItem = null;
        _orderPanel.ClearTutorialFocus();
        _orderPanel.SetTutorialHint(CurrentLevel.IsTutorial ? "暂存的文件夹已自动入箱。收齐剩下的道具即可通关。" : null);
    }

    private Action FinishRound(bool cleared)
    {
        StopPicking();

        if (CurrentLevel.IsTutorial)
        {
            if (cleared)
            {
                _progress.TutorialCompleted = true;
                _progress.Save();
                return () => ShowResult(true, "教学完成", "返回主页", ShowHome);
            }

            return () => ShowResult(false, "暂存格已满", "重新开始", StartTutorial);
        }

        int currentLevel = _levelIndex;
        int nextLevel = currentLevel == int.MaxValue ? currentLevel : currentLevel + 1;
        _progress.Checkpoint = null;
        if (cleared)
        {
            _progress.HighestClearedLevel = Math.Max(_progress.HighestClearedLevel, currentLevel);
            _progress.LevelIndex = Math.Max(_progress.LevelIndex, nextLevel);
        }

        _progress.Save();
        return cleared
            ? () => ShowResult(true, $"第 {currentLevel} 关完成", "下一关", () => StartChallenge(nextLevel), ShowHome)
            : () => ShowResult(false, "暂存格已满", "重新开始", () => StartChallenge(currentLevel), ShowHome);
    }

    private void ShowResult(bool cleared, string title, string button, Action action, Action? returnHome = null)
    {
        _audio.Play(cleared ? StudySound.RoundCleared : StudySound.RoundEnded);
        _settings.ShowRoundResult(title, button, action, returnHome);
    }

    private void UpdateHud()
    {
        _orderPanel.Render(_orders, _itemImages);
        _trayPanel.Render(_tray.GetSnapshot());
    }
}
