<div align="center">

# CloudVault

**A production-oriented, object-storage-inspired file management platform built with ASP.NET Core (.NET 10), SQL Server, and React.**

[English](README.md) • [فارسی](README.fa.md)

</div>

---

## Overview

**CloudVault** separates **metadata** from **binary payloads** following the principles of modern object storage:

- File metadata (original name, content type, size, checksum, ownership, folder hierarchy, timestamps, share rules) is persisted in **Microsoft SQL Server**.
- Actual file contents are streamed directly to an isolated storage backend outside the web root using a random, neutral physical filename (`{guid}.bin`) and a relative **`StorageKey`** (`{ownerId}/{yyyy}/{MM}/{storedName}`).
- The application layer depends only on the **`IFileStorage`** abstraction — making it straightforward to swap `LocalFileStorage` for Amazon S3, MinIO, or any compatible object store without rewriting business logic.

---

## Screenshots

| Dashboard (Light) | Dashboard (Dark) |
| :---: | :---: |
| ![Dashboard Light](docs/screenshots/01-dashboard-light.png) | ![Dashboard Dark](docs/screenshots/02-dashboard-dark.png) |

| File Explorer | PDF Preview & Checksum |
| :---: | :---: |
| ![File Explorer](docs/screenshots/03-file-explorer-light.png) | ![PDF Preview](docs/screenshots/04-pdf-preview-dark.png) |

---

## Architecture

CloudVault follows **Clean Architecture** with strict dependency inversion enforced by automated architecture tests:

```mermaid
flowchart LR
    API["CloudVault.Api<br/>(Controllers, Middleware, Swagger)"]
    APP["CloudVault.Application<br/>(Use Cases, DTOs, Validators, IFileStorage)"]
    DOM["CloudVault.Domain<br/>(Entities, Value Objects, Rules, Exceptions)"]
    INFRA["CloudVault.Infrastructure<br/>(EF Core, Identity, JWT, LocalFileStorage)"]
    CLIENT["cloudvault-client<br/>(React 19 + TS + Vite)"]

    CLIENT -->|REST + JWT| API
    API --> APP
    API --> INFRA
    INFRA --> APP
    APP --> DOM
```

```text
CloudVault/
├── CloudVault.sln
├── global.json                       # Pinned .NET 10 SDK
├── Directory.Build.props             # Shared compiler & analyzer settings
├── Directory.Packages.props          # Central Package Management + security pins
├── LICENSE
├── README.md                         # English documentation
├── README.fa.md                      # Persian documentation
├── docs/
│   ├── database-design.md            # ER diagram, indexes, constraints & delete behaviors
│   ├── api-reference.md              # Full REST API reference (v1)
│   ├── deployment.md                 # Linux / Nginx / Backup production guide
│   └── screenshots/
├── src/
│   ├── CloudVault.Domain/            # Zero external dependencies
│   ├── CloudVault.Application/       # Contracts, DTOs, FluentValidation, IFileStorage
│   ├── CloudVault.Infrastructure/    # EF Core, SQL Server, Identity, JWT, Storage, Jobs
│   └── CloudVault.Api/               # Thin controllers, middleware, rate limiting, Swagger
├── tests/
│   ├── CloudVault.Tests/             # Unit, domain, storage & architecture tests
│   └── CloudVault.IntegrationTests/  # End-to-end API tests against SQL Server
└── cloudvault-client/                # Independent React + TypeScript + Tailwind frontend
```

---

## Key Features

### Storage & File Pipeline
- **Object-storage abstraction (`IFileStorage`):** Provider-agnostic relative `StorageKey` (zero physical paths stored in the database).
- **Streaming upload & download:** Zero full-file memory buffering; uses `ArrayPool<byte>` (80 KiB chunks) and computes **SHA-256** checksums on the fly.
- **Atomic writes & cleanup:** Uploads stream into an isolated `.temp/` directory, enforce byte limits during transfer, and clean up automatically on cancellation or DB failure.
- **Content validation:** Server-side extension allow-list, **magic-byte signature verification** (blocks disguised PE/ELF executables), and strict ignoring of client-supplied `Content-Type` headers.
- **Path traversal defense:** Validated at both the Domain `StorageKey` value object and canonical `Path.GetFullPath` boundary checks.

### File & Folder Management
- Single and batch file uploads with real-time progress bars and `AbortController` cancellation.
- Nested folders with **breadcrumb navigation** and **circular hierarchy prevention**.
- Grid and list views, search, category filters, sorting, pagination, star/unstar, rename, move, and copy.
- Safe in-browser preview for **images, PDF, video, and audio** (other file types are served strictly as downloads).

### Trash, Sharing & Quotas
- **Batch soft-delete:** Deleting a folder tags the folder and all descendants with a shared `DeletedBatchId` so restoring recovers the exact deleted batch.
- **Permanent delete & background cleanup:** Reclaims `UserStorageQuota` atomically (protected by SQL Server `rowversion`) and removes expired trash and stale temp files via a background `PeriodicTimer` job.
- **Secure share links:** Cryptographically random tokens (only SHA-256 hash is persisted), optional password protection (`PasswordHasher`), expiration date, access limits, read-only vs. download permissions, and instant revocation.

