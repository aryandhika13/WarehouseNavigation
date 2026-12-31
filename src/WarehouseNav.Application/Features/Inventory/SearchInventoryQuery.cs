using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using WarehouseNav.Application.Common.Interfaces;
using WarehouseNav.Shared.DTOs;
using WarehouseNav.Shared.Enums;

namespace WarehouseNav.Application.Features.Inventory;

public sealed record SearchInventoryQuery(Guid WarehouseId, string Query)
    : IRequest<IReadOnlyList<InventorySearchResultDto>>;

public sealed class SearchInventoryQueryValidator : AbstractValidator<SearchInventoryQuery>
{
    public SearchInventoryQueryValidator()
    {
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.Query).NotEmpty().MinimumLength(2).MaximumLength(100);
    }
}

public sealed class SearchInventoryQueryHandler(IWarehouseNavDbContext db)
    : IRequestHandler<SearchInventoryQuery, IReadOnlyList<InventorySearchResultDto>>
{
    public async Task<IReadOnlyList<InventorySearchResultDto>> Handle(SearchInventoryQuery request, CancellationToken ct)
    {
        var term = request.Query.Trim().ToLowerInvariant();

        var rows = await db.BinInventories
            .AsNoTracking()
            .Where(bi => bi.StorageBin != null &&
                         bi.StorageBin.IsActive &&
                         bi.StorageBin.Rack != null &&
                         bi.StorageBin.Rack.WarehouseId == request.WarehouseId &&
                         bi.SkuItem != null &&
                         (bi.SkuItem.SkuCode.ToLower().Contains(term) ||
                          bi.SkuItem.Name.ToLower().Contains(term) ||
                          bi.StorageBin.LocationCode.ToLower().Contains(term)))
            .OrderBy(bi => bi.SkuItem!.SkuCode)
            .ThenBy(bi => bi.StorageBin!.LocationCode)
            .Take(50)
            .Select(bi => new
            {
                SkuItemId = bi.SkuItem!.Id,
                bi.SkuItem.SkuCode,
                SkuName = bi.SkuItem.Name,
                bi.SkuItem.Category,
                bi.SkuItem.Unit,
                StorageBinId = bi.StorageBin!.Id,
                bi.StorageBin.LocationCode,
                RackId = bi.StorageBin.Rack!.Id,
                RackCode = bi.StorageBin.Rack.Code,
                bi.StorageBin.BayNumber,
                bi.StorageBin.LevelNumber,
                bi.StorageBin.Rack.AccessNodeId,
                bi.Quantity,
                bi.StorageBin.BaySpan,
                bi.StorageBin.LevelSpan,
                bi.StorageBin.MaxCapacity,
                bi.StorageBin.LowCapacityThresholdPercent,
                UsedCapacity = bi.StorageBin.Inventories.Sum(x => x.Quantity)
            })
            .ToListAsync(ct);

        return rows.Select(r =>
        {
            var remaining = Math.Max(0, r.MaxCapacity - r.UsedCapacity);
            var status = remaining == 0
                ? BinCapacityStatus.Full
                : (remaining * 100.0 / r.MaxCapacity) <= r.LowCapacityThresholdPercent
                    ? BinCapacityStatus.LowCapacity
                    : BinCapacityStatus.Available;

            var message = status switch
            {
                BinCapacityStatus.Full => $"Bin penuh ({r.UsedCapacity}/{r.MaxCapacity} unit)",
                BinCapacityStatus.LowCapacity => $"Kapasitas hampir penuh: tersisa {remaining} dari {r.MaxCapacity} unit",
                _ => null
            };

            return new InventorySearchResultDto(
                r.SkuItemId,
                r.SkuCode,
                r.SkuName,
                r.Category,
                r.Unit,
                r.StorageBinId,
                r.LocationCode,
                r.RackId,
                r.RackCode,
                r.BayNumber,
                r.LevelNumber,
                r.AccessNodeId,
                r.Quantity,
                r.BaySpan,
                r.LevelSpan,
                r.MaxCapacity,
                r.UsedCapacity,
                remaining,
                status,
                message);
        }).ToList();
    }
}