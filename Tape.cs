using System.IO;
using System.Text;

namespace MT1Print;

public sealed class Tape
{
    private const int Limit = 1024 * 1024;
    private readonly MemoryStream raw = new();
    public int Length => (int)raw.Length;
    public byte[] Bytes => raw.ToArray();
    public IReadOnlyList<string> Rows { get; private set; } = [];
    public string Text => string.Join(Environment.NewLine, Rows);

    public static Tape Load(Stream input)
    {
        if (input.Length > Limit) throw new InvalidDataException("MT1 · max 1 MiB");
        byte[] bytes = new byte[input.Length];
        input.ReadExactly(bytes);
        Tape result = new();
        result.Append(bytes);
        return result;
    }

    public void Append(ReadOnlySpan<byte> bytes)
    {
        if (Length + bytes.Length > Limit) throw new InvalidDataException("MT1 · max 1 MiB");
        raw.Write(bytes);
        var text = Encoding.Latin1.GetString(raw.GetBuffer(), 0, Length);
        Rows = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(Visible).ToArray();
    }

    // Keep unexpected bytes visible without passing control characters to the printer.
    private static string Visible(string line)
    {
        if (line.All(c => c >= ' ' && c <= '~')) return line;
        var output = new StringBuilder();
        foreach (char c in line)
        {
            if (c >= ' ' && c <= '~') output.Append(c);
            else output.Append($"\\x{(int)c:X2}");
        }
        return output.ToString();
    }
}
