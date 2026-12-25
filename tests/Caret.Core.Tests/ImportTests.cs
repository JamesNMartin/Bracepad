using System.Xml.Linq;
using Caret.Core;
using Xunit;
namespace Caret.Core.Tests;

public class ImportTests
{
    const string Config = """
        <NotepadPlus>
          <FindHistory nbMaxFindHistoryPath="10"><Path name="C:\src" /><Filter name="*.cs" /><Find name="needle" /><Replace name="pin" /></FindHistory>
          <History nbMaxFile="15" inSubMenu="yes" customLength="80"><File filename="C:\a.txt" /></History>
          <GUIConfigs>
            <GUIConfig name="ToolBar" visible="no">large</GUIConfig><GUIConfig name="StatusBar">hide</GUIConfig>
            <GUIConfig name="TabBar" dragAndDrop="no" closeButton="no" pinButton="yes" doubleClick2Close="yes" vertical="yes" quitOnEmpty="yes" tabCompactLabelLen="12" />
            <GUIConfig name="Auto-detection">autoUpdate2EndOld</GUIConfig><GUIConfig name="TrayIcon">2</GUIConfig><GUIConfig name="MaintainIndent">2</GUIConfig><GUIConfig name="URL">0</GUIConfig>
            <GUIConfig name="SmartHighLight" matchCase="yes" wholeWordOnly="no" useFindSettings="no" onAnotherView="yes">no</GUIConfig>
            <GUIConfig name="TabSetting" replaceBySpace="yes" size="2" backspaceUnindent="yes" /><GUIConfig name="Caret" width="3" blinkRate="250" />
            <GUIConfig name="NewDocDefaultSettings" format="2" encoding="1" lang="3" codepage="-1" openAnsiAsUTF8="no" />
            <GUIConfig name="Print" lineNumber="no" formFeedPageBreak="yes" printOption="2" headerLeft="$(FILE_NAME)" headerFontStyle="3" margeLeft="25" />
            <GUIConfig name="Backup" action="2" useCustumDir="yes" dir="D:\bak" isSnapshotMode="yes" snapshotBackupTiming="12000" />
            <GUIConfig name="auto-completion" autoCAction="1" triggerFromNbChar="3" funcParams="no" />
            <GUIConfig name="auto-insert" parentheses="yes"><UserDefinePair open="60" close="62" /></GUIConfig>
            <GUIConfig name="searchEngine" searchEngineChoice="2" searchEngineCustom="" /><GUIConfig name="multiInst" setting="2" documentMap="yes" />
            <GUIConfig name="MISC" docPeekOnMap="yes" isFolderDroppedOpenFiles="yes" enableFoldCmdToggable="yes" />
            <GUIConfig name="DarkMode" enable="yes" enableWindowsMode="no" darkThemeName="Zenburn.xml" />
            <GUIConfig name="ScintillaPrimaryView" lineNumberMargin="hide" folderMarkStyle="circle" lineWrapMethod="indent" currentLineIndicator="2" currentLineFrameWidth="4" edgeMultiColumnPos="80 120 " eolMode="2" npcMode="2" Wrap="yes" paddingLeft="99" />
          </GUIConfigs>
        </NotepadPlus>
        """;

