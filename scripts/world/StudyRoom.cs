using Godot;
using DTidyRoom.Items;
using DTidyRoom.Tray;

namespace TidyRoom.World;

public sealed record RoomStack(TrayItem Bottom, TrayItem? Top);

/// <summary>
/// Builds the study room and handles ray picking against its furniture and stacked items.
/// </summary>
public partial class StudyRoom : Node3D
{
    private const float ItemHeightAboveStep = 0.28f;

    private static readonly Color FloorColor = new("9c8067");
    private static readonly Color WallColor = new("d7c6ad");
    private static readonly Color WoodColor = new("8b6149");
    private static readonly Color WoodTrimColor = new("b98b67");

    private ItemImageCatalog? _itemImageCatalog;
    private readonly Node3D _items = new() { Name = "RoomItems" };
    private readonly Dictionary<string, Image> _pickMasks = new(StringComparer.Ordinal);
    private readonly GradientTexture2D _contactShadow = new()
    {
        Width = 64,
        Height = 64,
        Fill = GradientTexture2D.FillEnum.Radial,
        FillFrom = new Vector2(0.5f, 0.5f),
        FillTo = new Vector2(1.0f, 0.5f),
        Gradient = new Gradient { Colors = [new Color(0.20f, 0.12f, 0.07f, 0.32f), new Color(0.20f, 0.12f, 0.07f, 0.0f)] }
    };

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

    public override void _ExitTree()
    {
        foreach (Image mask in _pickMasks.Values)
        {
            mask.Dispose();
        }

        _pickMasks.Clear();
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

    public void ResetItems(IReadOnlyList<IReadOnlyList<RoomStack>> rows, Camera3D camera)
    {
        ItemImageCatalog itemImageCatalog = _itemImageCatalog
            ?? throw new InvalidOperationException("The study room requires the shared item-image catalog.");

        foreach (Node child in _items.GetChildren())
        {
            _items.RemoveChild(child);
            child.QueueFree();
        }

        Basis facingCamera = camera.GlobalBasis;
        for (int rowIndex = 0; rowIndex < rows.Count; rowIndex++)
        {
            IReadOnlyList<RoomStack> row = rows[rowIndex];
            for (int column = 0; column < row.Count; column++)
            {
                RoomStack stack = row[column];
                float x = (column - (row.Count - 1) / 2.0f) * 1.22f;
                float y = 0.46f + rowIndex * 0.60f + ItemHeightAboveStep;
                float z = 1.68f - rowIndex * 1.50f + (column % 2) * 0.13f;
                Vector3 position = new(x, y, z);
                RoomItem bottom = PlaceItem(stack.Bottom, position, facingCamera, itemImageCatalog);
                if (stack.Top is { } topItem)
                {
                    // Offset toward the camera while leaving part of the lower icon exposed.
                    Vector3 topOffset = facingCamera * new Vector3(0.20f, 0.09f, 0.28f);
                    RoomItem top = PlaceItem(topItem, position + topOffset, facingCamera, itemImageCatalog, bottom);
                    bottom.SetBlocker(top);
                }
            }
        }
    }

    public RoomItem GetItem(string itemId) => _items.GetNode<RoomItem>($"Item_{itemId}");

    public RoomItem? PickItem(Camera3D camera, Vector2 position)
    {
        Vector3 origin = camera.ProjectRayOrigin(position);
        Vector3 direction = camera.ProjectRayNormal(position);
        using PhysicsRayQueryParameters3D ray = PhysicsRayQueryParameters3D.Create(origin, origin + direction * camera.Far);
        var excluded = new Godot.Collections.Array<Rid>();
        PhysicsDirectSpaceState3D space = camera.GetWorld3D().DirectSpaceState;

        while (true)
        {
            var hit = space.IntersectRay(ray);
            if (!hit.TryGetValue("collider", out Variant collider) || collider.AsGodotObject() is not RoomItem item)
            {
                return null;
            }

            if (item.IsInsideTree() && item.HitsArt(hit["position"].AsVector3()))
            {
                return item;
            }

            excluded.Add(item.GetRid());
            ray.Exclude = excluded;
        }
    }

    public void RemoveItem(RoomItem item)
    {
        item.CoveredItem?.SetBlocker(null);
        _items.RemoveChild(item);
        item.QueueFree();
    }

    private RoomItem PlaceItem(TrayItem item, Vector3 position, Basis orientation, ItemImageCatalog itemImages, RoomItem? coveredItem = null)
    {
        var body = new RoomItem
        {
            Name = $"Item_{item.ItemId}",
            Item = item,
            CoveredItem = coveredItem,
            Position = position
        };
        _items.AddChild(body);
        body.GlobalBasis = orientation;

        Texture2D texture = itemImages.GetImage(item.CategoryId);
        if (!_pickMasks.TryGetValue(item.CategoryId, out Image? mask))
        {
            mask = texture.GetImage();
            mask.Resize(64, 64, Image.Interpolation.Bilinear);
            _pickMasks.Add(item.CategoryId, mask);
        }

        float imageSize = item.CategoryId switch
        {
            "mug" => 0.62f,
            "folder" => 0.70f,
            "notebook" or "pen" => 0.72f,
            _ => 0.78f
        };
        body.SetArt(texture, mask, imageSize);
        if (coveredItem is null)
        {
            var shadow = new Sprite3D
            {
                Name = "ContactShadow",
                Texture = _contactShadow,
                PixelSize = imageSize / _contactShadow.Width
            };
            body.AddChild(shadow);
            shadow.GlobalRotation = new Vector3(-Mathf.Pi / 2.0f, 0.0f, 0.0f);
            shadow.Scale = new Vector3(1.0f, 0.58f, 1.0f);
            shadow.GlobalPosition = body.GlobalPosition + new Vector3(0.0f, 0.005f - ItemHeightAboveStep, 0.0f);
        }

        return body;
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
