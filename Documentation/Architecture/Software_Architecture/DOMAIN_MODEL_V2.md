# TalentBridge Domain Model & Class Diagram

This document defines the C# domain entities, enums, navigation properties, and Entity Framework Core modeling conventions for **TalentBridge**, corresponding directly to the PostgreSQL database schema.

- **Framework:** ASP.NET Core / Entity Framework Core (Npgsql)
- **Models Location:** `backend/Models` (or `backend/Entities`)
- **Naming Convention:** C# classes are singular `PascalCase` (`Student`), tables are plural `PascalCase` taken from the `DbSet` names (`Students`), and columns use the property names as written (`FullName`). No snake_case naming convention is applied.
- **Decisions:** the reasons behind this model are recorded in [`DECISIONS.md`](../../DECISIONS.md).

> Keep this document synchronized with `DATABASE_V2.md` whenever domain entities, enums, or EF Core relationship configurations change.

---

## UML Class Diagram

```mermaid
classDiagram
    direction TB

    %% ==================== ENUMS ====================
    class AccountRole {
        <<enumeration>>
        Student
        Representative
        Evaluator
        Admin
    }

    class OrganizationType {
        <<enumeration>>
        Company
        University
    }

    class VerificationMethod {
        <<enumeration>>
        EmailDomain
        StudentIdProof
    }

    class VerificationStatus {
        <<enumeration>>
        Pending
        Verified
        Rejected
    }

    class ChallengeVisibility {
        <<enumeration>>
        Public
        University
    }

    class ChallengeStatus {
        <<enumeration>>
        Draft
        PendingReview
        Open
        Blocked
        Closed
        Archived
    }

    class ChallengeDifficulty {
        <<enumeration>>
        Beginner
        Intermediate
        Advanced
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

    class SupportThreadStatus {
        <<enumeration>>
        Open
        Closed
    }

    %% ==================== ENTITIES ====================
    class Account {
        +string Email  PK
        +string PasswordHash
        +AccountRole Role
        +bool IsActive
        +DateTime CreatedAt
        --
        +Admin? Admin
        +Student? Student
        +Representative? Representative
        +Evaluator? Evaluator
    }

    class RefreshToken {
        +int Id
        +string AccountEmail
        +string TokenHash
        +DateTime CreatedAt
        +DateTime ExpiresAt
        +DateTime? RevokedAt
        +int? ReplacedByTokenId
        --
        +Account Account
        +RefreshToken? ReplacedByToken
        --
        +IsActive(DateTime now) bool
        +Revoke(RefreshToken? replacement) void
    }

    class Admin {
        +int Id
        +string Email
        +string Name
        +string JobTitle
        --
        +Account Account
        +ICollection~StudentVerification~ ReviewedVerifications
        +ICollection~SupportThread~ AssignedThreads
    }

    class Organization {
        +int Id
        +string Name
        +OrganizationType Type
        +bool IsPartner
        +string? City
        +string? EmailDomain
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
        +string Email
        +string Name
        --
        +Organization Organization
        +Account Account
        +ICollection~SupportThread~ SupportThreads
    }

    class Evaluator {
        +int Id
        +int OrganizationId
        +string Email
        +string Name
        --
        +Organization Organization
        +Account Account
        +ICollection~Evaluation~ Evaluations
        +ICollection~Reward~ GrantedRewards
    }

    class Student {
        +string Email  PK
        +int OrganizationId
        +string FullName
        +string? PhoneNumber
        +string? Major
        +bool ProfileSetupCompleted
        --
        +Account Account
        +Organization University
        +ICollection~StudentSkill~ Skills
        +ICollection~Team~ CreatedTeams
        +ICollection~TeamMember~ TeamMemberships
        +ICollection~JobOfferRecipient~ JobOffers
    }

    class StudentVerification {
        +int Id
        +string Email
        +VerificationMethod Method
        +VerificationStatus Status
        +string FullName
        +int? OrganizationId
        +string? NewUniversityName
        +string? PasswordHash
        +string? ProofReference
        +DateTime? ProofDeletedAt
        +bool? AiSuspicious
        +double? AiScore
        +string? AiReasons
        +int? ReviewedByAdminId
        +string? ReviewNote
        +DateTime SubmittedAt
        +DateTime? ReviewedAt
        --
        +Organization? University
        +Admin? ReviewedBy
        --
        +VerifiedByEmailDomain(string email, string fullName, int organizationId)$ StudentVerification
        +Approve(int adminId, int organizationId) void
        +Reject(int adminId, string? note) void
    }

    class Skill {
        +int Id
        +string Name
    }

    class StudentSkill {
        +string StudentEmail
        +int SkillId
        --
        +Student Student
        +Skill Skill
    }

    class Category {
        +int Id
        +string Name
        --
        +ICollection~ChallengeCategory~ Challenges
    }

    class Challenge {
        +Guid Id
        +int PostedByOrganizationId
        +string PostedByEmail
        +int? TargetUniversityId
        +Guid? CompletedByTeamId
        +string Title
        +string Description
        +string Goals
        +List~string~ Objectives
        +List~string~ Deliverables
        +List~string~ EvaluationCriteria
        +ChallengeDifficulty? Difficulty
        +int? EstimatedHours
        +int? MinTeamSize
        +int? MaxTeamSize
        +ChallengeVisibility Visibility
        +ChallengeStatus Status
        +DateTime Deadline
        +double? QualityScore
        +string? QualityReasons
        +DateTime? QualityCheckedAt
        +int? ModeratedByAdminId
        +DateTime? ModeratedAt
        +DateTime CreatedAt
        --
        +Organization PostedByOrganization
        +Account PostedBy
        +Organization? TargetUniversity
        +Team? CompletedByTeam
        +Admin? ModeratedBy
        +ICollection~ChallengeCategory~ Categories
        +ICollection~ChallengeSkill~ RequiredSkills
        +ICollection~Submission~ Submissions
        --
        +MarkCompleted(Guid teamId) void
        +Block(double score, string reasons) void
        +Open(double score, string? reasons) void
        +Unblock(int adminId) void
        +MarkPendingReview() void
        +OpenByAdmin(int adminId) void
        +BlockByAdmin(int adminId, string reasons) void
        +Close() void
    }

    class ChallengeCategory {
        +Guid ChallengeId
        +int CategoryId
        +double? Score
        --
        +Challenge Challenge
        +Category Category
    }

    class ChallengeSkill {
        +Guid ChallengeId
        +int SkillId
        --
        +Challenge Challenge
        +Skill Skill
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
        +string? RejectionFeedback
        +DateTime SubmittedAt
        --
        +Challenge Challenge
        +Team Team
        +ICollection~Evaluation~ Evaluations
        +ICollection~Reward~ Rewards
        +ICollection~JobOffer~ JobOffers
        --
        +StartReview() void
        +MarkEvaluated() void
        +MarkWinner() void
        +Reject(string? feedback) void
        +UpdateRejectionFeedback(string? feedback) void
    }

    class Evaluation {
        +int Id
        +int SubmissionId
        +int EvaluatorId
        +int Score
        +string? Feedback
        --
        +Submission Submission
        +Evaluator Evaluator
    }

    class Reward {
        +int Id
        +int SubmissionId
        +int GrantedByEvaluatorId
        +RewardType RewardType
        +decimal? Amount
        +DateTime GrantedAt
        --
        +Submission Submission
        +Evaluator GrantedBy
        +ICollection~JobOffer~ JobOffers
    }

    class JobOffer {
        +int Id
        +int CompanyId
        +string SentByEmail
        +int? RewardId
        +int? SubmissionId
        +string Title
        +DateTime SentAt
        --
        +Organization Company
        +Account SentBy
        +Reward? Reward
        +Submission? Submission
        +ICollection~JobOfferRecipient~ Recipients
        --
        +Withdraw() void
    }

    class JobOfferRecipient {
        +int JobOfferId
        +string StudentEmail
        +JobOfferStatus Status
        +DateTime? RespondedAt
        --
        +JobOffer JobOffer
        +Student Student
        --
        +Accept() void
        +Decline() void
    }

    class SupportThread {
        +int Id
        +int RepresentativeId
        +int? AssignedAdminId
        +string OpenedByEmail
        +string Subject
        +SupportThreadStatus Status
        +DateTime CreatedAt
        +DateTime? ClosedAt
        --
        +Representative Representative
        +Admin? AssignedAdmin
        +Account OpenedBy
        +ICollection~SupportMessage~ Messages
        --
        +Close() void
    }

    class SupportMessage {
        +int Id
        +int ThreadId
        +string SenderEmail
        +string Body
        +DateTime SentAt
        --
        +SupportThread Thread
        +Account Sender
    }

    %% ==================== RELATIONSHIPS ====================
    Account "1" -- "0..1" Admin : is
    Account "1" -- "0..1" Student : is
    Account "1" -- "0..1" Representative : is
    Account "1" -- "0..1" Evaluator : is
    Account "1" o-- "0..*" Challenge : posted
    Account "1" o-- "0..*" JobOffer : sent
    Account "1" o-- "0..*" SupportMessage : wrote
    Account "1" *-- "0..*" RefreshToken : sessions
    RefreshToken "0..1" o-- "0..1" RefreshToken : replacedBy

    Admin "0..1" o-- "0..*" StudentVerification : reviewed
    Admin "0..1" o-- "0..*" Challenge : moderated
    Admin "0..1" o-- "0..*" SupportThread : handles
    Representative "1" o-- "0..*" SupportThread : talks in
    SupportThread "1" *-- "1..*" SupportMessage : contains

    Organization "1" *-- "0..*" Representative : has
    Organization "1" *-- "0..*" Evaluator : has
    Organization "1" o-- "0..*" Student : enrolls
    Organization "0..1" o-- "0..*" StudentVerification : applied to
    Organization "1" o-- "0..*" Challenge : posts
    Organization "0..1" o-- "0..*" Challenge : targets
    Organization "0..1" o-- "0..*" Team : represents
    Organization "1" o-- "0..*" JobOffer : makes

    Student "1" *-- "0..*" StudentSkill : has
    Skill "1" o-- "0..*" StudentSkill : listed in
    Skill "1" o-- "0..*" ChallengeSkill : required in

    Student "1" o-- "0..*" Team : creates
    Student "1" *-- "0..*" TeamMember : joins
    Team "1" *-- "1..*" TeamMember : contains

    Challenge "1" *-- "0..*" ChallengeCategory : has
    Challenge "1" *-- "0..*" ChallengeSkill : requires
    Category "1" o-- "0..*" ChallengeCategory : groups
    Challenge "1" o-- "0..*" Submission : receives
    Team "1" o-- "0..*" Submission : submits
    Team "0..1" o-- "0..*" Challenge : completed

    Submission "1" o-- "0..*" Evaluation : gets
    Evaluator "1" o-- "0..*" Evaluation : writes
    Submission "1" o-- "0..*" Reward : earns
    Evaluator "1" o-- "0..*" Reward : grants

    Reward "0..1" o-- "0..*" JobOffer : linked to
    Submission "0..1" o-- "0..*" JobOffer : linked to
    JobOffer "1" *-- "1..*" JobOfferRecipient : addressed to
    Student "1" o-- "0..*" JobOfferRecipient : receives

    %% ==================== ENUM ASSOCIATIONS ====================
    Account ..> AccountRole
    Organization ..> OrganizationType
    StudentVerification ..> VerificationMethod
    StudentVerification ..> VerificationStatus
    Challenge ..> ChallengeVisibility
    Challenge ..> ChallengeStatus
    Challenge ..> ChallengeDifficulty
    TeamMember ..> MemberRole
    Submission ..> SubmissionStatus
    Reward ..> RewardType
    JobOfferRecipient ..> JobOfferStatus
    SupportThread ..> SupportThreadStatus
```

