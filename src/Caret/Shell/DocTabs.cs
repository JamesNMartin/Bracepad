using Caret.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;
namespace Caret;

/// <summary>The document tabs of one view: a TabView, or a wrapping / vertical list for those two layouts.</summary>
public sealed partial class DocTabs : Grid
{
    const string DragFormat = "caret/document";
    readonly EditorView _view; TabView? _tabs; GridView? _wrap; ListView? _list; bool _sync; static AppSettings S => App.Settings;
    public DocTabs(EditorView v) { _view = v; Rebuild(); }
    public bool Vertical => _list != null;

    public void Rebuild()
    {
        if (_tabs != null) { foreach (var t in _tabs.TabItems) Retire(t); Retire(_tabs); } Children.Clear(); _tabs = null; _wrap = null; _list = null;
        if (S.TabsVertical || S.TabsMultiLine)
        {
            ListViewBase l = S.TabsVertical ? _list = new ListView { Width = 200 } : _wrap = new GridView { MaxHeight = 140 };
            l.SelectionMode = ListViewSelectionMode.Single; l.CanReorderItems = l.CanDragItems = l.AllowDrop = !S.LockTabs; l.Padding = new(4);
            l.SelectionChanged += (_, _) => Picked();
            l.DragItemsStarting += (_, e) => { if (e.Items.FirstOrDefault() is FrameworkElement { Tag: DocBuffer b }) e.Data.SetData(DragFormat, $"{_view.Index}:{b.Id}"); };
            l.DragItemsCompleted += (_, _) => Reordered(l.Items.OfType<FrameworkElement>()); Children.Add(l);
        }
        else
        {
            _tabs = new TabView { IsAddTabButtonVisible = true, TabWidthMode = S.CompactTabs ? TabViewWidthMode.Compact : TabViewWidthMode.SizeToContent, CloseButtonOverlayMode = S.TabButtonsOnInactive ? TabViewCloseButtonOverlayMode.Always : TabViewCloseButtonOverlayMode.OnPointerOver, CanDragTabs = !S.LockTabs, CanReorderTabs = !S.LockTabs, AllowDropTabs = true, VerticalAlignment = VerticalAlignment.Top };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_tabs, "Documents");
            _tabs.AddTabButtonClick += (_, _) => { _view.Main.Focused(_view); _view.Main.Execute(CommandId.NewFile); };
            _tabs.TabCloseRequested += async (_, e) => { if (e.Tab.Tag is DocBuffer b) await App.Run(() => _view.Main.CloseAsync(b, _view)); };
            _tabs.SelectionChanged += (_, _) => Picked();
            _tabs.TabDragStarting += (_, e) => { if (e.Tab.Tag is DocBuffer b) { e.Data.SetData(DragFormat, $"{_view.Index}:{b.Id}"); e.Data.RequestedOperation = DataPackageOperation.Move; } };
            _tabs.TabDragCompleted += (_, _) => Reordered(_tabs.TabItems.OfType<FrameworkElement>());
            _tabs.TabStripDragOver += (_, e) => { if (e.DataView.Contains(DragFormat)) e.AcceptedOperation = DataPackageOperation.Move; };
            _tabs.TabStripDrop += async (_, e) => { if (e.DataView.Contains(DragFormat) && await e.DataView.GetDataAsync(DragFormat) is string s) _view.Main.DropTab(s, _view); };
            _tabs.TabDroppedOutside += async (_, e) => { if (e.Tab.Tag is DocBuffer { IsUntitled: false, Dirty: false } b) await App.Run(() => _view.Main.MoveToNewInstanceAsync(b)); };
            Children.Add(_tabs);
        }
        DoubleTapped -= Dbl; DoubleTapped += Dbl; Refresh(true);
    }
    /// <summary>TabView refills its own list whenever it is loaded again and reports a selection halfway through. Touching the tabs then corrupts it, so look once it is done, and only at a real change.</summary>
    void Picked()
    {
        if (_sync) return; DispatcherQueue.TryEnqueue(() =>
        {
            var (item, count) = _tabs != null ? (_tabs.SelectedItem, _tabs.TabItems.Count) : ((ListViewBase?)_wrap ?? _list) is { } l ? (l.SelectedItem, l.Items.Count) : (null, 0);
            if (!_sync && count == _view.Docs.Count && item is FrameworkElement { Tag: DocBuffer b } && b != _view.Current && _view.Docs.Contains(b)) _view.Main.Activate(b, _view);
        });
    }
    void Dbl(object s, DoubleTappedRoutedEventArgs e)
    {
        for (var o = e.OriginalSource as DependencyObject; o != null && o != this; o = VisualTreeHelper.GetParent(o)) { if (o is Button) return; if (o is TabViewItem or ListViewItem or GridViewItem) { if (S.DoubleClickClosesTab && _view.Current is { } b) _ = App.Run(() => _view.Main.CloseAsync(b, _view)); return; } }
        _view.Main.Focused(_view); _view.Main.Execute(CommandId.NewFile);
    }
    void Reordered(IEnumerable<FrameworkElement> items)
    {
        var o = items.Select(i => i.Tag).OfType<DocBuffer>().ToList(); if (o.Count != _view.Docs.Count) return;
        _view.Docs.Clear(); _view.Docs.AddRange(o.OrderByDescending(b => b.Pinned)); Refresh(true); _view.Main.DocsChanged();   // pinned tabs stay first
    }

    static string Label(DocBuffer b) { var n = b.Name; int m = S.TabMaxLabelLength; return m > 0 && n.Length > m ? n[..m] + "…" : n; }
    static string? State(DocBuffer b) => b.Monitoring ? "\uE7B3" : b.ReadOnly ? "\uE72E" : b.Dirty ? "\uE915" : null;
    static string TipText(DocBuffer b) => b.FullName + (b.Missing ? "\n(deleted on disk)" : "");
    /// <summary>The first lines of a document that isn't showing.</summary>
    internal UIElement Peek(DocBuffer b) { var t = _view.Main.With(b, e => e.GetRange(0, e.LineEnd(Math.Min(e.LineCount, 30) - 1))); if (t.Length > 4000) t = t[..4000]; return Ui_.Stack(6, new TextBlock { Text = TipText(b), FontWeight = Microsoft.UI.Text.FontWeights.SemiBold }, new TextBlock { Text = t.Replace("\t", "    "), FontFamily = new("Cascadia Mono"), FontSize = 9, MaxWidth = 420, TextTrimming = TextTrimming.CharacterEllipsis }); }
    void Decorate(FrameworkElement host, DocBuffer b)
    {
        host.Tag = b; var tip = new ToolTip { Content = TipText(b) }; tip.Opened += (_, _) => tip.Content = S.DocPeek && b != _view.Current ? Peek(b) : TipText(b); ToolTipService.SetToolTip(host, tip);
        host.ContextRequested += (s, e) => { e.Handled = true; _view.Main.Activate(b, _view); var m = _view.Main.TabMenu(b, _view); if (e.TryGetPosition(host, out var p)) m.ShowAt(host, new Microsoft.UI.Xaml.Controls.Primitives.FlyoutShowOptions { Position = p }); else m.ShowAt(host); };
        host.PointerPressed += (_, e) => { if (e.GetCurrentPoint(host).Properties.IsMiddleButtonPressed) { e.Handled = true; _ = App.Run(() => _view.Main.CloseAsync(b, _view)); } };
    }
    static void Named(FrameworkElement host, DocBuffer b) { Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(host, b.Name + (b.Dirty ? ", modified" : "") + (b.ReadOnly ? ", read-only" : "")); }
    UIElement Head(DocBuffer b, bool close)
    {
        var g = Ui_.Row(6); if (State(b) is { } st) g.Children.Add(new FontIcon { Glyph = st, FontSize = st == "\uE915" ? 8 : 11, Style = (Style)Application.Current.Resources["AccentGlyph"] });
        g.Children.Add(new TextBlock { Text = Label(b), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, TextDecorations = b.Missing ? Windows.UI.Text.TextDecorations.Strikethrough : Windows.UI.Text.TextDecorations.None });
        if (b.Pinned || S.ShowTabPinButton && !S.TabOnlyPinnedButton && (S.TabButtonsOnInactive || b == _view.Current)) { var p = Ui_.Icon(b.Pinned ? "\uE842" : "\uE840", b.Pinned ? "Unpin tab" : "Pin tab", () => _view.Main.TogglePin(b), 10); p.Padding = new(3); g.Children.Add(p); }
        if (close && !b.Pinned) { var c = Ui_.Icon("\uE8BB", "Close", () => _ = App.Run(() => _view.Main.CloseAsync(b, _view)), 8); c.Padding = new(4); g.Children.Add(c); }
        return g;
    }
    public static uint? TintRgb(DocBuffer b) => b.TabColor is >= 0 and < 5 && App.Themes.Current.Global((CaretWindow.IsDark ? "Tab color dark mode " : "Tab color ") + (b.TabColor + 1))?.Bg is { } c ? c : null; static Brush? Tint(DocBuffer b) => TintRgb(b) is { } c ? Ui_.Brush(c) : null;

    bool _again, _againStructure; internal int CloseButtons => _tabs?.TabItems.OfType<TabViewItem>().Count(t => t.IsClosable) ?? 0;
    /// <summary>Changing the tabs can move the focus and come back here, and WinUI doesn't allow changing a list while it is changing. Such a call waits until the current one is done.</summary>
    public void Refresh(bool structure = false)
    {
        if (_sync) { _again = true; _againStructure |= structure; return; }
        Update_(structure); for (int i = 0; _again && i < 5; i++) { structure = _againStructure; _again = _againStructure = false; Update_(structure); }
    }
    /// <summary>Discarded tabs. TabViewItem queues work for itself, and WinUI ends the whole program when that runs after .NET has collected the tab, so they are kept for a while.</summary>
    static readonly Queue<(long Time, object Tab)> _retired = new(); static void Retire(object t) { _retired.Enqueue((Environment.TickCount64, t)); }
    static void Forget() { while (_retired.TryPeek(out var r) && Environment.TickCount64 - r.Time > 10_000) _retired.Dequeue(); }
    /// <summary>Brings the list in line with the open documents, keeping the items of those that stay.</summary>
    void Match(IList<object> items, Func<DocBuffer, FrameworkElement> make)
    {
        Forget(); var docs = _view.Docs; static object? Of(object i) => (i as FrameworkElement)?.Tag;
        for (int i = items.Count - 1; i >= 0; i--) if (Of(items[i]) is not DocBuffer b || !docs.Contains(b)) { Retire(items[i]); items.RemoveAt(i); }
        for (int i = 0; i < docs.Count; i++)
        {
            if (i < items.Count && Of(items[i]) == docs[i]) continue; int at = -1; for (int k = i + 1; k < items.Count; k++) if (Of(items[k]) == docs[i]) { at = k; break; }
            object item; if (at >= 0) { item = items[at]; items.RemoveAt(at); } else item = make(docs[i]); items.Insert(i, item);
        }
    }
    void Update_(bool structure)
    {
        Visibility = S.HideTabBar || _view.Main.DistractionFree ? Visibility.Collapsed : Visibility.Visible; _sync = true;
        try
        {
            if (_tabs != null)
            {
                if (structure || _tabs.TabItems.Count != _view.Docs.Count) Match(_tabs.TabItems, b => { var t = new TabViewItem(); Decorate(t, b); return t; });
                foreach (var t in _tabs.TabItems.OfType<TabViewItem>())
                {
                    var b = (DocBuffer)t.Tag; Named(t, b); t.Header = Head(b, false); t.IsClosable = S.ShowTabCloseButton && !b.Pinned && !S.TabOnlyPinnedButton;
                    if (Tint(b) is { } br) { foreach (var k in TintKeys) t.Resources[k] = br; t.Background = br; } else if (t.ReadLocalValue(Control.BackgroundProperty) != DependencyProperty.UnsetValue) { foreach (var k in TintKeys) t.Resources.Remove(k); t.ClearValue(Control.BackgroundProperty); }
                    if (b == _view.Current && !ReferenceEquals(_tabs.SelectedItem, t)) _tabs.SelectedItem = t;
                }
            }
            else if (((ListViewBase?)_wrap ?? _list) is { } l)
            {
                if (structure || l.Items.Count != _view.Docs.Count) Match(l.Items, b => { var h = new Border { Padding = new(8, 4, 8, 4), CornerRadius = new(4), Width = _wrap != null ? 170 : double.NaN }; Decorate(h, b); return h; });
                foreach (var h in l.Items.OfType<Border>()) { var b = (DocBuffer)h.Tag; Named(h, b); h.Child = Head(b, S.ShowTabCloseButton && !S.TabOnlyPinnedButton); h.Background = Tint(b); if (b == _view.Current && !ReferenceEquals(l.SelectedItem, h)) l.SelectedItem = h; }
            }
        }
        finally { _sync = false; }
    }
    static readonly string[] TintKeys = ["TabViewItemHeaderBackground", "TabViewItemHeaderBackgroundSelected", "TabViewItemHeaderBackgroundPointerOver", "TabViewItemHeaderBackgroundPressed"];
    public void Update(DocBuffer b) => Refresh();
}
