# CARMS API

The backend of **CARMS — Children at Risk Management System**: an ASP.NET Core 10 Web API
that powers case management for children picked up during curfew operations by a municipal
social welfare office — from incident logging to the official quarterly reports the office
submits upward.

> Built for a real Philippine LGU; sanitized for public release (generic seed data).
> **Frontend:** [carms-frontend](https://github.com/Gabeeru/carms-frontend) — Vite + React 19 SPA. All data shown is fictional.

## What it does

- **Incident logging** — curfew apprehensions with location, barangay, apprehending unit;
  children attached per incident with individual dispositions; everything correctable
  after the fact (audit-logged updates)
- **Children registry & CAR cases** — per-child history, repeat-catch tracking, masked-in-reports
  flag; case files with status flow, progress notes, and services rendered
- **Quarterly reports** — the official CAR Cases Served matrix (barangay × age bracket × sex ×
  month) and Curfew Implementation report, each as JSON preview, styled Excel workbook, and
  **signature-ready PDF**
- **Dashboard aggregations, user management (4 roles), full master-data CRUD, and a complete
  audit trail**

## Decisions worth talking about

| Decision | Why |
|---|---|
| **Cookie auth + ASP.NET Identity, not JWT** | The SPA is always same-origin (dev proxy / prod rewrite) — httpOnly cookies stay simple; anti-forgery via a required custom request header |
| **EF `SaveChanges` audit interceptor** | Every create/update/delete on sensitive entities is logged with **field-level diffs**; viewing a child's profile is logged too (juvenile-justice confidentiality) |
| **Native Excel charts via raw OpenXML injection** | ClosedXML can't write charts — the export service saves the workbook, then injects `<c:barChart>` parts directly into the package XML, so staff get real, editable Excel charts |
| **QuestPDF signature copies** | The PDF mirrors the official matrix layout (landscape A4, 43 columns) with prepared-by/noted-by signature lines for printed sign-off |
| **Forward-only data discipline** | Age derives from birthdate when known, with a stored bracket as fallback; an explicit "18 and above" bracket plus API validation means no child can be saved unclassified |
| **Role-based write policy** | Fallback policy = authenticated; `Contributor` policy on all writes; Viewer is read-only |

## Layout

```
CARMS.Api            controllers, DTOs, Excel/PDF export services, boot composition
CARMS.Core           entities, enums, seed master data
CARMS.Infrastructure EF Core DbContext, migrations, Identity, audit interceptor
CARMS.Cli            database admin CLI (migrate / seed / create staff accounts)
CARMS.Tests          unit tests (report range math and label formatting)
```

## Running locally

Needs PostgreSQL 15+ and the .NET 10 SDK.

```bash
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=carms;Username=postgres;Password=<your-password>"
dotnet ef database update --project CARMS.Infrastructure --startup-project CARMS.Api
dotnet run --project CARMS.Api     # → http://localhost:5080
```

First boot applies migrations and seeds master data + a default admin
(`admin@carms.demo` / `ChangeMe123!` — override the password with a `Seed:AdminPassword`
user secret, and change it after first login).

OpenAPI document at `/openapi/v1.json` (Scalar UI in development).
