using DTidyRoom.Orders;
using DTidyRoom.Tray;
using TidyRoom.World;

namespace TidyRoom.App;

internal sealed class StudyLevel
{
    private readonly record struct StackPlacement(string Bottom, string? Top = null);

    private const string Book = "book";
    private const string Notebook = "notebook";
    private const string Pen = "pen";
    private const string Mug = "mug";
    private const string Folder = "folder";

    private static readonly Dictionary<string, string> CategoryNames = new(StringComparer.Ordinal)
    {
        [Book] = "课本",
        [Notebook] = "笔记本",
        [Pen] = "钢笔",
        [Mug] = "马克杯",
        [Folder] = "文件夹"
    };

    public static IReadOnlyList<StudyLevel> Sequence { get; } =
    [
        new StudyLevel(
            layout:
            [
                [new(Book), new(Mug), new(Book), new(Mug)],
                [new(Book), new(Mug)],
                [new(Book, Folder), new(Folder, Mug), new(Folder), new(Folder)]
            ],
            orders: [(Book, 4), (Mug, 4), (Folder, 4)]),
        new StudyLevel(
            layout:
            [
                [new(Book, Folder), new(Notebook), new(Mug), new(Book, Mug), new(Pen), new(Folder)],
                [new(Notebook), new(Book, Folder), new(Pen), new(Folder), new(Book, Mug), new(Notebook)],
                [new(Mug), new(Pen), new(Notebook), new(Pen)]
            ],
            orders: [(Book, 4), (Notebook, 4), (Folder, 4), (Mug, 4), (Pen, 4)])
    ];

    public IReadOnlyList<IReadOnlyList<RoomStack>> Rows { get; }
    public IReadOnlyList<OrderProgress> Orders { get; }

    private StudyLevel(
        IReadOnlyList<IReadOnlyList<StackPlacement>> layout,
        IReadOnlyList<(string Category, int Quantity)> orders)
    {
        var rows = new List<IReadOnlyList<RoomStack>>(layout.Count);
        var stacks = new List<RoomStack>();
        foreach (IReadOnlyList<StackPlacement> placements in layout)
        {
            var row = new List<RoomStack>(placements.Count);
            foreach (StackPlacement placement in placements)
            {
                int number = stacks.Count + 1;
                var stack = new RoomStack(
                    new TrayItem($"{placement.Bottom}_{number}", placement.Bottom, CategoryNames[placement.Bottom]),
                    placement.Top is { } top ? new TrayItem($"{top}_{number}_top", top, CategoryNames[top]) : null);
                row.Add(stack);
                stacks.Add(stack);
            }

            rows.Add(row);
        }

        Rows = rows;
        Orders = orders.Select(order => new OrderProgress(order.Category, CategoryNames[order.Category], order.Quantity)).ToArray();

        foreach (string category in CategoryNames.Keys)
        {
            int placed = stacks.Count(stack => stack.Bottom.CategoryId == category) + stacks.Count(stack => stack.Top?.CategoryId == category);
            int required = Orders.Where(order => order.CategoryId == category).Sum(order => order.Quantity);
            if (placed != required)
            {
                throw new InvalidOperationException($"The study level has {placed} '{category}' items for {required} ordered.");
            }
        }
    }
}
