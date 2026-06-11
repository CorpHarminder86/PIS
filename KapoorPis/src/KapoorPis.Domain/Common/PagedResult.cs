namespace KapoorPis.Domain.Common;

/// <summary>
/// Server-side paging envelope. Because the stored procedures are frozen and
/// return full result sets, paging is applied in the API/application layer
/// over the materialized rows (see the plan's cross-cutting section).
/// </summary>
public sealed class PagedResult<T>
{
    public IReadOnlyList<T> Items { get; init; } = [];
    public int TotalCount { get; init; }
    public int Page { get; init; }
    public int PageSize { get; init; }

    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);

    public static PagedResult<T> Create(IReadOnlyList<T> all, int page, int pageSize)
    {
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 25;
        var items = all.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return new PagedResult<T>
        {
            Items = items,
            TotalCount = all.Count,
            Page = page,
            PageSize = pageSize
        };
    }
}
