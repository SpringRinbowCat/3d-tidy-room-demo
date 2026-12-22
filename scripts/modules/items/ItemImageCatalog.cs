using Godot;
using DTidyRoom.Art;

namespace DTidyRoom.Items;

/// <summary>
/// Owns the item images shared by room-item visuals and tray slots.
/// </summary>
public sealed class ItemImageCatalog
{
    private const string ArtFolder = "res://assets/art/items/";
    private const int TextureSize = 256;

    private readonly Dictionary<string, Texture2D> _images;

    private ItemImageCatalog(Dictionary<string, Texture2D> images)
    {
        _images = images;
    }

    /// <summary>
    /// Loads the study-room images shared by the scene, orders, and tray.
    /// </summary>
    /// <returns>A catalog with one shared texture per item category.</returns>
    public static ItemImageCatalog CreateDefault()
    {
        var images = new Dictionary<string, Texture2D>(StringComparer.Ordinal)
        {
            ["book"] = ArtTexture.Load(ArtFolder + "textbook-teal-study.png", TextureSize),
            ["notebook"] = ArtTexture.Load(ArtFolder + "notebook-ochre-study.png", TextureSize),
            ["pen"] = ArtTexture.Load(ArtFolder + "fountain-pen-sage-study.png", TextureSize),
            ["mug"] = ArtTexture.Load(ArtFolder + "mug-lilac-study.png", TextureSize),
            ["folder"] = ArtTexture.Load(ArtFolder + "folder-terracotta-study.png", TextureSize)
        };

        return new ItemImageCatalog(images);
    }

    /// <summary>
    /// Returns the exact texture instance used by both the room-item and tray presenters.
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
