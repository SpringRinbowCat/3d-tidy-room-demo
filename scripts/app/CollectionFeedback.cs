using DTidyRoom.Items;
using DTidyRoom.Orders;
using DTidyRoom.Presentation;
using DTidyRoom.Tray;
using Godot;
using TidyRoom.World;

namespace TidyRoom.App;

internal sealed class CollectionFeedback(
    OrderPanel orderPanel, TrayPanel trayPanel, ItemImageCatalog images, StudyAudio audio,
    Func<TrayInventory> inventory, Action refreshOffers)
{
    private readonly List<TrayItem?> _trayPresentation = [];
    private readonly Dictionary<TrayItem, Vector2> _pendingTrayArrivals = [];
    private readonly Dictionary<string, Action?> _incoming = [];
    private readonly Queue<OrderCelebration>[] _celebrations = Enumerable.Range(0, OrderBook.MaxSlots)
        .Select(_ => new Queue<OrderCelebration>()).ToArray();
    private readonly OrderProgress?[] _displayedOrders = new OrderProgress?[OrderBook.MaxSlots];

    internal readonly record struct OrderDelivery(int Slot, Vector2 From, OrderProgress Order, OrderProgress? Replacement, TrayItem? TrayItem)
    {
        public bool Completed => Order.Collected + 1 == Order.Quantity;
    }

    private sealed class OrderCelebration(OrderProgress? replacement)
    {
        public OrderProgress? Replacement { get; } = replacement;
        public List<Action> FollowUps { get; } = [];
    }

    private int _activeFeedback;
    private int _trayFlights;
    internal Action? PendingResult { private get; set; }

    internal bool TrayBusy => _trayFlights > 0 || trayPanel.IsShifting || _pendingTrayArrivals.Count > 0;

    internal bool IsSettled => _activeFeedback == 0 && !TrayBusy;

    internal void RestoreTray()
    {
        var tray = inventory();
        var slots = tray.GetSnapshot();
        _trayPresentation.Clear();
        _trayPresentation.AddRange(slots.Take(tray.TemporaryCount));
        _trayPresentation.AddRange(slots.Skip(tray.TemporaryCount).OfType<TrayItem>());
    }

    internal void Store(TrayItem item, Vector2 from)
    {
        int hole = _trayPresentation.IndexOf(null);
        if (hole < 0) _trayPresentation.Add(item);
        else _trayPresentation[hole] = item;
        _pendingTrayArrivals.Add(item, from);
    }

    internal void OpenSlot(OrderProgress? order)
    {
        const int slot = OrderBook.DefaultSlots;
        var opening = new OrderCelebration(order);
        DisplayOrder(slot, opening.Replacement);
        // Queue matches behind the real unlock effect, just like a card replacement.
        _celebrations[slot].Enqueue(opening);
        _activeFeedback++;
        CoinEffects.UnlockSlot(orderPanel.ExtraSlot, () =>
        {
            if (_celebrations[slot].TryPeek(out var current) && current == opening)
                CompleteCelebration(slot);
        });
    }

    internal OrderProgress PendingOrder(IReadOnlyList<OrderProgress> orders) =>
        orders.First(order => _celebrations.Any(queue =>
            queue.Any(entry => ReferenceEquals(entry.Replacement, order))));

    internal bool HasPendingReplacement => _celebrations.Any(queue => queue.Any(entry => entry.Replacement != null));

    internal void PresentDelivery(OrderDelivery delivery)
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
                ? orderPanel.HoldPickup(images.GetImage(delivery.Order.CategoryId), delivery.From)
                : null;
            preceding.FollowUps.Add(() => StartDelivery(delivery, waiting));
        }
        else
        {
            StartDelivery(delivery, null);
        }
    }

    internal void DisplayOrder(int slot, OrderProgress? order)
    {
        _displayedOrders[slot] = order;
        orderPanel.RenderSlot(slot, order, images);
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
                from = trayPanel.GetItemCenter(trayItem.ItemId, index);
                trayPanel.PlayMatchedFeedback(index);
            }

            if (index >= 0 && index < trayPanel.TemporaryCount)
                trayPanel.RemoveTemporary(index);
            _trayPresentation.Remove(trayItem);
        }

        FlyPickup(images.GetImage(delivery.Order.CategoryId), from,
            () => orderPanel.GetSlotCenter(slot), fromTray, () =>
        {
            // Logical orders can be several cards ahead. Advance this card only on landing,
            // including when a hand pickup and a tray delivery arrive in the same frame.
            var shown = _displayedOrders[slot]!;
            var after = shown with { Collected = shown.Collected + 1 };
            DisplayOrder(slot, after);
            orderPanel.PulseOrder(slot);
            if (after.Collected == after.Quantity) PlayCelebration(slot);
            else audio.Play(StudySound.Delivered);
        }, waiting);
    }

    private void PlayCelebration(int slot)
    {
        audio.Play(StudySound.OrderCompleted);
        orderPanel.CelebrateOrder(slot, () => CompleteCelebration(slot));
    }

    private void CompleteCelebration(int slot)
    {
        OrderCelebration celebration = _celebrations[slot].Dequeue();
        _activeFeedback--;
        DisplayOrder(slot, celebration.Replacement);
        refreshOffers();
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

        orderPanel.FlyItem(texture, from, destination, () =>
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

    internal void ShowPendingResult()
    {
        if (_activeFeedback == 0 && PendingResult is { } showResult)
        {
            PendingResult = null;
            showResult();
        }
    }

    internal void ClearCollectionFeedback()
    {
        orderPanel.ClearFlights();
        _activeFeedback = 0;
        _trayFlights = 0;
        _trayPresentation.Clear();
        _pendingTrayArrivals.Clear();
        _incoming.Clear();
        Array.Clear(_displayedOrders);
        PendingResult = null;
        foreach (Queue<OrderCelebration> queue in _celebrations)
        {
            queue.Clear();
        }
    }

    internal int DisplayedTrayCapacity => inventory().RegularCapacity + trayPanel.TemporaryCount;

    internal void RenderTray(bool animateMoves)
    {
        // Keep accepted departures on screen until their flights actually begin.
        var slots = new TrayItem?[DisplayedTrayCapacity];
        int visible = Math.Min(slots.Length, _trayPresentation.Count);
        for (int slot = 0; slot < visible; slot++)
        {
            slots[slot] = _trayPresentation[slot];
        }
        int remaining = inventory().Capacity - inventory().Count;
        for (int slot = 0; slot < visible; slot++)
        {
            if (_trayPresentation[slot] is not { } item) continue;
            if (_pendingTrayArrivals.ContainsKey(item)) _incoming.TryAdd(item.ItemId, null);
        }
        trayPanel.Render(slots, animateMoves, slots.Length - remaining, _incoming.Keys);
        for (int slot = 0; slot < visible; slot++)
        {
            if (_trayPresentation[slot] is not { } item) continue;
            if (_pendingTrayArrivals.Remove(item, out Vector2 from))
            {
                int initialSlot = slot;
                FlyPickup(images.GetImage(item.CategoryId), from,
                    () => trayPanel.GetItemCenter(item.ItemId, initialSlot), usesTray: true,
                    landed: () => LandInTray(item));
            }
        }
    }

    private void LandInTray(TrayItem item)
    {
        audio.Play(StudySound.Stored);
        _incoming.Remove(item.ItemId, out Action? onward);
        onward?.Invoke();
        RenderTray(animateMoves: true);
        int index = _trayPresentation.IndexOf(item);
        if (index >= 0) trayPanel.PlayStoredFeedback(index);
    }
}
