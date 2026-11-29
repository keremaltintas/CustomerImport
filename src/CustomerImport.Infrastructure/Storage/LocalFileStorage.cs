using CustomerImport.Application.Abstractions.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CustomerImport.Infrastructure.Storage;

public sealed class FileStorageOptions
{
    public const string SectionName = "FileStorage";

    /// <summary>Yüklenen dosyaların saklanacağı klasör. Göreli yol uygulama klasörüne göre çözülür.</summary>
    public string RootPath { get; set; } = "App_Data/uploads";
}

/// <summary>
/// Dosyaları yerel diskte saklar: <c>{RootPath}/yyyy/MM/dd/{guid}.csv</c>.
/// Kullanıcının verdiği dosya adı güvenlik nedeniyle (path traversal) disk yolunda kullanılmaz.
/// </summary>
public sealed class LocalFileStorage : IFileStorage
{
    private const int BufferSize = 1024 * 1024;
    private readonly string _rootPath;
    private readonly ILogger<LocalFileStorage> _logger;

    public LocalFileStorage(IOptions<FileStorageOptions> options, ILogger<LocalFileStorage> logger)
    {
        _logger = logger;
        var root = options.Value.RootPath;
        _rootPath = Path.GetFullPath(Path.IsPathRooted(root) ? root : Path.Combine(AppContext.BaseDirectory, root));
        Directory.CreateDirectory(_rootPath);
    }

    public async Task<string> SaveAsync(Stream content, string originalFileName, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var directory = Path.Combine(_rootPath, now.ToString("yyyy"), now.ToString("MM"), now.ToString("dd"));
        Directory.CreateDirectory(directory);

        var extension = Path.GetExtension(originalFileName).ToLowerInvariant();
        var path = Path.Combine(directory, $"{Guid.NewGuid():N}{extension}");

        await using var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None,
            BufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan);
        await content.CopyToAsync(target, BufferSize, cancellationToken);

        return path;
    }

    public Stream OpenRead(string storedPath)
    {
        EnsureInsideRoot(storedPath);
        return new FileStream(storedPath, FileMode.Open, FileAccess.Read, FileShare.Read,
            BufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan);
    }

    public void Delete(string storedPath)
    {
        try
        {
            EnsureInsideRoot(storedPath);
            if (File.Exists(storedPath)) File.Delete(storedPath);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Dosya silinemedi: {Path}", storedPath);
        }
    }

    private void EnsureInsideRoot(string path)
    {
        var full = Path.GetFullPath(path);
        if (!full.StartsWith(_rootPath, StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException("Depolama klasörü dışındaki dosyalara erişilemez.");
    }
}
