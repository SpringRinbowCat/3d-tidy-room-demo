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
    private WindowAspect? _windowAspect;
    private StudyAudio _audio = null!;
    private bool _handlingClose;
    private bool _closing;

    public override void _ExitTree()
    {
        if (_handlingClose)
        {
            GetTree().Root.CloseRequested -= CloseGame;
            GetTree().AutoAcceptQuit = true;
        }
        _windowAspect?.Dispose();
    }

    private async void CloseGame()
    {
        if (_closing) return;
        _closing = true;
        var tree = GetTree();
        try
        {
            var drain = _audio.DrainAsync();
            ProcessMode = ProcessModeEnum.Disabled;
            if (!await drain) GD.PushWarning("Audio shutdown timed out");
        }
        finally
        {
            tree.Quit();
        }
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        if (OperatingSystem.IsWindows() && DisplayServer.GetName() == "Windows" && !Engine.IsEmbeddedInEditor())
            _windowAspect = new WindowAspect(GetWindow());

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

        _audio = new StudyAudio { Name = "StudyAudio" };
        AddChild(_audio);
        settings.SoundRequested += _audio.Play;

        var round = new StudyRound { Name = "StudyRound" };
        AddChild(round);
        round.Start(camera, room, trayPanel, orderPanel, homePanel, settings, itemImages, _audio);

        // Only the standalone game owns the window. An embedded game (including
        // PlayChecks) must leave the host's close policy alone.
        var tree = GetTree();
        if (GetParent() == tree.Root && tree.AutoAcceptQuit)
        {
            _handlingClose = true;
            tree.AutoAcceptQuit = false;
            tree.Root.CloseRequested += CloseGame;
        }
    }
}
