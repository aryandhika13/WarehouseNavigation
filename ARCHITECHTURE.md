# ARCHITECTURE.md — WarehouseNav

Dokumen ini menjelaskan arsitektur teknis, desain basis data (**PostgreSQL 18 + PostGIS 3.7**), struktur cache (**Redis 8**), dan alur data utama untuk **WarehouseNav — Warehouse Indoor Navigation & Tracking**.

---

## 1. Gambaran Arsitektur (Clean Architecture + DDD)

Dependensi antar-proyek mengalir satu arah menuju pusat (`Domain`), sementara `WarehouseNav.Shared` menjadi kontrak bersama antara Backend (`API`/`Application`) dan Frontend (`Blazor WASM`).

```text
WarehouseNav.Web (Blazor WASM + SkiaSharp) ──► WarehouseNav.Shared
                                                     ▲
WarehouseNav.API (Controllers, SignalR, JWT) ────────┤
       │                                             │
       ▼                                             │
WarehouseNav.Infrastructure (EF Core, Redis, Cache)  │
       │                                             │
       ▼                                             │
WarehouseNav.Application (A*, 2-opt, Map Matching) ──┘
       │
       ▼
WarehouseNav.Domain (Entities, Value Objects, Rules)
```

### Prinsip Desain Utama

1. **In-Memory Graph untuk Pathfinding Sub-20ms:** PostgreSQL bertindak sebagai *source of truth* (persisten), sedangkan kalkulasi A\* membaca *adjacency list* di memori (`InMemoryWarehouseGraphCache`) yang disinkronisasi lewat Redis Pub/Sub saat layout berubah atau ada halangan baru.
2. **Decoupled Positioning:** Backend menerima posisi mentah `(x, y)` atau `qr_code` melalui `WarehouseHub`, lalu melakukan *map matching* ke segmen `nav_edges` terdekat sebelum menyiarkan posisi final ke klien.
3. **Optimistic Concurrency & ETag:** Setiap perubahan layout menaikkan `layout_version` pada tabel `warehouses`, yang dipakai sebagai dasar `ETag` pada endpoint `GET /api/warehouses/{id}/map`.

---

## 2. Entity Relationship Diagram (ERD)

```mermaid
erDiagram
    warehouses ||--o{ zones : "memiliki"
    warehouses ||--o{ nav_nodes : "memiliki"
    warehouses ||--o{ nav_edges : "memiliki"
    warehouses ||--o{ obstacles : "memiliki"
    warehouses ||--o{ app_users : "ditugaskan_di"

    zones ||--o{ racks : "berisi"
    nav_nodes ||--o{ racks : "access_node_id"
    racks ||--o{ storage_bins : "memiliki_slot"

    sku_items ||--o{ bin_inventories : "disimpan_di"
    storage_bins ||--o{ bin_inventories : "menampung"

    nav_nodes ||--o{ nav_edges : "from_node_id"
    nav_nodes ||--o{ nav_edges : "to_node_id"

    nav_edges ||--o{ obstacles : "memblokir_edge"
    nav_nodes ||--o{ obstacles : "memblokir_node"
    app_users ||--o{ obstacles : "dilaporkan_oleh"

    warehouses {
        uuid id PK
        varchar code UK
        varchar name
        double width_meters
        double height_meters
        double grid_size_meters
        int layout_version
        timestamptz created_at
        timestamptz updated_at
    }

    zones {
        uuid id PK
        uuid warehouse_id FK
        varchar code
        varchar name
        varchar color_hex
        double pos_x
        double pos_y
        double width_meters
        double height_meters
    }

    racks {
        uuid id PK
        uuid warehouse_id FK
        uuid zone_id FK
        uuid access_node_id FK
        varchar code
        double pos_x
        double pos_y
        double width_meters
        double height_meters
        double rotation_deg
        int bay_count
        int level_count
    }

    storage_bins {
        uuid id PK
        uuid rack_id FK
        varchar location_code UK
        int bay_number
        int level_number
        int bay_span
        int level_span
        int max_capacity
        int low_capacity_threshold_percent
        boolean is_active
    }

    sku_items {
        uuid id PK
        varchar sku_code UK
        varchar name
        varchar category
        varchar unit
        double weight_kg
    }

    bin_inventories {
        uuid id PK
        uuid storage_bin_id FK
        uuid sku_item_id FK
        int quantity
        timestamptz updated_at
    }

    nav_nodes {
        uuid id PK
        uuid warehouse_id FK
        double pos_x
        double pos_y
        varchar node_type
        varchar label
        varchar qr_code UK
        boolean is_walkable
    }

    nav_edges {
        uuid id PK
        uuid warehouse_id FK
        uuid from_node_id FK
        uuid to_node_id FK
        double distance_meters
        boolean is_one_way
        double max_width_meters
        double congestion_weight
        varchar aisle_name
        boolean is_blocked
    }

    obstacles {
        uuid id PK
        uuid warehouse_id FK
        uuid edge_id FK
        uuid node_id FK
        uuid reported_by_user_id FK
        varchar reason
        varchar status
        timestamptz reported_at
        timestamptz resolved_at
    }

    app_users {
        uuid id PK
        uuid default_warehouse_id FK
        varchar username UK
        varchar full_name
        varchar password_hash
        varchar role
        boolean is_active
        timestamptz created_at
    }
```

