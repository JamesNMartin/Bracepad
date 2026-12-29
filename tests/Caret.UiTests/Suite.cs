using System.Text;
using Caret;
using Caret.Core;
using Caret.PluginApi;
using static Caret.Core.Cmd;
using static Caret.Core.Sci;
namespace CaretUiTests;

public sealed partial class Suite : ICaretPlugin
{
    public string Name => "UI tests"; public IReadOnlyList<PluginCommand> Commands => []; public void Initialize(ICaretHost host) { }
    static MainWindow M => App.Main; static SciEditor E => App.Main.Ed; readonly StringBuilder _log = new(); int _ok, _bad; string _dir = "";
    public void Ready() { if (Environment.GetEnvironmentVariable("CARET_UISTAGE") is { Length: > 0 } st) { _ = st == "extras" ? Extras() : Restart(st); return; } if (Environment.GetEnvironmentVariable("CARET_UITEST") is { Length: > 0 } f) M.DispatcherQueue.TryEnqueue(async () => { _dir = Path.GetDirectoryName(f)!; try { if (Environment.GetEnvironmentVariable("CARET_UIONLY") is { Length: > 0 }) await Try("some commands", EveryCommand); else await Run(); } catch (Exception e) { _log.AppendLine("CRASH " + e); _bad++; } File.WriteAllText(f, _log + $"{_ok} passed, {_bad} failed\n"); foreach (var d in M.AllDocs) d.Dirty = d.ForceDirty = d.EncodingChanged = false; Environment.Exit(_bad == 0 ? 0 : 1); }); }
    void Eq<T>(string what, T got, T want) { if (EqualityComparer<T>.Default.Equals(got, want)) _ok++; else { _bad++; _log.AppendLine($"FAIL {what}\n  want: {Esc(want)}\n  got:  {Esc(got)}"); } }
    static string Esc(object? o) => (o?.ToString() ?? "null").Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t");
    async Task Try(string n, Func<Task> f) { File.AppendAllText(Path.Combine(_dir, "progress.txt"), $"{DateTime.Now:HH:mm:ss} {n}\n"); try { await f(); } catch (Exception e) { _bad++; _log.AppendLine($"FAIL {n}: {e}"); } SoFar(); }
    /// <summary>Keeps what was found up to now, for a run that never gets to write its result.</summary>
    void SoFar() => File.WriteAllText(Path.Combine(_dir, "sofar.txt"), _log + $"{_ok} passed, {_bad} failed so far\n");
    static void New(string t, string lang = "normal", EolMode eol = EolMode.Lf) { var d = M.NewDoc(); E.Eol = d.Eol = eol; M.SetLanguage(d, App.Languages.ByName(lang)!); var b = Encoding.UTF8.GetBytes(t); E.SendBytes(SCI_ADDTEXT, b.Length, b); E.Send(SCI_EMPTYUNDOBUFFER); E.GoTo(0); }
    async Task Cmd(int id) { await M.ExecuteAsync(id); }
    /// <summary>Text with [ and ] around the selection to start with, then a command, then the expected text.</summary>
    async Task T(string name, int id, string from, string want, string lang = "normal") { await Try(name, async () => { int a = from.IndexOf('['), b = from.IndexOf(']') - 1; if (a >= 0) from = from.Remove(a, 1).Remove(b, 1); New(from, lang); if (a >= 0) E.Select(Encoding.UTF8.GetByteCount(from[..a]), Encoding.UTF8.GetByteCount(from[..b])); await Cmd(id); Eq(name, E.GetText(), want); }); }
    static Task Idle(int ms = 60) => Task.Delay(ms);

