using DTidyRoom.Tray;
using Godot;

namespace TidyRoom.World;

public partial class RoomItem : StaticBody3D
{
    private static readonly Color CoveredTint = new(0.72f, 0.76f, 0.78f);

    public TrayItem Item { get; init; } = null!;
    public RoomItem? CoveredItem { get; init; }
    public RoomItem? BlockedBy { get; private set; }

    private Sprite3D _art = null!;
    private Image _pickMask = null!;
    private Vector2 _artSize;
    private Tween? _highlight;

    public void SetArt(Texture2D texture, Image pickMask, float imageSize)
    {
        Vector2 textureSize = texture.GetSize();
        float pixelSize = imageSize / Math.Max(textureSize.X, textureSize.Y);
        _artSize = textureSize * pixelSize;
        _pickMask = pickMask;

        if (CoveredItem is not null)
        {
            AddChild(new Sprite3D
            {
                Name = "StackShadow",
                Texture = texture,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps,
                PixelSize = pixelSize,
                Position = new Vector3(0.045f, -0.055f, -0.02f),
                Modulate = new Color(0.17f, 0.12f, 0.10f, 0.26f)
            });
        }

        _art = new Sprite3D
        {
            Name = "ItemArt",
            Texture = texture,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps,
            PixelSize = pixelSize
        };
        AddChild(_art);
        AddChild(new CollisionShape3D
        {
            Shape = new BoxShape3D { Size = new Vector3(_artSize.X, _artSize.Y, 0.04f) }
        });
    }

    public void SetBlocker(RoomItem? blocker)
    {
        BlockedBy = blocker;
        _art.Modulate = blocker is null ? Colors.White : CoveredTint;
    }

    public bool HitsArt(Vector3 position)
    {
        Vector3 local = ToLocal(position);
        Vector2 uv = new(local.X / _artSize.X + 0.5f, 0.5f - local.Y / _artSize.Y);
        if (uv.X < 0.0f || uv.X >= 1.0f || uv.Y < 0.0f || uv.Y >= 1.0f)
        {
            return false;
        }

        int x = (int)(uv.X * _pickMask.GetWidth());
        int y = (int)(uv.Y * _pickMask.GetHeight());
        return _pickMask.GetPixel(x, y).A >= 0.5f;
    }

    public void Highlight()
    {
        _highlight?.Kill();
        _art.Scale = Vector3.One * 1.12f;
        _highlight = CreateTween();
        _highlight.TweenProperty(_art, "scale", Vector3.One, 0.24)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
    }
}
