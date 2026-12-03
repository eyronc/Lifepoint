<div align="center">

<img src="src/Lifepoint.Web/wwwroot/images/lifepoint-logo.svg" alt="Lifepoint Medical Center" width="300">

**Telemedicine and clinic appointments in one system.**<br>
Patients book in-person or video visits, the front desk runs one shared calendar, and doctors write notes and issue official prescriptions.

<p>
<a href="https://github.com/eyronc/Lifepoint/actions/workflows/ci.yml?query=branch%3Amain"><img alt="CI" src="https://img.shields.io/github/actions/workflow/status/eyronc/Lifepoint/ci.yml?branch=main&event=push&style=for-the-badge&logo=githubactions&logoColor=white&label=CI&labelColor=065F46"></a>
<a href="https://github.com/eyronc/Lifepoint/actions/workflows/dependency-scan.yml?query=branch%3Amain"><img alt="Dependency scan" src="https://img.shields.io/github/actions/workflow/status/eyronc/Lifepoint/dependency-scan.yml?branch=main&event=push&style=for-the-badge&logo=dependabot&logoColor=white&label=dependencies&labelColor=065F46"></a>
</p>

<p>
<a href="https://dotnet.microsoft.com/"><img alt=".NET 10" src="https://img.shields.io/badge/.NET_10_LTS-512BD4?style=for-the-badge&logo=dotnet&logoColor=white"></a>
<a href="https://learn.microsoft.com/aspnet/core/blazor/"><img alt="Blazor" src="https://img.shields.io/badge/Blazor-5C2D91?style=for-the-badge&logo=blazor&logoColor=white"></a>
<a href="https://www.postgresql.org/"><img alt="PostgreSQL 17" src="https://img.shields.io/badge/PostgreSQL_17-336791?style=for-the-badge&logo=postgresql&logoColor=white"></a>
<a href="#video-visits"><img alt="WebRTC video visits" src="https://img.shields.io/badge/WebRTC_video-333333?style=for-the-badge&logo=webrtc&logoColor=white"></a>
<a href="#deploy"><img alt="Docker ready" src="https://img.shields.io/badge/Docker_ready-2496ED?style=for-the-badge&logo=docker&logoColor=white"></a>
</p>

<p>
<a href="#what-it-does"><img alt="Features" src="https://img.shields.io/badge/Features-1CA4AC?style=for-the-badge"></a>
<a href="#screens"><img alt="Screens" src="https://img.shields.io/badge/Screens-1CA4AC?style=for-the-badge"></a>
<a href="#run-it"><img alt="Run it" src="https://img.shields.io/badge/Run_it-1CA4AC?style=for-the-badge"></a>
<a href="#security"><img alt="Security" src="https://img.shields.io/badge/Security-1CA4AC?style=for-the-badge"></a>
<a href="#deploy"><img alt="Deploy" src="https://img.shields.io/badge/Deploy-1CA4AC?style=for-the-badge"></a>
<a href="#tests"><img alt="Tests" src="https://img.shields.io/badge/Tests-1CA4AC?style=for-the-badge"></a>
</p>

</div>

<br>

![Lifepoint landing page](docs/screenshots/landing-desktop.png)

Built in C# on .NET 10 (LTS): a Blazor Web App frontend, an ASP.NET Core Web API backend and a shared DTO/validation library, in a Clean Architecture layout.

## What it does

Lifepoint Medical Center is an all-in-one website for a hospital network. Patients use the same screens to book an in-person hospital visit or an online video checkup.

- **One way to book either visit.** Patients pick a doctor by specialty and an open time slot, then choose an in-clinic visit or a video consultation.
- **Waiting is handled either way.** For an in-person visit, the patient's spot is already saved when they reach the hospital lobby. For a video visit, they enter a virtual waiting room that tells the doctor they're ready.
- **Prescriptions after any visit.** Whether the checkup happened in a clinic room or on a video call, the doctor records the notes and medicine, and the patient downloads an official prescription from the website.
- **One shared hospital schedule.** Online bookings and front-desk bookings use the same calendar, so a doctor is never double-booked, even when one patient books from home while another walks into the lobby.

## Screens

