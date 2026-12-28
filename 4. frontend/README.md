# TalentBridge frontend

Blazor Server app (.NET 10) with the TalentBridge pages, in Arabic and English. Every page is interactive over a live connection to this server, and this server calls the backend API for each user: browsers never call the API themselves (D88). The installable PWA is future work.

## Run

Start the backend first (`backend/Readme.md`, "Run"; it listens on `http://localhost:5076`), then, from this folder:

```bash
dotnet run
```

and open http://localhost:5049. In Development, `appsettings.Development.json` points `Api:BaseUrl` at the backend, and the Data Protection keys stay in the user profile.

## Settings

Set them as environment variables (a double underscore for each `:`):

| Setting | Required | What it is |
|---|---|---|
| `Api__BaseUrl` | Always (Development has it in `appsettings.Development.json`) | The backend's address **as this server reaches it**, for example `http://127.0.0.1:8080`, or `http://backend:8080` inside Docker Compose. The startup stops without it. |
| `Api__Host` | When `Api__BaseUrl` is not the API's public host name | The API's public host name (for example `api.talentbridge.example`), sent as the `Host` header so the backend's `AllowedHosts` accepts the call (D74). |
| `Api__TimeoutSeconds` | No (30) | How long one API call may take. |
| `DataProtection__KeysPath` | Outside Development | A private, persistent folder for this server's Data Protection keys (D90). The startup stops when it is missing or not writable. See "Sessions". |
| `ForwardedHeaders__KnownProxies__0`, `ForwardedHeaders__KnownNetworks__0`, `ForwardedHeaders__ForwardLimit` | Behind a reverse proxy | The proxy in front of **this** server, as for the backend (D71). Only its `X-Forwarded-For` is believed. |
| `AllowedHosts` | Outside Development | The frontend's public host name. |

## The user's address and the API's per-IP limits (D88)

The backend limits sign-in, registration, ID applications, two-factor codes and more **per IP address** (D70, D82, D86). Because this server makes the calls, the backend would see this server's address on every call, and all users would share one limit: a few failed sign-ins would block everyone. So:

1. This server learns the user's address from the page request (`HttpContext.Connection.RemoteIpAddress`). Behind a reverse proxy it must trust that proxy (`ForwardedHeaders` above), or it would see the proxy's address.
2. `App.razor` passes the address into the interactive part as a root component parameter. Blazor protects those parameters with Data Protection, so the browser cannot change it.
3. The API client (`Api/ApiClient.cs`) sets `X-Forwarded-For: <user's address>` on **every** request (sign-in, refresh and sign-out included), replacing any other value.
4. **The backend must list this server** in `ForwardedHeaders:KnownProxies` (its address) or `KnownNetworks` (its network), so it believes the header from this server and from no one else. See `backend/Readme.md`, "Reverse proxy" and "Deployment checklist".

`frontend.Tests` checks steps 3 and 4's frontend side: every request carries the address, it cannot change once set, and none is invented when it is unknown (the call is then counted under this server's address, and a warning is logged). The backend's side (`ForwardedHeadersTests`) checks that clients behind a known proxy are counted separately and that anyone else's header is ignored.

**Check after deploying:** sign in with a wrong password from two different networks (for example a phone without Wi-Fi and a computer). Each gets its own 429 after the limit; if the second is blocked by the first's attempts, the backend does not trust this server yet.

## Sessions (D90)

