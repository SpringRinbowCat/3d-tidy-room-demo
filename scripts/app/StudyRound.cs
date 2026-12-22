using DTidyRoom.Items;
using DTidyRoom.Orders;
using DTidyRoom.Presentation;
using DTidyRoom.Tray;
using Godot;
using TidyRoom.World;

namespace TidyRoom.App;

/// <summary>
/// Runs picking and order delivery across the study room levels.
/// </summary>
public partial class StudyRound : Node
{
    private const float TutorialFocusRadius = 0.53f;

    private readonly TrayInventory _tray = new();
    private readonly Queue<Vector2> _pendingPicks = new();

    private Camera3D _camera = null!;
    private StudyRoom _room = null!;
    private TrayPanel _trayPanel = null!;
    private OrderPanel _orderPanel = null!;
    private ItemImageCatalog _itemImages = null!;
    private OrderQueue _orders = null!;
    private int _levelIndex;
    private int _guidedPickupIndex;
    private RoomItem? _guidedItem;
    private bool _playing;

    private StudyLevel CurrentLevel => StudyLevel.Sequence[_levelIndex];

    public void Start(Camera3D camera, StudyRoom room, TrayPanel trayPanel, OrderPanel orderPanel, ItemImageCatalog itemImages)
    {
        _camera = camera;
        _room = room;
        _trayPanel = trayPanel;
        _orderPanel = orderPanel;
        _itemImages = itemImages;
        StartLevel(0);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!_playing || @event.Device == InputEvent.DeviceIdEmulation)
        {
            return;
        }

        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } mouse:
                _pendingPicks.Enqueue(mouse.Position);
                break;
            case InputEventScreenTouch { Index: 0, Pressed: true } touch:
                _pendingPicks.Enqueue(touch.Position);
                break;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        while (_playing && _pendingPicks.TryDequeue(out Vector2 position))
        {
            RoomItem? item = _room.PickItem(_camera, position);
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
            Vector3 position = target.GlobalPosition;
            Vector2 center = _camera.UnprojectPosition(position);
            Vector2 edge = _camera.UnprojectPosition(position + _camera.GlobalBasis.X * TutorialFocusRadius);
            _orderPanel.FocusTutorial(center, center.DistanceTo(edge));
        }
    }

    private void StartLevel(int index)
    {
        _levelIndex = index;
        _guidedPickupIndex = 0;
        _pendingPicks.Clear();
        _tray.Clear();
        _orderPanel.ClearFlights();

        _orders = new OrderQueue(CurrentLevel.Orders);
        _room.ResetItems(CurrentLevel.Rows, _camera);
        UpdateHud();
        ShowTutorialStep();
        _playing = true;
    }

    private void PickUp(RoomItem target)
    {
        if (target.BlockedBy is { } blocker)
        {
            blocker.Highlight();
            return;
        }

        TrayItem item = target.Item;
        Vector2 from = _camera.UnprojectPosition(target.GlobalPosition);
        int orderSlot = _orders.FindSlot(item.CategoryId);
        if (orderSlot >= 0)
        {
            _room.RemoveItem(target);
            if (Deliver(item, from, orderSlot))
            {
                DrainMatchingTrayItems();
            }

            UpdateHud();
            AdvanceTutorial();
            if (_orders.IsComplete)
            {
                EndRound(true);
            }

            return;
        }

        if (_tray.TryStore(item, out int traySlot) != TrayStoreResult.Stored)
        {
            return;
        }

        _room.RemoveItem(target);
        _orderPanel.FlyItem(_itemImages.GetImage(item.CategoryId), from, _trayPanel.GetSlotCenter(traySlot));
        _trayPanel.Render(_tray.GetSnapshot());
        _trayPanel.PlayStoredFeedback(traySlot);
        AdvanceTutorial();
        if (_tray.IsFull)
        {
            _trayPanel.PlayFullFeedback();
            EndRound(false);
        }
    }

    private bool Deliver(TrayItem item, Vector2 from, int orderSlot)
    {
        _orderPanel.FlyItem(_itemImages.GetImage(item.CategoryId), from, _orderPanel.GetSlotCenter(orderSlot));
        return _orders.Deliver(orderSlot);
    }

    private void DrainMatchingTrayItems()
    {
        IReadOnlyDictionary<string, int> remaining = _orders.GetRemainingByCategory();
        while (_tray.TryRemoveFirstOrderMatch(remaining) is { } match)
        {
            int orderSlot = _orders.FindSlot(match.Item.CategoryId);
            Deliver(match.Item, _trayPanel.GetSlotCenter(match.SlotIndex), orderSlot);
            _trayPanel.PlayMatchedFeedback(match.SlotIndex);
            remaining = _orders.GetRemainingByCategory();
        }
    }

    private void AdvanceTutorial()
    {
        if (_guidedItem is not null)
        {
            _guidedPickupIndex++;
            ShowTutorialStep();
        }
    }

    private void ShowTutorialStep()
    {
        IReadOnlyList<StudyLevel.GuidedPickup> steps = CurrentLevel.GuidedPickups;
        if (_guidedPickupIndex < steps.Count)
        {
            StudyLevel.GuidedPickup step = steps[_guidedPickupIndex];
            _guidedItem = _room.GetItem(step.Item.ItemId);
            _orderPanel.SetTutorialHint(step.Hint);
            return;
        }

        _guidedItem = null;
        _orderPanel.ClearTutorialFocus();
        _orderPanel.SetTutorialHint(CurrentLevel.IsTutorial ? "暂存的文件夹已自动入箱。收齐剩下的道具即可通关。" : null);
    }

    private void EndRound(bool cleared)
    {
        _playing = false;
        _pendingPicks.Clear();
        _guidedItem = null;
        _orderPanel.ClearTutorialFocus();
        _orderPanel.SetTutorialHint(null);

        int nextLevel = _levelIndex + 1;
        if (cleared && nextLevel < StudyLevel.Sequence.Count)
        {
            _orderPanel.ShowResult("教学完成", "下一关", () => StartLevel(nextLevel));
        }
        else
        {
            string title = cleared ? "书房整理完成" : "暂存格已满";
            string action = cleared ? "再玩一次" : "重新开始";
            int currentLevel = _levelIndex;
            _orderPanel.ShowResult(title, action, () => StartLevel(currentLevel));
        }
    }

    private void UpdateHud()
    {
        _orderPanel.Render(_orders, _itemImages);
        _trayPanel.Render(_tray.GetSnapshot());
    }
}
