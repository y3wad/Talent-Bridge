# TalentBridge backend

ASP.NET Core (.NET 10) Web API with EF Core and PostgreSQL. The live support chat is a SignalR hub at `/hubs/support`.

## What you need

- .NET 10 SDK
- PostgreSQL (developed on 18)
- `dotnet-ef` for migrations, pinned in the repository's tool manifest (`dotnet-tools.json`): run `dotnet tool restore` once in the repository (see Migrations)
- Optional: the two AI services in `ai/text-service` and `ai/id-service` (see their READMEs). Without them the backend still works: challenges are checked by its own rules only, and student ID applications wait for an Admin without an AI result.

## Settings

In development, secrets live in user secrets, never in `appsettings.json` or in git; in production they come from environment variables (see Production settings). From the `backend` folder:

```bash
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=talentbridge;Username=<user>;Password=<password>"
dotnet user-secrets set "Jwt:SigningKey" "<a random string of at least 32 characters>"
dotnet user-secrets set "Seed:AdminEmail" "<the first Admin's email>"
dotnet user-secrets set "Seed:AdminName" "<the first Admin's name>"
dotnet user-secrets set "Seed:AdminPassword" "<the first Admin's password, by the password standard (D129)>"
```

Browsers may call the API and the support hub only from the origins in `Cors:AllowedOrigins` (D69): exact origins such as `https://app.talentbridge.example`, no wildcard. Development allows the frontend's local addresses (`appsettings.Development.json`); with no origin listed, no cross-origin call is allowed. A wildcard or a value that is not an origin stops the startup.

Login, registration, refresh and `/health` are rate limited (D70, D82, D77); every number is in the `RateLimits` section of `appsettings.json`. A refused request answers 429 with a `Retry-After` header.

- Login: 60 per IP address per minute; 10 failed attempts per email and address in 15 minutes (a success resets them); past 50 failures for one email in an hour, every attempt for it waits 2 to 5 seconds but is not refused.
- Registration: 100 per IP address and 5 per email in 15 minutes. `RateLimits:TrustedNetworks` can list IP ranges in CIDR notation (for example a partner campus, `10.20.0.0/16`) whose addresses get `RegisterPerTrustedIp` instead.
- Refresh: 120 per IP address per minute.
- Two-factor codes (D86): 30 attempts per IP address and 5 wrong codes per account in 15 minutes.
- Password change (D92): 10 per IP address in 15 minutes; wrong passwords count with the two-factor codes, 5 per account in 15 minutes.
- An IPv6 address counts with its whole network of 64 bits (D125), because one connection can use any address in it.
- The counters are kept in memory with at most `MaxTrackedKeys` entries per store. They belong to one server instance and start empty after a restart; running more than one instance needs a shared store such as Redis.

Behind a reverse proxy (D71), list the proxy in `ForwardedHeaders:KnownProxies` (addresses) or `ForwardedHeaders:KnownNetworks` (CIDR ranges). Only requests that come straight from those get their client address and scheme from `X-Forwarded-For` and `X-Forwarded-Proto`; from anyone else, and with nothing listed, the headers are ignored, so a client cannot choose its own address to escape the rate limits. `ForwardedHeaders:ForwardLimit` (default 1) is the number of proxy hops to read; raise it only for a chain of known proxies.

In production (D74), set `AllowedHosts` to the API's public host names, separated by semicolons (for example `AllowedHosts=api.talentbridge.example`); requests naming any other host get 400. The `*` in `appsettings.json` is for development only. Behind a proxy, the proxy must pass the original `Host` header through (nginx: `proxy_set_header Host $host;`). Outside Development the API also sends HSTS (`Strict-Transport-Security`) on HTTPS answers, so browsers keep to HTTPS for its max-age; behind a proxy that ends TLS, it needs the proxy listed as above so `X-Forwarded-Proto` is believed. The max-age is `Hsts:MaxAgeDays` (default 365). Browsers remember it, and a mistake cannot be taken back before it runs out, so:

- for the first deployment, set `Hsts:MaxAgeDays` to `7`;
- raise it to `365` once HTTPS has been stable for a few weeks (certificate renewals included).

The API's header covers the API's host only. The website sends its own (`Hsts__MaxAgeDays` in `4. frontend/README.md`), raised the same way.

Every answer, errors included, also carries `X-Content-Type-Options: nosniff`, a `Content-Security-Policy` that lets a browser show nothing of it, and `Cache-Control: no-store` unless the endpoint sets its own (D125, `Common/SecurityHeaders.cs`). The website has headers of its own; the proxy must not add others.

The first Admin is created on startup when no Admin exists. To use the AI services, set `Ai:BaseUrl` (text service, for example `http://localhost:8765`) and `IdVerificationAi:BaseUrl` (ID service, for example `http://localhost:8766`).

## Production settings

Outside development every secret and every machine-specific setting is an environment variable (D75). The name is the setting's path with `__` (two underscores) for each `:`, and a list entry adds its number: `Jwt:SigningKey` becomes `Jwt__SigningKey`, the first CORS origin `Cors__AllowedOrigins__0`. Environment variables override `appsettings.json`; user secrets are read only in Development.

Required:

| Variable | What it is for |
|---|---|
| `ConnectionStrings__Default` | The PostgreSQL connection string. Use a database user that owns only the TalentBridge database. Missing or empty stops the startup. |
| `Jwt__SigningKey` | Signs the access tokens: at least 32 random bytes (for example `openssl rand -base64 48`). Shorter or missing stops the startup. Changing it ends every access token (15 minutes at most) and every half-finished two-factor sign-in at once, but not the sessions: refresh tokens are looked up by their hash and go on. If the key leaked, follow "If the signing key leaks" below. |
| `AllowedHosts` | The API's public host names, separated by semicolons (D74). |
| `Cors__AllowedOrigins__0` | The frontend's origin, for example `https://app.talentbridge.example`; `__1` and on for more (D69). |
| `FileStorage__RootPath` | The private folder for student ID images (D11): outside the web root and the app folder, on its own persistent volume, included in backups (D79). Outside Development, an empty value or a folder the app cannot write to stops the startup (D85). |
| `Pictures__RootPath` | The private folder for profile photos and backgrounds (D124): not the folder of the ID pictures, on its own persistent volume, included in backups. Outside Development, an empty value or a folder the app cannot write to stops the startup. |
| `DataProtection__KeysPath` | The folder for the Data Protection keys that encrypt the two-factor secrets (D86): private, persistent, and in the backups. Losing it locks every user out of two-factor authentication (see Backups). An empty value or a folder the app cannot write to stops the startup outside Development. |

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
| `TwoFactor__RequiredRoles` | The roles that must use two-factor authentication, separated by commas (default `Admin`, D86, D123). An unknown role stops the startup; leaving `Admin` out logs a warning. |
| `Ai__BaseUrl`, `IdVerificationAi__BaseUrl` | The two AI services, for example `http://text-ai:8765`; empty means the backend works without them. |
| `Logging__LogLevel__Default` | `Information` by default; logs are redacted at every level (D73). |

At startup outside Development, the log warns if `AllowedHosts` is still `*` or no CORS origin is listed (D85): both are allowed, but usually forgotten.

Every other setting can be changed the same way, for example `RateLimits__LoginPerIp` or `Jwt__AccessTokenMinutes`; "All settings" below lists them. Keep `Verification__RetentionDays` at 30 or less (D53).

Keep the variables in a file only the service account can read (for example `chmod 600`), used as a systemd `EnvironmentFile` or a Compose `env_file`, and never in git or in an image:

```bash
ConnectionStrings__Default=Host=db;Port=5432;Database=talentbridge;Username=talentbridge;Password=<password>
Jwt__SigningKey=<at least 32 random bytes>
AllowedHosts=api.talentbridge.example
Cors__AllowedOrigins__0=https://app.talentbridge.example
FileStorage__RootPath=/data/private
Pictures__RootPath=/data/pictures
DataProtection__KeysPath=/data/keys
ForwardedHeaders__KnownProxies__0=127.0.0.1
Hsts__MaxAgeDays=7
ASPNETCORE_HTTP_PORTS=8080
```

### All settings

Every setting the backend reads, with its default. "Code" in the last column means the default is in the code only, not in `appsettings.json`.

