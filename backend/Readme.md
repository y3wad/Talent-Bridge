# TalentBridge backend

ASP.NET Core (.NET 10) Web API with EF Core and PostgreSQL. The live support chat is a SignalR hub at `/hubs/support`.

## What you need

- .NET 10 SDK
- PostgreSQL (developed on 18)
- `dotnet-ef` for migrations: `dotnet tool install --global dotnet-ef`
- Optional: the two AI services in `ai/text-service` and `ai/id-service` (see their READMEs). Without them the backend still works: challenges are checked by its own rules only, and student ID applications wait for an Admin without an AI result.

## Settings

In development, secrets live in user secrets, never in `appsettings.json` or in git; in production they come from environment variables (see Production settings). From the `backend` folder:

```bash
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=talentbridge;Username=<user>;Password=<password>"
dotnet user-secrets set "Jwt:SigningKey" "<a random string of at least 32 characters>"
dotnet user-secrets set "Seed:AdminEmail" "<the first Admin's email>"
dotnet user-secrets set "Seed:AdminName" "<the first Admin's name>"
dotnet user-secrets set "Seed:AdminPassword" "<the first Admin's password>"
```

Browsers may call the API and the support hub only from the origins in `Cors:AllowedOrigins` (D69): exact origins such as `https://app.talentbridge.example`, no wildcard. Development allows the frontend's local addresses (`appsettings.Development.json`); with no origin listed, no cross-origin call is allowed. A wildcard or a value that is not an origin stops the startup.

Login, registration and refresh are rate limited (D70, D82); every number is in the `RateLimits` section of `appsettings.json`. A refused request answers 429 with a `Retry-After` header.

- Login: 60 per IP address per minute; 10 failed attempts per email and address in 15 minutes (a success resets them); past 50 failures for one email in an hour, every attempt for it waits 2 to 5 seconds but is not refused.
- Registration: 100 per IP address and 5 per email in 15 minutes. `RateLimits:TrustedNetworks` can list IP ranges in CIDR notation (for example a partner campus, `10.20.0.0/16`) whose addresses get `RegisterPerTrustedIp` instead.
- Refresh: 120 per IP address per minute.
- The counters are kept in memory with at most `MaxTrackedKeys` entries per store. They belong to one server instance and start empty after a restart; running more than one instance needs a shared store such as Redis.

Behind a reverse proxy (D71), list the proxy in `ForwardedHeaders:KnownProxies` (addresses) or `ForwardedHeaders:KnownNetworks` (CIDR ranges). Only requests that come straight from those get their client address and scheme from `X-Forwarded-For` and `X-Forwarded-Proto`; from anyone else, and with nothing listed, the headers are ignored, so a client cannot choose its own address to escape the rate limits. `ForwardedHeaders:ForwardLimit` (default 1) is the number of proxy hops to read; raise it only for a chain of known proxies.

In production (D74), set `AllowedHosts` to the API's public host names, separated by semicolons (for example `AllowedHosts=api.talentbridge.example`); requests naming any other host get 400. The `*` in `appsettings.json` is for development only. Behind a proxy, the proxy must pass the original `Host` header through (nginx: `proxy_set_header Host $host;`). Outside Development the API also sends HSTS (`Strict-Transport-Security`) on HTTPS answers, so browsers keep to HTTPS for its max-age; behind a proxy that ends TLS, it needs the proxy listed as above so `X-Forwarded-Proto` is believed. The max-age is `Hsts:MaxAgeDays` (default 365). Browsers remember it, and a mistake cannot be taken back before it runs out, so:

- for the first deployment, set `Hsts:MaxAgeDays` to `7`;
- raise it to `365` once HTTPS has been stable for a few weeks (certificate renewals included).

The API's header covers the API's host only. The frontend's domain needs its own HSTS header, added by the proxy or web server that serves the frontend (nginx: `add_header Strict-Transport-Security "max-age=604800" always;` in its HTTPS server block, raised the same way).

The first Admin is created on startup when no Admin exists. To use the AI services, set `Ai:BaseUrl` (text service, for example `http://localhost:8765`) and `IdVerificationAi:BaseUrl` (ID service, for example `http://localhost:8766`).

## Production settings

Outside development every secret and every machine-specific setting is an environment variable (D75). The name is the setting's path with `__` (two underscores) for each `:`, and a list entry adds its number: `Jwt:SigningKey` becomes `Jwt__SigningKey`, the first CORS origin `Cors__AllowedOrigins__0`. Environment variables override `appsettings.json`; user secrets are read only in Development.

Required:

