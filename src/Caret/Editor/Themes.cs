using Caret.Core;
namespace Caret;

/// <summary>Finds, loads and edits theme files (Notepad++ stylers format). There is one theme for light and one for dark.</summary>
public sealed class ThemeService
{
    readonly BuiltInThemes _builtIn = new(AppPaths.Data, App.Languages);
    ThemeFile? _light, _dark, _modelLight, _modelDark;
    ThemeFile ModelFor(bool dark) => dark ? _modelDark ??= _builtIn.Create("Dark")! : _modelLight ??= _builtIn.Create("Default")!;
    /// <summary>Supplies what the current theme has no colours for.</summary>
    public ThemeFile Model => ModelFor(Current.IsDark);
    public ThemeFile Current => CaretWindow.IsDark ? _dark ??= Load(App.Settings.DarkEditorTheme, "Dark") : _light ??= Load(App.Settings.LightEditorTheme, "Default");
    public string CurrentName => Current.Name;
    public static string UserFile(string name) => System.IO.Path.Combine(AppPaths.Themes, name + ".xml");
    public IEnumerable<string> Names()
    {
        var own = Directory.Exists(AppPaths.Themes) ? Directory.GetFiles(AppPaths.Themes, "*.xml").Select(f => System.IO.Path.GetFileNameWithoutExtension(f)) : [];
        return _builtIn.Names.Take(2).Concat(_builtIn.Names.Skip(2).Concat(own).OrderBy(n => n, StringComparer.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase);
    }
    /// <summary>A theme the person changed or added wins over the one that comes with the app. A name that no longer exists gives the fallback.</summary>
    ThemeFile Load(string name, string fallback)
    {
        foreach (var n in new[] { name, fallback })
        {
            if (File.Exists(UserFile(n))) try { var t = new ThemeFile(UserFile(n), n); t.MergeMissing(ModelFor(t.IsDark)); return t; } catch (Exception e) when (e is System.Xml.XmlException or IOException) { App.Log($"Theme {UserFile(n)}: {e.Message}"); }
            if (_builtIn.Create(n) is { } b) return b;
        }
        return _builtIn.Create(fallback)!;
    }
    /// <summary>Names of the theme that applies when a style configurator picks one; sets it for the active light/dark mode.</summary>
    public void Select(string name) { if (CaretWindow.IsDark) { App.Settings.DarkEditorTheme = name; _dark = null; } else { App.Settings.LightEditorTheme = name; _light = null; } }
    public void Reload() => _light = _dark = null;
    public void SaveCurrent() => Current.Save(UserFile(Current.Name));
}