| Setting | Default | What it does | Note |
|---|---|---|---|
| `ConnectionStrings:Default` | none | The PostgreSQL connection string | Required, secret |
| `Jwt:SigningKey` | none | Signs access tokens and two-factor tokens; the keys for the next refresh token and for the password check of the two-factor tokens are derived from it (D94) | Required, secret, at least 32 bytes |
| `Jwt:Issuer`, `Jwt:Audience` | `TalentBridge` | Written into the tokens and checked in them. Two-factor tokens use `<Audience>.two-factor` | |
| `Jwt:AccessTokenMinutes` | 15 | How long an access token works | Must be above 0 |
| `Jwt:RefreshTokenDays` | 14 | How long an unused session lasts (D29) | Must be above 0 |
| `Jwt:RefreshReuseGraceSeconds` | 10 | How long a refresh token that was just swapped still gets the same new one, so tabs that renew together stay signed in (D94). Later, a second use ends every session of the account | 0 to 60; 0 turns it off; anything else stops the startup |
| `Seed:AdminEmail`, `AdminPassword`, `AdminName`, `AdminJobTitle` | none; job title `Administrator` | The first Admin (D31) | First start only. A password that does not meet the password standard (D129) stops that start |
| `TwoFactor:RequiredRoles` | `Admin` | Roles that must use two-factor authentication (D86, D123) | An unknown role stops the startup |
| `TwoFactor:PendingTokenMinutes` | 5 | Time to give the code after the password | |
| `TwoFactor:SetupTokenMinutes` | 15 | Time to finish a required setup | |
| `TwoFactor:Issuer` | `TalentBridge` | The name authenticator apps show | |
| `TwoFactor:ResetWait` | `2.00:00:00` (48 hours) | After a lost phone: how long after the code by email two-factor authentication is turned off (D108) | Zero or less stops the startup; below 24 hours a warning outside Development |
| `TwoFactor:NoResetAfterNewPassword` | `7.00:00:00` (7 days) | For how long after a new password by email that cannot be asked for (D108) | |
| `DataProtection:KeysPath` | empty | Folder of the keys that encrypt two-factor secrets | Required outside Development |
| `FileStorage:RootPath` | empty (`App_Data/private`) | Folder of the student ID images (D11) | Required outside Development |
| `Pictures:RootPath` | empty (`App_Data/pictures`) | Folder of the profile photos and backgrounds (D124) | Required outside Development |
| `Pictures:UploadsPerHour` | 10 | Uploads of photos and backgrounds per account in one hour, refused ones included | |
| `Verification:RetentionDays` | 30 | Days after the decision until the ID image is deleted (D53) | 30 or less |
| `Verification:RetentionCheckInterval` | `1.00:00:00` (a day) | How often the deletion job runs; it also runs at startup | |
| `Verification:ApplyPerEmailLimit`, `ApplyPerIpLimit`, `ApplyWindowMinutes` | 5, 30, 15 | ID applications per email and per address in the window (D53) | |
| `Email:Server`, `Email:Port` | empty, 587 | The mail server (D100). TLS is always required: STARTTLS on 587 and 2525, from the start on 465 | Without email nobody can register; a warning at startup |
| `Email:Login`, `Email:Key` | none | The SMTP login and key | Secret |
| `Email:SenderName`, `Email:SenderAddress` | `TalentBridge`, none | Who the emails come from. The address must belong to a domain that the mail service has authenticated | |
| `Email:SiteAddress` | none; `http://localhost:5049` in Development | The website's address, for the links in the emails (D104), for example `https://app.talentbridge.example` | Counts as part of the email settings: without it nobody can register |
| `Email:WaitingInterval` | `00:01:00` | How often the server sends the emails that wait for room (D104) | |
| `Email:TimeoutSeconds` | 20 | How long sending one email may take | |
| `Email:Folder` | `App_Data/emails` in Development | Emails are written to files there instead of being sent | Stops the startup outside Development |
| `Email:TestFolder` | empty | Emails to addresses ending in `.test` are written there, for the script of a test site | Test sites only; a warning at startup |
| `EmailCodes:LifetimeMinutes`, `WrongTries`, `ProofMinutes` | 15, 5, 60 | How long a code works, how often it can be tried, and how long a confirmed address can be used to register or apply (D100) | |
| `EmailCodes:ResetAnswerMilliseconds` | 500 | The answer to "forgot password" never comes earlier than this, so that its time does not show whether the address has an account (D103) | Keep it above what the request needs without waiting |
| `Notifications:KeepDays` | 90 | Days until a notification is deleted (D104). The page says 90, so change both | |
| `Notifications:CheckInterval` | `00:05:00` | How often the server looks for challenges whose deadline has passed, and deletes old notifications | |
| `Ai:BaseUrl`, `Ai:TimeoutSeconds` | empty, 10 | The text AI service (D38); empty means not used | |
| `Ai:IndexSyncInterval`, `Ai:IndexSyncStartupDelay` | `06:00:00`, `00:00:30` | How often missing challenges are sent to the text AI again, and the wait before the first time (D58) | Code |
| `IdVerificationAi:BaseUrl`, `IdVerificationAi:TimeoutSeconds` | empty, 30 | The ID verification AI service (D59) | |
| `Cors:AllowedOrigins` | none | Browser origins that may call the API (D69) | A wrong entry stops the startup |
| `ForwardedHeaders:KnownProxies`, `KnownNetworks`, `ForwardLimit` | none, none, 1 | Proxies and frontend servers whose `X-Forwarded-For` is believed (D71, D88) | A wrong entry stops the startup |
| `AllowedHosts` | `*` | Host names the API answers to (D74) | Set it in production |
| `Hsts:MaxAgeDays` | 365 | HSTS max-age (D74) | Below 1 stops the startup |
| `Health:DatabaseTimeoutSeconds`, `Health:AiTimeoutSeconds` | 5, 3 | How long `/health` waits for each check (D77) | Below 1 stops the startup |
| `Logging:LogLevel:…` | `Information` | Log levels; logs are redacted at every level (D73) | |

Limits, all under `RateLimits` (D70, D77, D82, D86, D92). Over a limit the answer is 429 with `Retry-After`:

| Setting | Default | What it limits |
|---|---|---|
| `EmailCodes:SecondsBetweenCodes`, `EmailCodes:PerEmailPerHour`, `EmailCodes:PerEmailPerDay` | 60, 5, 10 | Codes sent to one email address, for registration, forgotten passwords and lost phones together (D100, D103, D108). These, and the two rows below, are not under `RateLimits` |
| `EmailCodes:PerIpPerDay`, `EmailCodes:PerTrustedIpPerDay` | 100, 1000 | Codes a day for one IP address, and for one in `TrustedNetworks` |
| `EmailCodes:DailyTotal` | 270 | Emails of every kind that the whole site sends in 24 hours. Keep it below what the mail service allows. A warning in the log from 80% on |
| `EmailCodes:KeptForCodes` | 100 | How many of them only codes may use (D104). The other emails wait until fewer than the total minus this number went out. Below 0, or not below `DailyTotal`, stops the startup |
| `LoginPerIp`, `LoginPerIpWindowMinutes` | 60, 1 | Sign-in attempts per address |
| `LoginFailuresPerEmailAndIp`, `LoginFailureWindowMinutes` | 10, 15 | Failed sign-ins per email and address; a success resets them |
| `LoginFailuresPerEmail`, `LoginFailuresPerEmailWindowMinutes` | 50, 60 | Failed sign-ins per email from all addresses; above it attempts are slowed, not refused |
| `LoginSlowdownMinMilliseconds`, `LoginSlowdownStepMilliseconds`, `LoginSlowdownMaxMilliseconds` | 2000, 250, 5000 | That slowdown: the first wait, what each further failure adds, and the longest wait |
| `RegisterPerIp`, `RegisterPerEmail`, `RegisterWindowMinutes` | 100, 5, 15 | Registrations per address and per email |
| `TrustedNetworks`, `RegisterPerTrustedIp` | none, 1000 | Networks (CIDR) with a higher registration limit per address. A wrong entry stops the startup |
| `RefreshPerIp`, `RefreshWindowMinutes` | 120, 1 | Token refreshes per address |
| `TwoFactorFailuresPerAccount`, `TwoFactorFailureWindowMinutes` | 5, 15 | Wrong two-factor codes per account, together with wrong passwords at the password change and at two-factor setup |
| `TwoFactorAttemptsPerIp`, `TwoFactorAddressWindowMinutes` | 30, 15 | Two-factor code attempts per address |
| `PasswordPerIp`, `PasswordWindowMinutes` | 10, 15 | Password changes per address |
| `HealthPerIp`, `HealthWindowMinutes` | 60, 1 | `/health` calls per address |
| `MaxTrackedKeys` | 100000 | Entries each in-memory counter store keeps at most |

## Run

```bash
cd backend
dotnet ef database update
dotnet run --launch-profile http
```

The API listens on `http://localhost:5076`.

## Migrations

