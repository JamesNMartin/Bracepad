using Caret.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
namespace Caret;

public sealed partial class ShortcutWindow : ToolWindow
{
    /// <summary>One row, whatever kind of command it stands for.</summary>
    sealed record Entry(string Name, Func<List<KeyCombo>> Get, Action<List<KeyCombo>> Set, string Scope, Func<List<KeyCombo>>? Defaults = null, Action? Delete = null, Action<string>? Rename = null);
    readonly SelectorBar _tabs = new(); readonly ListView _l = new() { SelectionMode = ListViewSelectionMode.Single }; readonly TextBox _filter = new() { PlaceholderText = Ui_.L("Filter by name or keys") }; readonly TextBlock _info = Ui_.Styled("", "Subtle"); readonly Button _mod, _clear, _reset, _del; List<Entry> _all = []; int _tab;
    static readonly string[] Names = ["Main menu", "Macros", "Run commands", "Plugin commands", "Scintilla commands"];
    public ShortcutWindow(MainWindow m, int tab) : base("Keyboard shortcuts", 820, 620, m)
    {
        foreach (var n in Names) _tabs.Items.Add(new SelectorBarItem { Text = Ui_.L(n) }); _tabs.SelectionChanged += (_, _) => { _tab = _tabs.Items.IndexOf(_tabs.SelectedItem); Fill(); }; _filter.TextChanged += (_, _) => Fill(); _l.SelectionChanged += (_, _) => Select(); _l.DoubleTapped += (_, _) => _ = App.Run(ModifyAsync);
        _mod = Ui_.Btn("Modify…", ModifyAsync, true); _clear = Ui_.Btn("Clear", () => { if (Cur is { } e) { e.Set([]); Save(); } }); _reset = Ui_.Btn("Reset", () => { if (Cur is { Defaults: { } d } e) { e.Set([.. d()]); Save(); } }); _del = Ui_.Btn("Delete", async () => { if (Cur is { Delete: { } x } e && await ConfirmAsync("Delete", $"Delete \"{e.Name}\"?", "Delete")) { x(); Save(); } });
        var g = new Grid { RowSpacing = 8 }; foreach (var h in new[] { GridLength.Auto, GridLength.Auto, new(1, GridUnitType.Star), GridLength.Auto }) g.RowDefinitions.Add(new() { Height = h }); int r = 0; foreach (var e in new FrameworkElement[] { _tabs, _filter, _l, _info }) { Grid.SetRow(e, r++); g.Children.Add(e); } _info.MinHeight = 34; Layout(g, _mod, _clear, _reset, _del, Ui_.Btn("Close", Close)); _tab = tab; _tabs.SelectedItem = _tabs.Items[tab]; Fill();
    }
    Entry? Cur => (_l.SelectedItem as FrameworkElement)?.Tag as Entry;
    static List<KeyCombo> One(KeyCombo k) => k.IsEmpty ? [] : [k];
    IEnumerable<Entry> Load(int t) => t switch
    {
        0 => MainWindow.AllMenuCommands().DistinctBy(c => c.Id).Select(c => { var k = App.Keys.Menu.TryGetValue(c.Id, out var x) ? x : App.Keys.Menu[c.Id] = new() { Id = c.Id }; return new Entry(c.Path, () => k.Keys, v => k.Keys = v, Names[0], () => k.Defaults); }),
        1 => App.Keys.Macros.Select(x => new Entry(x.Name, () => One(x.Key), v => x.Key = v.FirstOrDefault(), Names[1], null, () => App.Keys.Macros.Remove(x), n => x.Name = n)),
        2 => App.Keys.Commands.Select(x => new Entry(x.Name, () => One(x.Key), v => x.Key = v.FirstOrDefault(), Names[2], null, () => App.Keys.Commands.Remove(x), n => x.Name = n)),
        3 => M.PluginCommands.Where(c => c.Run != null).Select(c => new Entry($"{c.Plugin} › {c.Name}", () => One(c.Key), v => M.SetPluginKey(c, v.FirstOrDefault()), Names[3], () => One(c.Default))),
        _ => App.Keys.Editor.Select(x => new Entry(x.Name, () => x.Keys, v => x.Keys = v, Names[4], () => x.Defaults))
    };
    void Fill()
    {
        var keep = Cur?.Name; _all = [.. Enumerable.Range(0, 5).SelectMany(Load)]; var q = _filter.Text.Trim(); _l.Items.Clear();
        foreach (var e in _all.Where(e => e.Scope == Names[_tab])) { var keys = string.Join(" or ", e.Get()); if (q != "" && !e.Name.Contains(q, StringComparison.CurrentCultureIgnoreCase) && !keys.Contains(q, StringComparison.OrdinalIgnoreCase)) continue; bool bad = Conflicts(e).Any(); var kt = new TextBlock { Text = keys }; if (bad) kt.Style = (Style)Application.Current.Resources["Critical"]; var g = Ui_.Cols("*,220", 12, new TextBlock { Text = e.Name, TextTrimming = TextTrimming.CharacterEllipsis }, kt); g.Tag = e; Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(g, e.Name + " " + keys); _l.Items.Add(g); if (e.Name == keep) _l.SelectedItem = g; } Select();
    }
    IEnumerable<Entry> Conflicts(Entry e) => e.Get().SelectMany(k => _all.Where(o => !(o.Scope == e.Scope && o.Name == e.Name) && o.Get().Contains(k) && !(e.Scope == Names[4] ^ o.Scope == Names[4] && Mirrors(e, o)))).Distinct();
    /// <summary>Editor commands such as SCI_CUT share their keys with the Edit menu on purpose.</summary>
    static bool Mirrors(Entry a, Entry b) { var (s, o) = a.Scope == Names[4] ? (a, b) : (b, a); return App.Keys.Editor.FirstOrDefault(x => x.Name == s.Name) is { MenuId: > 0 } sb && o.Scope == Names[0] && MainWindow.AllMenuCommands().Any(c => c.Id == sb.MenuId && c.Path == o.Name); }
    void Select() { var e = Cur; _mod.IsEnabled = _clear.IsEnabled = e != null; _reset.IsEnabled = e?.Defaults != null; _del.IsEnabled = e?.Delete != null; var c = e == null ? [] : Conflicts(e).ToList(); _info.Text = e == null ? "Select a command to change its shortcut." : c.Count == 0 ? "No shortcut conflicts for this command." : "Also used by: " + string.Join(", ", c.Select(x => $"{x.Name} ({x.Scope})")); }
    void Save() { App.SaveKeys(); M.RebuildMenu(); foreach (var v in M.Views) v.ApplyKeys(); Fill(); }
    async Task ModifyAsync()
    {
        if (Cur is not { } e) return; if (e.Scope == Names[4]) { await EditorKeysAsync(e); return; } if (await AskAsync(this, "Shortcut", e.Name, e.Get().FirstOrDefault(), e.Rename != null, k => Users(k, e)) is not { } r) return; if (e.Rename != null && r.name != "") e.Rename(r.name); e.Set([.. One(r.key), .. e.Get().Skip(1)]); Save();
    }
    string? Users(KeyCombo k, Entry e) { var l = _all.Where(o => !(o.Scope == e.Scope && o.Name == e.Name) && o.Get().Contains(k)).Select(o => o.Name).ToList(); return l.Count == 0 ? null : "Already used by: " + string.Join(", ", l); }
    async Task EditorKeysAsync(Entry e)
    {
        var keys = e.Get().ToList(); var list = new ListView { Height = 130, SelectionMode = ListViewSelectionMode.Single }; void Show() { list.Items.Clear(); foreach (var k in keys) list.Items.Add(k.ToString()); } Show(); var pick = new KeyPicker(default); var warn = Ui_.Styled("", "Critical"); pick.Changed += () => warn.Text = pick.Value.IsEmpty ? "" : Users(pick.Value, e) ?? "";
        if (await DialogAsync(e.Name, Ui_.Stack(10, list, pick, warn, Ui_.Row(8, Ui_.Btn("Add", () => { if (!pick.Value.IsEmpty && !keys.Contains(pick.Value)) { keys.Add(pick.Value); Show(); } }), Ui_.Btn("Remove", () => { if (list.SelectedIndex >= 0) { keys.RemoveAt(list.SelectedIndex); Show(); } }))), "OK") == ContentDialogResult.Primary) { e.Set(keys); Save(); }
    }
    public static async Task<(string name, KeyCombo key)?> AskAsync(CaretWindow owner, string title, string name, KeyCombo key, bool rename = true, Func<KeyCombo, string?>? users = null)
    {
        users ??= k => App.Keys.Menu.Values.Where(m => m.Keys.Contains(k)).Select(m => "Already used by: " + MainWindow.CommandText(m.Id)).FirstOrDefault(); var box = new TextBox { Header = Ui_.L("Name"), Text = name, IsEnabled = rename }; var pick = new KeyPicker(key); var warn = Ui_.Styled("", "Critical"); void Check() => warn.Text = pick.Value.IsEmpty ? "" : users(pick.Value) ?? (!pick.Value.Ctrl && !pick.Value.Alt && pick.Value.Key is < 0x70 and > 0x2F ? "This key alone would no longer type its character." : ""); pick.Changed += Check; Check();
        var r = await owner.DialogAsync(title, Ui_.Stack(12, box, pick, warn), "OK", init: d => { void V() => d.IsPrimaryButtonEnabled = !rename || box.Text.Trim() != ""; box.TextChanged += (_, _) => V(); d.Opened += (_, _) => V(); }); return r == ContentDialogResult.Primary ? (box.Text.Trim(), pick.Value) : null;
    }
}
