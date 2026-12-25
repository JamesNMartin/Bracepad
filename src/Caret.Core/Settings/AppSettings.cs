using System.Text.Json;
using System.Text.Json.Serialization;
namespace Caret.Core;

public enum ThemeMode { System, Light, Dark }
public enum Backdrop { Mica, MicaAlt, Acrylic, None }
public enum CaretStyleOption { Invisible, Line, Block }
public enum UrlMode { Off, NoUnderline, Underline, NoUnderlineBox, UnderlineBox }

/// <summary>Everything the Preferences window edits. Stored as config.json.</summary>
public sealed class AppSettings
{
    // General
    public string UiLanguage { get; set; } = ""; public bool ShowToolbar { get; set; } = true; public bool LargeToolbar { get; set; } public bool ShowStatusBar { get; set; } = true; public bool HideMenuBar { get; set; } public bool CompactLanguageMenu { get; set; } = true;
    // Appearance
    [JsonConverter(typeof(JsonStringEnumConverter<ThemeMode>))] public ThemeMode Theme { get; set; } = ThemeMode.System;
    [JsonConverter(typeof(JsonStringEnumConverter<Backdrop>))] public Backdrop Backdrop { get; set; } = Backdrop.Mica;
    public string LightEditorTheme { get; set; } = "Default"; public string DarkEditorTheme { get; set; } = "DarkModeDefault"; public double EditorOpacity { get; set; } = 0; public bool OverrideFg { get; set; } public bool OverrideBg { get; set; } public bool OverrideFont { get; set; } public bool OverrideSize { get; set; } public bool OverrideBold { get; set; } public bool OverrideItalic { get; set; } public bool OverrideUnderline { get; set; } public bool KeepBackdropWhenInactive { get; set; }
    // Tab bar
    public bool HideTabBar { get; set; } public bool TabsMultiLine { get; set; } public bool TabsVertical { get; set; } public bool CompactTabs { get; set; } public bool LockTabs { get; set; } public bool DoubleClickClosesTab { get; set; } public bool ShowTabCloseButton { get; set; } = true; public bool ShowTabPinButton { get; set; } public bool ExitOnLastTabClose { get; set; } public int TabMaxLabelLength { get; set; }
    // Editing
    public int CaretWidth { get; set; } = 1; public int CaretBlinkRate { get; set; } = 600; public bool HighlightCurrentLine { get; set; } = true; public int CurrentLineFrame { get; set; } public bool SmoothFont { get; set; } = true; public bool VirtualSpace { get; set; } public bool ScrollBeyondLastLine { get; set; } = true; public bool KeepSelectionOnRightClick { get; set; } = true;
    public bool DisableTextDragDrop { get; set; } public bool CopyLineWithoutSelection { get; set; } = true; public bool MultiEditing { get; set; } = true; public bool ColumnToMultiEdit { get; set; } = true; public int LineWrapMode { get; set; } = 1; public bool CustomSelectedTextColor { get; set; }
    public int EolDisplay { get; set; } public int NpcDisplay { get; set; } public bool WordWrap { get; set; } public bool ShowSpaces { get; set; } public bool ShowEol { get; set; } public bool ShowNpc { get; set; } public bool ShowControlChars { get; set; } = true; public bool ShowIndentGuides { get; set; } = true; public bool ShowWrapSymbol { get; set; } public int Zoom { get; set; } public int Zoom2 { get; set; } public bool ZoomSync { get; set; }
    // Margins
    public int FoldStyle { get; set; } = 2; public bool LineNumbers { get; set; } = true; public bool DynamicLineNumberWidth { get; set; } = true; public bool BookmarkMargin { get; set; } = true; public bool ChangeHistoryMargin { get; set; } = true; public bool ChangeHistoryInText { get; set; } public string EdgeColumns { get; set; } = ""; public bool EdgeAsBackground { get; set; } public int PaddingLeft { get; set; } public int PaddingRight { get; set; } public int DistractionFreePadding { get; set; } = 4;
    // New document
    public int NewEol { get; set; } public string NewEncoding { get; set; } = "Utf8"; public int NewCodePage { get; set; } public bool OpenAnsiAsUtf8 { get; set; } = true; public string NewLanguage { get; set; } = "normal"; public bool OpenNewOnStartup { get; set; } public bool FirstLineAsTabName { get; set; }
    // Directories
    public int DefaultDirectoryMode { get; set; } public string DefaultDirectory { get; set; } = ""; public string LastDirectory { get; set; } = ""; public bool DropFolderAsWorkspace { get; set; } = true;
    // Recent files
    public List<string> RecentFiles { get; set; } = []; public int MaxRecentFiles { get; set; } = 10; public bool RecentInSubmenu { get; set; } public int RecentDisplay { get; set; } public bool CheckRecentAtLaunch { get; set; }
    // Indentation
    public int TabWidth { get; set; } = 4; public bool TabsToSpaces { get; set; } public bool BackspaceUnindents { get; set; } public int AutoIndent { get; set; } = 1; public Dictionary<string, int> LanguageTabs { get; set; } = [];
    // Languages
    public List<string> DisabledLanguages { get; set; } = []; public Dictionary<string, string> UserExtensions { get; set; } = []; public bool SqlBackslashEscape { get; set; } = true;
    // Highlighting
    public bool SmartHighlight { get; set; } = true; public bool SmartHighlightOtherView { get; set; } public bool SmartHighlightCase { get; set; } public bool SmartHighlightWholeWord { get; set; } = true; public bool SmartHighlightUseFind { get; set; } public bool StyleTokenCase { get; set; } public bool StyleTokenWholeWord { get; set; } = true; public bool TagMatch { get; set; } = true; public bool TagAttributes { get; set; } = true; public bool TagInNonHtml { get; set; }
    // Printing
    public bool PrintLineNumbers { get; set; } = true; public int PrintColors { get; set; } = 3; public double MarginLeft { get; set; } = 10; public double MarginTop { get; set; } = 10; public double MarginRight { get; set; } = 10; public double MarginBottom { get; set; } = 10; public string HeaderLeft { get; set; } = ""; public string HeaderMiddle { get; set; } = ""; public string HeaderRight { get; set; } = ""; public string FooterLeft { get; set; } = "$(FILE_NAME)"; public string FooterMiddle { get; set; } = ""; public string FooterRight { get; set; } = "$(CURRENT_PRINTING_PAGE)"; public string PrintFont { get; set; } = "Consolas"; public double PrintFontSize { get; set; } = 9;
    // Searching
    public bool FindFillFromSelection { get; set; } = true; public int FindFillMax { get; set; } = 1024; public bool FindMonospace { get; set; } public bool FindAlwaysVisible { get; set; } public bool ConfirmReplaceAllOpen { get; set; } = true; public bool ReplaceStays { get; set; } public bool OneEntryPerLine { get; set; } = true; public int InSelectionThreshold { get; set; } = 1024; public int FindTransparency { get; set; } public bool FindDirFollowsDoc { get; set; } public bool SearchResultsWrap { get; set; } public bool SearchResultsPurge { get; set; }
    public List<string> FindHistory { get; set; } = []; public List<string> ReplaceHistory { get; set; } = []; public List<string> FilterHistory { get; set; } = []; public List<string> DirHistory { get; set; } = []; public bool FindMatchCase { get; set; } public bool FindWholeWord { get; set; } public bool FindWrap { get; set; } = true; public bool FindBackward { get; set; } public int FindMode { get; set; } public bool FindDotNewline { get; set; } public bool FindRecurse { get; set; } = true; public bool FindHidden { get; set; } public bool MarkBookmark { get; set; } public bool MarkPurge { get; set; }
    // Backup & session
    public bool RememberSession { get; set; } = true; public bool SnapshotBackup { get; set; } = true; public int SnapshotSeconds { get; set; } = 7; public int BackupOnSave { get; set; } public string BackupDirectory { get; set; } = ""; public bool RememberInaccessible { get; set; } = true;
    // Auto completion
    public bool AutoComplete { get; set; } = true; public int AutoCompleteMode { get; set; } = 2; public int AutoCompleteFrom { get; set; } = 1; public bool AutoCompleteIgnoreNumbers { get; set; } = true; public bool AutoCompleteBrief { get; set; } public bool AutoCompleteTab { get; set; } = true; public bool AutoCompleteEnter { get; set; } = true; public bool ParameterHints { get; set; } = true;
    public bool AutoParen { get; set; } public bool AutoBracket { get; set; } public bool AutoBrace { get; set; } public bool AutoQuote { get; set; } public bool AutoDoubleQuote { get; set; } public bool AutoCloseTag { get; set; } public List<string> CustomPairs { get; set; } = ["", "", ""];
    // Smaller options from Notepad++'s Preferences
    public bool FoldToggle { get; set; } public bool NoInputC0 { get; set; } = true; public bool EolCustomColor { get; set; } public bool NpcCustomColor { get; set; } public bool PrintFormFeedBreak { get; set; } public bool PrintHeadBold { get; set; } public bool PrintHeadItalic { get; set; } public bool FindFillCaretWord { get; set; } = true; public bool SearchDiskOnly { get; set; } public bool WorkspaceSymlinks { get; set; } public bool TabButtonsOnInactive { get; set; } public bool TabOnlyPinnedButton { get; set; } public bool PanelsInOtherInstances { get; set; } public int RecentMaxLength { get; set; } = 60;
    // Multi instance & dates
    public int MultiInstance { get; set; } public string DateFormat { get; set; } = "yyyy-MM-dd HH:mm:ss"; public bool ReverseDateOrder { get; set; }
    // Delimiter
    public string DelimiterOpen { get; set; } = "("; public string DelimiterClose { get; set; } = ")"; public bool DelimiterMultiLine { get; set; } public bool UseDefaultWordChars { get; set; } = true; public string ExtraWordChars { get; set; } = "";
    // Performance
    public bool LargeFileRestriction { get; set; } = true; public int LargeFileMb { get; set; } = 200; public bool LargeFileNoWrap { get; set; } = true; public bool LargeFileAllowAutoC { get; set; } public bool LargeFileAllowSmart { get; set; } public bool LargeFileAllowBrace { get; set; } public bool LargeFileAllowUrl { get; set; }
    // Links & cloud
    public string CloudFolder { get; set; } = ""; public UrlMode Urls { get; set; } = UrlMode.Underline; public string UriSchemes { get; set; } = "svn:// cvs:// git:// imap:// irc:// ircs:// ldap:// ldaps:// news: telnet:// gopher:// ssh:// sftp:// smb:// skype: snmp:// spotify: steam:// sms: slack:// chrome:// bitcoin:";
    // Search engine
    public int SearchEngine { get; set; } = 1; public string CustomSearchEngine { get; set; } = "";
    // Misc
    public bool AutoDetectChanges { get; set; } = true; public bool SilentReload { get; set; } public bool ScrollToEndAfterReload { get; set; } public bool CheckChangesAllFiles { get; set; } = true; public bool MinimizeToTray { get; set; } public bool CloseToTray { get; set; } public bool DetectEncoding { get; set; } = true; public bool TrimOnSave { get; set; } public bool ShowOnlyFileNameInTitle { get; set; } public bool ConfirmSaveAll { get; set; } = true; public bool MuteSounds { get; set; } public bool DocSwitcher { get; set; } = true; public bool DocSwitcherMru { get; set; } = true; public string SessionExtension { get; set; } = ""; public string WorkspaceExtension { get; set; } = ""; public bool DocPeek { get; set; } public bool DocPeekOnMap { get; set; } public string UpdateFeed { get; set; } = ""; public string UpdateProxy { get; set; } = ""; public bool AutoUpdateCheck { get; set; } public int OpenSaveFilterIndex { get; set; }
    // Window & panels
    public double WindowX { get; set; } = double.NaN; public double WindowY { get; set; } = double.NaN; public double WindowWidth { get; set; } = 1200; public double WindowHeight { get; set; } = 780; public bool Maximized { get; set; } public double SplitRatio { get; set; } = 0.5; public bool SplitHorizontal { get; set; } public Dictionary<string, string> PanelSide { get; set; } = []; public List<string> OpenPanels { get; set; } = []; public double LeftDockWidth { get; set; } = 260; public double RightDockWidth { get; set; } = 260; public double BottomDockHeight { get; set; } = 220; public List<string> WorkspaceFolders { get; set; } = []; public Dictionary<string, string> ProjectFiles { get; set; } = []; public bool FunctionListSort { get; set; }
    public List<string> ToolbarHidden { get; set; } = []; public List<string> RunHistory { get; set; } = []; public List<string> DisabledPlugins { get; set; } = [];

    static readonly JsonSerializerOptions Opt = new() { WriteIndented = true, NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };
    [JsonIgnore] public string? LoadError { get; private set; }
    public static AppSettings Load(string path)
    {
        if (!File.Exists(path)) return new();
        try { return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Opt) ?? new(); }
        catch (JsonException e)
        {
            // Keep the unreadable file so nothing the user configured is lost.
            var bad = path + ".corrupt"; File.Copy(path, bad, true);
            return new() { LoadError = $"The settings file could not be read ({e.Message}). Defaults are in use; the old file was kept as {bad}." };
        }
    }
    public void Save(string path) => AtomicFile.WriteText(path, JsonSerializer.Serialize(this, Opt));
    public AppSettings Clone() => JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(this, Opt), Opt)!;
}
