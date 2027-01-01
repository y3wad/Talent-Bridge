# TalentBridge backend: agreed change plan

This file hands off the decisions made in a planning chat on 15 Dec 2026, updated with the decisions made while reviewing Step 3 the same day. Read it fully before changing anything. **What is being done now, in which order: [Current work order](#current-work-order-30-dec-2026-evening).**

## Ground rules

- Scope was **backend only** (ASP.NET Core, EF Core, PostgreSQL / Npgsql) until 26 Dec 2026; the frontend in `4. frontend/` follows in its own phase (below). Backend changes update their documents in the same commit (`CLAUDE.md`).
- The **V2 docs are the source of truth**: `Documentation/Architecture/DataBase_Archeticture/DATABASE_V2.md`, `Documentation/Architecture/Software_Architecture/DOMAIN_MODEL_V2.md`, `FUNCTION_DIAGRAM.md`, `SEQUENCE_DIAGRAMS.md`, `USE_CASE_DIAGRAM.md`, `Documentation/PROJECT_PLAN.md`.
- Every code change must be reflected in those docs in the same change, and vice versa.
- **Every decision is recorded in `Documentation/DECISIONS.md`** (the decision log, part of the site documentation), with its reason and the docs it affects, and reflected in this file. Keep both up to date as work proceeds. Entries marked `(Dn)` below point to that log.
- Do not deviate from this plan or the docs. If something is unclear or two sources conflict, **stop and ask the user** before acting.
- C# naming everywhere (PascalCase entities, plural PascalCase tables from `DbSet` names, PascalCase columns). Enums stored as text. Timestamps `DateTime` in UTC (`timestamptz`).
- Work step by step and show the user each step before moving on.

## Progress

| Step | Status |
|---|---|
| 0. Apply `step1-entities.patch` and build | Done 15 Dec 2026. Applied cleanly on `dddc20d`; builds with 0 errors, 0 warnings, no fixes needed |
| 2. Housekeeping | Done 15 Dec 2026. `BackEnd/` → `backend/`, old docs in `Documentation/Old/`, links fixed |
| 3. Update the V2 docs | Done 15 Dec 2026. V2 docs updated after review; decision log `Documentation/DECISIONS.md` (D1–D27) started; note added to `TalentBridge AI Model.docx` |
| 4. Entities, `AppDbContext`, migration | Done 16 Dec 2026. Entities and `AppDbContext` match the V2 docs (builds, 0 warnings); `InitialSchema` migration created with `ON UPDATE CASCADE` for the 12 email foreign keys; applied to a fresh local PostgreSQL 18.7 (23 tables, cascades and check constraints verified) (D28) |
| 5. APIs, tests, Swagger | Done 17 Dec 2026. Authentication, accounts and roles done 16 Dec 2026: register (partner students), login (incl. application status for applicants), JWT access + rotated refresh tokens (`RefreshTokens` table, `AddRefreshTokens` migration with `ON UPDATE CASCADE`), immediate disabling, Admin staff and disable/enable endpoints, first Admin seeded from configuration; 26 smoke checks passed against local PostgreSQL (D29–D33). Challenges API and AI hooks done 16 Dec 2026: post, edit, close, browse/search/filter with visibility rules, categories (seeded, Admin-edited) and skills by name, template rules in the backend, AI client (classify, quality, recommend) with PendingReview and fallback, Admin unblock and manual review; 53 smoke checks passed with a stub AI service (D34–D39). Review changes 16 Dec 2026: students browse only running challenges, ended ones reachable only by students whose team submitted (D40); thorough template with goals, objectives, list sections, stricter rules and optional difficulty, effort and team size (`ChallengeTemplateV2` migration, D41); 78 smoke checks passed. Teams and submissions API done 16 Dec 2026: teams with invitations (accept, decline, cancel), remove and leave; one submission per team, editable until the deadline, every member eligible, team size check; submission lists for the posting organization and the student profile (D42–D44). Review changes 16 Dec 2026: a team belongs to one challenge (one team per student per challenge), members change only while forming, are fixed from submission to result and recorded with the submission (`SubmissionMembers`), and student history comes from that record (D46, replaces D45); representing a university needs a university representative's approval (D47). One `TeamsAndSubmissions` migration; 117 smoke checks passed, challenges checks re-run (78). Evaluations, rewards and job offers API done 16 Dec 2026: review after the deadline or once the challenge is closed; one evaluation per evaluator (score 0–100, "What worked well", "What to improve"), editable until the result; organizations and Admins see evaluations and score summaries, students see only their own team's feedback texts once the result is out; `Rejected` only for invalid work, new `NotSelected` status for valid non-winning submissions, and both `Winner` and `NotSelected` count as participation; selecting a winner needs at least one described reward and every other submission evaluated or rejected, runs in one transaction with a row lock, marks the others `NotSelected` and closes the challenge; composite foreign key keeps the winning team inside its challenge; Admins change or delete any reward, with the change recorded and attached offers kept on their own (D52, `RewardAdminEdits` migration); job offers from company representatives and evaluators, attached offers to any of the recorded members (one, several or the whole team, at the company's choice), list of received offers, answer, withdraw pending recipients (D48–D52). Migrations `EvaluationsRewardsJobOffers` and `RewardAdminEdits`; 102 smoke checks passed, teams (117) and challenges (78) re-run. Student verification API done 16 Dec 2026: public university list that narrows as the applicant types (`GET /api/universities?search=`; with no match the typed name is kept); applications with a student ID image (JPEG, PNG or WebP up to 5 MB, checked by content, private file storage under random keys, limited to 5 attempts per email per 15 minutes with a wider per-IP guard), flag from a separate ID verification AI (`IdVerificationAi`, `/verify-id`), Admin list, detail with earlier attempts, image view and review in one locked transaction (rejection note required; approval may link a listed university instead of creating the typed one), retention job deleting images 30 days after the decision (D53). `StudentVerificationRules` migration (check constraints); 83 smoke checks passed, challenges (78), teams (117) and evaluations (102) re-run. Support threads API done 16 Dec 2026: open (representative for themself, Admin naming the representative and assigned), list, detail and messages over REST and the SignalR hub `/hubs/support` (token in the query string; staff, organization and thread groups; `MessageAdded`, `ThreadUpdated`, `ThreadOpened`, `ThreadListChanged`; account re-checked on every hub call), any Admin replies, Admin assign, close and reopen, reporting a student (D54). Then university colleges (D55): Admin organization management and lead appointment, the lead's colleges and college representatives, majors (optionally linked to a challenge category), students' majors, the college-scoped read-only student list (D22), college-scoped threads with university-wide ones for the lead, moving threads between scopes, live connections that follow access changes. Then major changes and transfers (D56): students pick their major once, college representatives change it within their college, transfers between colleges that the receiving college accepts, the lead and Admins change it directly; ID applicants' majors checked and corrected by the Admin at review; replacing a lead moves or removes (disables) the old one; a transfer whose student's major already changed closes quietly. Oversize ID photos (up to 25 MB read in full) get a clear "make it smaller and upload it again" error instead of a dropped connection (D57). `SupportThreadReports`, `UniversityColleges` and `MajorTransfers` migrations; 220 support and organization smoke checks passed (50 of them live hub checks), verification (95), challenges (78), teams (117) and evaluations (102) re-run. AI services done 17 Dec 2026, in `ai/` (Python FastAPI):
  - **Text AI (D58):** multilingual-e5-base, calibrated on English and Arabic challenges: at most three categories, or "unclear"; copies, filler and vagueness. It keeps challenge vectors in SQLite, and the backend re-syncs them at startup, every 6 hours and on `POST /api/ai/index-sync`.
  - **Copy check (D60):** only the same organization's open challenges block; a match with another organization becomes an Admin-only note (`ChallengeAdminNotes` migration). At a university, only the same college's open challenges block (D65).
  - **Evaluator accounts (D63, 17 Dec 2026):** Admins and a company's representatives add evaluators and disable or enable them; the organization detail lists them.
  - **College scope (D64, 17 Dec 2026):** a university's challenges and evaluators belong to its colleges (`CollegeScopedChallengesAndEvaluators` migration). The college's representatives and evaluators (and the lead and Admins) manage and review its challenges; college representatives add, rename, disable and enable their college's evaluators, the lead only for a college without one.
  - **Representation (D66, 17 Dec 2026):** a team's request to represent its university is decided by the lead or by the representatives of the college of the team leader's major.
  - **Verification review (D67, D68, 17 Dec 2026):** when the Admin links another university on approval, the major is matched by name there; student and applicant names collapse repeated spaces.
  - **Admin edits (D62, 17 Dec 2026):** Admins edit (also closed challenges), close and re-categorize any challenge; their edits skip the checks and open the challenge, and the new text is re-sent to the text AI. Admins still do not post.
  - **ID AI (D59):** Community Forensics on face, text and full-card crops, plus MRZ, barcode, name, metadata and screen-photo checks. The backend sends the applicant's name and university.
  - **Tests:** 18 text and 38 ID service tests pass, with the real models too. The end-to-end check against the backend passed: 12 text and 5 ID checks.
  - **Note:** the earlier smoke-test scripts were lost when the scratch folder was cleared; the next step replaces them with tests in the repository.

  - **API tests (D61, 17 Dec 2026):** `backend.Tests`, an xUnit project over the real HTTP pipeline against a separate local `talentbridge_test` database (rebuilt each run, emptied before each test), with fake AI services. Every lost smoke suite is rebuilt: authentication, challenges, evaluations, college scope, teams, verification, support (REST and the live hub over WebSockets with the token in the query string) and organizations (representatives, the lead, colleges, majors, student list, major changes and transfers); 89 tests pass with `dotnet test backend.Tests`.
  - **Swagger (D61, 17 Dec 2026):** Swagger UI at `/swagger` over the built-in OpenAPI document `/openapi/v1.json`, in Development only (a test checks neither is served elsewhere). XML comments give the descriptions, locked endpoints carry the JWT bearer scheme for the Authorize button, and the main requests have example bodies. Run and test instructions are in `backend/Readme.md`. No CI for now. |
| 6. Backend completion pass (production readiness) | Planned 17 Dec 2026 (D69–D81). Done one item at a time, each shown before the next, with tests where it makes sense:
  1. **CORS (D69):** origins from `Cors:AllowedOrigins`, explicit only, with credentials for the hub; no wildcard.
  2. **Auth rate limits (D70, changed by D82):** login: 60 per IP per minute, 10 failures per email and IP in 15 minutes (reset on success), and above 50 failures per email in an hour a 2–5 s slowdown instead of a block; registration: 100 per IP (trusted networks higher) and 5 per email in 15 minutes; refresh: 120 per IP per minute. 429 ProblemDetails with Retry-After; bounded in-memory counters, per instance.
  3. **Forwarded headers (D71):** `UseForwardedHeaders` first, trusting only `ForwardedHeaders:KnownProxies`/`KnownNetworks`.
  4. **Errors (D72):** `AddProblemDetails` + `UseExceptionHandler` outside Development: ProblemDetails with a trace id, no stack trace; details only in the logs.
  4a. **Faster tests (D83, changed by D84):** measured first; the per-test reset deletes rows in foreign-key order instead of `TRUNCATE` (0.8 s down to milliseconds), the bounded-counter test is made smaller (30 s down to a few seconds), and no API instances are shared, since starting one costs under 0.2 s; the slow limit tests are marked `Category=Limits`; a documented fast local run, while CI runs everything. Full run 4 min 28 s down to about 3 minutes.
  5. **Logs (D73):** `access_token` redacted from logged URLs; no tokens, passwords, ID names, image keys or file paths in logs; exception messages in the D72 error log redacted (emails, names, file paths, tokens); checked by a test.
  6. **HSTS (D74):** `UseHsts` outside Development, max-age from `Hsts:MaxAgeDays` (default 365; 7 for the first deployment, raised after a few stable weeks; the frontend's domain gets its own header from its proxy); production `AllowedHosts` documented; tested through a known proxy and with a host list.
  7. **Production configuration (D75):** environment variables, documented in `backend/Readme.md` (required, first start only, depending on the setup, an example file); startup errors for missing secrets name the environment variable.
  7a. **Two-factor authentication (D86):** TOTP with Otp.NET and QR codes with QRCoder; required for the roles in `TwoFactor:RequiredRoles` (Admin, Representative), optional for the others; secret encrypted with Data Protection, keys in `DataProtection:KeysPath` (checked at startup like D85, documented for backups); 2FA and setup tokens instead of normal tokens until a code is given; replay protection per time step; 10 hashed recovery codes; per-account and per-IP code limits; turning off with password and code; Admin reset recorded and revoking sessions (a Representative's reset confirmed with the organization's lead first); a break-glass `reset-2fa` server command for a locked-out last Admin; setup with a normal access token needs the password (D87); redaction and log tests extended. One migration. Order: packages and settings; migration; TOTP and token services; endpoints; enforcement for required roles; limits; Admin reset; redaction; tests; docs and sequence diagrams.
  7b. **Startup checks (D85):** outside Development, an empty or unwritable `FileStorage:RootPath` stops the startup; `AllowedHosts` `*` and an empty CORS list log a warning.
  8. **Migrations (D76):** `dotnet ef migrations bundle` as a deploy step, documented. Done 17 Dec 2026: a design-time `DbContext` factory reads only the connection string (`ConnectionStrings__Default`, then user secrets), so `dotnet ef` and the bundle never run the startup checks or need `ASPNETCORE_ENVIRONMENT=Development`, and prints the target host and database (never the password) before anything runs; self-contained linux-x64 bundle built into `artifacts/`, tried against an empty test database; `backend/Readme.md` "Migrations" section.
  9. **Health (D77):** `GET /health` with a database check; the AI services reported as Degraded when down, never failing the check. Done 17 Dec 2026: ASP.NET Core health checks with timeouts from `Health:*`, only names and statuses in the answer, 503 only for the database, the per-probe Degraded warning kept out of the logs, a per-IP limit (`RateLimits:HealthPerIp` 60 a minute) that the in-container Docker probe never reaches; `backend/Readme.md` "Health" section, including probing with an allowed host name.
  10. **Docker (D78):** Dockerfiles for the backend and both AI services; `docker-compose.yml` with PostgreSQL 18, volumes for the database and the ID files, the AI services in an optional profile. The Compose network's subnet is pinned and listed in `ForwardedHeaders:KnownNetworks`; `backend/Readme.md` documents the proxy settings for nginx on the same host (`127.0.0.1` in `KnownProxies`) and for Cloudflare in front of nginx (`ForwardLimit` 2 plus Cloudflare's published ranges). Done 18 Dec 2026, tested on the staging VM (backend checks, each AI service alone, then everything together, all Healthy); fixes from the test: bundle builds without a connection string, the GSSAPI library in the `migrate` image, pip retries, and a socket timeout around the ID AI's model download so a stalled download restarts the container instead of hanging it. See D78 details.
  11. **Backups (D79):** PostgreSQL and ID file backups documented, within the 30-day ID retention. Documented 18 Dec 2026: database, ID images and Data Protection keys together; encrypted with `age`, away from the server, 14 days; nightly Docker script; restore procedure with orphan-file cleanup and a forced sign-out; `pg_dump`/`pg_restore` tried locally on the test database. Done 19 Dec 2026: the full Docker backup with `age` and a restore into a fresh Compose project tested on the staging VM; one README fix (start the database first on a fresh project). The restore then made a streaming script (`set -euo pipefail`, nothing decrypted on disk, a decrypt check before anything is deleted) and tested again on the VM, including a wrong key.
  12. **CI (D80):** GitHub Actions runs `backend.Tests` against a PostgreSQL service on every push and builds the images (changes D61). The frontend was left out at first: its build job (added 26 Dec 2026, D89) had to wait until item 13 removed the duplicate files in `4. frontend/Components/Pages/Company/` (a second copy of `App.razor`, `Routes.razor`, `_Imports.razor`, `Shared/`, `Student/` and `University/`, uploaded on 17 Dec 2026, which stops the build). Done 24 Dec 2026: `ci.yml` (all backend tests against `postgres:18`, the compose file checked, the backend images built) and `ai-images.yml` (the AI images when `ai/` changes), actions pinned to commit SHAs, Dependabot weekly; first runs green, 181 of 181 tests passed. See D80 details.
  13. **Build output (D81):** the committed `4. frontend/bin` and `obj` files untracked; `.gitignore` already covers `bin/` and `obj/`. Untracked 24 Dec 2026 (66 files). Also removed, 26 Dec 2026, after the user approved: the duplicate copy of the app in `4. frontend/Components/Pages/Company/` (46 identical files and a stray `bin/`, listed in D81); the frontend build job is in CI. Still to do: tell the frontend's author.
  14. **Later, low priority (after item 13): faster test setup.** Each test reuses one Admin session instead of signing the Admin in again for every helper call (about 0.5 s each, measured for D84). The password hashing cost is never lowered for tests: they must run the same hashing as production. |
  15. **AI models without internet at startup (D78): done 30 Dec 2026 (D111).** The plan was: to download the text AI model and the ID AI's detector and EasyOCR models at image build time, or with a one-off warm-up command into the cache volume, pinned to fixed revisions and checked against recorded checksums, so the services start without internet access and never depend on a download at first start. Found on the staging VM, where unreliable DNS and stalled connections took the ID AI three restarts to come up.

## Step 0: apply the Step 1 patch (already written)

`step1-entities.patch` (supplied with this file) applies cleanly to commit `dddc20d`. It contains:
- All entities and enums from the V2 docs in `BackEnd/Models/`, full Fluent API config in `BackEnd/Data/AppDbContext.cs`, fail-fast connection-string check in `Program.cs`.
- Removal of the WeatherForecast template and the old int-keyed `InitialCreate` migration.
- Doc fixes already done: enum is `MemberRole` everywhere (no `TeamRole`); a submission can have several rewards; rewards use `Restrict` and only an Admin can delete one through an explicit API override.

Apply with `git apply step1-entities.patch` from the repo root, then build. The code was never compiled, so fix any build errors first. The plan below then changes several of these entities.

## Agreed decisions

### Accounts and roles
- One shared **`Accounts`** table for all logins: email (normalized, trimmed + lowercase), password hash, role, and `IsActive` (D4, D6).
- Roles: `Student`, `Representative`, `Evaluator`, `Admin`. Remove `StudentRole` (Admin is not a student).
- `Admin` = TalentBridge staff (site moderators and managers) only. Admins have a profile in `Admins` (name, job title) so staff members are told apart (D5).
- **Key design (confirmed):** `Accounts.Email` is the primary key. `Students.Email` is both its primary key and a foreign key to `Accounts.Email`. `Admins`, `Representatives` and `Evaluators` keep an `int` key with a unique `Email` foreign key to `Accounts` (D3).
- Accounts with history are disabled (`IsActive = false`), not deleted (D6).
- Universities have **no login of their own**. They act through their own Representatives and Evaluators, like companies.

### Organizations
- `Organization` (Company or University) gets `IsPartner` (bool). Partner = a university that signed a collaboration agreement.
- Partner universities: their representatives and evaluators are enrolled with university emails; students register with an email matching `EmailDomain` and are verified straight away.
- **Representatives**: maintain their organization's presence and relations with TalentBridge and universities, and have a console to view and manage their evaluators (at a university, each college's representatives manage that college's evaluators, D64), see their representatives, and see which projects are ongoing and previously evaluated. University representatives also see a **read-only** list of their students and can report a student to Admins through a support thread; only Admins change or disable student accounts (D22). A university has one **lead representative** and **colleges** with their own representatives and majors; a college representative sees only their college's students and threads, the lead sees the whole university (D55). Students pick their major once; a move to another college's major is a transfer the receiving college accepts, and an ID applicant's major is checked by the Admin against the ID card (D56). Representatives **can post challenges** and **send job offers** (D21).
- **Evaluators** can also **post challenges**, evaluate submissions, grant rewards and send job offers.
- Representatives and Admins talk through **real-time support threads** (`SupportThreads`, `SupportMessages`, pushed through a SignalR hub; seen by every Admin, a company's representatives, or a university college's representatives and the lead, with university-wide threads for the lead only; closed and reopened by Admins) (D23, D54, D55).

### Student verification
- Partner university: email-domain verification, as in the docs.
- Non-partner university: the student uploads proof (student ID), like GitHub Education / Gemini student verification.
  - This route is **only** for students whose university is not a partner. If the email domain matches a partner, refuse the route and send them to normal email registration.
  - **Only verified students get an account** (D10). The application row holds the applicant's data until an Admin decides; the `Account` and `Student` are created on approval. The password hash moves to the account on approval. The applicant sees the result by logging in with the email and password used to apply (a rejected application keeps its hash until the retention period ends). No email service in this release (D27).
  - The student picks their university from the existing list; if it is not there, they type its name and the backend creates it **on approval** with `IsPartner = false` (D10). **Changed by D53:** instead of merging duplicates, the Admin links a listed university at approval; a merge tool is future work.
  - **Admins review every ID manually** and approve or reject it.
  - A separate ID verification AI (not the text AI of the TalentBridge AI model; D53) runs an automatic check for AI-generated ID images (metadata / content-credential checks plus a detector model) and only adds a **suspicious flag** (score + reasons). It never rejects on its own.
  - A rejected applicant can reapply with new proof. Keep every attempt in a `StudentVerifications` history table (status `Pending`, `Verified`, `Rejected`, method, proof reference, AI flag, reviewing admin, timestamps).
  - ID images go to private file storage on the server (outside the web root) behind `IFileStorage`; the database keeps only the key; images are deleted a configurable time after the decision (D11). Cloud object storage is future work (D27).
- Students of non-partner universities can use the whole site except university-directed challenges.

### Student profile and recommendations
- Students get **skills** on their profile (a skills category, many per student) and a **setup walkthrough** after registration. The backend stores a "profile setup completed" flag.
- AI recommendations learn which project **categories** each student actually contributes to and recommend more like them (falls back to open visible challenges if the AI service is down, as in sequence 8).

### Challenges
- Posted by a company or a university (via representatives or evaluators).
- Company challenges go either directly to students (`Public`) or to the students of one partner university (`University` visibility). **Changed by D135:** the second is a collaboration. The university gets a request and has to accept before its students see the challenge; until 31 Dec 2026 it only controlled visibility. **The company's evaluators are always the final evaluators** of company challenges (D14).
- Universities can post their own challenges (`Public` or for their own students); their own evaluators evaluate them.
- `University` challenges are visible only to verified students of that partner university.
- Each challenge gets **one or more categories** set by the AI classifier (`Categories`, `ChallengeCategories` with scores), because one project can need several majors. If the classifier is unsure, the poster chooses (D15).
- Challenges follow a template: description, `Deliverables`, `EvaluationCriteria`, required skills (`ChallengeSkills`), so the AI checks can work (D17).
- If the AI flags a challenge as **low-effort**, it is **blocked** (not visible to students) **but not deleted**. **Every post and every edit** is checked again, except an Admin's own edit, which opens the challenge directly (D62). An **Admin can unblock** a challenge. None of this skips the answer of a university that has to accept first (D135). If the AI service is down (for example a mass failure), the new or edited challenge waits hidden in `PendingReview` and **Admins check it by hand** (open or block) (D16).

### Teams
- Only the **team leader** can add or remove members. Enforce this in the service, and add the check to sequence diagram 4 (currently missing).

### Submissions
- Status flow: `Submitted` → `UnderReview` → `Evaluated` → `Winner` or `Rejected`. Add the `UnderReview` step to the sequence diagrams.
- An evaluator can reject a submission with optional feedback (`RejectionFeedback`). Selecting a winner rejects the other submissions of the challenge, with optional feedback each (D19). **Changed by D49:** valid submissions that do not win become `NotSelected`; `Rejected` is only for invalid ones.

### Rewards
- A reward always goes to the **whole team** (no per-student rewards).
- Each reward records the **evaluator who granted it** and stays with the submission in the archive after the challenge is finished.
- A submission can have **several** rewards.
- Selecting a winner **requires at least one reward** (no longer optional). Update sequence 6 ("optional reward" → at least one), make UC23 "Grant reward" an `include` of "Select winner" instead of an `extend`, and update the function diagram. The backend rejects selecting a winner without a reward.
- Rewards use `Restrict`; only an Admin can change or delete one, through an explicit override (D52).
- `RewardType.Internship` stays: an internship reward is different from a job offer (D20).

### Job offers
- Job offers are **not** a reward type and are **optional**.
- Sent by a company's **representatives or evaluators** (D21; changed from "evaluators, not representatives").
- Two ways: attached to a win (optional link to the reward and submission), or **on their own** to any student the company likes, even one who did not win.
- The company picks recipients: one student, several, or the whole team. Each recipient accepts or declines on their own.
- Tables: `JobOffers` (sender account email, company, title, optional `RewardId`, optional `SubmissionId`) and `JobOfferRecipients` (offer + student email + status `Pending`, `Accepted`, `Declined`, `Withdrawn`).
- **Representatives and Admins can withdraw** a job offer. Evaluators cannot, even for offers they sent (D21).

### Docs and repo housekeeping
- Move the old `DATABASE.md` and `domain_model_class_diagram.md` into `Documentation/Old/`.
- Fix broken references: `DATABASE_SCHEMA.md` → `DATABASE_V2.md`, `DOMAIN_MODEL.md` → `DOMAIN_MODEL_V2.md`, and the `DATABASE.md` link in `PROJECT_PLAN.md`.
- Rename `BackEnd/` to `backend/` (matches `TalentBridge.slnx` and the docs; required on Linux).
- Update `PROJECT_PLAN.md` from today (15 Dec 2026). Release stays **1 January 2027**. Step 1 (entities) is done; the remaining backend work (auth, all APIs, AI hooks, verification, support threads, tests, Swagger) must fit before then.
- Keep `Documentation/DECISIONS.md` up to date, and list it in `Documentation/Readme.md`.
- Tasks overlap where needed: the deadline cannot move (D26).

### Future work (out of budget for this release, D27)
- Email notifications (application results first).
- Cloud object storage for uploaded files, replacing the server file storage behind `IFileStorage`.
- Email self-reset of two-factor authentication, for Students and Evaluators only: password plus an emailed link, taking effect after 48 to 72 hours, with a "cancel if this wasn't you" email; never for Admins or Representatives (D86).
- Running more than one API server: live support connections (`SupportConnections`) and the application rate limits are kept in memory per server, so they need a shared store (for example Redis) and a SignalR backplane (D56).

## Migration notes

- The schema is new: drop the dev database, delete old migrations, then `Add-Migration InitialSchema`.
- EF Core cannot set `ON UPDATE CASCADE`. For every foreign key that references `Accounts.Email` or `Students.Email` (full list in `DATABASE_V2.md`, "Working with the schema"), add SQL in the migration's `Up()` to recreate those constraints with `ON UPDATE CASCADE ON DELETE RESTRICT` (`StudentSkills.StudentEmail` keeps `ON DELETE CASCADE`).
- Keep the connection string in user secrets (`ConnectionStrings:Default`), never in the repo.
- Local development uses PostgreSQL 18.7 on port 5432 (Windows service `postgresql-x64-18`, D28). The EDB download host refuses non-browser clients, so `winget install` fails with 403: download the installer in a browser, check its SHA-256 against the winget manifest, then run it.

## Suggested order

1. Apply the Step 1 patch and get it building.
2. Housekeeping: rename `BackEnd/` → `backend/`, archive old docs, fix links.
3. Update the V2 docs to this plan (show the user the doc changes first), and record the decisions in `Documentation/DECISIONS.md`.
4. Update entities and `AppDbContext` to match, then create the migration.
5. Continue with `PROJECT_PLAN.md`: authentication and roles (JWT), then the challenges, teams/submissions, evaluations/rewards/job offers, verification and support APIs, then the two AI services (`ai/`), then tests and Swagger.

## Current work (31 Dec 2026, evening): notifications when a challenge ends, and the collaboration on the Azure server

The user's order after trying D135. Same branch, `university-collaboration`. **Merged into `main` on 1 Jan 2027,** after the user had tested the collaboration on the Azure server. The home VM stays as it is, and PyTorch (`pytorch-update`, D131) is not part of it. The user approved one update of the Azure server to this branch: there is no showcase to protect right now, and the user wants to test the collaboration there instead of on the PC.

| Step | Status |
|---|---|
| 1. Notifications when an Admin closes or withdraws a challenge, and when a challenge that a university accepted is closed early (D136), with tests and all documents, also the Backend Chapter | **Done** 31 Dec 2026 |
| 2. `production.sh update` works while the site is closed in Pangolin (D137), tested in the workflow *Real site* | **Done** 31 Dec 2026 |
| 3. The Azure server updated to the branch, once, when all checks on GitHub are green. Only TalentBridge's own containers, networks, volumes and images; nothing of Pangolin | **Done** 1 Jan 2027, version `c305c46`, in one try of three minutes. The site is still closed in Pangolin (401), so the script ran only the checks inside the VM; all of them passed. Pangolin's containers were not restarted or changed |
| 4. A report: the checks on the server, whether the real AI passed the two new example challenges, and what is left for the user | **Done** 1 Jan 2027. Both were made and passed by the real AI, with a remark (score 0.75, "The description is vague or does not seem to match the title"); nobody had to open them by hand. The user tried the collaboration on the server: it works. Still open: `production.sh check` once the site is open |

## Work of 31 Dec 2026: a company's challenge together with a university

The user's order of 31 Dec 2026 (D135). Branch `university-collaboration`, from `main`. Until the user said so, it was not merged and no server was updated. **Merged on 1 Jan 2027** (the order above); the staging VM still has the version from before. Each step is committed and pushed when its tests and the checks on GitHub pass.

| Step | Status |
|---|---|
| 1. The backend with its tests, the V2 documents and Swagger | **Done** 31 Dec 2026 |
| 2. The company's and the students' pages | **Done** 31 Dec 2026 |
| 3. The university's and the Admins' pages, the privacy policy | **Done** 31 Dec 2026 |
| 4. Test data (one waiting request, one accepted collaboration), a check of everything in the browser, the Backend Chapter | **Done** 31 Dec 2026. Tested by the user on 1 Jan 2027 and merged |

- The Backend Chapter was edited once, at the end of step 4, with the updates for D133 and D134 that had waited in the list below. PyTorch stays for later.
- At the end the user gets: how to try it on the PC, with which accounts, and what the update changes in the existing data.

## Current work order (30 Dec 2026, evening)

The user's list, complete, so that nothing is lost: a new address for the test VM, and the answers to the questions of the work order below. Branch `frontend`; the VM is updated once, after parts 1 to 5, and again for part 7 alone. **The status table is updated after every part.**

| Part | Status |
|---|---|
| 1. The staging site: new address, lighter load, the command `address` | **Done** 30 Dec 2026 (D127); on the VM since part 6 |
| 2. The contact address, and the deployment checklist | **Done** 30 Dec 2026 (D126). To do by the user: a mailbox and an MX record for the address |
| 3. The fonts on our own site | **Done** 30 Dec 2026 (D128) |
| 4. The password standard | **Done** 30 Dec 2026 (D129) |
| 5. Archive an account, and delete it permanently | **Done** 30 Dec 2026 (D130) |
| 5a. Delete a rejected ID application (added by the user on 30 Dec 2026, night) | **Done** 30 Dec 2026 (D132) |
| 6. The VM updated; `check`, `check-email 10`, the new fingerprint and a test list | **Done** 30 Dec 2026, night: version `98ef2bb` with everything except PyTorch, in one try of 33 minutes. `check` and all ten email sign-ins passed. The VM stood still 22 times while it built, for 18 seconds at most (43 before). The user has the fingerprint and the test list |
| 6a. The Backend Chapter with D127 to D130 and D132 (added by the user after part 6) | **Done** 30 Dec 2026, night (step 42). PyTorch and the fixes from the testing come in a last update |
| 7. PyTorch in both AI services, as its own update of the VM | Built on the branch `pytorch-update` (D131); only after the user has tested the rest |
| 8. `frontend` merged into `main` | **Done** 30 Dec 2026, night, after the user's yes and before part 7. The branch `frontend` stays for the fixes from the user's testing and for PyTorch |
| 9. The real site on its own VM behind Pangolin (added by the user on 31 Dec 2026) | **Installed** 31 Dec 2026 from `main`, still closed (D133, step 43). The user opens it in Pangolin; then the check through Pangolin follows. Since 1 Jan 2027 it runs version `c305c46` with D135 to D137, which is the code on `main` |

1. **The staging site.** The VM has a new address, **10.0.30.20**. Another device uses 10.0.20.5 now. The VM froze for up to 43 seconds at a time, because its host is overloaded, and it has 3 processors now.
   - The AI services may use 2 processors together. The containers start one after another. The AI services are stopped while images are being built.
   - A staging command changes `SITE_HOST` and `FRONTEND_ORIGIN` in `.env`, makes a new self-signed certificate and updates the accounts file. All data, secrets and volumes stay.
   - The address is updated in the READMEs.
   - If the VM freezes or stops answering: stop and tell the user, do not try again and again.
2. **The contact address** is support@talentbridge.company. Whether people must agree to the terms at registration stays open until the legal review; the deployment checklist says so.
3. **The fonts** are served by our own site, if their licences allow it.
4. **The password standard**, for registration, changing the password, resetting it, and accounts made by Admins. Existing accounts keep working.
   - At least 8 characters, with a capital letter, a small letter and a number.
   - Not one of the most common passwords, also when only capitals, or numbers and symbols at the end, are different.
   - It does not contain the person's name or email.
   - The page shows each rule and ticks it off while typing, in Arabic and English, and says that the letters must be English.
5. **Two separate actions for Admins.**
   - **Archive:** the person cannot sign in and is hidden from lists. Everything is kept, shared work still shows the name, and an Admin can restore it.
   - **Delete permanently**, for when the person asks for it: the profile, photo, background, skills, notifications, sessions and ID application are removed. Shared work stays with the name. It asks for confirmation and says that it cannot be undone.
   - Never the last Admin, and never a university's only lead.
   - ID pictures are still deleted 30 days after the decision, also for archived accounts.
   - The privacy policy describes both, and how long backups still hold the data.
   - Added by the user in the night of 30 Dec 2026: **"Delete application"** on the ID applications page, only for refused applications. It asks for confirmation and says that it cannot be undone. Everything the application stored is deleted, including the picture, and the person can apply again. It goes to the VM with part 6.
6. **The VM:** the newest version, `check`, `check-email 10`, then the new certificate fingerprint and the test list for what changed.
7. **PyTorch** is updated in both AI services, last and as its own update of the VM. The AI results are compared before and after. If they change or the VM freezes, the old version comes back and the user is told.
8. The user does the GitHub settings (alerts about packages, protection of secrets).

## Work order of 30 Dec 2026 (done, except the update of the VM)

The user's list, complete, so that nothing is lost. Same way of working as before: branch `frontend`, in this order; commit, push and wait for green CI after each part, then go on without asking; stop and ask only if the code or the documents conflict with this list. **The status table is updated after every part.**

| Part | Status |
|---|---|
| 1. Emails on staging: new tries, a second name server, `.test` addresses not counted | **Done** 30 Dec 2026 (D122); the check on the VM follows with its next update |
| 2. Two-factor authentication required for Admins only | **Done** 30 Dec 2026 (D123) |
| 3. Profile photo and background for every role | **Done** 30 Dec 2026 (D124) |
| 4. The first click on the menu after typing in a search field | **Done** 30 Dec 2026 (done before part 3) |
| 5a. Security review | **Done** 30 Dec 2026 (D125); its four questions are answered in the current work order |
| 5b. Draft of the privacy policy and the terms | **Done** 30 Dec 2026 (D126); its two questions are answered in the current work order |
| 5c. Both Word documents | **Done** 30 Dec 2026 |
| 5d. The VM updated, and a test list for what changed. Then wait for the user's yes before merging into `main` | The VM: **done** 30 Dec 2026, night. The merge: **done** 30 Dec 2026, night |

1. **Emails on staging.** The login and key are entered. `test-email` says "The mail server could not be reached: Resource temporarily unavailable", so the name lookup fails inside the container. The user checks the VM's network.
   - When the lookup or the connection fails before anything was sent, try again a few times within the time limit. Never send the same email twice. With tests.
   - Lookups in the staging containers are more reliable: more attempts, and a second DNS server.
   - Emails to `.test` addresses count towards the 20 a day although they never reach Brevo (`EmailsOfTheDay.SentAfter`). They must not count.
   - Then check 10 times that the connection and the sign-in to Brevo work, without sending an email.
   - The footer's social icons stay. The user adds the links soon.
2. **Two-factor.** Required for Admins only, on staging too. Everyone else can turn it on and off. It is suggested on the representatives' dashboard until it is on, with a way to dismiss that. A representative who loses the phone still goes through an Admin.
3. **Profile photo and background, for every role.** The design is recorded as a new decision first, then built.
   - Upload, replace and remove both on the profile page. Without a photo, the initials are shown.
   - The photo appears where the site already shows that person: menu, teams, invitations, people pages, support chat. Nobody gets to see more people than now. Evaluators don't see students' photos when scoring.
   - JPEG, PNG or WebP up to 5 MB, checked by content, with a limit on pixel size. No SVG. The server makes new images at fixed sizes and keeps neither the original nor its metadata, such as the location.
   - Stored apart from the ID pictures, with random names, served only to signed-in users who may see that person, and included in backup and restore. Old files are deleted.
   - A limit on uploads per account. An Admin can remove a picture. A library with a free licence.
4. **The first menu click after typing in a search field** must work.
5. **Final part.**
   - Security review: access rules of every endpoint, uploads, sessions, secrets in the repository and its history, vulnerable packages. Clear faults are fixed with tests. The user is asked about anything that changes how the site works.
   - A draft of a privacy policy and a terms page in Arabic and English, linked in the footer and at registration. They describe only what the site really stores, photos included, why, for how long, and how to ask for deletion. Marked as drafts for legal review; the user is asked for the contact address.
   - Both Word documents are updated.
   - The VM is updated, the user gets a test list for what changed, and `frontend` is merged into `main` only after the user's yes.

## Work order of 29 Dec 2026 (done)

The user's list, complete, so that nothing is lost. It replaces the user's earlier messages about the staging VM and email. Work on branch `frontend`, in this order. Commit, push and wait for green CI after each part, then go on without asking. Stop and ask only if the code or the documents conflict with this list.

**The scope, changed by the user on 29 Dec 2026:** the release waits until every feature works on the site. Nothing is hidden or left for later, unless it is listed under "Not included" below (D93, D96). The user will give the new release date; until then the date in D26 is not changed. An old design page is removed only when its real replacement works. **The status table is updated after every part.**

| Part | Status |
|---|---|
| 1. The website on the staging VM | **Done** 29 Dec 2026 (D99) |
| 4 (first point). Two remembered accounts | **Done** 29 Dec 2026 (D90) |
| 2. Email confirmation at registration | **Done** 29 Dec 2026 (D100). To do by the user: the mail service's login and key on the VM |
| 3a. Student: challenges, team, submission, result | **Done** 29 Dec 2026 (D101) |
| 3b. Admin: organizations, evaluators, challenge checks, accounts | **Done** 29 Dec 2026 (D113) |
| 3c. Company and university: post a challenge, change it, see its submissions | **Done** 29 Dec 2026 (D114) |
| 3d. Evaluator: review, score, reject, winner | **Done** 29 Dec 2026 (D115) |
| 3e. Admin: ID applications, and `check_university` | **Done** 29 Dec 2026 (D116) |
| 3f. University representative | **Done** 29 Dec 2026 (D117) |
| 4 and 5. Answers and documents | Each with its part |
| 6a. Closing challenges, fields, and the Admin's remaining tools | **Done** 30 Dec 2026 (D118) |
| 6b. Job offers | **Done** 30 Dec 2026 (D119) |
| 6c. Support chat | **Done** 30 Dec 2026 (D120) |
| 6d. Home pages with statistics (D105), profiles, Settings with password and two-factor for every role, "not found" and error pages, and the test that compares the backend with the site | **Done** 30 Dec 2026 (D105, D121; closing: D118) |
| 7.1 Every API error in Arabic (D110) | **Done** 30 Dec 2026 (D110) |
| 7.2 Forgot password (D103) | **Done** 30 Dec 2026 (D103) |
| 7.3 Student skills, profile and walkthrough (D102) | **Done** 30 Dec 2026 (D102) |
| 7.4 Notifications, and the email with the ID result (D104) | **Done** 30 Dec 2026 (D104) |
| 7.5 The Admin's list of all accounts (D106) | **Done** 30 Dec 2026 (D106) |
| 7.6 Changing Admin profiles and representatives' names (D107) | **Done** 30 Dec 2026 (D107) |
| 7.7 AI models stored on the server (D111) | **Done** 30 Dec 2026 (D111) |
| 7.8 Two-factor self-reset (D108) | **Done** 30 Dec 2026 (D108) |
| 7.9 A closed tab stays signed out (D109) | **Done** 30 Dec 2026 (D109) |
| 7.10 Swagger summaries and examples (D112) | **Done** 30 Dec 2026 (D112) |
| Last: the VM updated, and one test list per role | **Done** 30 Dec 2026 (step 34) |

Parts 2 and "two remembered accounts" both come before the core loop. Until its turn, unfinished work is backed up on the branch `frontend-wip`, which is never merged.

### 1. The website on the staging VM

Connect as before: `ssh tb-staging` through Windows OpenSSH, batch mode, no sudo. If something needs sudo, give the user the command.

- A Dockerfile for the frontend (non-root, health check) and a frontend service in `docker-compose.yml`. Its Data Protection keys get their own volume and go into the backup and restore scripts. The image is built in CI.
- `docker-compose.staging.yml` with an nginx container, the only service with public ports: 443 for the site, 80 only redirects. Address: `https://10.0.20.5` (since 30 Dec 2026 `https://10.0.30.20`, D127) with a self-signed certificate made on the VM. It must be HTTPS because the `tb-browser` cookie (D97) is Secure. nginx passes WebSockets and the user's address; check that two devices get separate per-IP limits.
- Production mode with the real startup checks and both AI services. Build one image at a time.
- Its own folder (`~/talentbridge-staging`) and Compose project name, secrets generated on the VM, `.env` chmod 600. **Never delete its volumes unless the user asks.**
- A script makes test data through the API: a partner university with a college and majors, a non-partner university, a company with a representative and an evaluator, two students, one open challenge, and one closed challenge with two submissions. A reset command. Only invented people and a made-up ID picture.
- An Admin account for the user and a separate one for the scripts. The test accounts are written to `~/talentbridge-staging-accounts.txt` on the VM (chmod 600). **Never print the passwords or commit them.**
- One command updates the VM to a commit: back up the database, build, migrate, start, check the home page, sign-in and `/health`. If a check fails, restore the previous version and its database.
- After every finished part, update the VM and tell the user what to test and with which account.

### 2. Email confirmation at registration

Changes D8, D9, D27 and D98. Rule: **nobody gets an account or sends an ID application without proving the email is theirs.**

Backend:

- `POST /api/auth/email-code` takes the email, the chosen university (if listed) and the language. It makes today's checks, sends a 6-digit code and returns a random attempt ID. A rejected applicant can still apply again.
- `POST /api/auth/email-code/confirm` takes the attempt ID and the code. It returns a signed proof for that email, valid for 1 hour, with its own audience like the two-factor tokens.
- Register and the ID application require that proof for the same email and keep all their own checks.
- A code works only with its own attempt, lasts 15 minutes and allows 5 wrong tries. Use a secure random generator, store only a keyed hash, never log codes. A new code cancels the old one. Delete attempts after 24 hours.
- Limits: 60 seconds between codes, 5 per email per hour and 10 per day; per IP as for registration, plus a daily limit; and a daily total for the whole site. All configurable, with the usual 429 and Retry-After. Log a warning at 80% of the total.
- Daily total: 270 by default and 20 on staging. Both use the same Brevo account, which allows 300 a day.
- Send with MailKit behind an interface. Server, port, login, key, sender name and sender address are separate settings, so another mail service needs only new settings.
- If sending fails, tell the student and let them try again. If email isn't set up, refuse registration clearly and log a warning at startup. **Never skip the check.**
- Development writes emails to a git-ignored folder. Tests use a fake sender. A server command sends a test email.

Brevo:

- `smtp-relay.brevo.com`, port 587, STARTTLS required; 2525 if 587 is blocked. Sender: `TalentBridge <noreply@talentbridge.company>`.
- The user has the SMTP login and key. Give the user one command to run on the VM that asks for both without showing them or saving them in the shell history, and writes them to `.env`. **Never ask for them in the chat, and never print or copy that file.**
- "450 Your SMTP account is not yet activated" means Brevo hasn't approved the request yet. Tell the user and carry on.
- Brevo's IP blocking for SMTP keys stays off, because the address it is used from now is not fixed. Document it: turn it on only when every server that sends has a fixed IP.

Frontend (the form from D98 becomes two steps):

- Step 1: university and email, then the code. Step 2: name, password, major, and the ID picture if needed.
- Keep the attempt ID and the proof in protected session storage, so a reload or lost connection continues at the same step.
- Show where the code was sent, a way to correct the address, a hint to check spam, and "send again" with a countdown.
- Page and email in Arabic and English, in the student's language. The email has the code, how long it lasts and "ignore this if you didn't ask for it". No links.

Staging: the invented students use addresses ending in `.test`. A staging-only setting writes those emails to a folder on the VM, so the script can read the codes. Add a second partner university with the domain of the user's real email, so the user can test the whole path. The user gave the domain on 29 Dec 2026; it is kept only on the VM, **never in the repository**.

Tests: no account or application without a valid proof, or with a proof for another email; expired, reused and wrong codes; a code from another attempt; an old code after a new one; every limit; sending fails; email not set up; no code in any log; leaving the page for 5 minutes and continuing.

### 3. Core loop

- **a. Student:** challenges, team, submission and result. With it: the major, the college and "may choose it" in `GET /api/auth/me`, so the home page can offer the first choice of a major (the user's answer of 29 Dec 2026).
- **b. Admin:** list and add organizations and their representatives; add and list evaluators (representatives can too); the queue of challenges waiting for manual review; unblock a challenge the AI blocked. With it, from part 6: disable and enable accounts, and reset two-factor.
- **c. Company:** post a challenge and see its submissions. With it: two new challenges that add the same new skill at the same moment both succeed; the second one uses the skill the first one just added. Tested with parallel requests (the user's answer of 29 Dec 2026).
- **d. Evaluator:** review, score, reject, and pick the winner with a reward.
- **e. Admin:** review the ID applications. Fix both faults in `check_university` (bilingual names, and names starting with "الجامعة") with tests here.
- **f. University representative:** approve or decline teams that ask to represent the university; colleges and majors; link majors to categories; college representatives (add, move, disable); the student list; change a student's major; all major transfer actions.

### 4. Answers to the open questions

- **Two remembered accounts:** fix it before the core loop. The tab switches to the new account, says so and opens its home page. An action started in the old account is cancelled, never sent as the new one, and the user is told.
- **University names in both languages:** yes, no database change.
- **Reopened tab:** a design in part 7 (it was "after the release"). Until then it stays in D97 as a known limitation. **Done** on 30 Dec 2026 (D109).
- **Optional major, and not signing in after registration:** both fine.
- **An ID applicant's major:** D56 is right, the lead or an Admin sets it. Correct D67.
- **Staff email domain:** not enforced in this release. Say so in D8.
- **Editing Admin profiles, renaming representatives, Swagger examples:** designs in part 7 (they were "after the release").
- **D26:** the reason is "the user chose to keep 1 January".

### 5. Documents

As `CLAUDE.md` says, in the same commit as each part.

- New decisions for the staging site and for email confirmation.
- `backend/Readme.md`: the Brevo set-up, the DNS records it needs (Brevo code, two DKIM, DMARC, three branding) and the new settings.
- Deployment checklist: the real site is `https://talentbridge.company`, and `www` redirects to it. The server reaches the mail server. A test email reached a real address at a university before it is marked as a partner. The user said on 31 Dec 2026 where it runs (D133).
- Root `README.md`: correct the folder structure (`4. frontend/`, `TalentBridge.slnx`) and say Blazor Server.

### 6. The rest of the existing backend

- **Everyone who posts, universities included:** close a challenge, choose its categories. (Changing one: done with 3c, because a blocked challenge must be correctable, D114.)
- **Admin:** edit organizations, change a university's lead, disable and enable accounts and reset two-factor (these two with 3b), add and list Admins, categories, edit or close any challenge, change or delete a reward, all job offers, AI index sync.
- **Job offers:** company representatives and evaluators send, list and withdraw; students accept or decline.
- **Live support chat** for representatives and Admins, with assign, close, reopen and scope.
- **Every role:** a real dashboard, an organization or profile page, and Settings with the password and all two-factor actions its role allows.
- **A test that compares every backend endpoint and support hub method with what the site calls.** It fails if one has no page, unless it is on a short list with a reason.

### 7. Features that need new backend work

**The user approved all designs, D102 to D112, on 30 Dec 2026: "Nothing is future work."** They are built after 6d in this order: D110, D103, D102, D105, D104, D106, D107, D111, D108, D109, D112. D105 is built together with the home pages of 6d, because those were not finished yet and would have been made twice. The user's changes:

- **D102:** students pick from a list and can't type new skills. A starter list of common skills across all fields, shown in Arabic and English, plus the skills challenges add. Companies don't see students' skills.
- **D103:** the answer also takes the same time whether or not the account exists.
- **D104:** as designed, with the bell, the notification list and the email with the ID application result. The old notification pages are removed only when the new ones work.
- **D105:** as designed, for every role.
- **D108:** the cancel link opens a page with a button. Opening the link alone changes nothing, because mail scanners open links by themselves.
- **D118:** the API refuses to close a challenge that is blocked or waiting for review (built with 6d).

When everything is done: update the VM, and give the user one test list per role, with the account for each step and what they should see.

What the designs answer (from the list of 29 Dec 2026):

- Student skills, profile and setup walkthrough (D12), feeding the AI recommendations.
- Forgot password, using the email service.
- In-app notifications, and an email with the ID application result. With how these emails stay within Brevo's daily limit without blocking registration codes.
- Dashboard statistics, and a searchable list of all accounts for Admins.
- Editing Admin profiles, and renaming representatives.
- Two-factor self-reset, and reopened tabs (D97).
- API error titles in Arabic, AI models stored on the server so that they are not downloaded at the first start, and Swagger examples.

### Not included

An app whose pages open without a connection (the site can be installed since 1 Jan 2027, D138), push notifications, cloud storage for ID pictures, supervisors, and company or university self-registration. The Word documents come at the end.

### Found on the way, decided by the user on 29 Dec 2026

- **Two new challenges at the same moment:** when both add the same new skill, one of them got a 500 error (unique index on `Skills.Name`). **Done** with 3c: both succeed (D114).
- **The student's own major:** no endpoint told a student whether their major was set, so the home page could not offer the first choice of a major. **Done** with 3a: `GET /api/auth/me` (D101).

## Frontend phase (from 26 Dec 2026)

On branch `frontend`. Every backend feature gets a page before the release, role by role, as listed in `Documentation/FRONTEND_GAPS.md` (D93, changed on 29 Dec 2026). The order is in [Current work order](#current-work-order-30-dec-2026-evening).

1. **Done 26 Dec 2026:** the duplicate copy of the app in `4. frontend/Components/Pages/Company/` removed (D81); the frontend builds.
2. **Done 26 Dec 2026:** `Documentation/FRONTEND_GAPS.md`; the user answered its questions (D88 to D91) and agreed the scope (D93).
3. **Foundation, done 26 Dec 2026:** .NET 10 (D89); one typed API client (access token, automatic refresh, sign-out when refresh fails, `X-Forwarded-For` with the user's address on every request, D88); the shared error display (D91) and 429 handling; the full sign-in with two-factor authentication (Required, SetupRequired with the QR code and the recovery codes); sessions kept as D90; navigation by role; startup checks for the API address and the Data Protection keys folder; a `frontend.Tests` project and a frontend job in CI; READMEs and the deployment checklist.
4. **Pages** (started after steps 7, 8 and 9), one role flow at a time, each in both languages from the start (D95) and tested against the real backend running locally. The core loop first (D93), starting with student registration; report after each flow.
   - **Student registration and the ID application (D98), done 28 Dec 2026** (frontend only). One form at `/register` and `/apply`: the chosen university decides between the university email and a picture of the ID. Found and fixed on the way, for sign-in too: fields that lost letters on a slow connection. Checked: 276 frontend tests (127 new) and 77 checks in Edge against the real backend. Names of universities in both languages: approved on 29 Dec 2026, to be built with the Admin's ID review (D98).
   - **The student's challenges, team, solution and result (D101), done 29 Dec 2026** (step 14).
   - **The Admin's challenges, organizations and accounts (D113), done 29 Dec 2026** (step 15).
   - **Posting a challenge and following it (D114), done 29 Dec 2026** (step 16).
   - **The evaluators' pages (D115), done 29 Dec 2026** (step 17).
   - **The Admin's review of ID applications (D116), done 29 Dec 2026** (step 18).
   - **The university representatives' pages (D117), done 29 Dec 2026** (step 19).
   - **Closing, fields and the rest of the Admin's work (D118), done 30 Dec 2026** (step 20).
   - **Job offers (D119), done 30 Dec 2026** (step 21).
   - **The support chat (D120), done 30 Dec 2026** (step 22).
   - **Settings, profiles and home pages with numbers for every role (D121, D105), done 30 Dec 2026** (step 23).
   - **Every API error in Arabic (D110), done 30 Dec 2026** (step 24).
   - **A forgotten password (D103), done 30 Dec 2026** (step 25).
   - **Student skills, profile and the setup (D102), done 30 Dec 2026** (step 26).
   - **Notifications, and the email about an ID application (D104), done 30 Dec 2026** (step 27).
   - **The Admin's list of all accounts (D106), done 30 Dec 2026** (step 28).
   - **Changing Admin profiles and representatives' names (D107), done 30 Dec 2026** (step 29).
   - **AI models stored on the server (D111), done 30 Dec 2026** (step 30).
   - **Two-factor self-reset (D108), done 30 Dec 2026** (step 31).
   - **A closed tab stays signed out (D109), done 30 Dec 2026** (step 32).
   - **Swagger: a summary and an example everywhere (D112), done 30 Dec 2026** (step 33). With it, every part of the work order is built.
   - Next: the user's own test on the staging site, then item 14 and the release date.
5. **Change password (D92), done 26 Dec 2026** as in this approved design (details as built in D92). Its page comes with Settings in step 4:
   - `POST /api/auth/password`, with a normal access token only (the two-factor and setup tokens are refused). Body: `currentPassword`, `newPassword`, and `code` (a code from the authenticator app) when two-factor authentication is on.
   - Refused with 400 when the current password is wrong, the code is wrong or missing with 2FA on, or the new password breaks the password rules or equals the current one. 400, not 401, so the frontend does not take a wrong password for an expired session. A disabled account gets 403.
   - On success: the new password hash, **every refresh token of the account revoked**, and a new token pair returned (200), so this tab stays signed in and every other device is signed out when its access token runs out (at most 15 minutes).
   - Limits: a per-address policy (`RateLimits:PasswordPerIp`, 10 per 15 minutes) and the failures per account (5 in 15 minutes, as for two-factor codes, D86), both answered with 429 and `Retry-After`. Logged as "Password changed" with the account (redacted as D73), never the passwords.
   - Tests: wrong current password, wrong or missing code with 2FA, a too-short or unchanged new password (nothing changes in each case); success (the old password and the old refresh tokens stop working, the new password and the returned tokens work); the limits; the two-factor token refused.
   - Frontend: a "Security" section in Settings.
6. **Browser smoke test, done 26 Dec 2026:** Edge against the real backend on a throwaway database, 23 of 23 checks: first-time 2FA setup (the QR code read from the picture, a wrong code, 10 recovery codes), 2FA sign-in, a recovery code and its second use, normal sign-in, "Remember me" on and off across a browser restart, sign-out, and wrong passwords until the 429 with its countdown. Fixed on the way: blocked buttons look blocked, and recovery codes stay on one line. Still to do by the user: setup with an authenticator app on a phone.
7. **Refresh-token grace window (D94), done 26 Dec 2026.** The design, the checks and the accepted cost are in DECISIONS, D94:
   - A refresh token used again within 10 seconds of its swap gets the same successor with a new access token; later, or when the successor is no longer active, it still ends every session of the account. The successor is computed, so nothing new is stored and there is no migration.
   - Sign-in, refresh, logout, password change, disabling and a two-factor reset hold the account's row, one after another. A sign-in is refused when the password changed since it was checked, the two-factor tokens stop working after a password change, and a code or recovery code stays used when its sign-in is refused at the last step.
   - `backend/Readme.md` says what to do when `Jwt:SigningKey` leaks, with the commands.
   - Tested: 215 backend tests (27 new), 32 frontend tests (one new: two tabs renewing at once), and Edge against the real backend: restarting the browser with three tabs kept all of them signed in in 10 of 10 rounds, against 0 of 5 with the window turned off, and two refreshes in the same instant gave the same token 10 of 10 times.
8. **Duplicated tab without "Remember me" (D97), done 28 Dec 2026** (frontend only). Duplicating a tab copied its refresh token, and when the second tab renewed with the old copy, the backend ended every session of the account. Now the copies share one session on the frontend's server, by a random session ID stored with the token and a cookie that ties it to the browser. They renew once, every open tab gets the new tokens, and signing out ends them all. Closing the tab still ends the sign-in. Tested: 36 new frontend tests, and Edge against the real backend with 1-minute access tokens, both tabs renewing in 10 of 10 rounds. The known limitations are in D97, among them the browser's "Reopen closed tab", which brings the sign-in back (a design in part 7 of the work order).
9. **Arabic and English on the whole site (D95), done 28 Dec 2026** (frontend only). A switch in the header of every layout; the choice is kept in the browser and applied before the page is drawn; layouts, shared components, home, sign-in, registration and Settings in both languages; the other pages stay fully Arabic until they are built. Details in D95. Checked: 112 frontend tests (80 new) and 29 checks in Edge against the real backend, desktop and phone.
10. **Before the release (D96):** go through the page list in `FRONTEND_GAPS.md`: every page shows real data in both languages. No page is taken out instead of being finished (the user, 29 Dec 2026); an old design page goes when its replacement works. Done for home and Settings on 28 Dec 2026: home without its sample challenges and zero counters, Settings with only the sections that work.

11. **Staging site on the test VM (D99), done 29 Dec 2026.** The website has a Docker image and a service in `docker-compose.yml`; `docker-compose.staging.yml` adds nginx with HTTPS. `deploy/` holds the backup and restore scripts, now with the website's keys, and `deploy/staging/` the script that installs the site, updates it to a commit and puts the old version back when a check fails, makes the test data and resets it. How to use it: `backend/Readme.md`, "Staging site". Tested on the VM with a separate copy: installing, updating, resetting, a broken version, a version that cannot be built, an update ended by force, and a restore with a wrong key (D99). The VM's processor is too old to read the text on ID cards, so the ID AI checks only the picture there.
    - From now on: a finished part is committed, CI is green, the VM is updated, and the report says what to test there and with which account.

12. **Two remembered accounts in one browser (D90), done 29 Dec 2026** (frontend only). When another account signs in with "Remember me" in a second tab, the first tab goes over to it, opens its home page and says so. What the old account had started is cancelled, never sent as the new one, and the user is told. Tested: 25 new frontend tests and 14 checks in Edge against the real backend.
13. **Email confirmation (D100), done 29 Dec 2026** (backend, frontend, deployment). Nobody gets an account or sends an ID application before a 6-digit code has confirmed the email address. Registration has two steps, and a reload goes on at the same one. New: the table `EmailConfirmations`, `POST /api/auth/email-code` and `/confirm`, sending through any SMTP server (MailKit), the settings `Email` and `EmailCodes`, and the commands `email`, `test-email` and `real-email` on the staging site. Checked: all 259 backend and 330 frontend tests, and in Edge against the real backend 19 checks of the registration and 16 of requests sent at the same moment.
14. **The student's pages (D101), done 29 Dec 2026** (frontend, and three fields in `GET /api/auth/me`). A student finds a challenge, forms a team, invites others, asks to represent the university, sends the link to the solution, and reads the result and its feedback. The home page shows invitations, teams that still work, recommended challenges and the newest results, and offers the choice of the major while none is set. Shared parts for the next pages: `DataPage`, `Loading`, `Pager`, `ConfirmButton`, `VisitorClock`, `Noun`. Checked: all backend and frontend tests, and 39 checks in Edge against the real backend, in both languages, three widths and dark mode.
15. **The Admin's pages and the evaluators of an organization (D113), done 29 Dec 2026** (frontend only). An Admin reviews the challenges that could not be checked, unblocks one, adds companies and universities with their representatives and evaluators, and disables, enables or resets the two-factor authentication of any account. Representatives manage their evaluators at `/company/people` and `/university/people`; the page for supervisors is gone. Checked: all frontend tests (97 new) and 28 steps in Edge against the real backend, in both languages, three widths and dark mode.
16. **Posting a challenge and following it (D114), done 29 Dec 2026** (frontend, and one fix in the backend). Representatives of companies and universities post a challenge, read why one was blocked, change it, and see the solutions with their scores and the winner. In the backend, two challenges that bring the same new skill at the same moment now both succeed. Checked: all backend and frontend tests (1 and 94 new), and 22 checks in Edge against the real backend, in both languages, three widths and dark mode.
17. **The evaluators' pages (D115), done 29 Dec 2026** (frontend only). An evaluator sees what waits for a score, scores solutions with feedback for the team, rejects the ones that are not valid, and chooses the winner with its rewards. Evaluators also post challenges, on the pages of step 16. Checked: all frontend tests (50 new) and 25 checks in Edge against the real backend, in both languages, three widths and dark mode.
18. **The Admin's review of ID applications (D116), done 29 Dec 2026** (frontend and `ai/id-service`). An Admin compares the picture of the card with what the student typed, reads what the check noticed, and approves with the university and the major on the card, or rejects with a note. The Admin's home page shows both queues; the last sample data of the Admin's pages is gone. University names may be in both languages, and both faults of `check_university` are fixed. Checked: all frontend tests (75 new) and those of the ID service (9 new), the real ID service with made-up cards, and 26 checks in Edge against the real backend, in both languages, three widths and dark mode.
19. **The university representatives' pages (D117), done 29 Dec 2026** (frontend only). Representatives answer the teams that ask to represent the university, keep the colleges and majors and link majors to fields, see their students and change a major, and handle transfers between colleges. A college representative sees and does this only for the own college. An Admin can manage the colleges and students of any university, because one that came from an ID application has no representatives at first. The university's home page shows what waits. Checked: all frontend tests (90 new) and 35 checks in Edge against the real backend, in both languages, three widths and dark mode.
20. **Closing a challenge, its fields, and the rest of the Admin's work (D118), done 30 Dec 2026** (frontend only). Everyone who posts can close an open challenge and choose its fields. An Admin can do this with any challenge, change its text, read its solutions, change or remove a reward, change an organization, make another representative the lead of a university, manage the other Admins and the list of fields, and send the text AI what its index is missing. Checked: all frontend tests (54 new) and 25 checks in Edge against the real backend, in both languages, three widths and dark mode. The question in D118, whether the backend should refuse to close a challenge that is blocked or waits for a review, was answered on 30 Dec 2026: yes (step 23).
21. **Job offers (D119), done 30 Dec 2026** (frontend only). A company's representatives and evaluators send an offer to the members of a team, from the page of its solution, or to students by email address, and see each answer. Students accept or decline on their home page or at `/offers`. Representatives withdraw their company's offers and Admins those of any company. Checked: all frontend tests (83 new) and 23 checks in Edge against the real backend, in both languages, three widths and dark mode.
22. **The support chat (D120), done 30 Dec 2026** (frontend only). Representatives write to the TalentBridge team and report students; Admins take, answer, close, reopen and move conversations. Messages appear at once: the website's server listens to the support hub for each open tab. Checked: all frontend tests (110 new), 29 checks in Edge against the real backend in both languages, three widths and dark mode, and 5 checks with two tabs and a lost connection.

23. **Settings, profiles, home pages with numbers, and unknown addresses (D121, D105, D118), done 30 Dec 2026** (frontend, one new endpoint and one rule in the backend). Every role changes the password and manages two-step verification in its Settings, has a profile page, and sees its numbers on the home page; an Admin also sees registrations and solutions of the last 12 weeks. An address that does not exist and a failure of the server show a page in both languages. A test compares every endpoint of the backend with what the site calls. The API refuses to close a challenge that is not open. New: `GET /api/statistics`; no migration. Checked: all backend tests (266, 6 new) and frontend tests (1348, 161 new), and 49 checks in Edge against the real backend, in both languages, three widths and dark mode. The only pages with sample data left are the three notification pages (D104).

24. **Every API error in Arabic (D110), done 30 Dec 2026** (frontend only). All titles that the API can answer with have an Arabic text, and the messages on single fields are in plain words in both languages. A test reads the backend's source and fails when a new error has no text. Checked: all frontend tests (25 new), and refused forms in Edge against the real backend in both languages.

25. **A forgotten password (D103), done 30 Dec 2026** (backend and frontend). Every role can ask for a code by email on `/forgot-password` and choose a new password; every session of the account ends, and two-step verification stays on. The answer and its time are the same whether or not the address has an account. New: `POST /api/auth/password-reset` and `/confirm`, and the migration `EmailCodePurpose` (two columns in `EmailConfirmations`). Checked: all backend tests (283, 17 new) and frontend tests (1389, 16 new), and 18 checks in Edge against the real backend, in both languages, dark mode and phone width.
26. **Student skills, profile and the setup (D102), done 30 Dec 2026** (backend and frontend). A student's first sign-in leads to `/welcome`: the major, the skills, done, or "Later". Skills are picked from a list of 253 common ones in Arabic and English, plus those of challenges once they have opened; students cannot type new ones, and nobody else sees theirs. The profile page shows and changes them, a card on the dashboard reminds, and the challenges page filters by skill. New: `GET /api/students/me/profile`, `PUT /api/students/me/skills`, `GET /api/students/me/skill-suggestions`, `POST /api/students/me/setup/finish`, `inUse` in `GET /api/skills`, `firstSignIn` in the answer to a sign-in. No migration. Checked: all backend tests (293, 10 new) and frontend tests (1419, 30 new), the text AI's test, and 28 checks in Edge against the real backend.

27. **Notifications, and the email about an ID application (D104), done 30 Dec 2026** (backend and frontend). Students, representatives and evaluators have a bell with the number of unread notifications, and a list in which each one leads to its page. An applicant gets an email when an Admin has decided; it waits while the day's emails must stay free for codes. The old notification pages are gone, and with them the last sample data and the last pages in one language only. New: `GET /api/notifications`, `GET /api/notifications/unread`, `POST /api/notifications/{id}/read`, `POST /api/notifications/read`, `Language` in the ID application, the migration `NotificationsAndWaitingEmails` (two tables, one column), the settings `Email:SiteAddress`, `Email:WaitingInterval`, `EmailCodes:KeptForCodes` and `Notifications`. Checked: all backend tests (312, 19 new) and frontend tests (1491, 72 new), and 24 checks in Edge against the real backend, in both languages, three widths and dark mode.

28. **The Admin's list of all accounts (D106), done 30 Dec 2026** (backend and frontend). `/admin/users` lists every account with name, email, role, organization, state, two-factor, created and last sign-in. An Admin searches by name or email, filters by role, organization and state, and disables, enables or resets two-factor on the row, so no email address has to be typed any more. The Admins have their own tab there. New: `GET /api/admin/accounts`, the column `Accounts.LastSignInAt` (migration `LastSignIn`), and a daily job that deletes refresh tokens which expired more than 30 days ago. Checked: all backend tests (320, 8 new) and frontend tests (1510, 21 new), and 21 checks in Edge against the real backend, in both languages, three widths and dark mode.

29. **Changing Admin profiles and representatives' names (D107), done 30 Dec 2026** (backend and frontend). An Admin changes the name and job title of any Admin, the own ones included. Admins rename any representative, and a university's lead the college representatives. New: `PUT /api/admin/staff/{id}` and `PUT /api/organizations/{id}/representatives/{representativeId}`; no migration. Checked: all backend tests (322, 2 new) and frontend tests (1515, 5 new), and 10 checks in Edge against the real backend.

30. **AI models stored on the server (D111), done 30 Dec 2026** (the AI services, Docker and the staging script; nothing in `backend/` or the website). A new step, `ai-models`, downloads the 12 files of the models (1.5 GB) in fixed versions, only what is missing, and compares each with its checksum. The AI services download nothing: they check their files before they start, and have no internet access any more. On the staging VM the step runs before the site is stopped. Checked: 15 new tests, both services' tests with the real models and without a network, and the workflow *AI images*, which now downloads the models, starts both services and damages two files on purpose.

31. **Two-factor self-reset (D108), done 30 Dec 2026** (backend and frontend). A student or an evaluator who lost the phone and the recovery codes asks on `/lost-phone`, after the password, for a code by email. Two-step verification is turned off 48 hours later. A second email has the time and a link; the page behind it, `/keep-two-step`, cancels with a button, and opening the link alone changes nothing. A valid code cancels it too. New: three endpoints under `/api/auth/2fa/reset`, the table `TwoFactorResets` and `Accounts.PasswordResetAt` (migration `TwoFactorSelfReset`), two settings. On the staging site the wait is 15 minutes, and `staging mailbox <address>` shows the newest email to an invented person. Checked: all backend tests (337, 15 new) and frontend tests (1550, 35 new), and 26 checks in Edge against the real backend.

32. **A closed tab stays signed out (D109), done 30 Dec 2026** (frontend only). Without "Remember me", a page tells the site's server when it closes. If no tab of that sign-in is back within a minute, the server ends it and revokes its token, so "Reopen closed tab" opens the sign-in page. Loading the page again, a copy of the tab, a sleeping laptop and a lost connection are not affected. A browser that crashed says nothing; such a sign-in ends after 8 hours without use. Two new settings, `Sessions__EndAfterClosing` and `Sessions__EndWhenUnused`. Checked: all frontend tests (1574, 24 new), and 18 checks in Edge against the real backend.

33. **Swagger: a summary and an example everywhere (D112), done 30 Dec 2026** (descriptions in the backend only; nothing in how the API works). All 126 endpoints have a summary, and all request bodies an example with invented people. New tests fail when one is missing, or when the API would refuse an example. Checked: all backend tests (342, 5 new), and the Swagger page in Edge.
34. **The finished platform on the staging site, done 30 Dec 2026** (D99). The site has the version with every part of the work order, and invented accounts for every role: an Admin, a company's representative and evaluator, a university's lead, college representative and evaluator, two students and one applicant. Every step of the test lists was first tried in Edge against the local backend with the same test data. On the site itself: the update's own checks (health with both AI services, HTTPS, the home page, sign-in and sign-out), and a forgotten password with its email. Not tried there yet: emails to real addresses, until the user has entered the mail service's login on the VM.
35. **Emails on staging (D122), done 30 Dec 2026.** The user's `test-email` failed because the VM's network lost the name lookup. Reaching the mail server is now tried up to five times within the same 20 seconds, and the email itself goes out once. The staging backend has a second name server. Emails to `.test` addresses no longer count towards the day's total. New: `staging check-email [times]`, which signs in to the mail service without sending anything. For faster tests on one computer, `backend.Tests` can run in parts at the same time, each with its own test database (`TALENTBRIDGE_TEST_PART`).
36. **Two-factor authentication for Admins only (D123), done 30 Dec 2026.** Representatives turn it on and off like students and evaluators. Their home page suggests it until it is on or dismissed. A representative who lost the phone still goes through an Admin.
37. **The first click after typing in a search field, done 30 Dec 2026.** Leaving the field starts the search, and its answer came after the move to the clicked page and led back to the list. The site's script now lets the search of a field that is left by pressing a link wait until it is clear that the link was not followed. Before: none of 5 first clicks arrived; now all of them, in Edge against the real backend. A click elsewhere, Enter, Tab, Ctrl+click and a link that is pressed but not followed still search.
38. **A photo and a profile background for every account (D124), done 30 Dec 2026.** Every role uploads, replaces and removes both on the profile page; without a photo the initials are shown. The photo is wherever the site already showed the person, and evaluators never get students' photos. The server draws its own small WebP images (SkiaSharp, MIT) and keeps nothing else of the upload. They are in a folder and a volume of their own (`pictures`), in the backup and the restore, and can be read only with a ticket for one account. Admins remove an unsuitable one in the list of accounts, and its owner is told. Found on the way and corrected before the commit: the new table's key to the account did not follow a changed address; a new test now checks every such key. Checked in Edge for all five roles in both languages, on phone widths and in dark mode.
39. **Security review (D125), done 30 Dec 2026.** Every endpoint's access rule is now written down in a test and tried with every role, and by people of the right role from elsewhere. Five faults were found and fixed: a crafted sign-in link that led to another site, missing protective headers, limits that a visitor with IPv6 could escape, ID pictures that unpack to gigabytes, and base images on the staging site that never got newer. No secret is in the repository or its history, and no .NET package has a known vulnerability. Checked: all backend tests (389, 10 new), all website tests (1626, 11 new), and every role's work in Edge.
40. **Drafts of the privacy policy and the terms (D126), done 30 Dec 2026** (frontend only). `/privacy` and `/terms` in Arabic and English, marked as drafts for legal review, linked in the footer, at registration and in the settings. The policy lists what the site stores, why, for how long, who sees it, which other services get something, and how to ask for deletion. What only the owner or a lawyer can decide is marked in the text. Tests compare the policy's times with the backend, and fail when a new table is not covered. The containers' logs are limited now. Checked in Edge: both pages, both languages, light and dark, computer and phone.
41. **Both Word documents, done 30 Dec 2026.** `TalentBridge Backend Chapter.docx` describes the state of 30 December 2026: every section of the list below, a new chapter 10 about deployment and operation, 133 endpoints in Appendix A and decisions D1 to D126 in Appendix B. `TalentBridge AI Model.docx` describes the text AI as built and marks what is still a plan; the ID verification AI has a section of its own. Both keep their look. Checked: the structure of the files, every page as Word shows it, and by script Appendix A against the access rules that `AccessRulesTests` holds. That showed two wrong entries of the old chapter, now corrected: who may log out, and who may open a job offer.

42. **The Backend Chapter again, done 30 Dec 2026.** `TalentBridge Backend Chapter.docx` now has the password standard, a section about archiving and deletion (6.6), the lighter update of the staging site, the site's own fonts, all 137 endpoints in Appendix A and the decisions D1 to D130 and D132 in Appendix B. Checked: the structure of the file, every page as Word shows it, the page numbers in the contents, Appendix A against the controllers and `AccessRulesTests`, and Appendix B against the decision log. PyTorch (D131) and the fixes from the user's testing come in a last update.

43. **The real site (D133), installed on the VM 31 Dec 2026, still closed** (deployment and the website; nothing in the backend's code). Tested from inside the VM, without Pangolin. Open: the user adds the site in Pangolin, then the check through Pangolin with the certificate, `www`, the live connection and two visitors. `docker-compose.production.yml`, `docker-compose.showcase.yml` and `deploy/production/` install the site on the user's Azure VM behind Pangolin: no published port, a memory limit for each container, the invented test data, 20 emails a day and a backup every night. The website sends `www` to the site's own name. `.env.example` has empty values. A new workflow, *Real site*, tries all of it on GitHub.
    - Rules of the user for the VM: ask before anything about SSH or the firewall and before deleting anything; no sudo (the user runs those commands); touch only TalentBridge's own containers, networks and volumes; never change or restart Pangolin or anything in `/opt/pangolin`; never clean up the whole server; never read or print `.env`.
    - Before real students: everything in "From the showcase to real students" (`backend/Readme.md`).
44. **Website texts, part 1 done 31 Dec 2026** (frontend only). The user's corrections: the footer, the menus ("Challenges and solutions", "Evaluators and representatives"), the registration, "waiting for" on the dashboards, "submit" for solutions everywhere, and the card about AI on the home page. A long menu text takes two lines in English and was checked at six widths from 320 to 1920 pixels.
    - **Part 2 done 31 Dec 2026 (D134).** All other English texts were compared with the Arabic. The user approved the list of 228 (old → new) and one Arabic word. Also changed: the English of three emails, the names of fields in errors, and the API's titles as the English pages show them.

45. **A company's challenge together with a university (D135),** made on the branch `university-collaboration`, merged into `main` on 1 Jan 2027 with steps 46 and 47.
    - **The backend, done 31 Dec 2026:** the table `Collaborations`, three new states of a challenge, five endpoints, seven kinds of notifications, two numbers for the home pages, the migration `UniversityCollaborations`. The website only got what it needs to keep working with it: the new values, and Arabic and English for the new messages.
    - **The company's and the students' pages, done 31 Dec 2026:** the form with what happens at the university, the state and the reason on the challenge's page, withdrawing, two new tabs, the home page, and both names wherever students see such a challenge.
    - **The university's and the Admins' pages, done 31 Dec 2026:** the requests, the answer with what it means before it is given, following the teams, the lead's and the Admins' home pages, and the new parts of the privacy policy and the terms.
    - **Test data, the last check and the Backend Chapter, done 31 Dec 2026:** the script makes one waiting request and one accepted collaboration, also when a test site is updated. The whole way was tried in Edge with the real backend, in both languages.
46. **Who is told when a challenge ends (D136), done 31 Dec 2026.** An Admin who closes or withdraws a challenge: its representatives and its poster, also at a university. A challenge that a university had accepted and that is closed before its deadline: the university's lead. Three kinds of notifications, no migration.
47. **An update of the real site while it is closed in Pangolin (D137), done 31 Dec 2026.** `production.sh update` looks first whether visitors get through. If not, it checks the new version only inside the VM and says so. A second job of the workflow *Real site* does the same as on the server: it installs the version on `main`, closes the site and updates it.
48. **A wrong sentence on the solution page, fixed 1 Jan 2027** (frontend only, reported by the user). When a challenge was closed before its deadline and a solution had no score yet, the panel "Scores" said "Scoring starts after the deadline", although scoring was already open. The sentence looked only at the deadline; now it follows the same rule as the scoring form (`CanReview` in `SolutionDetails.razor`). A new test checks the four roles that see the page, in both languages (8 cases, 1,810 website tests in all).
49. **The site can be installed as an app (D138), done 1 Jan 2027** (frontend only, on the branch `installable-app`). Our name, logo and colours on the home screen, a window without the browser's bars, and a page in both languages that says "You are offline", with a button to try again. Nothing is stored, and the pages still need a connection. The sign-in rules, the reconnect box, the security headers, the language and the theme were checked in such a window, also behind a login like Pangolin's. 29 new tests, 1,839 website tests in all. Open: a try on a real Android phone and a real iPhone.

## Documentation audit (26 Dec 2026)

The backend code was compared with every document in `CLAUDE.md`, and the gaps were fixed: as-built lines and statuses in the decision log, two-factor authentication in the domain model, function and use case documents, an endpoint index in `SEQUENCE_DIAGRAMS.md`, all settings in `backend/Readme.md`, and the frontend plan in `PROJECT_PLAN.md`. Five sequence diagrams (3, 9, 10, 12, 14) did not show at all because of a semicolon in their text; every diagram now parses. The tables, columns and constraints of `DATABASE_V2.md` already matched. Open, for the user:

1. **D67 or D56:** an ID applicant whose major has no match at the linked university: D67 says the student picks one later; the code refuses that and the lead or an Admin sets it (D56). **Decided 29 Dec 2026:** D56 stands, D67 is corrected.
2. **University staff emails (D8):** the API accepts any email for a partner university's representatives and evaluators. **Decided 29 Dec 2026:** not enforced in this release.
3. **Admin staff profiles (UC40):** they can be added and listed, not edited. **Decided 30 Dec 2026:** they can be changed (D107).
4. **Representatives (UC5):** they cannot be renamed; evaluators can. **Decided 30 Dec 2026:** they can be renamed (D107).
5. **Swagger:** 12 endpoints have no summary and 41 request bodies have no example. Fixing it changes backend code. **Decided 30 Dec 2026:** all of them get one (D112).

## After the frontend phase: the Word documents

Both were updated on 30 December 2026 from the Markdown docs (step 41), and the Backend Chapter once more in the night (step 42) and, with the user's permission, twice on 31 December (steps 45 to 47) and on 1 January 2027 (step 49). `Documentation/TalentBridge Backend Chapter.docx` covers D1 to D130 and D132 to D138, `Documentation/TalentBridge AI Model.docx` the state of step 41. The list of what had to change in step 41 is in this file's history (commit `88cd86e`).

From here on the rule in `CLAUDE.md` applies again: they are not edited with every change. A backend change adds the sections it affects to this running list, for the next update. The user wants one last update, with PyTorch and the fixes from the testing.

| Document and section | What to change | Source |
|---|---|---|
| Backend Chapter: 1.3 (number of decisions), 13 (row "PyTorch version"), Appendix B (its first paragraph, and the row D131). AI Model: the versions, if it names them | The new PyTorch version in both AI services, once it is in use | D131 |
| Backend Chapter: 10.7 and 13 (row "Deployment") | The real site is open to visitors, once it is | D133 |
| Backend Chapter: what the fixes touch; the number of tests in 11 | The fixes from the user's testing | their decisions |

