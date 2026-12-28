# Frontend gaps

What the frontend in `4. frontend/` needs so that every backend feature can be used, role by role, compared with the pages that exist on 26 December 2026. Each row is marked **1 January** (in the first release) or **after release**. The marks are a proposal: agree or change them before the pages are built.

The existing pages are a design prototype: Arabic, with mock data from in-memory classes (`Data/Lists.cs`, `Services/*State.cs`) and no calls to the API. Their layout and CSS are kept. Their data, forms and actions are replaced with the real API, and some concepts differ from the backend (marked **outdated** below).

## Decisions needed first

Answered on 26 December 2026: Q1 Blazor Server, with the user's address forwarded to the API (D88); Q2 .NET 10 (D89); Q3 as proposed, with persistent Data Protection keys that are backed up (D90); Q4 the English title plus a short Arabic message by status (D91). The marks below and the cut list are agreed (D93). Of the features with no endpoint, only change password is added to the backend for 1 January (D92); company and university self-registration is removed from the pages.

| # | Question | Why it matters | Proposal |
|---|---|---|---|
| Q1 | **Blazor Server or WebAssembly?** `PROJECT_PLAN.md` says "Blazor WebAssembly PWA, installable on Android". The existing project is **Blazor Server** (`AddInteractiveServerComponents`): every page runs on the server over a live connection, so it is not an installable offline PWA. | It decides how the API client works. Server: tokens are kept in the server's memory for the browser tab, the browser never sees them, and no CORS is needed. WebAssembly: tokens are kept in the browser, calls go straight to the API, and CORS applies (D69). Converting costs about a day before any feature work. | Keep **Blazor Server** for 1 January, and record a decision changing the plan. The PWA is marked after release. |
| Q2 | **.NET 8 or .NET 10?** The project targets `net8.0`; the backend, CI and this machine use .NET 10 (only the .NET 10 runtime is installed). | A .NET 8 app does not run on the .NET 10 runtime: `blazor.web.js` is missing. | Move the frontend to `net10.0`. |
| Q3 | **Sign-in after a page reload.** With Blazor Server, a reload starts a new connection and loses the tokens kept in memory. | Users would sign in again on every reload. | Keep the refresh token in `ProtectedLocalStorage` (encrypted by the frontend server's Data Protection keys), and the access token in memory only. "Remember me" off: `ProtectedSessionStorage`, which ends with the tab. |
| Q4 | **Language.** The pages are Arabic, with an Arabic/English switch (`LanguageState`). The API's error titles are English. | Error messages appear in English inside an Arabic page. | Show the API's title as it is for 1 January. Translations of the known titles after release. **Changed on 28 December 2026 (D95):** the whole site gets both languages; the API's titles stay English, except those of sign-in, registration and the ID application, which are in Arabic on Arabic pages (D98). |

## Backend features with no endpoint

The existing pages show these, but the backend has no endpoint for them. The rule for this phase is no backend changes without asking, so each one is either left out of the page or becomes a backend decision.

| Feature on a page today | Where | Backend | Proposal |
|---|---|---|---|
| Notifications (bell, notification pages) | Student, company and university `Notifications`, the state classes | None. Email notifications are future work (D27). There are no in-app notifications. | **After release.** Remove the bell and the pages for 1 January. Results are shown where they happen (application status at login, submission status, offers received). |
| "Forgot password?" | `Login` | No password reset (it would need email, D27) | **After release.** Remove the link; an Admin can help. |
| Change password | `Settings` (all roles) | `POST /api/auth/password`, added on 26 December 2026 (D92): current password, new password, and a code with 2FA on; ends the other sessions | **1 January:** a form in the Settings security section. |
| Company and university self-registration | `Register` (account type "company" and "university") | None. Admins add organizations and their representatives (`POST /api/organizations`, `/representatives`). | **1 January:** `Register` covers students only (partner registration and the ID application). Companies and universities contact the Admins (text on the page). **Done on 28 December 2026** (D98). |
| Student number, year of study, skills, personal link at registration and in the profile | `Register`, `Profile` | `RegisterStudentRequest` has email, password, full name, university and major only. There is no student profile editing. | **1 January:** drop these fields. A student profile (skills, links) is **after release** and a backend decision. **Dropped from registration on 28 December 2026** (D98); the profile page follows. |
| "All users" list with search, join date and last activity | `AdminUsers` | No list of all accounts. `GET /api/admin/staff` lists Admins. Organizations list their representatives and evaluators; universities list their students. Disable and enable work by email. | **1 January:** an "Accounts" page with disable, enable and 2FA reset by email, plus the lists that exist. A searchable list of all accounts is **after release** and a backend decision. |
| Supervisors with "maximum teams" and assigning supervisors to teams | `UniversitySupervisors` | The backend has **evaluators** (D63, D64): accounts of a company, or of a university college, who evaluate submissions. There are no supervisors and no team assignment. | **Outdated.** Replaced by an Evaluators page (see Representative). |
| Companies sending challenge requests that a university approves and "publishes to students" | `UniversityRequests`, `UniversityRequestsState` | None. Universities and companies both post challenges themselves (`Visibility` `Public` or `University`). What a university approves is a **team's request to represent it** (`/api/representation-requests`). | **Outdated.** Replaced by a Representation requests page. |
| "Account requests" with organization documents | `AdminAccounts` | What Admins review are **student ID applications** (`/api/verifications`, with the ID image). | **Outdated.** Replaced by an ID applications page. |
| Dashboard statistics | Every dashboard | No statistics endpoint. | **1 January:** dashboards show counts and short lists taken from the list endpoints. Real statistics are **after release**. |

## Language and data of each page (28 December 2026)

The rule for the release (D96): a page that still shows sample data, or has only one language, is removed from the menus and cannot be opened by its address. A page is built in both languages from the start (D95), so both columns change together.

| Page | Address | Languages | Data |
|---|---|---|---|
| Home | `/` | Both | None needed: the sample challenges and counters were removed on 28 December |
| Sign-in | `/login` | Both | **Real** |
| Registration and ID application | `/register`, `/apply` | Both | **Real** (D98) |
| Settings (student) | `/settings` | Both | **Real**: the account, the appearance and the language. The other sections were removed on 28 December and come back when they work. |
| Student: dashboard, challenges, challenge details, projects, submit a solution, team, profile, notifications | `/dashboard`, `/challenges`, `/challenge-details`, `/projects`, `/submit-solution`, `/team`, `/profile`, `/notifications` | Arabic | Sample |
| Company: dashboard, challenges, new challenge, solutions, profile, settings, notifications | `/company` and below | Arabic | Sample |
| University: dashboard, requests, students, supervisors, profile, settings, notifications | `/university` and below | Arabic | Sample |
| Evaluator: dashboard | `/evaluator` | Arabic | A placeholder text |
| Admin: dashboard, accounts, challenges, users | `/admin` and below | Arabic | Sample |
| Error page | `/Error` | English | The framework's default text |

## Every role: foundation

Built on 26 December 2026 (D88 to D91), except the 2FA settings section, which comes with the Settings pages. Tested with `frontend.Tests`, and in the browser against the real backend (CHANGE_PLAN, "Frontend phase", step 6).

| Feature | Endpoints | Page now | Gap | Scope |
|---|---|---|---|---|
| One typed API client: access token on every call, automatic refresh, sign-out when refresh fails | `POST /api/auth/refresh`, `POST /api/auth/logout` | None (no API calls) | New, the base of everything | 1 January |
| Error display: the ProblemDetails `title`, field errors from `errors`, and the `traceId` to quote to support | All | None | New shared component | 1 January |
| 429: "try again in …" from `Retry-After`, the form blocked until then | Login, register, apply, 2FA codes, refresh, `/health` | None | New, in the API client | 1 January |
| Sign-in: password, then **Required** (code or recovery code) or **SetupRequired** (QR code, manual key, confirm, show the 10 recovery codes once) | `POST /api/auth/login`, `/2fa/verify`, `/2fa/setup`, `/2fa/confirm` | `Login` (email and password only, plus a role picker) | Rewrite the form. Remove the role picker: the role comes from the account. Add the two 2FA steps and the 403 for a disabled account. | 1 January |
| Who am I, and navigation by role | `GET /api/auth/me` | Separate layouts by URL (`/`, `/company`, `/university`, `/admin`) | One sign-in, then the menu for the role: Student, Representative (company or university; lead or college), Evaluator, Admin | 1 January |
| Sign out | `POST /api/auth/logout` | Links only | Real sign-out | 1 January |
| 2FA settings: status, turn it on (password needed, D87), new recovery codes, turn it off (not for Admins and Representatives) | `GET /api/auth/2fa`, `/2fa/setup` (with password), `/2fa/confirm`, `/2fa/recovery-codes`, `/2fa/disable` | `Settings` (language and mock options) | Add a security section | 1 January: status and new recovery codes. Optional 2FA for Students and Evaluators: **after release** |
| Language switch: Arabic and English on every page, in the header of every layout (D95) | none | Built on 28 December 2026, with home, sign-in, registration and Settings in both languages | The other pages are written in both languages when they are built (list below) | 1 January |
| The box shown when the connection to the server is lost | none | Our own, in both languages, since 28 December 2026 (`ReconnectBox`) | None | 1 January |
| Installable PWA, offline shell | none | none | Depends on Q1 | after release |

## Anonymous visitor and ID applicant

| Feature | Endpoints | Page now | Gap | Scope |
|---|---|---|---|---|
| Landing page | none | `Home` (`/`), with registration and sign-in in the header | None. Registration finds the right way by the university, so there is no separate button to apply (D98) | 1 January |
| Partner university registration (university email) | `GET /api/universities`, `GET /api/universities/{id}/colleges` (majors), `POST /api/auth/register` | Built on 28 December 2026: `Register` (`/register`, D98) | None | 1 January |
| ID application for other universities: pick a listed university or type one, major, ID image (JPEG, PNG or WebP, 5 MB) | `GET /api/universities?search=`, `GET .../colleges`, `POST /api/verifications` (multipart) | Built on 28 December 2026: the same page, also at `/apply` (D98) | None | 1 January |
| Application result at login: Pending, Rejected (with the note), Approved (then signs in) | `POST /api/auth/login` (403 with the application) | None | Handled in the sign-in flow | 1 January |

## Student

| Feature | Endpoints | Page now | Gap | Scope |
|---|---|---|---|---|
| First major choice, if none yet | `PUT /api/students/me/major`, `GET .../colleges` | None | Shown on the dashboard until it is set | 1 January |
| Browse, search and filter challenges (category, skill, paging) | `GET /api/challenges`, `GET /api/categories`, `GET /api/skills` | `Challenges` (mock) | Real list and filters | 1 January |
| Recommended challenges | `GET /api/challenges/recommended` | `Dashboard` (mock) | Real list | 1 January |
| Challenge details | `GET /api/challenges/{id}` | `ChallengeDetails` at `/challenge-details` with no id | Route `/challenges/{id}` | 1 January |
| Team: form one for a challenge, rename, invite by email, cancel an invitation, remove a member, leave | `POST /api/challenges/{id}/teams`, `GET /api/teams`, `GET/PUT /api/teams/{id}`, `/invitations`, `/members/{email}`, `/leave` | `Team` (mock) | Real data and actions, by challenge | 1 January |
| Invitations received: accept or decline | `GET /api/invitations`, `/accept`, `/decline` | None (inside the notifications mock) | New section on the dashboard or the team page | 1 January |
| Ask to represent your university; withdraw | `POST/DELETE /api/teams/{id}/representation` | None | New, on the team page | 1 January |
| Submit a solution link; replace it before the deadline | `POST /api/challenges/{id}/submissions`, `PUT /api/submissions/{id}` | `SubmitSolution` (repository, video and demo fields; the backend takes one link) | Real form, the backend's fields only | 1 January |
| My submissions and results (won or not) | `GET /api/submissions/mine`, `GET /api/submissions/{id}` | `Projects` (mock) | Real list | 1 January |
| Feedback after the result (no scores or names) | `GET /api/submissions/{id}/feedback` | None | New, on the submission | 1 January |
| Job offers received: accept or decline | `GET /api/job-offers/received`, `PUT /api/job-offers/{id}/response` | None | New page | 1 January |
| Profile: account, university, college, major, submissions and wins | `GET /api/auth/me`, `GET /api/submissions/mine` | `Profile` (mock, with fields the backend lacks) | Read-only profile from real data | 1 January |

## Representative

A representative belongs to a **company** or a **university**. A university has one **lead** (the whole university) and **college representatives** (their own college, D55). The menu and the actions follow that scope. The backend refuses the rest, and the pages hide it.

### Company and university: challenges

| Feature | Endpoints | Page now | Gap | Scope |
|---|---|---|---|---|
| Post a challenge from the template; see the result: Open, Blocked with the AI's reasons, or PendingReview | `POST /api/challenges`, `GET /api/categories` | `CompanyNewChallenge` (mock) | Real form with the backend's fields (visibility Public or University, difficulty, deadline, skills, rewards), and the result shown | 1 January |
| My organization's challenges, by status | `GET /api/challenges?mine=true` | `CompanyChallenges` (mock); none for universities | Real list; also in the university menu | 1 January |
| Edit, close, choose the categories | `PUT /api/challenges/{id}`, `/close`, `/categories` | None | New, on the challenge | 1 January |
| A challenge's submissions and their evaluations | `GET /api/challenges/{id}/submissions`, `GET /api/submissions/{id}/evaluations` | `CompanySolutions` (mock) | Real data, read-only for representatives | 1 January |

### Company and university: people and offers

| Feature | Endpoints | Page now | Gap | Scope |
|---|---|---|---|---|
| Evaluators: add, rename, disable or enable. A company's representatives for the company; a college's representatives for their college; the lead for a college with no representative (D64). | `GET /api/organizations/{id}`, `POST .../evaluators`, `PUT .../evaluators/{id}`, `.../active` | `UniversitySupervisors` (**outdated**); none for companies | New Evaluators page for both | 1 January |
| Organization details: representatives, colleges | `GET /api/organizations/{id}` | `CompanyProfile`, `UniversityProfile` (mock) | Read-only, from real data | 1 January |
| Job offers (companies): send to one or more students, optionally for a win; list with each answer; withdraw | `POST /api/job-offers`, `GET /api/job-offers`, `GET /api/job-offers/{id}`, `/withdraw` | None | New page | 1 January |
| Support chat with the Admins: threads, live messages | `/api/support/threads` and `/hubs/support` (SignalR) | None | New page with the live hub | after release |

### University only

| Feature | Endpoints | Page now | Gap | Scope |
|---|---|---|---|---|
| Students (lead: all, or by college; college representative: their college) with their activity | `GET /api/universities/{id}/students` | `UniversityStudents` (mock) | Real list | 1 January |
| Representation requests from teams: approve or decline (lead, or the college of the team leader's major, D66) | `GET /api/representation-requests`, `POST /api/teams/{id}/representation/approve`, `/decline`, `GET /api/teams/{id}` | `UniversityRequests` (**outdated**) | Rewrite as representation requests | 1 January |
| Colleges and majors: add and rename colleges (lead); add, rename and remove majors, link a major to a category | `GET/POST/PUT .../colleges`, `POST/PUT/DELETE /api/colleges/{id}/majors` | None | New page | 1 January: the lead's colleges and majors. Category links: after release |
| College representatives (lead): add, move to another college, disable | `POST /api/organizations/{id}/representatives`, `.../college`, `.../active` | None | New, on the organization page | 1 January |
| Change a student's major; transfers between colleges (request, accept, decline, cancel) | `PUT .../students/{email}/major`, `/major-transfers` and its actions | None | New page | after release |
| Move a support thread to a college or university-wide | `PUT /api/support/threads/{id}/scope` | None | With the support chat | after release |

## Evaluator

No page exists for this role today. An evaluator belongs to a company, or to a university college.

| Feature | Endpoints | Page now | Gap | Scope |
|---|---|---|---|---|
| Dashboard: their organization's challenges and the submissions waiting | `GET /api/challenges?mine=true`, `GET /api/challenges/{id}/submissions` | None | New | 1 January |
| Post and manage challenges (evaluators are posters too) | As for representatives | None | Reuse the representatives' challenge pages | 1 January |
| Review a submission: start reviewing after the deadline, score 0–100 with "what worked well" and "what to improve", edit their own evaluation | `POST /api/submissions/{id}/review`, `POST .../evaluations`, `PUT /api/evaluations/{id}`, `GET .../evaluations` | None | New | 1 January |
| Reject an invalid submission, with feedback; change that feedback | `POST /api/submissions/{id}/reject`, `PUT .../rejection-feedback` | None | New | 1 January |
| Select the winner with at least one reward (Cash, Internship, Certificate, Prize); the challenge closes | `POST /api/submissions/{id}/winner` | None | New | 1 January |
| Job offers (company evaluators) | As for representatives | None | Reuse the representatives' offers page | 1 January |

## Admin

| Feature | Endpoints | Page now | Gap | Scope |
|---|---|---|---|---|
| ID applications: list by status, details with the AI flag and earlier attempts, the ID image, approve (with a listed university and the major) or reject with a note | `GET /api/verifications`, `GET /api/verifications/{id}`, `/proof`, `PUT .../review`, `GET /api/universities` | `AdminAccounts` (**outdated**: organization account requests) | Rewrite as ID applications | 1 January |
| Challenge moderation: the PendingReview queue, open or block by hand, unblock what the AI blocked, edit any challenge | `GET /api/challenges?status=PendingReview` (and Blocked), `PUT .../manual-review`, `POST .../unblock`, `PUT /api/challenges/{id}` | `AdminChallenges` (mock) | Real queue and actions | 1 January |
| Organizations: list, add, edit (partner flag, email domain), details | `GET/POST/PUT /api/organizations` | None | New | 1 January |
| Representatives: add (including a university's lead), move, disable; change the lead | `POST .../representatives`, `.../college`, `.../active`, `PUT .../lead` | None | New, on the organization | 1 January: add and disable. Changing the lead: after release |
| Evaluators of any organization | As for representatives | None | Reuse | 1 January |
| Admins (staff): list, add | `GET/POST /api/admin/staff` | None | New | 1 January |
| Accounts: disable, enable, reset 2FA (by email) | `POST /api/admin/accounts/{email}/disable`, `/enable`, `/2fa/reset` | `AdminUsers` (mock list; see "no endpoint") | Rewrite as an action form | 1 January |
| Categories: add, rename | `GET/POST/PUT /api/categories` | None | New | 1 January |
| Rewards override: change or delete a reward | `PUT/DELETE /api/rewards/{id}` | None | New, on the submission | after release |
| All job offers; withdraw | `GET /api/job-offers`, `/withdraw` | None | New | after release |
| Support threads: all threads, take or assign, reply live, close, reopen | `/api/support/threads...`, `/hubs/support` | None | With the support chat | after release |
| Re-sync the text AI's index | `POST /api/ai/index-sync` | None | One button | after release |
| Dashboard | the lists above | `AdminDashboard` (mock) | Counts from the lists | 1 January |

## Size of the proposed 1 January scope

50 rows are marked 1 January and 8 after release (not counting the features with no endpoint above). The 1 January rows are: the foundation 8, anonymous visitor 4, Student 12, Representative 7 (challenges 4, people and offers 3), university only 4, Evaluator 6, Admin 9. Several share components: the challenge form and list (representatives and evaluators), the people of an organization (representatives, Admins), and job offers (representatives, evaluators).

With six days left, this is tight. If it has to shrink, the proposal is to move these to after release first: university colleges and majors, college representatives, Admin categories, the job-offer pages for representatives and evaluators, and the dashboards beyond a plain menu.