---

## 3. Skema Tabel PostgreSQL 18 + PostGIS 3.7

> **Catatan Konvensi:**
>
> * Semua primary key menggunakan `UUID` (`gen_random_uuid()`).
> * Koordinat menggunakan satuan **meter** (sistem koordinat Kartesius lokal gudang, origin `(0, 0)` di sudut kiri-atas).
> * Kolom spasial PostGIS (`geometry(Point, 0)` / `geometry(LineString, 0)`) bersifat opsional/terindeks untuk query spasial seperti pencarian *nearest edge* jika dibutuhkan di level database.

### 3.1. Master Gudang & Zona

```sql
CREATE EXTENSION IF NOT EXISTS postgis;
CREATE EXTENSION IF NOT EXISTS pgcrypto;

CREATE TABLE warehouses (
    id                UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    code              VARCHAR(32) NOT NULL UNIQUE,
    name              VARCHAR(120) NOT NULL,
    width_meters      DOUBLE PRECISION NOT NULL CHECK (width_meters > 0),
    height_meters     DOUBLE PRECISION NOT NULL CHECK (height_meters > 0),
    grid_size_meters  DOUBLE PRECISION NOT NULL DEFAULT 1.0 CHECK (grid_size_meters > 0),
    layout_version    INT NOT NULL DEFAULT 1,
    created_at        TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at        TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE zones (
    id                UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    warehouse_id      UUID NOT NULL REFERENCES warehouses(id) ON DELETE CASCADE,
    code              VARCHAR(16) NOT NULL,
    name              VARCHAR(80) NOT NULL,
    color_hex         VARCHAR(9) NOT NULL DEFAULT '#10b981',
    pos_x             DOUBLE PRECISION NOT NULL,
    pos_y             DOUBLE PRECISION NOT NULL,
    width_meters      DOUBLE PRECISION NOT NULL CHECK (width_meters > 0),
    height_meters     DOUBLE PRECISION NOT NULL CHECK (height_meters > 0),
    CONSTRAINT uq_zones_warehouse_code UNIQUE (warehouse_id, code)
);
```

### 3.2. Navigation Graph (`nav_nodes` & `nav_edges`)

