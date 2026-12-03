# Deploying Lifepoint

Lifepoint is ready to run on any host that has Docker. It isn't hosted anywhere yet. This guide covers the
single-host setup in `deploy/` and what to change before real patients use it.

## What runs

```
browser ──HTTPS──▶ caddy (80/443) ──▶ web (Blazor, :8080) ──▶ api (:8080) ──▶ db (PostgreSQL 17)
```

| Service | Image | Published | Notes |
|---|---|---|---|
| `caddy` | `caddy:2` | 80, 443 | HTTPS with automatic Let's Encrypt certificates. Forwards to `web`. |
| `web` | `src/Lifepoint.Web/Dockerfile` | no | Sign-in cookie keys in the `web-keys` volume. |
| `api` | `src/Lifepoint.Api/Dockerfile` | no | Applies migrations and seeds roles on start (`Database:MigrateOnStartup`). |
| `db` | `postgres:17` | no | Data in the `db-data` volume. |

Only Caddy is reachable from outside. The browser never talks to the API directly; the Web app calls it on the
internal network with the signed-in user's token.

## First start

1. Install Docker with the Compose plugin on the host. Point the domain's DNS at it and open ports 80 and 443.
2. From the repository root:
   ```bash
   cp deploy/env.example deploy/.env
   ```
   Fill in `deploy/.env`. `openssl rand -base64 24` makes a database password and `openssl rand -base64 48` a
   signing key. `deploy/.env` is git-ignored; keep it out of commits and backups you share.
3. Start everything:
   ```bash
   docker compose -f deploy/compose.yaml --env-file deploy/.env up -d --build
   ```
4. Open `https://<DOMAIN>` and sign in with `SEED_ADMIN_USERNAME` / `SEED_ADMIN_PASSWORD`. Then delete
   `SEED_ADMIN_PASSWORD` from `deploy/.env`. The account stays; the seed never changes an existing password.

To try it on your own machine, keep `DOMAIN=localhost`. Caddy then uses a self-signed certificate, so the browser
shows a warning once.

## Updating

```bash
git pull
docker compose -f deploy/compose.yaml --env-file deploy/.env up -d --build
```

The API applies new migrations when it starts. Back up first (below). Migrations are written to be additive, but a
backup is the only real undo.

## Backups

Back up the whole database, including the `DataProtectionKeys` table. Medical histories are encrypted with
those keys, and without them the encrypted data can never be read again.

```bash
docker compose -f deploy/compose.yaml --env-file deploy/.env exec -T db \
  pg_dump -U lifepoint -Fc lifepoint > lifepoint-$(date +%F).dump
```

Restore into an empty database with `pg_restore -U lifepoint -d lifepoint --clean`. Keep backups encrypted and off
the host: they contain patient data.

## Settings

Everything is an environment variable in `deploy/compose.yaml`, filled from `deploy/.env`. In .NET a `:` in a
setting name becomes `__` in a variable name.

| Setting | Service | Default | Purpose |
|---|---|---|---|
| `ConnectionStrings__lifepointdb` | api | from `POSTGRES_PASSWORD` | Database connection. |
| `Jwt__SigningKey` | api | required | Signs sign-in tokens (base64, 32+ bytes). Changing it signs everyone out. |
| `Database__MigrateOnStartup` | api | `true` in compose | Apply migrations and seed roles on start. |
| `SeedAdmin__*` | api | empty | First Admin account. |
| `RateLimiting__AuthPerMinute` | api | 60 | Sign-in calls per minute per caller IP. All browsers arrive from the Web container's address, so raise it for a busy clinic. |
| `RateLimiting__SignInPerMinute` | web | 10 | Sign-in form posts per minute per browser IP. |
| `Clinic__TimeZone` | api, web | `Asia/Manila` | The clinic's wall clock. Set the same value on both. |
| `DataProtection__KeysPath` | web | `/keys` | Where the sign-in cookie keys are kept (a volume). |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | web | `true` | Trust Caddy's `X-Forwarded-*` headers, so rate limits see browser IPs and cookies are `Secure`. Only safe because `web` isn't published. |
| `Video__IceServers__0__*` | web | empty | TURN server for video visits (below). |

## Video visits in production

Video needs two things the single-host setup doesn't provide by default:

- **A TURN server.** Browsers on different networks often can't connect directly. Run
  [coturn](https://github.com/coturn/coturn) on a host with a public IP, then set `TURN_URL`
  (e.g. `turn:turn.example.com:3478`), `TURN_USERNAME` and `TURN_CREDENTIAL`. These values reach the browser, so
  prefer coturn's time-limited credentials (`use-auth-secret`) over a fixed password.
- **One Web instance.** Call signalling is held in the Web app's memory. Run a single `web` container, or add a
  shared backplane (for example Redis) to `VideoRoomBroker` before scaling out.

## Scaling beyond one host

The compose file targets one host. To run more than one API or Web instance:

- Set `Database__MigrateOnStartup` to `false` and run migrations as a separate deploy step (an EF Core migration
  bundle: `dotnet ef migrations bundle -p src/Lifepoint.Infrastructure -s src/Lifepoint.Api`).
- Share the Web app's `/keys` between instances (a shared volume, or Data Protection keys in Redis or a database).
- Add the video backplane above, and sticky sessions for Blazor circuits at the load balancer.
- Use a managed PostgreSQL with automated backups.

## CI

`.github/workflows/ci.yml` runs on every pull request and push to `main`:

- **build-and-test**: builds the solution, runs the unit tests, and runs the integration tests against a PostgreSQL 17 service.
- **docker**: builds both images, starts this compose stack with throwaway secrets, checks the site answers over HTTPS with
  its security headers, and signs in to the API as the seeded admin (which proves migrations ran).

`.github/workflows/dependency-scan.yml` fails when any NuGet package has a known vulnerability.
