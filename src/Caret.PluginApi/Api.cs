namespace Caret.PluginApi;

/// <summary>A Bracepad plugin. Put MyPlugin.dll in %APPDATA%\Bracepad\plugins\MyPlugin and give it one public class with this interface.</summary>
public interface ICaretPlugin
{
    string Name { get; }
    /// <summary>Called once at start-up, before <see cref="Commands"/> is read.</summary>
    void Initialize(ICaretHost host);
    /// <summary>Items of the plugin's submenu.</summary>
    IReadOnlyList<PluginCommand> Commands { get; }
    /// <summary>The window is shown and the session is restored.</summary>
    void Ready() { }
    void DocumentActivated(string path) { }
    void FileOpened(string path) { }
    void FileSaved(string path) { }
    void FileClosed(string path) { }
    void Shutdown() { }
}
/// <param name="Name">Menu text; ignored for a separator.</param>
/// <param name="Run">What to do, on the UI thread; null makes a separator.</param>
/// <param name="Shortcut">Default keys such as "Ctrl+Alt+Shift+B"; the user can change them in the Shortcut Mapper.</param>
public sealed record PluginCommand(string Name, Action? Run, string Shortcut = "") { public static PluginCommand Separator => new("", null); }
/// <summary>A run of text with one look. Colours are 0xRRGGBB.</summary>
public sealed record StyledRun(string Text, uint Fore, uint Back, bool Bold, bool Italic, bool Underline, string Font, double Size);

/// <summary>What Bracepad offers to plugins. Call it on the UI thread; use <see cref="Post"/> from other threads.</summary>
public interface ICaretHost
{
    /// <summary>Full path of the current document, or its tab name while it is untitled.</summary>
    string CurrentFile { get; }
    IReadOnlyList<string> OpenFiles { get; }
    string Text { get; set; }
    string Selection { get; set; }
    bool HasSelection { get; }
    /// <summary>The selection as stored (UTF-8). Setting it replaces the selection and may write any bytes.</summary>
    byte[] SelectionBytes { get; set; }
    bool ReadOnly { get; }
    string LineEnding { get; }
    int TabWidth { get; }
    /// <summary>The document, or the selection, as it is coloured on screen.</summary>
    IReadOnlyList<StyledRun> StyledText(bool selectionOnly);
    /// <summary>Sends a Scintilla message to the active editor.</summary>
    long SendMessage(int message, long wParam = 0, long lParam = 0);
    void NewDocument(string text = "");
    void Open(string path);
    void RunMenuCommand(int id);
    void AddToolbarButton(string glyph, string tooltip, Action run);
    void SetClipboard(string text, string? html = null, string? rtf = null);
    void Status(string text, bool error = false);
    Task MessageAsync(string title, string text);
    Task<string?> PromptAsync(string title, string label, string value = "");
    Task<string?> PickSaveFileAsync(string suggestedName);
    void Post(Action a);
    /// <summary>Folder for this plugin's own settings. It exists.</summary>
    string DataFolder { get; }
    /// <summary>Main window handle, as the owner of the plugin's own windows.</summary>
    nint Window { get; }
    bool IsDark { get; }
}