    async Task Run()
    {
        foreach (var (p, id) in MainWindow.AllMenuCommands()) if (!M.Commands.ContainsKey(id)) { _bad++; _log.AppendLine($"NO HANDLER {id} {p}"); } else _ok++;
        await T("upper", IDM_EDIT_UPPERCASE, "[aé] b", "AÉ b"); await T("proper", IDM_EDIT_PROPERCASE_FORCE, "[hello WORLD]", "Hello World"); await T("dup line", IDM_EDIT_DUP_LINE, "a\nb", "a\na\nb"); await T("line down", IDM_EDIT_LINE_DOWN, "a\nb\nc", "b\na\nc"); await T("remove dup", IDM_EDIT_REMOVE_ANY_DUP_LINES, "a\nb\na\n", "a\nb\n"); await T("remove empty", IDM_EDIT_REMOVEEMPTYLINES, "a\n\nb\n \n", "a\nb\n \n"); await T("remove blank", IDM_EDIT_REMOVEEMPTYLINESWITHBLANK, "a\n\nb\n \n", "a\nb\n"); await T("join", IDM_EDIT_JOIN_LINES, "[a\nb\nc]", "a b c"); await T("blank above", IDM_EDIT_BLANKLINEABOVECURRENT, "a", "\na"); await T("blank below", IDM_EDIT_BLANKLINEBELOWCURRENT, "a", "a\n");
        await T("sort", IDM_EDIT_SORTLINES_LEXICOGRAPHIC_ASCENDING, "b\nc\na\n", "a\nb\nc\n"); await T("sort int", IDM_EDIT_SORTLINES_INTEGER_DESCENDING, "2\n10\n1", "10\n2\n1"); await T("sort sel", IDM_EDIT_SORTLINES_LEXICOGRAPHIC_ASCENDING, "z\n[c\nb\n]a", "z\nb\nc\na"); await T("reverse", IDM_EDIT_SORTLINES_REVERSE_ORDER, "1\n2\n3", "3\n2\n1");
        await T("trim", IDM_EDIT_TRIMTRAILING, "a  \n\tb\t", "a\n\tb"); await T("trim both", IDM_EDIT_TRIM_BOTH, " a  \n\tb\t", "a\nb"); await T("eol2sp", IDM_EDIT_EOL2WS, "a\nb", "a b"); await T("trim all", IDM_EDIT_TRIMALL, " a \n b ", "a b"); await T("tab2sp", IDM_EDIT_TAB2SW, "\ta\tb", "    a   b"); await T("sp2tab", IDM_EDIT_SW2TAB_LEADING, "    a    b", "\ta    b");
        await T("comment py", IDM_EDIT_BLOCK_COMMENT, "x = 1", "# x = 1", "python"); await T("uncomment py", IDM_EDIT_BLOCK_COMMENT, "# x = 1", "x = 1", "python"); await T("comment set", IDM_EDIT_BLOCK_COMMENT_SET, "[a\n  b]", "// a\n  // b", "cpp"); await T("uncomment set", IDM_EDIT_BLOCK_UNCOMMENT, "[// a\n  // b]", "a\n  b", "cpp"); await T("comment html", IDM_EDIT_BLOCK_COMMENT, "<b>", "<!-- <b> -->", "html"); await T("uncomment html", IDM_EDIT_BLOCK_COMMENT, "<!-- <b> -->", "<b>", "html"); await T("stream", IDM_EDIT_STREAM_COMMENT, "[a b]", "/* a b */", "cpp"); await T("unstream", IDM_EDIT_STREAM_UNCOMMENT, "/* [a b] */", "a b", "cpp"); await T("redact", IDM_EDIT_REDACT_SELECTION, "x[ab]", "x██"); await T("indent", IDM_EDIT_INS_TAB, "[a\nb]", "\ta\n\tb");
        await Try("undo", async () => { New("b\na"); await Cmd(IDM_EDIT_SORTLINES_LEXICOGRAPHIC_ASCENDING); await Cmd(IDM_EDIT_UNDO); Eq("undo", E.GetText(), "b\na"); await Cmd(IDM_EDIT_REDO); Eq("redo", E.GetText(), "a\nb"); });
        await Try("multiselect", async () => { New("ab x ab x ab"); E.Select(0, 2); await Cmd(IDM_EDIT_MULTISELECTALL); Eq("multi all", E.SelCount, 3); E.Select(0, 2); await Cmd(IDM_EDIT_MULTISELECTNEXT); Eq("multi next", E.SelCount, 2); await Cmd(IDM_EDIT_MULTISELECTUNDO); Eq("multi undo", E.SelCount, 1); await Cmd(IDM_EDIT_MULTISELECTNEXT); await Cmd(IDM_EDIT_MULTISELECTSSKIP); Eq("multi skip", E.SelCount, 2); Eq("skip last", E.Send(SCI_GETSELECTIONNSTART, 1), 10L); });
        await Try("begin/end", async () => { New("abc\ndef"); E.GoTo(1); await Cmd(IDM_EDIT_BEGINENDSELECT); E.GoTo(5); await Cmd(IDM_EDIT_BEGINENDSELECT); Eq("begin/end", E.Selected, "bc\nd"); E.GoTo(1); await Cmd(IDM_EDIT_BEGINENDSELECT_COLUMNMODE); E.GoTo(6); await Cmd(IDM_EDIT_BEGINENDSELECT_COLUMNMODE); Eq("begin/end col", E.IsRect, true); });
        await Try("paste shapes", () => { New("ab\ncd\n"); M.Paste("1\n2", Native.Shape.Rectangular); Eq("paste rect", E.GetText(), "1ab\n2cd\n"); New("ab\ncd"); E.GoTo(1); M.Paste("L\n", Native.Shape.Line); Eq("paste line", E.GetText(), "L\nab\ncd"); New("ab\ncd"); E.Select(0, 0); E.Send(SCI_ADDSELECTION, 3, 3); M.Paste("1\n2"); Eq("paste multi", E.GetText(), "1ab\n2cd"); return Task.CompletedTask; });
        await Try("column", () => { New("aaa\nb\nccc"); E.GoTo(2); M.InsertColumn(n => TextOps.NumberSeries(9, 1, 1, 10, false, TextOps.LeadKind.Zeros, n)); Eq("column", E.GetText(), "aa09a\nb 10\ncc11c"); return Task.CompletedTask; });
        await Try("find", async () =>
        {
            New("one two One twenty"); FindOptions O(string f, string r = "", SearchMode m = SearchMode.Normal, bool c = false, bool w = false) => new() { Find = f, Replace = r, Mode = m, MatchCase = c, WholeWord = w };
            Eq("find", M.Find(O("one"), false, true), FindStatus.Found); Eq("find 2", M.Find(O("one"), false, true), FindStatus.Found); Eq("find pos", E.SelStart, 8L); Eq("wrap", M.Find(O("one"), false, true), FindStatus.Wrapped); Eq("nowrap up", M.Find(O("one"), true, false), FindStatus.NotFound); Eq("count", M.Count(O("tw\\w+", "", SearchMode.Regex), false), 2); Eq("bad", M.Find(O("(", "", SearchMode.Regex), false, true), FindStatus.Bad);
            Eq("replace all", M.ReplaceAll(O("(t)w", "$1W", SearchMode.Regex), false), 2); Eq("replaced", E.GetText(), "one tWo One tWenty"); E.GoTo(0); M.ReplaceOne(O("one", "1"), false, true); M.ReplaceOne(O("one", "1"), false, true); Eq("replace one", E.GetText(), "1 tWo One tWenty"); Eq("mark", M.MarkAll(O("tW", c: true), false, true, true), 2); await Cmd(IDM_SEARCH_NEXT_BOOKMARK); New("é x é"); M.Find(O("x"), false, false); Eq("utf8 pos", E.SelStart, 3L); Eq("find all", M.FindAll(O("é"), [M.Doc], false), 2); await Idle(300); Eq("results shown", M.Dock.IsShown(M.Results), true); New("a.b"); Eq("ext", M.ReplaceAll(O(".", "\\n", SearchMode.Extended), false), 1); Eq("ext text", E.GetText(), "a\nb");
        });
        await Try("bookmarks", async () => { New("a\nb\nc\nd"); E.GoTo(2); await Cmd(IDM_SEARCH_TOGGLE_BOOKMARK); E.GoTo(6); await Cmd(IDM_SEARCH_TOGGLE_BOOKMARK); await Cmd(IDM_SEARCH_NEXT_BOOKMARK); Eq("bm next", E.CurLine, 1); await Cmd(IDM_SEARCH_INVERSEMARKS); await Cmd(IDM_SEARCH_DELETEMARKEDLINES); Eq("bm delete", E.GetText(), "b\nd"); });
        await Try("braces", async () => { New("f(a(b)c)", "cpp"); E.GoTo(1); await Cmd(IDM_SEARCH_GOTOMATCHINGBRACE); Eq("brace", E.Pos, 7L); await Cmd(IDM_SEARCH_SELECTMATCHINGBRACES); Eq("brace sel", E.Selected, "a(b)c"); });
        await Try("style token", async () => { New("foo bar foo"); E.GoTo(1); await Cmd(IDM_SEARCH_MARKALLEXT1); Eq("ext1", E.Send(SCI_INDICATORVALUEAT, Styler.IndExt[0], 8) != 0, true); await Cmd(IDM_SEARCH_GONEXTMARKER1); Eq("ext jump", E.SelStart, 8L); await Cmd(IDM_SEARCH_CLEARALLMARKS); Eq("ext clear", E.Send(SCI_INDICATORVALUEAT, Styler.IndExt[0], 8), 0L); });
        await Try("folding", async () => { New("void f()\n{\n  if (a)\n  {\n    b;\n  }\n}\n", "cpp"); E.Send(SCI_COLOURISE, 0, -1); await Cmd(IDM_VIEW_FOLDALL); Eq("fold all", E.Send(SCI_GETLINEVISIBLE, 2), 0L); await Cmd(IDM_VIEW_UNFOLDALL); Eq("unfold all", E.Send(SCI_GETLINEVISIBLE, 4), 1L); await Cmd(IDM_VIEW_FOLD_1 + 1); Eq("fold 2", (E.Send(SCI_GETLINEVISIBLE, 2), E.Send(SCI_GETLINEVISIBLE, 4)), (1L, 0L)); });
        await Try("hide lines", async () => { New("a\nb\nc\nd"); E.Select(2, 5); await Cmd(IDM_VIEW_HIDELINES); Eq("hidden", E.Send(SCI_GETLINEVISIBLE, 1), 0L); M.Unhide(M.Active, 0); Eq("unhidden", E.Send(SCI_GETLINEVISIBLE, 1), 1L); });
        await Try("macro", async () =>
        {
            New(""); await Cmd(IDM_MACRO_STARTRECORDINGMACRO); E.ReplaceSel("x"); E.Send(SCI_NEWLINE); await Cmd(IDM_MACRO_STOPRECORDINGMACRO); Eq("typing merges into one step", string.Join("|", M.CurrentMacro.Select(m => $"{m.Message}:{m.SParam}")), $"{SCI_REPLACESEL}:x\n"); await Cmd(IDM_MACRO_PLAYBACKRECORDEDMACRO); await Idle(); Eq("macro play", E.GetText(), "x\nx\n");
            New("ab\ncd\n"); await Cmd(IDM_MACRO_STARTRECORDINGMACRO); E.Send(SCI_LINEENDEXTEND); await Cmd(IDM_EDIT_UPPERCASE); E.Send(SCI_LINEDOWN); E.Send(SCI_HOME); await Cmd(IDM_MACRO_STOPRECORDINGMACRO); Eq("recorded", E.GetText(), "AB\ncd\n"); Eq("command steps", M.CurrentMacro.Count, 4); await Cmd(IDM_MACRO_PLAYBACKRECORDEDMACRO); await Idle(); Eq("macro play command", E.GetText(), "AB\nCD\n");
        });
        await Try("languages", async () => { foreach (var l in App.Languages.All.Where(l => l.Menu != 0)) { New("a = 1 { } \"x\" # b\n// c\n<a href='x'>\n", l.Name); E.Send(SCI_COLOURISE, 0, -1); Eq("lang " + l.Name, M.Doc.Lang.Name, l.Name); M.Doc.Dirty = false; await M.CloseAsync(M.Doc, M.Active); } });
        await Try("udl", () => { var u = App.Udls.FirstOrDefault(); if (u == null) return Task.CompletedTask; New("# Title\n\nSome **bold** text\n"); M.SetUdl(u.Name); E.Send(SCI_COLOURISE, 0, -1); Eq("udl set", M.Doc.Udl?.Name, u.Name); return Task.CompletedTask; });
        await Try("files", async () =>
        {
            var f = Path.Combine(_dir, "t1.txt"); foreach (var (enc, bytes) in new[] { (DocEncoding.Utf8Bom, "EFBBBFC3A90D0A"), (new DocEncoding(Uni.Utf16LE), "FFFEE9000D000A00"), (new DocEncoding(Uni.Utf16BE), "FEFF00E9000D000A") })
            { File.WriteAllBytes(f, Convert.FromHexString(bytes)); var d = (await M.OpenAsync([f])).Single(); Eq("enc " + enc.DisplayName, d.Encoding, enc); Eq("text", E.GetText(), "é\r\n"); Eq("clean", d.Dirty, false); E.GoTo(0); E.ReplaceSel("x"); await Idle(10); Eq("dirty", d.Dirty, true); await M.SaveAsync(d); Eq("saved clean", d.Dirty, false); Eq("disk", Encoding.UTF8.GetString(Encoding.Convert(enc.ToEncoding(), Encoding.UTF8, File.ReadAllBytes(f)[enc.Bom.Length..])), "xé\r\n"); await M.CloseAsync(d, M.Active); Eq("closed", M.Find(f) == null, true); }
            File.WriteAllText(f, "one\n"); var r = (await M.OpenAsync([f])).Single(); Eq("eol", r.Eol, EolMode.Lf); File.WriteAllText(f, "two\n"); await M.ReloadAsync(r); Eq("reload", E.GetText(), "two\n"); await Cmd(IDM_FORMAT_TODOS); Eq("to crlf", E.GetText(), "two\r\n"); r.Dirty = false; await M.CloseAsync(r, M.Active);
        });
        await Try("views", async () => { New("left"); var d = M.Doc; await Cmd(IDM_VIEW_CLONE_TO_ANOTHER_VIEW); await Idle(100); Eq("two views", M.TwoViews, true); Eq("clone text", M.Views[1].Ed.GetText(), "left"); E.Send(SCI_APPENDTEXT, 1, "!"); Eq("clone sync", M.Views[0].Ed.GetText(), "left!"); await Cmd(IDM_VIEW_SWITCHTO_OTHER_VIEW); await Cmd(IDM_VIEW_SYNSCROLLV); await Cmd(IDM_VIEW_SYNSCROLLV); await M.CloseAsync(d, M.Views[1]); Eq("one view", M.TwoViews, false); });
        foreach (var id in new[] { IDM_VIEW_FILEBROWSER, IDM_VIEW_PROJECT_PANEL_1, IDM_VIEW_DOC_MAP, IDM_VIEW_DOCLIST, IDM_VIEW_FUNC_LIST, IDM_EDIT_CHAR_PANEL, IDM_EDIT_CLIPBOARDHISTORY_PANEL }) await Try("panel " + id, async () => { bool was = M.Dock.Toggled(id); await Cmd(id); await Idle(200); Eq("panel " + id, M.Dock.Toggled(id), !was); await Cmd(id); });
        foreach (var id in new[] { IDM_VIEW_ALL_CHARACTERS, IDM_VIEW_ALL_CHARACTERS, IDM_VIEW_WRAP, IDM_VIEW_WRAP, IDM_VIEW_ZOOMIN, IDM_VIEW_ZOOMRESTORE, IDM_VIEW_FULLSCREENTOGGLE, IDM_VIEW_FULLSCREENTOGGLE, IDM_VIEW_DISTRACTIONFREE, IDM_VIEW_DISTRACTIONFREE, IDM_VIEW_POSTIT, IDM_VIEW_POSTIT, IDM_VIEW_ALWAYSONTOP, IDM_VIEW_ALWAYSONTOP, IDM_VIEW_TAB_NEXT, IDM_VIEW_TAB_MOVEBACKWARD, IDM_VIEW_TAB_COLOUR_1, IDM_WINDOW_SORT_FN_ASC }) await Try("view " + id, async () => { await Cmd(id); await Idle(); _ok++; });
        foreach (var id in new[] { IDM_SEARCH_FIND, IDM_SEARCH_REPLACE, IDM_SEARCH_FINDINFILES, IDM_SEARCH_MARK, IDM_SETTING_PREFERENCE, IDM_LANGSTYLE_CONFIG_DLG, IDM_SETTING_SHORTCUT_MAPPER, IDM_LANG_USER_DLG, IDM_EXECUTE, IDM_TOOL_MD5_GENERATE, IDM_EDIT_COLUMNMODE, IDM_SEARCH_FINDCHARINRANGE, IDM_WINDOW_WINDOWS, IDM_SETTING_PLUGINADM }) await Try("dialog " + id, async () => { int n = CaretWindow.All.Count; New("text"); await Cmd(id); await Idle(350); Eq("dialog " + id, CaretWindow.All.Count > n || id is IDM_SEARCH_REPLACE or IDM_SEARCH_FINDINFILES or IDM_SEARCH_MARK, true); if (id is not (IDM_SEARCH_FIND or IDM_SEARCH_REPLACE or IDM_SEARCH_FINDINFILES)) foreach (var w in CaretWindow.All.Where(w => w != M).ToList()) w.Close(); await Idle(100); });
        await Try("prefs pages", async () => { foreach (var p in PreferencesWindow.PageNames) { var w = new PreferencesWindow(M, p); w.Show(); await Idle(120); w.Close(); _ok++; } });
        foreach (var b in Enum.GetValues<Backdrop>()) foreach (var t in new[] { ThemeMode.Light, ThemeMode.Dark }) await Try($"look {b} {t}", async () => { App.Settings.Backdrop = b; App.Settings.Theme = t; App.Themes.Reload(); M.SettingsApplied(false); await Idle(150); Eq($"theme {b} {t}", App.Themes.Current.IsDark, t == ThemeMode.Dark); });
        await Try("results margin", async () => { M.FindAll(new() { Find = "a" }, [M.Doc], false); foreach (var t in new[] { ThemeMode.Light, ThemeMode.Dark, ThemeMode.Light, ThemeMode.Dark }) { App.Settings.Theme = t; App.Themes.Reload(); M.SettingsApplied(false); await Idle(400); Eq($"no line numbers in results, {t}", M.Results.NumberWidth, 0L); } });
        await Try("themes", async () => { foreach (var n in ThemeService.Names()) { App.Themes.Select(n); M.SettingsApplied(false); await Idle(20); Eq("theme " + n, App.Themes.CurrentName, n); } App.Themes.Select("DarkModeDefault"); });
        await Try("html export", () => { New("int a = 1; // é\n", "cpp"); var r = M.StyledRuns(false); Eq("runs text", string.Concat(r.Select(x => x.Text)), "int a = 1; // é\n"); Eq("runs coloured", r.Select(x => x.Fore).Distinct().Count() > 1, true); using var p = new PrintLayout(); p.Build(Enumerable.Repeat(r, 200).SelectMany(x => x).ToList(), 595, 842, App.Settings, 4, 0, "x.cpp"); Eq("print pages", p.Pages.Count is > 2 and < 8, true); return Task.CompletedTask; });
        await Try("tab preview", () => { New("peek first\npeek second\n"); var d = M.Doc; New("other"); var t = (Microsoft.UI.Xaml.Controls.TextBlock)((Microsoft.UI.Xaml.Controls.Panel)M.Active.Tabs.Peek(d)).Children[1]; Eq("preview text", t.Text.StartsWith("peek first\npeek second"), true); Eq("current stays", E.GetText(), "other"); return Task.CompletedTask; });
        await Try("plugin commands", () => { New("héllo", "normal"); E.Select(0, E.Length); M.PluginCommands.First(c => c.Name == "Base64 Encode with padding").Run!(); Eq("base64", E.GetText(), "aMOpbGxv"); M.PluginCommands.First(c => c.Name == "Base64 Decode").Run!(); Eq("base64 back", E.GetText(), "héllo"); E.Select(0, 1); M.PluginCommands.First(c => c.Name == "ASCII → HEX").Run!(); Eq("hex", E.GetText(), "68éllo"); return Task.CompletedTask; });
        await Try("translations", Translations);
        await Try("print to pdf", async () => { New("int main()\n{\n\treturn 0; // é\n}\n" + string.Concat(Enumerable.Range(1, 120).Select(i => $"int v{i} = {i}; // {new string('x', i)}\n")), "cpp"); var f = Path.Combine(_dir, "print.pdf"); File.Delete(f); await M.PrintNowAsync(M.StyledRuns(false), 4, 0, "sample.cpp", "Microsoft Print to PDF", f); for (int i = 0; i < 40 && !(File.Exists(f) && new FileInfo(f).Length > 0); i++) await Idle(250); Eq("pdf made", File.Exists(f) && new FileInfo(f).Length > 1000, true); });
        await Try("every command", EveryCommand);
        await Try("keys", Keys);
        var log = Path.Combine(AppPaths.Config, "caret.log"); if (File.Exists(log)) { _bad++; _log.AppendLine("LOG\n" + File.ReadAllText(log)); }
    }

