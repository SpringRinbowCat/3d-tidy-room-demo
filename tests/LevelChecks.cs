using DTidyRoom.Orders;
using DTidyRoom.Tray;
using Godot;
using TidyRoom.App;
using TidyRoom.World;

namespace TidyRoom.Tests;

/// <summary>Run with Godot .NET --headless res://tests/LevelChecks.tscn. Never starts a player profile.</summary>
public partial class LevelChecks : Node
{
    public override void _Ready()
    {
        try
        {
            var main = GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate();
            var room = main.GetNode<RoomStage>("RoomStage");
            var camera = main.GetNode<Camera3D>("Camera3D");
            main.RemoveChild(room);
            main.RemoveChild(camera);
            main.Free();
            // Headless windows can be square. Use the same 16:9 projection as the game.
            var view = new SubViewport { Size = GetWindow().ContentScaleSize };
            AddChild(view);
            view.AddChild(camera);
            view.AddChild(room);

            foreach (StudyLevel level in StudyLevel.Sequence)
            {
                room.PrepareLevel(level.ScenePath);
                room.ShowItems(level.Orders);
                var items = Items(room);
                int hidden = items.Count(item => item.IsConcealed);
                int expected = level.MinimumTrayPeak;
                if (hidden != level.HiddenItemCount)
                    throw new InvalidOperationException($"{level.ScenePath}: expected {level.HiddenItemCount} hidden, found {hidden}");
                string[] route = FindRoute(level, items, expected);
                GD.Print($"{level.ScenePath} hidden={hidden} peak={expected}: {string.Join(" ", route)}");
                CheckProjection(room, camera);
                CheckStackPicking(room, camera, items);
                if (level.IsTutorial) CheckGuide(room, camera, level);
                foreach (string id in route)
                {
                    var item = room.FindItem(id)!;
                    if (item.IsConcealed) throw new InvalidOperationException($"Tried to pick covered {id}");
                    bool changesStack = items.Any(other => other.Support == item || other.SecondarySupport == item)
                        || item.BehindStack != null;
                    room.RemoveItem(item, false);
                    items = Items(room);
                    if (changesStack) CheckProjection(room, camera);
                }
                if (items.Length != 0) throw new InvalidOperationException("Incomplete route");
            }

            CheckHiddenItemGuide(room, camera);
            CheckContacts(room, camera);
            CheckBedroomHistory(room);
            CheckUnlocks();
            CheckRevival();
            GD.Print("Level checks passed");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    private static void CheckUnlocks()
    {
        var orders = new OrderBook(StudyLevel.ForNumber(1).Orders);
        var tray = new TrayInventory();
        var box = new TrayItem("box", "archive_box", "档案盒");
        tray.TryStore(box, out _);
        if (orders.Preview?.CategoryId != box.CategoryId || orders.FindSlot(box.CategoryId) >= 0 ||
            tray.TryRemoveFirstOrderMatch(orders.GetRemainingByCategory()) != null)
            throw new InvalidOperationException("An order preview accepted a pickup");

        if (!orders.TryExpand() || orders.TryExpand() || orders.Preview != null ||
            orders.FindSlot(box.CategoryId) != 2 ||
            tray.TryRemoveFirstOrderMatch(orders.GetRemainingByCategory())?.Item != box)
            throw new InvalidOperationException("The third order did not open exactly once and accept its tray match");
        for (int i = 0; i < 4; i++) orders.Deliver(2);
        if (orders.GetOrder(2)?.CategoryId != "mug") throw new InvalidOperationException("Third order did not advance");

        foreach (bool adFirst in new[] { true, false })
        {
            tray = new TrayInventory();
            RoundUnlocks state = default;
            for (int i = 0; i < 4; i++) tray.TryStore(new TrayItem($"pen{i}", "pen", "钢笔"), out _);
            foreach (Unlock kind in adFirst ? new[] { Unlock.AdTray, Unlock.CoinTray } : new[] { Unlock.CoinTray, Unlock.AdTray })
            {
                state = state.Grant(kind, tray.Count);
                tray.Expand();
                tray.TryStore(new TrayItem($"pen{tray.Count}", "pen", "钢笔"), out _);
                if (tray.Capacity != state.Capacity || tray.IsFull || state.Grant(kind, tray.Count) != state)
                    throw new InvalidOperationException("Incorrect tray expansion");
            }
            tray.TryStore(box, out _);
            if (!tray.IsFull || tray.Count != 7 || tray.GetSnapshot()[0]?.ItemId != "pen0")
                throw new InvalidOperationException("Expanded tray lost items or failed at the wrong capacity");
        }
    }

    private static void CheckRevival()
    {
        for (int capacity = TrayInventory.DefaultCapacity; capacity <= TrayInventory.MaxCapacity; capacity++)
        {
            var tray = new TrayInventory(capacity);
            for (int i = 0; i < capacity; i++)
                tray.TryStore(new TrayItem($"item{i}", $"type{i}", "物件"), out _);
            tray.Revive();
            if (tray.TemporaryCount != 3 || tray.Capacity - tray.Count != 3 ||
                !tray.GetSnapshot().Take(capacity).Select(item => item?.ItemId)
                    .SequenceEqual(Enumerable.Range(0, capacity).Select(i => $"item{i}")))
                throw new InvalidOperationException("Revival must preserve the tray order and free three regular slots");

            int Remove(int id) => tray.TryRemoveFirstOrderMatch(
                new Dictionary<string, int> { [$"type{id}"] = 1 })?.SlotIndex ?? -1;
            if (Remove(3) != 3 || tray.TemporaryCount != 3 || tray.Capacity != capacity + 3)
                throw new InvalidOperationException("A regular delivery removed a temporary slot");
            if (Remove(1) != 1 || tray.TemporaryCount != 2 || tray.Capacity != capacity + 2 ||
                tray.GetSnapshot()[1]?.ItemId != "item2")
                throw new InvalidOperationException("A middle temporary delivery must close just its own slot");

            if (capacity < TrayInventory.MaxCapacity) tray.Expand();
            int regular = tray.RegularCapacity;
            for (int i = 0; !tray.IsFull; i++)
                tray.TryStore(new TrayItem($"new{i}", "extra", "物件"), out _);
            tray.Revive();
            if (tray.TemporaryCount != 5 || tray.Capacity - tray.Count != 3 || Remove(0) != 0 ||
                Remove(2) != 0 || tray.TemporaryCount != 3 || tray.RegularCapacity != regular)
                throw new InvalidOperationException("Repeated revival changed regular capacity or lost earlier temporary items");
            tray.Clear();
            if (tray.TemporaryCount != 0 || tray.Count != 0 || tray.Capacity != regular)
                throw new InvalidOperationException("Temporary slots survived a reset");
        }
    }

    private static RoomItem[] Items(RoomStage room) =>
        room.Remaining.ToArray();

    private static void CheckGuide(RoomStage room, Camera3D camera, StudyLevel level)
    {
        var controls = new StudyCameraControls(camera) { GestureLocked = true };
        controls.ResizeViewport();
        Transform3D initial = camera.GlobalTransform;
        float fov = camera.Fov;
        controls.Begin(new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp, Pressed = true, Factor = 10 });
        controls.Begin(new InputEventScreenTouch { Pressed = true, Position = new Vector2(100, 100) });
        controls.Continue(new InputEventScreenDrag { Position = new Vector2(650, 600) }, out _);
        controls.Continue(new InputEventScreenTouch { Pressed = true, Index = 1, Position = new Vector2(700, 600) }, out _);
        controls.Continue(new InputEventScreenDrag { Index = 1, Position = new Vector2(1200, 600) }, out _);
        controls.CancelGesture();
        if (camera.Fov != fov || camera.GlobalTransform != initial) throw new InvalidOperationException("Tutorial camera moved");
        foreach (var step in level.OpeningGuide(0, false, []))
            CheckGuideTarget(room, camera, step);
    }

    private static void CheckGuideTarget(RoomStage room, Camera3D camera, StudyLevel.TutorialStep step)
    {
        var item = room.FindItem(step.ItemId)!;
        var marker = item.GetNodeOrNull<Marker3D>("TutorialFocus");
        Vector2 point = camera.UnprojectPosition(marker?.GlobalPosition ?? item.FocusPosition);
        if (!camera.GetViewport().GetVisibleRect().HasPoint(point) || room.PickItem(camera, point, true) != item)
            throw new InvalidOperationException($"Cannot tap guide {step.ItemId} at {point}");
    }

    private static void CheckHiddenItemGuide(RoomStage room, Camera3D camera)
    {
        StudyLevel study = StudyLevel.ForNumber(1);
        var steps = study.OpeningGuide(1, false, []);
        if (steps.Count != 2 || study.IsTutorial || study.OpeningGuide(1, true, []).Count != 0 ||
            study.OpeningGuide(3, false, []).Count != 0 || study.OpeningGuide(1, false, ["pen_5"]).Count != 0 ||
            !study.OpeningGuide(1, false, [steps[0].ItemId]).SequenceEqual(steps.Skip(1)))
            throw new InvalidOperationException("Incorrect first-level guide eligibility");
        room.PrepareLevel(study.ScenePath);
        room.ShowItems(study.Orders);
        var target = room.FindItem(steps[1].ItemId)!;
        if (!target.IsConcealed || room.FindItem(steps[0].ItemId)?.BehindStack != target)
            throw new InvalidOperationException("First guide pickup must reveal the hidden target");
        FindRoute(study, Items(room), study.MinimumTrayPeak, steps);
        foreach (var step in steps)
        {
            CheckGuideTarget(room, camera, step);
            room.RemoveItem(room.FindItem(step.ItemId)!, false);
        }
    }

    private static void CheckStackPicking(RoomStage room, Camera3D camera, RoomItem[] items)
    {
        foreach (RoomItem upper in items.Where(item => item.Support != null))
        {
            var lower = upper.Support!;
            Vector2 center = camera.UnprojectPosition(lower.FocusPosition);
            int radius = (int)Math.Ceiling(lower.GetFocusRadius(camera, center));
            bool exposed = false, overlap = false;
            for (int y = -radius; y <= radius && !(exposed && overlap); y++)
            for (int x = -radius; x <= radius; x++)
            {
                Vector2 point = center + new Vector2(x, y);
                Vector3 from = camera.ProjectRayOrigin(point);
                Vector3 to = from + camera.ProjectRayNormal(point) * camera.Far;
                float back = lower.HitDistanceSquared(from, to);
                if (!float.IsFinite(back)) continue;
                float front = upper.HitDistanceSquared(from, to);
                if (front < back && !overlap)
                {
                    if (room.PickItem(camera, point, false) != upper) throw new InvalidOperationException($"Missed upper {upper.ItemId}");
                    overlap = true;
                }
                if (float.IsPositiveInfinity(front) && !exposed)
                {
                    if (room.PickItem(camera, point, true) != lower) throw new InvalidOperationException($"Missed exposed {lower.ItemId}");
                    exposed = true;
                }
            }
            if (!exposed || !overlap) throw new InvalidOperationException($"Untested stack {upper.ItemId} on {lower.ItemId}: {exposed}/{overlap}");
        }
    }

    // Search smaller tray budgets first. For these levels there is exactly one order
    // per category. A picked set uniquely determines which orders have completed:
    // open two, replace every fully picked category, repeat until stable.
    private static string[] FindRoute(StudyLevel level, RoomItem[] items, int expected,
        IReadOnlyList<StudyLevel.TutorialStep>? guide = null)
    {
        guide ??= level.TutorialSteps;
        if (items.Length > 63 || level.Orders.Select(order => order.CategoryId).Distinct().Count() != level.Orders.Count)
            throw new NotSupportedException("This solver requires <=63 pickups and one order per category.");
        // Both visible members of a stack can independently reveal the target.
        var blockers = new ulong[items.Length];
        foreach (RoomItem upper in items)
        {
            if (upper.BehindStack is not { } target) continue;
            RoomItem lower = upper.Support!;
            CheckGap(lower, target);
            CheckGap(upper, target);
            blockers[Array.IndexOf(items, target)] = (1UL << Array.IndexOf(items, upper)) |
                (1UL << Array.IndexOf(items, lower));
        }
        var path = new List<int>();
        var visited = new HashSet<ulong>();
        for (int budget = 0; budget <= expected; ++budget)
        {
            visited.Clear();
            if (!Walk(0, budget)) continue;
            if (budget != expected) throw new InvalidOperationException($"Unexpected peak {budget} for {level.ScenePath}");
            return path.Select(i => items[i].ItemId).ToArray();
        }
        throw new InvalidOperationException($"No route at peak {expected} for {level.ScenePath}");

        bool Walk(ulong picked, int budget)
        {
            if (!visited.Add(picked)) return false;
            var orders = new OrderBook(level.Orders);
            var tray = new TrayInventory();
            foreach (int index in path)
            {
                TrayItem item = items[index].Item;
                int slot = orders.FindSlot(item.CategoryId);
                if (slot < 0)
                {
                    if (tray.TryStore(item, out _) != TrayStoreResult.Stored || tray.IsFull || tray.Count > budget)
                        return false;
                }
                else if (orders.Deliver(slot))
                {
                    while (tray.TryRemoveFirstOrderMatch(orders.GetRemainingByCategory()) is { } match)
                        orders.Deliver(orders.FindSlot(match.Item.CategoryId));
                }
            }
            if (orders.IsComplete) return path.Count == items.Length && tray.Count == 0;
            string? guided = path.Count < guide.Count ? guide[path.Count].ItemId : null;
            // Prefer deliveries, then actual covers, then unrelated items. Explore both orders.
            for (int priority = 0; priority < 3; priority++)
            for (int i = 0; i < items.Length; i++)
            {
                RoomItem item = items[i];
                if ((picked & (1UL << i)) != 0 || (guided != null && guided != item.ItemId)) continue;
                if (blockers[i] != 0 && (picked & blockers[i]) == 0) continue;
                int rank = orders.FindSlot(item.CategoryId) >= 0 ? 0 : item.BehindStack != null ? 1 : 2;
                if (rank != priority || (rank > 0 && tray.Count == budget)) continue;
                path.Add(i);
                if (Walk(picked | (1UL << i), budget)) return true;
                path.RemoveAt(path.Count - 1);
            }
            return false;
        }
    }

    // BehindStack is a sight-line relationship only. Check for horizontal separation
    // using the projected collision footprints in level space, including rotated assets.
    private static void CheckGap(RoomItem front, RoomItem target)
    {
        static Vector3[] Footprint(RoomItem item)
        {
            var collision = item.GetNode<CollisionShape3D>("Collision");
            var transform = collision.GlobalTransform;
            return ((ConcavePolygonShape3D)collision.Shape).GetFaces().Select(v => transform * v).ToArray();
        }
        Vector3[] a = Footprint(front);
        Vector3[] b = Footprint(target);
        foreach (Vector3 axis in new[] { front.Basis.X, front.Basis.Z, target.Basis.X, target.Basis.Z })
        {
            if (a.Max(v => v.Dot(axis)) < b.Min(v => v.Dot(axis)) ||
                b.Max(v => v.Dot(axis)) < a.Min(v => v.Dot(axis))) return;
        }
        throw new InvalidOperationException($"No gap between {front.ItemId} and {target.ItemId}");
    }

    private static void CheckContacts(RoomStage room, Camera3D camera)
    {
        room.PrepareLevel(StudyLevel.ForNumber(1).ScenePath);
        room.ShowItems(StudyLevel.ForNumber(1).Orders);
        var book = room.FindItem("book_11")!;
        Vector3 hinge = book.Transform * book.Hinge;
        room.RemoveItem(book.Support!, false);
        if (hinge.DistanceTo(book.Transform * book.Hinge) > 0.001f) throw new InvalidOperationException("Book slipped at hinge");
        CheckProjection(room, camera);
        foreach (var level in StudyLevel.Sequence.Where(candidate => !candidate.IsTutorial))
        foreach (bool takeLower in new[] { true, false })
        {
            room.PrepareLevel(level.ScenePath);
            room.ShowItems(level.Orders);
            foreach (RoomItem upper in Items(room).Where(item => item.BehindStack != null))
            {
                var behind = upper.BehindStack!;
                Transform3D initial = behind.Transform;
                if (!behind.IsConcealed || behind.GetCollisionLayerValue(2)) throw new InvalidOperationException("Early pickup");
                room.RemoveItem(takeLower ? upper.Support! : upper, false);
                if (behind.IsConcealed || !behind.GetCollisionLayerValue(2) || !behind.Transform.IsEqualApprox(initial))
                    throw new InvalidOperationException($"Wrong reveal for {behind.ItemId}");
                CheckProjection(room, camera);
            }
        }
    }

    private static void CheckBedroomHistory(RoomStage room)
    {
        StudyLevel bedroom = StudyLevel.ForNumber(2);
        room.PrepareLevel(bedroom.ScenePath);
        room.ShowItems(bedroom.Orders);
        string[] history =
        [
            "pillow_2", "pillow_8", "pillow_12", "pillow_14",
            "slippers_3", "slippers_7", "slippers_11", "slippers_15",
            "phone_1", "phone_5", "phone_8_top", "phone_14_top",
            "clock_2_top", "clock_6", "clock_10", "clock_13_top",
            "shirt_4", "shirt_9", "shirt_12_top", "shirt_13"
        ];
        StudyProgress.MigrateBedroomPicks(history);
        // Replay a legacy history that includes targets picked before either new blocker.
        var expected = bedroom.Orders.SelectMany(order => Enumerable.Repeat(order.CategoryId, order.Quantity));
        foreach ((string id, string category) in history.Zip(expected))
        {
            var item = room.FindItem(id);
            if (item?.CategoryId != category) throw new InvalidOperationException($"Bad legacy mapping for {id}");
            room.RemoveItem(item, false);
        }
        if (Items(room).Length != 0) throw new InvalidOperationException("Incomplete legacy replay");
    }

    private static void CheckProjection(RoomStage room, Camera3D camera)
    {
        // Measure rendered geometry, since collision hulls simplify curved edges.
        foreach (int height in new[] { 720, 810, 900, 1080, 2160 })
            CheckProjection(room, camera, height);
    }

    private static void CheckProjection(RoomStage room, Camera3D camera, int height)
    {
        float scale = height / camera.GetViewport().GetVisibleRect().Size.Y;
        // A concealed item must be covered geometrically, not just disabled for input.
        var items = Items(room);
        var depth = new Dictionary<Vector2I, (float Z, RoomItem Item)>();
        var areas = new Dictionary<RoomItem, int>();
        foreach (RoomItem item in items)
        {
            var pixels = new HashSet<Vector2I>();
            var parts = item.GetNode("ItemModel").FindChildren("*", "MeshInstance3D", owned: false);
            foreach (var mesh in parts.OfType<MeshInstance3D>().Where(part => part.IsVisibleInTree()))
            {
                var vertices = mesh.Mesh.GetFaces();
                var transform = mesh.GlobalTransform;
                for (int i = 0; i < vertices.Length; i += 3)
                {
                    Vector3 a = Project(transform * vertices[i]);
                    Vector3 b = Project(transform * vertices[i + 1]);
                    Vector3 c = Project(transform * vertices[i + 2]);
                    Vector3 min = a.Min(b).Min(c);
                    Vector3 max = a.Max(b).Max(c);
                    Vector3 u = b - a, v = c - a;
                    float det = u.X * v.Y - u.Y * v.X;
                    if (Math.Abs(det) < 1e-6f) continue;
                    for (int y = (int)MathF.Ceiling(min.Y); y <= max.Y; ++y)
                    for (int x = (int)MathF.Ceiling(min.X); x <= max.X; ++x)
                    {
                        float s = ((x - a.X) * v.Y - (y - a.Y) * v.X) / det;
                        float t = ((y - a.Y) * u.X - (x - a.X) * u.Y) / det;
                        if (s < 0 || t < 0 || s + t > 1) continue;
                        float z = a.Z + s * u.Z + t * v.Z;
                        Vector2I pixel = new(x, y);
                        pixels.Add(pixel);
                        if (!depth.TryGetValue(pixel, out var nearest) || z > nearest.Z)
                            depth[pixel] = (z, item);
                    }
                }
            }
            areas[item] = pixels.Count;
        }
        foreach (RoomItem item in items)
        {
            int visible = depth.Values.Count(hit => hit.Item == item);
            double minimum = item.IsInGroup("small_pickup") ? 0.50 : 0.30;
            if (areas[item] == 0 || (item.IsConcealed ? visible != 0 : visible < minimum * areas[item]))
                throw new InvalidOperationException($"{item.ItemId} at {height}p: {visible}/{areas[item]} pixels, " +
                    $"hidden={item.IsConcealed}, minimum={minimum:P0}");
        }

        Vector3 Project(Vector3 point)
        {
            Vector2 screen = camera.UnprojectPosition(point) * scale;
            return new Vector3(screen.X, screen.Y, -1 / camera.ToLocal(point).Z);
        }
    }
}
