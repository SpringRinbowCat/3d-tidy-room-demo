using DTidyRoom.Orders;
using TidyRoom.World;

namespace TidyRoom.App;

internal sealed class StudyLevel
{
    public sealed record GuidedPickup(string ItemId, string Hint);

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
            scenePath: "res://scenes/levels/tutorial.tscn",
            orders: [(Book, 4), (Mug, 4), (Folder, 4)],
            tutorial:
            [
                new("book_1", "点击光圈里的课本，把它放进订单箱。"),
                new("folder_7_top", "移开后排挡住课本的文件夹，它会先进入暂存格。"),
                new("book_7", "现在可以拾取露出来的课本了。"),
                new("book_3", "继续收课本，收满后会出现新订单。"),
                new("book_5", "收下最后一本课本，看看暂存里的文件夹。")
            ]),
        new StudyLevel(
            scenePath: "res://scenes/levels/study.tscn",
            orders: [(Book, 4), (Notebook, 4), (Folder, 4), (Mug, 4), (Pen, 4)]),
        new StudyLevel(
            scenePath: "res://scenes/levels/bedroom.tscn",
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

    public string ScenePath { get; }
    public IReadOnlyList<OrderProgress> Orders { get; }
    public IReadOnlyList<GuidedPickup> GuidedPickups { get; }
    public RoomTheme Theme { get; }

    private StudyLevel(
        string scenePath,
        IReadOnlyList<(string Category, int Quantity)> orders,
        IReadOnlyList<GuidedPickup>? tutorial = null,
        RoomTheme theme = RoomTheme.Study)
    {
        ScenePath = scenePath;
        Theme = theme;
        Orders = orders.Select(order => new OrderProgress(order.Category, CategoryNames[order.Category], order.Quantity)).ToArray();
        GuidedPickups = tutorial ?? [];
    }
}
