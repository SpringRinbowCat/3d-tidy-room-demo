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
    private const string SleepMask = "sleep_mask";
    private const string Socks = "socks";
    private const string ArchiveBox = "archive_box";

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
        [SleepMask] = "睡眠眼罩",
        [Socks] = "卷袜",
        [ArchiveBox] = "档案盒"
    };

    public static IReadOnlyList<StudyLevel> Sequence { get; } =
    [
        new StudyLevel(
            scenePath: "res://scenes/levels/tutorial.tscn",
            minimumTrayPeak: 1, hiddenItemCount: 0,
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
            minimumTrayPeak: 1, hiddenItemCount: 2,
            orders: [(Book, 4), (Notebook, 4), (ArchiveBox, 4), (Mug, 4), (Pen, 4)],
            uncoverHint: "拿开一个档案盒，看看后面。"),
        new StudyLevel(
            scenePath: "res://scenes/levels/bedroom.tscn",
            minimumTrayPeak: 2, hiddenItemCount: 4,
            orders: [(Slippers, 4), (Socks, 4), (SleepMask, 4), (Pillow, 4), (Shirt, 4)],
            theme: RoomTheme.Bedroom,
            uncoverHint: "拿开一件上衣或枕头，看看后面。")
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
    public string? UncoverHint { get; }
    public int MinimumTrayPeak { get; }
    public int HiddenItemCount { get; }

    private StudyLevel(
        string scenePath,
        int minimumTrayPeak,
        int hiddenItemCount,
        IReadOnlyList<(string Category, int Quantity)> orders,
        IReadOnlyList<TutorialStep>? tutorial = null,
        RoomTheme theme = RoomTheme.Study,
        string? uncoverHint = null)
    {
        ScenePath = scenePath;
        Theme = theme;
        MinimumTrayPeak = minimumTrayPeak;
        HiddenItemCount = hiddenItemCount;
        UncoverHint = uncoverHint;
        Orders = orders.Select(order => new OrderProgress(order.Category, CategoryNames[order.Category], order.Quantity)).ToArray();
        TutorialSteps = tutorial ?? [];
    }
}
