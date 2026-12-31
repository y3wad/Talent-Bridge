# TalentBridge Database Schema

TalentBridge links companies, universities and students through real-world challenges. Companies and universities post challenges, students and teams submit solutions, evaluators score them, and winning teams receive rewards. Companies can also send job offers to students.

- **Backend:** ASP.NET Core (C#)
- **Database:** PostgreSQL
- **Access layer:** Entity Framework Core (Npgsql provider), code-first migrations in `backend/Migrations`
- **Naming:** follows C# conventions. Entities are singular PascalCase classes (`Student`), tables are plural PascalCase (`Students`, from the `DbSet` names), and columns are PascalCase properties (`FullName`). Primary keys are named `Id`, with these exceptions: `Accounts` and `Students` use `Email` as their primary key, and the link tables `TeamMembers`, `StudentSkills`, `ChallengeCategories`, `ChallengeSkills` and `JobOfferRecipients` use composite keys. Types in this document are C# types.
- **Decisions:** the reasons behind this design are recorded in [`DECISIONS.md`](../../DECISIONS.md).

> This document describes the current design. If you change an entity or add a migration, update this file in the same commit.

## Entity relationship diagram

```mermaid
erDiagram
    Accounts ||--o| Admins : "is"
    Accounts ||--o| Students : "is"
    Accounts ||--o| Representatives : "is"
    Accounts ||--o| Evaluators : "is"
    Accounts ||--o{ Challenges : posted
    Accounts ||--o{ JobOffers : sent
    Accounts ||--o{ SupportThreads : opened
    Accounts ||--o{ SupportMessages : wrote
    Accounts ||--o{ RefreshTokens : "signed in with"
    RefreshTokens |o--o| RefreshTokens : "replaced by"
    Accounts ||--o{ TwoFactorRecoveryCodes : "can recover with"
    Accounts ||--o{ TwoFactorEvents : "two-factor history"
    Accounts ||--o{ TwoFactorResets : "lost the phone"
    Accounts ||--o{ Notifications : "is told"
    Accounts ||--o{ AccountPictures : "is shown with"
    Admins |o--o{ StudentVerifications : reviewed
    Admins |o--o{ Challenges : moderated
    Admins |o--o{ SupportThreads : "assigned to"
    Admins |o--o{ Rewards : "last changed"
    Representatives ||--o{ SupportThreads : "talks in"
    SupportThreads ||--|{ SupportMessages : contains
    Organizations ||--o{ Representatives : has
    Organizations ||--o{ Colleges : has
    Colleges ||--o{ Majors : teaches
    Colleges |o--o{ Representatives : "belongs to"
    Majors |o--o{ Students : studies
    Students ||--o{ MajorTransfers : "moved by"
    Majors ||--o{ MajorTransfers : "from / to"
    Accounts ||--o{ MajorTransfers : "requested / decided"
    Majors |o--o{ StudentVerifications : "applied with"
    Categories |o--o{ Majors : "recommended as"
    Colleges |o--o{ SupportThreads : "scope of"
    Organizations ||--o{ Evaluators : has
    Organizations ||--o{ Students : has
    Organizations |o--o{ StudentVerifications : "applied to"
    Organizations ||--o{ Challenges : posts
    Organizations |o--o{ Challenges : targetedBy
    Organizations |o--o{ Teams : "represented by"
    Organizations ||--o{ JobOffers : makes
    Students ||--o{ StudentSkills : has
    Skills ||--o{ StudentSkills : "used in"
    Skills ||--o{ ChallengeSkills : "used in"
    Students ||--o{ Teams : created
    Students ||--o{ TeamMembers : joins
    Students ||--o{ JobOfferRecipients : receives
    Teams ||--|{ TeamMembers : contains
    Teams ||--o{ TeamInvitations : sends
    Students ||--o{ TeamInvitations : receives
    Challenges ||--o{ Teams : "teams for"
    Teams ||--o| Submissions : submits
    Submissions ||--|{ SubmissionMembers : records
    Students ||--o{ SubmissionMembers : "recorded in"
    Students |o--o{ SupportThreads : "reported in"
    Teams |o--o{ Challenges : completed
    Challenges ||--o{ Collaborations : "asks for"
    Organizations ||--o{ Collaborations : "is asked"
    Accounts |o--o{ Collaborations : answers
    Challenges ||--o{ ChallengeCategories : has
    Challenges ||--o{ ChallengeSkills : requires
    Categories ||--o{ ChallengeCategories : "used in"
    Challenges ||--o{ Submissions : receives
    Submissions ||--o{ Evaluations : gets
    Evaluators ||--o{ Evaluations : writes
    Submissions ||--o{ Rewards : earns
    Evaluators ||--o{ Rewards : grants
    Rewards |o--o{ JobOffers : "linked to"
    Submissions |o--o{ JobOffers : "linked to"
    JobOffers ||--|{ JobOfferRecipients : "addressed to"

    Accounts {
        string Email PK
        string PasswordHash
        AccountRole Role
        bool IsActive
        DateTime CreatedAt
        DateTime LastSignInAt "nullable"
        string TwoFactorSecret "nullable, encrypted"
        DateTime TwoFactorEnabledAt "nullable"
        long TwoFactorLastTimeStep "nullable"
        DateTime PasswordResetAt "nullable"
        DateTime TwoFactorSuggestionDismissedAt "nullable"
        DateTime ArchivedAt "nullable"
        DateTime DeletedAt "nullable"
    }
    EmailConfirmations {
        Guid Id PK
        EmailCodePurpose Purpose
        bool SendsEmail
        string Email
        string CodeHash
        DateTime CreatedAt
        DateTime ExpiresAt
        int Tries
        DateTime ConfirmedAt "nullable"
        DateTime CancelledAt "nullable"
    }
    Notifications {
        long Id PK
        string AccountEmail FK
        NotificationKind Kind
        string Title
        string Name "nullable"
        string TargetId "nullable"
        DateTime CreatedAt
        DateTime ReadAt "nullable"
    }
    AccountPictures {
        int Id PK
        string AccountEmail FK
        PictureKind Kind
        string Name
        DateTime UploadedAt
    }
    OutgoingEmails {
        int Id PK
        OutgoingEmailKind Kind
        string Email
        string Language
        DateTime CreatedAt
        int Failures
        DateTime NextTryAt
        DateTime SentAt "nullable"
    }
    TwoFactorRecoveryCodes {
        int Id PK
        string AccountEmail FK
        string CodeHash
        DateTime CreatedAt
        DateTime UsedAt "nullable"
    }
    TwoFactorEvents {
        int Id PK
        string AccountEmail FK
        TwoFactorEventKind Kind
        string ByAdminEmail "nullable"
        DateTime At
    }
    TwoFactorResets {
        int Id PK
        string AccountEmail FK
        DateTime RequestedAt
        DateTime TakesEffectAt
        string CancelTokenHash UK
        DateTime CancelledAt "nullable"
        DateTime DoneAt "nullable"
    }
    RefreshTokens {
        int Id PK
        string AccountEmail FK
        string TokenHash UK
        DateTime CreatedAt
        DateTime ExpiresAt
        DateTime RevokedAt "nullable"
        int ReplacedByTokenId FK "nullable"
    }
    Admins {
        int Id PK
        string Email FK "unique"
        string Name
        string JobTitle
    }
    Organizations {
        int Id PK
        string Name
        OrganizationType Type
        bool IsPartner
        string City "nullable"
        string EmailDomain "nullable"
        DateTime CreatedAt
    }
    Representatives {
        int Id PK
        int OrganizationId FK
        string Email FK "unique"
        string Name
        bool IsLead
        int CollegeId FK "nullable"
    }
    Colleges {
        int Id PK
        int UniversityId FK
        string Name
        DateTime CreatedAt
    }
    Majors {
        int Id PK
        int CollegeId FK
        string Name
        int CategoryId FK "nullable"
    }
    Evaluators {
        int Id PK
        int OrganizationId FK
        string Email FK "unique"
        string Name
    }
    Students {
        string Email PK, FK
        int OrganizationId FK
        string FullName
        string PhoneNumber
        int MajorId FK "nullable"
        bool ProfileSetupCompleted
    }
    StudentVerifications {
        int Id PK
        string Email
        VerificationMethod Method
        VerificationStatus Status
        string FullName
        int OrganizationId FK "nullable"
        int MajorId FK "nullable"
        string NewUniversityName "nullable"
        string PasswordHash "nullable"
        string ProofReference "nullable"
        DateTime ProofDeletedAt "nullable"
        bool AiSuspicious "nullable"
        double AiScore "nullable"
        string AiReasons "nullable"
        int ReviewedByAdminId FK "nullable"
        string ReviewNote "nullable"
        DateTime SubmittedAt
        DateTime ReviewedAt "nullable"
    }
    Skills {
        int Id PK
        string Name
    }
    StudentSkills {
        string StudentEmail PK, FK
        int SkillId PK, FK
    }
    Categories {
        int Id PK
        string Name
    }
    Challenges {
        Guid Id PK
        int PostedByOrganizationId FK
        string PostedByEmail FK
        int TargetUniversityId FK "nullable"
        Guid CompletedByTeamId FK "nullable"
        string Title
        string Description
        string Goals
        string[] Objectives
        string[] Deliverables
        string[] EvaluationCriteria
        ChallengeDifficulty Difficulty "nullable"
        int EstimatedHours "nullable"
        int MinTeamSize "nullable"
        int MaxTeamSize "nullable"
        ChallengeVisibility Visibility
        ChallengeStatus Status
        DateTime Deadline
        double QualityScore "nullable"
        string QualityReasons "nullable"
        string AdminNotes "nullable"
        DateTime QualityCheckedAt "nullable"
        int ModeratedByAdminId FK "nullable"
        DateTime ModeratedAt "nullable"
        DateTime CreatedAt
        int Revision
        bool OpenedBeforeCollaborations
    }
    Collaborations {
        int Id PK
        Guid ChallengeId FK
        int UniversityId FK
        CollaborationStatus Status
        string Title
        int Revision
        DateTime RequestedAt
        string DecidedByEmail FK "nullable"
        DateTime DecidedAt "nullable"
        string DeclineReason "nullable"
        DateTime EndedAt "nullable"
    }
    ChallengeCategories {
        Guid ChallengeId PK, FK
        int CategoryId PK, FK
        double Score "nullable"
    }
    ChallengeSkills {
        Guid ChallengeId PK, FK
        int SkillId PK, FK
    }
    Teams {
        Guid Id PK
        Guid ChallengeId FK
        string CreatedByEmail FK
        string Name
        DateTime CreatedAt
        int UniversityId FK "nullable"
        RepresentationStatus RepresentationStatus "nullable"
        DateTime RepresentationRequestedAt "nullable"
        string RepresentationDecidedByEmail FK "nullable"
        DateTime RepresentationDecidedAt "nullable"
    }
    TeamMembers {
        Guid TeamId PK, FK
        string StudentEmail PK, FK
        Guid ChallengeId FK
        MemberRole MemberRole
        DateTime JoinedAt
    }
    TeamInvitations {
        int Id PK
        Guid TeamId FK
        string StudentEmail FK
        TeamInvitationStatus Status
        DateTime CreatedAt
        DateTime RespondedAt "nullable"
    }
    Submissions {
        int Id PK
        Guid ChallengeId FK
        Guid TeamId FK
        string SolutionUrl
        SubmissionStatus Status
        string RejectionFeedback "nullable"
        DateTime SubmittedAt
    }
    SubmissionMembers {
        int SubmissionId PK, FK
        string StudentEmail PK, FK
        MemberRole MemberRole
    }
    Evaluations {
        int Id PK
        int SubmissionId FK
        int EvaluatorId FK
        int Score
        string WhatWorkedWell
        string WhatToImprove
        DateTime CreatedAt
        DateTime UpdatedAt "nullable"
    }
    Rewards {
        int Id PK
        int SubmissionId FK
        int GrantedByEvaluatorId FK
        RewardType RewardType
        string Description
        decimal Amount "nullable"
        DateTime GrantedAt
        DateTime UpdatedAt "nullable"
        int UpdatedByAdminId FK "nullable"
    }
    JobOffers {
        int Id PK
        int CompanyId FK
        string SentByEmail FK
        int RewardId FK "nullable"
        int SubmissionId FK "nullable"
        string Title
        DateTime SentAt
    }
    JobOfferRecipients {
        int JobOfferId PK, FK
        string StudentEmail PK, FK
        JobOfferStatus Status
        DateTime RespondedAt "nullable"
    }
    SupportThreads {
        int Id PK
        int RepresentativeId FK
        int AssignedAdminId FK "nullable"
        string OpenedByEmail FK
        string Subject
        string ReportedStudentEmail FK "nullable"
        int CollegeId FK "nullable"
        SupportThreadStatus Status
        DateTime CreatedAt
        DateTime ClosedAt "nullable"
    }
    SupportMessages {
        int Id PK
        int ThreadId FK
        string SenderEmail FK
        string Body
        DateTime SentAt
    }
    MajorTransfers {
        int Id PK
        string StudentEmail FK
        int FromMajorId FK
        int ToMajorId FK
        string RequestedByEmail FK
        MajorTransferStatus Status
        string DecidedByEmail FK "nullable"
        DateTime CreatedAt
    }
```

## How the platform works

1. Everyone who logs in has one row in **`Accounts`** (email, password hash, role, active flag). The role is `Student`, `Representative`, `Evaluator` or `Admin`. Each role has a profile row that shares the account's email. **Admins** are TalentBridge staff (site moderators and managers); their profile tells staff members apart. A disabled account (`IsActive = false`) cannot log in, and its existing sessions stop working at once. An Admin can also archive an account, which hides it too, or delete it permanently when its owner asks for it (D130). Logging in returns a short-lived access token and a **refresh token**, which is stored hashed in `RefreshTokens` and replaced on every use. The first Admin is created at startup from configuration; later Admins are added by an Admin.
2. **Organizations** are companies or universities. A **partner** university (`IsPartner = true`) has signed a collaboration agreement. Universities have no login of their own: like companies, they act through their **representatives** and **evaluators**. A university is split into **colleges**, each with its list of **majors**. It has one **lead representative** for the whole university; its other representatives each belong to one college (D55).
3. Only **verified** students get an account. A student registers in one of two ways:
   - **Partner university:** the email must match the university's `EmailDomain`. The account is created straight away.
   - **Non-partner university:** the applicant uploads proof (a student ID). The application is stored in `StudentVerifications`, with no account yet. The AI service may flag the image as suspicious, but an **Admin** always reviews the proof. On approval, the backend creates the account and student profile, and also creates the university with `IsPartner = false` if the applicant typed in a new one, unless the Admin links a listed university instead (D53). The applicant sees the result by logging in with the email and password they applied with. A rejected applicant can apply again; every attempt is kept.
   After the first sign-in a student goes through a short setup: the major, when none is chosen yet, and their **skills**, picked from the list (D12, D102). It can be left for later.
4. A **representative or evaluator** posts a **challenge** for their organization, filling in the challenge template (description, deliverables, evaluation criteria and required skills).
   - A company challenge is either `Public` (straight to students) or `University`, for the students of one partner university (`TargetUniversityId`). Such a challenge is a **collaboration** (D135): once it passes the check, the university gets a request (`Collaborations`), and students see the challenge only after its lead representative has accepted. If the university declines, the company reads why, and can ask another university, open the challenge to all students, or withdraw it.
   - A university can post its own challenges, either `Public` or `University` (for its own students only).
   - A `University` challenge is visible only to students of that partner university.
5. When a challenge is posted or edited, the AI service assigns one or more **categories** (a project can need several majors), and checks whether the challenge is low-effort. A low-effort challenge is **blocked**: it is hidden from students but not deleted. Every edit is checked again, and an Admin can also unblock it. Admins can also edit, close and re-categorize any challenge; an Admin's edit is not checked and opens the challenge (D62). If the AI service fails, the challenge waits in `PendingReview` and Admins do the check by hand. None of this replaces the answer of a university that has to accept the challenge first (D135).
6. **Students** form a **team** for each challenge they take part in; the next challenge gets a new team, with the same students or others. A team of one is allowed, so solo and group work use the same tables. A team and its members are managed together as one unit. The creator is added automatically as the leader; only the leader invites or removes members, and students join by accepting. A team can ask to represent its university, and the university's lead or a representative of the leader's college approves it (D66).
7. A team sends one **submission** to its challenge, which records its members; they stay fixed until the result. The submission moves through `Submitted`, `UnderReview` and `Evaluated`, then ends as `Winner` or `NotSelected` (valid, did not win). An invalid submission is `Rejected`, with optional feedback for the team.
8. **Evaluators** of the posting organization score submissions through **evaluations**. They are always the final evaluators, including for company challenges run together with a partner university, whose representatives follow the teams and the result but score nothing.
9. Review starts after the deadline. Each evaluator gives one score from 0 to 100 with two required feedback texts; the team sees only the feedback, after the result. Selecting a winner sets the challenge's `CompletedByTeamId`, grants **at least one reward**, closes the challenge, and marks the other valid submissions `NotSelected`; invalid ones are `Rejected`. `Winner` and `NotSelected` count as participation on students' profiles. A reward always goes to the whole team through its submission, records the evaluator who granted it, and stays with the submission after the challenge is finished.
10. A company's representatives or evaluators can send **job offers** to one or more students. An offer can be linked to a win (`RewardId`, `SubmissionId`) or sent on its own, for example to a student who did not win. Each recipient accepts or declines separately. Representatives and Admins can withdraw an offer.
11. Students, representatives and evaluators read on the site what happened: every action that concerns somebody else writes a **notification** for them (D104). An applicant with an ID gets an email when an Admin has decided.
12. Representatives and Admins talk through **support threads**: a real-time direct channel for problems, kept with its messages. A university's thread belongs to one college (that college's representatives and the lead see it) or is university-wide (only the lead sees it); a company's thread is seen by the whole company. Admins see every thread (D55).

