using DTidyRoom.Orders;
using Godot;
using TidyRoom.App;
using TidyRoom.World;

namespace TidyRoom.Tests;

/// <summary>Run from Test-Play.ps1. Exercises real viewport events and isolated disk saves.</summary>
public partial class PlayChecks : Node
{
    private PackedScene _mainScene = null!;
    private Node _game = null!;
    private readonly List<StudySound> _sounds = [];
    private RoomStage Room => _game.GetNode<RoomStage>("RoomStage");
    private Camera3D Camera => _game.GetNode<Camera3D>("Camera3D");

    public override async void _Ready()
    {
        try
        {
            string profile = OS.GetEnvironment("TIDY_TEST_PROFILE");
            if (profile.Length == 0 || !ProjectSettings.GlobalizePath("user://").Replace('\\', '/')
                .StartsWith(profile.Replace('\\', '/') + "/", StringComparison.OrdinalIgnoreCase) ||
                Godot.FileAccess.FileExists("user://study-progress.cfg"))
                throw new InvalidOperationException("A fresh, isolated test profile is required");

            if (DisplayServer.GetName() == "headless")
                GetWindow().ContentScaleAspect = Window.ContentScaleAspectEnum.Keep;
            // Reload fresh nodes from one live template, just as a running game
            // keeps its main scene alive across all level changes.
            _mainScene = GD.Load<PackedScene>("res://scenes/main.tscn");
            await Boot();
            if (!GetViewport().GetVisibleRect().Size.IsEqualApprox(new Vector2(1600, 900)) ||
                !Mathf.IsEqualApprox(Camera.Fov, 8))
                throw new InvalidOperationException($"Unexpected play viewport {GetViewport().GetVisibleRect().Size} FOV {Camera.Fov}");
            var music = (HSlider)_game.FindChild("MusicVolume", true, false);
            var effects = (HSlider)_game.FindChild("EffectsVolume", true, false);
            music.Value = 0;
            effects.Value = 65;
            await Boot();
            if (!AudioServer.IsBusMute(AudioServer.GetBusIndex("Music")) ||
                !Mathf.IsEqualApprox(AudioServer.GetBusVolumeLinear(AudioServer.GetBusIndex("Effects")), .65f) ||
                _game.GetNode<AudioStreamPlayer>("StudyAudio/StudyMusic").Bus != "Music" ||
                _game.GetNode<AudioStreamPlayer>("StudyAudio/Stored").Bus != "Effects")
                throw new InvalidOperationException("Independent audio settings failed");
            var effectsPlayers = Enum.GetValues<StudySound>()
                .Select(sound => _game.GetNode<AudioStreamPlayer>($"StudyAudio/{sound}")).ToArray();
            var orderUnlock = _game.GetNode<AudioStreamPlayer>("StudyAudio/OrderUnlocked");
            var trayUnlock = _game.GetNode<AudioStreamPlayer>("StudyAudio/TrayUnlocked");
            if (effectsPlayers.Any(p => p.Bus != "Effects" || p.Stream == null || p.Stream.GetLength() <= 0) ||
                orderUnlock.Stream != trayUnlock.Stream || orderUnlock.PitchScale != trayUnlock.PitchScale ||
                orderUnlock.VolumeDb != trayUnlock.VolumeDb ||
                effectsPlayers.Select(p => p.Stream).Distinct().Count() != effectsPlayers.Length - 1)
                throw new InvalidOperationException("Missing, reused or misrouted effect");
            await CheckRequiredWheel();
            await Play(0);
            await Delay(2);
            if (_sounds.Count(s => s == StudySound.Coins) != 8)
                throw new InvalidOperationException("Expected eight tutorial coin arrivals");
            await Click("PrimaryChoice");
            if (_sounds.Count(s => s == StudySound.Coins) != 8)
                throw new InvalidOperationException("Closing a completed flight replayed coins");
            await Click("PlayLevel");
            for (int number = 1; number < StudyLevel.Sequence.Count; number++)
            {
                await Play(number);
                await CheckTransition(number, viaHome: number == 3);
            }
            if (Room.GetNode("Level").SceneFilePath != StudyLevel.ForNumber(1).ScenePath)
                throw new InvalidOperationException("Round six did not cycle back to the study");

            // The reward interruption case returns home on level three. Also
            // exercise the direct button before any bonus is requested.
            string last = await ResumeFinalPickup(3);
            BeginTransitionTiming();
            Tap(Target(Room.FindItem(last)!));
            await WaitForResult();
            await Delay(.4);
            await CheckTransition(3, viaHome: false);

            await CheckArrivalTap();
            await CheckToolPlate();
            await CheckHold();
            await CheckRoomInteractions(1);
            await CheckRoomInteractions(2);
            await CheckFallingAlbum();
            await InterruptBridge();
            await CheckRevive();
            await CheckLens();
            await CheckMultipleHints();
            await CheckUndo();
            await CheckLegacyLesson();
            CheckBoosterPayment();
            await CheckExpansion();
            await CheckUnlockOffers();
            await CheckResumeChoices();
            await CheckLessonRestart();
            await CheckWriteFailure();
            await CheckSettlementRetry();
            CheckSlowStorage();
            await CheckStorage();
            await CheckAudioShutdown();
            _game.QueueFree();
            await Frame();
            GD.Print("Play checks passed");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    private ulong _previousTick;
    private ulong _peakFrame;

    private async Task WaitForResult()
    {
        // In headless runs several hundred simulated frames can elapse before
        // the OS has scheduled the disk worker. Keep a wall-time deadline too.
        ulong deadline = Time.GetTicksMsec() + 5000;
        for (int frames = 0; !Button("PrimaryChoice").IsVisibleInTree(); frames++)
        {
            if (frames >= 300 && Time.GetTicksMsec() >= deadline)
                throw new TimeoutException($"Missing result dialog after {frames} frames, peak {_peakFrame / 1000.0:F2}ms");
            await Frame();
        }
    }

    private void BeginTransitionTiming()
    {
        _previousTick = Time.GetTicksUsec();
        _peakFrame = 0;
    }

    // Fixed FPS controls the simulation delta. Use wall time for stalls, including
    // the preload, result animation, optional home detour and first playable frame.
    public override void _Process(double delta)
    {
        if (_previousTick == 0) return;
        ulong now = Time.GetTicksUsec();
        _peakFrame = Math.Max(_peakFrame, now - _previousTick);
        _previousTick = now;
    }

    private async Task CheckTransition(int number, bool viaHome)
    {
        var choice = Button(viaHome ? "SecondaryChoice" : "PrimaryChoice");
        if (_previousTick == 0 || !choice.IsVisibleInTree() || choice.Disabled)
            throw new InvalidOperationException($"Missing result for {number}");
        ulong start = Time.GetTicksUsec();
        choice.EmitSignal(BaseButton.SignalName.Pressed);
        ulong dispatch = Time.GetTicksUsec() - start;
        await Frame();
        ulong first = Time.GetTicksUsec() - start;
        if (viaHome)
        {
            await Delay(1.6);
            if (_sounds.Count(s => s == StudySound.Coins) != 1)
                throw new InvalidOperationException("Early close should combine both pending reward cues");
            await Click("PlayLevel");
        }
        else await Delay(1.6);
        _previousTick = 0;
        if (!Button("SettingsButton").IsVisibleInTree() || !Room.Remaining.Any() ||
            Room.GetNode("Level").SceneFilePath != StudyLevel.ForNumber(number + 1).ScenePath)
            throw new InvalidOperationException($"Transition {number} did not reach play");
        string sample = $"Transition {number} home={viaHome} dispatch={dispatch / 1000.0:F2}ms " +
            $"first={first / 1000.0:F2}ms peak={_peakFrame / 1000.0:F2}ms";
        GD.Print(sample);
        if (DisplayServer.GetName() == "headless") return;
        if (_peakFrame >= 100_000) throw new InvalidOperationException($"Transition stalled: {sample}");
        if (_peakFrame > 50_000) GD.PushWarning($"Long frame: {sample}");
    }

    private async Task StartLesson()
    {
        if (Button("PrimaryChoice").Text != "开始整理" || !Button("SettingsButton").Disabled)
            throw new InvalidOperationException("Missing tutorial intro");
        var hand = (TextureRect)_game.FindChild("DialogHand", true, false);
        Vector2 tip = hand.GetGlobalTransform() * hand.PivotOffset;
        var button = Button("PrimaryChoice").GetGlobalRect();
        if (!hand.IsVisibleInTree() || hand.Size != new Vector2(62, 71) ||
            tip.X < button.End.X + 4 || !Mathf.IsEqualApprox(tip.Y, button.GetCenter().Y))
            throw new InvalidOperationException("Intro finger overlaps start button or points away");
        MouseClick(button.GetCenter());
        await Delay(.3);
        CheckPointer("book_1");
    }

    private Vector2 Pointer()
    {
        var hand = (TextureRect)_game.FindChild("TutorialHand", true, false);
        var tip = hand.GetGlobalTransform() * hand.PivotOffset;
        if (!hand.IsVisibleInTree() || !GetViewport().GetVisibleRect().HasPoint(tip))
            throw new InvalidOperationException($"Missing pointer at {tip}, {LabelText("TutorialHint")}");
        var mask = (ColorRect)_game.FindChild("TutorialSpotlight", true, false);
        var material = (ShaderMaterial)mask.Material;
        Vector2 center = material.GetShaderParameter("focus_point").AsVector2();
        float radius = material.GetShaderParameter("focus_radius").AsSingle();
        float scale = material.GetShaderParameter("horizontal_scale").AsSingle();
        Vector2 axis = (tip - center).Normalized();
        float edge = radius * new Vector2(axis.X * scale, axis.Y).Length();
        if (!mask.IsVisibleInTree() || tip.DistanceTo(center) < edge + 5 ||
            !axis.IsEqualApprox(Vector2.Down.Rotated(hand.Rotation)) ||
            !GetViewport().GetVisibleRect().HasPoint(tip + axis * hand.Size.Y))
            throw new InvalidOperationException($"Hand obscures or misses highlight at {center}, tip={tip}");
        return center;
    }

    private Vector2 CheckPointer(string expected)
    {
        var point = Pointer();
        foreach (bool touch in new[] { false, true })
            if (Room.PickItem(Camera, point, touch)?.ItemId != expected)
                throw new InvalidOperationException($"Pointer {point} misses {expected} for touch={touch}, got {Room.PickItem(Camera, point, touch)?.ItemId}");
        return point;
    }

    private async Task CheckRequiredWheel()
    {
        foreach (bool pinch in new[] { false, true })
        {
            await StartLesson();
            var steps = StudyLevel.ForNumber(0).TutorialSteps;
            foreach (var step in steps.Take(3))
            {
                Tap(Target(Room.FindItem(step.ItemId)!));
                await Delay(.3);
            }
            var cover = Room.FindItem(steps[3].ItemId)!;
            var mouse = (TextureRect)_game.FindChild("WheelGuide", true, false);
            var motion = mouse.GetNode<Control>("ScrollUp");
            float before = motion.Position.Y;
            if (!mouse.IsVisibleInTree() || ((Control)_game.FindChild("TutorialHand", true, false)).IsVisibleInTree())
                throw new InvalidOperationException("Expected a mouse wheel guide instead of a finger");
            int taps = _sounds.Count(s => s == StudySound.EmptyTap);
            if (pinch)
            {
                Touch(new Vector2(600, 420), true);
                GetViewport().PushInput(new InputEventScreenTouch { Position = new Vector2(800, 420), Index = 1, Pressed = true }, true);
                GetViewport().PushInput(new InputEventScreenDrag { Position = new Vector2(960, 420), Index = 1 }, true);
                GetViewport().PushInput(new InputEventScreenTouch { Position = new Vector2(960, 420), Index = 1 }, true);
                Touch(new Vector2(600, 420), false);
            }
            else
            {
                Tap(Target(cover));
                MouseClick(Target(cover));
                MouseClick(mouse.GetGlobalRect().GetCenter());
                GetViewport().PushInput(new InputEventMouseButton
                {
                    ButtonIndex = MouseButton.WheelDown, Position = Target(cover), Pressed = true
                }, true);
            }
            await Delay(.2);
            if (_sounds.Count(s => s == StudySound.EmptyTap) != taps + (pinch ? 0 : 3))
                throw new InvalidOperationException("Tutorial overlay tap feedback or pinch exclusion failed");
            if (!mouse.IsVisibleInTree() || motion.Position.Y >= before || !Mathf.IsEqualApprox(Camera.Fov, 8) ||
                Room.FindItem(cover.ItemId) == null || !LabelText("TutorialHint").Contains("滚轮"))
                throw new InvalidOperationException($"Skipped the required upward scroll or missing motion, pinch={pinch}");
            Wheel(mouse.GetGlobalRect().GetCenter());
            await Delay(.25);
            if (mouse.IsVisibleInTree() || Camera.Fov >= 8 || !LabelText("TutorialHint").Contains("暂存区"))
                throw new InvalidOperationException("Wheel did not advance to tray practice");
            CheckPointer(cover.ItemId);
            await Boot();
            if (Room.Remaining.Count() != 12) throw new InvalidOperationException("Partial tutorial was not reset");
        }
        GD.Print("Required upward wheel motion, rejected clicks and pinch, and tutorial restart passed");
    }

    private async Task Play(int number)
    {
        if (number > 0 && _sounds.Count(s => s == StudySound.EnterLevel) != 1)
            throw new InvalidOperationException($"Missing or duplicate level {number} entry sound");
        var level = StudyLevel.ForNumber(number);
        var guide = level.IsTutorial ? level.TutorialSteps : level.OpeningGuide(number, StudyProgress.Load()!.HiddenItemGuideCompleted, []);
        string[] route;
        if (number == 1)
        {
            // Undo erases the practice pick. The only retained picks are the
            // cover, the notebook and four non-matching pens.
            string[] sequence = ["folder_6", "notebook_2", "pen_5", "pen_14", "pen_16", "pen_9"];
            var prefix = sequence.Select(id => new StudyLevel.TutorialStep(id, "")).ToArray();
            var practice = StudyLevel.LensPractice;
            route = LevelChecks.FindRoute(practice, Room.Remaining.ToArray(), practice.MinimumTrayPeak, prefix)[prefix.Length..];
        }
        else route = LevelChecks.FindRoute(level, Room.Remaining.ToArray(), level.MinimumTrayPeak, guide);
        if (number == 2) await PlayFreeUnlocks();
        GD.Print($"Playing {number} with {route.Length} pickups");
        if (level.IsTutorial)
        {
            await StartLesson();
            var cover = Room.FindItem(guide[3].ItemId)!;
            Tap(Target(cover));
            await Delay(.1);
            if (Room.FindItem(cover.ItemId) == null)
                throw new InvalidOperationException("Tutorial accepted storage before three books");
        }
        if (number == 1)
        {
            if (guide.Count != 0 || !StudyProgress.Load()!.HiddenItemGuideCompleted)
                throw new InvalidOperationException("Repeated the hidden book lesson");
            await PlayLesson();
        }
        _sounds.Clear();
        foreach (string id in route)
        {
            var item = Room.FindItem(id) ?? throw new InvalidOperationException($"Lost {id}");
            // Wait only for a falling model or a final slot, never re-aim after a tap.
            if (!CanAim(item)) await Delay(.36);
            if (level.IsTutorial) await Frame();
            Vector2 point = level.IsTutorial && guide.Any(step => step.ItemId == id) ? CheckPointer(id) : Target(item);
            if (number > 0 && id == route[^1]) BeginTransitionTiming();
            if (id is "Late/case" or "Late/phone")
            {
                var before = StudyProgress.Load()!;
                MouseClick(point);
                await Delay(.1);
                var after = StudyProgress.Load()!;
                if (before.Tools != after.Tools || before.Coins != after.Coins)
                    throw new InvalidOperationException($"Picking {id} consumed a tool");
            }
            else Tap(point);
            for (int i = 0; i < 150 && Room.FindItem(id) != null; i++) await Frame();
            if (Room.FindItem(id) != null) throw new InvalidOperationException($"Tap rejected {id} at {point}");
            if (level.IsTutorial && id == guide[2].ItemId)
            {
                if (!LabelText("TutorialHint").Contains("滚轮")) throw new InvalidOperationException("No zoom lesson");
                Wheel(new Vector2(1460, 605));
                await Delay(.28);
                if (Camera.Fov >= 8 || Room.FindItem(guide[3].ItemId) == null ||
                    !LabelText("TutorialHint").Contains("暂存区"))
                    throw new InvalidOperationException("Zoom skipped the storage step");
            }
            if (level.IsTutorial && id == guide[3].ItemId)
            {
                Tap(Target(Room.FindItem(guide[4].ItemId)!));
                await Delay(.65);
                if (Room.FindItem(guide[4].ItemId)?.IsConcealed != false ||
                    LabelText("OrderCount1") != "3 / 4" || LabelText("OrderName1") != "课本")
                    throw new InvalidOperationException("Expected one exposed book before order completion");
            }
            if (level.IsTutorial && id == guide[4].ItemId) await CheckTutorialUnlock();
        }
        await WaitForResult();
        await Delay(.4);
        if (_sounds.Count(s => s == StudySound.Dialog) != 1 || _sounds.Contains(StudySound.Coins))
            throw new InvalidOperationException("Result did not land once before coin arrivals");
        var saved = StudyProgress.Load()!;
        if (Room.Remaining.Any() || !Button("PrimaryChoice").IsVisibleInTree() ||
            saved.LevelIndex != number + 1 || saved.Checkpoint != null || !saved.TutorialCompleted ||
            saved.Coins != StudyProgress.TutorialReward + (number + Math.Max(0, number - 1)) * StudyProgress.LevelReward)
            throw new InvalidOperationException($"Incomplete round {number} at {saved.LevelIndex}, coins={saved.Coins}");
        if (number == 0)
        {
            if (saved.Tools != default || Button("DoubleReward").IsVisibleInTree())
                throw new InvalidOperationException("Tutorial paid tool rewards");
        }
        else
        {
            var before = saved.Tools;
            if (number == 1)
            {
                await Delay(2);
                if (_sounds.Count(s => s == StudySound.Coins) != 8)
                    throw new InvalidOperationException("Expected eight base coin arrivals");
            }
            if (number == 3) // Return home before either batch lands.
                Button("DoubleReward").EmitSignal(BaseButton.SignalName.Pressed);
            else
            {
                await CheckDoubleRewardAnimation(number == 1);
                if (_sounds.Count(s => s == StudySound.Coins) != 16)
                    throw new InvalidOperationException("Expected eight coin arrivals per base and bonus batch");
            }
            var doubled = StudyProgress.Load()!;
            var bonus = doubled.Tools - before;
            if (doubled.Coins != saved.Coins + 50 || !Button("DoubleReward").Disabled ||
                (number == 1 ? before != new Stock(3, 3, 3) || bonus != before :
                    !Stock.Kinds.Any(kind => bonus == Stock.Unit(kind))))
                throw new InvalidOperationException("Incorrect doubled rewards");
        }
        GD.Print($"Cleared {number}: coins={saved.Coins}");
    }

    private async Task CheckDoubleRewardAnimation(bool first)
    {
        var pill = (Control)_game.FindChild("Reward", true, false);
        var row = pill.GetChild<HBoxContainer>(0);
        var coins = row.GetChild<CoinLabel>(0);
        var strips = Stock.Kinds.Select(kind => pill.FindChild($"{kind}RewardCount", true, false))
            .OfType<Control>().ToArray();
        float width = pill.Size.X;
        void CheckCounts(int expected)
        {
            foreach (var strip in strips)
            {
                var center = strip.GetParent<Control>().GetGlobalRect().GetCenter();
                if (!strip.GetChildren().OfType<Label>().Any(label =>
                    label.Text == $"×{expected}" && label.GetGlobalRect().HasPoint(center)))
                    throw new InvalidOperationException($"Missing visible ×{expected} on {strip.Name}");
            }
        }

        Button("DoubleReward").EmitSignal(BaseButton.SignalName.Pressed);
        Button("DoubleReward").EmitSignal(BaseButton.SignalName.Pressed);
        if (coins.AccessibilityName != "+50 金币" || strips.Length != (first ? 3 : 1))
            throw new InvalidOperationException("Reward skipped the initial amounts");
        CheckCounts(first ? 3 : 1);
        await Delay(.28);
        string middle = coins.AccessibilityName;
        if (middle is "+50 金币" or "+100 金币") throw new InvalidOperationException("No coin count-up");
        if (first) CheckCounts(4);
        await Delay(.14);
        if (!strips.All(strip => strip.Position.Y < 0 && strip.Position.Y > -strip.Size.Y * (first ? 3 : 1)))
            throw new InvalidOperationException("Tool rewards did not roll up");
        await Delay(.15);
        if (first) CheckCounts(5);
        if (coins.AccessibilityName == middle) throw new InvalidOperationException("Coin count stalled");
        await Delay(.43);
        if (coins.AccessibilityName != "+100 金币" || !Mathf.IsEqualApprox(pill.Size.X, width))
            throw new InvalidOperationException("Wrong final coin amount or reward panel shifted");
        CheckCounts(first ? 6 : 2);
        await Delay(1.05);
    }

    private string LabelText(string name) => ((Label)_game.FindChild(name, true, false)).Text;

    private async Task CheckTutorialUnlock()
    {
        for (int i = 0; i < 240 && LabelText("OrderName1") == "课本"; i++)
        {
            if (LabelText("TutorialHint").Contains("已解锁", StringComparison.Ordinal))
                throw new InvalidOperationException("Unlock announced before card replacement");
            await Frame();
        }
        await Delay(.85);
        if (LabelText("OrderName1") != "档案盒" || LabelText("OrderCount1") != "1 / 4" ||
            Button("PrimaryChoice").Text != "继续整理" || !Button("PrimaryChoice").IsVisibleInTree())
            throw new InvalidOperationException("Missing tutorial conclusion or tray delivery");
        await Click("PrimaryChoice");
        await Click("SettingsButton");
        if (Button("ExitLevel").IsVisibleInTree() || !Button("ExitLevel").Disabled ||
            StudyProgress.Load()?.Checkpoint != null || !Button("FullScreen").IsVisibleInTree())
            throw new InvalidOperationException("Tutorial should allow settings but never exit or checkpoint");
        await Click("CloseSettings");
        _sounds.Clear();
    }

    private async Task UseGuidedTool(Booster kind)
    {
        var button = Button("Use" + kind);
        var mask = (ColorRect)_game.FindChild("TutorialSpotlight", true, false);
        var material = (ShaderMaterial)mask.Material;
        var center = material.GetShaderParameter("focus_point").AsVector2();
        float radius = material.GetShaderParameter("focus_radius").AsSingle();
        float trayTop = GetViewport().GetVisibleRect().Size.Y - DTidyRoom.Presentation.TrayPanel.TrayTop;
        var badge = button.GetNode<Label>("Stock").GetGlobalRect();
        if (!mask.IsVisibleInTree() || mask.GetCanvasLayerNode().Layer <= button.GetCanvasLayerNode().Layer ||
            !button.GetGlobalRect().HasPoint(center) || center.Y + radius + 3.5f > trayTop ||
            center.DistanceTo(badge.GetCenter()) + badge.Size.X / 2 > radius || button.Disabled)
            throw new InvalidOperationException($"Clipped or obscured tutorial spotlight for {kind}");
        _sounds.Clear();
        MouseClick(Pointer());
        await Delay(1.65);
        StudySound expected = kind switch
        {
            Booster.Lens => StudySound.Lens,
            Booster.Undo => StudySound.Undo,
            _ => StudySound.Expand
        };
        if (_sounds.Count(s => s == expected) != 1 || _sounds.Any(s => s is StudySound.Stored or StudySound.Delivered or StudySound.EmptyTap))
            throw new InvalidOperationException($"Wrong {kind} feedback: {string.Join(", ", _sounds)}");
    }

    private async Task PlayFreeUnlocks()
    {
        long coins = StudyProgress.Load()!.Coins;
        foreach (string id in new[] { "UnlockCoinTray", "UnlockOrder" })
        {
            var target = Button(id);
            string slot = id == "UnlockCoinTray" ? "暂存格" : "订单格";
            if (LabelText("TutorialHint") != $"点击让本局可以额外扩充一个{slot}")
                throw new InvalidOperationException($"Unexpected free expansion hint for {slot}");
            if (!target.GetGlobalRect().HasPoint(Pointer()) || target.Disabled ||
                !target.GetNode<Panel>("FreeOffer").IsVisibleInTree() ||
                !Button("SettingsButton").Disabled || !Button("UseLens").Disabled)
                throw new InvalidOperationException($"Incorrect free offer {id}");
            MouseClick(Pointer());
            await Delay(.85);
            var profile = StudyProgress.Load()!;
            if (profile.Coins != coins || profile.Checkpoint?.Unlocks.CoinTray != true ||
                profile.ExpansionLearned != (id == "UnlockOrder"))
                throw new InvalidOperationException("Free expansion charged or skipped");
            await Boot();
            await Click("PrimaryChoice");
        }
        if (Button("SettingsButton").Disabled || Button("UnlockOrder").IsVisibleInTree() ||
            Button("UnlockCoinTray").IsVisibleInTree() || !Button("UnlockAdTray").IsVisibleInTree() ||
            StudyProgress.Load()!.Checkpoint!.Unlocks.OrderAt != 0)
            throw new InvalidOperationException("Free expansion resume failed");
        GD.Print("Free tray and order lessons with interrupted resume passed");
    }

    private async Task CheckInspectDismissed()
    {
        await Delay(.25);
        if (Button("InspectOrder").IsVisibleInTree() || Button("UseLens").Disabled || !Button("UseSpace").Disabled ||
            Button("CloseSettings").IsVisibleInTree() || Room.FindItem("book_4") == null ||
            StudyProgress.Load() is not { Lesson: ToolLesson.Lens, Tools.Lens: 1 } ||
            _sounds.Contains(StudySound.EmptyTap))
            throw new InvalidOperationException("Tap anywhere must advance to the lens without activating anything below");
    }

    private async Task PlayLesson(bool legacy = false)
    {
        await Delay(.9);
        if (StudyProgress.Load()!.Tools != new Stock(1, 1, 1) || !Button("SettingsButton").Disabled)
            throw new InvalidOperationException("Lesson inventory or settings lock failed");
        await Escape();
        if (Button("CloseSettings").IsVisibleInTree()) throw new InvalidOperationException("Escape bypassed guide");
        var order = (Control)_game.FindChild("OrderBox2", true, false);
        if (!order.GetGlobalRect().HasPoint(Pointer()) || !Button("UseLens").Disabled ||
            !LabelText("TutorialHint").Contains("点击任意位置继续") ||
            LabelText("OrderCount2") != "0 / 1" || Room.FindItem("notebook_2")?.IsConcealed != true ||
            Room.Remaining.Count(x => x.CategoryId == "notebook") != 1)
            throw new InvalidOperationException("Hidden notebook setup incorrect");
        if (legacy) MouseClick(Button("UseLens").GetGlobalRect().GetCenter());
        else Tap(Target(Room.FindItem("book_4")!));
        await CheckInspectDismissed();
        await UseGuidedTool(Booster.Lens);
        CheckHintFraming("folder_6");
        if (!legacy)
        {
            await Boot();
            await Click("PrimaryChoice");
            CheckResumedHint("folder_6");
        }
        Tap(CheckPointer("folder_6"));
        await Delay(.62);
        Tap(CheckPointer("notebook_2"));
        await Delay(1.65);
        if (!_sounds.Contains(StudySound.OrderCompleted) || !Mathf.IsEqualApprox(Camera.Fov, 8))
            throw new InvalidOperationException("Hidden order or camera reset failed");
        _sounds.Clear();
        Tap(CheckPointer("pen_9"));
        await Delay(.08);
        if (_sounds.Contains(StudySound.Stored)) throw new InvalidOperationException("Tray sound preceded landing");
        await Delay(.72);
        if (_sounds.Count(s => s == StudySound.Stored) != 1)
            throw new InvalidOperationException("Expected one tray sound for the guided pen");
        await Boot();
        await Click("PrimaryChoice");
        await UseGuidedTool(Booster.Undo);
        foreach (string pen in new[] { "pen_5", "pen_14", "pen_16", "pen_9" })
        {
            if (LabelText("TutorialHint").Any(char.IsDigit))
                throw new InvalidOperationException("Tray practice exposed a numeric progress counter");
            if (!Button("UseSpace").Disabled) throw new InvalidOperationException("Early tray expansion");
            Tap(CheckPointer(pen));
            await Delay(.63);
            if (pen == "pen_14" && !legacy)
            {
                await Boot();
                await Click("PrimaryChoice");
            }
        }
        if (!legacy && StudyProgress.Load()!.Checkpoint!.Pickups.Length != 6)
            throw new InvalidOperationException("Wrong number of picks before expansion");
        await UseGuidedTool(Booster.Space);
        var saved = StudyProgress.Load()!;
        if (saved.Lesson != ToolLesson.Complete || saved.Tools != default || saved.Coins != 1000 ||
            (!legacy && Room.FindItem("pen_9") != null) || Button("SettingsButton").Disabled)
            throw new InvalidOperationException("Incomplete guided tools or duplicate grant");
        if (!legacy)
        {
            await Boot();
            await Click("PrimaryChoice");
            if (Room.Remaining.Count() != 11 || Button("SettingsButton").Disabled ||
                Button("InspectOrder").IsVisibleInTree() || Room.FindItem("notebook_7") != null)
                throw new InvalidOperationException("Guided order variant lost after lesson completion");
        }
        GD.Print("Mandatory tools, resume and grant checks passed");
    }

    private void Wheel(Vector2 point)
    {
        GetViewport().PushInput(new InputEventMouseButton
        {
            ButtonIndex = MouseButton.WheelUp, Factor = 1, Position = point, Pressed = true
        }, true);
    }

    // A nearby point can genuinely belong to another item. Report sensitivity, do not
    // override front-surface picking or treat this measurement as a player error rate.
    private void SampleDensePicking()
    {
        // Eight physical pixels at the minimum 1280 by 720 window.
        float radius = 8 * GetViewport().GetVisibleRect().Size.Y / 720f;
        int samples = 0, neighbors = 0, misses = 0, blocked = 0;
        var plate = (Panel)_game.FindChild("ToolPlate", true, false);
        foreach (var item in Room.Remaining.Where(item => !item.IsConcealed))
        {
            var aim = Target(item);
            int adjacent = 0;
            for (int i = 0; i < 12; i++)
            {
                var offset = Vector2.FromAngle(i * Mathf.Tau / 12) * radius;
                samples++;
                if (plate.GetGlobalRect().HasPoint(aim + offset))
                {
                    blocked++;
                    continue;
                }
                var hit = Room.PickItem(Camera, aim + offset, true);
                if (hit == null) misses++;
                else if (hit != item) adjacent++;
            }
            if (adjacent >= 8)
                throw new InvalidOperationException($"Tight pickup {item.ItemId}: {adjacent}/12");
            neighbors += adjacent;
        }
        GD.Print($"Dense picking: {neighbors}/{samples} neighbors, {misses} empty, {blocked} blocked");
    }

    private async Task Escape()
    {
        foreach (bool pressed in new[] { true, false })
            GetViewport().PushInput(new InputEventKey { Keycode = Key.Escape, Pressed = pressed }, true);
        await Delay(.35);
    }

    private async Task CheckEmptyTap()
    {
        var point = new Vector2(80, 420);
        if (Room.PickItem(Camera, point, true) != null) throw new InvalidOperationException("Expected clear space");
        MouseClick(point);
        Tap(point);
        await Delay(.05);
        if (_sounds.Count(s => s == StudySound.EmptyTap) != 2 ||
            _game.FindChild("EmptyTapRing", true, false) is not Control ring || ring.GlobalPosition != point)
            throw new InvalidOperationException("Missing mouse or touch ripple");
        var to = point + Vector2.Right * 140;
        Touch(point, true);
        GetViewport().PushInput(new InputEventScreenDrag { Position = to, Index = 0 }, true);
        Touch(to, false);
        await Delay(.45);
        if (_game.FindChild("EmptyTapRing", true, false) != null || StudyProgress.Load()!.Checkpoint != null ||
            _sounds.Count(s => s == StudySound.EmptyTap) != 2)
            throw new InvalidOperationException("Ripple persisted, changed progress or fired on drag");
        GD.Print("Empty touch and mouse tap feedback passed");
    }

    private async Task CheckArrivalTap()
    {
        NewProfile(3);
        await Boot();
        Button("PlayLevel").EmitSignal(BaseButton.SignalName.Pressed);
        for (int i = 0; i < 60 && Room.FindItem("pencils")?.IsVisibleInTree() != true; i++) await Frame();
        var item = Room.FindItem("pencils")!;
        if (Button("SettingsButton").IsVisibleInTree() || LabelText("OrderName1") != "铅笔盒" ||
            !((Label)_game.FindChild("OrderName1", true, false)).IsVisibleInTree())
            throw new InvalidOperationException("Missing order preview during arrival");
        Tap(Target(item));
        await Frame();
        if (Room.FindItem("pencils") == null) throw new InvalidOperationException("Picked before landing");
        await Delay(.55);
        if (Room.FindItem("pencils") != null || StudyProgress.Load()?.Checkpoint?.Pickups is not ["pencils"])
            throw new InvalidOperationException("Early tap lost or redirected");
        GD.Print("Arrival order preview and buffered pickup passed");
    }

    private async Task CheckToolPlate()
    {
        NewProfile(5);
        await Boot();
        var edge = new Vector2(6, 890);
        MouseClick(edge);
        Tap(GetViewport().GetVisibleRect().GetCenter());
        MouseClick(Button("SettingsButton").GetGlobalRect().GetCenter());
        await Delay(.4);
        if (_sounds.Count(s => s == StudySound.EmptyTap) != 2)
            throw new InvalidOperationException("Home taps or gear feedback incorrect");
        Tap(edge);
        MouseClick(((Control)_game.FindChild("SettingsDialog", true, false)).GetGlobalRect().Position + Vector2.One * 16);
        await Frame();
        var ripple = (Control)_game.FindChild("EmptyTapRing", true, false);
        if (_sounds.Count(s => s == StudySound.EmptyTap) != 4 ||
            ripple.GetCanvasLayerNode().Layer <= Button("CloseSettings").GetCanvasLayerNode().Layer)
            throw new InvalidOperationException("Missing tap above settings dialog or overlay");
        await Escape();
        await Escape();
        if (!Button("CloseSettings").IsVisibleInTree() || Button("ExitLevel").IsVisibleInTree())
            throw new InvalidOperationException("Escape did not open home settings");
        await Escape();
        if (Button("CloseSettings").IsVisibleInTree()) throw new InvalidOperationException("Escape did not close settings");
        _sounds.Clear();
        await Click("PlayLevel");
        await Escape();
        if (!Button("ExitLevel").IsVisibleInTree()) throw new InvalidOperationException("Missing level settings");
        if (_sounds is not [StudySound.EnterLevel, StudySound.Dialog])
            throw new InvalidOperationException("Unexpected entry or settings sound");
        if (_game.FindChild("MaximizeWindow", true, false) != null || !Button("FullScreen").IsVisibleInTree())
            throw new InvalidOperationException("Unexpected display options in level settings");
        await Click("CloseSettings");
        await CheckEmptyTap();
        var panel = (Panel)_game.FindChild("ToolPlate", true, false);
        var center = panel.GetGlobalRect().GetCenter();
        if (!Mathf.IsEqualApprox(center.X, GetViewport().GetVisibleRect().Size.X / 2))
            throw new InvalidOperationException("Tool plate drifted off center");
        SampleDensePicking();
        var target = Room.FindItem("stick")!;
        for (int i = 0; i < 7; ++i) Wheel(Target(target));
        await Delay(.2);
        var gap = center + Vector2.Right * 38;
        var order = ((Control)_game.FindChild("OrderBox2", true, false)).GetGlobalRect();
        var tray = _game.GetChildren().OfType<DTidyRoom.Presentation.TrayPanel>().Single();
        var expand = Button("UseSpace").GetGlobalRect().GetCenter();
        Vector2[] protectedPoints = [order.GetCenter(), new(order.Position.X - 8, order.GetCenter().Y),
            tray.GetSlotCenter(3), (tray.GetSlotCenter(2) + tray.GetSlotCenter(3)) / 2, gap];
        foreach (var dest in protectedPoints.Append(expand))
        {
            var from = new Vector2(720, 400);
            var to = from + dest - Target(target);
            Touch(from, true);
            GetViewport().PushInput(new InputEventScreenDrag { Position = to, Index = 0 }, true);
            Touch(to, false);
            await Delay(.15);
            if (Room.PickItem(Camera, dest, false) != target)
                throw new InvalidOperationException($"Missing test target under HUD at {dest}, item at {Target(target)}");
            if (dest != expand) Tap(dest);
            MouseClick(dest);
            await Delay(.9);
            if (Room.FindItem("stick") == null || Button("UseSpace").Disabled != (dest == expand))
                throw new InvalidOperationException("HUD passed input through or intercepted the tool button");
        }
        if (_sounds.Count(s => s == StudySound.EmptyTap) != 2 + protectedPoints.Length * 2)
            throw new InvalidOperationException($"Wrong empty tap count over HUD: {string.Join(", ", _sounds)}");
        GD.Print("Orders, tray and tool plate intercepted taps and allowed direct tool use");
    }

    private async Task CheckRoomInteractions(int number)
    {
        NewProfile(number);
        await Boot();
        await Click("PlayLevel");
        var room = Room.Interior;
        int count = Room.Remaining.Count();
        bool study = number == 1;
        var lamp = room.GetNode<Node3D>(study ? "FloorLamp" : "Dresser/TableLamp");
        var light = lamp.GetNode<OmniLight3D>(study ? "FloorLampLight" : "ReadingLight");
        var shade = lamp.GetNode<MeshInstance3D>(study ? "FloorLampShade" : "Shade");
        var silk = (ShaderMaterial)shade.MaterialOverride;
        float energy = light.LightEnergy;
        var point = Camera.UnprojectPosition(shade.GlobalPosition);
        var end = point + Vector2.Right * 96;
        Touch(point, true);
        GetViewport().PushInput(new InputEventScreenDrag { Position = end, Index = 0 }, true);
        Touch(end, false);
        await Delay(.35);
        if (light.LightEnergy != energy) throw new InvalidOperationException("Drag switched the lamp");
        Tap(point);
        await Delay(.24);
        if (light.LightEnergy != 0 || silk.GetShaderParameter("warmth").AsSingle() != 0)
            throw new InvalidOperationException($"Lamp did not turn off in room {number}");
        MouseClick(point);
        await Delay(.24);
        if (light.LightEnergy != energy || silk.GetShaderParameter("warmth").AsSingle() != 1)
            throw new InvalidOperationException("Lamp did not turn back on");

        var leaf = room.GetNode<Node3D>(study ? "Sideboard/Vase/Twig" : "Plant/WestBranch");
        var initial = leaf.Transform;
        var frame = room.GetNode<Node3D>("WallArt");
        var rest = frame.Transform;
        Tap(Camera.UnprojectPosition(frame.GlobalPosition));
        await Delay(.1);
        if (frame.Transform.IsEqualApprox(rest) || leaf.Transform.IsEqualApprox(initial))
            throw new InvalidOperationException($"Frame or foliage motion missing in room {number}");
        var prop = room.GetNode<Node3D>(study ? "Bookcase/Shelf3/Book4" : "Bed/WestSham");
        var start = prop.Transform;
        MouseClick(Camera.UnprojectPosition(prop.GlobalPosition));
        await Delay(.13);
        if (prop.Transform.IsEqualApprox(start)) throw new InvalidOperationException($"No response from {prop.Name}");
        var curtain = room.GetNode<CsgPolygon3D>("Linen/InsideFold");
        var cloth = (ShaderMaterial)curtain.Material;
        if (!study)
        {
            var skirt = room.GetNode<CsgPolygon3D>("Linen/Skirt");
            Tap(Camera.UnprojectPosition(skirt.ToGlobal(new Vector3(0, 0, -.65f))));
            await Delay(.12);
            if (cloth.GetShaderParameter("gust").AsSingle() != 0)
                throw new InvalidOperationException("Dresser did not block the curtain");
        }
        Tap(Camera.UnprojectPosition(curtain.ToGlobal(new Vector3(0, 0, -1.5f))));
        await Delay(.18);
        if (cloth.GetShaderParameter("gust").AsSingle() <= 0)
            throw new InvalidOperationException("Curtain did not respond");
        var pottery = room.GetNode<Node3D>(study ? "Sideboard/Vase/Bowl" : "Plant/Pot");
        var potRest = pottery.GlobalTransform;
        var branch = leaf.Basis;
        Tap(Camera.UnprojectPosition(pottery.GlobalPosition));
        await Delay(.1);
        if ((branch.X - leaf.Basis.X).Length() + (branch.Y - leaf.Basis.Y).Length() < .04f ||
            study && pottery.GlobalTransform.IsEqualApprox(potRest))
            throw new InvalidOperationException($"Missing plant response in room {number}");
        await Delay(1.6);
        if (!frame.Transform.IsEqualApprox(rest) || !prop.Transform.IsEqualApprox(start) ||
            !pottery.GlobalTransform.IsEqualApprox(potRest) || cloth.GetShaderParameter("gust").AsSingle() != 0 ||
            Room.Remaining.Count() != count || StudyProgress.Load()!.Checkpoint != null)
            throw new InvalidOperationException("Room reaction drifted or changed progress");
        GD.Print($"Room interactions passed for level {number}");
    }

    private async Task CheckHold()
    {
        NewProfile(5);
        await Boot();
        await Click("PlayLevel");
        var item = Room.FindItem("stick")!;
        var outline = (BoosterOutline)_game.FindChild("HoldOutline", true, false);
        async Task CheckDrag(bool mouse, bool hold)
        {
            var start = Camera.Position;
            var point = Target(item);
            void Press(Vector2 position, bool down)
            {
                if (mouse) GetViewport().PushInput(new InputEventMouseButton
                {
                    Position = position, ButtonIndex = MouseButton.Left, Pressed = down
                }, true);
                else Touch(position, down);
            }
            void Move(Vector2 position)
            {
                if (mouse) GetViewport().PushInput(new InputEventMouseMotion { Position = position }, true);
                else GetViewport().PushInput(new InputEventScreenDrag { Position = position, Index = 0 }, true);
            }
            Press(point, true);
            await Delay(hold ? .24 : .03);
            if (DisplayServer.GetName() != "headless" && outline.Visible != hold)
                throw new InvalidOperationException("Unexpected hold preview");
            var end = point + new Vector2(50, 32);
            Move(end);
            if (outline.Visible || start.IsEqualApprox(Camera.Position) != hold)
                throw new InvalidOperationException($"Incorrect drag start: mouse={mouse}, held={hold}");
            var further = end + new Vector2(35, 20);
            Move(further);
            if (hold && !start.IsEqualApprox(Camera.Position))
                throw new InvalidOperationException("Cancelled selection switched to pan mid-drag");
            if (hold) Move(point);
            Press(hold ? point : further, false);
            await Delay(.3);
            if (start.IsEqualApprox(Camera.Position) != hold || Room.FindItem("stick") == null)
                throw new InvalidOperationException("Unexpected pickup or camera movement on release");
        }

        await CheckDrag(mouse: false, hold: true);
        Wheel(Target(item));
        await Delay(.1);
        if (Camera.Fov >= 8) throw new InvalidOperationException("Wheel did not zoom");
        foreach (bool mouse in new[] { false, true })
        {
            await CheckDrag(mouse, hold: true);
            await CheckDrag(mouse, hold: false);
        }

        var empty = new Vector2(140, 390);
        if (Room.PickItem(Camera, empty, true) != null) throw new InvalidOperationException("Expected empty drag origin");
        var beforePan = Camera.Position;
        Touch(empty, true);
        await Delay(.24);
        var moved = empty + Vector2.Left * 60;
        GetViewport().PushInput(new InputEventScreenDrag { Position = moved, Index = 0 }, true);
        Touch(moved, false);
        if (beforePan.IsEqualApprox(Camera.Position)) throw new InvalidOperationException("Holding empty space blocked pan");

        var first = Target(item);
        Touch(first, true);
        await Delay(.24);
        float fov = Camera.Fov;
        GetViewport().PushInput(new InputEventScreenTouch { Index = 1, Position = first + Vector2.Left * 200, Pressed = true }, true);
        GetViewport().PushInput(new InputEventScreenDrag { Index = 1, Position = first + Vector2.Left * 260 }, true);
        GetViewport().PushInput(new InputEventScreenTouch { Index = 1, Position = first + Vector2.Left * 260, Pressed = false }, true);
        Touch(first, false);
        await Delay(.1);
        if (Camera.Fov >= fov || outline.Visible || Room.FindItem("stick") == null)
            throw new InvalidOperationException("Pinch after hold should zoom without collecting");

        var held = Target(item);
        Touch(held, true);
        await Delay(.24);
        var slightSlip = held + Vector2.Right * 3;
        GetViewport().PushInput(new InputEventScreenDrag { Position = slightSlip, Index = 0 }, true);
        Touch(slightSlip, false);
        await Delay(.3);
        if (Room.FindItem("stick") != null || outline.Visible)
            throw new InvalidOperationException("Hold and release did not collect the previewed target");
        GD.Print("Hold cancellation, quick pan, pinch and release passed");
    }

    private async Task CheckFallingAlbum()
    {
        NewProfile(3);
        await Boot();
        await Click("PlayLevel");
        var lower = Room.FindItem("Display/base")!;
        var album = Room.FindItem("Display/album")!;
        if (album.Support != lower || Room.FindItem("Display/folder")?.IsConcealed != true)
            throw new InvalidOperationException("Missing album stack");

        Tap(Target(lower));
        await Frame();
        if (Room.FindItem("Display/base") != null || album.Support != null)
            throw new InvalidOperationException("Album did not start falling");
        var point = Target(album);
        Touch(point, true);
        // Keep the original hit while the album lands and the player lifts a finger.
        await Delay(.24);
        Touch(point, false);
        await Frame();
        Tap(Target(Room.FindItem("Display/folder")!));
        await Delay(.45);
        if (StudyProgress.Load()?.Checkpoint?.Pickups is not
            ["Display/base", "Display/album", "Display/folder"] ||
            Room.FindItem("Display/album") != null)
            throw new InvalidOperationException("Lost a pickup during the album collapse");
        GD.Print("Album collapse and press through landing passed");
    }

    private async Task InterruptBridge()
    {
        NewProfile(3);
        await Boot();
        await Click("PlayLevel");
        var paint = Room.FindItem("Window/paint")!;
        var left = paint.Support!;
        var point = Target(left);
        Touch(point, true);
        LoseFocus();
        Touch(point, false);
        Tap(point);
        _game.PropagateNotification((int)NotificationApplicationPaused);
        _game.PropagateNotification((int)NotificationApplicationResumed);
        await Delay(.4);
        if (Room.FindItem(left.ItemId) == null || StudyProgress.Load()!.Checkpoint != null)
            throw new InvalidOperationException("Interrupted touch was accepted");

        Tap(point);
        Tap(point);
        await Delay(.04);
        LoseFocus();
        var checkpoint = StudyProgress.Load()!.Checkpoint;
        if (checkpoint?.Pickups.Length != 1 || checkpoint.Pickups[0] != left.ItemId)
            throw new InvalidOperationException("Duplicate pickup during collapse");
        await Boot();
        await Click("PrimaryChoice");
        paint = Room.FindItem("Window/paint")!;
        if (!paint.Transform.IsEqualApprox(paint.SecondaryOnlyPose!.Transform))
            throw new InvalidOperationException("Lost support on reload");
        Tap(Target(paint.SecondarySupport!));
        await Delay(.4);
        if (!paint.Transform.IsEqualApprox(paint.RestPose!.Transform))
            throw new InvalidOperationException("Bad final landing");

        NewProfile(3);
        await Boot();
        await Click("PlayLevel");
        paint = Room.FindItem("Window/paint")!;
        Tap(Target(paint.SecondarySupport!));
        await Delay(.035);
        Tap(Target(paint.Support!));
        await Delay(.04);
        LoseFocus();
        await Delay(.4);
        if (!paint.Transform.IsEqualApprox(paint.RestPose!.Transform) ||
            StudyProgress.Load()!.Checkpoint?.Pickups.Length != 2)
            throw new InvalidOperationException("Interrupted dual collapse did not settle");
        GD.Print("Focus loss, double tap, interrupted fall and reload passed");
    }

    private async Task CheckRevive()
    {
        NewProfile(1);
        await Boot();
        await Click("PlayLevel");
        foreach (string id in new[] { "pen_5", "pen_9", "pen_14", "pen_16", "mug_3" })
        {
            Tap(Target(Room.FindItem(id)!));
            await Delay(.16);
        }
        await Delay(1.6);
        if (_sounds.Count(s => s == StudySound.Stored) != 5)
            throw new InvalidOperationException("Missing tray landing sound during rapid pickups or on the final slot");
        await Click("PrimaryChoice");
        if (_sounds.Count(s => s == StudySound.Revived) != 1)
            throw new InvalidOperationException("Missing revive sound");
        await Boot();
        await Click("PrimaryChoice");
        if (StudyProgress.Load()?.Checkpoint?.Revivals.Length != 1)
            throw new InvalidOperationException("Lost revival");
        Tap(Target(Room.FindItem("mug_4_top")!));
        await Delay(.21);
        var book = Room.FindItem("book_11")!;
        var initial = book.Transform;
        Tap(Target(Room.FindItem("mug_11_top")!));
        await Delay(.09);
        if (book.Transform.IsEqualApprox(initial) || book.Transform.IsEqualApprox(book.RestPose!.Transform) ||
            !book.Scale.IsEqualApprox(initial.Basis.Scale) ||
            (book.Transform * book.Hinge).DistanceTo(initial * book.Hinge) > .001f)
            throw new InvalidOperationException("Book lost its size or hinge during the fall");
        await Delay(.21);
        if (!book.Transform.IsEqualApprox(book.RestPose.Transform))
            throw new InvalidOperationException("Book did not settle");
        Tap(Target(Room.FindItem("mug_13")!));
        await WaitForResult();
        if (!Button("PrimaryChoice").IsVisibleInTree() || Button("PrimaryChoice").Text != "重新开始" ||
            StudyProgress.Load()?.Checkpoint != null)
            throw new InvalidOperationException("Second revival was offered");
        GD.Print("One revival including resume passed");
    }

    private void CheckHintFraming(string id)
    {
        Vector2 target = Camera.UnprojectPosition(Room.FindItem(id)!.FocusPosition);
        if (Camera.Fov > 5 || !new Rect2(320, 180, 960, 490).HasPoint(target))
            throw new InvalidOperationException($"Hint {id} not zoomed into view at {target} FOV {Camera.Fov}");
    }

    private void CheckResumedHint(string id)
    {
        if (!Mathf.IsEqualApprox(Camera.Fov, 8) || Room.FindItem(id) is not { } item ||
            (DisplayServer.GetName() != "headless" && !item.FindChildren("*", "MeshInstance3D", true, false)
                .OfType<MeshInstance3D>().Any(mesh => mesh.GetLayerMaskValue(20))))
            throw new InvalidOperationException($"Resumed hint {id} was hidden or changed the default zoom");
    }

    private async Task CheckLens()
    {
        new StudyProgress { ExpansionLearned = true, LevelIndex = 2, TutorialCompleted = true, HiddenItemGuideCompleted = true,
            Tools = new Stock(2, 0, 0) }.Save();
        await Boot();
        await Click("PlayLevel");
        var visible = new OrderBook([new("socks", "袜子", 4, 2), new("slippers", "拖鞋", 6, 3),
            new("pillow", "枕头", 4, 3)]);
        if (StudyRound.SelectHint(visible, Room) is not { CategoryId: "socks", IsConcealed: false })
            throw new InvalidOperationException("Lens ignored the leftmost tie or included the locked preview");
        if (!visible.TryExpand() || StudyRound.SelectHint(visible, Room)?.CategoryId != "pillow")
            throw new InvalidOperationException("Lens ignored the leading third order after unlock");
        var start = Camera.Position;
        float startFov = Camera.Fov;
        MouseClick(Button("UseLens").GetGlobalRect().GetCenter());
        await Delay(.14);
        if (Camera.Fov >= startFov || Camera.Fov <= startFov / 1.6f)
            throw new InvalidOperationException("Lens skipped camera easing");
        await Delay(.3);
        var hint = StudyProgress.Load()!.Checkpoint!.Hints!.Single();
        CheckHintFraming(hint);
        var focused = Camera.Position;
        if (focused.IsEqualApprox(start)) throw new InvalidOperationException("Expected an off-center lens target");
        if (Room.FindItem(hint) is not { CategoryId: "slippers", IsConcealed: false } || Button("UseLens").Disabled)
            throw new InvalidOperationException("Lens skipped the first visible order at equal progress");
        foreach (string id in new[] { "slippers_3", "slippers_7", "slippers_11", "slippers_15",
                     "notebook_6", "notebook_10", "phone_8_top", "phone_14_top" })
        {
            Tap(Target(Room.FindItem(id)!));
            await Delay(.31);
            if (id != hint) continue;
            if (!Mathf.IsEqualApprox(Camera.Fov, startFov) || !Camera.Position.IsEqualApprox(focused))
                throw new InvalidOperationException("Lens pickup should restore only zoom");
            var empty = new Vector2(80, 400);
            MouseClick(empty);
            await Delay(.3);
            if (!Camera.Position.IsEqualApprox(focused))
                throw new InvalidOperationException("A tap after lens pickup recentered the view");
            DragView(empty, empty + Vector2.Right * 50);
            await Delay(.3);
            if (!Camera.Position.IsEqualApprox(start))
                throw new InvalidOperationException("Default zoom drag no longer returned to center");
        }
        var hidden = new OrderBook([new("socks", "袜子", 6, 4), new("sleep_mask", "眼罩", 4, 3),
            new("pillow", "枕头", 4)]);
        if (StudyRound.SelectHint(hidden, Room) is not { CategoryId: "sleep_mask", IsConcealed: true })
            throw new InvalidOperationException("Lens should prefer 3/4 over 4/6 when both orders are concealed");
        if (!hidden.TryExpand() || StudyRound.SelectHint(hidden, Room) is not { CategoryId: "pillow", IsConcealed: false })
            throw new InvalidOperationException("Lens preferred a leading concealed order over a visible item");
        await UseTool(Booster.Lens);
        var saved = StudyProgress.Load()!;
        await Boot();
        await Click("PrimaryChoice");
        string concealed = saved.Checkpoint!.Hints!.Single();
        if (Room.FindItem(concealed) is not { CategoryId: "sleep_mask", IsConcealed: true } || saved.Tools.Lens != 0 ||
            Button("UseLens").Disabled)
            throw new InvalidOperationException("Leftmost concealed hint lost on replacement or resume");
        CheckResumedHint(concealed);
        if (!Camera.Position.IsEqualApprox(start))
            throw new InvalidOperationException("Resuming a concealed hint panned the camera");
        NewProfile(5);
        await Boot();
        await Click("PlayLevel");
        Tap(Target(Room.FindItem("Post/block")!));
        await Delay(.42);
        await UseTool(Booster.Lens);
        string original = StudyProgress.Load()!.Checkpoint!.Hints!.Single();
        if (Room.FindItem(original)?.CategoryId != "sticky")
            throw new InvalidOperationException("Lens ignored progress on the second visible order");
        CheckHintFraming(original);
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = new Vector2(800, 450), ButtonIndex = MouseButton.WheelDown, Factor = 5, Pressed = true
        }, true);
        var manualFov = Camera.Fov;
        foreach (string id in new[] { "Sign/memo", "CabinetBack/note", "Notes/notes", "RugPost/note", "Loose/memo" })
        {
            Tap(Target(Room.FindItem(id)!));
            await Delay(.42);
        }
        await Delay(1);
        if (Room.FindItem(original) == null || StudyProgress.Load()!.Checkpoint!.Hints is not [] || Button("UseLens").Disabled)
            throw new InvalidOperationException("Lens kept highlighting an item for a completed order");
        if (manualFov < 7 || !Mathf.IsEqualApprox(Camera.Fov, manualFov))
            throw new InvalidOperationException("Lens overrode a manual camera change");
        GD.Print("Lens priority, zoom, restore, manual override and concealed targets passed");
    }

