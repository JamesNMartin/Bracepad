using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Caret.Core;
using Microsoft.UI.Xaml.Controls;
using static Caret.Core.Sci;
namespace Caret;

public sealed partial class MainWindow
{
    // ---- macros ------------------------------------------------------------------------------------------------
    bool _recording; int _suppressRecord; List<MacroStep> _macro = []; public bool IsPlayingMacro { get; private set; } public List<MacroStep> CurrentMacro => _macro;
    void RegisterTools()
    {
        On(CommandId.StartRecording, () => { _macro = []; _recording = true; foreach (var v in Views) v.Ed.Send(SCI_STARTRECORD); Flash("Recording. Stop from the Macro menu or the toolbar."); }, null, () => !_recording && !Doc.ReadOnly); On(CommandId.StopRecording, () => { _recording = false; foreach (var v in Views) v.Ed.Send(SCI_STOPRECORD); Flash($"Recorded {_macro.Count} step{(_macro.Count == 1 ? "" : "s")}."); }, null, () => _recording);
        On(CommandId.PlayMacro, () => PlayMacro(_macro), null, () => !_recording && _macro.Count > 0 && !Doc.ReadOnly); On(CommandId.SaveMacro, async () => { if (await ShortcutWindow.AskAsync(this, "Save macro", "", default) is { } r) { App.Keys.Macros.Add(new() { Name = r.name, Key = r.key, Steps = [.. _macro] }); App.SaveKeys(); RebuildMenu(); } }, null, () => !_recording && _macro.Count > 0); On(CommandId.RepeatMacro, MultiMacroAsync, null, () => !_recording && (_macro.Count > 0 || App.Keys.Macros.Count > 0));
        On(CommandId.Run, () => new RunWindow(this).Show()); On(CommandId.CheckShortcutsFile, async () => { if (!File.Exists(AppPaths.Shortcuts)) { await InfoAsync("shortcuts.xml", "The file doesn't exist yet; the default shortcuts are in use."); return; } try { new ShortcutMap(File.ReadAllText(System.IO.Path.Combine(AppPaths.Data, "keys.json"))).Load(AppPaths.Shortcuts); await InfoAsync("shortcuts.xml", "The file is valid."); } catch (Exception e) when (e is System.Xml.XmlException or FormatException) { await InfoAsync("shortcuts.xml", "The file is not valid.\n\n" + e.Message); } });
        foreach (var (algo, g, f, c) in new[] { ("MD5", CommandId.Md5Text, CommandId.Md5Files, CommandId.Md5Copy), ("SHA-1", CommandId.Sha1Text, CommandId.Sha1Files, CommandId.Sha1Copy), ("SHA-256", CommandId.Sha256Text, CommandId.Sha256Files, CommandId.Sha256Copy), ("SHA-512", CommandId.Sha512Text, CommandId.Sha512Files, CommandId.Sha512Copy) })
        { On(g, () => new HashWindow(this, algo, false).Show()); On(f, () => new HashWindow(this, algo, true).Show()); On(c, () => Clip(TextOps.Hash(algo, Ed.RangeBytes(Ed.SelStart, Ed.SelEnd))), null, () => Ed.HasSelection); }
        On(CommandId.Preferences, () => new PreferencesWindow(this).Show()); On(CommandId.StyleSettings, () => new StyleWindow(this).Show()); On(CommandId.Shortcuts, () => new ShortcutWindow(this, 0).Show()); On(CommandId.EditMacros, () => new ShortcutWindow(this, 1).Show()); On(CommandId.EditRunCommands, () => new ShortcutWindow(this, 2).Show());
        On(CommandId.EditContextMenu, async () => { if (!File.Exists(AppPaths.ContextMenu)) File.WriteAllText(AppPaths.ContextMenu, DefaultContextMenu.Trim()); await OpenAsync([AppPaths.ContextMenu]); Flash("Save this file to change the right-click menu."); }); On(CommandId.ImportPlugin, ImportPluginAsync); On(CommandId.ImportTheme, async () => { int n = 0; foreach (var f in await PickOpenAsync(true, [".xml"])) try { if (new ThemeFile(f, "x").Globals.Count == 0) throw new InvalidDataException($"{System.IO.Path.GetFileName(f)} is not a theme."); Directory.CreateDirectory(AppPaths.Themes); var to = System.IO.Path.Combine(AppPaths.Themes, System.IO.Path.GetFileName(f)); if (File.Exists(to) && !await ConfirmAsync("Import", $"Replace the existing theme \"{System.IO.Path.GetFileNameWithoutExtension(f)}\"?", "Replace")) continue; File.Copy(f, to, true); n++; } catch (Exception e) when (e is IOException or System.Xml.XmlException or InvalidDataException) { await InfoAsync("Import", e.Message); } if (n > 0) { App.Themes.Reload(); Flash($"{n} theme{(n == 1 ? "" : "s")} imported. Choose it in Settings › Styles and themes."); } });
        On(CommandId.PluginFolder, () => { Directory.CreateDirectory(AppPaths.Plugins); Shell("explorer.exe", $"\"{AppPaths.Plugins}\""); }); On(CommandId.ManagePlugins, () => new PluginWindow(this).Show());
        On(CommandId.DefineLanguage, () => new UdlWindow(this).Show()); On(CommandId.LanguageFolder, () => { Directory.CreateDirectory(AppPaths.Udls); Shell("explorer.exe", $"\"{AppPaths.Udls}\""); }); On(CommandId.LanguageCollection, () => OpenUrl("https://github.com/notepad-plus-plus/userDefinedLanguages"));
        On(CommandId.CommandLineHelp, () => InfoAsync("Command line arguments", CommandLine.HelpText)); On(CommandId.ProjectSite, () => OpenUrl("https://github.com/JamesNMartin/Bracepad"));
        On(CommandId.CheckForUpdate, () => CheckUpdateAsync(false)); On(CommandId.UpdateProxy, async () => { if (await PromptAsync("Updater proxy", "Proxy address, such as http://proxy:8080 (empty for none)", S.UpdateProxy, "OK", v => v == "" || Uri.TryCreate(v, UriKind.Absolute, out var u) && u.Scheme is "http" or "https" && v != "" ? null : "Enter an http or https address.") is { } p) { S.UpdateProxy = p; App.SaveSettings(); } }); On(CommandId.DebugInfo, async () => { var t = DebugInfo(); if (await DialogAsync("Debug info", t, "Copy", null, "Close") == ContentDialogResult.Primary) Clip(t); }); On(CommandId.About, AboutAsync);
    }
    string DebugInfo() => $"Bracepad {Version} ({RuntimeInformation.ProcessArchitecture})\nPath: {Environment.ProcessPath}\nCommand line: {string.Join(' ', Environment.GetCommandLineArgs().Skip(1))}\nAdministrator: {(IsAdmin ? "ON" : "OFF")}\nPortable mode: {(AppPaths.Portable ? "ON" : "OFF")}\nSettings folder: {AppPaths.Config}\nPeriodic backup: {(S.SnapshotBackup ? "ON" : "OFF")}\nTheme: {(IsDark ? "Dark" : "Light")}, backdrop {S.Backdrop}\nEditor theme: {App.Themes.CurrentName}\nScintilla: {ScintillaVersion}\n.NET: {RuntimeInformation.FrameworkDescription}\nOS: {RuntimeInformation.OSDescription}\nANSI code page: {Encodings.SystemAnsi.CodePage}\nPlugins:{(_plugins.Count == 0 ? " none" : string.Concat(_plugins.Select(p => $"\n    {p.Plugin.Name} ({p.Version})")))}";
    public static string Version => typeof(App).Assembly.GetName().Version!.ToString(3); static string ScintillaVersion => "5.6.3 (WinUIEdit)";
    Task AboutAsync() => InfoAsync("About Bracepad", $"Bracepad {Version}\nBuilt on .NET {Environment.Version} and WinUI 3.\n\nA text and source code editor for Windows. NOTICE.md in the program's folder names everything it builds on. Editing is done by Scintilla and Lexilla by Neil Hodgson, through the WinUIEdit control by Breece Walker.\n\nBracepad is free software under the GNU General Public License, version 3 or later. It comes with no warranty. Bracepad is not affiliated with the Notepad++ project.");

