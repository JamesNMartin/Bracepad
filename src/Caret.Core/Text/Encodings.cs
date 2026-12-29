using System.Text;
using System.Text.RegularExpressions;
using System.Text.Unicode;
namespace Caret.Core;

public enum EolMode { CrLf = 0, Cr = 1, Lf = 2 }   // values match SC_EOL_*
public enum Uni { Ansi, Utf8, Utf8Bom, Utf16BE, Utf16LE, Utf16BENoBom, Utf16LENoBom, CodePage }

/// <summary>On-disk encoding of a document. The in-memory form is always UTF-8.</summary>
public sealed record DocEncoding(Uni Kind, int CodePage = 0)
{
    public static readonly DocEncoding Utf8 = new(Uni.Utf8), Utf8Bom = new(Uni.Utf8Bom), Ansi = new(Uni.Ansi),
        Utf16BE = new(Uni.Utf16BE), Utf16LE = new(Uni.Utf16LE);
    public string DisplayName => Kind switch
    {
        Uni.Ansi => "ANSI", Uni.Utf8 => "UTF-8", Uni.Utf8Bom => "UTF-8-BOM", Uni.Utf16BE => "UTF-16 BE BOM", Uni.Utf16LE => "UTF-16 LE BOM",
        Uni.Utf16BENoBom => "UTF-16 Big Endian", Uni.Utf16LENoBom => "UTF-16 Little Endian",
        _ => CharacterSets.All.FirstOrDefault(c => c.CodePage == CodePage)?.Name ?? $"CP{CodePage}"
    };
    public Encoding ToEncoding() => Kind switch
    {
        Uni.Ansi => Encodings.SystemAnsi,
        Uni.Utf8 or Uni.Utf8Bom => new UTF8Encoding(false),
        Uni.Utf16BE or Uni.Utf16BENoBom => new UnicodeEncoding(true, false),
        Uni.Utf16LE or Uni.Utf16LENoBom => new UnicodeEncoding(false, false),
        _ => Encodings.Get(CodePage)
    };
    public byte[] Bom => Kind switch { Uni.Utf8Bom => [0xEF, 0xBB, 0xBF], Uni.Utf16BE => [0xFE, 0xFF], Uni.Utf16LE => [0xFF, 0xFE], _ => [] };
    public bool IsUnicode => Kind is not (Uni.Ansi or Uni.CodePage);
}

public sealed record CharacterSet(string Group, string Name, int CodePage, int CommandId);

public static class CharacterSets
{
    public static readonly CharacterSet[] All =
    [
        new("Arabic", "ISO 8859-6", 28596, CommandId.CharsetIso6), new("Arabic", "OEM 720", 720, CommandId.CharsetOem720), new("Arabic", "Windows-1256", 1256, CommandId.CharsetWindows1256),
        new("Baltic", "ISO 8859-4", 28594, CommandId.CharsetIso4), new("Baltic", "ISO 8859-13", 28603, CommandId.CharsetIso13), new("Baltic", "OEM 775", 775, CommandId.CharsetOem775), new("Baltic", "Windows-1257", 1257, CommandId.CharsetWindows1257),
        new("Celtic", "ISO 8859-14", 28604, CommandId.CharsetIso14),
        new("Cyrillic", "ISO 8859-5", 28595, CommandId.CharsetIso5), new("Cyrillic", "KOI8-R", 20866, CommandId.CharsetKoi8R), new("Cyrillic", "KOI8-U", 21866, CommandId.CharsetKoi8U), new("Cyrillic", "Macintosh", 10007, CommandId.CharsetMacCyrillic), new("Cyrillic", "OEM 855", 855, CommandId.CharsetOem855), new("Cyrillic", "OEM 866", 866, CommandId.CharsetOem866), new("Cyrillic", "Windows-1251", 1251, CommandId.CharsetWindows1251),
        new("Central European", "OEM 852", 852, CommandId.CharsetOem852), new("Central European", "Windows-1250", 1250, CommandId.CharsetWindows1250),
        new("Chinese", "Big5 (Traditional)", 950, CommandId.CharsetBig5), new("Chinese", "GB2312 (Simplified)", 936, CommandId.CharsetGb2312),
        new("Eastern European", "ISO 8859-2", 28592, CommandId.CharsetIso2),
        new("Greek", "ISO 8859-7", 28597, CommandId.CharsetIso7), new("Greek", "OEM 737", 737, CommandId.CharsetOem737), new("Greek", "OEM 869", 869, CommandId.CharsetOem869), new("Greek", "Windows-1253", 1253, CommandId.CharsetWindows1253),
        new("Hebrew", "ISO 8859-8", 28598, CommandId.CharsetIso8), new("Hebrew", "OEM 862", 862, CommandId.CharsetOem862), new("Hebrew", "Windows-1255", 1255, CommandId.CharsetWindows1255),
        new("Japanese", "Shift-JIS", 932, CommandId.CharsetShiftJis),
        new("Korean", "Windows 949", 949, CommandId.CharsetWindows949), new("Korean", "EUC-KR", 51949, CommandId.CharsetEucKr),
        new("North European", "OEM 861 : Icelandic", 861, CommandId.CharsetOem861), new("North European", "OEM 865 : Nordic", 865, CommandId.CharsetOem865),
        new("Thai", "TIS-620", 874, CommandId.CharsetTis620),
        new("Turkish", "ISO 8859-3", 28593, CommandId.CharsetIso3), new("Turkish", "ISO 8859-9", 28599, CommandId.CharsetIso9), new("Turkish", "OEM 857", 857, CommandId.CharsetOem857), new("Turkish", "Windows-1254", 1254, CommandId.CharsetWindows1254),
        new("Western European", "ISO 8859-1", 28591, CommandId.CharsetIso1), new("Western European", "ISO 8859-15", 28605, CommandId.CharsetIso15), new("Western European", "OEM 850", 850, CommandId.CharsetOem850), new("Western European", "OEM 858", 858, CommandId.CharsetOem858), new("Western European", "OEM 860 : Portuguese", 860, CommandId.CharsetOem860), new("Western European", "OEM 863 : French", 863, CommandId.CharsetOem863), new("Western European", "OEM-US : CP437", 437, CommandId.CharsetOem437), new("Western European", "Windows-1252", 1252, CommandId.CharsetWindows1252),
        new("Vietnamese", "Windows-1258", 1258, CommandId.CharsetWindows1258),
    ];
}

