using Godot;
using DTidyRoom.Art;

namespace DTidyRoom.Items;

/// <summary>
/// Owns the item icons shared by orders, tray slots, and pickup animations.
/// </summary>
public sealed class ItemImageCatalog
{
    private const string ArtFolder = "res://assets/art/items/";
    private const string BedroomArt = "res://assets/art/bedroom/items/";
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
        var images = new Dictionary<string, Texture2D>(StringComparer.Ordinal)
        {
            ["radio"] = ArtTexture.Load(ArtFolder + "radio.svg", TextureSize),
            ["album"] = ArtTexture.Load(ArtFolder + "album.svg", TextureSize),
            ["tin"] = ArtTexture.Load(ArtFolder + "tin.svg", TextureSize),
            ["parcel"] = ArtTexture.Load(ArtFolder + "parcel.svg", TextureSize),
            ["satchel"] = ArtTexture.Load(ArtFolder + "satchel.svg", TextureSize),
            ["landscape"] = ArtTexture.Load(ArtFolder + "landscape.svg", TextureSize),
            ["photo"] = ArtTexture.Load(ArtFolder + "photo.svg", TextureSize),
            ["tape"] = ArtTexture.Load(ArtFolder + "tape.svg", TextureSize),
            ["stamp"] = ArtTexture.Load(ArtFolder + "stamp.svg", TextureSize),
            ["ruler"] = ArtTexture.Load(ArtFolder + "ruler.svg", TextureSize),
            ["sticky"] = ArtTexture.Load(ArtFolder + "sticky.svg", TextureSize),
            ["phone"] = ArtTexture.Load(ArtFolder + "phone.svg", TextureSize),
            ["clock"] = ArtTexture.Load(ArtFolder + "clock.svg", TextureSize),
            ["case"] = ArtTexture.Load(ArtFolder + "case.svg", TextureSize),
            ["ribbon"] = ArtTexture.Load(ArtFolder + "ribbon.svg", TextureSize),
            ["paint"] = ArtTexture.Load(ArtFolder + "paint.svg", TextureSize),
            ["book"] = ArtTexture.Load(ArtFolder + "textbook-teal-study.png", TextureSize),
            ["notebook"] = ArtTexture.Load(ArtFolder + "notebook-ochre-study.png", TextureSize),
            ["pen"] = ArtTexture.Load(ArtFolder + "fountain-pen-sage-study.png", TextureSize),
            ["mug"] = ArtTexture.Load(ArtFolder + "mug-lilac-study.png", TextureSize),
            ["folder"] = ArtTexture.Load(ArtFolder + "folder-terracotta-study.png", TextureSize),
            ["archive_box"] = ArtTexture.Load(ArtFolder + "archive-box.png", TextureSize),
            ["pillow"] = ArtTexture.Load(BedroomArt + "pillow.png", TextureSize),
            ["shirt"] = ArtTexture.Load(BedroomArt + "shirt.png", TextureSize),
            ["slippers"] = ArtTexture.Load(BedroomArt + "slippers.png", TextureSize),
            ["sleep_mask"] = ArtTexture.Load(BedroomArt + "sleep-mask.png", TextureSize),
            ["socks"] = ArtTexture.Load(BedroomArt + "rolled-socks.png", TextureSize)
        };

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
