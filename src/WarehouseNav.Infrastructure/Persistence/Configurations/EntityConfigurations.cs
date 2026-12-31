using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WarehouseNav.Domain.Entities;

namespace WarehouseNav.Infrastructure.Persistence.Configurations;

public sealed class WarehouseConfiguration : IEntityTypeConfiguration<Warehouse>
{
    public void Configure(EntityTypeBuilder<Warehouse> b)
    {
        b.ToTable("warehouses");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(32).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(120).IsRequired();
        b.Property(x => x.WidthMeters).HasColumnName("width_meters");
        b.Property(x => x.HeightMeters).HasColumnName("height_meters");
        b.Property(x => x.GridSizeMeters).HasColumnName("grid_size_meters").HasDefaultValue(1.0);
        b.Property(x => x.LayoutVersion).HasColumnName("layout_version").HasDefaultValue(1);
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        b.HasIndex(x => x.Code).IsUnique();
    }
}

public sealed class ZoneConfiguration : IEntityTypeConfiguration<Zone>
{
    public void Configure(EntityTypeBuilder<Zone> b)
    {
        b.ToTable("zones");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.WarehouseId).HasColumnName("warehouse_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(16).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(80).IsRequired();
        b.Property(x => x.ColorHex).HasColumnName("color_hex").HasMaxLength(9).IsRequired();
        b.Property(x => x.PosX).HasColumnName("pos_x");
        b.Property(x => x.PosY).HasColumnName("pos_y");
        b.Property(x => x.WidthMeters).HasColumnName("width_meters");
        b.Property(x => x.HeightMeters).HasColumnName("height_meters");
        b.HasIndex(x => new { x.WarehouseId, x.Code }).IsUnique();
        b.HasOne(x => x.Warehouse).WithMany(w => w.Zones).HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class NavNodeConfiguration : IEntityTypeConfiguration<NavNode>
{
    public void Configure(EntityTypeBuilder<NavNode> b)
    {
        b.ToTable("nav_nodes");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.WarehouseId).HasColumnName("warehouse_id");
        b.Property(x => x.PosX).HasColumnName("pos_x");
        b.Property(x => x.PosY).HasColumnName("pos_y");
        b.Property(x => x.NodeType).HasColumnName("node_type").HasConversion<string>().HasMaxLength(24).IsRequired();
        b.Property(x => x.Label).HasColumnName("label").HasMaxLength(80);
        b.Property(x => x.QrCode).HasColumnName("qr_code").HasMaxLength(64);
        b.Property(x => x.IsWalkable).HasColumnName("is_walkable").HasDefaultValue(true);
        b.Ignore(x => x.Coordinate);
        b.HasIndex(x => x.WarehouseId);
        b.HasIndex(x => x.QrCode).IsUnique();
        b.HasOne(x => x.Warehouse).WithMany(w => w.NavNodes).HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class NavEdgeConfiguration : IEntityTypeConfiguration<NavEdge>
{
    public void Configure(EntityTypeBuilder<NavEdge> b)
    {
        b.ToTable("nav_edges");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.WarehouseId).HasColumnName("warehouse_id");
        b.Property(x => x.FromNodeId).HasColumnName("from_node_id");
        b.Property(x => x.ToNodeId).HasColumnName("to_node_id");
        b.Property(x => x.DistanceMeters).HasColumnName("distance_meters");
        b.Property(x => x.IsOneWay).HasColumnName("is_one_way");
        b.Property(x => x.MaxWidthMeters).HasColumnName("max_width_meters");
        b.Property(x => x.CongestionWeight).HasColumnName("congestion_weight");
        b.Property(x => x.AisleName).HasColumnName("aisle_name").HasMaxLength(64);
        b.Property(x => x.IsBlocked).HasColumnName("is_blocked");
        b.HasIndex(x => x.WarehouseId);
        b.HasIndex(x => new { x.FromNodeId, x.ToNodeId });
        b.HasOne(x => x.Warehouse).WithMany(w => w.NavEdges).HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.FromNode).WithMany().HasForeignKey(x => x.FromNodeId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.ToNode).WithMany().HasForeignKey(x => x.ToNodeId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class RackConfiguration : IEntityTypeConfiguration<Rack>
{
    public void Configure(EntityTypeBuilder<Rack> b)
    {
        b.ToTable("racks");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.WarehouseId).HasColumnName("warehouse_id");
        b.Property(x => x.ZoneId).HasColumnName("zone_id");
        b.Property(x => x.AccessNodeId).HasColumnName("access_node_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(24).IsRequired();
        b.Property(x => x.PosX).HasColumnName("pos_x");
        b.Property(x => x.PosY).HasColumnName("pos_y");
        b.Property(x => x.WidthMeters).HasColumnName("width_meters");
        b.Property(x => x.HeightMeters).HasColumnName("height_meters");
        b.Property(x => x.RotationDeg).HasColumnName("rotation_deg");
        b.Property(x => x.BayCount).HasColumnName("bay_count");
        b.Property(x => x.LevelCount).HasColumnName("level_count");
        b.HasIndex(x => new { x.WarehouseId, x.Code }).IsUnique();
        b.HasOne(x => x.Warehouse).WithMany(w => w.Racks).HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Zone).WithMany(z => z.Racks).HasForeignKey(x => x.ZoneId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.AccessNode).WithMany().HasForeignKey(x => x.AccessNodeId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class StorageBinConfiguration : IEntityTypeConfiguration<StorageBin>
{
    public void Configure(EntityTypeBuilder<StorageBin> b)
    {
        b.ToTable("storage_bins", t =>
        {
            t.HasCheckConstraint("ck_storage_bins_bay_span_positive", "bay_span > 0");
            t.HasCheckConstraint("ck_storage_bins_level_span_positive", "level_span > 0");
            t.HasCheckConstraint("ck_storage_bins_max_capacity_positive", "max_capacity > 0");
            t.HasCheckConstraint("ck_storage_bins_low_capacity_threshold_range", "low_capacity_threshold_percent >= 1 AND low_capacity_threshold_percent <= 99");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.RackId).HasColumnName("rack_id");
        b.Property(x => x.LocationCode).HasColumnName("location_code").HasMaxLength(32).IsRequired();
        b.Property(x => x.BayNumber).HasColumnName("bay_number");
        b.Property(x => x.LevelNumber).HasColumnName("level_number");
        b.Property(x => x.BaySpan).HasColumnName("bay_span").HasDefaultValue(1).IsRequired();
        b.Property(x => x.LevelSpan).HasColumnName("level_span").HasDefaultValue(1).IsRequired();
        b.Property(x => x.MaxCapacity).HasColumnName("max_capacity").HasDefaultValue(100).IsRequired();
        b.Property(x => x.LowCapacityThresholdPercent).HasColumnName("low_capacity_threshold_percent").HasDefaultValue(20).IsRequired();
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Ignore(x => x.EndBayNumber);
        b.Ignore(x => x.EndLevelNumber);
        b.Ignore(x => x.UsedCapacity);
        b.Ignore(x => x.RemainingCapacity);
        b.Ignore(x => x.CapacityStatus);
        b.HasIndex(x => x.LocationCode).IsUnique();
        b.HasIndex(x => new { x.RackId, x.BayNumber, x.LevelNumber }).IsUnique();
        b.HasOne(x => x.Rack).WithMany(r => r.StorageBins).HasForeignKey(x => x.RackId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class SkuItemConfiguration : IEntityTypeConfiguration<SkuItem>
{
    public void Configure(EntityTypeBuilder<SkuItem> b)
    {
        b.ToTable("sku_items");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.SkuCode).HasColumnName("sku_code").HasMaxLength(48).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(160).IsRequired();
        b.Property(x => x.Category).HasColumnName("category").HasMaxLength(64);
        b.Property(x => x.Unit).HasColumnName("unit").HasMaxLength(24).IsRequired();
        b.Property(x => x.WeightKg).HasColumnName("weight_kg");
        b.HasIndex(x => x.SkuCode).IsUnique();
    }
}

public sealed class BinInventoryConfiguration : IEntityTypeConfiguration<BinInventory>
{
    public void Configure(EntityTypeBuilder<BinInventory> b)
    {
        b.ToTable("bin_inventories");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.StorageBinId).HasColumnName("storage_bin_id");
        b.Property(x => x.SkuItemId).HasColumnName("sku_item_id");
        b.Property(x => x.Quantity).HasColumnName("quantity");
        b.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        b.HasIndex(x => new { x.StorageBinId, x.SkuItemId }).IsUnique();
        b.HasOne(x => x.StorageBin).WithMany(s => s.Inventories).HasForeignKey(x => x.StorageBinId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.SkuItem).WithMany(s => s.BinInventories).HasForeignKey(x => x.SkuItemId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class ObstacleConfiguration : IEntityTypeConfiguration<Obstacle>
{
    public void Configure(EntityTypeBuilder<Obstacle> b)
    {
        b.ToTable("obstacles");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.WarehouseId).HasColumnName("warehouse_id");
        b.Property(x => x.EdgeId).HasColumnName("edge_id");
        b.Property(x => x.NodeId).HasColumnName("node_id");
        b.Property(x => x.ReportedByUserId).HasColumnName("reported_by_user_id");
        b.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(200).IsRequired();
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(16).IsRequired();
        b.Property(x => x.ReportedAt).HasColumnName("reported_at");
        b.Property(x => x.ResolvedAt).HasColumnName("resolved_at");
        b.HasOne(x => x.Warehouse).WithMany(w => w.Obstacles).HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Edge).WithMany().HasForeignKey(x => x.EdgeId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Node).WithMany().HasForeignKey(x => x.NodeId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.ReportedByUser).WithMany().HasForeignKey(x => x.ReportedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> b)
    {
        b.ToTable("app_users");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.DefaultWarehouseId).HasColumnName("default_warehouse_id");
        b.Property(x => x.Username).HasColumnName("username").HasMaxLength(64).IsRequired();
        b.Property(x => x.FullName).HasColumnName("full_name").HasMaxLength(120).IsRequired();
        b.Property(x => x.PasswordHash).HasColumnName("password_hash").IsRequired();
        b.Property(x => x.Role).HasColumnName("role").HasConversion<string>().HasMaxLength(24).IsRequired();
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.HasIndex(x => x.Username).IsUnique();
        b.HasOne(x => x.DefaultWarehouse).WithMany().HasForeignKey(x => x.DefaultWarehouseId).OnDelete(DeleteBehavior.SetNull);
    }
}