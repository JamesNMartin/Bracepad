using System.Text;
using Caret.Core;
using static Caret.Core.Sci;
namespace Caret;

/// <summary>Turns a language + theme into Scintilla lexers (document level) and styles (view level).</summary>
public static class Styler
{
    // indicator numbers follow Notepad++ so themes map one to one
    public const int IndUrl = 8, IndTagAttr = 26, IndTagMatch = 27, IndInc = 28, IndSmart = 29, IndFound = 31; public static readonly int[] IndExt = [25, 24, 23, 22, 21];
    public const int MarkBookmark = 20, MarkHideBegin = 19, MarkHideEnd = 18;
    static ThemeFile T => App.Themes.Current;

    static string StylerName(LanguageInfo l) => l.Name switch { "json5" => "json", "jsp" or "asp" or "php" => "html", "mssql" when T.Lexer("mssql") == null => "sql", "props" when T.Lexer("props") == null => "ini", var n => n };
    static IEnumerable<LexerStyles> StylersFor(LanguageInfo l)
    {
        var names = l.Lexer == "hypertext" ? new[] { "html", "javascript", "php", "asp" } : [StylerName(l)];
        foreach (var n in names) if ((T.Lexer(n) ?? App.Themes.Model.Lexer(n)) is { } s) yield return s;
    }
    static string Words(LanguageInfo l, LexerStyles? s, string cls)
    {
        var w = l.Keywords.GetValueOrDefault(cls, ""); var u = s?.Styles.Where(x => x.KeywordClass == cls).Select(x => x.UserKeywords).FirstOrDefault(x => x != "");
        return u == null ? w : w + " " + u;
    }

    // ---- document level ------------------------------------------------------------------------
    /// <summary>First-time set-up of a document plus its lexer. The document must be attached to the editor.</summary>
    public static void PrepareDocument(SciEditor e, DocBuffer d)
    {
        var s = App.Settings; e.Send(SCI_SETCODEPAGE, 65001); if (e.Send(SCI_GETLINECHARACTERINDEX) == 0) e.Send(SCI_ALLOCATELINECHARACTERINDEX, SC_LINECHARACTERINDEX_UTF16);
        e.Eol = d.Eol; bool noStyle = d.Large && s.LargeFileRestriction; d.UdlLexer = null;
        if (d.Udl != null && !noStyle) { e.Send(SCI_SETILEXER, 0, 0); d.UdlLexer = new(d.Udl); d.UdlStates = [UdlLexer.State.Root]; }
        else if (noStyle || d.Lang.Lexer is "null" or "user" or "searchResult" || !e.SetLexer(d.Lang.Lexer)) e.SetLexer("null");
        else SetupLexer(e, d.Lang);
        ApplyIndent(e, d); e.Send(SCI_STARTSTYLING, 0); if (!noStyle) e.Send(SCI_COLOURISE, 0, Math.Min(e.Length, 200_000)); d.Prepared = true;
    }

    public static (int width, bool spaces, bool backspace) Indent(DocBuffer d)
    {
        var s = App.Settings; int w = s.TabWidth; bool sp = s.TabsToSpaces;
        if (d.Udl == null)
        {
            if (s.LanguageTabs.TryGetValue(d.Lang.Name, out int v)) { w = v & 0x7F; sp = (v & 0x80) != 0; }
            else if (d.Lang.TabSettings > 0) { w = d.Lang.TabSettings & 0x7F; sp = (d.Lang.TabSettings & 0x80) != 0; }
        }
        return (Math.Max(1, w), sp, s.BackspaceUnindents);
    }
    public static void ApplyIndent(SciEditor e, DocBuffer d) { var (w, sp, bs) = Indent(d); e.Send(SCI_SETTABWIDTH, w); e.Send(SCI_SETINDENT, w); e.Send(SCI_SETUSETABS, sp ? 0 : 1); e.Send(SCI_SETBACKSPACEUNINDENTS, bs ? 1 : 0); }

