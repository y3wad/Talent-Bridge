# TalentBridge Domain Model & Class Diagram

This document defines the C# domain entities, enums, navigation properties, and Entity Framework Core modeling conventions for **TalentBridge**, corresponding directly to the PostgreSQL database schema.

- **Framework:** .NET / Entity Framework Core (Npgsql)
- **Models Location:** `backend/Models` (or `backend/Entities`)
- **Naming Convention:** C# classes and properties use `PascalCase`; EF Core maps them to `snake_case` tables and columns.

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
        +int Id
        +int OrganizationId
        +string FullName
        +string Email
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
        +int Id
        +int CompanyId
        +int? TargetUniversityId
        +string Title
        +string Description
        +ChallengeVisibility Visibility
        +ChallengeStatus Status
        +DateTime Deadline
        --
        +Organization Company
        +Organization? TargetUniversity
        +ICollection~Submission~ Submissions
    }

    class Team {
        +int Id
        +int CreatedBy
        +int? UniversityId
        +string Name
        --
        +Student Creator
        +Organization? University
        +ICollection~TeamMember~ Members
        +ICollection~Submission~ Submissions
    }

    class TeamMember {
        +int TeamId
        +int StudentId
        +MemberRole MemberRole
        --
        +Team Team
        +Student Student
    }

    class Submission {
        +int Id
        +int ChallengeId
        +int TeamId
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
        +int StudentId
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
    Team "1" *-- "1..*" TeamMember : includes
    Student "1" o-- "0..*" JobOffer : receives

    Challenge "1" o-- "0..*" Submission : receives
    Team "1" o-- "0..*" Submission : submits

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
| `Organization` | `organizations` | `Id` | Base entity representing either a company or a university (`OrganizationType`). |
| `Representative` | `representatives` | `Id` | Authorized personnel acting on behalf of an `Organization`. |
| `Evaluator` | `evaluators` | `Id` | Organization members assigned to score and review challenge submissions. |
| `Student` | `students` | `Id` | University students participating in challenges, forming teams, and receiving offers. |
| `Challenge` | `challenges` | `Id` | Real-world problems posted by companies (`Public` or targeted to a specific `University`). |
| `Team` | `teams` | `Id` | Student groups (1 or more members) created to collaborate on submissions. |
| `TeamMember` | `team_members` | `(TeamId, StudentId)` | Explicit join entity tracking student membership and role (`Leader` / `Member`) within a team. |
| `Submission` | `submissions` | `Id` | A team's solution entry for a specific challenge. |
| `Evaluation` | `evaluations` | `Id` | Score and qualitative feedback given to a submission by an evaluator. |
| `Reward` | `rewards` | `Id` | Monetary or non-monetary prize awarded to a winning submission (`1 : 0..1`). |
| `JobOffer` | `job_offers` | `Id` | Direct employment or internship offer extended from a company to a student. |

---

## EF Core Configuration & Design Rules

### 1. Dual Navigation Properties (`OnModelCreating`)
Because `Organization` has two distinct relationships with `Challenge`, explicit Fluent API configuration is required so EF Core does not confuse foreign keys:
- `Organization.PostedChallenges` $\leftrightarrow$ `Challenge.Company` (`CompanyId`, required)
- `Organization.TargetedChallenges` $\leftrightarrow$ `Challenge.TargetUniversity` (`TargetUniversityId`, optional)

### 2. Composite Primary Key
`TeamMember` uses a composite key configured via Fluent API:
```csharp
modelBuilder.Entity<TeamMember>()
    .HasKey(tm => new { tm.TeamId, tm.StudentId });
```

### 3. Enum-to-String Conversions
All C# enums (`OrganizationType`, `StudentRole`, `ChallengeVisibility`, `ChallengeStatus`, `MemberRole`, `SubmissionStatus`, `RewardType`, `JobOfferStatus`) are persisted as lowercase/snake_case strings in PostgreSQL using `.HasConversion<string>()` to keep raw database records human-readable.

### 4. Delete Behavior (Composition vs. Aggregation)
- **Cascade Delete (`*--`):** Dependent child entities that have no standalone lifecycle—such as `TeamMember` when a `Team` is deleted, or `Reward` when a `Submission` is deleted.
- **Restrict / SetNull (`o--`):** Historical and audit-sensitive records—such as `Submission` and `Evaluation`—use `DeleteBehavior.Restrict` so deleting a `Team` or `Evaluator` does not erase historical competition data.