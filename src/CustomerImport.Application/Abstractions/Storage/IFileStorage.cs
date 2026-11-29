namespace CustomerImport.Application.Abstractions.Storage;

/// <summary>
/// Yüklenen dosyaların saklandığı ortam (yerel disk, blob storage vb.).
/// </summary>
public interface IFileStorage
{
    /// <summary>Dosyayı saklar ve daha sonra okumak için kullanılacak yolu döner.</summary>
    Task<string> SaveAsync(Stream content, string originalFileName, CancellationToken cancellationToken);

    Stream OpenRead(string storedPath);

    void Delete(string storedPath);
}