    static void Kw(SciEditor e, int i, string w) => e.Send(SCI_SETKEYWORDS, i, w.ReplaceLineEndings(" "));
    static void Prop(SciEditor e, string k, string v) => e.Send(SCI_SETPROPERTY, k, v);
    static void SetupLexer(SciEditor e, LanguageInfo l)
    {
        var s = StylersFor(l).FirstOrDefault(); string W(string c) => Words(l, s, c);
        Prop(e, "fold", "1"); Prop(e, "fold.compact", "0"); Prop(e, "fold.comment", "1");
        if (l.Lexer == "cpp")
        {
            var js = l.Name is "javascript.js" or "javascript"; Kw(e, 0, W("instre1")); Kw(e, 1, W("type1"));
            if (l.Name != "rc") Kw(e, 2, App.Languages.ByName("cpp")!.Keywords.GetValueOrDefault("type2", "")); Kw(e, 3, W("instre2"));
            Prop(e, "fold.cpp.comment.explicit", "0"); Prop(e, "fold.preprocessor", "1"); Prop(e, "lexer.cpp.track.preprocessor", "0");
            if (l.Name == "go" || js || l.Name == "typescript") Prop(e, "lexer.cpp.backquoted.strings", l.Name == "go" ? "1" : "2");
            if (l.Name is "cs" or "java" or "actionscript" or "swift" or "go" or "typescript" || js) Prop(e, "lexer.cpp.digit.separator", "_");
        }
        else if (l.Lexer == "hypertext")
        {
            Kw(e, 0, W("instre1")); Kw(e, 5, W("instre2")); if (l.Name != "html" && App.Languages.ByName("html") is { } h) { Kw(e, 0, Words(h, T.Lexer("html"), "instre1")); Kw(e, 5, Words(h, T.Lexer("html"), "instre2")); }
            string E(string lang, string st) => App.Languages.ByName(lang) is { } x ? Words(x, T.Lexer(st), "instre1") : "";
            Kw(e, 1, E("javascript", "javascript")); Kw(e, 2, E("vb", "asp")); Kw(e, 4, E("php", "php")); Prop(e, "asp.default.language", "2"); Prop(e, "fold.html", "1"); Prop(e, "fold.hypertext.comment", "1");
        }
        else if (l.Lexer == "xml") { Kw(e, 5, W("instre1")); Prop(e, "lexer.xml.allow.scripts", "0"); Prop(e, "fold.html", "1"); Prop(e, "fold.hypertext.comment", "1"); }
        else if (l.Lexer == "phpscript") { Kw(e, 4, W("instre1")); }
        else if (l.Lexer == "json") { var j = App.Languages.ByName("json")!; Kw(e, 0, Words(j, s, "instre1")); Kw(e, 1, Words(j, s, "instre2")); Prop(e, "lexer.json.escape.sequence", "1"); if (l.Name == "json5") Prop(e, "lexer.json.allow.comments", "1"); }
        else if (l.Lexer == "tcl") { string[] o = ["instre1", "type1", "instre2", "type2", "type3", "type4", "type5", "type6", "type7"]; for (int i = 0; i < o.Length; i++) Kw(e, i, W(o[i])); }
        else if (l.Lexer == "bash") Kw(e, 0, W("instre1"));
        else for (int i = 0; i < 9; i++) if ((l.Lists >> i & 1) != 0) Kw(e, i, W(LanguageCatalog.KeywordClasses[i]));
        if (l.Lexer == "sql") { Prop(e, "sql.backslash.escapes", App.Settings.SqlBackslashEscape ? "1" : "0"); Prop(e, "lexer.sql.backticks.identifier", "1"); }
        foreach (var (k, v) in l.Props ?? []) if (!k.StartsWith('@')) Prop(e, k, v);
        foreach (var (b, n, name, first) in SubStyles(l))
        {
            long id = e.Send(SCI_ALLOCATESUBSTYLES, b, n); if (id < 0) continue; var ls = T.Lexer(name) ?? App.Themes.Model.Lexer(name); var src = App.Languages.ByName(name) ?? l;
            for (int i = 0; i < n; i++) e.Send(SCI_SETIDENTIFIERS, id + i, Words(src, ls, "substyle" + (first + i)).ReplaceLineEndings(" "));
        }
    }

    /// <summary>(base style, count, stylers entry, first substyle class) for each lexer that supports user word lists.</summary>
    static IEnumerable<(int Base, int Count, string Styler, int First)> SubStyles(LanguageInfo l) => l.Lexer switch
    {
        "cpp" => [(11, 8, StylerName(l), 1)], "hypertext" => [(1, 4, "html", 1), (3, 4, "html", 5), (46, 8, "javascript", 1), (121, 8, "php", 1), (74, 8, "asp", 1)], "xml" => [(3, 8, "xml", 1)], "bash" => [(8, 4, "bash", 1), (9, 4, "bash", 5)],
        _ => l.Sub is [var b, var n] ? [(b, n, StylerName(l), 1)] : []
    };