    public unsafe void RecordMacro(int msg, long w, long l) { if (!_recording || _suppressRecord > 0) return; if (MacroRules.Text.Contains(msg) && l != 0) { var s = msg is SCI_ADDTEXT or SCI_APPENDTEXT ? Encoding.UTF8.GetString((byte*)l, (int)w) : Marshal.PtrToStringUTF8((nint)l) ?? ""; if (msg == SCI_REPLACESEL && _macro.Count > 0 && _macro[^1] is { Message: SCI_REPLACESEL } p && p.SParam.Length < 200 && s.Length < 3) _macro[^1] = p with { SParam = p.SParam + s }; else _macro.Add(new(1, msg, w, 0, s)); } else _macro.Add(new(0, msg, w, l, "")); }
    public void RecordSearch(IEnumerable<MacroStep> s) { if (_recording) _macro.AddRange(s); }
    public void WithoutRecording(Action a) { _suppressRecord++; try { a(); } finally { _suppressRecord--; } }
    public void PlayMacro(IReadOnlyList<MacroStep> steps) => _ = App.Run(() => PlayAsync(steps));
    async Task PlayAsync(IReadOnlyList<MacroStep> steps)
    {
        if (IsPlayingMacro || Doc.ReadOnly) return; IsPlayingMacro = true; string find = "", repl = ""; int mode = 0, flags = 0, skipped = 0; var bound = App.Keys.Editor.Select(b => b.Msg).ToHashSet(); var d = Doc; Ed.Send(SCI_BEGINUNDOACTION); bool open = true; try
        {
            foreach (var s in steps) if (!MacroRules.Allows(s, bound)) skipped++; else switch (s.Type)
                {
                    case 0: Ed.Send(s.Message, s.WParam, s.LParam); break;
                    case 1: { var b = Encoding.UTF8.GetBytes(s.SParam); if (s.Message is SCI_ADDTEXT or SCI_APPENDTEXT) Ed.SendBytes(s.Message, b.Length, b); else Ed.Send(s.Message, s.Message == SCI_INSERTTEXT ? Math.Clamp(s.WParam, -1, Ed.Length) : s.WParam, s.SParam); break; }
                    case 2: if (Elevated && s.WParam is CommandId.OpenWithDefaultApp or >= 63000 and < 64000) { skipped++; break; } if (s.WParam is > 41000 and < 42000 && open) { Ed.Send(SCI_ENDUNDOACTION); open = false; } if (_cmd.TryGetValue((int)s.WParam, out var c)) await c(); else if (_dynamic.TryGetValue((int)s.WParam, out var dy)) dy(); break;   // file commands may change the document, so the undo group ends first
                    case 3:
                        switch (s.Message)
                        {
                            case 1700: find = repl = ""; mode = flags = 0; break; case 1601: find = s.SParam; break; case 1602: repl = s.SParam; break; case 1625: mode = (int)s.LParam; break; case 1702: flags = (int)s.LParam; break;
                            case 1701:
                                var o = new FindOptions { Find = find, Replace = repl, Mode = (SearchMode)mode, WholeWord = (flags & 1) != 0 && mode != 2, MatchCase = (flags & 2) != 0, DotNewline = (flags & 1024) != 0 }; bool wrap = (flags & 256) != 0, back = (flags & 512) == 0, sel = (flags & 128) != 0;
                                switch (s.LParam) { case 1: Find(o, back, wrap); break; case 1721: Find(o, true, wrap); break; case 1723: Find(o, false, wrap); break; case 1608: ReplaceOne(o, back, wrap); break; case 1609: ReplaceAll(o, sel, wrap, back); break; case 1614: Flash($"Count: {Count(o, sel):N0}"); break; case 1615: MarkAll(o, sel, (flags & 16) != 0, (flags & 4) != 0); break; case 1633: ClearMarks(); break; case 1641: FindAll(o, [Doc], sel); break; case 1636: FindAll(o, AllDocs, false); break; case 1635: foreach (var x in AllDocs.ToList()) ReplaceAllIn(x, o); break; default: Flash("Searches in files are not replayed by macros."); break; }
                                break;
                        }
                        break;
                }
        }
        finally { if (open && AllDocs.Contains(d)) With(d, e => e.Send(SCI_ENDUNDOACTION)); IsPlayingMacro = false; UpdateAll(); if (skipped > 0) Flash($"{skipped} step{(skipped == 1 ? "" : "s")} of the macro can't be played and {(skipped == 1 ? "was" : "were")} skipped.", true); }
    }
    async Task MultiMacroAsync()
    {
        var names = new List<(string, List<MacroStep>)>(); if (_macro.Count > 0) names.Add(("Current recorded macro", _macro)); names.AddRange(App.Keys.Macros.Select(m => (m.Name, m.Steps))); int pick = 0, times = 1, how = 0; if (await DialogAsync("Run a macro multiple times", Ui_.Stack(12, Ui_.Combo("Macro to run", names.Select(n => n.Item1), 0, i => pick = i), Ui_.Radio(null, ["Run this many times", "Run until the end of the file"], 0, i => how = i), Ui_.Num("Times", 1, 1, 9999, v => times = (int)v)), "Run") != ContentDialogResult.Primary) return;
        if (how == 0) { for (int i = 0; i < times; i++) await PlayAsync(names[pick].Item2); return; } for (int i = 0; i < 1_000_000; i++) { int left = Ed.LineCount - Ed.CurLine; long pos = Ed.Pos, len = Ed.Length; await PlayAsync(names[pick].Item2); int now = Ed.LineCount - Ed.CurLine; if (now >= left || Ed.Pos >= Ed.Length || Ed.Pos == pos && Ed.Length == len) break; }   // stops when a run no longer moves closer to the end
    }