`dotnet ef` and the migrations bundle do not start the app. They create the `AppDbContext` through `Data/DesignTimeDbContextFactory.cs`, which reads only the connection string: the `ConnectionStrings__Default` environment variable first, then the backend's user secrets. So they never run the startup checks in `Program.cs`, need no JWT key, ID image folder or Data Protection keys, and need no `ASPNETCORE_ENVIRONMENT=Development` (D76). With no connection string they print a line naming the environment variable and the user-secrets command; building a bundle needs none, but listing or applying migrations then fails.

Before anything runs, they print the database they will use, for example `Target database: 'talentbridge' on host 'localhost:5432'.` Only the host, port and database name are printed, never the user name, the password or the connection string. Check this line before you let a migration run: if it names the wrong database, stop (Ctrl+C) and fix `ConnectionStrings__Default`.

On a development machine the user secret is enough:

```bash
cd backend
dotnet ef migrations list          # which migrations the database has
dotnet ef database update          # apply the pending ones
dotnet ef migrations add <Name>    # after changing the model
```

### Deploy step: the migrations bundle

The app never migrates the database at startup. A deploy applies the migrations first, with a bundle: one self-contained executable that holds the migrations and needs no .NET SDK on the server. If it fails, stop the deploy and keep the old version running.

Build it from the backend folder (the `artifacts/` folder is git-ignored):

```bash
cd backend
dotnet ef migrations bundle --configuration Release --self-contained -r linux-x64 -o ../artifacts/efbundle --force
```

Use `-r win-x64 -o ../artifacts/efbundle.exe` for a Windows server. Build a new bundle for each release that has new migrations.

Run it on the server before starting the new version, with the same connection string the app uses, given as an environment variable:

```bash
set -a; . /etc/talentbridge/backend.env; set +a   # the file from "Production settings"
./efbundle
```

- Its first line is the target database and host. Read it before trusting the run, especially on a machine that can reach more than one database.
- It applies only the pending migrations and prints each one. On an empty database it first logs a failed `SELECT` from `__EFMigrationsHistory`: that is EF finding no history table yet, and is expected. A second run prints "No migrations were applied" and exits 0. It exits non-zero on any failure.
- It takes a database lock while it migrates, so two deploys never migrate at the same time.
- Pass the connection string as `ConnectionStrings__Default`, not with `--connection`: a command line is visible to other users of the server (`ps`).
- On a development machine with user secrets, a bundle run without `ConnectionStrings__Default` falls back to the user secret, which is the development database. Set the variable when you try a bundle locally.
- The database user that runs the bundle needs rights to change the schema. The app's own user can then be one with data rights only.

## Docker

`docker-compose.yml` at the repository root runs the platform (D78):

