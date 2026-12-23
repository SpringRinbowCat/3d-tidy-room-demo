namespace DTidyRoom.Orders;

public sealed record OrderProgress(string CategoryId, string DisplayName, int Quantity, int Collected = 0);

/// <summary>
/// Starts with two open orders and replaces each completed order with the next request.
/// </summary>
public sealed class OrderBook
{
    public const int DefaultSlots = 2;
    public const int MaxSlots = 3;
    internal int WaitingCount => _waiting.Count;
    public bool Expanded { get; private set; }
    public OrderProgress? Preview => !Expanded && _waiting.TryPeek(out var next) ? next : null;

    public bool TryExpand()
    {
        if (Expanded || !_waiting.TryDequeue(out var next)) return false;
        _active[DefaultSlots] = next;
        Expanded = true;
        return true;
    }

    private readonly OrderProgress?[] _active = new OrderProgress?[MaxSlots];
    private readonly Queue<OrderProgress> _waiting;

    public OrderBook(IEnumerable<OrderProgress> orders)
    {
        _waiting = new Queue<OrderProgress>(orders);
        for (int slot = 0; slot < DefaultSlots; slot++)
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
