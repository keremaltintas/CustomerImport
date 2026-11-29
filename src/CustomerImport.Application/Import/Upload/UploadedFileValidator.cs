using CustomerImport.Application.Common.Exceptions;
using CustomerImport.Application.Dtos;
using CustomerImport.Application.Options;
using Microsoft.Extensions.Options;

namespace CustomerImport.Application.Import.Upload;

/// <summary>
/// Yüklenen dosyanın ad, uzantı, içerik türü ve boyut kontrolü.
/// İçerik (başlık satırı) kontrolü dosya kaydedildikten sonra yapılır.
/// </summary>
public sealed class UploadedFileValidator(IOptions<ImportOptions> options)
{
    public const int MaxFileNameLength = 255;

    private readonly ImportOptions _options = options.Value;

    public void Validate(FileUploadRequest request)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(request.FileName))
            errors.Add("Dosya adı boş olamaz.");
        else
        {
            if (request.FileName.Length > MaxFileNameLength)
                errors.Add($"Dosya adı en fazla {MaxFileNameLength} karakter olabilir.");

            var extension = Path.GetExtension(request.FileName);
            if (!_options.AllowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
                errors.Add($"Geçersiz dosya formatı: '{extension}'. İzin verilen uzantılar: {string.Join(", ", _options.AllowedExtensions)}.");
        }

        if (request.Length <= 0)
            errors.Add("Dosya boş.");
        else if (request.Length > _options.MaxFileSizeBytes)
            errors.Add($"Dosya boyutu ({ToMegabytes(request.Length)} MB) izin verilen sınırı ({ToMegabytes(_options.MaxFileSizeBytes)} MB) aşıyor.");

        if (!string.IsNullOrWhiteSpace(request.ContentType))
        {
            var mediaType = request.ContentType.Split(';')[0].Trim();
            if (!_options.AllowedContentTypes.Contains(mediaType, StringComparer.OrdinalIgnoreCase))
                errors.Add($"Geçersiz içerik türü: '{mediaType}'. Lütfen CSV dosyası yükleyiniz.");
        }

        if (errors.Count > 0)
            throw new FileValidationException(errors);
    }

    private static string ToMegabytes(long bytes) => (bytes / 1024d / 1024d).ToString("0.##");
}
