using DTidyRoom.Orders;
using DTidyRoom.Tray;
using Godot;

namespace TidyRoom.World;

// These values are stored in round checkpoints.
public enum RoomTheme { Study = 0, Bedroom = 1 }

/// <summary>
/// Hosts one authored level. The home preview uses its interior, then the round
/// activates the same scene's pickups. A used layout is replaced before replay.
/// </summary>
public partial class RoomStage : Node3D
{
    private const uint PickupLayer = 1u << 1;
    private const int SampleCount = 16;
    private static readonly Vector2[] SampleDirections = Enumerable.Range(0, SampleCount)
        .Select(i => Vector2.FromAngle(Mathf.Tau * i / SampleCount)).ToArray();

    private readonly Dictionary<string, RoomItem> _pickups = new(StringComparer.Ordinal);
    private Node3D _level = null!;
    private Node3D _items = null!;

    internal Node3D Interior => _level.GetNode<Node3D>("Interior");

    /// <inheritdoc />
    public override void _Ready()
    {
        BindLevel(GetNode<Node3D>("Level"));
    }

    internal bool PrepareLevel(string scenePath)
    {
        if (_level.SceneFilePath == scenePath && !_items.Visible)
        {
            return false;
        }

        var scene = GD.Load<PackedScene>(scenePath)
            ?? throw new InvalidOperationException($"Unable to load level '{scenePath}'.");
        var next = scene.Instantiate<Node3D>();
        RemoveChild(_level);
        _level.QueueFree();
        next.Name = "Level";
        AddChild(next);
        BindLevel(next);
        return true;
    }

    private void BindLevel(Node3D level)
    {
        _level = level;
        _items = level.GetNode<Node3D>("RoomItems");
        _items.Hide();
        _items.ProcessMode = ProcessModeEnum.Disabled;
        _pickups.Clear();
        foreach (RoomItem item in _items.GetChildren().OfType<RoomItem>())
        {
            if (string.IsNullOrWhiteSpace(item.ItemId) || !_pickups.TryAdd(item.ItemId, item))
            {
                throw new InvalidOperationException($"Missing or duplicate item ID on '{item.GetPath()}'.");
            }
        }
    }

    internal void ShowItems(IReadOnlyList<OrderProgress> orders, Tween? arrival = null)
    {
        var categories = orders.ToLookup(order => order.CategoryId);
        foreach (var group in categories)
        {
            int placed = _pickups.Values.Count(item => item.CategoryId == group.Key);
            int required = group.Sum(order => order.Quantity);
            if (placed != required)
            {
                throw new InvalidOperationException($"{_level.SceneFilePath} has {placed} '{group.Key}' items for {required} ordered.");
            }
        }

        foreach (RoomItem item in _pickups.Values)
        {
            var order = categories[item.CategoryId].FirstOrDefault()
                ?? throw new InvalidOperationException($"No order for '{item.CategoryId}' on '{item.GetPath()}'.");
            item.Activate(new TrayItem(item.ItemId, item.CategoryId, order.DisplayName), arrival);
        }

        foreach (RoomItem item in _pickups.Values)
        {
            item.BindSupport();
        }

        _items.ProcessMode = ProcessModeEnum.Inherit;
        _items.Show();
    }

    internal RoomItem? FindItem(string itemId) => _pickups.GetValueOrDefault(itemId);

    internal RoomItem? PickItem(Camera3D camera, Vector3 start, Vector3 end, bool isTouch, RoomItem? guidedItem)
    {
        var space = GetWorld3D().DirectSpaceState;
        using var ray = PhysicsRayQueryParameters3D.Create(start, end, PickupLayer);
        RoomItem? direct = RaycastPickup(space, ray);
        // A nearby upper item's tap margin must not steal the exposed tutorial target.
        if (direct != null && (direct == guidedItem || !direct.HasItemAbove))
        {
            return direct;
        }

        // Only an item resting on the direct hit may override it, within a narrower margin.
        float maxPadding = 0f;
        foreach (RoomItem item in _pickups.Values)
        {
            if (direct == null || item.IsAbove(direct))
            {
                maxPadding = Mathf.Max(maxPadding, item.PickPadding);
            }
        }

        if (maxPadding <= 0f)
        {
            return direct;
        }

        // Offset the original tap ray at its endpoint. This keeps the sampling rings
        // circular in viewport pixels, even if the tap waited for a tray slot.
        Basis basis = camera.GlobalBasis;
        float depth = (start - end).Dot(basis.Z);
        float pixelSize = 2f * depth * Mathf.Tan(Mathf.DegToRad(camera.Fov) * 0.5f)
            / camera.GetViewport().GetVisibleRect().Size.Y;
        float marginScale = (isTouch ? 1.5f : 1f) * (direct == null ? 1f : 0.4f);

        for (float radius = 2f; radius <= maxPadding; radius += 2f)
        {
            RoomItem? nearest = null;
            foreach (Vector2 direction in SampleDirections)
            {
                Vector3 offset = basis.X * direction.X + basis.Y * direction.Y;
                ray.To = end + offset * (radius * marginScale * pixelSize);
                RoomItem? candidate = RaycastPickup(space, ray);
                if (candidate == null || candidate.PickPadding < radius ||
                    (direct != null && !candidate.IsAbove(direct)))
                {
                    continue;
                }

                if (nearest == null || candidate.IsAbove(nearest))
                {
                    nearest = candidate;
                }
            }

            if (nearest != null)
            {
                return nearest;
            }
        }

        return direct;
    }

    private static RoomItem? RaycastPickup(PhysicsDirectSpaceState3D space, PhysicsRayQueryParameters3D ray)
    {
        using var hit = space.IntersectRay(ray);
        return hit.TryGetValue("collider", out Variant collider) && collider.AsGodotObject() is RoomItem item
            && item.IsVisibleInTree() ? item : null;
    }

    internal void RemoveItem(RoomItem item, bool animate)
    {
        item.ReleaseSupport(animate);
        _pickups.Remove(item.ItemId);
        _items.RemoveChild(item);
        item.QueueFree();
    }
}
