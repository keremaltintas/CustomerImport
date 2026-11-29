using System.Runtime.CompilerServices;
using System.Text;
using CustomerImport.Application.Abstractions.Csv;

namespace CustomerImport.Infrastructure.Csv;

/// <summary>
/// RFC 4180 uyumlu, akış (streaming) tabanlı CSV okuyucu.
/// <list type="bullet">
/// <item>Dosyanın tamamını belleğe almaz; satır satır okur (1 milyon+ satır için uygundur).</item>
/// <item>Ayraç ilk satırdan otomatik algılanır: virgül (,), noktalı virgül (;) veya sekme.</item>
/// <item>Tırnak içindeki ayraçları, kaçışlı tırnakları ("") ve çok satırlı alanları destekler.</item>
/// <item>UTF-8 (BOM'lu/BOM'suz) ve BOM'lu UTF-16 dosyaları okur.</item>
/// <item>Boş satırlar atlanır.</item>
/// </list>
/// </summary>
public sealed class StreamingCsvReader : ICsvReader
{
    private const int BufferSize = 64 * 1024;
    private static readonly char[] CandidateDelimiters = [',', ';', '\t'];

    public async IAsyncEnumerable<CsvRow> ReadAsync(Stream stream, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, BufferSize, leaveOpen: true);

        var fields = new List<string>(16);
        var field = new StringBuilder(64);
        var raw = new StringBuilder(256);
        char? delimiter = null;
        var inQuotes = false;
        long lineNumber = 0;
        long recordStartLine = 0;

        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            lineNumber++;

            if (!inQuotes)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;

                fields.Clear();
                field.Clear();
                raw.Clear();
                recordStartLine = lineNumber;
                delimiter ??= DetectDelimiter(line);
            }
            else
            {
                // Tırnak içindeki alan bir sonraki satıra taşmış: satır sonunu alanın parçası olarak koru.
                field.Append('\n');
                raw.Append('\n');
            }

            raw.Append(line);
            inQuotes = ParseLine(line, delimiter!.Value, fields, field, inQuotes);

            if (inQuotes) continue; // kayıt bir sonraki satırda devam ediyor

            fields.Add(field.ToString());
            field.Clear();
            yield return new CsvRow(recordStartLine, fields.ToArray(), raw.ToString());
        }

        if (inQuotes)
        {
            // Dosya sonunda kapanmamış tırnak: satırı bozuk olarak bildir.
            fields.Add(field.ToString());
            yield return new CsvRow(recordStartLine, fields.ToArray(), raw.ToString(), IsMalformed: true);
        }
    }

    /// <summary>
    /// Satırı ayrıştırır. Satır sonunda tırnak hâlâ açıksa true döner.
    /// </summary>
    internal static bool ParseLine(string line, char delimiter, List<string> fields, StringBuilder field, bool inQuotes)
    {
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];

            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"')
                    {
                        field.Append('"'); // kaçışlı tırnak ("")
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    field.Append(c);
                }
            }
            else if (c == '"' && IsBlank(field))
            {
                field.Clear(); // tırnaktan önceki boşlukları yok say
                inQuotes = true;
            }
            else if (c == delimiter)
            {
                fields.Add(field.ToString());
                field.Clear();
            }
            else
            {
                field.Append(c);
            }
        }

        return inQuotes;
    }

    internal static char DetectDelimiter(string headerLine)
    {
        var best = ',';
        var bestCount = 0;
        foreach (var candidate in CandidateDelimiters)
        {
            var count = 0;
            foreach (var c in headerLine)
                if (c == candidate) count++;

            if (count > bestCount)
            {
                best = candidate;
                bestCount = count;
            }
        }
        return best;
    }

    private static bool IsBlank(StringBuilder sb)
    {
        for (var i = 0; i < sb.Length; i++)
            if (!char.IsWhiteSpace(sb[i])) return false;
        return true;
    }
}
