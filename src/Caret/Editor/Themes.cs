using Caret.Core;
namespace Caret;

/// <summary>Finds, loads and edits theme files (Notepad++ stylers format). There is one theme for light and one for dark.</summary>
public sealed class ThemeService
{
    ThemeFile? _light, _dark; ThemeFile? _model;
    public ThemeFile Model => _model ??= new(System.IO.Path.Combine(AppPaths.Data, "stylers.model.xml"), "Default");
    public ThemeFile Current => CaretWindow.IsDark ? _dark ??= Load(App.Settings.DarkEditorTheme, "DarkModeDefault") : _light ??= Load(App.Settings.LightEditorTheme, "Default");
    public string CurrentName => CaretWindow.IsDark ? App.Settings.DarkEditorTheme : App.Settings.LightEditorTheme;
    public static string UserFile(string name) => System.IO.Path.Combine(AppPaths.Themes, name + ".xml");
    static string BuiltIn(string name) => name == "Default" ? System.IO.Path.Combine(AppPaths.Data, "stylers.model.xml") : System.IO.Path.Combine(AppPaths.Data, "themes", name + ".xml");
    public static IEnumerable<string> Names()
    {
        IEnumerable<string> F(string d) => Directory.Exists(d) ? Directory.GetFiles(d, "*.xml").Select(f => System.IO.Path.GetFileNameWithoutExtension(f)) : [];
        return new[] { "Default" }.Concat(F(System.IO.Path.Combine(AppPaths.Data, "themes")).Concat(F(AppPaths.Themes)).Where(n => n != "Default").Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.OrdinalIgnoreCase));
    }
    ThemeFile Load(string name, string fallback)
    {
        foreach (var n in new[] { name, fallback })
            foreach (var f in new[] { UserFile(n), BuiltIn(n) })
                if (File.Exists(f)) try { return Prepare(new ThemeFile(f, n), f == BuiltIn(n)); } catch (Exception e) when (e is System.Xml.XmlException or IOException) { App.Log($"Theme {f}: {e.Message}"); }
        return Prepare(new(System.IO.Path.Combine(AppPaths.Data, "stylers.model.xml"), "Default"), true);
    }
    ThemeFile Prepare(ThemeFile t, bool builtIn)
    {
        t.MergeMissing(Model);
        if (builtIn && t.Default is { Font: "Courier New" or "" } d) { d.Font = "Cascadia Mono"; d.FontSize ??= 10; }   // the Windows 11 monospace face reads better than Courier on a WinUI surface
        return t;
    }
    /// <summary>Names of the theme that applies when a style configurator picks one; sets it for the active light/dark mode.</summary>
    public void Select(string name) { if (CaretWindow.IsDark) { App.Settings.DarkEditorTheme = name; _dark = null; } else { App.Settings.LightEditorTheme = name; _light = null; } }
    public void Reload() => _light = _dark = null;
    public void SaveCurrent() => Current.Save(UserFile(Current.Name));
}
