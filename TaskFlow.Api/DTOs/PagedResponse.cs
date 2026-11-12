namespace TaskFlow.DTOs;

public class PagedResponse<T>
{
    public List<T> Items { get; set; } = new();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }

    public int TotalPages =>
        PageSize == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);

    // Convertit chaque élément (par exemple une entité en DTO), en gardant la pagination.
    public PagedResponse<TOut> Map<TOut>(Func<T, TOut> selector)
    {
        return new PagedResponse<TOut>
        {
            Items = Items.Select(selector).ToList(),
            Page = Page,
            PageSize = PageSize,
            TotalCount = TotalCount
        };
    }
}