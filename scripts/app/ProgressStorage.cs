using Godot;
using System.IO;
using System.Text;

namespace TidyRoom.App;

internal static class ProgressStorage
{
    private static string Main => ProjectSettings.GlobalizePath("user://study-progress.cfg");
    private const string Header = ";tidy1 ";

    private static readonly CheckpointWriter Pickups = new(Commit);

    internal static bool? Poll() => Pickups.Poll();
    internal static bool? Flush() => Pickups.Flush();

    internal static StudyProgress? Load()
    {
        Flush();
        try
        {
            string? primary = Read(Main);
            if (Decode(primary) is { } valid) return valid;

            string? backup = Read(Main + ".bak");
            if (primary == null && backup == null) return new StudyProgress();

            StudyProgress? recovered = Decode(backup) ?? Salvage(primary) ?? Salvage(backup);
            if (recovered == null) return null;
            Archive(Main);
            if (backup != null && Decode(backup) == null) Archive(Main + ".bak");
            GD.PushWarning("Recovered local progress. Damaged files retained beside the save.");
            return recovered.Save() ? recovered : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning(error.Message);
            return null;
        }
    }

    private static string? Read(string path)
    {
        try { return File.ReadAllText(path); }
        catch (FileNotFoundException) { return null; }
    }

    private static void Archive(string path)
    {
        if (File.Exists(path)) File.Copy(path, path + ".damaged-" + Guid.NewGuid().ToString("N"));
    }

    public static bool Reset() => ArchiveAndSave(new StudyProgress());

    internal static bool ArchiveAndSave(StudyProgress progress)
    {
        Flush();
        try
        {
            Archive(Main);
            Archive(Main + ".bak");
            return progress.Save();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning(error.Message);
            return false;
        }
    }

    private static StudyProgress? Salvage(string? text)
    {
        // A truncated checkpoint can leave both preceding profile sections intact.
        if (text == null) return null;
        int boundary = text.IndexOf("[round]", StringComparison.Ordinal);
        if (boundary <= 0) return null;
        string profile = text[..boundary];
        return Decode(profile, profileOnly: true);
    }

    private static StudyProgress? Decode(string? text, bool profileOnly = false)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        if (text.StartsWith(Header, StringComparison.Ordinal) && !profileOnly)
        {
            int end = text.IndexOf('\n');
            if (end < Header.Length || text[Header.Length..end] != text[(end + 1)..].Sha256Text()) return null;
        }

        using var config = new ConfigFile();
        if (config.Parse(text) != Error.Ok) return null;
        return StudyProgress.Decode(config);
    }

    internal static string Encode(ConfigFile config)
    {
        string content = config.EncodeToText();
        return Header + content.Sha256Text() + "\n" + content;
    }

    internal static void QueuePickup(string data) => Pickups.Enqueue(Main, data);
    internal static Task<Result> QueueSettlement(string data) => Pickups.Settle(Main, data);

    internal static bool Write(string data)
    {
        Flush();
        return Report(Commit(Main, data));
    }

    // Worker code uses only immutable strings and file APIs. The primary file
    // commits the transaction even when updating the recovery copy fails.
    internal readonly record struct Result(bool Saved, string? Warning = null);

    private static Result Commit(string path, string data)
    {
        bool saved = false;
        try
        {
            WriteAtomic(path, data);
            saved = true;
            WriteAtomic(path + ".bak", data);
            return new Result(true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return new Result(saved, (saved ? "Backup failed: " : "Save failed: ") + error.Message);
        }
    }

    private static bool Report(Result result)
    {
        if (result.Warning != null) GD.PushWarning(result.Warning);
        return result.Saved;
    }

    private static void WriteAtomic(string path, string data)
    {
        File.WriteAllText(path + ".tmp", data, new UTF8Encoding(false));
        File.Move(path + ".tmp", path, overwrite: true);
    }

    // Owned by the main thread. At most one file writer runs, plus one
    // waiting snapshot that already includes all earlier ordinary pickups.
    internal sealed class CheckpointWriter(Func<string, string, Result> write)
    {
        private Task<Result>? _active;
        private (string Path, string Data)? _latest;

        internal void Enqueue(string path, string data)
        {
            if (_active == null) _active = Task.Run(() => write(path, data));
            else _latest = (path, data);
        }

        // Keep the last playable checkpoint even if the subsequent reward write
        // fails. Flush on suspend/exit observes the entire ordered transaction.
        internal Task<Result> Settle(string path, string data)
        {
            var previous = _active;
            var checkpoint = _latest;
            _latest = null;
            _active = Task.Run(async () =>
            {
                if (previous != null) await previous.ConfigureAwait(false);
                if (checkpoint is { } last) write(last.Path, last.Data);
                return write(path, data);
            });
            return _active;
        }

        internal bool? Poll() => _active is { IsCompleted: true } ? Complete() : null;

        internal bool? Flush()
        {
            bool? saved = null;
            while (_active != null) saved = Complete();
            return saved;
        }

        private bool Complete()
        {
            var result = _active!.GetAwaiter().GetResult();
            _active = null;
            if (_latest is { } next)
            {
                _latest = null;
                Enqueue(next.Path, next.Data);
            }
            return Report(result);
        }
    }
}
