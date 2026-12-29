# WarehouseNav — Warehouse Indoor Navigation & Tracking

![.NET](https://img.shields.io/badge/.NET-10.0%20LTS-512BD4?logo=dotnet&logoColor=white)
![Blazor](https://img.shields.io/badge/Frontend-Blazor%20WASM%20%2B%20SkiaSharp-512BD4?logo=blazor&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/Database-PostgreSQL%2018%20%2B%20PostGIS%203.7-4169E1?logo=postgresql&logoColor=white)
![Redis](https://img.shields.io/badge/Cache-Redis%208-DC382D?logo=redis&logoColor=white)
![Docker](https://img.shields.io/badge/Deploy-Docker%20Compose-2496ED?logo=docker&logoColor=white)

**WarehouseNav** adalah aplikasi navigasi dan pelacakan dalam ruangan (*indoor navigation & tracking*) **Full-.NET** untuk operasional gudang. Sistem membantu *picker* dan operator *forklift* menemukan lokasi SKU dengan cepat, menampilkan rute tercepat bergaya Maps secara visual (2D & 2.5D isometrik), serta melakukan *rerouting* otomatis saat ada lorong yang terhalang.

> Dokumentasi teknis mendalam mengenai arsitektur, alur data, dan skema tabel tersedia di [`ARCHITECTURE.md`](./ARCHITECTURE.md).

---

## Daftar Isi

- [Fitur Utama](#fitur-utama)
- [Tech Stack (Full-.NET)](#tech-stack-full-net)
- [Arsitektur Sistem](#arsitektur-sistem)
- [Struktur Solution](#struktur-solution)
- [Prasyarat](#prasyarat)
- [Quick Start (Lokal)](#quick-start-lokal)
- [Deployment dengan Docker Compose](#deployment-dengan-docker-compose)
- [Konfigurasi Environment Variables](#konfigurasi-environment-variables)
- [Ringkasan API & SignalR Hub](#ringkasan-api--signalr-hub)
- [Peran Pengguna (RBAC)](#peran-pengguna-rbac)
- [Pengujian (Testing)](#pengujian-testing)
- [Roadmap](#roadmap)
- [Troubleshooting](#troubleshooting)
- [Kontribusi & Lisensi](#kontribusi--lisensi)

---

## Fitur Utama

- **Indoor Pathfinding Sub-20ms:** Menghitung rute tercepat menggunakan **A\*** pada *in-memory adjacency list* (mendukung *multi-stop picking* dengan *Nearest-Neighbor + 2-opt*).
- **Vehicle-Aware Routing:** Membedakan aturan jalur antara `Picker`, `Forklift`, dan `ReachTruck` (mematuhi arah *one-way aisle*, batas lebar lorong, dan penalti bobot area padat).
- **Visualisasi 2D & 2.5D Isometrik:** Dirender menggunakan **SkiaSharp** di **Blazor WebAssembly** dengan *highlight* ketinggian rak tujuan (`Bay` & `Level`, misalnya `A01-B02-L3`).
- **Live Tracking & Decoupled Positioning:** Mendukung kalibrasi posisi via **Scan QR Checkpoint** (dan *hardware barcode scanner* mode *keyboard wedge*), dengan abstraksi `IPositionProvider` yang siap diperluas ke BLE Beacon, UWB, atau RFID.
- **Dynamic Obstacle & Auto-Rerouting:** Halangan sementara (tumpahan, perawatan, kemacetan) disiarkan lewat **SignalR** dan otomatis memicu kalkulasi ulang rute pada operator yang terdampak.
- **Admin Map Editor:** Editor denah berbasis grid di browser untuk mengatur rak, `access_node`, dan koneksi *graph* dengan validasi konektivitas sebelum di-*publish*.
- **Full-.NET Code Sharing:** DTO, *enum*, helper geometri (`snap-to-grid`), dan validator *graph* dibagi langsung melalui `WarehouseNav.Shared` antara Backend dan Frontend.

---

## Tech Stack (Full-.NET)

| Lapisan | Teknologi | Catatan |
| :--- | :--- | :--- |
| **Runtime & Bahasa** | .NET 10 (LTS) / C# | Target utama `net10.0` (support aktif hingga November 2028) |
| **Backend API** | ASP.NET Core Web API | Clean Architecture + DDD |
| **Real-Time** | ASP.NET Core SignalR | WebSocket Hub + Redis Backplane saat *multi-instance* |
| **Validation & CQRS** | FluentValidation 12.x, MediatR | Pin **MediatR 12.5.0** (Apache-2.0) atau siapkan lisensi untuk v13+ (RPL-1.5 / komersial) |
| **Frontend Web (PWA)** | Blazor WebAssembly | Mode client-side agar *pan/zoom* & animasi mulus tanpa *latency* jaringan |
| **Map Renderer** | `SkiaSharp.Views.Blazor` (4.x) | 100% logika render 2D/2.5D di C#; kode *renderer* dapat dipakai ulang lintas platform |
| **Mobile (Opsional)** | .NET MAUI Blazor Hybrid | Berbagi komponen `.razor` dengan akses kamera QR *native* |
| **ORM & Database** | EF Core 10 + PostgreSQL 18 + PostGIS 3.7 | Menggunakan `Npgsql.EntityFrameworkCore.PostgreSQL` (+ `.NetTopologySuite` jika perlu query spasial) |
| **Cache & Live State** | Redis 8 (`redis:8-alpine`) | Posisi *live* operator, cache halangan aktif, Pub/Sub sinkronisasi *graph* |
| **Reverse Proxy & Infra** | Nginx (`nginx:alpine`), Docker Compose | Terminasi TLS, *WebSocket upgrade*, kompresi aset WASM |

---

## Arsitektur Sistem

```text
[ Blazor WebAssembly PWA (SkiaSharp 2D/2.5D) ]   [ .NET MAUI Blazor Hybrid (Opsional) ]
         │ HTTPS (REST API)          │ WSS (SignalR)
         ▼                           ▼
┌──────────────────────────────────────────────────────────┐
│                 Reverse Proxy (Nginx)                    │
│     Static WASM • TLS • WebSocket (/hubs/warehouse)      │
└────────────────────────────┬─────────────────────────────┘
                             ▼
┌──────────────────────────────────────────────────────────┐
│           WarehouseNav.API (ASP.NET Core .NET 10)        │
│    REST Controllers  •  WarehouseHub (SignalR)  •  JWT   │
│    ┌────────────────────────────────────────────────┐    │
│    │ Application: A* Pathfinder, Multi-Stop,        │    │
│    │              Map Matching, CQRS Handlers       │    │
│    ├────────────────────────────────────────────────┤    │
│    │ Domain: Warehouse, Rack, StorageBin, NavGraph  │    │
│    ├────────────────────────────────────────────────┤    │
│    │ Infrastructure: In-Memory Graph Cache,         │    │
│    │                 EF Core, Redis Live State      │    │
│    └──────────────┬─────────────────┬───────────────┘    │
└───────────────────┼─────────────────┼────────────────────┘
                    ▼                 ▼
       [ PostgreSQL 18 + PostGIS ]  [ Redis 8 ]
```

---

## Struktur Solution

```text
WarehouseNav/
├── src/
│   ├── WarehouseNav.Shared/           # Kontrak DTO, Enum, helper geometri & validator graph (Backend + Frontend)
│   ├── WarehouseNav.Domain/           # Entitas inti, Value Objects (Coordinate2D, LocationCode), Domain Rules
│   ├── WarehouseNav.Application/      # A* Pathfinder, Multi-Stop Optimizer, Map Matching, Use Cases
│   ├── WarehouseNav.Infrastructure/   # EF Core DbContext, In-Memory Graph Cache, Redis, SignalR Notifier
│   ├── WarehouseNav.API/              # REST API Controllers, WarehouseHub (SignalR), Auth JWT, Middleware
│   ├── WarehouseNav.Web/              # Blazor WebAssembly (PWA) + SkiaSharp Map Renderer & Admin Map Editor
│   └── WarehouseNav.Mobile/           # (Opsional) .NET MAUI Blazor Hybrid untuk scanner/kamera native
├── tests/
│   ├── WarehouseNav.Domain.Tests/     # Unit test entity & value object
│   ├── WarehouseNav.Application.Tests/# Unit test A*, one-way aisle, vehicle constraints, map matching
│   └── WarehouseNav.API.Tests/        # Integration test endpoint & SignalR hub
├── deploy/
│   └── nginx/
│       └── nginx.conf                 # Konfigurasi reverse proxy & WebSocket SignalR
├── docker-compose.yml
├── ARCHITECTURE.md
└── WarehouseNav.sln
```

---

## Prasyarat

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (`10.0.x`)
- Docker Desktop / Docker Engine + Docker Compose
- EF Core CLI Tool (untuk migrasi database lokal):
  ```bash
  dotnet tool install --global dotnet-ef
  ```
- *(Opsional untuk build Blazor WASM AOT / native SkiaSharp)*:
  ```bash
  dotnet workload install wasm-tools
  ```
- IDE: Visual Studio, JetBrains Rider, atau VS Code dengan C# Dev Kit.

---

## Quick Start (Lokal)

### 1. Clone Repositori & Restore Dependensi

```bash
git clone [https://github.com/](https://github.com/)<org>/WarehouseNav.git
cd WarehouseNav
dotnet restore
```

### 2. Jalankan Database (PostgreSQL + PostGIS) dan Redis

```bash
docker compose up -d postgres redis
```

### 3. Konfigurasi `appsettings.Development.json` (API)

Pastikan `src/WarehouseNav.API/appsettings.Development.json` berisi konfigurasi berikut (ganti nilai *secret* sebelum dipakai di *staging*/*production*):

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=warehousenav;Username=postgres;Password=postgres_dev",
    "Redis": "localhost:6379"
  },
  "Jwt": {
    "Key": "GANTI_DENGAN_SECRET_MINIMAL_32_KARAKTER_ACAK",
    "Issuer": "WarehouseNav.API",
    "Audience": "WarehouseNav.Clients",
    "ExpiryMinutes": 480
  },
  "AllowedOrigins": [
    "https://localhost:7100",
    "http://localhost:5100"
  ]
}
```

### 4. Migrasi Database & Seed Data Dummy

```bash
dotnet ef database update \
  --project src/WarehouseNav.Infrastructure \
  --startup-project src/WarehouseNav.API
```

Saat API pertama kali dijalankan pada environment `Development`, *seeder* akan mengisi denah gudang dummy (zona, rak multi-level, *node/edge* lorong, kode QR checkpoint, serta SKU contoh).

### 5. Jalankan Backend API & Frontend Blazor WASM

Buka dua terminal terpisah:

```bash
# Terminal 1 — ASP.NET Core Web API + SignalR Hub
dotnet run --project src/WarehouseNav.API

# Terminal 2 — Blazor WebAssembly (PWA)
dotnet run --project src/WarehouseNav.Web
```

Akses layanan lokal sesuai port di `launchSettings.json`:
- **Web App (Blazor WASM):** `https://localhost:7100`
- **API & OpenAPI UI:** `https://localhost:7000/openapi` *(atau `/swagger` sesuai konfigurasi)*
- **SignalR Hub:** `wss://localhost:7000/hubs/warehouse`

---

## Deployment dengan Docker Compose

Contoh `docker-compose.yml` untuk menjalankan seluruh layanan:

```yaml
services:
  postgres:
    image: postgis/postgis:18-3.7
    container_name: warehousenav-db
    environment:
      POSTGRES_DB: warehousenav
      POSTGRES_USER: ${DB_USER:-postgres}
      POSTGRES_PASSWORD: ${DB_PASSWORD:?Set DB_PASSWORD di .env}
    ports:
      - "5432:5432"
    volumes:
      # PostgreSQL 18+ menggunakan path /var/lib/postgresql (bukan /var/lib/postgresql/data)
      - pgdata:/var/lib/postgresql
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U ${DB_USER:-postgres} -d warehousenav"]
      interval: 10s
      timeout: 5s
      retries: 5

  redis:
    image: redis:8-alpine
    container_name: warehousenav-redis
    command: ["redis-server", "--appendonly", "yes"]
    ports:
      - "6379:6379"
    volumes:
      - redisdata:/data

  api:
    build:
      context: .
      dockerfile: src/WarehouseNav.API/Dockerfile
    container_name: warehousenav-api
    environment:
      ASPNETCORE_ENVIRONMENT: Production
      ConnectionStrings__DefaultConnection: Host=postgres;Port=5432;Database=warehousenav;Username=${DB_USER:-postgres};Password=${DB_PASSWORD}
      ConnectionStrings__Redis: redis:6379
      Jwt__Key: ${JWT_KEY:?Set JWT_KEY di .env}
      Jwt__Issuer: WarehouseNav.API
      Jwt__Audience: WarehouseNav.Clients
    depends_on:
      postgres:
        condition: service_healthy
      redis:
        condition: service_started

  web:
    build:
      context: .
      dockerfile: src/WarehouseNav.Web/Dockerfile
    container_name: warehousenav-web
    ports:
      - "80:80"
    volumes:
      - ./deploy/nginx/nginx.conf:/etc/nginx/conf.d/default.conf:ro
    depends_on:
      - api

volumes:
  pgdata:
  redisdata:
```

### Catatan Wajib di `deploy/nginx/nginx.conf` (SignalR)

Untuk memastikan koneksi *real-time* SignalR (WebSocket / SSE) tidak terputus atau tertahan buffer:

```nginx
location /api/ {
    proxy_pass http://api:8080;
    proxy_http_version 1.1;
    proxy_set_header Host $host;
    proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
    proxy_set_header X-Forwarded-Proto $scheme;
}

location /hubs/ {
    proxy_pass http://api:8080;
    proxy_http_version 1.1;
    proxy_set_header Upgrade $http_upgrade;
    proxy_set_header Connection "upgrade";
    proxy_set_header Host $host;
    proxy_cache_bypass $http_upgrade;
    proxy_buffering off;
    proxy_read_timeout 100s;
}
```

Jalankan semua layanan:

```bash
docker compose up -d --build
```

---

## Konfigurasi Environment Variables

| Variabel | Wajib | Deskripsi |
| :--- | :---: | :--- |
| `ConnectionStrings__DefaultConnection` | Ya | Connection string PostgreSQL |
| `ConnectionStrings__Redis` | Ya | Endpoint Redis untuk *live state* & backplane |
| `Jwt__Key` | Ya | *Signing key* JWT minimal 32 karakter |
| `Jwt__Issuer` | Ya | Issuer token JWT |
| `Jwt__Audience` | Ya | Audience token JWT |
| `AllowedOrigins__0` | Ya (Dev/Split Origin) | Daftar origin yang diizinkan oleh CORS |
| `MEDIATR_LICENSE_KEY` | Kondisional | Hanya diperlukan jika menggunakan MediatR v13+ di luar syarat lisensi gratis/komunitas |

---

## Ringkasan API & SignalR Hub

### REST Endpoints Utama

| Method | Endpoint | Deskripsi |
| :--- | :--- | :--- |
| `GET` | `/api/warehouses/{id}/map` | Mengambil geometri zona, rak, `nav_nodes`, dan `nav_edges` (mendukung `ETag`) |
| `PUT` | `/api/warehouses/{id}/layout` | Menyimpan perubahan layout dari Admin Map Editor (wajib lolos validasi konektivitas) |
| `GET` | `/api/inventory/search?warehouseId={id}&q={sku}` | Mencari SKU beserta `locationCode`, `rackId`, `levelNumber`, dan `accessNodeId` |
| `POST` | `/api/navigation/route` | Menghitung rute tercepat *single* atau *multi-stop* |
| `POST` | `/api/obstacles` | Melaporkan halangan sementara pada *edge* / *node* |
| `PATCH` | `/api/obstacles/{id}/resolve` | Menghapus status halangan dan memicu *rebuild* / update status *edge* |

#### Contoh Request `POST /api/navigation/route`

```json
{
  "warehouseId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "startNodeId": "a1b2c3d4-0000-0000-0000-000000000001",
  "targetBinIds": [
    "b2c3d4e5-0000-0000-0000-000000000042"
  ],
  "vehicleMode": "Forklift"
}
```

#### Contoh Response

```json
{
  "totalDistanceMeters": 34.5,
  "estimatedSeconds": 28,
  "edgeIds": [
    "e1000000-0000-0000-0000-000000000001",
    "e1000000-0000-0000-0000-000000000004"
  ],
  "waypoints": [
    { "x": 2.0, "y": 2.0 },
    { "x": 2.0, "y": 14.0 },
    { "x": 10.0, "y": 14.0 }
  ],
  "instructions": [
    { "step": 1, "direction": "Straight", "distanceMeters": 12.0, "text": "Lurus di Lorong A1 sejauh 12 m" },
    { "step": 2, "direction": "Right", "distanceMeters": 8.0, "text": "Belok kanan ke Lorong A2 sejauh 8 m menuju Rak A02-B03-L3" }
  ],
  "stops": [
    {
      "binId": "b2c3d4e5-0000-0000-0000-000000000042",
      "locationCode": "A02-B03-L3",
      "rackId": "r1000000-0000-0000-0000-000000000002",
      "levelNumber": 3
    }
  ]
}
```

### SignalR Hub (`/hubs/warehouse`)

- **Client → Server:**
  - `JoinWarehouseGroup(Guid warehouseId)`
  - `UpdatePosition(UpdatePositionDto dto)` *(koordinat mentah atau hasil scan QR)*
- **Server → Client:**
  - `OperatorMoved(OperatorPositionDto dto)` *(posisi hasil map-matching)*
  - `ObstacleUpdated(ObstacleEventDto dto)` *(memicu auto-reroute jika `edgeId` berada di rute aktif)*

---

## Peran Pengguna (RBAC)

| Role | Hak Akses |
| :--- | :--- |
| `Admin` | Mengelola layout gudang di Map Editor, master zona/rak/QR, serta pengguna |
| `Supervisor` | Memantau posisi operator di Control Room, membuat/menyelesaikan halangan (*override*), dan mengelola *picklist* |
| `Operator` | Mencari SKU, mengikuti rute navigasi, memindai QR *checkpoint*, dan melaporkan halangan di lapangan |

---

## Pengujian (Testing)

Jalankan seluruh unit dan integration test:

```bash
dotnet test
```

Area pengujian kritis yang diprioritaskan:
- Validasi **A\*** pada kasus lorong *one-way* (`Forklift` vs `Picker`) dan filter `max_width_meters`.
- Penanganan rute saat tidak ada jalur tersedia (*unreachable node*) atau *edge* terblokir.
- Akurasi **Map Matching** (proyeksi ortogonal koordinat ke *edge* terdekat).
- Validasi konektivitas *graph* pada `WarehouseNav.Shared` (mendeteksi *orphan node* dan rak tanpa `access_node_id`).

---

## Roadmap

- [ ] **Fase 1 — Fondasi & Database:** Setup Clean Architecture Full-.NET (`net10.0`), skema PostgreSQL + EF Core Migrations, seeder denah dummy, dan autentikasi JWT.
- [ ] **Fase 2 — Graph & Pathfinding Engine:** Implementasi `InMemoryWarehouseGraphCache`, algoritma A\*, filter `VehicleMode`, dan optimasi *multi-stop picking*.
- [ ] **Fase 3 — Blazor WASM + SkiaSharp Map & Editor:** Rendering peta 2D/2.5D berlapis, pencarian SKU ke rak, dan Admin Map Editor berbasis grid.
- [ ] **Fase 4 — Live Tracking & Rerouting:** Integrasi SignalR + Redis, *scan* QR *checkpoint* (kamera via JS interop `html5-qrcode` atau *hardware scanner*), *map matching*, dan *auto-rerouting*.
- [ ] **Fase 5 — Integrasi WMS & Ekspansi Mobile:** Sinkronisasi stok/picklist dari WMS/ERP, *pilot test* lapangan, serta opsi pendamping **.NET MAUI Blazor Hybrid** (`BarcodeScanning.Native.Maui` / `ZXing.Net.Maui.Controls`).

---

## Troubleshooting

- **Container PostgreSQL gagal mount / data lama tidak terbaca:** Pada `postgis/postgis:18-3.7` (PostgreSQL 18+), lokasi volume resmi berubah menjadi `/var/lib/postgresql`. Pastikan *mount* di `docker-compose.yml` tidak lagi mengarah ke `/var/lib/postgresql/data`.
- **SignalR terus *fallback* ke Long Polling atau sering putus:** Pastikan konfigurasi Nginx pada `/hubs/` menyertakan header `Upgrade`, `Connection "upgrade"`, dan `proxy_buffering off`.
- **Error `libSkiaSharp` saat menjalankan Blazor WASM:** Pastikan versi `SkiaSharp`, `SkiaSharp.Views.Blazor`, dan dependensi native WASM selaras (gunakan satu versi `4.x` yang konsisten di `.csproj`), lalu pastikan `wasm-tools` terinstal jika menggunakan publish/AOT.
- **Peringatan lisensi `MediatR` saat startup:** Jika tidak menggunakan lisensi berbayar/komunitas untuk v13+, pin paket ke `MediatR` versi `12.5.0` (Apache-2.0).

---

## Kontribusi & Lisensi

1. Buat *feature branch* dari `main`: `git checkout -b feat/nama-fitur`.
2. Pastikan `dotnet build` dan `dotnet test` lulus sebelum membuka Pull Request.
3. Gunakan format pesan commit konvensional (`feat:`, `fix:`, `docs:`, `refactor:`).

Lisensi: *Tentukan lisensi repositori di sini (misalnya MIT License — tambahkan file `LICENSE`).*
