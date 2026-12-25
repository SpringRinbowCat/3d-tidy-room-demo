using Godot;
using TidyRoom.World;

namespace TidyRoom.App;

internal sealed record RoundCheckpoint(int LevelIndex, string[] Pickups, RoomTheme Theme, RoundUnlocks Unlocks,
    int[] Revivals, string? ScenePath = null, int[]? Expansions = null, string[]? Hints = null, bool Practice = false, bool SingleNotebook = false);

// Persisted separately so abandoning a checkpoint cannot grant tools twice.
// Append new steps only. Values 0–6 are also stored in pre-v9 profiles.
internal enum ToolLesson { NotStarted, Lens, Take, Store, Undo, Space, Complete, Inspect, Reveal, Fill }

internal sealed class StudyProgress
{
    private const string LegacySection = "progress";
    private const string TutorialSection = "tutorial";
    private const string PlayerSection = "player";
    private const string RoundSection = "round";
    private const int RoundVersion = 9;
    public const int TutorialReward = 1000;
    public const int LevelReward = 50;

    public bool TutorialCompleted { get; set; }
    public bool HiddenItemGuideCompleted { get; set; }
    public int LevelIndex { get; set; } = 1;
    public int HighestClearedLevel { get; set; }
    public bool ExpansionLearned { get; set; }
    public ToolLesson Lesson { get; set; }
    public Stock Tools { get; set; }
    public long Coins { get; set; }
    public RoundCheckpoint? Checkpoint { get; set; }

    // Refill only guided uses. The next lesson consumes exactly one of each,
    // leaving earned stock intact even after repeated partial restarts.
    internal void ResetUnclearedLesson(int number)
    {
        if (number <= HighestClearedLevel) return;
        if (number == 2) ExpansionLearned = false;
        if (number != 1 || Lesson == ToolLesson.NotStarted) return;
        Tools += Lesson switch
        {
            ToolLesson.Complete => new Stock(1, 1, 1),
            ToolLesson.Fill or ToolLesson.Space => new Stock(1, 1, 0),
            ToolLesson.Reveal or ToolLesson.Take or ToolLesson.Store or ToolLesson.Undo => Stock.Unit(Booster.Lens),
            _ => default
        };
        Lesson = ToolLesson.Inspect;
    }

    public static StudyProgress? Load()
    {
        var progress = ProgressStorage.Load();
        if (progress is { _needsMigration: true }) progress.Save();
        return progress;
    }

    private bool _needsMigration;

    internal static StudyProgress? Decode(ConfigFile config)
    {
        bool legacy = config.HasSectionKey(LegacySection, "tutorial_completed");
        if (!legacy && (!config.HasSectionKey(TutorialSection, "completed") ||
            !config.HasSectionKey(PlayerSection, "level_index"))) return null;
        if (config.GetValue(TutorialSection, "completed", false).VariantType != Variant.Type.Bool ||
            config.GetValue(PlayerSection, "level_index", 1).VariantType != Variant.Type.Int ||
            config.GetValue(PlayerSection, "coins", 0).VariantType != Variant.Type.Int ||
            config.GetValue(PlayerSection, "coins", 0).AsInt64() < 0 ||
            config.GetValue(PlayerSection, "level_index", 1).AsInt64() is < 1 or >= int.MaxValue ||
            (config.HasSectionKey(PlayerSection, "tutorial_rewarded") &&
             !config.HasSectionKey(PlayerSection, "coins"))) return null;

        var progress = new StudyProgress();
        progress.TutorialCompleted = config.GetValue(TutorialSection, "completed",
            config.GetValue(LegacySection, "tutorial_completed", false)).AsBool();
        progress.LevelIndex = Math.Max(1, config.GetValue(PlayerSection, "level_index",
            config.GetValue(LegacySection, "level_index", 1)).AsInt32());
        progress.HighestClearedLevel = Math.Max(0, config.GetValue(PlayerSection, "highest_cleared_level",
            progress.LevelIndex - 1).AsInt32());
        progress.HiddenItemGuideCompleted = config.GetValue(TutorialSection, "hidden_item_completed",
            progress.HighestClearedLevel > 0 || progress.LevelIndex > 1).AsBool();
        progress.ExpansionLearned = config.GetValue(TutorialSection, "expansion_learned",
            progress.LevelIndex > 2 || (progress.LevelIndex == 2 && config.HasSection(RoundSection))).AsBool();
        progress.Lesson = (ToolLesson)config.GetValue(TutorialSection, "tool_step",
            progress.LevelIndex > 1 || progress.HighestClearedLevel > 0 ? (int)ToolLesson.Complete : 0).AsInt32();
        if (!Enum.IsDefined(progress.Lesson)) return null;
        progress.Coins = Math.Max(0L, config.GetValue(PlayerSection, "coins", 0L).AsInt64());

        foreach (var kind in Stock.Kinds)
        {
            var count = config.GetValue("boosters", kind.ToString(), 0);
            if (count.VariantType != Variant.Type.Int || count.AsInt64() is < 0 or > 1000000000) return null;
        }
        progress.Tools = new Stock(config.GetValue("boosters", "Lens", 0).AsInt32(),
            config.GetValue("boosters", "Undo", 0).AsInt32(), config.GetValue("boosters", "Space", 0).AsInt32());

        int roundLevel = config.GetValue(RoundSection, "level_index", 0).AsInt32();
        int version = config.GetValue(RoundSection, "version", 0).AsInt32();
        int theme = version == 1 ? (int)RoomTheme.Study : config.GetValue(RoundSection, "theme", -1).AsInt32();
        Variant pickups = config.GetValue(RoundSection, "pickups", Variant.From(Array.Empty<string>()));
        if (progress.TutorialCompleted && roundLevel >= 1 && roundLevel <= progress.LevelIndex &&
            version is >= 1 and <= RoundVersion && Enum.IsDefined(typeof(RoomTheme), theme) &&
            pickups.VariantType == Variant.Type.PackedStringArray)
        {
            string[] history = pickups.AsStringArray();
            if (version == 2 && theme == (int)RoomTheme.Bedroom)
            {
                MigrateBedroomPicks(history);
            }
            RoundUnlocks unlocks = default;
            if (version >= 4)
            {
                int at = config.GetValue(RoundSection, "order_at", -1).AsInt32();
                unlocks = new RoundUnlocks(at >= 0 && at <= history.Length ? at : null,
                    config.GetValue(RoundSection, "coin_tray", false).AsBool(),
                    config.GetValue(RoundSection, "ad_tray", false).AsBool());
            }
            var expansionData = config.GetValue(RoundSection, "expansions", Variant.From(Array.Empty<int>()));
            int[] expansions = expansionData.VariantType == Variant.Type.PackedInt32Array ? expansionData.AsInt32Array() : [];
            string[] hints = [];
            if (version >= 8)
            {
                var ids = config.GetValue(RoundSection, "hints", Variant.From(Array.Empty<string>()));
                if (ids.VariantType == Variant.Type.PackedStringArray) hints = ids.AsStringArray();
            }
            else if (config.GetValue(RoundSection, "hint", "").AsString() is { Length: > 0 } hint)
                hints = [hint];
            if (history.Length > 0 || unlocks != default || expansions.Length > 0 || hints.Length > 0)
            {
                var revivals = config.GetValue(RoundSection, "revivals", Variant.From(Array.Empty<int>()));
                int[] indices = revivals.VariantType == Variant.Type.PackedInt32Array ? revivals.AsInt32Array() : [];
                // Older alternating rounds always used the first room of their theme.
                string? scene = version < 6 ? null : config.GetValue(RoundSection, "scene", "").AsString();
                if (StudyLevel.Resolve((RoomTheme)theme, scene) != null)
                    progress.Checkpoint = new RoundCheckpoint(roundLevel, history, (RoomTheme)theme, unlocks, indices, scene, expansions,
                        hints, config.GetValue(RoundSection, "practice", false).AsBool(),
                        roundLevel == 1 && config.GetValue(RoundSection, "single_notebook", false).AsBool());
            }
        }

        // Profiles created before coins existed also get the one-time tutorial award.
        if (progress.TutorialCompleted && !config.HasSectionKey(PlayerSection, "tutorial_rewarded"))
        {
            progress.Coins += TutorialReward;
            progress._needsMigration = true;
        }
        return progress;
    }

