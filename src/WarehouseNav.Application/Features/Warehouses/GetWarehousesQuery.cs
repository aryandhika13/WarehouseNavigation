using MediatR;
using Microsoft.EntityFrameworkCore;
using WarehouseNav.Application.Common.Interfaces;
using WarehouseNav.Shared.DTOs;

namespace WarehouseNav.Application.Features.Warehouses;

public sealed record GetWarehousesQuery() : IRequest<IReadOnlyList<WarehouseSummaryDto>>;

public sealed class GetWarehousesQueryHandler(IWarehouseNavDbContext db)
    : IRequestHandler<GetWarehousesQuery, IReadOnlyList<WarehouseSummaryDto>>
{
    public async Task<IReadOnlyList<WarehouseSummaryDto>> Handle(GetWarehousesQuery request, CancellationToken ct)
    {
        return await db.Warehouses
            .AsNoTracking()
            .OrderBy(w => w.Code)
            .Select(w => new WarehouseSummaryDto(w.Id, w.Code, w.Name, w.WidthMeters, w.HeightMeters))
            .ToListAsync(ct);
    }
}

