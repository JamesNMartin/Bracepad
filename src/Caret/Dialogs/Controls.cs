using Caret.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
namespace Caret;

/// <summary>Edits one key combination: press it in the box, or build it from the check boxes and list.</summary>
public sealed partial class KeyPicker : StackPanel
{
    readonly CheckBox _c, _a, _s; readonly ComboBox _k = new() { Width = 150 }; readonly TextBox _press = new() { PlaceholderText = Ui_.L("Press the keys here"), IsReadOnly = true, Width = 190 }; readonly List<int> _codes = [0]; bool _busy; public event Action? Changed; public KeyCombo Value { get; private set; }
    public KeyPicker(KeyCombo v)
    {
        Spacing = 8; _c = new() { Content = "Ctrl", MinWidth = 70 }; _a = new() { Content = "Alt", MinWidth = 70 }; _s = new() { Content = "Shift", MinWidth = 70 }; _k.Items.Add("None"); foreach (var (code, n) in KeyNames.All) if (code != 0) { _codes.Add(code); _k.Items.Add(n); } Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_k, "Key"); Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_press, "Press the shortcut keys");
        foreach (var b in new[] { _c, _a, _s }) b.Click += (_, _) => Read(); _k.SelectionChanged += (_, _) => Read();
        _press.PreviewKeyDown += (_, e) => { int k = (int)e.Key; if (k is 9 or 27 && !Down(17) && !Down(18)) return; e.Handled = true; if (k is 16 or 17 or 18 or 91 or 92) return; Set(new(Down(17), Down(18), Down(16), k)); }; Children.Add(_press); Children.Add(Ui_.Row(8, _c, _a, _s, _k)); Set(v, false);
    }
    static bool Down(int k) => Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread((Windows.System.VirtualKey)k).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
    void Read() { if (_busy) return; int k = _k.SelectedIndex <= 0 ? 0 : _codes[_k.SelectedIndex]; Value = k == 0 ? default : new(_c.IsChecked == true, _a.IsChecked == true, _s.IsChecked == true, k); _press.Text = Value.ToString(); Changed?.Invoke(); }
    void Set(KeyCombo v, bool raise = true) { _busy = true; _c.IsChecked = v.Ctrl; _a.IsChecked = v.Alt; _s.IsChecked = v.Shift; int i = _codes.IndexOf(v.Key); if (i < 0) { _codes.Add(v.Key); _k.Items.Add(KeyNames.Name(v.Key)); i = _codes.Count - 1; } _k.SelectedIndex = i; Value = v; _press.Text = v.ToString(); _busy = false; if (raise) Changed?.Invoke(); }
}

/// <summary>A colour swatch that opens a colour picker.</summary>
public sealed partial class ColorButton : DropDownButton
{
    readonly Border _sw = new() { Width = 34, Height = 18, CornerRadius = new(3), BorderThickness = new(1), BorderBrush = Ui_.Brush(0x808080, 120) }; uint _v; public event Action<uint>? Picked;
    public ColorButton(string name, uint v)
    {
        name = Ui_.L(name); Content = Ui_.Row(10, _sw, new TextBlock { Text = name }); Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(this, name); Value = v; ColorPicker? p = null; bool busy = false;
        var f = new Flyout(); f.Opening += (_, _) => { if (p == null) { p = new() { IsAlphaEnabled = false, IsMoreButtonVisible = false, ColorSpectrumShape = ColorSpectrumShape.Ring, IsColorChannelTextInputVisible = true }; p.ColorChanged += (_, a) => { if (busy) return; Value = (uint)(a.NewColor.R << 16 | a.NewColor.G << 8 | a.NewColor.B); Picked?.Invoke(_v); }; f.Content = p; } busy = true; p.Color = Ui_.Color(_v); busy = false; }; Flyout = f;
    }
    public uint Value { get => _v; set { _v = value; _sw.Background = Ui_.Brush(value); } }
}
static class Fonts { static string[]? _n; public static string[] Names => _n ??= [.. System.Drawing.FontFamily.Families.Select(f => f.Name).Where(n => n != "").Distinct().Order(StringComparer.CurrentCultureIgnoreCase)]; }
