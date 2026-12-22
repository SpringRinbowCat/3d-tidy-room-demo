using Godot;
using DTidyRoom.Art;
using DTidyRoom.Items;
using DTidyRoom.Tray;

namespace TidyRoom.World;

public sealed record RoomStack(TrayItem Bottom, TrayItem? Top);

/// <summary>
/// Builds the study room and handles ray picking against its furniture and stacked items.
/// </summary>
public partial class StudyRoom : Node3D
{
    private const string ArtFolder = "res://assets/art/study-room/";
    private const float FloorSurfaceHeight = -0.039f;
    private const float ItemHeightAboveStep = 0.28f;
    private static readonly Color FloorColor = new("96633d");
    private static readonly Color WallColor = new("e2caa8");
    private static readonly Color WoodColor = new("98643d");
    private static readonly Color WoodTrimColor = new("ba8853");

    private enum Finish { Plain, Wood, Matte }

    private readonly Node3D _items = new() { Name = "RoomItems" };
    private readonly Dictionary<(Color Tint, Finish Finish), ShaderMaterial> _finishes = new();
    private Shader _surfaceShader = null!;
    private ItemImageCatalog? _itemImageCatalog;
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
        _surfaceShader = GD.Load<Shader>(ArtFolder + "study_surface.gdshader");
        CreateFloorAndWalls();
        CreateBookshelf();
        CreateWindow();
        CreateFloorLamp();
        CreateDisplaySteps();
        CreateWallPrint();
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
        AddBox(new Vector3(0.0f, -0.28f, 0.0f), new Vector3(12.0f, 0.45f, 9.0f), FloorColor, bevel: 0.11f, finish: Finish.Wood);
        Color[] planks = [new("bc8c5d"), new("ae7b50"), new("b88656"), new("b48353"), new("c29264")];
        for (int index = 0; index < 18; index++)
        {
            float z = -4.25f + index * 0.5f;
            AddBox(new Vector3(0.0f, FloorSurfaceHeight - 0.01f, z), new Vector3(11.94f, 0.02f, 0.49f), planks[index % planks.Length],
                collidable: false, bevel: 0.008f, finish: Finish.Wood);
        }

        AddBox(new Vector3(0.0f, 2.28f, -4.55f), new Vector3(12.0f, 4.75f, 0.24f), WallColor,
            bevel: 0.055f, finish: Finish.Matte, castShadow: false);
        AddBox(new Vector3(-5.9f, 2.28f, 0.0f), new Vector3(0.24f, 4.75f, 9.0f), WallColor,
            bevel: 0.055f, finish: Finish.Matte, castShadow: false);

        var panelGroove = new Color("858967");
        var wallPanel = new Color("a0a481");
        AddBox(new Vector3(0.0f, 0.64f, -4.42f), new Vector3(11.86f, 1.30f, 0.05f), panelGroove, collidable: false, castShadow: false);
        AddBox(new Vector3(-5.77f, 0.64f, 0.0f), new Vector3(0.05f, 1.30f, 8.82f), panelGroove, collidable: false, castShadow: false);
        for (int panel = 0; panel < 20; panel++)
        {
            float x = -5.63f + panel * 0.592f;
            AddBox(new Vector3(x, 0.65f, -4.397f), new Vector3(0.58f, 1.30f, 0.02f), wallPanel,
                collidable: false, bevel: 0.007f, finish: Finish.Matte, castShadow: false);
        }
        for (int panel = 0; panel < 15; panel++)
        {
            float z = -4.12f + panel * 0.588f;
            AddBox(new Vector3(-5.747f, 0.65f, z), new Vector3(0.02f, 1.30f, 0.575f), wallPanel,
                collidable: false, bevel: 0.007f, finish: Finish.Matte, castShadow: false);
        }
        AddBox(new Vector3(0.0f, 1.31f, -4.36f), new Vector3(11.88f, 0.10f, 0.10f), WoodTrimColor,
            collidable: false, bevel: 0.025f, finish: Finish.Wood);
        AddBox(new Vector3(-5.72f, 1.31f, 0.0f), new Vector3(0.10f, 0.10f, 8.84f), WoodTrimColor,
            collidable: false, bevel: 0.025f, finish: Finish.Wood);