| Service | Image | What it does |
|---|---|---|
| `db` | `postgres:18` | The database, on the `db-data` volume. No published port: only the containers on the Compose network reach it. |
| `migrate` | `backend/Dockerfile`, target `migrate` | The migrations bundle (D76). Runs before every backend start, prints its target database, applies pending migrations and exits. If it fails, the backend does not start. |
| `backend` | `backend/Dockerfile`, target `runtime` | The API as the non-root `app` user on port 8080, published on `127.0.0.1:8080` only. ID images on the `id-files` volume, profile pictures on `pictures`, Data Protection keys on `dataprotection-keys`. |
| `frontend` | `4. frontend/Dockerfile` | The website (D99) as the non-root `app` user on port 8080, published on `127.0.0.1:8081` only. It calls the backend inside the Compose network. Its Data Protection keys are on `frontend-keys`. |
| `ai-models` | `ai/models/Dockerfile` | The AI models (D111), with the same profiles. Runs before the AI services: downloads what is missing from their volumes, compares every file with its checksum and exits. If it fails, the AI services do not start. |
| `text-ai`, `id-ai` | `ai/text-service/Dockerfile`, `ai/id-service/Dockerfile` | The AI services, only with a profile (below). They are on a network without internet access, which only the backend shares. About 2 GB of memory each, and a processor with AVX2 for the ID AI (without it, reading a card's text takes minutes). |

```bash
cp .env.example .env        # its values are empty: fill it in; chmod 600 .env
docker compose up -d --build
docker compose ps           # backend and frontend should become "healthy"
```

- **Settings:** `.env` (git-ignored) holds the secrets and the host names; `.env.example` lists every variable. The compose file turns them into the backend's environment variables from "Production settings". Values must not contain `;` or `$`.
- **AI services:** `docker compose --profile ai up -d` starts both; `--profile text-ai` or `--profile id-ai` starts one (on a machine with little memory, run one at a time). Then set `TEXT_AI_URL=http://text-ai:8765` and/or `ID_AI_URL=http://id-ai:8766` in `.env` and run `docker compose up -d backend` so the backend uses them. Without them the backend works as described in "What you need".
- **Health check:** the backend container runs `curl -f -H "Host: $API_HOST" http://127.0.0.1:8080/health` every 30 seconds. It sends the public host name because `AllowedHosts` refuses any other (D74), and calls from `127.0.0.1`, which has its own rate-limit counter (see Health). Only an unreachable database (503) marks it unhealthy; missing AI services do not. The website's container checks its own `/health`, which only says that this server is up.
- **AI models (D111):** 1.5 GB, downloaded once into the volumes `text-ai-cache` and `id-ai-cache`. Every `up` with an AI profile runs the step `ai-models` first, which downloads nothing when the files are there. Run it alone before the first start, or before an update while the old version still runs: `docker compose --profile ai run --rm ai-models`. If the connection is lost, run it again; it goes on where it stopped. When a file is missing or was changed, the AI service does not start and `docker compose logs text-ai id-ai` says which one.
- **A newer model:** change its version, sizes and checksums in `ai/models/models.json` and `MODEL_REVISION` in the service's `app/config.py`, then build and start as for an update. The old files stay in the volume.
- **First start:** fill in `SEED_ADMIN_*`, start, sign in as that Admin, then empty them in `.env` and run `docker compose up -d backend`.
- **Updates:** `git pull`, then `docker compose up -d --build` (with `--profile ai` if the AI services run here, and after the step for the AI models above). `migrate` runs first; if it fails, `up` stops before the new backend starts, and the error is in `docker compose logs migrate`.
- **Break-glass 2FA reset:** `docker compose exec backend dotnet backend.dll reset-2fa <email>` (see Two-factor authentication).
- **Volumes:** `db-data`, `id-files`, `pictures`, `dataprotection-keys` and `frontend-keys` hold everything that must be backed up (see Backups). `docker compose down` keeps them; `docker compose down -v` deletes them.
- **Expected warnings at startup:** "No XML encryptor configured" (the Data Protection keys are stored unencrypted in `/data/keys`, a folder only the `app` user can read: keep the volume and its backups private, because the keys decrypt every two-factor secret) and, once, "Failed to determine the https port for redirect" (TLS ends at the reverse proxy). On the very first start, "No Admin account exists" unless `SEED_ADMIN_*` is set.
- **Network:** the Compose network's subnet is pinned (`DOCKER_SUBNET`, default `172.30.0.0/24`) and is the backend's `ForwardedHeaders:KnownNetworks`. See "Reverse proxy". The second network, `ai`, has no way to the internet; only the backend and the AI services are on it.

## Staging site

The whole platform on our test VM, to try every finished part in a browser (D99): **https://10.0.30.20**, only inside our own network. It runs in Production mode, with the real startup checks and both AI services, from `docker-compose.yml` and `docker-compose.staging.yml`. nginx is the only service with public ports: 443 for the site, and 80, which only redirects to it.

**Opening it.** The browser warns, because the certificate was made on the VM and no authority knows it. Compare its SHA-256 fingerprint (in the browser's certificate details) with the one in the accounts file, then go on to the site.

**The accounts** are in `~/talentbridge-staging-accounts.txt` on the VM, readable only by its owner:

```bash
ssh tb-staging cat talentbridge-staging-accounts.txt
```

The Admin sets up two-factor authentication at the first sign-in. The script has an Admin account of its own, so yours stays yours.

**The VM's processor is old** (an Intel i3-3227U, two cores, without AVX2), so two settings differ there. The text AI gets 30 seconds for an answer instead of 10 (`Ai__TimeoutSeconds`); posting a challenge can take that long. The ID AI does not read the text on the card (`ID_AI_OCR=false`), because that took over 3 minutes for one card. So it does not compare the name, the university or the numbers there; it still checks whether the picture was generated or edited. The real server needs a processor with AVX2.

**Light on the VM (D127):** it has three processors, and its host is overloaded.

- Both AI services together may use two processors, so the site always has one. `AI_PROCESSORS` in the VM's `.env` changes which ones (`0,1`).
- The containers start one after the other, each when the one before it is ready: the database, the migrations, the backend, the website, nginx, and then the AI services. So the site is back some minutes before the AI services are. After a restart of the VM, Docker itself starts all of them at once.
- The AI services are stopped while an update builds images. The site keeps running. Until they are back, challenges are checked by the backend's own rules only, and ID applications wait for an Admin without an AI result.

**A lost phone (D108):** two-factor authentication is turned off after 15 minutes there instead of 48 hours (`TwoFactor__ResetWait`), so that the end can be tried. The pages and emails say 15 minutes, and the backend warns about it at every start.

**The commands** are run on the VM as `~/talentbridge-staging/staging <command>`, or from another machine:

```bash
ssh tb-staging talentbridge-staging/staging update <commit>
```

| Command | What it does |
|---|---|
| `update <commit or branch>` | Moves the site to a newer version, in one go (below), on the newest images of .NET, PostgreSQL 18 and nginx (D125). When they cannot be downloaded, it uses those the VM has. |
| `address <address>` | After the VM got another address (D127): changes `SITE_HOST` and `FRONTEND_ORIGIN` in `.env`, makes a new self-signed certificate, starts the site with them, writes the accounts file again and runs `check`. The data, the secrets and the volumes stay. Everybody's browser warns once more, because the certificate is new. It refuses an address the VM does not have, and can be run again after an interruption. |
| `check` | The API with its database and both AI services (`/health`), HTTPS with the right certificate, the redirect from port 80, and, in a real browser, the home page, signing in and signing out. |
| `reset` | Deletes everything except the Admin accounts, with their two-factor authentication, and makes the test data again with the same passwords. Asks first, and makes a backup. |
| `seed` | Makes the test data that is missing and writes the accounts file again. `update` does the same. For a company's challenge together with the partner university (D135) it needs the passwords it made itself; on a site where they were changed it says that it left this part out. |
| `backup` | An encrypted backup in `~/talentbridge-staging/backups`, kept for 14 days. |
| `email` | Asks for the mail service's SMTP login and key, without showing them, and writes them to `.env`. Needs a terminal: `ssh -t tb-staging talentbridge-staging/staging email`. |
| `test-email <address> [ar\|en]` | Sends a test email and prints what the mail server said. |
| `check-email [times]` | Connects to the mail service and signs in, without sending an email (D122). |
| `mailbox <address>` | Prints the newest email to an invented person, whose address ends in `.test`. Codes and links can be tried with it. |
| `real-email <domain>` | Adds a partner university for real addresses of this domain, so a registration can be tried with one's own mailbox. The domain is kept only on the VM. While it is set, an ID application with such an address is refused, as for every partner's domain. |
| `rollback` | Only after an update was interrupted (a lost connection, a restart of the VM): puts the old version and its database back. |
| `compose …` | `docker compose` for this site, for example `compose ps` or `compose logs --tail 50 backend`. |

**An update** stops the AI services, then builds the images one after the other while the site keeps running, and the AI images only when `ai/` changed. It also downloads the AI models' files that are missing, which are usually none (D111). Then it stops the site, backs it up, runs the migrations, starts the new version and runs `check`. If an image cannot be built, the AI services of the old version start again and nothing else changes. If anything later fails, it shows what the containers say and puts the old version back, with the database, files and keys of that backup, so nothing that was entered is lost. It refuses a version that does not contain the installed one, because the database may not fit it. Everyone may have to sign in again after an update that was put back.

**Emails (D100):** the invented students have addresses ending in `.test`. Their emails are not sent: the backend keeps them in memory (`Email:TestFolder`), where the test data script and the command `mailbox` read them, until the backend is started again. They do not count towards the day's total (D122). Every other address gets a real email, at most 20 in 24 hours, because the real site uses the same account at the mail service.

**Looking up names (D122):** the VM's network loses packets. So the backend and `ai-models` ask a second name server (1.1.1.1) when the VM's own one, from `/etc/resolv.conf`, does not answer.

**The data stays** between updates; no command deletes a volume. The people, organizations and the ID picture in it are invented. Do not enter real ones: the VM is a test machine, and the key that opens its backups is on it.

**Installing it** on another VM needs Docker with Compose 2.24 or later, a user in the `docker` group, git, Python 3, `age`, `openssl` and `curl`, and about 20 GB of disk space and 6 GB of memory:

```bash
curl -fsSLO https://raw.githubusercontent.com/y3wad/Talent-Bridge/<commit>/deploy/staging/staging.sh
bash staging.sh init <commit> <address of the VM>
```

It makes the settings, all the secrets, the certificate and the backup key on the VM, in `~/talentbridge-staging`. It takes a while, because it also downloads the AI models (1.5 GB). If the connection is lost, run it again; it goes on where it stopped. The certificate is valid for 825 days.

## The real site

**https://talentbridge.company**, on a VM of its own (Ubuntu 24.04, 2 processors with AVX2, 8 GB of memory, 4 GB of swap) behind Pangolin, which ends HTTPS there (D133). **Until real students use it, it is a showcase:** it has the invented test data of the staging site, and everybody can open it. The staging site stays as it is, also as the reserve for the showcase.

| File | What it is |
|---|---|
| `docker-compose.production.yml` | No published ports, Pangolin's network, a memory limit for each container, the order of the start, and the text recognition of the ID AI |
| `docker-compose.showcase.yml` | Only for the showcase: 20 emails a day, the emails to invented people kept in memory, and the browser for `check` |
| `deploy/production/site.env` | The settings that are not secret, among them `SHOWCASE=yes` |
| `.env` (only on the VM) | The secrets: `POSTGRES_PASSWORD`, `JWT_SIGNING_KEY`, `EMAIL_LOGIN` and `EMAIL_KEY` |
| `deploy/production/production.sh` | The commands below |

**No port is published.** The website joins Pangolin's Docker network (`pangolin_frontend`) under the name `talentbridge`, and nothing else of ours does. The API, the database and the AI services cannot be reached from outside or from Pangolin. The website believes only Pangolin's network about a visitor's address, and the backend believes only our own network. `production.sh` reads the range of Pangolin's network from Docker at every start, and `check` fails when it has changed since.

**In Pangolin** (its web page, nothing in `/opt/pangolin`): a site of the type *Local*, and two public resources, `talentbridge.company` and `www.talentbridge.company`. Both have the target `http://talentbridge:8080` and no login of Pangolin's in front. The website itself sends `www` on to `talentbridge.company`. There is no resource for the API.

**Installing it** needs Docker with Compose 2.24 or later, a user in the `docker` group, git, Python 3 and `age`, and Pangolin running:

```bash
git clone https://github.com/y3wad/Talent-Bridge.git ~/talentbridge && cd ~/talentbridge
cp .env.example .env && chmod 600 .env     # then fill in the four secrets; the rest stays empty
deploy/production/production.sh install    # images, models (1.5 GB), test data, the first backup, the nightly backup
deploy/production/production.sh check      # after the two resources were added in Pangolin
```

| Command | What it does |
|---|---|
| `install` | The first installation, of the version in the folder. If it is interrupted, run it again: it goes on where it stopped. |
| `update <commit or branch>` | Builds the new version while the old one runs, stops the site, makes a backup, starts the new version and runs `check`. Before it stops the site, it looks whether the site is open to visitors: while it is closed in Pangolin, for example behind Pangolin's login, only `check inside` runs after the update, and the script says so (D137). Run `check` once the site is open. If anything fails, the old version comes back with that backup's data. It refuses a version that does not contain the installed one. |
| `check` | The API with its database and both AI services; no published port; no container ended at its memory limit; then through Pangolin: the certificate, http to https, `www`, that the API cannot be reached, and in a real browser signing in and out over the live connection; and that the newest backup is not older than 26 hours. `check inside` leaves out Pangolin. |
| `seed` | Showcase: makes the test data that is missing and writes the accounts file, `~/talentbridge-accounts.txt`, again. |
| `mailbox <address>` | Showcase: the newest email to an invented person. |
| `backup`, `restore <folder> [key file]` | See "Backups". `backup` runs by itself at 03:00 in Jordan (the account's crontab; what it says is in `~/talentbridge-data/nightly.log`). |
| `rollback` | Only after an update was interrupted: puts the old version and its database back. |
| `check-email [times]`, `test-email <address> [ar\|en]` | As on the staging site. |
| `compose …` | `docker compose` for this site. Do not run `compose config` without `--quiet`: it shows the secrets. |

- **It touches only what is ours:** the containers, networks, volumes and images named `talentbridge…`. It never prunes, because Pangolin uses the same Docker. So replaced base images and Docker's build cache stay; look at them with `docker system df` now and then.
- **Pangolin and its network:** `docker compose down` in `/opt/pangolin` cannot remove the network while the website is on it, which is harmless: `up -d` uses it again. If the network was made anew all the same, run `production.sh compose up -d --no-build frontend`.
- **Memory:** 768 MB each for the database, the backend and the website, 1.5 GB for the text AI and 2.5 GB for the ID AI. Together 6.3 GB, beside Pangolin's 0.5 GB. A container that needs more is ended and started again by Docker, and `check` says so. Measured on the VM: the ID AI reached 2.3 GB with two pictures of 12 megapixels at once. The text AI needs 0.7 GB of its own and 1.2 GB with the model file it reads; the rest up to its limit is file cache, which the system takes back. The AI services get a small share of the processors when the site needs them, otherwise both.
- **Time of the ID check:** 21 seconds for one card, large or small, because the VM has one real processor core. Cards are read one after the other, so with two at once the second applicant waits 42 seconds. The backend waits up to 75 seconds there instead of 30 (`IdVerificationAi__TimeoutSeconds` in `docker-compose.production.yml`), below the website's 90 for an upload. After that the application arrives without a result, and an Admin compares the picture as usual.
- **Two visitors, two limits:** `deploy/production/visitors.py` shows it from two machines with different public addresses: `visitors.py fill <invented address>.test` on one, then `visitors.py other <the same address>` on the other.
- **Tested on GitHub (workflow *Real site*):** the whole installation behind a stand-in for Pangolin, an update, an update that fails, the two visitors, and the memory with large ID pictures. In a second job, the version on `main` is installed, the site is closed, and it is updated to the new version.

### From the showcase to real students

**The showcase's data, secrets and backups are never used for real students.** Everything is deleted and made new:

1. Say when, and take what is still needed. After this nothing of the showcase can be brought back.
2. Stop the site: `production.sh compose down`. It keeps the volumes.
3. Delete the data: `docker volume rm` for `talentbridge_db-data`, `talentbridge_id-files`, `talentbridge_pictures`, `talentbridge_dataprotection-keys`, `talentbridge_frontend-keys` and `talentbridge_text-ai-data`. The two volumes ending in `-ai-cache` hold only the AI models and stay.
4. Delete `~/talentbridge-data` (the showcase's backups, the key that opens them, the test accounts' passwords) and `~/talentbridge-accounts.txt`.
5. Make **every secret new** in `.env`: the database password, the signing key, and a new SMTP key at the mail service, where the old one is deleted. Fill in `SEED_ADMIN_*` for the first Admin.
6. Make the backup key on another computer (`age-keygen`) and put only its public half into `~/talentbridge-data/backup-recipient.txt`. Set up the copy of every night's backup to a machine outside the VM, and try a restore from that copy ("Backups"). With the private key away from the VM, an update that fails brings back the old version's files, but the data are put back by hand: `production.sh restore <folder> <key file>`.
7. Set `SHOWCASE=no` in `deploy/production/site.env`, in a commit. That ends the limit of 20 emails a day, the emails kept in memory and the test accounts. The staging site's 20 emails a day and the default of 270 stay below the mail service's 300 together.
8. Go through the "Deployment checklist", then `production.sh install`, `production.sh check`, sign in as the first Admin with two-factor authentication, and empty `SEED_ADMIN_*` again.

## Reverse proxy

The backend speaks plain HTTP. TLS ends at a reverse proxy, which must pass the client address and scheme and the original host:

```nginx
location / {
    proxy_pass http://127.0.0.1:8080;
    proxy_http_version 1.1;
    proxy_set_header Host $host;
    proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
    proxy_set_header X-Forwarded-Proto $scheme;
    # The support chat hub (SignalR WebSockets):
    proxy_set_header Upgrade $http_upgrade;
    proxy_set_header Connection $connection_upgrade;   # with: map $http_upgrade $connection_upgrade { default upgrade; '' close; }
}
```

The backend believes `X-Forwarded-For` and `X-Forwarded-Proto` only from the proxies it is told about (D71). Pick the set-up that matches the deployment:

| Set-up | What the backend sees | Settings |
|---|---|---|
| **Docker Compose**, nginx on the host forwarding to `127.0.0.1:8080` | Requests from the Compose network's gateway (in `DOCKER_SUBNET`) | Nothing more: the compose file already sets `ForwardedHeaders__KnownNetworks__0` to the subnet. A proxy container on the same network is trusted the same way. |
| **The website** in the same Compose project, nginx on the host or as a container | The website sees nginx from the Compose network, and the backend sees the website from it | Nothing more: both have the subnet as `ForwardedHeaders__KnownNetworks__0`. nginx forwards the site's host name to `127.0.0.1:8081` (or `http://frontend:8080` from a container) with the headers above; every page needs the WebSocket lines. `deploy/staging/nginx/default.conf.template` is a complete example. |
| **Pangolin (Traefik) in Docker on the same host**, as for the real site (D133) | The website sees Traefik from Pangolin's Docker network, which it joins; the backend sees the website | No published port. The website's `ForwardedHeaders__KnownNetworks__0` is the range of Pangolin's network instead of `DOCKER_SUBNET` (`docker-compose.production.yml`). Traefik replaces an `X-Forwarded-For` that a visitor sent, and passes WebSockets by itself. |
| **nginx on the same host, backend without Docker** | Requests from `127.0.0.1` | `ForwardedHeaders__KnownProxies__0=127.0.0.1` |
| **Cloudflare in front of nginx** | Requests from nginx, with `X-Forwarded-For: <client>, <Cloudflare edge>` | `ForwardedHeaders__ForwardLimit=2`, nginx as above (`KnownProxies` or the Compose subnet), and every Cloudflare range in `KnownNetworks` |
| **The frontend server** (Blazor Server, D88) calling the API for its users | Requests from the frontend server, with `X-Forwarded-For: <user>` that it sets itself | The frontend server's address in `KnownProxies` (for example `127.0.0.1` on the same host), or its network in `KnownNetworks` (in the same Compose network it is already in `DOCKER_SUBNET`). `ForwardLimit` stays 1: the frontend calls the API at its internal address (`Api__BaseUrl`), not through nginx. **Without this every per-IP limit is shared by all users**, because every call comes from the frontend's address. |

- **Why the Compose port is on `127.0.0.1` only:** everything that arrives through the published port looks like it comes from the trusted subnet. Published on every address, any client could reach the backend directly and choose its own `X-Forwarded-For`. Keep `127.0.0.1:` in the port mapping and let only the proxy listen publicly.
- **Cloudflare ranges:** take them from https://www.cloudflare.com/ips-v4 and https://www.cloudflare.com/ips-v6 (they change now and then; check them with each update) and list each one, for example `ForwardedHeaders__KnownNetworks__1=173.245.48.0/20`, `__2=…`, after the Compose subnet in `__0`. With Docker, put them in a `docker-compose.override.yml` under `backend.environment`. With `ForwardLimit` 2 the backend reads two hops back: nginx vouches for the Cloudflare edge address, and the Cloudflare range vouches for the client address. A request that reaches nginx without Cloudflare is counted under its own address, because that address is not in a Cloudflare range.
- **Do not** use nginx's `real_ip` module to rewrite the address as well: the backend already does it, and doing it twice loses the hop it checks.
- The website sends its own HSTS header (`Hsts__MaxAgeDays` in `4. frontend/README.md`); the proxy must not add a second one.
- **The frontend server forwards each user's address (D88).** It sets `X-Forwarded-For` to the user's address on every call and sends the API's public host name as `Host` (`Api__Host`), so `AllowedHosts` still holds. It learns the address from its own proxy, which it must trust in turn (`4. frontend/README.md`). Check it after deploying with wrong sign-ins from two networks: each must get its own 429.

## Email

The backend sends 6-digit codes: to confirm an address before a registration or an ID application (D100), for a forgotten password (D103), and to turn off two-factor authentication after a lost phone (D108). **Without a working mail server nobody can register, apply, replace a forgotten password or do the last one;** the backend starts, and warns in the log.

In Development nothing is sent: each email is written to `App_Data/emails` (git-ignored) as a `.txt` and an `.html` file. Open the newest one for the code.

### Setting up Brevo

1. **The domain:** in Brevo, under *Senders, domains, IPs*, add `talentbridge.company` and create the DNS records it shows at the domain's provider:

   | Record | Name | Value |
   |---|---|---|
   | TXT | `talentbridge.company` | `brevo-code:…`, shown by Brevo |
   | CNAME | `brevo1._domainkey` | `b1.talentbridge-company.dkim.brevo.com` |
   | CNAME | `brevo2._domainkey` | `b2.talentbridge-company.dkim.brevo.com` |
   | TXT | `_dmarc` | `v=DMARC1; p=none; rua=mailto:rua@dmarc.brevo.com` |
   | three branding records | as shown by Brevo | as shown by Brevo |

   There must be only one `_dmarc` record. A change can take up to 48 hours until every server sees it. Check a record with `nslookup -type=TXT _dmarc.talentbridge.company`.
2. **The sender:** `TalentBridge <noreply@talentbridge.company>`. Nobody reads answers to it.
3. **The login and the key:** under *SMTP & API*. The key is a secret: it belongs in `.env` or an environment variable on the server, never in the repository, a chat or a command that the shell remembers.
4. **IP blocking for SMTP keys stays off** (*Security*, *Authorized IPs*), as long as the site is sent from an address that can change. With it on, Brevo refuses every address that was not entered by hand. Turn it on only when every server that sends has a fixed address, and enter those first.
5. **Sending** must be activated once by Brevo. Until then it answers "450 Your SMTP account is not yet activated".

The free plan allows 300 emails a day for the whole account. The real site and the staging site share it, so they are limited to 270 and 20 codes.

### Testing it

```bash
docker compose exec backend dotnet backend.dll send-test-email somebody@example.com en
```

It sends a test email in Arabic (`ar`, the default) or English and prints what the mail server said, never the key. Then look at the mailbox, and whether the email landed in the spam folder.

To check only the connection and the login, without sending an email (D122), here 10 times:

```bash
docker compose exec backend dotnet backend.dll check-email-server 10
```

- **"Resource temporarily unavailable"** means that no name server answered in time. The backend tries to reach the mail server up to five times within `Email:TimeoutSeconds` (20). If it still fails now and then, give the containers a second name server (`dns` in the Compose file, as in `docker-compose.staging.yml`). An email that was already handed over is never sent again.

- **Port 587 is blocked** at some hosts. Brevo also takes 2525 (`EMAIL_PORT=2525`), with the same encryption.
- **Another mail service** needs only other settings: server, port, login, key and sender.
- **Before a university is marked as a partner,** send a test email to a real address there. If its mail server refuses or hides the emails, its students cannot register.

## Changing the password

`POST /api/auth/password` with the access token and `{ "currentPassword": "…", "newPassword": "…" }`, plus `"code": "123456"` from the authenticator app when two-factor authentication is on (D92). It answers 200 with a new token pair and revokes every refresh token of the account, so every other session ends within 15 minutes (the access token's lifetime). Anything wrong answers 400 and changes nothing. A sign-in still in progress with the old password is refused, also one that waits for its two-factor code (D94).

**The password standard (D129)** holds for every new password: registration, ID applications, password changes, forgotten passwords, accounts that Admins or representatives make, and the first Admin (`Seed:AdminPassword`). At least 8 characters with a capital letter, a small letter and a number; the letters are English; not one of the most common passwords, also when only capitals, or numbers and symbols at the end, are different; and without the name or the email address of its owner. A new password that breaks a rule answers 400 with the first rule it breaks. Passwords from before it keep working. The rules are in `Auth/PasswordStandard.cs`; the website has the same file, and a test fails when the two differ.

**A forgotten password (D103):** `POST /api/auth/password-reset` with `{ "email": "…", "language": "en" }` sends a code, and `POST /api/auth/password-reset/confirm` with `{ "attemptId": "…", "code": "123456", "newPassword": "…" }` sets the new password, ends every session of the account and answers 204. The first call answers the same, after the same time, for an address without an account. If somebody says that no email comes, look in the log for "An email with a password code was not sent": the answer cannot say it.

## Archiving and deleting accounts

Admins do both in the list of all accounts (D130). Neither works for the own account, for the last Admin who can sign in, or for a university's lead: appoint another lead first.

- **Archive:** `POST /api/admin/accounts/{email}/archive`. Nobody can sign in with the account, and no list shows it. Everything stays. `GET /api/admin/accounts?archived=true` lists the archived ones, and `POST /api/admin/accounts/{email}/restore` brings one back. Use it for somebody who left an organization. The ID retention job works for archived accounts too.
- **Delete permanently:** `DELETE /api/admin/accounts/{email}`, only when the owner asks for it. Answer the request to the address of the account first, to be sure who is asking. It removes everything that belongs to the person alone; submitted solutions, reviews, challenges, answered job offers and conversations keep the name. It cannot be undone, and the backups still hold the data for 14 days.
- The log has one line for each deletion, with the role and the Admin's reference, not the address.
- Keep the request (the email) for at least 14 days: after a restore from a backup the deletion must be done again.
- Somebody whose ID application was rejected has no account. Delete the application itself: `DELETE /api/verifications/{id}`, on the site "Delete application" in the list of rejected applications or on its own page (D132). It removes the picture, the application, the used email code and the email about the decision, and answers 409 for an application that waits or was approved. If the address has several rejected applications, delete each one; the page lists the others. The person can apply again. It cannot be undone, and the backups hold the data for 14 days, as above.

## If the signing key leaks

Whoever has `Jwt:SigningKey` can make access tokens for any account. With a refresh token they once saw, they can also work out the ones that followed it (D94). A new key stops the first at once, but not the second, because sessions go on with their refresh tokens. So do both, in this order:

1. **Change the key and restart the API.** With Docker, put a new value (`openssl rand -base64 48`) in `JWT_SIGNING_KEY` in `.env`, then:

   ```bash
   docker compose up -d backend
   ```

   Without Docker, set `Jwt__SigningKey` and restart the API, on every server that runs it.

2. **Then revoke every refresh token:**

   ```bash
   docker compose exec -T db sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -c "UPDATE \"RefreshTokens\" SET \"RevokedAt\" = now() WHERE \"RevokedAt\" IS NULL"'
   ```

   Without Docker:

   ```bash
   psql -h <host> -U <user> -d <database> -c 'UPDATE "RefreshTokens" SET "RevokedAt" = now() WHERE "RevokedAt" IS NULL'
   ```

   It prints `UPDATE` and the number of tokens it revoked. Everyone signs in again, at the latest when their access token runs out (15 minutes). Doing this before the new key is in use would leave tokens made in between with the old one.

3. **Look for what was done with it:** Admins you did not add (`GET /api/admin/staff`), and resets of two-factor authentication in the `TwoFactorEvents` table.

## Two-factor authentication

Admins must use two-factor authentication with an authenticator app (TOTP, as in Google Authenticator); Representatives, Evaluators and Students may turn it on (D86, D123). The roles come from `TwoFactor:RequiredRoles`.

- **Sign-in:** with 2FA on, `POST /api/auth/login` answers `{ "twoFactor": "Required", "twoFactorToken": … }` instead of the tokens. Send the code to `POST /api/auth/2fa/verify` with that token as the bearer token, as `{ "code": "123456" }` or `{ "recoveryCode": "XXXX-XXXX-XXXX-XXXX" }`, within 5 minutes. If the password changes in the meantime, the token stops working (401) and the user signs in again; a code that was already accepted stays used (D94).
- **Setup:** a role that must use 2FA and has not set it up gets `"twoFactor": "SetupRequired"` and a setup token (15 minutes) that works only for `POST /api/auth/2fa/setup` (the QR code, the `otpauth://` URI and the key to type in) and `POST /api/auth/2fa/confirm` (the first code; answers with the 10 recovery codes, shown once, and the tokens). Its old sessions stop working until setup is done. The first Admin, seeded from configuration, sets it up at the first sign-in. Other roles start setup with their normal access token and their password, `{ "password": "…" }` (D87), so a stolen access token alone cannot turn 2FA on; a wrong password counts against the code limit.
- **Recovery codes:** each works once. `POST /api/auth/2fa/recovery-codes` with a current code makes a new set and cancels the old one. `GET /api/auth/2fa` shows how many are left.
- **Turning it off:** `POST /api/auth/2fa/disable` with the password and a current code; not allowed for a role that requires it.
- **Limits:** 5 wrong codes per account (wrong passwords at the password change count too, D92) and 30 code attempts per IP address in 15 minutes (`RateLimits:TwoFactor…`), then 429 with `Retry-After`.

### Lost authenticator and recovery codes

**A student or an evaluator** can do it alone (D108): on the page that asks for the code, "Lost your phone and your recovery codes?".

1. `POST /api/auth/2fa/reset` with the two-factor token of the sign-in and `{ "language": "en" }` sends a code to the account's email.
2. `POST /api/auth/2fa/reset/confirm` with `{ "attemptId": "…", "code": "123456", "language": "en" }` answers with the time when two-factor authentication is turned off, 48 hours later (`TwoFactor:ResetWait`). A second email tells the owner first; if it cannot be sent, the answer is 503 and nothing is saved.
3. Until then it ends with the button on the page behind that email's link (`POST /api/auth/2fa/reset/cancel` with `{ "token": "…" }`), with a valid code or recovery code at the sign-in, with a new password by email, or with an Admin's reset. Opening the link alone changes nothing.

It is refused for 7 days after a new password by email, so that whoever has only the mailbox cannot open the account. A job looks once a minute for requests whose time has come. `TwoFactorEvents` has `ResetRequested`, `ResetCancelled` and `ResetByOwner`.

**Everybody else,** and whoever cannot wait: an Admin resets the account with `POST /api/admin/accounts/{email}/2fa/reset`, which clears the secret and the recovery codes, ends the account's sessions cancels a request that waits, and records the reset (`TwoFactorEvents`, with the Admin and the time). The user sets 2FA up again at the next sign-in.

- **A Representative:** before resetting, confirm the request with the organization's lead representative (for the lead, with another representative of the organization or a known contact at the organization), by a channel other than the request itself, for example a phone call to a number on record. Do not reset on the strength of an email or a support message alone.
- **An Evaluator or a Student:** confirm the person through their organization or university the same way when in doubt.
- An Admin cannot reset their own 2FA; another Admin does it.

### Break-glass: the last Admin is locked out

When no Admin can sign in, reset an Admin from a shell on the server, with the server's own environment (the same variables as the running API):

```bash
dotnet backend.dll reset-2fa admin@talentbridge.example
```

It resets that account's 2FA, revokes its refresh tokens, writes a `ResetByServerCommand` row to `TwoFactorEvents`, prints the result and exits (0 done, 1 no such account, 2 wrong usage) without starting the web server. It is not reachable over HTTP: only someone with a shell on the server can run it. In a container, run it inside the API's container, for example `docker compose exec <api service> dotnet backend.dll reset-2fa <email>`.

## Backups

The platform keeps its state in four places (D79, D90). Back them up together, every night:

| What | Where | Why it matters |
|---|---|---|
| The database | PostgreSQL (`db-data` volume with Docker) | Everything except the files below. |
| The ID images | `FileStorage:RootPath` (`id-files` volume, `/data/files`) | Pending applications need their image; decided ones are deleted 30 days after the decision (D53). |
| The profile pictures | `Pictures:RootPath` (`pictures` volume, `/data/pictures`) | Photos and backgrounds of the accounts (D124). A removed one is in the backups for up to 14 more days, and so is everything of a permanently deleted account (D130). |
| The backend's Data Protection keys | `DataProtection:KeysPath` (`dataprotection-keys` volume, `/data/keys`) | They decrypt the two-factor secrets (D86). **Losing them locks every user out of two-factor authentication**: every code is refused and every account needs an Admin reset (the last Admin the break-glass command). A database restored without the matching keys has the same effect. ASP.NET adds a new key every 90 days and keeps the old ones, so always back up the whole folder. |
| The frontend's Data Protection keys | The frontend's `DataProtection:KeysPath` (`frontend-keys` volume, `/data/keys`; D90) | They encrypt the sessions kept in browsers and protect the live connections. Losing them signs everyone out (no data is lost); back up the whole folder with the rest. With Docker it is the `frontend-keys` volume. |

Rules:

- **Encrypted.** The backup holds ID images, photos, password hashes and the keys that open the two-factor secrets. Encrypt it before it leaves the process that makes it, to a public key whose private half is kept offline (the example uses [age](https://age-encryption.org); `gpg --encrypt` works the same way). Never keep an unencrypted copy on disk.
- **Away from the server.** Copy each night's files to storage that is not on the database server and that the server cannot delete from (for example a bucket with object lock, or a pull from another machine).
- **14 days, never more than 30.** Delete backups after 14 days, locally and in the remote storage (a lifecycle rule). Nothing may be kept longer than the 30-day ID retention, or deleted ID images and the password hashes of rejected applicants would live on in old backups.
- **Restore before you rely on it.** Run the restore procedure below on a separate machine before the first release and after any change to the setup, and then every few months. A backup only counts once a restore from it has worked.

### Nightly backup with Docker Compose

`deploy/backup.sh` backs up all four (D99). Run it from cron or a systemd timer, as a user in the `docker` group. It streams everything straight into `age`, so nothing unencrypted touches the disk, prints the new backup's folder as its last line and deletes its own backups after 14 days:

```bash
#!/usr/bin/env bash
# /usr/local/bin/talentbridge-nightly: the backup, then a copy to the remote storage
set -euo pipefail
backup=$(/srv/talentbridge/deploy/backup.sh /etc/talentbridge/backup-recipient.txt /var/backups/talentbridge | tail -1)
rclone copy "$backup" "backups:talentbridge/$(basename "$backup")"      # or restic, or scp to a backup host
```

The real site does this with `deploy/production/production.sh` ("The real site"); the copy to another machine is still missing there and must be added before real students.

`backup-recipient.txt` holds the age public key (`age-keygen` makes a pair); the private key is kept offline. A backup is a folder named after its time, with `db.dump.age` (the database, in `pg_dump`'s custom format), `data.tar.age` (the ID images, the profile pictures and the backend's keys) and `frontend-keys.tar.age`. A folder ending in `.partial` was never finished.

- The script fails when `pg_dump` or `tar` fails, not only when `age` does. Let cron or the timer report a failure (an email or a monitor), and check now and then that a new folder appears every night.
- Without Docker the same steps are `pg_dump -Fc` with the app's connection details (from a `~/.pgpass` file, never the command line) and `tar -C <parent> -cf - <files folder> <pictures folder> <keys folder>`.
- The two steps run a few seconds apart, so the files can be slightly newer or older than the database. The restore procedure removes files the database no longer refers to, so this never keeps an ID image beyond its retention.

### Restore

Bring the night's backup folder and the age private key to the server (or to a test machine with the same version and its own `.env`) only for the restore, and remove the key afterwards. `deploy/restore.sh` decrypts as a stream, like the backup, so nothing decrypted is written to disk:

```bash
deploy/restore.sh <backup folder> <age private key file>
```

It checks that every file decrypts, stops the website and the backend, replaces the database, the ID images, the profile pictures and both servers' keys, removes ID images the restored database no longer refers to, signs everyone out (sessions revoked after the backup would otherwise work again) and starts everything. `migrate` then brings an older schema up to date, and the ID retention job deletes images whose 30 days ran out since the backup. Profile pictures that no account has are deleted at startup too.

- It stops at the first failure, including a decryption that fails part way through a pipe, instead of carrying on with half the data. A wrong key or a damaged file stops it before anything is stopped or deleted. If it stops later, fix the cause and run the whole script again; the website and the backend stay stopped until its last step.
- For a large database, where a parallel `pg_restore -j` matters, decrypt the dump to a file on an encrypted disk instead, restore from the file, and delete it afterwards.

Then remove the private key from the server, and check `/health` and an Admin sign-in with a two-factor code (that proves the keys match the database).

Everything after the backup's time is lost, including security changes. Tell the Admins the backup's date and time so they can redo what happened since: accounts disabled or archived, two-factor resets, staff changes, ID decisions. **Accounts and ID applications that were deleted permanently since then are back and must be deleted again** (D130, D132): the requests are in the mailbox of the contact address. Users who used a recovery code since then can use it once more; they can generate new codes.

## Deployment checklist

Before the first release, and after every change to the servers:

1. **Secrets** in environment variables or `.env` (chmod 600), never in files in the repository: database password, `Jwt__SigningKey`, the email login and key, the seed Admin only for the first start (see "Production settings").
2. **Host names:** `AllowedHosts` set to the API's public host name (D74); `Cors__AllowedOrigins__0` only if a browser calls the API directly (the Blazor Server frontend does not).
   - The real site is `https://talentbridge.company`; `www.talentbridge.company` redirects to it (D133). The names are in `deploy/production/site.env`.
3. **Reverse proxy:** TLS at nginx, WebSockets passed on; the backend's `ForwardedHeaders` lists nginx (or the Compose subnet) **and the frontend server** (D71, D88; "Reverse proxy"); the ports of the backend and the website published on `127.0.0.1` only, or not at all, as on the real site.
4. **Frontend:** `Api__BaseUrl` (the backend's internal address), `Api__Host` (the API's public host name), `DataProtection__KeysPath` on a persistent volume, its own `ForwardedHeaders` for nginx, `AllowedHosts` (`4. frontend/README.md`). With Docker Compose all of it comes from `SITE_HOST`, `API_HOST` and `DOCKER_SUBNET` in `.env`.
5. **Per-IP limits work per user:** wrong sign-ins from two different networks each get their own 429.
6. **Persistent folders:** the ID images, the profile pictures, the backend's keys and the frontend's keys on persistent volumes (`id-files`, `pictures`, `dataprotection-keys`, `frontend-keys` with Docker Compose), writable only by the apps' accounts (D85, D90).
7. **Migrations** with the bundle before the backend starts (D76).
8. **Backups:** `deploy/backup.sh` running every night, its folder copied off the server, the private key offline, and a restore with `deploy/restore.sh` tried on another machine (D79, D99, "Backups").
9. **Health:** `/health` answers 200 with the public `Host` header (D77); the AI services Healthy if they are deployed.
10. **First Admin:** signed in with two-factor authentication set up and the recovery codes stored offline; `SEED_ADMIN_*` removed afterwards (D86).
11. **HSTS:** 7 days for the first weeks, then 365, for the API and the website (D74).
12. **Email (D100):** `EMAIL_LOGIN` and `EMAIL_KEY` set, the server reaches the mail server (the test command under "Email"), and a test email arrived outside the spam folder. A test email reached a real address at a university **before** it is marked as a partner.
13. **Privacy policy and terms (D126):**
    - Emails to support@talentbridge.company arrive with somebody who answers them. On 30 Dec 2026 the domain had no MX record, so nothing sent there could arrive.
    - The legal review is done, and nothing is marked as open in either page.
    - The review has settled whether people must agree to the terms when they register. Today the forms only link to both pages. If they must, the form needs a box to tick, and the site has to store when somebody agreed and to which version.
14. **After the showcase:** all of its data deleted and every secret made new, as in "From the showcase to real students" (D133). Copies of the backups go to a machine outside the VM.
15. **Staging first:** the same commit runs on the staging site and passes its `check` there (D99, "Staging site"). The staging site's settings, certificate, accounts and backup key are never used for the real site.

## Health

`GET /health` needs no token and tells a load balancer, Docker or a monitor whether to send traffic to this instance (D77):

```json
{ "status": "Degraded", "checks": { "database": "Healthy", "textAi": "Degraded", "idAi": "Degraded" } }
```

| Check | Fails as | What it means |
|---|---|---|
| `database` | Unhealthy, answer **503** | PostgreSQL cannot be reached with the app's connection string within `Health:DatabaseTimeoutSeconds` (5). Take the instance out of rotation. |
| `textAi`, `idAi` | Degraded, answer **200** | The AI service is not configured, answers an error, or does not answer its own `GET /health` within `Health:AiTimeoutSeconds` (3). The platform keeps working without it (D38, D53): challenges wait for an Admin check, ID applications get no AI flag. |

- The overall status is the worst check: `Healthy`, `Degraded` (200) or `Unhealthy` (503). Treat only 503 as down. A Degraded answer is worth an alert, not a restart.
- The answer holds only these names and statuses: no error messages, addresses or timings. It is never cached (`Cache-Control: no-store`).
- Each call checks the database and both AI services, so calls are limited per client address: `RateLimits:HealthPerIp` (60) per `RateLimits:HealthWindowMinutes` (1), answered with the usual 429, `Retry-After` and ProblemDetails. Probe every 10–30 seconds. Docker's own health check runs inside the container against `127.0.0.1`, which has a counter of its own (the probe sends no `X-Forwarded-For`, and loopback is not a trusted proxy unless listed), so outside callers can never use up its allowance. A monitor behind the reverse proxy is counted under its own address once the proxy is listed in `ForwardedHeaders` (D71).
- `Logging:LogLevel:Microsoft.Extensions.Diagnostics.HealthChecks` is `Error`, so a missing AI service does not write a warning on every probe; an unreachable database is still logged.
- `AllowedHosts` (D74) applies to `/health` too: a probe that sends `Host: localhost` gets 400 when `AllowedHosts` lists only the public name. Probe with the public host name (`curl -H "Host: api.talentbridge.example" http://127.0.0.1:8080/health`) or add the probe's host name to `AllowedHosts`.

## Logs

Every log entry is redacted before it is written (D73), whatever the log level: tokens (including the hub's `access_token` in request URLs), passwords, emails, file paths, ID image keys and long random values become `[redacted]`, and logged exceptions keep their types and stack frames with their messages redacted. Names cannot be recognized in free text, so the backend never puts one in a log message or an exception message. Keep `Logging:LogLevel:Microsoft.AspNetCore` at `Warning` (the default) in production; the redaction still applies if it is raised to find a problem.

Docker keeps at most five files of 10 MB for each container and then replaces the oldest lines (`x-logging` in `docker-compose.yml`, D126). The proxy's log has the visitors' IP addresses, so limit it on the real server too, and leave out the query strings, as in `deploy/staging/nginx`. The privacy policy describes both.

## Errors

Every error answer is a ProblemDetails body (`application/problem+json`, D72) with `status`, `title` and a `traceId`, whether a controller refused the request (400, 403, 404, 409), sign-in is missing (401), the route or method is unknown (404, 405) or a rate limit refused it (429). Outside Development an unexpected exception answers 500 with only "Something went wrong on our side. Try again later." and the `traceId`: no exception message, stack trace or file path reaches the client. The exception is written once to the error log with the same trace id (its messages redacted, see Logs), so a user can quote the id and it leads straight to the log entry. In Development the detailed exception page is shown instead.

## API documentation (development only)

- Swagger UI: `http://localhost:5076/swagger`
- OpenAPI document: `http://localhost:5076/openapi/v1.json`

Sign in with `POST /api/auth/login`, press **Authorize** and paste the `accessToken`. Locked endpoints show a padlock. Every endpoint has a summary, and every request body has an example with invented people (D112). A new endpoint needs both: a `<summary>` on its action, and an example for its request type in `Common/OpenApiSetup.cs`. `ApiDocsTests` fails without them. Neither page is served outside the Development environment.

## Tests

The API tests in `backend.Tests` run the real HTTP pipeline against a separate database, `talentbridge_test`, on the same server as `ConnectionStrings:Default`. The database is dropped, created and migrated on every run, and the development database is never touched. To use another server, set the `TALENTBRIDGE_TEST_CONNECTION` environment variable. The AI services are replaced by fakes.

```bash
dotnet test backend.Tests
```

Run it from the repository root. A full run takes 10 to 20 minutes (460 tests on 31 December 2026).

Parts of it can run at the same time, each with its own database. Build once, then start each part in its own terminal with `TALENTBRIDGE_TEST_PART` set to a different value (letters and digits), for example `1`:

```bash
TALENTBRIDGE_TEST_PART=1 dotnet test backend.Tests --no-build --filter "FullyQualifiedName~.TeamsTests."
```

The rate-limit and forwarded-header tests are marked `Category=Limits` (D83), and the migrations bundle test, which builds a real bundle (about a minute) and needs `dotnet tool restore` to work, is marked `Category=Slow` (D76). While working on something else, run the rest only:

```bash
dotnet test backend.Tests --filter "Category!=Limits&Category!=Slow"
```

Run the full suite before committing changes to the limits, the proxy settings, the startup checks or the migrations; CI always runs everything.

### CI

GitHub Actions runs on every push and pull request, on any branch (D80):

- **`.github/workflows/ci.yml`**, job *Backend tests*: every test, `Limits` and `Slow` included, against a PostgreSQL 18 service container, through `TALENTBRIDGE_TEST_CONNECTION` (a database named `talentbridge_test` on a throwaway server). It runs `dotnet tool restore` first for the bundle test. The totals (for example "181 total, 181 passed") appear as a notice on the run and in the job summary; the test results (`.trx`) are kept as an artifact for 14 days, also when a test fails.
- **`ci.yml`**, job *Frontend*: builds the Blazor app and runs `frontend.Tests` (the API client: the user's address on every request, tokens, refresh, errors), with the totals as for the backend.
- **`ci.yml`**, job *Backend images*: checks that `docker-compose.yml` and `docker-compose.staging.yml` parse (with dummy values) and the scripts in `deploy/` (ShellCheck, Python syntax), then builds the `runtime` and `migrate` images without pushing them.
- **`ci.yml`**, job *Frontend image*: builds the website's image and starts it once in Production mode behind the staging site's nginx, without a backend: both containers must become healthy, and `/health`, the sign-in page and Blazor's script must arrive over HTTPS (D99).
- **`.github/workflows/ai-images.yml`**: builds the AI images, downloads the models and starts both AI services, which must not reach the internet and must refuse damaged files (D111). Only when something under `ai/` or `docker-compose.yml` changes, because all of this is large.

When a job fails, the run's page shows the names of the failed tests or the containers' last messages; the full logs need a signed-in GitHub account.

No secrets are needed. The workflows can also be started by hand from the Actions tab (*Run workflow*). The frontend is built and tested by the *Frontend* job since the duplicate files were removed (item 13).

Every action is pinned to a full commit SHA, with its version as a comment (`actions/checkout@<sha> # v7.0.1`), so a moved tag cannot change what runs. `.github/dependabot.yml` opens a pull request each week when an action has a new release; check its release notes before merging.
