using System.Text;
using System.Text.Json;
using Caret;
using Caret.Core;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using static Caret.Core.Sci;
namespace CaretUiTests;

/// <summary>Runs every menu command in the real window and checks that something observable happened.</summary>
public sealed partial class Suite
{
    readonly List<string> _outside = [];
    /// <summary>Commands that would leave the test: quitting is covered by the restart test, printing by the PDF test and the preview test.</summary>
    static readonly int[] Elsewhere = [CommandId.Exit, CommandId.Print, CommandId.PrintNow];

    static string Sample => string.Concat(Enumerable.Range(0, 9).Select(i => new string('\t', i) + $"if (alpha{i}) {{\n")) + "\t\talpha beta alpha gamma Alpha   \n\n\n   \nzeta = 10,5;\nzeta = 9.25;\nzeta = 9.25;\n/* note */ beta(alpha, 1);\n// line\n        spaced beta\n" + string.Concat(Enumerable.Range(0, 9).Reverse().Select(i => new string('\t', i) + "}\n")) + "alpha end https://example.com\n";
    async Task Fresh(int scenario)
    {
        foreach (var w in CaretWindow.All.Where(w => w != M).ToList()) w.Close(); foreach (var d in M.AllDocs) { d.Dirty = d.ForceDirty = d.EncodingChanged = false; d.Pinned = false; if (d.Path != "" && File.Exists(d.Path)) File.SetAttributes(d.Path, FileAttributes.Normal); } await M.ExecuteAsync(CommandId.CloseAll);
        var dir = Path.Combine(_dir, "commands"); Directory.CreateDirectory(dir); foreach (var f in Directory.GetFiles(dir)) { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); }
        foreach (var (n, t) in new[] { ("left.txt", "left alpha\n"), ("current.cpp", Sample), ("right.txt", "right alpha\n"), ("last.txt", "x\n") }) File.WriteAllText(Path.Combine(dir, n), t); int age = 0; foreach (var n in new[] { "right.txt", "left.txt", "last.txt", "current.cpp" }) File.SetLastWriteTimeUtc(Path.Combine(dir, n), DateTime.UtcNow.AddMinutes(-10 * ++age));
        await M.OpenAsync([Path.Combine(dir, "left.txt")]); await M.OpenAsync([Path.Combine(dir, "current.cpp")]); await M.OpenAsync([Path.Combine(dir, "right.txt")]); await M.OpenAsync([Path.Combine(dir, "last.txt")]); if (scenario == 2) await M.ExecuteAsync(CommandId.MoveToOtherView);
        M.Activate(M.Find(Path.Combine(dir, "current.cpp"))!, M.Views.First(v => v.Docs.Contains(M.Find(Path.Combine(dir, "current.cpp"))!))); int line = E.LineCount; for (int i = 0; i < line; i++) if (E.LineText(i).Contains("beta alpha")) { line = i; break; }
        E.GoTo(0); E.ReplaceSel("alpha first\n"); E.GoTo(E.Length); E.ReplaceSel("alpha last\n"); E.Send(SCI_UNDO); line++; int[] style = [CommandId.HighlightOne1, CommandId.HighlightOne2, CommandId.HighlightOne3, CommandId.HighlightOne4, CommandId.HighlightOne5];
        for (int k = 0; k < 5; k++) foreach (int l in new[] { 1 + k, line + 4 + k }) { E.GoTo(E.LineStart(l) + (l < line ? l + 3 : 1)); await M.ExecuteAsync(style[k]); } foreach (int l in new[] { 1, line + 6 }) E.FillIndicator(31, E.LineStart(l), 2);
        foreach (int l in new[] { 2, line + 5 }) { E.GoTo(E.LineStart(l)); await M.ExecuteAsync(CommandId.ToggleBookmark); }
        if (scenario == 1) E.Select(E.LineStart(line), E.LineEnd(line + 9)); else if (scenario == 3) { int a = E.GetText().IndexOf("https"); E.Select(a, a + 19); } else E.GoTo(E.LineStart(line) + 4);
        Outside.Clipboard!.Clear(); foreach (var (f, t) in new[] { (Native.Html, "Version:0.9\r\nStartHTML:0\r\n<b>x</b>\0"), (Native.Rtf, "{\\rtf1 x}\0"), (Native.Binary, "\x3\0\0\0"), (Native.RawText, "a\0b") }) Outside.Clipboard[f] = Encoding.Latin1.GetBytes(t); Outside.Clipboard[13] = Encoding.Unicode.GetBytes("pasted\0"); M.FlashText = ""; await Idle(15); _outside.Clear();
    }
    string State()
    {
        var b = new StringBuilder(); foreach (var v in M.Views) b.Append('[').Append(string.Join('|', v.Docs.Select(d => $"{d.FullName},{d.LangKey},{d.Encoding},{d.Eol},{d.Dirty},{d.Pinned},{d.UserReadOnly},{d.FileReadOnly},{d.TabColor},{d.Monitoring},{d.Rtl}"))).Append(']').Append(v.Current?.FullName);
        b.Append("\nactive ").Append(M.Active.Index).Append("\ntext ").Append(E.GetText()).Append("\nsel "); for (int i = 0; i < E.SelCount; i++) b.Append(E.Send(SCI_GETSELECTIONNANCHOR, i)).Append('-').Append(E.Send(SCI_GETSELECTIONNCARET, i)).Append(' ');
        b.Append("\nview ").Append(E.Send(SCI_GETFIRSTVISIBLELINE)).Append(' ').Append(E.Send(SCI_GETZOOM)).Append(' ').Append(E.Send(SCI_GETXOFFSET)).Append(' ').Append(E.Send(SCI_GETSELECTIONMODE)).Append(' ').Append(E.Send(SCI_AUTOCACTIVE)).Append(E.Send(SCI_CALLTIPACTIVE)).Append("\nlines "); for (int l = 0; l < E.LineCount; l++) b.Append(E.Send(SCI_GETLINEVISIBLE, l)).Append(E.Send(SCI_GETFOLDEXPANDED, l)).Append(E.Send(SCI_MARKERGET, l) & 0x1FFFFFF).Append(',');
        b.Append("\nmarks "); for (int p = 0; p < E.Length; p++) b.Append(E.Send(SCI_INDICATORALLONFOR, p)).Append(','); b.Append("\nticks ").Append(M.CheckStates()).Append(M.IncrementalOpen).Append("\nflash ").Append(M.FlashText).Append("\noutside ").Append(string.Join(';', _outside)).Append("\nclip ").Append(string.Join(';', Outside.Clipboard!.Select(c => c.Key + ":" + Convert.ToHexString(c.Value))));
        return b.Append("\nwindow ").Append(M.AppWindow.Size.Width).Append(M.AppWindow.Presenter.Kind).Append("\nsettings ").Append(JsonSerializer.Serialize(App.Settings, new JsonSerializerOptions { NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals })).ToString();
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int GetGuiResources(nint p, int k);
    static string Mem() { using var p = System.Diagnostics.Process.GetCurrentProcess(); return $"{p.PrivateMemorySize64 >> 20} MB, {p.HandleCount} handles, {GetGuiResources(p.Handle, 0)} GDI, {GetGuiResources(p.Handle, 1)} USER"; }
    /// <summary>The state a command needs before it has anything to do.</summary>
    async Task Prepare(int id)
    {
        async Task First(params int[] ids) { foreach (int i in ids) await M.ExecuteAsync(i); } void At(string t, int plus = 0) => E.GoTo(E.GetText().IndexOf(t, StringComparison.Ordinal) + plus);
        switch (id)
        {
            case CommandId.SplitLines: { int l = E.CurLine; E.ReplaceSel(string.Concat(Enumerable.Repeat("many words ", 120))); E.Select(E.LineStart(l), E.LineEnd(l)); break; }
            case CommandId.RemoveBlockComment: At("/* note", 4); break;
            case CommandId.CompleteFunction or CommandId.CompleteWord: E.GoTo(E.Length); E.ReplaceSel("\nal"); break;
            case CommandId.ParameterHint: E.GoTo(E.Length); E.ReplaceSel("\nprintf("); break;
            case CommandId.PreviousHint or CommandId.NextHint: M.SetLanguage(M.Doc, App.Languages.ByName("perl")!); E.GoTo(E.Length); E.ReplaceSel("\nabs("); await First(CommandId.ParameterHint); break;
            case CommandId.EolUnix: await First(CommandId.EolWindows); break;
            case CommandId.DropLastMatch or CommandId.SkipMatch: await First(CommandId.AddMatch, CommandId.AddMatch, CommandId.AddMatch); break;
            case CommandId.FocusOtherView: await Idle(1000); break;   // the focus that the set-up asked for arrives late and would win
            case CommandId.ParentFolderWorkspace: M.Dock.Hide(M.Workspace); break;
            case 42103: await First(42102); break;
            case CommandId.ResultsPanel or CommandId.NextResult or CommandId.PreviousResult: M.FindAll(new() { Find = "alpha" }, [M.Doc], false); if (id == CommandId.ResultsPanel) M.Dock.Hide(M.Results); break;
            case CommandId.GoToBrace or CommandId.SelectInBraces: At("(alpha, 1)"); break;
            case CommandId.ZoomReset: await First(CommandId.ZoomIn); break;
            case >= CommandId.GoToTab1 and <= CommandId.GoToTab9: for (int i = 0; i < 6; i++) M.NewDoc(); await First(id == CommandId.GoToTab1 ? CommandId.GoToTab2 : CommandId.GoToTab1); break;
            case CommandId.TabNoColor: await First(CommandId.TabColor1); break;
            case CommandId.UnfoldAll: await First(CommandId.FoldAll); break; case CommandId.UnfoldHere: await First(CommandId.FoldHere); break;
            case >= CommandId.UnfoldLevel1 and <= CommandId.UnfoldLevel1 + 7: await First(id - CommandId.UnfoldLevel1 + CommandId.FoldLevel1); break;
            case CommandId.LeftToRight: await First(CommandId.RightToLeft); break; case CommandId.ReadUtf8 or CommandId.ToUtf8: M.Doc.Dirty = M.Doc.ForceDirty = false; await First(CommandId.ReadAnsi); break;
            case CommandId.LanguageCpp: await First(CommandId.LanguagePlain); break; case CommandId.SortTabsDate: await First(CommandId.SortTabsDateDown); break;
            case CommandId.StopRecording: await First(CommandId.StartRecording); break;
            case CommandId.PlayMacro or CommandId.SaveMacro or CommandId.RepeatMacro: await First(CommandId.StartRecording, CommandId.DuplicateLine, CommandId.StopRecording); break;
        }
        _outside.Clear();
    }
    /// <summary>Runs one command to the end, closing whatever it opens. Returns what it opened, or null when it never finished.</summary>
    async Task<List<string>?> Drive(int id)
    {
        var seen = new List<string>(); var t = M.ExecuteAsync(id); if (E.Send(SCI_AUTOCACTIVE) != 0) { seen.Add("completion list"); E.Send(SCI_AUTOCCANCEL); } if (id is CommandId.ParameterHint or CommandId.PreviousHint or CommandId.NextHint && E.Send(SCI_CALLTIPACTIVE) != 0) { seen.Add("hint " + M.Active.HintText); E.Send(SCI_CALLTIPCANCEL); }
        for (int i = 0; i < 100; i++)
        {
            await Idle(i < 3 ? 12 : 40);
            foreach (var w in CaretWindow.All.Where(w => w != M).ToList()) { seen.Add("window " + w.Title); w.Close(); }
            if (M.Root.XamlRoot != null) foreach (var p in VisualTreeHelper.GetOpenPopupsForXamlRoot(M.Root.XamlRoot)) if (p.Child is ContentDialog d) { seen.Add("dialog " + d.Title); d.Hide(); } else if (p.Child is FlyoutPresenter or MenuFlyoutPresenter) { seen.Add("flyout"); p.IsOpen = false; }
            if (t.IsCompleted && i >= 2) return seen;
        }
        return null;
    }
    async Task EveryCommand()
    {
        var dir = Path.Combine(_dir, "commands"); var session = Path.Combine(_dir, "sample-session.xml"); File.WriteAllText(session, $"<NotepadPlus><Session activeView=\"0\"><mainView activeIndex=\"0\"><File filename=\"{Path.Combine(dir, "left.txt")}\" lang=\"None\" /></mainView><subView activeIndex=\"0\" /></Session></NotepadPlus>");
        var theme = Path.Combine(_dir, "Zenburn.xml"); new BuiltInThemes(AppPaths.Data, App.Languages).Create("Zenburn")!.Save(theme); int saved = 0; Outside.Log = _outside.Add; Outside.Clipboard = []; bool mute = App.Settings.MuteSounds; App.Settings.MuteSounds = true;
        Outside.Pick = (kind, types) => { _outside.Add("pick " + kind); return kind == "folder" ? [dir] : kind == "save" ? [Path.Combine(dir, $"saved{++saved}.txt")] : types.Any(x => x.Contains("dll")) ? [] : types is [".xml", "*"] ? [session] : types.Any(x => x.Contains("xml")) ? [File.Exists(theme) ? theme : session] : [Path.Combine(dir, "last.txt")]; };
        var report = new List<string>(); int ran = 0; var logFile = Path.Combine(AppPaths.Config, "bracepad.log");
        try
        {
            foreach (var (path, id) in MainWindow.AllMenuCommands().DistinctBy(c => c.Id))
            {
                if (Environment.GetEnvironmentVariable("CARET_UIONLY") is { Length: > 0 } only && !only.Split(',').Any(r => r.Split('-') is var x && id >= int.Parse(x[0]) && id <= int.Parse(x[^1]))) { ran++; continue; }
                if (Elsewhere.Contains(id)) { report.Add($"elsewhere\t{id}\t{path}"); continue; }
                File.AppendAllText(Path.Combine(_dir, "progress.txt"), $"{DateTime.Now:HH:mm:ss}   {id} {path}  [{Mem()}]\n"); long log = File.Exists(logFile) ? new FileInfo(logFile).Length : 0; string? effect = null; bool enabled = false, stuck = false;
                for (int sc = 0; sc < 4 && effect == null && !stuck; sc++)
                {
                    await Fresh(sc); await Prepare(id); if (!M.IsEnabled(id)) continue; enabled = true; var before = State(); var opened = await Drive(id); if (opened == null) { stuck = true; break; }
                    var after = State(); if (opened.Count > 0) effect = string.Join(", ", opened); else if (after != before) { var a = before.Split("\n"); effect = after.Split("\n").Where((x, i) => i >= a.Length || a[i] != x).Select(x => x.Split(' ')[0]).FirstOrDefault() ?? "changed"; }
                    if (M.CheckStates() != "" && (after.Contains("\nticks ") && M.CheckStates().Split(',').Contains(id.ToString())) && !before.Split("\nticks ")[1].Split('\n')[0].Split(',').Contains(id.ToString())) await Drive(id);   // switch a toggle back off
                }
                if (id == CommandId.StartRecording) await M.ExecuteAsync(CommandId.StopRecording); ran++; bool failed = File.Exists(logFile) && new FileInfo(logFile).Length > log;
                var verdict = stuck ? "STUCK" : failed ? "ERROR" : !enabled ? "DISABLED" : effect == null ? "NOTHING" : "ok"; if (verdict == "ok") _ok++; else { _bad++; _log.AppendLine($"{verdict} {id} {path}"); } report.Add($"{verdict}\t{id}\t{path}\t{effect}"); SoFar();
            }
        }
        finally { File.WriteAllLines(Path.Combine(_dir, "commands.txt"), report); Outside.Log = null; Outside.Pick = null; Outside.Clipboard = null; App.Settings.MuteSounds = mute; }
        Eq("commands run", ran > 450, true); await Fresh2(); async Task Fresh2() { foreach (var d in M.AllDocs) d.Dirty = d.ForceDirty = d.EncodingChanged = false; await M.ExecuteAsync(CommandId.CloseAll); }
    }
}