    // ---- run ----------------------------------------------------------------------------------------------------
    string? Variable(string name)
    {
        var e = Ed; var d = Doc; var file = d.IsUntitled ? d.UntitledName : System.IO.Path.GetFileName(d.Path); return name switch
        {
            "FULL_CURRENT_PATH" => d.FullName, "CURRENT_DIRECTORY" => d.Directory ?? "", "FILE_NAME" => file, "NAME_PART" => System.IO.Path.GetFileNameWithoutExtension(file), "EXT_PART" => System.IO.Path.GetExtension(file),
            "CURRENT_WORD" => e.HasSelection ? e.Selected : WordAtCaret(), "CURRENT_LINE" => e.CurLine.ToString(), "CURRENT_COLUMN" => e.Send(SCI_GETCOLUMN, e.Pos).ToString(), "CURRENT_LINESTR" => e.LineText(e.CurLine),
            "NPP_DIRECTORY" => AppPaths.Exe.TrimEnd('\\'), "NPP_FULL_FILE_PATH" => Environment.ProcessPath!, _ => null,
        };
    }
    /// <param name="saved">Whether the command comes from the settings, not from what the user just typed.</param>
    public void RunCommandLine(string raw, bool saved = false) => _ = App.Run(() => RunCommandAsync(raw, saved));
    async Task RunCommandAsync(string raw, bool saved)
    {
        RunLine line; try { line = RunLine.Parse(raw, Variable, p => Programs.Find(p, Doc.Directory)); } catch (Exception e) when (e is FormatException or ArgumentException) { await InfoAsync("Run", e.Message); return; }
        if (ProgramFinder.Impostor(line.Program) is { } other) { await InfoAsync("Run", Mistaken(line.Program, other)); return; }
        if (saved && Elevated && !await ConfirmAsync("Run", $"Bracepad runs as administrator, so this command will too:\n\n{line.Program} {line.Arguments}", "Run")) return;
        try { Outside.Start(new ProcessStartInfo(line.Program, line.Arguments) { UseShellExecute = true, WorkingDirectory = Doc.Directory ?? "" }); } catch (Exception e) when (e is System.ComponentModel.Win32Exception or FileNotFoundException) { await InfoAsync("Run", $"{line.Program} {line.Arguments}\n\n{e.Message}"); }
    }

