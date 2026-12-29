using Microsoft.UI.Dispatching;
using Caret.Core;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
namespace Caret;

/// <summary>Base of every top level window: WinUI title bar, shared backdrop and theme, optional owner.</summary>
public class CaretWindow : Window
{
    public static readonly List<CaretWindow> All = [];
    public Grid Root { get; } = new(); public TitleBar Bar { get; } public nint Hwnd { get; } protected ContentPresenter Host { get; } = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
    readonly CaretWindow? _owner; bool _modal; TaskCompletionSource? _closed;
    public bool IsClosed { get; private set; }
    public double Scale => Native.GetDpiForWindow(Hwnd) / 96.0;
    protected OverlappedPresenter? Presenter => AppWindow.Presenter as OverlappedPresenter;

    public CaretWindow(string title, double width, double height, CaretWindow? owner = null, bool resizable = true)
    {
        title = Ui_.L(title); _owner = owner; Hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this); Title = title;
        Bar = new TitleBar { Title = title, IconSource = new ImageIconSource { ImageSource = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri(System.IO.Path.Combine(AppPaths.Exe, "Assets", "caret.png"))) } };
        Root.RowDefinitions.Add(new() { Height = GridLength.Auto }); Root.RowDefinitions.Add(new() { Height = new(1, GridUnitType.Star) });
        Root.Children.Add(Bar); Grid.SetRow(Host, 1); Root.Children.Add(Host);
        ExtendsContentIntoTitleBar = true; SetTitleBar(Bar); base.Content = Root;
        if (owner == null) AppWindow.SetIcon(System.IO.Path.Combine(AppPaths.Exe, "Assets", "caret.ico"));
        AppWindow.Resize(new((int)(width * Scale), (int)(height * Scale)));
        if (owner != null)
        {
            Native.SetWindowLongPtrW(Hwnd, -8, owner.Hwnd); AppWindow.IsShownInSwitchers = false;
            if (Presenter is { } p) { p.IsMinimizable = false; p.IsMaximizable = resizable; p.IsResizable = resizable; }
            var o = owner.AppWindow; var area = DisplayArea.GetFromWindowId(o.Id, DisplayAreaFallback.Nearest).WorkArea; var s = AppWindow.Size;
            int w = Math.Min(s.Width, area.Width), h = Math.Min(s.Height, area.Height);
            AppWindow.MoveAndResize(new(Math.Clamp(o.Position.X + (o.Size.Width - w) / 2, area.X, area.X + area.Width - w), Math.Clamp(o.Position.Y + (o.Size.Height - h) / 2, area.Y, area.Y + area.Height - h), w, h));
            Root.PreviewKeyDown += (_, e) => { if (e.Key != Windows.System.VirtualKey.Escape || Root.XamlRoot == null || VisualTreeHelper.GetOpenPopupsForXamlRoot(Root.XamlRoot).Count > 0) return; e.Handled = true; OnEscape(); };   // a preview, because editable combo boxes keep Escape for themselves
        }
        All.Add(this); ApplyAppearance();
        AppWindow.Closing += OnClosing; base.Closed += OnClosed; base.Activated += OnActivated;
    }
    /// <summary>These two stand in for WinUI's own events: a handler there that mentions its window keeps it in memory for good.</summary>
    public new event Action<object, WindowEventArgs>? Closed; public new event Action<object, WindowActivatedEventArgs>? Activated;
    Action? _letGo;
    /// <summary>A one-shot timer that lets go of the window when it closes.</summary>
    protected DispatcherQueueTimer Timer(int ms, Action tick)
    {
        var t = DispatcherQueue.CreateTimer(); t.IsRepeating = false; t.Interval = TimeSpan.FromMilliseconds(ms); void Tick(DispatcherQueueTimer s, object e) => tick(); t.Tick += Tick; _letGo += () => { t.Stop(); t.Tick -= Tick; }; return t;
    }
    void OnClosing(AppWindow a, AppWindowClosingEventArgs e) { if (_modal && !e.Cancel) Unmodal(); }
    void OnActivated(object s, WindowActivatedEventArgs e) => Activated?.Invoke(s, e);
    void OnClosed(object s, WindowEventArgs e)
    {
        IsClosed = true; All.Remove(this); Unmodal(); _closed?.TrySetResult(); Closed?.Invoke(s, e); if (this is MainWindow) return;
        // Windows App SDK leaves some 80 GDI objects behind for each title bar that isn't reset, and Windows allows a program 10,000.
        AppWindow.Closing -= OnClosing; base.Closed -= OnClosed; base.Activated -= OnActivated; AppWindow.TitleBar.ResetToDefault();
        _letGo?.Invoke(); SystemBackdrop = null; Host.Content = null; Root.Children.Clear(); base.Content = null;
    }
    protected void SetContent(UIElement e) => Host.Content = e;
    protected virtual void OnEscape() => Close();
    void Unmodal() { if (!_modal) return; _modal = false; Native.EnableWindow(_owner!.Hwnd, true); Native.SetForegroundWindow(_owner.Hwnd); }
    public Task ShowModalAsync() { _modal = true; _closed = new(); Native.EnableWindow(_owner!.Hwnd, false); Activate(); return _closed.Task; }
    public void Show() { if (Native.IsIconic(Hwnd)) Native.ShowWindow(Hwnd, 9); AppWindow.Show(); Activate(); Native.SetForegroundWindow(Hwnd); }

    public static bool IsDark => App.Settings.Theme switch { ThemeMode.Dark => true, ThemeMode.Light => false, _ => SystemIsDark };
    static readonly Windows.UI.ViewManagement.UISettings Ui = new();
    public static bool SystemIsDark { get { var c = Ui.GetColorValue(Windows.UI.ViewManagement.UIColorType.Background); return c.R + c.G + c.B < 384; } }

    public void ApplyAppearance()
    {
        Root.RequestedTheme = IsDark ? ElementTheme.Dark : ElementTheme.Light;
        AppWindow.TitleBar.PreferredTheme = IsDark ? TitleBarTheme.Dark : TitleBarTheme.Light;
        // PreferredTheme alone leaves white buttons on a light bar when Windows itself is dark.
        var ink = IsDark ? Microsoft.UI.Colors.White : Microsoft.UI.Colors.Black; var tb = AppWindow.TitleBar; Windows.UI.Color Veil(byte a) => Windows.UI.Color.FromArgb(a, ink.R, ink.G, ink.B);
        tb.ButtonForegroundColor = tb.ButtonHoverForegroundColor = tb.ButtonPressedForegroundColor = ink; tb.ButtonInactiveForegroundColor = Veil(130); tb.ButtonBackgroundColor = tb.ButtonInactiveBackgroundColor = Microsoft.UI.Colors.Transparent; tb.ButtonHoverBackgroundColor = Veil(20); tb.ButtonPressedBackgroundColor = Veil(12);
        var want = App.Settings.Backdrop;
        if (want is Backdrop.Mica or Backdrop.MicaAlt && !Microsoft.UI.Composition.SystemBackdrops.MicaController.IsSupported()) want = Backdrop.None;
        if (want == Backdrop.Acrylic && !Microsoft.UI.Composition.SystemBackdrops.DesktopAcrylicController.IsSupported()) want = Backdrop.None;
        SystemBackdrop = want switch
        {
            Backdrop.Mica => SystemBackdrop is MicaBackdrop { Kind: Microsoft.UI.Composition.SystemBackdrops.MicaKind.Base } m ? m : new MicaBackdrop(),
            Backdrop.MicaAlt => SystemBackdrop is MicaBackdrop { Kind: Microsoft.UI.Composition.SystemBackdrops.MicaKind.BaseAlt } m ? m : new MicaBackdrop { Kind = Microsoft.UI.Composition.SystemBackdrops.MicaKind.BaseAlt },
            Backdrop.Acrylic => SystemBackdrop as DesktopAcrylicBackdrop ?? new DesktopAcrylicBackdrop(),
            _ => null
        };
        Root.Style = (Style)Application.Current.Resources[want == Backdrop.None ? "SolidRoot" : "ClearRoot"];
    }
    public static void ApplyAppearanceToAll() { foreach (var w in All.ToArray()) w.ApplyAppearance(); }

    // ---- small dialogs (ContentDialog, so they are WinUI too) ------------------------------------
    static readonly SemaphoreSlim DialogGate = new(1, 1);
    public async Task<ContentDialogResult> DialogAsync(string title, object content, string? primary, string? secondary = null, string? close = "Cancel", ContentDialogButton def = ContentDialogButton.Primary, Action<ContentDialog>? init = null)
    {
        await DialogGate.WaitAsync();   // WinUI allows one ContentDialog per window at a time
        try
        {
            if (IsClosed) return ContentDialogResult.None;
            if (Root.XamlRoot == null) { var t = new TaskCompletionSource(); void L(object s, RoutedEventArgs e) { Root.Loaded -= L; t.TrySetResult(); } Root.Loaded += L; await t.Task; }
            var d = new ContentDialog { XamlRoot = Root.XamlRoot, RequestedTheme = Root.RequestedTheme, Title = Ui_.L(title), DefaultButton = def, Content = content is string s ? new ScrollViewer { Content = new TextBlock { Text = Ui_.L(s), TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true } } : content };
            if (primary != null) d.PrimaryButtonText = Ui_.L(primary); if (secondary != null) d.SecondaryButtonText = Ui_.L(secondary); if (close != null) d.CloseButtonText = Ui_.L(close);
            init?.Invoke(d); return await d.ShowAsync();
        }
        finally { DialogGate.Release(); }
    }
    public Task InfoAsync(string title, string text) => DialogAsync(title, text, null, null, "OK", ContentDialogButton.Close);
    public async Task<bool> ConfirmAsync(string title, string text, string yes = "OK") => await DialogAsync(title, text, yes) == ContentDialogResult.Primary;
    public async Task<string?> PromptAsync(string title, string label, string value = "", string ok = "OK", Func<string, string?>? validate = null)
    {
        var box = new TextBox { Header = Ui_.L(label), Text = value, MinWidth = 320 }; var err = Ui_.Styled("", "Critical"); box.SelectAll(); string? result = null;
        var r = await DialogAsync(title, Ui_.Stack(8, box, err), ok, init: d =>
        {
            void Check() { var e = validate?.Invoke(box.Text); err.Text = e ?? ""; d.IsPrimaryButtonEnabled = e == null; }
            box.TextChanged += (_, _) => Check(); d.Opened += (_, _) => { box.Focus(FocusState.Programmatic); Check(); };
        });
        if (r == ContentDialogResult.Primary) result = box.Text; return result;
    }
}

