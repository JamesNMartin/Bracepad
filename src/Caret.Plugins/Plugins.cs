using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Text;
using Caret.PluginApi;
namespace Caret.Plugins;

/// <summary>Stand-in for NppExport: the coloured document as HTML or RTF.</summary>
public sealed class ExportPlugin : ICaretPlugin
{
    ICaretHost _h = null!; public string Name => "Export"; public void Initialize(ICaretHost host) => _h = host;
    public IReadOnlyList<PluginCommand> Commands => [new("Export to RTF", () => _ = Save("rtf")), new("Export to HTML", () => _ = Save("html")), PluginCommand.Separator, new("Copy RTF to clipboard", () => Copy(false, true)), new("Copy HTML to clipboard", () => Copy(true, false)), new("Copy all formats to clipboard", () => Copy(true, true))];
    IReadOnlyList<StyledRun> Runs => _h.StyledText(_h.HasSelection);
    async Task Save(string ext) { try { var r = Runs; if (await _h.PickSaveFileAsync(Path.GetFileNameWithoutExtension(_h.CurrentFile) + "." + ext) is not { } f) return; await File.WriteAllTextAsync(f, ext == "rtf" ? Rtf(r, _h.TabWidth) : Html(r, Path.GetFileName(_h.CurrentFile), _h.TabWidth)); _h.Status("Exported to " + f); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _h.Status(e.Message, true); } }
    void Copy(bool html, bool rtf) { var r = Runs; if (r.Count == 0) return; _h.SetClipboard(string.Concat(r.Select(x => x.Text)), html ? Body(r, _h.TabWidth) : null, rtf ? Rtf(r, _h.TabWidth) : null); _h.Status("Copied to the clipboard."); }
    static uint PageBack(IReadOnlyList<StyledRun> r) => r.Count == 0 ? 0xFFFFFF : r.GroupBy(x => x.Back).MaxBy(g => g.Sum(x => x.Text.Length))!.Key;
    static string N(double v) => v.ToString(CultureInfo.InvariantCulture);
    public static string Body(IReadOnlyList<StyledRun> r, int tab)
    {
        if (r.Count == 0) return ""; uint bg = PageBack(r); var sb = new StringBuilder($"<pre style=\"margin:0;padding:8px;background:#{bg:X6};color:#{r[0].Fore:X6};font-family:'{WebUtility.HtmlEncode(r[0].Font)}',monospace;font-size:{N(r[0].Size)}pt;tab-size:{tab}\">");
        foreach (var x in r) { sb.Append($"<span style=\"color:#{x.Fore:X6}"); if (x.Back != bg) sb.Append($";background:#{x.Back:X6}"); if (x.Bold) sb.Append(";font-weight:bold"); if (x.Italic) sb.Append(";font-style:italic"); if (x.Underline) sb.Append(";text-decoration:underline"); if (x.Font != r[0].Font) sb.Append($";font-family:'{WebUtility.HtmlEncode(x.Font)}'"); if (x.Size != r[0].Size) sb.Append($";font-size:{N(x.Size)}pt"); sb.Append("\">").Append(WebUtility.HtmlEncode(x.Text.Replace("\r\n", "\n").Replace('\r', '\n'))).Append("</span>"); } return sb.Append("</pre>").ToString();
    }
    public static string Html(IReadOnlyList<StyledRun> r, string title, int tab) => $"<!DOCTYPE html>\n<html>\n<head><meta charset=\"utf-8\"><title>{WebUtility.HtmlEncode(title)}</title></head>\n<body style=\"margin:0;background:#{PageBack(r):X6}\">\n{Body(r, tab)}\n</body>\n</html>\n";
    public static string Rtf(IReadOnlyList<StyledRun> r, int tab)
    {
        var fonts = r.Select(x => x.Font).Distinct().ToList(); var cols = r.SelectMany(x => new[] { x.Fore, x.Back }).Distinct().ToList(); uint bg = PageBack(r); var sb = new StringBuilder(@"{\rtf1\ansi\ansicpg1252\uc1\deff0{\fonttbl"); for (int i = 0; i < fonts.Count; i++) sb.Append($@"{{\f{i}\fmodern {new string([.. fonts[i].Where(c => c is not ('{' or '}' or '\\' or ';') && c < 128)])};}}"); sb.Append(@"}{\colortbl ;"); foreach (var c in cols) sb.Append($@"\red{c >> 16 & 255}\green{c >> 8 & 255}\blue{c & 255};"); sb.Append($"}}\\deftab{Math.Max(1, tab) * 120}\\pard\n");
        foreach (var x in r)
        {
            sb.Append($@"{{\f{fonts.IndexOf(x.Font)}\fs{(int)Math.Round(x.Size * 2)}\cf{cols.IndexOf(x.Fore) + 1}"); if (x.Back != bg || bg != 0xFFFFFF) sb.Append($@"\highlight{cols.IndexOf(x.Back) + 1}\cb{cols.IndexOf(x.Back) + 1}"); if (x.Bold) sb.Append(@"\b"); if (x.Italic) sb.Append(@"\i"); if (x.Underline) sb.Append(@"\ul"); sb.Append(' ');
            foreach (char c in x.Text.Replace("\r\n", "\n").Replace('\r', '\n')) sb.Append(c switch { '\n' => "\\par\n", '\t' => "\\tab ", '\\' or '{' or '}' => "\\" + c, < (char)128 => c.ToString(), _ => $"\\u{(short)c}?" }); sb.Append('}');
        }
        return sb.Append('}').ToString();
    }
}

