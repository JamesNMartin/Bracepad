using Caret.Core;
namespace Caret;
public static class AppPaths
{
    public static string Exe { get; } = AppContext.BaseDirectory; public static string Data { get; } = System.IO.Path.Combine(AppContext.BaseDirectory, "Data");
    public static string Config { get; private set; } = "";
    public static bool Portable { get; private set; }
    static string Roaming(string name) => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), name);
    /// <summary>The usual settings folder, and the one that version 1.0.0 used under its former name.</summary>
    public static string Usual => Roaming("Bracepad"); public static string Former => Roaming("Caret");
    /// <summary>Why the settings of version 1.0.0 could not be taken over, or null.</summary>
    public static string? ImportError { get; private set; }
    /// <summary>-settingsDir wins, then a doLocalConf.xml next to the program, then the cloud folder, then %APPDATA%\Bracepad.</summary>
    public static void Init(string? overrideDir)
    {
        var roaming = Usual;
        Portable = File.Exists(System.IO.Path.Combine(Exe, "doLocalConf.xml"));
        Config = overrideDir ?? (Portable ? System.IO.Path.Combine(Exe, "Settings") : roaming);
        if (overrideDir == null && !Portable)
            try { FormerSettings.Import(Former, roaming); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ImportError = $"The settings of Caret could not be taken over ({e.Message}). They are still in {Former}."; }
        var cloud = System.IO.Path.Combine(roaming, "cloud", "choice");
        if (overrideDir == null && !Portable && File.Exists(cloud) && File.ReadAllText(cloud).Trim() is { Length: > 0 } c && Directory.Exists(c)) Config = c;
        Directory.CreateDirectory(Config);
    }
    public static void SetCloud(string? dir)
    {
        var f = System.IO.Path.Combine(Usual, "cloud", "choice"); Directory.CreateDirectory(System.IO.Path.GetDirectoryName(f)!);
        if (string.IsNullOrWhiteSpace(dir)) File.Delete(f); else File.WriteAllText(f, dir);
    }
    static string C(string n) => System.IO.Path.Combine(Config, n);
    public static string Settings => C("config.json"); public static string Shortcuts => C("shortcuts.xml"); public static string Session => C("session.xml"); public static string Backup => C("backup"); public static string Themes => C("themes"); public static string Udls => C("userDefineLangs"); public static string LegacyUdl => C("userDefineLang.xml");
    public static string ContextMenu => C("contextMenu.xml"); public static string Plugins => C("plugins"); public static string FunctionLists => C("functionList"); public static string Apis => C("autoCompletion"); public static string Languages => C("localization");
}
