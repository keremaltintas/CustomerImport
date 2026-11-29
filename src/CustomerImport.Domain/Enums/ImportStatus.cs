namespace CustomerImport.Domain.Enums;

/// <summary>
/// Dosya aktarım işleminin durumu.
/// </summary>
public enum ImportStatus
{
    /// <summary>Dosya yüklendi, işlenmek üzere kuyrukta bekliyor.</summary>
    Pending = 0,

    /// <summary>Dosya arka planda işleniyor.</summary>
    Processing = 1,

    /// <summary>Tüm kayıtlar hatasız aktarıldı.</summary>
    Completed = 2,

    /// <summary>İşlem başarısız oldu ya da hiçbir kayıt aktarılamadı.</summary>
    Failed = 3,

    /// <summary>Kayıtların bir kısmı aktarıldı, bir kısmı hatalı veya mükerrer.</summary>
    PartiallyCompleted = 4
}
