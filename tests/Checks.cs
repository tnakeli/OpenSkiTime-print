using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Xps.Packaging;
using MT1Print;

static class Checks
{
    static void Check(bool success)
    {
        if (!success) throw new InvalidOperationException("Check failed");
    }

    [STAThread]
    static void Main()
    {
        var window = new MainWindow();
        window.Measure(new Size(660, 480));
        window.Arrange(new Rect(0, 0, 660, 480));
        window.Close();

        const string first = " 0001 C0  08:03:04.12345 00";
        var data = Encoding.ASCII.GetBytes(first + "\r\n" + first + "\r\rM0200 C1  08:03:04.0123\nlast");
        Tape tape = new();
        foreach (byte value in data) tape.Append([value]);
        Check(tape.Rows.SequenceEqual([first, first, "M0200 C1  08:03:04.0123", "last"]));
        Check(tape.Bytes.SequenceEqual(data));
        Check(Tape.Load(new MemoryStream(data)).Text == tape.Text);
        tape.Append([0, 255]);
        Check(tape.Rows.Last() == @"last\x00\xFF");
        try { tape.Append(new byte[1048576]); throw new Exception(); }
        catch (InvalidDataException) { Check(tape.Length == data.Length + 2); }

        var rows = Enumerable.Range(1, 120).Select(i => $" {i:0000} C0  08:03:04.{i:00000} 00").ToArray();
        foreach (int width in new[] { 180, 760 })
        {
            var pages = new TapePages(rows, width, 1050);
            Check(pages.PageCount > 1);
            Check(pages.GetPage(pages.PageCount) == DocumentPage.Missing);
            Directory.CreateDirectory("artifacts");
            string path = $"artifacts/check-{width}.xps";
            if (File.Exists(path)) File.Delete(path);
            using (var doc = new XpsDocument(path, FileAccess.ReadWrite))
                XpsDocument.CreateXpsDocumentWriter(doc).Write(pages);
            using var saved = new XpsDocument(path, FileAccess.Read);
            var sequence = saved.GetFixedDocumentSequence();
            Check(sequence.DocumentPaginator.PageCount == pages.PageCount);
        }
        Console.WriteLine("MT1 checks passed");
    }
}
