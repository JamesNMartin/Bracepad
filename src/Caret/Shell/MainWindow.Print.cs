using System.Drawing.Printing;
using System.Globalization;
using Caret.PluginApi;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Graphics.Printing;
using D = System.Drawing;
namespace Caret;

/// <summary>Breaks coloured text into pages. All lengths are points; both the Windows print dialog and direct printing draw from this.</summary>
sealed class PrintLayout : IDisposable
{
    public readonly record struct Piece(double X, double Y, double W, string Text, StyledRun Look); public List<List<Piece>> Pages { get; } = []; public uint Paper = 0xFFFFFF; public double LineHeight;
    readonly D.Bitmap _bmp = new(1, 1); readonly D.Graphics _g; readonly Dictionary<(string, float, int), D.Font> _fonts = []; readonly Dictionary<(string, double, int, char), double> _adv = []; public static readonly D.StringFormat Fmt = new(D.StringFormat.GenericTypographic) { FormatFlags = D.StringFormatFlags.MeasureTrailingSpaces | D.StringFormatFlags.NoWrap | D.StringFormatFlags.NoClip | D.StringFormatFlags.NoFontFallback & 0 };
    public PrintLayout() { _g = D.Graphics.FromImage(_bmp); _g.PageUnit = D.GraphicsUnit.Point; _g.TextRenderingHint = D.Text.TextRenderingHint.AntiAlias; }
    static int Key(StyledRun s) => (s.Bold ? 1 : 0) | (s.Italic ? 2 : 0) | (s.Underline ? 4 : 0);
    public D.Font Font(StyledRun s) { var k = (s.Font, (float)s.Size, Key(s)); if (!_fonts.TryGetValue(k, out var f)) _fonts[k] = f = new(s.Font, (float)s.Size, (D.FontStyle)Key(s), D.GraphicsUnit.Point); return f; }
    double Adv(StyledRun s, char c) { var k = (s.Font, s.Size, Key(s) & 3, c); if (!_adv.TryGetValue(k, out var w)) _adv[k] = w = char.IsLowSurrogate(c) ? 0 : _g.MeasureString(char.IsHighSurrogate(c) ? "\u4E2D" : c.ToString(), Font(s), D.PointF.Empty, Fmt).Width; return w; } double Width(StyledRun s, string t) => t.Sum(c => Adv(s, c));