```sql
CREATE TABLE nav_nodes (
    id                UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    warehouse_id      UUID NOT NULL REFERENCES warehouses(id) ON DELETE CASCADE,
    pos_x             DOUBLE PRECISION NOT NULL,
    pos_y             DOUBLE PRECISION NOT NULL,
    node_type         VARCHAR(24) NOT NULL, -- 'Aisle', 'Intersection', 'RackAccess', 'Staging', 'QrCheckpoint'
    label             VARCHAR(80),
    qr_code           VARCHAR(64) UNIQUE,   -- Diisi jika node adalah titik scan QR
    is_walkable       BOOLEAN NOT NULL DEFAULT TRUE,
    geom              GEOMETRY(Point, 0) GENERATED ALWAYS AS (ST_SetSRID(ST_MakePoint(pos_x, pos_y), 0)) STORED
);

CREATE INDEX ix_nav_nodes_warehouse ON nav_nodes(warehouse_id);
CREATE INDEX ix_nav_nodes_geom ON nav_nodes USING GIST (geom);

CREATE TABLE nav_edges (
    id                UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    warehouse_id      UUID NOT NULL REFERENCES warehouses(id) ON DELETE CASCADE,
    from_node_id      UUID NOT NULL REFERENCES nav_nodes(id) ON DELETE CASCADE,
    to_node_id        UUID NOT NULL REFERENCES nav_nodes(id) ON DELETE CASCADE,
    distance_meters   DOUBLE PRECISION NOT NULL CHECK (distance_meters > 0),
    is_one_way        BOOLEAN NOT NULL DEFAULT FALSE,
    max_width_meters  DOUBLE PRECISION NOT NULL DEFAULT 3.0 CHECK (max_width_meters > 0),
    congestion_weight DOUBLE PRECISION NOT NULL DEFAULT 1.0 CHECK (congestion_weight >= 1.0),
    aisle_name        VARCHAR(64),
    is_blocked        BOOLEAN NOT NULL DEFAULT FALSE,
    CONSTRAINT ck_nav_edges_not_self CHECK (from_node_id <> to_node_id)
);

CREATE INDEX ix_nav_edges_warehouse ON nav_edges(warehouse_id);
CREATE INDEX ix_nav_edges_from_to ON nav_edges(from_node_id, to_node_id);
```

### 3.3. Rak, Storage Bins & Inventaris SKU

```sql
CREATE TABLE racks (
    id                UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    warehouse_id      UUID NOT NULL REFERENCES warehouses(id) ON DELETE CASCADE,
    zone_id           UUID NOT NULL REFERENCES zones(id) ON DELETE RESTRICT,
    access_node_id    UUID NOT NULL REFERENCES nav_nodes(id) ON DELETE RESTRICT,
    code              VARCHAR(24) NOT NULL, -- Contoh: 'A01', 'B02'
    pos_x             DOUBLE PRECISION NOT NULL,
    pos_y             DOUBLE PRECISION NOT NULL,
    width_meters      DOUBLE PRECISION NOT NULL CHECK (width_meters > 0),
    height_meters     DOUBLE PRECISION NOT NULL CHECK (height_meters > 0),
    rotation_deg      DOUBLE PRECISION NOT NULL DEFAULT 0,
    bay_count         INT NOT NULL DEFAULT 4 CHECK (bay_count > 0),
    level_count       INT NOT NULL DEFAULT 3 CHECK (level_count > 0),
    CONSTRAINT uq_racks_warehouse_code UNIQUE (warehouse_id, code)
);

CREATE INDEX ix_racks_warehouse ON racks(warehouse_id);
CREATE INDEX ix_racks_access_node ON racks(access_node_id);

CREATE EXTENSION IF NOT EXISTS btree_gist;

CREATE TABLE storage_bins (
    id                             UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    rack_id                        UUID NOT NULL REFERENCES racks(id) ON DELETE CASCADE,
    location_code                  VARCHAR(32) NOT NULL UNIQUE, -- Contoh: 'A02-B03-L3' (slot awal)
    bay_number                     INT NOT NULL CHECK (bay_number > 0),
    level_number                   INT NOT NULL CHECK (level_number > 0),
    bay_span                       INT NOT NULL DEFAULT 1 CHECK (bay_span > 0),
    level_span                     INT NOT NULL DEFAULT 1 CHECK (level_span > 0),
    max_capacity                   INT NOT NULL DEFAULT 100 CHECK (max_capacity > 0),
    low_capacity_threshold_percent INT NOT NULL DEFAULT 20 CHECK (low_capacity_threshold_percent >= 1 AND low_capacity_threshold_percent <= 99),
    is_active                      BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT uq_storage_bins_rack_slot UNIQUE (rack_id, bay_number, level_number),
    CONSTRAINT ex_storage_bins_no_overlap EXCLUDE USING GIST (
        rack_id WITH =,
        int4range(bay_number, bay_number + bay_span) WITH &&,
        int4range(level_number, level_number + level_span) WITH &&
    ) WHERE (is_active = TRUE)
);

CREATE TABLE sku_items (
    id                UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    sku_code          VARCHAR(48) NOT NULL UNIQUE,
    name              VARCHAR(160) NOT NULL,
    category          VARCHAR(64),
    unit              VARCHAR(24) NOT NULL DEFAULT 'PCS',
    weight_kg         DOUBLE PRECISION NOT NULL DEFAULT 0 CHECK (weight_kg >= 0)
);

CREATE INDEX ix_sku_items_name ON sku_items (LOWER(name));

CREATE TABLE bin_inventories (
    id                UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    storage_bin_id    UUID NOT NULL REFERENCES storage_bins(id) ON DELETE CASCADE,
    sku_item_id       UUID NOT NULL REFERENCES sku_items(id) ON DELETE CASCADE,
    quantity          INT NOT NULL DEFAULT 0 CHECK (quantity >= 0),
    updated_at        TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_bin_sku UNIQUE (storage_bin_id, sku_item_id)
);
```

