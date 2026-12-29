using Caret.Core;
using Xunit;
namespace Caret.Core.Tests;

public class UrlTests
{
    [Theory]
    [InlineData("see http://example.com now", "http://example.com")]
    [InlineData("HTTPS://Example.com/A?b=c&d=%20#top.", "HTTPS://Example.com/A?b=c&d=%20#top")]
    [InlineData("(more at https://example.com/a)", "https://example.com/a")]
    [InlineData("https://en.wikipedia.org/wiki/Caret_(computing), next", "https://en.wikipedia.org/wiki/Caret_(computing)")]
    [InlineData("[text](https://example.com/x_(y)) and", "https://example.com/x_(y)")]
    [InlineData("<a href=\"http://a.b/c\">x</a>", "http://a.b/c")]
    [InlineData("<a href='http://a.b/c'>it's</a>", "http://a.b/c")]
    [InlineData("<http://a.b/c>", "http://a.b/c")]
    [InlineData("http://[2001:db8::1]:8080/x", "http://[2001:db8::1]:8080/x")]
    [InlineData("http://user:pw@host:80/~me/a;b=1,2!", "http://user:pw@host:80/~me/a;b=1,2")]
    [InlineData("really?! https://a.b/?q=1...", "https://a.b/?q=1")]
    [InlineData("mailto:me@example.com, ftp://files.example.com/x", "mailto:me@example.com|ftp://files.example.com/x")]
    [InlineData("file:///C:/My%20Files/a.txt", "file:///C:/My%20Files/a.txt")]
    [InlineData("https://пример.рф/путь и", "https://пример.рф/путь")]
    [InlineData("https://例え.jp/テスト。次", "https://例え.jp/テスト")]
    [InlineData("https://a.b/😀 x", "https://a.b/😀")]
    [InlineData("go to www.example.com/a, please", "www.example.com/a")]
    [InlineData("http://www.example.com:81/a", "http://www.example.com:81/a")]
    [InlineData("http://a.b\thttp://c.d\nhttp://e.f", "http://a.b|http://c.d|http://e.f")]
    [InlineData("**http://a.b**", "http://a.b")]
    [InlineData("http:// and https://. and mailto: x", "")]
    [InlineData("xhttp://a.b awww.a.b me@www.a.b time 12:30 a::b", "")]
    [InlineData("", "")]
    public void FindsLinks(string text, string want) => Assert.Equal(want, string.Join('|', UrlScanner.Find(text).Select(l => text[l.Start..l.End])));

    [Fact]
    public void FindsLinksWithSchemesOfYourOwn()
    {
        const string text = "ssh://me@host tel:+123 git://a/b skype:me"; string F(string? s) => string.Join('|', UrlScanner.Find(text, s).Select(l => text[l.Start..l.End]));
        Assert.Equal("ssh://me@host|tel:+123|git://a/b", F("ssh:// tel:  git")); Assert.Equal("", F(null));
    }
    [Fact]
    public void LongTextsStayFast()
    {
        var text = string.Concat(Enumerable.Repeat("a:b http://x.y/(z) ((((", 50000)); var w = System.Diagnostics.Stopwatch.StartNew(); Assert.Equal(50000, UrlScanner.Find(text).Count); Assert.True(w.Elapsed.TotalSeconds < 10);
    }
}
