using Godot;

namespace TidyRoom.App;

internal sealed class StudyProgress
{
    private const string SavePath = "user://study-progress.cfg";
    private const string Section = "progress";

    public bool TutorialCompleted { get; set; }
    public int LevelIndex { get; set; } = 1;
    public List<string> TutorialPickups { get; } = [];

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

        progress.TutorialCompleted = config.GetValue(Section, "tutorial_completed", false).AsBool();
        progress.LevelIndex = Math.Clamp(config.GetValue(Section, "level_index", 1).AsInt32(), 1, StudyLevel.Sequence.Count - 1);
        Variant pickups = config.GetValue(Section, "tutorial_pickups", Variant.From(Array.Empty<string>()));
        if (pickups.VariantType == Variant.Type.PackedStringArray)
        {
            progress.TutorialPickups.AddRange(pickups.AsStringArray());
        }

        return progress;
    }

    public void Save()
    {
        using var config = new ConfigFile();
        config.SetValue(Section, "tutorial_completed", TutorialCompleted);
        config.SetValue(Section, "level_index", LevelIndex);
        config.SetValue(Section, "tutorial_pickups", TutorialPickups.ToArray());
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
