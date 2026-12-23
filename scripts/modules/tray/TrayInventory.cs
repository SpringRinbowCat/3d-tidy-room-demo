using System.Collections.ObjectModel;

namespace DTidyRoom.Tray;

/// <summary>
/// Owns tray capacity, insertion order, and matching-item removal rules.
/// </summary>
public sealed class TrayInventory
{
    /// <summary>
    /// Defines the five-slot capacity used by the current game design.
    /// </summary>
    public const int DefaultCapacity = 5;

    public const int MaxCapacity = DefaultCapacity + 2;

    public const int RevivalSlots = 3;
    private TrayItem?[] _slots;

    // Temporary cells form a prefix. A tool inserts holes before the normal row,
    // whereas revival converts the three oldest regular cells into filled temporary cells.
    public int TemporaryCount { get; private set; }
    public int RegularCapacity => Capacity - TemporaryCount;

    public int FillTemporaryCapacity()
    {
        int added = RevivalSlots - TemporaryCount;
        if (added <= 0) return 0;
        int regular = RegularCapacity;
        Array.Resize(ref _slots, Capacity + added);
        Array.Copy(_slots, TemporaryCount, _slots, RevivalSlots, regular);
        Array.Clear(_slots, TemporaryCount, added);
        TemporaryCount = RevivalSlots;
        return added;
    }

    public void Revive()
    {
        // A later permanent purchase can make the tray wider during checkpoint replay.
        if (Count - TemporaryCount < RevivalSlots) throw new InvalidOperationException("Not enough items to move.");
        Array.Resize(ref _slots, Capacity + RevivalSlots);
        TemporaryCount += RevivalSlots;
    }

    /// <summary>
    /// Creates an empty tray with a validated positive capacity.
    /// </summary>
    /// <param name="capacity">The number of available tray slots.</param>
    public TrayInventory(int capacity = DefaultCapacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);

        _slots = new TrayItem?[capacity];
    }

    /// <summary>
    /// Gets the current number of tray slots.
    /// </summary>
    public int Capacity => _slots.Length;

    public void Expand()
    {
        if (RegularCapacity >= MaxCapacity) throw new InvalidOperationException("No more tray slots.");
        Array.Resize(ref _slots, Capacity + 1);
    }

    /// <summary>
    /// Gets the number of currently occupied slots.
    /// </summary>
    public int Count { get; private set; }

    /// <summary>
    /// Gets whether every tray slot is occupied.
    /// </summary>
    public bool IsFull => Count == Capacity;

    /// <summary>
    /// Returns a read-only snapshot of all tray slots in stable display order.
    /// </summary>
    /// <returns>A copy that callers cannot use to mutate the tray.</returns>
    public ReadOnlyCollection<TrayItem?> GetSnapshot()
    {
        return Array.AsReadOnly((TrayItem?[])_slots.Clone());
    }

    /// <summary>
    /// Adds an item to the next free slot while rejecting duplicate source IDs.
    /// </summary>
    /// <param name="item">The item to store.</param>
    /// <param name="slotIndex">The assigned slot when stored, or -1 otherwise.</param>
    /// <returns>The outcome of the insertion attempt.</returns>
    public TrayStoreResult TryStore(TrayItem item, out int slotIndex)
    {
        ArgumentNullException.ThrowIfNull(item);
        slotIndex = -1;

        if (ContainsItem(item.ItemId))
        {
            return TrayStoreResult.AlreadyStored;
        }

        if (IsFull)
        {
            return TrayStoreResult.Full;
        }

        slotIndex = FindFirstEmptySlot();
        _slots[slotIndex] = item;
        Count++;
        return TrayStoreResult.Stored;
    }

    /// <summary>
    /// Removes the leftmost item whose category has a visible order need.
    /// </summary>
    /// <param name="remainingByCategory">Remaining visible order counts by category.</param>
    /// <returns>The removed slot and item, or null when no current order matches.</returns>
    public TrayRemoval? TryRemoveFirstOrderMatch(IReadOnlyDictionary<string, int> remainingByCategory)
    {
        ArgumentNullException.ThrowIfNull(remainingByCategory);

        for (int slotIndex = 0; slotIndex < _slots.Length; slotIndex++)
        {
            TrayItem? item = _slots[slotIndex];
            if (item is null || !remainingByCategory.TryGetValue(item.CategoryId, out int remaining) || remaining <= 0)
            {
                continue;
            }

            Array.Copy(_slots, slotIndex + 1, _slots, slotIndex, Capacity - slotIndex - 1);
            Count--;
            _slots[^1] = null;
            if (slotIndex < TemporaryCount)
            {
                Array.Resize(ref _slots, Capacity - 1);
                TemporaryCount--;
            }
            return new TrayRemoval(slotIndex, item);
        }

        return null;
    }

    /// <summary>
    /// Empties every slot and resets the occupied count.
    /// </summary>
    public void Clear()
    {
        if (TemporaryCount > 0) Array.Resize(ref _slots, RegularCapacity);
        TemporaryCount = 0;
        Array.Clear(_slots);
        Count = 0;
    }

    private bool ContainsItem(string itemId)
    {
        foreach (TrayItem? item in _slots)
        {
            if (item?.ItemId == itemId)
            {
                return true;
            }
        }

        return false;
    }

    private int FindFirstEmptySlot()
    {
        for (int slotIndex = 0; slotIndex < _slots.Length; slotIndex++)
        {
            if (_slots[slotIndex] is null)
            {
                return slotIndex;
            }
        }

        throw new InvalidOperationException("The tray count and its slot state are inconsistent.");
    }
}
