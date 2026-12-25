using System.Diagnostics;
using Caret.Core;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static Caret.Core.Cmd;
using static Caret.Core.Sci;
namespace Caret;

public sealed partial class MainWindow
{
    void RegisterView()
    {
        On(IDM_VIEW_ALWAYSONTOP, () => { if (Presenter is { } p) p.IsAlwaysOnTop = !p.IsAlwaysOnTop; }, () => Presenter?.IsAlwaysOnTop == true);
        On(IDM_VIEW_FULLSCREENTOGGLE, () => { _fullScreen = !_fullScreen; Full(_fullScreen); ApplyLayout(); if (_fullScreen) Flash("Press Esc to leave full screen."); }, () => _fullScreen);
        On(IDM_VIEW_POSTIT, () => { _postIt = !_postIt; if (Presenter is { } p) { p.SetBorderAndTitleBar(!_postIt, !_postIt); p.IsAlwaysOnTop = _postIt; } ApplyLayout(); }, () => _postIt); On(IDM_VIEW_DISTRACTIONFREE, () => { DistractionFree = !DistractionFree; Full(DistractionFree); ApplyLayout(); }, () => DistractionFree);
        void Browser(int id, string exe) => On(id, async () => { try { Outside.Start(new ProcessStartInfo(exe, $"\"{Doc.Path}\"") { UseShellExecute = true }); } catch (System.ComponentModel.Win32Exception) { await InfoAsync("View in browser", "That browser is not installed."); } }, null, () => !Doc.IsUntitled); Browser(IDM_VIEW_IN_FIREFOX, "firefox"); Browser(IDM_VIEW_IN_CHROME, "chrome"); Browser(IDM_VIEW_IN_EDGE, "msedge"); Browser(IDM_VIEW_IN_IE, "iexplore");
        void Tog(int id, Func<bool> get, Action<bool> set) => On(id, () => { set(!get()); foreach (var v in Views) v.ApplySettings(); App.SaveSettings(); }, get);
        Tog(IDM_VIEW_TAB_SPACE, () => S.ShowSpaces, v => S.ShowSpaces = v); Tog(IDM_VIEW_EOL, () => S.ShowEol, v => S.ShowEol = v); Tog(IDM_VIEW_NPC, () => S.ShowNpc, v => S.ShowNpc = v); Tog(IDM_VIEW_NPC_CCUNIEOL, () => S.ShowControlChars, v => S.ShowControlChars = v); Tog(IDM_VIEW_ALL_CHARACTERS, () => S.ShowSpaces && S.ShowEol && S.ShowNpc && S.ShowControlChars, v => { S.ShowSpaces = S.ShowEol = S.ShowNpc = v; S.ShowControlChars = true; }); Tog(IDM_VIEW_INDENT_GUIDE, () => S.ShowIndentGuides, v => S.ShowIndentGuides = v); Tog(IDM_VIEW_WRAP_SYMBOL, () => S.ShowWrapSymbol, v => S.ShowWrapSymbol = v);
        On(IDM_VIEW_WRAP, () => { bool v = !(Doc.Wrap ?? S.WordWrap); foreach (var d in AllDocs) d.Wrap = null; S.WordWrap = v; foreach (var x in Views) x.ApplyWrap(); }, () => Doc.Wrap ?? S.WordWrap); On(IDM_VIEW_ZOOMIN, () => { Ed.Send(SCI_ZOOMIN); }); On(IDM_VIEW_ZOOMOUT, () => { Ed.Send(SCI_ZOOMOUT); }); On(IDM_VIEW_ZOOMRESTORE, () => { Ed.Send(SCI_SETZOOM, 0); }); On(IDM_VIEW_ZOOM_SYNC, () => { S.ZoomSync = !S.ZoomSync; Zoomed(Active); }, () => S.ZoomSync);
        On(IDM_VIEW_GOTO_ANOTHER_VIEW, () => { if (Other(Active).Docs.Contains(Doc)) { var b = Doc; RemoveFrom(b, Active); Activate(b, Views.First(v => v.Docs.Contains(b))); } else MoveTo(Doc, Active, Other(Active), false); }, null, () => AllDocs.Count() > 1); On(IDM_VIEW_CLONE_TO_ANOTHER_VIEW, () => MoveTo(Doc, Active, Other(Active), true)); On(IDM_VIEW_GOTO_NEW_INSTANCE, () => MoveToNewInstanceAsync(Doc)); On(IDM_VIEW_LOAD_IN_NEW_INSTANCE, () => MoveToNewInstanceAsync(Doc, true));
        for (int i = 0; i < 9; i++) { int k = i; On(IDM_VIEW_TAB1 + i, () => { if (k < Active.Docs.Count) Activate(Active.Docs[k], Active); }); } On(IDM_VIEW_TAB_START, () => Activate(Active.Docs[0], Active)); On(IDM_VIEW_TAB_END, () => Activate(Active.Docs[^1], Active));
        void Step(int d) { int i = Active.Docs.IndexOf(Doc); Activate(Active.Docs[(i + d + Active.Docs.Count) % Active.Docs.Count], Active); } On(IDM_VIEW_TAB_NEXT, () => Step(1)); On(IDM_VIEW_TAB_PREV, () => Step(-1));
        void Move(Func<int, int> f) { var d = Doc; int i = Active.Docs.IndexOf(d), pins = Active.Docs.Count(x => x.Pinned); Active.Docs.RemoveAt(i); int j = d.Pinned ? Math.Clamp(f(i), 0, pins - 1) : Math.Clamp(f(i), pins, Active.Docs.Count); Active.Docs.Insert(j, d); Active.Tabs.Refresh(true); DocsChanged(); } On(IDM_VIEW_GOTO_START, () => Move(_ => 0)); On(IDM_VIEW_GOTO_END, () => Move(_ => int.MaxValue)); On(IDM_VIEW_TAB_MOVEFORWARD, () => Move(i => i + 1)); On(IDM_VIEW_TAB_MOVEBACKWARD, () => Move(i => i - 1));
        int[] col = [IDM_VIEW_TAB_COLOUR_1, IDM_VIEW_TAB_COLOUR_2, IDM_VIEW_TAB_COLOUR_3, IDM_VIEW_TAB_COLOUR_4, IDM_VIEW_TAB_COLOUR_5]; for (int i = 0; i < 5; i++) { int k = i; On(col[i], () => { Doc.TabColor = k; StateChanged(Doc); }, () => Doc.TabColor == k); } On(IDM_VIEW_TAB_COLOUR_NONE, () => { Doc.TabColor = -1; StateChanged(Doc); });
        On(IDM_VIEW_SWITCHTO_OTHER_VIEW, () => { if (Other(Active) is { Current: { } c } o) Activate(c, o); }, null, () => TwoViews); On(IDM_VIEW_HIDELINES, HideLines);
        On(IDM_VIEW_FOLDALL, () => { Ed.Send(SCI_FOLDALL, SC_FOLDACTION_CONTRACT | SC_FOLDACTION_CONTRACT_EVERY_LEVEL); }); On(IDM_VIEW_UNFOLDALL, () => { Ed.Send(SCI_FOLDALL, SC_FOLDACTION_EXPAND); });
        void Cur(int act) { int l = Ed.CurLine; if ((Ed.Send(SCI_GETFOLDLEVEL, l) & SC_FOLDLEVELHEADERFLAG) == 0) l = (int)Ed.Send(SCI_GETFOLDPARENT, l); if (l >= 0) { Ed.Send(SCI_FOLDLINE, l, S.FoldToggle ? SC_FOLDACTION_TOGGLE : act); if (Ed.Send(SCI_GETFOLDEXPANDED, l) == 0) Ed.GoTo(Ed.LineStart(l)); } } On(IDM_VIEW_FOLD_CURRENT, () => Cur(SC_FOLDACTION_CONTRACT)); On(IDM_VIEW_UNFOLD_CURRENT, () => Cur(SC_FOLDACTION_EXPAND));
        void Level(int lv, int act) { Ed.Send(SCI_COLOURISE, 0, Ed.Length); for (int l = 0, n = Ed.LineCount; l < n; l++) { long f = Ed.Send(SCI_GETFOLDLEVEL, l); if ((f & SC_FOLDLEVELHEADERFLAG) != 0 && (f & SC_FOLDLEVELNUMBERMASK) - SC_FOLDLEVELBASE == lv && (Ed.Send(SCI_GETFOLDEXPANDED, l) != 0) != (act == SC_FOLDACTION_EXPAND)) Ed.Send(SCI_FOLDLINE, l, act); } } for (int i = 0; i < 8; i++) { int k = i; On(IDM_VIEW_FOLD_1 + i, () => Level(k, SC_FOLDACTION_CONTRACT)); On(IDM_VIEW_UNFOLD_1 + i, () => Level(k, SC_FOLDACTION_EXPAND)); }
        On(IDM_VIEW_SUMMARY, SummaryAsync); On(IDM_VIEW_SYNSCROLLV, () => { _syncV = !_syncV; _syncDelta = Other(Active).Ed.Send(SCI_GETFIRSTVISIBLELINE) - Ed.Send(SCI_GETFIRSTVISIBLELINE); }, () => _syncV, () => TwoViews); On(IDM_VIEW_SYNSCROLLH, () => { _syncH = !_syncH; _syncDeltaX = Other(Active).Ed.Send(SCI_GETXOFFSET) - Ed.Send(SCI_GETXOFFSET); }, () => _syncH, () => TwoViews);
        On(IDM_VIEW_MONITORING, async () => { var d = Doc; if (!d.Monitoring && d.Dirty) { await InfoAsync("Monitoring", "Save the document before monitoring it."); return; } SetMonitoring(d, !d.Monitoring); }, () => Doc.Monitoring, () => !Doc.IsUntitled);
        foreach (var (asc, desc, key) in new (int, int, Func<DocBuffer, IComparable>)[] { (IDM_WINDOW_SORT_FN_ASC, IDM_WINDOW_SORT_FN_DSC, d => d.Name.ToLowerInvariant()), (IDM_WINDOW_SORT_FP_ASC, IDM_WINDOW_SORT_FP_DSC, d => d.FullName.ToLowerInvariant()), (IDM_WINDOW_SORT_FT_ASC, IDM_WINDOW_SORT_FT_DSC, d => d.Udl?.Name ?? d.Lang.Short), (IDM_WINDOW_SORT_FS_ASC, IDM_WINDOW_SORT_FS_DSC, d => With(d, e => e.Length)), (IDM_WINDOW_SORT_FD_ASC, IDM_WINDOW_SORT_FD_DSC, d => d.IsUntitled ? DateTime.MaxValue : d.DiskTime) })
        { void Sort(bool down) { var l = down ? Active.Docs.OrderByDescending(key).ToList() : Active.Docs.OrderBy(key).ToList(); Active.Docs.Clear(); Active.Docs.AddRange(l.OrderByDescending(d => d.Pinned)); Active.Tabs.Refresh(true); DocsChanged(); } On(asc, () => Sort(false)); On(desc, () => Sort(true)); }
        On(IDM_WINDOW_WINDOWS, () => new WindowsWindow(this).Show()); On(IDM_WINDOW_MRU_FIRST, () => { var d = Active.Docs.Where(x => x != Doc).MaxBy(x => x.LastActive); if (d != null) Activate(d, Active); });
    }
    void Full(bool on) { if (on) AppWindow.SetPresenter(AppWindowPresenterKind.FullScreen); else { AppWindow.SetPresenter(AppWindowPresenterKind.Overlapped); if (S.Maximized) Presenter?.Maximize(); } }
    void HideLines() { var (a, b) = SelLines(); a = Math.Max(1, a); b = Math.Min(Ed.LineCount - 2, b); if (b < a) { Flash("The first and last lines can't be hidden."); return; } const int M = 1 << Styler.MarkHideBegin | 1 << Styler.MarkHideEnd; for (int l = a; l <= b; l++) if ((Ed.Send(SCI_MARKERGET, l) & M) != 0) { Ed.Send(SCI_MARKERDELETE, l, Styler.MarkHideBegin); Ed.Send(SCI_MARKERDELETE, l, Styler.MarkHideEnd); } Ed.Send(SCI_MARKERADD, a - 1, Styler.MarkHideBegin); Ed.Send(SCI_MARKERADD, b + 1, Styler.MarkHideEnd); Ed.GoTo(Ed.LineStart(a - 1)); foreach (var v in Views) if (v.Current == Doc) v.ReapplyHidden(); }
    public void Unhide(EditorView v, int line)
    {
        var e = v.Ed; long a = line, b; if ((e.Send(SCI_MARKERGET, line) & 1 << Styler.MarkHideBegin) != 0) b = e.Send(SCI_MARKERNEXT, line + 1, 1 << Styler.MarkHideEnd); else { b = line; a = e.Send(SCI_MARKERPREVIOUS, line - 1, 1 << Styler.MarkHideBegin); } if (a >= 0) e.Send(SCI_MARKERDELETE, a, Styler.MarkHideBegin); if (b >= 0) e.Send(SCI_MARKERDELETE, b, Styler.MarkHideEnd); foreach (var x in Views) if (x.Current == v.Current) x.ReapplyHidden();
    }
    Task SummaryAsync()
    {
        var (t, _) = Active.Text(); int words = 0; bool inw = false; long nonBlank = 0, chars = 0; foreach (var r in t.EnumerateRunes()) { if (r.Value is 10 or 13) { inw = false; continue; } chars++; bool ws = System.Text.Rune.IsWhiteSpace(r); if (!ws) nonBlank++; bool w = System.Text.Rune.IsLetterOrDigit(r) || r.Value is '_' or '\''; if (w && !inw) words++; inw = w; }
        long selB = 0, selC = 0; foreach (var (a, b) in Selections()) { selB += b - a; selC += Ed.Send(SCI_COUNTCHARACTERS, a, b); } var d = Doc; string file = d.IsUntitled ? "" : $"Full file path: {d.Path}\nCreated: {File.GetCreationTime(d.Path)}\nModified: {File.GetLastWriteTime(d.Path)}\n\n";
        return InfoAsync("Summary", $"{file}Characters (without line endings): {chars:N0}\nCharacters (without blanks): {nonBlank:N0}\nWords: {words:N0}\nLines: {Ed.LineCount:N0}\nDocument length: {Ed.Length:N0} bytes in UTF-8\n\n{selC:N0} selected characters ({selB:N0} bytes) in {(Ed.HasSelection ? Ed.SelCount : 0)} range{(Ed.HasSelection && Ed.SelCount == 1 ? "" : "s")}");
    }

