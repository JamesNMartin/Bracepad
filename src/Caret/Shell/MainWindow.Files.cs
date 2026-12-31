using System.Diagnostics;
using System.Text;
using Caret.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static Caret.Core.Sci;
namespace Caret;

public sealed partial class MainWindow
{
    readonly List<string> _closedStack = [];
    void RegisterFile()
    {
        bool Named() => !Doc.IsUntitled; bool Saveable() => !App.Args.FullReadOnlySavingForbidden;
        On(CommandId.NewFile, () => { NewDoc(); }); On(CommandId.OpenFile, OpenDialogAsync); On(CommandId.ShowInExplorer, () => Shell("explorer.exe", $"/select,\"{Doc.Path}\""), null, Named); On(CommandId.CommandPromptHere, () => ShellIn("cmd.exe", Doc.Directory!), null, Named); On(CommandId.PowerShellHere, () => ShellIn("powershell.exe", Doc.Directory!), null, Named);
        On(CommandId.ParentFolderWorkspace, () => Workspace.Add(Doc.Directory!), null, Named); On(CommandId.OpenWorkspace, async () => { if (await PickFolderAsync() is { } f) Workspace.Add(f); }); On(CommandId.OpenWithDefaultApp, () => OpenBySystemAsync(Doc.Path), null, Named);
        On(CommandId.Reload, async () => { if (Doc.Dirty && !await ConfirmAsync("Reload", "Reload the file from disk and lose the changes made in Bracepad?", "Reload")) return; await ReloadAsync(Doc); }, null, Named);
        On(CommandId.Save, async () => { await SaveAsync(Doc); }, null, () => Saveable() && (Doc.Dirty || Doc.IsUntitled)); On(CommandId.SaveAs, async () => { await SaveAsAsync(Doc); }, null, Saveable); On(CommandId.SaveCopy, () => SaveCopyAsync(Doc), null, Saveable);
        On(CommandId.SaveAll, async () => { var l = AllDocs.Where(d => d.Dirty).ToList(); if (S.ConfirmSaveAll && l.Count > 1 && !await ConfirmAsync("Save All", $"Save {l.Count} modified documents?", "Save all")) return; foreach (var d in l) if (!await SaveAsync(d)) break; }, null, () => Saveable() && AllDocs.Any(d => d.Dirty));
        On(CommandId.RenameFile, () => RenameAsync(Doc)); On(CommandId.CloseFile, async () => { await CloseAsync(Doc, Active); }); On(CommandId.CloseAll, () => CloseManyAsync(AllDocs));
        On(CommandId.CloseOthers, () => CloseManyAsync(AllDocs.Where(d => d != Doc))); On(CommandId.CloseUnpinned, () => CloseManyAsync(AllDocs.Where(d => !d.Pinned))); On(CommandId.CloseLeft, () => CloseManyAsync(Active.Docs.TakeWhile(d => d != Doc), Active)); On(CommandId.CloseRight, () => CloseManyAsync(Active.Docs.SkipWhile(d => d != Doc).Skip(1), Active)); On(CommandId.CloseUnchanged, () => CloseManyAsync(AllDocs.Where(d => !d.Dirty)));
        On(CommandId.RecycleFile, async () => { var d = Doc; if (!await ConfirmAsync("Move to Recycle Bin", $"Move \"{d.Path}\" to the recycle bin and close it?", "Move to Recycle Bin")) return; if (!Native.Recycle(Hwnd, d.Path)) { await InfoAsync("Move to Recycle Bin", "Windows could not move the file. It may be in use or on a drive without a recycle bin."); return; } d.Dirty = d.ForceDirty = d.EncodingChanged = false; RemoveDoc(d); }, null, Named);
        On(CommandId.OpenSession, async () => { if (await PickOpenAsync(false, SessionTypes) is [var f, ..]) await LoadSessionFileAsync(f); }); On(CommandId.SaveSession, async () => { if (await PickSaveAsync("session" + (S.SessionExtension != "" ? "." + S.SessionExtension.TrimStart('.') : ".xml"), null) is { } f) Snapshot(false).Save(f); });
        On(CommandId.Print, () => PrintAsync(true)); On(CommandId.PrintNow, () => PrintAsync(false)); On(CommandId.Exit, () => ExitAsync());
        On(CommandId.ReopenClosed, async () => { while (_closedStack.Count > 0) { var f = _closedStack[^1]; _closedStack.RemoveAt(_closedStack.Count - 1); if (File.Exists(f) && Find(f) == null) { await OpenAsync([f]); return; } } if (S.RecentFiles.FirstOrDefault(f => File.Exists(f) && Find(f) == null) is { } r) await OpenAsync([r]); });
        On(CommandId.OpenAllRecent, () => OpenAsync([.. S.RecentFiles.Take(S.MaxRecentFiles)])); On(CommandId.ClearRecent, () => { S.RecentFiles.Clear(); MenuDirty(); });
        foreach (var (id, enc) in new[] { (CommandId.ReadAnsi, DocEncoding.Ansi), (CommandId.ReadUtf8, DocEncoding.Utf8), (CommandId.ReadUtf8Bom, DocEncoding.Utf8Bom), (CommandId.ReadUtf16BE, new DocEncoding(Uni.Utf16BE)), (CommandId.ReadUtf16LE, new DocEncoding(Uni.Utf16LE)) }) On(id, () => InterpretAsync(enc), () => Doc.Encoding.Kind == enc.Kind);
        foreach (var c in CharacterSets.All) { var enc = new DocEncoding(Uni.CodePage, c.CodePage); On(c.CommandId, () => InterpretAsync(enc), () => Doc.Encoding == enc); }
        foreach (var (id, enc) in new[] { (CommandId.ToAnsi, DocEncoding.Ansi), (CommandId.ToUtf8, DocEncoding.Utf8), (CommandId.ToUtf8Bom, DocEncoding.Utf8Bom), (CommandId.ToUtf16BE, new DocEncoding(Uni.Utf16BE)), (CommandId.ToUtf16LE, new DocEncoding(Uni.Utf16LE)) })
            On(id, async () => { var d = Doc; if (d.Encoding == enc) return; if (enc.Kind == Uni.Ansi && !Encodings.CanEncode(Active.Text().Text, enc) && !await ConfirmAsync("Convert to ANSI", "Some characters do not exist in the ANSI code page and will be replaced by \"?\" when the file is saved.", "Convert")) return; d.Encoding = enc; d.EncodingChanged = true; StateChanged(d); UpdateAll(); });
        foreach (var (id, m) in new[] { (CommandId.EolWindows, EolMode.CrLf), (CommandId.EolUnix, EolMode.Lf), (CommandId.EolMac, EolMode.Cr) }) On(id, () => { Ed.Send(SCI_CONVERTEOLS, (int)m); Ed.Eol = m; Doc.Eol = m; UpdateStatus(); }, null, () => Ed.Eol != m && !Doc.ReadOnly);
        foreach (var l in App.Languages.All.Where(l => l.Command != 0)) On(l.Command, () => SetLanguage(Doc, l), () => Doc.Udl == null && Doc.Lang == l);
        On(CommandId.LanguageCustom, () => { if (App.Udls.FirstOrDefault() is { } u) SetUdl(u.Name); else Execute(CommandId.DefineLanguage); }, () => Doc.Udl != null);
    }