## Tables

Each table lists the C# property type and the PostgreSQL column type that Npgsql maps it to. A `?` after a C# type means the property is nullable.

### Accounts

One row for every login. Store the email normalized (trimmed, lowercase).

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Email | string | text | PK | Login email |
| PasswordHash | string | text | | Hashed password. Never store plain text |
| Role | AccountRole | text | | `Student`, `Representative`, `Evaluator` or `Admin` |
| IsActive | bool | boolean | | `false` disables the account (it cannot log in). Also `false` while it is archived (`CK_Accounts_ArchivedIsInactive`) |
| CreatedAt | DateTime | timestamptz | | Account creation time (UTC) |
| LastSignInAt | DateTime? | timestamptz | | The last sign-in (UTC): the right password, and the code where two-factor authentication is on. A refresh and a changed password do not count. Null when there was none since the column was added on 30 December 2026 (D106) |
| TwoFactorSecret | string? | text | | The TOTP secret, encrypted with ASP.NET Core Data Protection (D86). Set when setup starts; null when two-factor authentication is off |
| TwoFactorEnabledAt | DateTime? | timestamptz | | When two-factor authentication was turned on by the first valid code (UTC); null while off or during setup |
| TwoFactorLastTimeStep | long? | bigint | | The last accepted TOTP time step; a code of this step or an earlier one is refused (replay protection) |
| PasswordResetAt | DateTime? | timestamptz | | When a new password was last chosen with a code by email (UTC, D103). For 7 days after that, two-factor authentication cannot be reset by email (D108). Null when it never happened since the column was added on 30 December 2026 |
| TwoFactorSuggestionDismissedAt | DateTime? | timestamptz | | When a representative dismissed the suggestion to turn two-factor authentication on (UTC, D123). Null: it is still shown while two-factor authentication is off |
| ArchivedAt | DateTime? | timestamptz | | When an Admin archived the account (UTC, D130): nobody can log in with it and no list shows it. Null when it is not archived. Also set on a deleted account (`CK_Accounts_DeletedIsArchived`) |
| DeletedAt | DateTime? | timestamptz | | When the account was deleted permanently (UTC, D130). Set only when shared work still needs the person's name: then the row and its profile stay with the name, the organization and the role, and `Email` is a random address that ends in `@deleted.invalid`. Otherwise the row itself is gone |