    // ---- document switcher (Ctrl+Tab) -------------------------------------------------------------------------
    Microsoft.UI.Xaml.Controls.Primitives.Popup? _switch; ListView? _switchList;
    void Switcher(bool back)
    {
        if (_switch != null) { int n = _switchList!.Items.Count; _switchList.SelectedIndex = (_switchList.SelectedIndex + (back ? -1 : 1) + n) % n; _switchList.ScrollIntoView(_switchList.SelectedItem); return; }
        var all = Views.SelectMany(v => v.Docs.Select(d => (v, d))); var l = (S.DocSwitcherMru ? all.OrderByDescending(x => x.d == Doc && x.v == Active).ThenByDescending(x => x.d.LastActive) : all).ToList(); if (l.Count < 2) return; int cur = l.FindIndex(x => x.d == Doc && x.v == Active);
        _switchList = new ListView { MaxHeight = 460, Width = 420, SelectionMode = ListViewSelectionMode.Single, IsItemClickEnabled = true }; foreach (var (v, d) in l) { var r = Ui_.Cols("*,auto", 12, new TextBlock { Text = (d.Dirty ? "● " : "") + d.Name, TextTrimming = TextTrimming.CharacterEllipsis }, Ui_.Styled(d.IsUntitled ? "" : System.IO.Path.GetFileName(d.Directory!), "Subtle")); r.Tag = (v, d); _switchList.Items.Add(r); }
        _switchList.SelectedIndex = (cur + (back ? -1 : 1) + l.Count) % l.Count; var card = new Border { Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["AcrylicInAppFillColorDefaultBrush"], CornerRadius = new(8), Padding = new(8), Child = _switchList, RequestedTheme = Root.RequestedTheme, BorderThickness = new(1), BorderBrush = Ui_.Brush(0x808080, 80) };
        _switch = new() { Child = card, XamlRoot = Root.XamlRoot, HorizontalOffset = (Root.ActualWidth - 438) / 2, VerticalOffset = 120, IsOpen = true }; void Commit() { if (_switch == null) return; var pick = (_switchList.SelectedItem as FrameworkElement)?.Tag; _switch.IsOpen = false; _switch = null; Root.KeyUp -= Up; card.KeyUp -= Up; if (pick is ValueTuple<EditorView, DocBuffer> p) Activate(p.Item2, p.Item1); }
        _switchList.ItemClick += (_, e) => { _switchList.SelectedItem = e.ClickedItem; Commit(); }; void Up(object s, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e) { if (e.Key == Windows.System.VirtualKey.Control) Commit(); } Root.KeyUp += Up; Root.PreviewKeyUp += Once; void Once(object s, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e) { if (e.Key == Windows.System.VirtualKey.Control) { Root.PreviewKeyUp -= Once; Commit(); } } card.KeyUp += Up;
    }

