using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
namespace Caret;

public sealed partial class SplitterBar : Grid
{
    public event Action<double>? Dragged; public event Action? Finished; Windows.Foundation.Point _last; bool _on;
    public SplitterBar(bool vertical)
    {
        Style = (Style)Application.Current.Resources["Splitter"]; if (vertical) Width = 6; else Height = 6;
        ProtectedCursor = InputSystemCursor.Create(vertical ? InputSystemCursorShape.SizeWestEast : InputSystemCursorShape.SizeNorthSouth);
        PointerPressed += (_, e) => { _on = CapturePointer(e.Pointer); _last = e.GetCurrentPoint(null).Position; e.Handled = true; };
        PointerMoved += (_, e) => { if (!_on) return; var p = e.GetCurrentPoint(null).Position; double d = vertical ? p.X - _last.X : p.Y - _last.Y; if (d != 0) { _last = p; Dragged?.Invoke(d); } };
        PointerReleased += (_, e) => { _on = false; ReleasePointerCapture(e.Pointer); Finished?.Invoke(); }; PointerCaptureLost += (_, _) => _on = false;
    }
}

public abstract class DockPanel_
{
    public abstract string Id { get; } public abstract string Title { get; } public virtual string Glyph => "\uE8A5"; public virtual string DefaultSide => "Left"; public virtual int CommandId => 0;
    FrameworkElement? _view; public FrameworkElement View => _view ??= Build(); protected abstract FrameworkElement Build();
    public virtual void Shown() { } public virtual void Hidden() { } public virtual void FocusContent() => View.Focus(FocusState.Programmatic);
}