    // ---- small helpers --------------------------------------------------------------------------------
    static void Shell(string exe, string args) => Outside.Start(new ProcessStartInfo(Programs.OfWindows(exe), args) { UseShellExecute = true }); static void ShellIn(string exe, string dir) => Outside.Start(new ProcessStartInfo(Programs.OfWindows(exe)) { UseShellExecute = true, WorkingDirectory = dir });
    /// <summary>Opens a file the way a double click does.</summary>
    public async Task OpenBySystemAsync(string path) { if (ProgramFinder.Impostor(path) is { } other) await InfoAsync("Open", Mistaken(path, other)); else Outside.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
    static string Mistaken(string path, string other) => $"{path} was not opened, because Windows could start \"{System.IO.Path.GetFileName(other)}\" in the same folder instead. If you don't know that file, delete it.";
    public DocBuffer? Find(string path) => AllDocs.FirstOrDefault(d => d.Path.Equals(path, StringComparison.OrdinalIgnoreCase));
    static readonly string[] SessionTypes = [".xml", "*"];
    string? StartDir() { var d = S.DefaultDirectoryMode switch { 1 => S.LastDirectory, 2 => Environment.ExpandEnvironmentVariables(S.DefaultDirectory), _ => Active.Current?.Directory ?? S.LastDirectory }; return Directory.Exists(d) ? d : null; }
    public async Task<string[]> PickOpenAsync(bool multi, string[]? types = null)
    {
        if (Outside.Pick != null) return Outside.Pick("open", types ?? ["*"]);
        var p = new Microsoft.Windows.Storage.Pickers.FileOpenPicker(AppWindow.Id); if (StartDir() is { } sd) p.SuggestedFolder = sd; foreach (var t in types ?? ["*"]) p.FileTypeFilter.Add(t);
        string[] r = multi ? [.. (await p.PickMultipleFilesAsync()).Select(f => f.Path)] : await p.PickSingleFileAsync() is { } o ? [o.Path] : []; if (r.Length > 0) S.LastDirectory = System.IO.Path.GetDirectoryName(r[0]) ?? ""; return r;
    }
    public async Task<string?> PickSaveAsync(string name, DocBuffer? d)
    {
        if (Outside.Pick != null) return Outside.Pick("save", [System.IO.Path.GetExtension(name)]).FirstOrDefault();
        var p = new Microsoft.Windows.Storage.Pickers.FileSavePicker(AppWindow.Id) { SuggestedFileName = System.IO.Path.GetFileName(name) }; if (StartDir() is { } sd) p.SuggestedFolder = sd; var ext = System.IO.Path.GetExtension(name);
        if (d is { Udl: null, IsUntitled: true, Lang.Extensions: [var e0, ..] } && ext == "") { p.DefaultFileExtension = "." + e0; p.FileTypeChoices.Add(d.Lang.Label, [.. d.Lang.Extensions.Select(e => "." + e)]); } else if (ext != "") p.FileTypeChoices.Add(ext.TrimStart('.').ToUpperInvariant() + " file", [ext]); if (ext != ".txt") p.FileTypeChoices.Add("Normal text file", [".txt"]); p.FileTypeChoices.Add("All types", ["."]);
        var r = (await p.PickSaveFileAsync())?.Path; if (r != null) S.LastDirectory = System.IO.Path.GetDirectoryName(r) ?? ""; return r;
    }
    public async Task<string?> PickFolderAsync() { if (Outside.Pick != null) return Outside.Pick("folder", []).FirstOrDefault(); var p = new Microsoft.Windows.Storage.Pickers.FolderPicker(AppWindow.Id); if (StartDir() is { } d) p.SuggestedFolder = d; return (await p.PickSingleFolderAsync())?.Path; }
    void AddRecent(string path) { S.RecentFiles.RemoveAll(f => f.Equals(path, StringComparison.OrdinalIgnoreCase)); if (S.MaxRecentFiles > 0) S.RecentFiles.Insert(0, path); if (S.RecentFiles.Count > 30) S.RecentFiles.RemoveRange(30, S.RecentFiles.Count - 30); MenuDirty(); }

    // ---- new and open ---------------------------------------------------------------------------------
    DocBuffer Blank()
    {
        int n = 1; while (AllDocs.Any(d => d.IsUntitled && d.UntitledName == "new " + n)) n++;
        return new() { UntitledName = "new " + n, Doc = _worker.CreateDocument(default, false), Eol = (EolMode)S.NewEol, Encoding = Enum.TryParse<Uni>(S.NewEncoding, out var u) ? new(u, S.NewCodePage) : DocEncoding.Utf8, Lang = App.Languages.ByName(S.NewLanguage) ?? App.Languages.Normal };
    }
    public DocBuffer NewDoc(string text = "", EditorView? view = null) { var d = Blank(); Insert(d, view ?? Active); if (text != "") { With(d, e => { e.Send(SCI_ADDTEXT, 0, ""); var b = Encoding.UTF8.GetBytes(text); e.SendBytes(SCI_APPENDTEXT, b.Length, b); }); } return d; }
    void Insert(DocBuffer d, EditorView v, bool activate = true) { v.Docs.Add(d); if (v.Docs.Count == 1) ArrangeViews(); v.Tabs.Refresh(true); if (activate || v.Current == null) Activate(d, v); DocsChanged(); }
    async Task OpenDialogAsync() { var f = await PickOpenAsync(true); if (f.Length > 0) await OpenAsync(f); }
    public async Task OpenDroppedAsync(Windows.ApplicationModel.DataTransfer.DataPackageView v)
    {
        var items = (await v.GetStorageItemsAsync()).Select(i => i.Path).Where(p => p != "").ToArray(); if (S.DropFolderAsWorkspace && items.Length > 0 && items.All(Directory.Exists)) { foreach (var f in items) Workspace.Add(f); return; }
        await OpenAsync(items, recursive: true); Native.SetForegroundWindow(Hwnd);
    }
    public async Task<List<DocBuffer>> OpenAsync(string[] paths, bool recursive = false, DocEncoding? enc = null)
    {
        var r = new List<DocBuffer>(); var all = new List<string>();
        foreach (var raw in paths)
        {
            if (Directory.Exists(raw)) all.AddRange(await Task.Run(() => FileSearch.Enumerate(raw, new("*"), true, false).Take(5001).ToList()));
            else if (raw.IndexOfAny(['*', '?']) >= 0) { var dir = System.IO.Path.GetDirectoryName(raw); if (Directory.Exists(dir)) all.AddRange(await Task.Run(() => FileSearch.Enumerate(dir!, new(System.IO.Path.GetFileName(raw)), recursive, false).ToList())); } else all.Add(raw);
        }
        if (all.Count > 200 && !await ConfirmAsync("Open files", $"This opens {(all.Count > 5000 ? "more than 5,000" : all.Count.ToString("N0"))} files. Continue?", "Open")) return r;
        var last = (DocBuffer?)null; foreach (var p in all) if (await OpenOneAsync(p, enc) is { } d) { r.Add(d); last = d; }
        if (last != null) Activate(last, Active.Docs.Contains(last) ? Active : Views.First(v => v.Docs.Contains(last))); return r;
    }
    async Task<DocBuffer?> OpenOneAsync(string path, DocEncoding? enc = null, bool quiet = false, EditorView? into = null)
    {
        try { path = System.IO.Path.GetFullPath(path); } catch (ArgumentException) { if (!quiet) await InfoAsync("Open", $"\"{path}\" is not a valid path."); return null; }
        if (Find(path) is { } open) return open;
        if (!File.Exists(path))
        {
            if (quiet) return null; if (!Directory.Exists(System.IO.Path.GetDirectoryName(path))) { await InfoAsync("Open", $"\"{path}\" cannot be opened: the folder doesn't exist."); return null; } if (!await ConfirmAsync("Create file", $"\"{path}\" doesn't exist. Create it?", "Create")) return null;
            try { File.WriteAllBytes(path, []); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { await InfoAsync("Create file", e.Message); return null; }
        }
        if (!quiet && (S.SessionExtension != "" && path.EndsWith("." + S.SessionExtension.TrimStart('.'), StringComparison.OrdinalIgnoreCase))) { await LoadSessionFileAsync(path); return null; } if (!quiet && S.WorkspaceExtension != "" && path.EndsWith("." + S.WorkspaceExtension.TrimStart('.'), StringComparison.OrdinalIgnoreCase)) { ((ProjectPanel)_panels["Project1"]).Open(path); Dock.Show(_panels["Project1"]); return null; }
        var d = new DocBuffer { Path = path, Lang = App.Languages.Normal }; if (!await LoadInto(d, path, enc, quiet)) return null; if (App.Args.FullReadOnly) d.UserReadOnly = true; var v = into ?? Active;
        // A single untouched "new" tab gives way to the first opened file.
        var ghost = v.Docs is [{ IsUntitled: true, Dirty: false } g] && With(g, e => e.Length) == 0 ? g : null; Insert(d, v, into == null); if (ghost != null) RemoveFrom(ghost, v); S.RecentFiles.RemoveAll(f => f.Equals(path, StringComparison.OrdinalIgnoreCase)); MenuDirty(); NotifyPlugins(p => p.FileOpened(path)); return d;
    }
    static byte[] ReadShared(string path) { using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16, FileOptions.SequentialScan); if (f.Length > Array.MaxLength) throw new IOException("Files larger than 2 GB cannot be opened."); using var m = new MemoryStream((int)f.Length); f.CopyTo(m); return m.Length == m.Capacity ? m.GetBuffer() : m.ToArray(); }
    async Task<bool> LoadInto(DocBuffer d, string from, DocEncoding? forced, bool quiet)
    {
        try
        {
            var fi = new FileInfo(from); long size = fi.Length; if (size > 500L << 20 && !quiet && !await ConfirmAsync("Large file", $"This file is {size / 1048576:N0} MB. Opening it needs several times that much memory. Continue?", "Open")) return false;
            LoadedText Load() => Encodings.Decode(ReadShared(from), S.DetectEncoding, S.OpenAnsiAsUtf8, (EolMode)S.NewEol, forced); var t = size > 8 << 20 ? await Task.Run(Load) : Load();
            d.Large = S.LargeFileRestriction && size > (long)S.LargeFileMb << 20; if (d.Doc != 0) throw new InvalidOperationException(); d.Doc = _worker.CreateDocument(t.Utf8, d.Large); d.Encoding = t.Encoding; d.Eol = t.Eol; Stamp(d);
            if (d.Udl == null) Detect(d, t.Utf8.AsSpan(0, Math.Min(1024, t.Utf8.Length))); return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or OutOfMemoryException or NotSupportedException) { if (!quiet) await InfoAsync("Open", $"\"{from}\" could not be opened.\n\n{e.Message}"); else App.Log($"{from}: {e.Message}"); return false; }
    }
    static void Stamp(DocBuffer d) { if (d.IsUntitled) return; var f = new FileInfo(d.Path); d.Missing = !f.Exists; if (!f.Exists) return; d.DiskTime = f.LastWriteTimeUtc; d.DiskSize = f.Length; d.FileReadOnly = f.IsReadOnly; }
    void Detect(DocBuffer d, ReadOnlySpan<byte> head)
    {
        var ext = System.IO.Path.GetExtension(d.Path).TrimStart('.'); if (ext != "" && App.Udls.Where(u => u.Extensions.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(ext, StringComparer.OrdinalIgnoreCase)).OrderByDescending(u => u.DarkModeTheme == App.Themes.Current.IsDark).FirstOrDefault() is { } udl) { d.Udl = udl; return; }
        d.Lang = App.Languages.ForFile(d.Path, head, x => S.UserExtensions.GetValueOrDefault(x.ToLowerInvariant()) ?? App.Themes.Current.Lexers.FirstOrDefault(l => l.UserExt.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(x, StringComparer.OrdinalIgnoreCase))?.Name);
    }
    public void SetLanguage(DocBuffer d, LanguageInfo l) { d.Lang = l; d.Udl = null; Relang(d); } public void SetUdl(string n) { if (App.Udl(n) is { } u) { Doc.Udl = u; Relang(Doc); } }
    void Relang(DocBuffer d) { d.Prepared = false; foreach (var v in Views) if (v.Current == d) v.Relex(); UpdateAll(); foreach (var p in _panels.Values) p.DocActivated(); }
    /// <summary>Reads the file again as if it were in another encoding.</summary>
    async Task InterpretAsync(DocEncoding enc)
    {
        var d = Doc; if (d.Encoding == enc) return; if (d.IsUntitled) { d.Encoding = enc; if (Ed.Length > 0) d.EncodingChanged = true; StateChanged(d); UpdateAll(); return; } if (d.Dirty && !await ConfirmAsync("Change encoding", "The file has to be read again from disk to interpret it in another encoding. Unsaved changes will be lost.", "Reload")) return; await ReloadAsync(d, enc);
    }
    public async Task ReloadAsync(DocBuffer d, DocEncoding? enc = null, bool toEnd = false)
    {
        LoadedText t; try { t = await Task.Run(() => Encodings.Decode(ReadShared(d.Path), S.DetectEncoding, S.OpenAnsiAsUtf8, d.Eol, enc)); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { await InfoAsync("Reload", e.Message); return; }
        d.Encoding = t.Encoding; d.Eol = t.Eol; d.EncodingChanged = d.ForceDirty = false; bool ro = d.ReadOnly;
        With(d, e =>
        {
            e.ReadOnly = false; long first = e.Send(SCI_GETFIRSTVISIBLELINE), pos = e.Pos, anc = e.Anchor; var s = Encoding.UTF8.GetString(t.Utf8); e.Send(SCI_BEGINUNDOACTION); e.ReplaceRangeMinimal(0, e.Length, s); e.Send(SCI_ENDUNDOACTION); e.Eol = t.Eol; e.Send(SCI_SETSAVEPOINT); e.Send(SCI_SETSEL, Math.Min(anc, e.Length), Math.Min(pos, e.Length)); e.Send(SCI_SETFIRSTVISIBLELINE, first); if (toEnd) { e.Send(SCI_DOCUMENTEND); } e.ReadOnly = ro;
        });
        d.Dirty = false; Stamp(d); StateChanged(d); UpdateAll();
    }

    // ---- save -----------------------------------------------------------------------------------------
    public async Task<bool> SaveAsync(DocBuffer d) => d.IsUntitled ? await SaveAsAsync(d) : await WriteAsync(d, d.Path);
    async Task<bool> SaveAsAsync(DocBuffer d)
    {
        if (await PickSaveAsync(d.IsUntitled ? d.UntitledName : d.Path, d) is not { } p) return false; if (Find(p) is { } o && o != d) { await InfoAsync("Save As", "That file is already open in Bracepad."); return false; }
        if (!await WriteAsync(d, p, true)) return false; return true;
    }
    async Task SaveCopyAsync(DocBuffer d) { if (await PickSaveAsync(d.IsUntitled ? d.UntitledName : System.IO.Path.GetFileNameWithoutExtension(d.Path) + " - Copy" + System.IO.Path.GetExtension(d.Path), d) is not { } p) return; try { await File.WriteAllBytesAsync(p, With(d, e => Encodings.Encode(e.Bytes, d.Encoding))); Flash($"Copy saved as {p}"); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { await InfoAsync("Save a Copy As", e.Message); } }
    async Task<bool> WriteAsync(DocBuffer d, string path, bool rename = false)
    {
        if (App.Args.FullReadOnlySavingForbidden) return false; if (S.TrimOnSave && !d.ReadOnly) With(d, e => TrimLines(e, 0, e.LineCount - 1, true, false));
        if (!d.Encoding.IsUnicode && !Encodings.CanEncode(With(d, e => e.GetText()), d.Encoding))
        {
            var r = await DialogAsync("Some characters cannot be saved", $"The encoding {d.Encoding.DisplayName} has no equivalent for some characters in {d.Name}. They would be saved as \"?\".", "Save as UTF-8", "Save anyway"); if (r == ContentDialogResult.None) return false; if (r == ContentDialogResult.Primary) d.Encoding = DocEncoding.Utf8;
        }
        if (!rename && !d.Missing && File.Exists(path) && File.GetLastWriteTimeUtc(path) != d.DiskTime && d.DiskTime != default && !await ConfirmAsync("File changed on disk", $"\"{path}\" was changed by another program since it was opened. Overwrite it?", "Overwrite")) return false;
        try { var data = With(d, e => Encodings.Encode(e.Bytes, d.Encoding)); if (File.Exists(path)) BackupBeforeSave(path); if (data.Length > 4 << 20) await Task.Run(() => WriteFile(path, data)); else WriteFile(path, data); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (File.Exists(path) && new FileInfo(path).IsReadOnly) { if (await ConfirmAsync("Save", $"\"{path}\" has the read-only attribute. Clear it and save?", "Clear and save")) { File.SetAttributes(path, File.GetAttributes(path) & ~FileAttributes.ReadOnly); d.FileReadOnly = false; return await WriteAsync(d, path, true); } return false; }
            var r = await DialogAsync("Save", $"\"{path}\" could not be saved.\n\n{e.Message}", "Save As…", e is UnauthorizedAccessException && !IsAdmin ? "Restart as administrator" : null); if (r == ContentDialogResult.Primary) return await SaveAsAsync(d); if (r == ContentDialogResult.Secondary) await RestartElevatedAsync(); return false;
        }
        bool newPath = !d.Path.Equals(path, StringComparison.OrdinalIgnoreCase); if (newPath) { bool detect = d.Udl == null && (d.IsUntitled && d.Lang == App.Languages.Normal || !d.IsUntitled && !System.IO.Path.GetExtension(d.Path).Equals(System.IO.Path.GetExtension(path), StringComparison.OrdinalIgnoreCase)); d.Path = path; if (detect) { var head = With(d, e => e.RangeBytes(0, Math.Min(1024, e.Length)).ToArray()); Detect(d, head); Relang(d); } }
        d.EncodingChanged = d.ForceDirty = false; With(d, e => e.Send(SCI_SETSAVEPOINT)); d.Dirty = false; Stamp(d); DropBackup(d); StateChanged(d); if (d == Active.Current) UpdateAll(); if (newPath) DocsChanged(); NotifyPlugins(p => p.FileSaved(path)); foreach (var p in _panels.Values) p.DocActivated();
        if (path.Equals(AppPaths.Shortcuts, StringComparison.OrdinalIgnoreCase)) { App.KeysError = null; App.LoadKeys(); foreach (var v in Views) v.ApplyKeys(); RebuildMenu(); Flash(App.KeysError ?? "Shortcuts reloaded.", App.KeysError != null); } return true;
    }
    static void WriteFile(string path, byte[] data)
    {
        // Overwriting in place keeps ACLs, alternate streams and hard links. The size is fixed last so a full disk can't truncate.
        using var f = new FileStream(path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read); if (data.Length > f.Length) { long old = f.Length; try { f.SetLength(data.Length); } catch { f.SetLength(old); throw; } f.Position = 0; } f.Write(data); f.SetLength(data.Length); f.Flush(true);
    }
    static void BackupBeforeSave(string path)
    {
        if (S.BackupOnSave == 0) return; var dir = S.BackupDirectory != "" ? S.BackupDirectory : System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path)!, S.BackupOnSave == 2 ? "nppBackup" : ""); Directory.CreateDirectory(dir); var n = System.IO.Path.GetFileName(path); File.Copy(path, System.IO.Path.Combine(dir, S.BackupOnSave == 2 ? $"{n}.{DateTime.Now:yyyy-MM-dd_HHmmss}.bak" : n + ".bak"), true);
    }
    async Task RestartElevatedAsync() { await SnapshotNowAsync(true); SaveSession(); try { Outside.Start(new ProcessStartInfo(Environment.ProcessPath!, "-multiInst") { UseShellExecute = true, Verb = "runas" }); } catch (System.ComponentModel.Win32Exception) { return; } S.Save(AppPaths.Settings); Environment.Exit(0); }
    async Task RenameAsync(DocBuffer d)
    {
        var bad = System.IO.Path.GetInvalidFileNameChars(); var n = await PromptAsync("Rename", d.IsUntitled ? "Tab name" : "File name", d.Name, "Rename", s => s.Trim() == "" ? "Enter a name." : s.IndexOfAny(bad) >= 0 ? "A name can't contain \\ / : * ? \" < > |" : null); if (n == null || n == d.Name) return;
        if (d.IsUntitled) { if (AllDocs.Any(x => x != d && x.IsUntitled && x.UntitledName == n)) { await InfoAsync("Rename", "Another tab already has that name."); return; } d.UntitledName = n; d.Renamed = true; }
        else { var to = System.IO.Path.Combine(d.Directory!, n); try { File.Move(d.Path, to); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { await InfoAsync("Rename", e.Message); return; } var old = System.IO.Path.GetExtension(d.Path); d.Path = to; if (d.Udl == null && !old.Equals(System.IO.Path.GetExtension(to), StringComparison.OrdinalIgnoreCase)) { Detect(d, default); Relang(d); } Stamp(d); }
        StateChanged(d); UpdateAll(); DocsChanged();
    }
    void NameFromFirstLine(DocBuffer d, EditorView v) { var t = string.Concat(v.Ed.LineText(0).Trim().Take(64).Where(c => !System.IO.Path.GetInvalidFileNameChars().Contains(c))).Trim(); if (t == "" || t == d.UntitledName || AllDocs.Any(x => x != d && x.IsUntitled && x.UntitledName == t)) return; d.UntitledName = t; v.Tabs.Refresh(); UpdateTitle(); }

    // ---- close ----------------------------------------------------------------------------------------
    async Task<bool> MaySaveAsync(DocBuffer d, bool many = false)
    {
        if (!d.Dirty || d.IsUntitled && With(d, e => e.Length) == 0) return true; foreach (var v in Views) if (v.Docs.Contains(d)) { Activate(d, v); break; }
        var r = await DialogAsync("Save", $"Save \"{d.FullName}\"?", "Save", "Don't save"); return r == ContentDialogResult.Primary ? await SaveAsync(d) : r == ContentDialogResult.Secondary;
    }
    public async Task<bool> CloseAsync(DocBuffer b, EditorView v)
    {
        if (!v.Docs.Contains(b)) return true; if (Other(v).Docs.Contains(b)) { RemoveFrom(b, v); return true; } if (!await MaySaveAsync(b)) return false; bool last = AllDocs.Count() == 1; RemoveDoc(b); if (last && S.ExitOnLastTabClose) await ExitAsync(); return true;
    }
    async Task CloseManyAsync(IEnumerable<DocBuffer> docs, EditorView? only = null)
    {
        var l = docs.ToList(); var dirty = l.Where(d => d.Dirty && !(only != null && Other(only).Docs.Contains(d)) && !(d.IsUntitled && With(d, e => e.Length) == 0)).ToList(); int choice = 0;
        if (dirty.Count > 1)
        {
            var r = await DialogAsync("Save", $"{dirty.Count} documents have unsaved changes:\n\n{string.Join("\n", dirty.Take(12).Select(d => d.Name))}{(dirty.Count > 12 ? "\n…" : "")}", "Save all", "Don't save any"); if (r == ContentDialogResult.None) return; choice = r == ContentDialogResult.Primary ? 1 : 2;
        }
        foreach (var d in l) { if (only != null && Other(only).Docs.Contains(d)) { RemoveFrom(d, only); continue; } if (choice == 1 && d.Dirty) { if (!await SaveAsync(d)) return; } else if (choice == 0 && !await MaySaveAsync(d)) return; RemoveDoc(d); }
    }
    void RemoveFrom(DocBuffer b, EditorView v)
    {
        int i = v.Docs.IndexOf(b); if (i < 0) return; bool cur = v.Current == b; v.Docs.RemoveAt(i); if (cur) { var next = v.Docs.Count > 0 ? v.Docs[Math.Min(i, v.Docs.Count - 1)] : null; v.Attach(next); } bool gone = !AllDocs.Contains(b);
        if (v.Docs.Count == 0) { if (Other(v).Docs.Count > 0) { Active = Other(v); ArrangeViews(); } else if (!_closing) { NewDoc("", Views[0]); Active = Views[0]; ArrangeViews(); } }
        v.Tabs.Refresh(true); if (gone) { if (!b.IsUntitled) { _closedStack.Add(b.Path); if (!_closing) AddRecent(b.Path); } DropBackup(b); _worker.ReleaseDocument(b.Doc); b.Doc = 0; NotifyPlugins(p => p.FileClosed(b.FullName)); } if (!_closing) { UpdateAll(); ActiveChanged(); DocsChanged(); Active.FocusEditor(); }
    }
    void RemoveDoc(DocBuffer b) { foreach (var v in Views) if (v.Docs.Contains(b)) RemoveFrom(b, v); }
    /// <summary>Asks about unsaved work, then ends Bracepad. Just before that, ready may still say no.</summary>
    async Task ExitAsync(Func<bool>? ready = null)
    {
        if (_closing) return; bool keep = S.RememberSession && S.SnapshotBackup && !App.Args.NoSession && App.FirstInstance;
        if (!keep) foreach (var d in AllDocs.ToList()) if (!await MaySaveAsync(d)) return;
        if (keep && !await SnapshotNowAsync(true)) { if (!await ConfirmAsync("Exit", "Unsaved documents could not be backed up. Exit anyway and lose them?", "Exit")) return; }
        if (!await ProjectsMayCloseAsync() || ready?.Invoke() == false) return;
        _closing = true; StopTimers(); if (!App.Args.NoSession && App.FirstInstance) { if (S.RememberSession) SaveSession(); foreach (var d in AllDocs.Where(d => !d.IsUntitled && !S.RememberSession)) S.RecentFiles.Insert(0, d.Path); S.RecentFiles = [.. S.RecentFiles.Distinct(StringComparer.OrdinalIgnoreCase).Take(30)]; }
        S.WorkspaceFolders = [.. Workspace.Roots]; NotifyPlugins(p => p.Shutdown()); RemoveTray(); App.SaveSettings(); foreach (var w in All.ToArray()) if (w != this) w.Close();
        Environment.Exit(0);   // the editor control keeps the process alive after its window closes
    }

    // ---- session and snapshots --------------------------------------------------------------------------
    static int EncodingId(DocEncoding e) => e.Kind switch { Uni.CodePage => e.CodePage, Uni.Ansi => -2, Uni.Utf8Bom => -3, Uni.Utf16BE => -4, Uni.Utf16LE => -5, _ => -1 }; static DocEncoding? FromId(int i) => i switch { > 0 => new(Uni.CodePage, i), -2 => DocEncoding.Ansi, -3 => DocEncoding.Utf8Bom, -4 => new(Uni.Utf16BE), -5 => new(Uni.Utf16LE), _ => null };
    Session Snapshot(bool withBackups)
    {
        var s = new Session { ActiveView = Active.Index, WorkspaceRoots = [.. Workspace.Roots] };
        foreach (var v in Views)
        {
            v.SaveState(); s.ActiveIndex[v.Index] = v.Current == null ? 0 : Math.Max(0, v.Docs.IndexOf(v.Current)); foreach (var d in v.Docs)
            {
                if (!withBackups && d.IsUntitled) continue; if (withBackups && d.IsUntitled && d.BackupPath == null) continue; var st = d.States[v.Index]; var marks = With(d, e => { var l = new List<int>(); for (long m = e.Send(SCI_MARKERNEXT, 0, 1 << Styler.MarkBookmark); m >= 0; m = e.Send(SCI_MARKERNEXT, m + 1, 1 << Styler.MarkBookmark)) l.Add((int)m); return l; });
                s.Views[v.Index].Add(new() { Path = d.FullName, Lang = d.Udl != null ? "udf - " + d.Udl.Name : d.Lang.Name, BackupPath = withBackups && d.Dirty ? d.BackupPath ?? "" : "", Encoding = EncodingId(d.Encoding), FirstLine = st.FirstDocLine, XOffset = st.XOffset, Start = Math.Min(st.Anchor, st.Caret), End = Math.Max(st.Anchor, st.Caret), SelMode = st.Mode, ReadOnly = d.UserReadOnly, Pinned = d.Pinned, Rtl = d.Rtl, Wrap = d.Wrap ?? false, Renamed = d.Renamed, TabColor = d.TabColor, OriginalTime = d.IsUntitled ? 0 : d.DiskTime.ToFileTimeUtc(), Bookmarks = marks, Folds = [.. st.Folds] });
            }
        }
        return s;
    }
    public void SaveSession() { try { Snapshot(true).Save(AppPaths.Session); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { App.Log(e.Message); Flash("The session could not be saved: " + e.Message, true); } }
    bool _snapping;
    async Task<bool> SnapshotNowAsync(bool force = false)
    {
        while (_snapping) await Task.Delay(20); _snapping = true; bool ok = true;
        try
        {
            foreach (var d in AllDocs.ToList())
            {
                bool empty = d.IsUntitled && With(d, e => e.Length) == 0; if (!d.Dirty || empty) { DropBackup(d); continue; } if (d.BackupPath != null && d.BackupVersion == d.Version && File.Exists(d.BackupPath)) continue;
                long ver = d.Version; var data = With(d, e => Encodings.Encode(e.Bytes, d.Encoding.IsUnicode ? d.Encoding : DocEncoding.Utf8Bom)); var p = d.BackupPath ?? System.IO.Path.Combine(AppPaths.Backup, $"{d.Name}@{DateTime.Now:yyyy-MM-dd_HHmmss}_{d.Id}");
                try { await Task.Run(() => AtomicFile.Write(p, t => File.WriteAllBytes(t, data))); d.BackupPath = p; d.BackupVersion = ver; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { App.Log(e.Message); ok = false; }
            }
        }
        finally { _snapping = false; }
        return ok;
    }
    static void DropBackup(DocBuffer d) { if (d.BackupPath == null) return; try { File.Delete(d.BackupPath); } catch (IOException) { } d.BackupPath = null; d.BackupVersion = -1; }
    async Task RestoreAsync(CommandLine a)
    {
        if (App.FirstInstance && S.RememberSession && !a.NoSession && !a.MultiInstance && File.Exists(AppPaths.Session)) try { await RestoreSessionAsync(Session.Load(AppPaths.Session), true); } catch (System.Xml.XmlException e) { File.Copy(AppPaths.Session, AppPaths.Session + ".corrupt", true); Flash("The last session could not be read: " + e.Message, true); }
        if (S.WorkspaceFolders.Count > 0 && Workspace.Roots.Count == 0) foreach (var f in S.WorkspaceFolders.Where(Directory.Exists)) Workspace.AddQuiet(f); if (S.CheckRecentAtLaunch) S.RecentFiles.RemoveAll(f => !File.Exists(f)); if (Views.All(v => v.Docs.Count == 0) && a.Files.Count == 0) NewDoc(); await OpenArgsAsync(a);
    }
    async Task LoadSessionFileAsync(string f) { try { var s = Session.Load(f); if (S.MultiInstance == 1) { Outside.Start(new ProcessStartInfo(Environment.ProcessPath!) { ArgumentList = { "-multiInst", "-nosession", "-openSession", f } }); return; } await RestoreSessionAsync(s, false); } catch (Exception e) when (e is System.Xml.XmlException or IOException) { await InfoAsync("Load session", e.Message); } }
    async Task RestoreSessionAsync(Session s, bool own)
    {
        var missing = new List<string>(); var by = new Dictionary<string, DocBuffer>(StringComparer.OrdinalIgnoreCase);
        foreach (var v in Views)
        {
            DocBuffer? act = null; foreach (var (f, i) in s.Views[v.Index].Select((f, i) => (f, i)))
            {
                if (!by.TryGetValue(f.Path, out var d))
                {
                    bool untitled = !System.IO.Path.IsPathRooted(f.Path), backup = own && Session.Backup(f.BackupPath, AppPaths.Backup) != null; if (!untitled && Find(f.Path) is { } open) d = open; else if (untitled && !backup) continue;
                    else if (!backup && !File.Exists(f.Path)) { missing.Add(f.Path); continue; }
                    else
                    {
                        d = new DocBuffer { Path = untitled ? "" : f.Path, UntitledName = untitled ? f.Path : "", Lang = App.Languages.Normal }; if (!await LoadInto(d, backup ? Session.Backup(f.BackupPath, AppPaths.Backup)! : f.Path, backup ? null : f.Encoding > 0 ? FromId(f.Encoding) : null, true)) { missing.Add(f.Path); continue; }
                        if (backup) { d.BackupPath = Session.Backup(f.BackupPath, AppPaths.Backup); d.BackupVersion = 0; d.ForceDirty = true; if (FromId(f.Encoding) is { } fe) d.Encoding = fe; if (!untitled) { Stamp(d); if (f.OriginalTime != 0) d.DiskTime = DateTime.FromFileTimeUtc(f.OriginalTime); } }
                        if (f.Lang.StartsWith("udf - ")) d.Udl = App.Udl(f.Lang[6..]); else if (App.Languages.ByName(f.Lang) is { } l && !(l == App.Languages.Normal && !untitled)) { d.Lang = l; d.Udl = null; }
                    }
                    d.UserReadOnly = f.ReadOnly; d.Pinned = f.Pinned; d.TabColor = f.TabColor; d.Rtl = f.Rtl; if (f.Wrap) d.Wrap = true; d.Renamed = f.Renamed; by[f.Path] = d; if (f.Bookmarks.Count > 0) With(d, e => { foreach (int m in f.Bookmarks) if (m < e.LineCount) e.Send(SCI_MARKERADD, m, Styler.MarkBookmark); });
                }
                if (v.Docs.Contains(d)) continue; d.States[v.Index].FirstDocLine = f.FirstLine; d.States[v.Index].XOffset = f.XOffset; d.States[v.Index].Anchor = f.Start; d.States[v.Index].Caret = f.End; d.States[v.Index].Mode = f.SelMode == 1 ? 1 : 0; d.States[v.Index].Folds = [.. f.Folds]; d.States[v.Index].Restore = true; v.Docs.Add(d); if (i == s.ActiveIndex[v.Index]) act = d;
            }
            v.Tabs.Refresh(true); if ((act ?? v.Docs.LastOrDefault()) is { } a && v.Current == null) v.Attach(a); else if (act != null) v.Attach(act); v.Tabs.Refresh();
        }
        foreach (var r in s.WorkspaceRoots.Where(Directory.Exists)) Workspace.AddQuiet(r); Active = Views[Math.Clamp(s.ActiveView, 0, 1)]; if (Active.Docs.Count == 0) Active = Other(Active); ArrangeViews(); DocsChanged(); if (Active.Current != null) { UpdateAll(); ActiveChanged(); }
        if (missing.Count > 0) { if (own && !S.RememberInaccessible) return; Flash($"{missing.Count} file{(missing.Count == 1 ? "" : "s")} from the session could not be found: {string.Join(", ", missing.Take(3).Select(System.IO.Path.GetFileName))}", true); }
    }
    public async Task OpenArgsAsync(CommandLine a)
    {
        if (a.Files.Count == 0) return; if (a.FoldersAsWorkspace) { foreach (var f in a.Files.Where(Directory.Exists)) Workspace.Add(f); return; } if (a.OpenSession) { await LoadSessionFileAsync(a.Files[0]); return; }
        foreach (var d in await OpenAsync([.. a.Files], a.Recursive))
        {
            if (a.Udl != null && App.Udl(a.Udl) is { } u) { d.Udl = u; Relang(d); } else if (a.Language != null && (App.Languages.ByName(a.Language == "javascript" ? "javascript.js" : a.Language)) is { } l) SetLanguage(d, l); if (a.ReadOnly) { d.UserReadOnly = true; With(d, e => e.ReadOnly = true); StateChanged(d); } if (a.Monitor) SetMonitoring(d, true);
            if (a.Position >= 0) With(d, e => { e.GoTo(Math.Min(a.Position, e.Length)); }); else if (a.Line > 0 || a.Column > 0) { With(d, e => { int ln = (int)Math.Clamp(a.Line - 1, 0, e.LineCount - 1); e.Send(SCI_ENSUREVISIBLE, ln); e.GoTo(e.Send(SCI_FINDCOLUMN, ln, Math.Max(0, a.Column - 1))); e.Send(SCI_SETFIRSTVISIBLELINE, Math.Max(0, e.Send(SCI_VISIBLEFROMDOCLINE, ln) - e.Send(SCI_LINESONSCREEN) / 2)); }); }
        }
    }

    // ---- timers: snapshots, outside changes, monitoring ---------------------------------------------------
    Microsoft.UI.Dispatching.DispatcherQueueTimer? _snap, _tail;
    void StartTimers()
    {
        _snap = DispatcherQueue.CreateTimer(); _snap.Interval = TimeSpan.FromSeconds(Math.Clamp(S.SnapshotSeconds, 1, 3600)); _snap.Tick += async (_, _) => { if (S.SnapshotBackup && S.RememberSession && App.FirstInstance && !App.Args.NoSession && !_closing) await App.Run(async () => { await SnapshotNowAsync(); if (!_closing) SaveSessionQuiet(); }); }; _snap.Start();
        _tail = DispatcherQueue.CreateTimer(); _tail.Interval = TimeSpan.FromMilliseconds(400); _tail.Tick += (_, _) => { foreach (var d in AllDocs.Where(d => d.Monitoring).ToList()) _ = App.Run(() => TailAsync(d)); }; _tail.Start();
    }
    string _lastSession = ""; void SaveSessionQuiet() { var key = string.Join("|", Views.SelectMany(v => v.Docs.Select(d => $"{v.Index}{d.FullName}{d.BackupPath}{d.Pinned}{d.TabColor}{v.Current == d}"))); if (key == _lastSession) return; _lastSession = key; SaveSession(); }
    void StopTimers() { _snap?.Stop(); _tail?.Stop(); }
    public void TimersChanged() { if (_snap != null) _snap.Interval = TimeSpan.FromSeconds(Math.Clamp(S.SnapshotSeconds, 1, 3600)); }
    void OnWindowActivated() { if (_started && !_closing) _ = App.Run(CheckDiskAsync); } bool _checking;
    async Task CheckDiskAsync()
    {
        if (!S.AutoDetectChanges || _checking || Active.Current == null) return; _checking = true;
        try
        {
            foreach (var d in (S.CheckChangesAllFiles ? AllDocs : [Doc]).Where(d => !d.IsUntitled && !d.Monitoring).ToList())
            {
                var f = new FileInfo(d.Path); if (!f.Exists)
                {
                    if (d.Missing) continue; d.Missing = true; StateChanged(d); if (S.SilentReload) continue; if (!await ConfirmAsync("Keep non-existing file", $"\"{d.Path}\" doesn't exist any more. Keep it in the editor?", "Keep")) { d.Dirty = d.ForceDirty = false; RemoveDoc(d); } else { d.ForceDirty = true; StateChanged(d); } continue;
                }
                if (d.Missing) { d.Missing = false; StateChanged(d); } if (f.IsReadOnly != d.FileReadOnly) { d.FileReadOnly = f.IsReadOnly; With(d, e => e.ReadOnly = d.ReadOnly); StateChanged(d); } if (f.LastWriteTimeUtc == d.DiskTime) continue;
                if (S.SilentReload && !d.Dirty) { await ReloadAsync(d, null, S.ScrollToEndAfterReload); continue; } var seen = f.LastWriteTimeUtc; foreach (var v in Views) if (v.Docs.Contains(d)) { Activate(d, v); break; }
                if (await ConfirmAsync("Reload", $"\"{d.Path}\"\n\nThis file has been changed by another program.{(d.Dirty ? " Reload it and lose the changes made in Bracepad?" : " Reload it?")}", "Reload")) await ReloadAsync(d, null, S.ScrollToEndAfterReload); else { d.DiskTime = seen; d.ForceDirty = true; StateChanged(d); }
            }
        }
        finally { _checking = false; }
    }
    void SetMonitoring(DocBuffer d, bool on) { d.Monitoring = on; With(d, e => { e.ReadOnly = d.ReadOnly; if (on) e.Send(SCI_DOCUMENTEND); }); if (on) _ = App.Run(() => TailAsync(d)); StateChanged(d); UpdateAll(); }
    readonly HashSet<DocBuffer> _tailing = [];
    async Task TailAsync(DocBuffer d)
    {
        var f = new FileInfo(d.Path); if (!f.Exists) { if (!d.Missing) { d.Missing = true; SetMonitoring(d, false); Flash($"{d.Name} was deleted; monitoring stopped."); } return; } if (f.LastWriteTimeUtc == d.DiskTime && f.Length == d.DiskSize || !_tailing.Add(d)) return;
        try
        {
            if (f.Length > d.DiskSize && d.Encoding.Kind is Uni.Utf8 or Uni.Utf8Bom && f.Length > d.DiskSize)
            {
                // Appended text only: read the new tail, up to the last complete character.
                using var s = new FileStream(d.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); s.Position = d.DiskSize; var b = new byte[(int)Math.Min(64 << 20, s.Length - d.DiskSize)]; int n = await s.ReadAsync(b); int cut = n; while (cut > 0 && n - cut < 4 && (b[cut - 1] & 0xC0) == 0x80) cut--; if (cut > 0 && b[cut - 1] >= 0xC0) { int need = b[cut - 1] >= 0xF0 ? 4 : b[cut - 1] >= 0xE0 ? 3 : 2; cut = n - cut + 1 >= need ? n : cut - 1; } else cut = n;
                With(d, e => { e.ReadOnly = false; e.SendBytes(SCI_APPENDTEXT, cut, b.AsSpan(0, cut)); e.Send(SCI_SETSAVEPOINT); e.ReadOnly = true; e.Send(SCI_DOCUMENTEND); }); d.DiskSize += cut; d.DiskTime = f.LastWriteTimeUtc; d.Dirty = false;
            }
            else { await ReloadAsync(d, null, true); With(d, e => e.ReadOnly = true); }
        }
        catch (IOException e) { App.Log(e.Message); }
        finally { _tailing.Remove(d); }
    }

    // ---- tabs ---------------------------------------------------------------------------------------------
    public void TogglePin(DocBuffer b) { b.Pinned = !b.Pinned; foreach (var v in Views) if (v.Docs.Contains(b)) { v.Docs.Remove(b); int n = v.Docs.Count(d => d.Pinned); v.Docs.Insert(n, b); v.Tabs.Refresh(true); } }
    public void DropTab(string data, EditorView to) { var p = data.Split(':'); if (p.Length != 2 || !int.TryParse(p[0], out int vi) || !int.TryParse(p[1], out int id) || vi == to.Index || vi is < 0 or > 1) return; if (Views[vi].Docs.FirstOrDefault(d => d.Id == id) is { } b) MoveTo(b, Views[vi], to, false); }
    void MoveTo(DocBuffer b, EditorView from, EditorView to, bool clone)
    {
        if (from.Current == b) from.SaveState(); var s = b.States[from.Index]; b.States[to.Index] = new() { FirstDocLine = s.FirstDocLine, XOffset = s.XOffset, Anchor = s.Anchor, Caret = s.Caret, Mode = s.Mode, Folds = [.. s.Folds], Restore = true }; if (!to.Docs.Contains(b)) { to.Docs.Add(b); ArrangeViews(); to.Tabs.Refresh(true); }
        if (!clone) { if (from.Docs.Count == 1 && to.Docs.Count >= 1 || from.Docs.Count > 1) RemoveFrom(b, from); } ArrangeViews(); Activate(b, to); UpdateAll(); DocsChanged();
    }

    public async Task MoveToNewInstanceAsync(DocBuffer b, bool copy = false)
    {
        if (b.IsUntitled || b.Dirty) { await InfoAsync("New instance", "Save the document first; only saved files can go to another instance."); return; } var pi = new ProcessStartInfo(Environment.ProcessPath!) { ArgumentList = { "-multiInst", "-nosession", b.Path } }; Outside.Start(pi); if (!copy) RemoveDoc(b);
    }
    public MenuFlyout TabMenu(DocBuffer b, EditorView v)
    {
        var f = new MenuFlyout(); int n = _items.Count; void I(params int[] ids) { foreach (int id in ids) { var m = Leaf(id, ""); m.Text = CommandText(id); f.Items.Add(m); } } void Sep() => f.Items.Add(new MenuFlyoutSeparator()); MenuFlyoutSubItem Sub(string t, params int[] ids) { var s = new MenuFlyoutSubItem { Text = t }; foreach (int id in ids) { var m = Leaf(id, ""); m.Text = CommandText(id); s.Items.Add(m); } f.Items.Add(s); return s; }
        I(CommandId.CloseFile); Sub("Close Multiple Tabs", CommandId.CloseOthers, CommandId.CloseUnpinned, CommandId.CloseLeft, CommandId.CloseRight, CommandId.CloseUnchanged); f.Items.Add(Ui_.Item(b.Pinned ? "Unpin Tab" : "Pin Tab", () => TogglePin(b), "\uE718")); I(CommandId.Save, CommandId.SaveAs); Sub("Open into", CommandId.ShowInExplorer, CommandId.CommandPromptHere, CommandId.PowerShellHere, CommandId.ParentFolderWorkspace, CommandId.OpenWithDefaultApp); I(CommandId.RenameFile, CommandId.RecycleFile, CommandId.Reload, CommandId.Print); Sep(); I(CommandId.ToggleLock, CommandId.ToggleFileAttribute); Sep(); Sub("Copy to Clipboard", CommandId.CopyPath, CommandId.CopyName, CommandId.CopyFolder); Sub("Move Document", CommandId.TabToStart, CommandId.TabToEnd, CommandId.MoveToOtherView, CommandId.CloneToOtherView, CommandId.MoveToNewWindow, CommandId.OpenInNewWindow); Sub("Apply Color to Tab", CommandId.TabColor1, CommandId.TabColor2, CommandId.TabColor3, CommandId.TabColor4, CommandId.TabColor5, CommandId.TabNoColor);
        UpdateMenuState(); _items.RemoveRange(n, _items.Count - n); return f;
    }
}