### RefreshTokens

One row for every refresh token issued at login or refresh. Only a hash of the token is stored. Refreshing revokes the used token and links it to its replacement (rotation). Presenting a token that was already replaced revokes every token of the account, because it may have been stolen; only within 10 seconds of the swap (`Jwt:RefreshReuseGraceSeconds`) does it get the same replacement again (D94). The replacement is computed from the used token with a key only the server has, so its plain value is not stored here either. Logging out revokes the token, and disabling an account revokes all of its tokens. A job deletes tokens that expired more than 30 days ago, at startup and then once a day (D106).

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier |
| AccountEmail | string | text | FK → Accounts.Email | Owner account. Indexed |
| TokenHash | string | text | Unique | SHA-256 of the token sent to the client, hex encoded |
| CreatedAt | DateTime | timestamptz | | When it was issued (UTC) |
| ExpiresAt | DateTime | timestamptz | | When it stops working (UTC). Set from `Jwt:RefreshTokenDays` |
| RevokedAt | DateTime? | timestamptz | | When it was revoked (UTC): used, logged out, password changed (D92), 2FA reset, or account disabled. For a used token, the grace window counts from here (D94) |
| ReplacedByTokenId | int? | integer | FK → RefreshTokens.Id | The token that replaced it on refresh. Set to null if that token is deleted |

### EmailConfirmations

The codes sent to an email address: before a registration or an ID application (D100), for a forgotten password (D103), and to reset two-factor authentication after a lost phone (D108). One row per code. Rows are deleted 24 hours after they were made; until then the limits per address and for the whole site are counted from them. The table has no relationship: most of these addresses have no account.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | Guid | uuid | PK | The attempt's ID, from the secure random generator. Only the browser that asked for the code gets it |
| Purpose | EmailCodePurpose | varchar(20) | | `Registration` (also for an ID application), `PasswordReset` or `TwoFactorReset`. A code for one never works for another |
| SendsEmail | bool | boolean | | False when a new password was asked for with an address that has no active account: no email goes out and no code fits the row, but it counts in the limits of the address. Not counted in the site's emails of the day |
| Email | string | varchar(256) | | The address, trimmed and lowercase. Not a foreign key. Indexed with `CreatedAt` |
| CodeHash | string | varchar(64) | | HMAC-SHA-256 of the ID and the code, hex encoded. The code itself is never stored |
| CreatedAt | DateTime | timestamptz | | When it was sent (UTC). Indexed |
| ExpiresAt | DateTime | timestamptz | | When it stops working (UTC). Set from `EmailCodes:LifetimeMinutes` |
| Tries | int | integer | | How often a code was tried with it, the right one included |
| ConfirmedAt | DateTime? | timestamptz | | When the right code came (UTC). A code works once |
| CancelledAt | DateTime? | timestamptz | | When a newer code for the same address replaced it (UTC). A code for two-factor authentication also ends when somebody gives a valid two-factor code, or when the password is reset |

### Notifications

What an account is told on the site (D104). Each row is written in the same save as the action it is about. The row holds the names as they were then, and the website writes the text from the kind, in the chosen language. Rows are deleted after 90 days (`Notifications:KeepDays`). Admins get none.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | long | bigint | PK | Unique identifier; a higher one is newer. Indexed together with `AccountEmail` |
| AccountEmail | string | text | FK → Accounts.Email | Who is told. A partial index over the unread rows gives the number on the bell |
| Kind | NotificationKind | varchar(30) | | What happened |
| Title | string | text | | The challenge, the position or the major it is about |
| Name | string? | text | | The person, team, university, college or company it is about |
| TargetId | string? | varchar(36) | | The ID of the challenge or team whose page it leads to. Plain text, not a foreign key |
| CreatedAt | DateTime | timestamptz | | When it happened (UTC) |
| ReadAt | DateTime? | timestamptz | | When it was opened or marked as read (UTC) |

### AccountPictures

The photo and the profile background of an account (D124), at most one row of each kind. The files are not in the database: the backend makes two sizes of each picture and keeps them in a folder of their own (`Pictures:RootPath`), apart from the ID pictures. The upload itself is not kept.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier |
| AccountEmail | string | text | FK → Accounts.Email | Whose picture it is. Unique together with `Kind` |
| Kind | PictureKind | varchar(20) | | `Photo` or `Background` |
| Name | string | varchar(32) | | 32 random hexadecimal digits: the start of the file names. A new one for every upload. Unique |
| UploadedAt | DateTime | timestamptz | | When it was uploaded (UTC) |

### OutgoingEmails

Emails without a code (D104). They wait here until there is room for them, so that codes always have their share of the day's emails. A sent row stays for 24 hours, because the emails of the last 24 hours are counted from it; a row that could not be sent for 7 days is deleted. The table has no relationship: an applicant has no account.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier; the oldest goes first |
| Kind | OutgoingEmailKind | varchar(30) | | Which email. `ApplicationDecided` waits here. `TwoFactorReset` was sent at once (D108): its row only counts in the emails of the day |
| Email | string | varchar(256) | | The address, trimmed and lowercase |
| Language | string | varchar(2) | | `ar` or `en` |
| CreatedAt | DateTime | timestamptz | | When it was written (UTC) |
| Failures | int | integer | | How often it could not be sent |
| NextTryAt | DateTime | timestamptz | | When it may be tried again (UTC): after 5, 10, 20 minutes and so on, at most 6 hours |
| SentAt | DateTime? | timestamptz | | When it was sent (UTC), or may have arrived although the mail server's answer was lost. It is not sent twice |

### TwoFactorRecoveryCodes

One-time recovery codes for two-factor authentication (D86): 10 per account, shown once at setup and stored only as a hash. A used code keeps its row with `UsedAt` set. A new set replaces the old one; turning two-factor authentication off or a reset deletes them.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier |
| AccountEmail | string | text | FK → Accounts.Email | Owner account. Indexed |
| CodeHash | string | varchar(64) | | SHA-256 of the normalized code (upper case, no dashes), hex encoded |
| CreatedAt | DateTime | timestamptz | | When the set was made (UTC) |
| UsedAt | DateTime? | timestamptz | | When the code was used to sign in (UTC); null while unused |

### TwoFactorEvents

The record of two-factor changes (D86): turned on, turned off, a recovery code used, a new set of recovery codes, a reset by an Admin, a reset by the server command, and a reset by the owner with an email code: asked for, cancelled, done (D108). Kept for history.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier |
| AccountEmail | string | text | FK → Accounts.Email | The account it happened to. Indexed with `At` |
| Kind | TwoFactorEventKind | text | | What happened |
| ByAdminEmail | string? | varchar(256) | | The Admin who reset the account; null for every other kind. Plain text, not a foreign key, so the record outlives the Admin's account |
| At | DateTime | timestamptz | | When it happened (UTC) |

### TwoFactorResets

A student or an evaluator who lost the phone and the recovery codes asked for two-factor authentication to be turned off (D108). It happens 48 hours later (`TwoFactor:ResetWait`), unless somebody cancels. A partial unique index allows one waiting request per account. Rows are deleted 30 days after they were cancelled or done; `TwoFactorEvents` keeps the history.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier |
| AccountEmail | string | text | FK → Accounts.Email | Whose two-factor authentication it is |
| RequestedAt | DateTime | timestamptz | | When the right code came (UTC) |
| TakesEffectAt | DateTime | timestamptz | | From when it is turned off (UTC). A job looks once a minute |
| CancelTokenHash | string | varchar(64) | Unique | SHA-256 of the secret in the email's link, hex encoded. The secret itself is not stored |
| CancelledAt | DateTime? | timestamptz | | When it was cancelled (UTC): with the link, by a valid code or recovery code, by a new password by email, by an Admin's reset, or because the account is disabled |
| DoneAt | DateTime? | timestamptz | | When two-factor authentication was turned off (UTC). A row has at most one of the two |

### Admins

TalentBridge staff: site moderators and managers.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier |
| Email | string | text | FK → Accounts.Email, unique | Login account |
| Name | string | text | | Full name |
| JobTitle | string | text | | Staff role, for example `Moderator` or `Partner manager` |

### Organizations

Companies and universities. The `Type` column tells them apart.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier |
| Name | string | text | | Organization name |
| Type | OrganizationType | text | | `Company` or `University` |
| IsPartner | bool | boolean | | `true` for a university that signed a collaboration agreement. Always `false` for companies |
| City | string? | text | | City where it is based. Can be empty for a university created from a student application |
| EmailDomain | string? | text | | Email domain of its members (for example `example.edu.jo`). Required for partner universities |
| CreatedAt | DateTime | timestamptz | | When the organization was registered (UTC) |

### Representatives

People who maintain their organization's presence and its relations with TalentBridge and universities. They manage its evaluators, post challenges and send job offers. A university has one **lead** representative for the whole university, appointed by an Admin; its other representatives each belong to one college and are added by the lead (D55). Company representatives use neither column.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier |
| OrganizationId | int | integer | FK → Organizations.Id | Organization represented |
| Email | string | text | FK → Accounts.Email, unique | Login account (an organization email) |
| Name | string | text | | Full name |
| IsLead | bool | boolean | | `true` for the university's lead representative. At most one per organization, and a lead has no college (D55) |
| CollegeId | int? | integer | FK → Colleges.Id, nullable | College of a university's non-lead representative. Empty for the lead and for companies (D55) |

### Colleges

A university's colleges (faculties) (D55). The lead representative adds and renames them. Each college's representatives handle its students' support threads and keep its list of majors.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier |
| UniversityId | int | integer | FK → Organizations.Id | The university |
| Name | string | varchar(150) | | College name, unique within the university ignoring case |
| CreatedAt | DateTime | timestamptz | | When it was added (UTC) |

### Majors

The majors a college teaches (D55). Students pick their major from their university's list, which places them in its college. Admins, the university's lead and the college's representatives manage them.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier |
| CollegeId | int | integer | FK → Colleges.Id | College that teaches it |
| Name | string | varchar(150) | | Major name, unique within the university ignoring case |
| CategoryId | int? | integer | FK → Categories.Id, nullable | Challenge category recommendations send to the AI for students of this major. Empty means the major's own name is sent. Cleared if the category is deleted |

