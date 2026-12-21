namespace DTidyRoom.Tray;

/// <summary>
/// Describes the result of trying to add an item to the tray.
/// </summary>
public enum TrayStoreResult
{
    /// <summary>
    /// The item was added to the next available tray slot.
    /// </summary>
    Stored,

    /// <summary>
    /// No slot was available because the tray was full.
    /// </summary>
    Full,

    /// <summary>
    /// The same source item is already in the tray.
    /// </summary>
    AlreadyStored
}
