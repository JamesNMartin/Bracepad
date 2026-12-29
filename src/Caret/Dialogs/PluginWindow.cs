using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static Caret.Ui_;
namespace Caret;

public sealed partial class PluginWindow : ToolWindow
{
    readonly StackPanel _list = new() { Spacing = 8 };
    public PluginWindow(MainWindow m) : base("Plugins Admin", 680, 560, m)
    {
        Layout(Scroll(Stack(12, Styled("Bracepad loads .NET plugins built on Caret.PluginApi. Notepad++'s own plugins are native programs and can't be loaded. Changes take effect after a restart.", "Subtle"), _list)), Btn("Import…", () => { m.Execute(Core.Cmd.IDM_SETTING_IMPORTPLUGIN); }), Btn("Open folder", () => m.Execute(Core.Cmd.IDM_SETTING_OPENPLUGINSDIR)), Btn("Close", Close)); Fill();
    }
    void Fill()
    {
        _list.Children.Clear(); void Item(string key, string name, string info, string? file) { var sw = new ToggleSwitch { IsOn = !S.DisabledPlugins.Contains(key), OnContent = "On", OffContent = Ui_.L("Off"), MinWidth = 0 }; Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(sw, name); sw.Toggled += (_, _) => { if (sw.IsOn) S.DisabledPlugins.Remove(key); else if (!S.DisabledPlugins.Contains(key)) S.DisabledPlugins.Add(key); App.SaveSettings(); }; var del = file == null ? null : Icon("\uE74D", "Remove " + name, () => _ = App.Run(async () => { if (!await ConfirmAsync("Remove plugin", $"Move \"{name}\" to the recycle bin?", "Remove")) return; if (!Native.Recycle(Hwnd, System.IO.Path.GetDirectoryName(file)!)) { S.DisabledPlugins.Add(key); App.SaveSettings(); await InfoAsync("Remove plugin", "The plugin is in use, so it was turned off instead. Remove it again after a restart."); } Fill(); })); _list.Children.Add(new Border { Style = (Style)Application.Current.Resources["Card"], Padding = new(14, 8, 14, 8), Child = Cols("*,auto,auto", 8, Stack(2, Text(name), Styled(info, "Subtle")), sw, del ?? new Button { Visibility = Visibility.Collapsed }) }); }
        foreach (var n in new[] { "Export", "MIME Tools", "Converter" }) Item(n, n, "Included with Bracepad", null); foreach (var f in MainWindow.PluginFiles()) { var key = System.IO.Path.GetFileNameWithoutExtension(f); var p = M.Plugins.FirstOrDefault(x => x.Module == key); Item(key, p?.Plugin.Name ?? key, p != null ? "Version " + p.Version : "Not loaded", f); } foreach (var e in M.PluginErrors) _list.Children.Add(Styled(e, "Critical"));
    }
}
