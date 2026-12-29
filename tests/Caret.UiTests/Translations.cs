using Caret;
using Caret.Core;
namespace CaretUiTests;

public sealed partial class Suite
{
    /// <summary>Adds a language with two texts, opens every window in it, and lists every text that a translation could change in untranslated.txt.</summary>
    async Task Translations()
    {
        Directory.CreateDirectory(AppPaths.Languages); File.WriteAllText(Path.Combine(AppPaths.Languages, "test.json"), """{ "name": "Test", "texts": { "Match case": "Groß und klein", "Preferences": "Einstellungen" } }"""); App.Settings.UiLanguage = "test"; App.LoadLocalization(); var all = Ui_.Missing = []; M.RebuildMenu(); New("text");
        foreach (var id in new[] { CommandId.Find, CommandId.StyleSettings, CommandId.Shortcuts, CommandId.DefineLanguage, CommandId.Run, CommandId.Md5Text, CommandId.Md5Files, CommandId.ColumnEditor, CommandId.FindCharacters, CommandId.WindowList, CommandId.ManagePlugins }) { await Cmd(id); await Idle(200); if (id == CommandId.Find) foreach (var t in new[] { CommandId.Replace, CommandId.FindInFiles, CommandId.MarkMatches }) await Cmd(t); foreach (var w in CaretWindow.All.Where(w => w != M).ToList()) w.Close(); }
        foreach (var p in PreferencesWindow.PageNames) { var w = new PreferencesWindow(M, p); w.Show(); await Idle(60); w.Close(); }
        foreach (var id in new[] { CommandId.WorkspacePanel, CommandId.Project1, CommandId.DocumentMap, CommandId.DocumentList, CommandId.FunctionList, CommandId.CharacterPanel, CommandId.ClipboardPanel }) { await Cmd(id); await Idle(100); await Cmd(id); }
        File.WriteAllLines(Path.Combine(_dir, "untranslated.txt"), all.Order()); Ui_.Missing = null; Eq("a dialog text", Ui_.L("Match case"), "Groß und klein"); Eq("a title", Ui_.L("Preferences"), "Einstellungen"); App.Settings.UiLanguage = ""; App.LoadLocalization(); M.RebuildMenu(); Eq("back to English", Ui_.L("Match case"), "Match case");
    }
}
