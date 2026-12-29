using System.Globalization;
using System.Xml.Linq;
namespace Caret.Core;

/// <summary>Reads Notepad++'s config.xml into Bracepad's settings. Only values that are present and valid are taken over; the source file is never written.</summary>
public static class NppImport
{
    /// <summary>Notepad++'s LangType order, used by NewDocDefaultSettings/lang.</summary>
    static readonly string[] Langs = "normal php c cpp cs objc java rc html xml makefile pascal batch ini nfo udf asp sql vb javascript css perl python lua tex fortran bash actionscript nsis tcl lisp scheme asm diff props postscript ruby smalltalk vhdl kix autoit caml ada verilog matlab haskell inno searchResult cmake yaml cobol gui4cli d powershell r jsp coffeescript json javascript.js fortran77 baanc srec ihex tehex swift asn1 avs blitzbasic purebasic freebasic csound erlang escript forth latex mmixal nim nncrontab oscript rebol registry rust spice txt2tags visualprolog typescript json5 mssql gdscript hollywood go raku toml sas errorlist escseq".Split(' ');

    /// <summary>The language that Notepad++ gives this number in its files.</summary>
    public static string? LanguageAt(int number) => number >= 0 && number < Langs.Length ? Langs[number] : null;

    /// <summary>Applies the file to <paramref name="s"/> and returns how many values were read.</summary>
    public static int Apply(XDocument config, AppSettings s)
    {
        int n = 0; var gui = config.Descendants("GUIConfig").Where(e => e.Attribute("name") != null).GroupBy(e => (string)e.Attribute("name")!).ToDictionary(g => g.Key, g => g.First()); XElement? e = null;
        bool At(string name) { gui.TryGetValue(name, out e); return e != null; }
        void Str(string a, Action<string> set) { if ((string?)e?.Attribute(a) is { } v) { set(v); n++; } }
        void Bool(string a, Action<bool> set) { if ((string?)e?.Attribute(a) is "yes" or "show") { set(true); n++; } else if ((string?)e?.Attribute(a) is "no" or "hide") { set(false); n++; } }
        void Int(string a, int min, int max, Action<int> set) { if (int.TryParse((string?)e?.Attribute(a), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) && v >= min && v <= max) { set(v); n++; } }
        void Text(string name, Action<string> set) { if (At(name) && e!.Value.Trim() is { Length: > 0 } v) { set(v); n++; } }
        void Flag(string name, Action<bool> set) => Text(name, v => { if (v is "yes" or "show") set(true); else if (v is "no" or "hide") set(false); });

        if (At("ToolBar")) { Bool("visible", v => s.ShowToolbar = v); Text("ToolBar", v => s.LargeToolbar = v.StartsWith("large")); }
        Flag("StatusBar", v => s.ShowStatusBar = v); Flag("MenuBar", v => s.HideMenuBar = !v);
        if (At("TabBar"))
        {
            Bool("dragAndDrop", v => s.LockTabs = !v); Bool("reduce", v => s.CompactTabs = false); Bool("closeButton", v => s.ShowTabCloseButton = v); Bool("pinButton", v => s.ShowTabPinButton = v); Bool("showOnlyPinnedButton", v => s.TabOnlyPinnedButton = v); Bool("buttonsOninactiveTabs", v => s.TabButtonsOnInactive = v);
            Bool("doubleClick2Close", v => s.DoubleClickClosesTab = v); Bool("vertical", v => s.TabsVertical = v); Bool("multiLine", v => s.TabsMultiLine = v); Bool("hide", v => s.HideTabBar = v); Bool("quitOnEmpty", v => s.ExitOnLastTabClose = v); Int("tabCompactLabelLen", 0, 200, v => s.TabMaxLabelLength = v);
        }
        Text("Auto-detection", v => { s.AutoDetectChanges = v != "no"; s.CheckChangesAllFiles = v.EndsWith("Old"); s.SilentReload = v.StartsWith("auto"); s.ScrollToEndAfterReload = v.Contains("pdate2End"); });
        Text("TrayIcon", v => { s.MinimizeToTray = v is "yes" or "1" or "3"; s.CloseToTray = v is "2" or "3"; });
        Flag("RememberLastSession", v => s.RememberSession = v); Flag("KeepSessionAbsentFileEntries", v => s.RememberInaccessible = v); Flag("DetectEncoding", v => s.DetectEncoding = v); Flag("SaveAllConfirm", v => s.ConfirmSaveAll = v);
        Text("MaintainIndent", v => s.AutoIndent = v switch { "no" or "0" => 0, "2" => 2, _ => 1 });
        if (At("MarkAll")) { Bool("matchCase", v => s.StyleTokenCase = v); Bool("wholeWordOnly", v => s.StyleTokenWholeWord = v); }
        if (At("SmartHighLight")) { Bool("matchCase", v => s.SmartHighlightCase = v); Bool("wholeWordOnly", v => s.SmartHighlightWholeWord = v); Bool("useFindSettings", v => s.SmartHighlightUseFind = v); Bool("onAnotherView", v => s.SmartHighlightOtherView = v); Flag("SmartHighLight", v => s.SmartHighlight = v); }
        if (At("TagsMatchHighLight")) { Bool("TagAttrHighLight", v => s.TagAttributes = v); Bool("HighLightNonHtmlZone", v => s.TagInNonHtml = v); Flag("TagsMatchHighLight", v => s.TagMatch = v); }
        Flag("TaskList", v => s.DocSwitcher = v); Flag("MRU", v => s.DocSwitcherMru = v); Text("URL", v => { if (int.TryParse(v, out int i) && Enum.IsDefined((UrlMode)i)) s.Urls = (UrlMode)i; }); Text("uriCustomizedSchemes", v => s.UriSchemes = v); Flag("CheckHistoryFiles", v => s.CheckRecentAtLaunch = v);
        if (At("TabSetting")) { Bool("replaceBySpace", v => s.TabsToSpaces = v); Int("size", 1, 64, v => s.TabWidth = v); Bool("backspaceUnindent", v => s.BackspaceUnindents = v); }
        if (At("Caret")) { Int("width", 0, 5, v => s.CaretWidth = v); Int("blinkRate", 0, 2500, v => s.CaretBlinkRate = v); }
        if (At("FinderConfig")) { Bool("wrappedLines", v => s.SearchResultsWrap = v); Bool("purgeBeforeEverySearch", v => s.SearchResultsPurge = v); Bool("showOnlyOneEntryPerFoundLine", v => s.OneEntryPerLine = v); Bool("FiF_ignoreunsavedChanges", v => s.SearchDiskOnly = v); }
        if (At("NewDocDefaultSettings"))
        {
            Int("format", 0, 2, v => s.NewEol = v); Int("encoding", 0, 7, v => { s.NewEncoding = v switch { 0 => "Ansi", 1 => "Utf8Bom", 2 => "Utf16BE", 3 => "Utf16LE", _ => "Utf8" }; s.NewCodePage = 0; }); Int("codepage", 1, 65535, v => { if (s.NewEncoding == "Ansi") (s.NewEncoding, s.NewCodePage) = ("CodePage", v); });
            Int("lang", 0, Langs.Length - 1, v => { if (Langs[v] is not ("udf" or "searchResult")) s.NewLanguage = Langs[v]; }); Bool("openAnsiAsUTF8", v => s.OpenAnsiAsUtf8 = v); Bool("addNewDocumentOnStartup", v => s.OpenNewOnStartup = v); Bool("useContentAsTabName", v => s.FirstLineAsTabName = v);
        }
        if (At("Print"))
        {
            Bool("lineNumber", v => s.PrintLineNumbers = v); Bool("formFeedPageBreak", v => s.PrintFormFeedBreak = v); Int("printOption", 0, 3, v => s.PrintColors = v); Str("headerLeft", v => s.HeaderLeft = v); Str("headerMiddle", v => s.HeaderMiddle = v); Str("headerRight", v => s.HeaderRight = v); Str("footerLeft", v => s.FooterLeft = v); Str("footerMiddle", v => s.FooterMiddle = v); Str("footerRight", v => s.FooterRight = v);
            Str("headerFontName", v => { if (v != "") s.PrintFont = v; }); Int("headerFontSize", 5, 48, v => s.PrintFontSize = v); Int("headerFontStyle", 1, 7, v => { s.PrintHeadBold = (v & 1) != 0; s.PrintHeadItalic = (v & 2) != 0; });
            Int("margeLeft", 1, 100, v => s.MarginLeft = v); Int("margeTop", 1, 100, v => s.MarginTop = v); Int("margeRight", 1, 100, v => s.MarginRight = v); Int("margeBottom", 1, 100, v => s.MarginBottom = v);
        }
        if (At("Backup")) { Int("action", 0, 2, v => s.BackupOnSave = v); Str("dir", v => { if ((string?)e!.Attribute("useCustumDir") == "yes") s.BackupDirectory = v; }); Bool("isSnapshotMode", v => s.SnapshotBackup = v); Int("snapshotBackupTiming", 1000, 300000, v => s.SnapshotSeconds = v / 1000); }
        if (At("globalOverride")) { Bool("fg", v => s.OverrideFg = v); Bool("bg", v => s.OverrideBg = v); Bool("font", v => s.OverrideFont = v); Bool("fontSize", v => s.OverrideSize = v); Bool("bold", v => s.OverrideBold = v); Bool("italic", v => s.OverrideItalic = v); Bool("underline", v => s.OverrideUnderline = v); }
        if (At("auto-completion")) { Int("autoCAction", 0, 3, v => { s.AutoComplete = v > 0; if (v > 0) s.AutoCompleteMode = v - 1; }); Int("triggerFromNbChar", 1, 9, v => s.AutoCompleteFrom = v); Bool("autoCIgnoreNumbers", v => s.AutoCompleteIgnoreNumbers = v); Bool("insertSelectedItemUseENTER", v => s.AutoCompleteEnter = v); Bool("insertSelectedItemUseTAB", v => s.AutoCompleteTab = v); Bool("autoCBrief", v => s.AutoCompleteBrief = v); Bool("funcParams", v => s.ParameterHints = v); }
        if (At("auto-insert"))
        {
            Bool("parentheses", v => s.AutoParen = v); Bool("brackets", v => s.AutoBracket = v); Bool("curlyBrackets", v => s.AutoBrace = v); Bool("quotes", v => s.AutoQuote = v); Bool("doubleQuotes", v => s.AutoDoubleQuote = v); Bool("htmlXmlTag", v => s.AutoCloseTag = v); int k = 0;
            foreach (var p in e!.Elements("UserDefinePair")) if (k < 3 && (int?)Num(p, "open") is > 0 and < 128 and { } o && (int?)Num(p, "close") is > 0 and < 128 and { } c) { s.CustomPairs[k++] = $"{(char)o}{(char)c}"; n++; }
        }
        Text("sessionExt", v => s.SessionExtension = v); Text("workspaceExt", v => s.WorkspaceExtension = v);
        if (At("openSaveDir")) { Int("value", 0, 2, v => s.DefaultDirectoryMode = v); Str("defaultDirPath", v => s.DefaultDirectory = v); Str("lastUsedDirPath", v => s.LastDirectory = v); }
        if (At("titleBar")) Bool("short", v => s.ShowOnlyFileNameInTitle = v); if (At("insertDateTime")) { Str("customizedFormat", v => { if (v != "") s.DateFormat = v; }); Bool("reverseDefaultOrder", v => s.ReverseDateOrder = v); } if (At("wordCharList")) { Bool("useDefault", v => s.UseDefaultWordChars = v); Str("charsAdded", v => s.ExtraWordChars = v); }
        if (At("delimiterSelection")) { Int("leftmostDelimiter", 1, 255, v => s.DelimiterOpen = ((char)v).ToString()); Int("rightmostDelimiter", 1, 255, v => s.DelimiterClose = ((char)v).ToString()); Bool("delimiterSelectionOnEntireDocument", v => s.DelimiterMultiLine = v); }
        if (At("largeFileRestriction")) { Int("fileSizeMB", 1, 2046, v => s.LargeFileMb = v); Bool("isEnabled", v => s.LargeFileRestriction = v); Bool("allowAutoCompletion", v => s.LargeFileAllowAutoC = v); Bool("allowBraceMatch", v => s.LargeFileAllowBrace = v); Bool("allowSmartHilite", v => s.LargeFileAllowSmart = v); Bool("allowClickableLink", v => s.LargeFileAllowUrl = v); Bool("deactivateWordWrap", v => s.LargeFileNoWrap = v); }
        if (At("multiInst")) { Int("setting", 0, 2, v => s.MultiInstance = v); s.PanelsInOtherInstances = e!.Attributes().Any(a => a.Name != "setting" && a.Name != "name" && a.Value == "yes"); }
        if (At("searchEngine")) { Int("searchEngineChoice", 0, 5, v => s.SearchEngine = v switch { 0 => 0, 1 => 1, 2 => 5, 3 => 4, 4 => 2, _ => 3 }); Str("searchEngineCustom", v => s.CustomSearchEngine = v); }
        if (At("Searching"))
        {
            Bool("monospacedFontFindDlg", v => s.FindMonospace = v); Bool("fillFindFieldWithSelected", v => s.FindFillFromSelection = v); Bool("fillFindFieldSelectCaret", v => s.FindFillCaretWord = v); Bool("findDlgAlwaysVisible", v => s.FindAlwaysVisible = v); Bool("confirmReplaceInAllOpenDocs", v => s.ConfirmReplaceAllOpen = v); Bool("replaceStopsWithoutFindingNext", v => s.ReplaceStays = v);
            Int("inSelectionAutocheckThreshold", 0, 1 << 20, v => s.InSelectionThreshold = v); Int("fillFindWhatThreshold", 1, 1024 * 16, v => s.FindFillMax = v); Bool("fillDirFieldFromActiveDoc", v => s.FindDirFollowsDoc = v);
        }
        if (At("MISC")) { Bool("backSlashIsEscapeCharacterForSql", v => s.SqlBackslashEscape = v); Bool("isFolderDroppedOpenFiles", v => s.DropFolderAsWorkspace = !v); Bool("docPeekOnTab", v => s.DocPeek = v); Bool("docPeekOnMap", v => s.DocPeekOnMap = v); Bool("sortFunctionList", v => s.FunctionListSort = v); Bool("muteSounds", v => s.MuteSounds = v); Bool("enableFoldCmdToggable", v => s.FoldToggle = v); Bool("isFawSymlinkAllowed", v => s.WorkspaceSymlinks = v); }
        if (At("DarkMode")) { bool on = (string?)e!.Attribute("enable") == "yes", win = (string?)e.Attribute("enableWindowsMode") == "yes"; s.Theme = win ? ThemeMode.System : on ? ThemeMode.Dark : ThemeMode.Light; n++; Str("darkThemeName", v => { if (v != "") s.DarkEditorTheme = Path.GetFileNameWithoutExtension(v); }); Str("lightThemeName", v => { if (v != "" && !v.Equals("stylers.xml", StringComparison.OrdinalIgnoreCase)) s.LightEditorTheme = Path.GetFileNameWithoutExtension(v); }); }
        if (At("ScintillaPrimaryView"))
        {
            Bool("lineNumberMargin", v => s.LineNumbers = v); Bool("lineNumberDynamicWidth", v => s.DynamicLineNumberWidth = v); Bool("bookMarkMargin", v => s.BookmarkMargin = v); Bool("indentGuideLine", v => s.ShowIndentGuides = v); Str("folderMarkStyle", v => s.FoldStyle = v switch { "simple" => 0, "arrow" => 1, "circle" => 3, "none" => 5, _ => 2 });
            Int("isChangeHistoryEnabled", 0, 3, v => { s.ChangeHistoryMargin = v is 1 or 3; s.ChangeHistoryInText = v is 2 or 3; }); Str("lineWrapMethod", v => s.LineWrapMode = v switch { "default" => 0, "indent" => 2, _ => 1 }); Int("currentLineIndicator", 0, 2, v => { s.HighlightCurrentLine = v != 0; s.CurrentLineFrame = v == 2 ? 1 : 0; }); Int("currentLineFrameWidth", 1, 6, v => { if (s.CurrentLineFrame > 0) s.CurrentLineFrame = v; });
            Bool("virtualSpace", v => s.VirtualSpace = v); Bool("scrollBeyondLastLine", v => s.ScrollBeyondLastLine = v); Bool("rightClickKeepsSelection", v => s.KeepSelectionOnRightClick = v); Bool("selectedTextForegroundSingleColor", v => s.CustomSelectedTextColor = v); Bool("wrapSymbolShow", v => s.ShowWrapSymbol = v); Bool("Wrap", v => s.WordWrap = v); Bool("isEdgeBgMode", v => s.EdgeAsBackground = v); Str("edgeMultiColumnPos", v => s.EdgeColumns = v.Trim());
            Int("zoom", -10, 60, v => s.Zoom = v); Int("zoom2", -10, 60, v => s.Zoom2 = v); Bool("zoomSync", v => s.ZoomSync = v); Bool("whiteSpaceShow", v => s.ShowSpaces = v); Bool("eolShow", v => s.ShowEol = v); Int("eolMode", 0, 3, v => { s.EolDisplay = v is 0 or 2 ? 1 : 0; s.EolCustomColor = v >= 2; }); Bool("npcShow", v => s.ShowNpc = v); Int("npcMode", 1, 2, v => s.NpcDisplay = v - 1); Bool("npcCustomColor", v => s.NpcCustomColor = v); Bool("npcNoInputC0", v => s.NoInputC0 = v); Bool("ccShow", v => s.ShowControlChars = v);
            Bool("smoothFont", v => s.SmoothFont = v); Int("paddingLeft", 0, 30, v => s.PaddingLeft = v); Int("paddingRight", 0, 30, v => s.PaddingRight = v); Int("distractionFreeDivPart", 3, 9, v => s.DistractionFreePadding = v); Bool("lineCopyCutWithoutSelection", v => s.CopyLineWithoutSelection = v); Bool("multiSelection", v => s.MultiEditing = v); Bool("columnSel2MultiEdit", v => s.ColumnToMultiEdit = v); Bool("disableSelectedTextDragDrop", v => s.DisableTextDragDrop = v);
        }
        e = config.Descendants("History").FirstOrDefault(); if (e != null) { Int("nbMaxFile", 0, 30, v => s.MaxRecentFiles = v); Bool("inSubMenu", v => s.RecentInSubmenu = v); Int("customLength", -1, 259, v => { s.RecentDisplay = v < 0 ? 1 : v == 0 ? 2 : 0; if (v > 0) s.RecentMaxLength = v; }); foreach (var f in e.Elements("File")) if ((string?)f.Attribute("filename") is { Length: > 0 } p && !s.RecentFiles.Contains(p, StringComparer.OrdinalIgnoreCase)) { s.RecentFiles.Add(p); n++; } }
        e = config.Descendants("FindHistory").FirstOrDefault(); if (e != null) foreach (var (tag, list) in new[] { ("Path", s.DirHistory), ("Filter", s.FilterHistory), ("Find", s.FindHistory), ("Replace", s.ReplaceHistory) }) foreach (var x in e.Elements(tag)) if ((string?)x.Attribute("name") is { Length: > 0 } v && !list.Contains(v)) { list.Add(v); n++; }
        return n;
    }
    static int? Num(XElement e, string a) => int.TryParse((string?)e.Attribute(a), out int v) ? v : null;

    /// <summary>Copies the files Bracepad reads in the same format. A file that is already there is kept as ".before-import".</summary>
    public static List<string> CopyFiles(string from, string to)
    {
        var done = new List<string>(); void Copy(string a, string b) { if (!File.Exists(a)) return; Directory.CreateDirectory(Path.GetDirectoryName(b)!); if (File.Exists(b)) File.Copy(b, b + ".before-import", true); File.Copy(a, b, true); done.Add(Path.GetFileName(b)); }
        foreach (var f in new[] { "shortcuts.xml", "userDefineLang.xml", "contextMenu.xml" }) Copy(Path.Combine(from, f), Path.Combine(to, f)); Copy(Path.Combine(from, "stylers.xml"), Path.Combine(to, "themes", "Notepad++ styles.xml"));
        foreach (var d in new[] { "themes", "userDefineLangs", "functionList" }) if (Directory.Exists(Path.Combine(from, d))) foreach (var f in Directory.GetFiles(Path.Combine(from, d), "*.xml")) Copy(f, Path.Combine(to, d, Path.GetFileName(f)));
        return done;
    }
}
