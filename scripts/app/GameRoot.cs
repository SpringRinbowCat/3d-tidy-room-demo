using Godot;
using DTidyRoom.Items;
using DTidyRoom.Tray;
using TidyRoom.World;

namespace TidyRoom.App;

/// <summary>
/// Builds the first Godot .NET scene and connects its room, camera, and lighting.
/// </summary>
public partial class GameRoot : Node3D
{
    private const float CameraSize = 12.0f;

    /// <inheritdoc />
    public override void _Ready()
    {
        CreateEnvironment();
        CreateCamera();
        CreateLighting();
        ItemImageCatalog itemImages = ItemImageCatalog.CreateDefault();

        var room = new StudyRoom();
        room.ConfigureItemImages(itemImages);
        AddChild(room);

        var trayDebugPanel = new TrayDebugPanel();
        trayDebugPanel.ConfigureItemImages(itemImages);
        AddChild(trayDebugPanel);
    }

    private void CreateEnvironment()
    {
        var worldEnvironment = new WorldEnvironment
        {
            Name = "WorldEnvironment",
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = new Color("243238"),
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color("c5d1d4"),
                AmbientLightEnergy = 0.8f
            }
        };

        AddChild(worldEnvironment);
    }

    private void CreateCamera()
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
        camera.MakeCurrent();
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
            LightColor = new Color("ffe0ad"),
            LightEnergy = 1.1f,
            ShadowEnabled = true
        };

        AddChild(keyLight);
    }
}
