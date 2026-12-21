using Godot;
using DTidyRoom.Items;
using DTidyRoom.Tray;

namespace TidyRoom.World;

/// <summary>
/// Creates the reusable study-room shell used by the game's 3D presentation.
/// </summary>
public partial class StudyRoom : Node3D
{
    private const float ItemImageSize = 0.78f;

    private static readonly Color FloorColor = new("9c8067");
    private static readonly Color WallColor = new("d7c6ad");
    private static readonly Color WoodColor = new("8b6149");
    private static readonly Color WoodTrimColor = new("b98b67");

    private ItemImageCatalog? _itemImageCatalog;
    private readonly Node3D _items = new() { Name = "RoomItems" };

    /// <summary>
    /// Configures the shared textures used for room-item images before the scene enters the tree.
    /// </summary>
    /// <param name="itemImageCatalog">The shared item-image catalog.</param>
    public void ConfigureItemImages(ItemImageCatalog itemImageCatalog)
    {
        ArgumentNullException.ThrowIfNull(itemImageCatalog);
        if (IsInsideTree())
        {
            throw new InvalidOperationException("Item images must be configured before adding the room to the scene tree.");
        }

        _itemImageCatalog = itemImageCatalog;
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        CreateFloorAndWalls();
        CreateBookshelf();
        CreateWindowAndLamp();
        CreateDisplaySteps();
        AddChild(_items);
    }

    private void CreateFloorAndWalls()
    {
        AddBox(new Vector3(0.0f, -0.28f, 0.0f), new Vector3(12.0f, 0.45f, 9.0f), FloorColor);
        AddBox(new Vector3(0.0f, 2.9f, -4.55f), new Vector3(12.0f, 6.0f, 0.24f), WallColor);
        AddBox(new Vector3(-5.9f, 2.8f, 0.0f), new Vector3(0.24f, 6.0f, 9.0f), new Color("cbb79e"));
        AddBox(new Vector3(0.0f, 0.03f, 0.0f), new Vector3(8.5f, 0.12f, 5.7f), new Color("d0b68f"));
        AddBox(new Vector3(0.0f, 0.1f, 2.89f), new Vector3(8.8f, 0.08f, 0.08f), WoodTrimColor);
    }

    private void CreateBookshelf()
    {
        AddBox(new Vector3(-4.35f, 1.55f, -3.92f), new Vector3(2.15f, 3.1f, 0.42f), WoodColor);

        Color[] bookColors =
        [
            new Color("7694a2"),
            new Color("c48364"),
            new Color("d0a66e"),
            new Color("84936e"),
            new Color("a87a87"),
            new Color("ead4a8")
        ];

        for (int shelfNumber = 0; shelfNumber < 4; shelfNumber++)
        {
            float shelfHeight = 0.52f + shelfNumber * 0.8f;
            AddBox(new Vector3(-4.35f, shelfHeight, -3.62f), new Vector3(2.2f, 0.105f, 0.54f), WoodTrimColor);

            for (int bookNumber = 0; bookNumber < 5; bookNumber++)
            {
                int colorIndex = (shelfNumber * 7 + bookNumber * 3) % bookColors.Length;
                float bookX = -5.05f + bookNumber * 0.31f;
                float bookHeight = 0.47f + ((bookNumber + shelfNumber) % 3) * 0.11f;
                AddBox(
                    new Vector3(bookX, shelfHeight + bookHeight * 0.5f, -3.55f),
                    new Vector3(0.25f, bookHeight, 0.27f),
                    bookColors[colorIndex]);
            }
        }
    }

    private void CreateWindowAndLamp()
    {
        AddBox(new Vector3(-5.72f, 3.05f, -1.9f), new Vector3(0.1f, 2.3f, 2.5f), new Color("b9ced1"));
        AddBox(new Vector3(-5.65f, 3.05f, -1.9f), new Vector3(0.15f, 2.5f, 0.09f), new Color("efe5d5"));
        AddBox(new Vector3(-5.65f, 3.05f, -1.9f), new Vector3(0.15f, 0.09f, 2.6f), new Color("efe5d5"));
        AddBox(new Vector3(-5.52f, 0.25f, -2.1f), new Vector3(0.68f, 0.12f, 0.7f), WoodTrimColor);
        AddCylinder(new Vector3(-5.52f, 0.75f, -2.1f), 0.055f, 0.92f, WoodTrimColor);
        AddCylinder(new Vector3(-5.52f, 1.2f, -2.1f), 0.31f, 0.24f, new Color("e4c494"));
    }

