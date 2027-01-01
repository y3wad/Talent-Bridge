# TalentBridge Project Plan

Development timeline from **18 October 2026** to the first release on **1 January 2027**. The backend schedule was replanned on **15 December 2026** after the design changes in `CHANGE_PLAN.md` (shared accounts with admin profiles, student applications, challenge categories and moderation, job offer recipients, support threads); each decision is recorded in [DECISIONS.md](DECISIONS.md). The release date did not change.

- **Backend:** ASP.NET Core Web API (C#), Entity Framework Core, PostgreSQL
- **Frontend:** Blazor Server (C#, Razor `.razor` files, HTML and CSS) for the first release. The site can be installed as an app and needs a connection (D138); a Blazor WebAssembly app is future work (D88). The pages and their scope: [FRONTEND_GAPS.md](FRONTEND_GAPS.md)
- **Database design:** see [DATABASE_V2.md](Architecture/DataBase_Archeticture/DATABASE_V2.md)

> Update this chart as work progresses: change a task's status (`done`, `active`) and adjust dates if the plan changes.

## Gantt chart

```mermaid
gantt
    title TalentBridge development plan (Oct 2026 to Jan 2027)
    dateFormat YYYY-MM-DD
    axisFormat %d %b

    section Planning
    Requirements and database design      :done, p1, 2026-10-09, 2026-10-18

    section Backend
    Run PostgreSQL and first migration    :done, be1, 2026-10-18, 3d
    Entities for full schema (Step 1)     :done, be2, 2026-10-21, 2026-12-15
    Housekeeping and V2 doc update        :done, be3, 2026-12-15, 1d
    Entity update and InitialSchema migration :done, be4, 2026-12-15, 2d
    Authentication, accounts and roles    :done, be5, 2026-12-16, 1d
    Challenges API and AI hooks           :done, be6, 2026-12-16, 1d
    Teams and submissions API             :done, be7, 2026-12-16, 1d
    Evaluations rewards and job offers API :done, be8, 2026-12-16, 1d
    Student verification API              :done, be9, 2026-12-16, 1d
    Support threads API                   :done, be11, 2026-12-16, 1d
    AI services (text and ID)             :done, be12, 2026-12-16, 2d
    API tests and Swagger documentation   :done, be10, 2026-12-17, 1d
    Completion pass for production (Step 6) :done, be13, 2026-12-17, 2026-12-24
    Change password                       :done, be14, 2026-12-26, 1d
    Refresh token grace window            :done, be15, 2026-12-26, 1d
    Email confirmation at registration    :done, be16, 2026-12-29, 1d

    section Frontend
    Design prototype with mock data       :done, fe1, 2026-11-11, 2026-12-17
    Clean-up and gap list by role         :done, fe2, 2026-12-26, 1d
    Foundation (API client, sessions, sign-in with 2FA, roles) :done, fe3, 2026-12-26, 1d
    Arabic and English on the whole site  :done, fe7, 2026-12-28, 1d
    Duplicated tab without Remember me    :done, fe4, 2026-12-28, 1d
    Core loop pages (students, companies, Admin ID review) :done, fe5, 2026-12-28, 2d
    Every other feature (parts 3 to 7)    :done, fe6, 2026-12-30, 1d

    section Integration and release
    Each page tested against the real backend :i1, 2026-12-28, 4d
    Staging site on the test VM           :done, i4, 2026-12-29, 1d
    Deployment on the real server         :i2, 2026-12-31, 2d
    Final documentation                   :i3, 2026-12-26, 6d
    First release                         :milestone, m1, 2027-01-01, 0d
```

## Phases

### Backend

| Task | Dates | Status | Deliverable |
|---|---|---|---|
| Run PostgreSQL and first migration | 18 Oct to 21 Oct | Done | Database running, `Challenges` table created |
| Entities for full schema (Step 1) | 21 Oct to 15 Dec | Done | All entities, enums and Fluent API configuration from the V2 docs; the backend builds |
| Housekeeping and V2 doc update | 15 Dec | Done | `backend/` folder name, old docs archived, V2 docs updated to `CHANGE_PLAN.md`, decision log started |
| Entity update and InitialSchema migration | 15 Dec to 16 Dec | Done | Entities match the updated docs, `InitialSchema` migration with `ON UPDATE CASCADE` for email keys |
| Authentication, accounts and roles | 16 Dec | Done | `Accounts` with `IsActive`, admin staff profiles, registration for partner students, login with JWT access and rotated refresh tokens, immediate account disabling, first Admin seeded from configuration, role-based authorization for the four roles |
| Challenges API and AI hooks | 16 Dec | Done | Post, edit, close and browse challenges with visibility rules; AI classification into categories, low-effort blocking, Admin unblock and manual check when the AI fails, recommendations with fallback |
| Teams and submissions API | 16 Dec | Done | Teams formed per challenge with invitations the student accepts, leader-only member changes, members fixed from submission to result and recorded with the submission; representing a university approved by its representatives; one submission per team, editable until the deadline, eligibility and team size checks; submission lists for organizations and student profiles |
| Evaluations, rewards and job offers API | 16 Dec | Done | Review after the deadline, one evaluation per evaluator with a 0–100 score and two feedback texts, team feedback without scores or rankings, rejection only for invalid work, winner selection with at least one described reward and the others marked NotSelected, Admins change or delete rewards, job offers from company representatives and evaluators (attached offers to one, several or all recorded members) with answers and withdrawal |
| Student verification API | 16 Dec | Done | Applications with student ID proof (no account until approved), private server file storage for ID images with retention, university list that narrows while typing (typed name kept when nothing matches), image check by a separate ID verification AI, Admin review with a required rejection note and linking a listed university at approval, result shown at login, reapplying, limits per email and per IP |
| Support threads API | 16 Dec | Done | Real-time threads between representatives and staff (SignalR hub with staff, organization and thread groups; messages stored, then pushed; REST fallback), any Admin replies, assigning, closing and reopening, reporting a student; university colleges with a lead representative, college representatives and majors, college-scoped threads (university-wide ones for the lead) and student list, Admin organization management; major changes and transfers between colleges, the Admin-checked major of ID applicants, removing a replaced lead (D56), clear errors for oversize ID uploads (D57) |
| AI services (text and ID) | 16 Dec to 17 Dec | Done | Two Python FastAPI services in `ai/`. The text AI (multilingual-e5-base) classifies challenges into at most three categories, flags copies within an organization's open challenges, filler and vagueness, and ranks recommendations; its vectors are re-synced by the backend. The ID AI scores face, text and full-card crops with Community Forensics and adds MRZ, barcode, name, metadata and screen-photo checks. Calibrated on sample data, tested with the real models and end to end with the backend (D58–D60) |
| API tests and Swagger documentation | 17 Dec | Done | 89 xUnit integration tests (215 on 26 Dec) over the real HTTP pipeline against a separate local test database, covering every module (D61). Swagger UI with JWT Authorize and example bodies, in Development only. Run instructions in `backend/Readme.md` |
| Completion pass for production (Step 6) | 17 Dec to 24 Dec | Done | CORS, rate limits, forwarded headers, one error format, log redaction, HSTS, configuration by environment variables, startup checks, two-factor authentication, migrations as a deploy step, `/health`, Docker images and Compose, encrypted backups with a tested restore, CI on GitHub Actions (D69 to D87) |
| Change password | 26 Dec | Done | `POST /api/auth/password`, which ends the account's other sessions (D92) |
| Refresh token grace window | 26 Dec | Done | Tabs that renew the same session at once stay signed in; changes to one account's sessions run one after another, and a password change also stops sign-ins in progress (D94) |

### Frontend

The first plan (a Blazor WebAssembly PWA from 2 November, page by page) was replaced on 26 December: the pages that existed were a Blazor Server design prototype with mock data, so the first release builds on it (D88). Since 29 December the release waits until every feature in [FRONTEND_GAPS.md](FRONTEND_GAPS.md) works on the site (D93). **The dates below, 1 January included, are the old ones: the user will give the new release date.** Order and status: `CHANGE_PLAN.md`, "Current work order".

| Task | Dates | Status | Deliverable |
|---|---|---|---|
| Design prototype | 11 Nov to 17 Dec | Done | Arabic pages and styles for students, companies, universities and Admins, with mock data |
| Clean-up and gap list | 26 Dec | Done | Duplicate files removed so the project builds (D81); what each role needs, with its scope |
| Foundation | 26 Dec | Done | .NET 10; one API client that forwards the user's address; sessions; error display; sign-in with two-factor authentication; navigation by role; `frontend.Tests` and a CI job (D88 to D91); browser smoke test against the real backend |
| Arabic and English | 28 Dec | Done | A language switch on every page; layouts, home, sign-in, registration and Settings in both languages; the other pages follow as they are built (D95) |
| Duplicated tab without "Remember me" | 28 Dec | Done | Duplicated tabs share one session and no longer end the user's other sessions (D97) |
| Two remembered accounts in one browser | 29 Dec | Done | The older tab goes over to the account that signed in last and says so; nothing is sent as the wrong account (D90) |
| Email confirmation | 29 Dec | Done | Registration and the ID application in two steps, with a 6-digit code to the email address first (D100) |
| Core loop pages | 28 and 29 Dec | Done | Student registration and the ID application (D98); the student's challenges, team, submission and result (D101); the Admin's organizations, challenge checks and accounts, and the evaluators of an organization (D113); posting a challenge and following its solutions (D114); scoring them and choosing the winner (D115); the Admin's review of ID applications (D116); the university representatives' team requests, colleges, majors, students and transfers (D117) |
| Every other feature | 30 Dec | Done | Everything else the backend can do: closing challenges, their fields and the Admin's remaining tools (D118), job offers (D119), the support chat (D120), and Settings, profiles and home pages with numbers for every role (D121, D105) are done. Then the features whose designs, D102 to D112, the user approved on 30 Dec: every API error in Arabic (D110), the forgotten password (D103), students' skills, profile and setup (D102), notifications with the email about an ID application (D104), the Admin's list of all accounts (D106), changing Admin profiles and representatives' names (D107), the AI models stored on the server (D111), turning off two-factor authentication after a lost phone (D108), closed tabs that stay signed out (D109), and a summary and an example for every endpoint in Swagger (D112). Every page now shows real data in both languages |
| Photo and background | 30 Dec | Done | Every account can have a photo and a profile background; the photo is shown wherever the person was shown before, but not to evaluators for students; Admins can remove one (D124) |
| Security review | 30 Dec | Done | Every endpoint, uploads, sessions, secrets and packages were checked; five faults were fixed, and a test now holds the access rule of every endpoint (D125) |
| Privacy policy and terms | 30 Dec | Draft | Pages in both languages that say what the site stores, why and for how long; waiting for a legal review (D126) |
| Password standard | 30 Dec | Done | Every new password needs capital and small letters and a number, and may not be a common one or contain its owner's name or email; the page ticks the rules off while it is typed (D129) |
| Archive and delete accounts | 30 Dec | Done | Admins archive an account and restore it, or delete it permanently when its owner asks for it; shared work keeps the name (D130) |
| Delete a rejected ID application | 30 Dec | Done | Admins delete it with its picture and everything in it, after a question; the person can apply again (D132) |
| Word documents | 30 Dec | Done | The backend chapter (with D127 to D130 and D132) and the AI document describe the state of 30 December 2026; a last update follows after the testing, with the new PyTorch version |
| Every page real and in both languages | 30 Dec | Done | No page was taken out instead of being finished (D96) |
| Installable app | 1 Jan | Done | The site can be installed on phones and computers, with our name, logo and colours. It needs a connection, and says so when there is none (D138) |

### Integration and release

| Task | Dates | Deliverable |
|---|---|---|
| Each page tested against the real backend | with the pages | Full workflow tested end to end |
| Staging site on the test VM | 29 Dec, then after every finished part | The whole platform over HTTPS in Production mode, with test data, updated by one command that puts the old version back when a check fails (D99) |
| Deployment on the real server | from 31 Dec | The whole platform with its own PostgreSQL at https://talentbridge.company, behind Pangolin, first as a showcase with invented data (D133). Installed on 31 Dec and tested from inside the server; the user opens it in Pangolin |
| A company's challenge together with a university (D135) | from 31 Dec | A partner university accepts a company's challenge before its students see it, and follows it. Done 31 Dec 2026, with notifications when a challenge ends early or an Admin ends it (D136); on the real server and, after the user's test there, on `main` since 1 Jan 2027 |
| Final documentation | 26 Dec to 1 Jan | README, database docs, API docs, setup guide |
| First release | 1 Jan 2027 | Milestone |

## Dependencies and assumptions

- The pages depend on the backend API. What was planned until 26 December and the email confirmation (D100) are finished; the features of part 7 (`CHANGE_PLAN.md`) add to it. The pages started after the last session fix, the duplicated tab (D97).
- The core loop comes first, then everything else; the release waits for all of it (D93).
- Only an HTTPS site keeps passwords and tokens safe on the way, so the deployment includes certificates.
- The plan assumes part-time work and includes some overlap between backend and frontend tasks.

## Risks

| Risk | Mitigation |
|---|---|
| Authentication takes longer than planned | Start it early and keep the first version simple (email and password with roles) |
| The replanned backend schedule is tight (17 days to release) | Tasks overlap because the deadline cannot move. Build the rules from the V2 docs first; keep AI calls behind a client with a fallback, so the API works while the AI service is unfinished |
| Blazor Server needs a steady connection, and every open page uses server memory | Test on a real phone on mobile data, also as the installed app, which shows "You are offline" (D138); the WebAssembly app stays future work (D88) |
| The whole product before the release is much more work than the first plan | The core loop first, then part by part, each finished, tested and on the staging site; the release date follows from the user (D93) |
| Schema changes during development | Keep `DATABASE_V2.md` and migrations in sync, commit each change separately |
| Late deployment problems | The staging site runs the same images, startup checks and proxy set-up as the release, and gets every finished part (D99) |
| The AI services need memory | The text AI uses about 2.2 GB and the ID AI about 2.0 GB of RAM; on the 8 GB development PC they could not run at the same time as the rest. Host them on a server with at least 8 GB free, or on separate machines; the backend works without them (fallbacks, D38, D53) |
| AI thresholds were set on small sample sets | Re-check them with real challenges and real, consented ID images after release; every threshold is an environment variable |

## Future work

Not in the first release (D27, D93). Notifications, forgot password, the student profile and the two-factor self-reset were on this list until 29 December 2026; they now belong to the release.

- **Pages without a connection, and push notifications:** the site can be installed (D138), but its pages come from the server. Opening them without a connection would need the frontend as a Blazor WebAssembly PWA (D88).
- **Cloud object storage** for uploaded files, replacing the private server file storage behind `IFileStorage`.
- **AI calibration with real data:** the trained challenge classifier from the AI model design once labelled challenges exist, and the ID AI thresholds checked against real, consented student ID images and known AI-made or edited ones (D58, D59).