/// <summary>Side docks around the editors. Panels can sit left, right, bottom or float in their own window.</summary>
public sealed partial class DockHost : Grid
{
    sealed class Side { public string Name = ""; public Border Frame = new(); public Grid Body = new(); public StackPanel Tabs = new() { Orientation = Orientation.Horizontal }; public ContentPresenter Content = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch }; public List<DockPanel_> Panels = []; public DockPanel_? Active; public SplitterBar Splitter = null!; }
    readonly Dictionary<string, Side> _sides = []; readonly Dictionary<DockPanel_, CaretWindow> _floating = []; readonly Dictionary<string, DockPanel_> _panels = [];
    readonly ColumnDefinition _l = new() { Width = new(0) }, _r = new() { Width = new(0) }; readonly RowDefinition _b = new() { Height = new(0) };
    public event Action? Changed; static Core.AppSettings S => App.Settings;

    public DockHost(UIElement center)
    {
        ColumnDefinitions.Add(_l); ColumnDefinitions.Add(new() { Width = GridLength.Auto }); ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star), MinWidth = 120 }); ColumnDefinitions.Add(new() { Width = GridLength.Auto }); ColumnDefinitions.Add(_r);
        RowDefinitions.Add(new() { Height = new(1, GridUnitType.Star), MinHeight = 80 }); RowDefinitions.Add(new() { Height = GridLength.Auto }); RowDefinitions.Add(_b);
        Grid.SetColumn((FrameworkElement)center, 2); Children.Add(center); Make("Left", 0, 1, true); Make("Right", 4, 3, true); Make("Bottom", 0, 0, false);
    }
    void Make(string n, int col, int sc, bool vertical)
    {
        var s = new Side { Name = n, Splitter = new(vertical) { Visibility = Visibility.Collapsed } };
        s.Frame.Style = (Style)Application.Current.Resources["PanelBorder"]; s.Frame.Visibility = Visibility.Collapsed;
        s.Body.RowDefinitions.Add(new() { Height = GridLength.Auto }); s.Body.RowDefinitions.Add(new() { Height = new(1, GridUnitType.Star) });
        var head = Ui_.Cols("*,auto,auto", 0, new ScrollViewer { Content = s.Tabs, HorizontalScrollMode = ScrollMode.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollMode = ScrollMode.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled }, Ui_.Icon("\uE712", "Panel options", () => { }), Ui_.Icon("\uE8BB", "Close panel", () => { if (s.Active != null) Hide(s.Active); }, 10));
        head.Padding = new(6, 4, 6, 2); ((Button)head.Children[1]).Flyout = Options(s); s.Body.Children.Add(head); SetRow(s.Content, 1); s.Body.Children.Add(s.Content); s.Frame.Child = s.Body;
        if (vertical) { SetColumn(s.Frame, col); SetColumn(s.Splitter, sc); } else { SetRow(s.Frame, 2); SetColumnSpan(s.Frame, 5); SetRow(s.Splitter, 1); SetColumnSpan(s.Splitter, 5); }
        s.Splitter.Dragged += d => { if (n == "Left") S.LeftDockWidth = Math.Clamp(S.LeftDockWidth + d, 120, Math.Max(120, ActualWidth - 260)); else if (n == "Right") S.RightDockWidth = Math.Clamp(S.RightDockWidth - d, 120, Math.Max(120, ActualWidth - 260)); else S.BottomDockHeight = Math.Clamp(S.BottomDockHeight - d, 80, Math.Max(80, ActualHeight - 120)); Sizes(); };
        Children.Add(s.Frame); Children.Add(s.Splitter); _sides[n] = s;
    }
    MenuFlyout Options(Side s)
    {
        var f = new MenuFlyout(); f.Opening += (_, _) => { f.Items.Clear(); foreach (var t in new[] { "Left", "Right", "Bottom", "Float" }) if (t != s.Name && s.Active is { } a) f.Items.Add(Ui_.Item(t == "Float" ? "Float in a window" : "Dock " + t.ToLowerInvariant(), () => { Hide(a, false); S.PanelSide[a.Id] = t; Show(a); })); }; return f;
    }
    void Sizes() { _l.Width = new(_sides["Left"].Active != null ? S.LeftDockWidth : 0); _r.Width = new(_sides["Right"].Active != null ? S.RightDockWidth : 0); _b.Height = new(_sides["Bottom"].Active != null ? S.BottomDockHeight : 0); }
    void Render(Side s)
    {
        s.Tabs.Children.Clear();
        foreach (var p in s.Panels)
        {
            var b = new Button { Style = (Style)Application.Current.Resources["SubtleButton"], Content = Ui_.Row(6, new FontIcon { Glyph = p.Glyph, FontSize = 12 }, new TextBlock { Text = Ui_.L(p.Title), Visibility = p == s.Active || s.Panels.Count < 2 || s.Name == "Bottom" ? Visibility.Visible : Visibility.Collapsed, FontSize = 12, FontWeight = p == s.Active ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal }), Opacity = p == s.Active ? 1 : .7 };
            ToolTipService.SetToolTip(b, Ui_.L(p.Title)); Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(b, Ui_.L(p.Title)); b.Click += (_, _) => { s.Active = p; Render(s); p.Shown(); }; s.Tabs.Children.Add(b);
        }
        if (!ReferenceEquals(s.Content.Content, s.Active?.View)) s.Content.Content = s.Active?.View;
        s.Frame.Visibility = s.Splitter.Visibility = s.Active != null ? Visibility.Visible : Visibility.Collapsed; Sizes();
    }
    /// <summary>Whether the panel opened by this menu command is showing.</summary>
    public bool Toggled(int command) => _panels.Values.Any(p => p.CommandId == command && IsShown(p));
    public bool IsShown(DockPanel_ p) => _floating.ContainsKey(p) || _sides.Values.Any(s => s.Panels.Contains(p));
    public bool IsActive(DockPanel_ p) => _floating.ContainsKey(p) || _sides.Values.Any(s => s.Active == p);
    public void Toggle(DockPanel_ p) { if (IsShown(p)) Hide(p); else Show(p); }
    public void Show(DockPanel_ p)
    {
        _panels[p.Id] = p;
        if (_floating.TryGetValue(p, out var fw)) { fw.Show(); return; }
        var name = S.PanelSide.GetValueOrDefault(p.Id, p.DefaultSide);
        if (name == "Float")
        {
            var w = new CaretWindow(p.Title, 420, 560, App.Main); ((ContentPresenter)w.Root.Children[1]).Content = p.View; _floating[p] = w;
            w.Closed += (_, _) => { if (_floating.Remove(p)) { ((ContentPresenter)w.Root.Children[1]).Content = null; p.Hidden(); Save(); } }; w.Show(); p.Shown(); Save(); return;
        }
        var s = _sides.GetValueOrDefault(name) ?? _sides["Left"]; if (!s.Panels.Contains(p)) s.Panels.Add(p); s.Active = p; Render(s); p.Shown(); Save();
    }
    public void Hide(DockPanel_ p, bool save = true)
    {
        if (_floating.Remove(p, out var w)) { ((ContentPresenter)w.Root.Children[1]).Content = null; if (!w.IsClosed) w.Close(); }
        foreach (var s in _sides.Values) if (s.Panels.Remove(p)) { if (s.Active == p) s.Active = s.Panels.LastOrDefault(); Render(s); }
        p.Hidden(); if (save) Save();
    }
    void Save() { S.OpenPanels = [.. _sides.Values.SelectMany(s => s.Panels).Concat(_floating.Keys).Select(p => p.Id)]; Changed?.Invoke(); }
    public void CloseFloating() { foreach (var w in _floating.Values.ToArray()) w.Close(); }
    public void SetVisible(bool v) { foreach (var s in _sides.Values) s.Frame.Visibility = s.Splitter.Visibility = v && s.Active != null ? Visibility.Visible : Visibility.Collapsed; if (v) Sizes(); else { _l.Width = _r.Width = new(0); _b.Height = new(0); } }
}
