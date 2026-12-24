using TidyRoom.World;

namespace TidyRoom.App;

public partial class StudyRound
{
    private bool _lessonPending;
    private bool InLesson => _levelIndex == 1 && _progress.Lesson is not (ToolLesson.NotStarted or ToolLesson.Complete);

    private Booster? RequiredTool => !InLesson || _lessonPending ? null : _progress.Lesson switch
    {
        ToolLesson.Lens => Booster.Lens,
        ToolLesson.Undo => Booster.Undo,
        ToolLesson.Space => Booster.Space,
        _ => null
    };

    private RoundCheckpoint? _pausedRound;

    private const string LessonCover = "folder_6";
    private const string HiddenNotebook = "notebook_2";
    private static readonly string[] FillItems = ["pen_5", "pen_14", "pen_16", "pen_9"];
    private bool SingleNotebook => CurrentLevel == StudyLevel.LensPractice;
    private string LessonTarget => SingleNotebook ? HiddenNotebook : "book_8";

    // A checkpoint from before the tools update can have just one item left.
    // Run the lesson on the initial layout, keeping that checkpoint intact.
    private RoundCheckpoint? LessonLayout(int index, RoundCheckpoint? saved)
    {
        _pausedRound = null;
        if (index != 1 || saved == null || _progress.Lesson == ToolLesson.Complete) return saved;
        if (!saved.Practice && _progress.Lesson != ToolLesson.NotStarted) return saved;

        _pausedRound = saved with { Practice = true };
        _progress.Checkpoint = _pausedRound;
        List<string> picks = [];
        if (_progress.Lesson is ToolLesson.Take or ToolLesson.Store or ToolLesson.Undo or ToolLesson.Fill or ToolLesson.Space)
            picks.Add(LessonCover);
        if (_progress.Lesson is ToolLesson.Store or ToolLesson.Undo or ToolLesson.Fill or ToolLesson.Space)
            picks.Add(HiddenNotebook);
        if (_progress.Lesson == ToolLesson.Undo) picks.Add("pen_9");
        if (_progress.Lesson == ToolLesson.Space) picks.AddRange(FillItems);
        return new RoundCheckpoint(1, picks.ToArray(), RoomTheme.Study, default, [],
            StudyLevel.LensPractice.ScenePath, SingleNotebook: true);
    }

    private void PrepareLesson()
    {
        if (_levelIndex != 1 || _progress.Lesson == ToolLesson.Complete) return;
        if (_progress.Lesson == ToolLesson.NotStarted)
        {
            _progress.Tools += new Stock(1, 1, 1);
            _progress.Lesson = ToolLesson.Inspect;
            SaveProgress();
        }

        // A player can decline a checkpoint after paying for the guided lens
        // or after storing the practice pen. Resume just the unfinished action.
        if (_progress.Lesson == ToolLesson.Undo && _roundPickups.LastOrDefault() != "pen_9")
            _progress.Lesson = ToolLesson.Store;
        if (SingleNotebook && _progress.Lesson == ToolLesson.Take && _room.FindItem(LessonCover) != null)
            _progress.Lesson = ToolLesson.Reveal;
        if (_progress.Lesson is ToolLesson.Reveal or ToolLesson.Take && _room.FindItem(LessonTarget) is { } item)
        {
            if (!_hints.Contains(item)) _hints.Add(item);
            if (_progress.Lesson == ToolLesson.Reveal)
                _outline.Track(_camera, [_room.FindItem(LessonCover)!]);
            else _outline.Track(_camera, _hints);
        }
        if (_progress.Lesson is ToolLesson.Fill or ToolLesson.Space)
            _progress.Lesson = TrayAlmostFull ? ToolLesson.Space : ToolLesson.Fill;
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
        _orderPanel.DimTutorial();
        _orderPanel.SetTutorialHint(null);
    }

    private bool TrayAlmostFull => _tray.Count == _tray.Capacity - 1;

    private void InspectOrder()
    {
        if (!_playing || _lessonPending || !InLesson || _progress.Lesson != ToolLesson.Inspect) return;
        _inspection.Clear();
        _inspection.Layer = 5;
        _progress.Lesson = ToolLesson.Lens;
        SaveProgress();
        QueueLessonStep();
        RefreshOffers();
    }