    // ---- real key strokes ------------------------------------------------------------------------
    [System.Runtime.InteropServices.DllImport("user32")] static extern nint GetForegroundWindow(); [System.Runtime.InteropServices.DllImport("user32")] static extern void keybd_event(byte vk, byte scan, uint f, nint x);
    /// <summary>Only types while one of Caret's own windows has the focus.</summary>
    static async Task Press(string keys, int wait = 60)
    {
        if (!CaretWindow.All.Any(w => w.Hwnd == GetForegroundWindow())) throw new InvalidOperationException("Caret is not in front; no keys sent.");
        var vk = keys.Split('+').Select(k => (byte)(k switch { "Ctrl" => 0x11, "Shift" => 0x10, "Alt" => 0x12, "Enter" => 0x0D, "Esc" => 0x1B, "Tab" => 9, "Down" => 0x28, "Home" => 0x24, "End" => 0x23, "Back" => 8, "Space" => 0x20, _ when k.Length > 1 && k[0] == 'F' => 0x6F + int.Parse(k[1..]), _ => k[0] })).ToArray();
        foreach (var k in vk) keybd_event(k, 0, 0, 0); foreach (var k in vk.Reverse()) keybd_event(k, 0, 2, 0); await Task.Delay(wait);
    }
    static async Task Type(string s) { foreach (char c in s) await Press(c == ' ' ? "Space" : c == '\n' ? "Enter" : char.IsUpper(c) ? "Shift+" + c : char.ToUpperInvariant(c).ToString(), 25); await Task.Delay(120); }
    async Task Keys()
    {
        foreach (var w in CaretWindow.All.Where(w => w != M).ToList()) w.Close(); New("", "normal"); M.Activate(); M.Active.FocusEditor(); await Idle(500);
        if (GetForegroundWindow() != M.Hwnd) { _log.AppendLine("SKIPPED keys: Windows did not bring Caret to the front"); return; }
        App.Settings.AutoComplete = false; await Type("one two\nThree"); Eq("typing", E.GetText(), "one two\nThree"); await Press("Ctrl+D"); Eq("Ctrl+D", E.GetText(), "one two\nThree\nThree"); await Press("Ctrl+Shift+U"); await Press("Ctrl+Z"); Eq("Ctrl+Z", E.GetText(), "one two\nThree"); await Press("Ctrl+A"); await Press("Ctrl+U"); Eq("Ctrl+U", E.GetText(), "one two\nthree"); await Press("End"); await Press("Tab"); Eq("Tab key", E.GetText(), "one two\nthree\t"); await Press("Back");
        int n = CaretWindow.All.Count; await Press("Ctrl+F", 700); Eq("Ctrl+F opens Find", CaretWindow.All.Count, n + 1); await Press("Esc", 300); Eq("Esc closes Find", CaretWindow.All.Count, n); await Idle(300);
        int docs = M.AllDocs.Count(); await Press("Ctrl+N", 300); Eq("Ctrl+N", M.AllDocs.Count(), docs + 1); await Press("Ctrl+W", 300); Eq("Ctrl+W", M.AllDocs.Count(), docs);
        New(string.Concat(Enumerable.Range(1, 200).Select(i => $"line {i}\n"))); await Idle(400); Eq("scroll bar is at the top with the text", (E.Send(SCI_GETFIRSTVISIBLELINE), (long)(E.VBar?.Value ?? -1)), (0L, 0L));
        E.GoTo(E.Length); await Idle(300); Eq("scroll bar follows to the end", (long)E.VBar!.Value, E.Send(SCI_GETFIRSTVISIBLELINE)); Eq("scroll bar moved", E.VBar.Value > 50, true);
        App.Settings.AutoComplete = true; New("", "cpp"); M.Active.FocusEditor(); await Idle(200); await Type("continu"); Eq("completion shows", E.Send(SCI_AUTOCACTIVE), 1L); await Press("Tab", 150); Eq("completion inserts", E.GetText(), "continue");
        New("if (a) {", "cpp"); M.Active.FocusEditor(); await Idle(200); await Press("End"); await Press("Enter", 120); Eq("auto-indent", E.GetText(), "if (a) {\n\t");
    }