| Route | Page | Status |
|---|---|---|
| `/` | Public landing page: services, how it works, the three portals | Frontend done |
| `/login` | Sign in (username + password) | Working end to end once the API and database run |
| `/register` | Patient self-registration | Working end to end once the API and database run |
| `/forgot-password` | Password reset request | Design only. The API has no reset-email endpoint yet, so the page says so instead of pretending a link was sent |
| `/dashboard` | Signed-in landing (requires login) with a tile for every tool the user's roles can open | Working |
| `/book` | Patient only: specialty, then doctor, then day (14 days ahead), then time, then **at the clinic or video call**, one flow for both | Working end to end |
| `/appointments` | Patient only: upcoming and past visits, cancel before the visit starts, and for completed visits the doctor's plan, the prescription and the **official PDF** | Working end to end |
| `/profile` | Patient only: name, date of birth, phone and medical history (encrypted at rest) | Working end to end |
| `/frontdesk` | Staff and Admin: the shared live calendar for one day across every doctor (refreshes every 30 s): online and desk bookings together, open slots to book, leave, check-in, no-show, cancel, and **urgent walk-ins** fitted into the earliest free slot today | Working end to end |
| `/frontdesk/patients` · `/frontdesk/patients/{id}` | Staff and Admin: search patients (name, phone, username, email), register walk-ins who have no online account, edit details and medical history, see visit history, book for them | Working end to end |
| `/admin/doctors` | Admin only: list, search (name, license, specialty), filter by specialty, add, edit, deactivate/reactivate doctors. Adding a doctor creates their Doctor sign-in account; deactivating locks it | Working end to end |
| `/admin/specialties` | Admin only: list, search, add, rename, deactivate/reactivate specialties. An inactive specialty stays on existing doctors but can't be given to new ones | Working end to end |
| `/admin/doctors/{id}/schedule` | Admin only: a doctor's weekly hours (several rows per day allowed, any slot length), whole-day leave, and the next 7 days of open slots. Adding leave reports how many booked visits fall inside it | Working end to end |
| `/doctor` | Doctor only: the day's visits in time order, with patients who have checked in or joined the video waiting room shown as **waiting** (refreshes every 15 s) | Working end to end |
| `/doctor/visits/{id}` | Doctor only: patient chart (age, phone, medical history, earlier visits' assessment and plan), start the visit, SOAP notes, prescription editor, complete, download the PDF | Working end to end |
| `/doctor/schedule` | Doctor only: their own weekly hours, leave and open slots (read-only) | Working end to end |
| `/admin/staff` | Admin only: list, search, add, edit, deactivate/reactivate front-desk (Staff) accounts | Working end to end |

All pages are responsive (phone, tablet, laptop, large monitor) and animate in on navigation; animations are off for users who ask their OS for reduced motion.

### Figma design vs. build

| Figma: "Lifepoint - Login" frame (1642 × 1084) | Built: `/login` (1440 × 900 screenshot) |
|---|---|
| ![Figma login frame](docs/design/lifepoint-login.png) | ![Login page](docs/screenshots/login-desktop.png) |

### Screenshots

| Register | Forgot password | Forgot password (submitted) |
|---|---|---|
| ![Register](docs/screenshots/register-desktop.png) | ![Forgot password](docs/screenshots/forgot-password-desktop.png) | ![Forgot password submitted](docs/screenshots/forgot-password-submitted.png) |

| Admin: doctors | Admin: add a doctor | Admin: specialties |
|---|---|---|
| ![Admin doctors list](docs/screenshots/admin-doctors-desktop.png) | ![Add doctor form](docs/screenshots/admin-doctors-add-desktop.png) | ![Admin specialties list](docs/screenshots/admin-specialties-desktop.png) |

| Admin: doctors (phone) | Admin: specialties (phone) |
|---|---|
| <img src="docs/screenshots/admin-doctors-mobile.png" alt="Admin doctors on a phone" width="260"> | <img src="docs/screenshots/admin-specialties-mobile.png" alt="Admin specialties on a phone" width="260"> |

| Landing (phone) | Login (phone) | Register (phone) |
|---|---|---|
| <img src="docs/screenshots/landing-mobile.png" alt="Landing on a phone" width="260"> | <img src="docs/screenshots/login-mobile.png" alt="Login on a phone" width="260"> | <img src="docs/screenshots/register-mobile.png" alt="Register on a phone" width="260"> |

#### Patient

| Book a visit | My appointments: visit summary and prescription | Official PDF prescription |
|---|---|---|
| ![Booking: specialty, doctor, day and time, visit type](docs/screenshots/patient-book-desktop.png) | ![Past visit with the doctor's plan and prescription](docs/screenshots/patient-appointments-desktop.png) | ![Official prescription PDF](docs/screenshots/prescription-pdf-desktop.png) |

| My profile | Video visit: waiting room |
|---|---|
| ![Patient profile with encrypted medical history](docs/screenshots/patient-profile-desktop.png) | ![Patient in the online waiting room](docs/screenshots/video-patient-waiting.png) |

#### Front desk (Staff)

| Shared live calendar | Patient records | Patient record |
|---|---|---|
| ![One calendar across every doctor, with check-in](docs/screenshots/frontdesk-calendar-desktop.png) | ![Patient search, online and walk-in](docs/screenshots/frontdesk-patients-desktop.png) | ![Patient details, medical history and visits](docs/screenshots/frontdesk-patient-record-desktop.png) |

#### Doctor

| My day | Visit: chart, SOAP notes, prescription | Video visit in progress |
|---|---|---|
| ![The doctor's queue for today](docs/screenshots/doctor-day-desktop.png) | ![Consultation page with SOAP notes and prescription](docs/screenshots/doctor-visit-desktop.png) | ![Doctor in a video call](docs/screenshots/video-doctor-in-call.png) |

#### Admin

| Staff accounts | Doctor schedule: weekly hours, leave, open slots |
|---|---|
| ![Front-desk staff accounts](docs/screenshots/admin-staff-desktop.png) | ![Doctor schedule editor](docs/screenshots/admin-doctor-schedule-desktop.png) |

Screenshots are taken with headless Chrome against `dotnet run --project src/Lifepoint.Web --launch-profile http` (desktop 1440 × 900, phone 390 × 844). Retake them after visual changes.

## Solution layout

| Project | Responsibility |
|---|---|
| `src/Lifepoint.AppHost` | .NET Aspire orchestration: starts API + Web together with a dashboard (no containers) |
| `src/Lifepoint.Domain` | Entities, value objects (`TimeSlot`), domain events, enums. No dependencies |
| `src/Lifepoint.Application` | CQRS with MediatR, validation pipeline, service interfaces |
| `src/Lifepoint.Infrastructure` | EF Core + Npgsql, ASP.NET Core Identity, JWT, Data Protection (PHI encryption), audit interceptor, migrations |
| `src/Lifepoint.Api` | REST endpoints (`/api/auth/*`, `/api/admin/doctors`, `/api/admin/specialties`), JWT auth with role checks, `/health` |
| `src/Lifepoint.Web` | Blazor Web App: `/` landing, `/login`, `/register`, `/forgot-password`, `/dashboard`, `/admin/*`, cookie session, design tokens in `wwwroot/app.css`, shared auth-card styles in `wwwroot/css/auth.css`, admin styles in `wwwroot/css/admin.css` |
| `src/Lifepoint.Shared` | DTOs and FluentValidation validators, used by both Web and API |
| `tests/Lifepoint.UnitTests` | xUnit + NSubstitute + FluentAssertions |
| `tests/Lifepoint.IntegrationTests` | Against local PostgreSQL (throwaway database per run): double-booking constraints, encryption, audit, admin doctors/specialties through the real MediatR + Identity stack |

Dependency direction: `Domain ← Application ← Infrastructure ← Api`, and `Shared ← Application, Web`. The Web project never talks to the database. It only calls the API.

## Prerequisites

- .NET SDK 10.0.x
- **PostgreSQL 17**, installed natively. Local development doesn't need Docker; only the production template in `deploy/` does. See "One-time database setup".
- **Windows Smart App Control must be off.** It blocks the unsigned `.dll` and `.exe` files every local build produces, with the message "An Application Control policy has blocked this file".

## Run it

### Frontend only (no database needed)

```bash
dotnet run --project src/Lifepoint.Web --launch-profile http
```

Open http://localhost:5254. Every page renders fully. Submitting the login or register form shows "We can't reach the Lifepoint server…" until the API is running.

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

### Admin account (Development)

There is no public way to create an Admin. In Development the API creates one on startup from user-secrets, if it doesn't exist yet (it never changes an existing account's password):

```bash
dotnet user-secrets set "SeedAdmin:Username" "admin" --project src/Lifepoint.Api
dotnet user-secrets set "SeedAdmin:Password" "<at least 10 chars, upper + lower + digit>" --project src/Lifepoint.Api
dotnet user-secrets set "SeedAdmin:Email" "you@example.com" --project src/Lifepoint.Api   # optional
```

Sign in at `/login` with that account to reach `/admin/doctors` and `/admin/specialties`.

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
2. Create a patient account at http://localhost:5254/register, then sign in at `/login`. Or call the API directly:
   ```bash
   curl -X POST http://localhost:5164/api/auth/register -H "Content-Type: application/json" \
     -d '{"fullName":"Test Patient","username":"patient1","email":"p1@example.com","dateOfBirth":"1990-01-01","password":"Str0ngPassword","confirmPassword":"Str0ngPassword"}'
   ```

### Clinic time zone

Working hours, leave days and every time on screen use the clinic's wall clock, set with `Clinic:TimeZone` (an IANA id, default `Asia/Manila`) in the API and the Web app's configuration. The database stores UTC.

### Video visits

From 15 minutes before a video visit until its slot ends, the patient's `/appointments` shows **I'm ready: join the waiting room**. That checks them in online (`POST api/patient/appointments/{id}/ready`, the same `Appointment.CheckIn` the front desk uses) and opens `/visits/{id}/call`. The doctor sees "in the online waiting room" on the visit page, and **Start visit** opens the call above the SOAP notes. Completing the visit ends the call for both sides.

How it works:

- **Media is peer to peer (WebRTC).** Audio and video go browser to browser; the server never sees them.
- **Signalling rides on the Blazor circuits.** `VideoRoomBroker` (a singleton in the Web app) holds one room per visit, with at most one patient and one doctor. It relays offers, answers and ICE candidates between the two circuits. It accepts only those three message kinds, caps each at 64 KB, and ignores anyone who isn't currently in the room. A second tab of the same person takes over the first. Pages join a room only after the API has returned the visit as the user's own.
- **Camera blocked?** The call still works one way, and the page says how to allow the camera. Browsers only allow the camera on `https` or `localhost`.

Before going to production:

1. **TURN server.** With no ICE servers configured (the default), calls connect only when both browsers can reach each other directly: the same machine or network. Across the internet, many networks need a relay. Run a TURN server such as [coturn](https://github.com/coturn/coturn) and list it in the Web app's configuration:
   ```json
   "Video": {
     "IceServers": [
       { "Urls": [ "stun:turn.example.com:3478" ] },
       { "Urls": [ "turn:turn.example.com:3478", "turns:turn.example.com:5349" ], "Username": "<user>", "Credential": "<secret>" }
     ]
   }
   ```
   Whatever is configured is sent to the browser, so use short-lived TURN credentials (coturn's `use-auth-secret` REST scheme) rather than a long-lived password.
2. **One Web instance, or a backplane.** The rooms live in the Web app's memory, so both participants must be connected to the same instance. Before scaling out, put a shared backplane (for example Redis pub/sub) behind `VideoRoomBroker`, or route each visit to the same instance with sticky sessions.

### JWT signing key

In Development, the API generates a random key on every start, so tokens stop working after an API restart. Every other environment requires `Jwt:SigningKey`: a base64 string of at least 32 bytes, supplied through user-secrets or an environment variable.

## Database

- Migrations live in `src/Lifepoint.Infrastructure/Persistence/Migrations`. To add one:
  ```bash
  dotnet tool restore
  dotnet ef migrations add <Name> -p src/Lifepoint.Infrastructure -s src/Lifepoint.Api -o Persistence/Migrations
  ```
- **Every booking path goes through `AppointmentBooker`**: the time must be a slot the doctor offers right now (the same `SlotCalculator` as the availability endpoint). Two requests racing for one slot are settled by the database below.
- **Double-booking protection** is enforced by PostgreSQL itself, using GiST exclusion constraints on `tstzrange("StartsAt","EndsAt",'[)')`, one per doctor (`EX_Appointments_Doctor_NoOverlap`) and one per patient (`EX_Appointments_Patient_NoOverlap`). Cancelled appointments don't count. A conflicting insert fails with SQLSTATE `23P01`, which `LifepointDbContext` turns into `SlotTakenException` (HTTP 409). The constraints are added by raw SQL in `InitialCreate` and need the `btree_gist` extension, which the migration creates.
- **Walk-in patients** have a record (`Patients.UserId` is null) but no online account.
- **PHI encryption:** `Patients.MedicalHistoryEncrypted` is encrypted with ASP.NET Core Data Protection (purpose `Lifepoint.PHI.v1`). The keys are stored in the `DataProtectionKeys` table, so **back up that table together with the data**. Without the keys, the ciphertext can never be decrypted.
- **Prescription PDFs** are rendered by [QuestPDF](https://www.questpdf.com) under its Community license, which is free for individuals and for organisations with under USD 1M annual revenue. A larger clinic needs a QuestPDF commercial license. The Web app serves them at `/files/prescriptions/{appointmentId}`, fetching from the API with the signed-in user's token.
- **Audit trail:** every insert, update or delete of an `IAuditable` entity (patients, appointments, SOAP notes, prescriptions) writes a row to `AuditTrail` in the same transaction. The row records who made the change, what kind of change, which record, and the names of the changed fields (never their values). Reads by clinic staff are logged too (`Action = Read`, with the names of the fields shown): a doctor opening a chart, the front desk opening a patient record, and a doctor printing a prescription (`PhiReadAudit`). A patient reading their own data is not logged.

## Roles

| Role | Who | Gets an account by |
|---|---|---|
| `Patient` | People booking visits | Registering at `/register` |
| `Doctor` | Clinicians | An Admin adding them at `/admin/doctors` |
| `Staff` | Front desk: walk-ins, check-in, the shared calendar, patient records | An Admin adding them at `/admin/staff` |
| `Admin` | Clinic administrators: doctors, specialties, staff. Can also do everything Staff can | The `SeedAdmin` user-secret (Development) |

The top bar and the dashboard show each user only the tools their roles allow; both read one list, `PortalLinks` in `src/Lifepoint.Web/Components/Layout`.

## Security

| Protection | Where | Details |
|---|---|---|
| Passwords | API (ASP.NET Core Identity) | At least 10 characters with upper, lower and a digit. 5 wrong passwords lock the account for 15 minutes. |
| Sign-in rate limit | Web | `POST /login`, `/register`, `/forgot-password`: 10 per minute per browser IP (`RateLimiting:SignInPerMinute`). The 11th gets HTTP 429. |
| Sign-in rate limit | API | `api/auth/*`: 20 per minute per browser IP (`RateLimiting:AuthPerMinute`). The Web app forwards the browser's IP with its sign-in calls; the API believes `X-Forwarded-For` only from loopback or networks in `ForwardedHeaders:KnownNetworks`, so callers can't spoof it. |
| Session revocation | API | Tokens carry the account's security stamp. Every request checks that the account still exists, isn't deactivated, and has the same stamp (`SessionValidator`). Deactivating a doctor or staff member cuts them off at once, not when their token expires. |
| Per-record access | API handlers | Patients reach only their own visits; doctors only their own patients' visits. Anything else is reported as not found, so its existence isn't revealed. |
| Content Security Policy | Web | Scripts only from the site itself (no inline script), styles from the site and Google Fonts, no plugins, no framing, forms post only to the site. The camera and microphone are allowed for this site only (`Permissions-Policy`), for video visits. |
| Other headers | Web and API | No `Server` header. `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, a referrer policy, and `Cache-Control: no-store` on pages and API responses, so health data isn't cached. The API's CSP allows nothing (`default-src 'none'`). HSTS and the HTTPS redirect are on outside Development. |
| PHI at rest | Database | Medical history is encrypted (see [Database](#database)); every change, and every staff read, is in `AuditTrail`. |
| Dependencies | GitHub Actions | `.github/workflows/dependency-scan.yml` fails on any NuGet package, direct or transitive, with a known vulnerability. It runs on pushes and PRs to `main` and every Monday. Locally: `dotnet list Lifepoint.sln package --vulnerable --include-transitive`. |

When the CSP blocks something, the browser console names the directive. Inline `<script>` blocks are deliberately not allowed: put scripts in `wwwroot/js`.

## Admin API

Every route needs a JWT with the `Admin` role (`401` without a token, `403` for other roles). Business-rule failures return `400` with a validation problem; unknown ids return `404`.

| Method and route | Does |
|---|---|
| `GET /api/admin/specialties?search=&includeInactive=` | List specialties by name, with each one's doctor count |
| `POST /api/admin/specialties` | Add (`{ "name" }`). Names are unique ignoring case |
| `PUT /api/admin/specialties/{id}` | Rename |
| `POST /api/admin/specialties/{id}/deactivate` · `/reactivate` | An inactive specialty can't be given to new doctors; existing doctors keep it |
| `GET /api/admin/doctors?search=&specialtyId=&includeInactive=&page=&pageSize=` | Paged list (default 10, max 100). `search` matches name, license number or specialty, ignoring case |
| `GET /api/admin/doctors/{id}` | One doctor |
| `POST /api/admin/doctors` | Creates the doctor profile and a Doctor sign-in account in one transaction. License numbers are unique ignoring case |
| `PUT /api/admin/doctors/{id}` | Edit name, email, specialty, license (not username or password) |
| `POST /api/admin/doctors/{id}/deactivate` · `/reactivate` | Deactivating locks the doctor's account indefinitely, so they can't sign in; reactivating unlocks it |
| `GET /api/admin/doctors/{id}/schedule` | Weekly hours and upcoming leave |
| `PUT /api/admin/doctors/{id}/schedule/weekly` | Replace the whole week (`{ "hours": [{ "day", "start", "end", "slotMinutes" }] }`). Rows on one day may not overlap; an empty list means no bookings |
| `POST /api/admin/doctors/{id}/leave` | Whole days off (`{ "from", "to", "reason" }`, inclusive, clinic dates). Returns the leave and how many booked visits it affects |
| `DELETE /api/admin/doctors/{id}/leave/{leaveId}` | Remove leave |
| `GET /api/admin/staff?search=&includeInactive=&page=&pageSize=` | Paged list of Staff accounts. `search` matches name, username or email |
| `POST /api/admin/staff` | Create a Staff account |
| `PUT /api/admin/staff/{id}` | Edit name and email |
| `POST /api/admin/staff/{id}/deactivate` · `/reactivate` | Lock or unlock the account. Ids outside the Staff role return 404, so these routes can't touch doctors, patients or admins |

Other signed-in endpoints:

| Method and route | Who | Does |
|---|---|---|
| `GET /api/doctors/{id}/availability?from=&days=` | Any signed-in user | Open slots per clinic day (1 to 31 days, default 7) for an active doctor: weekly hours minus past times, leave and booked visits |
| `GET /api/doctor/schedule` | Doctor | Their own weekly hours and leave |
| `GET /api/doctor/day?date=` | Doctor | Their visits on one clinic day |
| `GET /api/doctor/appointments/{id}` | Doctor | The consultation: visit, patient chart, notes, prescription, earlier visits. Another doctor's visit returns 404 |
| `POST /api/doctor/appointments/{id}/start` | Doctor | Only after the patient checked in (clinic) or joined the waiting room (video) |
| `PUT /api/doctor/appointments/{id}/note` · `PUT .../prescription` | Doctor | SOAP note; prescription items (replaced as a set, max 20; empty removes it). Only while the visit is in progress |
| `POST /api/doctor/appointments/{id}/complete` | Doctor | Needs an assessment and a plan; notes and prescription become final and the prescription is issued |
| `GET /api/doctor/appointments/{id}/prescription.pdf` · `GET /api/patient/appointments/{id}/prescription.pdf` | That visit's doctor or patient | The official PDF, completed visits only; anyone else gets 404 |
| `GET /api/patient/appointments/{id}/summary` | Patient | Plan and prescription once the visit is completed (nothing before) |
| `GET /api/catalog/specialties` · `/api/catalog/doctors?specialtyId=&search=` | Any signed-in user | What can be booked: active specialties with active doctors, and active doctors |
| `GET` / `PUT /api/patient/profile` | Patient | Their profile; saving also updates the account's display name |
| `GET /api/patient/appointments?scope=Upcoming\|Past` · `GET /api/patient/appointments/{id}` | Patient | Their own visits only (another patient's id returns 404) |
| `POST /api/patient/appointments` | Patient | Book `{ "doctorId", "startsAt", "type": "InClinic"\|"Telemedicine", "reason" }`. The time must be an open slot right now, at most 60 days ahead. **409** when it was just taken or the patient already has a visit then |
| `POST /api/patient/appointments/{id}/cancel` | Patient | Cancel before the visit starts; the slot opens again |
| `GET /api/frontdesk/calendar?date=` | Staff, Admin | One clinic day: each active doctor's visits, open slots and leave |
| `GET /api/frontdesk/patients?search=&page=` · `GET /api/frontdesk/patients/{id}` | Staff, Admin | Patient search and full record (details, medical history, visits) |
| `POST /api/frontdesk/patients` · `PUT /api/frontdesk/patients/{id}` | Staff, Admin | Register a walk-in (no online account) or edit any patient |
| `POST /api/frontdesk/appointments` | Staff, Admin | Book an open slot for a patient (same rules and 409s as online booking) |
| `POST /api/frontdesk/appointments/urgent` | Staff, Admin | Earliest open slot today with a doctor, a specialty, or anyone; the patient is checked in at once |
| `POST /api/frontdesk/appointments/{id}/check-in` · `/cancel` · `/no-show` | Staff, Admin | Check-in only on the visit day; no-show only after the slot ends |

Enums travel as their names in JSON (`"Telemedicine"`, `"CheckedIn"`).

A token issued before a deactivation stays valid until it expires (`Jwt:LifetimeMinutes`), because API tokens aren't checked against the account on each request.

## Tests

```bash
dotnet test tests/Lifepoint.UnitTests
dotnet test tests/Lifepoint.IntegrationTests   # needs local PostgreSQL + the user secret above; creates and drops lifepoint_test_* databases
```

CI (`.github/workflows/ci.yml`) runs both suites against a PostgreSQL 17 service on every pull request, then builds the Docker images and boots the production stack.

## Deploy

The app isn't hosted anywhere, but it is ready to be. `deploy/compose.yaml` runs PostgreSQL, the API, the Web app and Caddy (automatic HTTPS) on one Docker host, with settings from `deploy/.env`. Copy `deploy/env.example` to make that file; only the template is committed:

```bash
cp deploy/env.example deploy/.env   # fill in the values
docker compose -f deploy/compose.yaml --env-file deploy/.env up -d --build
```

[docs/deploy.md](docs/deploy.md) covers first start, updates, backups (including the encryption keys), every setting, video's TURN server, and what changes when scaling past one host.

## Design system

The colours come from the Figma file "Lifepoint" (frames "Lifepoint - Login" and "Register"; the landing and forgot-password pages reuse the same palette) and live as CSS variables in `src/Lifepoint.Web/wwwroot/app.css`. New screens must use the `--lp-*` variables rather than hard-coded hex values. The exported login frame is kept at `docs/design/lifepoint-login.png` for side-by-side checks.

| Token | Value | Use |
|---|---|---|
| `--lp-forest` | `#065F46` | Organic wave, headers, input borders |
| `--lp-ice` | `#E0F2FE` | Outer canvas |
| `--lp-mint` | `#D1FAE5` | Auth card, surfaces |
| `--lp-teal` | `#1CA4AC` | Brand type, LOGIN label, focus ring |
| `--lp-emerald` | `#10B981` | "Register" link, surface borders |
| `--lp-jade` | `#3EB68A` | Register page welcome panel |
| `--lp-lime` | `#7AC143` | "MEDICAL CENTER" sub-brand and heartbeat accents. This one comes from the brand brief, because in Figma it's inside the logo image |
| `--lp-soft-shadow` | `#C2C9D6` at 40% | Auth card border |
| `--lp-font` | Work Sans | All text (links, buttons, headings) |
| `--lp-font-input` | Inter (Light 300, 14px on login) | Input placeholders and values |
| `--lp-radius` | `25px` | Auth card corners |

The login layout follows the Figma frame (1642 × 1083.5): a 450 × 584px card, a 343px-wide logo (the artwork inside Figma's 419px logo frame), 300 × 45px inputs with 1px black borders and 4px corners, a 45px button, and 20 / 43 / 11 / 34px vertical gaps.

### Images

- `wwwroot/images/lifepoint-logo.svg` is the vector logo from the Canva "Lifepoint" design (File > Download > PDF Print), converted to SVG with the text as outlines, the green page background removed, and the view box cropped to the artwork. It is sharp at any size and works on every background. To update it, export the Canva design as PDF Print again and repeat the conversion.
- `wwwroot/images/login-wave-left.svg` and `login-wave-right.svg` are the Figma "Left Vector" and "Right Vector" layers. The login page pins them to the bottom-left and top-right corners at 52.74% x 66.64% of the viewport (their share of the 1642 x 1083.5 frame), stretched with `preserveAspectRatio="none"`, so the composition matches Figma on any screen shape.
