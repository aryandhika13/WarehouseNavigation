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
        ("SKU-2004", "Panel MCB Distribution 12G",  "Electrical",  "UNIT",14.5, "B04-B03-L3", 25)
    ];

    public static async Task SeedAsync(WarehouseNavDbContext db, IPasswordHasher passwordHasher, CancellationToken ct = default)
    {
        if (await db.Warehouses.AnyAsync(ct))
        {
            await EnsureMissingBinsAndInventoriesAsync(db, ct);
            await SeedSecondWarehouseIfMissingAsync(db, ct);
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
                    var bin = new StorageBin(Guid.NewGuid(), rack.Id, LocationCode.Create(rd.Code, bay, level));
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
    }

    private static async Task SeedSecondWarehouseIfMissingAsync(WarehouseNavDbContext db, CancellationToken ct)
    {
        if (await db.Warehouses.AnyAsync(w => w.Id == SecondWarehouseId, ct))
            return;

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
                    var bin = new StorageBin(Guid.NewGuid(), rack.Id, LocationCode.Create(rd.Code, bay, level));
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
            ("SKU-3024", "Drum Plastik Kimia 200L",      "Bulk",       "PCS",  10.5)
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
            // Sisi Atas (Zona Utara: N01..N05)
            ("N01-B01-L1", "SKU-3001", 14), ("N01-B02-L1", "SKU-3002", 85), ("N01-B04-L2", "SKU-3003", 40),
            ("N02-B01-L1", "SKU-3004", 160), ("N02-B03-L2", "SKU-3005", 22), ("N02-B04-L3", "SKU-3006", 15),
            ("N03-B01-L1", "SKU-3007", 95), ("N03-B02-L2", "SKU-3008", 48), ("N03-B03-L1", "SKU-3009", 8),
            ("N04-B01-L1", "SKU-3010", 30), ("N04-B02-L2", "SKU-3011", 26), ("N04-B04-L3", "SKU-3012", 19),
            ("N05-B01-L1", "SKU-3013", 110), ("N05-B03-L2", "SKU-3021", 34), ("N05-B04-L1", "SKU-3022", 28),

            // Sisi Tengah (Zona Tengah: C01..C08)
            ("C01-B01-L1", "SKU-1001", 140), ("C01-B02-L1", "SKU-1002", 115), ("C01-B03-L2", "SKU-1003", 260),
            ("C02-B01-L1", "SKU-1004", 90),  ("C02-B02-L2", "SKU-1005", 45),  ("C02-B04-L3", "SKU-1006", 70),
            ("C03-B01-L1", "SKU-1007", 180), ("C03-B02-L1", "SKU-3014", 64),  ("C03-B03-L2", "SKU-3015", 130),
            ("C04-B01-L1", "SKU-3016", 75),  ("C04-B02-L2", "SKU-1008", 105), ("C04-B04-L1", "SKU-1009", 120),
            ("C05-B01-L1", "SKU-1010", 95),  ("C05-B03-L2", "SKU-1011", 155), ("C05-B04-L3", "SKU-1012", 80),
            ("C06-B01-L1", "SKU-3017", 60),  ("C06-B02-L2", "SKU-3018", 42),  ("C06-B03-L1", "SKU-3019", 210),
            ("C07-B01-L1", "SKU-3023", 18),  ("C07-B02-L2", "SKU-3004", 90),  ("C07-B04-L1", "SKU-3007", 65),
            ("C08-B01-L1", "SKU-3008", 52),  ("C08-B03-L2", "SKU-3013", 84),

            // Sisi Bawah (Zona Selatan: S01..S05)
            ("S01-B01-L1", "SKU-2001", 40), ("S01-B03-L1", "SKU-3020", 6),
            ("S02-B01-L1", "SKU-2002", 16), ("S02-B02-L2", "SKU-3001", 12),
            ("S03-B01-L1", "SKU-2003", 24), ("S03-B04-L2", "SKU-3010", 20),
            ("S04-B01-L1", "SKU-2004", 32), ("S04-B03-L3", "SKU-3006", 11),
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

        var changed = false;

        foreach (var rack in racks)
        {
            var bayCount = Math.Max(1, rack.BayCount);
            var levelCount = Math.Max(1, rack.LevelCount);

            for (var bay = 1; bay <= bayCount; bay++)
            {
                for (var level = 1; level <= levelCount; level++)
                {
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
}