    // ---- close and start again -------------------------------------------------------------------
    /// <summary>"write" leaves unsaved work and exits the normal way; "read" checks that it is back, then waits for a file from a second process.</summary>
    async Task Restart(string stage)
    {
        var f = Environment.GetEnvironmentVariable("CARET_UIOUT")!; _dir = Path.GetDirectoryName(f)!; var file = Path.Combine(_dir, "kept.py"); await Task.Delay(700);
        try
        {
            if (stage == "write") { File.WriteAllText(file, "a = 1\nb = 2\nc = 3\n"); await M.OpenAsync([file]); E.GoTo(6); await Cmd(IDM_SEARCH_TOGGLE_BOOKMARK); E.ReplaceSel("# edited "); M.NewDoc(); E.ReplaceSel("never saved é"); File.WriteAllText(f, "written\n"); await Cmd(IDM_FILE_EXIT); return; }
            var un = M.AllDocs.FirstOrDefault(d => d.IsUntitled && M.With(d, e => e.GetText()) == "never saved é"); Eq("unsaved tab is back", un != null, true); Eq("still marked unsaved", un?.Dirty, true); var k = M.Find(file); Eq("file is back", k != null, true);
            if (k != null) { Eq("unsaved edit is back", M.With(k, e => e.GetText()), "a = 1\n# edited b = 2\nc = 3\n"); Eq("disk untouched", File.ReadAllText(file), "a = 1\nb = 2\nc = 3\n"); Eq("language", k.Lang.Name, "python"); M.Activate(k, M.Active); await Idle(200); Eq("caret", E.CurLine, 1); Eq("bookmark", E.Send(SCI_MARKERNEXT, 0, 1 << Styler.MarkBookmark), 1L); }
            File.WriteAllText(Path.Combine(_dir, "ready"), ""); var second = Path.Combine(_dir, "second.txt"); for (int i = 0; i < 60 && M.Find(second) == null; i++) await Idle(250); Eq("second process hands its file over", M.Find(second) != null, true); if (M.Find(second) != null) Eq("and its line", E.CurLine, 2);
        }
        catch (Exception e) { _bad++; _log.AppendLine("CRASH " + e); }
        File.WriteAllText(f, _log + $"{_ok} passed, {_bad} failed (restart)\n"); Environment.Exit(_bad == 0 ? 0 : 1);
    }
}
