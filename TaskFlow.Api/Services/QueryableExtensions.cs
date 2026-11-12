using Microsoft.EntityFrameworkCore;
using TaskFlow.DTOs;

namespace TaskFlow.Services;

public static class QueryableExtensions
{
    // Compte le total, puis ne lit en base que la page demandée.
    public static async Task<PagedResponse<T>> ToPagedAsync<T>(
        this IQueryable<T> query,
        int page,
        int pageSize)
    {
        var totalCount = await query.CountAsync();

        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedResponse<T>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }
}