using DTidyRoom.Orders;
using DTidyRoom.Tray;
using Godot;
using BigInteger = System.Numerics.BigInteger;
using TidyRoom.App;
using TidyRoom.World;

namespace TidyRoom.Tests;

/// <summary>Run with Godot .NET --headless res://tests/LevelChecks.tscn. Never starts a player profile.</summary>
public partial class LevelChecks : Node
{
    private static readonly HashSet<string> Issues = [];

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

            string? filter = OS.GetCmdlineUserArgs().FirstOrDefault();
            var levels = StudyLevel.Sequence.Where(l => filter == null || l.ScenePath.EndsWith(filter, StringComparison.Ordinal)).ToArray();
            if (levels.Length == 0) throw new ArgumentException($"No level matching {filter}");
            var scales = new Dictionary<string, Vector3>(StringComparer.Ordinal);
            foreach (StudyLevel level in levels)
            {
                room.PrepareLevel(level.ScenePath);
                room.ShowItems(level.Orders);
                var items = Items(room);
                LevelRhythm.CheckLayout(items, scales);
                int hidden = items.Count(item => item.IsConcealed);
                int expected = level.MinimumTrayPeak;
                if (hidden != level.HiddenItemCount)
                    throw new InvalidOperationException($"{level.ScenePath}: expected {level.HiddenItemCount} hidden, found {hidden}");
                if (level.Orders.Any(o => o.Quantity is < 4 or > 7))
                    throw new InvalidOperationException("Order quantity out of range");
                if (!level.IsTutorial) FindRoute(level, items, 4, expanded: true);
                string[] route = FindRoute(level, items, expected);
                GD.Print($"{level.ScenePath} hidden={hidden} peak={expected}: {string.Join(" ", route)}");
                Pixels.Clear();
                CheckFootprints(items);
                CheckProjection(room, camera);
                CheckStackPicking(room, camera, items);
                CheckBridges(room, camera, level);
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

            CheckLensPractice(room, camera);
            CheckHiddenItemGuide(room, camera);
            CheckContacts(room, camera, levels);
            CheckBedroomHistory(room);
            CheckUnlocks();
            CheckRevival();
            foreach (var issue in Issues) GD.Print("FAIL ", issue);
            if (Issues.Count > 0) throw new InvalidOperationException($"{Issues.Count} layout violations");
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
            var empty = new TrayInventory(capacity);
            empty.TryStore(new TrayItem("old", "regular", "物件"), out _);
            if (empty.FillTemporaryCapacity() != 3 || empty.FillTemporaryCapacity() != 0 ||
                empty.GetSnapshot()[3]?.ItemId != "old" || empty.Count != 1)
                throw new InvalidOperationException("Tool moved a regular item into a temporary slot");
            empty.TryStore(new TrayItem("new", "temporary", "物件"), out int slot);
            empty.TryRemoveFirstOrderMatch(new Dictionary<string, int> { ["regular"] = 1 });
            empty.TryRemoveFirstOrderMatch(new Dictionary<string, int> { ["temporary"] = 1 });
            if (slot != 0 || empty.TemporaryCount != 2 || empty.Count != 0 ||
                empty.FillTemporaryCapacity() != 1 || empty.GetSnapshot().Any(item => item != null))
                throw new InvalidOperationException("Sparse temporary slot removal or refill failed");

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
        var guide = level.OpeningGuide(0, false, []);
        var first = level.Orders[0];
        if (guide.Count != 5 || first.Quantity != 4)
            throw new InvalidOperationException("Tutorial requires three visible pickups, a cover and a final pickup");
        var cover = room.FindItem(guide[3].ItemId)!;
        var hidden = room.FindItem(guide[4].ItemId)!;
        if (!hidden.IsConcealed || cover.BehindStack != hidden || hidden.CategoryId != first.CategoryId ||
            cover.CategoryId != level.Orders[2].CategoryId ||
            level.Orders.Take(2).Any(order => order.CategoryId == cover.CategoryId) ||
            guide.Take(3).Any(step => room.FindItem(step.ItemId)?.CategoryId != first.CategoryId))
            throw new InvalidOperationException("The cover must enter the tray until the first order is completed");
        foreach (var step in guide)
        {
            CheckGuideTarget(room, camera, step);
            var item = room.FindItem(step.ItemId)!;
            if (item == cover && !hidden.IsConcealed)
                throw new InvalidOperationException("Tutorial book was revealed too early");
            room.RemoveItem(item, false);
        }
        room.ShowItems(level.Orders);
    }

