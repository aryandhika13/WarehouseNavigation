using Microsoft.EntityFrameworkCore;
using WarehouseNav.Application.Common.Interfaces;
using WarehouseNav.Domain.Entities;
using WarehouseNav.Domain.ValueObjects;
using WarehouseNav.Shared.Enums;

namespace WarehouseNav.Infrastructure.Persistence;

public static class DevelopmentDataSeeder
{
    public static readonly Guid DefaultWarehouseId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    public static readonly Guid SecondWarehouseId = Guid.Parse("20000000-0000-0000-0000-000000000002");

    private static readonly (string Code, string Name, string Category, string Unit, double Weight, string Location, int Qty)[] DefaultSkuDefs =
    [
        ("SKU-1001", "Baut Baja M10 Box 100",       "Hardware",    "BOX", 4.5,  "A01-B01-L1", 120),
        ("SKU-1002", "Mur Hex M10 Box 100",         "Hardware",    "BOX", 3.2,  "A01-B02-L1", 95),
        ("SKU-1003", "Bearing SKF 6205",            "Sparepart",   "PCS", 0.4,  "A01-B03-L2", 210),
        ("SKU-1004", "V-Belt A42 Industrial",       "Sparepart",   "PCS", 0.6,  "A02-B01-L1", 80),
        ("SKU-1005", "Oli Hidrolik ISO VG 46 20L",  "Lubricant",   "PAIL",18.5, "A02-B02-L1", 40),
        ("SKU-1006", "Filter Oli Forklift Toyota",  "Sparepart",   "PCS", 0.8,  "A02-B03-L3", 65),
        ("SKU-1007", "Sarung Tangan Safety Nitril", "PPE",         "BOX", 1.2,  "A03-B01-L1", 150),
        ("SKU-1008", "Helm Proyek SNI Kuning",      "PPE",         "PCS", 0.5,  "A03-B02-L2", 90),
        ("SKU-1009", "Rompi Reflektif High-Vis",    "PPE",         "PCS", 0.3,  "A03-B03-L2", 110),
        ("SKU-1010", "Lakban Bening 48mm Karton",   "Packaging",   "CTN", 9.0,  "A04-B01-L1", 75),
        ("SKU-1011", "Stretch Film 50cm x 300m",    "Packaging",   "ROLL",3.8,  "A04-B02-L2", 130),
        ("SKU-1012", "Kardus Packing 40x30x30",     "Packaging",   "BDL", 12.0, "A04-B03-L3", 60),
        ("SKU-2001", "Pallet Plastik 120x100 Heavy","Bulk",        "PCS", 16.0, "B01-B01-L1", 35),
        ("SKU-2002", "Motor Listrik 3-Phase 5HP",   "Machinery",   "UNIT",38.0, "B02-B02-L1", 12),
        ("SKU-2003", "Kabel NYY 4x16mm Roll 100m",  "Electrical",  "ROLL",62.0, "B03-B01-L2", 18),
        ("SKU-2004", "Panel MCB Distribution 12G",  "Electrical",  "UNIT",14.5, "B04-B03-L3", 25),
        ("SKU-2005", "Pipa Baja Seamless 3\" Bundle","Plumbing",   "PALLET",140.0,"B02-B01-L3", 6),
        ("SKU-2006", "Tabung Silinder Nitrogen Tall","Industrial", "UNIT", 88.0, "B03-B02-L2", 10)
    ];