    public void Build(IReadOnlyList<StyledRun> runs, double pageW, double pageH, Core.AppSettings S, int tab, int firstLine, string path)
    {
        Pages.Clear(); const double Mm = 72 / 25.4; double L = S.MarginLeft * Mm, T = S.MarginTop * Mm, R = pageW - S.MarginRight * Mm, B = pageH - S.MarginBottom * Mm; var look0 = runs.Count > 0 ? runs[0] : new("", 0, 0xFFFFFF, false, false, false, "Consolas", 10); LineHeight = runs.Select(r => (r.Font, r.Size, r.Bold)).Distinct().Select(k => (double)Font(look0 with { Font = k.Font, Size = k.Size, Bold = k.Bold }).GetHeight(72)).DefaultIfEmpty(12).Max();
        Paper = S.PrintColors switch { 0 => runs.GroupBy(r => r.Back).MaxBy(g => g.Sum(r => (long)r.Text.Length))?.Key ?? 0xFFFFFF, _ => 0xFFFFFF }; var hf = new StyledRun("", 0x404040, 0xFFFFFF, S.PrintHeadBold, S.PrintHeadItalic, false, S.PrintFont, S.PrintFontSize); if (S.PrintColors == 0) hf = hf with { Fore = look0.Fore, Back = Paper }; double hh = Font(hf).GetHeight(72) * 1.6; bool head = S.HeaderLeft + S.HeaderMiddle + S.HeaderRight != "", foot = S.FooterLeft + S.FooterMiddle + S.FooterRight != ""; double top = T + (head ? hh : 0), bottom = B - (foot ? hh : 0); if (bottom - top < LineHeight || R - L < 40) throw new InvalidOperationException("The print margins leave no room for text.");
        var lines = runs.SelectMany(r => r.Text).Count(c => c == '\n') + 1; double num = S.PrintLineNumbers ? Width(look0, (firstLine + lines).ToString()) + Width(look0, "  ") : 0, x0 = L + num, x = x0, y = top; int line = firstLine; var page = new List<Piece>(); double tabW = Math.Max(1, tab) * Adv(look0, ' ');
        void NewRow() { x = x0; y += LineHeight; if (y + LineHeight > bottom + .01) { Pages.Add(page); page = []; y = top; } } void Num() { if (num > 0) { var n = (++line).ToString(); var s = Tone(look0 with { Fore = 0x808080, Back = Paper, Bold = false, Italic = false, Underline = false }, S.PrintColors); page.Add(new(L + num - Width(s, "  ") - Width(s, n), y, Width(s, n), n, s)); } } Num();
        foreach (var r in runs)
        {
            var s = Tone(r with { Text = "" }, S.PrintColors); if (S.PrintColors != 0) s = s with { Back = 0xFFFFFF }; var t = r.Text.Replace("\r\n", "\n").Replace('\r', '\n'); int from = 0; double start = x; void Put(int to) { if (to > from) page.Add(new(start, y, x - start, t[from..to], s)); from = to; start = x; }
            for (int i = 0; i < t.Length; i++) { char c = t[i]; if (c == '\n') { Put(i); from = i + 1; NewRow(); Num(); start = x; continue; } if (c == '\f') { Put(i); from = i + 1; start = x; if (!S.PrintFormFeedBreak) continue; Pages.Add(page); page = []; y = top; start = x = x0; continue; } if (c == '\t') { Put(i); from = i + 1; x = x0 + (Math.Floor((x - x0) / tabW + 1e-6) + 1) * tabW; if (x > R) NewRow(); start = x; continue; } double w = Adv(s, c); if (x + w > R && x > x0) { Put(i); NewRow(); start = x; } x += w; } Put(t.Length);
        }
        if (page.Count > 0 || Pages.Count == 0) Pages.Add(page); var now = DateTime.Now; for (int p = 0; p < Pages.Count; p++) { string E(string f) => f.Replace("$(FULL_CURRENT_PATH)", path).Replace("$(FILE_NAME)", System.IO.Path.GetFileName(path)).Replace("$(SHORT_DATE)", now.ToShortDateString()).Replace("$(LONG_DATE)", now.ToLongDateString()).Replace("$(TIME)", now.ToShortTimeString()).Replace("$(CURRENT_PRINTING_PAGE)", (p + 1).ToString()); void HF(string l, string m, string r, double at) { l = E(l); m = E(m); r = E(r); if (l != "") Pages[p].Add(new(L, at, Width(hf, l), l, hf)); if (m != "") Pages[p].Add(new((L + R - Width(hf, m)) / 2, at, Width(hf, m), m, hf)); if (r != "") Pages[p].Add(new(R - Width(hf, r), at, Width(hf, r), r, hf)); } if (head) HF(S.HeaderLeft, S.HeaderMiddle, S.HeaderRight, T); if (foot) HF(S.FooterLeft, S.FooterMiddle, S.FooterRight, B - hh / 1.6); }
    }
    static StyledRun Tone(StyledRun s, int mode) => mode switch { 1 => s with { Fore = Invert(s.Fore) }, 2 => s with { Fore = 0 }, 3 => s with { Fore = Styler.Readable(s.Fore, 0xFFFFFF) }, _ => s };
    static uint Invert(uint c) { int r = (int)(c >> 16 & 255), g = (int)(c >> 8 & 255), b = (int)(c & 255), k = 255 - Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)); return (uint)(Math.Clamp(r + k, 0, 255) << 16 | Math.Clamp(g + k, 0, 255) << 8 | Math.Clamp(b + k, 0, 255)); }
    public void Dispose() { foreach (var f in _fonts.Values) f.Dispose(); _g.Dispose(); _bmp.Dispose(); }
}