/// <summary>Terse builders for settings-style UI.</summary>
public static class Ui_
{
    static Style St(string k) => (Style)Application.Current.Resources[k];
    /// <summary>Texts that had no translation, for the UI tests; null when nobody is collecting.</summary>
    internal static HashSet<string>? Missing = null;
    /// <summary>Translates a text of Bracepad's own windows.</summary>
    public static string L(string t) { var r = App.Loc.Text(t); if (Missing != null && ReferenceEquals(r, t) && t.Any(char.IsLetter)) Missing.Add(t); return r; }
    public static TextBlock Text(string t, string? style = null) => new() { Text = L(t), TextWrapping = TextWrapping.Wrap, Style = style == null ? null : St(style) };
    public static TextBlock Styled(string t, string style) => Text(t, style);
    public static TextBlock Head(string t) => new() { Text = L(t), Style = St("BodyStrongTextBlockStyle"), Margin = new(0, 4, 0, 0) };
    public static StackPanel Stack(double gap, params UIElement?[] c) { var s = new StackPanel { Spacing = gap }; foreach (var x in c) if (x != null) s.Children.Add(x); return s; }
    public static StackPanel Row(double gap, params UIElement?[] c) { var s = Stack(gap, c); s.Orientation = Orientation.Horizontal; return s; }
    public static Grid Cols(string widths, double gap, params FrameworkElement[] c)
    {
        var g = new Grid { ColumnSpacing = gap }; int i = 0;
        foreach (var w in widths.Split(',')) { g.ColumnDefinitions.Add(new() { Width = w == "auto" ? GridLength.Auto : w.EndsWith('*') ? new(w.Length == 1 ? 1 : double.Parse(w[..^1], System.Globalization.CultureInfo.InvariantCulture), GridUnitType.Star) : new(double.Parse(w, System.Globalization.CultureInfo.InvariantCulture)) }); }
        foreach (var x in c) { Grid.SetColumn(x, i++); g.Children.Add(x); }
        return g;
    }
    public static Button Btn(string t, Action a, bool accent = false) { var b = new Button { Content = L(t), MinWidth = 88 }; if (accent) b.Style = St("AccentButtonStyle"); b.Click += (_, _) => a(); return b; }
    public static Button Btn(string t, Func<Task> a, bool accent = false) => Btn(t, () => { _ = App.Run(a); }, accent);
    public static Button Icon(string glyph, string tip, Action a, double size = 12) { tip = L(tip); var b = new Button { Style = St("SubtleButton"), Content = new FontIcon { Glyph = glyph, FontSize = size } }; ToolTipService.SetToolTip(b, tip); Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(b, tip); b.Click += (_, _) => a(); return b; }
    public static CheckBox Check(string t, bool v, Action<bool> set) { t = L(t); var c = new CheckBox { Content = new TextBlock { Text = t, TextWrapping = TextWrapping.Wrap }, IsChecked = v, MinHeight = 28 }; Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(c, t); c.Checked += (_, _) => set(true); c.Unchecked += (_, _) => set(false); return c; }
    public static ToggleSwitch Switch(string t, bool v, Action<bool> set) { var c = new ToggleSwitch { Header = t, IsOn = v }; c.Toggled += (_, _) => set(c.IsOn); return c; }
    public static ComboBox Combo(string? header, IEnumerable<string> items, int sel, Action<int> set, double width = 260) { var c = new ComboBox { Header = header == null ? null : L(header), MinWidth = width }; foreach (var i in items) c.Items.Add(L(i)); c.SelectedIndex = sel >= 0 && sel < c.Items.Count ? sel : -1; c.SelectionChanged += (_, _) => { if (c.SelectedIndex >= 0) set(c.SelectedIndex); }; return c; }
    public static ComboBox Combo<T>(string? header, IReadOnlyList<(string Name, T Value)> items, T cur, Action<T> set, double width = 260) => Combo(header, items.Select(i => i.Name), items.ToList().FindIndex(i => EqualityComparer<T>.Default.Equals(i.Value, cur)), i => set(items[i].Value), width);
    public static NumberBox Num(string? header, double v, double min, double max, Action<double> set, double width = 160) { var n = new NumberBox { Header = header == null ? null : L(header), Value = v, Minimum = min, Maximum = max, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline, Width = width, HorizontalAlignment = HorizontalAlignment.Left }; n.ValueChanged += (_, e) => { if (!double.IsNaN(e.NewValue)) set(e.NewValue); }; return n; }
    public static TextBox Box(string? header, string v, Action<string> set, double width = double.NaN, string? placeholder = null) { var b = new TextBox { Header = header == null ? null : L(header), Text = v, PlaceholderText = placeholder ?? "" }; if (!double.IsNaN(width)) { b.Width = width; b.HorizontalAlignment = HorizontalAlignment.Left; } b.TextChanged += (_, _) => set(b.Text); return b; }
    public static Border Card(string? title, params UIElement?[] c) { var s = Stack(10, c); if (title != null) s.Children.Insert(0, Head(title)); return new Border { Style = St("Card"), Child = s }; }
    public static RadioButtons Radio(string? header, string[] items, int sel, Action<int> set, int cols = 1) { var r = new RadioButtons { Header = header == null ? null : L(header), MaxColumns = cols }; foreach (var i in items) r.Items.Add(L(i)); r.SelectedIndex = sel; r.SelectionChanged += (_, _) => { if (r.SelectedIndex >= 0) set(r.SelectedIndex); }; return r; }
    public static MenuFlyoutItem Item(string t, Action a, string? glyph = null) { var m = new MenuFlyoutItem { Text = L(t) }; if (glyph != null) m.Icon = new FontIcon { Glyph = glyph }; m.Click += (_, _) => a(); return m; }
    public static Windows.UI.Color Color(uint rgb, byte a = 255) => Windows.UI.Color.FromArgb(a, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    public static SolidColorBrush Brush(uint rgb, byte a = 255) => new(Color(rgb, a));
}