    // ---- notification area ----------------------------------------------------------------------------------------
    Native.SubclassProc? _proc; bool _tray; const uint TrayMsg = 0x8001; Native.NOTIFYICONDATA Nid() => new() { cbSize = Marshal.SizeOf<Native.NOTIFYICONDATA>(), hWnd = Hwnd, uID = 1, uFlags = 7, uCallbackMessage = TrayMsg, hIcon = Native.LoadImageW(0, System.IO.Path.Combine(AppPaths.Exe, "Assets", "caret.ico"), 1, 0, 0, 0x50), szTip = "Bracepad", szInfo = "", szInfoTitle = "" };
    void Hook() { if (_proc != null) return; _proc = (h, m, w, l, _, _) => { if (m == TrayMsg) { long ev = l & 0xFFFF; if (ev is 0x202 or 0x203) DispatcherQueue.TryEnqueue(RestoreFromTray); else if (ev == 0x205) DispatcherQueue.TryEnqueue(TrayMenu); } else if (m == 0x31D) { var cp = _clipboardChanged; if (cp != null) DispatcherQueue.TryEnqueue(() => cp()); } return Native.DefSubclassProc(h, m, w, l); }; Native.SetWindowSubclass(Hwnd, _proc, 1, 0); }
    Action? _clipboardChanged; public void WatchClipboard(Action? a) { Hook(); if (_clipboardChanged == null && a != null) Native.AddClipboardFormatListener(Hwnd); else if (a == null && _clipboardChanged != null) Native.RemoveClipboardFormatListener(Hwnd); _clipboardChanged = a; }
    void MinimizeToTray() { Hook(); if (!_tray) { var n = Nid(); _tray = Native.Shell_NotifyIconW(0, ref n); } if (_tray) AppWindow.Hide(); } void RemoveTray() { if (!_tray) return; var n = Nid(); Native.Shell_NotifyIconW(2, ref n); _tray = false; } void RestoreFromTray() { RemoveTray(); if (Presenter is { State: OverlappedState_ } p) p.Restore(); Show(); } const Microsoft.UI.Windowing.OverlappedPresenterState OverlappedState_ = Microsoft.UI.Windowing.OverlappedPresenterState.Minimized;
    void TrayMenu()
    {
        nint m = Native.CreatePopupMenu(); foreach (var (id, t) in new[] { (1u, "Open Bracepad"), (2u, "New"), (3u, "New and paste"), (4u, "Open…"), (5u, "Find in Files…"), (0u, ""), (6u, "Exit") }) Native.AppendMenuW(m, id == 0 ? 0x800u : 0, id, t); Native.GetCursorPos(out var p); Native.SetForegroundWindow(Hwnd); int r = Native.TrackPopupMenu(m, 0x100, p.X, p.Y, 0, Hwnd, 0); Native.DestroyMenu(m); if (r == 0) return; if (r != 6) RestoreFromTray(); switch (r) { case 2: Execute(CommandId.NewFile); break; case 3: Execute(CommandId.NewFile); Execute(CommandId.Paste); break; case 4: Execute(CommandId.OpenFile); break; case 5: Execute(CommandId.FindInFiles); break; case 6: RestoreFromTray(); Execute(CommandId.Exit); break; }
    }

