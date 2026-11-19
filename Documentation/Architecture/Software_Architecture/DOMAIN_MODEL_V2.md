# TalentBridge Domain Model & Class Diagram

This document defines the C# domain entities, enums, navigation properties, and Entity Framework Core modeling conventions for **TalentBridge**, corresponding directly to the PostgreSQL database schema.

- **Framework:** ASP.NET Core / Entity Framework Core (Npgsql)
- **Models Location:** `backend/Models` (or `backend/Entities`)
- **Naming Convention:** C# classes are singular `PascalCase` (`Student`), tables are plural `PascalCase` taken from the `DbSet` names (`Students`), and columns use the property names as written (`FullName`). No snake_case naming convention is applied.

> Keep this document synchronized with `DATABASE_SCHEMA.md` whenever domain entities, enums, or EF Core relationship configurations change.

---

## UML Class Diagram

```mermaid
classDiagram
    direction TB

    %% ==================== ENUMS ====================
    class OrganizationType {
        <<enumeration>>
        Company
        University
    }

    class StudentRole {
        <<enumeration>>
        Student
        Admin
    }

    class ChallengeVisibility {
        <<enumeration>>
        Public
        University
    }

    class ChallengeStatus {
        <<enumeration>>
        Draft
        Open
        Closed
        Archived
    }

    class MemberRole {
        <<enumeration>>
        Leader
        Member
    }

    class SubmissionStatus {
        <<enumeration>>
        Submitted
        UnderReview
        Evaluated
        Winner
        Rejected
    }

    class RewardType {
        <<enumeration>>
        Cash
        Internship
        Certificate
        Prize
    }

    class JobOfferStatus {
        <<enumeration>>
        Pending
        Accepted
        Declined
        Withdrawn
    }

    %% ==================== ENTITIES ====================
    class Organization {
        +int Id
        +string Name
        +OrganizationType Type
        +string City
        +string EmailDomain
        +DateTime CreatedAt
        --
        +ICollection~Representative~ Representatives
        +ICollection~Evaluator~ Evaluators
        +ICollection~Student~ Students
        +ICollection~Challenge~ PostedChallenges
        +ICollection~Challenge~ TargetedChallenges
        +ICollection~Team~ Teams
        +ICollection~JobOffer~ JobOffers
    }

    class Representative {
        +int Id
        +int OrganizationId
        +string Name
        +string Email
        --
        +Organization Organization
    }

    class Evaluator {
        +int Id
        +int OrganizationId
        +string Name
        +string Email
        --
        +Organization Organization
        +ICollection~Evaluation~ Evaluations
    }

    class Student {
        +string Email  PK
        +int OrganizationId
        +string FullName
        +string PasswordHash
        +string PhoneNumber
        +string Major
        +StudentRole Role
        +DateTime CreatedAt
        --
        +Organization University
        +ICollection~Team~ CreatedTeams
        +ICollection~TeamMember~ TeamMemberships
        +ICollection~JobOffer~ JobOffers
    }

    class Challenge {
        +Guid Id
        +int CompanyId
        +int? TargetUniversityId
        +Guid? CompletedByTeamId
        +string Title
        +string Description
        +ChallengeVisibility Visibility
        +ChallengeStatus Status
        +DateTime Deadline
        --
        +Organization Company
        +Organization? TargetUniversity
        +Team? CompletedByTeam
        +ICollection~Submission~ Submissions
        --
        +MarkCompleted(Guid teamId) void
    }

    class Team {
        +Guid Id
        +string CreatedByEmail
        +int? UniversityId
        +string Name
        --
        +Student Creator
        +Organization? University
        +IReadOnlyCollection~TeamMember~ Members
        +ICollection~Submission~ Submissions
        +ICollection~Challenge~ CompletedChallenges
        --
        +AddMember(string studentEmail) void
        +RemoveMember(string studentEmail) void
    }

    class TeamMember {
        +Guid TeamId
        +string StudentEmail
        +MemberRole MemberRole
        +DateTime JoinedAt
        --
        +Team Team
        +Student Student
    }

    class Submission {
        +int Id
        +Guid ChallengeId
        +Guid TeamId
        +string SolutionUrl
        +SubmissionStatus Status
        +DateTime SubmittedAt
        --
        +Challenge Challenge
        +Team Team
        +ICollection~Evaluation~ Evaluations
        +Reward? Reward
    }

    class Evaluation {
        +int Id
        +int SubmissionId
        +int EvaluatorId
        +int Score
        +string Feedback
        --
        +Submission Submission
        +Evaluator Evaluator
    }

    class Reward {
        +int Id
        +int SubmissionId
        +RewardType RewardType
        +decimal? Amount
        --
        +Submission Submission
    }

    class JobOffer {
        +int Id
        +int CompanyId
        +string StudentEmail
        +string Title
        +JobOfferStatus Status
        --
        +Organization Company
        +Student Student
    }

    %% ==================== RELATIONSHIPS ====================
    Organization "1" *-- "0..*" Representative : has
    Organization "1" *-- "0..*" Evaluator : has
    Organization "1" o-- "0..*" Student : enrolls
    Organization "1" o-- "0..*" Challenge : posts
    Organization "0..1" o-- "0..*" Challenge : targets
    Organization "0..1" o-- "0..*" Team : represents
    Organization "1" o-- "0..*" JobOffer : makes

    Student "1" o-- "0..*" Team : creates
    Student "1" *-- "0..*" TeamMember : joins
    Team "1" *-- "1..*" TeamMember : contains
    Student "1" o-- "0..*" JobOffer : receives

    Challenge "1" o-- "0..*" Submission : receives
    Team "1" o-- "0..*" Submission : submits
    Team "0..1" o-- "0..*" Challenge : completed

    Submission "1" o-- "0..*" Evaluation : gets
    Evaluator "1" o-- "0..*" Evaluation : writes
    Submission "1" *-- "0..1" Reward : earns

    %% ==================== ENUM ASSOCIATIONS ====================
    Organization ..> OrganizationType
    Student ..> StudentRole
    Challenge ..> ChallengeVisibility
    Challenge ..> ChallengeStatus
    TeamMember ..> MemberRole
    Submission ..> SubmissionStatus
    Reward ..> RewardType
    JobOffer ..> JobOfferStatus
```

