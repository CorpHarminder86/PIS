# Kapoor PIS — Modernized Solution (.NET 10)

Modernized rebuild of the Kapoor Industries HR/Payroll Information System:
the legacy **ASMX web services** become an **ASP.NET Core REST API** and the
legacy **ASP.NET Web Forms** UI becomes a **Blazor (Server)** app, themed with
**MudBlazor** in Merino branding.

> **Current state (2026-06-11):** builds green on .NET SDK 10.0.101 and runs
> against UAT (`10.10.29.12 / PIS_KapoorUAT`, password via user-secrets).
>
> - **Phase 0 ✅** — foundation, JWT auth, Country vertical slice verified in browser.
> - **Auth ✅** — real `ED_System_Login_WithoutPassword` login (legacy AES creds
>   replicated in `KapoorPis.Data/Auth/LegacyCrypto.cs`), PageAccess/SubPageAccess
>   loaded from `ED_System_UserWiseModule_All` / `ED_System_ModuleGroup_All` into JWT claims.
> - **Phase 1 ✅** — `tools/KapoorPis.CodeGen` (Roslyn catalog: 1,760 methods / 472 SPs →
>   `db/method-catalog.json`; read-only schema harvest → `db/schema-harvest/`) generated
>   **47 master slices** (DTO → repo → service → controller → typed client → Blazor page+dialog)
>   into `src/*/Generated/`, all verified against UAT.
> - **Phase 4 ✅** — PF/ESI/LWF calculators ported byte-identically to `KapoorPis.Calc`
>   (`StatutoryCalculator` + `ICalcSpGateway`), 12 characterization tests green;
>   `/api/payroll/statutory/{kind}` endpoint.
> - **Phase 5 ✅ (core)** — 121 legacy `.rdlc` deployed unchanged; rendering via
>   ReportViewerCore.NETCore proven (`/api/reports/absenteeism` → real PDF); `/reports`
>   Blazor page lists definitions + downloads the proof report. Remaining work:
>   per-report parameter forms + PDF visual-diff gate.
> - **Phases 2/3/6 (first slices)** — `IFileStore` (+ local-disk impl), employee
>   detail/attendance endpoints, `/api/mobile/*` self-service endpoints (dynamic-row
>   fallback shape per plan). Remaining: full Employee module, Excel imports,
>   approval workflows, the other ~44 mobile methods.
> - **Phase 7 (seams)** — FRS / biometric / WhatsApp / CRPService interfaces with
>   mock implementations registered; live clients pending contracts + secret rotation.
>
> Regenerate masters anytime: `dotnet run --project tools/KapoorPis.CodeGen -- all`
> (`KP_CONN` env var = read-only-capable connection string).

## Guiding principle: stored procedures are FROZEN
The REST API calls the **existing SQL Server stored procedures unchanged** via
Dapper and returns their result sets. No SP is edited; none are added.

## Architecture

```
KapoorPis.Blazor  ──HTTP──▶  KapoorPis.Api
  (MudBlazor, Server)          (REST, JWT, OpenAPI)
        │                            │
   KapoorPis.Client            KapoorPis.Application ──▶ KapoorPis.Calc  (PF/ESI/LWF, formulas)
   (typed HttpClients)              │
                              KapoorPis.Data (Dapper) ──▶ existing Stored Procedures
                                   │
                              KapoorPis.Reporting (RDLC → PDF, Phase 5)

  All projects reference KapoorPis.Domain (DTOs/contracts). Dependencies point inward.
```

| Project | Responsibility |
|---|---|
| `KapoorPis.Domain` | DTOs, request/response records, shared contracts. No deps. |
| `KapoorPis.Calc` | PF/ESI/LWF calculators + formula engine (ported in Phase 4). |
| `KapoorPis.Data` | Dapper. `ISpExecutor`, connection factory, SP repositories. |
| `KapoorPis.Application` | Services/use-cases, validation, `IUserContext`. |
| `KapoorPis.Reporting` | RDLC → PDF/XLSX via `Microsoft.Reporting.NETCore` (Phase 5). |
| `KapoorPis.Api` | REST endpoints, JWT auth, OpenAPI/Swagger. |
| `KapoorPis.Client` | Typed `HttpClient`s the Blazor app calls. |
| `KapoorPis.Blazor` | Blazor Server UI (MudBlazor, Merino theme). |
| `tools/KapoorPis.CodeGen` | Roslyn + DB-schema generator (the migration crux — stub). |
| `tests/KapoorPis.Calc.Tests` | Sample test project (parity/calc tests grow here). |

## Build & run (locally, with the .NET 10 SDK)

```bash
cd KapoorPis
dotnet restore
dotnet build

# Terminal 1 — API (https://localhost:7080, Swagger at /swagger)
dotnet run --project src/KapoorPis.Api

# Terminal 2 — Blazor UI (https://localhost:7180)
dotnet run --project src/KapoorPis.Blazor
```

The Blazor app reads the API base URL from `Api:BaseUrl` in
`src/KapoorPis.Blazor/appsettings.json`.

**First run:**
- Trust the local HTTPS dev cert once: `dotnet dev-certs https --trust`.
- Browse to the Blazor app (https://localhost:7180) → you'll be redirected to
  **/login**. The login is a **development stub** (`AuthRepository`) that accepts
  **any non-empty username/password** and issues a real JWT, so you can exercise
  the full slice. Wiring the real (frozen) login SP is the first Phase-1 task.
- The Country grid calls `GET /api/masters/countries`, which runs the existing
  `ED_Master_Country_All` stored procedure against the configured database.

## Configuration & secrets

**No real credentials are committed.** `appsettings.Development.json` ships a
**placeholder** password (`__SET_VIA_USER_SECRETS__`). Set the real connection
string locally via user-secrets (one time, stored outside the repo):

```bash
cd src/KapoorPis.Api
dotnet user-secrets set "ConnectionStrings:HRService" "Data Source=10.10.29.12;Initial Catalog=PIS_KapoorUAT;User ID=sa;Password=<YOUR_PASSWORD>;Encrypt=True;TrustServerCertificate=True;Application Name=KapoorPis.Api"
```

- The connection-string **name stays `HRService`** (same as the legacy code).
- The dev `Jwt:Key` in `appsettings.Development.json` is a throwaway signing key
  for local use only — replace it from a secret store for real environments.
- **Security:** the legacy `web.config` already contains the live `sa` password
  in git history — **rotate that credential** and move all secrets to
  user-secrets / environment variables / Key Vault before any shared environment.

## The vertical slice (template to clone)
`Country` master flows through every layer:
`ED_Master_Country_All` (SP) → `CountryRepository` → `CountryService` →
`CountriesController` (`/api/masters/countries`) → `CountryApiClient` →
`Components/Pages/Masters/Countries.razor` (MudBlazor data grid + add/edit).
Phase 1 generates the remaining masters from this same shape.
