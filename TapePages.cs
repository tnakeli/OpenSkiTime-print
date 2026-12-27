using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace MT1Print;

public sealed class TapePages : DocumentPaginator
{
    private readonly Typeface face = new("Consolas");
    private readonly string[] lines;
    private readonly int perPage;
    private readonly double margin;
    private readonly double size;
    private readonly double step;

    public TapePages(IReadOnlyList<string> rows, double width, double height)
    {
        PageSize = new Size(width, height);
        margin = Math.Min(32, width * .06);
        var usable = width - 2 * margin;
        var cell = Format("0", 10).Width / 10;
        size = Math.Clamp(usable / (cell * Math.Clamp(rows.Max(r => r.Length), 30, 48)), 8, 15);
        step = Math.Ceiling(size * 1.38);
        int columns = (int)(usable / (cell * size) + 0.0001);
        perPage = (int)((height - 2 * margin) / step) - 3;
        if (columns < 16 || perPage < 1) throw new InvalidDataException("MT1 · Paper too small");
        lines = rows.SelectMany(row => Wrap(row, columns)).ToArray();
    }

    private static IEnumerable<string> Wrap(string line, int columns)
    {
        for (int i = 0; i < line.Length; i += columns)
            yield return line.Substring(i, Math.Min(columns, line.Length - i));
    }

    private FormattedText Format(string text, double fontSize) =>
        new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, fontSize, Brushes.Black, 1);

    public override bool IsPageCountValid => true;
    public override int PageCount => (lines.Length + perPage - 1) / perPage;
    public override Size PageSize { get; set; }
    public override IDocumentPaginatorSource? Source => null;

    public override DocumentPage GetPage(int pageNumber)
    {
        if (pageNumber < 0 || pageNumber >= PageCount) return DocumentPage.Missing;
        var page = new DrawingVisual();
        using (var dc = page.RenderOpen())
        {
            dc.DrawText(Format("OpenSkiTime MT1", size), new(margin, margin));
            double y = margin + 1.4 * step;
            dc.DrawLine(new Pen(Brushes.Black, .8), new(margin, y), new(PageSize.Width - margin, y));
            int start = pageNumber * perPage;
            for (int i = 0; i < perPage && start + i < lines.Length; i++)
                dc.DrawText(Format(lines[start + i], size), new(margin, margin + (i + 2) * step));
            dc.DrawText(Format($"{pageNumber + 1} / {PageCount}", size * .85),
                new(margin, PageSize.Height - margin - step));
        }
        return new DocumentPage(page, PageSize, Rect.Empty, Rect.Empty);
    }
}
