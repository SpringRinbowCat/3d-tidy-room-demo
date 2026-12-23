using DTidyRoom.Orders;
using DTidyRoom.Tray;
using Godot;
using TidyRoom.App;
using TidyRoom.World;

namespace TidyRoom.Tests;

/// <summary>Separate unavoidable inventory pressure from the timing on one legal route.</summary>
internal static class LevelRhythm
{
    internal static int[] Pressure(StudyLevel level, RoomItem[] items, int slots)
    {
        var orders = level.Orders;
        var totals = items.CountBy(item => item.CategoryId).ToDictionary();
        var covers = items.Where(item => item.BehindStack != null).ToArray();
        var result = new int[orders.Count];
        var demand = new Dictionary<string, int>();
        for (int i = 0; i < orders.Count; i++)
        {
            string category = orders[i].CategoryId;
            demand[category] = demand.GetValueOrDefault(category) + orders[i].Quantity;
            if (i + 1 < slots || i + 1 == orders.Count) continue;

            // Immediately before card i+2 enters, at most slots-1 earlier cards
            // are unfinished. If neither cover type has had an order, opening
            // that sight line still costs one slot, even when opened early.
            // FindRoute verifies that each cover belongs to just one sight line.
            var paid = covers.Where(c => !demand.ContainsKey(c.CategoryId) &&
                (c.Support == null || !demand.ContainsKey(c.Support.CategoryId)))
                .CountBy(c => c.BehindStack!.CategoryId).ToDictionary();
            int[] costs = demand.Select(pair =>
                Math.Max(0, pair.Value - (totals[pair.Key] - paid.GetValueOrDefault(pair.Key))))
                .OrderDescending().ToArray();
            result[i] = costs.Skip(slots - 1).Sum();
        }
        return result;
    }

    internal static void Report(StudyLevel level, RoomItem[] items, string[] route, bool expanded, int[] pressure)
    {
        var byId = items.ToDictionary(item => item.ItemId);
        var orders = new OrderBook(level.Orders);
        if (expanded) orders.TryExpand();
        var tray = new TrayInventory();
        var deposits = new List<int>();
        var releases = new List<int>();
        var reveals = new List<int>();
        var lines = items.Where(i => i.BehindStack != null).ToList();
        int longest = 0, direct = 0, peak = 0;
        for (int i = 0; i < route.Length; i++)
        {
            var item = byId[route[i]];
            if (lines.RemoveAll(c => c == item || c.Support == item) > 0) reveals.Add(i + 1);
            int slot = orders.FindSlot(item.CategoryId);
            if (slot < 0)
            {
                if (tray.TryStore(item.Item, out _) != TrayStoreResult.Stored || tray.IsFull)
                    throw new InvalidOperationException("Invalid tray replay");
                deposits.Add(i + 1);
                peak = Math.Max(peak, tray.Count);
                direct = 0;
                continue;
            }
            longest = Math.Max(longest, ++direct);
            if (!orders.Deliver(slot)) continue;
            int before = tray.Count;
            while (tray.TryRemoveFirstOrderMatch(orders.GetRemainingByCategory()) is { } match)
                orders.Deliver(orders.FindSlot(match.Item.CategoryId));
            if (before > 0 && tray.Count == 0) releases.Add(i + 1);
        }

        if (!orders.IsComplete || tray.Count > 0 || lines.Count != 0 || peak < pressure.Max())
            throw new InvalidOperationException("Pacing replay diverged from route");
        if (route.Length == 200)
        {
            if (expanded && pressure.Max() < 1)
                throw new InvalidOperationException("Third slot bypasses all cover decisions");
            if (!expanded) CheckWaves(route.Length, pressure, deposits, releases, 4);
        }
        if (!expanded && route.Length == 80 && level.Theme == RoomTheme.Study)
            CheckWaves(route.Length, pressure, deposits, releases, 3);
        string floors = string.Join(',', pressure.Select((v, i) => v > 0 ? $"{i + 1}:{v}" : null).OfType<string>());
        GD.Print($"rhythm {level.ScenePath} slots={(expanded ? 3 : 2)} forced[card:min]={floors} " +
            $"store={string.Join(',', deposits)} empty={string.Join(',', releases)} " +
            $"reveal={string.Join(',', reveals)} longestDirect={longest}");
    }

    private static void CheckWaves(int total, int[] pressure, List<int> deposits, List<int> releases, int minimum)
    {
        int waves = pressure.Where((cost, i) => cost > 0 && (i == 0 || pressure[i - 1] == 0)).Count();
        if (waves < minimum || releases.Count < minimum || deposits.Count == 0 ||
            deposits[0] < total / 10 || deposits[0] > total / 4 ||
            deposits[^1] < total * 3 / 5 || deposits[^1] > total * 4 / 5)
            throw new InvalidOperationException($"Check pacing: {waves} waves, deposits at {string.Join(',', deposits)}");
    }

    internal static void CheckLayout(RoomItem[] items, bool enforce)
    {
        var sizes = items.GroupBy(item => item.CategoryId).Where(group =>
            group.Any(item => !item.GlobalBasis.Scale.IsEqualApprox(group.First().GlobalBasis.Scale)))
            .Select(group => group.Key).ToArray();
        var repeated = items.Where(item => item.Support != null || item.BehindStack != null)
            .CountBy(item => $"{item.CategoryId}/{item.Support?.CategoryId}/{item.SecondarySupport?.CategoryId}")
            .Where(pair => pair.Value > 2).ToArray();
        if (sizes.Length == 0 && repeated.Length == 0) return;
        string message = $"size variation={string.Join(',', sizes)} repeated={string.Join(',', repeated)}";
        if (enforce) throw new InvalidOperationException(message);
        GD.Print($"BASELINE {message}");
    }
}
