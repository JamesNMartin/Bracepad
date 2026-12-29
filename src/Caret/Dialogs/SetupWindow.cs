using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Caret.Core;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;
namespace Caret;

/// <summary>Installs, updates or removes Bracepad. The setup program unpacks everything and starts this.</summary>
public sealed partial class SetupWindow : CaretWindow
{
    readonly Installation _inst = new(); readonly bool _removing; string? _installed; bool _working;
    readonly TextBlock _head = Ui_.Text("", "SubtitleTextBlockStyle"), _intro = Ui_.Text(""); readonly InfoBar _problem = new() { IsClosable = false, Severity = InfoBarSeverity.Error }; readonly ProgressBar _progress = new() { Maximum = 1, Visibility = Visibility.Collapsed };
    readonly TextBox _folder = new() { Header = "Folder", IsSpellCheckEnabled = false }; readonly CheckBox _start, _desktop, _menu, _data; readonly StackPanel _options, _removal; readonly Button _main = new() { MinWidth = 120 }, _close = new() { MinWidth = 120, Content = "Cancel" };

    public SetupWindow(bool removing) : base(removing ? "Uninstall Bracepad" : "Bracepad Setup", 560, removing ? 360 : 500)
    {
        _removing = removing; if (Presenter is { } p) p.IsResizable = p.IsMaximizable = false; AppWindow.Closing += (_, e) => e.Cancel = _working;
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea; var size = AppWindow.Size; AppWindow.Move(new(area.X + Math.Max(0, (area.Width - size.Width) / 2), area.Y + Math.Max(0, (area.Height - size.Height) / 2)));
        var earlier = removing ? null : _inst.Current; var o = _inst.Suggested; bool former = !removing && earlier == null && _inst.HasFormer; static CheckBox C(string t, bool on) => Ui_.Check(t, on, _ => { });
        _start = C("Add to the Start menu", o.StartMenu); _desktop = C("Add to the desktop", o.Desktop); _menu = C("Show \"Edit with Bracepad\" in Explorer's right-click menu", o.ContextMenu); _data = C("Also delete my settings, session and backups of unsaved documents", false);
        _folder.Text = o.Folder; var browse = new Button { Content = "Browse…", VerticalAlignment = VerticalAlignment.Bottom }; browse.Click += async (_, _) => { if ((await new FolderPicker(AppWindow.Id).PickSingleFolderAsync())?.Path is { } d) _folder.Text = Path.GetFileName(d).Equals("Bracepad", StringComparison.OrdinalIgnoreCase) ? d : Path.Combine(d, "Bracepad"); };
        var row = Ui_.Cols("*,auto", 8, _folder, browse); row.Visibility = earlier == null ? Visibility.Visible : Visibility.Collapsed; _options = Ui_.Stack(8, row, _start, _desktop, _menu); _removal = Ui_.Stack(4, _data, Ui_.Styled("This can't be undone. Your own files always stay.", "Subtle"));
        (removing ? _options : _removal).Visibility = Visibility.Collapsed;
        (_head.Text, _main.Content) = removing ? ("Uninstall Bracepad", "Uninstall") : earlier == null ? ("Install Bracepad", "Install") : ("Update Bracepad", "Update");
        _intro.Text = removing ? "This removes Bracepad, its shortcuts and its entries in Explorer." : former ? $"Bracepad {MainWindow.Version} is the new name of Caret. It replaces Caret on this account and takes over your settings." : earlier == null ? $"Version {MainWindow.Version}. It is installed for you only, so no administrator is needed." : $"This updates Bracepad in {o.Folder} to version {MainWindow.Version}. Your settings stay.";
        _head.VerticalAlignment = VerticalAlignment.Center; var icon = new Image { Width = 48, Height = 48, Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri(Path.Combine(AppPaths.Exe, "Assets", "caret.png"))) };
        _main.Style = (Style)Application.Current.Resources["AccentButtonStyle"]; _main.Click += async (_, _) => await MainAsync(); _close.Click += (_, _) => Close();
        var body = Ui_.Stack(16, Ui_.Row(16, icon, _head), _intro, _problem, _options, _removal, _progress); body.Padding = new(24, 12, 24, 16); var foot = Ui_.Row(8, _main, _close); foot.HorizontalAlignment = HorizontalAlignment.Right; foot.Padding = new(24, 12, 24, 20);
        var g = new Grid(); g.RowDefinitions.Add(new() { Height = new(1, GridUnitType.Star) }); g.RowDefinitions.Add(new() { Height = GridLength.Auto }); g.Children.Add(new ScrollViewer { Content = body }); Grid.SetRow(foot, 1); g.Children.Add(foot); SetContent(g);
    }

    async Task MainAsync()
    {
        if (_installed != null) { Process.Start(new ProcessStartInfo(_installed) { WorkingDirectory = Path.GetDirectoryName(_installed) })?.Dispose(); Close(); return; }
        _problem.IsOpen = false; Work(true);
        try
        {
            if (_removing)
            {
                bool data = _data.IsChecked == true; if (data) await Task.Run(() => Installation.ThrowIfRunning(null));   // any copy may be using them
                await Task.Run(_inst.Uninstall); if (data) await Task.Run(DeleteData);
                (_head.Text, _intro.Text) = ("Bracepad was uninstalled", data ? "Your settings were deleted too." : "Your settings are still there if you install it again."); _removal.Visibility = _main.Visibility = Visibility.Collapsed;
            }
            else
            {
                var o = new InstallOptions(_folder.Text.Trim(), _start.IsChecked == true, _desktop.IsChecked == true, _menu.IsChecked == true); var progress = new Progress<double>(v => _progress.Value = v);
                await Task.Run(() => _inst.Install(AppContext.BaseDirectory, o, MainWindow.Version, progress)); Changed(); _installed = Path.Combine(_inst.Current!.Folder, Installation.Program);
                (_head.Text, _main.Content, _intro.Text) = ("Bracepad is installed", "Open Bracepad", $"It is in {_inst.Current.Folder}. To offer Bracepad for more kinds of files, open Preferences and choose File Association."); _options.Visibility = Visibility.Collapsed;
            }
            _close.Content = "Close";
        }
        catch (Exception e) when (Expected(e)) { (_problem.Message, _problem.IsOpen) = (e.Message, true); }
        finally { Work(false); }
    }
    void Work(bool on)
    {
        _working = on; _main.IsEnabled = _close.IsEnabled = !on; foreach (var c in new Control[] { _folder, _start, _desktop, _menu, _data }) c.IsEnabled = !on; _progress.IsIndeterminate = _removing; _progress.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
    }
    /// <summary>Only the folder on this PC. A cloud folder that other computers may use stays.</summary>
    static void DeleteData() { if (Directory.Exists(AppPaths.Usual)) Directory.Delete(AppPaths.Usual, true); FormerSettings.Delete(AppPaths.Former); }
    static void Changed() => Native.SHChangeNotify(0x08000000, 0, 0, 0);
    static bool Expected(Exception e) => e is IOException or UnauthorizedAccessException or COMException or Win32Exception or System.Security.SecurityException or ArgumentException or NotSupportedException;

    /// <summary>For --silent. Returns the exit code.</summary>
    public static int RunSilently(bool removing, string? folder)
    {
        try
        {
            var inst = new Installation(); if (removing) { inst.Uninstall(); Changed(); return 0; }
            var o = inst.Suggested; inst.Install(AppContext.BaseDirectory, folder == null ? o : o with { Folder = Path.GetFullPath(folder) }, MainWindow.Version); Changed(); return 0;
        }
        catch (Exception e) when (Expected(e)) { Console.Error.WriteLine(e.Message); return 1; }
    }
}
