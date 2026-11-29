namespace CustomerImport.Application.Common;

/// <summary>
/// Sayfalanmış liste sonucu.
/// </summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, long TotalCount)
{
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasNextPage => Page < TotalPages;
    public bool HasPreviousPage => Page > 1;
}

/// <summary>
/// Sayfalama parametreleri. Değerler güvenli aralığa çekilir.
/// </summary>
public record PageRequest
{
    public const int DefaultPageSize = 50;
    public const int MaxPageSize = 1000;

    private readonly int _page = 1;
    private readonly int _pageSize = DefaultPageSize;

    /// <summary>Sayfa numarası (1'den başlar).</summary>
    public int Page
    {
        get => _page;
        init => _page = value < 1 ? 1 : value;
    }

    /// <summary>Sayfa başına kayıt sayısı (en fazla 1000).</summary>
    public int PageSize
    {
        get => _pageSize;
        init => _pageSize = value < 1 ? DefaultPageSize : Math.Min(value, MaxPageSize);
    }

    public int Skip => (Page - 1) * PageSize;
}
