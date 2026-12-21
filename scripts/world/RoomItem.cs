using DTidyRoom.Tray;
using Godot;

namespace TidyRoom.World;

public partial class RoomItem : StaticBody3D
{
    public TrayItem Item { get; init; } = null!;
}