public sealed record LoadedText(byte[] Utf8, DocEncoding Encoding, EolMode Eol);

public static partial class Encodings
{
    static Encodings() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    public static Encoding SystemAnsi => Encoding.GetEncoding(0) is { CodePage: not 65001 } e ? e : Encoding.GetEncoding(1252);
    public static Encoding Get(int cp) => cp switch
    {
        28604 => Latin8Encoding.Instance,   // ISO 8859-14 is missing from the .NET code page tables
        _ => Encoding.GetEncoding(cp)
    };

    public static LoadedText Decode(byte[] raw, bool autoDetect = true, bool asciiAsUtf8 = true, EolMode defaultEol = EolMode.CrLf, DocEncoding? forced = null)
    {
        var enc = forced ?? Detect(raw, autoDetect, asciiAsUtf8);
        int skip = BomLength(raw, enc);
        byte[] utf8 = enc.Kind is Uni.Utf8 or Uni.Utf8Bom
            ? (skip == 0 ? raw : raw[skip..])
            : Encoding.UTF8.GetBytes(enc.ToEncoding().GetString(raw, skip, raw.Length - skip));
        return new(utf8, enc, DetectEol(utf8, defaultEol));
    }

    static int BomLength(byte[] raw, DocEncoding enc)
    {
        if (enc.Kind is Uni.Utf8 or Uni.Utf8Bom) return raw is [0xEF, 0xBB, 0xBF, ..] ? 3 : 0;
        if (enc.Kind is Uni.Utf16BE) return raw is [0xFE, 0xFF, ..] ? 2 : 0;
        if (enc.Kind is Uni.Utf16LE) return raw is [0xFF, 0xFE, ..] ? 2 : 0;
        return 0;
    }

    public static byte[] Encode(ReadOnlySpan<byte> utf8, DocEncoding enc)
    {
        var bom = enc.Bom;
        if (enc.Kind is Uni.Utf8 or Uni.Utf8Bom)
        {
            var r = new byte[bom.Length + utf8.Length];
            bom.CopyTo(r, 0); utf8.CopyTo(r.AsSpan(bom.Length));
            return r;
        }
        var body = enc.ToEncoding().GetBytes(Encoding.UTF8.GetString(utf8));
        return bom.Length == 0 ? body : [.. bom, .. body];
    }

    /// <summary>True when the text survives a round trip through the encoding (used to warn before a lossy save).</summary>
    public static bool CanEncode(string text, DocEncoding enc)
    {
        if (enc.IsUnicode) return true;
        var e = enc.ToEncoding();
        return e.GetString(e.GetBytes(text)) == text;
    }

