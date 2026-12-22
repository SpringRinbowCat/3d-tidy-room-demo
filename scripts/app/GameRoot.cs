using Godot;
using DTidyRoom.Items;
using DTidyRoom.Orders;
using DTidyRoom.Presentation;
using TidyRoom.World;

namespace TidyRoom.App;

/// <summary>
/// Builds the first Godot .NET scene and connects its room, camera, and lighting.
/// </summary>
public partial class GameRoot : Node3D
{
    private const float CameraSize = 12.45f;

    /// <inheritdoc />
    public override void _Ready()
    {
        CreateEnvironment();
        Camera3D camera = CreateCamera();
        CreateLighting();
        ItemImageCatalog itemImages = ItemImageCatalog.CreateDefault();

        var room = new StudyRoom();
        room.ConfigureItemImages(itemImages);
        AddChild(room);

        var trayPanel = new TrayPanel();
        trayPanel.ConfigureItemImages(itemImages);
        AddChild(trayPanel);

        var orderPanel = new OrderPanel();
        AddChild(orderPanel);

        var round = new StudyRound();
        AddChild(round);
        round.Start(camera, room, trayPanel, orderPanel, itemImages);
    }

    private void CreateEnvironment()
    {
        var worldEnvironment = new WorldEnvironment
        {
            Name = "WorldEnvironment",
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = new Color("303c3b"),
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color("dce2db"),
                AmbientLightEnergy = 0.62f
            }
        };

        AddChild(worldEnvironment);
    }

    private Camera3D CreateCamera()
    {
        var camera = new Camera3D
        {
            Name = "Camera3D",
            Projection = Camera3D.ProjectionType.Orthogonal,
            Size = CameraSize,
            Position = new Vector3(7.5f, 9.5f, 11.5f)
        };

        AddChild(camera);
        camera.LookAt(new Vector3(0.0f, 1.0f, 0.0f), Vector3.Up);
        camera.Position += camera.Basis.Y * 0.58f;
        camera.MakeCurrent();
        return camera;
    }

    private void CreateLighting()
    {
        var keyLight = new DirectionalLight3D
        {
            Name = "KeyLight",
            Rotation = new Vector3(
                Mathf.DegToRad(-45.0f),
                Mathf.DegToRad(-30.0f),
                Mathf.DegToRad(22.5f)),
            LightColor = new Color("fff0dc"),
            LightEnergy = 0.60f,
            ShadowEnabled = true
        };

        AddChild(keyLight);

        AddChild(new DirectionalLight3D
        {
            Name = "CoolFill",
            Rotation = new Vector3(Mathf.DegToRad(-26.0f), Mathf.DegToRad(132.0f), 0.0f),
            LightColor = new Color("d4e6e5"),
            LightEnergy = 0.18f
        });
    }
}