        AddBox(new Vector3(0.0f, 0.025f, 0.0f), new Vector3(8.65f, 0.11f, 5.9f), new Color("667252"),
            bevel: 0.05f, finish: Finish.Matte);
        AddBox(new Vector3(0.0f, 0.079f, 0.0f), new Vector3(8.32f, 0.015f, 5.57f), new Color("999b71"),
            collidable: false, bevel: 0.006f, finish: Finish.Matte);
    }

    private void CreateBookshelf()
    {
        AddBox(new Vector3(-4.35f, 1.78f, -3.92f), new Vector3(2.18f, 3.56f, 0.34f), new Color("795135"), bevel: 0.055f, finish: Finish.Wood);
        foreach (float sideX in new[] { -5.43f, -3.27f })
        {
            AddBox(new Vector3(sideX, 1.78f, -3.63f), new Vector3(0.18f, 3.56f, 0.69f), WoodTrimColor, bevel: 0.045f, finish: Finish.Wood);
        }
        AddBox(new Vector3(-4.35f, 3.61f, -3.64f), new Vector3(2.35f, 0.17f, 0.76f), WoodTrimColor, bevel: 0.06f, finish: Finish.Wood);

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
            AddBox(new Vector3(-4.35f, shelfHeight, -3.62f), new Vector3(2.2f, 0.105f, 0.54f), WoodTrimColor, bevel: 0.03f, finish: Finish.Wood);

            for (int bookNumber = 0; bookNumber < 5; bookNumber++)
            {
                int colorIndex = (shelfNumber * 7 + bookNumber * 3) % bookColors.Length;
                float bookX = -5.05f + bookNumber * 0.31f;
                float bookHeight = 0.40f + ((bookNumber + shelfNumber) % 3) * 0.09f;
                AddBox(
                    new Vector3(bookX, shelfHeight + bookHeight * 0.5f, -3.55f),
                    new Vector3(0.25f, bookHeight, 0.27f),
                    bookColors[colorIndex], bevel: 0.035f, finish: Finish.Matte);
            }
        }
    }

    private void CreateWindow()
    {
        var frame = new Color("efe4d0");
        Texture2D garden = ArtTexture.Load(ArtFolder + "sunlit-garden.png", 384);
        AddBox(new Vector3(-5.75f, 3.05f, -1.9f), new Vector3(0.15f, 2.48f, 2.68f), frame, bevel: 0.055f);
        AddChild(new MeshInstance3D
        {
            Name = "GardenWindow",
            Mesh = new QuadMesh { Size = new Vector2(2.40f, 2.20f) },
            Position = new Vector3(-5.669f, 3.05f, -1.9f),
            Rotation = new Vector3(0.0f, Mathf.Pi / 2.0f, 0.0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoTexture = garden,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps
            }
        });
        AddBox(new Vector3(-5.63f, 3.05f, -1.9f), new Vector3(0.10f, 2.27f, 0.10f), frame, bevel: 0.022f);
        AddBox(new Vector3(-5.63f, 3.05f, -1.9f), new Vector3(0.10f, 0.10f, 2.45f), frame, bevel: 0.022f);
        AddBox(new Vector3(-5.60f, 1.83f, -1.9f), new Vector3(0.31f, 0.12f, 2.78f), WoodTrimColor, bevel: 0.045f, finish: Finish.Wood);
        var sunlight = new ShaderMaterial { Shader = GD.Load<Shader>(ArtFolder + "window_sunlight.gdshader") };
        sunlight.SetShaderParameter("foliage", garden);
        AddChild(new MeshInstance3D
        {
            Name = "WindowSunlight",
            Mesh = new PlaneMesh { Size = new Vector2(2.3f, 4.5f) },
            Position = new Vector3(-4.55f, FloorSurfaceHeight + 0.007f, -0.62f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = sunlight
        });
    }

    private void CreateFloorLamp()
    {
        Vector3 lampPosition = new(-4.92f, FloorSurfaceHeight, -1.25f);
        AddCylinder(lampPosition + Vector3.Up * 0.065f, 0.35f, 0.13f, new Color("794b2d"), topRadius: 0.33f);
        AddCylinder(lampPosition + Vector3.Up * 0.144f, 0.33f, 0.035f, new Color("9d683c"), topRadius: 0.29f);
        AddCylinder(lampPosition + Vector3.Up * 0.98f, 0.052f, 1.78f, new Color("ad7840"));

        MeshInstance3D shade = AddCylinder(lampPosition + Vector3.Up * 1.89f, 0.43f, 0.51f, new Color("e7c695"), topRadius: 0.23f);
        shade.Name = "FloorLampShade";
        var shadeMaterial = (StandardMaterial3D)shade.MaterialOverride;
        shadeMaterial.EmissionEnabled = true;
        shadeMaterial.Emission = new Color("ffcf81");
        shadeMaterial.EmissionEnergyMultiplier = 0.50f;
        MeshInstance3D rim = AddCylinder(lampPosition + Vector3.Up * 2.15f, 0.237f, 0.025f, new Color("f9e0b4"), topRadius: 0.22f);
        var rimMaterial = (StandardMaterial3D)rim.MaterialOverride;
        rimMaterial.EmissionEnabled = true;
        rimMaterial.Emission = new Color("ffe2a9");
        rimMaterial.EmissionEnergyMultiplier = 0.72f;

        AddChild(new OmniLight3D
        {
            Name = "FloorLampLight",
            Position = lampPosition + new Vector3(0.10f, 1.45f, 0.0f),
            LightColor = new Color("ffc77c"),
            LightEnergy = 0.48f,
            LightSpecular = 0.0f,
            ShadowEnabled = true,
            ShadowOpacity = 0.44f,
            ShadowNormalBias = 0.12f,
            ShadowBlur = 1.25f,
            OmniRange = 2.55f,
            OmniAttenuation = 1.25f
        });
    }

    private void CreateDisplaySteps()
    {
        Color[] rowColors = [new Color("cd9a65"), new Color("c99763"), new Color("c58f5b")];
        float[] rowDepths = [1.5f, 0.0f, -1.5f];
        float[] rowHeights = [0.45f, 1.05f, 1.65f];

        for (int row = 0; row < rowDepths.Length; row++)
        {
            float depth = rowDepths[row];
            float height = rowHeights[row];
            AddBox(new Vector3(0.0f, height - 0.12f, depth), new Vector3(8.0f, 0.26f, 1.52f), rowColors[row],
                bevel: 0.105f, finish: Finish.Wood);
            AddBox(new Vector3(0.0f, (0.085f + height - 0.23f) / 2.0f, depth), new Vector3(7.65f, height - 0.315f, 1.22f),
                new Color("8b8260"), collidable: false, bevel: 0.055f, finish: Finish.Matte);
        }
    }

    private void CreateWallPrint()
    {
        Vector3 center = new(2.45f, 3.36f, -4.36f);
        AddBox(center, new Vector3(1.73f, 2.11f, 0.11f), WoodColor, collidable: false, bevel: 0.045f, finish: Finish.Wood);
        AddBox(center + new Vector3(0.0f, 0.0f, 0.06f), new Vector3(1.57f, 1.95f, 0.035f), new Color("eee2cb"), collidable: false, bevel: 0.012f);
        AddChild(new MeshInstance3D
        {
            Name = "BotanicalPrint",
            Mesh = new QuadMesh { Size = new Vector2(1.42f, 1.78f) },
            Position = center + new Vector3(0.0f, 0.0f, 0.08f),
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoTexture = ArtTexture.Load(ArtFolder + "botanical-print.png", 384),
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Roughness = 1.0f,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps
            }
        });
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

    private void AddBox(Vector3 position, Vector3 size, Color color, bool collidable = true,
        float bevel = 0.0f, Finish finish = Finish.Plain, bool castShadow = true)
    {
        var meshInstance = new MeshInstance3D
        {
            Position = position,
            Mesh = bevel > 0.0f ? RoundedBox.Create(size, bevel) : new BoxMesh { Size = size },
            MaterialOverride = finish == Finish.Plain ? CreateMaterial(color) : GetSurfaceMaterial(color, finish),
            CastShadow = castShadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
        };

        AddChild(meshInstance);
        if (collidable)
        {
            AddCollision(meshInstance, new BoxShape3D { Size = size });
        }
    }

    private MeshInstance3D AddCylinder(Vector3 position, float radius, float height, Color color, float? topRadius = null)
    {
        var meshInstance = new MeshInstance3D
        {
            Position = position,
            Mesh = new CylinderMesh
            {
                TopRadius = topRadius ?? radius,
                BottomRadius = radius,
                Height = height,
                RadialSegments = 36
            },
            MaterialOverride = CreateMaterial(color)
        };

        AddChild(meshInstance);
        AddCollision(meshInstance, new CylinderShape3D { Radius = radius, Height = height });
        return meshInstance;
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

    private ShaderMaterial GetSurfaceMaterial(Color color, Finish finish)
    {
        if (!_finishes.TryGetValue((color, finish), out ShaderMaterial? material))
        {
            material = new ShaderMaterial { Shader = _surfaceShader };
            material.SetShaderParameter("tint", color);
            material.SetShaderParameter("finish", (int)finish);
            _finishes.Add((color, finish), material);
        }

        return material;
    }
}