### Evaluators

People who post challenges, score submissions, select winners, grant rewards and (for companies) send job offers.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier |
| OrganizationId | int | integer | FK → Organizations.Id | Organization the evaluator belongs to |
| Email | string | text | FK → Accounts.Email, unique | Login account (an organization email) |
| Name | string | text | | Full name |
| CollegeId | int? | integer | FK → Colleges.Id, nullable | The university college the evaluator works for; required for a university's evaluators, empty for a company's (D64) |

### Students

Only verified students have a row. The email is the primary key and also a foreign key to `Accounts`. Store it normalized (trimmed, lowercase).

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Email | string | text | PK, FK → Accounts.Email | Student email |
| OrganizationId | int | integer | FK → Organizations.Id | The student's university |
| FullName | string | text | | Full name |
| PhoneNumber | string? | text | | Contact number |
| MajorId | int? | integer | FK → Majors.Id, nullable | Major from the university's list; its college is the student's college (D55). The student picks it once, at registration or later; an ID-verified student gets the major the Admin confirmed. After that, representatives change it, across colleges by a transfer (D56) |
| ProfileSetupCompleted | bool | boolean | | `true` once the student finishes the setup walkthrough, which needs at least one skill (D12, D102) |

### StudentVerifications

Every verification attempt, newest last. For the ID proof route this row is the application itself: it holds the applicant's data until an Admin approves it, and no account exists before then. A rejected applicant applies again by adding a new row. An Admin can delete a rejected application permanently: the row and its image are removed, not marked (D132).

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier |
| Email | string | text | | Applicant's email, normalized. Not a foreign key, because no account exists until approval |
| Method | VerificationMethod | text | | `EmailDomain` (partner university) or `StudentIdProof` (non-partner university) |
| Status | VerificationStatus | text | | `Pending`, `Verified` or `Rejected` |
| FullName | string | text | | Applicant's full name |
| OrganizationId | int? | integer | FK → Organizations.Id, nullable | University picked from the list (a typed name that matches a listed university counts as picking it). On approval, the university the Admin linked, or the one created from `NewUniversityName` (D53). Either this or `NewUniversityName` is set (`CK_StudentVerifications_University`) |
| MajorId | int? | integer | FK → Majors.Id, nullable | Major the applicant picked from the chosen university's list, or the one the Admin set at review after checking the ID image (D56). Only with a listed university; the student gets it on approval |
| NewUniversityName | string? | text | | University name typed in by the applicant when it is not in the list (spaces collapsed). Kept after approval as a record of what was typed |
| PasswordHash | string? | text | | Applicant's hashed password. Moved to `Accounts` and cleared on approval. Kept on a pending or rejected application so the applicant can log in to see the result, and cleared with the proof image after the retention period. Required while `Pending` (`CK_StudentVerifications_PendingHasPassword`) |
| ProofReference | string? | text | | Key of the uploaded ID image in file storage: 32 random hex characters plus `.jpg`, `.png` or `.webp`. Required for `StudentIdProof` (`CK_StudentVerifications_ProofForIdRoute`), empty for `EmailDomain`. Kept after the image is deleted |
| ProofDeletedAt | DateTime? | timestamptz | | When the image was deleted from storage after the retention period (UTC) |
| AiSuspicious | bool? | boolean | | AI flag: the image may be AI-generated or edited. Empty if the check did not run |
| AiScore | double? | double precision | | AI suspicion score, 0 to 1 |
| AiReasons | string? | text | | Reasons given by the AI check, one per line |
| ReviewedByAdminId | int? | integer | FK → Admins.Id, nullable | Admin who approved or rejected the application |
| ReviewNote | string? | text | | Admin's note, shown to the applicant at login. Required for a rejection (`CK_StudentVerifications_RejectionHasNote`), optional for an approval (D53) |
| SubmittedAt | DateTime | timestamptz | | When the attempt was made (UTC) |
| ReviewedAt | DateTime? | timestamptz | | When it was approved or rejected (UTC) |
| Language | string | varchar(2) | | `ar` or `en`: the language of the page the applicant used, for the email that says there is a decision (D104) |

### Skills

The list of skills used on student profiles and in challenge requirements. The list starts with common skills of every field (253, `backend/Students/SkillCatalog.cs`); every start of the backend adds those that are missing (D102). Other skills are created the first time a challenge names them; students cannot add any. Names are matched without regard to case (`c#` is `C#`). New skills are added by one request at a time (an advisory lock until the end of the transaction), so two challenges that name the same new skill at the same moment share it (D114).

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier |
| Name | string | text | unique | Skill name |

### StudentSkills

The skills on a student's profile, at most 20, picked by the student from the list (D102). Nobody else sees them; the text AI gets them for the recommendations.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| StudentEmail | string | text | PK, FK → Students.Email | Student |
| SkillId | int | integer | PK, FK → Skills.Id | Skill |

### Categories

The categories (majors) that challenges are classified into, such as `Computer Science` or `Pharmacy`. A starting list of majors is seeded at startup when the table is empty, and Admins add or rename categories. The AI service must use these names; a name it returns that is not in the list is ignored.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier |
| Name | string | text | unique | Category name |

### Challenges

The text fields follow the challenge template (D41) that the template rules and the AI low-effort check expect. Objectives, deliverables and evaluation criteria are lists, stored as `text[]` (one item each, at most 10 items of at most 500 characters).

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | Guid | uuid | PK | Unique identifier |
| PostedByOrganizationId | int | integer | FK → Organizations.Id | Company or university that posted the challenge |
| PostedByEmail | string | text | FK → Accounts.Email | Representative or evaluator who posted it |
| TargetUniversityId | int? | integer | FK → Organizations.Id, nullable | Partner university for `University` challenges, empty for `Public` ones |
| CollegeId | int? | integer | FK → Colleges.Id, nullable | The college a university's challenge belongs to; required for a university's challenges, empty for a company's (D64) |
| CompletedByTeamId | Guid? | uuid | FK (with `Id`) → Teams (Id, ChallengeId), nullable | Team that won the challenge, always one formed for it. Null until a winner is selected |
| Title | string | text | | Short title |
| Description | string | text | | Problem statement: background and the problem to solve |
| Goals | string | text | | The overall aim: what the organization wants to achieve |
| Objectives | `List<string>` | text[] | | Specific, measurable objectives |
| Deliverables | `List<string>` | text[] | | What the team must hand in |
| EvaluationCriteria | `List<string>` | text[] | | How submissions will be judged |
| Difficulty | ChallengeDifficulty? | text | | Optional: `Beginner`, `Intermediate` or `Advanced` |
| EstimatedHours | int? | integer | | Optional estimate of the work, in hours (more than 0) |
| MinTeamSize | int? | integer | | Optional minimum team size (at least 1), checked when a team submits |
| MaxTeamSize | int? | integer | | Optional maximum team size (not below the minimum), checked when a student joins a team for the challenge and when the team submits |
| Visibility | ChallengeVisibility | text | | `Public` or `University` |
| Status | ChallengeStatus | text | | Lifecycle state, including `Blocked` for low-effort challenges, `PendingReview` while waiting for an Admin's manual check, `PendingUniversity` while a company's challenge waits for its university's answer, `DeclinedByUniversity` after a no, and `Withdrawn` when the company gave it up before it opened (D135) |
| Deadline | DateTime | timestamptz | | Submission deadline (UTC) |
| QualityScore | double? | double precision | | Last low-effort check score from the AI service, 0 to 1 |
| QualityReasons | string? | text | | Reasons from the last check |
| AdminNotes | string? | text | | Notes from the last check for Admins only, such as a near match with another organization's challenge (D60) |
| QualityCheckedAt | DateTime? | timestamptz | | When the last check ran (UTC) |
| ModeratedByAdminId | int? | integer | FK → Admins.Id, nullable | Admin who last unblocked, manually checked or edited the challenge, if any (D62) |
| ModeratedAt | DateTime? | timestamptz | | When that Admin decision was made (UTC) |
| CreatedAt | DateTime | timestamptz | | When it was posted (UTC) |
| Revision | int | integer | | Counts the changes of the text, starting at 1. The university answers the revision that it has read (D135) |
| OpenedBeforeCollaborations | bool | boolean | | True only for a company's challenge for one university that was open when the migration `UniversityCollaborations` ran. It stays open without an answer of the university, and no page calls it a collaboration. False again when the company opens it to somebody else (D135) |

### Collaborations

A company's requests to partner universities to run a challenge together, and what became of each (D135). A challenge keeps all its requests, in the order they were made. At most one of them is `Pending` or `Accepted`. A row is written when the challenge has passed the check, never before.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK, identity | Unique identifier |
| ChallengeId | Guid | uuid | FK → Challenges.Id | The challenge |
| UniversityId | int | integer | FK → Organizations.Id | The partner university that was asked |
| Status | CollaborationStatus | text | | `Pending`; `Accepted` or `Declined` by the university; `Cancelled` when the company took the request back before an answer; `Ended` when the company left an accepted collaboration, which it can only do before the first team exists |
| Title | string | text | | The challenge's title as the university last got it. After a decline or the end, the university sees no more of the challenge than this |
| Revision | int | integer | | The `Challenges.Revision` that the university last got |
| RequestedAt | DateTime | timestamptz | | When the university was asked (UTC) |
| DecidedByEmail | string? | text | FK → Accounts.Email, nullable | Who answered: the lead representative, or an Admin when the university had no active one |
| DecidedAt | DateTime? | timestamptz | | When (UTC) |
| DeclineReason | string? | text | | Why the university declined, at most 1,000 characters. The company reads it |
| EndedAt | DateTime? | timestamptz | | When the company took the request back or left the collaboration (UTC) |

### ChallengeCategories

The categories of a challenge. A challenge can have several, because one project can need several majors.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| ChallengeId | Guid | uuid | PK, FK → Challenges.Id | Challenge |
| CategoryId | int | integer | PK, FK → Categories.Id | Category |
| Score | double? | double precision | | Classifier confidence. Empty when the poster chose the category |

### ChallengeSkills

The skills a challenge requires (part of the challenge template).

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| ChallengeId | Guid | uuid | PK, FK → Challenges.Id | Challenge |
| SkillId | int | integer | PK, FK → Skills.Id | Required skill |

