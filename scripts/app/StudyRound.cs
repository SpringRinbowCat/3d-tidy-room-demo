using DTidyRoom.Items;
using DTidyRoom.Orders;
using DTidyRoom.Presentation;
using DTidyRoom.Tray;
using Godot;
using TidyRoom.World;

namespace TidyRoom.App;

/// <summary>
/// Runs the study room round, including picking, order delivery, and retry.
/// </summary>
public partial class StudyRound : Node
{
    private const string Book = "book";
    private const string Notebook = "notebook";
    private const string Pen = "pen";
    private const string Mug = "mug";
    private const string Folder = "folder";

    private static readonly (string Id, string Name)[] Categories =
    [
        (Book, "课本"), (Notebook, "笔记本"), (Folder, "文件夹"), (Mug, "马克杯"), (Pen, "钢笔")
    ];

    private static readonly (string Bottom, string? Top)[] RoomLayout =
    [
        (Book, Folder), (Notebook, null), (Mug, null), (Book, Mug), (Pen, null), (Folder, null),
        (Notebook, null), (Book, Folder), (Pen, null), (Folder, null), (Book, Mug), (Notebook, null),
        (Mug, null), (Pen, null), (Notebook, null), (Pen, null)
    ];

    private readonly TrayInventory _tray = new();
    private readonly Queue<Vector2> _pendingPicks = new();

    private Camera3D _camera = null!;
    private StudyRoom _room = null!;
    private TrayPanel _trayPanel = null!;
    private OrderPanel _orderPanel = null!;
    private ItemImageCatalog _itemImages = null!;
    private OrderQueue _orders = null!;
    private bool _playing;

    public void Start(Camera3D camera, StudyRoom room, TrayPanel trayPanel, OrderPanel orderPanel, ItemImageCatalog itemImages)
    {
        _camera = camera;
        _room = room;
        _trayPanel = trayPanel;
        _orderPanel = orderPanel;
        _itemImages = itemImages;
        Restart();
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
            if (_room.PickItem(_camera, position) is { } item)
            {
                PickUp(item);
            }
        }
    }

    private void Restart()
    {
        _pendingPicks.Clear();
        _tray.Clear();
        _orderPanel.ClearFlights();

        var names = Categories.ToDictionary(category => category.Id, category => category.Name, StringComparer.Ordinal);
        RoomStack[] stacks = RoomLayout.Select((stack, index) => new RoomStack(
            new TrayItem($"{stack.Bottom}_{index + 1}", stack.Bottom, names[stack.Bottom]),
            stack.Top is { } top ? new TrayItem($"{top}_{index + 1}_top", top, names[top]) : null)).ToArray();
        _orders = new OrderQueue(Categories.Select(category =>
            new OrderProgress(category.Id, category.Name,
                stacks.Count(stack => stack.Bottom.CategoryId == category.Id) + stacks.Count(stack => stack.Top?.CategoryId == category.Id))));
        _room.ResetItems(stacks, _camera);
        UpdateHud();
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

    private void EndRound(bool cleared)
    {
        _playing = false;
        _pendingPicks.Clear();
        _orderPanel.ShowResult(cleared, Restart);
    }

    private void UpdateHud()
    {
        _orderPanel.Render(_orders, _itemImages);
        _trayPanel.Render(_tray.GetSnapshot());
    }
}