    private void CreateDisplaySteps()
    {
        Color[] rowColors = [new Color("c89a6f"), new Color("bd8d66"), new Color("b58460")];
        float[] rowDepths = [1.5f, 0.0f, -1.5f];
        float[] rowHeights = [0.45f, 1.05f, 1.65f];

        for (int row = 0; row < rowDepths.Length; row++)
        {
            float depth = rowDepths[row];
            float height = rowHeights[row];
            AddBox(new Vector3(0.0f, height - 0.12f, depth), new Vector3(8.0f, 0.26f, 1.52f), rowColors[row]);
            AddBox(new Vector3(0.0f, height - 0.29f, depth), new Vector3(7.65f, 0.18f, 1.22f), WoodColor);
        }
    }

    public void ResetItems(IReadOnlyList<TrayItem> items, Camera3D camera)
    {
        ItemImageCatalog itemImageCatalog = _itemImageCatalog
            ?? throw new InvalidOperationException("The study room requires the shared item-image catalog.");

        foreach (Node child in _items.GetChildren())
        {
            _items.RemoveChild(child);
            child.QueueFree();
        }

        const int itemsPerRow = 7;
        for (int index = 0; index < items.Count; index++)
        {
            TrayItem item = items[index];
            int row = index / itemsPerRow;
            int column = index % itemsPerRow;
            int rowItemCount = Math.Min(itemsPerRow, items.Count - row * itemsPerRow);
            float x = (column - (rowItemCount - 1) / 2.0f) * 1.05f;
            float y = 0.79f + row * 0.60f;
            float z = 1.68f - row * 1.50f + (column % 2) * 0.13f;
            var body = new RoomItem
            {
                Name = $"Item_{item.ItemId}",
                Item = item,
                Position = new Vector3(x, y, z)
            };
            _items.AddChild(body);
            body.GlobalBasis = camera.GlobalBasis;

            Texture2D texture = itemImageCatalog.GetImage(item.CategoryId);
            body.AddChild(new Sprite3D
            {
                Texture = texture,
                PixelSize = ItemImageSize / Math.Max(texture.GetWidth(), texture.GetHeight())
            });
            body.AddChild(new CollisionShape3D
            {
                Shape = new BoxShape3D { Size = new Vector3(0.66f, 0.66f, 0.06f) }
            });
        }
    }

    public void RemoveItem(RoomItem item)
    {
        _items.RemoveChild(item);
        item.QueueFree();
    }

    private void AddBox(Vector3 position, Vector3 size, Color color)
    {
        var meshInstance = new MeshInstance3D
        {
            Position = position,
            Mesh = new BoxMesh { Size = size },
            MaterialOverride = CreateMaterial(color)
        };

        AddChild(meshInstance);
        AddCollision(meshInstance, new BoxShape3D { Size = size });
    }

    private void AddCylinder(Vector3 position, float radius, float height, Color color)
    {
        var meshInstance = new MeshInstance3D
        {
            Position = position,
            Mesh = new CylinderMesh
            {
                TopRadius = radius,
                BottomRadius = radius,
                Height = height,
                RadialSegments = 20
            },
            MaterialOverride = CreateMaterial(color)
        };

        AddChild(meshInstance);
        AddCollision(meshInstance, new CylinderShape3D { Radius = radius, Height = height });
    }

    private static void AddCollision(Node3D furniture, Shape3D shape)
    {
        var body = new StaticBody3D();
        furniture.AddChild(body);
        body.AddChild(new CollisionShape3D { Shape = shape });
    }

    private static StandardMaterial3D CreateMaterial(Color color)
    {
        return new StandardMaterial3D
        {
            AlbedoColor = color,
            Roughness = 0.75f
        };
    }
}
