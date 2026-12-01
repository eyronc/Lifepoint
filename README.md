# Lifepoint Medical Center

Telemedicine and clinic appointment system written in C# on .NET 10 (LTS): a Blazor Web App frontend, an ASP.NET Core Web API backend and a shared DTO/validation library.

## Solution layout

| Project | Responsibility |
|---|---|
| `src/Lifepoint.AppHost` | .NET Aspire orchestration: starts API + Web together with a dashboard (no containers) |
| `src/Lifepoint.Domain` | Entities, value objects (`TimeSlot`), domain events, enums. No dependencies |
| `src/Lifepoint.Application` | CQRS with MediatR, validation pipeline, service interfaces |
| `src/Lifepoint.Infrastructure` | EF Core + Npgsql, ASP.NET Core Identity, JWT, Data Protection (PHI encryption), audit interceptor, migrations |
| `src/Lifepoint.Api` | REST endpoints (`/api/auth/login`, `/api/auth/register`), JWT auth, `/health` |
| `src/Lifepoint.Web` | Blazor Web App: `/login`, cookie session, design tokens in `wwwroot/app.css` |
| `src/Lifepoint.Shared` | DTOs and FluentValidation validators, used by both Web and API |
| `tests/Lifepoint.UnitTests` | xUnit + NSubstitute + FluentAssertions |
| `tests/Lifepoint.IntegrationTests` | Against local PostgreSQL (throwaway database per run): double-booking constraints, encryption, audit |

Dependency direction: `Domain ← Application ← Infrastructure ← Api`, and `Shared ← Application, Web`. The Web project never talks to the database. It only calls the API.

## Prerequisites

- .NET SDK 10.0.x
- **PostgreSQL 17**, installed natively (no Docker). See "One-time database setup".
- **Windows Smart App Control must be off.** It blocks the unsigned `.dll` and `.exe` files every local build produces, with the message "An Application Control policy has blocked this file".

## Run it

### Only the login screen (no database needed)

```bash
dotnet run --project src/Lifepoint.Web --launch-profile http
```

Open http://localhost:5254/login. The page renders fully. Pressing LOGIN shows "We can't reach the Lifepoint server…" until the API is running.

### One-time database setup

1. Install PostgreSQL 17 (in an admin terminal; the installer asks for a password for the `postgres` user):
   ```bash
   winget install PostgreSQL.PostgreSQL.17
   ```
2. Store the connection string as a user secret. Don't put it in appsettings. The integration tests read this same secret.
   ```bash
   dotnet user-secrets set "ConnectionStrings:lifepointdb" "Host=localhost;Port=5432;Database=lifepoint;Username=postgres;Password=<yours>" --project src/Lifepoint.Api
   ```
   You don't need to create the `lifepoint` database. On its first start in Development, the API creates it, applies the migrations, and seeds the Patient, Doctor and Admin roles.

### Full stack, one command

```bash
dotnet run --project src/Lifepoint.AppHost
```

The Aspire dashboard opens at http://localhost:15100 and starts the API, then Web. Click the `web` endpoint.

### Full stack, two terminals

1. Run the API and the Web app:
   ```bash
   dotnet run --project src/Lifepoint.Api --launch-profile http   # http://localhost:5164
   dotnet run --project src/Lifepoint.Web --launch-profile http   # http://localhost:5254
   ```
2. Create a patient account, then sign in at `/login`. The register page isn't built yet, so call the API directly:
   ```bash
   curl -X POST http://localhost:5164/api/auth/register -H "Content-Type: application/json" \
     -d '{"fullName":"Test Patient","username":"patient1","email":"p1@example.com","dateOfBirth":"1990-01-01","password":"Str0ngPassword","confirmPassword":"Str0ngPassword"}'
   ```

### JWT signing key

In Development, the API generates a random key on every start, so tokens stop working after an API restart. Every other environment requires `Jwt:SigningKey`: a base64 string of at least 32 bytes, supplied through user-secrets or an environment variable.

## Database

- Migrations live in `src/Lifepoint.Infrastructure/Persistence/Migrations`. To add one:
  ```bash
  dotnet tool restore
  dotnet ef migrations add <Name> -p src/Lifepoint.Infrastructure -s src/Lifepoint.Api -o Persistence/Migrations
  ```
- **Double-booking protection** is enforced by PostgreSQL itself, using GiST exclusion constraints on `tstzrange("StartsAt","EndsAt",'[)')`, one per doctor (`EX_Appointments_Doctor_NoOverlap`) and one per patient (`EX_Appointments_Patient_NoOverlap`). Cancelled appointments don't count. A conflicting insert fails with SQLSTATE `23P01`. The constraints are added by raw SQL in `InitialCreate` and need the `btree_gist` extension, which the migration creates.
- **PHI encryption:** `Patients.MedicalHistoryEncrypted` is encrypted with ASP.NET Core Data Protection (purpose `Lifepoint.PHI.v1`). The keys are stored in the `DataProtectionKeys` table, so **back up that table together with the data**. Without the keys, the ciphertext can never be decrypted.
- **Audit trail:** every insert, update or delete of an `IAuditable` entity (patients, appointments, SOAP notes, prescriptions) writes a row to `AuditTrail` in the same transaction. The row records who made the change, what kind of change, which record, and the names of the changed fields (never their values). Auditing of reads is done in the query handlers, which are still to be built.

## Tests

```bash
dotnet test tests/Lifepoint.UnitTests
dotnet test tests/Lifepoint.IntegrationTests   # needs local PostgreSQL + the user secret above; creates and drops lifepoint_test_* databases
```

## Design system

The colours come from the Figma file "Lifepoint", frame "Lifepoint - Login", and live as CSS variables in `src/Lifepoint.Web/wwwroot/app.css`. New screens must use the `--lp-*` variables rather than hard-coded hex values.

| Token | Value | Use |
|---|---|---|
| `--lp-forest` | `#065F46` | Organic wave, headers, input borders |
| `--lp-ice` | `#E0F2FE` | Outer canvas |
| `--lp-mint` | `#D1FAE5` | Auth card, surfaces |
| `--lp-teal` | `#1CA4AC` | Brand type, LOGIN label, focus ring |
| `--lp-emerald` | `#10B981` | "Register" link, surface borders |
| `--lp-lime` | `#7AC143` | "MEDICAL CENTER" sub-brand and heartbeat accents. This one comes from the brand brief, because in Figma it's inside the logo image |
| `--lp-soft-shadow` | `#C2C9D6` at 40% | Button shadow |

The login layout follows the Figma frame (1642 × 1083.5): a 450px card, 343px logo, 300 × 44px inputs, a 46px button and a 16px radius.

### Exports needed from Figma

These two files in `src/Lifepoint.Web/wwwroot/images/` are placeholders. Overwrite them, keeping the same file names:

1. `lifepoint-logo.svg`: select the **Medical Logo** layer, then Export → **SVG**. If it's a raster image, export PNG at 2x and change the `src` in `Login.razor` and `MainLayout.razor` to `.png`.
2. `login-bg.svg`: select the **BG** frame (the two `Vector` children), then Export → **SVG**, with "Include 'id' attribute" off. In the exported file, add `preserveAspectRatio="xMidYMid slice"` to the root `<svg>` so the waves fill any screen size.