    private void DragView(Vector2 from, Vector2 to)
    {
        Touch(from, true);
        GetViewport().PushInput(new InputEventScreenDrag { Position = to, Index = 0 }, true);
        Touch(to, false);
    }

    private async Task CheckMultipleHints()
    {
        using var legacy = new ConfigFile();
        legacy.SetValue("tutorial", "completed", true);
        legacy.SetValue("player", "level_index", 2);
        legacy.SetValue("round", "level_index", 2);
        legacy.SetValue("round", "version", 7);
        legacy.SetValue("round", "theme", (int)RoomTheme.Bedroom);
        legacy.SetValue("round", "scene", StudyLevel.ForNumber(2).ScenePath);
        legacy.SetValue("round", "hint", "slippers_3");
        if (StudyProgress.Decode(legacy)?.Checkpoint?.Hints is not ["slippers_3"])
            throw new InvalidOperationException("Lost the single lens target from a v7 checkpoint");

        new StudyProgress { ExpansionLearned = true, LevelIndex = 2, TutorialCompleted = true, Tools = new Stock(10, 0, 0) }.Save();
        await Boot();
        await Click("PlayLevel");
        await UseTool(Booster.Lens);
        await UseTool(Booster.Lens);
        var pair = StudyProgress.Load()!.Checkpoint!.Hints!;
        if (pair.Length != 2 || pair[0] == pair[1])
            throw new InvalidOperationException("Repeated lens use lost or duplicated a target");
        CheckHintFraming(pair[1]);
        var focused = Camera.Position;
        DragView(new Vector2(800, 450), new Vector2(860, 485));
        var panned = Camera.Position;
        if (panned.IsEqualApprox(focused)) throw new InvalidOperationException("Could not pan after using the lens");
        Tap(Target(Room.FindItem(pair[1])!));
        await Delay(.6);
        if (!Camera.Position.IsEqualApprox(panned) || !StudyProgress.Load()!.Checkpoint!.Hints!.SequenceEqual(pair.Take(1)))
            throw new InvalidOperationException("Collecting the latest hint lost the manual pan or the earlier hint");
        CheckResumedHint(pair[0]);
        for (int i = 0; i < 6; i++) await UseTool(Booster.Lens);
        var all = StudyProgress.Load()!.Checkpoint!.Hints!;
        if (all.Distinct().Count() != 7 || all.Take(5).Any(id => Room.FindItem(id)!.IsConcealed) ||
            !Button("UseLens").Disabled)
            throw new InvalidOperationException("Lens did not exhaust visible then concealed order items");
        MouseClick(Button("UseLens").GetGlobalRect().GetCenter());
        await Delay(.4);
        if (StudyProgress.Load()!.Tools.Lens != 2) throw new InvalidOperationException("Spent a lens without a target");
        await Boot();
        await Click("PrimaryChoice");
        foreach (string id in all) CheckResumedHint(id);
        var point = Target(Room.FindItem("pillow_2")!);
        Touch(point, true);
        await Delay(.25);
        foreach (string id in all) CheckResumedHint(id);
        var away = point + Vector2.Right * 60;
        GetViewport().PushInput(new InputEventScreenDrag { Position = away, Index = 0 }, true);
        Touch(away, false);
        await Delay(.3);
        if (Room.FindItem("pillow_2") == null) throw new InvalidOperationException("Hold picked up a non-order item");
        foreach (string id in all.Where(id => Room.FindItem(id)!.CategoryId == "slippers"))
        {
            Tap(Target(Room.FindItem(id)!));
            await Delay(.5);
        }
        await Delay(1);
        var left = StudyProgress.Load()!.Checkpoint!.Hints!;
        if (left.Length != 4 || Button("UseLens").Disabled)
            throw new InvalidOperationException("Replacement did not preserve other hints or re-enable the lens");
        foreach (string id in left) CheckResumedHint(id);
        GD.Print("Lens multiple targets, migration, exhaustion and replacement passed");
    }

