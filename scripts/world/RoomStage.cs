using DTidyRoom.Orders;
using DTidyRoom.Tray;
using Godot;

namespace TidyRoom.World;

// These values are stored in round checkpoints.
public enum RoomTheme { Study = 0, Bedroom = 1 }

/// <summary>
/// Hosts one authored level. The home preview uses its interior, then the round
/// activates the same scene's pickups. Replay restores the authored poses.
/// </summary>
public partial class RoomStage : Node3D
{
    private const int SampleCount = 16;
    private static readonly Vector2[] SampleDirections = Enumerable.Range(0, SampleCount)
        .Select(i => Vector2.FromAngle(Mathf.Tau * i / SampleCount)).ToArray();

    private readonly Dictionary<string, RoomItem> _pickups = new(StringComparer.Ordinal);
    private RoomItem[] _layout = [];
    internal IEnumerable<RoomItem> Remaining => _pickups.Values;
    private Node3D _level = null!;
    private Node3D _items = null!;

    internal Node3D Interior => _level.GetNode<Node3D>("Interior");

    /// <inheritdoc />
    public override void _Ready()
    {
        BindLevel(GetNode<Node3D>("Level"));
    }

    // Only prefetch a confirmed destination. Scene tree and mesh access stay on the main thread.
    private string? _loading;
    private readonly Queue<string> _dependencies = new();
    private readonly List<Resource> _resident = [];
    private Node3D? _prepared;
    private readonly Queue<RoomItem> _warming = new();

    // Compile new material/lighting combinations separately, then upload the
    // remaining instances in batches. No warm-up viewport updates during play.
    private readonly Queue<Node3D> _drawQueue = new();
    private readonly Queue<RoomItem> _instances = new();
    private SubViewport Warmup => GetNode<SubViewport>("Warmup");

    internal void Prefetch(string path)
    {
        if (path == _level.SceneFilePath || _loading != null || _prepared != null) return;
        // Load direct dependencies in frame-sized batches. Keep references until
        // the packed scene owns them. Never block the render thread joining a loader.
        _loading = path;
        foreach (var asset in Dependencies(path))
        {
            if (asset.StartsWith("res://scenes/rooms/", StringComparison.Ordinal))
                foreach (var part in Dependencies(asset)) _dependencies.Enqueue(part);
            _dependencies.Enqueue(asset);
        }
        SetProcess(true);
    }

    private static IEnumerable<string> Dependencies(string scene)
    {
        foreach (var entry in ResourceLoader.GetDependencies(scene))
        {
            string[] parts = entry.Split("::");
            yield return parts.Length == 3 && parts[2].Length > 0 ? parts[2] : parts[0];
        }
    }

    public override void _Process(double delta)
    {
        if (_dependencies.Count > 0)
        {
            ulong until = Time.GetTicksUsec() + 1800;
            while (_dependencies.TryDequeue(out var dependency))
            {
                if (GD.Load(dependency) is { } resource) _resident.Add(resource);
                if (Time.GetTicksUsec() >= until) break;
            }
            return;
        }
        if (_loading is { } path)
        {
            _loading = null;
            if (GD.Load<PackedScene>(path) is { } scene)
            {
                _prepared = scene.Instantiate<Node3D>();
                _prepared.Name = "NextRoom";
                _prepared.ProcessMode = ProcessModeEnum.Disabled;
            }
            _resident.Clear();
            return;
        }
        if (_prepared != null && !_prepared.IsInsideTree())
        {
            // A hidden scene doesn't exercise first draw paths. Render the authored
            // lighting and materials in an isolated world without changing the live room.
            Warmup.AddChild(_prepared);
            foreach (var mesh in _prepared.GetNode("Interior").FindChildren("*", "MeshInstance3D", owned: false).Cast<MeshInstance3D>())
            {
                if (!mesh.Visible) continue;
                mesh.Hide();
                _drawQueue.Enqueue(mesh);
            }

            var models = new HashSet<string>();
            foreach (var item in _prepared.GetNode("RoomItems").FindChildren("*", "StaticBody3D", owned: false).OfType<RoomItem>())
            {
                _warming.Enqueue(item);
                item.Hide();
                if (models.Add(item.SceneFilePath)) _drawQueue.Enqueue(item);
                else _instances.Enqueue(item);
            }
            return;
        }
        if (_drawQueue.Count > 0)
        {
            for (int i = 0; i < 6 && _drawQueue.TryDequeue(out var node); i++)
            {
                node.Show();
                if (node is RoomItem) break;
            }
            Warmup.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        }
        else if (_instances.Count > 0)
        {
            for (int i = 0; i < 8 && _instances.TryDequeue(out var instance); i++) instance.Show();
            Warmup.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        }
        ulong deadline = Time.GetTicksUsec() + 1800;
        while (_warming.TryDequeue(out var item))
        {
            item.WarmPicking();
            if (Time.GetTicksUsec() >= deadline) return;
        }
        if (_drawQueue.Count == 0 && _instances.Count == 0) SetProcess(false);
    }