    public static async Task SeedAsync(WarehouseNavDbContext db, IPasswordHasher passwordHasher, CancellationToken ct = default)
    {
        await EnsureMultiSlotSchemaOnPostgresAsync(db, ct);

        if (await db.Warehouses.AnyAsync(ct))
        {
            await EnsureMissingBinsAndInventoriesAsync(db, ct);
            await SeedSecondWarehouseIfMissingAsync(db, ct);
            await EnsureMultiSlotSampleBinsAsync(db, ct);
            await EnsureSampleBinCapacitiesAsync(db, ct);
            return;
        }

        // 1. Warehouse (40m x 24m, grid 1m)
        var wh = new Warehouse(DefaultWarehouseId, "WH-JKT-01", "Gudang Utama Jakarta", 40, 24, 1.0);
        db.Warehouses.Add(wh);

        // 2. 3 Zona: Inbound/Staging (Z-STG), Fast Moving (Z-A), Bulk/Heavy (Z-B)
        var zoneStg = new Zone(Guid.NewGuid(), wh.Id, "STG", "Staging & Receiving", "#3b82f6", 0, 0, 8, 24);
        var zoneA = new Zone(Guid.NewGuid(), wh.Id, "ZA", "Zona A - Fast Moving", "#10b981", 8, 0, 16, 24);
        var zoneB = new Zone(Guid.NewGuid(), wh.Id, "ZB", "Zona B - Bulk & Heavy", "#f59e0b", 24, 0, 16, 24);
        db.Zones.AddRange(zoneStg, zoneA, zoneB);

        // 3. Grid NavNodes (3 kolom lorong: x=4, x=14, x=22, x=30, x=38; 4 baris: y=4, y=10, y=16, y=20)
        var nodes = new Dictionary<string, NavNode>();
        NavNode AddNode(string key, double x, double y, NodeType type, string label, string? qr = null)
        {
            var n = new NavNode(Guid.NewGuid(), wh.Id, new Coordinate2D(x, y), type, label, qr, true);
            nodes[key] = n;
            db.NavNodes.Add(n);
            return n;
        }

        // Staging & QR Entry
        AddNode("S1", 4, 4, NodeType.Staging, "Dock Inbound", "QR-WH01-STG-01");
        AddNode("S2", 4, 12, NodeType.QrCheckpoint, "Checkpoint Main", "QR-WH01-MAIN-01");
        AddNode("S3", 4, 20, NodeType.Staging, "Dock Outbound", "QR-WH01-STG-02");

        // Lorong A1 (x=14) - One-way ke bawah untuk Forklift
        AddNode("A1_T", 14, 4, NodeType.Intersection, "Simpang A1 Utara", "QR-WH01-A1-N");
        AddNode("A1_1", 14, 9, NodeType.RackAccess, "Akses A01/A02");
        AddNode("A1_2", 14, 15, NodeType.RackAccess, "Akses A03/A04");
        AddNode("A1_B", 14, 20, NodeType.Intersection, "Simpang A1 Selatan");

        // Lorong A2 (x=22) - One-way ke atas untuk Forklift
        AddNode("A2_T", 22, 4, NodeType.Intersection, "Simpang A2 Utara");
        AddNode("A2_1", 22, 9, NodeType.RackAccess, "Akses B01");
        AddNode("A2_2", 22, 15, NodeType.RackAccess, "Akses B02");
        AddNode("A2_B", 22, 20, NodeType.Intersection, "Simpang A2 Selatan", "QR-WH01-A2-S");

        // Lorong B1 (x=32) - Dua arah lebar (Forklift & ReachTruck)
        AddNode("B1_T", 32, 4, NodeType.Intersection, "Simpang B1 Utara");
        AddNode("B1_1", 32, 9, NodeType.RackAccess, "Akses B03");
        AddNode("B1_2", 32, 15, NodeType.RackAccess, "Akses B04");
        AddNode("B1_B", 32, 20, NodeType.Intersection, "Simpang B1 Selatan", "QR-WH01-B1-S");

        // 4. NavEdges
        void AddEdge(string from, string to, bool oneWay, double maxWidth, string aisle, double congestion = 1.0)
        {
            var n1 = nodes[from];
            var n2 = nodes[to];
            var dist = n1.Coordinate.DistanceTo(n2.Coordinate);
            db.NavEdges.Add(new NavEdge(Guid.NewGuid(), wh.Id, n1.Id, n2.Id, dist, oneWay, maxWidth, congestion, aisle));
        }

        // Jalur Staging
        AddEdge("S1", "S2", false, 4.0, "Koridor Staging");
        AddEdge("S2", "S3", false, 4.0, "Koridor Staging");

        // Koridor Utama Utara & Selatan (dua arah, lebar 4m)
        AddEdge("S1", "A1_T", false, 4.0, "Koridor Utara");
        AddEdge("A1_T", "A2_T", false, 4.0, "Koridor Utara");
        AddEdge("A2_T", "B1_T", false, 4.0, "Koridor Utara");

        AddEdge("S3", "A1_B", false, 4.0, "Koridor Selatan");
        AddEdge("A1_B", "A2_B", false, 4.0, "Koridor Selatan");
        AddEdge("A2_B", "B1_B", false, 4.0, "Koridor Selatan");

        // Lorong A1: One-Way ke Selatan (Utara -> Selatan), lebar 2.8m
        AddEdge("A1_T", "A1_1", true, 2.8, "Lorong A1");
        AddEdge("A1_1", "A1_2", true, 2.8, "Lorong A1");
        AddEdge("A1_2", "A1_B", true, 2.8, "Lorong A1");

        // Lorong A2: One-Way ke Utara (Selatan -> Utara), lebar 2.8m
        AddEdge("A2_B", "A2_2", true, 2.8, "Lorong A2");
        AddEdge("A2_2", "A2_1", true, 2.8, "Lorong A2");
        AddEdge("A2_1", "A2_T", true, 2.8, "Lorong A2");

        // Lorong B1: Dua arah lebar 3.5m
        AddEdge("B1_T", "B1_1", false, 3.5, "Lorong B1");
        AddEdge("B1_1", "B1_2", false, 3.5, "Lorong B1");
        AddEdge("B1_2", "B1_B", false, 3.5, "Lorong B1");

        // 5. 8 Rak Multi-Level (masing-masing 3 Bay x 3 Level = 9 bin/rak -> 72 StorageBins)
        var rackDefs = new (string Code, Zone Zone, string AccessKey, double X, double Y)[]
        {
            ("A01", zoneA, "A1_1", 10, 7),
            ("A02", zoneA, "A1_1", 16, 7),
            ("A03", zoneA, "A1_2", 10, 13),
            ("A04", zoneA, "A1_2", 16, 13),
            ("B01", zoneB, "A2_1", 24, 7),
            ("B02", zoneB, "A2_2", 24, 13),
            ("B03", zoneB, "B1_1", 34, 7),
            ("B04", zoneB, "B1_2", 34, 13)
        };

        var allBins = new List<StorageBin>();
        foreach (var rd in rackDefs)
        {
            var rack = new Rack(Guid.NewGuid(), wh.Id, rd.Zone.Id, nodes[rd.AccessKey].Id, rd.Code, rd.X, rd.Y, 2.5, 4.0, 0, bayCount: 3, levelCount: 3);
            db.Racks.Add(rack);

            for (var bay = 1; bay <= 3; bay++)
            {
                for (var level = 1; level <= 3; level++)
                {
                    // Multi-slot 1 (WH-JKT-01): B01-B01-L1 memakai 2 bay (B01..B02, L1)
                    if (rd.Code == "B01" && bay == 2 && level == 1)
                        continue;
                    // Multi-slot 2 (WH-JKT-01): B02-B01-L3 memakai 2 bay di lantai 3 (B01..B02, L3)
                    if (rd.Code == "B02" && bay == 2 && level == 3)
                        continue;
                    // Multi-slot 3 (WH-JKT-01): B03-B02-L2 memakai 2 lantai vertikal (B02, L2..L3)
                    if (rd.Code == "B03" && bay == 2 && level == 3)
                        continue;

                    var baySpan = (rd.Code == "B01" && bay == 1 && level == 1) ||
                                  (rd.Code == "B02" && bay == 1 && level == 3) ? 2 : 1;
                    var levelSpan = (rd.Code == "B03" && bay == 2 && level == 2) ? 2 : 1;
                    var bin = new StorageBin(Guid.NewGuid(), rack.Id, LocationCode.Create(rd.Code, bay, level), isActive: true, baySpan: baySpan, levelSpan: levelSpan);
                    allBins.Add(bin);
                    db.StorageBins.Add(bin);
                }
            }
        }

        // 6. 16 SKU Contoh + Penempatan di BinInventory
        var binLookup = allBins.ToDictionary(b => b.LocationCode, StringComparer.OrdinalIgnoreCase);
        foreach (var s in DefaultSkuDefs)
        {
            var sku = new SkuItem(Guid.NewGuid(), s.Code, s.Name, s.Category, s.Unit, s.Weight);
            db.SkuItems.Add(sku);

            if (binLookup.TryGetValue(s.Location, out var bin))
                db.BinInventories.Add(new BinInventory(Guid.NewGuid(), bin.Id, sku.Id, s.Qty));
        }

        // 7. 3 Akun Dummy RBAC (Password default dev: "Pass123!")
        db.AppUsers.AddRange(
            new AppUser(Guid.NewGuid(), wh.Id, "admin", "Administrator Gudang", passwordHasher.Hash("Pass123!"), UserRole.Admin),
            new AppUser(Guid.NewGuid(), wh.Id, "supervisor", "Supervisor Operasional", passwordHasher.Hash("Pass123!"), UserRole.Supervisor),
            new AppUser(Guid.NewGuid(), wh.Id, "operator", "Operator Picker 01", passwordHasher.Hash("Pass123!"), UserRole.Operator)
        );

        await db.SaveChangesAsync(ct);

        await SeedSecondWarehouseIfMissingAsync(db, ct);
        await EnsureSampleBinCapacitiesAsync(db, ct);
    }