### Teams

Teams are created and hosted on the platform itself, each for one challenge (D46): the students decide who is in it, and form a new team for each challenge. A team owns its members (see `TeamMembers`) and invitations, and is always loaded and changed together with them.

A team's **stage** is computed, not stored: `Forming` (no submission yet and the challenge still takes submissions), `Submitted` (submitted, no result yet), `Finished` (the submission won or was rejected) or `Missed` (the challenge stopped taking submissions before the team submitted). Members, invitations and the name change only while the team is `Forming`; it is fixed from submission to result and closed afterwards.

A team can ask to represent its leader's university; the university's lead or a representative of the college of the leader's major approves or declines (D47, D66). The `CK_Teams_Representation` check keeps the representation columns consistent: `UniversityId` and `RepresentationRequestedAt` are set exactly when there is a request, and `RepresentationDecidedByEmail` and `RepresentationDecidedAt` exactly when it was approved or declined.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | Guid | uuid | PK; with `ChallengeId`, alternate key `AK_Teams_Id_ChallengeId` | Unique identifier |
| ChallengeId | Guid | uuid | FK → Challenges.Id | Challenge the team was formed for. Never changes |
| CreatedByEmail | string | text | FK → Students.Email | Student who created the team (its leader) |
| Name | string | text | | Team name |
| CreatedAt | DateTime | timestamptz | | When the team was created (UTC) |
| UniversityId | int? | integer | FK → Organizations.Id, nullable | University the team asked to represent; null when it never asked or withdrew |
| RepresentationStatus | RepresentationStatus? | text | | `Pending`, `Approved` or `Declined`; null when there is no request |
| RepresentationRequestedAt | DateTime? | timestamptz | | When the leader asked (UTC) |
| RepresentationDecidedByEmail | string? | text | FK → Accounts.Email, nullable | University representative who approved or declined |
| RepresentationDecidedAt | DateTime? | timestamptz | | When the request was approved or declined (UTC) |

### TeamMembers

The members of a team. Together with `Teams` it forms one unit: a team is created with its leader as the first member, and members are added only by accepting the leader's invitation (`TeamInvitations`, D42) and removed by the leader or by leaving, all while the team is `Forming` (D46). `ChallengeId` copies the team's challenge: the foreign key (`TeamId`, `ChallengeId`) → `Teams (Id, ChallengeId)` keeps it right, and a unique index on (`ChallengeId`, `StudentEmail`) keeps a student in one team per challenge.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| TeamId | Guid | uuid | PK, FK → Teams.Id (with `ChallengeId`) | Team |
| StudentEmail | string | text | PK, FK → Students.Email | Student |
| ChallengeId | Guid | uuid | FK → Teams.ChallengeId (with `TeamId`) | The team's challenge |
| MemberRole | MemberRole | text | | Role inside the team (`Leader` or `Member`) |
| JoinedAt | DateTime | timestamptz | | When the student joined the team (UTC) |

### TeamInvitations

The team leader's invitations (D42). A student joins a team only by accepting one. Part of the team unit: deleted with the team. A partial unique index (`IX_TeamInvitations_TeamId_StudentEmail_Pending`) allows at most one `Pending` invitation per team and student.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier |
| TeamId | Guid | uuid | FK → Teams.Id | Inviting team |
| StudentEmail | string | text | FK → Students.Email | Invited student |
| Status | TeamInvitationStatus | text | | `Pending`, `Accepted`, `Declined` or `Cancelled` |
| CreatedAt | DateTime | timestamptz | | When the leader sent it (UTC) |
| RespondedAt | DateTime? | timestamptz | | When it was accepted, declined or cancelled (UTC) |

### Submissions

One submission per team (unique index on `TeamId`; D43, D46), for the challenge the team was formed for: the foreign key (`TeamId`, `ChallengeId`) → `Teams (Id, ChallengeId)` refuses any other challenge. The team replaces `SolutionUrl` until the deadline, while the status is still `Submitted`. Every member must be eligible for the challenge (D44). Submitting records the team's members in `SubmissionMembers`.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier |
| ChallengeId | Guid | uuid | FK → Challenges.Id; with `TeamId`, FK → Teams (Id, ChallengeId) | Challenge being answered |
| TeamId | Guid | uuid | FK → Teams.Id (with `ChallengeId`), unique | Team that submitted |
| SolutionUrl | string | text | | Link to the submitted solution |
| Status | SubmissionStatus | text | | `Submitted`, `UnderReview`, `Evaluated`, then `Winner` or `NotSelected` (valid, did not win); `Rejected` marks an invalid submission |
| RejectionFeedback | string? | text | | Optional feedback for the team when the submission is rejected |
| SubmittedAt | DateTime | timestamptz | | Submission time (UTC) |

### SubmissionMembers

The team's members as they were when it submitted (D46), written once with the submission and deleted only with it. Members are fixed from submission to result, so these are also the members who won or were rejected. A student's profile list, their access to a submission and to an ended challenge (D40), and the categories used for their recommendations all come from this table, so a student keeps every challenge they took part in, with its teammates, whatever happens to the team afterwards.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| SubmissionId | int | integer | PK, FK → Submissions.Id | Submission |
| StudentEmail | string | text | PK, FK → Students.Email | Member when the team submitted |
| MemberRole | MemberRole | text | | `Leader` or `Member` at that time |

### Evaluations

One evaluator's score and feedback for a submission (D48). Each evaluator writes at most one evaluation per submission (unique index on `SubmissionId`, `EvaluatorId`) and can change it until the result. Written only after the deadline or once the challenge is closed. The team sees only `WhatWorkedWell` and `WhatToImprove`, after the result; never scores, evaluator names, rankings or other teams' evaluations.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier |
| SubmissionId | int | integer | FK → Submissions.Id | Submission being scored |
| EvaluatorId | int | integer | FK → Evaluators.Id | Who wrote the evaluation |
| Score | int | integer | | Overall score from 0 to 100 (`CK_Evaluations_Score`). Seen only by the posting organization and Admins |
| WhatWorkedWell | string | text | | Required feedback: what the team did well |
| WhatToImprove | string | text | | Required feedback: what the team should improve |
| CreatedAt | DateTime | timestamptz | | When it was written (UTC) |
| UpdatedAt | DateTime? | timestamptz | | When the evaluator last changed it (UTC) |

### Rewards

A reward always goes to the whole team, through its submission.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier |
| SubmissionId | int | integer | FK → Submissions.Id | Winning submission (a submission can earn several rewards) |
| GrantedByEvaluatorId | int | integer | FK → Evaluators.Id | Evaluator who granted the reward |
| RewardType | RewardType | text | | Kind of reward. `Internship` is a reward, separate from job offers |
| Description | string | text | | What the team receives, for example "Laptop" (required, at most 500 characters) |
| Amount | decimal? | numeric(10,2) | | Monetary value: required and above zero for `Cash`, optional for `Prize`, none for `Certificate` and `Internship` (`CK_Rewards_Amount`) |
| GrantedAt | DateTime | timestamptz | | When the reward was granted (UTC) |
| UpdatedAt | DateTime? | timestamptz | | When an Admin last changed the reward (UTC); empty if never changed (D52). Shown to the team |
| UpdatedByAdminId | int? | integer | FK → Admins.Id, nullable | Admin who last changed the reward. Set together with `UpdatedAt` (`CK_Rewards_UpdateRecorded`) |

### JobOffers

An offer from a company, sent by one of its representatives or evaluators. It is not a reward and is always optional.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier |
| CompanyId | int | integer | FK → Organizations.Id | Company making the offer |
| SentByEmail | string | text | FK → Accounts.Email | Company representative or evaluator who sent it |
| RewardId | int? | integer | FK → Rewards.Id, nullable | Set when the offer is attached to a win |
| SubmissionId | int? | integer | FK → Submissions.Id, nullable | Set when the offer is attached to a win |
| Title | string | text | | Position offered |
| SentAt | DateTime | timestamptz | | When the offer was sent (UTC) |

### JobOfferRecipients

The students an offer is addressed to. Each recipient answers separately.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| JobOfferId | int | integer | PK, FK → JobOffers.Id | Offer |
| StudentEmail | string | text | PK, FK → Students.Email | Student receiving the offer |
| Status | JobOfferStatus | text | | `Pending`, `Accepted`, `Declined` or `Withdrawn` |
| RespondedAt | DateTime? | timestamptz | | When the student answered or the offer was withdrawn (UTC) |

### MajorTransfers

Requests to move a student to a major in another college of the same university (D56). A representative of the student's current college requests it; a representative of the receiving college, the lead or an Admin accepts or declines it. Changes within one college, and changes by the lead or an Admin, are made directly and have no row here.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier |
| StudentEmail | string | text | FK → Students.Email | Student to move. At most one `Pending` transfer per student (`IX_MajorTransfers_StudentEmail_Pending`) |
| FromMajorId | int | integer | FK → Majors.Id | The student's major when the transfer was requested |
| ToMajorId | int | integer | FK → Majors.Id | Requested major, in another college. Differs from `FromMajorId` (`CK_MajorTransfers_DifferentMajors`) |
| RequestedByEmail | string | text | FK → Accounts.Email | Representative of the student's college who asked |
| Note | string? | varchar(500) | | Reason given with the request |
| Status | MajorTransferStatus | text | | `Pending`, `Accepted`, `Declined` or `Cancelled` |
| DecidedByEmail | string? | text | FK → Accounts.Email, nullable | Who accepted, declined or cancelled it |
| DecisionNote | string? | varchar(500) | | Note given with the decision |
| CreatedAt | DateTime | timestamptz | | When it was requested (UTC) |
| DecidedAt | DateTime? | timestamptz | | When it was decided (UTC) |

### SupportThreads

A real-time direct channel between a representative's organization and TalentBridge staff, for problems and partner relations. Messages are stored here, then pushed through the SignalR hub (`/hubs/support`). Either side can open one. Every representative of the thread representative's organization and every Admin can read and reply; assigning only shows which Admin owns it. Admins close a thread (read-only) and can reopen it. A university representative also uses a thread to report one of the university's students (D54).

