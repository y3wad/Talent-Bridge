# TalentBridge Decision Log

This log records every design decision for **TalentBridge**: what was decided, why, and which documents it affects. It is part of the project documentation and is kept up to date as work proceeds.

- **Design documents:** [DATABASE_V2.md](Architecture/DataBase_Archeticture/DATABASE_V2.md), [DOMAIN_MODEL_V2.md](Architecture/Software_Architecture/DOMAIN_MODEL_V2.md), [FUNCTION_DIAGRAM.md](Architecture/Software_Architecture/FUNCTION_DIAGRAM.md), [SEQUENCE_DIAGRAMS.md](Architecture/Software_Architecture/SEQUENCE_DIAGRAMS.md), [USE_CASE_DIAGRAM.md](Architecture/Software_Architecture/USE_CASE_DIAGRAM.md), [PROJECT_PLAN.md](PROJECT_PLAN.md)
- **Work plan and handoff:** `CHANGE_PLAN.md` in the repository root

> When a decision is made or changed, add or update its entry here in the same commit as the documents and code it affects. Never delete an entry: mark a replaced one as **Superseded by D*n*** and add the new one.

## Index

| ID | Decision | Date | Status |
|---|---|---|---|
| D1 | Backend scope; V2 docs are the source of truth | 15 Dec 2026 | Accepted |
| D2 | C# naming, enums as text, UTC timestamps | 15 Dec 2026 | Accepted |
| D3 | Email keys for accounts and students | 15 Dec 2026 | Accepted |
| D4 | One `Accounts` table with four roles | 15 Dec 2026 | Accepted |
| D5 | Admins are TalentBridge staff with a profile | 15 Dec 2026 | Accepted |
| D6 | Disable accounts instead of deleting them | 15 Dec 2026 | Accepted; changed by D130 |
| D7 | Universities act through representatives and evaluators | 15 Dec 2026 | Accepted |
| D8 | Partner universities and email-domain registration | 15 Dec 2026 | Accepted |
| D9 | ID proof route for non-partner universities | 15 Dec 2026 | Accepted; changed by D53 |
| D10 | Only verified students get an account | 15 Dec 2026 | Accepted; changed by D53 |
| D11 | ID images in private server file storage with retention | 15 Dec 2026 | Accepted; changed by D53, D132 |
| D12 | Student skills and profile setup | 15 Dec 2026 | Accepted; built 30 Dec 2026 as designed in D102 |
| D13 | Recommendations learn contributed categories | 15 Dec 2026 | Accepted |
| D14 | Who posts challenges, visibility, and who evaluates | 15 Dec 2026 | Accepted; changed by D64, D135 |
| D15 | Several categories per challenge | 15 Dec 2026 | Accepted; changed by D58 |
| D16 | Low-effort challenges are blocked, re-checked, and can be unblocked | 15 Dec 2026 | Accepted; changed by D62, D135 |
| D17 | Challenge template fields | 15 Dec 2026 | Accepted; changed by D41 |
| D18 | Only the team leader changes members | 15 Dec 2026 | Accepted; changed by D42 |
| D19 | Submission status flow and rejection feedback | 15 Dec 2026 | Accepted; changed by D49 |
| D20 | Rewards | 15 Dec 2026 | Accepted; changed by D50, D52 |
| D21 | Job offers | 15 Dec 2026 | Accepted; changed by D51 |
| D22 | Representative console | 15 Dec 2026 | Accepted; changed by D54, D55 |
| D23 | Support threads between representatives and staff | 15 Dec 2026 | Accepted; changed by D54, D55 |
| D24 | Email key updates cascade through migration SQL | 15 Dec 2026 | Accepted |
| D25 | Repository and documentation housekeeping | 15 Dec 2026 | Accepted |
| D26 | Schedule: release stays 1 January 2027 | 15 Dec 2026 | Accepted |
| D27 | Future work: email notifications and cloud object storage | 15 Dec 2026 | Accepted |
| D28 | Local development database: PostgreSQL 18.7 | 16 Dec 2026 | Accepted |
| D29 | Sessions: access tokens and rotated refresh tokens | 16 Dec 2026 | Accepted; changed by D86, D92, D94 |
| D30 | Disabling an account takes effect at once | 16 Dec 2026 | Accepted; changed by D130 |
| D31 | First Admin seeded from configuration | 16 Dec 2026 | Accepted; changed by D86 |
| D32 | Password hashing and password rules | 16 Dec 2026 | Accepted; changed by D129 |
| D33 | Pinned patched Microsoft.Bcl.Cryptography | 16 Dec 2026 | Accepted |
| D34 | Categories: seeded list, edited by Admins | 16 Dec 2026 | Accepted; changed by D58 |
| D35 | Required skills entered by name | 16 Dec 2026 | Accepted |
| D36 | Who sees which challenges | 16 Dec 2026 | Accepted; changed by D40, D60, D62, D64, D135 |
| D37 | Template rules run in the backend | 16 Dec 2026 | Accepted; changed by D41, D62, D135 |
| D38 | AI service contract | 16 Dec 2026 | Accepted; changed by D53, D58, D60 |
| D39 | Closing challenges and choosing categories | 16 Dec 2026 | Accepted; changed by D62; extended by D135, D136 |
| D40 | Students do not browse ended challenges | 16 Dec 2026 | Accepted; changed by D46, D49 |
| D41 | A more thorough challenge template | 16 Dec 2026 | Accepted; changed by D62 |
| D42 | Students join teams by accepting an invitation | 16 Dec 2026 | Accepted; changed by D46, D47 |
| D43 | One submission per team and challenge, editable until the deadline | 16 Dec 2026 | Accepted; changed by D46 |
| D44 | Every member eligible; one team per student per challenge | 16 Dec 2026 | Accepted; changed by D46 |
| D45 | Team members locked while a submission is in progress | 16 Dec 2026 | Superseded by D46 |
| D46 | Teams belong to one challenge; members fixed from submission, recorded with it | 16 Dec 2026 | Accepted; changed by D49 |
| D47 | Representing a university needs a university representative's approval | 16 Dec 2026 | Accepted; changed by D66 |
| D48 | Evaluations: one 0–100 score, two required feedback texts, after the deadline | 16 Dec 2026 | Accepted; changed by D64 |
| D49 | NotSelected for valid non-winners; Rejected for invalid; participation on profiles | 16 Dec 2026 | Accepted |
| D50 | Rewards carry a description; amount rules; Admin deletion limits | 16 Dec 2026 | Accepted; changed by D52 |
| D51 | Job offer details: who receives attached offers, what students see | 16 Dec 2026 | Accepted |
| D52 | Admins can change or delete any reward | 16 Dec 2026 | Accepted |
| D53 | Student verification API: university list, ID images, separate ID AI, limits, Admin review, retention | 16 Dec 2026 | Accepted; changed by D56, D57, D59, D82 |
| D54 | Support threads API: organization-wide access, shared staff inbox, reopening, reporting a student | 16 Dec 2026 | Accepted; changed by D55 |
| D55 | University colleges: a lead representative, college representatives, majors, college-scoped support threads and student list | 16 Dec 2026 | Accepted; changed by D56, D64; extended by D135 |
| D56 | Major changes and transfers, the Admin-checked major of ID applicants, removing a replaced lead | 16 Dec 2026 | Accepted; changed by D67 |
| D57 | Oversize ID uploads get a clear error the applicant can act on | 16 Dec 2026 | Accepted |
| D58 | The text AI service: multilingual-e5-base behind FastAPI, vectors kept by the service and re-synced | 16 Dec 2026 | Accepted; changed by D60 |
| D59 | The ID verification AI service: Community Forensics multi-crop ensemble with deterministic checks | 16 Dec 2026 | Accepted; changed by D116 |
| D60 | Copy check: only the same organization's open challenges block; matches across organizations are an Admin note | 17 Dec 2026 | Accepted; changed by D65, D135 |
| D61 | API tests in the repository against a separate local test database; Swagger UI in development only | 17 Dec 2026 | Accepted; changed by D80 and D112 |
| D62 | Admins edit, close and re-categorize any challenge without the checks, but do not post | 17 Dec 2026 | Accepted; changed by D135 |
| D63 | Evaluator accounts: Admins, a company's representatives and a university's lead add, disable and enable them | 17 Dec 2026 | Accepted; changed by D64 |
| D64 | A university's challenges and evaluators belong to its colleges; college representatives manage their evaluators, who can be renamed | 17 Dec 2026 | Accepted; extended by D135 |
| D65 | At a university, the copy check blocks only within the same college | 17 Dec 2026 | Accepted |
| D66 | Representation requests are decided by the lead or the college of the team leader's major | 17 Dec 2026 | Accepted; extended by D135 |
| D67 | On approval, a major of another university is matched by name at the linked university | 17 Dec 2026 | Accepted; corrected 29 Dec 2026 |
| D68 | Student and applicant names collapse repeated spaces | 17 Dec 2026 | Accepted |
| D69 | CORS from configuration, explicit origins only | 17 Dec 2026 | Accepted |
| D70 | Rate limits on login, refresh and registration | 17 Dec 2026 | Accepted; changed by D82 |
| D71 | Forwarded headers from known proxies only | 17 Dec 2026 | Accepted |
| D72 | Unexpected errors answer ProblemDetails with a trace id | 17 Dec 2026 | Accepted; changed by D73 |
| D73 | Tokens, ID data and file paths are kept out of the logs | 17 Dec 2026 | Accepted |
| D74 | HSTS outside Development; AllowedHosts set in production | 17 Dec 2026 | Accepted; extended by D99 |
| D75 | Production configuration through environment variables | 17 Dec 2026 | Accepted |
| D76 | Migrations run as a deploy step from a migrations bundle | 17 Dec 2026 | Accepted |
| D77 | Health endpoint | 17 Dec 2026 | Accepted |
| D78 | Docker images and a Compose file | 17 Dec 2026 | Accepted; extended by D99 and D133, changed by D111 |
| D79 | Backups of the database and the ID files | 17 Dec 2026 | Accepted; extended by D99 and D133 |
| D80 | Continuous integration on GitHub Actions | 17 Dec 2026 | Accepted; extended by D99, D111, D133 and D137 |
| D81 | Build output out of git | 17 Dec 2026 | Accepted |
| D82 | Login limits count failures per email and address; bounded in-memory counters | 17 Dec 2026 | Accepted |
| D83 | Faster tests: shared instances per limit configuration, slow limit tests marked, a fast local run | 17 Dec 2026 | Accepted; changed by D84 |
| D84 | Faster tests from measurements: a delete-based reset and a smaller counter test instead of shared instances | 17 Dec 2026 | Accepted |
| D85 | Startup checks outside Development: a writable ID image folder is required; open settings are warned about | 17 Dec 2026 | Accepted |
| D86 | Two-factor authentication with TOTP: required for Admins and Representatives, optional for the others | 17 Dec 2026 | Accepted; changed by D87, D94 and D123: required for Admins only |
| D87 | Starting 2FA setup with a normal access token requires the password | 17 Dec 2026 | Accepted |
| D88 | The frontend stays Blazor Server for the first release; it forwards each user's address to the API | 26 Dec 2026 | Accepted; changed by D138: the site can be installed |
| D89 | The frontend moves to .NET 10 | 26 Dec 2026 | Accepted |
| D90 | Frontend sessions: refresh token in protected browser storage, access token in memory; persistent Data Protection keys | 26 Dec 2026 | Accepted; changed by D97 and D109 |
| D91 | API errors in the frontend: the English title plus a short Arabic message by status | 26 Dec 2026 | Accepted; changed by D95, D98 and D110, extended by D134 |
| D92 | Change-password endpoint | 26 Dec 2026 | Accepted |
| D93 | Frontend scope for the first release | 26 Dec 2026 | Accepted; changed by D96, and on 29 Dec 2026: every feature before the release; changed by D138 |
| D94 | A short grace window for a refresh token that was just swapped | 26 Dec 2026 | Accepted; its known limitation solved by D97 |
| D95 | The whole site in Arabic and English, with a switch in every header | 28 Dec 2026 | Accepted |
| D96 | No page with sample data or only one language in the release | 28 Dec 2026 | Accepted; changed on 29 Dec 2026: pages are finished, not taken out |
| D97 | Duplicated tabs share one session on the frontend's server | 28 Dec 2026 | Accepted; changed by D109 |
| D98 | Student registration: one form, the chosen university decides the way | 28 Dec 2026 | Accepted |
| D99 | The website as a container, and a staging site on the test VM | 29 Dec 2026 | Accepted; extended by D108, D122 and D133; changed by D127 |
| D100 | A code confirms the email address before a registration or an ID application | 29 Dec 2026 | Accepted; extended by D103; changed by D122 |
| D101 | The student's pages, and the major in `GET /api/auth/me` | 29 Dec 2026 | Accepted |
| D102 | Student skills, profile and the setup walkthrough | 29 Dec 2026 | Accepted 30 Dec 2026; built 30 Dec 2026 |
| D103 | Forgot password | 29 Dec 2026 | Accepted 30 Dec 2026; built 30 Dec 2026 |
| D104 | Notifications on the site, and an email with the result of the ID application | 29 Dec 2026 | Accepted 30 Dec 2026; built 30 Dec 2026; the English subject changed by D134; extended by D135, D136 |
| D105 | Statistics on the dashboards | 29 Dec 2026 | Accepted 30 Dec 2026; built 30 Dec 2026; extended by D135 |
| D106 | A searchable list of all accounts for Admins | 29 Dec 2026 | Accepted 30 Dec 2026; built |
| D107 | Changing Admin profiles and representatives' names | 29 Dec 2026 | Accepted 30 Dec 2026; built |
| D108 | Two-factor self-reset for students and evaluators | 29 Dec 2026 | Accepted 30 Dec 2026; built |
| D109 | A closed tab stays signed out when it is reopened | 29 Dec 2026 | Accepted, built 30 Dec 2026 |
| D110 | The API's error titles in Arabic | 29 Dec 2026 | Accepted 30 Dec 2026; built 30 Dec 2026; extended by D134 |
| D111 | AI models stored on the server | 29 Dec 2026 | Accepted 30 Dec 2026; built |
| D112 | Swagger: a summary and an example everywhere | 29 Dec 2026 | Accepted, built 30 Dec 2026 |
| D113 | Pages for challenge checks, organizations, their people, and accounts | 29 Dec 2026 | Accepted; extended by D135 |
| D114 | Pages to post a challenge and follow it, and the same new skill twice | 29 Dec 2026 | Accepted; extended by D135 |
| D115 | Pages for evaluators: score, reject and choose the winner | 29 Dec 2026 | Accepted |
| D116 | The Admin's review of ID applications, and university names in both languages | 29 Dec 2026 | Accepted |
| D117 | Pages for university representatives: team requests, colleges and majors, students, transfers | 29 Dec 2026 | Accepted; extended by D135 |
| D118 | Closing a challenge, its fields, and the rest of the Admin's work | 30 Dec 2026 | Accepted; extended by D135 |
| D119 | Pages for job offers | 30 Dec 2026 | Accepted |
| D120 | Pages for the support chat | 30 Dec 2026 | Accepted |
| D121 | Settings, profiles and home pages for every role, unknown addresses, and a test that no endpoint is forgotten | 30 Dec 2026 | Accepted; extended by D135 |
| D122 | A mail server that cannot be reached is tried again, and invented addresses do not count | 30 Dec 2026 | Accepted |
| D123 | Two-factor authentication is required for Admins only, and suggested to representatives | 30 Dec 2026 | Accepted |
| D124 | A photo and a profile background for every account | 30 Dec 2026 | Accepted |
| D125 | Security review before the release | 30 Dec 2026 | Accepted; the four questions are answered |
| D126 | Drafts of the privacy policy and the terms of use | 30 Dec 2026 | Drafts, waiting for a legal review; extended by D135 |
| D127 | The staging site has a new address and puts less load on its VM | 30 Dec 2026 | Accepted |
| D128 | The fonts come from our own site | 30 Dec 2026 | Accepted |
| D129 | The password standard | 30 Dec 2026 | Accepted |
| D130 | Archiving an account, and deleting it permanently | 30 Dec 2026 | Accepted; completed by D132 |
| D132 | Deleting a rejected ID application | 30 Dec 2026 | Accepted |
| D133 | The real site: its own VM, behind Pangolin, first as a showcase | 31 Dec 2026 | Accepted; changed by D137 |
| D134 | The English texts say what the Arabic ones say, with one word for each thing | 31 Dec 2026 | Accepted |
| D135 | A company's challenge for one university is a collaboration: the university has to accept it | 31 Dec 2026 | Accepted; merged 1 Jan 2027; extended by D136 |
| D136 | Who is told when an Admin ends a challenge, or when one with a university ends early | 31 Dec 2026 | Accepted; merged 1 Jan 2027 |
| D137 | An update of the real site while it is closed in Pangolin | 31 Dec 2026 | Accepted; merged 1 Jan 2027 |
| D138 | The site can be installed as an app; it still needs a connection | 1 Jan 2027 | Accepted |

## Decisions

> **Audit, 26 Dec 2026:** every entry was compared with the backend code. *Details (as built)* says where a decision lives in the code and which tests cover it; test names are classes in `backend.Tests` unless another project is named. A *Why* marked *(reconstructed)* was not recorded when the decision was made: it was written in the audit from the design documents.

### D1. Backend scope; V2 docs are the source of truth
- **Decision:** The current work covers the backend only (ASP.NET Core, EF Core, PostgreSQL). The V2 design documents are the source of truth. Every code change is reflected in them in the same change, and the other way round. When two sources conflict, the user decides.
- **Why:** One agreed design avoids drift between code and documents.
- **Source:** planning chat.
- **Affects:** every design document, `CLAUDE.md`.
- **Details (as built):** The V2 documents were compared with the whole backend on 26 Dec 2026. `CLAUDE.md` in the repository root now holds the rule that a backend change updates its documents in the same commit. The work covers the frontend too since 26 Dec 2026 (D88, D93).

### D2. C# naming, enums as text, UTC timestamps
- **Decision:** PascalCase entities, plural PascalCase tables from the `DbSet` names, PascalCase columns. Enums are stored as text. Timestamps are `DateTime` in UTC (`timestamptz`).
- **Why:** Matches C# conventions without a naming package; text enums keep records readable.
- **Source:** planning chat.
- **Affects:** all design documents.
- **Details (as built):** `Data/AppDbContext.cs` stores every enum with `HasConversion<string>()`; times are written with `DateTime.UtcNow`.

### D3. Email keys for accounts and students
- **Decision:** `Accounts.Email` is the primary key of `Accounts`. `Students.Email` is both the primary key of `Students` and a foreign key to `Accounts.Email`. `Admins`, `Representatives` and `Evaluators` keep an `int` key and have a unique `Email` foreign key to `Accounts`. Emails are always trimmed and lowercased.
- **Why:** Students already used their email as primary key (earlier decision). Keying `Accounts` by email stores each email once, so there is nothing to keep in sync.
- **Source:** planning chat (student key); Step 3 review (account key, chosen over an `int` account key).
- **Affects:** DATABASE_V2, DOMAIN_MODEL_V2, migrations (see D24).
- **Details (as built):** `Models/Account.cs`, `Models/Student.cs`; `EmailNormalizer` trims and lowercases in the property setters, so no caller can store another form.

### D4. One `Accounts` table with four roles
- **Decision:** One shared `Accounts` table for all logins (email, password hash, role). Roles: `Student`, `Representative`, `Evaluator`, `Admin`. The old `StudentRole` enum is removed, because an Admin is not a student.
- **Why:** One login path and one authorization model for everyone.
- **Source:** planning chat.
- **Affects:** DATABASE_V2, DOMAIN_MODEL_V2, sequence 2.
- **Details (as built):** `Models/Account.cs`, `AccountRole`, `Auth/Roles.cs`.

### D5. Admins are TalentBridge staff with a profile
- **Decision:** `Admin` means TalentBridge staff (site moderators and managers) only. Each Admin has a profile in `Admins` (name, job title).
- **Why:** Staff members must be told apart, and it must be clear who reviewed what and who talks to which representative.
- **Source:** planning chat (meaning of Admin); Step 3 review (profile).
- **Affects:** DATABASE_V2, DOMAIN_MODEL_V2, use cases UC40.
- **Details (as built):** `Models/Admin.cs`, `Auth/StaffService.cs`, `GET` and `POST /api/admin/staff` (`AuthTests`). A staff profile cannot be edited after it is created: there is no endpoint for it (see UC40). (Since 30 December 2026 it can: D107.)

### D6. Disable accounts instead of deleting them
- **Decision:** `Accounts.IsActive` disables an account; a disabled account cannot log in. Accounts with history are disabled, not deleted.
- **Why:** Evaluations, rewards and other records are kept (`Restrict`), so people who wrote them cannot be deleted. Representatives still need to remove evaluators from their organization.
- **Source:** Step 3 review.
- **Affects:** DATABASE_V2, sequence 2, UC39.
- **Changed by:** D130 (accounts can also be archived, and deleted permanently when their owner asks for it).
- **Details (as built):** `StaffService.SetActiveAsync` (D30). No endpoint deleted an account until D130.

### D7. Universities act through representatives and evaluators
- **Decision:** Universities have no login of their own. Like companies, they act through their representatives and evaluators.
- **Why:** *(reconstructed)* an organization is not a person. Accounts of named people show who posted, evaluated or approved, and companies and universities can share one sign-in and one set of rules.
- **Source:** planning chat.
- **Affects:** DOMAIN_MODEL_V2, UC5, UC6.
- **Details (as built):** There is no university role; a university's people are Representatives and Evaluators of an organization of type `University`, since D55 and D64 also per college.

### D8. Partner universities and email-domain registration
- **Decision:** `Organizations.IsPartner` marks a university that signed a collaboration agreement. Its representatives and evaluators use university emails. Its students register with an email that matches `EmailDomain` and are verified at once.
- **Why:** *(reconstructed)* a partner university vouches for its email domain, so a student who has such an email needs no further check, while other universities need the ID route (D9).
- **Source:** planning chat.
- **Affects:** DATABASE_V2, sequence 1, UC1.
- **Details (as built):** `AuthService.RegisterStudentAsync`: the exact domain after the `@` is compared, ignoring case; a `Verified` row with method `EmailDomain` is written as history (`AuthTests`). **Open question (audit, 26 Dec 2026):** this decision says a partner university's representatives and evaluators use university emails, but `POST /api/organizations/{id}/representatives` and `/evaluators` accept any email address. The user decides whether the API should refuse another domain.
- **Changed by D100 (29 Dec 2026):** the email must also be confirmed with a code. Until then anybody could register with an address of a partner university that was not theirs.
- **Decided by the user (29 Dec 2026), which answers the open question:** the email domain of representatives and evaluators is not enforced in this release: the API accepts any address for them.

### D9. ID proof route for non-partner universities
- **Decision:** Students of a non-partner university apply with proof (a student ID). The route is refused when the email domain matches a partner university. An Admin reviews every proof. The AI service only adds a suspicious flag (score and reasons from metadata, content-credential checks and a detector model) and never rejects on its own. A rejected applicant can apply again; every attempt is kept in `StudentVerifications`. Students of non-partner universities can use the whole site except `University` challenges.
- **Why:** Lets students of any university join, as with GitHub Education or Gemini student verification, while a person makes every decision.
- **Source:** planning chat.
- **Affects:** DATABASE_V2, sequence 9, UC30–UC32.
- **Changed by:** D53 (image types and size, limits per email and per IP, a separate ID verification AI, a searchable university list, partner universities also refused when picked or typed).
- **Details (as built):** `Verification/VerificationService.cs` and `Ai/IdVerificationAi.cs` (`VerificationTests`); the rules in full are in D53.
- **Changed by D100 (29 Dec 2026):** the applicant's email must be confirmed with a code before the application is accepted.

### D10. Only verified students get an account
- **Decision:** No account or student row exists for a pending or rejected applicant. The application row in `StudentVerifications` holds the applicant's data (name, email, university, password hash, proof, AI flag). On approval, the backend creates the account, the student, and the university if the applicant typed in a new one (`IsPartner = false`), and moves the password hash to the account. The applicant sees the result by logging in with the email and password used to apply: login finds no account but a pending or rejected application, and shows its status and the Admin's note. A rejected application keeps its password hash only until the retention period ends (see D11).
- **Why:** Keeps the database free of pending and rejected students. Creating the university only on approval means rejected applications leave nothing behind. Showing the result at login needs no email service, which is out of budget for this release (D27).
- **Source:** Step 3 review. This refines the planning chat's "the backend creates the university immediately".
- **Affects:** DATABASE_V2, DOMAIN_MODEL_V2, sequences 2 and 9, UC30, UC31, UC45.
- **Changed by:** D53 (a rejection needs a note; on approval the Admin may link a listed university instead of creating the typed one).
- **Details (as built):** `VerificationService.ApplyAsync` and `ReviewAsync`; `AuthService.LoginAsync` answers 403 with the application's status and note (`VerificationTests`).

### D11. ID images in private server file storage with retention
- **Decision:** ID images are stored on the server's disk, in a private folder outside the web root, behind an `IFileStorage` interface. The database stores only the file key (`ProofReference`). Images (and a rejected application's password hash) are deleted a configurable number of days after the decision (`ProofDeletedAt`). Submissions stay as links for this release.
- **Why:** Files do not belong in PostgreSQL. Cloud object storage is the right answer at scale but is out of budget for this release (D27); the `IFileStorage` interface lets it replace the disk storage later without other changes. Deleting ID images limits how long personal documents are kept.
- **Source:** Step 3 review.
- **Affects:** DATABASE_V2, sequence 9.
- **Changed by:** D53 (retention set to 30 days by default; the job runs at startup and then daily), D132 (an Admin can delete a rejected application, with its image, at any time).
- **Details (as built):** `Storage/LocalFileStorage.cs` behind `IFileStorage`; `ProofRetentionService` deletes (`VerificationTests`). Outside Development an empty or unwritable folder stops the startup (D85).

### D12. Student skills and profile setup
- **Decision:** Students list skills on their profile (`Skills`, `StudentSkills`) and go through a setup walkthrough after registration. `Students.ProfileSetupCompleted` records when it is done.
- **Why:** *(reconstructed)* recommendations and the skills a challenge asks for only work when students say what they can do; a walkthrough gets the profile filled in at the start.
- **Source:** planning chat.
- **Affects:** DATABASE_V2, UC3, UC29.
- **Details (as built):** built on 30 December 2026 as designed in D102. Until then the tables and the column existed, but no endpoint wrote a student's skills.

### D13. Recommendations learn contributed categories
- **Decision:** AI recommendations learn which challenge categories each student actually contributes to (through team submissions) and recommend more like them. If the AI service is down, the backend falls back to open challenges visible to the student.
- **Why:** *(reconstructed)* what a student actually worked on says more than what they typed in a profile, and the page must still show something when the AI service is down.
- **Source:** planning chat.
- **Affects:** sequence 8.
- **Details (as built):** `Challenges/RecommendationService.cs`: the student's major, skills and the categories of the challenges they are recorded in (D46); the answer says `source: "ai"` or `"fallback"` (`ChallengesTests`).

