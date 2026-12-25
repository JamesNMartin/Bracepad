using Caret.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static Caret.Ui_;
namespace Caret;

public sealed partial class StyleWindow : ToolWindow
{
    readonly ListView _langs = new() { SelectionMode = ListViewSelectionMode.Single }, _styles = new() { SelectionMode = ListViewSelectionMode.Single }; readonly ContentControl _edit = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch }; readonly DispatcherQueueTimer _live; bool _dirty, _done; readonly string _oldLight = S.LightEditorTheme, _oldDark = S.DarkEditorTheme; readonly bool[] _oldOver = Over(); ComboBox _theme = null!; ThemeFile T => App.Themes.Current;
    static bool[] Over() => [S.OverrideFg, S.OverrideBg, S.OverrideFont, S.OverrideSize, S.OverrideBold, S.OverrideItalic, S.OverrideUnderline];
    public StyleWindow(MainWindow m) : base("Style Configurator", 960, 680, m)
    {
        _live = Timer(150, () => { foreach (var v in M.Views) v.Relex(); M.SettingsApplied(false); }); var names = ThemeService.Names().ToList();
        _theme = Combo(IsDark ? "Theme for dark mode" : "Theme for light mode", names, names.IndexOf(App.Themes.CurrentName), i => { App.Themes.Select(names[i]); _dirty = false; Load(); Live(); }); var g = new Grid { ColumnSpacing = 14, RowSpacing = 10 }; foreach (var w in new[] { new GridLength(210), new(210), new(1, GridUnitType.Star) }) g.ColumnDefinitions.Add(new() { Width = w }); foreach (var h in new[] { GridLength.Auto, GridLength.Auto, new(1, GridUnitType.Star) }) g.RowDefinitions.Add(new() { Height = h });
        void Put(FrameworkElement e, int r, int c, int cs = 1) { Grid.SetRow(e, r); Grid.SetColumn(e, c); Grid.SetColumnSpan(e, cs); g.Children.Add(e); } Put(_theme, 0, 0, 3); Put(Head("Language"), 1, 0); Put(Head("Style"), 1, 1); Put(_langs, 2, 0); Put(_styles, 2, 1); Put(Scroll(_edit), 2, 2);
        _langs.SelectionChanged += (_, _) => Styles_(); _styles.SelectionChanged += (_, _) => Edit(); Layout(g, Btn("Save and close", () => { if (_dirty) App.Themes.SaveCurrent(); _done = true; App.SaveSettings(); Close(); }, true), Btn("Cancel", Close)); Closed += (_, _) => { if (!_done) Revert(); }; Load();
        var d = M.Doc; Select(_langs, d.Udl == null ? _langs.Items.Cast<ListViewItem>().FirstOrDefault(i => i.Tag is LexerStyles l && l.Name == d.Lang.Name) : null);
    }
    static void Select(ListView l, object? i) { l.SelectedItem = i ?? l.Items.FirstOrDefault(); if (l.SelectedItem != null) l.ScrollIntoView(l.SelectedItem); }
    void Revert() { S.LightEditorTheme = _oldLight; S.DarkEditorTheme = _oldDark; (S.OverrideFg, S.OverrideBg, S.OverrideFont, S.OverrideSize, S.OverrideBold, S.OverrideItalic, S.OverrideUnderline) = (_oldOver[0], _oldOver[1], _oldOver[2], _oldOver[3], _oldOver[4], _oldOver[5], _oldOver[6]); App.Themes.Reload(); if (M.IsClosed) return; foreach (var v in M.Views) v.Relex(); M.SettingsApplied(false); }
    void Load() { _langs.Items.Clear(); _langs.Items.Add(new ListViewItem { Content = Ui_.L("Global Styles") }); foreach (var l in T.Lexers.OrderBy(l => l.Desc != "" ? l.Desc : l.Name, StringComparer.CurrentCultureIgnoreCase)) _langs.Items.Add(new ListViewItem { Content = l.Desc != "" ? l.Desc : l.Name, Tag = l }); Select(_langs, null); }
    LexerStyles? Lex => (_langs.SelectedItem as ListViewItem)?.Tag as LexerStyles;
    void Styles_() { _styles.Items.Clear(); foreach (var s in Lex?.Styles ?? T.Globals) _styles.Items.Add(new ListViewItem { Content = s.Name, Tag = s }); Select(_styles, null); } void Live() { _live.Stop(); _live.Start(); } void Touch() { _dirty = true; Live(); }
    void Edit()
    {
        if ((_styles.SelectedItem as ListViewItem)?.Tag is not StyleDef s) { _edit.Content = null; return; } bool over = Lex == null && s.Name == "Global override"; var p = Stack(12, Head((Lex != null ? (Lex.Desc != "" ? Lex.Desc : Lex.Name) + ": " : "") + s.Name));
        if (s.Fg is { } f) p.Children.Add(Color_("Foreground", f, v => s.Fg = v)); if (s.Bg is { } b) p.Children.Add(Color_("Background", b, v => s.Bg = v));
        bool font = Lex != null || s.FontStyle != null || s.Font != "" || s.Name is "Default Style" or "Global override"; if (font)
        {
            var fonts = new[] { "(theme default)" }.Concat(Fonts.Names).ToList(); if (s.Font != "" && !fonts.Contains(s.Font)) fonts.Insert(1, s.Font); p.Children.Add(Combo("Font", fonts, s.Font == "" ? 0 : fonts.IndexOf(s.Font), i => { s.Font = i == 0 ? "" : fonts[i]; Touch(); })); var sizes = new[] { 0, 5, 6, 7, 8, 9, 10, 11, 12, 14, 16, 18, 20, 22, 24, 26, 28 }.Append(s.FontSize ?? 0).Distinct().Order().ToList(); p.Children.Add(Combo("Size", sizes.Select(z => z == 0 ? "(theme default)" : z.ToString()), sizes.IndexOf(s.FontSize ?? 0), i => { s.FontSize = sizes[i] == 0 ? null : sizes[i]; Touch(); }));
            CheckBox K(string t, int bit) => Check(t, (s.FontStyle & bit) != 0, v => { s.FontStyle = (s.FontStyle ?? 0) & ~bit | (v ? bit : 0); Touch(); }); p.Children.Add(Row(8, K("Bold", 1), K("Italic", 2), K("Underline", 4)));
        }
        if (over) p.Children.Add(Card("Apply to every style", Check("Foreground color", S.OverrideFg, v => { S.OverrideFg = v; Live(); }), Check("Background color", S.OverrideBg, v => { S.OverrideBg = v; Live(); }), Check("Font", S.OverrideFont, v => { S.OverrideFont = v; Live(); }), Check("Size", S.OverrideSize, v => { S.OverrideSize = v; Live(); }), Check("Bold", S.OverrideBold, v => { S.OverrideBold = v; Live(); }), Check("Italic", S.OverrideItalic, v => { S.OverrideItalic = v; Live(); }), Check("Underline", S.OverrideUnderline, v => { S.OverrideUnderline = v; Live(); })));
        if (Lex is { } l)
        {
            var li = App.Languages.ByName(l.Name); p.Children.Add(Cols("*,*", 12, new TextBox { Header = Ui_.L("Default extensions"), Text = string.Join(' ', li?.Extensions ?? []), IsReadOnly = true }, Box("Extra extensions", l.UserExt, v => { l.UserExt = v; _dirty = true; })));
            if (s.KeywordClass is { Length: > 0 } kc) { TextBox A(string h, string t, bool ro) => new() { Header = h, Text = t, IsReadOnly = ro, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 130, IsSpellCheckEnabled = false }; var u = A("Your own keywords", s.UserKeywords, false); u.TextChanged += (_, _) => { s.UserKeywords = u.Text.Replace('\r', ' ').Trim(); Touch(); }; p.Children.Add(Cols("*,*", 12, A("Default keywords", li?.Keywords.GetValueOrDefault(kc, "") ?? "", true), u)); }
        }
        _edit.Content = p; ColorButton Color_(string n, uint v, Action<uint> set) { var c = new ColorButton(n, v); c.Picked += x => { set(x); Touch(); }; return c; }
    }
}
