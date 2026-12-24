using Godot;
using DTidyRoom.Art;

namespace DTidyRoom.Items;

/// <summary>
/// Owns the item icons shared by orders, tray slots, and pickup animations.
/// </summary>
public sealed class ItemImageCatalog
{
    private const string ArtFolder = "res://assets/art/items/icons/";
    private static readonly string[] Categories =
    [
        "book", "notebook", "archive_box", "pen", "folder", "mug", "radio", "album", "tin",
        "parcel", "satchel", "landscape", "photo", "tape", "stamp", "ruler", "sticky", "phone",
        "clock", "case", "ribbon", "paint", "pillow", "shirt", "slippers", "sleep_mask", "socks"
    ];
    private const int TextureSize = 256;

    private readonly Dictionary<string, Texture2D> _images;

    private ItemImageCatalog(Dictionary<string, Texture2D> images)
    {
        _images = images;
    }

    /// <summary>
    /// Loads the room item icons used by the HUD.
    /// </summary>
    /// <returns>A catalog with one shared texture per item category.</returns>
    public static ItemImageCatalog CreateDefault()
    {
        var images = Categories.ToDictionary(id => id,
            id => ArtTexture.Load($"{ArtFolder}{id}.png", TextureSize), StringComparer.Ordinal);
        return new ItemImageCatalog(images);
    }

    /// <summary>
    /// Returns the shared HUD icon for a category.
    /// </summary>
    /// <param name="categoryId">The category whose image should be shown.</param>
    /// <returns>The shared texture stored for the category.</returns>
    public Texture2D GetImage(string categoryId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(categoryId);
        if (!_images.TryGetValue(categoryId, out Texture2D? image))
        {
            throw new KeyNotFoundException($"No shared item image was registered for '{categoryId}'.");
        }

        return image;
    }
}
