using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using WarehouseNav.Application.Common.Interfaces;
using WarehouseNav.Shared.DTOs;

namespace WarehouseNav.Application.Features.Inventory;

public sealed record AdjustBinStockCommand(
    Guid StorageBinId,
    Guid SkuItemId,
    int QuantityDelta) : IRequest<BinCapacityInfoDto>;

public sealed class AdjustBinStockCommandValidator : AbstractValidator<AdjustBinStockCommand>
{
    public AdjustBinStockCommandValidator()
    {
        RuleFor(x => x.StorageBinId).NotEmpty();
        RuleFor(x => x.SkuItemId).NotEmpty();
        RuleFor(x => x.QuantityDelta)
            .NotEqual(0)
            .WithMessage("QuantityDelta tidak boleh 0 (gunakan positif untuk stock-in, negatif untuk stock-out).");
    }
}

public sealed class AdjustBinStockCommandHandler(IWarehouseNavDbContext db)
    : IRequestHandler<AdjustBinStockCommand, BinCapacityInfoDto>
{
    public async Task<BinCapacityInfoDto> Handle(AdjustBinStockCommand request, CancellationToken ct)
    {
        var skuExists = await db.SkuItems.AnyAsync(s => s.Id == request.SkuItemId, ct);
        if (!skuExists)
            throw new KeyNotFoundException($"SkuItem '{request.SkuItemId}' tidak ditemukan.");

        return await db.ExecuteInBinLockTransactionAsync(
            request.StorageBinId,
            token => ExecuteAdjustmentAsync(request, token),
            ct);
    }

    private async Task<BinCapacityInfoDto> ExecuteAdjustmentAsync(AdjustBinStockCommand request, CancellationToken ct)
    {
        var bin = await db.StorageBins
            .Include(b => b.Inventories)
            .FirstOrDefaultAsync(b => b.Id == request.StorageBinId && b.IsActive, ct)
            ?? throw new KeyNotFoundException($"StorageBin '{request.StorageBinId}' tidak ditemukan atau tidak aktif.");

        var existingItem = bin.Inventories.FirstOrDefault(i => i.SkuItemId == request.SkuItemId);
        var updatedItem = bin.AdjustStock(request.SkuItemId, request.QuantityDelta);

        if (existingItem is not null && updatedItem is null)
            db.BinInventories.Remove(existingItem);
        else if (existingItem is null && updatedItem is not null)
            db.BinInventories.Add(updatedItem);

        await db.SaveChangesAsync(ct);

        return new BinCapacityInfoDto(
            bin.Id,
            bin.LocationCode,
            bin.MaxCapacity,
            bin.UsedCapacity,
            bin.RemainingCapacity,
            bin.CapacityStatus,
            bin.GetCapacityMessage());
    }
}