    // ---- view level ----------------------------------------------------------------------------
    /// <summary>
    /// Resets every style to the theme default while keeping the transparent background, then applies the language.
    /// The control only offers that reset through its own language switch, so it runs on an empty document.
    /// </summary>
    public static void ApplyStyles(SciEditor e, DocBuffer d, ref nint blank)
    {
        var def = T.Default; nint real = e.DocPointer; e.Send(SCI_ADDREFDOCUMENT, 0, real); if (blank == 0) blank = e.CreateEmptyDocument(); e.DocPointer = blank;
        Font(e, STYLE_DEFAULT, def, def); e.Control.HighlightingLanguage = e.Control.HighlightingLanguage == "a" ? "b" : "a"; e.DocPointer = real; e.ReleaseDocument(real);
        uint fg = def.Fg ?? 0, bg = def.Bg ?? 0xFFFFFF; e.Send(SCI_STYLESETFORE, STYLE_DEFAULT, SciEditor.Bgr(fg)); for (int i = 0; i < 256; i++) if (i is < 32 or > 39) e.Send(SCI_STYLESETFORE, i, SciEditor.Bgr(fg));
        if (d.Udl is { } u && !(d.Large && App.Settings.LargeFileRestriction)) ApplyUdl(e, u, bg, fg);
        else if (!(d.Large && App.Settings.LargeFileRestriction))
        {
            foreach (var ls in StylersFor(d.Lang)) foreach (var st in ls.Styles) if (st.KeywordClass?.StartsWith("substyle") != true) Apply(e, st.Id, st, def, bg);
            if (d.Lang.Lexer == "hypertext") foreach (int i in new[] { 41, 42, 44, 58, 118, 124, 81 }) e.Send(SCI_STYLESETEOLFILLED, i, 1);
            foreach (var (b, n, name, first) in SubStyles(d.Lang))
            {
                var ls = T.Lexer(name) ?? App.Themes.Model.Lexer(name); long id = e.Send(SCI_GETSUBSTYLESSTART, b); if (ls == null || e.Send(SCI_GETSUBSTYLESLENGTH, b) == 0) continue;
                for (int i = 0; i < n; i++) if (ls.Styles.FirstOrDefault(x => x.KeywordClass == "substyle" + (first + i)) is { } st) Apply(e, (int)id + i, st, def, bg);
            }
        }
        ApplyWidgets(e, bg, fg);
    }
    static void Font(SciEditor e, int id, StyleDef s, StyleDef def)
    {
        var o = App.Settings; var g = T.Global("Global override"); var font = o.OverrideFont && g?.Font is { Length: > 0 } gf ? gf : s.Font != "" ? s.Font : def.Font; int size = o.OverrideSize && g?.FontSize is { } gs ? gs : s.FontSize ?? def.FontSize ?? 10;
        e.Send(SCI_STYLESETFONT, id, font); e.Send(SCI_STYLESETSIZE, id, size); e.Send(SCI_STYLESETBOLD, id, s.Bold || o.OverrideBold ? 1 : 0); e.Send(SCI_STYLESETITALIC, id, s.Italic || o.OverrideItalic ? 1 : 0); e.Send(SCI_STYLESETUNDERLINE, id, s.Underline || o.OverrideUnderline ? 1 : 0);
    }
    static void Apply(SciEditor e, int id, StyleDef s, StyleDef def, uint defBg)
    {
        var o = App.Settings; var g = T.Global("Global override"); if ((o.OverrideFg ? g?.Fg : s.Fg) is { } f) e.Send(SCI_STYLESETFORE, id, SciEditor.Bgr(f));
        // A background equal to the page colour stays transparent, so the backdrop shows through.
        if ((o.OverrideBg ? g?.Bg : s.Bg) is { } b && b != defBg) e.Send(SCI_STYLESETBACK, id, SciEditor.Bgr(b));
        Font(e, id, s, def);
    }
    static void ApplyUdl(SciEditor e, UdlDefinition u, uint bg, uint fg)
    {
        var def = T.Default; int[] ids = [.. Enumerable.Range(0, u.Styles.Length)];
        foreach (int i in ids)
        {
            var s = u.Styles[i]; uint f = s.Fg, b = s.Bg;
            // Definitions drawn for the other mode keep their hue but get a readable lightness.
            if (T.IsDark != u.DarkModeTheme) { f = Readable(f, bg); b = bg; }
            if (s.UseFg) e.Send(SCI_STYLESETFORE, i, SciEditor.Bgr(f)); if (s.UseBg && b != bg && b != (T.IsDark ? 0u : 0xFFFFFFu)) e.Send(SCI_STYLESETBACK, i, SciEditor.Bgr(b));
            Font(e, i, new StyleDef { Font = s.FontName, FontSize = s.FontSize, FontStyle = s.FontStyle }, def);
        }
    }
    public static uint Readable(uint c, uint bg)
    {
        static double L(uint x) => ((x >> 16 & 255) * .299 + (x >> 8 & 255) * .587 + (x & 255) * .114) / 255; double lb = L(bg);
        for (int i = 0; i < 12 && Math.Abs(L(c) - lb) < .45; i++) { uint t = lb < .5 ? 255u : 0u; uint M(int sh) => (uint)(((c >> sh & 255) * 5 + t) / 6) << sh; c = M(16) | M(8) | M(0); }
        return c;
    }

