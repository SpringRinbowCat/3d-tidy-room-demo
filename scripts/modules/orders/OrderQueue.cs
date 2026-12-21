namespace DTidyRoom.Orders;

public sealed record OrderProgress(string CategoryId, string DisplayName, int Quantity, int Collected = 0);

/// <summary>
/// Tracks two open orders and replaces each completed order with the next request.
/// </summary>
public sealed class OrderQueue
{
    public const int SlotCount = 2;

    private readonly OrderProgress?[] _active = new OrderProgress?[SlotCount];
    private readonly Queue<OrderProgress> _waiting;

    public OrderQueue(IEnumerable<OrderProgress> orders)
    {
        _waiting = new Queue<OrderProgress>(orders);
        for (int slot = 0; slot < SlotCount; slot++)
        {
            _active[slot] = TakeNextOrder();
        }
    }

    public bool IsComplete => _active.All(order => order is null);

    public OrderProgress? GetOrder(int slot) => _active[slot];

    public int FindSlot(string categoryId) => Array.FindIndex(_active, order => order?.CategoryId == categoryId);

    public bool Deliver(int slot)
    {
        OrderProgress order = _active[slot] ?? throw new InvalidOperationException("The order slot is empty.");
        int collected = order.Collected + 1;
        bool completed = collected == order.Quantity;
        _active[slot] = completed ? TakeNextOrder() : order with { Collected = collected };
        return completed;
    }

    public IReadOnlyDictionary<string, int> GetRemainingByCategory()
    {
        var remaining = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (OrderProgress? order in _active)
        {
            if (order is not null)
            {
                remaining[order.CategoryId] = remaining.GetValueOrDefault(order.CategoryId) + order.Quantity - order.Collected;
            }
        }

        return remaining;
    }

    private OrderProgress? TakeNextOrder() => _waiting.TryDequeue(out OrderProgress? next) ? next : null;
}