    public static DocEncoding Detect(byte[] raw, bool autoDetect, bool asciiAsUtf8)
    {
        switch (raw)
        {
            case [0xEF, 0xBB, 0xBF, ..]: return DocEncoding.Utf8Bom;
            case [0xFE, 0xFF, ..]: return DocEncoding.Utf16BE;
            case [0xFF, 0xFE, ..]: return DocEncoding.Utf16LE;
        }
        var head = raw.AsSpan(0, Math.Min(raw.Length, 64 * 1024));
        if (LooksUtf16(head, out bool be)) return new(be ? Uni.Utf16BENoBom : Uni.Utf16LENoBom);
        if (System.Text.Ascii.IsValid(raw)) return asciiAsUtf8 ? DocEncoding.Utf8 : DocEncoding.Ansi;
        if (System.Text.Unicode.Utf8.IsValid(raw)) return DocEncoding.Utf8;
        if (DeclaredCodePage(head) is int declared and not 65001) return new(Uni.CodePage, declared);
        if (autoDetect)
        {
            var d = UtfUnknown.CharsetDetector.DetectFromBytes(head.ToArray()).Detected;
            if (d is { Confidence: > 0.5f, Encoding: { } e } && e.CodePage != SystemAnsi.CodePage && CharacterSets.All.Any(c => c.CodePage == e.CodePage))
                return new(Uni.CodePage, e.CodePage);
        }
        return DocEncoding.Ansi;
    }

    static bool LooksUtf16(ReadOnlySpan<byte> b, out bool bigEndian)
    {
        bigEndian = false;
        if (b.Length < 4 || (b.Length & 1) != 0 && b.Length < 64 * 1024) return false;
        int evenZero = 0, oddZero = 0, pairs = b.Length / 2;
        for (int i = 0; i + 1 < b.Length; i += 2) { if (b[i] == 0) evenZero++; if (b[i + 1] == 0) oddZero++; }
        if (oddZero > pairs * 0.7 && evenZero < pairs * 0.05) return true;
        if (evenZero > pairs * 0.7 && oddZero < pairs * 0.05) { bigEndian = true; return true; }
        return false;
    }

    [GeneratedRegex(@"(?:<\?xml[^>]{0,80}encoding\s*=\s*[""']|<meta[^>]{0,200}charset\s*=\s*[""']?)([\w\-]+)", RegexOptions.IgnoreCase)] private static partial Regex Declared();
    static int? DeclaredCodePage(ReadOnlySpan<byte> head)
    {
        var m = Declared().Match(Encoding.Latin1.GetString(head[..Math.Min(head.Length, 4096)]));
        if (!m.Success) return null;
        try { return Encoding.GetEncoding(m.Groups[1].Value).CodePage; } catch (ArgumentException) { return null; }
    }

    public static EolMode DetectEol(ReadOnlySpan<byte> t, EolMode fallback)
    {
        int i = t.IndexOfAny((byte)'\r', (byte)'\n');
        if (i < 0) return fallback;
        return t[i] == '\n' ? EolMode.Lf : i + 1 < t.Length && t[i + 1] == '\n' ? EolMode.CrLf : EolMode.Cr;
    }

    public static string EolString(EolMode m) => m switch { EolMode.CrLf => "\r\n", EolMode.Cr => "\r", _ => "\n" };
}

/// <summary>ISO 8859-14 (Celtic).</summary>
sealed class Latin8Encoding : Encoding
{
    public static readonly Latin8Encoding Instance = new();
    static readonly Dictionary<byte, char> Map = new()
    {
        [0xA1]='\u1E02',[0xA2]='\u1E03',[0xA4]='\u010A',[0xA5]='\u010B',[0xA6]='\u1E0A',[0xA8]='\u1E80',[0xAA]='\u1E82',[0xAB]='\u1E0B',[0xAC]='\u1EF2',[0xAF]='\u0178',
        [0xB0]='\u1E1E',[0xB1]='\u1E1F',[0xB2]='\u0120',[0xB3]='\u0121',[0xB4]='\u1E40',[0xB5]='\u1E41',[0xB7]='\u1E56',[0xB8]='\u1E81',[0xB9]='\u1E57',[0xBA]='\u1E83',[0xBB]='\u1E60',[0xBC]='\u1EF3',[0xBD]='\u1E84',[0xBE]='\u1E85',[0xBF]='\u1E61',
        [0xD0]='\u0174',[0xD7]='\u1E6A',[0xDE]='\u0176',[0xF0]='\u0175',[0xF7]='\u1E6B',[0xFE]='\u0177'
    };
    static readonly Dictionary<char, byte> Back = Map.ToDictionary(p => p.Value, p => p.Key);
    public override string EncodingName => "ISO 8859-14";
    public override int GetByteCount(char[] c, int i, int n) => n;
    public override int GetBytes(char[] c, int ci, int n, byte[] b, int bi)
    {
        for (int k = 0; k < n; k++) { char ch = c[ci + k]; b[bi + k] = Back.TryGetValue(ch, out var v) ? v : ch < 256 && !Map.ContainsKey((byte)ch) ? (byte)ch : (byte)'?'; }
        return n;
    }
    public override int GetCharCount(byte[] b, int i, int n) => n;
    public override int GetChars(byte[] b, int bi, int n, char[] c, int ci)
    {
        for (int k = 0; k < n; k++) c[ci + k] = Map.TryGetValue(b[bi + k], out var v) ? v : (char)b[bi + k];
        return n;
    }
    public override int GetMaxByteCount(int n) => n;
    public override int GetMaxCharCount(int n) => n;
}
