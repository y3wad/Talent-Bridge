# TalentBridge Project Plan

Development timeline from **18 October 2026** to the first release on **1 January 2027**.

- **Backend:** ASP.NET Core Web API (C#), Entity Framework Core, PostgreSQL
- **Frontend:** Blazor WebAssembly PWA (C#, Razor `.razor` files, HTML and CSS), installable on Android
- **Database design:** see [DATABASE.md](DATABASE.md)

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
    Run PostgreSQL and first migration    :active, be1, 2026-10-18, 3d
    Entities and migrations for full schema :be2, 2026-10-21, 7d
    Authentication and roles              :be3, 2026-10-28, 14d
    Challenges API                        :be4, 2026-11-11, 7d
    Teams and submissions API             :be5, 2026-11-18, 12d
    Evaluations rewards and job offers API :be6, 2026-11-30, 14d
    API tests and Swagger documentation   :be7, 2026-12-07, 14d

    section Frontend
    Blazor PWA project setup              :fe1, 2026-11-02, 7d
    Layout and shared CSS                 :fe2, 2026-11-04, 10d
    Login and registration pages          :fe3, 2026-11-11, 10d
    Challenge pages                       :fe4, 2026-11-18, 12d
    Team and submission pages             :fe5, 2026-11-30, 12d
    Evaluation and dashboard pages        :fe6, 2026-12-14, 10d
    PWA install and offline shell         :fe7, 2026-12-14, 7d

    section Integration and release
    Integration testing and bug fixing    :i1, 2026-12-14, 14d
    Deployment with hosted database       :i2, 2026-12-21, 7d
    Final documentation                   :i3, 2026-12-24, 8d
    First release                         :milestone, m1, 2027-01-01, 0d
```

## Phases

### Backend

| Task | Dates | Deliverable |
|---|---|---|
| Run PostgreSQL and first migration | 18 Oct to 21 Oct | Database running, `Challenges` table created |
| Entities and migrations for full schema | 21 Oct to 28 Oct | All tables from `DATABASE.md` created through EF Core |
| Authentication and roles | 28 Oct to 11 Nov | Registration and login with JWT, role-based authorization |
| Challenges API | 11 Nov to 18 Nov | Create, list, view and close challenges; public and university-directed |
| Teams and submissions API | 18 Nov to 30 Nov | Create teams, manage members, submit solutions |
| Evaluations, rewards and job offers API | 30 Nov to 14 Dec | Scoring, reward assignment, job offers |
| API tests and Swagger documentation | 7 Dec to 21 Dec | Automated tests for key endpoints, documented API |

### Frontend

| Task | Dates | Deliverable |
|---|---|---|
| Blazor PWA project setup | 2 Nov to 9 Nov | `/frontend` project, `HttpClient` wired to the API, CORS enabled |
| Layout and shared CSS | 4 Nov to 14 Nov | Responsive, mobile-first layout and navigation |
| Login and registration pages | 11 Nov to 21 Nov | Working sign-in against the authentication API |
| Challenge pages | 18 Nov to 30 Nov | Browse, view and post challenges |
| Team and submission pages | 30 Nov to 12 Dec | Create teams, submit solutions |
| Evaluation and dashboard pages | 14 Dec to 24 Dec | Role-based dashboards for students, companies, universities, evaluators |
| PWA install and offline shell | 14 Dec to 21 Dec | Installable on Android, app shell cached |

### Integration and release

| Task | Dates | Deliverable |
|---|---|---|
| Integration testing and bug fixing | 14 Dec to 28 Dec | Full workflow tested end to end |
| Deployment with hosted database | 21 Dec to 28 Dec | Backend and frontend online over HTTPS, hosted PostgreSQL |
| Final documentation | 24 Dec to 1 Jan | README, database docs, API docs, setup guide |
| First release | 1 Jan 2027 | Milestone |

## Dependencies and assumptions

- The frontend starts in November, after the first backend endpoints exist. Early pages can use placeholder data until the real API is ready.
- Login pages depend on the authentication API being finished (11 Nov).
- Installable PWA features require the site to be served over HTTPS.
- The plan assumes part-time work and includes some overlap between backend and frontend tasks.

## Risks

| Risk | Mitigation |
|---|---|
| Authentication takes longer than planned | Start it early and keep the first version simple (email and password with roles) |
| Blazor WebAssembly first load is slow on weak connections | Test on a real Android phone early, rely on PWA caching |
| Schema changes during development | Keep `DATABASE.md` and migrations in sync, commit each change separately |
| Late deployment problems | Deploy a first test version to a hosted environment before December |
