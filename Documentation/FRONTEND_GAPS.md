# Frontend gaps

What the frontend in `4. frontend/` needs so that every backend feature can be used, role by role, compared with the pages that exist on 26 December 2026. **Everything here is built before the release** (D93, changed by the user on 29 December 2026), except what is marked **not included**. The last column of each table names the part of the work order that builds it (`CHANGE_PLAN.md`, "Current work order"), or says **Done**. The marks "1 January" and "after release" that stood there until then no longer apply.

**Since 30 December 2026 everything here is done**, except what is marked **not included**.

The pages of 26 December were a design prototype: Arabic, with mock data from in-memory classes (`Services/*State.cs`) and no calls to the API. Their layout and CSS were kept. Their data, forms and actions were replaced with the real API, and some concepts differed from the backend (marked **outdated** below).

## Decisions needed first

Answered on 26 December 2026: Q1 Blazor Server, with the user's address forwarded to the API (D88); Q2 .NET 10 (D89); Q3 as proposed, with persistent Data Protection keys that are backed up (D90); Q4 the English title plus a short Arabic message by status (D91). Company and university self-registration is removed from the pages (D93).

| # | Question | Why it matters | Proposal |
|---|---|---|---|
| Q1 | **Blazor Server or WebAssembly?** `PROJECT_PLAN.md` says "Blazor WebAssembly PWA, installable on Android". The existing project is **Blazor Server** (`AddInteractiveServerComponents`): every page runs on the server over a live connection, so it is not an installable offline PWA. | It decides how the API client works. Server: tokens are kept in the server's memory for the browser tab, the browser never sees them, and no CORS is needed. WebAssembly: tokens are kept in the browser, calls go straight to the API, and CORS applies (D69). Converting costs about a day before any feature work. | Keep **Blazor Server** for the release, and record a decision changing the plan. The offline phone app is not included (D93). **Since 1 January 2027** the site can be installed as it is, and needs a connection (D138). |
| Q2 | **.NET 8 or .NET 10?** The project targets `net8.0`; the backend, CI and this machine use .NET 10 (only the .NET 10 runtime is installed). | A .NET 8 app does not run on the .NET 10 runtime: `blazor.web.js` is missing. | Move the frontend to `net10.0`. |
| Q3 | **Sign-in after a page reload.** With Blazor Server, a reload starts a new connection and loses the tokens kept in memory. | Users would sign in again on every reload. | Keep the refresh token in `ProtectedLocalStorage` (encrypted by the frontend server's Data Protection keys), and the access token in memory only. "Remember me" off: `ProtectedSessionStorage`, which ends with the tab. |
| Q4 | **Language.** The pages are Arabic, with an Arabic/English switch (`LanguageState`). The API's error titles are English. | Error messages appear in English inside an Arabic page. | At first: show the API's title as it is. **Changed on 28 December 2026 (D95):** the whole site gets both languages; the API's titles stay English, except those of sign-in, registration and the ID application, which are in Arabic on Arabic pages (D98). **Since 30 December 2026 (D110)** every error of the API is in Arabic on Arabic pages. |

## Backend features with no endpoint

The first pages showed these, but the backend has no endpoint for them. Those of part 7 are being built: the user approved their designs, D102 to D112, on 30 December 2026.

| Feature on a page today | Where | Backend | What happens |
|---|---|---|---|
| Notifications (bell, notification pages) | Student, company and university `Notifications`, the state classes | `/api/notifications`, added on 30 December 2026 (D104) | **Done (D104):** the bell and the list for students, representatives and evaluators, and an email when there is a decision about an ID application. |
| "Forgot password?" | `Login` | `POST /api/auth/password-reset` and `/confirm`, added on 30 December 2026 (D103) | **Done (D103):** `/forgot-password`, for every role. |
| Change password | `Settings` (all roles) | `POST /api/auth/password`, added on 26 December 2026 (D92): current password, new password, and a code with 2FA on; ends the other sessions | **Done (D121):** a form in the Settings of every role. |
| Company and university self-registration | `Register` (account type "company" and "university") | None. Admins add organizations and their representatives (`POST /api/organizations`, `/representatives`). | **Not included:** Admins add organizations. `Register` covers students only, done on 28 December 2026 (D98). |
| Student number, year of study, skills, personal link at registration and in the profile | `Register`, `Profile` | `RegisterStudentRequest` has email, password, full name, university and major only. There is no student profile editing. | **Done (D102):** skills, on `/welcome` after the first sign-in and on `/profile`. Student number, year of study and personal link are not included: no other feature uses them. All of them were dropped from registration on 28 December 2026 (D98). |
| "All users" list with search, join date and last activity | `AdminUsers` | `GET /api/admin/accounts`, added on 30 December 2026 (D106) | **Done (D106):** the list, with search by name and email, filters, the last sign-in, and disable, enable and 2FA reset on each row. |
| Supervisors with "maximum teams" and assigning supervisors to teams | Removed (D113) | The backend has **evaluators** (D63, D64): accounts of a company, or of a university college, who evaluate submissions. There are no supervisors and no team assignment. | **Not included.** Evaluators do this work: an Evaluators page (part 3b). |
| Companies sending challenge requests that a university approves and "publishes to students" | Removed (D117), **built since (D135)** | None. Universities and companies both post challenges themselves (`Visibility` `Public` or `University`). What a university approves is a **team's request to represent it** (`/api/representation-requests`). | **Done (D117):** the page `/university/requests` shows the teams that ask. **Since D135 (31 Dec 2026)** a company's challenge for one university asks that university: `/university/collaborations`. |
| "Account requests" with organization documents | Removed (D116) | What Admins review are **student ID applications** (`/api/verifications`, with the ID image). | **Done (D116):** the ID applications page. |
| Dashboard statistics | Every dashboard | `GET /api/statistics`, added on 30 December 2026 (D105) | **Done (D105, D121).** |

## Language and data of each page (28 December 2026)

The rule for the release (D96): every page shows real data, in both languages. An old design page stays until its real replacement works, then it is removed. A page is built in both languages from the start (D95), so both columns change together.

| Page | Address | Languages | Data |
|---|---|---|---|
| Home | `/` | Both | None needed: the sample challenges and counters were removed on 28 December |
| Sign-in | `/login` | Both | **Real** |
| Registration and ID application | `/register`, `/apply` | Both | **Real** (D98, D100) |
| Forgotten password | `/forgot-password` | Both | **Real** (D103) |
| Lost phone, and the link that cancels it | `/lost-phone`, `/keep-two-step` | Both | **Real** (D108) |
| Settings of every role | `/settings`, and `/settings` under `/company`, `/university`, `/evaluator`, `/admin` | Both | **Real** (D121) |
| Student: dashboard, challenges, challenge details, team, solution and result, projects | `/dashboard`, `/challenges`, `/challenges/{id}`, `/team`, `/team/{id}`, `/team/{id}/solution`, `/projects` | Both | **Real** (D101) |
| Student: setup after the first sign-in | `/welcome` | Both | **Real** (D102) |
| Profile of every role | `/profile`, and `/profile` under `/company`, `/university`, `/evaluator`, `/admin` | Both | **Real** (D121) |
| Student, company, university and evaluator: notifications | `/notifications`, `/company/notifications`, `/university/notifications`, `/evaluator/notifications` | Both | **Real** (D104) |
| Company: evaluators and representatives | `/company/people` | Both | **Real** (D113) |
| Company and university: challenges, posting one, one challenge, one solution | `/company` and `/university`, each with `/challenges`, `/new-challenge`, `/challenges/{id}`, `/solutions/{id}` | Both | **Real** (D114) |
| Company: home | `/company` | Both | **Real** (D121) |
| University: evaluators and representatives | `/university/people` | Both | **Real** (D113) |
| University: home, team requests, students, transfers, colleges and majors | `/university`, `/university/requests`, `/students`, `/transfers`, `/colleges` | Both | **Real** (D117) |
| University: companies' requests, one request and what came of it | `/university/collaborations`, `/university/collaborations/{id}` | Both | **Real** (D135) |
| Evaluator: home, challenges, posting one, one challenge, one solution | `/evaluator`, `/evaluator/challenges`, `/new-challenge`, `/challenges/{id}`, `/solutions/{id}` | Both | **Real** (D115) |
| Admin: challenges, organizations, accounts | `/admin/challenges`, `/admin/organizations`, both with `/{id}`, `/admin/users` | Both | **Real** (D113) |
| Admin: the students of a university | `/admin/organizations/{id}/students` | Both | **Real** (D117) |
| Job offers | `/company/offers`, `/company/new-offer`, `/evaluator/offers`, `/evaluator/new-offer`, `/offers`, `/admin/offers` | Both | **Real** (D119) |
| Support chat | `/company`, `/university` and `/admin`, each with `/support`, `/support/{id}`, `/support/new` | Both | **Real** (D120) |
| Admin: the solutions of a challenge, the fields | `/admin/solutions/{id}`, `/admin/fields` | Both | **Real** (D118) |
| Admin: home, ID applications | `/admin`, `/admin/applications`, `/admin/applications/{id}` | Both | **Real** (D116) |
| Error page | any, when the server fails | Both | None needed (D121) |
| An address that does not exist | any | Both | None needed: the page "not found", with the status 404 (D121) |

## Every role: foundation

Built on 26 December 2026 (D88 to D91); the 2FA settings came with the Settings pages (D121). Tested with `frontend.Tests`, and in the browser against the real backend (CHANGE_PLAN, "Frontend phase", step 6).

| Feature | Endpoints | Page now | Gap | Part |
|---|---|---|---|---|
| One typed API client: access token on every call, automatic refresh, sign-out when refresh fails | `POST /api/auth/refresh`, `POST /api/auth/logout` | None (no API calls) | New, the base of everything | Done |
| Error display: the ProblemDetails `title`, field errors from `errors`, and the `traceId` to quote to support | All | None | New shared component | Done |
| 429: "try again in …" from `Retry-After`, the form blocked until then | Login, register, apply, 2FA codes, refresh, `/health` | None | New, in the API client | Done |
| Sign-in: password, then **Required** (code or recovery code) or **SetupRequired** (QR code, manual key, confirm, show the 10 recovery codes once) | `POST /api/auth/login`, `/2fa/verify`, `/2fa/setup`, `/2fa/confirm` | `Login` (email and password only, plus a role picker) | Rewrite the form. Remove the role picker: the role comes from the account. Add the two 2FA steps and the 403 for a disabled account. | Done |
| Who am I, and navigation by role | `GET /api/auth/me` | Separate layouts by URL (`/`, `/company`, `/university`, `/admin`) | One sign-in, then the menu for the role: Student, Representative (company or university; lead or college), Evaluator, Admin | Done |
| Sign out | `POST /api/auth/logout` | Links only | Real sign-out | Done |
| 2FA settings: status, turn it on (password needed, D87), new recovery codes, turn it off (not for Admins, D123) | `GET /api/auth/2fa`, `/2fa/setup` (with password), `/2fa/confirm`, `/2fa/recovery-codes`, `/2fa/disable` | The Settings of every role (D121) | None | Done |
| Language switch: Arabic and English on every page, in the header of every layout (D95) | none | Built on 28 December 2026, with home, sign-in, registration and Settings in both languages | The other pages are written in both languages when they are built (list below) | Done; the other pages with their part |
| The box shown when the connection to the server is lost | none | Our own, in both languages, since 28 December 2026 (`ReconnectBox`) | None | Done |
| Installable app: our name, logo and colours, a window of its own, and a page that says "You are offline" (D138) | none | `manifest.webmanifest`, `service-worker.js`, the icons in `assets/app/` | None. Pages that open without a connection, and push notifications, are not included (D93) | Done |

## Anonymous visitor and ID applicant

| Feature | Endpoints | Page now | Gap | Part |
|---|---|---|---|---|
| Landing page | none | `Home` (`/`), with registration and sign-in in the header | None. Registration finds the right way by the university, so there is no separate button to apply (D98) | Done |
| Partner university registration (university email) | `GET /api/universities`, `GET /api/universities/{id}/colleges` (majors), `POST /api/auth/register` | Built on 28 December 2026: `Register` (`/register`, D98) | None | Done, with the email code (D100) |
| ID application for other universities: pick a listed university or type one, major, ID image (JPEG, PNG or WebP, 5 MB) | `GET /api/universities?search=`, `GET .../colleges`, `POST /api/verifications` (multipart) | Built on 28 December 2026: the same page, also at `/apply` (D98) | None | Done, with the email code (D100) |
| Confirming the email address before both: a 6-digit code | `POST /api/auth/email-code`, `/email-code/confirm` | The first step of `Register` (D100) | None | Done |
| A forgotten password, for every role: a code by email, then a new password | `POST /api/auth/password-reset`, `/password-reset/confirm` | `ForgotPassword` (`/forgot-password`), from the sign-in page (D103) | None | Done |
| A lost phone, for students and evaluators: a code by email, then two-factor authentication is turned off after 48 hours; cancelling it | `POST /api/auth/2fa/reset`, `/reset/confirm`, `/reset/cancel` | `LostPhone` (`/lost-phone`), from the page that asks for the code, and `KeepTwoStep` (`/keep-two-step`), from the email (D108) | None | Done |
| Own photo and background: upload, replace, remove | `GET /api/account/pictures`, `PUT` and `DELETE /api/account/pictures/{kind}`, `GET /api/pictures/{ticket}` | `<MyPictures>` on every role's profile page; the photo wherever the person is shown | None | Done (D124) |
| Application result at login: Pending, Rejected (with the note), Approved (then signs in) | `POST /api/auth/login` (403 with the application) | None | Handled in the sign-in flow | Done; an email with the result: 7 |

## Student

| Feature | Endpoints | Page now | Gap | Part |
|---|---|---|---|---|
| First major choice, if none yet | `PUT /api/students/me/major`, `GET .../colleges` | `Welcome` (`/welcome`) after the first sign-in; a card on `Dashboard` until the setup is finished (D101, D102) | None | Done |
| Browse, search and filter challenges (category, skill, paging) | `GET /api/challenges`, `GET /api/categories`, `GET /api/skills` | `Challenges` (`/challenges`) | None | Done |
| Recommended challenges | `GET /api/challenges/recommended` | `Dashboard` | None | Done |
| Challenge details | `GET /api/challenges/{id}` | `ChallengeDetails` (`/challenges/{id}`) | None | Done |
| Team: form one for a challenge, rename, invite by email, cancel an invitation, remove a member, leave | `POST /api/challenges/{id}/teams`, `GET /api/teams`, `GET/PUT /api/teams/{id}`, `/invitations`, `/members/{email}`, `/leave` | `ChallengeDetails` forms it, `Team` (`/team`, `/team/{id}`) does the rest | None | Done |
| Invitations received: accept or decline | `GET /api/invitations`, `/accept`, `/decline` | `Dashboard`, `Team`, and the challenge itself | None | Done |
| Ask to represent your university; withdraw | `POST/DELETE /api/teams/{id}/representation` | `Team` | None | Done |
| Submit a solution link; replace it before the deadline | `POST /api/challenges/{id}/submissions`, `PUT /api/submissions/{id}` | `SubmitSolution` (`/team/{id}/solution`) | None | Done |
| My submissions and results (won or not) | `GET /api/submissions/mine`, `GET /api/submissions/{id}` | `Projects` (`/projects`), with the teams that have not submitted yet | None | Done |
| Feedback after the result (no scores or names) | `GET /api/submissions/{id}/feedback` | `SubmitSolution`, under the result | None | Done |
| Job offers received: accept or decline | `GET /api/job-offers/received`, `PUT /api/job-offers/{id}/response` | `Offers` (`/offers`) and `Dashboard` (D119) | None | Done |
| Profile: account, university, college, major, skills, submissions and wins | `GET /api/students/me/profile`, `PUT /api/students/me/skills`, `GET .../skill-suggestions`, `GET /api/skills`, `GET /api/submissions/mine` | `Profile` (`/profile`) (D121, D102) | None | Done |
| Setup after the first sign-in: major, skills, done; "Later" | the same, and `POST /api/students/me/setup/finish` | `Welcome` (`/welcome`), and a card on `Dashboard` (D102) | None | Done |

## Representative

A representative belongs to a **company** or a **university**. A university has one **lead** (the whole university) and **college representatives** (their own college, D55). The menu and the actions follow that scope. The backend refuses the rest, and the pages hide it.

### Company and university: challenges

| Feature | Endpoints | Page now | Gap | Part |
|---|---|---|---|---|
| Post a challenge from the template; see the result: Open, Blocked with the AI's reasons, or PendingReview | `POST /api/challenges`, `GET /api/categories` | `CompanyNewChallenge`, `UniversityNewChallenge` (`/new-challenge`) (D114) | None. Rewards are given with the winner (3d) | Done |
| My organization's challenges, by status | `GET /api/challenges?mine=true` | `CompanyChallenges`, `UniversityChallenges` (`/challenges`) | None | Done |
| Edit, close, choose the categories | `PUT /api/challenges/{id}`, `/close`, `/categories` | `CompanyChallenge`, `UniversityChallenge` (`/challenges/{id}`) (D114, D118) | None | Done |
| Ask a university to run a challenge together; read its answer; ask another one, open it to all students, or withdraw it | `POST /api/challenges`, `PUT /api/challenges/{id}`, `POST /api/challenges/{id}/withdraw` | `CompanyNewChallenge`, `CompanyChallenge`, the tabs of `CompanyChallenges`, `CompanyDashboard` (D135) | None | Done |
| A challenge's submissions and their evaluations | `GET /api/challenges/{id}/submissions`, `GET /api/submissions/{id}/evaluations` | On the challenge, and `CompanySolution`, `UniversitySolution` (`/solutions/{id}`) | None | Done |

### Company and university: people and offers

| Feature | Endpoints | Page now | Gap | Part |
|---|---|---|---|---|
| Evaluators: add, rename, disable or enable. A company's representatives for the company; a college's representatives for their college; the lead for a college with no representative (D64). | `GET /api/organizations/{id}`, `POST .../evaluators`, `PUT .../evaluators/{id}`, `.../active` | `CompanyPeople` (`/company/people`), `UniversityPeople` (`/university/people`) (D113) | None | Done |
| Organization details: representatives, colleges | `GET /api/organizations/{id}` | `CompanyProfile`, `UniversityProfile` (`/profile`) (D121) | None | Done |
| Job offers (companies): send to one or more students, optionally for a win; list with each answer; withdraw | `POST /api/job-offers`, `GET /api/job-offers`, `GET /api/job-offers/{id}`, `/withdraw` | `CompanyOffers` (`/company/offers`), `CompanyNewOffer` (`/company/new-offer`), and a link on `CompanySolution` (D119) | None | Done |
| Support chat with the Admins: threads, live messages | `/api/support/threads` and `/hubs/support` (SignalR) | `CompanySupport`, `UniversitySupport` (`/support`), each with a page for one conversation and one for a new one (D120) | None | Done |

### University only

| Feature | Endpoints | Page now | Gap | Part |
|---|---|---|---|---|
| Students (lead: all, or by college; college representative: their college) with their activity | `GET /api/universities/{id}/students` | `UniversityStudents` (`/university/students`) (D117) | None | Done |
| Representation requests from teams: approve or decline (lead, or the college of the team leader's major, D66) | `GET /api/representation-requests`, `POST /api/teams/{id}/representation/approve`, `/decline`, `GET /api/teams/{id}` | `UniversityRequests` (`/university/requests`) (D117) | None | Done |
| Companies' requests: read them; accept, or decline with a reason (lead); follow the teams and the winner | `GET /api/collaborations`, `GET /api/challenges/{id}/collaboration`, `POST .../accept`, `POST .../decline` | `UniversityCollaborations` (`/university/collaborations`), `UniversityCollaboration` (`/{id}`) (D135) | None | Done |
| Colleges and majors: add and rename colleges (lead); add, rename and remove majors, link a major to a category | `GET/POST/PUT .../colleges`, `POST/PUT/DELETE /api/colleges/{id}/majors` | `UniversityColleges` (`/university/colleges`), and `AdminOrganization` for an Admin (D117) | None | Done |
| College representatives (lead): add, rename, move to another college, disable | `POST /api/organizations/{id}/representatives`, `PUT .../representatives/{id}`, `.../college`, `.../active` | `UniversityPeople` (`/university/people`) (D113) | None | Done |
| Change a student's major; transfers between colleges (request, accept, decline, cancel) | `PUT .../students/{email}/major`, `/major-transfers` and its actions | `UniversityStudents`, `UniversityTransfers` (`/university/transfers`), and `AdminStudents` for an Admin (D117) | None | Done |
| Move a support thread to a college or university-wide | `PUT /api/support/threads/{id}/scope` | `UniversityConversation` (`/university/support/{id}`), `AdminConversation` (D120) | None | Done |

## Evaluator

An evaluator belongs to a company, or to a university college.

| Feature | Endpoints | Page now | Gap | Part |
|---|---|---|---|---|
| Dashboard: their organization's challenges and the submissions waiting | `GET /api/challenges?mine=true`, `GET /api/challenges/{id}/submissions` | `EvaluatorDashboard` (`/evaluator`) (D115) | None | Done |
| Post and manage challenges (evaluators are posters too) | As for representatives | `EvaluatorChallenges`, `EvaluatorNewChallenge`, `EvaluatorChallenge` (D115, D118) | None | Done |
| Review a submission: start reviewing after the deadline, score 0–100 with "what worked well" and "what to improve", edit their own evaluation | `POST /api/submissions/{id}/review`, `POST .../evaluations`, `PUT /api/evaluations/{id}`, `GET .../evaluations` | `EvaluatorSolution` (`/evaluator/solutions/{id}`) | None | Done |
| Reject an invalid submission, with feedback; change that feedback | `POST /api/submissions/{id}/reject`, `PUT .../rejection-feedback` | `EvaluatorSolution` | None | Done |
| Select the winner with at least one reward (Cash, Internship, Certificate, Prize); the challenge closes | `POST /api/submissions/{id}/winner` | `EvaluatorSolution` | None | Done |
| Job offers (company evaluators) | As for representatives, without withdrawing | `EvaluatorOffers` (`/evaluator/offers`), `EvaluatorNewOffer` (`/evaluator/new-offer`) (D119) | None | Done |

## Admin

| Feature | Endpoints | Page now | Gap | Part |
|---|---|---|---|---|
| ID applications: list by status, details with the AI flag and earlier attempts, the ID image, approve (with a listed university and the major) or reject with a note | `GET /api/verifications`, `GET /api/verifications/{id}`, `/proof`, `PUT .../review`, `GET /api/universities` | `AdminApplications` (`/admin/applications`) and `AdminApplication` (`/admin/applications/{id}`) (D116) | None | Done |
| Challenge moderation: the PendingReview queue, open or block by hand, unblock what the AI blocked, edit or close any challenge, choose its categories | `GET /api/challenges?status=PendingReview` (and Blocked), `PUT .../manual-review`, `POST .../unblock`, `PUT /api/challenges/{id}`, `/close`, `/categories` | `AdminChallenges` (`/admin/challenges`) and `AdminChallenge` (`/admin/challenges/{id}`) (D113, D118) | None | Done |
| Answer a company's request to a university without an active lead; withdraw a challenge that never opened | `GET /api/collaborations?withoutLead=true`, `POST /api/challenges/{id}/collaboration/accept`, `/decline`, `POST /api/challenges/{id}/withdraw` | `AdminDashboard`, `AdminChallenge` (`/admin/challenges/{id}`) (D135) | None | Done |
| Organizations: list, add, edit (partner flag, email domain), details | `GET/POST/PUT /api/organizations` | `AdminOrganizations` (`/admin/organizations`), `AdminOrganization` (`/admin/organizations/{id}`) (D113, D118) | None | Done |
| Representatives: add (including a university's lead), rename, move, disable; change the lead | `POST .../representatives`, `PUT .../representatives/{id}`, `.../college`, `.../active`, `PUT .../lead` | `AdminOrganization` (D107, D113, D118) | None | Done |
| Evaluators of any organization | As for representatives | `AdminOrganization` | None | Done |
| Admins (staff): list, add, change name and job title | `GET/POST /api/admin/staff`, `PUT /api/admin/staff/{id}` | `AdminUsers` (`/admin/users`) (D107, D118) | None | Done |
| Accounts: list, disable, enable, reset 2FA | `GET /api/admin/accounts`, `POST /api/admin/accounts/{email}/disable`, `/enable`, `/2fa/reset` | `AdminUsers` (`/admin/users`), and on each person of an organization | None | Done |
| Categories: add, rename | `GET/POST/PUT /api/categories` | `AdminFields` (`/admin/fields`) (D118) | None | Done |
| Rewards override: change or delete a reward | `PUT/DELETE /api/rewards/{id}` | `AdminSolution` (`/admin/solutions/{id}`) (D118) | None | Done |
| All job offers; withdraw | `GET /api/job-offers`, `/withdraw` | `AdminOffers` (`/admin/offers`) (D119) | None | Done |
| Support threads: all threads, take or assign, reply live, close, reopen | `/api/support/threads...`, `/hubs/support` | `AdminSupport` (`/admin/support`), `AdminConversation` (`/admin/support/{id}`), `AdminNewConversation` (D120) | None | Done |
| Re-sync the text AI's index | `POST /api/ai/index-sync` | `AdminFields`, "Recommendations" (D118) | None | Done |
| Dashboard | the lists above, `GET /api/statistics` | `AdminDashboard` (`/admin`), with both queues (D116), the conversations that nobody took (D120), and numbers with two charts (D105) | None | Done |

## Nothing is forgotten

`EndpointCoverageTests` in `frontend.Tests` compares every endpoint of the backend and every method of the support hub with what the pages of the site call (D121). It fails when one has no page, unless it is on a short list with a reason: `GET /health`, which is for hosts and monitoring, and the hub's `SendMessage`, because messages are sent through the REST API (D120).
