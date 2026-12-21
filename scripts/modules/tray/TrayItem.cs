namespace DTidyRoom.Tray;

/// <summary>
/// Identifies one uniquely selectable item that can be held by the tray.
/// </summary>
public sealed class TrayItem
{
    /// <summary>
    /// Creates an immutable tray item descriptor.
    /// </summary>
    /// <param name="itemId">A stable identifier for the source item.</param>
    /// <param name="categoryId">The order category assigned to the item.</param>
    /// <param name="displayName">The player-facing item name.</param>
    public TrayItem(string itemId, string categoryId, string displayName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        ArgumentException.ThrowIfNullOrWhiteSpace(categoryId);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);

        ItemId = itemId;
        CategoryId = categoryId;
        DisplayName = displayName;
    }

    /// <summary>
    /// Gets the stable identifier of the item.
    /// </summary>
    public string ItemId { get; }

    /// <summary>
    /// Gets the category that an order can match.
    /// </summary>
    public string CategoryId { get; }

    /// <summary>
    /// Gets the name shown in the tray.
    /// </summary>
    public string DisplayName { get; }
}