    private static async Task SeedSecondWarehouseIfMissingAsync(WarehouseNavDbContext db, CancellationToken ct)
    {
        if (await db.Warehouses.AnyAsync(w => w.Id == SecondWarehouseId, ct))
        {
            await EnsureMultiSkuSampleBinAsync(db, ct);
            return;
        }

        // 1. Warehouse 2 (56m x 34m, grid 1m) dengan rak di sisi atas, tengah, dan bawah
        var wh = new Warehouse(SecondWarehouseId, "WH-SBY-02", "Gudang Distribusi Surabaya", 56, 34, 1.0);
        db.Warehouses.Add(wh);

        // 2. 4 Zona: Staging (Kiri), Zona Utara (Atas), Zona Tengah, Zona Selatan (Bawah)
        var zoneStg = new Zone(Guid.NewGuid(), wh.Id, "STG", "Staging & Receiving", "#3b82f6", 0, 0, 8, 34);
        var zoneNorth = new Zone(Guid.NewGuid(), wh.Id, "ZN", "Zona Utara - High-Bay", "#8b5cf6", 8, 0, 48, 7);
        var zoneCenter = new Zone(Guid.NewGuid(), wh.Id, "ZC", "Zona Tengah - Fast Moving", "#10b981", 8, 7, 48, 20);
        var zoneSouth = new Zone(Guid.NewGuid(), wh.Id, "ZS", "Zona Selatan - Bulk & Heavy", "#f59e0b", 8, 27, 48, 7);
        db.Zones.AddRange(zoneStg, zoneNorth, zoneCenter, zoneSouth);

        // 3. NavNodes
        var nodes = new Dictionary<string, NavNode>();
        NavNode AddNode(string key, double x, double y, NodeType type, string label, string? qr = null)
        {
            var n = new NavNode(Guid.NewGuid(), wh.Id, new Coordinate2D(x, y), type, label, qr, true);
            nodes[key] = n;
            db.NavNodes.Add(n);
            return n;
        }

        // Staging
        AddNode("STG_T", 4, 6, NodeType.Staging, "Dock Inbound Utara", "QR-WH02-STG-01");
        AddNode("STG_M", 4, 17, NodeType.QrCheckpoint, "Checkpoint Main SBY", "QR-WH02-MAIN-01");
        AddNode("STG_B", 4, 28, NodeType.Staging, "Dock Outbound Selatan", "QR-WH02-STG-02");

        // Koridor Utara (y = 6) melayani rak sisi atas N01..N05
        AddNode("NT1", 13, 6, NodeType.RackAccess, "Akses N01");
        AddNode("C1_T", 16, 6, NodeType.Intersection, "Simpang C1 Utara", "QR-WH02-C1-N");
        AddNode("NT2", 22, 6, NodeType.RackAccess, "Akses N02");
        AddNode("C2_T", 29, 6, NodeType.Intersection, "Simpang C2 Utara");
        AddNode("NT3", 31, 6, NodeType.RackAccess, "Akses N03");
        AddNode("NT4", 40, 6, NodeType.RackAccess, "Akses N04");
        AddNode("C3_T", 43, 6, NodeType.Intersection, "Simpang C3 Utara");
        AddNode("NT5", 49, 6, NodeType.RackAccess, "Akses N05");

        // Lorong Tengah C1 (x = 16), C2 (x = 29), C3 (x = 43)
        AddNode("C1_1", 16, 12.5, NodeType.RackAccess, "Akses C01/C02");
        AddNode("C1_2", 16, 20.5, NodeType.RackAccess, "Akses C03/C04");

        AddNode("C2_1", 29, 12.5, NodeType.RackAccess, "Akses C05");
        AddNode("C2_2", 29, 20.5, NodeType.RackAccess, "Akses C06");

        AddNode("C3_1", 43, 12.5, NodeType.RackAccess, "Akses C07");
        AddNode("C3_2", 43, 20.5, NodeType.RackAccess, "Akses C08");

        // Koridor Selatan (y = 28) melayani rak sisi bawah S01..S05
        AddNode("SB1", 13, 28, NodeType.RackAccess, "Akses S01");
        AddNode("C1_B", 16, 28, NodeType.Intersection, "Simpang C1 Selatan");
        AddNode("SB2", 22, 28, NodeType.RackAccess, "Akses S02");
        AddNode("C2_B", 29, 28, NodeType.Intersection, "Simpang C2 Selatan", "QR-WH02-C2-S");
        AddNode("SB3", 31, 28, NodeType.RackAccess, "Akses S03");
        AddNode("SB4", 40, 28, NodeType.RackAccess, "Akses S04");
        AddNode("C3_B", 43, 28, NodeType.Intersection, "Simpang C3 Selatan");
        AddNode("SB5", 49, 28, NodeType.RackAccess, "Akses S05", "QR-WH02-S05");

        // 4. NavEdges
        void AddEdge(string from, string to, bool oneWay, double maxWidth, string aisle, double congestion = 1.0)
        {
            var n1 = nodes[from];
            var n2 = nodes[to];
            var dist = n1.Coordinate.DistanceTo(n2.Coordinate);
            db.NavEdges.Add(new NavEdge(Guid.NewGuid(), wh.Id, n1.Id, n2.Id, dist, oneWay, maxWidth, congestion, aisle));
        }

        // Koridor Staging
        AddEdge("STG_T", "STG_M", false, 4.0, "Koridor Staging");
        AddEdge("STG_M", "STG_B", false, 4.0, "Koridor Staging");

        // Koridor Utara (dua arah, lebar 4m)
        AddEdge("STG_T", "NT1", false, 4.0, "Koridor Utara");
        AddEdge("NT1", "C1_T", false, 4.0, "Koridor Utara");
        AddEdge("C1_T", "NT2", false, 4.0, "Koridor Utara");
        AddEdge("NT2", "C2_T", false, 4.0, "Koridor Utara");
        AddEdge("C2_T", "NT3", false, 4.0, "Koridor Utara");
        AddEdge("NT3", "NT4", false, 4.0, "Koridor Utara");
        AddEdge("NT4", "C3_T", false, 4.0, "Koridor Utara");
        AddEdge("C3_T", "NT5", false, 4.0, "Koridor Utara");

        // Koridor Selatan (dua arah, lebar 4m)
        AddEdge("STG_B", "SB1", false, 4.0, "Koridor Selatan");
        AddEdge("SB1", "C1_B", false, 4.0, "Koridor Selatan");
        AddEdge("C1_B", "SB2", false, 4.0, "Koridor Selatan");
        AddEdge("SB2", "C2_B", false, 4.0, "Koridor Selatan");
        AddEdge("C2_B", "SB3", false, 4.0, "Koridor Selatan");
        AddEdge("SB3", "SB4", false, 4.0, "Koridor Selatan");
        AddEdge("SB4", "C3_B", false, 4.0, "Koridor Selatan");
        AddEdge("C3_B", "SB5", false, 4.0, "Koridor Selatan");

        // Lorong C1: One-Way ke Selatan (Utara -> Selatan)
        AddEdge("C1_T", "C1_1", true, 3.0, "Lorong C1");
        AddEdge("C1_1", "C1_2", true, 3.0, "Lorong C1");
        AddEdge("C1_2", "C1_B", true, 3.0, "Lorong C1");

        // Lorong C2: One-Way ke Utara (Selatan -> Utara)
        AddEdge("C2_B", "C2_2", true, 3.0, "Lorong C2");
        AddEdge("C2_2", "C2_1", true, 3.0, "Lorong C2");
        AddEdge("C2_1", "C2_T", true, 3.0, "Lorong C2");

        // Lorong C3: Dua arah lebar
        AddEdge("C3_T", "C3_1", false, 3.8, "Lorong C3");
        AddEdge("C3_1", "C3_2", false, 3.8, "Lorong C3");
        AddEdge("C3_2", "C3_B", false, 3.8, "Lorong C3");

        // 5. 18 Rak (4 Bay x 3 Level = 216 StorageBins): 5 sisi atas + 8 sisi tengah + 5 sisi bawah
        var rackDefs = new (string Code, Zone Zone, string AccessKey, double X, double Y, double W, double H)[]
        {
            // Sisi Atas (Horizontal 6m x 2.5m)
            ("N01", zoneNorth, "NT1", 10, 1.5, 6.0, 2.5),
            ("N02", zoneNorth, "NT2", 19, 1.5, 6.0, 2.5),
            ("N03", zoneNorth, "NT3", 28, 1.5, 6.0, 2.5),
            ("N04", zoneNorth, "NT4", 37, 1.5, 6.0, 2.5),
            ("N05", zoneNorth, "NT5", 46, 1.5, 6.0, 2.5),

            // Sisi Tengah (Vertikal 2.5m x 5.5m)
            ("C01", zoneCenter, "C1_1", 11, 9.5, 2.5, 5.5),
            ("C02", zoneCenter, "C1_1", 19, 9.5, 2.5, 5.5),
            ("C03", zoneCenter, "C1_2", 11, 17.5, 2.5, 5.5),
            ("C04", zoneCenter, "C1_2", 19, 17.5, 2.5, 5.5),
            ("C05", zoneCenter, "C2_1", 32, 9.5, 2.5, 5.5),
            ("C06", zoneCenter, "C2_2", 32, 17.5, 2.5, 5.5),
            ("C07", zoneCenter, "C3_1", 46, 9.5, 2.5, 5.5),
            ("C08", zoneCenter, "C3_2", 46, 17.5, 2.5, 5.5),

            // Sisi Bawah (Horizontal 6m x 2.5m)
            ("S01", zoneSouth, "SB1", 10, 30.0, 6.0, 2.5),
            ("S02", zoneSouth, "SB2", 19, 30.0, 6.0, 2.5),
            ("S03", zoneSouth, "SB3", 28, 30.0, 6.0, 2.5),
            ("S04", zoneSouth, "SB4", 37, 30.0, 6.0, 2.5),
            ("S05", zoneSouth, "SB5", 46, 30.0, 6.0, 2.5)
        };

        var allBins = new List<StorageBin>();
        foreach (var rd in rackDefs)
        {
            var rack = new Rack(Guid.NewGuid(), wh.Id, rd.Zone.Id, nodes[rd.AccessKey].Id, rd.Code, rd.X, rd.Y, rd.W, rd.H, 0, bayCount: 4, levelCount: 3);
            db.Racks.Add(rack);

            for (var bay = 1; bay <= 4; bay++)
            {
                for (var level = 1; level <= 3; level++)
                {
                    // Multi-slot horizontal (2 bay di L1): S01-B01-L1 -> B01..B02, L1
                    if (rd.Code == "S01" && bay == 2 && level == 1)
                        continue;
                    // Multi-slot horizontal (2 bay di L3): S02-B03-L3 -> B03..B04, L3
                    if (rd.Code == "S02" && bay == 4 && level == 3)
                        continue;
                    // Multi-slot 2D (2 bay x 2 level): S04-B01-L1 -> B01..B02, L1..L2
                    if (rd.Code == "S04" && ((bay == 2 && level == 1) || (bay is 1 or 2 && level == 2)))
                        continue;
                    // Multi-slot lebar (3 bay di L3): N03-B01-L3 -> B01..B03, L3
                    if (rd.Code == "N03" && bay is 2 or 3 && level == 3)
                        continue;
                    // Multi-slot vertikal antar lantai (L2..L3): C06-B04-L2 -> B04, L2..L3
                    if (rd.Code == "C06" && bay == 4 && level == 3)
                        continue;
                    // Multi-slot vertikal antar lantai (L1..L2): C08-B02-L1 -> B02, L1..L2
                    if (rd.Code == "C08" && bay == 2 && level == 2)
                        continue;

                    var baySpan = (rd.Code == "N03" && bay == 1 && level == 3) ? 3
                        : (rd.Code is "S01" or "S04" && bay == 1 && level == 1) ||
                          (rd.Code == "S02" && bay == 3 && level == 3) ? 2 : 1;

                    var levelSpan = (rd.Code == "S04" && bay == 1 && level == 1) ||
                                    (rd.Code == "C06" && bay == 4 && level == 2) ||
                                    (rd.Code == "C08" && bay == 2 && level == 1) ? 2 : 1;

                    var bin = new StorageBin(Guid.NewGuid(), rack.Id, LocationCode.Create(rd.Code, bay, level), isActive: true, baySpan: baySpan, levelSpan: levelSpan);
                    allBins.Add(bin);
                    db.StorageBins.Add(bin);
                }
            }
        }

        // 6. 24 SKU Tambahan + 48 Penempatan Box di Sisi Atas, Tengah, dan Bawah
        var newSkus = new (string Code, string Name, string Category, string Unit, double Weight)[]
        {
            ("SKU-3001", "Pompa Sentrifugal 2HP",        "Machinery",  "UNIT", 24.0),
            ("SKU-3002", "Valve Gate Stainless 2 Inch",  "Plumbing",   "PCS",  4.2),
            ("SKU-3003", "Pipa Galvanis 1.5 Inch 6m",    "Plumbing",   "BTG",  14.5),
            ("SKU-3004", "Sensor Proximity Induktif",    "Automation", "PCS",  0.3),
            ("SKU-3005", "PLC Siemens S7-1200 Module",   "Automation", "UNIT", 1.1),
            ("SKU-3006", "Inverter VFD 3-Phase 7.5kW",   "Electrical", "UNIT", 8.6),
            ("SKU-3007", "Contactor Schneider 32A",      "Electrical", "PCS",  0.6),
            ("SKU-3008", "Lampu High-Bay LED 150W",      "Lighting",   "PCS",  3.4),
            ("SKU-3009", "Baterai Forklift 48V Cell",    "Power",      "UNIT", 42.0),
            ("SKU-3010", "Rantai Conveyor Pitch 16B",    "Sparepart",  "ROLL", 19.0),
            ("SKU-3011", "Grease Lithium EP2 16kg",      "Lubricant",  "PAIL", 16.5),
            ("SKU-3012", "Selang Hidrolik Tekanan Tinggi","Hydraulic", "ROLL", 11.2),
            ("SKU-3013", "Seal Kit Silinder Hidrolik",   "Hydraulic",  "SET",  0.8),
            ("SKU-3014", "Sepatu Safety Steel Toe 42",   "PPE",        "PAIR", 1.4),
            ("SKU-3015", "Kacamata Safety Anti-Fog",     "PPE",        "BOX",  0.9),
            ("SKU-3016", "Masker Respirator 3M Dual",    "PPE",        "BOX",  1.6),
            ("SKU-3017", "Strapping Band PP 15mm Roll",  "Packaging",  "ROLL", 8.5),
            ("SKU-3018", "Bubble Wrap 125cm x 50m",      "Packaging",  "ROLL", 4.0),
            ("SKU-3019", "Label Thermal Barcode 100x50", "Packaging",  "ROLL", 0.7),
            ("SKU-3020", "Hand Pallet Jack 2.5 Ton",     "Equipment",  "UNIT", 68.0),
            ("SKU-3021", "Kawat Las RB-26 3.2mm 20kg",   "Welding",    "BOX",  20.0),
            ("SKU-3022", "Gerinda Tangan 4 Inch Bosch",  "Tools",      "UNIT", 2.3),
            ("SKU-3023", "Kunci Torsi Digital 200Nm",    "Tools",      "SET",  3.1),
            ("SKU-3024", "Drum Plastik Kimia 200L",      "Bulk",       "PCS",  10.5),
            ("SKU-3025", "Kompresor Screw 15HP Oversized","Machinery", "PALLET", 185.0),
            ("SKU-3026", "Panel Switchgear 20kV Tall",   "Electrical", "PALLET", 240.0),
            ("SKU-3027", "Rail Crane I-Beam 6m Long",    "Structural", "BUNDLE", 310.0),
            ("SKU-3028", "Rak Server Cabinet 42U Tall",  "IT-Infra",   "UNIT",   125.0),
            ("SKU-3029", "Tangki Kompresor Vertikal 500L","Machinery", "UNIT",   165.0),
            ("SKU-3030", "Conveyor Roller Frame 4m",     "Equipment",  "SET",    115.0)
        };

        var skuByCode = await db.SkuItems
            .ToDictionaryAsync(s => s.SkuCode, StringComparer.OrdinalIgnoreCase, ct);

        foreach (var s in newSkus)
        {
            if (!skuByCode.ContainsKey(s.Code))
            {
                var sku = new SkuItem(Guid.NewGuid(), s.Code, s.Name, s.Category, s.Unit, s.Weight);
                db.SkuItems.Add(sku);
                skuByCode[s.Code] = sku;
            }
        }

        var placements = new (string Location, string SkuCode, int Qty)[]
        {
            // Sisi Atas (Zona Utara: N01..N05) — N01-B01-L1 sengaja diisi 4 jenis SKU/unit berbeda
            ("N01-B01-L1", "SKU-3001", 14), ("N01-B01-L1", "SKU-3002", 45), ("N01-B01-L1", "SKU-3011", 8), ("N01-B01-L1", "SKU-3013", 30),
            ("N01-B02-L1", "SKU-3002", 85), ("N01-B04-L2", "SKU-3003", 40),
            ("N02-B01-L1", "SKU-3004", 160), ("N02-B03-L2", "SKU-3005", 22), ("N02-B04-L3", "SKU-3006", 15),
            ("N03-B01-L1", "SKU-3007", 95), ("N03-B02-L2", "SKU-3008", 48), ("N03-B03-L1", "SKU-3009", 8), ("N03-B01-L3", "SKU-3027", 5),
            ("N04-B01-L1", "SKU-3010", 30), ("N04-B02-L2", "SKU-3011", 26), ("N04-B04-L3", "SKU-3012", 19),
            ("N05-B01-L1", "SKU-3013", 110), ("N05-B03-L2", "SKU-3021", 34), ("N05-B04-L1", "SKU-3022", 28),

            // Sisi Tengah (Zona Tengah: C01..C08)
            ("C01-B01-L1", "SKU-1001", 140), ("C01-B02-L1", "SKU-1002", 115), ("C01-B03-L2", "SKU-1003", 260),
            ("C02-B01-L1", "SKU-1004", 90),  ("C02-B02-L2", "SKU-1005", 45),  ("C02-B04-L3", "SKU-1006", 70),
            ("C03-B01-L1", "SKU-1007", 180), ("C03-B02-L1", "SKU-3014", 64),  ("C03-B03-L2", "SKU-3015", 130),
            ("C04-B01-L1", "SKU-3016", 75),  ("C04-B02-L2", "SKU-1008", 105), ("C04-B04-L1", "SKU-1009", 120),
            ("C05-B01-L1", "SKU-1010", 95),  ("C05-B03-L2", "SKU-1011", 155), ("C05-B04-L3", "SKU-1012", 80),
            ("C06-B01-L1", "SKU-3017", 60),  ("C06-B02-L2", "SKU-3018", 42),  ("C06-B03-L1", "SKU-3019", 210), ("C06-B04-L2", "SKU-3028", 4),
            ("C07-B01-L1", "SKU-3023", 18),  ("C07-B02-L2", "SKU-3004", 90),  ("C07-B04-L1", "SKU-3007", 65),
            ("C08-B01-L1", "SKU-3008", 52),  ("C08-B02-L1", "SKU-3029", 6),   ("C08-B03-L2", "SKU-3013", 84),

            // Sisi Bawah (Zona Selatan: S01..S05) — S01-B01-L1 (2 bay), S02-B03-L3 (2 bay L3), S04-B01-L1 (2 bay x 2 level)
            ("S01-B01-L1", "SKU-3025", 4),  ("S01-B03-L1", "SKU-3020", 6),
            ("S02-B01-L1", "SKU-2002", 16), ("S02-B02-L2", "SKU-3001", 12), ("S02-B03-L3", "SKU-3030", 9),
            ("S03-B01-L1", "SKU-2003", 24), ("S03-B04-L2", "SKU-3010", 20),
            ("S04-B01-L1", "SKU-3026", 3),  ("S04-B03-L3", "SKU-3006", 11),
            ("S05-B01-L1", "SKU-3024", 50), ("S05-B02-L2", "SKU-3011", 28)
        };

        var binLookup = allBins.ToDictionary(b => b.LocationCode, StringComparer.OrdinalIgnoreCase);
        foreach (var p in placements)
        {
            if (binLookup.TryGetValue(p.Location, out var bin) && skuByCode.TryGetValue(p.SkuCode, out var sku))
            {
                db.BinInventories.Add(new BinInventory(Guid.NewGuid(), bin.Id, sku.Id, p.Qty));
            }
        }

        await db.SaveChangesAsync(ct);
    }