    static void ApplyWidgets(SciEditor e, uint bg, uint fg)
    {
        var def = T.Default; bool clear = App.Settings.Backdrop != Backdrop.None; uint C(string n, bool back, uint d) => (back ? T.Global(n)?.Bg : T.Global(n)?.Fg) ?? d;
        for (int i = 33; i <= 39; i++) if (i != 38) Font(e, i, def, def);
        void W(int id, string n) { if (T.Global(n) is { } s) { if (s.Fg is { } f) e.Send(SCI_STYLESETFORE, id, SciEditor.Bgr(f)); if (s.FontStyle != null || s.Font != "") Font(e, id, new() { Font = s.Font != "" ? s.Font : def.Font, FontSize = s.FontSize ?? def.FontSize, FontStyle = s.FontStyle }, def); } }
        W(33, "Line number margin"); W(34, "Brace highlight style"); W(35, "Bad brace colour"); W(37, "Indent guideline style");
        e.Send(SCI_STYLESETFORE, 38, SciEditor.Bgr(T.IsDark ? 0xE0E0E0u : 0x303030u));
        e.Element(SC_ELEMENT_CARET, C("Caret colour", false, fg)); e.Element(SC_ELEMENT_CARET_ADDITIONAL, C("Multi-edit carets color", false, fg));
        uint sel = C("Selected text colour", true, 0xC0C0C0), sel2 = C("Multi-selected text color", true, sel);
        foreach (int el in new[] { SC_ELEMENT_SELECTION_BACK, SC_ELEMENT_SELECTION_INACTIVE_BACK, SC_ELEMENT_SELECTION_SECONDARY_BACK }) e.Element(el, sel); foreach (int el in new[] { SC_ELEMENT_SELECTION_ADDITIONAL_BACK, SC_ELEMENT_SELECTION_INACTIVE_ADDITIONAL_BACK }) e.Element(el, sel2);
        foreach (int el in new[] { SC_ELEMENT_SELECTION_TEXT, SC_ELEMENT_SELECTION_ADDITIONAL_TEXT, SC_ELEMENT_SELECTION_INACTIVE_TEXT, SC_ELEMENT_SELECTION_INACTIVE_ADDITIONAL_TEXT }) if (App.Settings.CustomSelectedTextColor) e.Element(el, C("Selected text colour", false, 0)); else e.Send(SCI_RESETELEMENTCOLOUR, el);
        e.Element(SC_ELEMENT_WHITE_SPACE, C("White space symbol", false, 0xFFB56A)); e.Element(SC_ELEMENT_HIDDEN_LINE, 0x77CC77); e.Element(SC_ELEMENT_FOLD_LINE, C("Fold", false, 0x808080), 120);
        e.Send(SCI_SETEDGECOLOUR, SciEditor.Bgr(C("Edge colour", false, 0x80FFFF)));
        uint ff = C("Fold", false, 0x808080), fa = C("Fold active", false, 0xFF0000);
        for (int m = 25; m <= 31; m++) { e.Send(SCI_MARKERSETFORETRANSLUCENT, m, (uint)SciEditor.Abgr(bg, 255)); e.Send(SCI_MARKERSETBACKTRANSLUCENT, m, (uint)SciEditor.Abgr(ff, 200)); e.Send(SCI_MARKERSETBACKSELECTEDTRANSLUCENT, m, (uint)SciEditor.Abgr(fa)); }
        void H(int m, string n, uint d) { uint c = C(n, true, d); e.Send(SCI_MARKERDEFINE, m, SC_MARK_FULLRECT); e.Send(SCI_MARKERSETFORETRANSLUCENT, m, (uint)SciEditor.Abgr(c)); e.Send(SCI_MARKERSETBACKTRANSLUCENT, m, (uint)SciEditor.Abgr(c)); }
        H(SC_MARKNUM_HISTORY_MODIFIED, "Change History modified", 0xFF8000); H(SC_MARKNUM_HISTORY_REVERTED_TO_MODIFIED, "Change History revert modified", 0xA0C000); H(SC_MARKNUM_HISTORY_REVERTED_TO_ORIGIN, "Change History revert origin", 0x40A0BF); H(SC_MARKNUM_HISTORY_SAVED, "Change History saved", 0x00A000);
        uint acc = App.AccentRgb; e.Send(SCI_MARKERDEFINE, MarkBookmark, SC_MARK_BOOKMARK); e.Send(SCI_MARKERSETFORE, MarkBookmark, SciEditor.Bgr(acc)); e.Send(SCI_MARKERSETBACK, MarkBookmark, SciEditor.Bgr(acc));
        e.Send(SCI_MARKERDEFINE, MarkHideBegin, SC_MARK_ARROWDOWN); e.Send(SCI_MARKERDEFINE, MarkHideEnd, SC_MARK_ARROW); foreach (int m in new[] { MarkHideBegin, MarkHideEnd }) { e.Send(SCI_MARKERSETFORE, m, SciEditor.Bgr(0x4FA84F)); e.Send(SCI_MARKERSETBACK, m, SciEditor.Bgr(0x77CC77)); }
        void I(int id, string n, uint d) => e.Indicator(id, INDIC_ROUNDBOX, C(n, true, d));
        I(IndSmart, "Smart Highlighting", 0x00FF00); I(IndFound, "Find Mark Style", 0xFF0000); I(IndInc, "Find matches highlight all", 0x0080FF); I(IndTagMatch, "Tags match highlighting", 0x8000FF); I(IndTagAttr, "Tags attribute", 0xFFFF00);
        for (int i = 0; i < 5; i++) I(IndExt[i], "Mark Style " + (i + 1), 0x00FFFF);
        uint url = T.IsDark ? 0x6CB8FFu : 0x0563C1u; var um = App.Settings.Urls; e.Indicator(IndUrl, um is UrlMode.NoUnderline ? INDIC_HIDDEN : um is UrlMode.Underline ? INDIC_PLAIN : um == UrlMode.NoUnderlineBox ? INDIC_ROUNDBOX : INDIC_FULLBOX, url, 40, 90, false);
        e.Send(SCI_INDICSETHOVERSTYLE, IndUrl, um is UrlMode.Underline or UrlMode.UnderlineBox ? INDIC_COMPOSITIONTHICK : INDIC_FULLBOX); e.Send(SCI_INDICSETHOVERFORE, IndUrl, SciEditor.Bgr(C("URL hovered", false, url)));
        uint pop = T.IsDark ? 0x2B2B2Bu : 0xF9F9F9u, popFg = T.IsDark ? 0xF0F0F0u : 0x1A1A1Au; e.Element(SC_ELEMENT_LIST, popFg); e.Element(SC_ELEMENT_LIST_BACK, pop); e.Element(SC_ELEMENT_LIST_SELECTED, 0xFFFFFF); e.Element(SC_ELEMENT_LIST_SELECTED_BACK, App.AccentRgb);
        e.Send(SCI_CALLTIPSETBACK, SciEditor.Bgr(pop)); e.Send(SCI_CALLTIPSETFORE, SciEditor.Bgr(popFg)); e.Send(SCI_CALLTIPSETFOREHLT, SciEditor.Bgr(T.IsDark ? 0x6CB8FFu : 0x0057B7u));
        ApplyCaretLine(e);
    }
    public static void ApplyCaretLine(SciEditor e)
    {
        var s = App.Settings; uint c = T.Global("Current line background colour")?.Bg ?? 0xE8E8FF; bool on = s.HighlightCurrentLine;
        if (on) e.Element(SC_ELEMENT_CARET_LINE_BACK, c, s.CurrentLineFrame > 0 ? (byte)255 : (byte)150); else e.Send(SCI_RESETELEMENTCOLOUR, SC_ELEMENT_CARET_LINE_BACK);
        e.Send(SCI_SETCARETLINEFRAME, on ? s.CurrentLineFrame : 0);
    }
}