---

## Domain Entities Overview

| Entity | Table | Primary Key | Description |
| :--- | :--- | :--- | :--- |
| `Account` | `Accounts` | `Email` (string) | One login for every user: email, password hash, `AccountRole` and `IsActive`. |
| `RefreshToken` | `RefreshTokens` | `Id` (int) | One signed-in session's refresh token, stored only as a SHA-256 hash. Replaced on every refresh and revoked on logout or when the account is disabled. |
| `Admin` | `Admins` | `Id` (int) | Profile of a TalentBridge staff member (site moderator or manager), with name and job title. |
| `Organization` | `Organizations` | `Id` (int) | A company or a university (`OrganizationType`). `IsPartner` marks a university that signed a collaboration agreement. |
| `Representative` | `Representatives` | `Id` (int) | Maintains an organization's presence and relations, manages its evaluators, posts challenges, and sends job offers for companies. Logs in through `Account`. |
| `Evaluator` | `Evaluators` | `Id` (int) | Posts challenges, scores submissions, selects winners, grants rewards and (for companies) sends job offers. Logs in through `Account`. |
| `Student` | `Students` | `Email` (string) | A verified university student. Shares its key with `Account`, so it is stored trimmed and lowercase. |
| `StudentVerification` | `StudentVerifications` | `Id` (int) | One verification attempt. For the ID proof route it is the application, holding the applicant's data until an Admin decides. |
| `Skill` | `Skills` | `Id` (int) | A skill used on student profiles and in challenge requirements. |
| `StudentSkill` | `StudentSkills` | `(StudentEmail, SkillId)` | Links a student to a skill. |
| `Category` | `Categories` | `Id` (int) | A category (major) that challenges are classified into. |
| `Challenge` | `Challenges` | `Id` (Guid) | A real-world problem posted by a company or university (`Public` or `University`), following the challenge template. Can be `Blocked` by the low-effort check. `CompletedByTeamId` stays null until a winner is selected. |
| `ChallengeCategory` | `ChallengeCategories` | `(ChallengeId, CategoryId)` | One category of a challenge, with the classifier's score. A challenge can have several. |
| `ChallengeSkill` | `ChallengeSkills` | `(ChallengeId, SkillId)` | A skill a challenge requires. |
| `Team` | `Teams` | `Id` (Guid) | Aggregate root for a group of students (1 or more members) created to collaborate on submissions. Owns its `TeamMember` rows. |
| `TeamMember` | `TeamMembers` | `(TeamId, StudentEmail)` | Child of `Team` tracking student membership, role (`Leader` / `Member`), and when the student joined. |
| `Submission` | `Submissions` | `Id` (int) | A team's solution entry for a specific challenge, with optional feedback when rejected. |
| `Evaluation` | `Evaluations` | `Id` (int) | Score and qualitative feedback given to a submission by an evaluator. |
| `Reward` | `Rewards` | `Id` (int) | Monetary or non-monetary prize for the whole team of a winning submission, recording the granting evaluator. A winning submission has at least one. |
| `JobOffer` | `JobOffers` | `Id` (int) | An optional offer from a company, sent by one of its representatives or evaluators, either attached to a win or on its own. |
| `JobOfferRecipient` | `JobOfferRecipients` | `(JobOfferId, StudentEmail)` | One student an offer is addressed to, with that student's own answer. |
| `SupportThread` | `SupportThreads` | `Id` (int) | A real-time direct conversation between a representative and TalentBridge staff (SignalR pushes new messages). |
| `SupportMessage` | `SupportMessages` | `Id` (int) | One message in a support thread. |

