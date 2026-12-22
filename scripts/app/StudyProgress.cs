using Godot;

namespace TidyRoom.App;

internal sealed record RoundCheckpoint(int LevelIndex, string[] Pickups);

internal sealed class StudyProgress
{
    private const string SavePath = "user://study-progress.cfg";
    private const string LegacySection = "progress";
    private const string TutorialSection = "tutorial";
    private const string PlayerSection = "player";
    private const string RoundSection = "round";
    private const int RoundVersion = 1;

    public bool TutorialCompleted { get; set; }
    public int LevelIndex { get; set; } = 1;
    public int HighestClearedLevel { get; set; }
    public long Coins { get; set; }
    public RoundCheckpoint? Checkpoint { get; set; }

    public static StudyProgress Load()
    {
        var progress = new StudyProgress();
        using var config = new ConfigFile();
        Error result = config.Load(SavePath);
        if (result != Error.Ok)
        {
            if (result != Error.FileNotFound)
            {
                GD.PushWarning($"Could not read study progress: {result}");
            }

            return progress;
        }

        int lastLevel = StudyLevel.Sequence.Count - 1;
        progress.TutorialCompleted = config.GetValue(TutorialSection, "completed",
            config.GetValue(LegacySection, "tutorial_completed", false)).AsBool();
        progress.LevelIndex = Math.Clamp(config.GetValue(PlayerSection, "level_index",
            config.GetValue(LegacySection, "level_index", 1)).AsInt32(), 1, lastLevel);
        progress.HighestClearedLevel = Math.Clamp(config.GetValue(PlayerSection, "highest_cleared_level",
            progress.LevelIndex - 1).AsInt32(), 0, lastLevel);
        progress.Coins = Math.Max(0L, config.GetValue(PlayerSection, "coins", 0L).AsInt64());

        int roundLevel = config.GetValue(RoundSection, "level_index", 0).AsInt32();
        Variant pickups = config.GetValue(RoundSection, "pickups", Variant.From(Array.Empty<string>()));
        if (progress.TutorialCompleted && roundLevel >= 1 && roundLevel <= lastLevel &&
            config.GetValue(RoundSection, "version", 0).AsInt32() == RoundVersion &&
            pickups.VariantType == Variant.Type.PackedStringArray)
        {
            string[] history = pickups.AsStringArray();
            if (history.Length > 0)
            {
                progress.Checkpoint = new RoundCheckpoint(roundLevel, history);
            }
        }

        return progress;
    }

    public void Save()
    {
        using var config = new ConfigFile();
        config.SetValue(TutorialSection, "completed", TutorialCompleted);
        config.SetValue(PlayerSection, "level_index", LevelIndex);
        config.SetValue(PlayerSection, "highest_cleared_level", HighestClearedLevel);
        config.SetValue(PlayerSection, "coins", Coins);
        if (Checkpoint is { } round)
        {
            config.SetValue(RoundSection, "version", RoundVersion);
            config.SetValue(RoundSection, "level_index", round.LevelIndex);
            config.SetValue(RoundSection, "pickups", round.Pickups);
        }

        string temporary = SavePath + ".tmp";
        Error result = config.Save(temporary);
        if (result == Error.Ok)
        {
            result = DirAccess.RenameAbsolute(temporary, SavePath);
        }

        if (result != Error.Ok)
        {
            GD.PushWarning($"Could not save study progress: {result}");
        }
    }
}
