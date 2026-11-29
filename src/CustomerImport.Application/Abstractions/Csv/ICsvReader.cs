namespace CustomerImport.Application.Abstractions.Csv;

/// <summary>
/// CSV dosyasını satır satır, belleğe tamamını almadan (streaming) okur.
/// </summary>
public interface ICsvReader
{
    IAsyncEnumerable<CsvRow> ReadAsync(Stream stream, CancellationToken cancellationToken);
}

/// <summary>
/// CSV'den okunan tek bir kayıt.
/// </summary>
/// <param name="LineNumber">Kaydın dosyada başladığı satır numarası (başlık = 1).</param>
/// <param name="Fields">Ayrıştırılmış alanlar.</param>
/// <param name="RawLine">Satırın ham hali.</param>
/// <param name="IsMalformed">Kapanmamış tırnak gibi yapısal bozukluk varsa true.</param>
public sealed record CsvRow(long LineNumber, string[] Fields, string RawLine, bool IsMalformed = false);