---

## EF Core Configuration & Design Rules

### 1. Multiple Navigation Properties (`OnModelCreating`)
Several entities have more than one relationship with the same type, so explicit Fluent API configuration is required so EF Core does not confuse foreign keys:
- `Organization.PostedChallenges` $\leftrightarrow$ `Challenge.PostedByOrganization` (`PostedByOrganizationId`, required)
- `Organization.TargetedChallenges` $\leftrightarrow$ `Challenge.TargetUniversity` (`TargetUniversityId`, optional)
- `Team.CompletedChallenges` $\leftrightarrow$ `Challenge.CompletedByTeam` (`CompletedByTeamId`, optional, `DeleteBehavior.Restrict`)
- `Account` is referenced by `Challenge.PostedBy`, `JobOffer.SentBy`, `SupportThread.OpenedBy` and `SupportMessage.Sender`, besides the four profiles.
- `Admin` is referenced by `StudentVerification.ReviewedBy`, `Challenge.ModeratedBy` and `SupportThread.AssignedAdmin`.

### 2. Primary Keys
- `Account` uses `Email` as its key: `HasKey(a => a.Email)`.
- `Student` uses `Email` as its key and as a foreign key to `Account` (a shared primary key, one-to-one): `HasKey(s => s.Email)` and `HasOne(s => s.Account).WithOne(a => a.Student).HasForeignKey<Student>(s => s.Email)`. Every reference to a student (`Team.CreatedByEmail`, `TeamMember.StudentEmail`, `StudentSkill.StudentEmail`, `JobOfferRecipient.StudentEmail`) is an email.
- `Admin.Email`, `Representative.Email` and `Evaluator.Email` are unique foreign keys to `Account` (`HasIndex(...).IsUnique()`).
- `StudentVerification.Email` is a plain column, not a foreign key, because no account exists before approval.
- `Challenge` and `Team` use `Guid` keys generated in the application (`ValueGeneratedNever()`).
- `TeamMember`, `StudentSkill`, `ChallengeCategory`, `ChallengeSkill` and `JobOfferRecipient` use composite keys configured via Fluent API, for example:
```csharp
modelBuilder.Entity<TeamMember>()
    .HasKey(tm => new { tm.TeamId, tm.StudentEmail });
```