### D14. Who posts challenges, visibility, and who evaluates
- **Decision:** Representatives and evaluators of a company or university can post challenges. A company challenge is `Public` (straight to students) or `University` (through one partner university, which only controls who sees it). A university's own challenges can be `Public` or `University` (its own students). A `University` challenge is visible only to students of that partner university. Only the posting organization's evaluators evaluate, select the winner and grant rewards; for company challenges they are always the final evaluators.
- **Why:** *(reconstructed)* a university in the middle of a company challenge only decides who may see it; whoever set the problem judges the answers and pays the reward.
- **Source:** planning chat; Step 3 review (university challenges and evaluation).
- **Affects:** DATABASE_V2, sequences 3, 5, 6, UC7.
- **Changed by:** D64 (at a university, only the evaluators of the challenge's college evaluate it).
- **Details (as built):** `ChallengeService` (posting), `EvaluationService` (only evaluators of the posting organization) (`ChallengesTests`, `EvaluationsTests`, `CollegeScopeTests`).
- **Changed by D135 (31 Dec 2026):** a company's challenge for one university is a collaboration now. The university has to accept it before its students see it, and its representatives follow it. The company's evaluators still score and choose the winner.

### D15. Several categories per challenge
- **Decision:** A challenge can have several categories (majors), stored in `ChallengeCategories` with the classifier's score, from a fixed `Categories` list. If the classifier is unsure, the poster chooses.
- **Why:** One project can need several majors (for example an IT project that spans more than one major), and recommendations must reach students of each of them.
- **Source:** Step 3 review. Changes the planning chat's "a category" and follows the AI model document's top 2–3 majors.
- **Affects:** DATABASE_V2, DOMAIN_MODEL_V2, sequences 3, 8, 10, UC26.
- **Changed by:** D58 (the text AI returns at most three categories).
- **Details (as built):** The backend keeps the five best known categories (`ChallengeLimits.MaxCategories`); a poster chooses one to five (D39).

### D16. Low-effort challenges are blocked, re-checked, and can be unblocked
- **Decision:** Every post and every content edit runs the AI low-effort check. A challenge that fails is `Blocked`: hidden from students but never deleted. A passing check opens it. An Admin can also unblock it. If the AI service is unavailable (for example during a mass failure), the new or edited challenge goes to `PendingReview`, hidden from students, and Admins check it by hand: they open it or block it with reasons. Admin decisions are recorded in `ModeratedByAdminId` and `ModeratedAt`.
- **Why:** Keeps low-effort projects away from students without losing the poster's work. Re-checking every edit stops a good challenge from being edited into a poor one. The Admin override covers mistakes by the AI, and the manual check keeps the site working when the AI fails.
- **Source:** planning chat (block, not delete); Step 3 review (every edit re-checked, Admin unblock, Admin manual check during AI failures). Replaces the AI model document's "warn and let the poster override"; a note in `TalentBridge AI Model.docx` points here.
- **Affects:** DATABASE_V2, DOMAIN_MODEL_V2, sequences 3, 10, UC8, UC27, UC35.
- **Changed by:** D62 (an Admin's own edit is not checked and opens the challenge).
- **Details (as built):** `Challenge.Block`, `Open`, `Unblock`, `MarkPendingReview`, `OpenByAdmin` and `BlockByAdmin`; `POST /api/challenges/{id}/unblock` and `PUT /api/challenges/{id}/manual-review` (`ChallengesTests`).
- **Changed by D135 (31 Dec 2026):** an approved text (a passing check, an Admin's unblocking or manual check) opens a company's challenge for one university only when that university has accepted it.

### D17. Challenge template fields
- **Decision:** Challenges have `Deliverables`, `EvaluationCriteria` and required skills (`ChallengeSkills`), besides title, description and deadline.
- **Why:** The AI low-effort rules and the classifier need these fields to work.
- **Source:** Step 3 review, following the AI model document.
- **Affects:** DATABASE_V2, DOMAIN_MODEL_V2, sequence 3, UC7.
- **Changed by:** D41 (goals, objectives, list sections and optional fields).
- **Details (as built):** `Models/Challenge.cs`; the template as extended by D41.

### D18. Only the team leader changes members
- **Decision:** Only the team leader can add or remove members. The service checks it before calling the `Team` aggregate.
- **Why:** *(reconstructed)* one person answers for the team, so members cannot remove each other.
- **Source:** planning chat.
- **Affects:** sequence 4, UC13.
- **Changed by:** D42 (the leader invites instead of adding; members can leave).
- **Details (as built):** `TeamService` compares the caller with `Team.CreatedByEmail` (`TeamsTests`).

### D19. Submission status flow and rejection feedback
- **Decision:** `Submitted` → `UnderReview` → `Evaluated` → `Winner` or `Rejected`. An evaluator can reject a submission with optional feedback (`RejectionFeedback`). Selecting a winner rejects the challenge's other submissions, with optional feedback each.
- **Why:** *(reconstructed)* evaluators need a step that shows a submission is being looked at, and a refused team should learn why.
- **Source:** planning chat (status flow); Step 3 review (feedback, rejecting the others).
- **Affects:** DATABASE_V2, DOMAIN_MODEL_V2, sequence 6, UC36, UC41.
- **Changed by:** D49 (valid submissions that do not win become `NotSelected`, not `Rejected`; `Rejected` now marks an invalid submission; every other submission must be evaluated or rejected before a winner is selected).
- **Details (as built):** The status changes only through methods of `Submission`; `EvaluationService` calls them. Rejection feedback can be changed afterwards with `PUT /api/submissions/{id}/rejection-feedback` (`EvaluationsTests`).

### D20. Rewards
- **Decision:** A reward always goes to the whole team, records the evaluator who granted it, and stays with the submission after the challenge is finished. A submission can have several rewards. Selecting a winner requires at least one reward ("Grant reward" is an `include` of "Select winner"). Rewards use `Restrict`; only an Admin can delete one, through an explicit override. `Internship` stays a reward type: it is a reward, different from a job offer.
- **Why:** *(reconstructed)* a team wins together, and a record of what was granted and by whom must survive the challenge.
- **Source:** planning chat; Step 3 review (`Internship`).
- **Affects:** DATABASE_V2, DOMAIN_MODEL_V2, sequence 6, UC21, UC23, UC37.
- **Changed by:** D50 (each reward has a required description and amount rules), D52 (Admins can change any reward and delete any reward, including a winner's last one).
- **Details (as built):** `EvaluationService.SelectWinnerAsync` refuses a winner without a reward; `Evaluations/RewardService.cs` holds the Admin's changes (`EvaluationsTests`).

### D21. Job offers
- **Decision:** Job offers are not rewards and are optional. A company's representatives or evaluators send them, either attached to a win (`RewardId`, `SubmissionId`) or on their own to any student. The sender picks one student, several, or the whole team; each recipient accepts or declines in `JobOfferRecipients`. Representatives of the company and Admins can withdraw an offer. Evaluators cannot withdraw offers, even ones they sent.
- **Why:** *(reconstructed)* a prize is owed to the winner, a job offer is not: a company may want one member of a team, or a student who did not win.
- **Source:** planning chat; Step 3 review (representatives can send offers too, not only evaluators; evaluators confirmed unable to withdraw).
- **Affects:** DATABASE_V2, DOMAIN_MODEL_V2, sequence 7, UC24, UC25, UC38.
- **Changed by:** D51 (an offer attached to a win goes only to students recorded in that submission; students see only their own answer; evaluators send but never withdraw).
- **Details (as built):** `JobOffers/JobOfferService.cs` (`EvaluationsTests`).

### D22. Representative console
- **Decision:** Representatives manage their organization's evaluators, see its representatives, and see its ongoing and evaluated challenges. Representatives of a partner university also see a read-only list of their verified students and their activity, and can report a student to Admins through a support thread. Only Admins change or disable student accounts.
- **Why:** Gives universities useful insight without the privacy and abuse risks of letting them edit student accounts.
- **Source:** Step 3 review.
- **Affects:** FUNCTION_DIAGRAM, UC33, UC42, UC44.
- **Changed by:** D54 (a reported student must be one of the university's students; the report is a link on the thread). D55 (the student list is scoped: the lead sees the whole university, a college representative their college; non-partner universities get it too).
- **Details (as built):** No endpoint of its own: `GET /api/organizations/{id}` lists the representatives and evaluators, `GET /api/challenges?mine=true` the challenges, `GET /api/universities/{id}/students` the students.

### D23. Support threads between representatives and staff
- **Decision:** `SupportThreads` and `SupportMessages` give representatives and Admins a real-time direct channel for problems. Either side can open a thread; an Admin can take and close it. Messages are stored, then pushed at once to both sides through a SignalR hub (one group per thread); a client that was offline loads the stored messages.
- **Why:** A built-in channel keeps who talked to whom on record, and real-time messaging lets staff and representatives solve problems while they happen.
- **Source:** Step 3 review.
- **Affects:** DATABASE_V2, DOMAIN_MODEL_V2, sequence 11, UC43, UC44.
- **Changed by:** D54 (every representative of the organization and every Admin can read and reply; only Admins assign, close and reopen). D55 (a university's threads are scoped to a college or university-wide).
- **Details (as built):** `Support/SupportService.cs` and `Support/SupportHub.cs` (`SupportTests`).

### D24. Email key updates cascade through migration SQL
- **Decision:** Foreign keys that reference `Accounts.Email` or `Students.Email` use `ON UPDATE CASCADE ON DELETE RESTRICT` (`StudentSkills` uses `ON DELETE CASCADE`), added in the migration's `Up()` because EF Core cannot set it. The schema starts fresh with an `InitialSchema` migration. The connection string stays in user secrets.
- **Why:** *(reconstructed)* emails are keys (D3), so a corrected email must reach every table in one statement; `RESTRICT` keeps history from being deleted by accident.
- **Source:** planning chat; list updated in Step 3.
- **Affects:** DATABASE_V2, migrations.
- **Details (as built):** Every email foreign key was checked in the audit; the full list, with the ones later migrations added, is in DATABASE_V2 ("Working with the schema").

### D25. Repository and documentation housekeeping
- **Decision:** `BackEnd/` is renamed to `backend/` (matches `TalentBridge.slnx` and is required on Linux). The old `DATABASE.md` and `domain_model_class_diagram.md` are archived in `Documentation/Old/`. References point to `DATABASE_V2.md` and `DOMAIN_MODEL_V2.md`. This decision log is kept with the documentation.
- **Why:** *(reconstructed)* one folder name on every system (Linux tells upper case from lower case), and no outdated design next to the current one.
- **Source:** planning chat; Step 3 review (decision log).
- **Affects:** folder names, links in the READMEs and design documents.
- **Details (as built):** Done 15 Dec 2026.

### D26. Schedule: release stays 1 January 2027
- **Decision:** The backend plan was replanned on 15 December 2026. The release stays on 1 January 2027, and the remaining backend work (authentication, all APIs, AI hooks, verification, support, tests, Swagger) must fit before then. Tasks overlap where needed, because the deadline cannot move.
- **Why:** *(reconstructed)* the release date is fixed from outside the project, so the plan moves and the date does not.
- **Source:** planning chat; Step 3 review (overlapping tasks).
- **Affects:** PROJECT_PLAN.
- **Details (as built):** The backend APIs and AI services were finished on 17 Dec 2026, the completion pass (D69 to D87) on 24 Dec 2026, and the frontend started on 26 Dec 2026.

### D27. Future work: email notifications and cloud object storage
- **Decision:** An email-sending service and cloud object storage are out of budget for this release and are recorded as future work. Until then, applicants see their result at login (D10) and ID images are kept in private server file storage (D11).
- **Why:** Budget. Both replacements sit behind interfaces or existing flows, so adding the services later needs no schema change.
- **Source:** Step 3 review.
- **Affects:** DATABASE_V2, sequences 2 and 9, PROJECT_PLAN (future work).
- **Details (as built):** Nothing sends email; `IFileStorage` has one implementation, `LocalFileStorage`.
- **Changed by the user on 29 December 2026:** email belongs to the release (D93): the confirmation of the email address at registration comes first, then designs for forgot password and for an email with the ID application result. Cloud object storage stays out.
- **Details (as built, D100, 29 Dec 2026):** the backend sends email with MailKit through Brevo's mail server. So far only the code that confirms an address.
- **Details (as built, D103, 30 Dec 2026):** also the code for a forgotten password.
- **Details (as built, D104, 30 Dec 2026):** also the email that there is a decision about an ID application. Everything else is told on the site.

### D28. Local development database: PostgreSQL 18.7
- **Decision:** Local development runs PostgreSQL 18.7 on port 5432 (Windows service `postgresql-x64-18`), with the `InitialSchema` migration applied to the `talentbridge` database. The connection string stays in user secrets.
- **Why:** The previous local server was no longer installed. 18.7 is the current release, and the schema uses only standard features, so the hosted database for deployment can use the same major version.
- **Source:** Step 4 (user chose to install PostgreSQL 18.7 locally).
- **Affects:** CHANGE_PLAN (migration notes), local setup.
- **Details (as built):** In use since 16 Dec 2026; Docker Compose and CI run `postgres:18` too (D78, D80).

### D29. Sessions: access tokens and rotated refresh tokens
- **Decision:** Login returns a short-lived JWT access token (email and role, 15 minutes by default, not stored) and a refresh token. The refresh token is a random value; only its SHA-256 hash is stored, in a new `RefreshTokens` table. Every refresh revokes the used token, links it to its replacement and returns a new pair (rotation). Presenting a token that was already replaced revokes every token of the account, because it may have been stolen. Logout revokes the token. Registration returns `201 Created` without tokens; the client then logs in. Endpoints: `POST /api/auth/register`, `login`, `refresh`, `logout`, and `GET /api/auth/me`.
- **Why:** Short access tokens limit the damage of a leaked token, and refresh tokens keep users signed in without long-lived access tokens. Rotation with reuse detection makes a stolen refresh token usable at most once.
- **Source:** Step 5 (user chose access + refresh tokens).
- **Affects:** DATABASE_V2 (`RefreshTokens`, now 13 email foreign keys with `ON UPDATE CASCADE`), DOMAIN_MODEL_V2, sequences 2 and 12, FUNCTION_DIAGRAM module 1, `AddRefreshTokens` migration.
- **Changed by:** D86 (with two-factor authentication a password alone returns no tokens, and a role that must use it cannot refresh without it), D92 (a password change revokes every refresh token of the account), D94 (a token used again within 10 seconds of its swap gets the same successor instead of ending every session; the successor is computed from the used token instead of random; changes to one account's sessions run one after another).
- **Details (as built):** `Auth/AuthService.cs`, `Auth/TokenService.cs`; `Jwt:AccessTokenMinutes` (15) and `Jwt:RefreshTokenDays` (14); `/refresh` is limited per address (D70) (`AuthTests`).

### D30. Disabling an account takes effect at once
- **Decision:** Every authenticated request checks `Accounts.IsActive` for the token's email, so a disabled account is locked out on its next request, not when its access token expires. Disabling also revokes all of the account's refresh tokens. An Admin cannot disable or enable their own account. Endpoints: `POST /api/admin/accounts/{email}/disable` and `enable` (Admin only).
- **Why:** An Admin who disables an account expects it to stop working straight away. The check is one indexed primary-key lookup per request.
- **Source:** Step 5 (user chose "Immediately").
- **Affects:** DOMAIN_MODEL_V2 (business rules), sequence 12, FUNCTION_DIAGRAM.
- **Changed by:** D130 (the last Admin who can sign in cannot be disabled, and an archived account is restored instead of enabled).
- **Details (as built):** The JWT events in `Program.cs` read the account on every request, and every support hub call checks it again; `StaffService.SetActiveAsync` revokes the refresh tokens (`AuthTests`).

### D31. First Admin seeded from configuration
- **Decision:** At startup, if no Admin account exists, the backend creates one from `Seed:AdminEmail`, `Seed:AdminPassword` and `Seed:AdminName` (optional `Seed:AdminJobTitle`, default "Administrator"). The values live in user secrets or environment variables, never in the repo. If they are missing, startup logs a warning and creates nothing. Later Admins are created by an Admin through `POST /api/admin/staff` (list with `GET /api/admin/staff`).
- **Why:** Admins cannot register themselves, so the first one must come from outside the API, without a password in source control.
- **Source:** Step 5 (user chose seeding from configuration).
- **Affects:** DATABASE_V2 (Working with the schema), DOMAIN_MODEL_V2, FUNCTION_DIAGRAM.
- **Changed by:** D86 (the first Admin's first sign-in goes to two-factor setup).
- **Details (as built):** `Auth/AdminSeeder.cs`.

### D32. Password hashing and password rules
- **Decision:** Passwords are hashed with ASP.NET Core Identity's `PasswordHasher` (PBKDF2 with a per-password salt), for accounts and for pending applications. A hash in an older format is upgraded at the next successful login. Passwords must be 8 to 128 characters. Login answers "invalid email or password" for both a wrong email and a wrong password, and does the same hashing work in both cases, so it does not reveal which emails exist.
- **Why:** A standard, maintained algorithm with no extra package. Identical answers and timing make guessing registered emails harder.
- **Source:** Step 5 (implementation choice within the approved plan).
- **Affects:** DOMAIN_MODEL_V2 (section 12).
- **Changed by D129:** every new password also has to meet the password standard.
- **Details (as built):** `Auth/PasswordService.cs` and `PasswordRules` (8 to 128); `AuthService.LoginAsync` hashes a dummy password when the email is unknown (`AuthTests`).

### D33. Pinned patched Microsoft.Bcl.Cryptography
- **Decision:** `backend.csproj` references `Microsoft.Bcl.Cryptography` 10.0.16 directly. JwtBearer 10.0.12 brings in 10.0.2 through its IdentityModel packages, and 10.0.2 has a high-severity advisory (GHSA-jhxf-6qff-p2jg). Remove the pin once JwtBearer depends on a fixed version.
- **Why:** The build reported the vulnerable package; pinning the latest 10.x patch fixes it without changing JwtBearer.
- **Source:** Step 5 build warning NU1903.
- **Affects:** `backend.csproj`.
- **Details (as built):** Still pinned at 10.0.16 on 26 Dec 2026, with JwtBearer 10.0.12.

### D34. Categories: seeded list, edited by Admins
- **Decision:** At startup, an empty `Categories` table is filled with a starting list of 27 majors (Computer Science, Software Engineering, Pharmacy, Civil Engineering, Business Administration, and so on). Admins add and rename categories through `POST /api/categories` and `PUT /api/categories/{id}`; names are unique without regard to case. Everyone signed in can list them (`GET /api/categories`). A category name from the AI service that is not in the list is ignored and logged; if no known category is left, the poster chooses.
- **Why:** The AI service and the backend must agree on the names. A fixed starting list keeps it clean, and Admin edits avoid a migration for every new major.
- **Source:** Step 5, challenges API (user chose "Seeded list + Admin edits").
- **Affects:** DATABASE_V2 (Categories), FUNCTION_DIAGRAM module 3, sequence 3.
- **Changed by:** D58 (the classifier receives the current category names, so new categories can be chosen without changing the AI service).
- **Details (as built):** `Challenges/CategoryService.cs` with `CategorySeeder` (27 names) (`ChallengesTests`).

### D35. Required skills entered by name
- **Decision:** Posters send required skills as names (up to 20, each up to 100 characters). Names are trimmed, repeated spaces are collapsed, and matching is case-insensitive (`c#` is `C#`). A name that does not exist yet is added to the shared `Skills` list, which students also use. `GET /api/skills?search=` suggests existing names.
- **Why:** Posters should not be blocked by a missing skill, and case-insensitive matching keeps duplicates out.
- **Source:** Step 5, challenges API (user chose "Names, created if new").
- **Affects:** DATABASE_V2 (Skills), sequence 3.
- **Details (as built):** `ChallengeService` and `GET /api/skills` (`ChallengesTests`). Only posters add skills; students pick from the list (D102). *Added by D114 (29 Dec 2026):* two challenges that bring the same new skill at the same moment both succeed. *Added by D102 (30 Dec 2026):* the list starts with 253 common skills, and a student gets a challenge's new skill only once the challenge has opened.

### D36. Who sees which challenges
- **Decision:** Only signed-in users can browse. Students browse only running challenges (see D40). Representatives and evaluators see `Open` and `Closed` challenges that are `Public` or target their organization, plus every challenge of their own organization in any status (`mine=true` lists only those). Admins see all, and use `status=PendingReview` as the manual check queue. A challenge the viewer may not see answers 404. Check results and moderation details (`QualityScore`, `QualityReasons`, moderator) are shown only to the posting organization and to Admins. *Changed by D60: the check's Admin notes are shown to Admins only.* The list supports `search` (title, description and goals, case-insensitive), `categoryId`, `skill`, `status`, `visibility` and paging (`page`, `pageSize` up to 100).
- **Why:** Matches the visibility rules in the V2 docs while letting organizations follow their own challenges, including blocked ones.
- **Source:** Step 5, challenges API (user chose "Signed-in users only").
- **Affects:** FUNCTION_DIAGRAM (business rules), sequence 8.
- **Changed by:** D40 (students no longer see ended challenges when browsing); D60 (the check's Admin notes are shown to Admins only); D62 (Admins also edit, close and re-categorize any challenge); D64 (at a university, the check results are shown to the challenge's college and the lead, not to the other colleges).
- **Details (as built):** One visibility filter in `ChallengeService`, used by the list, the detail, team creation and recommendations (`ChallengesTests`, `CollegeScopeTests`).
- **Changed by D135 (31 Dec 2026):** the representatives of a university also see a company's challenge that waits for their answer. Its evaluators do not. A declined or withdrawn challenge is seen only by the company and Admins.

### D37. Template rules run in the backend
- **Decision:** Before the AI check, the backend runs the deterministic template rules from the AI pipeline design (section 5.1), made stricter by D41. A missing section is refused with 400. A rule failure blocks the challenge with `QualityScore = 0` and the rule reasons, even when the AI service is down. If the rules pass and the AI service is down, the challenge goes to `PendingReview` as before (D16).
- **Why:** The rules need no model, so obviously incomplete challenges are caught at once and do not fill the Admins' manual check queue during an AI outage.
- **Source:** Step 5, challenges API (user chose "HTTP client + local rule check").
- **Affects:** DATABASE_V2 (low-effort note), DOMAIN_MODEL_V2 (section 5), sequences 3 and 10.
- **Changed by:** D41 (the full list of rules), D62 (an Admin's edit skips the rules).
- **Details (as built):** `Challenges/ChallengeRules.cs` (`ChallengesTests`).
- **Changed by D135 (31 Dec 2026):** a challenge that passes waits for its university where one has to accept it.

### D38. AI service contract
- **Decision:** The backend calls the AI service at `Ai:BaseUrl` (empty means not configured) with a timeout of `Ai:TimeoutSeconds` (10). JSON uses camelCase.
  - `POST /classify` and `POST /quality` receive `{ challengeId, title, description, goals, objectives[], deliverables[], evaluationCriteria[], skills[], deadline, difficulty, estimatedHours }` (`difficulty` and `estimatedHours` may be null; D41). The id lets the service store the challenge's vector for recommendations.
  - `/classify` answers `{ categories: [{ name, score }], unclear }`. The backend keeps the known categories with the five highest scores.
  - `/quality` answers `{ score (0 to 1), level ("ok", "warning" or "low_effort"), reasons[] }`. Only `low_effort` blocks; the reasons are stored either way.
  - `POST /recommend` receives `{ major, skills[], categories[], candidateChallengeIds[], limit }` and answers `{ challengeIds[] }`, best first. Candidates are the student's visible `Open` challenges with a future deadline (newest 200). Ids outside the candidates are dropped. The response says `source: "ai"` or `"fallback"`; the fallback is the newest 20 candidates.
  - Not configured, no answer in time, an error status or an unreadable body all count as "unavailable".
- **Why:** The AI service is not built yet, so the contract is fixed here, following the AI pipeline design (sections 3 to 5 and 8).
- **Source:** Step 5, challenges API.
- **Affects:** `TalentBridge AI Model.docx` (the service must implement this), sequences 3, 8 and 10.
- **Changed by:** D53 (ID image checks go to a separate ID verification AI service with its own settings, `IdVerificationAi`, not to this text AI). D58 (the service is built in `ai/text-service`; `/classify` also receives the current category names; new `/index/missing` and `/index` endpoints for the backend's re-sync). D60 (`organizationId`, `openChallengeIds` and `adminNotes`).
- **Details (as built):** `Ai/IAiService.cs` (the contract) and `Ai/HttpAiService.cs`; the tests use an in-process fake.

### D39. Closing challenges and choosing categories
- **Decision:** Representatives and evaluators of the posting organization close a challenge with `POST /api/challenges/{id}/close` (`Challenge.Close()`); a closed or archived challenge can no longer be edited, re-categorized or closed again (409). They can replace a challenge's categories at any time with `PUT /api/challenges/{id}/categories` (1 to 5 existing categories, scores cleared); this does not re-run the checks, because the content did not change. The API reads and writes enums by name (`"Public"`, `"Open"`), as stored in the database.
- **Why:** UC8 needs a close action, and flow 3 needs a way for the poster to choose categories when the classifier is unsure.
- **Source:** Step 5, challenges API.
- **Affects:** DOMAIN_MODEL_V2 (`Close()`), sequence 10, FUNCTION_DIAGRAM module 3.
- **Changed by:** D62 (Admins close and re-categorize any challenge, also set the categories of a closed one, and edit closed ones).
- **Details (as built):** `POST /api/challenges/{id}/close` and `PUT /api/challenges/{id}/categories` (`ChallengesTests`).
- **Extended by D135 (31 Dec 2026):** a company's challenge that waits for a university, or that it declined, is withdrawn instead of closed (`POST /api/challenges/{id}/withdraw`). That is just as final.
- **Extended by D136 (31 Dec 2026):** when an Admin closes or withdraws a challenge, its representatives and its poster are told.

### D40. Students do not browse ended challenges
- **Decision:** A challenge has ended when it is `Closed` or its deadline has passed (even if it is still `Open`; no background job is needed). Student browsing (`GET /api/challenges`, and the recommendation candidates) shows only running challenges: `Open`, deadline not passed, `Public` or targeting the student's university. Asking for `status=Closed` returns nothing. An ended challenge stays reachable by id (`GET /api/challenges/{id}`) only for students whose team submitted to it, won or not, so it can be shown on their profile; that applies to `Open`, `Closed` and `Archived` challenges, and only for current members of the submitting team. Other students get 404. Representatives, evaluators and Admins are unchanged (D36).
- **Why:** Ended challenges clutter browsing for students who can no longer take part; the students who took part still need them for their history.
- **Source:** Step 5, challenges review (user chose "Closed or deadline passed").
- **Affects:** FUNCTION_DIAGRAM (business rules), sequence 8, the profile part of the teams and submissions API.
- **Changed by:** D46 (the students who submitted are the members recorded with the submission, so a student keeps access after the team changes), D49 (`Winner` and `NotSelected` count as participation on the profile; `Rejected` does not).
- **Details (as built):** The visibility filter of D36; access to an ended challenge comes from `SubmissionMembers` (`ChallengesTests`, `TeamsTests`).

### D41. A more thorough challenge template
- **Decision:** The challenge template has these sections:
  - Required: title; description (the problem statement); goals (the overall aim); objectives (a list of specific, measurable items); deliverables (a list); evaluation criteria (a list); required skills; visibility and deadline.
  - Optional: difficulty (`Beginner`, `Intermediate`, `Advanced`), estimated hours (1 to 1000), and minimum and maximum team size (1 to 20, maximum not below minimum; checked when a team submits).
  - Limits (400): every list needs at least one non-blank item, has at most 10 items, and each item has at most 500 characters; goals at most 3000 characters.
  - Template rules (block, `QualityScore = 0`): at least one skill; description at least 40 words; goals at least 15 words; at least 2 objectives of at least 5 words each; at least 2 evaluation criteria; no placeholder text in any section (`TBD`, `TBA`, `TODO`, "to be determined", "lorem ipsum", "placeholder", "coming soon", or an item that is only "n/a", "none", "test", "-", "xxx" and the like); the same text not pasted into two sections or twice into one list (case and punctuation ignored).
  - The lists are stored as PostgreSQL `text[]` columns. The migration turns an existing deliverables or criteria text into a one-item list.
- **Why:** A thorough template makes challenges clearer for students and evaluators, and gives the rules and the AI checks more to judge.
- **Source:** Step 5, challenges review (user chose "Add Goals + Objectives" with lists, and optional team size, difficulty and effort).
- **Affects:** DATABASE_V2 (`Challenges`), DOMAIN_MODEL_V2 (`Challenge`), sequence 3, D17, D37, D38.
- **Changed by:** D62 (Admin edits skip the template rules).
- **Details (as built):** `ChallengeLimits` (the 400s) and `ChallengeRules` (the block), migration `ChallengeTemplateV2` (`ChallengesTests`).

### D42. Students join teams by accepting an invitation
- **Decision:** The team leader invites a student by email (`POST /api/teams/{id}/invitations`) instead of adding them directly. The student sees pending invitations (`GET /api/invitations`) and accepts or declines; the leader can cancel a pending one. A new `TeamInvitations` table keeps the history (`Pending`, `Accepted`, `Declined`, `Cancelled`), with at most one pending invitation per team and student. Invitations are part of the `Team` aggregate (`Team.Invite`, `Team.AcceptInvitation`) and are deleted with the team. Only the leader invites, cancels, renames the team and removes members; any other member can leave (`POST /api/teams/{id}/leave`). The leader cannot leave or be removed. A team can be marked as representing the leader's university when it is created. Members see their own teams; Admins can open any team.
- **Why:** Nobody should end up in a team, or be credited on its submissions and rewards, without agreeing.
- **Source:** Step 5, teams and submissions API (user chose "Invite, student accepts").
- **Affects:** DATABASE_V2 (`TeamInvitations`), DOMAIN_MODEL_V2 (`Team`, `TeamInvitation`), sequence 4, FUNCTION_DIAGRAM module 4, D18.
- **Changed by:** D46 (a team belongs to one challenge and its members change only while it is forming), D47 (students can no longer mark a team as representing their university; a university representative approves it).
- **Details (as built):** `Teams/TeamService.cs`, `Models/TeamInvitation.cs` (`TeamsTests`).

### D43. One submission per team and challenge, editable until the deadline
- **Decision:** A team submits once per challenge (unique index on `Submissions (ChallengeId, TeamId)`). Any member can replace the solution link (`PUT /api/submissions/{id}`, `Submission.UpdateSolution`) while the challenge is `Open`, before its deadline, and while the submission is still `Submitted`; once review starts the link is fixed. The link must be a full `http` or `https` address of at most 2000 characters. Team members, the posting organization and Admins can open a submission; the posting organization and Admins list a challenge's submissions (optionally by status); a student's profile lists the submissions of their current teams, won or not (`GET /api/submissions/mine`, D40).
- **Why:** Teams can fix a wrong link or improve their work before the deadline, and evaluators always judge one current version.
- **Source:** Step 5, teams and submissions API (user chose "One, editable until deadline").
- **Affects:** DATABASE_V2 (`Submissions`), DOMAIN_MODEL_V2 (`Submission`), sequence 5, FUNCTION_DIAGRAM module 5.
- **Changed by:** D46 (a team submits once, for its own challenge, so the unique index is on `TeamId`; access and the profile list follow the members recorded with the submission, not the team's current members).
- **Details (as built):** `Submissions/SubmissionService.cs` (`TeamsTests`).

### D44. Every member eligible; one team per student per challenge
- **Decision:** When a team submits, every member, not only the submitter, must be eligible: for a `University` challenge all members must be students of the target university. The team size must fit the challenge's optional `MinTeamSize` and `MaxTeamSize` (D41). A student can submit to a given challenge through one team only: if any member already belongs to another team that submitted to it, the submission is refused (409), naming the members. Ineligible members are named in the 400 answer.
- **Why:** Keeps `University` challenges for their university's students and stops one student from competing several times on the same challenge.
- **Source:** Step 5, teams and submissions API (user chose "Everyone eligible, one team each").
- **Affects:** sequence 5, FUNCTION_DIAGRAM (business rules), DOMAIN_MODEL_V2 (business rules).
- **Changed by:** D46 (one team per student and challenge is enforced when a student joins, by a unique index; the university rule and the maximum size are checked when joining, and again at submission).
- **Details (as built):** Checked when a student joins and again in `SubmissionService` when the team submits (`TeamsTests`).

### D45. Team members locked while a submission is in progress
- **Decision:** While any of a team's submissions is `Submitted`, `UnderReview` or `Evaluated`, its members cannot change: inviting, accepting an invitation, removing a member and leaving all answer 409. Members can change again once every submission is decided (`Winner` or `Rejected`). The team response shows `locked`.
- **Why:** Stops students joining a team just to share its result or reward, and keeps the team that is evaluated the same as the team that submitted.
- **Source:** Step 5, teams and submissions API (user chose "Locked while a submission is in progress").
- **Affects:** DATABASE_V2 (team aggregate note), DOMAIN_MODEL_V2 (section 3), sequence 4.
- **Superseded by:** D46. It assumed a team lives on across challenges and unlocks after its results; teams now belong to one challenge, and history comes from the members recorded with each submission.
- **Details (as built):** Built and replaced on 16 Dec 2026, before any release; nothing of it is left.

### D46. Teams belong to one challenge; members fixed from submission, recorded with it
- **Decision:**
  - A team is formed for one challenge (`POST /api/challenges/{id}/teams`, `Teams.ChallengeId`) that the student can browse. The students decide who is in it, and a student is in at most one team per challenge (unique index on `TeamMembers (ChallengeId, StudentEmail)`), but can be in other teams for other challenges.
  - `TeamMembers.ChallengeId` and `Submissions.ChallengeId` copy the team's challenge; composite foreign keys to `Teams (Id, ChallengeId)` keep the copies right. A team submits once (unique index on `Submissions.TeamId`), only to its own challenge.
  - A team's stage is computed, not stored: `Forming` (no submission, challenge still taking submissions), `Submitted` (result not given), `Finished` (`Winner` or `Rejected`), `Missed` (the challenge stopped taking submissions before the team submitted).
  - Members, invitations and the name change only while the team is `Forming`. From submission to result the team is fixed; after the result, or a missed deadline, it is closed. Changes answer 409.
  - When a student joins (invite and accept), the challenge's university rule (`University` challenges) and maximum team size are checked; pending invitations count towards the size when inviting. The minimum size is checked at submission.
  - Submitting records the team's members and roles in a new `SubmissionMembers` table and cancels the team's pending invitations. Since members are fixed until the result, these are the members who won or were rejected.
  - A student's profile list (`GET /api/submissions/mine`), access to a submission, access to an ended challenge (D40) and the categories used for recommendations all come from `SubmissionMembers`, so a student keeps every challenge they took part in, with its teammates, whatever happens to teams afterwards.
  - Students then go on to other challenges, together in a new team or apart.
- **Why:** Teams are decided by the students for each project, not kept as a standing group. Fixing members from submission to result keeps the evaluated team the same as the team that submitted, and recording them keeps each student's history.
- **Source:** Step 5, teams and submissions review (user: "team making is rather only a per project thing"; members are fixed from submission until the result, then the team's member names are recorded with the finished project and students move on).
- **Affects:** DATABASE_V2 (`Teams`, `TeamMembers`, `SubmissionMembers`, `Submissions`), DOMAIN_MODEL_V2 (`Team`, `TeamMember`, `SubmissionMember`, `Submission`, `TeamStage`), sequences 4 and 5, FUNCTION_DIAGRAM modules 4 and 5, D40, D42, D43, D44, D45.
- **Changed by:** D49 (a team is also `Finished` when its submission is `NotSelected`; the winning team's challenge is checked by a composite foreign key).
- **Details (as built):** `TeamService.StageOf` computes the stage; migration `TeamsAndSubmissions` (`TeamsTests`). `Missed` also covers a challenge that is hidden for a while: when an edit sends an open challenge to `Blocked` or `PendingReview`, its teams without a submission show `Missed` and cannot change, and they are `Forming` again if it reopens before the deadline.

### D47. Representing a university needs a university representative's approval
- **Decision:**
  - A student can no longer mark a team as representing their university. The leader asks (`POST /api/teams/{id}/representation`) while the team is forming; the request is for the leader's university.
  - It is refused (400, naming the students) if any member is from another university, or if an invitation to a student from another university is pending.
  - A representative of that university lists requests (`GET /api/representation-requests`, pending unless a status is given), opens the team, and approves or declines it (`POST /api/teams/{id}/representation/approve` or `/decline`) until the team's result. Representatives of other organizations, and evaluators, cannot.
  - While a request is pending or approved, students from other universities cannot be invited or accept. The leader can withdraw it while the team is forming, and can ask again after a decline.
  - Stored on `Teams`: `UniversityId`, `RepresentationStatus` (`Pending`, `Approved`, `Declined`), `RepresentationRequestedAt`, `RepresentationDecidedByEmail` and `RepresentationDecidedAt`, kept consistent by the `CK_Teams_Representation` check.
- **Why:** Representing a university speaks for it, so the university decides, not any student.
- **Source:** Step 5, teams and submissions review (user: "representing universities can't be decided by students, that needs a representative"; chose "Team asks, rep approves").
- **Affects:** DATABASE_V2 (`Teams`), DOMAIN_MODEL_V2 (`Team`, `RepresentationStatus`), sequence 4, FUNCTION_DIAGRAM module 4, D7, D42.
- **Changed by:** D66 (only the lead and the representatives of the college of the team leader's major decide).
- **Details (as built):** `TeamService.RequestRepresentationAsync`, `DecideRepresentationAsync` and `WithdrawRepresentationAsync` (`TeamsTests`).

### D48. Evaluations: one 0–100 score, two required feedback texts, after the deadline
- **Decision:**
  - An evaluation has one overall `Score` from 0 to 100 (`CK_Evaluations_Score`) and two required texts: `WhatWorkedWell` and `WhatToImprove`. They replace the single optional `Feedback` column.
  - Each evaluator writes at most one evaluation per submission (unique index on `Evaluations (SubmissionId, EvaluatorId)`) and can change it (`PUT /api/evaluations/{id}`) until the submission has its result. `CreatedAt` and `UpdatedAt` are recorded.
  - Review starts only after the deadline, or once the challenge is closed: starting a review, scoring, rejecting and selecting the winner answer 409 before then. Teams can therefore change their link right up to the deadline, and every team is judged on its final version.
  - Only the posting organization and Admins see scores: each submission carries a score summary (number of evaluations, average) for them, and `GET /api/submissions/{id}/evaluations` lists scores and evaluator names.
  - The team sees only the feedback texts of its own submission, after the result (`GET /api/submissions/{id}/feedback`), with the rejection reason if rejected. Teams never see scores, evaluator names, rankings or other teams' evaluations.
- **Why:** One comparable score keeps judging simple; the two required texts make sure every team gets useful feedback; judging after the deadline is fair to every team.
- **Source:** Step 5, evaluations, rewards and job offers API (user chose "One score 0–100", "After the deadline", and feedback only for students, with the two required fields, no rankings and no other teams' evaluations).
- **Affects:** DATABASE_V2 (`Evaluations`), DOMAIN_MODEL_V2 (`Evaluation`), sequence 6, FUNCTION_DIAGRAM module 6, D19.
- **Changed by:** D64 (a university's challenge is reviewed only by evaluators of its college).
- **Details (as built):** `Evaluations/EvaluationService.cs`, migration `EvaluationsRewardsJobOffers` (`EvaluationsTests`).

### D49. NotSelected for valid non-winners; Rejected for invalid; participation on profiles
- **Decision:**
  - A new `SubmissionStatus.NotSelected` marks a valid submission that did not win. `Rejected` now marks an invalid submission (for example a broken link or off-topic work); an evaluator can reject one at any point of the review, with optional feedback.
  - Selecting the winner (`POST /api/submissions/{id}/winner`) needs every other submission of the challenge to be evaluated or rejected first, so each team gets its feedback. In one transaction, with the challenge row locked: the submission becomes `Winner`, the challenge is completed by its team and closed, the rewards are granted, and every other evaluated submission becomes `NotSelected`.
  - `Winner` and `NotSelected` count as participation: they appear on the members' profiles as challenges taken part in (`countsAsParticipation` in `GET /api/submissions/mine`). A `Rejected` submission stays visible to its own team with the reason, but does not count as participation.
  - A team is `Finished` once its submission is `Winner`, `NotSelected` or `Rejected` (D46).
  - `Challenges.CompletedByTeamId` now has a composite foreign key with the challenge's own `Id` to `Teams (Id, ChallengeId)`, so the database accepts only a winning team formed for that challenge.
- **Why:** Not winning is not the same as being invalid: valid work deserves to count on a student's profile.
- **Source:** Step 5, evaluations, rewards and job offers API (user: "add a NotSelected submission status for valid non-winning submissions, keep Rejected for invalid ones"; "every valid submission appears on members' profiles as participation").
- **Affects:** DATABASE_V2 (`Submissions`, `Challenges`, enums), DOMAIN_MODEL_V2 (`Submission`, `SubmissionStatus`), sequences 5 and 6, FUNCTION_DIAGRAM modules 5 and 6, D19, D40, D46.
- **Details (as built):** `EvaluationService.SelectWinnerAsync` locks the challenge row (`SELECT … FOR UPDATE`) in one transaction (`EvaluationsTests`).

### D50. Rewards carry a description; amount rules; Admin deletion limits
- **Decision:**
  - Each reward has a required `Description` (at most 500 characters), for example "Laptop" or "3-month paid internship". A winner gets 1 to 10 rewards.
  - Amount rules (`CK_Rewards_Amount`): `Cash` needs an amount above zero, `Prize` may have one, `Certificate` and `Internship` have none.
  - Rewards are shown on the winning submission to its team, the posting organization and Admins.
  - An Admin can delete a reward (`DELETE /api/rewards/{id}`), but not the last reward of a winning submission (a winner always keeps at least one) and not one a job offer is attached to.
- **Changed by:** D52 (the two deletion limits are removed, and Admins can also change a reward).
- **Why:** The type alone does not say what the team receives; the amount rules keep the records meaningful.
- **Source:** Step 5, evaluations, rewards and job offers API (user chose "Add a description").
- **Affects:** DATABASE_V2 (`Rewards`), DOMAIN_MODEL_V2 (`Reward`), sequence 6, FUNCTION_DIAGRAM module 7, D20.
- **Details (as built):** `Reward.AmountError` and `CK_Rewards_Amount` apply the same rule in the code and in the database (`EvaluationsTests`).

### D51. Job offer details: who receives attached offers, what students see
- **Decision:**
  - An offer attached to a win (`SubmissionId` and `RewardId`, both or neither) must use a reward of that submission, on one of the sending company's challenges, and goes only to students recorded in that submission. The company chooses which of them receive it: one, several or the whole team. An offer on its own can go to any student (D21). Recipients are 1 to 50 existing students; unknown emails are named in a 404.
  - Students list received offers at `GET /api/job-offers/received` and see only their own answer, never the other recipients. The company's representatives and evaluators list and open their company's offers with every recipient's answer (`GET /api/job-offers`, `GET /api/job-offers/{id}`); Admins see all.
  - Each recipient answers once (`PUT /api/job-offers/{id}/response`). Withdrawing (`POST /api/job-offers/{id}/withdraw`, company representatives and Admins) sets only pending recipients to `Withdrawn`; answers already given stay; withdrawing with nobody pending answers 409.
- **Why:** An offer tied to a win should reach that team; recipients' answers are private to them and the company.
- **Source:** Step 5, evaluations, rewards and job offers API (details filled in within D21; user confirmed: "a job offer can be only offered to one/two/three or all team members at the companies offering discretion").
- **Affects:** DOMAIN_MODEL_V2 (business rules), sequence 7, FUNCTION_DIAGRAM module 7, D21.
- **Details (as built):** `JobOffers/JobOfferService.cs`, `JobOfferLimits` (`EvaluationsTests`).

### D52. Admins can change or delete any reward
- **Decision:**
  - TalentBridge staff (`Admin`) can change a reward's type, description and amount (`PUT /api/rewards/{id}`). The same rules as granting apply (required description, D50 amount rules). The change records the Admin and the time (`Rewards.UpdatedByAdminId` and `Rewards.UpdatedAt`, set together by `CK_Rewards_UpdateRecorded`). The team sees `UpdatedAt` on the reward.
  - An Admin can delete any reward (`DELETE /api/rewards/{id}`), including a winner's last one. Evaluators still must grant at least one reward when selecting a winner (D20); an Admin override can leave a winner without rewards.
  - Deleting a reward that a job offer is attached to keeps the offer and every recipient's answer. The offer's `RewardId` and `SubmissionId` are cleared together (`CK_JobOffers_WinLinkComplete`), so it becomes an offer on its own.
  - Evaluators and representatives cannot change or delete rewards after granting them.
- **Why:** Staff must be able to correct or remove a reward (a wrong amount, a withdrawn prize) without being blocked by records that depend on it. Recording who changed it keeps the override accountable.
- **Source:** Step 5, review of the evaluations, rewards and job offers API (user: "an admin should have the ability to modify or edit or delete a reward Talent bridge staff").
- **Affects:** DATABASE_V2 (`Rewards`, relationships, notes), DOMAIN_MODEL_V2 (`Reward`, rules), sequence 7, FUNCTION_DIAGRAM module 7, USE_CASE_DIAGRAM (UC37), D20, D50. Migration `RewardAdminEdits`.
- **Details (as built):** `Evaluations/RewardService.cs`, migration `RewardAdminEdits` (`EvaluationsTests`).

### D53. Student verification API: ID images, AI check, Admin review, retention
- **Decision:**
  - **University list:** `GET /api/universities?search=&limit=` (anonymous) returns universities whose name contains every typed word, ignoring case and extra spaces, names starting with the text first (10 by default, at most 50). Partners show their email domain so students know to register with it. As the applicant types, the form narrows the list; when nothing matches, the typed text is kept as the university name, as GitHub Education and Gemini student verification do.
  - **Applying** (`POST /api/verifications`, anonymous, multipart form): email, password, full name, a university from the list (`universityId`) or the typed name (`newUniversityName`), never both, and the ID image (`proof`). A typed name that exactly matches a listed university (ignoring case and extra spaces) counts as picking it. The route is refused (400) when the email domain matches a partner university, or a partner university is picked or typed; 409 when the email has an account or a pending application.
  - **The image:** JPEG, PNG or WebP, at most 5 MB, recognised by its first bytes rather than the file name or declared type. It is stored in private file storage (`IFileStorage`, folder `FileStorage:RootPath`, by default `App_Data/private` under the app, never committed) under a random key: 32 hex characters plus the extension.
  - **Limits:** each applicant email may make `Verification:ApplyPerEmailLimit` attempts per `Verification:ApplyWindowMinutes` (5 per 15 minutes), refused ones included, so one applicant cannot flood the review queue or storage. A wider per-IP guard (`Verification:ApplyPerIpLimit`, 30 per window) stops floods that rotate emails without blocking students who share a campus network. Both answer 429. The limits are kept in memory, per server instance.
  - **Two AI services:** the text AI (TalentBridge AI model: classify, quality, recommend; D38, settings `Ai`) and a separate **ID verification AI** (settings `IdVerificationAi`: `BaseUrl`, `TimeoutSeconds` 15). The backend sends the image to the ID verification AI's `POST /verify-id` as multipart form data (field `image`) and expects `{ suspicious, score (0 to 1), reasons[] }`. Not configured, no answer in time or an error means no flag; the application still goes to an Admin (D9). The ID verification AI must implement this call.
  - **Admin review:** `GET /api/verifications?status=&method=` lists applications (pending ones oldest first); `GET /api/verifications/{id}` adds the same email's other attempts; `GET /api/verifications/{id}/proof` returns the image while it is kept (`Cache-Control: no-store`). `PUT /api/verifications/{id}/review` takes `{ approve, note, universityId }` and runs in one transaction with the application row locked.
    - A rejection needs a note, which the applicant sees at login; an approval may have one.
    - On approval the Admin may link a listed non-partner university (`universityId`) instead of the one chosen or typed, which avoids duplicate universities. Otherwise a typed name creates a university with `IsPartner = false`, unless the same name now exists.
  - **Retention:** `ProofRetentionService` runs at startup and then every `Verification:RetentionCheckInterval` (daily). `Verification:RetentionDays` (30) after the decision it deletes the image, clears the password hash and sets `ProofDeletedAt`.
  - **Database rules:** check constraints require a university or typed name, an image for the ID route, a password hash while pending, and a note on a rejection.
  - **Future work:** a tool to merge duplicate universities.
- **Why:** Images only, so the AI check and the Admin's browser view both work; 5 MB is enough for a phone photo. 30 days leaves time for disputes without keeping personal documents long. Linking at approval prevents duplicates at the source, which is cheaper and safer than a merge tool. A required note tells the applicant what to fix before applying again. A list that narrows while typing steers applicants to existing universities, which keeps duplicates down. Limiting per email is narrow and fair to students on shared networks; the IP guard only catches floods. ID checks are a different model and workload from the text AI, so they run as a separate service.
- **Source:** Step 5, student verification API (user chose: images up to 5 MB, 30 days, pick at approval, note required; then: "the text should be within the list scope ... if there is indeed no university within the name it leaves it as a text like what github/gemini verification does", "it should be per university email address as that narrows the scope", "there are two ai in this project one for texts per the talentbridge ai model and another separate one for id verifications").
- **Affects:** DATABASE_V2 (`StudentVerifications`, notes), DOMAIN_MODEL_V2 (`StudentVerification`), sequence 9, FUNCTION_DIAGRAM modules 8 and 9, USE_CASE_DIAGRAM (UC30, UC31, UC32 and a new ID Verification AI actor), CHANGE_PLAN, D9, D10, D11, D38. Migration `StudentVerificationRules`.
- **Changed by:** D56 (an ID application may name a major, which the Admin checks against the ID image and may correct at review). D57 (the server reads uploads up to 25 MB, so an oversize photo gets a clear "at most 5 MB, upload it again" error rather than a dropped connection). D59 (the ID verification AI is built in `ai/id-service`; `/verify-id` also receives the applicant's name and university; the backend waits up to 30 seconds). D82 (the application counters live in the bounded counter store).
- **Details (as built):** `Verification/` (service, limiter, image check, retention), `Universities/UniversityService.cs` (`VerificationTests`). The list is oldest first only with `status=Pending`; any other list is newest first. Merging universities is not built.

### D54. Support threads API: organization-wide access, shared staff inbox, reopening, reporting a student
- **Decision:**
  - **Endpoints** (`api/support/threads`, Representative or Admin):
    - `POST` opens a thread with its first message (201).
    - `GET ?status=` lists the threads the caller can see, latest activity first.
    - `GET {id}` returns the thread with its messages.
    - `POST {id}/messages` adds a message (201).
    - Admin only: `PUT {id}/assign` (`{ adminId }`, the caller when empty; the target must be an active Admin), `PUT {id}/close` and `PUT {id}/reopen`. Closing or reopening a thread already in that state answers 409.
  - **Opening:** a representative opens a thread for themself; naming another representative answers 403. An Admin must name the representative (`representativeId`) and is assigned the thread. The subject is 1 to 200 characters and each message 1 to 4000, both trimmed.
  - **Who sees a thread:** every representative of the thread representative's organization, so a colleague can take over, and every Admin. Anyone else gets 404, as for a missing thread. Any Admin can reply; assigning only shows which Admin owns the thread.
  - **Closed threads** take no messages (409) until an Admin reopens them. The history is kept.
  - **Reporting a student:**
    - A university representative may name a student (`reportedStudentEmail`) when opening a thread. It is stored as `SupportThreads.ReportedStudentEmail`, linked to `Students`.
    - Only threads of a university may name a student (400 otherwise).
    - The student must belong to that university. Any other email answers 404, so representatives cannot probe other universities' students.
  - **Real time:**
    - SignalR hub at `/hubs/support`, for Representatives and Admins. The access token comes from the `access_token` query string, which is read only on this path.
    - On connect, Admins join the `admins` group and representatives `org-{organizationId}`.
    - `JoinThread(threadId)` joins `thread-{id}` after the same visibility check, otherwise it fails with "Thread not found." `LeaveThread` leaves the group. `SendMessage(threadId, body)` adds a message like the REST call.
    - Events: `MessageAdded` and `ThreadUpdated` go to the thread group; `ThreadOpened` and `ThreadListChanged` go to the `admins` and organization groups.
    - Messages are stored first, then pushed. REST changes push the same events.
    - Every hub call re-checks that the account is still active and ends the connection if it is not (D30).
  - **Migration** `SupportThreadReports` adds the column, its index and a foreign key. The key's `ON UPDATE CASCADE ON DELETE RESTRICT` is written by hand (D24).
- **Why:**
  - Organization-wide access keeps a thread going when the representative who opened it is away.
  - A shared staff inbox answers faster than waiting for one Admin, and assigning still shows who owns the thread.
  - Reopening keeps a problem that comes back in one history.
  - Linking the reported student, limited to the university's own students, lets Admins act on the right account without exposing other students.
  - Organization and staff groups keep inboxes live without each client joining every thread.
- **Source:** Step 5, support threads API (user chose: link the student, whole organization, all Admins with assign marking the owner, Admin can reopen).
- **Affects:** DATABASE_V2 (`SupportThreads.ReportedStudentEmail`, `SupportMessages.Body`), DOMAIN_MODEL_V2 (`SupportThread.Reopen()`, reported student), sequence 11, FUNCTION_DIAGRAM module 10, UC43, UC44, CHANGE_PLAN, D22, D23. Migration `SupportThreadReports`.
- **Changed by:** D55 (for universities, "every representative of the organization" became the thread's college representatives and the lead; university-wide threads are the lead's only).
- **Details (as built):** `Support/`; live connections are tracked in `SupportConnections` (`SupportTests`, over real WebSockets).

### D55. University colleges: a lead representative, college representatives, majors, college-scoped support threads and student list
- **Decision:**
  - **Structure:**
    - A university has one **lead representative** (`Representatives.IsLead`) for the whole university.
    - It is split into **colleges** (`Colleges`), each with its own representatives (`Representatives.CollegeId`) and its list of **majors** (`Majors`).
    - A student picks a major from the university's list (`Students.MajorId`, replacing the free-text major), and the major's college is the student's college.
    - A major may link to a challenge category (`Majors.CategoryId`); recommendations send that category's name to the AI, or the major's own name when there is no link.
    - Companies are unchanged: no lead, no colleges.
  - **Who manages what:**
    - Admins add and change organizations (`POST`, `PUT /api/organizations`), add any representative, and appoint the lead.
    - Admins replace the lead with `PUT /api/organizations/{id}/lead`; the old lead moves to a college named in the request, in the same transaction.
    - The lead adds and renames colleges (`/api/universities/{id}/colleges`) and adds college representatives (`POST /api/organizations/{id}/representatives`).
    - The lead moves college representatives (`PUT .../representatives/{repId}/college`) and disables or enables them (`PUT .../representatives/{repId}/active`).
    - Admins, the lead and a college's representatives add, rename and remove its majors (`/api/colleges/{id}/majors`). A major students have cannot be removed (409).
    - Anyone reads a university's colleges and majors. A student picks a major at registration (`majorId`) or later (`PUT /api/students/me/major`).
    - Representative accounts are created with an email, name and starting password, like Admin staff accounts.
  - **Support threads (changes D54 for universities):**
    - A university thread belongs to one college (`SupportThreads.CollegeId`), seen by that college's representatives and the lead, or is university-wide (no college), seen only by the lead. Every Admin sees every thread; a company's representatives see its threads.
    - A thread about a student goes to the student's college, or is university-wide when the student has no college. A college representative can only report their own college's students; any other email answers 404.
    - Otherwise a college representative opens in their own college or university-wide, and the lead opens university-wide or in any of the university's colleges. An Admin's thread follows the named representative's rules.
    - `PUT /api/support/threads/{id}/scope` moves a thread: a college's representatives can make it university-wide; the lead and Admins move it to any of the university's colleges.
    - Hub inbox groups follow the scope: `admins`, the company's group, the university's lead group, and each college's group.
    - When a thread moves, connections that can no longer see it leave its group.
    - When a representative is moved, made or replaced as lead, or disabled, their live connections change groups at once and get `AccessChanged`.
  - **Student list** (`GET /api/universities/{id}/students?collegeId=&search=`): read-only, with major, college and activity counts (teams, submissions, rewards, job offers), at most 500 by name. The lead and Admins see the whole university, optionally one college; a college representative sees only their college.
  - **Database rules:**
    - At most one lead per organization (partial unique index).
    - A lead has no college (check constraint).
    - College names are unique within a university and major names within a college, ignoring case (expression indexes); the API also keeps major names unique within the university.
    - Migration `UniversityColleges`. The free-text `Students.Major` column is dropped; it held no data.
- **Why:**
  - A whole university is too wide a scope for one group of representatives. Colleges narrow each representative's inbox and student list to the students they actually look after, and the lead still sees everything, so nothing gets stuck.
  - Taking the college from the major avoids storing it twice and keeps the student's own choice the single source.
  - Linking majors to challenge categories keeps recommendations working with the AI's category names.
  - Moving connections at once means a moved or disabled representative cannot keep reading threads they no longer handle.
- **Source:** Step 5, support threads review. The user asked: "every lead rep and sub rep for the certain college with the student problem can see the thread and reply but not all the organization reps, also there should be a lead rep and sub representative for each college within a university". The user then chose: one whole-university lead with each college's own representatives managing the college's majors; Admin appoints the lead, the lead adds the rest; a college's own threads stay in the college, and university-wide problems go to the lead only; companies unchanged; the major sets the college; the lead sees all of the university's threads; the opener picks the scope and the thread can be transferred.
- **Affects:** DATABASE_V2 (`Colleges`, `Majors`, `Representatives`, `Students`, `SupportThreads`), DOMAIN_MODEL_V2 (`College`, `Major`, `Representative`, `Student`, `SupportThread`), sequences 11 and 13, FUNCTION_DIAGRAM modules 2 and 10, USE_CASE_DIAGRAM (UC5, UC42, UC43, UC44, new UC46 and UC47), CHANGE_PLAN, D22, D23, D54. Migration `UniversityColleges`.
- **Changed by:** D56 (students pick their own major only once; after that representatives change it, across colleges by a transfer the receiving college accepts. A replaced lead is either moved to a college or removed); D64 (a university's challenges and evaluators belong to its colleges; college representatives manage their college's evaluators).
- **Details (as built):** `Organizations/OrganizationService.cs` and `CollegeService.cs`, `Support/SupportService.cs` (`OrganizationsTests`, `SupportTests`). Admins can add and rename colleges too, not only the lead.
- **Extended by D135 (31 Dec 2026):** the lead also answers the companies' requests to run a challenge with the university; the college representatives read them, and follow the teams of their college.

### D56. Major changes and transfers, the Admin-checked major of ID applicants, removing a replaced lead
- **Decision:**
  - **Who sets a student's major:**
    - A student picks their own major only once: at registration or later with `PUT /api/students/me/major`. When a major is already set, the call answers 409.
    - Students verified with a university ID card (D53) cannot pick it themselves (403). Their major is the one the Admin confirmed at review. If they have none, the lead or an Admin sets it.
    - After that, representatives change it with `PUT /api/universities/{id}/students/{email}/major` (`{ majorId }`):
      - The lead and Admins change it directly to any major of the university.
      - A college representative changes it directly only for their own college's students and only to another major of the same college. A major in another college answers 409 and points to a transfer.
    - A direct change cancels the student's pending transfer, if any.
  - **Transfers between colleges** (`/api/universities/{id}/major-transfers`):
    - `POST` (`{ studentEmail, toMajorId, note }`): a representative of the student's current college requests a move to a major of another college. The lead and Admins get 400, because they change majors directly. A student may have only one pending transfer (409).
    - `GET ?status=`: the lead and Admins see all of the university's transfers; a college representative sees those leaving or reaching their college. Pending transfers come first, then the newest.
    - `PUT {id}/accept` and `PUT {id}/decline` (`{ note }`): the receiving college's representatives, the lead or an Admin decide. Accepting changes the student's major. If the major changed since the request, the transfer is no longer needed: nothing is accepted, the transfer is closed as `Cancelled` with the note "No longer needed" and the call answers 200. (A direct change already closes the pending transfer, so this only covers a change made at the same moment.)
    - `PUT {id}/cancel` (`{ note }`): the requesting college's representatives, the lead or an Admin withdraw it.
    - A decided transfer cannot be decided again (409). A transfer of another college answers 404 to a college representative.
  - **The major of ID applicants (changes D53):**
    - The application may name a major of the picked university (`majorId`). It cannot be named with a typed new university (400), and it must belong to the picked university (404).
    - At review the Admin checks it against the ID image and may correct it (`majorId` in the review). A correction must be a major of the final university (404 otherwise). A rejection cannot carry a university or a major (400).
    - On approval the student gets the corrected major, or else the applied one if it belongs to the final university. When the Admin links another university, a major of the first one is dropped. *Changed by D67: it is matched by name at the linked university first.*
    - A partner-email student's first pick is trusted, because the email already proves the university.
  - **Replacing the lead (changes D55):** `PUT /api/organizations/{id}/lead` with a current lead needs exactly one of these (400 otherwise):
    - `formerLeadCollegeId`: the old lead becomes a representative of that college.
    - `removeFormerLead: true`: the old lead loses the lead role, gets no college and their account is disabled, in the same transaction. Their threads, messages and decisions stay, and their live connections are cut off as with any disabled account.
  - **Database:**
    - New table `MajorTransfers` (`StudentEmail`, `FromMajorId`, `ToMajorId`, `RequestedByEmail`, `Note`, `Status`, `DecidedByEmail`, `DecisionNote`, `CreatedAt`, `DecidedAt`), with status `Pending`, `Accepted`, `Declined` or `Cancelled`.
    - At most one pending transfer per student (partial unique index). The two majors must differ (check constraint). The email keys follow email changes (`ON UPDATE CASCADE`, D24).
    - `StudentVerifications.MajorId` is new.
    - A major used by students, transfers or applications cannot be deleted (409).
    - Migration `MajorTransfers`.
  - **Future work:**
    - Live hub connections (`SupportConnections`) and the application rate limits (D53) are kept in memory, per server instance. Running more than one server needs a shared store (for example Redis) and a SignalR backplane.
- **Why:**
  - The major decides the student's college, and with it who supports them and who sees them. So after the first pick it changes only through the people responsible. Within a college the representative already covers both majors. Across colleges both sides agree: the old college releases the student and the new college accepts them.
  - The lead and Admins cover both colleges, so a request to themselves would add a step for nothing.
  - An ID card shows the student's faculty or major, so the Admin who checks the card checks the major too. A partner email does not show the major, but the student is already proven to belong to the university.
  - A lead who leaves the university should not keep access. Disabling the account instead of deleting it keeps the history the threads and decisions point to.
- **Source:** Step 5, D55 review. The user said: "keeping a scenario that he quits from that uni he doesnt relocate but gets removed entirely". On major changes: "reps from the moved from college should move them and the rep from the other college should accept". The user then chose:
  - "Replace and disable".
  - "students pick their major only the first time, within the same college that college's representative changes it directly, across college: request then accept. the lead and admins, who cover both colleges can change it directly ... the first pick that the student done gets verified by his university id card so his major should be checked by admins".
  - "Only ID applicants are checked".
  - In-memory connection tracking: "list as future work".
  - Confirmed in review: an ID-verified student with no major (for example after typing a new university with no majors yet) gets it from the lead or an Admin ("yes confirm thats right"). A transfer whose student's major changed is not accepted: "if it changes just skip accepting as there is no need", closed quietly without an error.
- **Affects:**
  - DATABASE_V2 (`MajorTransfers`, `StudentVerifications`) and DOMAIN_MODEL_V2 (`MajorTransfer`, `StudentVerification`).
  - Sequences 9 and 13, FUNCTION_DIAGRAM modules 2 and 9, USE_CASE_DIAGRAM (UC5, UC31, UC47, new UC48).
  - CHANGE_PLAN, D53 and D55. Migration `MajorTransfers`.
- **Changed by:** D67 (majors are matched by name when the Admin links another university).
- **Details (as built):** `Organizations/MajorTransferService.cs`, `CollegeService.SetStudentMajorAsync`, `OrganizationService.AppointLeadAsync` (`OrganizationsTests`, `VerificationTests`).

### D57. Oversize ID uploads get a clear error the applicant can act on
- **Decision:**
  - The ID image limit stays 5 MB (D53), but the application endpoint now reads requests up to **25 MB** (`VerificationLimits.MaxRequestBytes`) before refusing them. Before, the hard limit was 5 MB plus 64 KB.
  - A photo between 5 MB and 25 MB is read in full and refused with 400: "The ID image must be at most 5 MB. Make it smaller (crop it or lower the photo quality) and upload it again."
  - A request over 25 MB is refused with 413 and a ProblemDetails title telling the applicant to make the image smaller and upload it again (`Common/TooLargeRequests`), instead of the framework's raw form-reading error. Other invalid requests keep the default answer.
  - Uploads are buffered to disk past 64 KB, so the higher ceiling does not hold large photos in memory.
  - The frontend should also check the file size before uploading, so the applicant does not wait for a large upload that will be refused.
- **Why:** with the old hard limit, a normal phone photo (8 MB or more) was cut off in the middle of the upload, and the client often saw only a dropped connection. The applicant got no message and did not know what to fix. 25 MB covers photos from current phones, including 48 MP cameras.
- **Source:** Step 5, D56 review. The user said: "it should not crash recheck it should return the error to the user to act and reupload not crash". The user then chose a 25 MB ceiling.
- **Affects:** sequence 9, FUNCTION_DIAGRAM module 9 (F91), USE_CASE_DIAGRAM UC30, CHANGE_PLAN, D53. No database change.
- **Details (as built):** `VerificationLimits.MaxRequestBytes`, `Common/TooLargeRequests.cs` (`VerificationTests`). Since 28 Dec 2026 the registration page checks the size and the type of the picture before it sends it (D98).

### D58. The text AI service: multilingual-e5-base behind FastAPI, vectors kept by the service and re-synced
- **Decision:**
  - **Where and how:** `ai/text-service` in this repository, a Python FastAPI service on `intfloat/multilingual-e5-base` (sentence-transformers, CPU), following `TalentBridge AI Model.docx`. Run with `uvicorn app.main:app --port 8765`; the backend's `Ai:BaseUrl` points to it. The first run downloads the model (about 1.1 GB).
  - **`/classify`:**
    - **Comparison:** the challenge's text is an E5 "query" compared against a "passage" for each category. The query is the full text (title, description, goals, objectives, deliverables, skills) weighted 0.6, plus the "work" text (title, deliverables, skills) weighted 0.4. Each category's passage is its name and a short English and Arabic description (`app/categories.json`).
    - **Unclear:** E5 similarities sit in a narrow band (about 0.78–0.86), so a category is judged by how far it stands above the others (z-score). The challenge is `unclear` when the best category's z-score is below 2.0. With fewer than 5 categories, the test is the best similarity being below 0.80.
    - **Answer:** the best category plus up to two runners-up with a z-score of 1.8 or more, each with its similarity, so at most three categories, as the AI model design says ("top 2 or 3"). When the challenge is unclear, the top three are still returned as suggestions.
    - **Category names:** the backend now also sends `categories[]`, the current category names (D34), so categories Admins add are classified by their name.
  - **`/quality`:** the template rules stay in the backend (D37). The service adds:
    - **Copies:** a stored challenge at least `TEXT_AI_DUPLICATE_AT` (0.95) similar → `low_effort`. *Changed by D60: only the same organization's challenges that are open now block; matches with other organizations become an Admin note.*
    - **Filler:** placeholder text (lorem ipsum, keyboard mashing), long runs of one character, or a description of 40+ words with under 35% distinct words → `low_effort`.
    - **Vagueness:** this gives a `warning`, which does not block (D16), in two cases:
      - the description is far from its title (below `TEXT_AI_VAGUE_BELOW`, 0.83);
      - the deliverables are far from the description (below `TEXT_AI_DELIVERABLES_BELOW`, 0.75).
  - **`/recommend`:** the student's major, skills and past categories as a "query"; each candidate's stored vector by cosine similarity, plus a bonus when the challenge's categories include the student's major (0.15) or a past category (0.05). Candidates without a stored vector come after the ranked ones, in the backend's order.
  - **Vectors:** the service stores each challenge's "passage" vector and its closest categories in a SQLite file (`ai/text-service/data/vectors.db`, not committed) whenever it classifies or checks a challenge; an edit replaces them.
  - **Re-sync:** new endpoints `POST /index/missing` (`{ challengeIds[] }` → `{ missing[] }`) and `POST /index` (`{ challenges[] }`, at most 200 → `{ indexed }`). The backend's `AiIndexSyncWorker` runs 30 seconds after startup and every 6 hours (`Ai:IndexSyncInterval`, `Ai:IndexSyncStartupDelay`): it asks which published (Open or Closed) challenges the service is missing and sends their text in batches of 50. Admins can run it at once with `POST /api/ai/index-sync` (503 when the service is unreachable).
  - **Calibration (17 Dec 2026):** thresholds are environment variables, set with 17 realistic English and Arabic challenges across 14 fields and the bad cases (unclear, vague, off-topic, filler, copied, related-but-different):
    - The right field comes first for 14 of 17 challenges and is in the top three for 15 of 17.
    - Clear and unclear challenges separate cleanly: clear z ≥ 2.14, unclear z ≤ 1.89.
    - A near copy scores 0.997; related challenges score at most 0.92.
    - A vague title scores 0.817 and an off-topic one 0.757, against 0.850 and up for good challenges.
    - Description-to-deliverables similarity does not separate good from bad (both go down to 0.771), so that check only warns on extreme cases.
    - **Known weakness:** software for one sector (a clinic booking app) can be classified under that sector. The poster's organization or an Admin corrects categories with `PUT /api/challenges/{id}/categories`.
    - The trained classifier of the AI model design waits for labelled real challenges. Re-check these values once real challenges exist.
- **Why:** the AI pipeline design names this model and service shape. One multilingual model covers Arabic and English challenges. Keeping vectors in the service follows D38 and keeps the backend's schema unchanged; the re-sync means a reinstalled service is complete again within minutes instead of under-recommending older challenges until they are edited.
- **Source:** Step 5, before API tests. The user said: "before moving to the testing step we should integrate the ai models", then chose: build them here, Python FastAPI, "Store in SQLite + backend re-sync".
- **Affects:** D34, D38 (contract additions), CHANGE_PLAN, sequences 3 and 8, FUNCTION_DIAGRAM module 8. No database change.
- **Changed by:** D60 (which copies block, and the contract additions).
- **Details (as built):** `ai/text-service` with 18 tests of its own; `Ai/AiIndexSync.cs` (service and worker) in the backend.

### D59. The ID verification AI service: Community Forensics multi-crop ensemble with deterministic checks
- **Decision:**
  - **Where and how:** `ai/id-service`, a Python FastAPI service on CPU. Run with `uvicorn app.main:app --port 8766`; the backend's `IdVerificationAi:BaseUrl` points to it. `POST /verify-id` takes the image and now also the applicant's `fullName` and `universityName` (the listed university's name or the typed one), and answers `{ suspicious, score, reasons[], cropScores }`.
  - **Detector:** `OwensLab/commfor-model-384` (Community Forensics, MIT licence), a ViT-Small/16 at 384x384 giving the probability that an image is AI-generated. Its weights are loaded into the same timm architecture; the authors' training code is not copied. It runs on three 384x384 crops:
    1. the face or portrait at native resolution (OpenCV's YuNet face detector; its 230 KB MIT-licensed model ships with the service, since OpenCV 5 no longer includes the older Haar cascades), for generated portraits and face swaps;
    2. the densest text area (name, birth date, number) at 1:1 pixel scale, found from the OCR boxes, for font edges and guilloche patterns;
    3. the whole card resized to 384x384, for global lighting and layout.
    An image under 384 pixels on a side is enlarged first, with a note.
  - **Deterministic checks**, each adding a reason:
    - **MRZ** (ICAO 9303, TD1, TD2, TD3): every check digit is recomputed; a mismatch is hard when the OCR was confident, otherwise context.
    - **Barcodes, QR and PDF417** (zxing-cpp): a number that differs from the number printed on the card, or a name that differs from the applicant's, is hard; a QR link is reported with its host so the Admin can open it.
    - **Name and university** (EasyOCR, English and Arabic): the applicant's name missing from a well-read card in the same script is hard; a name typed in another script than the card's is reported as not checked; a missing university name is context. *Changed by D116: a university's name may be in both languages.*
    - **Metadata:** editing software or an AI generator in EXIF, AI generator settings in PNG text, an IPTC "trained algorithmic media" source type, and C2PA content credentials naming AI or editing tools are hard; a photo without camera data is context.
    - **Screen replay:** a strong moire peak in the frequency spectrum together with screen glare is hard; moire alone is context; glare alone is not reported, because white card areas, paper and flash on a laminated card all look like it.
  - **Combining:** `score` is the highest crop probability. `suspicious` is true when the score reaches `ID_AI_THRESHOLD` (0.5) or any hard finding fired. Reasons list hard findings first, then crops over the threshold, then context. The applicant's name is never logged.
  - **The backend** sends `fullName` and `universityName` with the image and waits up to 30 seconds (`IdVerificationAi:TimeoutSeconds`, was 15), because reading the card's text is the slow part on a CPU. OCR runs on a copy no larger than 1024 pixels (`ID_AI_OCR_MAX_SIDE`): on the development PC (4 threads, little free memory) a full card took 16 seconds instead of 25–29 at 1600 pixels, and every field was still read; an image with no text takes 2–4 seconds. It still never rejects on its own: an Admin always decides (D9, D53).
  - **Thresholds** (detector, moire, glare) are starting values in environment variables.
    - **First check (17 Dec 2026):** unedited real photos and a mock student card scored 0.000–0.009, far below 0.5. A card whose name did not match the applicant was flagged by the hard name check. A real C2PA sample's credentials were read and reported as context.
    - **Still needed:** calibrating the thresholds with real, consented student ID images and known AI-made or edited ones is future work.
- **Why:** a single downscaled pass over the whole card loses the pixel detail where generated faces and edited text show, and a global real-or-fake classifier is confused when only the birth date was changed or a real card is photographed from a screen. The crops keep detail; the deterministic checks catch partial edits and replays the model cannot. Hard findings flag the image even with a low model score, because an Admin should look at it.
- **Source:** Step 5, before API tests. The user specified the design: commfor-model-384 as a multi-crop ensemble (face at native 384, a text patch over the name, birth date and number at 1:1, the full card resized) paired with MRZ check digits, PDF417 and QR cross-checks, EXIF and C2PA inspection and a moire and glare check. The user then chose: EasyOCR with the applicant's data sent; score is the highest crop plus hard flags.
- **Affects:** D9, D53 (contract additions, timeout), sequence 9, FUNCTION_DIAGRAM modules 8 and 9, CHANGE_PLAN. No database change.
- **Details (as built):** `ai/id-service` with 38 tests of its own; `Ai/IdVerificationAi.cs` in the backend. The model download at startup has a 60-second socket timeout since the Docker test (D78). In Docker the service downloads nothing since D111.

### D60. Copy check: only the same organization's open challenges block; matches across organizations are an Admin note
- **Decision:**
  - **What blocks:** a challenge is blocked as a copy (similarity ≥ `TEXT_AI_DUPLICATE_AT`, 0.95) only if it nearly matches another challenge of the **same organization** that is **currently `Open`**. The organization's `Closed` and `Archived` challenges don't count, so re-running last semester's challenge is allowed. Its `Draft`, `PendingReview` and `Blocked` challenges don't count either, so a fixed version of a blocked challenge passes, whether it is edited or posted again. A challenge is never compared with itself.
  - **Across organizations:** a near match with another organization's challenge never blocks. It becomes a note for Admins ("Nearly identical to challenge {id} of another organization.").
  - **Contract (D38, D58):**
    - `ChallengeText` gains `organizationId`, kept by the service with the vector (also for `/classify` and `/index`).
    - `/quality` also gets `openChallengeIds`: the same organization's other challenges that are `Open` now. The backend knows the status; the service does not.
    - `/quality` answers `adminNotes[]` besides `reasons[]`.
    - The service's SQLite file gets an `organization_id` column, added on first start to older files. The re-sync sends the organization too.
  - **Admin notes are stored apart:** new nullable column `Challenges.AdminNotes` (migration `ChallengeAdminNotes`), written by `Challenge.Open` and `Challenge.Block` with each check. `ModerationInfo.AdminNotes` is shown to Admins only. The posting organization still sees its score and reasons (D36), but not the notes, because a note reveals that another organization has a near-identical challenge, which may target only one university.
- **Why:** in testing, a company whose challenge was blocked for a too-short description posted a fixed version, and it was blocked as a copy of its own rejected draft. Re-running a challenge is normal for companies. Different organizations can honestly post similar challenges, so a cross-organization match is something for Admins to look at, not a reason to block.
- **Source:** Step 5, the end-to-end check of the text AI. The user said: "Copies across organizations are allowed. Only the same organization is checked: a new challenge is blocked as a copy (>= 0.95) only if it nearly matches another challenge of the same organization that is currently Open. Closed and Archived challenges don't count, so re-running last semester's challenge is allowed. Draft and Blocked challenges don't count, and a challenge is never compared against itself, so editing and resubmitting a blocked challenge works. If a challenge nearly matches another organization's challenge, don't block it; just add a non-blocking note for admins. The backend sends the organization id and challenge id with the text."
- **Affects:** D36 (who sees moderation details), D38 and D58 (contract), DATABASE_V2 and DOMAIN_MODEL_V2 (`Challenges.AdminNotes`), sequences 3 and 10, FUNCTION_DIAGRAM module 8, CHANGE_PLAN.
- **Changed by:** D65 (at a university, only the same college's open challenges can block).
- **Details (as built):** `ChallengeService` sends the open challenge ids; the text service applies the threshold (`ChallengesTests`).
- **Changed by D135 (31 Dec 2026):** challenges that wait for a university count as open for the copy check, so that one text is not sent to several universities at once. Declined and withdrawn ones do not count, so the company can post a corrected one.

### D61. API tests in the repository against a separate local test database; Swagger UI in development only
- **Decision:**
  - **Tests:** a new xUnit project, `backend.Tests`, runs the API in memory over its real HTTP pipeline (`WebApplicationFactory`) against a separate local PostgreSQL database, `talentbridge_test`. The project creates and migrates that database and clears its data between tests, so the development database is never touched. The connection comes from the backend's user secrets with only the database name changed.
  - **Scope:** every lost smoke suite is rebuilt as integration tests, module by module: authentication, challenges, teams and submissions, evaluations, rewards and job offers, student verification, and support with organizations and colleges, including the live hub checks. The two AI services are replaced by in-process fakes whose answers each test sets, so outages and every AI outcome can be tested.
  - **Swagger:** Swagger UI over the built-in OpenAPI document, with XML comments, a JWT "Authorize" button and example bodies, served in Development only.
  - **CI:** none for now. Tests run locally with `dotnet test` and `pytest`.
- **Why:** the smoke scripts lived outside the repository and were lost when the scratch folder was cleared. Tests in the repository can be re-run after every change. A real PostgreSQL keeps the constraints, row locks and cascading updates under test, which an in-memory provider would skip. Keeping the API description out of production does not reveal its full surface.
- **Source:** Step 5, before writing the tests. The user chose: "Separate local test DB", "Port all smoke suites", "Swagger UI, dev only", "Local only for now".
- **Changed by:** D80 (the tests also run on GitHub Actions on every push), D112 (every endpoint has a summary and every request body an example).
- **Done:** 17 Dec 2026. 89 tests pass: eight suites and a check that the API documents stay out of production. The live hub is tested over WebSockets with the token in the query string, as browsers use it. Swagger UI uses `Swashbuckle.AspNetCore.SwaggerUI` over the built-in document; Swagger UI and the OpenAPI document are only mapped in Development.
- **Affects:** CHANGE_PLAN, PROJECT_PLAN. No database change.

### D62. Admins edit, close and re-categorize any challenge without the checks, but do not post
- **Decision:**
  - **Edit:** Admins edit any challenge with `PUT /api/challenges/{id}`, including a `Closed` or `Archived` one (the posting organization gets 409 there). The request is validated as usual (400s, a changed deadline must be in the future).
  - **No checks:** an Admin's edit runs neither the template rules nor the AI checks. `Challenge.EditByAdmin(adminId)` records the Admin in `ModeratedByAdminId` and `ModeratedAt`. A `Draft`, `PendingReview`, `Blocked` or `Open` challenge becomes `Open`; a `Closed` or `Archived` one keeps its status. The last check's score and reasons are kept as they were, as with an unblock.
  - **AI index:** after an Admin edit the backend sends the new text to the text AI (`POST /index`), so recommendations and the copy check use it. If the service is down this is only logged; the vector then keeps the old text until the next edit.
  - **Close and categories:** Admins close any challenge (`POST /api/challenges/{id}/close`; 409 if already closed or archived) and set the categories of any challenge (`PUT /api/challenges/{id}/categories`), also a closed one.
  - **Posting:** Admins still do not post (403). A challenge always belongs to an organization, and the Admin has none.
- **Why:** Admins are TalentBridge staff and super users. They need to fix a challenge directly (a wrong deadline, a typo, wrong categories) instead of asking the organization, also after it closed. Running the checks on their own edit could block a challenge an Admin just fixed.
- **Source:** Step 5, review of the challenges test suite. The user said: "admins are super users they should be able to post ;/ edit posts if nessesary", then chose: "Edit only, no posting", "Skip checks, open it", and close any challenge, set categories and edit closed challenges too.
- **Changes:** D16 and D36 (Admins also edit), D41 (Admin edits skip the template rules), UC8 (Admin added). No database change.
- **Affects:** CHANGE_PLAN, DATABASE_V2, DOMAIN_MODEL_V2, FUNCTION_DIAGRAM, SEQUENCE_DIAGRAMS flow 10, USE_CASE_DIAGRAM.
- **Details (as built):** `Challenge.EditByAdmin`, `ChallengeService.UpdateAsync` (`ChallengesTests`).
- **Changed by D135 (31 Dec 2026):** an Admin's edit does not skip the university's answer. For an Admin too, a company's challenge can go to other students only before its first team exists.

### D63. Evaluator accounts: Admins, a company's representatives and a university's lead add, disable and enable them
- **Decision:**
  - **Add:** `POST /api/organizations/{id}/evaluators` (`email`, `password`, `name`) creates an `Evaluator` account (role `Evaluator`) in the organization: 201, 409 if the email is registered, 400 for a blank name or a weak password.
  - **Disable and enable:** `PUT /api/organizations/{id}/evaluators/{evaluatorId}/active` (`isActive`). Disabling takes effect at once, as for every account (D30).
  - **Who:** Admins for any organization; any representative of a company for their own company (companies have no lead); for a university, only its lead, as with college representatives (D55). A college representative gets 403, a representative of another organization 404.
  - **List:** `GET /api/organizations/{id}` (Admins, the organization's representatives) now includes the organization's evaluators with their active state.
  - Renaming an evaluator is not included.
- **Why:** UC6 and the representative console (UC33) say representatives manage their organization's evaluators, but no endpoint created evaluators; every review, evaluation, winner, reward and evaluator's job offer needs one. Found while writing the evaluations test suite.
- **Source:** Step 5, before the evaluations suite. The user chose: "Add evaluator API now".
- **Affects:** UC6, UC33, FUNCTION_DIAGRAM module 2, CHANGE_PLAN. No database change.
- **Changed by:** D64 (a university's evaluators belong to a college and are managed by its representatives; the lead only for a college without one; evaluators can be renamed).
- **Details (as built):** `OrganizationService.AddEvaluatorAsync` and `SetEvaluatorActiveAsync` (`EvaluationsTests`).

### D64. A university's challenges and evaluators belong to its colleges; college representatives manage their evaluators, who can be renamed
- **Decision:**
  - **Challenges:** every challenge a university posts belongs to one of its colleges (new nullable `Challenges.CollegeId`, null for company challenges).
    - College representatives and college evaluators post for their own college; `collegeId` in the request may be left empty, and another college is refused (400).
    - The lead chooses the college (`collegeId`, required); it must be one of the university's colleges (400).
    - On edit, a college member keeps the college; the lead and Admins may move the challenge to another college of the university.
    - A company challenge with a `collegeId` is refused (400). `ChallengeResponse` shows the `college`.
  - **Who manages and reviews a university's challenge:** that college's representatives and evaluators, the university's lead, and Admins. This covers editing, closing and categories, the check's details, the submission list and score summaries, the evaluations list, and reviewing, evaluating, rejecting and selecting the winner, which stay with evaluators: the college's evaluators only. Other colleges' representatives and evaluators still see the challenge where its visibility allows (D36), without the check's details, and get 403 or 404 for the rest. Company challenges are unchanged.
  - **Evaluators:** a university's evaluators belong to one college (new nullable `Evaluators.CollegeId`, null for company evaluators). They are added, renamed, disabled and enabled by:
    - Admins (any; for a university they name the college);
    - a company's representatives, for the company's evaluators;
    - a college's representatives, for their college (the college may be left empty);
    - the lead, only for a college that has no active representative. Once the college has one, the lead gets 403. If the college's representatives are all disabled, the lead takes over again.
  - **Rename:** `PUT /api/organizations/{id}/evaluators/{evaluatorId}` (`name`), by the same people. The organization detail lists evaluators with their college.
  - **Database:** migration `CollegeScopedChallengesAndEvaluators` (two nullable foreign keys to `Colleges`, restrict on delete).
- **Why:** college representatives are the direct managers of their college's evaluators, and a college's evaluators work on that college's challenges. The lead oversees the university (D55) but does not run a college's people while it has its own representative.
- **Source:** Step 5, review of the evaluator API. The user said: "lead doesnt have control over evalutors unless there isnt a collage reps. , collage reps are the direct managers to thier evaluators as for every collage a rep can add evluator withi his collag chanllenges scope and evaluators are like users so they can be renamed", then chose: "Every uni challenge in a college", "Only if that college has no rep", rename by "Their manager and Admins".
- **Changes:** D48 (university challenges are reviewed by their college's evaluators), D55, D63.
- **Affects:** DATABASE_V2 (`Challenges`, `Evaluators`, relationships), DOMAIN_MODEL_V2 (`Challenge`, `Evaluator`, `College`), FUNCTION_DIAGRAM, sequences 3 and 6, UC6, CHANGE_PLAN.
- **Details (as built):** `ChallengeService`, `EvaluationService`, `OrganizationService`; migration `CollegeScopedChallengesAndEvaluators` (`CollegeScopeTests`).
- **Extended by D135 (31 Dec 2026):** a company's challenge has no college. When the university follows it, a college representative sees the teams whose leader studies in the college.

### D65. At a university, the copy check blocks only within the same college
- **Decision:** for a university's challenge, `openChallengeIds` sent to `/quality` (D60) holds only the other `Open` challenges of the **same college**, so a near copy blocks only within the college. Colleges of one university may post near-identical challenges. Company challenges are unchanged: all of the company's open challenges count. The challenge itself is still never compared, and a challenge the lead moves to another college is compared with that college's challenges on the next check.
- **Admin notes:** a near match with another college of the same university adds no Admin note. The service's note (D60) is only for other organizations, and the AI service does not change.
- **Why:** each college runs its own challenges (D64); two colleges can honestly offer the same kind of project to their students.
- **Source:** Step 5, review of D64. The user said: "make it that within a uni also between collages copies are not blocked between collages , but blocked within the same collage".
- **Changes:** D60. No database or AI service change.
- **Affects:** FUNCTION_DIAGRAM, sequence 3, CHANGE_PLAN.
- **Details (as built):** `ChallengeService`, where it collects the open challenge ids (`CollegeScopeTests`).

### D66. Representation requests are decided by the lead or the college of the team leader's major
- **Decision:** a team's request to represent its university (D47) is listed, opened and approved or declined only by:
  - the university's lead representative, for every request;
  - the representatives of the college that the team leader's major belongs to, at the time they look.
  A leader without a major yet is handled by the lead only. Other college representatives get no such requests in `GET /api/representation-requests` and 404 for the team and the decision.
- **Why:** colleges manage their own students, challenges and evaluators (D55, D64); a representative of an unrelated college should not speak for another college's students.
- **Source:** Step 5, teams suite review. The user said: "yes limit to the lead repesentaitive and the college represintative".
- **Changes:** D47. No database change.
- **Affects:** DATABASE_V2 (team notes), DOMAIN_MODEL_V2, sequence 4, CHANGE_PLAN.
- **Details (as built):** `TeamService.RepresentationRequestsFor` (`TeamsTests`).
- **Extended by D135 (31 Dec 2026):** the same rule, the college of the leader's major, says which teams of a collaboration a college representative sees.

### D67. On approval, a major of another university is matched by name at the linked university
- **Decision:** each university keeps its own majors, so two universities' "Biology" are different rows. When an Admin approves an ID application and the major (the applicant's pick, or one the Admin gives) is not one of the final university's:
  - the final university's major with the same name, ignoring case, is used (major names are unique within a university);
  - if it has none: a major the Admin gave is refused (404, "This university has no major named …"); the applicant's own pick is dropped, as before, and the student picks a major later.
  A major of the final university is used as it is.
- **Why:** universities teach the same majors. When the Admin links a different university than the one the applicant picked (for example to avoid a duplicate), the major on the ID card is still right and should carry over instead of failing or being lost.
- **Source:** Step 5, verification suite review. The user said: "unis can have the asme majors so how does this work ? it shold not get 404 if there is a major the same".
- **Changes:** D56. No database change.
- **Affects:** sequence 9, CHANGE_PLAN.
- **Details (as built):** `VerificationService.MatchMajorAsync` (`VerificationTests`).
- **Corrected by the user (29 Dec 2026):** "the student picks a major later" above is wrong. D56 stands: a student verified by ID card cannot pick a major (403 from `PUT /api/students/me/major`); the university's lead or an Admin sets it. The code always did this, so nothing changed in it.

### D68. Student and applicant names collapse repeated spaces
- **Decision:** a registering student's full name and an ID applicant's full name are trimmed and repeated spaces are collapsed ("  Hala   Nasser " becomes "Hala Nasser"), as organization, college, major, representative and evaluator names already are. The cleaned name is stored and sent to the ID verification AI for the comparison with the card (D59).
- **Why:** consistent names, and the AI's name check compares words, so stray spaces should not matter.
- **Source:** Step 5, verification suite review. Asked whether student and applicant names should collapse repeated spaces like the others, the user said: "the answer is yes".
- **Affects:** CHANGE_PLAN. No database change; existing names are unchanged.
- **Details (as built):** `AuthService` and `VerificationService.NormalizeName` (`VerificationTests`).

### D69. CORS from configuration, explicit origins only
- **Decision:** the backend allows cross-origin calls only from the origins listed in `Cors:AllowedOrigins` (full origins such as `https://app.talentbridge.example`; no wildcard, no pattern). The policy allows any method and header and `AllowCredentials`, which the SignalR client needs for `/hubs/support`, and it applies to the REST API and the hub alike. With no origin configured, no cross-origin call is allowed. Development settings list the frontend's local addresses (`https://localhost:7197`, `http://localhost:5049`). A wildcard or an entry that is not an absolute `http`/`https` origin stops the startup with a clear message.
- **Why:** the Blazor client is served from its own origin. Credentials with a wildcard origin are refused by browsers and would open the API to any site, so the list is explicit and comes from configuration per environment.
- **Source:** Step 6, backend completion pass (item 1).
- **Affects:** CHANGE_PLAN, `backend/Readme.md`. No database change.
- **Details (as built):** `Common/CorsSetup.cs` (`CorsTests`). The Blazor Server frontend does not need it: its server calls the API, not the browser (D88).

### D70. Rate limits on login, refresh and registration
- **Decision:** fixed-window limits, each answering 429 with a ProblemDetails title in plain language, like the ID application limit (D53):
  - **Login:** per IP 60 per minute, and per email 10 per 15 minutes (counted for every attempt on that email, so guessing one account's password is slow even from many addresses).
  - **Registration:** per IP 30 per 15 minutes, and per email 5 per 15 minutes.
  - **Refresh:** per IP 120 per minute. The request carries no email, so there is no per-email limit; a stolen or reused refresh token is already handled by rotation and reuse detection (D29).
  All numbers are configuration (`RateLimits:*`). The per-IP limits are wide because a campus network shares one address. The tests run with high limits and lower them only in the tests of the limits.
- **Why:** login and registration are anonymous and are the first targets of password guessing and account flooding; the limits slow them down without blocking a classroom signing in at once.
- **Trade-off:** someone who knows a user's email can make their logins wait up to 15 minutes. That is accepted, and the message says when to try again.
- **Source:** Step 6, backend completion pass (item 2).
- **Changed by:** D82 (login counts failures per email and address, with a slowdown instead of a block per email; registration per IP 100, with trusted networks; bounded counters).
- **Affects:** CHANGE_PLAN, sequence 1 and 2 notes. No database change.
- **Details (as built):** `Auth/AuthRateLimits.cs` (`AuthRateLimitTests`), with the numbers and counters of D82.

### D71. Forwarded headers from known proxies only
- **Decision:** `UseForwardedHeaders` (X-Forwarded-For and X-Forwarded-Proto) runs first in the pipeline, before HTTPS redirection, HSTS and the rate limiter, so the limits see the client's address and the app sees the original scheme. Only proxies listed in `ForwardedHeaders:KnownProxies` (addresses) and `ForwardedHeaders:KnownNetworks` (CIDR ranges) are trusted; with none configured the headers are ignored.
  - **Details:** the framework's default trust in loopback (127.0.0.1, ::1) is removed. With both lists empty, ASP.NET Core would trust the headers from any sender, so nothing is applied then. Only the last `ForwardedHeaders:ForwardLimit` hops are read (default 1, the address the proxy itself added), so addresses a client writes into X-Forwarded-For are not believed. A wrong entry stops the startup. The per-IP limits and the login pair key (D82) all read the resulting client address.
- **Why:** behind a reverse proxy every request would otherwise come from the proxy's address, so the per-IP limits would treat all users as one. Trusting the headers from anyone would let a client pick its own address and escape the limits.
- **Source:** Step 6, backend completion pass (item 3).
- **Affects:** CHANGE_PLAN, `backend/Readme.md`. No database change.
- **Details (as built):** `Common/ForwardedHeadersSetup.cs` (`ForwardedHeadersTests`). `backend/Readme.md`, "Reverse proxy", has the settings for nginx, Docker Compose, Cloudflare and the frontend server (D88).

### D72. Unexpected errors answer ProblemDetails with a trace id
- **Decision:** `AddProblemDetails` and `UseExceptionHandler` in every environment except Development, which keeps the developer exception page. An unhandled exception answers 500 with a ProblemDetails body (`title` "Something went wrong on our side. Try again later.", `traceId`), never a stack trace or exception message; the exception is logged with the same trace id (its message redacted, see D73). Error status codes without a body (for example 401 and 403 from authorization) also get a ProblemDetails body with the trace id. Business errors keep their ServiceResult answers (Section 4.3 of the chapter).
- **Why:** clients get one error format, users and support can quote the trace id, and internal details stay in the logs.
- **Source:** Step 6, backend completion pass (item 4).
- **Affects:** CHANGE_PLAN. No database change.
- **Changed by:** D73. The logged exception's message (and those of its inner exceptions) is redacted before it is written; the type, trace id and stack frames stay.
- **Details (as built):** `Common/ErrorHandling.cs` (`ErrorHandlingTests`).
- **Changed by D100 (29 Dec 2026):** a 503 keeps its own title, because the student has to know that the email could not be sent. The other 5xx answers stay as decided.

### D73. Tokens, ID data and file paths are kept out of the logs
- **Decision:**
  - The query string's `access_token` (sent by SignalR clients, D54) is replaced with `***` wherever ASP.NET Core logs a request URL. The hosting request logs stay at Warning in every environment as a second guard.
  - The backend's own log messages never contain an access or refresh token, a password, an applicant's or student's name, an ID image key or file path. The storage startup message no longer prints the storage folder. A test scans the logs of a full ID application, review and support hub session for these values.
  - Exception text in the D72 error log is redacted too: the handler logs the exception type, the trace id and the stack frames, and the message of the exception and of every inner exception with emails, file paths, tokens (JWTs, bearer values, `access_token`/`refresh_token`/`password` values) and long random strings replaced by `[redacted]`. Names cannot be found reliably in free text, so they are kept out at the source: the backend's own exceptions never put a name or other personal value in their message, and the database driver's error detail (which can echo row values) stays off (`Include Error Detail` is never set). A test throws an exception holding an email, a file path and tokens and checks that none of them reaches the log.
  - The AI services do not log request bodies, names or image data (D59); this is re-checked.
- **Why:** logs are copied, shared and kept longer than the data itself; tokens in logs can be replayed, and ID data must leave the system after 30 days (D53).
- **Source:** Step 6, backend completion pass (item 5). The exception text rule was added by the user after item 4.
- **Affects:** CHANGE_PLAN, `backend/Readme.md`. No database change.
- **Details (as built):**
  - One mechanism covers every log entry: the app's logger factory is wrapped (`backend/Common/LogRedaction.cs`), so the backend's own messages, the framework's request logs and every logged exception are redacted before any log provider sees them, in every environment and at every log level. The marker is `[redacted]` everywhere, including for `access_token` (instead of `***`).
  - Redacted: values named `access_token`, `refresh_token`, `token`, `password`, `secret` or `api_key` (in URLs, JSON and messages), bearer values, JWTs, emails, Windows and UNC paths, absolute paths under the usual Linux roots (`/app`, `/data`, `/home`, `/tmp`, `/var` and others), stored ID image keys, and random values of 40 or more characters mixing upper case, lower case and digits. Kept: request paths such as `/api/challenges/3`, GUIDs, trace ids, numbers and dates, so a log still says what failed.
  - Exceptions are written with their type names, their stack frames (from the code, not the data) and every message redacted, inner exceptions included.
  - Every pattern is source-generated with a 100 ms match timeout. If one runs out of time, the whole text it was checking (the message, a structured value or an exception message) is written as `[redacted]`, never as it was. The patterns have no nested repetition and run in about linear time, so only very long text reaches the limit (about 1 MB without matches here). The timeout applies to each matching step, so text packed with real matches is still redacted match by match. Redaction runs only for entries whose level is enabled: below it, the message is never formatted and the exception never read.
  - Tests for these: an 8 MB crafted text with a password at its start is redacted whole, directly and through a logger, in well under the 5 s limit; and entries below the enabled level are neither formatted nor redacted.
  - The team errors that name an email (`… is already a member of this team.`) are answers to the user who typed that email and are never logged; if one ever reached the log, the email would be redacted.
  - The tests: the rules on sample text; an exception holding an email, a file path, a JWT and a refresh token; and a scan of every log entry at the Trace level during an ID application, its review, sign-ins, a refresh and a support hub session with the token in the query string. With the redaction turned off, both tests fail.
  - The AI services were re-checked: they log no request bodies, names or image data, only model loading, the ID check's score and failures.

### D74. HSTS outside Development; AllowedHosts set in production
- **Decision:** `UseHsts` outside Development (default one-year max-age, only sent over HTTPS), after the exception handler and before HTTPS redirection. `AllowedHosts` stays `*` in `appsettings.json` for development; production must set it to the public host names (for example `AllowedHosts=api.talentbridge.example`), as documented in `backend/Readme.md`.
- **Why:** HSTS keeps browsers on HTTPS after their first visit; a host list stops requests that name other hosts (host header attacks). Development uses plain localhost, where HSTS would get in the way.
- **Source:** Step 6, backend completion pass (item 6).
- **Affects:** CHANGE_PLAN, `backend/Readme.md`. No database change.
- **Details (as built):** ASP.NET Core's own default max-age is 30 days, so the year is set explicitly (`max-age=31536000`); `includeSubDomains` and `preload` are not sent, since other subdomains may not serve HTTPS yet. HSTS is never sent to `localhost`, and behind a proxy only when `X-Forwarded-Proto: https` comes from a known proxy (D71). The host check uses the request's own Host header; `X-Forwarded-Host` is not read (D71 forwards only the address and scheme), so the proxy must pass the original Host through (nginx: `proxy_set_header Host $host;`). Tests check the header through a known proxy, its absence over HTTP, from an unknown sender and for localhost, and that a host not listed in `AllowedHosts` gets 400.
- **Max-age setting (added by the user):** the max-age is `Hsts:MaxAgeDays` (default 365); a value below 1 or not a number stops the startup. The first deployment uses 7 days, raised to 365 after HTTPS has been stable for a few weeks, because browsers keep a max-age and a broken HTTPS setup would lock users out until it runs out. The API's header covers only the API's host: the frontend's domain needs its own HSTS header from the proxy or web server that serves it. Documented in `backend/Readme.md`; tests check a 7-day setting and that wrong values stop the startup.
- **Extended by D99 (29 Dec 2026):** the website sends its own HSTS header, with the same setting `Hsts:MaxAgeDays` (365 by default, 7 in `docker-compose.yml`), so the proxy adds none.

### D75. Production configuration through environment variables
- **Decision:** outside development every secret and every machine-specific setting comes from environment variables (ASP.NET Core's `Section__Key` names): `ConnectionStrings__Default`, `Jwt__SigningKey`, `Seed__AdminEmail`, `Seed__AdminName`, `Seed__AdminPassword`, `Ai__BaseUrl`, `IdVerificationAi__BaseUrl`, `FileStorage__RootPath` (a private folder outside the web root and the app folder, on its own volume), `Cors__AllowedOrigins__0…`, `ForwardedHeaders__…`, `AllowedHosts`. `backend/Readme.md` lists them with what each is for. Nothing secret is added to `appsettings*.json`; user secrets stay the development source.
- **Why:** environment variables are how hosts and containers pass secrets, and they keep secrets out of git and images.
- **Source:** Step 6, backend completion pass (item 7).
- **Affects:** CHANGE_PLAN, `backend/Readme.md`. No database change.
- **Details (as built):** `backend/Readme.md` has a "Production settings" section: the naming rule, the required variables, those for the first start only (the `Seed__…` values, removed after the first Admin exists), those that depend on the setup (`ASPNETCORE_ENVIRONMENT`, never `Development` on a server; `ASPNETCORE_HTTP_PORTS`; proxies; `Hsts__MaxAgeDays`; the AI services; logging), and an example environment file kept readable only by the service account. A missing or empty connection string and a missing or short signing key stop the startup with a message naming both the user secret and the environment variable; an empty connection string used to pass the check and fail only at the first database call. Tests check both messages.

### D76. Migrations run as a deploy step from a migrations bundle
- **Decision:** the database schema is changed by a separate deploy step, not by the app at startup. `dotnet ef migrations bundle` builds a self-contained `efbundle` executable from the migrations; the deploy runs it with the connection string before starting the new version. `backend/Readme.md` documents building and running it, and Docker Compose runs it as a one-off `migrate` service before the backend (D78).
- **Why:** a failed migration stops the deploy instead of a half-started app; several app instances never race to migrate; the production database user of the running app need not own the schema.
- **Source:** Step 6, backend completion pass (item 8).
- **Affects:** CHANGE_PLAN, `backend/Readme.md`. No database change.
- **Details (as built):**
  - `backend/Data/DesignTimeDbContextFactory.cs` (an `IDesignTimeDbContextFactory<AppDbContext>`) is what `dotnet ef` and the bundle use. It reads only the connection string, from `ConnectionStrings__Default` and then the backend's user secrets, so they never run `Program.cs`: no startup checks (D75, D85, D86), no JWT key, ID image folder or Data Protection keys, and no `ASPNETCORE_ENVIRONMENT=Development`.
  - Tested end to end: `MigrationsBundleTests` builds a real bundle with the repository's pinned `dotnet-ef` (`dotnet-tools.json`, 10.0.16) and runs it with no `ConnectionStrings__Default` and no user secrets (an empty `APPDATA`/`HOME`, because on a developer machine the user secrets name the development database). It must exit non-zero with the factory's message, print no target line and no "Applying migration", and leave the test database's applied migrations unchanged. The same test given a connection string exits 0 and fails, so it checks what it claims. It is marked `Category=Slow` (about a minute) and left out of the fast local run.
  - A missing connection string prints a line naming the environment variable and the user-secrets command, without printing any value; anything that connects then fails. It is not an error in the factory itself, because building a bundle creates the context without connecting: on the staging VM (Docker, no user secrets) the first version, which threw, broke the bundle build in the `migrate` image. A test covers the missing case.
  - Before anything runs, the factory prints the target, for example `Target database: 'talentbridge' on host 'localhost:5432'.`: the host, port and database name only, never the user name, the password or the connection string. A run against the wrong database is then visible in its first line. Tests check the line and that a password in the connection string does not appear in it.
  - The bundle is built with `dotnet ef migrations bundle --configuration Release --self-contained -r linux-x64` into the git-ignored `artifacts/` folder, and run with the connection string in `ConnectionStrings__Default`. `--connection` is not used: a command line is visible to other users of the server.
  - Tried on 17 Dec 2026 with a Windows build against an empty test database: all 13 migrations applied, a second run applied none, both exited 0.
  - A test checks that the factory takes the environment variable ahead of the user secrets and that the test database has every migration.
  - `backend/Readme.md` has a "Migrations" section for development use and the deploy step.

### D77. Health endpoint
- **Decision:** `GET /health`, anonymous, answers JSON with an overall status and one entry per check:
  - **database:** PostgreSQL reachable through the app's DbContext. If it fails, the status is Unhealthy and the answer is 503.
  - **text AI** and **ID AI:** each service's own `GET /health`, with a short timeout. A service that is down or not configured reports Degraded and never makes the check fail (answer 200), because the platform works without them (D38, D53).
  The answer holds only names and statuses, no exception messages, addresses or timings.
- **Why:** hosts, Docker and monitoring need one URL that says whether to route traffic to the app; the AI services are optional by design.
- **Source:** Step 6, backend completion pass (item 9).
- **Affects:** CHANGE_PLAN, `backend/Readme.md`. No database change.
- **Details (as built):**
  - `backend/Common/HealthEndpoint.cs` uses ASP.NET Core health checks (no extra package): `database` (`CanConnectAsync` on the app's own `AppDbContext`; fails as Unhealthy), `textAi` and `idAi` (each service's `GET /health` through its own HTTP client; not configured, an error answer, an exception or a timeout all report Degraded).
  - The answer is `{ "status", "checks": { name: status } }`: 503 only when the overall status is Unhealthy, 200 otherwise, `Cache-Control: no-store`, anonymous, left out of the API description.
  - Timeouts from `Health:DatabaseTimeoutSeconds` (5) and `Health:AiTimeoutSeconds` (3); a value below 1 stops the startup.
  - Added after review: each call reaches the database and both AI services, so `/health` has a per-IP fixed-window limit, `RateLimits:HealthPerIp` (60) per `RateLimits:HealthWindowMinutes` (1), with the same 429 handler as the other limits (ProblemDetails with a trace id, `Retry-After`, "Too many health checks from this address."). Docker's health check calls from `127.0.0.1` inside the container: its own counter, about 2 calls a minute, never shared with outside callers (no `X-Forwarded-For` from the probe, and loopback is not trusted as a proxy unless listed, D71). A test fills one address's allowance and checks that `127.0.0.1` still gets 200.
  - `Logging:LogLevel:Microsoft.Extensions.Diagnostics.HealthChecks` is `Error`: the health check service logs every Degraded result as a warning, which would be one warning per probe while an AI service is not configured. An Unhealthy database is still logged as an error.
  - `AllowedHosts` (D74) also applies to `/health`, so a probe must send an allowed host name; `backend/Readme.md` shows how. This matters for the Docker health check (D78).
  - Tests: degraded without the AI services, healthy with both up, degraded and no detail leaked when a service fails or is unreachable, a slow service cut off by its timeout, 503 with no address leaked when the database cannot be reached, no warning per probe, and a zero timeout stopping the startup.

### D78. Docker images and a Compose file
- **Decision:**
  - A Dockerfile for the backend (multi-stage .NET 10 SDK build, ASP.NET runtime image, non-root user, the migrations bundle in a `migrate` target) and one for each AI service (Python 3.12 slim, CPU-only PyTorch, non-root user, model cache on a volume).
  - `docker-compose.yml` at the repository root: PostgreSQL 18 with a volume for its data; the `migrate` step; the backend with a volume for the ID files (`FileStorage__RootPath`) and a health check on `/health`; the two AI services in a Compose profile `ai`, so they start only when asked.
  - Secrets come from an untracked `.env` file; a committed `.env.example` names every variable with placeholders.
  - **Proxies (D71):** the Compose network's subnet is pinned, and that subnet is the backend's `ForwardedHeaders:KnownNetworks`, so a proxy container is trusted and nothing else. `backend/Readme.md` documents the two other set-ups: nginx on the same host (`127.0.0.1` in `KnownProxies`), and Cloudflare in front of nginx (`ForwardLimit` 2, with Cloudflare's published IP ranges in `KnownNetworks` next to nginx).
- **Why:** one command brings up the whole platform the same way on any machine and on the host. The AI services need about 2 GB of memory each, so they are optional (D58, D59).
- **Source:** Step 6, backend completion pass (item 10).
- **Affects:** CHANGE_PLAN, `backend/Readme.md`, the AI services' READMEs. No database change.
- **Details (as built):**
  - `backend/Dockerfile`: SDK build stage, a `migrate` target (the bundle on `runtime-deps`, with the GSSAPI library Npgsql looks for, non-root) and a `runtime` target (ASP.NET image, non-root `app` user, port 8080, curl for the health check, `/data/files` and `/data/keys` owned by `app` with mode 700). `ai/text-service/Dockerfile` and `ai/id-service/Dockerfile`: Python 3.12 slim, CPU-only PyTorch, non-root user (uid 10001), models cached in `/cache`, pip with 10 retries and a 60-second timeout. `.dockerignore` files keep build output, local data and tests out. No `# syntax` line, so a build needs no extra Docker Hub fetch.
  - `docker-compose.yml`: `db` (PostgreSQL 18, no published port), `migrate` (runs once, after a healthy database), `backend` (after `migrate` succeeded; published on `127.0.0.1` only; health check `curl -f -H "Host: $API_HOST" http://127.0.0.1:8080/health`), `text-ai` and `id-ai` in the `ai` profile (and `text-ai` / `id-ai` for one). Pinned subnet `DOCKER_SUBNET` (default `172.30.0.0/24`), also the backend's `ForwardedHeaders__KnownNetworks__0`. Volumes for the database, the ID files, the Data Protection keys and the AI caches. `.env.example` names every variable.
  - Tested on 18 Dec 2026 on the staging VM (Debian 13, 4 CPUs, 8 GB, Docker 29.10, Compose v5.8), from the `docker-test` branch, with a throwaway env file generated on the VM: `migrate` exited 0 after printing its target and applying all 13 migrations, and 0 again on a re-run; the backend became healthy; `/health` with the public host answered 200 (400 without it); the backend runs as uid 1654 (`app`); both data folders are writable by it; files in both volumes and the Data Protection key survived a restart, a forced recreate and an unplanned reboot of the VM (the stack came back by itself). Each AI service alone, then everything together: `/health` answered `Healthy` for the database and both AI services. Idle memory with everything up: text AI 706 MiB, ID AI 893 MiB, backend 142 MiB, PostgreSQL 63 MiB (more while the AI services work; plan for about 2 GB each).
  - Found and fixed in the test: building the bundle in Docker failed because the design-time factory threw without a connection string (D76 details); every `migrate` run logged a missing GSSAPI library; the staging network drops DNS lookups and stalls connections now and then, and EasyOCR's first-start model download has no timeout, so one stall hung the ID AI's startup for good. The ID AI now loads its models under a 60-second socket timeout: a stall fails the startup, the container exits and the restart policy tries again (on the VM it took three restarts, then came up healthy).
  - `backend/Readme.md` has "Docker" (services, commands, settings, health check, first start, updates, break-glass, volumes, expected warnings) and "Reverse proxy" (the nginx settings, the three set-ups, why the published port stays on `127.0.0.1`, Cloudflare ranges).
- **Extended by D99 (29 Dec 2026):** the website is a service of its own (`frontend`) with its own image, a health check and the volume `frontend-keys`. `IMAGE_TAG` and `AI_IMAGE_TAG` name the images, `latest` by default.
- **Changed by D111 (30 Dec 2026):** the step `ai-models` puts the models into the volumes before the AI services start. These download nothing, and are on a network without internet access.
- **Extended by D133 (31 Dec 2026):** `.env.example` has empty values, and two more Compose files describe the real site.

### D79. Backups of the database and the ID files
- **Decision:** documented, not automated in code: a nightly `pg_dump` in custom format of the database, kept for 14 days and stored away from the database server, with a restore procedure (`pg_restore` into an empty database) to be tried at least once before release; the ID file volume is backed up on the same schedule. Backups are encrypted, and no backup is kept longer than the 30-day ID retention (D53), so deleted ID images and password hashes do not live on in old backups.
- **Why:** the database and the ID files are the only state the platform keeps; a backup only counts once a restore has worked; the retention promise must hold in backups too.
- **Source:** Step 6, backend completion pass (item 11).
- **Affects:** CHANGE_PLAN, `backend/Readme.md`. No database change.
- **Details (as built):**
  - Three things are backed up together: the database, the ID image folder and, since D86, the Data Protection keys folder (without the matching keys a restored database locks everyone out of two-factor authentication).
  - `backend/Readme.md` "Backups" has the rules (encrypted to an offline key, stored away from the server where the server cannot delete it, 14 days and never more than 30, restore tried before the first release and every few months), a nightly script for Docker Compose that streams `pg_dump -Fc` and a `tar` of `/data/files` and `/data/keys` straight into `age` (nothing unencrypted on disk; `pipefail` so a failed dump fails the script), the steps without Docker, and the restore procedure.
  - The restore (a script since 19 Dec 2026, see the last point): start the database (`docker compose up -d --wait db`, needed on a new machine or a fresh project; added after the VM test below) and stop the backend; check that both files decrypt; empty database and `pg_restore --no-owner --exit-on-error`; replace both folders; remove ID images the restored database no longer refers to; revoke every refresh token; start (migrate, then the retention job at startup deletes images whose 30 days ran out since the backup); check `/health` and an Admin sign-in with a two-factor code.
  - Two findings while writing it: (1) the database dump and the file copy are a few seconds apart, and the retention job only deletes files the database lists, so a file the database no longer refers to would be kept for good after a restore; the procedure removes such files (`ProofReference` of rows with `ProofDeletedAt` null is the keep list). (2) A restore brings back sessions revoked after the backup, and other security changes (disabled accounts, two-factor resets, used recovery codes); the procedure signs everyone out and tells the Admins to redo the changes since the backup.
  - Tried on 18 Dec 2026 without Docker: `pg_dump -Fc` of the test database and `pg_restore` into a new scratch database (both exit 0; 31 tables with identical row counts; 13 migrations), the keep-list and sign-out queries run against the copy, the scratch database dropped.
  - Tested end to end on the staging VM on 19 Dec 2026 (Debian 13, Docker 29, PostgreSQL 18; `pg_dump` and `pg_restore` run inside the `db` container, so the client matches the server). A throwaway `age` key pair; the script had only the public key. Project 1 (db, migrate, backend) with test data made through the API: the seeded Admin with two-factor authentication set up and two sessions, a category, a partner university with a college and a major, a company, a registered student, and a student ID application with a PNG image; plus a copy of the image under a new key, as a file written between the dump and the copy would be. The nightly script, as in the README with only its paths changed, exited 0. No file other than the two `.age` files changed on the host (home, `/tmp`, `/var/tmp`, `/dev/shm`) or inside the `db` and `backend` containers; both files start with the `age` header and contain no `PGDMP` or `ustar` marker; decrypted as a stream, they hold a PostgreSQL custom dump and `files/` and `keys/`. After the backup, the second session was revoked in project 1.
  - The restore, as written, into a new Compose project (new volumes, its own `.env` with other secrets): it stopped at step 1 with `service "db" is not running`, because nothing started the database in a fresh project. Fixed in the README (step 0, `docker compose up -d --wait db`) and run again from a fresh project: exit 0; the planted file removed and the real image kept; `UPDATE 2` (both sessions in the backup revoked); migrate applied nothing. Results: `/health` 200 with the database Healthy (overall Degraded only because the AI services were not running, D77); all 31 tables with the same row counts as project 1 at backup time; both refresh tokens from before the restore refused (401), including the one revoked after the backup; the Admin signed in with password and a TOTP code, so the restored keys decrypt the restored secret; the Admin opened the ID image (200, `image/png`, same SHA-256 as the upload); the application still Pending; `/data/files` and `/data/keys` owned by `app`, mode 700. Both projects removed with `down -v`; env files, key, decrypted files and backups shredded.
  - Changed on 19 Dec 2026: the restore no longer decrypts to `db.dump` and `data.tar` on disk. It is a script (`talentbridge-restore <backup folder> <key file>`) with `set -euo pipefail` that streams `age -d` into `pg_restore` in the `db` container and into `tar -x` in a one-off `backend` container, and pipes the keep list straight into the orphan cleanup, so nothing decrypted is written to disk. Before anything is deleted it decrypts both files to `/dev/null`, so a wrong key or a damaged file stops the restore before it drops a running database. `pg_restore` from a pipe cannot use `-j`; for a large database the README says to decrypt to a file on an encrypted disk instead.
  - Tested on the staging VM on 19 Dec 2026 with fresh test data (a new age key pair, a new Admin with a new two-factor secret, a new image and planted file; 31 tables, 64 rows) and the README scripts unchanged except the backup script's paths. Wrong key, whole script: exit 1 at the decrypt check (`no identity matched any of the recipients`), the database empty (0 tables), the backend not started, no file volumes created. Wrong key, step 2's pipe alone after `dropdb`/`createdb` under `set -euo pipefail`: exit 1, the database empty (0 tables). Then the script with the right key in the same project (the README's "run the whole script again"): exit 0; no file written on the host (home, `/tmp`, `/var/tmp`, `/dev/shm`) or in the `db` container during the restore. The six checks again: `/health` 200 with the database Healthy; all 31 tables with the same row counts; both earlier refresh tokens refused (401); the Admin signed in with password and a TOTP code; the Admin opened the ID image (200, same SHA-256), still Pending; the planted file removed, the real image kept; folders owned by `app`, mode 700. Both projects removed with `down -v`; env files, keys and backups shredded.
- **Extended by D99 (29 Dec 2026):** the two scripts are files now, `deploy/backup.sh` and `deploy/restore.sh`, and include the website's Data Protection keys.
- **Extended by D133 (31 Dec 2026):** on the real site the backup runs every night by itself.

### D80. Continuous integration on GitHub Actions
- **Decision:** a workflow in `.github/workflows/` runs on every push and pull request: it builds the backend and runs `backend.Tests` against a PostgreSQL 18 service container (`TALENTBRIDGE_TEST_CONNECTION`), and builds the three Docker images (the AI images only when `ai/` or the Dockerfiles change, because they are large). Secrets are not needed: the tests use their own dummy keys.
- **Why:** the tests then run on every change by anyone, including the frontend's pushes, not only on this machine.
- **Source:** Step 6, backend completion pass (item 12).
- **Changes:** D61 ("no CI for now").
- **Affects:** CHANGE_PLAN, `backend/Readme.md`. No database change.
- **Details (as built):**
  - `.github/workflows/ci.yml`, on every push and pull request on any branch and by hand (`workflow_dispatch`); read-only `contents` permission; a newer run on the same branch cancels the older one. Job *Backend tests*: .NET 10.0.x, a `postgres:18` service container, `TALENTBRIDGE_TEST_CONNECTION` naming `talentbridge_test` on that throwaway server, `dotnet tool restore` (for the bundle test), then `dotnet test backend.Tests` with no filter, so `Limits` and `Slow` run too; the totals are posted as a notice annotation and in the job summary, and the `.trx` results kept as an artifact for 14 days, also when a test fails. Job *Backend images*: `docker compose config --quiet` with dummy values for the required settings (added by the user's choice: a broken `docker-compose.yml` fails in a second, nothing is started), then the `runtime` and `migrate` images built with Buildx and the GitHub Actions cache, not pushed.
  - `.github/workflows/ai-images.yml`: the two AI images (a matrix, `fail-fast` off), only when `ai/**` or the workflow itself changes, and by hand.
  - Every action is pinned to a full commit SHA with its version as a comment (checkout v7.0.1, setup-dotnet v6.1.0, upload-artifact v7.0.2, setup-buildx-action v4.4.1, build-push-action v7.4.0; each SHA checked to be the one its major tag points to). `.github/dependabot.yml` checks the `github-actions` ecosystem weekly.
  - The frontend was left out until item 13 removed the duplicate files that stopped its build (D81). Since 26 Dec 2026 the job *Frontend* builds it and runs `frontend.Tests` (D89).
  - First runs on branch `ci`, 24 Dec 2026, all green on the first try: *Backend tests* 3 min 5 s (tests 2 min 34 s), *Backend images* 2 min 2 s, *Build text-service* 2 min 6 s, *Build id-service* 2 min 18 s. With the totals step: 181 tests, 181 passed, 0 failed, 0 not run (the same 181 as the full local run). Job logs and artifacts need a signed-in GitHub account even on a public repository; the totals annotation and the job results are public through the API.
- **Extended by D99 (29 Dec 2026):** a job *Frontend image* builds the website's image and starts it behind nginx; *Backend images* also checks `docker-compose.staging.yml` and the scripts in `deploy/`.
- **Extended (29 Dec 2026):** a failed run shows its reason on its public page, because the logs need a sign-in: the names of the failed tests, or what the containers said. The nginx image is downloaded in up to three tries. The occasion: the first run with D101 failed twice and showed only that something had failed. One test read the backend's source files and took the first record with a name that two parts of the backend use (`CategoryRef`); the files come in another order on Linux. The same commit passed the steps of *Frontend image* on the staging VM, so that job most likely failed while downloading nginx.
- **Extended by D111 (30 Dec 2026):** `ai-images.yml` has one job, which builds the three AI images, downloads the models, and starts both services without internet access. It also runs when `docker-compose.yml` changes.
- **Extended by D133 (31 Dec 2026):** a workflow of its own, *Real site*, installs the real site behind a stand-in for Pangolin, only when the files for it change.
- **Extended by D137 (31 Dec 2026):** a second job of that workflow installs the version on `main`, closes the site and updates it.

### D81. Build output out of git
- **Decision:** `bin/` and `obj/` folders are never committed; `.gitignore` already ignores them (`[Bb]in/`, `[Oo]bj/`). The 62 build files committed under `4. frontend/bin` and `4. frontend/obj` are removed from git with `git rm --cached` (they stay on disk); nothing else in the frontend changes, and the frontend's author is told so that their next pull is clean.
- **Why:** build output differs per machine, bloats the repository and causes merge conflicts.
- **Source:** Step 6, backend completion pass (item 13). The user chose "Untrack them".
- **Affects:** CHANGE_PLAN. No database change.
- **Details (as built):** done 24 Dec 2026: 66 files untracked (8 under `bin/`, 58 under `obj/`; 4 more than when this was decided), still on disk and ignored by `[Bb]in/` and `[Oo]bj/`.
- **Extended (24 Dec 2026):** item 13 also removes the duplicate copy of the app in `4. frontend/Components/Pages/Company/` (uploaded on 17 Dec 2026): 46 files byte-identical to `Components/App.razor`, `Routes.razor`, `_Imports.razor`, `Components/Shared/*` and `Components/Pages/Student/*` and `University/*`, and 8 build files in its `bin/Debug/net8.0/`. The project compiles every `.razor` file under its folder, so it builds both copies, and the duplicate components stop the build (RZ10009); the duplicate pages would also repeat every route. The top-level copy is the one the app is meant to build, and a build without the duplicates succeeds. Nothing is deleted before the user approves the list. A frontend build job in CI follows (D80).

### D82. Login limits count failures per email and address; bounded in-memory counters
- **Decision:**
  - **Login, per email and address:** only failed attempts (wrong email or password) count, keyed on the normalized email together with the client's IP address: 10 failures in 15 minutes, then that pair answers 429 with the same message and Retry-After as before, until its window ends. A successful login resets the pair's counter. A disabled account or a pending ID application (the password matched) neither counts nor resets.
  - **Login, per email across addresses:** a looser cap of 50 failures in an hour. Reaching it never blocks the account: every further attempt for that email waits first (2 s, growing by 0.25 s per further failure up to 5 s), right or wrong password, so guessing from many addresses becomes slow while the owner can still sign in from an address that is not limited. Reaching the cap is logged once per window as a warning with a short hash of the email, not the email itself (D73). A success does not reset this counter.
  - **Login, per address:** 60 per minute, unchanged.
  - **Registration:** per IP raised to 100 in 15 minutes; per email stays 5 in 15 minutes. `RateLimits:TrustedNetworks` optionally lists IP ranges (CIDR, for example a partner campus) whose addresses get their own higher limit, `RegisterPerTrustedIp` (default 1000 in 15 minutes). An entry that is not a valid range stops the startup.
  - **Refresh:** 120 per IP per minute, unchanged.
  - **Counters:** the per-email and per-pair counters (and the ID application counter, D53) live in bounded in-memory stores: an entry expires when its window ends, and each store holds at most `RateLimits:MaxTrackedKeys` entries (default 100,000); when it is full, expired entries go first and then the oldest. The per-IP limits use ASP.NET Core's limiter, which drops idle partitions on its own. Every number is configuration.
  - **Known limit:** a distributed attacker sending many unique emails could fill `MaxTrackedKeys` and evict existing entries (resetting their counts); accepted for the first release.
  - **Per instance:** the counters belong to one server process and start empty after a restart. If the backend ever runs as more than one instance, they move to a shared store (for example Redis), as the live support connections would (D56).
- **Why:** counting every attempt per email let anyone lock a user out by typing their email (D70's trade-off). Counting failures per email and address stops guessing from one place without touching the owner's own sign-in; the slowdown across addresses limits distributed guessing without a lock-out. Campus networks share an address, so registration per IP was too tight, and known partner networks can be trusted further. Unbounded counters would let many unique emails exhaust memory.
- **Source:** Step 6, review of item 2. The user asked for failures-only counting per email and IP with a reset on success, a 50-per-hour cap with a progressive delay instead of a block, registration 100 per IP with trusted ranges, bounded expiring counters, and the same messages.
- **Changes:** D70.
- **Affects:** CHANGE_PLAN, sequence 1 and 2 notes, `backend/Readme.md`. No database change.
- **Details (as built):** `AuthAttemptLimiter` in `Auth/AuthRateLimits.cs`, `Common/RateLimitCounterStore.cs` (`AuthRateLimitTests`). The two-factor codes, password changes and ID applications use the same store.

### D83. Faster tests: shared instances per limit configuration, slow limit tests marked, a fast local run
- **Decision:**
  - Tests that need lowered limits share one API instance per limit configuration (an xUnit class fixture) instead of starting one per test, wherever they cannot interfere: each test uses its own client addresses and emails, so the counters of one test never reach another's.
  - The rate-limit, forwarded-header and other slow configuration tests are marked with the xUnit trait `Category=Limits`.
  - Locally, `dotnet test backend.Tests --filter "Category!=Limits"` runs the fast set; the full suite still runs before each commit of limit-related changes, and CI (D80) always runs everything.
- **Why:** the suite grew from about three to six minutes, mostly from the limit tests each starting their own API instance. A fast set keeps the everyday loop short without dropping any test.
- **Source:** Step 6, after item 3. The user asked to share one instance per limit configuration, mark the slow tests with a trait and document the fast local run.
- **Affects:** CHANGE_PLAN, `backend/Readme.md`. No database change.
- **Changed by:** D84. Measuring the suite showed that instances were not the cost; the shared instances were dropped, the trait and the fast run kept.
- **Details (as built):** `AuthRateLimitTests` and `ForwardedHeadersTests` carry `Category=Limits`; `Category=Slow` came with the migrations bundle test (D76).

### D84. Faster tests from measurements: a delete-based reset and a smaller counter test instead of shared instances
- **Decision:**
  - Before each test the database is emptied by one batch of `DELETE` statements, children before parents (the order is read once from the foreign keys), followed by a restart of every sequence, which leaves it as `TRUNCATE ... RESTART IDENTITY` did. If a delete fails (for example after a future cycle of foreign keys), the reset falls back to `TRUNCATE`.
  - The bounded-counter test (D82) uses `MaxTrackedKeys` 5 and 40 logins and 40 registrations instead of 25, 300 and 100; it still sends eight times the bound into each store.
  - The limit tests keep their own API instances; no instance is shared between tests. The `Category=Limits` trait and the fast local run of D83 stay: the rate-limit and forwarded-header test classes and the application limit test of student verification carry it.
- **Why:** timings of a full run (114 tests, 4 min 28 s) showed that about two minutes went to the reset, where `TRUNCATE` of the 28 tables took 0.8 s per test against about 20 ms for the deletes, and 30 s to the bounded-counter test alone, while starting a separate API instance took under 0.2 s. After the change the full run takes about 3 minutes and the reset about 0.17 s, most of it seeding the Admin and the categories again. Most of the remaining time is spent inside the tests, mainly signing in, which hashes a password each time.
- **Source:** Step 6, item 4a. The user chose the measured fixes over sharing instances.
- **Changes:** D83 (shared instances per limit configuration).
- **Affects:** CHANGE_PLAN, `backend/Readme.md`. No database change.
- **Details (as built):** `backend.Tests/Infrastructure/TestDatabase.cs`. The suite has grown since: 188 tests in 4 min 32 s on the development machine on 26 Dec 2026, 215 after D94. Running it in two halves at the same time, each with its own database, was tried that day and dropped: it took longer (6 min 12 s), probably for lack of memory.

### D85. Startup checks outside Development: a writable ID image folder is required; open settings are warned about
- **Decision:**
  - Outside Development the startup stops if `FileStorage:RootPath` is empty or names a folder the app cannot create and write to (checked by writing and deleting a small file). The message names the setting and the `FileStorage__RootPath` environment variable, and the kind of error, but not the path (D73).
  - Outside Development the startup logs a warning, not a failure, if `AllowedHosts` is `*` (or empty) or `Cors:AllowedOrigins` lists no origin. Both are valid for some setups (a host check done by the proxy, an API used without a browser frontend), so they do not stop the app.
- **Why:** with the folder left empty, the ID images went to `App_Data/private` inside the app folder, which a container loses whenever it is recreated, together with every pending application's image; a mistake there should be found at the first start, not weeks later. The open host list and the empty CORS list are development defaults that a deployment usually forgets; a warning makes them visible without blocking a deliberate choice.
- **Source:** Step 6, after item 7. The user asked for the folder check and the two warnings.
- **Affects:** CHANGE_PLAN, `backend/Readme.md`. No database change.
- **Details (as built):** `Common/StartupChecks.cs` (`StartupChecksTests`). The keys folder of D86 is checked the same way.

### D86. Two-factor authentication with TOTP: required for Admins and Representatives, optional for the others
- **Status:** accepted on 17 Dec 2026, with the plan's choices 1–10 (setup token 15 minutes; turning off refused for required roles; 80-bit recovery codes hashed with SHA-256; 5 failures per account and 30 attempts per address in 15 minutes; a database record of 2FA events; required roles as a comma-separated setting checked at startup; the test API without required roles except in the 2FA tests, which use a test clock; the redaction additions; the Otp.NET and QRCoder packages; the docs listed under Affects).
- **Decision:**
  - **Codes:** TOTP as in RFC 6238 (SHA-1, 6 digits, 30-second steps, one step of tolerance either side), compatible with Google Authenticator and similar apps, through the Otp.NET package.
  - **Who:** the roles in `TwoFactor:RequiredRoles` (default `Admin,Representative`) must use it; Evaluators and Students may turn it on. A required role without 2FA is sent to setup straight after a correct password and can use nothing else until setup is finished; access tokens of such an account are refused on every request, and its refresh fails, so sessions from before the requirement end. Outside Development the startup warns if `Admin` is not in the list.
  - **Setup** (changed by D87: with a normal access token, the password is needed too): the server generates a 20-byte secret, keeps it encrypted with ASP.NET Core Data Protection, and returns an `otpauth://totp/` URI (issuer `TalentBridge`, account = the email), the key for typing in by hand, and a QR code as a PNG (QRCoder). 2FA is turned on only when the first valid code is confirmed; until then the pending secret can be replaced by starting setup again.
  - **Data Protection keys:** kept in the folder `DataProtection:KeysPath`, with the application name fixed to `TalentBridge`. Outside Development an empty or unwritable folder stops the startup, as for D85. Documented in the production settings and in the backups: losing this folder makes every stored secret unreadable and locks every user out of 2FA.
  - **Login:** a correct password for an account with 2FA on returns only a short-lived 2FA token (5 minutes), never access or refresh tokens; `POST /api/auth/2fa/verify` with that token and a code (or a recovery code) returns the normal tokens. A required role without 2FA gets a setup token (15 minutes) instead, accepted only by the setup endpoints; confirming setup returns the normal tokens and the recovery codes. Both tokens are JWTs with their own audience, so the rest of the API refuses them.
  - **Replay:** the last accepted time step is stored per account; a code of the same or an earlier step is refused. The check and the update are one database statement, so two requests with the same code cannot both pass.
  - **Recovery codes:** 10 one-time codes of 16 random characters (80 bits, shown in groups of four), shown once at setup and stored only as SHA-256 hashes. Using one is recorded and logged. Generating a new set needs a current code and replaces the old set.
  - **Limits:** code attempts are limited per account (5 failures in 15 minutes, a success resets them) and per IP address (30 attempts in 15 minutes), with the existing bounded counter store (D82) and 429 ProblemDetails with `Retry-After`. The numbers are in `RateLimits`.
  - **Turning off:** needs the password and a current code; refused for a required role. An Admin can reset another user's 2FA (not their own): this clears the secret and the recovery codes, revokes that user's refresh tokens, and is recorded with who and when.
  - **Records:** a new table keeps 2FA events (setup confirmed, turned off, recovery code used, recovery codes replaced, reset by an Admin) with the account, the Admin for resets, and the time. Logs name accounts only by the short hash reference (D82), because the redaction removes emails (D73).
  - **Logs:** secrets, codes, recovery codes, `otpauth://` URIs and 2FA tokens never appear in logs. The redaction (D73) gains the field names `code`, `recoveryCode` and `twoFactorToken`, `otpauth://` URIs, Base32 secrets and the recovery code format; the log tests cover a full setup, login, verify and recovery-code use.
  - **First Admin:** the Admin seeded from configuration (D31) has no 2FA, so the first sign-in goes to setup.
  - **Lost authenticator and recovery codes:** there is no self-service reset in this release, since no email is sent yet (D27). A Representative is reset by an Admin after the Admin confirms the request with the organization's lead representative; Evaluators and Students are reset by an Admin. The procedure is in `backend/Readme.md`. Email self-reset is future work, for Students and Evaluators only: password plus an emailed link, taking effect after 48 to 72 hours, with a "cancel if this wasn't you" email. Never for Admins or Representatives.
  - **Changed by the user on 29 December 2026:** the self-reset by email belongs to the release (D93); its design is sent to the user before anything is built (CHANGE_PLAN, part 7).
  - **Break-glass command:** for when the last Admin is locked out, `dotnet backend.dll reset-2fa <email>` run in a shell on the server, with the server's own environment, resets that account's 2FA, revokes its refresh tokens and writes an event record (marked as done by the server command), then exits without starting the web server. It is a command-line path only: no HTTP endpoint can trigger it. Documented in `backend/Readme.md` and tested.
- **Details (as built):**
  - Endpoints: `POST /api/auth/2fa/setup`, `/confirm`, `/verify`, `/recovery-codes`, `/disable`, `GET /api/auth/2fa`, and `POST /api/admin/accounts/{email}/2fa/reset`. The 2FA and setup tokens are a second JWT bearer scheme (`TwoFactor`) with the audience `<Jwt:Audience>.two-factor` and a `tfa` claim (`verify` or `setup`); setup and confirm accept either a setup token or a normal access token, verify only a 2FA token.
  - The per-request check that blocks disabled accounts also blocks a required role without 2FA; refreshing such a session revokes the account's refresh tokens and answers 401.
  - Database: `Accounts.TwoFactorSecret`, `TwoFactorEnabledAt`, `TwoFactorLastTimeStep`, and the tables `TwoFactorRecoveryCodes` and `TwoFactorEvents` (migration `TwoFactorAuthentication`, with the email foreign keys following an email change like the others). `DATABASE_V2.md` and flows 2, 12 and the new flow 14 in `SEQUENCE_DIAGRAMS.md` are updated.
  - Settings: `TwoFactor:RequiredRoles`, `PendingTokenMinutes` (5), `SetupTokenMinutes` (15), `Issuer`; `DataProtection:KeysPath`; `RateLimits:TwoFactorFailuresPerAccount`, `TwoFactorFailureWindowMinutes`, `TwoFactorAttemptsPerIp`, `TwoFactorAddressWindowMinutes`.
  - A secret that can no longer be decrypted (keys lost) refuses every code and logs an error naming `DataProtection:KeysPath`.
  - The break-glass command takes its arguments before the web host is built, so the host never sees them, and returns before the seeders, the startup warnings and the web server.
  - Tests (`TwoFactorTests`, 14): setup of the first Admin through the setup token; the setup token and the 2FA token refused elsewhere; the short token after a password; replay of the same and an earlier step; six parallel requests with one code (exactly one passes); recovery codes once each, recorded and logged, and replaced only with a current code; old sessions of a required role ending; an optional role turning it on and off; a required role refused turning it off; the Admin reset (sessions ended, recorded with the Admin and the time, own account refused); the break-glass command run as a separate `dotnet backend.dll` process; the limits per account and per address; wrong settings stopping the startup; the warning without Admin; and a log scan at Trace level for secrets, keys, URIs, codes, recovery codes and 2FA tokens. The redaction rule tests cover the new patterns.
  - The test API runs without required roles (`TwoFactor:RequiredRoles` empty) with its own keys folder; the 2FA tests use the default roles and a manual clock.
- **Changed by D123 (30 Dec 2026):** only Admins must use it. Representatives turn it on and off like everyone else, and their home page suggests it.
- **Changed by D108 (30 Dec 2026):** students and evaluators who lost the phone and the recovery codes can have two-factor authentication turned off by email, after 48 hours. For Admins and Representatives nothing changes.
- **Changed by:** D87 (starting setup with a normal access token needs the password), D94 (the 2FA and setup tokens stop working when the password changes; turning 2FA on after a setup token and signing in are one transaction).
- **Why:** an Admin or Representative account controls other people's data and organizations; a password alone is too weak for them. TOTP needs no SMS provider or email delivery and works offline with common apps.
- **Source:** Step 6, item 7a, asked for by the user after item 7.
- **Affects:** CHANGE_PLAN, `backend/Readme.md`, SEQUENCE_DIAGRAMS (flows 2 and 12, and a new flow for setup), database (new columns on `Accounts` and two new tables, one migration), the frontend later (new login steps).

### D87. Starting 2FA setup with a normal access token requires the password
- **Decision:** `POST /api/auth/2fa/setup` with a normal access token (a role that may turn 2FA on) needs the account's password in the body (`{ "password": … }`); without it, or with a wrong one, it answers 400 and changes nothing. With the setup token from login (a role that must use 2FA) no password is needed, because login checked it moments before. A wrong password counts as a failure against the account's two-factor limit (D86: 5 in 15 minutes), and the attempt against the address's limit, so the endpoint cannot be used to guess passwords. Confirming the first code is unchanged.
- **Why:** with only an access token, someone who stole one (it lasts 15 minutes) could turn 2FA on with their own app and lock the owner out until an Admin reset. Asking for the password, which a stolen token does not carry, closes that.
- **Source:** Step 6, after item 7a. Suggested when D86 was finished; the user asked for it.
- **Changes:** D86 (setup with a normal access token).
- **Affects:** CHANGE_PLAN, `backend/Readme.md`, SEQUENCE_DIAGRAMS (flow 14). No database change. Tested: no password and a wrong password refused without starting setup, wrong passwords reaching the limit, the right password accepted, and the setup token still working without a body.
- **Details (as built):** `TwoFactorService.BeginSetupAsync` (`TwoFactorTests`).

### D88. The frontend stays Blazor Server for the first release; it forwards each user's address to the API
- **Decision:** the frontend in `4. frontend/` stays a **Blazor Server** app (interactive server rendering) for the 1 January release, instead of the Blazor WebAssembly PWA in `PROJECT_PLAN.md`. The installable PWA is future work. The browser never calls the API: the frontend server does, for each user, so the API would see the frontend server's address on every request. Therefore:
  - The frontend reads the user's address from the page request (`HttpContext.Connection.RemoteIpAddress`, after its own forwarded-headers step trusts only its own reverse proxy) and passes it into the interactive part as a root component parameter, which Blazor protects with Data Protection, so a browser cannot change it.
  - Its API client sets `X-Forwarded-For` to that address on every request, replacing any value, including sign-in, refresh and sign-out.
  - The backend lists the frontend server in `ForwardedHeaders:KnownProxies` (or its network in `KnownNetworks`), so it believes the header from the frontend and from nobody else (D71). The frontend calls the API at an internal address (`Api:BaseUrl`, for example `http://127.0.0.1:8080`) with the API's public host name in the `Host` header (`Api:Host`), so `AllowedHosts` (D74) still holds and `ForwardLimit` stays 1.
- **Why:** the existing pages are Blazor Server, and rewriting them for WebAssembly would cost a day before any feature work, with six days left. Without the forwarded address every per-IP limit (sign-in, registration, applications, two-factor codes, D70, D82, D86) would be one bucket shared by all users, so a handful of users would lock everyone out.
- **Source:** frontend phase, question Q1 in `FRONTEND_GAPS.md`. The user chose Blazor Server and asked for the address forwarding, documented in both READMEs and the deployment checklist, with a test or a check.
- **Changes:** PROJECT_PLAN (the frontend stack and the PWA task).
- **Affects:** PROJECT_PLAN, CHANGE_PLAN, `FRONTEND_GAPS.md`, `backend/Readme.md` (reverse proxy, deployment checklist), the frontend README. The backend's side, a known proxy's clients counted separately, is already tested (`ForwardedHeadersTests`); the frontend's side gets tests of its API client.
- **Details (as built, 26 Dec 2026):** `App.razor` passes `HttpContext.Connection.RemoteIpAddress` to `Routes` (interactive, not prerendered), which keeps it in the scoped `ClientAddress` (set once; an IPv4 address seen as IPv6 is forwarded as IPv4). `Api/ApiClient.cs` builds every request with `Host` = `Api:Host` and `X-Forwarded-For` = that address (any other value removed); with no address it sends none and logs a warning. The frontend trusts its own proxy with the same `ForwardedHeaders` settings as the backend. Checked: `frontend.Tests` (every request, sign-in, refresh and sign-out included, carries the address and the host; the address cannot change; none is invented), a mutation run (without the header line the test fails), and the served page holds no address in plain text (only Blazor's protected component marker). The backend README's reverse-proxy table, a new deployment checklist (item 5: wrong sign-ins from two networks get separate 429s) and the frontend README describe the settings.
- **Changed by D138 (1 Jan 2027):** the site can be installed as an app, and it stays Blazor Server. A Blazor WebAssembly app, whose pages would open without a connection, is still future work.

### D89. The frontend moves to .NET 10
- **Decision:** the frontend targets `net10.0`, like the backend, the tests and CI.
- **Why:** only the .NET 10 runtime is installed on the development machine and in CI; a .NET 8 Blazor app does not run on it (`_framework/blazor.web.js` is missing).
- **Source:** frontend phase, question Q2.
- **Affects:** `4. frontend/TalentBridge.csproj`, the frontend README.
- **Details (as built, 26 Dec 2026):** done; it builds with no warnings, and the CI *Frontend* job builds and tests it.

### D90. Frontend sessions: refresh token in protected browser storage, access token in memory; persistent Data Protection keys
- **Decision:** after sign-in the access token is kept only in the frontend server's memory for that browser tab's connection. The refresh token is kept in the browser, encrypted by the frontend server: in `ProtectedLocalStorage` with "Remember me" (it survives closing the browser, until it expires), otherwise in `ProtectedSessionStorage` (it ends with the tab). A page reload reads it back and refreshes. The frontend's Data Protection keys go to a persistent folder outside Development (`DataProtection:KeysPath`), checked at startup like the backend's (D85), and are backed up with the rest (D79).
- **Why:** a Blazor Server reload starts a new connection and loses what was in memory; keeping the refresh token in protected storage avoids signing in again on every reload without exposing a readable token to scripts. Without persistent keys a frontend restart would make every stored session unreadable (everyone signed out) and break open connections.
- **Source:** frontend phase, question Q3; the user added the keys folder and backups.
- **Affects:** the frontend, `backend/Readme.md` (Backups, deployment checklist), the frontend README.
- **Details (as built, 26 Dec 2026):** `Auth/AuthSession.cs` (tokens, account, one refresh at a time), `Auth/SessionStore.cs` (`ProtectedLocalStorage` or `ProtectedSessionStorage`, key `tb-session`; a value under other keys is removed), `Components/Shared/SessionGate.razor` (signs back in after a reload, sends an ended session to `/login?expired=1&returnUrl=…`). The access token is renewed when it has under 30 seconds left, and once more after a 401; a refused refresh token (400, 401, 403) ends the session, while a 429, a server error or an unreachable API keep it. Before renewing, the browser's copy of the refresh token wins if another tab swapped it already, because sending a swapped token would trigger the backend's reuse protection and end every session of the account; two tabs renewing in the same instant, or a duplicated tab without "Remember me", could still trigger it. The first case is solved by D94, the duplicated tab by D97. The keys: `DataProtection:KeysPath` with application name `TalentBridge.Frontend`, required and checked writable outside Development (tested: the startup stops without it and without `Api:BaseUrl`); added to the backups table.
- **Changed by D97 (28 Dec 2026):** without "Remember me", the session storage also holds a random session ID and the token's expiry, and the frontend's server keeps the newest token pair of each such session in memory, for the tabs duplicated from it. The sign-in still ends with the tab. "Remember me" is unchanged. A tab reads its own session storage before the local storage, so a session that another tab remembers no longer replaces its own.
- **Changed by D109 (30 Dec 2026):** without "Remember me", the session storage also holds when it was saved. The sign-in ends a minute after its last tab was closed, or after 8 hours without a connected tab. "Remember me" is unchanged.
- **Two remembered accounts (found on 28 Dec 2026, confirmed with a test, fixed on 29 Dec 2026):** with "Remember me", when somebody signed in to another account in a second tab, the first tab kept showing its own account, but from its next renewal on (at most 15 minutes later) its calls were made as the other account. `AuthSession.CurrentRefreshTokenAsync` took the browser's newer token without checking whose it was.
  - **Decision (the user, 29 Dec 2026):** the tab switches to the new account, says so, and opens that account's home page. An action started in the old account is never sent as the new one: it is cancelled, and the user is told.
  - **As built:** a tab's connection belongs to one account. The remembered session now holds the account's email. When the browser remembers another account's session, the old tab's connection gets no tokens any more (`AuthSession.IsReplaced`), so a page that makes several calls cannot send the later ones as the new account either. `SessionGate.razor` then loads the page again, as the new account.
  - The browser tells the old tab at once (its `storage` event, `js/app.js`). A tab that did not hear of it, for example because its connection was down, finds out when it renews its token. Until then its calls are still its own account's. A tab that was asleep finds out when it opens again, from the email in its session storage (`tb-account`).
  - The notice (`Shared/AccountNotice.razor`) names both accounts and says whether an action was cancelled. It stays until the user closes it. On a page that is not translated yet it is in Arabic (D95).
  - Signing out in the old tab signs out the old account only. A renewal or a refused token of the old account no longer overwrites or deletes the new account's session.
  - Tabs without "Remember me" keep their own account.
  - Tests: 25 new ones in `frontend.Tests` (`AccountSwitchTests`), and 14 checks in Edge against the real backend with 1-minute access tokens, where the database shows as whom something was sent.

### D91. API errors in the frontend: the English title plus a short Arabic message by status
- **Decision:** a shared error component shows a short Arabic message chosen by the status code (validation 400, 401, 403, 404, 429, 500, and a general one for the rest and for an unreachable API), then the API's English `title` and any field errors, and the `traceId` to quote to support. A 429 shows the wait from `Retry-After` and blocks the form until then.
- **Why:** the pages are Arabic and the API's messages are English; translating every title would take longer than the release allows, and the short Arabic message already tells the user what happened.
- **Source:** frontend phase, question Q4.
- **Affects:** the frontend.
- **Details (as built, 26 Dec 2026):** `Api/ApiError.cs` (status, title, trace id, field errors, `Retry-After` in seconds or as a date; status 0 for an unreachable API; the Arabic message) and `Components/Shared/ApiProblem.razor` (the countdown and `ApiProblem.Blocks` for the submit buttons). 409 and 413 have their own Arabic messages as well.
- **Changed by D95 (28 Dec 2026):** the short message follows the language of the page. In English: an English message by status, then the API's title. In Arabic: as before. `ApiError.Message(L)` replaces `ArabicMessage`. An open error changes language with the page.
- **Changed by D98 (28 Dec 2026):** on an Arabic page, the API's titles for sign-in, registration and the ID application are in Arabic too (`Api/ApiTitles.cs`). A title that is not in that list is still shown in English.
- **Changed by D110 (30 Dec 2026):** every title that the API can answer with has its Arabic text, and a test fails when a new one has none. The messages on single fields are in plain words in both languages. A title that only names the status, such as "Not Found", is left out, because the message by status already says it.
- **Extended by D134 (31 Dec 2026):** the English pages show about 110 of the API's titles in the site's own words.

### D92. Change-password endpoint
- **Decision:** `POST /api/auth/password`, with a normal access token, changes the password of the signed-in account. The body has `currentPassword`, `newPassword` and, when two-factor authentication is on, `code` (from the authenticator app; a recovery code is not accepted). On success every refresh token of the account is revoked and the answer (200) is a new token pair, so this session goes on and every other one ends when its access token runs out (at most 15 minutes).
  - **Refused with 400, not 401,** so a client does not take a wrong password for an ended session: a wrong current password, a wrong or missing code, a new password that breaks the rules (8 to 128 characters) or equals the current one. Nothing changes then.
  - **Limits:** 10 changes per IP address in 15 minutes (`RateLimits:PasswordPerIp`, `PasswordWindowMinutes`), and 5 wrong passwords or codes per account in 15 minutes; both 429 with `Retry-After`.
- **Why:** the pages offer a password change and the backend has none; forgot-password needs email and stays future work (D27).
- **Added by D103 (30 Dec 2026):** a forgotten password can be replaced with a code by email.
- **Source:** frontend phase, backend gaps in `FRONTEND_GAPS.md`; the user approved the design before it was coded.
- **Affects:** `AuthController`, `PasswordChangeService` (new), `TwoFactorAttemptLimiter`, `AuthRateLimits`, sequence 12, FUNCTION_DIAGRAM module 1, DOMAIN_MODEL_V2, DATABASE_V2 (when a token is revoked; no migration), backend README, `FRONTEND_GAPS.md`. The page itself comes with Settings.
- **Details (as built):**
  - The failures per account are the same counter as the two-factor codes (D86, `RateLimits:TwoFactorFailuresPerAccount`), so a stolen access token gets no extra guesses here. A success resets it. A missing code or an unchanged password is not counted: neither answer says anything about the account's password.
  - With two-factor authentication on, the password and the code are both checked every time and one message covers both, as for turning it off. The code is used up even when the password was wrong.
  - A disabled account gets 401, like on every other endpoint, because its access token is refused first (D30); the 403 of the design remains only for an account disabled during the request.
  - Logged as "Password changed" with the short account reference (D73), never the passwords.
  - Tests: `PasswordChangeTests` (7).

### D93. Frontend scope for the first release
- **Decision:** the "1 January" and "after release" marks in `FRONTEND_GAPS.md` are agreed, with its cut list. If time runs short, the core loop comes first: student registration or ID application, team, submission and result; a company posting a challenge and its evaluation; the Admin's ID review. Company and university self-registration is removed from the pages (Admins add organizations). Forgot password, notifications and the extra student profile fields are future work.
- **Why:** six days are left; the core loop is what the release must show working.
- **Source:** frontend phase; the user accepted the marks and the cut list and set the core loop.
- **Affects:** `FRONTEND_GAPS.md`, PROJECT_PLAN (future work), CHANGE_PLAN.
- **Details (as built):** The foundation is built (D88 to D91); the pages follow one role at a time (CHANGE_PLAN, "Frontend phase"). Student registration and the ID application are built (D98). Students' skills and profile setup (D12) were built on 30 December 2026 (D102).
- **Changed by D96 (28 Dec 2026):** a page that is not finished in time, or has only one language, is left out of the release instead of being shown with sample data.
- **Changed by the user on 29 December 2026:**
  - The release waits until every feature works on the site. The marks "1 January" and "after release", the cut list and "future work" for forgot password, notifications and the student profile no longer apply. Nothing is hidden or left for later.
  - **In the core loop too:** the Admin lists and adds organizations and their representatives, adds and lists evaluators (representatives can too), works through the challenges waiting for manual review, unblocks a challenge the AI blocked, disables and enables accounts, and resets two-factor. The university representative's features follow: representation requests, colleges and majors, category links, college representatives, students, major changes and transfers.
  - **After that:** the rest of the existing backend, then the features that need new backend work, each after the user has approved its design.
  - **Not included:** the offline phone app (D88), cloud storage for ID pictures (D27), supervisors (evaluators do that work, D63), and company or university self-registration.
  - A test compares every endpoint and support hub method with what the site calls, and fails when one has no page, unless it is on a short list with a reason.
  - The order and the status are in CHANGE_PLAN, "Current work order". The new release date comes from the user; the date in D26 stands until then.
  - **Why:** the user wants the first release to be the whole product, not a part of it.
- **Changed by D138 (1 Jan 2027):** the site can be installed on phones and computers. An app whose pages open without a connection, and push notifications, stay out.

### D94. A short grace window for a refresh token that was just swapped
- **Decision:**
  - **Grace window:** a refresh token presented again less than `Jwt:RefreshReuseGraceSeconds` after its swap (default 10; 0 turns it off; a negative value or more than 60 stops the startup) gets the same successor and a new access token, as long as that successor is still active. After the window, or when the successor was itself swapped, signed out or revoked, it counts as reuse and ends every session of the account, as in D29. The window counts from the swap and is never extended. The disabled-account and two-factor checks apply inside it too.
  - **The same successor without storing it:** the database keeps only hashes, so the successor is computed: HMAC-SHA256 of the used token, with a key derived from `Jwt:SigningKey` for this use only. No new column and no migration, nothing readable in the database or in memory, and it works after a restart and with several servers. If the signing key changed in between, the second use counts as reuse.
  - **One change at a time per account:** everything that starts, renews or ends a session (sign-in, refresh, logout, password change, disabling, two-factor reset) first holds the account's row (`SELECT … FOR UPDATE`) and only then reads the sessions.
  - **A sign-in checks the password again:** login, two-factor verify and the setup confirm hold the same row before they issue tokens, and refuse if the password changed since it was checked. The two-factor and setup tokens carry a value computed from the password hash, so they stop working as soon as the password changes.
  - **A used code stays used:** the two-factor code or recovery code is used up before the row is held and saved on its own, so a sign-in refused at that last step does not make it usable again.
  - **If `Jwt:SigningKey` leaks:** change it and then revoke every refresh token; the commands are in `backend/Readme.md`.
- **Why:** tabs of one browser share a refresh token. Seen on 26 December 2026 in Edge against the real backend: restarting the browser with three TalentBridge tabs and "Remember me" on signed the user out in 2 of 3 tries. Two refreshes in the same instant also both succeeded with different tokens (10 of 10 tries), so two sessions went on from one token without the reuse alarm, and a refresh or a sign-in running during a password change could leave a session alive after it.
- **Accepted cost:** someone who presents a stolen token within 10 seconds of its swap gets a working token instead of setting off the alarm. Both sides then hold the same successor, so the alarm goes off when the second of them renews, normally within 15 minutes.
- **Known limitation, solved by D97 (28 Dec 2026):** a tab duplicated without "Remember me" renews minutes later, outside any short window, and still ended the sessions.
- **Source:** the user, after the foundation of the frontend phase; the user approved the design and added the sign-in checks, the used codes and the key-leak steps.
- **Affects:** D29, D86; `AuthService`, `TokenService`, `TwoFactorService`, `PasswordChangeService`, `StaffService`, `AccountLock` (new), `JwtOptions`, `appsettings.json`, the startup checks; sequences 2, 12 and 14, DOMAIN_MODEL_V2, DATABASE_V2 (no migration), FUNCTION_DIAGRAM, USE_CASE_DIAGRAM, backend README, frontend README, CHANGE_PLAN, PROJECT_PLAN.
- **Details (as built, 26 Dec 2026):**
  - `Auth/AccountLock.cs` holds the row in a transaction, or joins the caller's own (appointing a new lead disables the old one inside a transaction). `AuthService.SignInAsync` and `RevokeAllAsync` take the lock as a parameter, so neither can be called without it.
  - Slow work (checking and hashing passwords) is done before the row is held. When the hash differs afterwards, login and the password change check the password once more, because another sign-in may only have hashed the same password again. A login refused here answers 401 like any wrong password; verify and confirm answer 401 "Your password was changed. Sign in again."
  - The value in the two-factor tokens is the claim `pws`: an HMAC of the password hash with its own derived key, checked on every request with such a token and again inside the lock.
  - Confirming the setup after a setup token now turns two-factor authentication on, stores the recovery codes and signs in within one transaction.
  - With the window at 0, successors are random, as before.
  - Of two password changes at the same time, the second answers 400: the current password it sent is no longer the current one.
  - Tests: `RefreshGraceTests` (20) and `TwoFactorPasswordChangeTests` (5) hold the account's row from outside, so each race runs in a chosen order; `ConfigurationTests` for the setting; `frontend.Tests` renews two tabs of one browser at once. In Edge against the real backend, restarting the browser with three tabs kept all of them signed in in 10 of 10 rounds, against 0 of 5 with the window turned off, and two refreshes in the same instant gave the same token 10 of 10 times.

### D95. The whole site in Arabic and English, with a switch in every header
- **Decision:** every layout, public and signed-in, has a switch (العربية / English) in its header. It works at any time without a reload and keeps the typed text, open menus and the current step.
  - The choice is kept in the browser (`tb-language` in local storage) and applied before the page is drawn. It survives a reload, sign-in and sign-out. The default is Arabic.
  - Text is written as `L.T("عربي", "English")`: page titles, placeholders, buttons, validation messages and alt text included. The direction, the alignment, the arrows, and the dates and numbers follow the language.
  - A page that is not translated yet stays fully Arabic and right to left, with its layout, whatever was chosen. A page is never mixed.
  - Text that people write (challenges, feedback, names) stays as typed, with `dir="auto"`.
  - The 27 default categories (D34) keep their English names in the database, because the AI service matches on them. The frontend shows Arabic names through a lookup. A category an Admin adds is shown as typed.
  - Errors: D91, as changed above.
- **Why:** until now only Settings had English, and every other layout forced Arabic, so the site could not be used in English.
- **Source:** the user, 28 Dec 2026.
- **Affects:** the frontend, D91, `FRONTEND_GAPS.md`, the frontend README, CHANGE_PLAN, PROJECT_PLAN. No change in `backend/`.
- **Details (as built, 28 Dec 2026):**
  - Translated: the six layouts and their menus, the shared components, home, sign-in (every step), registration and the students' Settings. 27 pages are still only in Arabic, and the framework's error page only in English; the list is in `FRONTEND_GAPS.md`.
  - `Services/LanguageState.cs` holds the choice, the texts, the dates and numbers and the category names. A page is marked with `@attribute [Translated]`, and everything with text inherits `TranslatedComponent` or `TranslatedLayout`, which redraw it when the language changes. `Shared/PageLanguage.razor` (in `Routes.razor`) decides the language of each page before it is drawn, saves the choice and sets `lang` and `dir` on `<html>`.
  - Before the page is drawn, `js/app.js` sets the saved language, but only on pages that the server marked with `data-translated`, so an Arabic page never starts from the left.
  - When English is chosen, a page that is only in Arabic shows a short Arabic note above it. Without it the switch would seem broken there.
  - Dates use the Jordanian month names (28 كانون الأول 2026) and British order in English (28 December 2026). Digits are 0 to 9 in both languages, as the pages already had them.
  - The browser writes its own form messages ("Please fill out this field") in the browser's language, so `js/app.js` replaces them with texts in the page's language.
  - The photo on home, sign-in and registration has Arabic handwriting in it; the English pages use a copy without it (`hero-reference-en.jpg`).
  - The design prototype's university and major lists got English names; a search finds both. They are replaced with the API's lists, whose names are shown as stored.
  - The box shown when the connection to the server is lost is our own (`Components/ReconnectBox.razor`), in both languages, since 28 Dec 2026. There is no C# without the connection, so it holds both texts and the CSS shows the one of the page.
  - Tests in `frontend.Tests`: `TranslationTests` reads the source of every marked page, layout and shared component and fails on Arabic text outside `T(...)`; it also draws the marked pages and all the layouts in both languages and fails on a word of the other one. `LanguageTests` checks the choice, dates, numbers and that the 27 names match the backend's list. In Edge against the real backend: 29 checks, among them typed text and the current step kept in every sign-in step and in registration.

### D96. No page with sample data or only one language in the release
- **Decision:** before the release, every page that still shows sample data, or has only one language, is removed from the menus and cannot be opened by its address.
- **Why:** a visitor cannot tell sample data from real data, and a page in one language breaks D95.
- **Source:** the user, 28 Dec 2026.
- **Changes:** D93 (what happens to a page that is not finished in time).
- **Changed by the user on 29 December 2026:** the rule for the release stays: real data and both languages on every page. But no page is taken out or hidden to reach it: the release waits until every page is finished (D93). An old design page is removed only when its real replacement works.
- **Affects:** `FRONTEND_GAPS.md` (the list of pages with their state), CHANGE_PLAN, PROJECT_PLAN.
- **Details (as built, 28 Dec 2026):** applied to the two translated pages that had sample data. The home page cannot be removed, so its sample challenges and its zero counters are gone and the rest stays. Settings shows only what works: the account (name, email, account type), the appearance and the language. The other pages: before the release.

### D97. Duplicated tabs share one session on the frontend's server
- **Decision:** only for sign-ins without "Remember me". "Remember me" stays as it is (D90, D94).
  - Each sign-in gets a random session ID, stored with the refresh token in the protected session storage. Duplicating a tab copies both.
  - The frontend's server keeps, for each session ID, the newest token pair, one renewal lock and the open tabs. Tabs with the same ID renew once, and every open tab gets the new pair and saves it in its own storage. A tab that slept or reloaded takes the newest pair from there before it calls the API.
  - An entry belongs to one browser, by a random cookie: `tb-browser`, HttpOnly, SameSite=Lax, Secure outside Development. If the cookie does not match, the newer token is never handed out: the tab uses its own, so the backend's reuse protection still works.
  - Signing out, or a refused token, ends every tab with that ID. A new sign-in in a duplicated tab gets a new ID and leaves the other tab alone. A password change passes the new pair to the tabs with the same ID.
  - Entries end at sign-out or when the refresh token expires, with a configurable maximum (`Sessions:MaxTabSessions`, default 10,000). The oldest with no open tab goes first.
  - Tokens, session IDs and the cookie are never logged.
- **Why:** a duplicated tab has a copy of the refresh token. The first renewal in one tab makes the other's copy old, and when that one renews, the backend takes it for theft and ends every session of the account (seen in every try on 26 December 2026).
- **Not chosen:** one sign-in for all tabs that ends when the browser closes. On shared university computers, closing the tab must still end the sign-in.
- **Known limitation:** a tab that slept through a renewal and then a restart of the frontend must sign in again, and this ends the account's other sessions.
- **Known limitation, found while testing:** closing the tab ends the sign-in for every new tab, but "Reopen closed tab" (Ctrl+Shift+T, tried in Edge) brings the tab back with its session storage, and it is signed in again. This comes from keeping the session in the browser's session storage (D90). On a shared computer the user has to sign out or close the browser.
- **Changed by the user on 29 December 2026:** the reopened tab gets a design of its own, sent to the user before anything is built (CHANGE_PLAN, part 7). Until then it stays a known limitation.
- **Changed by D109 (30 Dec 2026):** solved. The server now also knows which pages were closed, and ends the session a minute after the last one. The first known limitation is smaller: a tab that slept for more than 8 hours before the restart must sign in again too, but the account's other sessions go on.
- **Source:** the user, 28 Dec 2026.
- **Changes:** D90 (what is stored, and where the newest pair is), D94 (its known limitation).
- **Affects:** the frontend, its README, CHANGE_PLAN, PROJECT_PLAN. No change in `backend/`.
- **Details (as built, 28 Dec 2026):**
  - `Auth/TabSessions.cs` is the list on the server, `Auth/BrowserKey.cs` the cookie. `App.razor` reads or sets the cookie and passes it to the interactive part like the user's address (D88), encrypted by Blazor. `AuthSession` and `ApiClient` use the list, and `SessionGate.razor` runs news from another tab on this tab's own connection.
  - After a sign-out the ID stays in the list, without tokens, until the last refresh token would have expired. A tab that slept is then told that the session ended. Otherwise it would send its old token to the API, and that would end the account's sessions on other devices.
  - A tab with another cookie goes on alone under a new ID, and takes a place in the list only once the API has accepted its token, so opening a copy again and again cannot push out other sessions.
  - A session pushed out of a full list while its tabs are open keeps working: before each renewal the tabs look it up again.
  - Leaving the page or closing the tab does not cancel a renewal that was already sent, so its answer reaches the other tabs. This holds with "Remember me" too.
  - A renewal without "Remember me" no longer deletes a session that another tab of the browser remembers.
  - `ApiClient.ChangePasswordAsync` holds the renewal lock, because the API ends every older token when the password changes. Its form comes with the Settings pages.
  - The list is in one server's memory. With several frontend servers, a browser must always reach the same one, which Blazor Server needs anyway.
  - Tests: `TabSessionTests` (36) against a backend that counts every second use of a token, checked with ten faults planted in the code, all noticed. In Edge against the real backend with 1-minute access tokens: duplicating the tab and letting both renew kept both signed in in 10 of 10 rounds, with exactly one new token per renewal; two tabs at once, a tab that slept, the stored session copied to another browser, signing out, a password change and closing the tab behaved as above, and the browser's own "Duplicate tab" command copies the session as expected.

### D98. Student registration: one form, the chosen university decides the way
- **Decision:** `/register` and `/apply` are one page, for students only, with only the fields the backend has.
  - The student picks the university first. At a partner university they register with the university email, and the account opens at once (sequence 1). At any other one, also one they type because it is not in the list, they attach a picture of their university ID, and an Admin decides (sequence 9). `/apply` starts with the picture.
  - The major is optional.
  - Afterwards the page shows the result and leads to sign-in, with the email filled in. Registering does not sign in by itself.
  - What the backend would refuse, the page says before it sends: another email domain, two different passwords, the size and type of the picture (D57). The backend still checks everything.
- **Why:** a student cannot know whether the university is a partner, so the page finds out and asks for the right thing.
- **Source:** step 4 of the frontend phase, and sequences 1 and 9. The details were chosen while building the page, for the user to review.
- **Changes:** D91 (the API's titles in Arabic).
- **Affects:** the frontend, its README, `FRONTEND_GAPS.md`, CHANGE_PLAN, PROJECT_PLAN. No change in `backend/`.
- **Details (as built, 28 Dec 2026):**
  - **Lists:** `Shared/SearchField.razor` narrows a list while the student types. It works with the mouse, by touch and with the keyboard, and it can keep a name that is not in the list. With fewer than 50 universities the whole list is loaded once and searched in the frontend, so "الاردنيه" finds "الجامعة الأردنية". From 50 on the API searches, and it does not take these letters for the same.
  - **Picture:** its type is read from the first bytes, and the file's own name is not sent. It reaches the frontend's server in pieces of 64 KB while the button shows the percentage. A 4 MB picture took 20 seconds instead of 30 over a connection with 100 ms each way. The call to the API may take 90 seconds (`Api:UploadTimeoutSeconds`), because the API waits up to 30 seconds for the check of the ID (D59).
  - **Errors:** `Api/ApiTitles.cs` holds the Arabic of the API's titles. A test fails when one of them is no longer in the backend's code.
  - **Nothing typed gets lost on a slow connection.** Two faults were found and fixed; sign-in had them too. Fields that got their value back on every key lost letters: with 100 ms each way, a password typed at normal speed was wrong 5 times out of 5. And Blazor's `FocusOnNavigate` took the focus out of a field in use a moment after the page appeared; `Shared/FocusTitle.razor` replaces it.
  - The header, which stays at the top, no longer covers the result or a field that gets the focus. `js/app.js` and the styles are served with `Cache-Control: no-cache`, so a new release does not run with an old script from the browser's cache.
  - In dark mode the browser's focus ring was almost black on dark blue (about 1.1 to 1), so a keyboard user could not see which button or link was active. It is white there now, on the whole site.
  - **Tests:** 127 new ones in `frontend.Tests`. bUnit (MIT, only in the test project) fills in and sends the pages' forms without a browser. 49 faults planted in the code were all noticed. In Edge against the real backend, 77 checks: both ways up to the Admin's decision, the keyboard alone, refused pictures, a slow connection, an ID check that does not answer, three widths, both languages.
  - **Approved by the user (29 Dec 2026):** the major stays optional, and registering does not sign in by itself.
  - **University names in both languages, approved by the user (29 Dec 2026), to be built with the Admin's ID review page:** a university's name is stored in one language, so a student who types it in the other language does not find it. A name in both languages, for example "الجامعة الأردنية - University of Jordan", would solve it without a change in `backend/`, but the ID check has to learn it first. `check_university` in `ai/id-service` compares the card with one language only, the one with more letters in the name, so an Arabic card with a little English on it would get the note "The university's name was not found on the card", which is wrong. The same function has another gap: when the name begins with "الجامعة", an Arabic card of another university gets no note. Both were tried on 28 Dec 2026. They are only notes; the Admin decides.
- **Changed by D100 (29 Dec 2026):** the form has two steps: the university and the email address with its code, then the name, the password, the major and the picture of the ID.
- **Changed by D116 (29 Dec 2026):** university names in both languages are built, and both gaps of `check_university` are closed.

### D99. The website as a container, and a staging site on the test VM
- **Decision (the user's):**
  - The website gets a Docker image (non-root, with a health check) and a service in `docker-compose.yml`. Its Data Protection keys get a volume of their own, which is part of the backup and the restore. CI builds the image.
  - The test VM runs the whole platform at https://10.0.20.5, so every finished part can be tried there. `docker-compose.staging.yml` adds nginx, the only service with public ports: 443 for the site, and 80, which only redirects. The certificate is self-signed and made on the VM. Production mode, the real startup checks, both AI services.
  - One command moves the VM to a given commit: images, backup, migrations, start, then the home page, a sign-in and `/health`. If a check fails, it puts the previous version and its database back.
  - The data stays between updates, and the volumes are never deleted unless the user asks. A script makes invented test data through the API, and a reset command makes it again. The user has an Admin account of their own; the script uses another one.
  - From now on, every finished part with green CI goes to the VM, and the user is told what to test there and with which account.
- **Why:** some faults show only behind a real proxy, over a real network and in Production mode. They should be found while a part is new, not at the release. It must be HTTPS, because the cookie `tb-browser` (D97) is `Secure` outside Development.
- **Source:** the user's instructions of 29 Dec 2026. The details below were chosen while building it.
- **Changes:** extends D74, D78, D79 and D80.
- **Affects:** `backend/Readme.md` (Docker, Staging site, Reverse proxy, Backups, Deployment checklist, CI), the frontend README, CHANGE_PLAN, PROJECT_PLAN. No change in the backend's code, endpoints or tables.
- **Details (as built, 29 Dec 2026):**
  - **Website:** `4. frontend/Dockerfile`, like the backend's: the `app` user, port 8080, keys in `/data/keys` (mode 700). `GET /health` says that the server is up. `Hsts:MaxAgeDays` is new. **Found on the way:** a published site had no `_framework/blazor.web.js` when the packages are restored before the pages are copied, as Docker images do. Such a site opens, but nothing on it works. `RequiresAspNetWebAssets` in the project file fixes it.
  - **nginx** replaces `X-Forwarded-For` with the visitor's address, because nothing stands in front of it, passes WebSockets, and logs paths without their query string, which holds Blazor's connection token (D73). The backend and the database have no public port; the website has none at all.
  - **`deploy/staging/staging.sh`** keeps everything in `~/talentbridge-staging`: one folder per version, the settings and secrets it made on the VM, the certificate and the backups. The Compose project is `talentbridge-staging`. The images are named after the commit, the AI images after the content of `ai/`, so the AI services are rebuilt and restarted only when it changed.
  - **The order of an update** differs from the user's list in one point: the images are built first, while the site still runs, and the backup is made after that, with the site stopped. So nothing that is entered during the build is lost when the old version is put back.
  - The new version's own script does the update, so its checks fit it. A version that does not contain the installed one is refused, because the database may be newer than its code. After an interruption, `rollback` puts the old version back.
  - **The check** uses a real browser (Playwright with Chromium, in a container), because an answer from the API says nothing about the pages: without Blazor's script or WebSockets the API works and the site does not.
  - **Test data** (`deploy/staging/seed.py`, Python alone): a partner university with two colleges and four majors, its lead, a representative and an evaluator of one college (added on 30 Dec 2026, so that every role has an account), a university that is not a partner, a company with a representative and an evaluator, two students, an ID application with a drawn student card, an open challenge, and a closed one with two submissions. The evaluator posts the challenges, so the script needs no two-factor codes but its own Admin's. Every item is made once and remembered, so later parts can add theirs. `reset` empties every table except the Admin accounts and their two-factor authentication.
  - **Secrets** are made on the VM and stay there. The passwords are in `~/talentbridge-staging-accounts.txt` and `test-data.json` (both chmod 600). The key that opens the backups is on the VM too, because the rollback needs it; that is acceptable only for invented data.
  - **The VM's processor is old** (an Intel i3-3227U, two cores, without AVX2), which two settings take into account. The text AI needs 7 to 15 seconds for one text there, so it gets 30 seconds (`Ai__TimeoutSeconds`; the default stays 10). The ID AI does not read the text on the card (`ID_AI_OCR=false`): that took over 3 minutes for one card, and starved the text AI meanwhile. The rest of the ID check takes 12 seconds.
  - **Found on the way:** without AVX2 the ID AI ended with an illegal instruction at every picture, because EasyOCR's compressed model needs it. The service now loads the full model there and logs a warning (`ai/id-service`). The real server needs a processor with AVX2.
  - **Also found, with the first real data (29 Dec 2026):** the first challenge after a start waited until the text AI had computed the vectors of all 27 categories, 22 seconds on this processor, and so passed its 30 seconds. The service computes them at the start now, before it reports that it is healthy (`ai/text-service`).
  - The VM's network loses packets, so looking up a name fails now and then. The script tries each build and download up to ten times.
  - **Tested on the VM** with a second, separate copy of the site:
    - Installing; signing in from another computer over HTTPS and WebSockets (10 of 10 checks); the limit on wrong passwords stopped one computer and not the other.
    - A complete update in about 5 minutes, a reset in about 5 minutes. The students, accounts, challenges, submissions and two-factor events were the same before and after the update.
    - A version whose sign-in is broken and that damages the database: noticed by the check, and the old version came back with exactly the database it had.
    - A version that cannot be built, and one that does not contain the installed version: refused, nothing changed.
    - The update ended by force in the middle of the start: every other command refused, and `rollback` put the old version back.
    - A restore with a wrong key: it stopped before anything was stopped or deleted.
- **Extended by D108 (30 Dec 2026):** `staging mailbox <address>` prints the newest email to an invented person, and a reset of two-factor authentication by email takes 15 minutes there instead of 48 hours.
- **Changed on 30 Dec 2026:** the browser check waits up to 2 minutes for each step, not 45 seconds. The VM shares its processor with others. In a slow moment the first page needed 100 seconds for its live connection, and a good update was undone.
- **Extended by D122 (30 Dec 2026):** the backend and the model download have a second name server, and `staging check-email [times]` signs in to the mail service without sending an email.
- **Changed by D127 (30 Dec 2026):** the site is at https://10.0.30.20. The containers start one after the other, and the AI services are stopped while an update builds images.
- **Extended by D133 (31 Dec 2026):** its test data script and browser check are used for the showcase on the real site too.

### D100. A code confirms the email address before a registration or an ID application
- **Decision (the user's):** nobody gets an account or sends an ID application without proving that the email address is theirs.
  - `POST /api/auth/email-code` makes the checks of a registration, sends a 6-digit code and answers with a random attempt ID. `POST /api/auth/email-code/confirm` takes that ID and the code, and gives a signed proof for the address, valid for 1 hour. `POST /api/auth/register` and `POST /api/verifications` require it and keep all their own checks.
  - A code works only with its own attempt, once, for 15 minutes and with at most 5 tries. A new code cancels the old one. Attempts are deleted after 24 hours.
  - Limits: 60 seconds between two codes, 5 per address in an hour and 10 in a day; per IP address as for registrations, and 100 in a day; for the whole site 270 in a day. Brevo allows 300, and the staging site, which uses the same account, is limited to 20.
  - If the email cannot be sent, the student is told and can try again. If email is not set up, registration is refused and the backend says so at startup. The check is never skipped.
  - The page has two steps, and a reload or a lost connection goes on at the same one.
- **Why:** with only the domain checked, anybody could open an account with an address of a partner university that belongs to somebody else, or block a real student's address (D8). And a decision about an ID application is worth nothing if the address is not the applicant's.
- **Source:** the user's instructions of 29 Dec 2026. The details below were chosen while building it.
- **Changes:** D8, D9, D27, D72 and D98.
- **Affects:** DATABASE_V2 (`EmailConfirmations`), DOMAIN_MODEL_V2, SEQUENCE_DIAGRAMS (flows 1, 9 and 15), FUNCTION_DIAGRAM, USE_CASE_DIAGRAM (UC58), `backend/Readme.md`, Swagger, the frontend and its README, CHANGE_PLAN, PROJECT_PLAN.
- **Details (as built, 29 Dec 2026):**
  - **Code:** six digits from the secure random generator. Only an HMAC-SHA-256 of the attempt ID and the code is stored, with a key derived from `Jwt:SigningKey`, so a copy of the database does not give the codes away. A try is counted before the code is compared, in one statement, so requests at the same moment get no extra tries. Digits from an Arabic keyboard, spaces and dashes are accepted. Codes are in no log at any level; a test reads them all.
  - **Proof:** a JWT with its own audience (`<Audience>.email-proof`), like the two-factor tokens: the rest of the API refuses it, and it takes no other token. The answers "Confirm your email address first." and "The confirmation of your email address has expired. Confirm it again." are 403.
  - **Exact limits:** codes are counted from the table while a lock in the database is held, so requests at the same moment cannot pass a limit together, also with several servers. The count per IP address is in memory. An address in `RateLimits:TrustedNetworks` gets 1,000 a day instead of 100. From 80% of the site's total on, the log has a warning.
  - **An email that was certainly not sent** does not count and leaves the last code working. One that may have arrived (the connection broke while it was on its way) counts.
  - **Sending:** MailKit, behind `IEmailSender`. TLS is required: a server that does not offer it gets neither the login nor the email. Server, port, login, key, sender name and address are settings, so another mail service needs no code. `dotnet backend.dll send-test-email <address> [ar|en]` sends a test email and shows what the mail server said.
  - **The email** is in the language of the page, as text and HTML: the code, how long it lasts, and what to do if one did not ask for it. No link and no picture.
  - **Without a mail server:** in Development emails go to files in `App_Data/emails`; outside Development that setting stops the startup. A test site can have `Email:TestFolder`: only for addresses ending in `.test`, which cannot exist, so its script can read the codes of its invented students.
  - **Page:** what was confirmed is kept in the tab's session storage, encrypted (as in D90). The name, the passwords and the picture are not kept there. A proof that ran out leads back to the first step, with everything typed still there. The API's titles about the code stand alone, without the message by status above them (D91).
  - **Tests:** 44 new ones in `backend.Tests` against a fake mail server and a real SMTP conversation, and 29 for the page. In Edge against the real backend: both ways in both languages, reloads in both steps, a wrong code, an address corrected, Arabic digits, phone width and dark mode. Together 19 checks in Edge, and 16 with requests sent at the same moment. All 259 backend and 330 frontend tests pass.
- **Extended by D103 (30 Dec 2026):** the same codes also let somebody choose a new password. A code works only for what it was sent for.
- **Extended by D108 (30 Dec 2026):** the same codes are also for a lost phone, and an email with a link follows.
- **Changed by D122 (30 Dec 2026):** a mail server that cannot be reached is tried again within the time limit, and what a test site keeps in its folder no longer counts towards the day's total.

### D101. The student's pages, and the major in `GET /api/auth/me`
- **Decision:**
  - The student's pages show real data: `/dashboard`, `/challenges`, `/challenges/{id}`, `/team` and `/team/{id}`, `/team/{id}/solution`, `/projects`. With them a student finds a challenge, forms a team, invites others, asks to represent the university, sends the link to the solution and reads the result with its feedback.
  - `GET /api/auth/me` also gives a student the major, its college and `mayChooseMajor` (the user's answer of 29 Dec 2026). It is true while no major is set and the student may choose it themselves, so not for one whose ID an Admin checked (D56). For the other roles the three are null. No table changes.
  - The home page offers the choice of the major while `mayChooseMajor` is true and the university has a list.
- **Why:** the core loop starts with the student (D93), and nothing told the site whether a student already had a major.
- **Source:** the user's work order of 29 Dec 2026, part 3a. The details below were chosen while building it, for the user to review.
- **Affects:** SEQUENCE_DIAGRAMS, FUNCTION_DIAGRAM, USE_CASE_DIAGRAM (UC47), Swagger, the frontend and its README, `FRONTEND_GAPS.md`, CHANGE_PLAN, PROJECT_PLAN.
- **Details (as built, 29 Dec 2026):**
  - **Addresses:** a challenge, a team and a solution each have their own address, and the filters of the list are in the address too. Back, a reload and a shared link show the same thing. The old design addresses `/challenge-details` and `/submit-solution` are gone.
  - **Times** are shown in the browser's time zone (`Services/VisitorClock.cs`), and in Amman's when the browser gives none, because the API's times are UTC and the server may run anywhere.
  - **Recommended challenges** load on their own, because the AI orders them and may take longer. When the AI does not answer, the page says that these are the newest challenges instead.
  - **What cannot be undone** (leaving a team, removing a member) is asked once more, in the button's place. When the API refuses an action, the page reads the team again, because it has changed in the meantime.
  - **The solution is one link,** as in the backend. The design's fields for a repository, a video and a demo are gone. The link can be replaced until the deadline or the start of the review.
  - **Pictures:** challenges have none, so the site shows an icon and a colour for the main category.
  - **Taken out of the design** because nothing stands behind it: the box "Chat with AI", and searching for companies and universities. The search field at the top searches the challenges.
  - `/profile` and `/notifications` still show the design's sample data; they come with parts 6 and 7. (Built on 30 December 2026: D121, D104.)
  - **Tests:** the new fields in `backend.Tests`; 204 new tests in `frontend.Tests`. In Edge against the real backend: 39 checks from an empty list to a result with feedback, both languages, three widths and dark mode.

### D113. Pages for challenge checks, organizations, their people, and accounts
- **Decision:**
  - `/admin/challenges` shows the challenges that wait for a person, because the automatic check did not work, and the blocked ones. `/admin/challenges/{id}` opens or blocks one by hand, with a reason, or unblocks it.
  - `/admin/organizations` lists and adds companies and universities. `/admin/organizations/{id}` adds representatives and evaluators, moves a college's representative, renames an evaluator, and disables, enables or resets the two-factor authentication of each of them.
  - `/admin/users` ("Accounts") does the last three for any account by its email, students included. (Since D106 on each row of a list, without typing an email address.)
  - The Admin's menu shows how many challenges wait. The search field at the top searches the organizations.
  - `/company/people` and `/university/people` show representatives the people of their own organization. A company's representatives manage all of its evaluators. A college's representatives manage those of their college, and the lead those of a college without an active representative (D64), and the colleges' representatives (D55).
- **Why:** companies and universities can only be added by an Admin, and a challenge that could not be checked stays invisible until a person decides (D16).
- **Source:** the user's work order of 29 Dec 2026, part 3b. The details below were chosen while building it, for the user to review.
- **Affects:** the frontend and its README, `FRONTEND_GAPS.md`, CHANGE_PLAN, PROJECT_PLAN. No change in `backend/`.
- **Details (as built, 29 Dec 2026):**
  - **First passwords:** the Admin gives the new account a first password, and the page suggests one (four groups of four letters and digits from a secure random generator, none that look alike). It is shown once, after the account was made, because the platform sends no email about it.
  - **The reasons** of the automatic check are shown in the language of the page (`Data/ReviewReasons.cs`). A test compares them with the backend's rules and the text AI's notes. What an Admin wrote is shown as written.
  - **A university** can be a partner only with an email domain, as in the backend. The page says that a test email must have reached a real address there first (D100).
  - **The own account** cannot be disabled or reset on the Accounts page.
  - **No list of all accounts:** the API has none. It is one of the designs that wait for approval (D106). (Built on 30 December 2026.)
  - The representatives' pages offer only what the API allows, and the design's page for supervisors is gone: evaluators do that work (D93).
  - Changing an organization, naming a new lead and changing a challenge's text come with part 6.
  - **Tests:** 97 new ones in `frontend.Tests`. In Edge against the real backend: 20 steps from an empty queue to a disabled student, both languages, three widths and dark mode; and 8 steps on the representatives' pages, as a company's representative, a university's lead and a college's representative.
- **Extended by D135 (31 Dec 2026):** an Admin's page of a challenge says when approving its text asks a university, answers for a university without an active lead representative, and can withdraw a challenge that never opened.

### D114. Pages to post a challenge and follow it, and the same new skill twice
- **Decision:**
  - Companies and universities get the same pages for their representatives: `/company/challenges` and `/university/challenges` (what the organization posted, by status, with a search), `/new-challenge`, `/challenges/{id}` and `/solutions/{id}` below the same start.
  - The page of a challenge says where it stands and what happens next. When it is blocked, it shows why. Below that are the solutions: the winner first, then the best scores.
  - A solution shows its link, the team with its email addresses, every evaluation with score and feedback, and the rewards. Representatives only read it: evaluators score and choose the winner (UC16).
  - **A challenge can be changed on its page** until it is closed. This moves one point of part 6 forward, because a blocked challenge could not be corrected otherwise. Closing a challenge and choosing its categories stay in part 6.
  - **The same new skill twice:** new skills are added by one request at a time, so two challenges that bring the same new skill at the same moment both succeed. The second one uses the skill that the first one has just added (the user's answer of 29 Dec 2026).
- **Why:** the core loop needs challenges from real organizations (D93). The new skill gave one of the two posters a 500 error, because skill names are unique.
- **Source:** the user's work order of 29 Dec 2026, part 3c. The details below were chosen while building it, for the user to review.
- **Affects:** DATABASE_V2 (Skills), sequences 3 and 10, D35, the frontend and its README, `FRONTEND_GAPS.md`, CHANGE_PLAN (also the list for the Word documents), PROJECT_PLAN. No table, endpoint or setting changes.
- **Details (as built, 29 Dec 2026):**
  - **The form checks the template first:** the number of words, objectives and criteria that the backend asks for (D41) is checked before sending, with a message at each field, because such a challenge would only be blocked. A test compares the numbers with the backend's. Texts that are repeated or only fill space are found by the backend.
  - **Time:** posting can take long while the AI reads the challenge, so this call may take 90 seconds, like an upload. The deadline is typed in the visitor's time zone.
  - **After a change** the challenge is checked again. One whose deadline has passed can be changed without a new deadline.
  - **Reasons of an earlier check:** the backend keeps the last reasons when a text is changed while the AI does not answer, and when an Admin opens the challenge. Only Admins still see them then, marked as coming from an earlier check.
  - **University:** the lead chooses the college. A college's representatives post for their own college and can only read the challenges of the other colleges (D64). "Only students of our university" is offered to partner universities.
  - **The lock** is a PostgreSQL advisory lock that ends with the transaction. It is taken only when a skill is new, and after the AI has answered, so a slow check holds up nobody.
  - **Removed:** the design's pages for posting and for solutions, with their sample data, and what only they used. Fields without anything behind them in the backend are gone: attached files, a start date, a date for the results, and prizes before there is a winner. What a winner gets can be written in the text; the reward is recorded with the winner.
  - **Tests:** one new test in `backend.Tests` saves challenges with the same new skill at the same moment; without the change it fails with 500. 94 more tests in `frontend.Tests`. In Edge against the real backend: 22 checks from an empty list to a winner with a reward, as a company, a university's lead and a college's representative, in both languages, three widths and dark mode.
- **Extended by D135 (31 Dec 2026):** the form, the list and the page of a company's challenge for one university, which that university has to accept.

### D115. Pages for evaluators: score, reject and choose the winner
- **Decision:**
  - `/evaluator` shows the challenges whose solutions can be scored now, with how many still wait or that the winner can be chosen, and the challenges that are still running.
  - Evaluators post challenges and follow them on the same pages as representatives (D114), at `/evaluator/challenges`, `/evaluator/new-challenge` and `/evaluator/challenges/{id}`.
  - `/evaluator/solutions/{id}` is where they work: start the review, score from 0 to 100 with "what worked well" and "what to improve", change the own score until the result is out, reject a solution that is not valid and change the reason later, and choose the winner with one to ten rewards.
- **Why:** this closes the core loop (D93): only evaluators score and choose the winner (D14, D48 to D50), and they had no page at all.
- **Source:** the user's work order of 29 Dec 2026, part 3d. The details below were chosen while building it, for the user to review.
- **Affects:** the frontend and its README, `FRONTEND_GAPS.md`, CHANGE_PLAN, PROJECT_PLAN. No change in `backend/`.
- **Details (as built, 29 Dec 2026):**
  - **Order:** on a challenge, the solutions without a score come first. The winner can be chosen only when every other solution has a score or is rejected (D49); the page lists those that still wait, with links. It also says when another solution has a higher average, but does not prevent the choice.
  - **While scoring**, the challenge's evaluation criteria are listed above the form. The form has one score for the whole solution, as in the API.
  - **What cannot be undone** (rejecting, the winner) opens a small form first, which says so.
  - **Rewards:** a cash reward needs an amount, a prize may have one, and the others have none, as in the backend. There is no currency field, so the example in the description names it.
  - **Two evaluators at the same time:** after every action, and after every one that the API refused, the page reads the solution again. What was typed stays.
  - **The own score:** the API names the evaluator of each score but does not say which one is signed in. The page finds it by the name. With two evaluators of the same name, the API's refusal tells them apart, and the typed texts are kept for the own score. An ID in `GET /api/auth/me` would make this simpler; that would be a change of the backend, so it was not made.
  - **Company or university:** an evaluator may not read the organization. The sign-in asks for the public list of colleges instead, which only universities have.
  - Closing a challenge, its categories and an evaluator's Settings come with part 6.
  - **Tests:** 50 new ones in `frontend.Tests`. In Edge against the real backend: 25 checks from the deadline to the winner, with two evaluators at the same time and with evaluators of two colleges, in both languages, three widths and dark mode.

### D116. The Admin's review of ID applications, and university names in both languages
- **Decision:**
  - `/admin/applications` lists the ID applications: those that wait first, the oldest at the top, then the approved and the rejected ones. `/admin/applications/{id}` shows the picture of the card next to what the student typed, what the ID check noticed (D59) and earlier attempts of the same email. There the Admin approves, with the university and the major that are on the card, or rejects with a note.
  - A university's name may be written in both languages, for example "الجامعة الأردنية - University of Jordan". Students find it by either name. The form for an organization asks for it. No database change.
  - The ID check compares the card with every word of the name that is in the same script as a text on the card. One word that is found is enough. "الجامعة" with its article no longer counts as such a word.
- **Why:** an application could only be decided through the API. An Arabic card with a little English on it got a wrong note when the name was in both languages, and a card of another university got none when the name began with "الجامعة" (D98).
- **Source:** the user's work order of 29 Dec 2026, part 3e and "Answers to the open questions". The details of the pages were chosen while building them, for the user to review.
- **Changes:** D59 (how the university's name is compared) and D98 (names in both languages).
- **Affects:** the frontend and its README, `ai/id-service` and its README, `FRONTEND_GAPS.md`, CHANGE_PLAN, PROJECT_PLAN. No change in `backend/`.
- **Details (as built, 29 Dec 2026):**
  - **The picture** comes over the page's own connection. It gets no address that can be opened again, and the browser does not store it. It can be enlarged to its own size.
  - **University:** a typed name is compared with the list. Names that share a word (but not "University" or "جامعة") are offered first, also partners, whose students register with their email instead. When there is a similar name, nothing is chosen for the Admin; otherwise adding it as a new university is. The API adds it with the name that the student typed, so the page says how to add it under a better name first.
  - **Major:** the student's major is filled in, also at another university when it has one with the same name (D67). It can be corrected, but not removed, because the API keeps the student's own choice when none is sent.
  - **Reasons:** what the check noticed is shown in Arabic too. `IdCheckReasonsTests` compares the texts with the service's source, so a new reason fails a test until its Arabic is there.
  - After a decision the page leads to the next application that waits. When another Admin decided first, it says so and shows that decision.
  - **The Admin's home page** shows both queues, applications and challenges, instead of invented numbers. With it the last sample data of the Admin's pages is gone. It was planned with part 6; statistics come with part 7 (D105).
  - **Tests:** 75 new ones in `frontend.Tests` and 9 in `ai/id-service`, of which 3 fail without the fix. The real ID service was tried with made-up cards: a name in both languages with an English and an Arabic card (no note), a card of another university (the note) and another person's card (suspicious). In Edge against the real backend: 26 checks, in both languages, three widths and dark mode.

### D117. Pages for university representatives: team requests, colleges and majors, students, transfers
- **Decision:**
  - `/university/requests`: the teams that ask to represent the university (D47). A representative sees the team, its members and the challenge, then approves or declines. Tabs for waiting, approved, declined, and "Ended without an answer".
  - `/university/colleges`: colleges and their majors, and the field (challenge category) that each major is linked to.
  - `/university/students`: the students, what each of them took part in, and a form to change a major.
  - `/university/transfers`: requests to move a student to a major of another college, with accept, decline and cancel.
  - What a representative may do follows D55, D56 and D66:

    | | Lead representative | College representative |
    |---|---|---|
    | Team requests | All | Teams whose leader studies in the college |
    | Colleges | Adds and renames | Sees them |
    | Majors | All | Those of the own college |
    | Students | All, by college | Those of the own college |
    | Change of a major | Directly, to any major | Directly inside the college; for another college it becomes a transfer request |
    | Transfers | Accepts, declines, cancels | Accepts or declines those to the college; cancels those from it |
  - An Admin gets the colleges and the students of a university too, at `/admin/organizations/{id}` and `/admin/organizations/{id}/students`.
- **Why:** all of this could only be done through the API. A university that comes from an ID application (D53) has no representatives at first, so somebody else has to be able to add its colleges and correct its students' majors.
- **Source:** the user's work order of 29 Dec 2026, part 3f. The details of the pages were chosen while building them, for the user to review.
- **Changes:** no earlier decision. The old page `/university/requests`, on which a university "published" the challenges of companies, is gone: the platform never worked that way.
- **Affects:** the frontend and its README, `FRONTEND_GAPS.md`, CHANGE_PLAN, PROJECT_PLAN. No change in `backend/`.
- **Details (as built, 29 Dec 2026):**
  - **Team requests:** the challenge can be read before answering, and declining asks once more. When the team took its request back, or somebody else answered first, the page says so. A request that waits while its team is finished can no longer be answered: it has its own tab and is not counted.
  - **Majors:** the form is the same for all cases and says before saving whether the change works at once, becomes a request, or cancels a transfer that waits. A major that a student, a transfer or an ID application uses cannot be removed, only renamed. A college cannot be removed, because the API has no such action. A major without a field is marked, because recommendations then use only its name (D55).
  - **Transfers:** the notes that the backend writes itself are shown in Arabic too (`Data/TransferNotes.cs`).
  - **College representatives** are added, moved and disabled at `/university/people`, built with D113.
  - **Home page:** `/university` shows the requests and transfers that wait and the university's open challenges, instead of invented numbers. It was planned with part 6; statistics come with part 7 (D105). The sidebar shows how many requests and transfers wait, and scrolls on a low screen.
  - Still with sample data until their parts: the university's profile (part 6) and notifications (part 7). (Built on 30 December 2026: D121, D104.)
  - **Tests:** 90 new ones in `frontend.Tests`. In Edge against the real backend: 35 checks as the lead, two college representatives, a student and an Admin, in both languages, three widths and dark mode.
- **Extended by D135 (31 Dec 2026):** the lead's home page and sidebar show the companies that wait for an answer, and `/university/collaborations` has the requests and what came of them.

### D118. Closing a challenge, its fields, and the rest of the Admin's work
- **Decision:**
  - **Everyone who posts** (representatives and evaluators of companies and universities) closes an open challenge on its page and chooses its fields (categories, 1 to 5).
  - **An Admin** does the same with any challenge, and also:
    - changes any challenge, on its page;
    - reads the solutions of any challenge at `/admin/solutions/{id}`, and changes or removes a reward there (D62);
    - changes an organization's details, on its page;
    - makes another representative the lead of a university. The page asks where the old lead goes: to a college, or out of the university, which disables the account (D56);
    - lists, adds, disables and enables Admins, and resets their two-factor authentication, on the Accounts page;
    - adds and renames fields at `/admin/fields`, and sends the text AI the challenges that its index is missing (D58).
- **Why:** the backend could do all of this, but no page offered it (D93).
- **Source:** the user's work order of 29 Dec 2026, part 6. The details of the pages were chosen while building them, for the user to review.
- **Changes:** no earlier decision.
- **Affects:** the frontend and its README, `FRONTEND_GAPS.md`, CHANGE_PLAN, PROJECT_PLAN. No change in `backend/` at first; the rule for closing came with D121 (`Challenge`, `ChallengeService`, DOMAIN_MODEL_V2, SEQUENCE_DIAGRAMS flow 10, USE_CASE_DIAGRAM UC8, FUNCTION_DIAGRAM).
- **Details (as built, 30 Dec 2026):**
  - **"Close" is offered only while a challenge is open,** and asks once more, because a closed challenge never opens again. Solutions that were sent can be scored at once.
  - **Decided by the user on 30 Dec 2026: the API refuses this too.** Built with part 6d (D121): `Challenge.Close()` works only on an open challenge, and `POST /api/challenges/{id}/close` answers 409 otherwise, to an Admin as well (`ChallengesTests`). Until then the API would also close a challenge that is blocked or still waits for a review. A closed public challenge can be read by every representative and evaluator of the platform (D36), so closing a blocked one would show them a text that nobody approved. The website never offered it.
  - **Fields:** the page asks for them when the check was not sure. The hint says that the check may choose again when the text of the challenge changes later.
  - **An Admin's change to a challenge is not checked** and opens the challenge, as before; a closed one stays closed (D62). The form says so before saving.
  - **Rewards:** the last one can be removed too. A job offer that belongs to a removed reward stays.
  - **Admins:** nobody can disable the own account or reset the own two-factor authentication here; the page shows no buttons on that row. A new Admin gets a first password, shown once, and sets up two-factor at the first sign-in.
  - **The text AI's index:** when the AI does not answer, the page says so and that the rest of the site works.
  - **Tests:** 54 new ones in `frontend.Tests`. In Edge against the real backend: 25 checks as an evaluator, a student, two representatives and two Admins, in both languages, three widths and dark mode.
- **Extended by D135 (31 Dec 2026):** a challenge that waits for a university cannot be closed. It is withdrawn.

### D119. Pages for job offers
- **Decision:**
  - **A company's representatives and evaluators** see the company's offers with every student's answer at `/company/offers` and `/evaluator/offers`, and send new ones at `/company/new-offer` and `/evaluator/new-offer`. Representatives can withdraw an offer; evaluators cannot (D21).
  - **An offer is sent in two ways:** from the page of a solution, to all members of the team or some of them; or by email address, to 1 to 50 students.
  - **Students** find offers on their home page and at `/offers`, and accept or decline each once.
  - **Admins** see the offers of all companies at `/admin/offers` and can withdraw any of them.
  - Universities have no offers (D21), so their representatives and evaluators do not see these pages.
- **Why:** the backend has had job offers since step 5 (D51), but no page showed them (D93).
- **Source:** the user's work order of 29 Dec 2026, part 6. The details of the pages were chosen while building them, for the user to review.
- **Changes:** no earlier decision.
- **Affects:** the frontend and its README, `FRONTEND_GAPS.md`, CHANGE_PLAN, PROJECT_PLAN. No change in `backend/`.
- **Details (as built, 30 Dec 2026):**
  - The page of a solution leads to an offer once the solution has a result, for the winner and for teams that were not selected, but not for a rejected solution. Such an offer can belong to one of the win's rewards (D51); an internship is proposed first. Without a reward it stands on its own.
  - Accepting and declining ask once more, because the answer is final. When the company withdrew the offer in the meantime, the student reads that.
  - An unknown email address is named, and what was typed stays.
  - The form tells the company that the student gets no email about the offer. Since D104 the student gets a notification on the site, and so does the sender when the student answers.
  - The list has tabs (all, waiting, accepted), a search for a job or a student, and for an Admin also for a company.
  - **Tests:** 83 new ones in `frontend.Tests`. In Edge against the real backend: 23 checks as an evaluator and a representative of a company, four students, an Admin and a university's evaluator, in both languages, three widths and dark mode.

### D120. Pages for the support chat
- **Decision:**
  - **Representatives** write to the TalentBridge team at `/company/support` and `/university/support`. **Admins** answer at `/admin/support`. Each has a list, a page for one conversation (`/support/{id}`) and one for a new conversation (`/support/new`).
  - **An Admin** takes a conversation or gives it to a colleague, closes it, reopens it, moves a university's to another college, and starts one with a representative.
  - **A university's representative** reports a student from the list of students (UC44). A college's representative can hand a conversation of the college to the whole university, after which only the lead sees it (D55), so the page asks once more.
  - **The website's server holds the live connection** to the hub, one for each browser tab. The browser never connects to the API itself.
  - **Messages are sent through the REST API**, not through the hub's `SendMessage`. The hub is only listened to.
- **Why:**
  - The backend has had the support chat since step 5 (D54), but no page showed it (D93).
  - A browser never reaches the API in this design (D88): a connection of its own would need the access token in the browser and the API on a public address.
  - A message sent through the API gets the same protection against a changed account (D90) and the same error texts as every other action.
- **Source:** the user's work order of 29 Dec 2026, part 6. The details of the pages were chosen while building them, for the user to review.
- **Changes:** no earlier decision. The hub still takes a token from the query string for other clients (D54); the website sends it as a header.
- **Affects:** the frontend and its README, `FRONTEND_GAPS.md`, CHANGE_PLAN, PROJECT_PLAN. No change in `backend/`.
- **Details (as built, 30 Dec 2026):**
  - **The list** has tabs for open and closed conversations, and for Admins one for those that nobody took. It has a search and changes by itself. The number of conversations that nobody took stands in the Admin's menu, and the first of them on the Admin's home page.
  - **A conversation** shows its messages by day. Enter sends and Shift+Enter starts a new line; on a touch screen Enter starts a new line. It follows the newest message unless the visitor reads further up: then a button says that there are new ones.
  - **A message that cannot be sent** goes back into the field. What was typed also stays when the conversation is closed and reopened meanwhile.
  - **A lost connection** is tried again for as long as the page is open, with growing pauses up to 30 seconds. A notice says that nothing comes by itself and offers "Refresh now". Once connected, the page reads everything again, so nothing is missed.
  - When an account's access changes (another college, the lead's role), the site learns it from the hub at once.
  - The connection carries the visitor's address, the API's host name and the access token as headers, like every other call. A token that the API refuses is renewed once.
  - New package: `Microsoft.AspNetCore.SignalR.Client` 10.0.16.
  - Nobody gets an email about a new message, and no notification either (D104): the message itself appears at once.
  - **Tests:** 110 new ones in `frontend.Tests`, those of the connection against a real hub in memory. In Edge against the real backend: 29 checks as an Admin, a company, a university's lead and a college's representative, in both languages, three widths and dark mode; and 5 more with two tabs and the backend stopped and started again.

### D121. Settings, profiles and home pages for every role, unknown addresses, and a test that no endpoint is forgotten
- **Decision:**
  - **Settings** (`/settings`, and `/settings` under `/company`, `/university`, `/evaluator` and `/admin`) are the same page for every role: the account, the password (D92), two-step verification (D86, D87), the look and the language.
  - **Two-step verification** can be turned on and gives new recovery codes for every role. Students and evaluators can turn it off; representatives and Admins cannot, and read what to do for a new phone.
  - **A profile page for every role.** A student sees the account, the major, the solutions and the rewards; a representative the company or university with its people, open challenges and winning solutions; an evaluator and an Admin their account and their work.
  - **Every home page starts with numbers** (D105). A company's home page shows real data: challenges that students cannot see, offers without an answer, solutions that wait, open challenges.
  - **An address that does not exist** shows a page of the site, in both languages, with the status 404. A failure of the server shows a page in both languages with a reference for support, with the status 500.
  - **A test compares every endpoint of the backend and every method of the support hub with what the site calls.** It fails when no page uses one, unless it is on a short list with a reason. The list has two entries: `GET /health` (for hosts and monitoring) and the hub's `SendMessage` (messages go through the REST API, D120).
- **Why:** the backend could do all of this, but these pages were still samples (D93, D96). The test keeps a new endpoint from being forgotten.
- **Source:** the user's work order of 29 Dec 2026, part 6, and the approval of 30 Dec 2026 ("If the home pages in 6d aren't finished yet, build D105 together with them, so they aren't made twice"). The details of the pages were chosen while building them, for the user to review.
- **Changes:** no earlier decision.
- **Affects:** the frontend and its README, `FRONTEND_GAPS.md`, CHANGE_PLAN, PROJECT_PLAN. In the backend: `GET /api/statistics` (D105) and the rule for closing (D118).
- **Details (as built, 30 Dec 2026):**
  - **Password:** the page goes on in all tabs of the browser. Other devices end at their next renewal, within 15 minutes (D92). When two-step verification was turned on in another tab, the field for the code appears.
  - **New recovery codes** are shown once, can be copied or saved as a file, and leave the screen only after "I saved the codes". The page warns when three or fewer are left.
  - **Names and an organization's details are read-only here.** Admin profiles and representatives' names follow with D107; an organization is changed by an Admin. The page links to the support chat.
  - **An evaluator reads the organization's name only with its challenges,** because the API tells it nowhere else. Before the first challenge the profile leaves it out.
  - **A student's profile has no skills yet;** they come with D102.
  - **The error page** is a document of its own, without Blazor's connection, which may be what has failed. It says nothing about the error, only the trace id that is also in the server's log.
  - **A missing file** (a picture, a script) still gets an empty 404: only an address that a browser opens as a page gets the page.
  - **Still samples:** the notification pages of students, companies and universities, until D104.
  - **Tests:** 161 new ones in `frontend.Tests` (`SettingsTests`, `ProfileTests`, `HomeNumbersTests`, `EndpointCoverageTests`, `StartupTests`). In Edge against the real backend: 49 checks as a student, a university's lead, two companies, an evaluator and an Admin, in both languages, three widths and dark mode.
- **Extended by D135 (31 Dec 2026):** the lead's and the Admins' home pages have a number and a list for companies' requests.

## Accepted designs (part 7 of the work order)

Proposed on 29 Dec 2026. The user accepted all of them on 30 Dec 2026, with the changes noted under D102, D103 and D108. They are built in the order given in CHANGE_PLAN.md, "Current work order". Each one says whether it is built; when it is, "Details (as built)" follows.

### D102. Student skills, profile and the setup walkthrough
- **Status:** proposed on 29 Dec 2026, accepted by the user on 30 Dec 2026, built on 30 Dec 2026.
- **What a student gets:**
  - After the first sign-in, a short walkthrough: choose the major (when the university has a list and none is chosen yet), choose skills, done. "Later" is always possible; a card on the dashboard then reminds the student.
  - A profile page with the name, university, college, major, skills, submissions and wins. The student changes the skills there at any time. The name stays as it was checked at registration.
  - Up to 20 skills, picked from the list. The page suggests skills that open challenges of the student's field ask for.
- **How:** the tables exist (`Skills`, `StudentSkills`, `Students.ProfileSetupCompleted`), so there is no migration. New: `GET /api/students/me/profile`, `PUT /api/students/me/skills` (the whole list), `GET /api/students/me/skill-suggestions`, `POST /api/students/me/setup/finish` (needs at least one skill).
- **Recommendations:** they already send the student's skills to the AI, but the list was always empty. Nothing changes in the AI; a test shows that a matching skill moves a challenge up.
- **Not included:** student number, year of study, personal link and picture. No other feature uses them.
- **Changed by the user when accepting it (30 Dec 2026):**
  - Students pick from a list and cannot type new skills. (The design let them type one.)
  - The list starts with common skills across all fields, shown in Arabic and English. The skills that challenges add join it.
  - Companies do not see students' skills. Only the student does.
- **Affects:** DATABASE_V2 (Skills, StudentSkills, Students), DOMAIN_MODEL_V2, SEQUENCE_DIAGRAMS (flow 17), FUNCTION_DIAGRAM (F13, F14), USE_CASE_DIAGRAM (UC3, UC29), Swagger, the frontend and its README, FRONTEND_GAPS, the staging test data, CHANGE_PLAN, PROJECT_PLAN.
- **Details (as built, 30 Dec 2026):**
  - **The list** starts with 253 common skills: for everybody, and for each of the 27 default fields (`Students/SkillCatalog.cs`). Every start of the backend adds those that are missing. No migration was needed.
  - **Both languages:** the database holds one name for a skill, as for the categories. The website has the Arabic names of the starting skills (`Data/SkillNames.cs`; names such as Python stay as they are). A search finds a skill by either name. A poster who types an Arabic name of the list gets the skill of the list and not a second one. A skill that a challenge adds is shown as its poster typed it.
  - **A challenge's new skill reaches students once the challenge has opened.** A challenge that a check blocked, or that still waits for one, may name anything, and students must not see that. A skill the student already has may stay.
  - **Suggestions:** at most 12. First the skills that open challenges of the student's field ask for, the most wanted first, then common skills of the field. So the list is never empty on a new site.
  - **The first sign-in:** the API's answer to a sign-in says when it is the first one of the account. The website then opens `/welcome`: the major, the skills, done. "Later" goes on to the page the student wanted.
  - **The card on the dashboard** stays until the setup is finished. It replaces the card that asked only for the major.
  - **The challenges page** filters by skill. Its list holds only skills that open challenges ask for, so a choice never gives an empty page.
  - **Nobody else sees the skills:** no answer for a representative, an evaluator or an Admin holds them. A test checks it.
  - **Recommendations:** nothing changed in the AI. A test with the service's own ranking shows that a matching skill moves a challenge up.
  - **Tests:** 10 new ones in `backend.Tests`, 1 for the text AI and 30 for the pages. In Edge against the real backend: 28 checks in both languages, dark mode and phone width.

### D103. Forgot password
- **Status:** proposed on 29 Dec 2026, accepted by the user on 30 Dec 2026, built on 30 Dec 2026.
- **What a user gets:** "Forgot your password?" on the sign-in page. They enter the email, get a 6-digit code, enter it and choose a new password. It works for every role.
- **How:** the same code service as at registration (D100): 15 minutes, 5 wrong tries, the same limits per email, per network and per day. `POST /api/auth/password-reset` sends the code, `POST /api/auth/password-reset/confirm` takes the code and the new password. The table `EmailConfirmations` gets a column for the purpose, so a code for one thing never works for another.
- **Safety:**
  - The answer is always the same, whether the address has an account or not, so nobody can find out who is registered. An unknown or disabled address gets no email. **Added by the user when accepting it (30 Dec 2026):** the answer also takes the same time in both cases.
  - The new password ends every session of the account (as D92). Two-factor authentication stays on: a reset password alone does not open an account that has it.
- **Limit:** somebody who only has an ID application under review has no account yet. They sign in with the password of the application, or wait for the decision.
- **Affects:** DATABASE_V2 and DOMAIN_MODEL_V2 (`EmailConfirmations`), SEQUENCE_DIAGRAMS (flow 16), FUNCTION_DIAGRAM, USE_CASE_DIAGRAM (UC60), `backend/Readme.md`, Swagger, the frontend and its README, FRONTEND_GAPS, CHANGE_PLAN, PROJECT_PLAN.
- **Details (as built, 30 Dec 2026):**
  - **The table** `EmailConfirmations` has two new columns (migration `EmailCodePurpose`): what the code is for, and whether an email goes out for it.
  - **An address without an active account** gets a row too, but with the hash of a random value that is no code, and without an email. So the 60 seconds between codes, the limits, a wrong code and an old code all answer the same for every address. These rows do not count in the site's 270 emails a day; otherwise anybody could use them up with invented addresses.
  - **The same time:** both ways do the same work, the email goes out after the answer, and the answer never comes before half a second has passed (`EmailCodes:ResetAnswerMilliseconds`). Measured in Edge: 0.51 to 0.52 seconds with and without an account. What the visitor pays for this: if the mail server refuses an email, the page cannot say so. The failure is in the log, and the page tells what to do when no email comes.
  - **Limits:** counted together with the codes of registration, per address, per network and per day.
  - **The new password** is stored together with the use of the code and the end of all sessions, while the account's row is held (D94). It does not sign in. It also clears the failed sign-ins of this address from this network, so that somebody who tried too often can sign in at once.
  - **An account that was disabled** after the email was sent: "This code no longer works. Ask for a new one."
  - **Without a mail server** the answer is 503: "A new password cannot be set yet: this site cannot send emails."
  - **The page** `/forgot-password` takes over the email typed on the sign-in page. A reload or a lost connection goes on at the same step; the new password is never kept.
  - **Tests:** 17 new ones in `backend.Tests` and 16 for the page. In Edge against the real backend: 18 checks in both languages, dark mode and phone width.
- **Extended by D108 (30 Dec 2026):** the account remembers when its password was last changed this way. For 7 days after that, two-factor authentication cannot be reset by email, and a reset that waits ends.

### D104. Notifications on the site, and an email with the result of the ID application
- **Status:** proposed on 29 Dec 2026, accepted by the user on 30 Dec 2026: "as designed, with the bell, the notification list and the email with the ID application result". Built on 30 Dec 2026.
- **What a user gets:** a bell with the number of unread notifications, and a list with a link to the page each one is about. It replaces the notification pages with sample data.

  | Role | Is told about |
  |---|---|
  | Student | Invitation to a team, and the answers to their own; the university's decision about representing it; the result of a submission; a job offer, or its withdrawal; a decision about a change of major |
  | Representative | A challenge that was opened or blocked after a check; answers to job offers; requests from teams and for changes of major |
  | Evaluator | A challenge that was opened or blocked; a challenge whose deadline passed, with submissions to review |
  | Admin | Nothing new in the bell: ID applications and challenges that wait are numbers on the dashboard (D105), or every application would notify every Admin |

- **How:** a table `Notifications` with the account, the kind, the IDs and names it needs, and when it was read. The text is written by the site, so it follows the chosen language, also for old ones. It is saved together with the action it is about. The open page asks for the number once a minute. Notifications are deleted after 90 days.
- **The email:** the applicant gets one when an Admin approves or rejects the application, in the language used when applying. It says that there is a decision and links to the sign-in page. A rejection's reason stands only on the site.
- **Within Brevo's limit (300 a day):**
  - One total for every kind of email, 270 in 24 hours as now (20 on staging).
  - Registration and password codes go out at once and may use all of it.
  - Result emails wait in a table and are sent only while fewer than 170 emails went out in the last 24 hours. So at least 100 always stay free for codes, however many applications are decided in one day.
  - What waits goes out as soon as there is room, for up to 7 days. The applicant sees the result at sign-in in any case.
- **Not included:** emails for any other notification.
- **Details (as built, 30 Dec 2026):**
  - **Who exactly is told.** The answers to an invitation: the team's leader. The university's decision: every member of the team. A result: the members recorded in the submission (D46). A challenge that an Admin opened or blocked: whoever posted it, or, when that account is disabled, the representatives who manage it. An answer to a job offer: whoever sent the offer, so also an evaluator. A team's request and a transfer: the representatives who decide (D66, D56), at a university the lead and those of the college. Nobody is told about what they did themselves, and disabled accounts are left out.
  - **Submissions to review:** a job looks every 5 minutes for challenges whose deadline has passed with submissions that wait for a score, and tells the evaluators once per deadline. When somebody closes a challenge early, its evaluators are told at once, except the one who closed it.
  - **In the database:** `Notifications` holds the kind, the title (challenge, position or major), a name and the ID of the page, as they were then. It is written in the same save as the action. The text is on the site (`Data/NotificationTexts.cs`); a test compares its kinds with the backend's.
  - **On the site:** `<NotificationBell>` stands in the top bar of students, representatives and evaluators, and `<NotificationList>` on `/notifications`, `/company/notifications`, `/university/notifications` and `/evaluator/notifications`, with a tab for the unread ones, grouped by day, 20 on a page. The evaluators' page is new. Opening one marks it as read and leads to its page. "Mark all as read" sends the newest one that is shown, so one that came in the meantime stays unread. A new notification appears in an open list by itself. The old pages with sample data, their side column with "preferences" and their state classes are removed; they were the last pages in one language only.
  - **The email** says that there is a decision, neither which one nor why, so it is the same for both. It holds a link to the sign-in page (`Email:SiteAddress`), and the language is the one of the page used to apply (`StudentVerifications.Language`).
  - **The total for the day** now counts every email. `EmailCodes:KeptForCodes` (100) is the part that only codes may use; on staging it is 10 of 20. A value that would never let another email out stops the startup.
  - **At most once:** an email takes its place in the total before it is sent. When the server refuses it, it is tried again after 5, 10, 20 minutes and so on, up to 6 hours apart, for 7 days. When the answer was lost, it is not sent again, because it may have arrived.
  - `GET /api/notifications` also takes `unread=true`, for the tab.
  - Migration `NotificationsAndWaitingEmails`: two tables and one column.
  - **Tests:** `NotificationTests` (10) and `OutgoingEmailTests` (9) in `backend.Tests`; `NotificationsTests` and others in `frontend.Tests` (72 new). In Edge against the real backend: 24 checks as a team leader, an invited student, an evaluator, a university's lead, a college's representative, a company and an Admin, in both languages, three widths and dark mode, with the emails for an accepted and a rejected application.
- **Extended by D108 (30 Dec 2026):** a second kind of email without a code, about a reset of two-factor authentication. It is sent at once and only counted here.
- **Extended by D134 (31 Dec 2026):** the English subject of the email is "A decision has been made on your TalentBridge application".
- **Extended by D135 (31 Dec 2026):** seven more kinds: the lead hears of a request, a changed challenge, and a request or collaboration that the company ended; the company hears that its challenge waits for the university, was accepted or was declined. No emails.
- **Extended by D136 (31 Dec 2026):** three more kinds: an Admin closed or withdrew a challenge, and a challenge that a university had accepted was closed before its deadline.

### D105. Statistics on the dashboards
- **Status:** proposed on 29 Dec 2026, accepted by the user on 30 Dec 2026. **Built on 30 Dec 2026,** with the home pages (D121).
- **What each role sees,** for exactly what it may see already (a college's representatives only their college):
  - Student: open challenges, own teams, submissions that wait for a result, wins, invitations and offers to answer.
  - Representative: open and decided challenges, submissions, how many wait for an evaluation, job offers sent and accepted; at a university also its students and the requests that wait.
  - Evaluator: submissions to review, reviewed ones, challenges past their deadline without a result.
  - Admin: what waits (ID applications, challenges, support threads nobody took); totals of students, universities, companies, challenges and submissions; registrations and submissions per week for the last 12 weeks.
- **How:** one endpoint, `GET /api/statistics`, whose answer depends on the role. It counts in the database when asked and keeps the answer for one minute. No new table.
- **Not included:** numbers on the public home page (D96).
- **Details (as built, 30 Dec 2026):**
  - `Statistics/StatisticsService.cs` behind `GET /api/statistics` (UC59). The answer has a part for each role, and only the own one is filled. It counts with the same scope rules as the lists (D64, D55, D66).
  - **Kept for one minute in memory:** one answer per account, and one for all Admins. After an action a number can be up to a minute old; the page says when it was counted.
  - **"To score"** counts submissions that nobody has scored, once the deadline has passed or the challenge is closed (D48). **Team requests** count only while they can still be answered (D47). **Job offers sent** leaves out withdrawn ones.
  - **A week** starts on Sunday, in UTC. The last one is the current week, so its bar still grows.
  - **On the page** (`HomeNumbers`, `WeeklyCharts`): each number links to its page. Registrations and submissions have a chart each, because the two can be of very different size; a table has every value. When the numbers cannot be read, the rest of the home page still works.
  - Tests: `StatisticsTests` in `backend.Tests` (5), `HomeNumbersTests` in `frontend.Tests`.
- **Extended by D135 (31 Dec 2026):** one more number for a university's lead (requests from companies) and one for Admins (requests to universities without an active lead).

### D106. A searchable list of all accounts for Admins
- **Status:** proposed on 29 Dec 2026, accepted by the user on 30 Dec 2026, built on 30 Dec 2026.
- **What an Admin gets:** a list of every account with name, email, role, organization, active or disabled, two-factor on or off, created, and last sign-in. Search by name or email; filters for role, organization and disabled ones. Disabling, enabling and the 2FA reset (part 3b) are on each row, so nobody has to type an email address any more.
- **How:** `GET /api/admin/accounts` with search, filters and pages of 50. One new column, `Accounts.LastSignInAt`, set at sign-in; it is empty for older accounts until they sign in again.
- **Found on the way:** refresh tokens are never deleted, so that table only grows. A daily job deletes those that expired more than 30 days ago. They have no use after they expire.
- **Details (as built, 30 Dec 2026):**
  - `GET /api/admin/accounts` takes `search`, `role`, `organizationId`, `active` and `page`, all optional. The newest account comes first.
  - **What counts as a sign-in:** the right password, and the code where two-factor authentication is on. Not a refresh, not the password alone, and not a changed password, although that starts a new session.
  - **The first sign-in (D102)** is now known from the new column. An account older than the column counts as new only when it has no session in the database either.
  - **On the page,** the search, the filters and the page number are in the address, so Back, a reload and a shared link open the same list. "Reset two-factor" is offered only where it is on. The own account has no buttons, as before.
  - **The Admins** (D118) have their own tab on the same page, with their job titles and the form that adds one. They are in the list of all accounts too.
  - **Old refresh tokens:** `RefreshTokenCleanup` runs at startup and then once a day.
  - Migration `LastSignIn`: one column, empty for the accounts that exist.
  - **Tests:** `AccountListTests` in `backend.Tests` (8), `AdminAccountsTests` in `frontend.Tests` (20). In Edge against the real backend: 21 checks, from the menu to a disabled student and a representative whose two-factor authentication was reset, in both languages, three widths and dark mode.

### D107. Changing Admin profiles and representatives' names
- **Status:** proposed on 29 Dec 2026, accepted by the user on 30 Dec 2026, built on 30 Dec 2026.
- **What changes:** an Admin can change the name and the job title of any Admin, their own included. A representative can be renamed by those who may add them: Admins, and a university's lead for the college representatives.
- **How:** `PUT /api/admin/staff/{id}` and `PUT /api/organizations/{id}/representatives/{representativeId}`, like renaming an evaluator (D64). No migration. Old support messages show the new name, because names are read when a thread is opened.
- **Not included:** changing an email address, because it is the account's key and belongs to whoever confirmed it.
- **Details (as built, 30 Dec 2026):**
  - **A university's lead** renames the college representatives, but not the own name: an Admin does that, as for everything else about the lead (D55). A company's representatives cannot rename each other, because they cannot add one either.
  - **On the site:** "Edit" on each Admin in the tab "The Admins" of `/admin/users`, the own row included, and "Rename" on each representative at `/admin/organizations/{id}` and `/university/people`. An Admin who changes the own name sees it in the top bar at once. Everybody else sees a new name of theirs when they next load a page.
  - All of these, and the evaluators' "Rename" (D64), use one form, `<RenameForm>`.
  - Spaces at the ends and repeated spaces are taken out, as for every other name.
  - A notification keeps the name it was written with (D104).
  - **Tests:** one new test each for the two endpoints in `backend.Tests` (`AuthTests`, `OrganizationsTests`), 3 in `frontend.Tests`. In Edge against the real backend: 10 checks as an Admin, a university's lead and a renamed representative, in both languages, on a phone and in dark mode.

### D108. Two-factor self-reset for students and evaluators
- **Status:** proposed on 29 Dec 2026, accepted by the user on 30 Dec 2026, built on 30 Dec 2026.
- **What a user gets:** on the page that asks for the code, "I lost my phone and my recovery codes". After the right password and a code sent by email, two-factor authentication is turned off, but only 48 hours later. This follows what D86 already planned.
- **Safety:**
  - A second email goes out at once with the time and a link to cancel. If it cannot be sent, the request is not accepted.
  - **Added by the user when accepting it (30 Dec 2026):** the link opens a page with a button. Opening the link alone changes nothing, because mail scanners open links by themselves.
  - Signing in with a valid two-factor code in the meantime cancels the request.
  - After a password reset by email, no self-reset can be asked for during 7 days. Otherwise somebody who only controls the mailbox would get past both locks.
  - The request, a cancellation and the end are recorded with the other two-factor events.
- **Not for Admins and Representatives:** they keep the way through an Admin (D86), because their accounts control other people's data.
- **How:** a table `TwoFactorResets` (one migration), three endpoints, and the code service of D100 with its own purpose.
- **Affects:** DATABASE_V2 and DOMAIN_MODEL_V2 (`TwoFactorResets`, `Accounts.PasswordResetAt`, three enums), SEQUENCE_DIAGRAMS (flow 19, and flows 2 and 14), FUNCTION_DIAGRAM, USE_CASE_DIAGRAM (UC62), `backend/Readme.md`, Swagger, the frontend and its README, the staging files, FRONTEND_GAPS, CHANGE_PLAN, PROJECT_PLAN.
- **Details (as built, 30 Dec 2026):**
  - **Endpoints:** `POST /api/auth/2fa/reset` takes the two-factor token of the sign-in (so the password was right in the last 5 minutes) and sends the code. `/reset/confirm` takes the code; it needs no token, because looking for the email can take longer than 5 minutes, and only the browser that asked has the attempt's ID. `/reset/cancel` takes the secret from the link.
  - **The answer to a sign-in** has `selfReset` for students and evaluators: how long the wait is, whether a request waits, and from when one is possible. It is told only to somebody with the right password.
  - **The second email goes out before anything is saved.** If the mail server refuses it, nothing is kept, and the same code can be tried again. The email counts in the 270 of the day, but the limit does not stop it, because the code before it was already let through.
  - **What ends a request:** the button behind the link, a valid code or recovery code, a new password by email, an Admin's reset, or a disabled account. A new password chosen in the Settings needs a code anyway. The end is recorded as `ResetCancelled`; when the time comes, `ResetByOwner`.
  - **Cancelled or done, never both:** each is one statement that changes only a request that still waits, so the first one wins.
  - **When the time comes** a job turns it off, at the latest a minute later. It does the same as an Admin's reset: the secret and the recovery codes are deleted and every session ends. No second message is sent; the first one named the time.
  - **The link** has 32 random bytes; the database has only their hash. It can do nothing but cancel this one request, says the same when it is used again, and stops working 30 days after the request ended.
  - **The pages:** `/lost-phone` explains the wait before anything is sent, and shows the time in the visitor's time zone. The email has it in UTC, because an email does not know where it is read. `/keep-two-step` has the button, and then advises to change the password of the mailbox and of the account.
  - **Two settings:** `TwoFactor:ResetWait` and `TwoFactor:NoResetAfterNewPassword`. The staging site waits 15 minutes, so that the end can be tried there; the real site keeps 48 hours.
  - **For trying it on the staging site:** `staging mailbox <address>` prints the newest email to an invented person.
  - **Tests:** 15 new ones in `backend.Tests` (`TwoFactorResetTests`) and 23 for the pages (`LostPhoneTests`); the other new frontend tests are the general ones, which take in every new page, endpoint and record. In Edge against the real backend: 26 checks as a student, an evaluator and a representative, in both languages, dark mode and phone width.

### D109. A closed tab stays signed out when it is reopened
- **Status:** proposed on 29 Dec 2026, accepted by the user on 30 Dec 2026, built on 30 Dec 2026.
- **The problem (D97):** without "Remember me", closing the tab should end the sign-in, but "Reopen closed tab" brings it back.
- **Proposal:** when a tab closes, the browser tells the site's server. If no tab of that session is back within 60 seconds, the server ends the session, as if the user had signed out. Reloading takes a second or two, so it is not affected.
- **What stays signed in on purpose:** a sleeping laptop, a lost connection, or a tab the browser put to sleep. Nothing was closed there.
- **What it cannot catch:** a browser that crashes or is ended by force says nothing. For that case, such a session also ends after 8 hours without use.
- **How:** the frontend only; no change in `backend/`.
- **Changes:** D90 (what is stored, and when it ends), D97 (its known limitation).
- **Affects:** the frontend, its README, CHANGE_PLAN, PROJECT_PLAN.
- **Details (as built, 30 Dec 2026):**
  - **The page's last message:** each page load gets a random key. When the page goes away (`pagehide` in `js/app.js`), it sends the key to `POST /tab-closed` with `navigator.sendBeacon`, which the browser delivers even while the tab closes. The server takes it only with the cookie of the same browser (D97), and always answers 204. A page that is loaded again says the same, and is back with a new key a moment later. The message may arrive before or after the end of the page's connection.
  - **The end:** a worker on the server (`Auth/ClosedTabs.cs`) looks every 5 seconds. The session first ends on this server, then its refresh token is revoked at the API. While the API cannot be reached it is asked again, and the tab stays signed out meanwhile. A renewal that is on its way is finished first.
  - **Duplicated tabs:** the session goes on until the last of them is closed.
  - **"Without use"** means that no tab is connected. An open tab counts as used, also when nobody touches it. Blazor keeps a lost connection for 3 minutes before it gives it up; the 8 hours start then.
  - **After a restart of the server** its list is empty, so the stored session also says when it was saved, which is at every renewal. One saved more than 8 hours ago is not used any more. A tab that was closed in the seconds of the restart itself is not noticed; the 8 hours apply to it.
  - **Going to another site in the same tab** looks the same as closing it. "Back" within a minute goes on; later it opens the sign-in page.
  - **Phones** do not always say that a tab was closed, for example when the browser is swiped away. The 8 hours apply then.
  - **Signing in again in the same tab** without signing out first ends the earlier session too, a minute later.
  - **Settings:** `Sessions:EndAfterClosing` (1 minute, at least 10 seconds) and `Sessions:EndWhenUnused` (8 hours). The startup stops when one is too short.
  - Neither the keys nor the tokens are logged, only how many sign-ins ended.
  - **Tests:** 24 new ones (`ClosedTabTests`, `StartupTests`), and 18 checks in Edge against the real backend: closed, opened again in time and too late, loaded again, duplicated, away on another site, crashed, and with "Remember me".

### D110. The API's error titles in Arabic
- **Status:** proposed on 29 Dec 2026, accepted by the user on 30 Dec 2026, built on 30 Dec 2026.
- **Today:** the Arabic texts are in the frontend, for the pages that are built (D91, D98). All other errors, about 200, still appear in English on an Arabic page.
- **Proposal:** stay with this way and complete the list, each page with its own errors. Titles with a number or a name in them ("at most 5 team members") are matched by a pattern. A test reads every title in the backend's code and fails when one has no Arabic text, so a new error cannot be forgotten.
- **Not chosen:** translating in the backend, or giving every error a code. Both change every error the API sends, and only this site would use them.
- **How:** the frontend and its tests; no change in `backend/`.
- **Details (as built, 30 Dec 2026):** frontend only.
  - **Titles:** `Api/ApiTitles.cs` has all of them, about 270. The 70 that were missing were mostly rules that the pages already keep the user from breaking. A part that the backend fills in is translated too when it is a text of the backend itself: "Reward 2: A cash reward needs an amount above zero.", or the name of a section of a challenge.
  - **The test** (`ApiTitlesTests`, `Infrastructure/BackendTexts.cs`) reads the backend's source with the C# compiler's own parser (package `Microsoft.CodeAnalysis.CSharp`, for the tests only). It works the safe way round: every sentence in the code counts as a title unless the code around it shows that no user gets it (log lines, startup checks, emails, notes, exceptions that no service hands on). So an error written in a new way is found as well. It also fails when a text here is no longer in the backend.
  - **Messages on single fields** (`Api/FieldErrors.cs`): ASP.NET writes them for programmers ("must be a string or array type with a maximum length of '256'"). The page now shows "Email: At most 256." and the same in Arabic. A test reads every field and rule of the request bodies from the source and fails when one has no text.
  - **Titles without content** ("Not Found", "One or more validation errors occurred.", the general title of a 500) are not shown under the message by status, in either language.
- **Extended by D134 (31 Dec 2026):** the English pages have their own texts for about 110 titles, and names for the fields, in `Api/ApiTitles.English.cs` and `Api/FieldErrors.cs`.

### D111. AI models stored on the server
- **Status:** proposed on 29 Dec 2026, accepted by the user on 30 Dec 2026, built on 30 Dec 2026.
- **The problem:** both AI services download their models at the first start (1.1 GB and 0.4 GB). On the staging VM this needed several tries.
- **Proposal:** a step of its own, `ai-models` in `docker-compose.yml`, that runs before the AI services, like the database migrations. It downloads fixed versions of the models into the volumes, only what is missing, and compares every file with a checksum in the repository. It can be run long before the site is stopped for an update.
- After that the AI services run without internet access. They stop with a clear message if a file is missing or was changed.
- **Not chosen:** the models inside the images. Each image would grow by that size, and every change of the code would store and send them again.
- **Details (as built, 30 Dec 2026):**
  - **The list:** `ai/models/models.json` names 12 files (1.5 GB) with their version, address, size and SHA-256 checksum: 9 of the text AI, the ID AI's detector, and the two that EasyOCR needs for English and Arabic. The versions are the ones that were in use before. `MODEL_REVISION` in each service's `config.py` names the same version; a test fails when they differ.
  - **The step:** `ai/models/models.py fetch`, Python alone, in an image of its own. A lost connection goes on where it stopped, up to 10 tries for each file and 60 seconds without progress. A file gets its name only when it is complete and its checksum is right.
  - **The volumes are the same as before,** with the folders that the libraries themselves use. So a server that had downloaded the models downloads nothing again.
  - **Before each start** a service compares its own files with the list (`models.py check`). If one is missing or was changed, it does not start, names the file and says which command repairs it. Docker tries again until then.
  - **No internet access at all:** both AI services are only on a second network, `ai`, which has no way out and which only the backend shares. So an ID picture cannot leave the ID AI, and neither of them reaches the database.
  - **Staging:** `init` and `update` run the step after the images are built and before the site is stopped. If it fails, the installed version simply goes on running.
  - **Outside Docker** nothing changes for a developer: the libraries download the same fixed version at the first start. Another version or model can be set there (`TEXT_AI_MODEL`, `TEXT_AI_MODEL_REVISION`, `ID_AI_MODEL_REVISION`).
  - **Tests:** 15 for the step (`ai/models/tests`), against a small server that loses connections and sends wrong files. Both services' own tests, with the real models, passed with only the 12 files and no network. `ai-images.yml` now also downloads the models, starts both services, checks that they cannot reach the internet, and damages two files to see that the services refuse to start and the step repairs them.
- **Changes:** D78 (the models at the first start), D80 (`ai-images.yml`), D99 (the staging script).

### D112. Swagger: a summary and an example everywhere
- **Status:** proposed on 29 Dec 2026, accepted by the user on 30 Dec 2026, built on 30 Dec 2026.
- **Today:** 12 endpoints have no summary and 41 request bodies have no example.
- **Proposal:** write them, with invented people only, and add a test that fails when an endpoint has no summary or a request body has no example. Only descriptions change, nothing in how the API works.
- **Changes:** D61 (the main requests had an example, now all have one).
- **Affects:** Swagger, `backend/Readme.md`, CHANGE_PLAN, PROJECT_PLAN. No table, entity, flow or setting changes.
- **Details (as built, 30 Dec 2026):**
  - **Summaries:** all 126 endpoints have one: the XML comment on the action. The 11 that were missing say who may use the endpoint and what others get. (The twelfth had got one with an earlier part.)
  - **Examples:** `Common/OpenApiSetup.cs` has one list, by request type, for all of them. That includes the only form, the ID application, where Swagger UI fills each field, and bodies that may be left out.
  - **Only invented people and places:** every address ends in ".example" or ".example.edu", which nobody can own. An older example named a project on github.com and was changed.
  - **The tests** (`ApiDocsTests`, 5 new) read the document as Swagger UI gets it. They fail when an endpoint has no summary or a body no example, when an example leaves out a field, names one that does not exist or has a value that the API's own checks refuse, and when it names a real address. Mistakes of each kind were planted, and all were noticed.
  - Checked in Edge on the Swagger page of a running backend: 126 summaries, and the examples in "Try it out".

### D122. A mail server that cannot be reached is tried again, and invented addresses do not count
- **Decision (the user's):**
  - When looking up the mail server's name or connecting to it fails before anything of the email was sent, the backend tries again a few times within the time limit. The same email is never sent twice.
  - Name lookups in the staging containers get more attempts and a second name server.
  - Emails to addresses ending in `.test`, which a test site keeps in its folder, do not count towards the day's total.
- **Why:** the user's first test email on the staging site failed with "Resource temporarily unavailable": the VM's network loses packets, its containers knew one name server, and one lost lookup ended the whole attempt. The limit of 20 emails a day there protects the account at the mail service, which these emails never reach.
- **Source:** the user's work order of 30 Dec 2026, part 1.
- **Changes:** D99, D100 and D104 (the day's total).
- **Affects:** `backend/Readme.md` (Email, Staging site, Tests), SEQUENCE_DIAGRAMS (flow 1 and the server commands), CHANGE_PLAN. No table, entity, endpoint or setting changes.
- **Details (as built, 30 Dec 2026):**
  - **New tries** (`Email/EmailSender.cs`): connecting, TLS and signing in are tried up to five times within `Email:TimeoutSeconds` (20). The pauses are 0.5, 1, 2 and 4 seconds. Each of the first two tries may take a third of the time, so one lost packet does not use it up; the later ones may take all that is left.
  - **Not tried again:** a refused login or key, a server without TLS, a certificate that is not accepted, and any permanent refusal (5xx). "Busy" (4xx) before the email is tried again.
  - **The email itself is handed over once.** When the connection breaks after that began, nobody knows whether it arrived, so it counts as sent and is not repeated, as before.
  - **`dotnet backend.dll check-email-server [times]`** connects and signs in without sending an email, and shows the time and the number of tries. On the VM: `staging check-email [times]`.
  - **Name servers on staging:** the VM's own first (read from `/etc/resolv.conf` at every command), then 1.1.1.1, with 3 seconds and 5 attempts per lookup. Measured on the VM with a first server that never answers: the address came after 4 seconds, before that not at all. Only the backend and `ai-models` have this. The others look up only each other, which Docker answers itself.
  - **The count:** only with `Email:TestFolder` set, and only for addresses ending in `.test`. Such an address also gets its email when the day's total is used up. Without that setting, as on the real site, every email counts.
  - **Tests:** 12 new ones against a small mail server with TLS that breaks off at every step (`FakeMailServer`): each time the email arrived once. One new test for the count.

### D123. Two-factor authentication is required for Admins only, and suggested to representatives
- **Decision (the user's):** only Admins must use two-factor authentication, on the staging site too. Everyone else can turn it on and off. The representatives' home page suggests it until it is on, and the suggestion can be dismissed. A representative who lost the phone still goes through an Admin.
- **Why:** the user's decision. Representatives control the data of their organization, so they are still told about it (D86).
- **Source:** the user's work order of 30 Dec 2026, part 2.
- **Changes:** D86 (who must use it). D108 stays: no reset by email for Admins and Representatives.
- **Affects:** DATABASE_V2 and DOMAIN_MODEL_V2 (`Accounts.TwoFactorSuggestionDismissedAt`), SEQUENCE_DIAGRAMS (flow 14), FUNCTION_DIAGRAM, USE_CASE_DIAGRAM (UC49), `backend/Readme.md`, the frontend and its README, CHANGE_PLAN. The Word documents later.
- **Details (as built, 30 Dec 2026):**
  - `TwoFactor:RequiredRoles` is `Admin` by default. It stays a setting, so another role can be required again without new code. No site sets it, so it applies to staging too.
  - **Accounts that have it on keep it on.** A representative can turn it off with the password and a code.
  - `GET /api/auth/2fa` has a new field `suggested`: true for a representative without two-factor authentication who has not dismissed the suggestion. `POST /api/auth/2fa/suggestion/dismiss` dismisses it for the account, on every device. It is stored in `Accounts.TwoFactorSuggestionDismissedAt` (migration `TwoFactorSuggestion`).
  - **On the site:** a card on both representatives' home pages, with "Turn it on", which leads to the settings, and "Don't show this again". If the state cannot be read, the card is left out.
  - The settings now say how each role gets back in after a lost phone: students and evaluators with a code by email on the sign-in page (D108), representatives through an Admin.
  - **Tests:** 2 new ones in `TwoFactorTests`, 2 new ones for the page.

### D124. A photo and a profile background for every account
- **Decision (the user's requirements):**
  - Every role can upload, replace and remove a photo and a background on the profile page. Without a photo the initials are shown.
  - The photo appears where the site already shows that person: menu, teams, invitations, people pages, support chat. Nobody gets to see more people than before. Evaluators do not see students' photos when they score.
  - JPEG, PNG or WebP up to 5 MB, checked by content, with a limit on the size in pixels. No SVG. The server makes new images at fixed sizes and keeps neither the original nor its metadata, such as the location.
  - Stored apart from the ID pictures, under random names, given only to signed-in users who may see that person, and included in backup and restore. Old files are deleted.
  - Uploads are limited per account, and an Admin can remove a picture. The library must have a free licence.
- **Why:** the user's wish for more personal profiles. The limits keep it safe: a picture from a stranger is opened by the server, so it is checked before it is decoded, and only the server's own copy is ever sent to anybody.
- **Source:** the user's work order of 30 Dec 2026, part 3. The points below without "the user's" are choices made while building.
- **Changes:** D53 and D57 stay as they are for ID pictures. D79 and D99 (what a backup holds).
- **Affects:** DATABASE_V2, DOMAIN_MODEL_V2, SEQUENCE_DIAGRAMS (flow 20 and the endpoint index), FUNCTION_DIAGRAM, USE_CASE_DIAGRAM (UC63 and UC64), `backend/Readme.md`, `docker-compose.yml`, `deploy/backup.sh`, `deploy/restore.sh`, the frontend and its README, CHANGE_PLAN, PROJECT_PLAN. The Word documents later.
- **Details (as built, 30 Dec 2026):**
  - **Images:** cropped around the middle and saved as WebP. Photo 96 × 96 and 320 × 320 pixels, background 480 × 120 and 1600 × 400. A picture must have at least 96 pixels on each side, at most 10,000 on each side and 40 million in all. Its size is read before it is decoded, and only one is converted at a time, because a large one needs about 160 MB of memory for a moment. The rotation a phone notes in the file is applied, then dropped with everything else.
  - **Library:** SkiaSharp 4.159.0 (MIT licence), with its build for Linux that needs no other packages.
  - **Storage:** one row per picture in the new table `AccountPictures`; the files are in a folder of their own (`Pictures:RootPath`, `/data/pictures`, volume `pictures`) under 32 random hexadecimal digits. The startup check of D85 covers the folder, and refuses the ID pictures' folder. A replaced or removed picture's files are deleted at once. A job at startup and once a day deletes files older than an hour that no row names.
  - **Who may open one:** an answer of the API that shows a person carries a ticket for their photo. The ticket is signed, works only for the account that got it, and for one to two hours. So the rules about who sees whom stay in one place, and there is no other way to a picture. `GET /api/pictures/{ticket}` answers with `no-store`.
  - **Where the photo is:** team members, invitations in both directions, representation requests, transfers, the people of an organization, the students' list, job offers, support messages and the Admins' list of accounts.
  - **Scoring:** the members of a solution have no photo for anybody, because the same answer goes to those who judge it. Apart from that, an evaluator never gets the photo of a student, wherever it would appear.
  - **The background** is seen only by its owner, on the profile page, and by Admins.
  - **Limits:** 10 uploads per account in one hour (`Pictures:UploadsPerHour`), refused ones included. Then 429 with the time to wait.
  - **An Admin** opens "Photo and background" under an account and removes either. The owner gets a notification (`PhotoRemoved`, `BackgroundRemoved`), and may upload another one.
  - **On the site:** the server reads the pictures and writes them into the page, so they have no address in the browser. The initials are now those of the first and the last name. A representative's profile page is about the organization, so there the own card with photo and background stands further down.
  - **A backup** holds the pictures, so a removed one is in the backups for up to 14 more days.
  - **Tests:** 22 new ones for the backend, 37 new ones for the website.

### D125. Security review before the release
- **Decision (the user's):** review the access rules of every endpoint, uploads, sessions, secrets in the repository and its history, and vulnerable packages. Fix clear faults with tests. Ask the user about anything that changes how the site works.
- **Why:** the platform holds ID pictures, passwords and personal data, and is about to be merged into `main`.
- **Source:** the user's work order of 30 Dec 2026, part 5.
- **Changes:** D53 (a limit on the pixels of an ID picture), D70 and D82 (how IPv6 addresses are counted), D90 (where a sign-in may lead back to), D99 (base images at an update).
- **Affects:** SEQUENCE_DIAGRAMS (flows 1, 2 and 9), FUNCTION_DIAGRAM (F91), `backend/Readme.md`, the frontend's README, CHANGE_PLAN. No table, entity, endpoint or setting changes.
- **Faults found and fixed (as built, 30 Dec 2026):**
  - **A link to our sign-in page could lead to another site.** The address to return to was checked, but not for invisible control characters. Browsers skip those at the start, so `returnUrl=%01//other.example` opened that site after a real sign-in, which is what a phishing page needs. Tried in Edge before and after. Such characters and `\` are now refused anywhere in it (`Auth/LoginPaths.cs`).
  - **The answers had no protective headers.** The website now sends a content policy (scripts only from the site itself, none written into a page), forbids frames, and passes our addresses to no other site (`Startup/SecurityHeaders.cs`). The API sends `nosniff`, a policy that shows nothing, and `no-store` (`Common/SecurityHeaders.cs`). Both also on error answers.
  - **The limits per address counted single IPv6 addresses.** One connection has 2^64 of them, so a new one for each try escaped every limit per address, and somebody could have used up the day's emails. They are now counted by their network of 64 bits. IPv4 and `RateLimits:TrustedNetworks` work as before.
  - **An ID picture had no limit on its pixels.** A file of a few kilobytes can unpack to gigabytes in the ID verification service. Above 70 million pixels it is now refused with a clear message, from its header alone. The largest pictures of common phones have 64 million.
  - **The staging site never got newer base images.** Docker kept the first .NET, PostgreSQL and nginx images it had downloaded, without later security fixes. An update now asks for newer ones, and goes on with those it has when they cannot be downloaded. The AI images are left out, because building them takes hours on the VM.
- **Checked, without a fault:**
  - **All 136 endpoints:** who may call each one is written down in `AccessRulesTests` and compared with the running API, so a new or changed one fails the test until it is entered. Each answers 401 without a token and 403 to every wrong role. People with the right role from another university, company or team tried every address with an ID in it: nothing was shown and nothing changed. A planted gap was noticed.
  - **Sessions:** tokens are never in reach of the page's scripts, the cookie is `HttpOnly`, `Secure` and `SameSite=Lax`, a disabled account is stopped at its next request and leaves the live chat at once, and a changed password ends the other sessions (D90, D92, D94, D97, D109).
  - **Uploads:** checked by content, no SVG, random names, private folders, `no-store`, and given only to those who may see them (D53, D124).
  - **Secrets:** all 2,151 files that were ever in the repository, on 10 branches: only placeholders, test passwords and `.env.example`. No real email address in a file either.
  - **Packages:** none of the .NET packages, direct or indirect, has a known vulnerability. All workflow actions are pinned and may only read.
- **Known and accepted for now:**
  - **PyTorch 2.7.1** in both AI services has published vulnerabilities (for example CVE-2025-3730 and CVE-2026-24747). They need a harmful model file or access to the machine. Our model files are fixed versions compared with their checksums (D111), and the services have no way to the internet. Pillow 13.0.0 has one in a part that is not used.
  - **Many connections at once:** every open page holds a connection and some memory on the server, also before signing in. nginx sets no limit per address, because a campus shares one. To be decided with the real server (item 14).
- **Questions to the user (they change how something works):**
  1. The site loads its fonts from Google, so Google sees the IP address of every visitor. Host the fonts on our own site? It would look the same.
  2. Passwords need 8 characters, and "password1" is accepted. Refuse the most common ones?
  3. Update PyTorch? The VM would build the AI images anew, which takes hours there, and both services must be checked on its old processor.
  4. The repository is public. GitHub can warn its owner about vulnerable packages and refuse a push that contains a secret. Only the owner can see whether both are on, under *Settings*, *Advanced Security*.
- **Tests:** 10 new ones for the backend, 11 for the website, and more cases in an existing one. Every role's work was gone through in Edge with the new headers: no page had anything blocked.
- **Answered by the user (30 Dec 2026, evening):** 1. yes (D128). 2. a password standard for every new password. 3. yes, last, and as its own update of the VM. 4. the user does the settings on GitHub.

### D126. Drafts of the privacy policy and the terms of use
- **Decision (the user's):** a draft of a privacy policy and of a terms page, in Arabic and English, linked in the footer and at registration. They describe only what the site really stores, photos included, why, for how long, and how to ask for deletion. They are marked as drafts for legal review. The user gives the contact address.
- **Why:** people hand over a picture of their ID and personal data, and must be able to read what happens to it.
- **Source:** the user's work order of 30 Dec 2026, part 5.
- **Affects:** the frontend and its README, `docker-compose.yml`, `docker-compose.staging.yml`, `.env.example`, `backend/Readme.md` (Logs, Deployment checklist), CHANGE_PLAN, PROJECT_PLAN. No table, entity or endpoint changes.
- **Details (as built, 30 Dec 2026):**
  - **Pages:** `/privacy` and `/terms`, for everyone, also without signing in. Linked in the footer of the public pages, under the forms of `/register` and `/apply` (there in a new tab, because leaving the page would lose the password and the picture), and on every role's settings page.
  - **The registration only links to them.** It does not say that somebody agrees, because the texts are not in force. Whether an agreement must be asked for and recorded is a question for the legal review.
  - **Marked as open in the texts**, for the owner or a lawyer: who runs the platform, the contact address, where the servers are, how long applications, solutions, conversations and technical records are kept, within how many days a deletion is done and what the law requires to keep, the authority for complaints, the rights in a solution, liability, the law that applies, and how people hear about changes.
  - **The contact address is a setting** (`Contact__Email`, `CONTACT_EMAIL` with Docker Compose), so it stands nowhere in the repository. While it is empty, both pages say that it is missing. A value that is not an email address stops the startup.
  - **The containers' logs are limited** to five files of 10 MB for each container. Docker kept them without an end before, and nginx's log has the visitors' IP addresses.
  - **Tests** (`LegalPagesTests`): the times in the policy are compared with the backend's settings and the backup script, and every table of the database must be assigned to a part of the policy, so a new table fails until the policy covers it. 16 new ones, and more cases in existing ones.
- **Questions to the user:**
  1. The contact address.
  2. **The site has no function that deletes an account.** The policy promises a deletion on request. Today somebody would have to do it by hand in the database, where team solutions, reviews and conversations refer to the account. Build a function for Admins that deletes an account and leaves what belongs to others without the name?
- **Answered by the user (30 Dec 2026, evening):**
  - The contact address is support@talentbridge.company. It is in the website's `appsettings.json` now, so `CONTACT_EMAIL` is gone from Docker Compose; `Contact__Email` can still replace it. The domain has no MX record yet, so the address cannot receive email; the deployment checklist says so.
  - Whether people must agree to the terms at registration stays open until the legal review. It is in the deployment checklist too.
  - Two actions for Admins were built instead of one: archive and delete permanently (D130). Shared work keeps the name, so the policy no longer says "without your name".
- **Extended by D135 (31 Dec 2026):** the policy names companies' requests to universities and says what a university's representatives see of a team in such a challenge. The terms say that the university has to accept first.

### D127. The staging site has a new address and puts less load on its VM
- **Decision (the user's):**
  - The test VM is at 10.0.30.20. Another device uses 10.0.20.5 now.
  - The AI services may use two processors together, the containers start one after another, and the AI services are stopped while images are being built.
  - A staging command changes the address in the settings, makes a new self-signed certificate and updates the accounts file. All data, secrets and volumes stay.
- **Why:** the VM froze for up to 43 seconds at a time, because its host is overloaded, and it has three processors now. Its old address was given to another device, so nothing on it could be reached.
- **Source:** the user's work order of 30 Dec 2026 (evening), part 1.
- **Changes:** D99 (the address, and how an update goes).
- **Affects:** `backend/Readme.md` (Staging site), the frontend's README, CHANGE_PLAN. No change in the backend's code, endpoints, tables or settings.
- **Details (as built, 30 Dec 2026):**
  - **Two processors together:** both AI services are bound to the processors 0 and 1 (`cpuset`), so each may use both while the other one rests, and the third processor is always free for the site. `AI_PROCESSORS` in the VM's `.env` changes them.
  - **One after another:** `docker-compose.staging.yml` makes every container wait until the one before it is ready: `db`, `migrate`, `backend`, `frontend`, `nginx`, `ai-models`, `text-ai`, `id-ai`. The site comes first, so it is back before the AI services are. After a restart of the VM, Docker itself starts all of them at once; the limit on the processors holds then too.
  - **During an update** the AI services stop before the first image is built and come back with the new version. If an image cannot be built, those of the old version start again. If the update is interrupted at this point, `rollback` starts them, as it does later in an update. Meanwhile the backend does without them, as described in its Readme.
  - **`staging address <address>`** refuses an address the VM does not have. It changes only `SITE_HOST` and `FRONTEND_ORIGIN`, makes a certificate unless there is one for this address, starts the site, writes the accounts file with the new address and fingerprint, and runs `check`. It can be run again after an interruption.
  - **Found on the way:** the VM's `/etc/resolv.conf` still named a name server of the old network, which does not answer from the new one. The containers have a second name server (D122), but the VM itself had none, so it could not find GitHub or download an image. The file belongs to root, so the user changes it.
- **On the VM (30 Dec 2026, night):** the update to `98ef2bb` took 33 minutes. The VM stood still for 3 to 18 seconds at a time while images were built and containers started, and answered all the time in between. With 2 processors the ID check of a made-up card takes 6 to 17 seconds (limit 30), so its limit stays.
- **An antivirus program can hide the certificate:** Avast on the user's computer replaces it with its own while it scans HTTPS, so the fingerprint in that browser is another one. The right one can be compared on a device without such a program.

### D128. The fonts come from our own site
- **Decision (the user's):** the site serves its fonts itself, if their licences allow it.
- **Why:** the pages loaded them from Google Fonts, so Google saw the IP address of every visitor.
- **Source:** the user's work order of 30 Dec 2026 (evening), part 3.
- **Changes:** D125 (the content policy no longer names Google).
- **Affects:** the frontend and its README, the privacy policy (D126), CHANGE_PLAN. No change in `backend/`.
- **Details (as built, 30 Dec 2026):**
  - **Licences:** all three are under the SIL Open Font License 1.1, which allows it. The texts are next to the files in `wwwroot/fonts/`.
  - **IBM Plex Sans Arabic** (every text): "Plex" is a reserved name, which only an unchanged file may carry. So these are IBM's own complete files (package `@ibm/plex-sans-arabic` 1.1.0) in the four weights the site uses, 72 to 76 KB each. Compared with Google's: every character is there, with the same widths and line height.
  - **Poppins** (logo) and **Aref Ruqaa** (the welcome on the sign-in page): the parts Google Fonts makes, without the alphabets this site does not use. The names of both are not reserved.
  - The browser downloads a weight or a part only when the page needs it.
  - The content policy now lets nothing on a page come from another site, and a test fails when a page names one.

### D129. The password standard
- **Decision (the user's):** a new password
  - has at least 8 characters, with a capital letter, a small letter and a number;
  - is not one of the most common passwords, also when only capitals, or numbers and symbols at the end, are different;
  - does not contain its owner's name or email address.
  The page shows each rule and ticks it off while the password is typed, in Arabic and English, and says that the letters must be English. Existing accounts keep working.
- **Where:** registration, ID applications, changing the password, a forgotten password, every account that an Admin or a representative makes, and the first Admin.
- **Why:** "password1" was accepted (question 2 of D125).
- **Source:** the user's work order of 30 Dec 2026 (evening), part 4.
- **Changes:** D32 (8 to 128 characters was the only rule).
- **Affects:** SEQUENCE_DIAGRAMS (flows 12 and 16), FUNCTION_DIAGRAM, USE_CASE_DIAGRAM (UC51, UC60), DATABASE_V2 (example of the settings), backend/Readme.md, Swagger, the frontend and its README, the staging script, CHANGE_PLAN, PROJECT_PLAN. No change of the database.
- **Details (as built, 30 Dec 2026):**
  - **The backend decides** (`[NewPassword]` on the request, `Auth/PasswordStandard.cs`); the page only helps. Both have the same file with the rules, and a test fails when they differ. The API answers 400 with the first rule that is broken.
  - **Letters that are not English are refused,** not only counted as no letter. A password with Arabic letters could not be typed on a keyboard without them.
  - **The common passwords:** 9,789 of the 10,000 most common ones from *Pwdb-Public* by Ata Hakçıl (MIT licence), kept inside the program. Nothing is sent to another service. The word is compared in small letters and without the numbers and symbols at its end, so `Password2026!` is refused as "password".
  - **Name and email:** every part of the name and of the address before the @ that has three letters or more, compared without capitals. The part after the @ does not count: every student of a university shares it.
  - **When the name is checked for a forgotten password:** only after the right code, because the answer would tell a stranger something about the name. The code still works for another password.
  - **The page:** a rule that is met gets a tick. One that is only missing stays grey until the form is sent; a common password, a name in it or a letter that is not English is marked at once. A screen reader hears "met" or "not met". What is typed stays in the field and in the page's own connection to the server.
  - **Suggested first passwords** (for accounts made by others) have capital letters now and always meet the standard.
  - **The staging site:** its accounts keep their passwords. A reset replaces those from before the standard.
- **Tests:** `PasswordStandardTests` in the backend (35 cases) and for the website (7).

### D130. Archiving an account, and deleting it permanently
- **Decision (the user's):** two separate actions for Admins.
  - **Archive:** the person cannot sign in and is hidden from lists. Everything is kept, shared work still shows the name, and an Admin can restore it.
  - **Delete permanently,** for when the person asks for it: the profile, photo, background, skills, notifications, sessions and ID application are removed. Shared work stays with the name. The page asks for confirmation and says that it cannot be undone.
  - Never the last Admin, and never a university's only lead.
  - Pictures of university IDs are still deleted 30 days after the decision, also for archived accounts.
  - The privacy policy describes both, and how long backups still hold the data.
- **Why:** the policy promises a deletion on request, and nothing on the site could do it (question 2 of D126).
- **Source:** the user's work order of 30 Dec 2026 (evening), answer 2.
- **Changes:** D6 (accounts were only disabled), D30 (the last Admin cannot be disabled either), D126 (the text of the policy).
- **Affects:** DATABASE_V2, DOMAIN_MODEL_V2, SEQUENCE_DIAGRAMS (flow 21, flow 12, endpoint index), FUNCTION_DIAGRAM, USE_CASE_DIAGRAM (UC65, UC66, UC39), backend/Readme.md, Swagger, the frontend with the policy and the terms, CHANGE_PLAN, PROJECT_PLAN.
- **Details (as built, 30 Dec 2026):**
  - **Endpoints:** `POST /api/admin/accounts/{email}/archive`, `POST .../restore`, `DELETE /api/admin/accounts/{email}`, and `archived=true` for the list. All in `Auth/AccountArchiveService.cs`. Migration `ArchivedAccounts`: two columns and two checks.
  - **Hidden means everywhere:** the lists of students, representatives, evaluators and Admins, their counts, the numbers on the home pages, transfers and applications that wait. Nobody can invite an archived student, send them a job offer or appoint an archived representative. Only the Admins' filter "Archived" shows these accounts.
  - **A restored account is active,** also when it was disabled before it was archived.
  - **What stays after a deletion, with the name:** submitted solutions, reviews, challenges, answered job offers, support conversations and decisions about others. The person's organization and role stay with it. If there is nothing of the kind, not a single row is left.
  - **The email address goes too.** It is replaced by a random one that ends in `@deleted.invalid`, because other tables point to it. The site shows "Deleted account" in its place. The real address can be registered again.
  - **Teams:** a team that has not submitted loses the person, and the member who joined first leads it. A team of one is deleted. A submitted solution keeps the name; until its result is given, the member who joined first leads the team.
  - **A job offer that waits for an answer** ends as withdrawn. The person's transfer requests and invitations are removed.
  - **An Admin's open support conversations** go back to those that nobody has taken.
  - **The picture of a university ID is deleted first.** If that fails, nothing is changed and the Admin sees that it failed. Photo and background are deleted last; what fails there is found by the daily clean-up.
  - **Two Admins at the same moment** cannot close each other's accounts: the rows of all active Admins are held.
  - **On the site:** both actions are on each row of `/admin/users`. Archiving asks once. Deleting opens a box that says what goes, what stays and that it is final; the account's email address must be typed. The Admins' own tab and the pages of an organization offer only disabling, as before.
  - **Backups** hold the data for 14 more days. After a restore the deletions since that backup must be done again; the requests are in the mailbox of the contact address (backend/Readme.md, "Restore").
- **Tests:** `ClosedAccountTests` in the backend (11; one searches every text column of the database for the deleted address), three rows in `AccessRulesTests`, and new ones in `AdminAccountsTests`, `JobOffersTests` and `LegalPagesTests` for the website.
- **Not covered:** somebody whose application was refused has no account, so this function does not find them. Their request for deletion is still work by hand in the database.
- **Completed by:** D132, which deletes a rejected application on the site.

### D132. Deleting a rejected ID application
- **Decision (the user's):** "Delete application" on the ID applications page, only for refused applications. It asks for confirmation and says that it cannot be undone. Everything the application stored is deleted, including the picture. The person can apply again afterwards.
- **Why:** somebody whose application was refused has no account, so the deletion of accounts (D130) does not reach them, while the privacy policy promises it.
- **Source:** the user's message of 30 Dec 2026 (night), after the question at the end of D130.
- **Number:** D131 is the new PyTorch version, on the branch `pytorch-update` until its own update of the VM.
- **Changes:** D11 (a rejected application was kept without an end), D126 (the text of the policy), D130.
- **Affects:** DATABASE_V2, DOMAIN_MODEL_V2, SEQUENCE_DIAGRAMS (flow 9, endpoint index), FUNCTION_DIAGRAM, USE_CASE_DIAGRAM (UC67), backend/Readme.md, Swagger, the frontend with the policy, CHANGE_PLAN, PROJECT_PLAN. No migration.
- **Details (as built, 30 Dec 2026):**
  - **Endpoint:** `DELETE /api/verifications/{id}`, Admins only (`VerificationService.DeleteRejectedAsync`). 204; 404 when there is none; 409 "Only a rejected application can be deleted." for one that waits or was approved.
  - **What goes:** the picture, the application with the name, email address, university, password hash, result of the check, decision and note, the used code that confirmed the address, and the email about the decision, sent or not.
  - **The picture is deleted first.** If that fails, nothing is changed and the Admin sees that it failed.
  - **One application at a time.** Other applications of the same address stay, with the email about their own decision. The page of the deleted one still lists them, so that an Admin who answers a request finds all of them.
  - **After it,** signing in with that address answers as for an unknown one, and the person can apply again at once. The limit of 5 attempts in 15 minutes still counts the earlier ones.
  - **On the site:** the button is on each rejected row of `/admin/applications` and in "The decision" on the application's page. The first press asks, in the button's place. An application that another Admin deleted first counts as deleted.
  - **The log** has one line, with the Admin's reference and without the address.
  - **Backups** hold the data for 14 more days. After a restore the deletion must be done again (backend/Readme.md).
- **Tests:** 4 new in `VerificationTests` and a row in `AccessRulesTests`; 7 new in `AdminApplicationsTests` for the website. In Edge against the real backend: 19 checks, in both languages, four widths, light and dark.

### D133. The real site: its own VM, behind Pangolin, first as a showcase
- **Decision (the user's):**
  - The real site runs on its own VM (Ubuntu 24.04, 2 processors, 8 GB) with Docker Compose, behind the Pangolin that is installed there. All settings and scripts are in the repository; only the secrets are on the VM, filled in by the user.
  - Only the website joins Pangolin's Docker network. No port of the website, the API or the database is published. The API stays private. Pangolin itself, and the folder `/opt/pangolin`, are not touched.
  - Visitors' addresses are believed only from Pangolin, and two visitors have separate limits.
  - The website itself sends `www` to `talentbridge.company`. The site is open to everybody, without Pangolin's login.
  - **It is a showcase first,** with the invented data of the staging script, but without "Real Email University", and with at most 20 emails a day. Before real students all data are deleted and every secret is made new.
  - Every container has a memory limit. The ID AI reads the card's text, because the processor has AVX2.
  - A backup every night. Copies outside the VM come before real students, encrypted with a key that the user makes on another computer.
  - The staging site stays as it is, as the reserve for the showcase.
- **Why:** first the user asked for ports on the VM's own address, 10.0.0.4. Azure sends everything for the public address to exactly that one, and Docker's ports go past Ubuntu's firewall, so only Azure's rules would have protected them. On a shared Docker network there is no port to protect.
- **Source:** the user's messages of 31 Dec 2026. They end "don't set up the real server yet" in the deployment checklist.
- **Changes:** D78 (`.env.example` has empty values now), D79 (the nightly backup runs by itself there), D99 (the test data are used on a second site).
- **Affects:** `backend/Readme.md` ("The real site", "From the showcase to real students", Reverse proxy, Backups, Deployment checklist), the frontend's README, CHANGE_PLAN, PROJECT_PLAN. No change in the backend's code, endpoints, tables or settings.
- **Details (as built, 31 Dec 2026):**
  - **Files:** `docker-compose.production.yml` (what stays), `docker-compose.showcase.yml` (what goes before real students), `deploy/production/site.env` (settings that are not secret), `deploy/production/production.sh` (install, update, check, seed, backup, restore, rollback).
  - **Which address is believed:** the website trusts the range of Pangolin's network. The script reads it from Docker at every start, because the network can get another range when it is made again, and `check` compares it with the running website. The address of the Traefik container alone would change with each of its restarts, and then all visitors would share one limit without anybody noticing. On that network are only Pangolin's containers, the website and the VM itself.
  - **`www`:** a new setting of the website, `Site:Host`. Any other name in `AllowedHosts` gets a permanent redirect to the same page.
  - **Limits:** 768 MB each for the database, the backend and the website, 1.5 GB for the text AI, 2.5 GB for the ID AI. The AI services have a quarter of the usual share of the processors, which counts only when both processors are busy.
  - **Measured on GitHub, 31 Dec 2026:** with the text recognition, the ID AI peaked at 1,980 of 2,560 MB. One picture of 12 megapixels took 6 seconds, two at once 11. Database 91 MB, backend 126, website 84. The text AI reached its limit of 1,536 MB with file cache; on the staging VM it has 680 MB of its own and 1.2 GB with the model file. The whole workflow passed: installation, check in a browser through the stand-in for Pangolin, only the website reachable, two visitors with separate limits, an update, a failed update with the old version and its data back, and the nightly backup.
  - **Measured on the VM, 31 Dec 2026:** the ID AI peaked at 2,288 of 2,560 MB, with two pictures of 12 megapixels at once. One card takes 21 seconds, large or small, and the second of two at once 42, because the VM has one real processor core. A second thread for PyTorch doubled the work and saved nothing, so the default stays. The user chose 75 seconds instead of 30 for the ID check on this server (`IdVerificationAi__TimeoutSeconds`), below the website's 90 for an upload.
  - **Installed on 31 Dec 2026,** from `main`. The site stays closed until the user adds it in Pangolin.
  - **The secrets are never shown:** the script only looks whether they are filled in, and leaves out Docker's own message about a value it cannot read.
  - **Never server-wide:** no prune commands. Old images are removed by their names, only ours.
  - **An update that fails** puts the old version back with the data of the backup made just before, as on the staging site. For that the showcase's backup key is on the VM. Before real students it moves away, and then the data are put back by hand.
  - **A new workflow, *Real site*,** installs everything on GitHub's machine behind a stand-in for Pangolin with the same version of Traefik and the same names.
- **Tests:** `StartupTests` for the website (6 new cases: the redirect, no redirect without the setting, a wrong setting), and the workflow *Real site*.
- **Changed by D137 (31 Dec 2026):** while the site is closed in Pangolin, an update is checked only inside the VM.

### D134. The English texts say what the Arabic ones say, with one word for each thing
- **Decision (the user's):** the Arabic texts are the original. Every English text of the site was compared with its Arabic one, and what was wrong, incomplete or unnatural is corrected. The Arabic stays as it is, except one word on the home page ("وحقّق إنجازك").
- **Why:** many English texts were shorter or vaguer than the Arabic, and one thing had several names.
- **Source:** the user's messages of 31 Dec 2026: first a list of corrections, then the approval of 228 more, shown as old and new before anything changed.
- **Extends:** D91, D104, D110.
- **Affects:** the website's texts and its README, `Email/EmailTexts.cs` in the backend, CHANGE_PLAN. No endpoint, table, setting or rule. The API's titles stay as they are, so Swagger and the other backend documents do not change.
- **Words:** platform admin (not "Admin"), lead representative (not "lead"), two-step verification (not "two-factor"), solution and submit, conversation (not "thread"), request, reject, edit, view, status, has ended. A challenge is "for all students" or for one university. "Admin team" is the name of the tab.
- **Details (as built, 31 Dec 2026):**
  - **The API's titles** are written for programmers ("Submission not found."). The English pages show their own words for about 110 of them, from `Api/ApiTitles.English.cs`. A title without an entry is shown as the backend wrote it.
  - **Field names** in an error are readable in English too: "Full name", not "FullName" (`Api/FieldErrors.cs`).
  - **Emails:** the codes are "valid for" some minutes, the subject about an application is "A decision has been made on your TalentBridge application", and the test email says "Sending emails works." The Arabic emails did not change.
- **Tests:** four new ones for the website: no English text of the site and no title of the backend, as an English page shows it, has one of the old words; each own title still exists; each field has a readable name. In Edge: 48 pages of the five kinds of account in English at 1280, 768 and 360 pixels, with no text cut off and no page wider than the screen.

### D135. A company's challenge for one university is a collaboration: the university has to accept it
- **Decision (the user's):** until now the university only decided who sees such a challenge, and nobody there was asked (D14). Now the company asks the university, and the two run the challenge together.
  - **The request:** the company picks a partner university. After the automatic check has passed, the challenge waits for that university. Students do not see it. If the check blocks it, no request is sent.
  - **The answer:** the lead representative gets a notification and a page with the request and the full challenge, and accepts, or declines with a reason. College representatives can read it. An Admin answers only while the university has no active lead.
  - **Accepted:** the challenge opens to that university's students. The card and the page show both names, as a collaboration.
  - **Declined:** the company is told and reads the reason. It can ask another university, open the challenge to all students, or withdraw it. It can do the same while the request still waits. The same university is asked again only after the company has changed the challenge.
  - **After accepting,** the university's representatives follow the challenge without changing anything: the teams, which of them have submitted, and the winner. The lead sees every team, a college representative the teams whose leader studies there, all of them the totals and the winner. The company's evaluators still score and choose the winner.
  - **The university cannot cancel after accepting.** It contacts support, and an Admin can close the challenge. The page says so before the lead accepts.
  - **Changes by the company:** another university needs a new request. That, and opening the challenge to all students, is possible until the first team exists, also for an Admin; a university that had accepted is told that the collaboration has ended. Any other edit keeps the acceptance, runs the automatic check again and tells the university.
  - **The deadline:** nobody accepts after it. The company sets a new one first. Declining still works. A new request needs a deadline in the future.
  - **Admins:** an edit, an unblocking or a manual check never skips the university's answer.
  - **Withdrawing** is final, like closing. Declined and withdrawn challenges do not count as copies, so the company can post a corrected one.
  - **Challenges that are open already** stay open, also after an edit. They are shown as for the students of that university, not as a collaboration.
  - A university's own challenge for its own students needs no request.
- **Why:** a university should know and agree before a company reaches its students in its name. Before, "through a partner university" said more than was true.
- **Source:** the user's message of 31 Dec 2026 with ten requirements, and the answers to four questions with two additions on the same day.
- **Changes:** D14, D16, D36, D37, D60, D62. **Extends:** D39, D55, D64, D66, D104, D105, D118.
- **Affects:** DATABASE_V2, DOMAIN_MODEL_V2, sequences 3 and 10 and the new 22, FUNCTION_DIAGRAM (F30, F38, F39), USE_CASE_DIAGRAM (UC7, UC8, UC35, the new UC68 to UC71), Swagger, `backend/Readme.md`, FRONTEND_GAPS, CHANGE_PLAN, PROJECT_PLAN, the Backend Chapter.
- **Details (as built, 31 Dec 2026, the backend):**
  - **Table `Collaborations`:** one row for each request, with the answer, the reason and how it ended. The challenge keeps them all; one at most is waiting or accepted. Three new states of a challenge: `PendingUniversity`, `DeclinedByUniversity`, `Withdrawn`.
  - **One way to approve a text:** every approval goes through one method of `Challenge` (`Pass`), which opens the challenge or asks the university. So no path skips the answer.
  - **Nobody accepts a text they have not read:** the challenge counts its changes (`Revision`), and an answer names the one that was read. After a change the page has to be read again (409).
  - **No two decisions at once:** an answer, an edit, withdrawing, closing and an Admin's decisions hold the challenge's row. An edit is refused if somebody else changed or decided something while the AI was checking it (409). The first team and a change of university cannot pass each other either.
  - **Also decided while building:** the limit "until the first team exists" holds for every change of who a company's challenge is for, also from all students to one university. A challenge that has ended keeps who it was for. A waiting challenge counts for the copy check, so that one text cannot go to several universities at once.
  - **An Admin's edit of a declined challenge** leaves it declined, unless it moves the challenge to other students. Only the company asks the same university again.
  - **A university that is no longer a partner** cannot accept. It can still decline.
  - **Who sees what:** the state of a request and the reason are seen by the company, that university's representatives and Admins. Everybody else sees only that a collaboration was accepted. Evaluators of the university see the challenge once it is open.
  - **Endpoints:** `GET /api/collaborations`, `GET /api/challenges/{id}/collaboration`, `POST …/accept`, `POST …/decline`, `POST /api/challenges/{id}/withdraw`.
  - **Migration `UniversityCollaborations`:** marks the company challenges for one university that are open (`OpenedBeforeCollaborations`) and changes nothing else in the existing data. One that is blocked or waits for a review asks its university once its text is approved.
  - **Tests:** `CollaborationTests` (21 new) and changes in five other classes.
- **Details (as built, 31 Dec 2026, the pages of the company and the students):**
  - **The form** says under the chosen university what happens: it gets a request, the request waits, the acceptance stays, or an older challenge stays open. It says before saving when a change ends a collaboration or withdraws a request. From the first team on it only shows who the challenge is for. A deadline that has passed is kept as before, except when another university or all students are chosen, or when a declined challenge is sent again.
  - **The challenge's page** says where the request stands, shows the university's reason, and has "Withdraw the challenge", with a question. The list has the tabs "Waiting for the university" and "Declined". The home page lists what the company has to act on first: declined, blocked, then what only waits.
  - **Both names** stand on the card and the page of a challenge, in the suggestions and on the team's page. A challenge from before D135 shows only "for the students of", without the word collaboration.
- **Details (as built, 31 Dec 2026, the pages of the university and the Admins, the legal texts):**
  - **`/university/collaborations`** lists the requests by their state, for the lead and the colleges' representatives. **`/university/collaborations/{id}`** shows the request and the whole challenge. Before accepting it says that the university cannot cancel by itself, and that an Admin can close the challenge when support is asked. Accepting asks once more; declining needs a reason.
  - **Following it:** the same page then has the teams with their members, which of them have submitted, and the winner. It has no link to a solution and no scores.
  - **A change by the company:** while it is being checked, the page says so and nobody can answer. An answer to an older text is refused, and the page then shows the new one.
  - **The lead** sees a number in the sidebar and the requests on the home page. **An Admin** sees a list on the home page only while a university without an active lead has a request.
  - **An Admin's page of a challenge:** where approving, unblocking or changing does not open the challenge but asks the university, the page says so before and after.
  - **The privacy policy and the terms** have the new parts, with the date 31 December 2026.
  - **Tests:** 64 more in `frontend.Tests` for all the pages of D135.
- **Details (as built, 31 Dec 2026, the test data and the last check):**
  - **Test data:** the script of the staging site and the showcase (`deploy/staging/seed.py`) also makes a request that waits for Test University, and a challenge that it accepted, with two teams and one submission. It makes them on a site that is updated too. If an account has another password there by now, or two-step verification, this part is left out and the update goes on.
  - **Checked in Edge against the real backend,** in Arabic and English, light and dark, at 1280, 768 and 360 pixels: posting, declining with a reason, asking again (refused without a change), accepting, the lead's and a college's view of the teams, the students' list, page and team, an Admin who unblocks, answers for a university without an active lead and withdraws, the notifications and the legal texts. Corrected on the way: the company's tab is "Declined", so that the row of tabs fits in English; a long university name no longer breaks the words before it into narrow lines on a phone; the text about withdrawing also fits when an Admin does it.
  - **The Backend Chapter** (Word) describes D133, D134 and D135.
- **Extended by D136 (31 Dec 2026):** the university's lead is also told when a challenge that the university had accepted is closed before its deadline, and the company when an Admin closes or withdraws its challenge.

### D136. Who is told when an Admin ends a challenge, or when one with a university ends early
- **Decision (the user's):**
  - When an Admin closes or withdraws a challenge, the representatives who manage it and whoever posted it get a notification. This includes a university's own challenge.
  - When a challenge that a university had accepted is closed before its deadline, by the company or an Admin, the university's lead gets a notification.
  - Nobody is told about their own action, and nobody gets the same notification twice.
- **Why:** until now an Admin could end a challenge, and the company heard nothing, except its evaluators when solutions waited for a score. A university that had accepted a challenge did not hear that its students can no longer submit.
- **Source:** found in the last check of D135 on 31 Dec 2026, and the user's message of the same day.
- **Extends:** D39, D104, D135.
- **Affects:** DATABASE_V2 and DOMAIN_MODEL_V2 (`NotificationKind`, who is told), sequences 10 and 22, FUNCTION_DIAGRAM, USE_CASE_DIAGRAM (UC8, UC71), Swagger, CHANGE_PLAN, PROJECT_PLAN, the Backend Chapter. No new table, column, setting or endpoint, and no migration: the kind is stored as text.
- **Details (as built, 31 Dec 2026):**
  - **Three kinds:** `ChallengeClosedByAdmin`, `ChallengeWithdrawnByAdmin` and `CollaborationClosed`, written in the same save as the action (`Notifier`).
  - **The representatives who manage it:** at a company all of them; at a university those of the challenge's college and the lead (D64). Disabled accounts are left out.
  - **After the deadline** the university is not told: its students could not submit any more anyway. The company is always told that it was an Admin.
  - **An evaluator who posted the challenge** can get two notifications when an Admin closes it early: that it was closed, and that solutions wait for a score. These are two different things.
  - **Challenges for one university from before D135** have no university that accepted, so nobody there is told.
  - **A waiting request that an Admin withdraws:** the university is told as before (D135). That text no longer says that the company withdrew it, because it can be an Admin.
  - **No emails**, as for the other kinds.
  - **Tests:** four new ones in `NotificationTests` and `CollaborationTests`; the website's tests cover the text in both languages, the picture and the page of each kind.

### D137. An update of the real site while it is closed in Pangolin
- **Decision (the user's):** before `production.sh update` stops the site, it looks whether the site is open to visitors. When it is closed, the new version is checked only inside the VM, and the script says so. When it is open, the whole check stays as it was.
- **Why:** the check after an update opened the site through Pangolin without a login. While the user keeps the site closed, that check cannot pass, and every update would have been taken back.
- **Source:** the user's message of 31 Dec 2026.
- **Changes:** D133. **Extends:** D80.
- **Affects:** `deploy/production/production.sh`, the workflow *Real site* and its stand-in for Pangolin, `backend/Readme.md`, CHANGE_PLAN. No change in the backend's code.
- **Details (as built, 31 Dec 2026):**
  - **What counts as open:** Pangolin lets visitors through, so our website answers (200), or Pangolin says that it does not (502, 504). Everything else counts as closed: Pangolin's login (it answers 401 there), a redirect, no such site, no answer. The script prints what it saw.
  - **A bad certificate** does not count as closed. The whole check runs and fails on it, as before.
  - **Asked before the site is stopped,** so an update never decides this from a site that it has stopped itself.
  - **It works for the first update already:** the installed script only fetches the new version and hands over to that version's script, which does the rest.
  - `check` by itself still means the whole check, for the moment after the site was opened. `check inside` leaves out Pangolin.
  - **Tested on GitHub:** a second job installs the version on `main` with that version's own script, puts a login in front of the site, updates it to the new version, and then opens it and runs the whole check. The first job shows that the script knows an open site, a closed one and one that Pangolin does not know, and that an update of an open site still runs the whole check.

### D138. The site can be installed as an app; it still needs a connection
- **Decision (the user's):** the small version of the installable app (PWA).
  - A phone or a computer can install the site: it then has our name and logo, opens in a window of its own without the browser's bars, and uses our colours.
  - The pages still need a connection, because the site stays Blazor Server. Without one, the browser shows a page of ours, "You are offline", with a button to try again, in the language and the theme of the site.
  - Nothing is stored for that: no pages, no files, no personal data, nothing of the sign-in. So after an update nobody gets an old file.
  - No push notifications and no use of the pages without a connection.
- **Why:** the first plan had an installable app, and this much of it is possible without leaving Blazor Server (D88). Pages that open without a connection are not.
- **Source:** the user's message of 1 Jan 2027.
- **Changes:** D88 (an installable app was future work), D93 (it was not included). **Keeps:** D90, D97, D109 (sign-in), D95 (languages), D125 (security headers).
- **Affects:** the website only. PROJECT_PLAN, `FRONTEND_GAPS.md`, CHANGE_PLAN, the frontend README, the Backend Chapter. No change in `backend/`, in the database or in the privacy policy, because nothing about the visitor is stored.
- **Details (as built, 1 Jan 2027):**
  - **The app's file** is `wwwroot/manifest.webmanifest`. The browser loads it with the visitor's cookies (`crossorigin="use-credentials"`): while the site is closed behind Pangolin's login, it would be refused without them.
  - **"Full screen"** means without the browser's bars (`standalone`). The phone's own bar with the time and the battery stays, in the colour of our header in both themes.
  - **The icons** are PNG pictures of `assets/logo.svg`: 192 and 512 pixels, one with room around the logo that Android cuts into its own shape, and one for the iPhone.
  - **The worker,** `wwwroot/service-worker.js`, looks only at the opening of a page and always asks the server. Any answer is passed on, also an error or a login page; only when there is none does it show the offline page. That page is text inside the worker, so no store is needed. Files, the live connection and what a page sends are none of its business.
  - **A new version of the worker** is used at once. The browser asks the server for it at the next opening of a page.
  - **Closing the app is closing a tab,** so the sign-in rules stay as they are:
    - Without "Remember me" the sign-in ends: the app asks for it when it is opened again. Where the browser tells the server that the window was closed, the session ends there after a minute, otherwise after 8 hours (D109). Some browsers lose that message when a worker stands in between, so what a page sends goes past the worker where the browser can do that.
    - With "Remember me" the app stays signed in, until 14 days without a visit.
    - On Android and on computers the app shares "Remember me" with the browser it was installed from. On an iPhone it has a storage of its own: people sign in once in the app, also when they are signed in in Safari.
  - **Tested** in Edge, in a window as installed apps have it: both languages and themes; closing the app with and without "Remember me"; a duplicated window; the reconnect box; a login in front of the site, also one that has run out; an update. The automatic tests run the worker itself (`InstallableAppTests`) and check its file, the icons and the headers as the server sends them (`StartupTests`). **Not tested on a real phone.**