    private async Task CheckUndo()
    {
        new StudyProgress { LevelIndex = 3, TutorialCompleted = true, HiddenItemGuideCompleted = true,
            Tools = new Stock(0, 1, 0) }.Save();
        await Boot();
        await Click("PlayLevel");
        var bridge = Room.FindItem("Window/paint")!;
        var original = bridge.Transform;
        var support = bridge.SecondarySupport!;
        Tap(Target(support));
        await Delay(.48);
        await CheckReturnFlight(support);
        if (!bridge.Transform.IsEqualApprox(original) || bridge.SecondarySupport != support ||
            Room.FindItem(support.ItemId) == null || StudyProgress.Load()!.Tools.Undo != 0 ||
            !Button("UseUndo").Disabled)
            throw new InvalidOperationException("Undo lost a support or failed to consume inventory");

        Tap(Target(bridge.Support!));
        await Delay(.48);
        if (!Button("UseUndo").Disabled) throw new InvalidOperationException("Undo accepted an order pickup");
        GD.Print("Dual support undo and direct-order restriction passed");

        new StudyProgress { ExpansionLearned = true, LevelIndex = 2, TutorialCompleted = true, HiddenItemGuideCompleted = true,
            Tools = new Stock(0, 3, 1) }.Save();
        await Boot();
        await Click("PlayLevel");
        await UseTool(Booster.Space);
        var pillow = Room.FindItem("pillow_2")!;
        Tap(Target(pillow));
        await Delay(.65);
        await CheckReturnFlight(pillow);
        Tap(Target(pillow));
        await Delay(.65);
        // Pan so the original shelf is outside the viewport before undo.
        for (int i = 0; i < 7; i++) Wheel(new Vector2(800, 450));
        var from = new Vector2(800, 450);
        var pan = Camera.UnprojectPosition(pillow.FocusPosition).Y > 450 ? 1000 : -1000;
        var to = from + Vector2.Down * pan;
        Touch(from, true);
        GetViewport().PushInput(new InputEventScreenDrag { Position = to, Index = 0 }, true);
        Touch(to, false);
        await Delay(.15);
        if (GetViewport().GetVisibleRect().HasPoint(Camera.UnprojectPosition(pillow.FocusPosition)))
            throw new InvalidOperationException("Expected off-screen undo destination");
        await UseTool(Booster.Undo);
        if (!pillow.IsVisibleInTree() ||
            !new Rect2(120, 150, 1360, 535).HasPoint(Camera.UnprojectPosition(pillow.FocusPosition)))
            throw new InvalidOperationException("Could not see the returned item after panning away");
        Tap(Target(pillow));
        await Delay(.65);
        MouseClick(Button("UseUndo").GetGlobalRect().GetCenter());
        await Delay(.1);
        if (_game.FindChild("UndoFlight", true, false) == null) throw new InvalidOperationException("No undo in flight");
        await Boot();
        await Click("PrimaryChoice");
        if (Room.FindItem("pillow_2") == null || StudyProgress.Load()!.Tools.Undo != 0 ||
            _game.FindChild("UndoFlight", true, false) != null)
            throw new InvalidOperationException("Interrupted undo did not commit exactly once");
        GD.Print("Temporary tray return and interrupted undo passed");
    }

