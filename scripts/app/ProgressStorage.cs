using Godot;
using System.IO;
using System.Text;

namespace TidyRoom.App;

internal static class ProgressStorage
{
    private static string Main => ProjectSettings.GlobalizePath("user://study-progress.cfg");
    private const string Header = ";tidy1 ";

    // Only immutable strings cross the thread boundary. Join the single pending mirror
    // before reading, replacing or archiving either file so an older write cannot win.
    private static Task? _mirror;

    internal static void FlushBackup()
    {
        if (_mirror == null) return;
        try { _mirror.GetAwaiter().GetResult(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Backup failed: {error.Message}");
        }
        finally { _mirror = null; }
    }

    internal static StudyProgress? Load()
    {
        FlushBackup();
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
        FlushBackup();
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

    internal static bool Write(ConfigFile config, bool deferBackup)
    {
        string content = config.EncodeToText();
        string data = Header + content.Sha256Text() + "\n" + content;
        FlushBackup();
        string path = Main;
        if (!Replace(path, data)) return false;
        // The primary is the commit point. A backup failure must not undo a purchase in memory.
        if (deferBackup) _mirror = Task.Run(() => WriteAtomic(path + ".bak", data));
        else Replace(path + ".bak", data);
        return true;
    }

    private static void WriteAtomic(string path, string data)
    {
        File.WriteAllText(path + ".tmp", data, new UTF8Encoding(false));
        File.Move(path + ".tmp", path, overwrite: true);
    }

    private static bool Replace(string path, string data)
    {
        try
        {
            WriteAtomic(path, data);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Save failed: {error.Message}");
            return false;
        }
    }
}
