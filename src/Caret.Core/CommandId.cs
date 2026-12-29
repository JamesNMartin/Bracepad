namespace Caret.Core;

/// <summary>
/// The numbers of Bracepad's commands. People's own shortcuts.xml, contextMenu.xml and macros hold these numbers,
/// also those taken over from Notepad++, so a command never changes its number.
/// </summary>
public static class CommandId
{
    // File
    public const int NewFile = 41001, OpenFile = 41002, CloseFile = 41003, CloseAll = 41004, CloseOthers = 41005, Save = 41006;
    public const int SaveAll = 41007, SaveAs = 41008, CloseLeft = 41009, Print = 41010, Exit = 41011, OpenSession = 41012;
    public const int SaveSession = 41013, Reload = 41014, SaveCopy = 41015, RecycleFile = 41016, RenameFile = 41017, CloseRight = 41018;
    public const int ShowInExplorer = 41019, CommandPromptHere = 41020, ReopenClosed = 41021, OpenWorkspace = 41022, OpenWithDefaultApp = 41023, CloseUnchanged = 41024;
    public const int ParentFolderWorkspace = 41025, CloseUnpinned = 41026, PowerShellHere = 41027;
    // Edit and macro
    public const int Cut = 42001, Copy = 42002, Undo = 42003, Redo = 42004, Paste = 42005, DeleteSelection = 42006;
    public const int SelectAll = 42007, IndentMore = 42008, IndentLess = 42009, DuplicateLine = 42010, SplitLines = 42012, JoinLines = 42013;
    public const int MoveLineUp = 42014, MoveLineDown = 42015, UpperCase = 42016, LowerCase = 42017, StartRecording = 42018, StopRecording = 42019;
    public const int MarkSelectionEnds = 42020, PlayMacro = 42021, ToggleLineComment = 42022, AddBlockComment = 42023, TrimLineEnds = 42024, SaveMacro = 42025;
    public const int RightToLeft = 42026, LeftToRight = 42027, ToggleLock = 42028, CopyPath = 42029, CopyName = 42030, CopyFolder = 42031;
    public const int RepeatMacro = 42032, ToggleFileAttribute = 42033, ColumnEditor = 42034, AddLineComment = 42035, RemoveLineComment = 42036, ColumnHelp = 42037;
    public const int PasteHtmlSource = 42038, PasteRtfSource = 42039, OpenAllRecent = 42040, ClearRecent = 42041, TrimLineStarts = 42042, TrimLines = 42043;
    public const int LineEndsToSpaces = 42044, TrimAndFlatten = 42045, TabsToSpaces = 42046, RemoveBlockComment = 42047, CopyRaw = 42048, CutRaw = 42049;
    public const int PasteRaw = 42050, CharacterPanel = 42051, ClipboardPanel = 42052, LeadingSpacesToTabs = 42053, SpacesToTabs = 42054, DropEmptyLines = 42055;
    public const int DropBlankLines = 42056, InsertLineAbove = 42057, InsertLineBelow = 42058, SortText = 42059, SortTextDown = 42060, SortWhole = 42061;
    public const int SortWholeDown = 42062, SortComma = 42063, SortCommaDown = 42064, SortDot = 42065, SortDotDown = 42066, TitleCase = 42067;
    public const int TitleCaseKeep = 42068, SentenceCase = 42069, SentenceCaseKeep = 42070, SwapCase = 42071, ShuffleCase = 42072, OpenSelectedPath = 42073;
    public const int ShowSelectedPath = 42074, WebSearch = 42075, ChooseWebSearch = 42076, DropRepeatedLines = 42077, ShuffleLines = 42078, DropDuplicateLines = 42079;
    public const int SortNoCase = 42080, SortNoCaseDown = 42081, ReverseLines = 42083, InsertShortDate = 42084, InsertLongDate = 42085, InsertCustomDate = 42086;
    public const int CopyAllNames = 42087, CopyAllPaths = 42088, MarkColumnEnds = 42089, SelectMatches = 42090, SelectMatchesCase = 42091, SelectMatchesWord = 42092;
    public const int SelectMatchesCaseWord = 42093, AddMatch = 42094, AddMatchCase = 42095, AddMatchWord = 42096, AddMatchCaseWord = 42097, DropLastMatch = 42098;
    public const int SkipMatch = 42099, SortLocale = 42100, SortLocaleDown = 42101, LockAll = 42102, UnlockAll = 42103, SortLength = 42104;
    public const int SortLengthDown = 42105, Redact = 42106;
    // Search
    public const int Find = 43001, FindNext = 43002, Replace = 43003, GoToLine = 43004, ToggleBookmark = 43005, NextBookmark = 43006;
    public const int PreviousBookmark = 43007, ClearBookmarks = 43008, GoToBrace = 43009, FindPrevious = 43010, QuickFind = 43011, FindInFiles = 43013;
    public const int WordNext = 43014, WordPrevious = 43015, CutBookmarked = 43018, CopyBookmarked = 43019, ReplaceBookmarked = 43020, DeleteBookmarked = 43021;
    public const int HighlightAll1 = 43022, ClearHighlight1 = 43023, HighlightAll2 = 43024, ClearHighlight2 = 43025, HighlightAll3 = 43026, ClearHighlight3 = 43027;
    public const int HighlightAll4 = 43028, ClearHighlight4 = 43029, HighlightAll5 = 43030, ClearHighlight5 = 43031, ClearHighlights = 43032, PreviousHighlight1 = 43033;
    public const int PreviousHighlight2 = 43034, PreviousHighlight3 = 43035, PreviousHighlight4 = 43036, PreviousHighlight5 = 43037, PreviousFindMark = 43038, NextHighlight1 = 43039;
    public const int NextHighlight2 = 43040, NextHighlight3 = 43041, NextHighlight4 = 43042, NextHighlight5 = 43043, NextFindMark = 43044, ResultsPanel = 43045;
    public const int NextResult = 43046, PreviousResult = 43047, PickNext = 43048, PickPrevious = 43049, InvertBookmarks = 43050, KeepBookmarked = 43051;
    public const int FindCharacters = 43052, SelectInBraces = 43053, MarkMatches = 43054, CopyHighlighted1 = 43055, CopyHighlighted2 = 43056, CopyHighlighted3 = 43057;
    public const int CopyHighlighted4 = 43058, CopyHighlighted5 = 43059, CopyAllHighlighted = 43060, CopyFindMarks = 43061, HighlightOne1 = 43062, HighlightOne2 = 43063;
    public const int HighlightOne3 = 43064, HighlightOne4 = 43065, HighlightOne5 = 43066, NextChange = 43067, PreviousChange = 43068, ForgetChanges = 43069;
    // View
    public const int NoteMode = 44009, FoldAll = 44010, FocusMode = 44011, ShowEverything = 44019, IndentGuides = 44020, WordWrap = 44022;
    public const int ZoomIn = 44023, ZoomOut = 44024, ShowBlanks = 44025, ShowLineEnds = 44026, SyncZoom = 44027, UnfoldAll = 44029;
    public const int FoldHere = 44030, UnfoldHere = 44031, FullScreen = 44032, ZoomReset = 44033, AlwaysOnTop = 44034, SyncVertical = 44035;
    public const int SyncHorizontal = 44036, ShowWrapMarks = 44041, HideLines = 44042, Statistics = 44049, FoldLevel1 = 44051, FoldLevel2 = 44052;
    public const int FoldLevel3 = 44053, FoldLevel4 = 44054, FoldLevel5 = 44055, FoldLevel6 = 44056, FoldLevel7 = 44057, FoldLevel8 = 44058;
    public const int UnfoldLevel1 = 44061, UnfoldLevel2 = 44062, UnfoldLevel3 = 44063, UnfoldLevel4 = 44064, UnfoldLevel5 = 44065, UnfoldLevel6 = 44066;
    public const int UnfoldLevel7 = 44067, UnfoldLevel8 = 44068, DocumentList = 44070, FocusOtherView = 44072, DocumentMap = 44080, Project1 = 44081;
    public const int Project2 = 44082, Project3 = 44083, FunctionList = 44084, WorkspacePanel = 44085, GoToTab1 = 44086, GoToTab2 = 44087;
    public const int GoToTab3 = 44088, GoToTab4 = 44089, GoToTab5 = 44090, GoToTab6 = 44091, GoToTab7 = 44092, GoToTab8 = 44093;
    public const int GoToTab9 = 44094, NextTab = 44095, PreviousTab = 44096, FollowFile = 44097, TabForward = 44098, TabBackward = 44099;
    public const int ViewInFirefox = 44100, ViewInChrome = 44101, ViewInEdge = 44102, ViewInInternetExplorer = 44103, FocusProject1 = 44104, FocusProject2 = 44105;
    public const int FocusProject3 = 44106, FocusWorkspace = 44107, FocusFunctionList = 44108, FocusDocumentList = 44109, TabNoColor = 44110, TabColor1 = 44111;
    public const int TabColor2 = 44112, TabColor3 = 44113, TabColor4 = 44114, TabColor5 = 44115, FirstTab = 44116, LastTab = 44117;
    public const int ShowInvisible = 44130, ShowControls = 44131;
    // Line endings, encodings and character sets
    public const int EolWindows = 45001, EolUnix = 45002, EolMac = 45003, ReadAnsi = 45004, ReadUtf8Bom = 45005, ReadUtf16BE = 45006;
    public const int ReadUtf16LE = 45007, ReadUtf8 = 45008, ToAnsi = 45009, ToUtf8 = 45010, ToUtf8Bom = 45011, ToUtf16BE = 45012;
    public const int ToUtf16LE = 45013, CharsetWindows1250 = 45020, CharsetWindows1251 = 45021, CharsetWindows1252 = 45022, CharsetWindows1253 = 45023, CharsetWindows1254 = 45024;
    public const int CharsetWindows1255 = 45025, CharsetWindows1256 = 45026, CharsetWindows1257 = 45027, CharsetWindows1258 = 45028, CharsetIso1 = 45029, CharsetIso2 = 45030;
    public const int CharsetIso3 = 45031, CharsetIso4 = 45032, CharsetIso5 = 45033, CharsetIso6 = 45034, CharsetIso7 = 45035, CharsetIso8 = 45036;
    public const int CharsetIso9 = 45037, CharsetIso13 = 45040, CharsetIso14 = 45041, CharsetIso15 = 45042, CharsetOem437 = 45044, CharsetOem720 = 45045;
    public const int CharsetOem737 = 45046, CharsetOem775 = 45047, CharsetOem850 = 45048, CharsetOem852 = 45049, CharsetOem855 = 45050, CharsetOem857 = 45051;
    public const int CharsetOem858 = 45052, CharsetOem860 = 45053, CharsetOem861 = 45054, CharsetOem862 = 45055, CharsetOem863 = 45056, CharsetOem865 = 45057;
    public const int CharsetOem866 = 45058, CharsetOem869 = 45059, CharsetBig5 = 45060, CharsetGb2312 = 45061, CharsetShiftJis = 45062, CharsetWindows949 = 45063;
    public const int CharsetEucKr = 45064, CharsetTis620 = 45065, CharsetMacCyrillic = 45066, CharsetKoi8U = 45067, CharsetKoi8R = 45068;
    // Language
    public const int StyleSettings = 46001, LanguageCpp = 46003, LanguagePlain = 46016, LanguageCustom = 46180, DefineLanguage = 46250, LanguageFolder = 46300;
    public const int LanguageCollection = 46301;
    // Help
    public const int About = 47000, ProjectSite = 47002, CheckForUpdate = 47006, UpdateProxy = 47009, CommandLineHelp = 47010, DebugInfo = 47012;
    // Settings and hashes
    public const int ImportPlugin = 48005, ImportTheme = 48006, Shortcuts = 48009, Preferences = 48011, PluginFolder = 48014, ManagePlugins = 48015;
    public const int EditMacros = 48016, EditRunCommands = 48017, EditContextMenu = 48018, Md5Text = 48501, Md5Files = 48502, Md5Copy = 48503;
    public const int Sha256Text = 48504, Sha256Files = 48505, Sha256Copy = 48506, Sha1Text = 48507, Sha1Files = 48508, Sha1Copy = 48509;
    public const int Sha512Text = 48510, Sha512Files = 48511, Sha512Copy = 48512;
    // Run
    public const int Run = 49000, CheckShortcutsFile = 49001;
    // Suggestions
    public const int CompleteFunction = 50000, CompleteWord = 50001, ParameterHint = 50002, CompletePath = 50006, PreviousHint = 50010, NextHint = 50011;
    // Other view and window
    public const int MoveToOtherView = 10001, CloneToOtherView = 10002, MoveToNewWindow = 10003, OpenInNewWindow = 10004, TabToStart = 10005, TabToEnd = 10006;
    public const int WindowList = 11001, SortTabsName = 11002, SortTabsNameDown = 11003, SortTabsPath = 11004, SortTabsPathDown = 11005, SortTabsType = 11006;
    public const int SortTabsTypeDown = 11007, SortTabsSize = 11008, SortTabsSizeDown = 11009, SortTabsDate = 11010, SortTabsDateDown = 11011, LastUsedTab = 11020;
    // Printing
    public const int PrintNow = 1001;

    public static readonly Dictionary<string, int> ByName = typeof(CommandId).GetFields().Where(f => f.IsLiteral).ToDictionary(f => f.Name, f => (int)f.GetRawConstantValue()!);
}