    private async Task CheckReturnFlight(RoomItem item)
    {
        var tray = _game.GetChildren().OfType<DTidyRoom.Presentation.TrayPanel>().Single();
        var source = tray.StoredIcon(item.ItemId);
        var start = source.GetGlobalRect().GetCenter();
        var end = Camera.UnprojectPosition(item.FocusPosition);
        MouseClick(Button("UseUndo").GetGlobalRect().GetCenter());
        float last = 0;
        foreach (double delay in new[] { .07, .065, .065 })
        {
            await Delay(delay);
            var icon = (TextureRect?)_game.FindChild("UndoFlight", true, false);
            if (icon == null || source.Visible || item.IsVisibleInTree() || !Button("UseUndo").Disabled)
                throw new InvalidOperationException("Undo duplicated, skipped or unlocked a moving pickup");
            Vector2 center = icon.GetGlobalRect().GetCenter();
            float progress = (center - start).Dot(end - start) / start.DistanceSquaredTo(end);
            if (progress <= last || progress >= 1 || start.Lerp(end, progress).DistanceTo(center) > 1.5f)
                throw new InvalidOperationException($"Undo deviated from a direct return at {progress}");
            last = progress;
        }
        await Delay(.25);
        if (_game.FindChild("UndoFlight", true, false) != null || !item.IsVisibleInTree() ||
            end.DistanceTo(Camera.UnprojectPosition(item.FocusPosition)) > 1)
            throw new InvalidOperationException("Undo did not land on the original model");
    }

