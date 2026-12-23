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

    internal bool NeedsUncovering(OrderQueue orders)
    {
        bool covered = false;
        foreach (RoomItem item in _pickups.Values)
        {
            if (orders.FindSlot(item.CategoryId) < 0) continue;
            if (!item.IsConcealed) return false;
            covered = true;
        }
        return covered;
    }

    internal RoomItem? PickItem(Camera3D camera, Vector2 point, bool isTouch)
    {
        float step = isTouch ? 1.5f : 1f;
        Vector3 start = camera.ProjectRayOrigin(point);
        Vector3 end = start + camera.ProjectRayNormal(point) * camera.Far;
        float maxPadding = 0;
        foreach (RoomItem item in _pickups.Values)
            if (!item.IsConcealed) maxPadding = Math.Max(maxPadding, item.PickPadding);

        // Reject distant models once, before sampling the individual triangles.
        float margin = camera.ProjectPosition(point, camera.Far)
            .DistanceTo(camera.ProjectPosition(point + Vector2.Right * (maxPadding * step), camera.Far));
        var candidates = new List<RoomItem>();
        foreach (RoomItem item in _pickups.Values)
            if (!item.IsConcealed && item.IsVisibleInTree() && item.VisualBounds.Grow(margin).IntersectsSegment(start, end))
                candidates.Add(item);
        if (candidates.Count == 0) return null;
        RoomItem? direct = HitAt(point);
        if (direct != null) return direct;

        // Probe narrow seams before expanding to the touch margin. An ambiguous
        // empty pixel should never automatically select the upper item.
        for (float radius = 0.5f; radius <= maxPadding; radius += Math.Min(radius, 2f))
        {
            RoomItem? nearest = null;
            foreach (Vector2 direction in SampleDirections)
            {
                var candidate = HitAt(point + direction * (radius * step));
                if (candidate == null || candidate.PickPadding < radius) continue;
                if (nearest != null && nearest != candidate) return null;
                nearest = candidate;
            }
            if (nearest != null) return nearest;
        }
        return null;

        RoomItem? HitAt(Vector2 pixel)
        {
            Vector3 rayEnd = start + camera.ProjectRayNormal(pixel) * camera.Far;
            RoomItem? best = null;
            float closest = float.PositiveInfinity;
            foreach (RoomItem item in candidates)
            {
                float distance = item.HitDistanceSquared(start, rayEnd);
                if (distance >= closest) continue;
                closest = distance;
                best = item;
            }
            return best;
        }
    }

    internal void RemoveItem(RoomItem item, bool animate)
    {
        item.ReleaseSupport(animate);
        _pickups.Remove(item.ItemId);
        _items.RemoveChild(item);
        item.QueueFree();
    }
}