    private static async Task EnsureMultiSkuSampleBinAsync(WarehouseNavDbContext db, CancellationToken ct)
    {
        // Pastikan N01-B01-L1 di WH-SBY-02 memiliki 4 jenis bin_inventories dengan unit berbeda (UNIT, PCS, PAIL, SET)
        var targetBin = await db.StorageBins
            .Include(b => b.Inventories)
            .FirstOrDefaultAsync(b => b.LocationCode == "N01-B01-L1" &&
                                      b.Rack != null &&
                                      b.Rack.WarehouseId == SecondWarehouseId, ct);

        if (targetBin is null || targetBin.Inventories.Count >= 4)
            return;

        var extraItems = new (string SkuCode, int Qty)[]
        {
            ("SKU-3001", 14), // UNIT
            ("SKU-3002", 45), // PCS
            ("SKU-3011", 8),  // PAIL
            ("SKU-3013", 30)  // SET
        };

        var skuByCode = await db.SkuItems
            .Where(s => extraItems.Select(x => x.SkuCode).Contains(s.SkuCode))
            .ToDictionaryAsync(s => s.SkuCode, StringComparer.OrdinalIgnoreCase, ct);

        var existingSkuIds = targetBin.Inventories.Select(i => i.SkuItemId).ToHashSet();
        var added = false;

        foreach (var (code, qty) in extraItems)
        {
            if (skuByCode.TryGetValue(code, out var sku) && existingSkuIds.Add(sku.Id))
            {
                db.BinInventories.Add(new BinInventory(Guid.NewGuid(), targetBin.Id, sku.Id, qty));
                added = true;
            }
        }

        if (added)
            await db.SaveChangesAsync(ct);
    }