    private static void CheckGuideTarget(RoomStage room, Camera3D camera, StudyLevel.TutorialStep step)
    {
        var item = room.FindItem(step.ItemId)!;
        var marker = item.GetNodeOrNull<Marker3D>("TutorialFocus");
        Vector2 point = camera.UnprojectPosition(marker?.GlobalPosition ?? item.FocusPosition);
        if (!camera.GetViewport().GetVisibleRect().HasPoint(point) || room.PickItem(camera, point, true) != item)
            throw new InvalidOperationException($"Cannot tap guide {step.ItemId} at {point}");
    }

    private static void CheckLensPractice(RoomStage room, Camera3D camera)
    {
        var level = StudyLevel.LensPractice;
        room.PrepareLevel(level.ScenePath);
        room.ShowItems(level.Orders, inactive: level.InactiveItems);
        var notebook = room.Remaining.Single(item => item.CategoryId == "notebook");
        var cover = room.FindItem("folder_6")!;
        if (level.Orders[1].Quantity != 1 || !notebook.IsConcealed || cover.BehindStack != notebook)
            throw new InvalidOperationException("The one-item order must require revealing the notebook");
        CheckProjection(room, camera);
        room.RemoveItem(cover, false);
        if (notebook.IsConcealed) throw new InvalidOperationException("Notebook stayed covered");
        CheckProjection(room, camera);
        GD.Print("Concealed notebook and practice projections passed");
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
            if (upper.SecondarySupport is { } other && lower.CategoryId == other.CategoryId)
                throw new InvalidOperationException($"Repeated support category for {upper.ItemId}");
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
                    if (room.PickItem(camera, point, false) != upper) Issues.Add($"Missed upper {upper.ItemId}");
                    overlap = true;
                }
                if (float.IsPositiveInfinity(front) && !exposed)
                {
                    if (room.PickItem(camera, point, true) != lower) Issues.Add($"Missed exposed {lower.ItemId}");
                    exposed = true;
                }
            }
            if (!exposed || !overlap) Issues.Add($"Untested stack {upper.ItemId} on {lower.ItemId}: {exposed}/{overlap}");
        }
    }

    // A picked mask alone cannot identify the current cards when categories repeat.
    private readonly record struct RouteState(BigInteger Mask, int Waiting, OrderProgress? First,
        OrderProgress? Second, OrderProgress? Third, string Tray);

    internal static string[] FindRoute(StudyLevel level, RoomItem[] items, int expected,
        IReadOnlyList<StudyLevel.TutorialStep>? guide = null, bool expanded = false)
    {
        guide ??= level.TutorialSteps;
        var bits = Enumerable.Range(0, items.Length).Select(i => BigInteger.One << i).ToArray();
        var blockers = new BigInteger[items.Length];
        var reveals = new Dictionary<RoomItem, RoomItem>();
        foreach (RoomItem upper in items)
        {
            if (upper.BehindStack is not { } target) continue;
            CheckGap(upper, target);
            reveals.Add(upper, target);
            int index = Array.IndexOf(items, target);
            blockers[index] = bits[Array.IndexOf(items, upper)];
            if (upper.Support is { } lower)
            {
                CheckGap(lower, target);
                reveals.Add(lower, target);
                blockers[index] |= bits[Array.IndexOf(items, lower)];
            }
        }

        var path = new List<int>();
        var visited = new HashSet<RouteState>();
        var pressure = LevelRhythm.Pressure(level, items, expanded ? OrderBook.MaxSlots : OrderBook.DefaultSlots);
        for (int budget = pressure.Max(); budget <= expected; budget++)
        {
            visited.Clear();
            if (!Walk(0, budget)) continue;
            if (!expanded && budget != expected)
                throw new InvalidOperationException($"Unexpected peak {budget} for {level.ScenePath}");
            GD.Print($"slots={(expanded ? 3 : 2)} minimum={budget} states={visited.Count}");
            var route = path.Select(i => items[i].ItemId).ToArray();
            LevelRhythm.Report(level, items, route, expanded, pressure);
            return route;
        }
        throw new InvalidOperationException($"No route at peak {expected} for {level.ScenePath}");

        bool Walk(BigInteger picked, int budget)
        {
            var orders = new OrderBook(level.Orders);
            if (expanded && !orders.TryExpand()) throw new InvalidOperationException("Cannot open third slot");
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
            if (!visited.Add(new RouteState(picked, orders.WaitingCount, orders.GetOrder(0), orders.GetOrder(1),
                orders.GetOrder(2), string.Join('|', tray.GetSnapshot().OfType<TrayItem>().Select(t => t.ItemId)))))
                return false;

            bool Available(int i) => (picked & bits[i]) == 0 &&
                (blockers[i].IsZero || !(picked & blockers[i]).IsZero);
            // Until the next replacement there can be no automatic tray drain. Each
            // nonmatching cover reveals at most one target. Count all free reveals
            // optimistically, even if they would complete another order first.
            bool canFinish = false;
            for (int slot = 0; slot < OrderBook.MaxSlots; slot++)
            {
                if (orders.GetOrder(slot) is not { } card) continue;
                int free = 0;
                for (int i = 0; i < items.Length; i++)
                    if (Available(i) && items[i].CategoryId == card.CategoryId) free++;
                free += reveals.Where(pair => pair.Value.CategoryId == card.CategoryId &&
                    orders.FindSlot(pair.Key.CategoryId) >= 0).Select(pair => pair.Value).Distinct().Count();
                if (card.Quantity - card.Collected <= free + budget - tray.Count) canFinish = true;
            }
            if (!canFinish) return false;

            string? guided = path.Count < guide.Count ? guide[path.Count].ItemId : null;
            // Retain every distinct branch. Unrelated pieces of one type are
            // interchangeable once guidance is over and they reveal nothing.
            var equivalent = new HashSet<string>(StringComparer.Ordinal);
            for (int priority = 0; priority < 4; priority++)
            for (int i = 0; i < items.Length; i++)
            {
                RoomItem item = items[i];
                if (!Available(i) || (guided != null && guided != item.ItemId)) continue;
                bool cover = reveals.TryGetValue(item, out var hidden);
                int rank = orders.FindSlot(item.CategoryId) >= 0 ? 0 :
                    !cover ? 3 : orders.FindSlot(hidden!.CategoryId) >= 0 ? 1 : 2;
                if (rank != priority || (rank > 0 && tray.Count == budget)) continue;
                if (guided == null && !cover && !equivalent.Add(item.CategoryId)) continue;
                path.Add(i);
                if (Walk(picked | bits[i], budget)) return true;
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
            return item.HullVertices().Select(v => transform * v).ToArray();
        }
        Vector3[] a = Footprint(front);
        Vector3[] b = Footprint(target);
        foreach (Vector3 axis in new[] { front.GlobalBasis.X, front.GlobalBasis.Z, target.GlobalBasis.X, target.GlobalBasis.Z })
        {
            if (a.Max(v => v.Dot(axis)) < b.Min(v => v.Dot(axis)) ||
                b.Max(v => v.Dot(axis)) < a.Min(v => v.Dot(axis))) return;
        }
        throw new InvalidOperationException($"No gap between {front.ItemId} and {target.ItemId}");
    }

    private static void CheckFootprints(RoomItem[] items)
    {
        var shapes = items.Select(i => (Item: i, Hull: i.HullVertices()
            .Select(v => i.GetNode<CollisionShape3D>("Collision").GlobalTransform * v).ToArray())).ToArray();
        for (int i = 0; i < shapes.Length; i++)
        for (int j = i + 1; j < shapes.Length; j++)
        {
            var (a, one) = shapes[i];
            var (b, two) = shapes[j];
            if (a.Support == b || b.Support == a || a.SecondarySupport == b || b.SecondarySupport == a) continue;
            if (one.Max(v => v.Y) <= two.Min(v => v.Y) + .004f ||
                two.Max(v => v.Y) <= one.Min(v => v.Y) + .004f) continue;
            if (new[] { a.GlobalBasis.X, a.GlobalBasis.Z, b.GlobalBasis.X, b.GlobalBasis.Z }.Any(axis =>
                one.Max(v => axis.Dot(v)) <= two.Min(v => axis.Dot(v)) + .004f ||
                two.Max(v => axis.Dot(v)) <= one.Min(v => axis.Dot(v)) + .004f)) continue;
            Issues.Add($"overlap {a.ItemId} {b.ItemId}");
        }
    }

    private static void CheckBridges(RoomStage room, Camera3D camera, StudyLevel level)
    {
        foreach (var bridge in Items(room).Where(i => i.SecondarySupport != null).ToArray())
        {
            foreach (bool leftFirst in new[] { true, false })
            {
                var first = bridge.Support!;
                var second = bridge.SecondarySupport!;
                if (first.CategoryId == second.CategoryId) throw new InvalidOperationException("Duplicate supports");
                CheckContact(first);
                CheckContact(second);
                room.RemoveItem(leftFirst ? first : second, false);
                CheckContact(leftFirst ? second : first);
                CheckProjection(room, camera);
                room.RemoveItem(leftFirst ? second : first, false);
                if (!bridge.Transform.IsEqualApprox(bridge.RestPose!.Transform))
                    throw new InvalidOperationException($"Unsettled {bridge.ItemId}");
                CheckProjection(room, camera);
                room.PrepareLevel(level.ScenePath);
                room.ShowItems(level.Orders);
            }

            void CheckContact(RoomItem support)
            {
                // Flat-topped supports and a rigid rectangular underside. Transform
                // both authored hulls into the bridge frame to measure the gap.
                var collision = bridge.GetNode<CollisionShape3D>("Collision");
                var inverse = collision.GlobalTransform.AffineInverse();
                var hull = bridge.HullVertices();
                float bottom = hull.Min(p => p.Y);
                var relative = inverse * support.GetNode<CollisionShape3D>("Collision").GlobalTransform;
                var points = support.HullVertices().Select(p => relative * p).ToArray();
                float gap = bottom - points.Max(p => p.Y);
                if (Math.Abs(gap) > .005f || !points.Any(p => Math.Abs(p.Y - bottom) <= .005f &&
                    p.X >= hull.Min(v => v.X) && p.X <= hull.Max(v => v.X) &&
                    p.Z >= hull.Min(v => v.Z) && p.Z <= hull.Max(v => v.Z)))
                    throw new InvalidOperationException($"{bridge.ItemId} support {support.ItemId} gap {gap}");
            }
        }
    }

    private static void CheckContacts(RoomStage room, Camera3D camera, StudyLevel[] levels)
    {
        room.PrepareLevel(StudyLevel.ForNumber(1).ScenePath);
        room.ShowItems(StudyLevel.ForNumber(1).Orders);
        var book = room.FindItem("book_11")!;
        Vector3 hinge = book.Transform * book.Hinge;
        room.RemoveItem(book.Support!, false);
        if (hinge.DistanceTo(book.Transform * book.Hinge) > 0.001f) throw new InvalidOperationException("Book slipped at hinge");
        CheckProjection(room, camera);
        foreach (var level in levels)
        foreach (bool takeLower in new[] { true, false })
        {
            room.PrepareLevel(level.ScenePath);
            room.ShowItems(level.Orders);
            foreach (RoomItem upper in Items(room).Where(item => item.BehindStack != null))
            {
                var behind = upper.BehindStack!;
                Transform3D initial = behind.Transform;
                if (!behind.IsConcealed || behind.GetCollisionLayerValue(2)) throw new InvalidOperationException("Early pickup");
                room.RemoveItem(takeLower ? upper.Support ?? upper : upper, false);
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

    private static readonly Dictionary<Node3D, Dictionary<Vector2I, float>> Furniture = [];
    private static readonly Dictionary<(RoomItem, Transform3D, int), Dictionary<Vector2I, float>> Pixels = [];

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
        // At minimum window size include the actual visible furniture, even
        // though the pickup rays pass through it. Skip transparent shadows.
        Dictionary<Vector2I, float>? furniture = null;
        if (height == 720)
        {
            var interior = room.Interior;
            if (!Furniture.TryGetValue(interior, out furniture))
            {
                Furniture.Clear();
                furniture = Rasterize(interior);
                Furniture.Add(interior, furniture);
            }
        }
        var depth = new Dictionary<Vector2I, (float Z, RoomItem Item)>();
        var areas = new Dictionary<RoomItem, int>();
        foreach (RoomItem item in items)
        {
            var key = (item, item.GlobalTransform, height);
            if (!Pixels.TryGetValue(key, out var pixels))
            {
                pixels = Rasterize(item.GetNode<Node3D>("ItemModel"));
                Pixels.Add(key, pixels);
            }
            areas[item] = pixels.Count;
            foreach (var (pixel, z) in pixels)
                if (!depth.TryGetValue(pixel, out var nearest) || z > nearest.Z)
                    depth[pixel] = (z, item);
        }

        Dictionary<Vector2I, float> Rasterize(Node3D model)
        {
            var pixels = new Dictionary<Vector2I, float>();
            var parts = model.FindChildren("*", "MeshInstance3D", owned: false);
            foreach (var mesh in parts.OfType<MeshInstance3D>().Where(part => part.IsVisibleInTree()))
            {
                if (mesh.Name.ToString().Contains("Contact", StringComparison.OrdinalIgnoreCase) ||
                    mesh.Name.ToString().Contains("Shadow", StringComparison.OrdinalIgnoreCase)) continue;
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
                        if (!pixels.TryGetValue(pixel, out float previous) || z > previous) pixels[pixel] = z;
                    }
                }
            }
            return pixels;
        }
        if (room.GetNode("Level").SceneFilePath != StudyLevel.Sequence[0].ScenePath)
        {
            Vector2 size = camera.GetViewport().GetVisibleRect().Size;
            var plate = BoosterBar.Backplate;
            plate.Position += new Vector2(size.X / 2, size.Y);
            foreach (var (pixel, hit) in depth)
            {
                var screen = ((Vector2)pixel + Vector2.One * .5f) / scale;
                if (plate.HasPoint(screen) || screen.Y >= size.Y - DTidyRoom.Presentation.TrayPanel.TrayTop ||
                    (screen.Y < 106 && Math.Abs(screen.X - size.X / 2) < 276))
                    Issues.Add($"{room.GetNode("Level").SceneFilePath} {hit.Item.ItemId} overlaps HUD at {height}p");
            }
        }
        var counts = depth.Values.CountBy(hit => hit.Item).ToDictionary();
        var unobstructed = furniture == null ? counts : depth
            .Where(p => !furniture.TryGetValue(p.Key, out float wall) || p.Value.Z > wall)
            .CountBy(p => p.Value.Item).ToDictionary();
        foreach (RoomItem item in items)
        {
            int visible = counts.GetValueOrDefault(item);
            double minimum = item.IsInGroup("small_pickup") ? 0.50 : 0.30;
            if (areas[item] == 0 || (item.IsConcealed ? visible != 0 : visible < minimum * areas[item]))
                Issues.Add($"{item.ItemId} {height}p {visible}/{areas[item]} hidden={item.IsConcealed}");
            else if (!item.IsConcealed && unobstructed.GetValueOrDefault(item) < minimum * areas[item])
            {
                string message = $"{item.ItemId} furniture {height}p {unobstructed.GetValueOrDefault(item)}/{areas[item]}";
                Issues.Add(message);
            }
        }

        Vector3 Project(Vector3 point)
        {
            // Pixel centers in the viewport are half a pixel from raster corners.
            Vector2 screen = camera.UnprojectPosition(point) * scale - Vector2.One * 0.5f;
            return new Vector3(screen.X, screen.Y, -1 / camera.ToLocal(point).Z);
        }
    }
}