public sealed partial class MainWindow
{
    /// <summary>How many preview pages Windows has asked for; the UI tests read it.</summary>
    internal int PreviewedPages;
    async Task PrintAsync(bool dialog)
    {
        bool sel = false; if (dialog && Ed.HasSelection) { var r = await DialogAsync("Print", "Print the whole document or only the selection?", "Whole document", "Selection"); if (r == ContentDialogResult.None) return; sel = r == ContentDialogResult.Secondary; }
        var runs = StyledRuns(sel); int tab = Tab, first = sel ? Ed.LineOf(Ed.SelStart) : 0; var path = Doc.FullName; if (dialog) await PrintDialogAsync(runs, tab, first, path); else await PrintNowAsync(runs, tab, first, path);
    }
    internal async Task PrintNowAsync(IReadOnlyList<StyledRun> runs, int tab, int first, string path, string? toPrinter = null, string? toFile = null)
    {
        try
        {
            string? printer = null; int pages = 0; await Task.Run(() =>
            {
                using var doc = new PrintDocument { DocumentName = System.IO.Path.GetFileName(path), PrintController = new StandardPrintController(), OriginAtMargins = false }; if (toPrinter != null) doc.PrinterSettings.PrinterName = toPrinter; if (toFile != null) { doc.PrinterSettings.PrintToFile = true; doc.PrinterSettings.PrintFileName = toFile; } if (!doc.PrinterSettings.IsValid) throw new InvalidOperationException("There is no default printer."); printer = doc.PrinterSettings.PrinterName; using var lay = new PrintLayout(); int p = 0;
                doc.PrintPage += (_, e) =>
                {
                    var g = e.Graphics!; if (p == 0) { lay.Build(runs, e.PageBounds.Width * .72, e.PageBounds.Height * .72, S, tab, first, path); pages = lay.Pages.Count; } g.PageUnit = D.GraphicsUnit.Point; g.TranslateTransform(-e.PageSettings.HardMarginX * .72f, -e.PageSettings.HardMarginY * .72f); static D.Color C(uint c) => D.Color.FromArgb(255, (int)(c >> 16 & 255), (int)(c >> 8 & 255), (int)(c & 255)); if (lay.Paper != 0xFFFFFF) { using var b = new D.SolidBrush(C(lay.Paper)); g.FillRectangle(b, 0, 0, e.PageBounds.Width * .72f, e.PageBounds.Height * .72f); }
                    foreach (var x in lay.Pages[p]) { if (x.Look.Back != lay.Paper) { using var k = new D.SolidBrush(C(x.Look.Back)); g.FillRectangle(k, (float)x.X, (float)x.Y, (float)x.W, (float)lay.LineHeight); } using var b = new D.SolidBrush(C(x.Look.Fore)); g.DrawString(x.Text, lay.Font(x.Look), b, (float)x.X, (float)x.Y, PrintLayout.Fmt); } e.HasMorePages = ++p < lay.Pages.Count;
                };
                doc.Print();
            }); Flash($"Sent {pages} page{(pages == 1 ? "" : "s")} to {printer}.");
        }
        catch (Exception e) when (e is InvalidPrinterException or InvalidOperationException or System.ComponentModel.Win32Exception) { await InfoAsync("Print", e.Message); }
    }
    async Task PrintDialogAsync(IReadOnlyList<StyledRun> runs, int tab, int first, string path)
    {
        if (!PrintManager.IsSupported()) { await InfoAsync("Print", "Windows printing is not available on this PC."); return; } var pm = PrintManagerInterop.GetForWindow(Hwnd); var doc = new Microsoft.UI.Xaml.Printing.PrintDocument(); var src = doc.DocumentSource; using var lay = new PrintLayout(); var done = new TaskCompletionSource<string?>(); double w = 0, h = 0;
        FrameworkElement Render(int i)
        {
            const double K = 96 / 72.0; var c = new Canvas { Width = w, Height = h, Background = Ui_.Brush(lay.Paper) }; foreach (var x in lay.Pages[i]) { if (x.Look.Back != lay.Paper) { var r = new Border { Width = x.W * K, Height = lay.LineHeight * K, Background = Ui_.Brush(x.Look.Back) }; Canvas.SetLeft(r, x.X * K); Canvas.SetTop(r, x.Y * K); c.Children.Add(r); } var t = new TextBlock { Text = x.Text, FontFamily = new(x.Look.Font), FontSize = x.Look.Size * K, Foreground = Ui_.Brush(x.Look.Fore), FontWeight = x.Look.Bold ? Microsoft.UI.Text.FontWeights.Bold : Microsoft.UI.Text.FontWeights.Normal, FontStyle = x.Look.Italic ? Windows.UI.Text.FontStyle.Italic : Windows.UI.Text.FontStyle.Normal, TextWrapping = TextWrapping.NoWrap }; if (x.Look.Underline) t.TextDecorations = Windows.UI.Text.TextDecorations.Underline; Canvas.SetLeft(t, x.X * K); Canvas.SetTop(t, x.Y * K); c.Children.Add(t); } return c;
        }
        doc.Paginate += (_, e) => { try { var d = e.PrintTaskOptions.GetPageDescription((uint)Math.Max(0, e.CurrentPreviewPageNumber - 1)); w = d.PageSize.Width; h = d.PageSize.Height; lay.Build(runs, w * .75, h * .75, S, tab, first, path); doc.SetPreviewPageCount(lay.Pages.Count, Microsoft.UI.Xaml.Printing.PreviewPageCountType.Final); } catch (InvalidOperationException x) { App.Report(x); doc.SetPreviewPageCount(0, Microsoft.UI.Xaml.Printing.PreviewPageCountType.Final); } };
        doc.GetPreviewPage += (_, e) => { PreviewedPages++; if (e.PageNumber <= lay.Pages.Count) doc.SetPreviewPage(e.PageNumber, Render(e.PageNumber - 1)); }; doc.AddPages += (_, _) => { for (int i = 0; i < lay.Pages.Count; i++) doc.AddPage(Render(i)); doc.AddPagesComplete(); };
        void Request(PrintManager s, PrintTaskRequestedEventArgs a) { var t = a.Request.CreatePrintTask(System.IO.Path.GetFileName(path), x => x.SetSource(src)); t.Completed += (_, x) => done.TrySetResult(x.Completion == PrintTaskCompletion.Failed ? "Windows could not print the document." : null); }
        pm.PrintTaskRequested += Request; try { if (!await PrintManagerInterop.ShowPrintUIForWindowAsync(Hwnd)) return; if (await done.Task is { } err) await InfoAsync("Print", err); } finally { pm.PrintTaskRequested -= Request; }
    }
}