---

## Domain Entities Overview

| Entity | Table | Primary Key | Description |
| :--- | :--- | :--- | :--- |
| `Organization` | `Organizations` | `Id` (int) | Base entity representing either a company or a university (`OrganizationType`). |
| `Representative` | `Representatives` | `Id` (int) | Authorized personnel acting on behalf of an `Organization`. |
| `Evaluator` | `Evaluators` | `Id` (int) | Organization members assigned to score and review challenge submissions. |
| `Student` | `Students` | `Email` (string) | University students participating in challenges, forming teams, and receiving offers. The email is the key, so it is stored trimmed and lowercase. |
| `Challenge` | `Challenges` | `Id` (Guid) | Real-world problems posted by companies (`Public` or targeted to a specific `University`). `CompletedByTeamId` stays null until a team completes it. |
| `Team` | `Teams` | `Id` (Guid) | Aggregate root for a group of students (1 or more members) created to collaborate on submissions. Owns its `TeamMember` rows. |
| `TeamMember` | `TeamMembers` | `(TeamId, StudentEmail)` | Child of `Team` tracking student membership, role (`Leader` / `Member`), and when the student joined. |
| `Submission` | `Submissions` | `Id` (int) | A team's solution entry for a specific challenge. |
| `Evaluation` | `Evaluations` | `Id` (int) | Score and qualitative feedback given to a submission by an evaluator. |
| `Reward` | `Rewards` | `Id` (int) | Monetary or non-monetary prize awarded to a winning submission (`1 : 0..1`). |
| `JobOffer` | `JobOffers` | `Id` (int) | Direct employment or internship offer extended from a company to a student (`StudentEmail`). |

---

## EF Core Configuration & Design Rules

### 1. Dual Navigation Properties (`OnModelCreating`)
`Organization` has two distinct relationships with `Challenge`, and `Team` is also linked to `Challenge` through the completion link, so explicit Fluent API configuration is required so EF Core does not confuse foreign keys:
- `Organization.PostedChallenges` $\leftrightarrow$ `Challenge.Company` (`CompanyId`, required)
- `Organization.TargetedChallenges` $\leftrightarrow$ `Challenge.TargetUniversity` (`TargetUniversityId`, optional)
- `Team.CompletedChallenges` $\leftrightarrow$ `Challenge.CompletedByTeam` (`CompletedByTeamId`, optional, `DeleteBehavior.Restrict`)

### 2. Primary Keys
- `Student` uses `Email` as its key: `HasKey(s => s.Email)`. Every reference to a student (`Team.CreatedByEmail`, `TeamMember.StudentEmail`, `JobOffer.StudentEmail`) is an email.
- `Challenge` and `Team` use `Guid` keys generated in the application (`ValueGeneratedNever()`).
- `TeamMember` uses a composite key configured via Fluent API:
```csharp
modelBuilder.Entity<TeamMember>()
    .HasKey(tm => new { tm.TeamId, tm.StudentEmail });
```

### 3. Team Aggregate
`Team` is the aggregate root and owns its members. `Members` is exposed as a read-only collection backed by a private `_members` field, and members change only through `AddMember` and `RemoveMember`:
- The `Team` constructor adds the creator as the `Leader`, so a team always has at least one member.
- `AddMember` rejects duplicates, and `RemoveMember` rejects removing the leader.
- `CreatedByEmail` must always match the member whose `MemberRole` is `Leader`.
- Load a team together with its members using `.Include(t => t.Members)`.

### 4. Challenge Completion
`Challenge.CompletedByTeamId` is null until a team completes the challenge. `MarkCompleted(Guid teamId)` is the only way to set it, and it should refuse to overwrite a value that is already set.

### 5. Enum-to-String Conversions
All C# enums (`OrganizationType`, `StudentRole`, `ChallengeVisibility`, `ChallengeStatus`, `MemberRole`, `SubmissionStatus`, `RewardType`, `JobOfferStatus`) are persisted as strings in PostgreSQL using `.HasConversion<string>()`. The database holds the member name exactly as written in C# (for example `Leader`), which keeps raw records human-readable.

### 6. Email Keys and Cascading Updates
Because `Student.Email` is a key and a foreign key in several tables, normalize it (trim, lowercase) before saving. EF Core has no fluent setting for `ON UPDATE CASCADE`, so add it to the migration SQL for the foreign keys that reference `Students.Email`.

### 7. Delete Behavior (Composition vs. Aggregation)
- **Cascade Delete (`*--`):** Dependent child entities that have no standalone lifecycle, such as `TeamMember` when a `Team` is deleted, or `Reward` when a `Submission` is deleted.
- **Restrict / SetNull (`o--`):** Historical and audit-sensitive records, such as `Submission` and `Evaluation`, use `DeleteBehavior.Restrict` so deleting a `Team` or `Evaluator` does not erase historical competition data. `Challenge.CompletedByTeam` also uses `Restrict`, so a team that completed a challenge cannot be deleted without resolving that link first.