    private void UpdateLesson()
    {
        if (!_playing || !InLesson || _settings.IsOpen) return;
        if (_lessonPending && !_returning && _feedback.IsSettled)
        {
            _lessonPending = false;
            string? id = _progress.Lesson switch
            {
                ToolLesson.Reveal => LessonCover,
                ToolLesson.Take => LessonTarget,
                ToolLesson.Store => "pen_9",
                ToolLesson.Fill => FillItems.First(key => _room.FindItem(key) != null),
                _ => null
            };
            if (id != null)
            {
                _guidedItem = _room.FindItem(id) ?? throw new InvalidOperationException($"Missing guided pickup {id}");
                _tutorialFocus = _guidedItem.GetNodeOrNull<Godot.Marker3D>("TutorialFocus");
            }
            if (_progress.Lesson == ToolLesson.Inspect)
            {
                _inspection.Track(_camera, _room.Remaining.Where(item => !item.IsConcealed).ToArray());
                _inspection.Layer = DTidyRoom.Orders.OrderPanel.TutorialLayer + 4;
            }
            _orderPanel.SetTutorialHint(_progress.Lesson switch
            {
                ToolLesson.Inspect => "亮起的物件里没有笔记本，它被挡住了。点击上方的笔记本订单。",
                ToolLesson.Lens => "点击放大镜，找出笔记本藏在哪里。",
                ToolLesson.Reveal => "笔记本藏在档案盒后面！点击发光的档案盒，把它移开。",
                ToolLesson.Take => "找到了！点击发光的物件。",
                ToolLesson.Store => "试着把这支钢笔放进暂存区。",
                ToolLesson.Undo => "拿错了？点击撤回，把钢笔放回原位。",
                ToolLesson.Fill => $"继续点击手指指向的钢笔，试着只留一个空格。（{_tray.Count} / {_tray.Capacity}）",
                ToolLesson.Space => "只剩一个空格了！点击 +3，增加三个临时暂存格。",
                _ => null
            });
            RefreshOffers();
        }
        if (!_lessonPending && _progress.Lesson == ToolLesson.Inspect) _orderPanel.FocusHiddenOrder();
        if (RequiredTool is { } kind)
            _orderPanel.FocusTutorial(_bar.FocusCenter(kind), BoosterBar.FocusRadius);
    }

    private void AfterPracticePickup()
    {
        if (_progress.Lesson == ToolLesson.Reveal)
        {
            _progress.HiddenItemGuideCompleted = true;
            _outline.Track(_camera, _hints);
        }
        if (_progress.Lesson == ToolLesson.Take && SingleNotebook) _cameraControls.FrameLesson();
        _progress.Lesson = _progress.Lesson switch
        {
            ToolLesson.Reveal => ToolLesson.Take,
            ToolLesson.Take => ToolLesson.Store,
            ToolLesson.Store => ToolLesson.Undo,
            ToolLesson.Fill => TrayAlmostFull ? ToolLesson.Space : ToolLesson.Fill,
            _ => throw new InvalidOperationException("Unexpected lesson pickup")
        };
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
                Booster.Lens => SingleNotebook ? ToolLesson.Reveal : ToolLesson.Take,
                Booster.Undo => TrayAlmostFull ? ToolLesson.Space : ToolLesson.Fill,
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
            if (guided) _settings.ShowWriteFailure(() => RequestTool(kind), ShowHome);
            return false;
        }
        if (guided)
        {
            if (kind == Booster.Space) ClearTutorial();
            else QueueLessonStep();
        }
        return true;
    }

    private Unlock? _freeStep;
    private bool _openingFreeSlot;
    private bool FreeLesson => _freeStep != null || _openingFreeSlot;

    private void BeginFreeUnlocks()
    {
        if (_levelIndex != 2 || _progress.ExpansionLearned || _roundPickups.Count != 0) return;
        _freeStep = !_unlocks.CoinTray ? Unlock.CoinTray : !_orders.Expanded ? Unlock.Order : null;
        if (_freeStep == null) return;
        _settings.SetTutorialBlocked(true);
        _cameraControls.GestureLocked = true;
        _orderPanel.SetTutorialHint(_freeStep == Unlock.CoinTray
            ? "点击「免费」，本局就能多用一个暂存格。"
            : "点击「免费」开启第三个订单栏，本局可以同时收集三种物件。");
    }

    private void UpdateFreeUnlocks()
    {
        if (!FreeLesson || !_playing || _settings.IsOpen) return;
        if (_openingFreeSlot)
        {
            if (!_orders.Expanded || !_feedback.IsSettled) return;
            _openingFreeSlot = false;
            ClearTutorial();
            RefreshOffers();
            return;
        }
        _orderPanel.FocusControl(_freeStep == Unlock.Order ? _orderPanel.PreviewButton : _trayPanel.CoinButton);
    }

    private void GrantFreeSlot(Unlock kind, RoundUnlocks next)
    {
        var previous = _progress.Checkpoint;
        _progress.Checkpoint = Checkpoint(next);
        _progress.ExpansionLearned = next.CoinTray && next.OrderAt.HasValue;
        if (!SaveProgress())
        {
            _progress.ExpansionLearned = false;
            _progress.Checkpoint = previous;
            _settings.ShowWriteFailure(() => RequestUnlock(kind), ShowHome);
            return;
        }
        _freeStep = null;
        _openingFreeSlot = true;
        _orderPanel.ClearTutorialFocus();
        _orderPanel.SetTutorialHint(null);
        ApplyUnlock(kind, next, () =>
        {
            _openingFreeSlot = false;
            BeginFreeUnlocks();
            RefreshOffers();
        });
    }
}