- After sign-in the **access token** stays in this server's memory for that tab's connection and is renewed shortly before it runs out (15 minutes).
- The **refresh token** is also kept in the browser, encrypted with this server's Data Protection keys: with "Remember me" in local storage (kept until it expires, 14 days), otherwise in session storage (it ends with the tab). A page reload reads it back and signs in again.
- When the API refuses the refresh token (expired, revoked, account disabled), the session ends and the user is sent to sign in, then back to the same page.
- **The Data Protection keys must persist and be backed up.** They encrypt the stored sessions and protect the interactive connections. Lost keys sign everyone out (stored sessions can no longer be read) but lose no data. Keep `DataProtection__KeysPath` on a persistent volume, readable only by this server's account, and include it in the nightly backup (`backend/Readme.md`, "Backups").
- **Tabs:** with "Remember me", tabs of the same browser share one refresh token; before renewing, a tab reads the browser's copy and uses the newer one if another tab renewed it already. Tabs that renew at the same moment (for example when the browser restarts and reopens them) all send the same token, and the backend gives them the same new one within 10 seconds (D94). Still open: a tab duplicated without "Remember me" has its own copy of the token and renews later, which the backend takes as a stolen token, so it ends every session of the account and the user signs in again. That is fixed next, before the release (`CHANGE_PLAN.md`, "Frontend phase", step 8).

## Errors (D91)

`Components/Shared/ApiProblem.razor` shows a failed call: a short message by status in the language of the page (validation 400, 401, 403, 404, 429, 500 and an unreachable API), the API's English title, the field errors and the trace id to quote to support. For 429 it counts down `Retry-After` and the form stays disabled until then (`ApiProblem.Blocks`).

## Arabic and English (D95)

Every header has the switch (`Components/Shared/LanguageSwitch.razor`). It works without a reload and keeps what was typed. The choice is kept in the browser (`tb-language` in local storage); the default is Arabic.

**To write a page in both languages:**

1. Add `@attribute [Translated]` and `@inherits TranslatedComponent` (a layout: `@inherits TranslatedLayout`). Without the attribute the page, layout included, is shown in Arabic, right to left, whatever the visitor chose.
2. Write every text as `@L.T("عربي", "English")`: the title in `<PageTitle>`, placeholders, `aria-label`, `alt` and texts in `@code` too. Read them when the page is drawn, not into a field once, or they stay in the old language.
3. Format with `L.Date(...)`, `L.Time(...)` and `L.Number(...)`.
4. Text that people wrote (names, challenges, feedback) is shown as typed, with `dir="auto"` on its element or field.
5. Show a category with `L.Category(name)`. Send and compare the stored English name: the AI service matches on it. Arabic names of the 27 default categories are in `Data/CategoryNames.cs`.
6. In the CSS use `inline-start` and `inline-end`, not left and right. For the rest use `html[dir="ltr"]`. The icons `arrow-left` and `chevron-left` mean "forward" and are turned round in English.
7. Clean up in `OnDispose()`, not in a `Dispose()` of your own.

Form messages such as "This field is required" are in `wwwroot/js/app.js`, because the browser would write them in its own language.

`frontend.Tests/TranslationTests.cs` checks the marked pages, the layouts and the shared components: it fails when Arabic text is outside `T(...)`, and when a page drawn in one language shows text in the other.

## Sign-in and roles

`/login` signs in every role. After the password it asks for a code from the authenticator app or a recovery code, or, for Admins and Representatives whose two-factor authentication is not set up yet, shows the QR code, confirms the first code and shows the 10 recovery codes once (D86). ID applicants whose application is not approved see its status. Each role has its layout and home page; a layout shows its pages only to its role (`RoleGuard`) and sends others to their own home page:

| Role | Home | Layout |
|---|---|---|
| Student | `/dashboard` | `AppLayout` |
| Representative of a company | `/company` | `CompanyLayout` |
| Representative of a university (lead or college) | `/university` | `UniversityLayout` |
| Evaluator | `/evaluator` | `EvaluatorLayout` |
| Admin | `/admin` | `AdminLayout` |

## Tests

From the repository root:

```bash
dotnet test frontend.Tests
```

CI runs them on every push (`.github/workflows/ci.yml`, job *Frontend*).

## Pages and scope

What each role needs and what is done: `Documentation/FRONTEND_GAPS.md`, with the languages and the data of each page. Before the release, a page that still shows sample data or has only one language is taken out of the menus and cannot be opened (D96). Pages still on the design prototype's mock data (`Data/Lists.cs`, `Services/*State.cs`) are replaced role by role.