    // ---- editor context menu ----------------------------------------------------------------------------------
    public const string DefaultContextMenu = """
        <?xml version="1.0" encoding="UTF-8"?>
        <!-- The editor's right-click menu. Use id="command id" (see the Shortcut Mapper) or id="0" for a separator; FolderName puts an item in a submenu; ItemNameAs renames it. PluginEntryName and PluginCommandItemName add a plugin command. -->
        <NotepadPlus>
          <ScintillaContextMenu>
            <Item id="42001"/><Item id="42002"/><Item id="42005"/><Item id="42006"/><Item id="42007"/><Item id="42020"/><Item id="0"/>
            <Item FolderName="Style all occurrences of token" id="43022"/><Item FolderName="Style all occurrences of token" id="43024"/><Item FolderName="Style all occurrences of token" id="43026"/><Item FolderName="Style all occurrences of token" id="43028"/><Item FolderName="Style all occurrences of token" id="43030"/>
            <Item FolderName="Style one token" id="43062"/><Item FolderName="Style one token" id="43063"/><Item FolderName="Style one token" id="43064"/><Item FolderName="Style one token" id="43065"/><Item FolderName="Style one token" id="43066"/>
            <Item FolderName="Clear style" id="43023"/><Item FolderName="Clear style" id="43025"/><Item FolderName="Clear style" id="43027"/><Item FolderName="Clear style" id="43029"/><Item FolderName="Clear style" id="43031"/><Item FolderName="Clear style" id="43032"/><Item id="0"/>
            <Item FolderName="On selection" id="42073"/><Item FolderName="On selection" id="42074"/><Item FolderName="On selection" id="42075"/><Item FolderName="On selection" id="42106"/>
            <Item id="42016"/><Item id="42017"/><Item id="0"/><Item id="42022"/><Item id="42023"/><Item id="42047"/><Item id="0"/><Item id="44042"/>
          </ScintillaContextMenu>
        </NotepadPlus>
        """;
    public void ShowEditorMenu(EditorView v, Windows.Foundation.Point p)
    {
        var f = new MenuFlyout(); int n = _items.Count; System.Xml.Linq.XDocument x; try { x = File.Exists(AppPaths.ContextMenu) ? System.Xml.Linq.XDocument.Load(AppPaths.ContextMenu) : System.Xml.Linq.XDocument.Parse(DefaultContextMenu.Trim()); } catch (System.Xml.XmlException e) { Flash("contextMenu.xml: " + e.Message, true); x = System.Xml.Linq.XDocument.Parse(DefaultContextMenu.Trim()); }
        var subs = new Dictionary<string, MenuFlyoutSubItem>(); foreach (var i in x.Descendants("Item"))
        {
            IList<MenuFlyoutItemBase> host = f.Items; if ((string?)i.Attribute("FolderName") is { Length: > 0 } fn) { if (!subs.TryGetValue(fn, out var s)) { subs[fn] = s = new() { Text = fn }; f.Items.Add(s); } host = s.Items; } MenuFlyoutItem? m = null;
            if ((string?)i.Attribute("PluginCommandItemName") is { } pc) { if (_pluginCommands.FirstOrDefault(c => c.Name.Equals(pc, StringComparison.OrdinalIgnoreCase)) is { Run: not null } c) m = Ui_.Item(c.Name, c.Run); } else if ((int?)i.Attribute("id") is { } id) { if (id == 0) { if (host.Count > 0 && host[^1] is not MenuFlyoutSeparator) host.Add(new MenuFlyoutSeparator()); continue; } if (_cmd.ContainsKey(id)) { m = Leaf(id, ""); m.Text = CommandText(id); } }
            if (m == null) continue; if ((string?)i.Attribute("ItemNameAs") is { Length: > 0 } nm) m.Text = nm; host.Add(m);
        }
        UpdateMenuState(); _items.RemoveRange(n, _items.Count - n); f.ShowAt(v.Ed.Control, p);
    }
}
