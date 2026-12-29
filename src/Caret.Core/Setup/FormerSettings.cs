using System.Xml.Linq;
namespace Caret.Core;

/// <summary>Version 1.0.0 was named Caret and kept its settings in a folder of that name.</summary>
public static class FormerSettings
{
    // Named one by one, because an unrelated editor is also called Caret and may keep its own files in the same folder.
    static readonly string[] Files = ["config.json", "shortcuts.xml", "session.xml", "contextMenu.xml", "userDefineLang.xml"], Folders = ["backup", "themes", "userDefineLangs", "plugins", "pluginData", "functionList", "autoCompletion", "localization", "cloud"];

    static bool Ours(string folder)
    {
        var config = Path.Combine(folder, "config.json"); return File.Exists(config) && File.ReadAllText(config).Contains($"\"{nameof(AppSettings.SnapshotBackup)}\"", StringComparison.Ordinal);
    }

    /// <summary>Copies the settings, once: only when the new folder doesn't exist yet. The old ones stay where they are.</summary>
    public static bool Import(string from, string to)
    {
        if (Directory.Exists(to) || !Ours(from)) return false;
        // Under another name first, so that a copy that breaks off is never taken for complete.
        var part = to + ".importing"; if (Directory.Exists(part)) Directory.Delete(part, true); Directory.CreateDirectory(part);
        foreach (var name in Files) if (File.Exists(Path.Combine(from, name))) File.Copy(Path.Combine(from, name), Path.Combine(part, name));
        foreach (var name in Folders)
            if (Directory.Exists(Path.Combine(from, name)))
                foreach (var file in Directory.EnumerateFiles(Path.Combine(from, name), "*", SearchOption.AllDirectories)) { var copy = Path.Combine(part, Path.GetRelativePath(from, file)); Directory.CreateDirectory(Path.GetDirectoryName(copy)!); File.Copy(file, copy); }
        PointToNewBackups(Path.Combine(part, "session.xml"), Path.Combine(from, "backup"), Path.Combine(to, "backup")); Directory.Move(part, to); return true;
    }

    /// <summary>The session has the full paths of the backups of unsaved documents.</summary>
    static void PointToNewBackups(string session, string from, string to)
    {
        if (!File.Exists(session)) return; XDocument x; try { x = XDocument.Load(session, LoadOptions.PreserveWhitespace); } catch (System.Xml.XmlException) { return; }   // reported when the session is read
        foreach (var a in x.Descendants().Attributes("backupFilePath")) if (a.Value.StartsWith(from + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) a.Value = to + a.Value[from.Length..];
        x.Save(session, SaveOptions.DisableFormatting);
    }

    /// <summary>Deletes what Import copies, and the folder when nothing else is in it.</summary>
    public static void Delete(string folder)
    {
        if (!Ours(folder)) return;
        foreach (var name in Folders) if (Directory.Exists(Path.Combine(folder, name))) Directory.Delete(Path.Combine(folder, name), true);
        foreach (var name in Files.Append("caret.log").Reverse()) File.Delete(Path.Combine(folder, name));   // config.json last, which marks the folder as ours
        if (!Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
    }
}