    public override void _ExitTree()
    {
        if (_prepared != null && !_prepared.IsInsideTree()) _prepared.Free();
        _resident.Clear();
    }

    internal bool PrepareLevel(string scenePath)
    {
        if (_level.SceneFilePath == scenePath)
        {
            _items.Hide();
            _items.ProcessMode = ProcessModeEnum.Disabled;
            return false;
        }

        _warming.Clear();
        while (_drawQueue.TryDequeue(out var node)) node.Show();
        while (_instances.TryDequeue(out var instance)) instance.Show();
        var next = _prepared;
        _prepared = null;
        if (next != null && next.SceneFilePath != scenePath)
        {
            next.QueueFree();
            next = null;
        }
        if (next == null)
        {
            // A fast transition or a direct resume can arrive before prefetch completes.
            _dependencies.Clear();
            var scene = GD.Load<PackedScene>(scenePath);
            _resident.Clear();
            _loading = null;
            next = scene?.Instantiate<Node3D>() ?? throw new InvalidOperationException($"Unable to load level '{scenePath}'.");
        }
        RemoveChild(_level);
        _level.QueueFree();
        next.Name = "Level";
        if (!next.IsInsideTree()) AddChild(next);
        else next.Reparent(this, false);
        BindLevel(next);
        next.ProcessMode = ProcessModeEnum.Inherit;
        next.Show();
        return true;
    }

    private void BindLevel(Node3D level)
    {
        _level = level;
        _items = level.GetNode<Node3D>("RoomItems");
        _items.Hide();
        _items.ProcessMode = ProcessModeEnum.Disabled;
        _layout = _items.FindChildren("*", "StaticBody3D", owned: false).OfType<RoomItem>().ToArray();
        foreach (RoomItem item in _layout)
        {
            if (item.GetParent() != _items && !string.IsNullOrWhiteSpace(item.ItemId))
                item.ItemId = $"{_items.GetPathTo(item.GetParent())}/{item.ItemId}";
        }
        _pickups.Clear();
    }

    internal void ShowItems(IReadOnlyList<OrderProgress> orders, Tween? arrival = null, IReadOnlySet<string>? inactive = null)
    {
        _pickups.Clear();
        foreach (RoomItem item in _layout)
        {
            if (inactive?.Contains(item.ItemId) == true)
            {
                item.WarmPicking();
                item.Retire();
                continue;
            }
            if (string.IsNullOrWhiteSpace(item.ItemId) || !_pickups.TryAdd(item.ItemId, item))
            {
                throw new InvalidOperationException($"Missing or duplicate item ID on '{item.GetPath()}'.");
            }
        }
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

    // Retired models remain hidden in the authored layout at their last world pose.
    internal Vector3 ReturnPosition(string itemId) => _layout.First(item => item.ItemId == itemId).FocusPosition;

    internal RoomItem? FindItem(string itemId) => _pickups.GetValueOrDefault(itemId);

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
            if (nearest == null) continue;
            // A touch in an empty seam can straddle two sampling rings.
            // Keep direct hits exact, but don't guess between near-equal outlines.
            if (isTouch && candidates.Count > 1)
            {
                float edge = radius + 0.5f;
                foreach (Vector2 direction in SampleDirections)
                {
                    var other = HitAt(point + direction * (edge * step));
                    if (other != null && other != nearest && other.PickPadding >= edge) return null;
                }
            }
            return nearest;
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
        item.Retire();
    }
}
