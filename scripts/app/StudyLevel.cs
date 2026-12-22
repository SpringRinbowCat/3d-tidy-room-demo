using DTidyRoom.Orders;
using TidyRoom.World;

namespace TidyRoom.App;

internal sealed class StudyLevel
{
    public sealed record TutorialStep(string ItemId, string Hint);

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
                new("folder_8", "暂时没有文件夹订单，点击文件夹放入下方暂存区。"),
                new("book_1", "点击第一本课本，把它放进上方的订单箱。"),
                new("book_3", "点击矮柜上的第二本课本。"),
                new("book_5", "点击地毯上的第三本课本。"),
                new("book_7", "点击文件夹下方露出的课本，完成订单。")
            ]),
        new StudyLevel(
            scenePath: "res://scenes/levels/study.tscn",
            orders: [(Book, 4), (Notebook, 4), (Folder, 4), (Mug, 4), (Pen, 4)]),
        new StudyLevel(
            scenePath: "res://scenes/levels/bedroom.tscn",
            orders: [(Pillow, 4), (Slippers, 4), (Phone, 4), (Clock, 4), (Shirt, 4)],
            theme: RoomTheme.Bedroom)
    ];

    public bool IsTutorial => TutorialSteps.Count > 0;

    public static StudyLevel ForNumber(int number) =>
        Sequence[number == 0 ? 0 : 1 + (number - 1) % (Sequence.Count - 1)];

    public static StudyLevel ForCheckpoint(int number, RoomTheme theme)
    {
        StudyLevel scheduled = ForNumber(number);
        return scheduled.Theme == theme ? scheduled : Sequence.First(level => !level.IsTutorial && level.Theme == theme);
    }

    public string ScenePath { get; }
    public IReadOnlyList<OrderProgress> Orders { get; }
    public IReadOnlyList<TutorialStep> TutorialSteps { get; }
    public RoomTheme Theme { get; }

    private StudyLevel(
        string scenePath,
        IReadOnlyList<(string Category, int Quantity)> orders,
        IReadOnlyList<TutorialStep>? tutorial = null,
        RoomTheme theme = RoomTheme.Study)
    {
        ScenePath = scenePath;
        Theme = theme;
        Orders = orders.Select(order => new OrderProgress(order.Category, CategoryNames[order.Category], order.Quantity)).ToArray();
        TutorialSteps = tutorial ?? [];
    }
}