### 3.4. Halangan Dinamis & Pengguna (RBAC)

```sql
CREATE TABLE app_users (
    id                    UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    default_warehouse_id  UUID REFERENCES warehouses(id) ON DELETE SET NULL,
    username              VARCHAR(64) NOT NULL UNIQUE,
    full_name             VARCHAR(120) NOT NULL,
    password_hash         TEXT NOT NULL,
    role                  VARCHAR(24) NOT NULL CHECK (role IN ('Admin', 'Supervisor', 'Operator')),
    is_active             BOOLEAN NOT NULL DEFAULT TRUE,
    created_at            TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE obstacles (
    id                    UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    warehouse_id          UUID NOT NULL REFERENCES warehouses(id) ON DELETE CASCADE,
    edge_id               UUID REFERENCES nav_edges(id) ON DELETE CASCADE,
    node_id               UUID REFERENCES nav_nodes(id) ON DELETE CASCADE,
    reported_by_user_id   UUID NOT NULL REFERENCES app_users(id) ON DELETE RESTRICT,
    reason                VARCHAR(200) NOT NULL,
    status                VARCHAR(16) NOT NULL DEFAULT 'Active' CHECK (status IN ('Active', 'Resolved')),
    reported_at           TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    resolved_at           TIMESTAMPTZ,
    CONSTRAINT ck_obstacles_target CHECK (edge_id IS NOT NULL OR node_id IS NOT NULL)
);

CREATE INDEX ix_obstacles_active ON obstacles(warehouse_id, status) WHERE status = 'Active';
```

---

## 4. Desain Redis 8 (Live State & Sinkronisasi)

| Key / Channel | Tipe Redis | TTL | Fungsi |
| :--- | :--- | :---: | :--- |
| `wh:{warehouseId}:operator:{userId}` | `Hash` / `JSON` | `60s` | Menyimpan posisi terakhir operator hasil *map matching* (`x`, `y`, `nearestNodeId`, `vehicleMode`, `updatedAt`). |
| `wh:{warehouseId}:operators` | `Set` | — | Daftar `userId` yang sedang aktif di gudang tertentu untuk tampilan *Control Room*. |
| `wh:{warehouseId}:blocked_edges` | `Set` | — | Cache cepat daftar `edgeId` yang sedang terblokir. |
| `ch:wh:graph_invalidate` | `Pub/Sub` | — | Pesan berisi `warehouseId` untuk memicu `InMemoryWarehouseGraphCache.ReloadWarehouseGraphAsync()` di semua instance API. |
| `ch:wh:obstacle_changed` | `Pub/Sub` | — | Sinkronisasi status `is_blocked` pada edge antar-instance API. |

