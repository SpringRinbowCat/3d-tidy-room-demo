using DTidyRoom.Tray;
using Godot;

namespace TidyRoom.App;

public partial class StudyRound
{
    private readonly BoosterBar _bar = new() { Name = "BoosterBar" };
    private Booster? _requested;
    private bool _expanding;
    private bool BoosterBusy => _expanding || _requested.HasValue;

    private bool CanUse(Booster kind)
    {
        if (!_playing || CurrentLevel.IsTutorial || _guidedItem != null || _expanding) return false;
        return kind switch
        {
            Booster.Space => _tray.TemporaryCount < TrayInventory.RevivalSlots,
            _ => false
        };
    }

    private void RefreshTools()
    {
        _bar.Visible = _playing && !CurrentLevel.IsTutorial;
        if (_bar.Visible) _bar.Refresh(_progress.Tools, _progress.Coins, CanUse);
    }

    private void RequestTool(Booster kind)
    {
        if (_settings.IsOpen || BoosterBusy || !CanUse(kind)) return;
        _cameraControls.CancelGesture();
        _pendingPicks.Clear();
        _requested = kind;
    }

    private void PresentTool()
    {
        if (_requested is not { } kind || !_feedback.IsSettled) return;
        _requested = null;
        if (_settings.IsOpen || !CanUse(kind)) return;
        _settings.ConfirmBooster(kind, _progress.Tools[kind], false, () =>
        {
            if (!CanUse(kind)) return;
            if (kind == Booster.Space) ExpandTray();
            _settings.SetBalance(_progress.Coins);
            RefreshOffers();
        });
    }

    private void ExpandTray()
    {
        int index = _roundPickups.Count;
        _expansions.Add(_unlocks.OrderAt == null ? ~index : index);
        if (!_economy.Use(Booster.Space, Checkpoint(_unlocks)))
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
            RefreshOffers();
        }, added);
    }
}