    private static async Task EnsureMultiSlotSampleBinsAsync(WarehouseNavDbContext db, CancellationToken ct)
    {
        // Pastikan contoh Multi-Slot variatif (ke kanan L1/L3, vertikal L1..L2 & L2..L3, dan 2D) aktif di WH-JKT-01 & WH-SBY-02
        await UpgradeBinToMultiSlotIfEligibleAsync(db, DefaultWarehouseId, "B01-B01-L1", baySpan: 2, levelSpan: 1, "SKU-2001", "Pallet Plastik 120x100 Heavy", "Bulk", "PCS", 16.0, 35, ct);
        await UpgradeBinToMultiSlotIfEligibleAsync(db, DefaultWarehouseId, "B02-B01-L3", baySpan: 2, levelSpan: 1, "SKU-2005", "Pipa Baja Seamless 3\" Bundle", "Plumbing", "PALLET", 140.0, 6, ct);
        await UpgradeBinToMultiSlotIfEligibleAsync(db, DefaultWarehouseId, "B03-B02-L2", baySpan: 1, levelSpan: 2, "SKU-2006", "Tabung Silinder Nitrogen Tall", "Industrial", "UNIT", 88.0, 10, ct);

        await UpgradeBinToMultiSlotIfEligibleAsync(db, SecondWarehouseId, "S01-B01-L1", baySpan: 2, levelSpan: 1, "SKU-3025", "Kompresor Screw 15HP Oversized", "Machinery", "PALLET", 185.0, 4, ct);
        await UpgradeBinToMultiSlotIfEligibleAsync(db, SecondWarehouseId, "S02-B03-L3", baySpan: 2, levelSpan: 1, "SKU-3030", "Conveyor Roller Frame 4m", "Equipment", "SET", 115.0, 9, ct);
        await UpgradeBinToMultiSlotIfEligibleAsync(db, SecondWarehouseId, "S04-B01-L1", baySpan: 2, levelSpan: 2, "SKU-3026", "Panel Switchgear 20kV Tall", "Electrical", "PALLET", 240.0, 3, ct);
        await UpgradeBinToMultiSlotIfEligibleAsync(db, SecondWarehouseId, "N03-B01-L3", baySpan: 3, levelSpan: 1, "SKU-3027", "Rail Crane I-Beam 6m Long", "Structural", "BUNDLE", 310.0, 5, ct);
        await UpgradeBinToMultiSlotIfEligibleAsync(db, SecondWarehouseId, "C06-B04-L2", baySpan: 1, levelSpan: 2, "SKU-3028", "Rak Server Cabinet 42U Tall", "IT-Infra", "UNIT", 125.0, 4, ct);
        await UpgradeBinToMultiSlotIfEligibleAsync(db, SecondWarehouseId, "C08-B02-L1", baySpan: 1, levelSpan: 2, "SKU-3029", "Tangki Kompresor Vertikal 500L", "Machinery", "UNIT", 165.0, 6, ct);
    }

