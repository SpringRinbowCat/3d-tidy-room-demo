using Godot;

namespace DTidyRoom.Items;

/// <summary>
/// Owns the item images shared by room-item visuals and tray slots.
/// </summary>
public sealed class ItemImageCatalog
{
    private const string TextbookImagePath = "res://assets/art/items/textbook-placeholder.png";

    private readonly Dictionary<string, Texture2D> _images;

    private ItemImageCatalog(Dictionary<string, Texture2D> images)
    {
        _images = images;
    }

    /// <summary>
    /// Creates the placeholder study-room item images used during gameplay development.
    /// </summary>
    /// <returns>A catalog with one shared texture per item category.</returns>
    public static ItemImageCatalog CreateDefault()
    {
        var images = new Dictionary<string, Texture2D>(StringComparer.Ordinal)
        {
            ["book"] = LoadTextbookImage(),
            ["notebook"] = CreateNotebookImage(),
            ["pen"] = CreatePenImage(),
            ["mug"] = CreateMugImage(),
            ["folder"] = CreateFolderImage()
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

    private static Texture2D LoadTextbookImage()
    {
        if (ResourceLoader.Exists(TextbookImagePath))
        {
            return GD.Load<Texture2D>(TextbookImagePath);
        }

        // Running the demo directly may skip Godot's editor import step.
        using Image image = Image.LoadFromFile(TextbookImagePath);
        return CreateTexture(image);
    }

    private static Texture2D CreateNotebookImage()
    {
        Image image = CreateBlankImage();
        image.FillRect(new Rect2I(11, 10, 42, 44), new Color("9a6746"));
        image.FillRect(new Rect2I(20, 14, 29, 36), new Color("f3eadd"));
        for (int line = 0; line < 4; line++)
        {
            image.FillRect(new Rect2I(25, 21 + line * 7, 19, 2), new Color("9cb0ad"));
        }

        return CreateTexture(image);
    }

    private static Texture2D CreatePenImage()
    {
        Image image = CreateBlankImage();
        DrawThickLine(image, new Vector2I(15, 50), new Vector2I(49, 16), 7, new Color("586b50"));
        DrawThickLine(image, new Vector2I(20, 45), new Vector2I(45, 20), 2, new Color("dbe4cc"));
        image.FillRect(new Rect2I(45, 13, 8, 8), new Color("c99259"));
        return CreateTexture(image);
    }

    private static Texture2D CreateMugImage()
    {
        Image image = CreateBlankImage();
        FillEllipse(image, 19, 16, 27, 34, new Color("795d7d"));
        FillEllipse(image, 44, 23, 16, 21, new Color("795d7d"));
        FillEllipse(image, 48, 27, 8, 13, new Color("f7f3e9"));
        FillEllipse(image, 22, 14, 21, 7, new Color("f1e9de"));
        return CreateTexture(image);
    }

    private static Texture2D CreateFolderImage()
    {
        Image image = CreateBlankImage();
        image.FillRect(new Rect2I(10, 19, 44, 35), new Color("924d44"));
        image.FillRect(new Rect2I(14, 14, 23, 8), new Color("b96758"));
        image.FillRect(new Rect2I(16, 26, 31, 3), new Color("ead5bd"));
        return CreateTexture(image);
    }

    private static Image CreateBlankImage()
    {
        Image image = Image.CreateEmpty(64, 64, false, Image.Format.Rgba8);
        image.Fill(Colors.Transparent);
        return image;
    }

    private static Texture2D CreateTexture(Image image)
    {
        return ImageTexture.CreateFromImage(image);
    }

    private static void FillEllipse(Image image, int left, int top, int width, int height, Color color)
    {
        float radiusX = width * 0.5f;
        float radiusY = height * 0.5f;
        for (int y = top; y < top + height; y++)
        {
            for (int x = left; x < left + width; x++)
            {
                float normalizedX = (x - left - radiusX) / radiusX;
                float normalizedY = (y - top - radiusY) / radiusY;
                if (normalizedX * normalizedX + normalizedY * normalizedY <= 1.0f)
                {
                    image.SetPixel(x, y, color);
                }
            }
        }
    }

    private static void DrawThickLine(Image image, Vector2I start, Vector2I end, int width, Color color)
    {
        int steps = Math.Max(Math.Abs(end.X - start.X), Math.Abs(end.Y - start.Y));
        for (int step = 0; step <= steps; step++)
        {
            float progress = steps == 0 ? 0.0f : (float)step / steps;
            int centerX = Mathf.RoundToInt(Mathf.Lerp(start.X, end.X, progress));
            int centerY = Mathf.RoundToInt(Mathf.Lerp(start.Y, end.Y, progress));
            int radius = width / 2;
            image.FillRect(new Rect2I(centerX - radius, centerY - radius, width, width), color);
        }
    }
}