    // Keep the order slot and delivery sequence of every accepted pick. Version 2
    // requested pillows, slippers, phones, clocks and shirts (four of each).
    internal static void MigrateBedroomPicks(string[] history)
    {
        for (int i = 0; i < history.Length; i++)
        {
            history[i] = history[i] switch
            {
                "pillow_2" => "slippers_3",
                "pillow_8" => "slippers_7",
                "pillow_12" => "slippers_11",
                "pillow_14" => "slippers_15",
                "slippers_3" => "notebook_6",
                "slippers_7" => "notebook_2",
                "slippers_11" => "notebook_10",
                "slippers_15" => "notebook_13",
                "clock_2_top" => "pillow_2",
                "clock_6" => "pillow_8",
                "clock_10" => "pillow_12",
                "clock_13_top" => "pillow_14",
                _ => history[i]
            };
        }
    }

    public bool Save() => ProgressStorage.Write(Encode());

    internal void QueuePickup() => ProgressStorage.QueuePickup(Encode());
    internal Task<ProgressStorage.Result> QueueSettlement() => ProgressStorage.QueueSettlement(Encode());

    private string Encode()
    {
        using var config = new ConfigFile();
        config.SetValue(TutorialSection, "completed", TutorialCompleted);
        config.SetValue(TutorialSection, "expansion_learned", ExpansionLearned);
        config.SetValue(TutorialSection, "tool_step", (int)Lesson);
        config.SetValue(TutorialSection, "hidden_item_completed", HiddenItemGuideCompleted);
        config.SetValue(PlayerSection, "level_index", LevelIndex);
        config.SetValue(PlayerSection, "highest_cleared_level", HighestClearedLevel);
        config.SetValue(PlayerSection, "coins", Coins);
        config.SetValue(PlayerSection, "tutorial_rewarded", TutorialCompleted);
        foreach (var kind in Stock.Kinds) config.SetValue("boosters", kind.ToString(), Tools[kind]);
        if (Checkpoint is { } round)
        {
            config.SetValue(RoundSection, "version", RoundVersion);
            config.SetValue(RoundSection, "level_index", round.LevelIndex);
            config.SetValue(RoundSection, "scene", StudyLevel.ForCheckpoint(round).ScenePath);
            config.SetValue(RoundSection, "theme", (int)round.Theme);
            config.SetValue(RoundSection, "pickups", round.Pickups);
            config.SetValue(RoundSection, "practice", round.Practice);
            config.SetValue(RoundSection, "single_notebook", round.SingleNotebook);
            config.SetValue(RoundSection, "hints", round.Hints ?? Array.Empty<string>());
            config.SetValue(RoundSection, "expansions", round.Expansions ?? Array.Empty<int>());
            config.SetValue(RoundSection, "revivals", round.Revivals);
            config.SetValue(RoundSection, "order_at", round.Unlocks.OrderAt ?? -1);
            config.SetValue(RoundSection, "coin_tray", round.Unlocks.CoinTray);
            config.SetValue(RoundSection, "ad_tray", round.Unlocks.AdTray);
        }

        return ProgressStorage.Encode(config);
    }
}
