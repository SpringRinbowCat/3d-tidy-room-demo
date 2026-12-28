using Godot;

namespace TidyRoom.App;

internal enum StudySound
{
    EnterLevel,
    Dialog,
    Coins,
    Delivered,
    Stored,
    OrderUnlocked,
    TrayUnlocked,
    Revived,
    Lens,
    Undo,
    Expand,
    Blocked,
    OrderCompleted,
    RoundCleared,
    RoundEnded,
    EmptyTap
}

public partial class StudyAudio : Node
{
    private const string AssetFolder = "res://assets/audio/study/";
    private const ulong ShutdownTimeoutMs = 400;
    private readonly Dictionary<StudySound, AudioStreamPlayer> _effects = new();
    private bool _stopped;
    internal event Action<StudySound>? Played;

    public override void _Ready()
    {
        AddEffect(StudySound.EnterLevel, "enter-level.wav", -10f);
        AddEffect(StudySound.Dialog, "dialog.wav", -10f);
        AddEffect(StudySound.Coins, "coins.wav", -10f);
        AddEffect(StudySound.Delivered, "deliver.wav", -14f, .9f);
        AddEffect(StudySound.Stored, "store.wav", -14f);
        AddEffect(StudySound.OrderUnlocked, "unlock.wav", -10f);
        AddEffect(StudySound.TrayUnlocked, "unlock.wav", -10f);
        AddEffect(StudySound.Revived, "revive.wav", -18f);
        AddEffect(StudySound.Lens, "lens.wav", -22f, .4f);
        AddEffect(StudySound.Undo, "undo.wav", -20f, 1.24f);
        AddEffect(StudySound.Expand, "expand.wav", -20f, 1.1f);
        // Kenney Interface Sounds, drop_003.ogg (CC0).
        AddEffect(StudySound.EmptyTap, "empty-tap.wav", -21f, .78f);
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

    public override void _ExitTree() => StopPlayers();

    internal async Task<bool> DrainAsync()
    {
        var pending = new List<AudioStreamPlayback>();
        try
        {
            StopPlayers(pending);
            var tree = GetTree();
            ulong deadline = Time.GetTicksMsec() + ShutdownTimeoutMs;
            // Stop queues a mixer fade-out. Once only our wrapper owns the
            // playback we can release it. Looking it up by ID recreates a wrapper.
            while (pending.Exists(playback => playback.GetReferenceCount() > 1))
            {
                if (Time.GetTicksMsec() >= deadline) return false;
                await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            }
            return true;
        }
        finally
        {
            foreach (var playback in pending) playback.Dispose();
        }
    }

    private void StopPlayers(List<AudioStreamPlayback>? pending = null)
    {
        if (_stopped) return;
        _stopped = true;
        foreach (AudioStreamPlayer player in GetChildren().OfType<AudioStreamPlayer>())
        {
            if (pending != null && player.HasStreamPlayback())
                pending.Add(player.GetStreamPlayback());
            player.Stop();
            player.Stream = null;
        }
    }

    internal void Play(StudySound sound)
    {
        if (!_stopped && _effects.TryGetValue(sound, out AudioStreamPlayer? player))
        {
            player.Play();
            Played?.Invoke(sound);
        }
    }

    private void AddEffect(StudySound sound, string file, float volume, float pitch = 1f)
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
            PitchScale = pitch,
            // Two overlapping ticks per flight, with base and bonus flights allowed together.
            MaxPolyphony = sound == StudySound.Coins ? 4 : 2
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