    private async Task CheckLegacyLesson()
    {
        string[] history = ["folder_1_top", "book_1", "book_8", "notebook_7", "pen_9"];
        new StudyProgress { LevelIndex = 1, TutorialCompleted = true, HiddenItemGuideCompleted = true,
            Coins = 1000, Checkpoint = new RoundCheckpoint(1, history, RoomTheme.Study, default, []) }.Save();
        await Boot();
        await Click("PrimaryChoice");
        await PlayLesson(legacy: true);
        var saved = StudyProgress.Load()!;
        if (!saved.Checkpoint!.Pickups.SequenceEqual(history) || Room.Remaining.Count() != 15 ||
            Room.FindItem("pen_9") != null || saved.Checkpoint.Practice)
            throw new InvalidOperationException("Practice lost the pre-update round");
        GD.Print("Pre-update round restored after tool practice");
    }

    private sealed class TestAds : IRewardedAds
    {
        public bool Success { get; set; }
        public int Views { get; private set; }

        public bool Watch(Unlock placement)
        {
            if (placement != Unlock.Booster) throw new InvalidOperationException("Wrong ad placement");
            Views++;
            return Success;
        }
    }

    private static void CheckBoosterPayment()
    {
        var ads = new TestAds();
        var profile = new StudyProgress { Coins = 49, Tools = new Stock(1, 0, 0) };
        var economy = new RoundEconomy(profile, ads, () => true);
        var next = new RoundCheckpoint(2, ["pillow_2"], RoomTheme.Bedroom, default, []);
        if (!economy.Use(Booster.Lens, null) || ads.Views != 0 || profile.Tools != default)
            throw new InvalidOperationException("Inventory must be used before ads");
        if (economy.Use(Booster.Space, next) || ads.Views != 1 || profile.Checkpoint != null || profile.Coins != 49)
            throw new InvalidOperationException("Unfinished ad granted a tool or changed progress");
        ads.Success = true;
        if (!economy.Use(Booster.Space, next) || ads.Views != 2 || profile.Checkpoint != next ||
            profile.Coins != 49 || profile.Tools != default)
            throw new InvalidOperationException("Incorrect ad tool reward");
        profile.Coins = 50;
        if (!economy.Use(Booster.Undo, null) || ads.Views != 2 || profile.Coins != 0)
            throw new InvalidOperationException("Exact tool price should bypass ads");
    }