### Security & Authentication
- ASP.NET Core Identity with strong password policy, lockout, and role-based authorization (`User`, `Admin`).
- Short-lived HMAC-SHA256 JWT access tokens and **rotating refresh tokens with reuse detection**.
- Rate limiting on authentication and public share endpoints, hardened security headers (`X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy`, `CSP`), strict CORS, and anti-IDOR ownership checks on every operation.
- Structured logging via **Serilog** and RFC 9110 `ProblemDetails` error responses (no stack traces leaked in production).

---

## Tech Stack

| Layer | Technologies |
| --- | --- |
| **Backend** | ASP.NET Core Web API (.NET 10), C#, Entity Framework Core, Microsoft SQL Server, ASP.NET Core Identity, JWT Bearer, FluentValidation, Serilog, Swagger/OpenAPI |
| **Frontend** | React 19, TypeScript, Vite 6, Tailwind CSS v4, Radix UI / shadcn/ui, Lucide Icons, TanStack Query, React Router, React Hook Form, Zod, Axios |
| **Testing** | xUnit, `WebApplicationFactory`, SQL Server integration tests, architecture boundary tests |

---

## Getting Started

### Prerequisites
- [.NET SDK 10.0](https://dotnet.microsoft.com/download/dotnet/10.0)
- **Microsoft SQL Server** (2019/2022 or LocalDB)
- **EF Core CLI:** `dotnet tool install --global dotnet-ef`
- **Node.js 20+** and **npm 10+**

### 1. Clone the Repository

```bash
git clone https://github.com/<your-username>/CloudVault.git
cd CloudVault
```

### 2. Configure Local Backend Secrets

Never store real secrets or machine-specific connection strings in `appsettings.json`. Use **User Secrets** for local development:

```powershell
# Generate a strong secret key (minimum 32 characters) and save it
dotnet user-secrets set "Jwt:SecretKey" "<STRONG_RANDOM_SECRET_KEY>" --project src/CloudVault.Api

# Set your local SQL Server connection string
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Database=CloudVaultDb;Trusted_Connection=True;TrustServerCertificate=True;" --project src/CloudVault.Api

# Optional: point storage outside the repository folder
dotnet user-secrets set "Storage:RootPath" "D:/CloudVaultStorage" --project src/CloudVault.Api
```

### 3. Apply Database Migrations

CloudVault manages schema exclusively via **EF Core Migrations** (`EnsureCreated()` is never used):

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet ef database update --project src/CloudVault.Infrastructure --startup-project src/CloudVault.Api
```

### 4. Run the Backend API

```powershell
dotnet run --project src/CloudVault.Api
```

- **Swagger UI:** `http://localhost:5024/swagger`
- **Health Check:** `http://localhost:5024/health`

### 5. Run the Frontend Client

```powershell
cd cloudvault-client
npm install
npm run dev
```

Open **`http://localhost:5173`** in your browser. Vite proxies `/api` requests to `http://localhost:5024` during development.

### 6. Create Your First Account

For security, no default user or hardcoded password is seeded. Open `http://localhost:5173/register` (or call `POST /api/v1/auth/register`) to create an account. Each new account automatically receives the `User` role and a **5 GiB** storage quota.

Password requirements:
- At least 8 characters
- At least one uppercase letter, one lowercase letter, one digit, and one special character

---

## Configuration Reference

| Key | Description | Example |
| --- | --- | --- |
| `ConnectionStrings:DefaultConnection` | SQL Server connection string | `Server=localhost;Database=CloudVaultDb;...` |
| `Jwt:Issuer` | Token issuer claim | `CloudVault` |
| `Jwt:Audience` | Token audience claim | `CloudVault.Client` |
| `Jwt:SecretKey` | HMAC-SHA256 signing key (min 32 chars) | Stored in User Secrets / Env var |
| `Jwt:AccessTokenMinutes` | Access token TTL in minutes | `15` |
| `Jwt:RefreshTokenDays` | Refresh token TTL in days | `7` |
| `Storage:Provider` | Active storage provider (`Local`) | `Local` |
| `Storage:RootPath` | Storage root directory (outside web root) | `/srv/cloudvault/storage` |
| `Storage:MaxFileSizeBytes` | Maximum single upload size in bytes | `104857600` (100 MiB) |
| `Cors:AllowedOrigins` | Allowed frontend origins | `["https://vault.example.com"]` |
| `RateLimiting:AuthPermitLimit` | Requests/minute per IP for auth & public shares | `10` |
| `Maintenance:Enabled` | Toggle background cleanup job | `true` |
| `Maintenance:CleanupIntervalMinutes` | Interval between cleanup runs | `60` |
| `Maintenance:TrashRetentionDays` | Days before trashed items are purged | `30` |

---

## Running Tests & Builds

### Backend
```powershell
dotnet build CloudVault.sln
dotnet test CloudVault.sln
```

### Frontend
```powershell
cd cloudvault-client
npm run typecheck
npm run build
```

> **Note:** Integration tests in `CloudVault.IntegrationTests` run against the configured SQL Server database, use an isolated temporary storage directory, and clean up their test records on teardown.

---

## Documentation

- [Database Design & ER Diagram](docs/database-design.md)
- [REST API Reference (`v1`)](docs/api-reference.md)
- [Production Deployment Guide](docs/deployment.md)

---

## License

This project is licensed under the [MIT License](LICENSE).