### 3. Team Aggregate
`Team` is the aggregate root and owns its members. `Members` is exposed as a read-only collection backed by a private `_members` field, and members change only through `AddMember` and `RemoveMember`:
- The `Team` constructor adds the creator as the `Leader`, so a team always has at least one member.
- `AddMember` rejects duplicates, and `RemoveMember` rejects removing the leader.
- Only the leader can add or remove members. `TeamService` checks that the caller's email equals `CreatedByEmail` before calling `AddMember` or `RemoveMember`.
- `CreatedByEmail` must always match the member whose `MemberRole` is `Leader`.
- Load a team together with its members using `.Include(t => t.Members)`.

### 4. Challenge Completion
`Challenge.CompletedByTeamId` is null until a winner is selected. `MarkCompleted(Guid teamId)` is the only way to set it, and it should refuse to overwrite a value that is already set.

### 5. Challenge Moderation
- Every post and every content edit first runs the template rules in the backend (D41: required skill, description of at least 40 words, goals of at least 15 words, at least 2 objectives of at least 5 words, at least 2 evaluation criteria, no placeholder text, no text repeated across sections), then the AI classification and low-effort check. A rule failure blocks the challenge with score 0 and the rule reasons, even when the AI service is down.
- `Block(score, reasons)` sets `Status` to `Blocked` and stores the check result. A blocked challenge is hidden from students but never deleted.
- `Open(score, reasons)` is called after a passing check. It stores the check result and sets `Status` to `Open`.
- `Unblock(adminId)` is the Admin override for a blocked challenge. It sets `Status` to `Open`.
- If the AI service is unavailable (for example during a mass failure), `MarkPendingReview()` hides the new or edited challenge in `PendingReview`. Admins then check it by hand: `OpenByAdmin(adminId)` opens it, and `BlockByAdmin(adminId, reasons)` blocks it.
- Every Admin decision records `ModeratedByAdminId` and `ModeratedAt`.
- `Close()` closes the challenge to new submissions. Only the posting organization can close it, and a closed or archived challenge cannot be edited or checked again.