/// <summary>Stand-in for mimeTools.</summary>
public sealed class MimePlugin : ICaretPlugin
{
    ICaretHost _h = null!; public string Name => "MIME Tools"; public void Initialize(ICaretHost host) => _h = host;
    public IReadOnlyList<PluginCommand> Commands => [
        C("Base64 Encode", b => A(Convert.ToBase64String(b).TrimEnd('='))), C("Base64 Encode with padding", b => A(Convert.ToBase64String(b))), C("Base64 Encode with Unix EOL", b => A(Wrap(Convert.ToBase64String(b), 64, "\n"))), C("Base64 Encode by line", b => ByLine(b, l => Convert.ToBase64String(l))), C("Base64 Decode", b => FromBase64(b, false)), C("Base64 Decode strict", b => FromBase64(b, true)), C("Base64 Decode by line", b => ByLineBytes(b, l => FromBase64(l, false))), PluginCommand.Separator,
        C("Base64 URL Safe Encode", b => A(Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_'))), C("Base64 URL Safe Decode", b => FromBase64(A(Encoding.Latin1.GetString(b).Replace('-', '+').Replace('_', '/')), false)), PluginCommand.Separator, C("Quoted-printable Encode", QpEncode), C("Quoted-printable Decode", QpDecode), PluginCommand.Separator,
        C("URL Encode (RFC1738)", b => Url(b, "$-_.+!*'(),;/?:@=&#%")), C("URL Encode (Extended)", b => Url(b, "-_.~")), C("URL Encode (Full)", b => A(string.Concat(b.Select(x => $"%{x:X2}")))), C("URL Encode by line (RFC1738)", b => ByLineBytes(b, l => Url(l, "$-_.+!*'(),;/?:@=&#%"))), C("URL Encode by line (Extended)", b => ByLineBytes(b, l => Url(l, "-_.~"))), C("URL Encode by line (Full)", b => ByLineBytes(b, l => A(string.Concat(l.Select(x => $"%{x:X2}"))))), C("URL Decode", UrlDecode), PluginCommand.Separator, C("SAML Decode", Saml)];
    PluginCommand C(string n, Func<byte[], byte[]> f) => new(n, () => { if (_h.ReadOnly) { _h.Status("This document is read-only.", true); return; } if (!_h.HasSelection) { _h.Status("Select some text first."); return; } try { _h.SelectionBytes = f(_h.SelectionBytes); } catch (Exception e) when (e is FormatException or InvalidDataException) { _h.Status(e.Message, true); } });
    static byte[] A(string s) => Encoding.Latin1.GetBytes(s); static string Wrap(string s, int n, string eol) => string.Join(eol, s.Chunk(n).Select(c => new string(c)));
    static byte[] ByLine(byte[] b, Func<byte[], string> f) => ByLineBytes(b, l => A(f(l)));
    public static byte[] ByLineBytes(byte[] b, Func<byte[], byte[]> f) { var o = new List<byte>(); int s = 0; for (int i = 0; i <= b.Length; i++) if (i == b.Length || b[i] is 10 or 13) { if (i > s) o.AddRange(f(b[s..i])); if (i < b.Length) o.Add(b[i]); s = i + 1; } return [.. o]; }
    public static byte[] FromBase64(byte[] b, bool strict) { var s = Encoding.Latin1.GetString(b); if (strict) { if (s.Any(char.IsWhiteSpace) || s.Length % 4 != 0) throw new FormatException("The selection is not strict Base64 (length or white space)."); } else s = string.Concat(s.Where(c => !char.IsWhiteSpace(c))).TrimEnd('='); if (!strict) s = s.PadRight((s.Length + 3) / 4 * 4, '='); try { return Convert.FromBase64String(s); } catch (FormatException) { throw new FormatException("The selection is not valid Base64."); } }
    public static byte[] Url(byte[] b, string safe) => A(string.Concat(b.Select(x => char.IsAsciiLetterOrDigit((char)x) || x < 128 && safe.Contains((char)x) ? ((char)x).ToString() : $"%{x:X2}")));
    public static byte[] UrlDecode(byte[] b) { var o = new List<byte>(b.Length); for (int i = 0; i < b.Length; i++) if (b[i] == '%' && i + 2 < b.Length && Hex(b[i + 1]) is >= 0 and var h && Hex(b[i + 2]) is >= 0 and var l) { o.Add((byte)(h << 4 | l)); i += 2; } else o.Add(b[i]); return [.. o]; }
    static int Hex(byte c) => char.IsAsciiHexDigit((char)c) ? Convert.ToInt32(((char)c).ToString(), 16) : -1;
    public static byte[] QpEncode(byte[] b)
    {
        var sb = new StringBuilder(); int col = 0; for (int i = 0; i < b.Length; i++) { if (b[i] is 13 or 10) { sb.Append((char)b[i]); col = 0; continue; } bool endWs = b[i] is 32 or 9 && (i + 1 == b.Length || b[i + 1] is 13 or 10); var t = b[i] is >= 33 and <= 126 and not (byte)'=' || b[i] is 32 or 9 && !endWs ? ((char)b[i]).ToString() : $"={b[i]:X2}"; if (col + t.Length > 75) { sb.Append("=\r\n"); col = 0; } sb.Append(t); col += t.Length; } return A(sb.ToString());
    }
    public static byte[] QpDecode(byte[] b) { var o = new List<byte>(b.Length); for (int i = 0; i < b.Length; i++) { if (b[i] != '=') { o.Add(b[i]); continue; } if (i + 2 < b.Length && b[i + 1] == 13 && b[i + 2] == 10) { i += 2; continue; } if (i + 1 < b.Length && b[i + 1] is 10 or 13 && i + 1 < b.Length) { i++; continue; } if (i + 2 < b.Length && Hex(b[i + 1]) is >= 0 and var h && Hex(b[i + 2]) is >= 0 and var l) { o.Add((byte)(h << 4 | l)); i += 2; } else o.Add(b[i]); } return [.. o]; }
    static byte[] Saml(byte[] b) { var raw = FromBase64(UrlDecode(b), false); if (raw.Length > 0 && raw[0] == '<') return raw; using var d = new DeflateStream(new MemoryStream(raw), CompressionMode.Decompress); using var o = new MemoryStream(); d.CopyTo(o); return o.ToArray(); }
}

/// <summary>Stand-in for NppConverter.</summary>
public sealed class ConverterPlugin : ICaretPlugin
{
    ICaretHost _h = null!; public string Name => "Converter"; public void Initialize(ICaretHost host) => _h = host;
    public IReadOnlyList<PluginCommand> Commands => [new("ASCII → HEX", () => Do(b => Encoding.ASCII.GetBytes(Convert.ToHexString(b)))), new("ASCII → HEX (with spaces)", () => Do(b => Encoding.ASCII.GetBytes(string.Join(' ', b.Select(x => x.ToString("X2")))))), new("HEX → ASCII", () => Do(FromHex)), PluginCommand.Separator, new("Convert a value…", () => _ = Panel())];
    void Do(Func<byte[], byte[]> f) { if (_h.ReadOnly) { _h.Status("This document is read-only.", true); return; } if (!_h.HasSelection) { _h.Status("Select some text first."); return; } try { _h.SelectionBytes = f(_h.SelectionBytes); } catch (FormatException e) { _h.Status(e.Message, true); } }
    public static byte[] FromHex(byte[] b) { var s = string.Concat(Encoding.Latin1.GetString(b).Replace("0x", "", StringComparison.OrdinalIgnoreCase).Where(c => !char.IsWhiteSpace(c) && c is not (',' or '-' or ':'))); try { return Convert.FromHexString(s); } catch (FormatException) { throw new FormatException("The selection is not a list of hexadecimal bytes."); } }
    async Task Panel()
    {
        if (await _h.PromptAsync("Convert a value", "A number (255, 0xFF, 0b1010, 0o17) or one character", _h.Selection is { Length: > 0 and < 40 } s ? s : "") is not { Length: > 0 } t) return; t = t.Trim(); long v;
        try { v = t.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? Convert.ToInt64(t[2..], 16) : t.StartsWith("0b", StringComparison.OrdinalIgnoreCase) ? Convert.ToInt64(t[2..], 2) : t.StartsWith("0o", StringComparison.OrdinalIgnoreCase) ? Convert.ToInt64(t[2..], 8) : long.TryParse(t, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n) ? n : t.EnumerateRunes().Count() == 1 ? t.EnumerateRunes().First().Value : throw new FormatException(); } catch (Exception e) when (e is FormatException or OverflowException or ArgumentException) { _h.Status("That is not a number or a single character.", true); return; }
        var ch = Rune.IsValid((int)Math.Clamp(v, -1, 0x110000)) && v >= 32 ? new Rune((int)v).ToString() : "(none)"; await _h.MessageAsync("Converted", $"Character: {ch}\nDecimal: {v}\nHexadecimal: {v:X}\nBinary: {Convert.ToString(v, 2)}\nOctal: {Convert.ToString(v, 8)}");
    }
}