    private async Task CheckExpansion()
    {
        new StudyProgress { ExpansionLearned = true, TutorialCompleted = true, HiddenItemGuideCompleted = true, LevelIndex = 2, Coins = 50 }.Save();
        await Boot();
        await Click("PlayLevel");
        foreach (var kind in Stock.Kinds)
        {
            var button = Button("Use" + kind);
            var border = (StyleBoxFlat)button.GetThemeStylebox("normal");
            if (button.Size != Vector2.One * 60 || button.Size.X >= DTidyRoom.Presentation.TrayPanel.SlotSize ||
                border.BorderWidthLeft != 3 || button.GetNode<TextureRect>("ToolIcon").Size.X <= 26 ||
                button.GetNode<Control>("AdIcon").Visible || !button.GetNode<Control>("Price").Visible)
                throw new InvalidOperationException($"Incorrect {kind} button, border or icon size");
        }
        Tap(Target(Room.FindItem("pillow_2")!));
        var expand = Button("UseSpace");
        MouseClick(expand.GetGlobalRect().GetCenter());
        if (!expand.GetNode<Label>("Waiting").IsVisibleInTree() || !expand.Disabled)
            throw new InvalidOperationException("No feedback on a queued tool");
        await Delay(1.65);
        if (Room.FindItem("pillow_2") != null || expand.GetNode<Label>("Waiting").Visible)
            throw new InvalidOperationException("Tool discarded an earlier pickup or failed to settle");
        var adIcon = Button("UseLens").GetNode<Control>("AdIcon");
        if (!adIcon.Visible || adIcon.Size != Vector2.One * 21 || Button("UseLens").GetNode<Control>("Price").Visible)
            throw new InvalidOperationException("Tool price did not change to an ad after spending the last coins");
        await Boot();
        await Click("PrimaryChoice");
        var panel = _game.GetChildren().OfType<DTidyRoom.Presentation.TrayPanel>().Single();
        if (panel.TemporaryCount != 3 || !Button("UseSpace").Disabled ||
            StudyProgress.Load()!.Coins != 0 || !((TextureRect)panel.Slot(3).FindChild("SlotImage1", true, false)).IsVisibleInTree())
            throw new InvalidOperationException("Resuming tool expansion moved existing tray items");
        await UseTool(Booster.Lens);
        if (StudyProgress.Load() is not { Coins: 0, Checkpoint.Hints.Length: 1, Tools.Lens: 0 } ||
            Button("UseLens").Disabled)
            throw new InvalidOperationException("Ad did not activate the lens exactly once");
        GD.Print("Single-tap expansion, restore and ad tools passed");
    }