    // ---- updates, ghost typing ---------------------------------------------------------------------------------------
    /// <summary>The address in Preferences, or the one this copy was built with.</summary>
    static string Feed => S.UpdateFeed != "" ? S.UpdateFeed : OwnFeed;
    static string OwnFeed => System.Reflection.CustomAttributeExtensions.GetCustomAttributes<System.Reflection.AssemblyMetadataAttribute>(typeof(App).Assembly).FirstOrDefault(a => a.Key == "UpdateFeed")?.Value ?? "";
    async Task CheckUpdateAsync(bool quiet)
    {
        if (Feed == "") { if (await DialogAsync("Update Bracepad", "Bracepad has no update feed set, so it can't look for new versions. A feed is a web address that returns JSON such as {\"version\":\"1.2.0\",\"url\":\"https://…\"}.\n\nYou can set one in Preferences › MISC.", "Open Preferences", null, "Close") == ContentDialogResult.Primary) new PreferencesWindow(this, "MISC.").Show(); return; }
        try
        {
            if (!Uri.TryCreate(Feed, UriKind.Absolute, out var feed) || feed.Scheme != "https") throw new InvalidDataException("The update feed has to be an https address.");
            UpdateOffer offer; using (var h = UpdateClient()) offer = UpdateOffer.Read(await h.GetStringAsync(feed), RuntimeInformation.ProcessArchitecture, Feed == OwnFeed ? UpdateOffer.RepositoryOf(Feed) : null);
            if (offer.Version <= System.Version.Parse(Version)) { if (!quiet) await InfoAsync("Update Bracepad", $"Bracepad {Version} is the latest version."); return; }
            var news = $"Bracepad {offer.Version} is available; you have {Version}.";
            // A portable copy, or one built from the source, is not what the setup program would update.
            if (offer.Package is not { } package || AppPaths.Portable || !new Installation().IsAt(AppPaths.Exe)) { if (await ConfirmAsync("Update Bracepad", news + " Open the download page?", "Open")) await OpenUpdatePageAsync(offer.Page); return; }
            switch (await DialogAsync("Update Bracepad", news + "\n\nBracepad can download and install it now. It then closes, asking about unsaved work as usual, and opens again.", "Install", "Open download page"))
            {
                case ContentDialogResult.Primary: await InstallUpdateAsync(offer.Page, package); break;
                case ContentDialogResult.Secondary: await OpenUpdatePageAsync(offer.Page); break;
            }
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or KeyNotFoundException or FormatException or ArgumentException or InvalidDataException or InvalidOperationException) { if (!quiet) await InfoAsync("Update Bracepad", "The update check failed.\n\n" + e.Message); else App.Log(e.Message); }
    }
    static HttpClient UpdateClient() { var h = new HttpClient(new HttpClientHandler { Proxy = S.UpdateProxy != "" ? new System.Net.WebProxy(S.UpdateProxy) : null, UseProxy = true }) { Timeout = TimeSpan.FromSeconds(15) }; h.DefaultRequestHeaders.UserAgent.ParseAdd("Bracepad"); return h; }
    async Task OpenUpdatePageAsync(string url) { if (Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == "https") OpenUrl(url); else await InfoAsync("Update Bracepad", "The feed gave an address that isn't https, so it was not opened."); }

