using System.Text;
using CustomerImport.Application.Abstractions.Persistence;
using CustomerImport.Application.Abstractions.Reporting;
using CustomerImport.Domain.Enums;

namespace CustomerImport.Infrastructure.Reporting;

/// <summary>
/// Hata raporunu CSV olarak yazar. Excel'de Türkçe karakterlerin doğru görünmesi için
/// UTF-8 BOM eklenir ve Türkçe Excel'in varsayılanı olan noktalı virgül (;) ayraç kullanılır.
/// Kayıtlar veritabanından akış halinde okunduğu için milyonlarca satırda da bellek sabit kalır.
/// </summary>
public sealed class CsvErrorReportWriter(IImportErrorRepository errors) : IErrorReportWriter
{
    private const char Delimiter = ';';
    private const int FlushEvery = 5_000;

    private static readonly char[] CharsRequiringQuotes = [Delimiter, '"', '\n', '\r', ','];

    private static readonly string[] Header =
        ["Satır No", "Hata Türü", "Hata Açıklaması", "Müşteri No", "T.C. Kimlik No", "Ham Veri"];

    public async Task WriteAsync(Guid importJobId, Stream output, CancellationToken cancellationToken)
    {
        await output.WriteAsync(Encoding.UTF8.GetPreamble(), cancellationToken);
        await using var writer = new StreamWriter(output, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), 64 * 1024, leaveOpen: true);

        await writer.WriteLineAsync(string.Join(Delimiter, Header.Select(Escape)));

        var count = 0;
        await foreach (var e in errors.StreamAsync(importJobId, cancellationToken).WithCancellation(cancellationToken))
        {
            await writer.WriteLineAsync(string.Join(Delimiter,
                e.RowNumber.ToString(),
                Escape(TranslateType(e.ErrorType)),
                Escape(e.ErrorMessage),
                Escape(e.CustomerNumber),
                Escape(e.NationalId),
                Escape(e.RawData)));

            if (++count % FlushEvery == 0)
                await writer.FlushAsync(cancellationToken);
        }

        await writer.FlushAsync(cancellationToken);
    }

    private static string TranslateType(ImportErrorType type) => type switch
    {
        ImportErrorType.Format => "Format Hatası",
        ImportErrorType.Validation => "Validasyon Hatası",
        ImportErrorType.Duplicate => "Mükerrer Kayıt",
        _ => type.ToString()
    };

    internal static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;

        var mustQuote = value.IndexOfAny(CharsRequiringQuotes) >= 0;
        return mustQuote ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
    }
}
