namespace CustomerImport.Domain.Common;

/// <summary>
/// Tüm varlıklar için ortak taban sınıf.
/// Kimlikler, indeks parçalanmasını azaltmak için zaman sıralı (UUID v7) üretilir.
/// </summary>
public abstract class BaseEntity
{
    public Guid Id { get; protected set; } = Guid.CreateVersion7();
}