    [Fact]
    public void ReadsNotepadPlusPlusConfig()
    {
        var s = new AppSettings(); Assert.True(NppImport.Apply(XDocument.Parse(Config), s) > 60);
        Assert.Equal((false, true, false), (s.ShowToolbar, s.LargeToolbar, s.ShowStatusBar)); Assert.Equal((true, false, true, true, true, true, 12), (s.LockTabs, s.ShowTabCloseButton, s.ShowTabPinButton, s.DoubleClickClosesTab, s.TabsVertical, s.ExitOnLastTabClose, s.TabMaxLabelLength));
        Assert.Equal((true, true, true, true), (s.AutoDetectChanges, s.CheckChangesAllFiles, s.SilentReload, s.ScrollToEndAfterReload)); Assert.Equal((false, true), (s.MinimizeToTray, s.CloseToTray)); Assert.Equal(2, s.AutoIndent); Assert.Equal(UrlMode.Off, s.Urls);
        Assert.Equal((false, true, false, true), (s.SmartHighlight, s.SmartHighlightCase, s.SmartHighlightWholeWord, s.SmartHighlightOtherView)); Assert.Equal((true, 2, true, 3, 250), (s.TabsToSpaces, s.TabWidth, s.BackspaceUnindents, s.CaretWidth, s.CaretBlinkRate));
        Assert.Equal((2, "Utf8Bom", "cpp", false), (s.NewEol, s.NewEncoding, s.NewLanguage, s.OpenAnsiAsUtf8)); Assert.Equal((false, true, 2, "$(FILE_NAME)", true, true, 25d, 10d), (s.PrintLineNumbers, s.PrintFormFeedBreak, s.PrintColors, s.HeaderLeft, s.PrintHeadBold, s.PrintHeadItalic, s.MarginLeft, s.MarginTop));
        Assert.Equal((2, @"D:\bak", true, 12), (s.BackupOnSave, s.BackupDirectory, s.SnapshotBackup, s.SnapshotSeconds)); Assert.Equal((true, 0, 3, false), (s.AutoComplete, s.AutoCompleteMode, s.AutoCompleteFrom, s.ParameterHints)); Assert.True(s.AutoParen); Assert.Equal("<>", s.CustomPairs[0]);
        Assert.Equal((5, 2, true), (s.SearchEngine, s.MultiInstance, s.PanelsInOtherInstances)); Assert.Equal((true, false, true), (s.DocPeekOnMap, s.DropFolderAsWorkspace, s.FoldToggle)); Assert.Equal((ThemeMode.Dark, "Zenburn"), (s.Theme, s.DarkEditorTheme));
        Assert.Equal((false, 3, 2, true, 4, "80 120", 1, true, 1, true, 0), (s.LineNumbers, s.FoldStyle, s.LineWrapMode, s.HighlightCurrentLine, s.CurrentLineFrame, s.EdgeColumns, s.EolDisplay, s.EolCustomColor, s.NpcDisplay, s.WordWrap, s.PaddingLeft));
        Assert.Equal((15, true, 0, 80), (s.MaxRecentFiles, s.RecentInSubmenu, s.RecentDisplay, s.RecentMaxLength)); Assert.Equal([@"C:\a.txt"], s.RecentFiles); Assert.Equal(["needle"], s.FindHistory); Assert.Equal([@"C:\src"], s.DirHistory);
    }

    [Fact]
    public void KeepsExistingFilesWhenCopying()
    {
        var d = Directory.CreateTempSubdirectory("caret-import"); try
        {
            var a = d.CreateSubdirectory("npp").FullName; var b = d.CreateSubdirectory("caret").FullName; Directory.CreateDirectory(Path.Combine(a, "themes")); File.WriteAllText(Path.Combine(a, "shortcuts.xml"), "new"); File.WriteAllText(Path.Combine(a, "stylers.xml"), "s"); File.WriteAllText(Path.Combine(a, "themes", "Mine.xml"), "m"); File.WriteAllText(Path.Combine(b, "shortcuts.xml"), "old");
            Assert.Equal(["shortcuts.xml", "Notepad++ styles.xml", "Mine.xml"], NppImport.CopyFiles(a, b)); Assert.Equal("new", File.ReadAllText(Path.Combine(b, "shortcuts.xml"))); Assert.Equal("old", File.ReadAllText(Path.Combine(b, "shortcuts.xml.before-import"))); Assert.True(File.Exists(Path.Combine(a, "shortcuts.xml")));
        }
        finally { d.Delete(true); }
    }

    [Fact]
    public void TranslatesDialogTexts()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "Data", "localization"); var l = Localization.Load(Path.Combine(dir, "german.xml")); l.Pair(Path.Combine(dir, "english.xml"), Path.Combine(dir, "german.xml"));
        Assert.Equal("Suchen", l.Text("Find")); Assert.NotEqual("Match case", l.Text("Match case")); Assert.NotEqual("Virtual space", l.Text("Virtual space")); Assert.Equal("Window material", l.Text("Window material")); Assert.Equal("Find", Localization.English.Text("Find")); Assert.Equal("検索", Localization.Plain("検索(&F)"));
    }

    [Fact]
    public async Task FindInFilesSeesUnsavedText()
    {
        var d = Directory.CreateTempSubdirectory("caret-find"); try
        {
            var f = Path.Combine(d.FullName, "a.txt"); File.WriteAllText(f, "old text"); var o = new FindOptions { Find = "fresh" };
            Assert.Empty(await FileSearch.InFilesAsync([f], o, null, default)); Assert.Single(await FileSearch.InFilesAsync([f], o, null, default, unsaved: new Dictionary<string, string> { [f] = "a fresh text" }));
        }
        finally { d.Delete(true); }
    }

    [Fact]
    public void LineEndsLeaveFormFeedsAlone() => Assert.Equal("a|b|c|d\fe\u2028f\u0085g", "a\r\nb\rc\nd\fe\u2028f\u0085g".WithEol("|"));
}
