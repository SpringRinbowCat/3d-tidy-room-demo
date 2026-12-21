namespace DTidyRoom.Tray;

/// <summary>
/// Describes the stable tray slot from which an order matched an item.
/// </summary>
/// <param name="SlotIndex">The slot occupied before the item was removed.</param>
/// <param name="Item">The item transferred to an active order.</param>
public sealed record TrayRemoval(int SlotIndex, TrayItem Item);