    private static async Task UpgradeBinToMultiSlotIfEligibleAsync(
        WarehouseNavDbContext db,
        Guid warehouseId,
        string anchorLocationCode,
        int baySpan,
        int levelSpan,
        string skuCode,
        string skuName,
        string category,
        string unit,
        double weight,
        int qty,
        CancellationToken ct)
    {
        var anchor = await db.StorageBins
            .Include(b => b.Inventories)
            .FirstOrDefaultAsync(b => b.LocationCode == anchorLocationCode &&
                                      b.Rack != null &&
                                      b.Rack.WarehouseId == warehouseId, ct);

        if (anchor is null || (anchor.BaySpan == baySpan && anchor.LevelSpan == levelSpan))
            return;

        var endBay = anchor.BayNumber + baySpan - 1;
        var endLevel = anchor.LevelNumber + levelSpan - 1;

        var overlapped = await db.StorageBins
            .Include(b => b.Inventories)
            .Where(b => b.RackId == anchor.RackId &&
                        b.Id != anchor.Id &&
                        b.BayNumber >= anchor.BayNumber && b.BayNumber <= endBay &&
                        b.LevelNumber >= anchor.LevelNumber && b.LevelNumber <= endLevel)
            .ToListAsync(ct);

        // Hanya upgrade jika slot yang akan digabung kosong agar tidak menghapus inventori lain
        if (overlapped.Any(b => b.Inventories.Count > 0))
            return;

        if (overlapped.Count > 0)
        {
            db.StorageBins.RemoveRange(overlapped);
            await db.SaveChangesAsync(ct);
        }

        // Ganti anchor bin dengan versi multi-slot sambil mempertahankan Id & mengisi SKU oversized
        var anchorId = anchor.Id;
        var rackId = anchor.RackId;
        var loc = LocationCode.Parse(anchor.LocationCode);
        db.StorageBins.Remove(anchor);
        await db.SaveChangesAsync(ct);

        var multiBin = new StorageBin(anchorId, rackId, loc, isActive: true, baySpan: baySpan, levelSpan: levelSpan, maxCapacity: 120, lowCapacityThresholdPercent: 20);
        db.StorageBins.Add(multiBin);

        var sku = await db.SkuItems.FirstOrDefaultAsync(s => s.SkuCode == skuCode, ct);
        if (sku is null)
        {
            sku = new SkuItem(Guid.NewGuid(), skuCode, skuName, category, unit, weight);
            db.SkuItems.Add(sku);
        }

        db.BinInventories.Add(new BinInventory(Guid.NewGuid(), multiBin.Id, sku.Id, qty));
        await db.SaveChangesAsync(ct);
    }

