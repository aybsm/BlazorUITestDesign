using BlazorUITestDesign.Models;
using Microsoft.Extensions.Caching.Memory;

namespace BlazorUITestDesign.Api.Features.Inventory;

/// <summary>
/// Decorator around the real repository: a past snapshot never changes, so its answer is kept for hours;
/// today's may still be loading, so it is kept briefly. Endpoints do not know a cache exists.
/// </summary>
public sealed class CachedInventoryRepository(InventoryRepository inner, IMemoryCache cache) : IInventoryRepository
{
    public async Task<InventoryDashboard> GetDashboardAsync(InventoryDashboardQuery query, CancellationToken ct)
    {
        if (!query.Refresh && cache.TryGetValue(query.CacheKey, out InventoryDashboard? hit) && hit is not null)
            return hit;

        var data = await inner.GetDashboardAsync(query, ct);
        var ttl = query.Date < DateTime.Today ? TimeSpan.FromHours(6) : TimeSpan.FromMinutes(5);
        cache.Set(query.CacheKey, data, ttl);
        return data;
    }

    public async Task<InboundFlow> GetInboundFlowAsync(InboundFlowQuery query, CancellationToken ct)
    {
        if (!query.Refresh && cache.TryGetValue(query.CacheKey, out InboundFlow? hit) && hit is not null)
            return hit;

        var data = await inner.GetInboundFlowAsync(query, ct);
        var ttl = query.Date < DateTime.Today ? TimeSpan.FromHours(6) : TimeSpan.FromMinutes(5);
        cache.Set(query.CacheKey, data, ttl);
        return data;
    }
}
