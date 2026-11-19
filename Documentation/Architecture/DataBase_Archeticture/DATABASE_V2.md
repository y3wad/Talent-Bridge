# TalentBridge Database Schema

TalentBridge links companies, universities and students through real-world challenges. Companies post challenges, students and teams submit solutions, evaluators score them, and strong results lead to rewards and job offers.

- **Backend:** ASP.NET Core (C#)
- **Database:** PostgreSQL
- **Access layer:** Entity Framework Core (Npgsql provider), code-first migrations in `backend/Migrations`
- **Naming:** follows C# conventions. Entities are singular PascalCase classes (`Student`), tables are plural PascalCase (`Students`, from the `DbSet` names), and columns are PascalCase properties (`FullName`). Primary keys are named `Id`, with two exceptions: `Students` uses `Email` as its primary key, and `TeamMembers` uses a composite key (`TeamId`, `StudentEmail`). Types in this document are C# types.

> This document describes the current design. If you change an entity or add a migration, update this file in the same commit.

## Entity relationship diagram

```mermaid
erDiagram
    Organizations ||--o{ Representatives : has
    Organizations ||--o{ Evaluators : has
    Organizations ||--o{ Students : has
    Organizations ||--o{ Challenges : posts
    Organizations |o--o{ Challenges : targetedBy
    Organizations |o--o{ Teams : represents
    Organizations ||--o{ JobOffers : makes
    Students ||--o{ Teams : created
    Students ||--o{ TeamMembers : joins
    Students ||--o{ JobOffers : receives
    Teams ||--|{ TeamMembers : contains
    Teams ||--o{ Submissions : submits
    Teams |o--o{ Challenges : completed
    Challenges ||--o{ Submissions : receives
    Submissions ||--o{ Evaluations : gets
    Evaluators ||--o{ Evaluations : writes
    Submissions ||--o| Rewards : earns

    Organizations {
        int Id PK
        string Name
        OrganizationType Type
        string City
        string EmailDomain
        DateTime CreatedAt
    }
    Representatives {
        int Id PK
        int OrganizationId FK
        string Name
        string Email
    }
    Evaluators {
        int Id PK
        int OrganizationId FK
        string Name
        string Email
    }
    Students {
        string Email PK
        int OrganizationId FK
        string FullName
        string PasswordHash
        string PhoneNumber
        string Major
        StudentRole Role
        DateTime CreatedAt
    }
    Challenges {
        Guid Id PK
        int CompanyId FK
        int TargetUniversityId FK "nullable"
        Guid CompletedByTeamId FK "nullable"
        string Title
        string Description
        ChallengeVisibility Visibility
        ChallengeStatus Status
        DateTime Deadline
    }
    Teams {
        Guid Id PK
        string CreatedByEmail FK
        int UniversityId FK "nullable"
        string Name
    }
    TeamMembers {
        Guid TeamId PK, FK
        string StudentEmail PK, FK
        TeamRole MemberRole
        DateTime JoinedAt
    }
    Submissions {
        int Id PK
        Guid ChallengeId FK
        Guid TeamId FK
        string SolutionUrl
        SubmissionStatus Status
        DateTime SubmittedAt
    }
    Evaluations {
        int Id PK
        int SubmissionId FK
        int EvaluatorId FK
        int Score
        string Feedback
    }
    Rewards {
        int Id PK
        int SubmissionId FK
        RewardType RewardType
        decimal Amount
    }
    JobOffers {
        int Id PK
        int CompanyId FK
        string StudentEmail FK
        string Title
        JobOfferStatus Status
    }
```

## How the platform works

1. A **company** (an `Organization` of type `Company`) posts a **challenge**. It is either public or directed at one university (`TargetUniversityId`).
2. **Students** form **teams** on the platform. A team of one is allowed, so solo and group work use the same tables. A team and its **team members** are managed together as one unit: the creator is added automatically as the leader.
3. A team sends a **submission** to a challenge.
4. **Evaluators** from the organizations score each submission through **evaluations**.
5. When a team completes a challenge, the challenge's `CompletedByTeamId` is set to that team's `Id`. It stays null until then.
6. Strong submissions can earn a **reward**, and companies can send students a **job offer**.

## Tables

Each table lists the C# property type and the PostgreSQL column type that Npgsql maps it to. A `?` after a C# type means the property is nullable.

### Organizations

Companies and universities. The `Type` column tells them apart.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier |
| Name | string | text | | Organization name |
| Type | OrganizationType | text | | `Company` or `University` |
| City | string | text | | City where it is based |
| EmailDomain | string | text | | Email domain used to verify members (for example `example.edu.jo`) |
| CreatedAt | DateTime | timestamptz | | When the organization was registered (UTC) |

### Representatives

People who act on behalf of an organization.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier |
| OrganizationId | int | integer | FK → Organizations.Id | Organization represented |
| Name | string | text | | Full name |
| Email | string | text | | Organization email address |

### Evaluators

People who score submissions.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier |
| OrganizationId | int | integer | FK → Organizations.Id | Organization the evaluator belongs to |
| Name | string | text | | Full name |
| Email | string | text | | Organization email address |

### Students

The student's email is the primary key. Store it normalized (trimmed, lowercase).

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Email | string | text | PK | University email (must match the organization's `EmailDomain`) |
| OrganizationId | int | integer | FK → Organizations.Id | The student's university |
| FullName | string | text | | Full name |
| PasswordHash | string | text | | Hashed password. Never store plain text |
| PhoneNumber | string? | text | | Contact number |
| Major | string? | text | | Field of study |
| Role | StudentRole | text | | Account role |
| CreatedAt | DateTime | timestamptz | | Account creation time (UTC) |

### Challenges

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | Guid | uuid | PK | Unique identifier |
| CompanyId | int | integer | FK → Organizations.Id | Company that posted the challenge |
| TargetUniversityId | int? | integer | FK → Organizations.Id, nullable | Set for university-directed challenges, empty for public ones |
| CompletedByTeamId | Guid? | uuid | FK → Teams.Id, nullable | Team that completed the challenge. Null until a submission completes it |
| Title | string | text | | Short title |
| Description | string | text | | Full problem description |
| Visibility | ChallengeVisibility | text | | `Public` or `University` |
| Status | ChallengeStatus | text | | Lifecycle state of the challenge |
| Deadline | DateTime | timestamptz | | Submission deadline (UTC) |

### Teams

Teams are created and hosted on the platform itself. A team owns its members (see `TeamMembers`) and is always loaded and changed together with them.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | Guid | uuid | PK | Unique identifier |
| CreatedByEmail | string | text | FK → Students.Email | Student who created the team (its leader) |
| UniversityId | int? | integer | FK → Organizations.Id, nullable | Optional: university the team represents |
| Name | string | text | | Team name |

### TeamMembers

The members of a team. Together with `Teams` it forms one unit: a team is created with its leader as the first member, and members are added or removed only through the team.

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| TeamId | Guid | uuid | PK, FK → Teams.Id | Team |
| StudentEmail | string | text | PK, FK → Students.Email | Student |
| MemberRole | TeamRole | text | | Role inside the team (`Leader` or `Member`) |
| JoinedAt | DateTime | timestamptz | | When the student joined the team (UTC) |

### Submissions

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier |
| ChallengeId | Guid | uuid | FK → Challenges.Id | Challenge being answered |
| TeamId | Guid | uuid | FK → Teams.Id | Team that submitted |
| SolutionUrl | string | text | | Link to the submitted solution |
| Status | SubmissionStatus | text | | Review state of the submission |
| SubmittedAt | DateTime | timestamptz | | Submission time (UTC) |

### Evaluations

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier |
| SubmissionId | int | integer | FK → Submissions.Id | Submission being scored |
| EvaluatorId | int | integer | FK → Evaluators.Id | Who wrote the evaluation |
| Score | int | integer | | Numeric score |
| Feedback | string? | text | | Written feedback |

### Rewards

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier |
| SubmissionId | int | integer | FK → Submissions.Id (unique) | Winning submission (at most one reward each) |
| RewardType | RewardType | text | | Kind of reward |
| Amount | decimal? | numeric(10,2) | | Monetary value, if any |

### JobOffers

| Column | C# type | PostgreSQL type | Key | Description |
|---|---|---|---|---|
| Id | int | integer | PK | Unique identifier |
| CompanyId | int | integer | FK → Organizations.Id | Company making the offer |
| StudentEmail | string | text | FK → Students.Email | Student receiving the offer |
| Title | string | text | | Position offered |
| Status | JobOfferStatus | text | | State of the offer |

## Enums

These are C# enums in the backend, stored as text with `HasConversion<string>()`, so the database holds the member name exactly as written in C# (for example `Leader`).

| Enum | Values |
|---|---|
| OrganizationType | `Company`, `University` |
| ChallengeVisibility | `Public`, `University` |
| TeamRole | `Leader`, `Member` |
| StudentRole | Defined in the backend |
| ChallengeStatus | Defined in the backend |
| SubmissionStatus | Defined in the backend |
| RewardType | Defined in the backend |
| JobOfferStatus | Defined in the backend |

## Relationships

| From | To | Cardinality | Meaning |
|---|---|---|---|
| Organizations | Representatives | 1 : many | An organization has many representatives |
| Organizations | Evaluators | 1 : many | An organization has many evaluators |
| Organizations | Students | 1 : many | A university has many students |
| Organizations | Challenges | 1 : many (`CompanyId`) | A company posts many challenges |
| Organizations | Challenges | 0..1 : many (`TargetUniversityId`) | A challenge may target one university |
| Organizations | Teams | 0..1 : many (`UniversityId`) | A team may represent one university |
| Organizations | JobOffers | 1 : many | A company makes many offers |
| Students | Teams | 1 : many (`CreatedByEmail`) | A student can create many teams |
| Students | TeamMembers | 1 : many | A student can join many teams |
| Teams | TeamMembers | 1 : 1..many | A team has at least one member (its leader) |
| Teams | Challenges | 0..1 : many (`CompletedByTeamId`) | A challenge is completed by at most one team; a team can complete many challenges |
| Students | JobOffers | 1 : many | A student can receive many offers |
| Challenges | Submissions | 1 : many | A challenge receives many submissions |
| Teams | Submissions | 1 : many | A team can submit to many challenges |
| Submissions | Evaluations | 1 : many | A submission can have several evaluations |
| Evaluators | Evaluations | 1 : many | An evaluator writes many evaluations |
| Submissions | Rewards | 1 : 0..1 | A submission earns at most one reward |

## Design notes

- **Naming:** no naming-convention package is needed. EF Core uses the C# names directly: `DbSet<Student> Students` becomes the `Students` table, and the `FullName` property becomes the `FullName` column. PostgreSQL folds unquoted identifiers to lowercase, so in raw SQL you must quote them (`SELECT "FullName" FROM "Students"`). Queries written through EF Core or LINQ are not affected.
- **Enums** are stored as text through `HasConversion<string>()` and keep their C# casing in the database.
- **Passwords** are stored only as hashes (`PasswordHash`), never in plain text.
- **Primary key types:** `Challenges.Id` and `Teams.Id` are `Guid` (`uuid` in PostgreSQL), generated in the application. `Students.Email` is the primary key of `Students`, so every reference to a student (`Teams.CreatedByEmail`, `TeamMembers.StudentEmail`, `JobOffers.StudentEmail`) is an email.
- **Email keys:** always trim and lowercase emails before saving, so the key stays consistent across tables. A changed email must propagate to every referencing table. EF Core has no fluent setting for `ON UPDATE CASCADE`, so add it in the migration SQL for those foreign keys.
- **Team aggregate:** `Team` is the aggregate root and owns its `TeamMember` rows. Members are added and removed only through methods on `Team`, which enforce the rules: no duplicate members, the leader cannot be removed, and the creator is added as leader on creation. `CreatedByEmail` must always match the member whose `MemberRole` is `Leader`.
- **Challenge completion:** `Challenges.CompletedByTeamId` is null until a team completes the challenge, then holds that team's `Id`. Set it through a single method on `Challenge` so it is not overwritten once set.
- **Cascade rules** should be chosen deliberately in the EF Core configuration. `TeamMembers` cascades from `Teams` (members are deleted with their team). Every other relationship uses `Restrict`, so deleting a team or challenge never silently deletes its submissions and evaluations.
- **Timestamps** use `DateTime` mapped to `timestamptz` and are always stored in UTC (`DateTime.UtcNow`). Npgsql rejects `DateTime` values with `Kind` other than `Utc` for `timestamptz` columns.

## Working with the schema

The schema is created from the EF Core migrations in `backend/Migrations`.

```powershell
# Package Manager Console (Default project: backend)
Add-Migration <MigrationName>
Update-Database
```

Changing primary key types (`int` to `Guid`, `Id` to `Email`) cannot be applied automatically to tables that already hold data. Review the generated migration SQL and migrate existing rows before running `Update-Database`.

Keep the connection string out of the repository. Use user secrets locally:

```json
{
  "ConnectionStrings": {
    "Default": "Host=localhost;Port=5432;Database=talentbridge;Username=postgres;Password=YOUR_PASSWORD"
  }
}
```