    private static async Task EnsureMissingBinsAndInventoriesAsync(WarehouseNavDbContext db, CancellationToken ct)
    {
        var racks = await db.Racks
            .Where(r => r.WarehouseId == DefaultWarehouseId)
            .ToListAsync(ct);

        if (racks.Count == 0)
            return;

        var rackIds = racks.Select(r => r.Id).ToHashSet();
        var existingBins = await db.StorageBins
            .Where(b => rackIds.Contains(b.RackId))
            .ToListAsync(ct);

        var existingCodes = existingBins
            .Select(b => b.LocationCode)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var coveredCellsByRack = existingBins
            .GroupBy(b => b.RackId)
            .ToDictionary(
                g => g.Key,
                g => g.SelectMany(b =>
                    Enumerable.Range(b.BayNumber, Math.Max(1, b.BaySpan))
                        .SelectMany(bay => Enumerable.Range(b.LevelNumber, Math.Max(1, b.LevelSpan))
                            .Select(level => (bay, level))))
                    .ToHashSet());

        var changed = false;

        foreach (var rack in racks)
        {
            var bayCount = Math.Max(1, rack.BayCount);
            var levelCount = Math.Max(1, rack.LevelCount);
            coveredCellsByRack.TryGetValue(rack.Id, out var covered);
            covered ??= [];

            for (var bay = 1; bay <= bayCount; bay++)
            {
                for (var level = 1; level <= levelCount; level++)
                {
                    if (covered.Contains((bay, level)))
                        continue;

                    var locCode = LocationCode.Create(rack.Code, bay, level);
                    if (!existingCodes.Add(locCode.Value))
                        continue;

                    var bin = new StorageBin(Guid.NewGuid(), rack.Id, locCode);
                    db.StorageBins.Add(bin);
                    existingBins.Add(bin);
                    changed = true;
                }
            }
        }

        if (changed)
            await db.SaveChangesAsync(ct);

        if (await db.BinInventories.AnyAsync(ct))
            return;

        var skuByCode = await db.SkuItems
            .ToDictionaryAsync(s => s.SkuCode, StringComparer.OrdinalIgnoreCase, ct);
        var binLookup = existingBins
            .GroupBy(b => b.LocationCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var invAdded = false;
        foreach (var s in DefaultSkuDefs)
        {
            if (!skuByCode.TryGetValue(s.Code, out var sku))
            {
                sku = new SkuItem(Guid.NewGuid(), s.Code, s.Name, s.Category, s.Unit, s.Weight);
                db.SkuItems.Add(sku);
                skuByCode[s.Code] = sku;
            }

            if (binLookup.TryGetValue(s.Location, out var bin))
            {
                db.BinInventories.Add(new BinInventory(Guid.NewGuid(), bin.Id, sku.Id, s.Qty));
                invAdded = true;
            }
        }

        if (invAdded)
            await db.SaveChangesAsync(ct);
    }

    private static async Task EnsureSampleBinCapacitiesAsync(WarehouseNavDbContext db, CancellationToken ct)
    {
        // Atur variasi kapasitas bin (single-slot, multi-slot, LowCapacity, Full) secara idempoten
        var targets = new Dictionary<string, (int MaxCap, int Threshold)>(StringComparer.OrdinalIgnoreCase)
        {
            // WH-JKT-01
            ["A01-B01-L1"] = (200, 20), // 120/200 -> Available
            ["A01-B03-L2"] = (250, 20), // 210/250 -> LowCapacity (tersisa 40/250 = 16%)
            ["A02-B02-L1"] = (45, 20),  // 40/45   -> LowCapacity (tersisa 5/45 = 11%)
            ["A03-B01-L1"] = (200, 20), // 150/200 -> Available
            ["A04-B02-L2"] = (150, 20), // 130/150 -> LowCapacity (tersisa 20/150 = 13%)
            ["A04-B03-L3"] = (60, 20),  // 60/60   -> Full
            ["B01-B01-L1"] = (120, 20), // multi-slot 2 bay -> Available
            ["B02-B01-L3"] = (120, 20), // multi-slot 2 bay -> Available
            ["B03-B02-L2"] = (120, 20), // multi-slot 2 level -> Available

            // WH-SBY-02
            ["N01-B01-L1"] = (110, 20), // 97/110 (4 SKU) -> LowCapacity (tersisa 13/110 = 11.8%)
            ["N02-B01-L1"] = (200, 20), // 160/200 -> LowCapacity (tersisa 40/200 = 20%)
            ["C01-B03-L2"] = (300, 20), // 260/300 -> LowCapacity (tersisa 40/300 = 13.3%)
            ["C03-B01-L1"] = (200, 20), // 180/200 -> LowCapacity
            ["C06-B03-L1"] = (250, 20), // 210/250 -> LowCapacity
            ["S05-B01-L1"] = (50, 20),  // 50/50   -> Full
            ["S01-B01-L1"] = (120, 20), // multi-slot
            ["S02-B03-L3"] = (120, 20), // multi-slot
            ["S04-B01-L1"] = (160, 20), // multi-slot 2x2
            ["N03-B01-L3"] = (180, 20), // multi-slot 3 bay
            ["C06-B04-L2"] = (120, 20), // multi-slot 2 level
            ["C08-B02-L1"] = (120, 20)  // multi-slot 2 level
        };

        var codes = targets.Keys.ToList();
        var bins = await db.StorageBins
            .Include(b => b.Inventories)
            .Where(b => codes.Contains(b.LocationCode))
            .ToListAsync(ct);

        var updated = false;
        foreach (var bin in bins)
        {
            if (!targets.TryGetValue(bin.LocationCode, out var cfg))
                continue;

            var desiredMax = Math.Max(cfg.MaxCap, bin.UsedCapacity);
            if (bin.MaxCapacity != desiredMax || bin.LowCapacityThresholdPercent != cfg.Threshold)
            {
                bin.UpdateCapacity(desiredMax, cfg.Threshold);
                updated = true;
            }
        }

        if (updated)
            await db.SaveChangesAsync(ct);
    }

    private static async Task EnsureMultiSlotSchemaOnPostgresAsync(WarehouseNavDbContext db, CancellationToken ct)
    {
        if (!db.Database.IsNpgsql())
            return;

        const string sql = """
            CREATE EXTENSION IF NOT EXISTS btree_gist;

            DO $$
            DECLARE
                target_table text;
            BEGIN
                IF to_regclass('"WareHouse".storage_bins') IS NOT NULL THEN
                    target_table := '"WareHouse".storage_bins';
                ELSIF to_regclass('public.storage_bins') IS NOT NULL THEN
                    target_table := 'public.storage_bins';
                END IF;

                IF target_table IS NOT NULL THEN
                    EXECUTE format('ALTER TABLE %s ADD COLUMN IF NOT EXISTS bay_span integer NOT NULL DEFAULT 1', target_table);
                    EXECUTE format('ALTER TABLE %s ADD COLUMN IF NOT EXISTS level_span integer NOT NULL DEFAULT 1', target_table);
                    EXECUTE format('ALTER TABLE %s ADD COLUMN IF NOT EXISTS max_capacity integer NOT NULL DEFAULT 100', target_table);
                    EXECUTE format('ALTER TABLE %s ADD COLUMN IF NOT EXISTS low_capacity_threshold_percent integer NOT NULL DEFAULT 20', target_table);

                    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_storage_bins_bay_span_positive') THEN
                        EXECUTE format('ALTER TABLE %s ADD CONSTRAINT ck_storage_bins_bay_span_positive CHECK (bay_span > 0)', target_table);
                    END IF;
                    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_storage_bins_level_span_positive') THEN
                        EXECUTE format('ALTER TABLE %s ADD CONSTRAINT ck_storage_bins_level_span_positive CHECK (level_span > 0)', target_table);
                    END IF;
                    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_storage_bins_max_capacity_positive') THEN
                        EXECUTE format('ALTER TABLE %s ADD CONSTRAINT ck_storage_bins_max_capacity_positive CHECK (max_capacity > 0)', target_table);
                    END IF;
                    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_storage_bins_low_capacity_threshold_range') THEN
                        EXECUTE format('ALTER TABLE %s ADD CONSTRAINT ck_storage_bins_low_capacity_threshold_range CHECK (low_capacity_threshold_percent >= 1 AND low_capacity_threshold_percent <= 99)', target_table);
                    END IF;
                    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ex_storage_bins_no_overlap') THEN
                        EXECUTE format($f$
                            ALTER TABLE %s
                                ADD CONSTRAINT ex_storage_bins_no_overlap
                                EXCLUDE USING GIST (
                                    rack_id WITH =,
                                    int4range(bay_number, bay_number + bay_span) WITH &&,
                                    int4range(level_number, level_number + level_span) WITH &&
                                )
                                WHERE (is_active = TRUE)
                        $f$, target_table);
                    END IF;
                END IF;
            END $$;
            """;

        await db.Database.ExecuteSqlRawAsync(sql, ct);
    }
}