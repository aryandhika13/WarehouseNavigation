using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using WarehouseNav.Application.Common.Interfaces;
using WarehouseNav.Shared.DTOs;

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

        return await db.BinInventories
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
            .Select(bi => new InventorySearchResultDto(
                bi.SkuItem!.Id,
                bi.SkuItem.SkuCode,
                bi.SkuItem.Name,
                bi.SkuItem.Category,
                bi.SkuItem.Unit,
                bi.StorageBin!.Id,
                bi.StorageBin.LocationCode,
                bi.StorageBin.Rack!.Id,
                bi.StorageBin.Rack.Code,
                bi.StorageBin.BayNumber,
                bi.StorageBin.LevelNumber,
                bi.StorageBin.Rack.AccessNodeId,
                bi.Quantity))
            .ToListAsync(ct);
    }
}