    private void CheckOffer(string name, bool ad)
    {
        var button = Button(name);
        var label = button.GetNode<Panel>("AdOffer").GetChildren().OfType<Label>().Single();
        if (!button.IsVisibleInTree() || label.Text != "广告解锁" || label.IsVisibleInTree() != ad ||
            button.GetNodeOrNull<Control>("CoinOffer")?.Visible == ad)
            throw new InvalidOperationException($"Wrong payment display for {name}");
    }

    private async Task CheckUnlockOffers()
    {
        foreach (int coins in new[] { 500, 200 })
        {
            new StudyProgress { ExpansionLearned = true, TutorialCompleted = true, LevelIndex = 2, Coins = coins }.Save();
            await Boot();
            await Click("PlayLevel");
            CheckOffer("UnlockOrder", coins < 500);
            CheckOffer("UnlockCoinTray", false);
            CheckOffer("UnlockAdTray", true);

            string paid = coins == 500 ? "UnlockOrder" : "UnlockCoinTray";
            string fallback = coins == 500 ? "UnlockCoinTray" : "UnlockOrder";
            await Click(paid);
            if (!Button("AdInstead").IsVisibleInTree()) throw new InvalidOperationException("No alternative ad");
            await Click("PrimaryChoice");
            if (StudyProgress.Load()!.Coins != 0) throw new InvalidOperationException("Incorrect slot charge");
            CheckOffer(fallback, true);

            await Click(fallback);
            if (Button("AdInstead").IsVisibleInTree() || Button("PrimaryChoice").AccessibilityName != "观看广告解锁")
                throw new InvalidOperationException("Incorrect ad confirmation");
            await Click("SecondaryChoice");
            CheckOffer(fallback, true);
            await Click("UnlockAdTray");
            await Click("PrimaryChoice");
            CheckOffer(fallback, true);
            await Click(fallback);
            await Click("PrimaryChoice");
            var unlockSounds = _sounds.Where(s => s is StudySound.OrderUnlocked or StudySound.TrayUnlocked).ToArray();
            var order = StudySound.OrderUnlocked;
            var tray = StudySound.TrayUnlocked;
            if (!unlockSounds.SequenceEqual(coins == 500 ? new[] { order, tray, tray } : new[] { tray, tray, order }) ||
                _sounds.Contains(StudySound.Delivered))
                throw new InvalidOperationException($"Wrong paid, cancelled or ad unlock sound: {string.Join(", ", _sounds)}");
            await Boot();
            await Click("PrimaryChoice");
            if (StudyProgress.Load() is not { Coins: 0, Checkpoint.Unlocks: { OrderAt: 0, Capacity: 7 } } ||
                Button("UnlockOrder").IsVisibleInTree() || Button("UnlockCoinTray").IsVisibleInTree() ||
                Button("UnlockAdTray").IsVisibleInTree())
                throw new InvalidOperationException("Ad slots did not persist on resume");
        }
        GD.Print("Unlock price thresholds, ad confirmation, cancellation and resume passed");
    }

    private async Task CheckResumeChoices()
    {
        var tools = new Stock(2, 1, 3);
        new StudyProgress { ExpansionLearned = true, TutorialCompleted = true, LevelIndex = 2, Coins = 125, Tools = tools,
            Lesson = ToolLesson.Complete, HighestClearedLevel = 1,
            Checkpoint = new RoundCheckpoint(2, ["pillow_2", "slippers_3"], RoomTheme.Bedroom,
                new RoundUnlocks(0, true, true), [], Expansions: [1]) }.Save();
        await Boot();
        if (Button("SecondaryChoice").Text != "暂不继续" || Button("PrimaryChoice").Text != "继续游戏")
            throw new InvalidOperationException("Unexpected startup resume choices");
        await Click("SecondaryChoice");
        if (!Button("PlayLevel").IsVisibleInTree() || Button("PrimaryChoice").IsVisibleInTree() ||
            StudyProgress.Load()!.Checkpoint is not { Pickups: ["pillow_2", "slippers_3"], Unlocks.Capacity: 7, Expansions: [1] })
            throw new InvalidOperationException("Deferring resume did not preserve the round on the home screen");
        await Click("PlayLevel");
        if (Button("SecondaryChoice").Text != "重新开始" || Button("PrimaryChoice").Text != "继续游戏")
            throw new InvalidOperationException("Unexpected level button resume choices");
        await Click("PrimaryChoice");
        if (_sounds is not [StudySound.Dialog, StudySound.Dialog, StudySound.EnterLevel])
            throw new InvalidOperationException($"Resume replayed pickup sounds: {string.Join(", ", _sounds)}");
        if (Room.Remaining.Count() != 18 || Room.FindItem("pillow_2") != null || Room.FindItem("slippers_3") != null ||
            Button("UnlockOrder").IsVisibleInTree() || !Button("UseSpace").Disabled)
            throw new InvalidOperationException("Deferred round was not restored from the level button");
        await Click("SettingsButton");
        await Click("ExitLevel");
        await Click("SecondaryChoice");
        await Click("PlayLevel");
        if (Button("SecondaryChoice").Text != "重新开始")
            throw new InvalidOperationException("Returning home changed the level button action");
        await Click("SecondaryChoice");
        var saved = StudyProgress.Load()!;
        if (saved is not { Checkpoint: null, LevelIndex: 2, HighestClearedLevel: 1, Coins: 125, Lesson: ToolLesson.Complete } ||
            saved.Tools != tools || Room.Remaining.Count() != 20 || Room.FindItem("pillow_2") == null ||
            !Button("UnlockOrder").IsVisibleInTree() || !Button("UnlockCoinTray").IsVisibleInTree() ||
            saved.ExpansionLearned || !Button("UseSpace").Disabled)
            throw new InvalidOperationException("Restart did not reset just the current round");
        await PlayFreeUnlocks();
        Tap(Target(Room.FindItem("slippers_3")!));
        await Delay(.5);
        if (StudyProgress.Load()!.Checkpoint?.Pickups is not ["slippers_3"])
            throw new InvalidOperationException("Restart did not enter a fresh playable level");
        GD.Print("Startup deferral, manual resume and level restart passed");
    }

    private async Task CheckLessonRestart()
    {
        new StudyProgress
        {
            TutorialCompleted = true, HiddenItemGuideCompleted = true, Lesson = ToolLesson.Complete, Coins = 125,
            Checkpoint = new RoundCheckpoint(1, ["folder_6", "notebook_2"], RoomTheme.Study, default, [],
                StudyLevel.LensPractice.ScenePath, SingleNotebook: true)
        }.Save();
        await Boot();
        await Click("PrimaryChoice");
        if (Button("SettingsButton").Disabled || Room.Remaining.Count() != 15)
            throw new InvalidOperationException("Continue repeated the completed lesson");
        await Click("SettingsButton");
        await Click("ExitLevel");
        await Click("SecondaryChoice");
        await Click("PlayLevel");
        await Click("SecondaryChoice");
        var saved = StudyProgress.Load()!;
        if (!Button("InspectOrder").IsVisibleInTree() || saved.Lesson != ToolLesson.Inspect ||
            saved.Tools != new Stock(1, 1, 1) || saved.Coins != 125 || saved.Checkpoint != null)
            throw new InvalidOperationException("Uncleared first level did not restart its lesson");
        MouseClick(Button("SettingsButton").GetGlobalRect().GetCenter());
        await CheckInspectDismissed();
        saved.ResetUnclearedLesson(1);
        if (saved.Tools != new Stock(1, 1, 1)) throw new InvalidOperationException("Repeated grant");
        saved.HighestClearedLevel = 2;
        saved.Lesson = ToolLesson.Complete;
        saved.ExpansionLearned = true;
        saved.ResetUnclearedLesson(1);
        saved.ResetUnclearedLesson(2);
        if (saved.Lesson != ToolLesson.Complete || !saved.ExpansionLearned)
            throw new InvalidOperationException("Already cleared lessons were reset");
        GD.Print("Uncleared lesson restart and completed round resume passed");
    }

    private async Task CheckWriteFailure()
    {
        new StudyProgress { TutorialCompleted = true, HiddenItemGuideCompleted = true, LevelIndex = 1 }.Save();
        await Boot();
        await Click("PlayLevel");
        MouseClick(new Vector2(20, 875));
        await CheckInspectDismissed();
        var temp = ProjectSettings.GlobalizePath("user://study-progress.cfg.tmp");
        System.IO.Directory.CreateDirectory(temp);
        try
        {
            await Click("UseLens");
            if (StudyProgress.Load() is not { Tools.Lens: 1, Lesson: ToolLesson.Lens })
                throw new InvalidOperationException("Failed guided use was charged");
            await Click("SecondaryChoice");
            if (!Button("PlayLevel").IsVisibleInTree()) throw new InvalidOperationException("Lesson trapped on write failure");
        }
        finally { System.IO.Directory.Delete(temp); }
        await Click("PlayLevel");
        await UseTool(Booster.Lens);
        await Boot();
        await Click("SecondaryChoice");
        await Click("PlayLevel");
        System.IO.Directory.CreateDirectory(temp);
        try
        {
            await Click("SecondaryChoice");
            if (StudyProgress.Load() is not { Checkpoint: not null, Lesson: ToolLesson.Reveal, Tools.Lens: 0 } || Button("PrimaryChoice").Text != "重试")
                throw new InvalidOperationException("Restart lost progress after a failed write");
        }
        finally { System.IO.Directory.Delete(temp); }
        await Click("PrimaryChoice");
        if (StudyProgress.Load() is not { Checkpoint: null, Lesson: ToolLesson.Inspect, Tools.Lens: 1 } || !Button("InspectOrder").IsVisibleInTree())
            throw new InvalidOperationException("Restart retry failed");
        GD.Print("Guided save rollback, exit and restart retry passed");
    }

    private async Task<string> ResumeFinalPickup(int number)
    {
        var level = StudyLevel.ForNumber(number);
        NewProfile(number);
        await Boot();
        await Click("PlayLevel");
        string[] route = LevelChecks.FindRoute(level, Room.Remaining.ToArray(), level.MinimumTrayPeak, []);
        var progress = StudyProgress.Load()!;
        progress.Checkpoint = new RoundCheckpoint(number, route[..^1], level.Theme, default, [], level.ScenePath);
        if (!progress.Save()) throw new InvalidOperationException("Cannot stage final pickup");
        await Boot();
        await Click("PrimaryChoice");
        return route[^1];
    }

