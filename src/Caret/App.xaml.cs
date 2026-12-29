using Caret.Core;
using Microsoft.UI.Xaml;
namespace Caret;

public partial class App : Application
{
    public static AppSettings Settings = new(); public static CommandLine Args = new(); public static bool FirstInstance; public static MainWindow Main { get; private set; } = null!;
    public static ThemeService Themes { get; } = new(); public static LanguageCatalog Languages { get; private set; } = null!; public static ShortcutMap Keys { get; private set; } = null!; public static Localization Loc { get; private set; } = Localization.English;
    public static List<UdlDefinition> Udls { get; } = []; public static FunctionListCatalog Functions { get; private set; } = null!;
    public App()
    {
        InitializeComponent(); UnhandledException += (_, e) => { e.Handled = true; Report(e.Exception); };
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log("Fatal: " + e.ExceptionObject); TaskScheduler.UnobservedTaskException += (_, e) => { Log("Unobserved: " + e.Exception); e.SetObserved(); };
    }
    protected override void OnLaunched(LaunchActivatedEventArgs _)
    {
        if (Program.SetupTask is { } task) { new SetupWindow(task == "--uninstall").Activate(); return; }
        try
        {
            Languages = new(AppPaths.Data); LoadUdls(); LoadFunctions(); LoadLocalization(); LoadKeys(); Main = new MainWindow(); Main.Start();
        }
        catch (Exception e) { Log("Start-up failed: " + e); throw; }
    }
    public static string? KeysError; public static void LoadKeys()
    {
        Keys = new(File.ReadAllText(System.IO.Path.Combine(AppPaths.Data, "shortcuts.default.json")));
        if (File.Exists(AppPaths.Shortcuts)) try { Keys.Load(AppPaths.Shortcuts); } catch (Exception e) when (e is System.Xml.XmlException or FormatException or IOException) { KeysError = $"shortcuts.xml could not be read, so the default shortcuts are in use. {e.Message}"; Log(KeysError); }
    }
    public static bool SaveKeys()
    {
        if (KeysError != null && File.Exists(AppPaths.Shortcuts)) { File.Copy(AppPaths.Shortcuts, AppPaths.Shortcuts + ".corrupt", true); KeysError = null; }   // never overwrite an unreadable file without keeping it
        try { Keys.Save(AppPaths.Shortcuts); return true; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Report(e); return false; }
    }
    public static void LoadFunctions() => Functions = new(AppPaths.FunctionLists, System.IO.Path.Combine(AppPaths.Data, "functionList"));
    public static void LoadLocalization()
    {
        Loc = Localization.English; var want = Args.UiLanguage ?? Settings.UiLanguage; if (string.IsNullOrEmpty(want) || want == "english") return;
        foreach (var d in new[] { AppPaths.Languages, System.IO.Path.Combine(AppPaths.Data, "localization") }) { var f = System.IO.Path.Combine(d, want + ".xml"); if (File.Exists(f)) try { Loc = Localization.Load(f); Loc.Pair(System.IO.Path.Combine(AppPaths.Data, "localization", "english.xml"), f); return; } catch (System.Xml.XmlException e) { Log(e.Message); } }
    }
    public static void LoadUdls()
    {
        Udls.Clear(); IEnumerable<string> F(string d) => Directory.Exists(d) ? Directory.GetFiles(d, "*.xml") : [];
        foreach (var f in new[] { AppPaths.LegacyUdl }.Where(File.Exists).Concat(F(AppPaths.Udls)).Concat(F(System.IO.Path.Combine(AppPaths.Data, "userDefineLangs"))))
            try { foreach (var u in UdlDefinition.Load(f)) if (!Udls.Any(x => x.Name == u.Name && x.DarkModeTheme == u.DarkModeTheme)) Udls.Add(u); } catch (Exception e) when (e is System.Xml.XmlException or IOException) { Log($"{f}: {e.Message}"); }
    }
    /// <summary>Definitions can exist once per mode under the same name; the one matching the current theme wins.</summary>
    public static UdlDefinition? Udl(string name) => Udls.Where(u => u.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).OrderByDescending(u => u.DarkModeTheme == Themes.Current.IsDark).FirstOrDefault();
    public static uint AccentRgb { get { var c = new Windows.UI.ViewManagement.UISettings().GetColorValue(CaretWindow.IsDark ? Windows.UI.ViewManagement.UIColorType.AccentDark1 : Windows.UI.ViewManagement.UIColorType.Accent); return (uint)(c.R << 16 | c.G << 8 | c.B); } }

    public static void Log(string m) { if (AppPaths.Config == "") return; try { File.AppendAllText(System.IO.Path.Combine(AppPaths.Config, "bracepad.log"), $"{DateTime.Now:s} {m}{Environment.NewLine}"); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    public static void Report(Exception e) { if (e is not InvalidOperationException { InnerException: null } x || !x.Message.StartsWith("This document is too large")) Log(e.ToString()); if (Main is { IsClosed: false }) Main.DispatcherQueue.TryEnqueue(() => Main.Flash(e.Message, true)); }
    /// <summary>Runs a UI command and surfaces any failure instead of losing it in an async void.</summary>
    public static async Task Run(Func<Task> f) { try { await f(); } catch (OperationCanceledException) { } catch (Exception e) { Report(e); } }
    public static void SaveSettings() { try { Settings.Save(AppPaths.Settings); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Report(e); } }
}
