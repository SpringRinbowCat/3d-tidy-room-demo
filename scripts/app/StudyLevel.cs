using DTidyRoom.Orders;
using TidyRoom.World;

namespace TidyRoom.App;

internal sealed class StudyLevel
{
    public sealed record TutorialStep(string ItemId, string Hint);

    // This is an opening sequence in the first numbered round, not the tutorial level.
    private static readonly TutorialStep[] HiddenItemGuide =
    [
        new("folder_1_top", "拿开上层的档案盒，看看后面藏着什么。"),
        new("book_1", "点击刚露出来的课本。")
    ];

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
        ["radio"] = "收音机",
        ["album"] = "相册",
        ["tin"] = "铁盒",
        ["parcel"] = "包裹",
        ["satchel"] = "手提包",
        ["landscape"] = "画框",
        ["photo"] = "照片",
        ["stamp"] = "印章",
        ["sticky"] = "便签",
        ["ruler"] = "直尺",
        ["tape"] = "胶带",
        ["case"] = "铅笔盒",
        ["ribbon"] = "礼盒",
        ["paint"] = "水彩盘",
        ["phone"] = "手机",
        ["clock"] = "闹钟",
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
            minimumTrayPeak: 1, hiddenItemCount: 1,
            orders: [(Book, 4), (Mug, 4), (ArchiveBox, 4)],
            tutorial:
            [
                new("book_1", "点击第一本课本，把它放进上方的订单箱。"),
                new("book_3", "点击矮柜上的第二本课本。"),
                new("book_5", "点击地毯上的第三本课本。"),
                new("archive_box_7_top", "最后一本课本藏在档案盒后面。点击上层档案盒，先放入暂存区。"),
                new("book_7", "点击刚露出的课本，完成课本订单。")
            ]),
        new StudyLevel(
            scenePath: "res://scenes/levels/study.tscn",
            minimumTrayPeak: 1, hiddenItemCount: 2,
            orders: [(Book, 4), (Notebook, 4), (ArchiveBox, 4), (Mug, 4), (Pen, 4)]),
        new StudyLevel(
            scenePath: "res://scenes/levels/bedroom.tscn",
            minimumTrayPeak: 2, hiddenItemCount: 4,
            orders: [(Slippers, 4), (Socks, 4), (SleepMask, 4), (Pillow, 4), (Shirt, 4)],
            theme: RoomTheme.Bedroom),
        new StudyLevel(
            scenePath: "res://scenes/levels/sketch.tscn",
            minimumTrayPeak: 2, hiddenItemCount: 8,
            orders: [("case", 7), ("phone", 5), ("sticky", 4), ("radio", 4),
                (Book, 6), ("clock", 5), ("photo", 4), (Folder, 6), ("parcel", 4), ("album", 4),
                ("tape", 5), (Pen, 5), ("paint", 5), ("satchel", 4),
                ("stamp", 4), ("ribbon", 4), (Mug, 4)]),
        new StudyLevel(
            scenePath: "res://scenes/levels/holiday.tscn",
            minimumTrayPeak: 2, hiddenItemCount: 8,
            orders: [(Slippers, 6), ("phone", 5), ("photo", 5), ("satchel", 4),
                ("clock", 4), (Book, 4), (Socks, 5), (SleepMask, 5), (Pillow, 4), (Shirt, 4),
                ("tape", 5), ("sticky", 5), ("radio", 4), (Mug, 4),
                ("paint", 4), ("ribbon", 6), ("case", 6)],
            theme: RoomTheme.Bedroom),
        new StudyLevel(
            scenePath: "res://scenes/levels/correspondence.tscn",
            minimumTrayPeak: 4, hiddenItemCount: 17,
            orders: [("phone", 5), ("sticky", 6), ("case", 7), ("tape", 6), ("stamp", 6),
                ("phone", 5), ("sticky", 7), ("radio", 4),
                (Book, 4), (Notebook, 4), ("clock", 5), (Mug, 5),
                (Book, 4), (Notebook, 4), (ArchiveBox, 4), ("tin", 4),
                ("photo", 5), (Folder, 5), ("ruler", 5), ("paint", 6), (Pen, 6),
                ("photo", 5), (Folder, 6), ("ruler", 5), ("album", 7), ("parcel", 7),
                ("tape", 6), (Pen, 6), ("paint", 6), ("landscape", 4), ("satchel", 4),
                ("ribbon", 7), ("stamp", 6), ("clock", 5), ("case", 7), (Mug, 5), ("ribbon", 7)])
    ];

    // Resume rounds with their original placements and order queue.
    private static IReadOnlyList<StudyLevel> Previous { get; } =
    [
        new StudyLevel(
            scenePath: "res://scenes/levels/bedroom-weekend.tscn",
            minimumTrayPeak: 2, hiddenItemCount: 4,
            orders: [(SleepMask, 4), (Socks, 4), (Pillow, 4), (Shirt, 4), (Slippers, 4),
                ("phone", 4), ("case", 4), (Book, 4), (Mug, 4), ("clock", 4),
                ("ribbon", 4), ("paint", 4), (Shirt, 4), ("phone", 4), (Notebook, 4),
                (Slippers, 4), (Pillow, 4), ("paint", 4), ("case", 4), ("ribbon", 4)],
            theme: RoomTheme.Bedroom),
        new StudyLevel(
            scenePath: "res://scenes/levels/study-atelier.tscn",
            minimumTrayPeak: 2, hiddenItemCount: 4,
            orders: [(Book, 4), (Notebook, 4), (ArchiveBox, 4), ("paint", 4), (Mug, 4),
                ("case", 4), (Pen, 4), ("phone", 4), ("ribbon", 4), (Folder, 4),
                ("clock", 4), (ArchiveBox, 4), (Pen, 4), ("paint", 4), ("phone", 4),
                (Mug, 4), ("case", 4), (Folder, 4), ("ribbon", 4), ("clock", 4)]),
        new StudyLevel(
            scenePath: "res://scenes/levels/study-mail.tscn",
            minimumTrayPeak: 4, hiddenItemCount: 7,
            orders: [(Book, 4), (Notebook, 4), ("photo", 4), (ArchiveBox, 6),
                ("sticky", 5), ("ribbon", 6), ("phone", 6), ("ruler", 4), (Mug, 5),
                ("tape", 6), (Pen, 5), ("stamp", 5), ("paint", 6), (Folder, 5),
                ("case", 6), ("clock", 5), ("tape", 5), (ArchiveBox, 5), ("sticky", 6),
                (Mug, 6), ("stamp", 6), ("phone", 5), ("clock", 6), (Folder, 6),
                (Pen, 6), ("case", 6), ("ruler", 4), ("paint", 6), ("sticky", 5),
                ("stamp", 5), (Mug, 5), (ArchiveBox, 5), ("tape", 5), ("ribbon", 6),
                (Pen, 5), (Folder, 5), ("phone", 5), ("clock", 5)])
    ];

    // Only the first tool lesson uses the concealed notebook as a one-item order.
    // The other three notebooks are independent props, never stack supports.
    internal static StudyLevel LensPractice { get; } = new(
        scenePath: Sequence[1].ScenePath, minimumTrayPeak: 4, hiddenItemCount: 2,
        orders: [(Book, 4), (Notebook, 1), (ArchiveBox, 4), (Mug, 4), (Pen, 4)])
    {
        InactiveItems = new HashSet<string>(StringComparer.Ordinal) { "notebook_7", "notebook_12", "notebook_15" }
    };

    internal IReadOnlySet<string>? InactiveItems { get; private init; }

    public bool IsTutorial => TutorialSteps.Count > 0;

    public IReadOnlyList<TutorialStep> OpeningGuide(int number, bool hiddenItemCompleted, IReadOnlyList<string> pickups)
    {
        if (IsTutorial) return TutorialSteps;
        if (number != 1 || Theme != RoomTheme.Study || hiddenItemCompleted) return [];
        // Older saves may be mid-round with a different opening. Never force a
        // missing target or an extra tray pickup into such a checkpoint.
        if (pickups.Count == 0) return HiddenItemGuide;
        if (pickups.Count == 1 && pickups[0] == HiddenItemGuide[0].ItemId) return [HiddenItemGuide[1]];
        return [];
    }

    public static StudyLevel ForNumber(int number) =>
        Sequence[number == 0 ? 0 : 1 + (number - 1) % (Sequence.Count - 1)];

    public static StudyLevel ForCheckpoint(RoundCheckpoint round) =>
        round.SingleNotebook && round.LevelIndex == 1 && round.ScenePath == LensPractice.ScenePath
            ? LensPractice
            : Resolve(round.Theme, round.ScenePath) ?? throw new InvalidOperationException("Unknown checkpoint scene");

    internal static StudyLevel? Resolve(RoomTheme theme, string? path) =>
        Sequence.Concat(Previous).FirstOrDefault(level => !level.IsTutorial && level.Theme == theme &&
            (path == null || path == level.ScenePath));

    public string ScenePath { get; }
    public IReadOnlyList<OrderProgress> Orders { get; }
    public IReadOnlyList<TutorialStep> TutorialSteps { get; }
    public RoomTheme Theme { get; }
    public int MinimumTrayPeak { get; }
    public int HiddenItemCount { get; }

    private StudyLevel(
        string scenePath,
        int minimumTrayPeak,
        int hiddenItemCount,
        IReadOnlyList<(string Category, int Quantity)> orders,
        IReadOnlyList<TutorialStep>? tutorial = null,
        RoomTheme theme = RoomTheme.Study)
    {
        ScenePath = scenePath;
        Theme = theme;
        MinimumTrayPeak = minimumTrayPeak;
        HiddenItemCount = hiddenItemCount;
        Orders = orders.Select(order => new OrderProgress(order.Category, CategoryNames[order.Category], order.Quantity)).ToArray();
        TutorialSteps = tutorial ?? [];
    }
}