| Variable | What it is for |
|---|---|
| `ConnectionStrings__Default` | The PostgreSQL connection string. Use a database user that owns only the TalentBridge database. Missing or empty stops the startup. |
| `Jwt__SigningKey` | Signs the access tokens: at least 32 random bytes (for example `openssl rand -base64 48`). Shorter or missing stops the startup. Changing it signs everyone out. |
| `AllowedHosts` | The API's public host names, separated by semicolons (D74). |
| `Cors__AllowedOrigins__0` | The frontend's origin, for example `https://app.talentbridge.example`; `__1` and on for more (D69). |
| `FileStorage__RootPath` | The private folder for student ID images (D11): outside the web root and the app folder, on its own persistent volume, included in backups (D79). Outside Development, an empty value or a folder the app cannot write to stops the startup (D85). |

For the first start only (used only while no Admin exists; remove them from the environment afterwards):

| Variable | What it is for |
|---|---|
| `Seed__AdminEmail`, `Seed__AdminName`, `Seed__AdminPassword` | The first Admin account. `Seed__AdminJobTitle` is optional (default "Administrator"). |

Depending on the setup:

| Variable | What it is for |
|---|---|
| `ASPNETCORE_ENVIRONMENT` | Leave unset or `Production`. Never `Development` on a server: it shows exception details and Swagger and turns off HSTS and the error pages. |
| `ASPNETCORE_HTTP_PORTS` | The port the API listens on behind a proxy, for example `8080`. |
| `ForwardedHeaders__KnownProxies__0`, `ForwardedHeaders__KnownNetworks__0`, `ForwardedHeaders__ForwardLimit` | The reverse proxy or proxies (D71). |
| `Hsts__MaxAgeDays` | `7` for the first deployment, then `365` (D74). |
| `Ai__BaseUrl`, `IdVerificationAi__BaseUrl` | The two AI services, for example `http://text-ai:8765`; empty means the backend works without them. |
| `Logging__LogLevel__Default` | `Information` by default; logs are redacted at every level (D73). |

At startup outside Development, the log warns if `AllowedHosts` is still `*` or no CORS origin is listed (D85): both are allowed, but usually forgotten.

Every other value in `appsettings.json` can be changed the same way, for example `RateLimits__LoginPerIp` or `Jwt__AccessTokenMinutes`. Keep `Verification__RetentionDays` at 30 or less (D53).

Keep the variables in a file only the service account can read (for example `chmod 600`), used as a systemd `EnvironmentFile` or a Compose `env_file`, and never in git or in an image:

```bash
ConnectionStrings__Default=Host=db;Port=5432;Database=talentbridge;Username=talentbridge;Password=<password>
Jwt__SigningKey=<at least 32 random bytes>
AllowedHosts=api.talentbridge.example
Cors__AllowedOrigins__0=https://app.talentbridge.example
FileStorage__RootPath=/data/private
ForwardedHeaders__KnownProxies__0=127.0.0.1
Hsts__MaxAgeDays=7
ASPNETCORE_HTTP_PORTS=8080
```

## Run

```bash
cd backend
dotnet ef database update
dotnet run --launch-profile http
```

The API listens on `http://localhost:5076`.

## Logs

Every log entry is redacted before it is written (D73), whatever the log level: tokens (including the hub's `access_token` in request URLs), passwords, emails, file paths, ID image keys and long random values become `[redacted]`, and logged exceptions keep their types and stack frames with their messages redacted. Names cannot be recognized in free text, so the backend never puts one in a log message or an exception message. Keep `Logging:LogLevel:Microsoft.AspNetCore` at `Warning` (the default) in production; the redaction still applies if it is raised to find a problem.

## Errors

Every error answer is a ProblemDetails body (`application/problem+json`, D72) with `status`, `title` and a `traceId`, whether a controller refused the request (400, 403, 404, 409), sign-in is missing (401), the route or method is unknown (404, 405) or a rate limit refused it (429). Outside Development an unexpected exception answers 500 with only "Something went wrong on our side. Try again later." and the `traceId`: no exception message, stack trace or file path reaches the client. The exception is written once to the error log with the same trace id (its messages redacted, see Logs), so a user can quote the id and it leads straight to the log entry. In Development the detailed exception page is shown instead.

## API documentation (development only)

- Swagger UI: `http://localhost:5076/swagger`
- OpenAPI document: `http://localhost:5076/openapi/v1.json`

Sign in with `POST /api/auth/login`, press **Authorize** and paste the `accessToken`. Locked endpoints show a padlock, and the main requests have example bodies. Neither page is served outside the Development environment.

## Tests

The API tests in `backend.Tests` run the real HTTP pipeline against a separate database, `talentbridge_test`, on the same server as `ConnectionStrings:Default`. The database is dropped, created and migrated on every run, and the development database is never touched. To use another server, set the `TALENTBRIDGE_TEST_CONNECTION` environment variable. The AI services are replaced by fakes.

```bash
dotnet test backend.Tests
```

Run it from the repository root. A full run takes about three minutes.

The rate-limit and forwarded-header tests are marked `Category=Limits` (D83). While working on something else, run the rest only:

```bash
dotnet test backend.Tests --filter "Category!=Limits"
```

Run the full suite before committing changes to the limits, the proxy settings or the startup checks; CI always runs everything.
