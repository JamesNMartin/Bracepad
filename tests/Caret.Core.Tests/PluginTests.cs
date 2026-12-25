using System.Text;
using Caret.PluginApi;
using Caret.Plugins;
using Xunit;
namespace Caret.Core.Tests;

public class PluginTests
{
    static byte[] B(string s) => Encoding.UTF8.GetBytes(s); static string T(byte[] b) => Encoding.UTF8.GetString(b);
    [Fact] public void Base64_decode_accepts_missing_padding_and_line_breaks() => Assert.Equal("héllo wörld", T(MimePlugin.FromBase64(B("aMOpbGxv\r\nIHfDtnJsZA"), false)));
    [Theory] [InlineData("aGk")] [InlineData("aG k=")] [InlineData("a?==")] public void Strict_base64_refuses(string s) => Assert.Throws<FormatException>(() => MimePlugin.FromBase64(B(s), true));
    [Fact] public void Url_round_trip() { Assert.Equal("a%20b%C3%A9%26", T(MimePlugin.Url(B("a bé&"), "-_.~"))); Assert.Equal("a bé&", T(MimePlugin.UrlDecode(B("a%20b%C3%A9%26")))); Assert.Equal("100% %zz", T(MimePlugin.UrlDecode(B("100% %zz")))); }
    [Fact] public void Quoted_printable_round_trip() { var s = "Résumé = " + new string('x', 120) + " \r\nend\t"; var q = MimePlugin.QpEncode(B(s)); Assert.All(T(q).Split("\r\n"), l => Assert.True(l.Length <= 76)); Assert.Equal(s, T(MimePlugin.QpDecode(q))); }
    [Fact] public void By_line_keeps_line_ends() => Assert.Equal("[a]\r\n\r\n[b]\n", T(MimePlugin.ByLineBytes(B("a\r\n\r\nb\n"), l => B("[" + T(l) + "]"))));
    [Fact] public void Hex_accepts_common_separators() => Assert.Equal("ABC", T(ConverterPlugin.FromHex(B("0x41, 42-43"))));
    static readonly StyledRun[] Runs = [new("if", 0xFF0000, 0xFFFFFF, true, false, false, "Consolas", 10), new(" <a> {é}\r\n\t\\", 0x000000, 0xFFFFFF, false, false, false, "Consolas", 10)];
    [Fact] public void Html_is_escaped() { var h = ExportPlugin.Html(Runs, "a<b", 4); Assert.Contains("&lt;a&gt;", h); Assert.Contains("<title>a&lt;b</title>", h); Assert.Contains("color:#FF0000;font-weight:bold", h); }
    [Fact] public void Rtf_is_escaped_and_balanced() { var r = ExportPlugin.Rtf(Runs, 4); Assert.Contains(@"\{\u233?\}", r); Assert.Contains(@"\par", r); Assert.Contains(@"\tab \\", r); var x = r.Replace(@"\\", "").Replace(@"\{", "").Replace(@"\}", ""); Assert.Equal(x.Count(c => c == '{'), x.Count(c => c == '}')); }
}