    const string UpdateFolder = "Bracepad-Update-";
    /// <summary>Downloads and checks the setup program, then exits. Setup waits for that, updates this folder and opens Bracepad again.</summary>
    async Task InstallUpdateAsync(string page, UpdatePackage package)
    {
        string? problem = null; DirectoryInfo? folder = null; FileStream? setup = null; bool started = false;
        try
        {
            if (OthersRun()) problem = "Another Bracepad window is open from the same folder. Close it, then choose Update Bracepad again.";
            else
            {
                folder = Directory.CreateTempSubdirectory(UpdateFolder); setup = await DownloadUpdateAsync(package, System.IO.Path.Combine(folder.FullName, package.Name)); if (setup == null) return;   // cancelled
                await ExitAsync(() => { problem = StartUpdate(setup.Name, page); return started = problem == null; });
            }
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException) { problem = e is OperationCanceledException ? "The download took too long." : e.Message; }
        finally { setup?.Dispose(); if (!started && folder != null) try { folder.Delete(true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { App.Log(e.Message); } }
        if (problem == null) return; App.Log("Update: " + problem); if (await ConfirmAsync("Update Bracepad", $"The update was not installed.\n\n{problem}\n\nOpen the download page instead?", "Open")) await OpenUpdatePageAsync(page);
    }
    static bool OthersRun() { try { Installation.ThrowIfRunning(AppPaths.Exe); return false; } catch (IOException) { return true; } }
    /// <summary>Returns the file only when its checksum is right, open so that nothing can change it, or null when the user cancels.</summary>
    async Task<FileStream?> DownloadUpdateAsync(UpdatePackage package, string path)
    {
        using var cancel = new CancellationTokenSource(); var bar = new ProgressBar { Maximum = 1, IsIndeterminate = true, MinWidth = 320 }; Task<FileStream>? work = null;
        // The download starts once the dialog shows, so that it can always close the dialog at its end.
        await DialogAsync("Update Bracepad", Ui_.Stack(12, Ui_.Text($"Downloading {package.Name}…"), bar), null, def: ContentDialogButton.Close, init: d => d.Opened += async (_, _) =>
        {
            var progress = new Progress<double>(v => { bar.IsIndeterminate = false; bar.Value = v; }); work = Task.Run(() => FetchAsync(package, path, progress, cancel.Token)); try { await work; } catch (Exception) { }   // reported below
            d.Hide();
        });
        bool done = work?.IsCompleted == true; cancel.Cancel(); if (work == null) return null; if (done) return await work;
        try { (await work).Dispose(); } catch (Exception e) { App.Log("Update: " + e.Message); } return null;
    }
    static async Task<FileStream> FetchAsync(UpdatePackage package, string path, IProgress<double> progress, CancellationToken cancel)
    {
        using var h = UpdateClient(); var checksum = UpdateOffer.Checksum(await h.GetStringAsync(package.Sums, cancel), package.Name) ?? throw new InvalidDataException($"{System.IO.Path.GetFileName(package.Sums.LocalPath)} has no checksum for {package.Name}.");
        using (var answer = await h.GetAsync(package.Setup, HttpCompletionOption.ResponseHeadersRead, cancel))
        {
            answer.EnsureSuccessStatusCode(); var size = answer.Content.Headers.ContentLength; using var from = await answer.Content.ReadAsStreamAsync(cancel); using var to = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            // The client's own time limit ends with the headers. This one is for each piece.
            using var stalled = CancellationTokenSource.CreateLinkedTokenSource(cancel); var buffer = new byte[1 << 17]; long done = 0; int shown = 0;
            while (true)
            {
                stalled.CancelAfter(TimeSpan.FromSeconds(60)); int n = await from.ReadAsync(buffer, stalled.Token); if (n == 0) break; await to.WriteAsync(buffer.AsMemory(0, n), cancel); done += n;
                if (size > 0 && (int)(done * 100 / size.Value) is var percent && percent != shown) { shown = percent; progress.Report(percent / 100.0); }
            }
        }
        // Checked through the handle that stays open until setup runs, so the file that runs is the file that was checked.
        var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        try { if (!UpdateOffer.Matches(file, checksum)) throw new InvalidDataException($"The checksum of {package.Name} is wrong, so it was not run."); cancel.ThrowIfCancellationRequested(); return file; } catch { file.Dispose(); throw; }
    }
    /// <summary>Returns what went wrong, or null.</summary>
    static string? StartUpdate(string setup, string page)
    {
        if (OthersRun()) return "Another Bracepad window was opened from the same folder. Close it, then choose Update Bracepad again.";
        var start = new ProcessStartInfo(setup) { WorkingDirectory = System.IO.Path.GetDirectoryName(setup) }; foreach (var a in new[] { "--silent", "--folder", System.IO.Path.TrimEndingDirectorySeparator(AppPaths.Exe), "--update", Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture), "--page", page }) start.ArgumentList.Add(a);
        if (App.Args.SettingsDir is { } settings) start.ArgumentList.Add("-settingsDir=" + settings);
        try { Outside.Start(start)?.Dispose(); return null; } catch (System.ComponentModel.Win32Exception e) { return e.Message; }
    }
    /// <summary>A setup program can't delete itself, so the next start does. One in use stays.</summary>
    static void DeleteOldUpdates()
    {
        Thread.Sleep(15000);   // after an update, setup ends a moment later than Bracepad starts
        try { foreach (var d in Directory.GetDirectories(System.IO.Path.GetTempPath(), UpdateFolder + "*")) try { Directory.Delete(d, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
    void GhostType(CommandLine a)
    {
        string? t = a.GhostText ?? a.GhostUdl; if (a.GhostFile != null) { if (!File.Exists(a.GhostFile)) return; t = File.ReadAllText(a.GhostFile); } if (t == null) return; var d = NewDoc(); if (a.Language != null && App.Languages.ByName(a.Language) is { } l) SetLanguage(d, l); int i = 0; var timer = DispatcherQueue.CreateTimer(); timer.Interval = TimeSpan.FromMilliseconds(a.GhostSpeed switch { 1 => 120, 3 => 12, _ => 45 }); timer.Tick += (_, _) => { if (i >= t.Length || !AllDocs.Contains(d)) { timer.Stop(); return; } int n = char.IsHighSurrogate(t[i]) && i + 1 < t.Length ? 2 : 1; var s = t.Substring(i, n); i += n; With(d, e => { var b = Encoding.UTF8.GetBytes(s); e.SendBytes(SCI_ADDTEXT, b.Length, b); e.Send(SCI_SCROLLCARET); }); }; timer.Start();
    }

    // ---- moving from Notepad++ -----------------------------------------------------------------------------
    public async Task ImportNppAsync(CaretWindow over)
    {
        var dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Notepad++"); bool found = File.Exists(System.IO.Path.Combine(dir, "config.xml"));
        var r = await over.DialogAsync("Import from Notepad++", (found ? $"Found Notepad++ settings in {dir}." : "Choose the folder that holds Notepad++'s config.xml.") + "\n\nBracepad's own preferences are replaced where Notepad++ has a matching one. Notepad++'s files are only read.", found ? "Import" : "Choose folder…", found ? "Choose folder…" : null); if (r == ContentDialogResult.None) return;
        if (!found || r == ContentDialogResult.Secondary) { if (await PickFolderAsync() is not { } f) return; dir = f; }
        await over.InfoAsync("Import from Notepad++", ImportNpp(dir)); if (over is PreferencesWindow p && !p.IsClosed) p.Close();
    }
    /// <summary>Imports a Notepad++ settings folder and returns what to tell the user.</summary>
    internal string ImportNpp(string dir)
    {
        try
        {
            var cfg = System.IO.Path.Combine(dir, "config.xml"); if (!File.Exists(cfg)) return "That folder has no config.xml."; var x = System.Xml.Linq.XDocument.Load(cfg); int n = NppImport.Apply(x, S); var files = NppImport.CopyFiles(dir, AppPaths.Config); S.Save(AppPaths.Settings);
            App.LoadKeys(); App.LoadUdls(); App.LoadFunctions(); App.Themes.Reload(); RebuildMenu(); AppearanceChanged(); return $"{n} preferences and {files.Count} file{(files.Count == 1 ? "" : "s")} were imported.";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Xml.XmlException) { return "The import stopped: " + e.Message; }
    }
}
