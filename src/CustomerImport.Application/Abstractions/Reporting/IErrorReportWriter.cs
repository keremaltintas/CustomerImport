namespace CustomerImport.Application.Abstractions.Reporting;

/// <summary>
/// Bir aktarım işlemine ait hata raporunu verilen akışa (ör. HTTP yanıtı) yazar.
/// </summary>
public interface IErrorReportWriter
{
    Task WriteAsync(Guid importJobId, Stream output, CancellationToken cancellationToken);
}
