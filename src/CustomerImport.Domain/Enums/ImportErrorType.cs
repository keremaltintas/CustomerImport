namespace CustomerImport.Domain.Enums;

/// <summary>
/// Hatalı kayıt türü.
/// </summary>
public enum ImportErrorType
{
    /// <summary>Satır CSV yapısına uymuyor (kolon sayısı, kapanmamış tırnak vb.).</summary>
    Format = 1,

    /// <summary>Zorunlu alan, T.C. kimlik, e-posta, tarih gibi iş kuralı ihlalleri.</summary>
    Validation = 2,

    /// <summary>Kayıt dosya içinde veya veritabanında zaten mevcut.</summary>
    Duplicate = 3
}
