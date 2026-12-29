using System.Xml.Linq;
using Caret.Core;
using Xunit;

namespace Caret.Core.Tests;

/// <summary>Bracepad's own windows look up Notepad++'s translations by their English wording.</summary>
public class TranslationTests
{
    static Localization Pair(string en, string other)
    {
        static string File_(string body) { var p = Path.GetTempFileName(); File.WriteAllText(p, $"<NotepadPlus><Native-Langue name=\"x\"><Dialog>{body}</Dialog></Native-Langue></NotepadPlus>"); return p; }
        string a = File_(en), b = File_(other); try { var l = Localization.Load(b); l.Pair(a, b); return l; } finally { File.Delete(a); File.Delete(b); }
    }
    static string List(params string[] names) => $"<ComboBox id=\"1\">{string.Concat(names.Select(n => $"<Element name=\"{n}\"/>"))}</ComboBox>";

    [Fact] public void Drop_down_entries_keep_their_own_translation()
    {
        var l = Pair(List("No action on", "Minimize to", "Close to"), List("Nichts", "Minimieren", "Schliessen"));
        Assert.Equal(["Nichts", "Minimieren", "Schliessen"], new[] { "No action on", "Minimize to", "Close to" }.Select(l.Text));
    }
    [Fact] public void Lists_of_different_length_stay_in_English()
    {
        var l = Pair(List("One", "Two", "Three"), List("Eins", "Drei")); Assert.Equal("Two", l.Text("Two"));
    }
    [Fact] public void The_commonest_translation_wins()
    {
        static string I(params string[] n) => string.Concat(n.Select((x, i) => $"<Item id=\"{i}\" name=\"{x}\"/>"));
        Assert.Equal("Aktivieren", Pair(I("Enable", "Enable", "Enable"), I("Hervorhebung", "Aktivieren", "Aktivieren")).Text("Enable"));
    }
    [Fact] public void Different_texts_of_one_list_never_get_the_same_translation()
    {
        var dir = AppContext.BaseDirectory; while (dir != null && !Directory.Exists(Path.Combine(dir, "src", "Caret", "Data", "localization"))) dir = Path.GetDirectoryName(dir);
        dir = Path.Combine(dir!, "src", "Caret", "Data", "localization"); var english = Path.Combine(dir, "english.xml"); var l = Localization.Load(Path.Combine(dir, "german.xml")); l.Pair(english, Path.Combine(dir, "german.xml"));
        Assert.Equal(["Minimieren in den", "Schließen in den"], new[] { "Minimize to", "Close to" }.Select(l.Text)); Assert.NotEqual("Hervorhebung aktivieren", l.Text("Enable"));
    }
}
