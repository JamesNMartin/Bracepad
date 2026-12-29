using Caret.Core;
using Xunit;
namespace Caret.Core.Tests;

public class TranslationTests
{
    [Fact]
    public void ReadsALanguageFile()
    {
        var d = Directory.CreateTempSubdirectory("bracepad").FullName; try
        {
            File.WriteAllText(Path.Combine(d, "de.json"), """{ "name": "Deutsch", "texts": { "&File": "&Datei", "Find": "Suchen (&S)" } }"""); File.WriteAllText(Path.Combine(d, "broken.json"), "{ nope");
            var (name, file) = Assert.Single(Localization.Available(d)); Assert.Equal("Deutsch", name); var l = Localization.Load(file);
            Assert.Equal("&Datei", l.Menu("&File")); Assert.Equal("Suchen", l.Text("Find")); Assert.Equal("Match case", l.Text("Match case")); Assert.Equal("&Edit", l.Menu("&Edit")); Assert.Equal("Find", Localization.English.Text("Find"));
        }
        finally { Directory.Delete(d, true); }
    }
    [Theory, InlineData("検索(&F)", "検索"), InlineData("&Find", "Find"), InlineData("Cut && paste", "Cut & paste")]
    public void LeavesOutTheAccessKey(string text, string want) => Assert.Equal(want, Localization.Plain(text));
}
