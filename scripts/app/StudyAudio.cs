using Godot;

namespace TidyRoom.App;

internal enum StudySound
{
    Delivered,
    Stored,
    Blocked,
    OrderCompleted,
    RoundCleared,
    RoundEnded
}

public partial class StudyAudio : Node
{
    private const string AssetFolder = "res://assets/audio/study/";
    private readonly Dictionary<StudySound, AudioStreamPlayer> _effects = new();

    public override void _Ready()
    {
        AddEffect(StudySound.Delivered, "deliver.wav", -12.0f);
        AddEffect(StudySound.Stored, "store.wav", -12.0f);
        AddEffect(StudySound.Blocked, "blocked.wav", -16.0f);
        AddEffect(StudySound.OrderCompleted, "order-complete.wav", -11.0f);
        AddEffect(StudySound.RoundCleared, "round-cleared.wav", -10.0f);
        AddEffect(StudySound.RoundEnded, "round-ended.wav", -13.0f);

        if (LoadAudio("study-loop.wav") is { } music)
        {
            music.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            music.LoopBegin = 0;
            music.LoopEnd = (int)Math.Round(music.GetLength() * music.MixRate);
            var background = new AudioStreamPlayer { Name = "StudyMusic", Bus = "Music", Stream = music, VolumeDb = -14.0f };
            AddChild(background);
            background.Play();
        }
    }

    public override void _ExitTree()
    {
        foreach (AudioStreamPlayer player in GetChildren().OfType<AudioStreamPlayer>())
        {
            player.Stop();
            player.Stream = null;
        }
    }

    internal void Play(StudySound sound)
    {
        if (_effects.TryGetValue(sound, out AudioStreamPlayer? player))
        {
            player.Play();
        }
    }

    private void AddEffect(StudySound sound, string file, float volume)
    {
        if (LoadAudio(file) is not { } stream)
        {
            return;
        }

        var player = new AudioStreamPlayer
        {
            Name = sound.ToString(),
            Bus = "Effects",
            Stream = stream,
            VolumeDb = volume,
            MaxPolyphony = 2
        };
        _effects.Add(sound, player);
        AddChild(player);
    }

    private static AudioStreamWav? LoadAudio(string file)
    {
        string path = AssetFolder + file;
        AudioStreamWav? stream = ResourceLoader.Exists(path, "AudioStreamWAV")
            ? GD.Load<AudioStreamWav>(path)
            : AudioStreamWav.LoadFromFile(path);
        if (stream is null)
        {
            GD.PushWarning($"Could not load study audio '{path}'.");
        }

        return stream;
    }
}
