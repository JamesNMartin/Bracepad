using Caret;
using Caret.Core;
using static Caret.Core.Cmd;
namespace CaretUiTests;

public sealed partial class Suite
{
    /// <summary>Opens every window in another language and reports how much of Bracepad's own text is translated. The rest goes to untranslated.txt.</summary>
    async Task Translations()
    {
        App.Settings.UiLanguage = "german"; App.LoadLocalization(); var all = Ui_.Missing = []; M.RebuildMenu(); New("text");
        foreach (var id in new[] { IDM_SEARCH_FIND, IDM_LANGSTYLE_CONFIG_DLG, IDM_SETTING_SHORTCUT_MAPPER, IDM_LANG_USER_DLG, IDM_EXECUTE, IDM_TOOL_MD5_GENERATE, IDM_TOOL_MD5_GENERATEFROMFILE, IDM_EDIT_COLUMNMODE, IDM_SEARCH_FINDCHARINRANGE, IDM_WINDOW_WINDOWS, IDM_SETTING_PLUGINADM }) { await Cmd(id); await Idle(200); if (id == IDM_SEARCH_FIND) foreach (var t in new[] { IDM_SEARCH_REPLACE, IDM_SEARCH_FINDINFILES, IDM_SEARCH_MARK }) await Cmd(t); foreach (var w in CaretWindow.All.Where(w => w != M).ToList()) w.Close(); }
        foreach (var p in PreferencesWindow.PageNames) { var w = new PreferencesWindow(M, p); w.Show(); await Idle(60); w.Close(); }
        foreach (var id in new[] { IDM_VIEW_FILEBROWSER, IDM_VIEW_PROJECT_PANEL_1, IDM_VIEW_DOC_MAP, IDM_VIEW_DOCLIST, IDM_VIEW_FUNC_LIST, IDM_EDIT_CHAR_PANEL, IDM_EDIT_CLIPBOARDHISTORY_PANEL }) { await Cmd(id); await Idle(100); await Cmd(id); }
        File.WriteAllLines(Path.Combine(_dir, "untranslated.txt"), all.Order()); Ui_.Missing = null; Eq("a dialog text", Ui_.L("Match case") != "Match case", true); Eq("a title", Ui_.L("Preferences") != "Preferences", true); App.Settings.UiLanguage = ""; App.LoadLocalization(); M.RebuildMenu(); Eq("back to English", Ui_.L("Match case"), "Match case");
    }
}