Who sees a thread (D55): every Admin. For a company, every representative of the company. For a university, the thread belongs to one college (`CollegeId`), seen by that college's representatives and the university's lead, or is university-wide (no college), seen only by the lead. A thread about a student belongs to the student's college. College representatives can make their college's thread university-wide; the lead and Admins can move a thread to any of the university's colleges.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier |
| RepresentativeId | int | integer | FK → Representatives.Id | Representative in the conversation |
| AssignedAdminId | int? | integer | FK → Admins.Id, nullable | Staff member handling it. Empty until an Admin takes it |
| OpenedByEmail | string | text | FK → Accounts.Email | Who opened the thread (the representative or an Admin) |
| Subject | string | text | | Short subject (at most 200 characters) |
| ReportedStudentEmail | string? | text | FK → Students.Email, nullable | Student this thread reports (UC44). Must be a student of the thread representative's university (D54); for a college representative, of their college (D55) |
| CollegeId | int? | integer | FK → Colleges.Id, nullable | College the thread belongs to. Empty on a university thread means university-wide; always empty for a company (D55) |
| Status | SupportThreadStatus | text | | `Open` or `Closed` |
| CreatedAt | DateTime | timestamptz | | When the thread was opened (UTC) |
| ClosedAt | DateTime? | timestamptz | | When it was closed (UTC) |

### SupportMessages

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier |
| ThreadId | int | integer | FK → SupportThreads.Id | Thread |
| SenderEmail | string | text | FK → Accounts.Email | Representative or Admin who wrote it |
| Body | string | text | | Message text, trimmed, 1 to 4000 characters |
| SentAt | DateTime | timestamptz | | When it was sent (UTC) |

## Enums

These are C# enums in the backend, stored as text with `HasConversion<string>()`, so the database holds the member name exactly as written in C# (for example `Leader`).

| Enum | Values |
|---|---|
| AccountRole | `Student`, `Representative`, `Evaluator`, `Admin` |
| OrganizationType | `Company`, `University` |
| VerificationMethod | `EmailDomain`, `StudentIdProof` |
| VerificationStatus | `Pending`, `Verified`, `Rejected` |
| ChallengeVisibility | `Public`, `University` |
| ChallengeStatus | `Draft`, `PendingReview`, `Open`, `Blocked`, `Closed`, `Archived`, `PendingUniversity`, `DeclinedByUniversity`, `Withdrawn` |
| CollaborationStatus | `Pending`, `Accepted`, `Declined`, `Cancelled`, `Ended` |
| ChallengeDifficulty | `Beginner`, `Intermediate`, `Advanced` |
| MemberRole | `Leader`, `Member` |
| TeamInvitationStatus | `Pending`, `Accepted`, `Declined`, `Cancelled` |
| RepresentationStatus | `Pending`, `Approved`, `Declined` |
| SubmissionStatus | `Submitted`, `UnderReview`, `Evaluated`, `Winner`, `Rejected`, `NotSelected` |
| RewardType | `Cash`, `Internship`, `Certificate`, `Prize` |
| JobOfferStatus | `Pending`, `Accepted`, `Declined`, `Withdrawn` |
| SupportThreadStatus | `Open`, `Closed` |
| MajorTransferStatus | `Pending`, `Accepted`, `Declined`, `Cancelled` |
| NotificationKind | `TeamInvitation`, `InvitationAccepted`, `InvitationDeclined`, `RepresentationApproved`, `RepresentationDeclined`, `SubmissionWon`, `SubmissionNotSelected`, `SubmissionRejected`, `JobOffer`, `JobOfferWithdrawn`, `MajorChanged`, `MajorChangeDeclined`, `ChallengeOpened`, `ChallengeBlocked`, `JobOfferAccepted`, `JobOfferDeclined`, `RepresentationRequested`, `MajorChangeRequested`, `SolutionsToScore`, `PhotoRemoved`, `BackgroundRemoved`, `CollaborationRequested`, `CollaborationChanged`, `CollaborationCancelled`, `CollaborationEnded`, `ChallengeAtUniversity`, `CollaborationAccepted`, `CollaborationDeclined`, `ChallengeClosedByAdmin`, `ChallengeWithdrawnByAdmin`, `CollaborationClosed` |
| PictureKind | `Photo`, `Background` |
| OutgoingEmailKind | `ApplicationDecided`, `TwoFactorReset` |
| TwoFactorEventKind | `Enabled`, `Disabled`, `RecoveryCodeUsed`, `RecoveryCodesReplaced`, `ResetByAdmin`, `ResetByServerCommand`, `ResetRequested`, `ResetCancelled`, `ResetByOwner` |

## Relationships

| From | To | Cardinality | Meaning |
|---|---|---|---|
| Accounts | Admins | 1 : 0..1 | An Admin profile shares its account's email |
| Accounts | Students | 1 : 0..1 | A student profile shares its account's email |
| Accounts | Representatives | 1 : 0..1 | A representative logs in with one account |
| Accounts | Evaluators | 1 : 0..1 | An evaluator logs in with one account |
| Accounts | Challenges | 1 : many (`PostedByEmail`) | A representative or evaluator posts many challenges |
| Accounts | JobOffers | 1 : many (`SentByEmail`) | A company representative or evaluator sends many offers |
| Accounts | SupportThreads | 1 : many (`OpenedByEmail`) | A representative or Admin opens many threads |
| Accounts | SupportMessages | 1 : many (`SenderEmail`) | A representative or Admin writes many messages |
| Accounts | RefreshTokens | 1 : many (`AccountEmail`) | An account has one refresh token per signed-in session |
| RefreshTokens | RefreshTokens | 0..1 : 0..1 (`ReplacedByTokenId`) | A used token points to the token that replaced it |
| Accounts | TwoFactorRecoveryCodes | 1 : many (`AccountEmail`) | An account with two-factor authentication has one set of recovery codes |
| Accounts | TwoFactorEvents | 1 : many (`AccountEmail`) | The account's two-factor history |
| Accounts | TwoFactorResets | 1 : many (`AccountEmail`) | Resets asked for by email; at most one waits |
| Accounts | Notifications | 1 : many (`AccountEmail`) | What the account is told on the site |
| Accounts | AccountPictures | 1 : 0..2 (`AccountEmail`) | A photo and a background |
| Admins | StudentVerifications | 0..1 : many (`ReviewedByAdminId`) | An Admin reviews many applications |
| Admins | Challenges | 0..1 : many (`ModeratedByAdminId`) | An Admin can unblock or manually check challenges |
| Admins | SupportThreads | 0..1 : many (`AssignedAdminId`) | An Admin handles many threads |
| Admins | Rewards | 0..1 : many (`UpdatedByAdminId`) | An Admin can change rewards; the last one to change it is recorded |
| Representatives | SupportThreads | 1 : many | A representative can have many threads |
| Students | SupportThreads | 0..1 : many (`ReportedStudentEmail`) | A thread can report one student of the university |
| SupportThreads | SupportMessages | 1 : 1..many | A thread holds its messages |
| Organizations | Representatives | 1 : many | An organization has many representatives |
| Organizations | Evaluators | 1 : many | An organization has many evaluators |
| Organizations | Colleges | 1 : many (`UniversityId`) | A university has many colleges (D55) |
| Colleges | Majors | 1 : many | A college teaches many majors |
| Colleges | Representatives | 0..1 : many | A university's non-lead representative belongs to one college |
| Colleges | Evaluators | 0..1 : many | A university's evaluator belongs to one college (D64) |
| Colleges | Challenges | 0..1 : many | A university's challenge belongs to one college (D64) |
| Majors | Students | 0..1 : many | A student has one major from the list |
| Students | MajorTransfers | 1 : many (`StudentEmail`) | A student can be moved between colleges many times, one pending request at a time (D56) |
| Majors | MajorTransfers | 1 : many (`FromMajorId`, `ToMajorId`) | A transfer moves a student from one major to a major of another college |
| Accounts | MajorTransfers | 1 : many (`RequestedByEmail`, `DecidedByEmail`) | Representatives request transfers; representatives, the lead or Admins decide them |
| Majors | StudentVerifications | 0..1 : many | An ID application can name a major of the picked university (D56) |
| Categories | Majors | 0..1 : many | A major can be linked to the category recommendations use |
| Colleges | SupportThreads | 0..1 : many | A university's thread belongs to one college, or none (university-wide) |
| Organizations | Students | 1 : many | A university has many students |
| Organizations | StudentVerifications | 0..1 : many | An application names one university from the list |
| Organizations | Challenges | 1 : many (`PostedByOrganizationId`) | A company or university posts many challenges |
| Organizations | Challenges | 0..1 : many (`TargetUniversityId`) | A `University` challenge targets one partner university |
| Challenges | Collaborations | 1 : many | A company's challenge for one university asks it, and after a no perhaps another one (D135) |
| Organizations | Collaborations | 1 : many (`UniversityId`) | A partner university gets many requests |
| Accounts | Collaborations | 0..1 : many (`DecidedByEmail`) | A lead representative or an Admin answers requests |
| Organizations | Teams | 0..1 : many (`UniversityId`) | A team may ask to represent one university; its representatives decide (D47) |
| Challenges | Teams | 1 : many | A team is formed for one challenge (D46) |
| Organizations | JobOffers | 1 : many | A company makes many offers |
| Students | StudentSkills | 1 : many | A student lists many skills |
| Skills | StudentSkills | 1 : many | A skill is listed by many students |
| Skills | ChallengeSkills | 1 : many | A skill is required by many challenges |
| Students | Teams | 1 : many (`CreatedByEmail`) | A student can create many teams |
| Students | TeamMembers | 1 : many | A student can join many teams, one per challenge |
| Teams | TeamMembers | 1 : 1..many | A team has at least one member (its leader) |
| Teams | TeamInvitations | 1 : many | The leader invites students to the team |
| Students | TeamInvitations | 1 : many | A student can be invited to many teams |
| Teams | Challenges | 0..1 : many (`CompletedByTeamId`) | A challenge is won by at most one team; a team can win many challenges |
| Challenges | ChallengeCategories | 1 : many | A challenge can belong to several categories |
| Challenges | ChallengeSkills | 1 : many | A challenge can require several skills |
| Categories | ChallengeCategories | 1 : many | A category groups many challenges |
| Challenges | Submissions | 1 : many | A challenge receives many submissions |
| Teams | Submissions | 1 : 0..1 | A team submits once, to its own challenge |
| Submissions | SubmissionMembers | 1 : 1..many | A submission records the team's members when it was sent (D46) |
| Students | SubmissionMembers | 1 : many | A student is recorded in every submission they took part in |
| Submissions | Evaluations | 1 : many | A submission can have several evaluations |
| Evaluators | Evaluations | 1 : many | An evaluator writes many evaluations |
| Submissions | Rewards | 1 : many | A winning submission earns at least one reward |
| Evaluators | Rewards | 1 : many (`GrantedByEvaluatorId`) | An evaluator grants many rewards |
| Rewards | JobOffers | 0..1 : many | An offer can be attached to a reward |
| Submissions | JobOffers | 0..1 : many | An offer can be attached to a winning submission |
| JobOffers | JobOfferRecipients | 1 : 1..many | An offer goes to one or more students |
| Students | JobOfferRecipients | 1 : many | A student can receive many offers |

