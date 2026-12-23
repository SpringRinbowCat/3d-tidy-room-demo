namespace TidyRoom.App;

public partial class StudyRound
{
    private bool _lessonPending;
    private bool InLesson => _levelIndex == 1 && _progress.Lesson is > ToolLesson.NotStarted and < ToolLesson.Complete;

    private bool TeachingToggle => InLesson && _progress.Lesson == ToolLesson.Lens && !_progress.BarIntroduced;

    private Booster? RequiredTool => !InLesson || _lessonPending || TeachingToggle ? null : _progress.Lesson switch
    {
        ToolLesson.Lens => Booster.Lens,
        ToolLesson.Undo => Booster.Undo,
        ToolLesson.Space => Booster.Space,
        _ => null
    };

    private RoundCheckpoint? _pausedRound;

    // A checkpoint from before the tools update can have just one item left.
    // Run the lesson on the initial layout, keeping that checkpoint intact.
    private RoundCheckpoint? LessonLayout(RoundCheckpoint? saved)
    {
        _pausedRound = null;
        if (_levelIndex != 1 || saved == null || _progress.Lesson == ToolLesson.Complete) return saved;
        if (!saved.Practice && (_progress.Lesson != ToolLesson.NotStarted ||
            (saved.Unlocks == default && saved.Pickups is ["folder_1_top"] or ["folder_1_top", "book_1"])))
            return saved;

        _pausedRound = saved with { Practice = true };
        _progress.Checkpoint = _pausedRound;
        List<string> picks = ["folder_1_top", "book_1"];
        if (_progress.Lesson >= ToolLesson.Store) picks.Add("book_8");
        if (_progress.Lesson == ToolLesson.Undo) picks.Add("pen_9");
        return new RoundCheckpoint(1, picks.ToArray(), CurrentLevel.Theme, default, [], CurrentLevel.ScenePath);
    }

    private void PrepareLesson()
    {
        if (_levelIndex != 1 || _progress.Lesson == ToolLesson.Complete) return;
        if (_progress.Lesson == ToolLesson.NotStarted)
        {
            _progress.Tools += new Stock(1, 1, 1);
            _progress.Lesson = ToolLesson.Lens;
            SaveProgress();
        }

        // A player can decline a checkpoint after paying for the guided lens
        // or after storing the practice pen. Resume just the unfinished action.
        if (_progress.Lesson == ToolLesson.Undo && _roundPickups.LastOrDefault() != "pen_9")
            _progress.Lesson = ToolLesson.Store;
        if (_progress.Lesson == ToolLesson.Take && _hint == null) SetHint(_room.FindItem("book_8"));
        if (_activeGuide.Count == 0) QueueLessonStep();
    }

    private void QueueLessonStep()
    {
        _pendingPicks.Clear();
        _cameraControls.CancelGesture();
        _cameraControls.GestureLocked = true;
        _settings.SetTutorialBlocked(true);
        _guidedItem = null;
        _tutorialFocus = null;
        _lessonPending = true;
        _orderPanel.SetTutorialHint(null);
    }

    private void UpdateLesson()
    {
        if (!_playing || !InLesson || _settings.IsOpen) return;
        if (_lessonPending && _feedback.IsSettled)
        {
            _lessonPending = false;
            _guidedItem = _progress.Lesson switch
            {
                ToolLesson.Take => _hint ?? throw new InvalidOperationException("Missing guided hint"),
                ToolLesson.Store => _room.FindItem("pen_9") ?? throw new InvalidOperationException("Missing practice pen"),
                _ => null
            };
            _orderPanel.SetTutorialHint(_progress.Lesson switch
            {
                ToolLesson.Lens when TeachingToggle => "点击箭头展开道具栏。挡住视线时，再点一次就能收起。",
                ToolLesson.Lens => "找不到物件？试试放大镜吧！",
                ToolLesson.Take => "找到了！点击发光的物件。",
                ToolLesson.Store => "先把这支钢笔放入暂存区。",
                ToolLesson.Undo => "拿错了？使用撤回把它放回原位。",
                ToolLesson.Space => "空间不够？使用扩容增加 3 个临时暂存格。",
                _ => null
            });
            RefreshOffers();
        }
        if (TeachingToggle && !_lessonPending && _guidedItem == null)
            _orderPanel.FocusTutorial(_bar.ToggleCenter, 33);
        else if (RequiredTool is { } kind)
            _orderPanel.FocusTutorial(_bar.Center(kind), BoosterBar.FocusRadius);
    }

    private void AfterPracticePickup()
    {
        _progress.Lesson = _progress.Lesson == ToolLesson.Take ? ToolLesson.Store : ToolLesson.Undo;
        QueueLessonStep();
    }

    // Spend and advance in the same save. A failed write must leave the current
    // step usable and must never ask the player to pay for a free lesson.
    private bool Spend(Booster kind, RoundCheckpoint? next)
    {
        var before = _progress.Lesson;
        bool guided = InLesson;
        if (guided)
        {
            if (kind != RequiredTool || _progress.Tools[kind] == 0) return false;
            _progress.Lesson = kind switch
            {
                Booster.Lens => ToolLesson.Take,
                Booster.Undo => ToolLesson.Space,
                Booster.Space => ToolLesson.Complete,
                _ => throw new ArgumentOutOfRangeException(nameof(kind))
            };
        }
        if (_pausedRound is { } paused)
        {
            next = kind == Booster.Space
                ? paused with { Practice = false, Expansions = [.. paused.Expansions ?? [], paused.Pickups.Length] }
                : paused;
        }
        if (!_economy.Use(kind, next))
        {
            _progress.Lesson = before;
            return false;
        }
        if (guided)
        {
            if (kind == Booster.Space) ClearTutorial();
            else QueueLessonStep();
        }
        return true;
    }
}