---

## 5. Alur Data Utama

### 5.1. Alur Pathfinding & Vehicle-Aware Routing

```mermaid
sequenceDiagram
    actor Op as Operator (Blazor WASM)
    participant API as NavigationController
    participant App as AStarPathfinder / 2-opt
    participant Cache as InMemoryGraphCache
    participant DB as PostgreSQL

    Op->>API: POST /api/navigation/route (startNodeId, targetBinIds[], vehicleMode)
    API->>DB: Resolve targetBinIds -> accessNodeIds & locationCodes
    API->>App: ComputeRoute(warehouseId, startNode, targetNodes, vehicleMode)
    App->>Cache: GetGraphSnapshot(warehouseId)
    Cache-->>App: Adjacency List (in-memory)
    App->>App: Filter edge (is_blocked, is_one_way, max_width_meters)
    App->>App: Jalankan A* (+ Nearest-Neighbor & 2-opt jika multi-stop)
    App->>App: Generate Turn-by-Turn Instructions
    App-->>API: RouteResponseDto (waypoints, edgeIds, instructions, stops)
    API-->>Op: 200 OK (JSON)
    Op->>Op: Render rute animasi di SkiaSharp (2D / 2.5D)
```

### 5.2. Alur Live Tracking, Map Matching & Auto-Rerouting

```mermaid
sequenceDiagram
    actor Op as Operator A (Blazor WASM)
    actor Sup as Supervisor (Control Room)
    participant Hub as WarehouseHub (SignalR)
    participant MM as MapMatchingService
    participant Redis as Redis 8
    participant API as ObstaclesController

    Op->>Hub: UpdatePosition(qrCode / raw X,Y)
    Hub->>MM: SnapToNearestEdge(warehouseId, rawPos)
    MM-->>Hub: SnappedPosition(x, y, edgeId, nodeId)
    Hub->>Redis: SET wh:{id}:operator:{userId} (TTL 60s)
    Hub-->>Sup: Broadcast OperatorMoved(OperatorPositionDto)
    Hub-->>Op: Broadcast OperatorMoved(OperatorPositionDto)

    Note over Sup,API: Terjadi halangan di lorong (misal tumpahan / forklift rusak)
    Sup->>API: POST /api/obstacles (edgeId, reason)
    API->>Redis: SADD blocked_edges & Publish graph_invalidate
    API->>Hub: Broadcast ObstacleUpdated(edgeId, Active)
    Hub-->>Op: Receive ObstacleUpdated(edgeId)
    Op->>Op: Cek apakah edgeId ada di activeRoute.edgeIds
    alt edgeId berada di rute aktif
        Op->>API: POST /api/navigation/route (dari posisi terakhir)
        API-->>Op: Rute alternatif baru
    end
```

---

## 6. Aturan Validasi Graph (`WarehouseNav.Shared`)

Sebelum `PUT /api/warehouses/{id}/layout` disimpan ke PostgreSQL, `GraphConnectivityValidator` wajib memverifikasi:

1. **Tidak ada *Orphan Node*:** Setiap `NavNode` walkable minimal terhubung ke 1 `NavEdge` (dan idealnya berada dalam satu *connected component* utama).
2. **Validitas Akses Rak:** Setiap `Rack` harus memiliki `AccessNodeId` yang menunjuk ke `NavNode` valid di `WarehouseId` yang sama dengan `IsWalkable == true`.
3. **Konsistensi Geometri:** Tidak ada `NavEdge` dengan `FromNodeId == ToNodeId` atau `DistanceMeters <= 0`.
4. **Unik Kode Lokasi:** Tidak ada duplikasi `LocationCode` (`A01-B01-L1`) atau `QrCode` di dalam gudang.