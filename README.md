# Enterprise Dynamics-to-Snowflake ELT Orchestrator

End-to-end ELT pipeline: extracts incremental data from Microsoft Dynamics 365 (or a mock API), transforms it via a .NET 10 console app, loads it into Snowflake, orchestrates via Azure Data Factory, and models it into a Kimball-style star schema with dbt.

## Architecture

1. **Extraction (C#)** — `src/Extractor`: .NET 10 console app, OAuth2 auth against Dynamics Web API, pagination, delta extraction via watermarking.
2. **Staging (C# & Azure)** — Extractor serializes to Parquet and uploads to Azure Data Lake Storage Gen2.
3. **Orchestration (ADF)** — `adf/`: pipeline definitions that invoke the Extractor as a Custom .NET Activity.
4. **Loading (Snowflake)** — ADF `COPY INTO` loads Parquet from ADLS into Snowflake RAW tables.
5. **Transformation (dbt)** — `src/dbt-project`: staging + marts models, SCD Type 2 dimensions, fact tables.
6. **Monitoring** — Application Insights (Extractor), Serilog structured logging (all C# projects).

## Repository structure

```
/Dynamics-To-Snowflake-ELT
├── /src
│   ├── /Extractor          .NET 10 console app (C# extraction engine)
│   ├── /MockDynamicsApi    ASP.NET Core Web API mocking Dynamics 365 entities (Scalar API docs, EF Core + SQL Server)
│   └── /dbt-project        dbt models (staging, marts)
├── /tests
│   ├── /Extractor.Tests
│   └── /MockDynamicsApi.Tests
├── /infra                  Bicep/ARM templates
├── /adf                    Azure Data Factory pipeline definitions
└── /docs                   Data dictionary, Kimball model diagram
```

## Projects

| Project | Type | Purpose |
|---|---|---|
| `Extractor` | .NET 10 Console | Dynamics extraction, watermarking, Parquet staging to ADLS |
| `MockDynamicsApi` | ASP.NET Core 10 Web API | Mock Dynamics 365 Accounts/Orders endpoints; Scalar for API docs; EF Core against SQL Server |
| `Extractor.Tests` | xUnit | Unit tests for Extractor |
| `MockDynamicsApi.Tests` | xUnit | Unit/integration tests for MockDynamicsApi |
| `dbt-project` | dbt (SQL) | Kimball dimensional modeling on Snowflake |

## Status

`MockDynamicsApi` is fully implemented: EF Core + SQL Server, full CRUD on Accounts/Orders with paging and `modifiedSince` filtering, global exception handling (`ProblemDetails`), health checks (`/health`), Scalar API docs (`/scalar/v1`), and Serilog logging to console + rolling daily files (`logs/`).

`Extractor` is fully implemented: OAuth2 (Azure AD client-credentials, skipped automatically when unconfigured), paginated incremental fetch from the Dynamics API, LINQ transform (active-accounts filter), Parquet serialization, upload to ADLS Gen2 (via the Blob API — see note below), SQL Server-backed watermarking with correct inclusive-boundary handling, Application Insights telemetry (non-fatal if unconfigured), and Serilog logging to console + rolling daily files (`logs/`). Runs once and exits (exit code 0/1) — suited to invocation as an ADF Custom Activity.

**Why Extractor's `StorageService` uses `Azure.Storage.Blobs` instead of `Azure.Storage.Files.DataLake`:** the Data Lake Gen2 REST surface (`resource=directory`/`resource=file`) failed against Azurite in this environment even for a bare directory create — an emulator/SDK-version incompatibility, not a code issue. The Blob API is Microsoft-documented as interoperable with ADLS Gen2 accounts and is reliably emulated, so it's used for the actual write while still targeting the same ADLS Gen2 account/container/path structure.

## Database connection strings

Real values are committed directly in each project's `appsettings.json` (per explicit instruction) rather than kept in `dotnet user-secrets` — **strip these before pushing anywhere shared**, since one of them is another local project's container's `sa` password.

**MockDynamicsApi** (`src/MockDynamicsApi/appsettings.json`):

| Key | Auth | Target |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | Windows (Trusted_Connection) | LocalDB `(localdb)\mssqllocaldb`, db `MockDynamicsApiDb` |
| `ConnectionStrings:SqlAuthConnection` | SQL login (`sa`) | Docker `pg-sqlserver` container, `localhost,1433`, db `MockDynamicsApiDb` |

Switch which one is active via `Database:ActiveConnection` in `appsettings.json`, or override per-launch: `Database__ActiveConnection=SqlAuthConnection dotnet run`.

**Extractor** (`src/Extractor/appsettings.json`):

| Key | Target |
|---|---|
| `WatermarkDb:ConnectionString` | LocalDB `(localdb)\mssqllocaldb`, db `ExtractorWatermarkDb` |
| `AdlsStorage:ConnectionString` | Azurite (local Azure Storage emulator), well-known dev account |
| `DynamicsApi:BaseUrl` | `http://localhost:5289` (MockDynamicsApi) — `TenantId`/`ClientId`/`ClientSecret` empty, so OAuth2 is skipped |

## Local infrastructure dependencies

Running `Extractor` end-to-end requires three things up simultaneously:

1. **MockDynamicsApi** running on `http://localhost:5289` (`dotnet run` from `src/MockDynamicsApi`).
2. **Azurite** (ADLS/Blob staging target):
   ```bash
   docker run -d --name extractor-azurite -p 10000:10000 -p 10001:10001 -p 10002:10002 \
     mcr.microsoft.com/azure-storage/azurite azurite --blobHost 0.0.0.0 --skipApiVersionCheck
   ```
3. **LocalDB** for the watermark store — apply the migration once: `dotnet ef database update --context WatermarkDbContext` (from `src/Extractor`).

## Testing

85 xUnit tests across both projects, all self-contained — no external SQL Server, Docker, or network access required to run them (EF Core `InMemory` provider substitutes for SQL Server; a stub `HttpMessageHandler` substitutes for the Dynamics API).

**`MockDynamicsApi.Tests`** (57 tests):
- `Services/` — `AccountService`/`OrderService` against an in-memory `AppDbContext`: paging/clamping, `modifiedSince` filtering, ordering, CRUD, `NotFoundException` branches, order→account referential integrity.
- `Extensions/` — entity→DTO mapping.
- `Middleware/` — `GlobalExceptionHandler` status code and `ProblemDetails` body assertions.
- `Controllers/` — controllers in isolation with mocked service interfaces (status codes, `CreatedAtAction` routing, service-call delegation).
- `Integration/` — `WebApplicationFactory<Program>` boots the real ASP.NET Core pipeline (routing, model validation, the actual exception-handling middleware, JSON serialization) with an in-memory `AppDbContext` swapped in. `Program.cs` skips its SqlServer registration under a `Testing` environment name specifically so this never has two EF Core providers competing in the same container.

**`Extractor.Tests`** (28 tests):
- `Services/ParquetSerializerTests` — round-trips serialized accounts/orders back through `ParquetReader` and asserts every field survives.
- `Services/DynamicsServiceTests` — pagination loop, field mapping, bearer-token attach/omit, request URI construction, against a stub `HttpMessageHandler`.
- `Services/WatermarkServiceTests` — get/set against an in-memory `WatermarkDbContext`.
- `Services/DynamicsAuthTokenProviderTests` — unauthenticated fallback when no Azure AD app registration is configured (the only branch testable without live Azure AD).
- `Services/ExtractionOrchestratorTests` — the core pipeline logic with all dependencies mocked, including a regression test for the watermark inclusive-boundary bug found during manual E2E testing (`SetWatermarkAsync` must be called with `maxModifiedOn.AddTicks(1)`, not the raw max).

Run everything:

```bash
dotnet test
```

## Getting started

```bash
dotnet restore
dotnet build
dotnet test
```

To run the API locally (from `src/MockDynamicsApi`):

```bash
dotnet ef database update   # applies migrations to whichever connection string is active
dotnet run
```

To run the Extractor locally (from `src/Extractor`, with the [local infrastructure](#local-infrastructure-dependencies) above already up):

```bash
dotnet ef database update --context WatermarkDbContext   # once, or after a migration change
dotnet run
```

Then visit `http://localhost:<port>/scalar/v1` for interactive API docs, or `/health` for the health check.
