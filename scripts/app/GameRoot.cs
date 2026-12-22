using DTidyRoom.Items;
using DTidyRoom.Orders;
using DTidyRoom.Presentation;
using Godot;
using TidyRoom.World;

namespace TidyRoom.App;

/// <summary>
/// Connects the authored camera and room stage to the game UI, audio and round flow.
/// </summary>
public partial class GameRoot : Node3D
{
    /// <inheritdoc />
    public override void _Ready()
    {
        var camera = GetNode<Camera3D>("Camera3D");
        var room = GetNode<RoomStage>("RoomStage");
        ItemImageCatalog itemImages = ItemImageCatalog.CreateDefault();

        var trayPanel = new TrayPanel();
        trayPanel.ConfigureItemImages(itemImages);
        AddChild(trayPanel);

        var orderPanel = new OrderPanel();
        AddChild(orderPanel);

        var homePanel = new HomePanel { Name = "HomePanel" };
        AddChild(homePanel);

        var settings = new SettingsPanel { Name = "SettingsPanel" };
        AddChild(settings);

        var audio = new StudyAudio { Name = "StudyAudio" };
        AddChild(audio);

        var round = new StudyRound { Name = "StudyRound" };
        AddChild(round);
        round.Start(camera, room, trayPanel, orderPanel, homePanel, settings, itemImages, audio);
    }
}
