using DTidyRoom.Orders;
using DTidyRoom.Tray;
using TidyRoom.World;

namespace TidyRoom.App;

internal sealed class StudyLevel
{
    private readonly record struct StackPlacement(string Bottom, string? Top = null);
    private readonly record struct TutorialStep(int StackNumber, string Hint, bool PickCover = false);
    public sealed record GuidedPickup(TrayItem Item, string Hint);

    private const string Book = "book";
    private const string Notebook = "notebook";
    private const string Pen = "pen";
    private const string Mug = "mug";
    private const string Folder = "folder";
    private const string Pillow = "pillow";
    private const string Shirt = "shirt";
    private const string Slippers = "slippers";
    private const string Clock = "clock";
    private const string Phone = "phone";

    private static readonly Dictionary<string, string> CategoryNames = new(StringComparer.Ordinal)
    {
        [Book] = "课本",
        [Notebook] = "笔记本",
        [Pen] = "钢笔",
        [Mug] = "马克杯",
        [Folder] = "文件夹",
        [Pillow] = "枕头",
        [Shirt] = "上衣",
        [Slippers] = "拖鞋",
        [Clock] = "闹钟",
        [Phone] = "手机"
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
            orders: [(Book, 4), (Mug, 4), (Folder, 4)],
            tutorial:
            [
                new(1, "点击光圈里的课本，把它放进订单箱。"),
                new(7, "移开后排挡住课本的文件夹，它会先进入暂存格。", PickCover: true),
                new(7, "现在可以拾取露出来的课本了。"),
                new(3, "继续收课本，收满后会出现新订单。"),
                new(5, "收下最后一本课本，看看暂存里的文件夹。")
            ]),
        new StudyLevel(
            layout:
            [
                [new(Book, Folder), new(Notebook), new(Mug), new(Book, Mug), new(Pen), new(Folder)],
                [new(Notebook), new(Book, Folder), new(Pen), new(Folder), new(Book, Mug), new(Notebook)],
                [new(Mug), new(Pen), new(Notebook), new(Pen)]
            ],
            orders: [(Book, 4), (Notebook, 4), (Folder, 4), (Mug, 4), (Pen, 4)]),
        new StudyLevel(
            layout:
            [
                [new(Phone), new(Pillow, Clock), new(Slippers), new(Shirt), new(Phone), new(Clock)],
                [new(Slippers), new(Pillow, Phone), new(Shirt), new(Clock), new(Slippers)],
                [new(Pillow, Shirt), new(Shirt, Clock), new(Pillow, Phone), new(Slippers)]
            ],
            orders: [(Pillow, 4), (Slippers, 4), (Phone, 4), (Clock, 4), (Shirt, 4)],
            theme: RoomTheme.Bedroom)
    ];

    public bool IsTutorial => GuidedPickups.Count > 0;

    public static StudyLevel ForNumber(int number) =>
        Sequence[number == 0 ? 0 : 1 + (number - 1) % (Sequence.Count - 1)];

    public static StudyLevel ForCheckpoint(int number, RoomTheme theme)
    {
        StudyLevel scheduled = ForNumber(number);
        return scheduled.Theme == theme ? scheduled : Sequence.First(level => !level.IsTutorial && level.Theme == theme);
    }

    public IReadOnlyList<IReadOnlyList<RoomStack>> Rows { get; }
    public IReadOnlyList<OrderProgress> Orders { get; }
    public IReadOnlyList<GuidedPickup> GuidedPickups { get; }
    public RoomTheme Theme { get; }

    private StudyLevel(
        IReadOnlyList<IReadOnlyList<StackPlacement>> layout,
        IReadOnlyList<(string Category, int Quantity)> orders,
        IReadOnlyList<TutorialStep>? tutorial = null,
        RoomTheme theme = RoomTheme.Study)
    {
        Theme = theme;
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
        GuidedPickups = (tutorial ?? []).Select(step =>
        {
            RoomStack stack = stacks[step.StackNumber - 1];
            TrayItem? item = step.PickCover ? stack.Top : stack.Bottom;
            return new GuidedPickup(item ?? throw new InvalidOperationException("A tutorial pickup has no item."), step.Hint);
        }).ToArray();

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