### 6. Submission Status
`Submission` changes status only through its methods: `StartReview()` (`Submitted` → `UnderReview`), `MarkEvaluated()` (→ `Evaluated`), `MarkWinner()` (`Evaluated` → `Winner`) and `Reject(feedback)` (→ `Rejected`, with optional `RejectionFeedback`). `UpdateRejectionFeedback(feedback)` adds or changes the feedback of a rejected submission afterwards. Each method refuses a transition that is not allowed.

### 7. Student Verification
`StudentVerification.VerifiedByEmailDomain(email, fullName, organizationId)` creates the `Verified` history row for a partner registration. `Approve(adminId, organizationId)` and `Reject(adminId, note)` work only on a `Pending` attempt. They set `Status`, `ReviewedByAdminId` and `ReviewedAt`. `Approve` clears `PasswordHash` after the service moves it to the new `Account`. A rejected attempt keeps it, so the applicant can log in to see the result, until the retention job clears it with the proof image. The service creates the `Account`, `Student` and (if needed) the `Organization` in the same transaction as `Approve`.

### 8. Enum-to-String Conversions
All C# enums (`AccountRole`, `OrganizationType`, `VerificationMethod`, `VerificationStatus`, `ChallengeVisibility`, `ChallengeStatus`, `ChallengeDifficulty`, `MemberRole`, `SubmissionStatus`, `RewardType`, `JobOfferStatus`, `SupportThreadStatus`) are persisted as strings in PostgreSQL using `.HasConversion<string>()`. The database holds the member name exactly as written in C# (for example `Leader`), which keeps raw records human-readable.

