using Godot;

namespace DTidyRoom.Art;

internal static class ArtTexture
{
    public static Texture2D Load(string path, int maxSize)
    {
        // Only the resized texture is retained. Do not put the short-lived source
        // in the shared resource cache while Godot is releasing its C# handle.
        using Texture2D? imported = ResourceLoader.Exists(path, "Texture2D")
            ? ResourceLoader.Load<Texture2D>(path, "Texture2D", ResourceLoader.CacheMode.Ignore)
            : null;
        using Image image = imported?.GetImage() ?? Image.LoadFromFile(path);
        if (image.IsEmpty() || (image.IsCompressed() && image.Decompress() != Error.Ok))
        {
            throw new InvalidOperationException($"Could not decode artwork at '{path}'.");
        }

        int edge = Math.Max(image.GetWidth(), image.GetHeight());
        if (edge > maxSize)
        {
            float scale = (float)maxSize / edge;
            image.Resize(Mathf.RoundToInt(image.GetWidth() * scale), Mathf.RoundToInt(image.GetHeight() * scale), Image.Interpolation.Lanczos);
        }

        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }
}
