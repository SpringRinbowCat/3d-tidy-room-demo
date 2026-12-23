using DTidyRoom.Orders;
using DTidyRoom.Tray;
using Godot;
using TidyRoom.World;

namespace TidyRoom.App;

public partial class StudyRound
{
    private readonly BoosterBar _bar = new() { Name = "BoosterBar" };
    private readonly BoosterOutline _outline = new();
    private RoomItem? _hint;
    private Booster? _requested;
    private bool _expanding;
    private bool BoosterBusy => _expanding || _requested.HasValue;

    private bool CanUse(Booster kind)
    {
        if (!_playing || CurrentLevel.IsTutorial || _guidedItem != null || _expanding) return false;
        if (InLesson && RequiredTool != kind) return false;
        return kind switch
        {
            Booster.Lens => _hint == null && FindHint() != null,
            Booster.Undo => _roundPickups.Count > 0 && !_revivals.Contains(_roundPickups.Count) &&
                _tray.GetSnapshot().Any(i => i?.ItemId == _roundPickups[^1]),
            Booster.Space => _tray.TemporaryCount < TrayInventory.RevivalSlots,
            _ => false
        };
    }

    private void ToggleTools()
    {
        if (!_playing || _settings.IsOpen || BoosterBusy || _guidedItem != null || _lessonPending) return;
        if (InLesson)
        {
            if (!TeachingToggle) return;
            _progress.BarIntroduced = true;
            if (!SaveProgress())
            {
                _progress.BarIntroduced = false;
                return;
            }
            QueueLessonStep();
        }
        _bar.SetFolded(!_bar.Folded);
        RefreshTools();
    }

    private void RefreshTools()
    {
        _bar.Visible = _playing && !CurrentLevel.IsTutorial;
        if (!_bar.Visible) return;
        _bar.AllowToggle(!BoosterBusy && _guidedItem == null && !_lessonPending && (!InLesson || TeachingToggle));
        _bar.Refresh(_progress.Tools, _progress.Coins, CanUse, InLesson || _expanding);
    }

    private void RequestTool(Booster kind)
    {
        if (_bar.Folded || _settings.IsOpen || BoosterBusy || !CanUse(kind)) return;
        _cameraControls.CancelGesture();
        _pendingPicks.Clear();
        _requested = kind;
    }

    private void ApplyRequestedTool()
    {
        if (_requested is not { } kind || !_feedback.IsSettled) return;
        _requested = null;
        if (_settings.IsOpen || !CanUse(kind)) return;

        switch (kind)
        {
            case Booster.Lens: UseLens(); break;
            case Booster.Space: ExpandTray(); break;
            case Booster.Undo: UndoPickup(); break;
            default: throw new ArgumentOutOfRangeException(nameof(kind));
        }
        _settings.SetBalance(_progress.Coins);
        RefreshOffers();
    }

    private RoomItem? FindHint()
    {
        if (InLesson) return _room.FindItem("book_8");
        RoomItem? hidden = null;
        foreach (var item in _room.Remaining)
        {
            if (_orders.FindSlot(item.CategoryId) < 0) continue;
            if (!item.IsConcealed) return item;
            hidden ??= item;
        }
        return hidden;
    }

    private void SetHint(RoomItem? item)
    {
        _hint = item;
        if (item == null) _outline.Clear();
        else _outline.Track(_camera, item);
    }

    private void UseLens()
    {
        if (FindHint() is not { } item ||
            !Spend(Booster.Lens, Checkpoint(_unlocks) with { Hint = item.ItemId })) return;
        _cameraControls.ResetView();
        SetHint(item);
        _audio.Play(StudySound.Delivered);
    }

    private void UndoPickup()
    {
        // Keep purchases made after the last pick. Replay the remaining history on the
        // original poses so that even a tilted book or a hidden target is restored.
        int end = _roundPickups.Count;
        int Rebase(int index) => index == end ? end - 1 : index == ~end ? ~(end - 1) : index;
        var unlocks = _unlocks.OrderAt == end ? _unlocks with { OrderAt = end - 1 } : _unlocks;
        var previous = Checkpoint(unlocks) with
        {
            Pickups = _roundPickups.Take(end - 1).ToArray(),
            Expansions = _expansions.Select(Rebase).ToArray()
        };
        bool empty = previous.Pickups.Length == 0 && unlocks == default && _expansions.Count == 0 && _hint == null;
        if (!Spend(Booster.Undo, empty ? null : previous)) return;
        string returned = _roundPickups[^1];
        _unlocks = unlocks;
        _expansions.Clear();
        _expansions.AddRange(previous.Expansions!);
        _roundPickups.Clear();
        _room.ShowItems(CurrentLevel.Orders);
        _tray = new TrayInventory(unlocks.Capacity);
        _orders = new OrderBook(CurrentLevel.Orders);
        if (!RestoreRound(previous.Pickups))
            throw new InvalidOperationException("Could not restore the previous pickup");
        if (_trayPanel.TemporaryCount != _tray.TemporaryCount)
            _trayPanel.RestoreTemporary(_tray.TemporaryCount);
        _feedback.RestoreTray();
        _feedback.RenderTray(animateMoves: true);
        _room.FindItem(returned)!.Highlight();
        _audio.Play(StudySound.Stored);
    }

    private void ExpandTray()
    {
        int index = _roundPickups.Count;
        _expansions.Add(_unlocks.OrderAt == null ? ~index : index);
        if (!Spend(Booster.Space, Checkpoint(_unlocks)))
        {
            _expansions.RemoveAt(_expansions.Count - 1);
            return;
        }
        _expanding = true;
        _settings.SetTutorialBlocked(true);
        int added = _tray.FillTemporaryCapacity();
        _audio.Play(StudySound.Delivered);
        _trayPanel.AddTemporary(() =>
        {
            _feedback.RestoreTray();
            _feedback.RenderTray(animateMoves: false);
        }, () =>
        {
            _expanding = false;
            _settings.SetTutorialBlocked(false);
            if (_pausedRound != null) StartChallenge(1, _progress.Checkpoint);
            else RefreshOffers();
        }, added);
    }
}