## Design notes

- **Naming:** no naming-convention package is needed. EF Core uses the C# names directly: `DbSet<Student> Students` becomes the `Students` table, and the `FullName` property becomes the `FullName` column. PostgreSQL folds unquoted identifiers to lowercase, so in raw SQL you must quote them (`SELECT "FullName" FROM "Students"`). Queries written through EF Core or LINQ are not affected.
- **Enums** are stored as text through `HasConversion<string>()` and keep their C# casing in the database.
- **Passwords** are stored only as hashes (`Accounts.PasswordHash`), never in plain text. An applicant's hash waits in `StudentVerifications.PasswordHash`: it moves to `Accounts` on approval, and a rejected application keeps it only until the retention period ends.
- **Accounts:** every login has one `Accounts` row keyed by email and one profile row (`Admins`, `Students`, `Representatives` or `Evaluators`) that matches `Accounts.Role`. An account is disabled (`IsActive = false`), archived (`ArchivedAt`) or deleted permanently (D130).
- **Archived and deleted accounts (D130):** the migration `ArchivedAccounts` adds `Accounts.ArchivedAt` and `Accounts.DeletedAt` with two checks. An archived account keeps every row. A permanent deletion removes the rows that belong to the person alone: `StudentVerifications`, `AccountPictures`, `Notifications`, `RefreshTokens`, `TwoFactorRecoveryCodes`, `TwoFactorResets`, `TwoFactorEvents`, `EmailConfirmations`, `OutgoingEmails`, `StudentSkills`, `TeamInvitations` to the student and the student's `MajorTransfers`. Then it tries to delete the profile and the account. When `Restrict` stops that, because a submission, a review, a challenge, an answered job offer or a conversation points to them, the rows stay for the name, and the new address reaches every table through `ON UPDATE CASCADE`.
- **Deleted ID applications (D132):** only a `Rejected` row can be deleted, with the row locked. The image is deleted first, then the row's `EmailConfirmations` of the kind `Registration` that are older than the application, the `OutgoingEmails` about the decision (kept when a later application of the address has a decision of its own) and the row itself. No table points to `StudentVerifications`.
- **Sessions:** access tokens are short-lived JWTs (`Jwt:AccessTokenMinutes`, default 15) and are not stored. Refresh tokens live in `RefreshTokens`, stored only as a SHA-256 hash. Every authenticated request checks `Accounts.IsActive`, so disabling an account takes effect at once. Everything that starts, renews or ends a session first locks the account's row in `Accounts` (`SELECT … FOR UPDATE`), so these changes run one after another for one account (D94). The JWT signing key is a secret kept in user secrets or an environment variable.
- **Email confirmation (D100):** `EmailConfirmations` keeps a keyed hash of each code, never the code. The key is derived from `Jwt:SigningKey`, so a database backup alone gives no code away. The proof of a confirmed address is a signed token and is not stored.
- **Forgotten password (D103):** an address without an active account gets a row too, with `SendsEmail` false and the hash of a random value that is no code. So the limits, the answers and the time they take are the same for every address, and nobody can find out who has an account. The migration `EmailCodePurpose` gives the rows that exist `Registration` and `true`.
- **Notifications and waiting emails (D104):** the migration `NotificationsAndWaitingEmails` adds both tables and `StudentVerifications.Language` (`ar` for older applications). `Notifications` cascades from `Accounts`. The emails of the last 24 hours are the rows of `EmailConfirmations` that send one, together with those of `OutgoingEmails` that were sent; both are counted under the same lock.
- **Two-factor authentication (D86):** TOTP secrets are kept in `Accounts`, encrypted with ASP.NET Core Data Protection, whose keys live in a folder outside the database (`DataProtection:KeysPath`). A database backup without that folder cannot decrypt the secrets, so both are backed up together. Recovery codes are stored hashed; the history of changes is in `TwoFactorEvents`.
- **A lost phone (D108):** the migration `TwoFactorSelfReset` adds `TwoFactorResets` and `Accounts.PasswordResetAt`. `DoneAt` and `CancelledAt` are set with one statement each that only touches a row where both are empty, so a request is either cancelled or done, never both. The request, the use of the code and the count of the second email are saved in one transaction, which commits only after that email was sent.
- **Two-factor authentication for Admins only (D123):** the migration `TwoFactorSuggestion` adds `Accounts.TwoFactorSuggestionDismissedAt`.
- **Photos and backgrounds (D124):** the migration `AccountPictures` adds the table, which cascades from `Accounts`. Replacing a picture changes the row's `Name`, then deletes the old files. A job at startup and once a day deletes files older than an hour that no row names. The database and the folder are backed up together.
- **Primary key types:** `Challenges.Id` and `Teams.Id` are `Guid` (`uuid` in PostgreSQL), generated in the application. `Accounts.Email` and `Students.Email` are email keys, so every reference to a student (`Teams.CreatedByEmail`, `TeamMembers.StudentEmail`, `TeamInvitations.StudentEmail`, `StudentSkills.StudentEmail`, `JobOfferRecipients.StudentEmail`) is an email.
- **Email keys:** always trim and lowercase emails before saving, so the key stays consistent across tables. A changed email must propagate from `Accounts` to every referencing table, including through `Students`. EF Core has no fluent setting for `ON UPDATE CASCADE`, so add it in the migration SQL for every foreign key that references `Accounts.Email` or `Students.Email` (see "Working with the schema"). `StudentVerifications.Email` is a plain column, kept as it was at application time.
- **Partner universities:** only a university can be a partner. A partner needs an `EmailDomain`. Students of non-partner universities can use the whole site except `University` challenges. A university that is no longer a partner cannot accept a request (D135).
- **Student verification:** only verified students have an account. The ID proof route is refused when the email domain matches a partner university's `EmailDomain`, and when the email already has an account or a `Pending` application. The ID image must be a JPEG, PNG or WebP image of at most 5 MB, recognised by its content. Attempts are limited per applicant email (5 per 15 minutes, refused ones included), with a wider per-IP guard (30 per 15 minutes) (configurable). The university is picked from a list that narrows as the applicant types (`GET /api/universities?search=`); when nothing matches, the typed name is kept in `NewUniversityName`. The image check runs on a separate ID verification AI, not the text AI (D53). The AI check only sets `AiSuspicious`, `AiScore` and `AiReasons`. It never approves or rejects. An Admin reviews every proof, can open the image while it is kept, and must give a note when rejecting. On approval the Admin may link a listed (non-partner) university instead of the one chosen or typed, so duplicates are not created; a tool to merge duplicate universities is future work (D53). The applicant sees the result by logging in with the email and password used to apply: login finds no account but a `Pending` or `Rejected` application, and shows its status and `ReviewNote`. A partner registration also writes a `Verified` row with method `EmailDomain`, so the history covers both routes.
- **Proof files:** ID images are stored on the server's disk, in a private folder outside the web root, behind an `IFileStorage` interface. The database stores only the key in `ProofReference`. The image (and a rejected application's `PasswordHash`) is deleted a set number of days after the decision (`Verification:RetentionDays`, 30 by default) by a job that runs at startup and then daily, and `ProofDeletedAt` records when. Moving to cloud object storage is future work; only the `IFileStorage` implementation changes.
- **Categories:** the AI classifier assigns one or more categories when a challenge is posted or edited. The text AI returns at most three (D58); the backend keeps the known ones, at most five, highest scores first; a poster chooses one to five. If it is unsure, the poster chooses them, and `Score` stays empty. The poster can also replace the categories at any time, which clears the scores. Recommendations learn which categories a student contributes to from their team submissions, so no extra table is needed.
- **Low-effort challenges:** every post and every content edit first runs the template rules in the backend (D41: required skill, description of at least 40 words, goals of at least 15 words, at least 2 objectives of at least 5 words, at least 2 evaluation criteria, no placeholder text, no text repeated across sections). A rule failure blocks the challenge with `QualityScore = 0` and the rule reasons, even when the AI service is down. Then the AI check runs. A challenge that fails it gets `Status = Blocked`: hidden from students but never deleted. A passing check opens it again. An Admin can also unblock it. If the AI service is unavailable (for example during a mass failure), the new or edited challenge goes to `PendingReview`, hidden from students, and Admins check it by hand: they open it or block it with reasons. Admin decisions are recorded in `ModeratedByAdminId` and `ModeratedAt`. An unchecked version never goes live, except an Admin's own edit: Admins are trusted, so their edit opens the challenge without the checks (or keeps a closed one closed) and is recorded the same way (D62). Copies are looked for among the organization's challenges that are `Open` or `PendingUniversity`; declined and withdrawn ones do not count, so a corrected one can be posted (D60, D135).
- **Collaborations (D135):** the migration `UniversityCollaborations` adds the table, `Challenges.Revision` and `Challenges.OpenedBeforeCollaborations`, and sets the latter for the company challenges for one university that are open at that moment. Every way in which a text gets approved (the AI check, an Admin's unblocking, manual check or edit) goes through one method of `Challenge`. It opens the challenge, or asks the university, or gives the university that was asked already the new text. An answer names the revision that was read, so nobody accepts a text they have not seen. Everything that decides about a challenge holds its row (`SELECT … FOR UPDATE`): answering, editing, withdrawing, closing, unblocking, checking by hand. An edit takes the row only after the AI has answered; if the challenge has changed since the edit began, it is refused. A new team holds the row too (`FOR SHARE`), so a challenge cannot move to another university while its first team is being created.
- **Team aggregate:** `Team` is the aggregate root and owns its `TeamMember` rows. Members join and leave only through methods on `Team`, which enforce the rules: no duplicate members or pending invitations, the leader cannot be removed, and the creator is added as leader on creation. A student joins by accepting an invitation (`Team.Invite`, `Team.AcceptInvitation`; D42). Only the leader invites and removes members, which the service checks; a member can leave. A team belongs to one challenge, and members change only while it is `Forming`: they are fixed from submission to result, and the team is closed afterwards (D46). Representation requests also go through `Team` methods (`RequestRepresentation`, `WithdrawRepresentation`, `ApproveRepresentation`, `DeclineRepresentation`; D47). `CreatedByEmail` must always match the member whose `MemberRole` is `Leader`.
- **Student history:** a student's record of challenges comes from `SubmissionMembers`, written when the team submits (D46), never from the team's current members.
- **Challenge completion:** `Challenges.CompletedByTeamId` is null until a winner is selected, then holds the winning team's `Id`. Its foreign key, together with the challenge's own `Id`, points to `Teams (Id, ChallengeId)`, so only a team formed for the challenge can be its winner (D49). Set it through a single method on `Challenge` so it is not overwritten once set.
- **Winners and rewards:** evaluation steps start after the deadline or once the challenge is closed (D48). Selecting a winner requires at least one reward, created in the same transaction with the challenge row locked; every other submission must already be evaluated or rejected, and the evaluated ones become `NotSelected`; the challenge is closed (D49). `Rejected` marks an invalid submission; evaluators can add `RejectionFeedback` when rejecting, or afterwards. An Admin can change any reward (type, description, amount, with the same rules) or delete any reward, including a winner's last one (D52). Only the posting organization's evaluators can evaluate submissions, reject them, select the winner and grant rewards.
- **Job offers:** only representatives and evaluators of a company can send one. `RewardId` and `SubmissionId` are either both set (offer attached to a win) or both empty (offer on its own). Representatives of that company and Admins can withdraw an offer, which sets every `Pending` recipient to `Withdrawn`.
- **Representative console:** representatives manage their organization's evaluators and see its representatives, and its ongoing and evaluated challenges. University representatives also follow the challenges that their university runs with companies: the lead sees every team, a college representative those whose leader studies in their college, and all of them the totals and the winner (D135). They also get a read-only list of their students with their activity: the lead sees all of the university's students, a college representative only their college's (D55). Only Admins change or disable student accounts.
- **Colleges and representatives (D55):** an Admin creates organizations and appoints each university's lead; the lead adds colleges and their representatives, moves representatives between colleges and can disable them. Replacing the lead either moves the old lead into a college or removes them: no lead role, no college and a disabled account, with their history kept (D56). A student's college comes from their major, so it is not stored twice. Students pick their major only once; afterwards a college representative changes it within the college, a move to another college is a transfer the receiving college accepts, and the lead and Admins change it directly. An ID applicant's major is checked by the Admin against the ID image (D56). When a representative's college or lead role changes, or the account is disabled, their live support connections change groups at once.
- **Cascade rules** should be chosen deliberately in the EF Core configuration. `TeamMembers` and `TeamInvitations` cascade from `Teams`, `SubmissionMembers` from `Submissions`, `StudentSkills` from `Students`, `ChallengeCategories`, `ChallengeSkills` and `Collaborations` from `Challenges`, `JobOfferRecipients` from `JobOffers`, `SupportMessages` from `SupportThreads`, and `RefreshTokens`, `TwoFactorRecoveryCodes`, `TwoFactorResets`, `Notifications` and `AccountPictures` from `Accounts`. `RefreshTokens.ReplacedByTokenId` is set to null when the token it points to is deleted. Every other relationship uses `Restrict`, so deleting a team or challenge never silently deletes its submissions and evaluations.
- **Rules enforced by the database:** besides keys and unique indexes (`Admins.Email`, `Representatives.Email`, `Evaluators.Email`, `Skills.Name`, `Categories.Name`), a partial unique index allows one lead per organization (`IX_Representatives_OneLeadPerOrganization`), another one waiting two-factor reset per account (`IX_TwoFactorResets_Waiting`), expression indexes keep college names unique within a university and major names unique within a college ignoring case (`IX_Colleges_UniversityId_LowerName`, `IX_Majors_CollegeId_LowerName`; major names are also unique within the university, which the API checks), and check constraints enforce that a lead has no college (`CK_Representatives_LeadHasNoCollege`), that only a university can be a partner (`CK_Organizations_PartnerIsUniversity`), that a partner has an `EmailDomain` (`CK_Organizations_PartnerHasEmailDomain`), that `TargetUniversityId` is set exactly for `University` challenges (`CK_Challenges_TargetMatchesVisibility`), that a challenge's team size is at least 1 with the maximum not below the minimum (`CK_Challenges_TeamSize`) and its estimated hours are above 0 (`CK_Challenges_EstimatedHours`), that a job offer has both or neither of `RewardId` and `SubmissionId` (`CK_JobOffers_WinLinkComplete`), that an archived account is not active and a deleted one is archived (`CK_Accounts_ArchivedIsInactive`, `CK_Accounts_DeletedIsArchived`), and that a request to a university has who answered it and when exactly if it was answered, a reason exactly if it was declined, and an end exactly if the company took it back or left (`CK_Collaborations_Decision`, `CK_Collaborations_End`). Another partial unique index (`IX_Collaborations_OneLivePerChallenge`) allows one pending or accepted request per challenge. A partial unique index (`IX_StudentVerifications_Email_Pending`) allows at most one `Pending` application per email, another (`IX_MajorTransfers_StudentEmail_Pending`) at most one `Pending` transfer per student, and a check constraint (`CK_MajorTransfers_DifferentMajors`) keeps a transfer's two majors different (D56). A major that students, transfers or applications use cannot be deleted.
- **Changing and deleting rewards:** rewards are never deleted by cascade (`Restrict`). Only an `Admin` (TalentBridge site moderators and managers) can change or delete a reward, through an explicit override in the API (D52). A change records the Admin and the time. Deleting a reward that a job offer is attached to keeps the offer and its answers, and clears the offer's `RewardId` and `SubmissionId` together, so it becomes an offer on its own.
- **Timestamps** use `DateTime` mapped to `timestamptz` and are always stored in UTC (`DateTime.UtcNow`). Npgsql rejects `DateTime` values with `Kind` other than `Utc` for `timestamptz` columns.

## Working with the schema

The schema is created from the EF Core migrations in `backend/Migrations`.

```powershell
# Package Manager Console (Default project: backend)
Add-Migration <MigrationName>
Update-Database
```

Changing primary key types (`int` to `Guid`, `Id` to `Email`) cannot be applied automatically to tables that already hold data. Review the generated migration SQL and migrate existing rows before running `Update-Database`.

In the migration's `Up()`, recreate these foreign keys with `ON UPDATE CASCADE ON DELETE RESTRICT`, because EF Core cannot set `ON UPDATE CASCADE`:

- To `Accounts.Email`: `Admins.Email`, `Students.Email`, `Representatives.Email`, `Evaluators.Email`, `Challenges.PostedByEmail`, `JobOffers.SentByEmail`, `SupportThreads.OpenedByEmail`, `SupportMessages.SenderEmail`, `RefreshTokens.AccountEmail`, `Teams.RepresentationDecidedByEmail` (added by the `TeamsAndSubmissions` migration), `MajorTransfers.RequestedByEmail` and `MajorTransfers.DecidedByEmail` (added by the `MajorTransfers` migration), `TwoFactorEvents.AccountEmail` (added by the `TwoFactorAuthentication` migration), `Collaborations.DecidedByEmail` (added by the `UniversityCollaborations` migration)
- To `Students.Email`: `Teams.CreatedByEmail`, `TeamMembers.StudentEmail`, `TeamInvitations.StudentEmail` and `SubmissionMembers.StudentEmail` (added by the `TeamsAndSubmissions` migration), `StudentSkills.StudentEmail`, `JobOfferRecipients.StudentEmail`, `SupportThreads.ReportedStudentEmail` (added by the `SupportThreadReports` migration), `MajorTransfers.StudentEmail` (added by the `MajorTransfers` migration)

The exceptions are `StudentSkills.StudentEmail` (a student's skills are deleted with the student), `RefreshTokens.AccountEmail` (added by the `AddRefreshTokens` migration; tokens are deleted with their account), `TwoFactorRecoveryCodes.AccountEmail` (added by the `TwoFactorAuthentication` migration), `Notifications.AccountEmail` (added by the `NotificationsAndWaitingEmails` migration), `TwoFactorResets.AccountEmail` (added by the `TwoFactorSelfReset` migration) and `AccountPictures.AccountEmail` (added by the `AccountPictures` migration): use `ON UPDATE CASCADE ON DELETE CASCADE` there.

Keep the connection string out of the repository. Use user secrets locally:

```json
{
  "ConnectionStrings": {
    "Default": "Host=localhost;Port=5432;Database=talentbridge;Username=postgres;Password=YOUR_PASSWORD"
  }
}
```

Authentication needs two more secrets, and the first Admin is seeded from three more values (only when no Admin exists). Keep them in user secrets too, or in environment variables on a server (`Jwt__SigningKey`, `Seed__AdminEmail`, and so on):

```json
{
  "Jwt": { "SigningKey": "AT_LEAST_32_RANDOM_CHARACTERS" },
  "Seed": {
    "AdminEmail": "admin@example.com",
    "AdminPassword": "BY_THE_PASSWORD_STANDARD_D129",
    "AdminName": "First Admin"
  }
}
```

The non-secret token settings (`Jwt:Issuer`, `Jwt:Audience`, `Jwt:AccessTokenMinutes`, `Jwt:RefreshTokenDays`, `Jwt:RefreshReuseGraceSeconds`) are in `appsettings.json`.
