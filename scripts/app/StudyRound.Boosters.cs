using DTidyRoom.Orders;
using DTidyRoom.Tray;
using Godot;
using TidyRoom.World;

namespace TidyRoom.App;

public partial class StudyRound
{
    private readonly BoosterBar _bar = new() { Name = "BoosterBar" };
    private readonly BoosterOutline _outline = new() { Name = "TargetOutline", Visible = false };
    private RoomItem? _hint;
    private Booster? _requested;
    private bool _expanding;
    private bool _returning;
    private bool BoosterBusy => _expanding || _returning || _requested.HasValue;

    private bool CanUse(Booster kind)
    {
        if (!_playing || CurrentLevel.IsTutorial || _guidedItem != null || _expanding || _returning) return false;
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

    private void RefreshTools()
    {
        _bar.Visible = _playing && !CurrentLevel.IsTutorial;
        if (_bar.Visible) _bar.Refresh(_progress.Tools, _progress.Coins, CanUse, InLesson || _expanding, _requested);
    }

    private void RequestTool(Booster kind)
    {
        if (_settings.IsOpen || BoosterBusy || !CanUse(kind)) return;
        _cameraControls.CancelGesture();
        _requested = kind;
        RefreshOffers();
    }

    private void ApplyRequestedTool()
    {
        if (_requested is not { } kind || _pendingPicks.Count != 0 || !_feedback.IsSettled) return;
        _requested = null;
        if (_settings.IsOpen || !CanUse(kind))
        {
            RefreshOffers();
            return;
        }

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

    private RoomItem? FindHint() => InLesson ? _room.FindItem("book_8") : SelectHint(_orders, _room);

    internal static RoomItem? SelectHint(OrderBook orders, RoomStage room)
    {
        RoomItem? best = null;
        OrderProgress? bestOrder = null;
        for (int slot = 0; slot < OrderBook.MaxSlots; slot++)
        {
            if (orders.GetOrder(slot) is not { } order ||
                FindOrderTarget(room, order.CategoryId) is not { } candidate) continue;

            // Visit slots left to right. Equal completion fractions keep the earlier slot.
            if (best != null && bestOrder != null)
            {
                if (candidate.IsConcealed && !best.IsConcealed) continue;
                if (candidate.IsConcealed == best.IsConcealed &&
                    (long)order.Collected * bestOrder.Quantity <= (long)bestOrder.Collected * order.Quantity) continue;
            }
            best = candidate;
            bestOrder = order;
        }
        return best;
    }

    private static RoomItem? FindOrderTarget(RoomStage room, string categoryId)
    {
        RoomItem? hidden = null;
        foreach (var item in room.Remaining)
        {
            if (item.CategoryId != categoryId) continue;
            if (!item.IsConcealed) return item;
            hidden ??= item;
        }
        return hidden;
    }

    private void SetHint(RoomItem? item)
    {
        if (item != _hint)
        {
            if (item == null) _cameraControls.ReleaseHint();
            else _cameraControls.FocusHint(item.FocusPosition);
        }
        _hint = item;
        if (item == null) _outline.Clear();
        else _outline.Track(_camera, item);
    }

    private void UseLens()
    {
        if (FindHint() is not { } item ||
            !Spend(Booster.Lens, Checkpoint(_unlocks) with { Hint = item.ItemId })) return;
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
        _returning = true;
        if (InLesson) _orderPanel.DimTutorial();
        Vector2 destination = _cameraControls.FrameReturn(_room.ReturnPosition(returned));
        _orderPanel.ReturnItem(_trayPanel.StoredIcon(returned), destination, () =>
        {
            // The save is already committed. Keep the existing stack in place until landing.
            RestoreAfterUndo(previous);
            _returning = false;
            _audio.Play(StudySound.Stored);
            RefreshOffers();
        });
    }

    private void RestoreAfterUndo(RoundCheckpoint previous)
    {
        _unlocks = previous.Unlocks;
        _expansions.Clear();
        _expansions.AddRange(previous.Expansions!);
        _roundPickups.Clear();
        _room.ShowItems(CurrentLevel.Orders);
        _tray = new TrayInventory(_unlocks.Capacity);
        _orders = new OrderBook(CurrentLevel.Orders);
        if (!RestoreRound(previous.Pickups))
            throw new InvalidOperationException("Could not restore the previous pickup");
        if (_trayPanel.TemporaryCount != _tray.TemporaryCount)
            _trayPanel.RestoreTemporary(_tray.TemporaryCount);
        _feedback.RestoreTray();
        _feedback.RenderTray(animateMoves: true);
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