    private async Task CheckSettlementRetry()
    {
        string last = await ResumeFinalPickup(2);
        var temp = ProjectSettings.GlobalizePath("user://study-progress.cfg.tmp");
        System.IO.Directory.CreateDirectory(temp);
        try
        {
            Tap(Target(Room.FindItem(last)!));
            await Delay(3);
            await Escape();
            await Click("PrimaryChoice");
            if (Button("PrimaryChoice").Text != "重试保存" || Button("DoubleReward").IsVisibleInTree() ||
                StudyProgress.Load() is not { LevelIndex: 2, Coins: 0, Checkpoint: not null })
                throw new InvalidOperationException("Settlement bypassed write failure");
            await Click("SecondaryChoice");
            await Escape();
        }
        finally { System.IO.Directory.Delete(temp); }
        await Click("PrimaryChoice");
        await WaitForResult();
        var saved = StudyProgress.Load()!;
        if (saved is not { LevelIndex: 3, Coins: StudyProgress.LevelReward, Checkpoint: null } ||
            !Stock.Kinds.Any(kind => saved.Tools == Stock.Unit(kind)) || Button("PrimaryChoice").Text != "下一关")
            throw new InvalidOperationException("Settlement retry lost or duplicated a reward");
        GD.Print("Settlement write failure and idempotent retry passed");
    }

    private static void CheckSlowStorage()
    {
        using var started = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        List<string> writes = [];
        var writer = new ProgressStorage.CheckpointWriter((_, data) =>
        {
            started.Set();
            if (!release.Wait(TimeSpan.FromSeconds(3))) throw new TimeoutException("Pickup blocked main thread");
            writes.Add(data);
            return new ProgressStorage.Result(true);
        });
        writer.Enqueue("test", "first");
        try
        {
            if (!started.Wait(TimeSpan.FromSeconds(3))) throw new TimeoutException("Cannot start file worker");
            writer.Enqueue("test", "second");
            writer.Enqueue("test", "third");
            var settlement = writer.Settle("test", "result");
            if (writer.Poll() != null || settlement.IsCompleted)
                throw new InvalidOperationException("Settlement overtook an uncommitted pickup");
        }
        finally { release.Set(); }
        if (writer.Flush() != true || writes is not ["first", "third", "result"] || writer.Poll() != null)
            throw new InvalidOperationException("Stale snapshot or unbounded pickup backlog");
        NewProfile(3);
        var progress = StudyProgress.Load()!;
        progress.Checkpoint = new RoundCheckpoint(3, ["phone"], RoomTheme.Study, default, [],
            StudyLevel.ForNumber(3).ScenePath);
        progress.QueuePickup();
        progress.Checkpoint = null;
        progress.LevelIndex = 4;
        if (!progress.Save() || StudyProgress.Load() is not { LevelIndex: 4, Checkpoint: null })
            throw new InvalidOperationException("Old pickup overwrote a newer transaction");

        var temp = ProjectSettings.GlobalizePath("user://study-progress.cfg.tmp");
        System.IO.Directory.CreateDirectory(temp);
        try
        {
            progress.QueuePickup();
            if (ProgressStorage.Flush() != false)
                throw new InvalidOperationException("Background save error was lost");
        }
        finally { System.IO.Directory.Delete(temp); }
        GD.Print("Slow storage coalescing, ordering and write failure passed");
    }

    private async Task CheckStorage()
    {
        NewProfile(5);
        await Boot();
        await Click("PlayLevel");
        CheckPencilCases();
        Tap(Target(Room.FindItem("stick")!));
        await Delay(.1);
        var file = ProjectSettings.GlobalizePath("user://study-progress.cfg");
        ProgressStorage.Flush();
        var original = System.IO.File.ReadAllText(file);
        System.IO.File.WriteAllText(file, original[..^30]);
        await Boot();
        await Click("PrimaryChoice");
        CheckPencilCases();
        if (Room.FindItem("stick") != null || Room.Remaining.Count() != 199 ||
            StudyProgress.Load()!.Checkpoint?.ScenePath != StudyLevel.ForNumber(5).ScenePath)
            throw new InvalidOperationException("Checkpoint backup recovery failed");

        var old = new RoundCheckpoint(3, ["book_4"], RoomTheme.Study, default, []);
        if (StudyLevel.ForCheckpoint(old) != StudyLevel.ForNumber(1))
            throw new InvalidOperationException("Legacy cycle changed scenes");
        const string previous = "res://scenes/levels/study-mail.tscn";
        var mail = new RoundCheckpoint(5, ["ledger"], RoomTheme.Study, default, [], previous);
        if (StudyLevel.ForCheckpoint(mail).ScenePath != previous || StudyLevel.ForNumber(5).ScenePath == previous)
            throw new InvalidOperationException("Legacy mail round lost its layout");
        var invalid = StudyProgress.Load()!;
        invalid.Checkpoint = mail with { Pickups = ["ledger", "ledger"] };
        invalid.Save();
        await Boot();
        await Click("PrimaryChoice");
        if (Button("PrimaryChoice").Text != "重新开始" || StudyProgress.Load()!.Checkpoint == null)
            throw new InvalidOperationException("Invalid replay was silently dropped");
        await Click("SecondaryChoice");
        await Click("PlayLevel");
        await Click("PrimaryChoice");
        var damaged = System.IO.File.ReadAllText(file);
        await Click("PrimaryChoice");
        if (StudyProgress.Load() is not { Checkpoint: null, LevelIndex: 5 } ||
            !System.IO.Directory.EnumerateFiles(System.IO.Path.GetDirectoryName(file)!, "*.damaged-*")
                .Any(path => System.IO.File.ReadAllText(path) == damaged))
            throw new InvalidOperationException("Invalid replay was not archived");
        const string broken = ";tidy1 broken\ninvalid";
        System.IO.File.WriteAllText(file, broken);
        System.IO.File.WriteAllText(file + ".bak", broken);
        await Boot();
        await Click("PrimaryChoice"); // Retry without rewriting either damaged file.
        await Click("SecondaryChoice");
        foreach (bool down in new[] { true, false })
            GetViewport().PushInput(new InputEventKey { Keycode = Key.Escape, Pressed = down }, true);
        await Delay(.5);
        if (Button("PlayLevel").IsVisibleInTree() || !Button("PrimaryChoice").IsVisibleInTree() ||
            Button("PrimaryChoice").Text != "重试" || System.IO.File.ReadAllText(file) != broken)
            throw new InvalidOperationException("Escape bypassed save recovery");
        await Click("SecondaryChoice");
        await Click("SecondaryChoice"); // Cancel.
        await Click("SecondaryChoice");
        await Click("PrimaryChoice"); // Explicit reset.
        if (StudyProgress.Load() is not { TutorialCompleted: false } ||
            !System.IO.Directory.EnumerateFiles(System.IO.Path.GetDirectoryName(file)!, "*.damaged-*")
                .Any(path => System.IO.File.ReadAllText(path) == broken))
            throw new InvalidOperationException("Reset failed to preserve damaged progress");
        GD.Print("Backup recovery, cancellation, reset and legacy scene resolution passed");
    }

    private void CheckPencilCases()
    {
        if (Room.FindItem("RugDraw/case") is not { Support: null } ||
            Room.FindItem("Beside/case")?.Support?.ItemId != "Beside/book")
            throw new InvalidOperationException("Lost the distinction between loose and stacked pencil cases");
    }

    private void LoseFocus()
    {
        _game.PropagateNotification((int)NotificationApplicationFocusOut);
        _game.PropagateNotification((int)NotificationApplicationFocusIn);
    }

    private static void NewProfile(int level)
    {
        var progress = new StudyProgress { ExpansionLearned = true, Lesson = ToolLesson.Complete, LevelIndex = level, TutorialCompleted = true, HiddenItemGuideCompleted = true };
        if (!progress.Save()) throw new InvalidOperationException("Cannot initialize test save");
    }

    private async Task CheckAudioShutdown()
    {
        var audio = _game.GetNode<StudyAudio>("StudyAudio");
        var music = audio.GetNode<AudioStreamPlayer>("StudyMusic");
        if (!music.HasStreamPlayback()) throw new InvalidOperationException("Music stopped before shutdown");
        audio.Play(StudySound.Coins);
        var drain = audio.DrainAsync();
        int sounds = _sounds.Count;
        audio.Play(StudySound.Dialog);
        if (!await drain) throw new InvalidOperationException("Timed out waiting for playback release");
        if (_sounds.Count != sounds) throw new InvalidOperationException("Sound started during shutdown");
        foreach (var player in audio.GetChildren().OfType<AudioStreamPlayer>())
            if (player.Playing || player.Stream != null)
                throw new InvalidOperationException($"Player {player.Name} still active after shutdown");
        GD.Print("Music and effect shutdown passed");
    }

    private async Task Boot()
    {
        if (_game != null)
        {
            _game.QueueFree();
            await Frame();
        }
        _game = _mainScene.Instantiate();
        AddChild(_game);
        _sounds.Clear();
        _game.GetNode<StudyAudio>("StudyAudio").Played += _sounds.Add;
        await Delay(1.6);
    }

    private bool CanAim(RoomItem item)
    {
        var pixel = Camera.UnprojectPosition(item.FocusPosition);
        return Room.PickItem(Camera, pixel, true) == item;
    }

    private Vector2 Target(RoomItem item)
    {
        if (item.IsConcealed) throw new InvalidOperationException($"Concealed {item.ItemId}");
        Vector2 center = Camera.UnprojectPosition(item.FocusPosition);
        float radius = item.GetFocusRadius(Camera, center);
        for (float distance = 0; distance < radius + 1; distance += 2)
        for (int i = 0; i < 24; i++)
        {
            Vector2 pixel = center + Vector2.FromAngle(i * Mathf.Tau / 24) * distance;
            Vector3 ray = Camera.ProjectRayOrigin(pixel);
            if (float.IsFinite(item.HitDistanceSquared(ray, ray + Camera.ProjectRayNormal(pixel) * Camera.Far)) &&
                Room.PickItem(Camera, pixel, true) == item) return pixel;
        }
        throw new InvalidOperationException($"No touch point for {item.ItemId}");
    }

    private void MouseClick(Vector2 point)
    {
        foreach (bool pressed in new[] { true, false })
            GetViewport().PushInput(new InputEventMouseButton
            {
                Position = point, ButtonIndex = MouseButton.Left, Pressed = pressed
            }, true);
    }

    private void Tap(Vector2 point)
    {
        Touch(point, true);
        Touch(point, false);
    }

    private void Touch(Vector2 point, bool down)
    {
        using var input = new InputEventScreenTouch { Position = point, Pressed = down, Index = 0 };
        GetViewport().PushInput(input, true);
    }

    private Button Button(string name) => (Button)_game.FindChild(name, true, false);

    private async Task UseTool(Booster kind)
    {
        await Click("Use" + kind);
        if (Button("PrimaryChoice").IsVisibleInTree() || Button("SecondaryChoice").IsVisibleInTree())
            throw new InvalidOperationException($"{kind} required a second tap");
    }

    private async Task Click(string name)
    {
        var button = Button(name);
        if (!button.IsVisibleInTree() || button.Disabled) throw new InvalidOperationException($"Unavailable {name}");
        button.EmitSignal(BaseButton.SignalName.Pressed);
        await Delay(1.65);
    }

    private SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    private SignalAwaiter Delay(double seconds) => ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
}