### 9. Email Keys and Cascading Updates
Because `Account.Email` and `Student.Email` are keys and foreign keys in several tables, normalize emails (trim, lowercase) before saving. EF Core has no fluent setting for `ON UPDATE CASCADE`, so add it to the migration SQL for the foreign keys that reference `Accounts.Email` or `Students.Email`. The full list is in `DATABASE_V2.md`.

### 10. Delete Behavior (Composition vs. Aggregation)
- **Cascade Delete (`*--`):** Dependent child entities that have no standalone lifecycle: `TeamMember` with its `Team`, `StudentSkill` with its `Student`, `ChallengeCategory` and `ChallengeSkill` with their `Challenge`, `JobOfferRecipient` with its `JobOffer`, `SupportMessage` with its `SupportThread`, and `RefreshToken` with its `Account`. `RefreshToken.ReplacedByToken` is set to null when the replacing token is deleted.
- **Restrict / SetNull (`o--`):** Historical and audit-sensitive records, such as `Submission`, `Evaluation`, `StudentVerification`, `JobOffer` and `SupportThread`, use `DeleteBehavior.Restrict` so deleting a `Team`, `Student`, `Evaluator` or `Admin` does not erase historical data. Accounts with history are disabled (`IsActive = false`) instead of deleted. `Challenge.CompletedByTeam` also uses `Restrict`, so a team that won a challenge cannot be deleted without resolving that link first.
- **Rewards:** `Reward` uses `Restrict` and is never deleted by cascade. Rewards stay with their submission after the challenge is finished. Only an `Admin` (TalentBridge site moderators and managers) can delete a reward, through an explicit override in the API.

### 11. Business Rules Checked in Services
- Only verified students get an `Account` and a `Student` row.
- A student registers through `EmailDomain` only for a partner university, and through `StudentIdProof` only when the email domain matches no partner university and the email has no account or `Pending` application.
- Only students of the target partner university can see a `University` challenge.
- Only the posting organization's evaluators can evaluate its challenges, reject submissions, select the winner and grant rewards.
- Selecting a winner requires at least one reward and rejects the challenge's other submissions.
- Only representatives and evaluators of a company can send job offers. `RewardId` and `SubmissionId` are either both set or both empty.
- Representatives of the company and Admins can withdraw a job offer.
- Partner university representatives can read, but not change, their verified students. Only Admins change or disable student accounts.
- A disabled account (`IsActive = false`) cannot log in, and every authenticated request checks `IsActive`, so its access tokens stop working at once. Disabling also revokes its refresh tokens. An Admin cannot disable their own account.
- The first Admin is created at startup from configuration when no Admin exists. Later Admins (staff profiles) are created by an Admin.

### 12. Sessions and Refresh Tokens
Login returns a short-lived access token (JWT with the email and role, not stored) and a refresh token. Only the refresh token's SHA-256 hash is saved in `RefreshToken.TokenHash`. A refresh calls `Revoke(replacement)` on the used token and issues a new pair (rotation). If a token that was already replaced is presented again, the service revokes every active token of the account, because the token may have been stolen. Passwords are hashed with ASP.NET Core Identity's `PasswordHasher` (PBKDF2, salted), for accounts and for pending applications alike.
