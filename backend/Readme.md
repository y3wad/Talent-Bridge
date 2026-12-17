# TalentBridge backend

ASP.NET Core (.NET 10) Web API with EF Core and PostgreSQL. The live support chat is a SignalR hub at `/hubs/support`.

## What you need

- .NET 10 SDK
- PostgreSQL (developed on 18)
- `dotnet-ef` for migrations: `dotnet tool install --global dotnet-ef`
- Optional: the two AI services in `ai/text-service` and `ai/id-service` (see their READMEs). Without them the backend still works: challenges are checked by its own rules only, and student ID applications wait for an Admin without an AI result.

## Settings

Secrets live in user secrets, never in `appsettings.json` or in git. From the `backend` folder:

```bash
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=talentbridge;Username=<user>;Password=<password>"
dotnet user-secrets set "Jwt:SigningKey" "<a random string of at least 32 characters>"
dotnet user-secrets set "Seed:AdminEmail" "<the first Admin's email>"
dotnet user-secrets set "Seed:AdminName" "<the first Admin's name>"
dotnet user-secrets set "Seed:AdminPassword" "<the first Admin's password>"
```

Browsers may call the API and the support hub only from the origins in `Cors:AllowedOrigins` (D69): exact origins such as `https://app.talentbridge.example`, no wildcard. Development allows the frontend's local addresses (`appsettings.Development.json`); with no origin listed, no cross-origin call is allowed. A wildcard or a value that is not an origin stops the startup.

The first Admin is created on startup when no Admin exists. To use the AI services, set `Ai:BaseUrl` (text service, for example `http://localhost:8765`) and `IdVerificationAi:BaseUrl` (ID service, for example `http://localhost:8766`).

## Run

```bash
cd backend
dotnet ef database update
dotnet run --launch-profile http
```

The API listens on `http://localhost:5076`.

## API documentation (development only)

- Swagger UI: `http://localhost:5076/swagger`
- OpenAPI document: `http://localhost:5076/openapi/v1.json`

Sign in with `POST /api/auth/login`, press **Authorize** and paste the `accessToken`. Locked endpoints show a padlock, and the main requests have example bodies. Neither page is served outside the Development environment.

## Tests

The API tests in `backend.Tests` run the real HTTP pipeline against a separate database, `talentbridge_test`, on the same server as `ConnectionStrings:Default`. The database is dropped, created and migrated on every run, and the development database is never touched. To use another server, set the `TALENTBRIDGE_TEST_CONNECTION` environment variable. The AI services are replaced by fakes.

```bash
dotnet test backend.Tests
```

Run it from the repository root. A full run takes about four to five minutes.
