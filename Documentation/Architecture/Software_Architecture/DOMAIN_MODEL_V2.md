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
        PendingUniversity
        DeclinedByUniversity
        Withdrawn
    }

    class CollaborationStatus {
        <<enumeration>>
        Pending
        Accepted
        Declined
        Cancelled
        Ended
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

    class TeamInvitationStatus {
        <<enumeration>>
        Pending
        Accepted
        Declined
        Cancelled
    }

    class RepresentationStatus {
        <<enumeration>>
        Pending
        Approved
        Declined
    }

    class TeamStage {
        <<enumeration>>
        Forming
        Submitted
        Finished
        Missed
    }

    class SubmissionStatus {
        <<enumeration>>
        Submitted
        UnderReview
        Evaluated
        Winner
        Rejected
        NotSelected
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

    class MajorTransferStatus {
        <<enumeration>>
        Pending
        Accepted
        Declined
        Cancelled
    }

    class NotificationKind {
        <<enumeration>>
        TeamInvitation
        InvitationAccepted
        InvitationDeclined
        RepresentationApproved
        RepresentationDeclined
        SubmissionWon
        SubmissionNotSelected
        SubmissionRejected
        JobOffer
        JobOfferWithdrawn
        MajorChanged
        MajorChangeDeclined
        ChallengeOpened
        ChallengeBlocked
        JobOfferAccepted
        JobOfferDeclined
        RepresentationRequested
        MajorChangeRequested
        SolutionsToScore
        PhotoRemoved
        BackgroundRemoved
        CollaborationRequested
        CollaborationChanged
        CollaborationCancelled
        CollaborationEnded
        ChallengeAtUniversity
        CollaborationAccepted
        CollaborationDeclined
        ChallengeClosedByAdmin
        ChallengeWithdrawnByAdmin
        CollaborationClosed
    }

    class PictureKind {
        <<enumeration>>
        Photo
        Background
    }

    class OutgoingEmailKind {
        <<enumeration>>
        ApplicationDecided
        TwoFactorReset
    }

    class EmailCodePurpose {
        <<enumeration>>
        Registration
        PasswordReset
        TwoFactorReset
    }

    class TwoFactorEventKind {
        <<enumeration>>
        Enabled
        Disabled
        RecoveryCodeUsed
        RecoveryCodesReplaced
        ResetByAdmin
        ResetByServerCommand
        ResetRequested
        ResetCancelled
        ResetByOwner
    }

    %% ==================== ENTITIES ====================
    class Account {
        +string Email  PK
        +string PasswordHash
        +AccountRole Role
        +bool IsActive
        +DateTime CreatedAt
        +DateTime? LastSignInAt
        +string? TwoFactorSecret
        +DateTime? TwoFactorEnabledAt
        +long? TwoFactorLastTimeStep
        +DateTime? PasswordResetAt
        +DateTime? TwoFactorSuggestionDismissedAt
        +DateTime? ArchivedAt
        +DateTime? DeletedAt
        +bool TwoFactorEnabled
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

    class EmailConfirmation {
        +Guid Id
        +EmailCodePurpose Purpose
        +bool SendsEmail
        +string Email
        +string CodeHash
        +DateTime CreatedAt
        +DateTime ExpiresAt
        +int Tries
        +DateTime? ConfirmedAt
        +DateTime? CancelledAt
    }

    class AccountPicture {
        +int Id
        +string AccountEmail
        +PictureKind Kind
        +string Name
        +DateTime UploadedAt
        --
        +Account Account
    }

    class Notification {
        +long Id
        +string AccountEmail
        +NotificationKind Kind
        +string Title
        +string? Name
        +string? TargetId
        +DateTime CreatedAt
        +DateTime? ReadAt
        --
        +Account Account
    }

    class OutgoingEmail {
        +int Id
        +OutgoingEmailKind Kind
        +string Email
        +string Language
        +DateTime CreatedAt
        +int Failures
        +DateTime NextTryAt
        +DateTime? SentAt
    }

    class TwoFactorRecoveryCode {
        +int Id
        +string AccountEmail
        +string CodeHash
        +DateTime CreatedAt
        +DateTime? UsedAt
        --
        +Account Account
    }

    class TwoFactorEvent {
        +int Id
        +string AccountEmail
        +TwoFactorEventKind Kind
        +string? ByAdminEmail
        +DateTime At
        --
        +Account Account
    }

    class TwoFactorReset {
        +int Id
        +string AccountEmail
        +DateTime RequestedAt
        +DateTime TakesEffectAt
        +string CancelTokenHash
        +DateTime? CancelledAt
        +DateTime? DoneAt
        --
        +Account Account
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
        +ICollection~College~ Colleges
        +ICollection~Challenge~ PostedChallenges
        +ICollection~Challenge~ TargetedChallenges
        +ICollection~Collaboration~ Collaborations
        +ICollection~Team~ Teams
        +ICollection~JobOffer~ JobOffers
    }

    class Representative {
        +int Id
        +int OrganizationId
        +string Email
        +string Name
        +bool IsLead
        +int? CollegeId
        --
        +Organization Organization
        +College? College
        +Account Account
        +ICollection~SupportThread~ SupportThreads
    }

    class College {
        +int Id
        +int UniversityId
        +string Name
        +DateTime CreatedAt
        --
        +Organization University
        +ICollection~Major~ Majors
        +ICollection~Representative~ Representatives
        +ICollection~Evaluator~ Evaluators
        +ICollection~Challenge~ Challenges
    }

    class Major {
        +int Id
        +int CollegeId
        +string Name
        +int? CategoryId
        --
        +College College
        +Category? Category
        +ICollection~Student~ Students
    }

    class MajorTransfer {
        +int Id
        +string StudentEmail
        +int FromMajorId
        +int ToMajorId
        +string RequestedByEmail
        +string? Note
        +MajorTransferStatus Status
        +string? DecidedByEmail
        +string? DecisionNote
        +DateTime CreatedAt
        +DateTime? DecidedAt
        --
        +Student Student
        +Major FromMajor
        +Major ToMajor
        +Account RequestedBy
        +Account? DecidedBy
        --
        +Request(string studentEmail, int fromMajorId, int toMajorId, string requestedByEmail, string? note)$ MajorTransfer
        +Accept(string byEmail) void
        +Decline(string byEmail, string? note) void
        +Cancel(string byEmail, string? note) void
    }

    class Evaluator {
        +int Id
        +int OrganizationId
        +string Email
        +string Name
        +int? CollegeId
        --
        +Organization Organization
        +College? College
        +Account Account
        +ICollection~Evaluation~ Evaluations
        +ICollection~Reward~ GrantedRewards
    }

    class Student {
        +string Email  PK
        +int OrganizationId
        +string FullName
        +string? PhoneNumber
        +int? MajorId
        +bool ProfileSetupCompleted
        --
        +Account Account
        +Organization University
        +Major? Major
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
        +int? MajorId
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
        +string Language
        --
        +Organization? University
        +Major? Major
        +Admin? ReviewedBy
        --
        +VerifiedByEmailDomain(string email, string fullName, int organizationId)$ StudentVerification
        +ApplyWithProof(string email, string fullName, int? organizationId, string? newUniversityName, string passwordHash, string proofReference, int? majorId)$ StudentVerification
        +RecordAiCheck(bool suspicious, double score, IEnumerable~string~? reasons) void
        +AiReasonList() IReadOnlyList~string~
        +Approve(int adminId, int organizationId, string? note) void
        +Reject(int adminId, string note) void
        +MarkProofDeleted() void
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
        +int? CollegeId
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
        +string? AdminNotes
        +DateTime? QualityCheckedAt
        +int? ModeratedByAdminId
        +DateTime? ModeratedAt
        +DateTime CreatedAt
        +int Revision
        +bool OpenedBeforeCollaborations
        --
        +Organization PostedByOrganization
        +Account PostedBy
        +Organization? TargetUniversity
        +College? College
        +Team? CompletedByTeam
        +Admin? ModeratedBy
        +ICollection~ChallengeCategory~ Categories
        +ICollection~ChallengeSkill~ RequiredSkills
        +ICollection~Submission~ Submissions
        +ICollection~Team~ Teams
        +ICollection~Collaboration~ Collaborations
        --
        +IsOver bool
        +NeedsUniversity bool
        +CurrentCollaboration Collaboration?
        +MarkCompleted(Guid teamId) void
        +Block(double score, string reasons, string? adminNotes) void
        +Open(double score, string? reasons, string? adminNotes) void
        +Unblock(int adminId) void
        +MarkPendingReview() void
        +OpenByAdmin(int adminId) void
        +BlockByAdmin(int adminId, string reasons) void
        +EditByAdmin(int adminId) void
        +MarkEdited() void
        +ChangeAudience(ChallengeVisibility visibility, int? targetUniversityId) Collaboration?
        +AcceptCollaboration(string byEmail) void
        +DeclineCollaboration(string byEmail, string reason) void
        +Withdraw() Collaboration?
        +TakeNews() CollaborationNews
        +Close() void
    }

    class Collaboration {
        +int Id
        +Guid ChallengeId
        +int UniversityId
        +CollaborationStatus Status
        +string Title
        +int Revision
        +DateTime RequestedAt
        +string? DecidedByEmail
        +DateTime? DecidedAt
        +string? DeclineReason
        +DateTime? EndedAt
        --
        +Challenge Challenge
        +Organization University
        +Account? DecidedBy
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
        +Guid ChallengeId
        +string CreatedByEmail
        +string Name
        +DateTime CreatedAt
        +int? UniversityId
        +RepresentationStatus? RepresentationStatus
        +DateTime? RepresentationRequestedAt
        +string? RepresentationDecidedByEmail
        +DateTime? RepresentationDecidedAt
        +bool RestrictedToUniversity
        --
        +Challenge Challenge
        +Student Creator
        +Organization? University
        +Account? RepresentationDecidedBy
        +IReadOnlyCollection~TeamMember~ Members
        +IReadOnlyCollection~TeamInvitation~ Invitations
        +ICollection~Submission~ Submissions
        +ICollection~Challenge~ CompletedChallenges
        --
        +Team(string name, string leaderEmail, Guid challengeId)
        +HasMember(string studentEmail) bool
        +AddMember(string studentEmail) void
        +Invite(string studentEmail) TeamInvitation
        +AcceptInvitation(TeamInvitation invitation) void
        +CancelPendingInvitations() void
        +RemoveMember(string studentEmail) void
        +HandOverFrom(string studentEmail) bool
        +RequestRepresentation(int universityId) void
        +WithdrawRepresentation() void
        +ApproveRepresentation(string representativeEmail) void
        +DeclineRepresentation(string representativeEmail) void
    }

    class TeamInvitation {
        +int Id
        +Guid TeamId
        +string StudentEmail
        +TeamInvitationStatus Status
        +DateTime CreatedAt
        +DateTime? RespondedAt
        --
        +Team Team
        +Student Student
        --
        +Decline() void
        +Cancel() void
    }

    class TeamMember {
        +Guid TeamId
        +Guid ChallengeId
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
        +ICollection~SubmissionMember~ Members
        --
        +For(Team team, string solutionUrl)$ Submission
        +UpdateSolution(string solutionUrl) void
        +StartReview() void
        +MarkEvaluated() void
        +MarkWinner() void
        +MarkNotSelected() void
        +Reject(string? feedback) void
        +UpdateRejectionFeedback(string? feedback) void
    }

    class SubmissionMember {
        +int SubmissionId
        +string StudentEmail
        +MemberRole MemberRole
        --
        +Submission Submission
        +Student Student
    }

    class Evaluation {
        +int Id
        +int SubmissionId
        +int EvaluatorId
        +int Score
        +string WhatWorkedWell
        +string WhatToImprove
        +DateTime CreatedAt
        +DateTime? UpdatedAt
        --
        +Submission Submission
        +Evaluator Evaluator
        --
        +Evaluation(int submissionId, int evaluatorId, int score, string whatWorkedWell, string whatToImprove)
        +Update(int score, string whatWorkedWell, string whatToImprove) void
    }

    class Reward {
        +int Id
        +int SubmissionId
        +int GrantedByEvaluatorId
        +RewardType RewardType
        +string Description
        +decimal? Amount
        +DateTime GrantedAt
        +DateTime? UpdatedAt
        +int? UpdatedByAdminId
        --
        +Submission Submission
        +Evaluator GrantedBy
        +Admin? UpdatedBy
        +ICollection~JobOffer~ JobOffers
        --
        +Reward(int submissionId, int grantedByEvaluatorId, RewardType rewardType, string description, decimal? amount)
        +UpdateByAdmin(int adminId, RewardType rewardType, string description, decimal? amount) void
        +AmountError(RewardType rewardType, decimal? amount)$ string?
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
        +string? ReportedStudentEmail
        +int? CollegeId
        +SupportThreadStatus Status
        +DateTime CreatedAt
        +DateTime? ClosedAt
        --
        +Representative Representative
        +Admin? AssignedAdmin
        +Account OpenedBy
        +Student? ReportedStudent
        +College? College
        +ICollection~SupportMessage~ Messages
        --
        +Close() void
        +Reopen() void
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
    Account "1" *-- "0..*" TwoFactorRecoveryCode : "recovery codes"
    Account "1" o-- "0..*" TwoFactorEvent : "2FA history"
    Account "1" *-- "0..*" TwoFactorReset : "lost the phone"
    Account "1" *-- "0..*" Notification : "is told"
    Account "1" *-- "0..2" AccountPicture : "is shown with"

    Admin "0..1" o-- "0..*" StudentVerification : reviewed
    Admin "0..1" o-- "0..*" Challenge : moderated
    Admin "0..1" o-- "0..*" SupportThread : handles
    Admin "0..1" o-- "0..*" Reward : "last changed"
    Representative "1" o-- "0..*" SupportThread : talks in
    Student "0..1" o-- "0..*" SupportThread : reported in
    SupportThread "1" *-- "1..*" SupportMessage : contains

    Organization "1" *-- "0..*" Representative : has
    Organization "1" *-- "0..*" College : has
    College "1" *-- "0..*" Major : teaches
    College "0..1" o-- "0..*" Representative : "belongs to"
    Major "0..1" o-- "0..*" Student : studies
    Student "1" o-- "0..*" MajorTransfer : "moved by"
    Major "1" o-- "0..*" MajorTransfer : "from / to"
    Major "0..1" o-- "0..*" StudentVerification : "applied with"
    Category "0..1" o-- "0..*" Major : "recommended as"
    College "0..1" o-- "0..*" SupportThread : "scope of"
    College "0..1" o-- "0..*" Evaluator : "belongs to"
    College "0..1" o-- "0..*" Challenge : "posted for"
    Organization "1" *-- "0..*" Evaluator : has
    Organization "1" o-- "0..*" Student : enrolls
    Organization "0..1" o-- "0..*" StudentVerification : applied to
    Organization "1" o-- "0..*" Challenge : posts
    Organization "0..1" o-- "0..*" Challenge : targets
    Organization "0..1" o-- "0..*" Team : "represented by"
    Challenge "1" o-- "0..*" Team : "teams for"
    Team ..> RepresentationStatus
    Team ..> TeamStage
    Organization "1" o-- "0..*" JobOffer : makes

    Student "1" *-- "0..*" StudentSkill : has
    Skill "1" o-- "0..*" StudentSkill : listed in
    Skill "1" o-- "0..*" ChallengeSkill : required in

    Student "1" o-- "0..*" Team : creates
    Student "1" *-- "0..*" TeamMember : joins
    Team "1" *-- "1..*" TeamMember : contains
    Team "1" *-- "0..*" TeamInvitation : invites
    Student "1" o-- "0..*" TeamInvitation : receives
    TeamInvitation ..> TeamInvitationStatus

    Challenge "1" *-- "0..*" Collaboration : "asks for"
    Organization "1" o-- "0..*" Collaboration : "is asked"
    Challenge "1" *-- "0..*" ChallengeCategory : has
    Challenge "1" *-- "0..*" ChallengeSkill : requires
    Category "1" o-- "0..*" ChallengeCategory : groups
    Challenge "1" o-- "0..*" Submission : receives
    Team "1" o-- "0..1" Submission : submits
    Submission "1" *-- "1..*" SubmissionMember : records
    Student "1" o-- "0..*" SubmissionMember : "recorded in"
    SubmissionMember ..> MemberRole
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
    Collaboration ..> CollaborationStatus
    TeamMember ..> MemberRole
    Submission ..> SubmissionStatus
    Reward ..> RewardType
    JobOfferRecipient ..> JobOfferStatus
    SupportThread ..> SupportThreadStatus
    MajorTransfer ..> MajorTransferStatus
    TwoFactorEvent ..> TwoFactorEventKind
```

---

## Domain Entities Overview

| Entity | Table | Primary Key | Description |
| :--- | :--- | :--- | :--- |
| `Account` | `Accounts` | `Email` (string) | One login for every user: email, password hash, `AccountRole`, `IsActive`, and with two-factor authentication the encrypted secret, when it was turned on and the last accepted time step (D86). `PasswordResetAt` is the last new password chosen with a code by email (D103, D108). `ArchivedAt` and `DeletedAt` say that an Admin archived it or deleted it permanently (D130). |
| `RefreshToken` | `RefreshTokens` | `Id` (int) | One signed-in session's refresh token, stored only as a SHA-256 hash. Replaced on every refresh and revoked on logout, when the password is changed (D92), or when the account is disabled or its two-factor authentication is reset. Deleted 30 days after it expired (D106). |
| `EmailConfirmation` | `EmailConfirmations` | `Id` (Guid) | One code sent to an address, stored only as a keyed hash: before a registration or an ID application (D100), for a forgotten password (D103), or for a lost phone (D108). Works once, for its own purpose and with its own attempt, for 15 minutes and 5 tries; deleted after 24 hours. `SendsEmail` is false for an address without an active account: the row only counts in the limits. No relationship: most of these addresses have no account. |
| `TwoFactorRecoveryCode` | `TwoFactorRecoveryCodes` | `Id` (int) | One of an account's 10 one-time recovery codes, stored only as a SHA-256 hash; `UsedAt` marks a used one (D86). |
| `TwoFactorEvent` | `TwoFactorEvents` | `Id` (int) | The history of an account's two-factor authentication: turned on or off, a recovery code used, codes replaced, reset by an Admin or by the server command (D86), and a reset by the owner: asked for, cancelled, done (D108). |
| `TwoFactorReset` | `TwoFactorResets` | `Id` (int) | A student's or evaluator's request to turn two-factor authentication off after losing the phone and the recovery codes, with the time when it takes effect and the hash of the secret that cancels it (D108). At most one waits per account; deleted 30 days after it ended. |
| `Notification` | `Notifications` | `Id` (long) | One line in an account's list of notifications, with the names it needs and the ID of the page it leads to (D104). The website writes the text. Deleted after 90 days. |
| `AccountPicture` | `AccountPictures` | `Id` (int) | The photo or the background of an account (D124). Holds only the random name of its files, which are in a folder of their own. |
| `OutgoingEmail` | `OutgoingEmails` | `Id` (int) | An email without a code, which waits until the day's emails have room for it (D104), or one that was sent at once and only counts (D108). |
| `Admin` | `Admins` | `Id` (int) | Profile of a TalentBridge staff member (site moderator or manager), with name and job title. |
| `Organization` | `Organizations` | `Id` (int) | A company or a university (`OrganizationType`). `IsPartner` marks a university that signed a collaboration agreement. |
| `Representative` | `Representatives` | `Id` (int) | Maintains an organization's presence and relations, manages its evaluators, posts challenges, and sends job offers for companies. Logs in through `Account`. A university has one lead (`IsLead`); its other representatives each belong to one `College` (D55). |
| `College` | `Colleges` | `Id` (int) | A college (faculty) of a university, with its majors and representatives (D55). |
| `Major` | `Majors` | `Id` (int) | A major a college teaches. A student's major places them in its college; it may link to the `Category` recommendations use (D55). |
| `MajorTransfer` | `MajorTransfers` | `Id` (int) | A request to move a student to a major in another college of the same university; the receiving college accepts or declines it (D56). |
| `Evaluator` | `Evaluators` | `Id` (int) | Posts challenges, scores submissions, selects winners, grants rewards and (for companies) sends job offers. Logs in through `Account`. |
| `Student` | `Students` | `Email` (string) | A verified university student. Shares its key with `Account`, so it is stored trimmed and lowercase. |
| `StudentVerification` | `StudentVerifications` | `Id` (int) | One verification attempt. For the ID proof route it is the application, holding the applicant's data until an Admin decides. |
| `Skill` | `Skills` | `Id` (int) | A skill used on student profiles and in challenge requirements. The list starts with common skills of every field; challenges add to it, students do not (D102). |
| `StudentSkill` | `StudentSkills` | `(StudentEmail, SkillId)` | Links a student to a skill, at most 20 per student. Only the student sees them (D102). |
| `Category` | `Categories` | `Id` (int) | A category (major) that challenges are classified into. |
| `Challenge` | `Challenges` | `Id` (Guid) | A real-world problem posted by a company or university (`Public` or `University`), following the challenge template. Can be `Blocked` by the low-effort check. A company's challenge for one university opens only when that university has accepted (D135). `CompletedByTeamId` stays null until a winner is selected. |
| `Collaboration` | `Collaborations` | `Id` (int) | Child of `Challenge`: a company's request to a partner university to run the challenge together, with the answer (D135). Changes only through `Challenge`. |
| `ChallengeCategory` | `ChallengeCategories` | `(ChallengeId, CategoryId)` | One category of a challenge, with the classifier's score. A challenge can have several. |
| `ChallengeSkill` | `ChallengeSkills` | `(ChallengeId, SkillId)` | A skill a challenge requires. |
| `Team` | `Teams` | `Id` (Guid) | Aggregate root for a group of students (1 or more members) formed for one challenge (D46). Owns its `TeamMember` and `TeamInvitation` rows. Can ask to represent its university, which a university representative approves (D47). |
| `TeamMember` | `TeamMembers` | `(TeamId, StudentEmail)` | Child of `Team` tracking student membership, role (`Leader` / `Member`), and when the student joined. |
| `TeamInvitation` | `TeamInvitations` | `Id` (int) | Child of `Team`: the leader's invitation to a student, who joins only by accepting it (D42). |
| `Submission` | `Submissions` | `Id` (int) | A team's solution for its challenge (one per team, D43, D46), with optional feedback when rejected. Records the team's members when sent. |
| `SubmissionMember` | `SubmissionMembers` | `(SubmissionId, StudentEmail)` | Child of `Submission`: a member of the team when it submitted, with their role (D46). Student history comes from these rows. |
| `Evaluation` | `Evaluations` | `Id` (int) | One evaluator's score (0 to 100) and two required feedback texts for a submission; one per evaluator and submission (D48). |
| `Reward` | `Rewards` | `Id` (int) | Monetary or non-monetary prize for the whole team of a winning submission, with a description, recording the granting evaluator and the Admin who last changed it. An evaluator grants at least one when selecting a winner (D50, D52). |
| `JobOffer` | `JobOffers` | `Id` (int) | An optional offer from a company, sent by one of its representatives or evaluators, either attached to a win or on its own. |
| `JobOfferRecipient` | `JobOfferRecipients` | `(JobOfferId, StudentEmail)` | One student an offer is addressed to, with that student's own answer. |
| `SupportThread` | `SupportThreads` | `Id` (int) | A real-time direct conversation between a representative's organization and TalentBridge staff (SignalR pushes new messages); can report one student of the university (D54). A university's thread belongs to one college or is university-wide (D55). |
| `SupportMessage` | `SupportMessages` | `Id` (int) | One message in a support thread. |

---

## EF Core Configuration & Design Rules

### 1. Multiple Navigation Properties (`OnModelCreating`)
Several entities have more than one relationship with the same type, so explicit Fluent API configuration is required so EF Core does not confuse foreign keys:
- `Organization.PostedChallenges` $\leftrightarrow$ `Challenge.PostedByOrganization` (`PostedByOrganizationId`, required)
- `Organization.TargetedChallenges` $\leftrightarrow$ `Challenge.TargetUniversity` (`TargetUniversityId`, optional)
- `Organization.Collaborations` $\leftrightarrow$ `Collaboration.University` (`UniversityId`, required, `DeleteBehavior.Restrict`), and `Challenge.Collaborations` $\leftrightarrow$ `Collaboration.Challenge` (`ChallengeId`, required, `DeleteBehavior.Cascade`; D135)
- `Team.CompletedChallenges` $\leftrightarrow$ `Challenge.CompletedByTeam` (`CompletedByTeamId`, optional, `DeleteBehavior.Restrict`)
- `Team.Challenge` $\leftrightarrow$ `Challenge.Teams` (`ChallengeId`, required, `DeleteBehavior.Restrict`, D46)
- `Submission.Members` $\leftrightarrow$ `SubmissionMember.Submission` (`SubmissionId`, `DeleteBehavior.Cascade`, D46)
- `Account` is referenced by `Challenge.PostedBy`, `JobOffer.SentBy`, `SupportThread.OpenedBy`, `SupportMessage.Sender`, `Team.RepresentationDecidedBy` and `Collaboration.DecidedBy`, besides the four profiles.
- `Admin` is referenced by `StudentVerification.ReviewedBy`, `Challenge.ModeratedBy`, `Reward.UpdatedBy` and `SupportThread.AssignedAdmin`.

### 2. Primary Keys
- `Account` uses `Email` as its key: `HasKey(a => a.Email)`.
- `Student` uses `Email` as its key and as a foreign key to `Account` (a shared primary key, one-to-one): `HasKey(s => s.Email)` and `HasOne(s => s.Account).WithOne(a => a.Student).HasForeignKey<Student>(s => s.Email)`. Every reference to a student (`Team.CreatedByEmail`, `TeamMember.StudentEmail`, `TeamInvitation.StudentEmail`, `SubmissionMember.StudentEmail`, `StudentSkill.StudentEmail`, `JobOfferRecipient.StudentEmail`) is an email.
- `Admin.Email`, `Representative.Email` and `Evaluator.Email` are unique foreign keys to `Account` (`HasIndex(...).IsUnique()`).
- `StudentVerification.Email` is a plain column, not a foreign key, because no account exists before approval.
- `Challenge` and `Team` use `Guid` keys generated in the application (`ValueGeneratedNever()`).
- `TeamMember`, `SubmissionMember`, `StudentSkill`, `ChallengeCategory`, `ChallengeSkill` and `JobOfferRecipient` use composite keys configured via Fluent API, for example:
```csharp
modelBuilder.Entity<TeamMember>()
    .HasKey(tm => new { tm.TeamId, tm.StudentEmail });
```

### 3. Team Aggregate
`Team` is the aggregate root and owns its members. `Members` is exposed as a read-only collection backed by a private `_members` field, and members change only through its methods:
- A team is formed for one challenge (D46): the constructor takes the `ChallengeId`, which never changes, and adds the creator as the `Leader`, so a team always has at least one member. Each `TeamMember` copies the `ChallengeId`; the composite foreign key (`TeamId`, `ChallengeId`) → `Team (Id, ChallengeId)` keeps it right, and a unique index keeps a student in one team per challenge.
- A student joins only by accepting an invitation (D42): `Invite` creates a `Pending` `TeamInvitation` (it rejects members and students who already have a pending invitation), and `AcceptInvitation` closes it and calls `AddMember`. The invited student can `Decline()`; the leader can `Cancel()`.
- `AddMember` rejects duplicates, and `RemoveMember` rejects removing the leader.
- `HandOverFrom(email)` makes the member who joined first the leader when `email` leads the team, and says whether anybody else is in it. Used only when an account is deleted permanently (D130).
- Only the leader invites, cancels invitations, renames the team and removes members. `TeamService` checks that the caller's email equals `CreatedByEmail`. Any other member can leave.
- The team's stage (`TeamStage`, computed by `TeamService.StageOf` from its submission and challenge, not stored) decides what can change (D46): `Forming` (no submission, challenge still taking submissions) allows inviting, accepting, removing, leaving and renaming; `Submitted` (result not given) fixes the members; `Finished` (`Winner`, `NotSelected` or `Rejected`) and `Missed` (the challenge stopped taking submissions first) close the team. `TeamService` refuses changes outside `Forming` with 409.
- When a student joins, `TeamService` also checks the challenge's university rule, the team's representation and the maximum team size (pending invitations count when inviting).
- Submitting uses `Submission.For(team, url)`, which records the members as `SubmissionMember` rows, and `CancelPendingInvitations()`. Student history (profile list, access to ended challenges, recommendation categories) reads those rows, so it survives any later change to the team.
- Representing a university (D47): the leader calls `RequestRepresentation(universityId)` (the service checks that every member, and every pending invitee, is from that university); the university's lead or a representative of the college of the leader's major (D66) calls `ApproveRepresentation` or `DeclineRepresentation`; the leader can `WithdrawRepresentation()` while forming. `RestrictedToUniversity` (pending or approved) keeps students from other universities out.
- Load pending invitations with `.Include(t => t.Invitations.Where(i => i.Status == TeamInvitationStatus.Pending))` before inviting.
- `CreatedByEmail` must always match the member whose `MemberRole` is `Leader`.
- Load a team together with its members using `.Include(t => t.Members)`.

### 4. Challenge Completion
`Challenge.CompletedByTeamId` is null until a winner is selected. `MarkCompleted(Guid teamId)` is the only way to set it, and it should refuse to overwrite a value that is already set.

### 5. Challenge Moderation
- Every post and every content edit first runs the template rules in the backend (D41: required skill, description of at least 40 words, goals of at least 15 words, at least 2 objectives of at least 5 words, at least 2 evaluation criteria, no placeholder text, no text repeated across sections), then the AI classification and low-effort check. A rule failure blocks the challenge with score 0 and the rule reasons, even when the AI service is down.
- `Block(score, reasons, adminNotes)` sets `Status` to `Blocked` and stores the check result. A blocked challenge is hidden from students but never deleted.
- `Open(score, reasons, adminNotes)` is called after a passing check. It stores the check result and sets `Status` to `Open`, or to `PendingUniversity` when a university has to accept first (below).
- `AdminNotes` holds notes from the check that only Admins see, such as a near match with another organization's challenge (D60).
- `Unblock(adminId)` is the Admin override for a blocked challenge. It approves the text like a passing check.
- If the AI service is unavailable (for example during a mass failure), `MarkPendingReview()` hides the new or edited challenge in `PendingReview`. Admins then check it by hand: `OpenByAdmin(adminId)` approves it, and `BlockByAdmin(adminId, reasons)` blocks it.
- Every Admin decision records `ModeratedByAdminId` and `ModeratedAt`.
- `EditByAdmin(adminId)` is called after an Admin edits the challenge (D62). No checks run: a challenge that is not closed, archived or withdrawn is approved, one that is keeps its status, as does one that the university declined, and the Admin is recorded.
- `Close()` closes the challenge to new submissions. The posting organization or an Admin can close it, only while it is `Open`: a blocked challenge, or one that waits for a review, throws and the API answers 409 (D118), because every representative and evaluator can read a closed public one (D36). A closed or archived challenge cannot be edited or checked again by the organization; only Admins can still edit it (D62).

**A challenge together with a university (D135).** A company's challenge for one university (`NeedsUniversity`) opens only once that university has accepted:

- **Every approval of the text goes through one private method, `Pass()`:** the AI check, an Admin's unblocking, manual check and edit. It opens a challenge that needs no university. Otherwise it adds a `Pending` `Collaboration` and sets `PendingUniversity`. If the university has been asked already, or has accepted, it only gives that request the new text, and the status is `PendingUniversity` or `Open`. So no Admin can skip the university's answer. Load the challenge with `.Include(c => c.Collaborations)` before any of these.
- **`CurrentCollaboration`** is the last request to the university the challenge is for now, if it is pending, accepted or declined.
- **`Revision`** counts the changes of the text (`MarkEdited()`). An answer names the revision that was read. An older one is refused with 409.
- **`AcceptCollaboration`** opens the challenge, `DeclineCollaboration` needs a reason and sets `DeclinedByUniversity`. Neither can be undone. A university cannot leave a collaboration by itself: it contacts support, and an Admin can close the challenge.
- **`ChangeAudience`** is used when the challenge goes to another university or to all students. It ends the request (`Cancelled`) or the collaboration (`Ended`); the new university gets a request of its own. `ChallengeService` allows it for a company's challenge, also for an Admin, only before the first team exists and while the challenge has not ended, and with a deadline in the future.
- **Asking the same university again** after a no needs a changed text (`ChallengeService` compares the revisions). It happens when the company saves the challenge again, never by an Admin's edit.
- **`Withdraw()`** gives up a challenge that waits for a university or was declined. It is final, and only the company and Admins see it afterwards.
- **`OpenedBeforeCollaborations`** marks challenges that were open before this rule. They stay open, also after an edit, and count as challenges for one university, not as collaborations.
- **`TakeNews()`** says whether the university has to be told about a request or a new text. The service asks when it saves.
- A university's own challenge for its own students needs no request.

### 6. Submission Status
`Submission` changes status only through its methods: `StartReview()` (`Submitted` → `UnderReview`), `MarkEvaluated()` (→ `Evaluated`), `MarkWinner()` (`Evaluated` → `Winner`), `MarkNotSelected()` (`Evaluated` → `NotSelected`: valid, did not win) and `Reject(feedback)` (before the result → `Rejected`: invalid, with optional `RejectionFeedback`; D49). `Submission.Decided` (`Winner`, `NotSelected`, `Rejected`) is the result, and `Submission.Participation` (`Winner`, `NotSelected`) counts on profiles. `UpdateSolution(url)` replaces the link only while the status is `Submitted`; the service also checks that the challenge is still open (D43). `UpdateRejectionFeedback(feedback)` adds or changes the feedback of a rejected submission afterwards. Each method refuses a transition that is not allowed.

### 7. Student Verification
`StudentVerification.VerifiedByEmailDomain(email, fullName, organizationId)` creates the `Verified` history row for a partner registration. `ApplyWithProof(...)` creates a `Pending` ID proof application with either a listed university or a typed name, never both; `RecordAiCheck` stores the AI flag (D53). The application may name a major of the listed university (`majorId`, never with a typed name); the Admin checks it against the ID image and may correct it at approval, and the final major is kept on the row and given to the student (D56). `Approve(adminId, organizationId, note)` and `Reject(adminId, note)` work only on a `Pending` attempt. They set `Status`, `ReviewedByAdminId`, `ReviewNote` and `ReviewedAt`; a rejection needs a note, an approval may have one, and `organizationId` is the university the Admin linked or the one created from the typed name (D53). `Approve` clears `PasswordHash` after the service moves it to the new `Account`. A rejected attempt keeps it, so the applicant can log in to see the result, until the retention job calls `MarkProofDeleted`, which sets `ProofDeletedAt` and clears the hash once the image is deleted. The service creates the `Account`, `Student` and (if needed) the `Organization` in the same transaction as `Approve`, with the application row locked. An Admin can delete a `Rejected` attempt permanently, with its image and the emails that belong to it; a `Pending` or `Verified` one cannot be deleted this way (D132).

### 8. Enum-to-String Conversions
All C# enums (`AccountRole`, `OrganizationType`, `VerificationMethod`, `VerificationStatus`, `ChallengeVisibility`, `ChallengeStatus`, `ChallengeDifficulty`, `MemberRole`, `TeamInvitationStatus`, `RepresentationStatus`, `SubmissionStatus`, `RewardType`, `JobOfferStatus`, `SupportThreadStatus`, `MajorTransferStatus`, `TwoFactorEventKind`, `EmailCodePurpose`, `NotificationKind`, `OutgoingEmailKind`, `PictureKind`, `CollaborationStatus`) are persisted as strings in PostgreSQL using `.HasConversion<string>()`. The database holds the member name exactly as written in C# (for example `Leader`), which keeps raw records human-readable.

### 9. Email Keys and Cascading Updates
Because `Account.Email` and `Student.Email` are keys and foreign keys in several tables, normalize emails (trim, lowercase) before saving. EF Core has no fluent setting for `ON UPDATE CASCADE`, so add it to the migration SQL for the foreign keys that reference `Accounts.Email` or `Students.Email`. The full list is in `DATABASE_V2.md`.

### 10. Delete Behavior (Composition vs. Aggregation)
- **Cascade Delete (`*--`):** Dependent child entities that have no standalone lifecycle: `TeamMember` and `TeamInvitation` with their `Team`, `SubmissionMember` with its `Submission`, `StudentSkill` with its `Student`, `ChallengeCategory`, `ChallengeSkill` and `Collaboration` with their `Challenge`, `JobOfferRecipient` with its `JobOffer`, `SupportMessage` with its `SupportThread`, and `RefreshToken`, `TwoFactorRecoveryCode`, `TwoFactorReset`, `Notification` and `AccountPicture` with their `Account`. `RefreshToken.ReplacedByToken` is set to null when the replacing token is deleted.
- **Restrict / SetNull (`o--`):** Historical and audit-sensitive records, such as `Submission`, `Evaluation`, `StudentVerification`, `JobOffer`, `SupportThread` and `TwoFactorEvent`, use `DeleteBehavior.Restrict` so deleting a `Team`, `Student`, `Evaluator` or `Admin` does not erase historical data. A permanently deleted account with such records keeps its row and its profile, for the name (D130). `Challenge.CompletedByTeam` also uses `Restrict`, so a team that won a challenge cannot be deleted without resolving that link first.
- **Rewards:** `Reward` uses `Restrict` and is never deleted by cascade. Rewards stay with their submission after the challenge is finished. Only an `Admin` (TalentBridge site moderators and managers) can change or delete a reward, through an explicit override in the API (D52): `UpdateByAdmin` applies the same rules as granting and records the Admin and the time; any reward can be deleted, including a winner's last one, and an offer attached to a deleted reward is kept as an offer on its own. The constructor checks the description and the amount rule (`Reward.AmountError`).

### 11. Business Rules Checked in Services
- Only verified students get an `Account` and a `Student` row.
- A student registers through `EmailDomain` only for a partner university, and through `StudentIdProof` only when the email domain matches no partner university and the email has no account or `Pending` application.
- Only students of the target partner university can see a `University` challenge.
- Before a university has accepted, its representatives can read the company's challenge; its evaluators and students cannot. The lead answers; an Admin only while the university has no active lead. Nobody accepts after the deadline, or for a university that is no longer a partner; declining still works (D135).
- Once accepted, the university's representatives follow the challenge without changing anything: the number of teams, how many have submitted, and the winner. The lead and Admins see every team with its members, a college's representative the teams whose leader studies in that college. Links to solutions, scores and feedback stay with the company (D135).
- A collaboration is shown to students and others only as "accepted". Whether a challenge waits for a university, or was declined and why, is seen by the company, that university's representatives and Admins (D135).
- A team is formed for one challenge and a student is in at most one team per challenge (D46). The team submits once, to its own challenge, only while it is `Open` and before the deadline. Every member must be eligible (for a `University` challenge, all members are students of the target university), and the team size must fit the challenge's optional limits (D43, D44). Members are fixed from submission to result and recorded with the submission (D46).
- Only a university's lead, or a representative of the college of the team leader's major, sees and decides a team's request to represent the university (D47, D66).
- Only the posting organization's evaluators can evaluate its challenges, reject submissions, select the winner and grant rewards; at a university, only those of the challenge's college (D64).
- Evaluation steps start after the deadline or once the challenge is closed; each evaluator writes one evaluation (score 0 to 100, "what worked well", "what to improve") per submission; teams see only the feedback, after the result (D48).
- Selecting a winner requires at least one reward and every other submission evaluated or rejected; the evaluated ones become `NotSelected` and the challenge is closed (D49).
- Only representatives and evaluators of a company can send job offers. `RewardId` and `SubmissionId` are either both set or both empty; an offer attached to a win goes only to students recorded in that submission, and the company chooses which of them: one, several or the whole team (D51).
- Representatives of the company and Admins can withdraw a job offer.
- A university's representatives can read their students, whether the university is a partner or not (the lead all of them, a college representative their college's, D55), but not change them, apart from their major (D56). Only Admins disable student accounts.
- Support threads (D54, D55): every Admin reads and replies in every thread. A company's representatives see its threads. A university's thread belongs to a college (its representatives and the lead see it) or is university-wide (only the lead); a thread about a student belongs to the student's college. College representatives can make their thread university-wide; the lead and Admins move threads between colleges. Only Admins assign, close and reopen; a closed thread takes no messages. A reported student must be a student of the thread representative's university, and of their college for a college representative. Messages are stored before they are pushed through the hub, and the hub re-checks `IsActive` on every call.
- Colleges (D55): an Admin appoints a university's one lead representative; the lead (or an Admin) adds colleges and college representatives; Admins, the lead and a college's representatives manage its majors. A student's college follows from their major. The lead sees all of the university's students; a college representative sees their college's.
- Majors and transfers (D56): a student picks their own major only once, and a student verified by ID card never picks it (the Admin checked it at review; otherwise the lead or an Admin sets it). After that, a college representative changes it within their college, and a move to another college is a `MajorTransfer` that the receiving college's representatives, the lead or an Admin accept or decline; the requesting college, the lead or an Admin can cancel it. The lead and Admins change majors directly, which cancels a pending transfer. A transfer whose student has since changed major is not accepted: it is closed quietly as cancelled ("no longer needed"). Replacing a lead either moves the old lead to a college or removes them, which disables their account and keeps their history.
- A disabled account (`IsActive = false`) cannot log in, and every authenticated request checks `IsActive`, so its access tokens stop working at once. Disabling also revokes its refresh tokens. An Admin cannot disable their own account or the last Admin who can sign in.
- **Archive and delete (D130):** only Admins do it, never to their own account, to the last Admin who can sign in, or to a university's lead (`AccountArchiveService`).
  - **Archived** (`ArchivedAt`): nobody signs in with it, and it is in no list, count or search except the Admins' list of archived accounts. It cannot be invited, get a job offer, be moved to another college, appointed, enabled or have its two-factor authentication reset. Everything stays, shared work still shows the name, and a restored account is active again. The picture of a university ID is still deleted 30 days after the decision.
  - **Deleted permanently**, when its owner asks for it: what belongs to the person alone is removed at once. Shared work (submitted solutions, reviews, challenges, answered job offers, conversations) keeps the name. The email address is replaced everywhere and can be registered again. It cannot be undone.
  - **Teams** of a deleted student: one that has not submitted loses the student and is deleted when nobody else is in it; one that has submitted keeps the student's name. Until the result is given, the member who joined first leads it.
  - A job offer the student has not answered becomes `Withdrawn`. An Admin's open support conversations wait for another Admin.
- **Deleting an ID application (D132):** only Admins, and only a rejected one (`VerificationService.DeleteRejectedAsync`). Nothing of it stays, the image included, and it cannot be undone. Other applications of the same address stay. The person may apply again.
- Only Admins see the list of all accounts, with search and filters (D106). `Account.LastSignInAt` is set when a sign-in is complete, so after the code where two-factor authentication is on; a refresh or a changed password does not set it.
- The first Admin is created at startup from configuration when no Admin exists. Later Admins (staff profiles) are created by an Admin. Any Admin changes the name and job title of any Admin (D107).
- Representatives are renamed by those who may add them: Admins, and a university's lead for its college representatives, not for the lead (D107).
- Numbers on the home pages (D105): `StatisticsService` counts in the database when asked, with the same scope rules as the lists, and stores nothing. An answer is kept in memory for one minute per account; all Admins share one. A submission waits for a score when nobody has scored it and the review window is open (D48). A week starts on Sunday, in UTC.

- **Who is told (D104):** a student: an invitation, the answers to their own, the decision about representing the university (every member), the result of a submission (the members recorded in it), a job offer or its withdrawal, a change of major. Whoever posted a challenge: an Admin opened or blocked it; when that account is disabled, the representatives who manage it. The same people: the university accepted or declined, or an Admin approved the challenge and it now waits for the university (D135). A university's lead: a company's request, a new text of a challenge it was asked about or accepted, and a request or collaboration that the company ended (D135). When an Admin closes or withdraws a challenge: the representatives who manage it and whoever posted it, also for a university's own challenge; and a university's lead when a challenge that the university had accepted is closed before its deadline, whoever closes it (D136). Whoever sent a job offer: each answer. The representatives who decide: a team's request, a transfer of a student. The challenge's evaluators: it takes no more solutions and some wait for a score. Everybody but Admins: an Admin removed their photo or background (D124). Nobody is told about their own action, and disabled accounts are left out. A notification is added to the same save as its action (`Notifier`).
- **Photos (D124):** an answer that shows a person carries a ticket for their photo, so whoever may not see the person cannot open it either. `ShownPhotos` adds the tickets to every answer in one place, and leaves out students' photos when the reader is an evaluator. The members of a solution never have one. `PictureConverter` accepts JPEG, PNG and WebP by content, up to 5 MB, 10,000 pixels on a side and 40 million in all, and draws new images from them.
- **Emails within the day's limit (D104):** codes and other emails count together (`EmailsOfTheDay`), except those a test site keeps in its folder (D122). Codes may use the whole total; an `OutgoingEmail` goes out only while fewer than the total minus `EmailCodes:KeptForCodes` were sent in the last 24 hours. It is sent at most once.

### 12. Sessions and Refresh Tokens
Login returns a short-lived access token (JWT with the email and role, not stored) and a refresh token. Only the refresh token's SHA-256 hash is saved in `RefreshToken.TokenHash`. A refresh calls `Revoke(replacement)` on the used token and issues a new pair (rotation). If a token that was already replaced is presented again, the service revokes every active token of the account, because the token may have been stolen; the grace window below is the one exception. Passwords are hashed with ASP.NET Core Identity's `PasswordHasher` (PBKDF2, salted), for accounts and for pending applications alike.

- **Grace window (D94):** a token presented again less than 10 seconds after its swap (`Jwt:RefreshReuseGraceSeconds`, 0 to 60) gets the same successor and a new access token, as long as that successor is active. This keeps several tabs signed in when they renew together. The successor is computed from the used token (HMAC with a key derived from the signing key), so it can be given again although only its hash is stored. The window counts from `RevokedAt` and is never extended.
- **One change at a time (D94):** sign-in, refresh, logout, password change, disabling and a two-factor reset hold the account's row (`AccountLock`) while they read and change its sessions. A sign-in is refused when the password changed since it was checked.
- **Changing the password (D92):** needs the current password, and a code when two-factor authentication is on. It stores the new hash, revokes every refresh token of the account and issues one new pair, in one save. Anything wrong changes nothing.
- **A forgotten password (D103):** a code by email, then a new password, for every role. The answer and the time it takes are the same whether or not the address has an active account; without one no email is sent. The right code stores the new hash and revokes every refresh token of the account, in one save, and signs nobody in. Two-factor authentication stays on.
- **A student's skills (D102):** picked from the list, at most 20, replaced as a whole while the student's row is held. A student can pick the starting skills and those of challenges that are or were open. A skill that only a blocked or waiting challenge names is not offered. One the student already has may stay. `Student.ProfileSetupCompleted` is set by finishing the setup, which needs one skill. Representatives, evaluators and Admins get no student's skills from any endpoint.
- **Two-factor authentication (D86, D87):** the roles in `TwoFactor:RequiredRoles` (only Admin, D123) must use it; the others may. It is suggested to a representative until it is on or `Account.TwoFactorSuggestionDismissedAt` is set. `Account.TwoFactorSecret` holds the TOTP secret, encrypted with Data Protection, from the moment setup starts; `TwoFactorEnabledAt` is set only when the first code is confirmed. A code is accepted only when its time step is later than `TwoFactorLastTimeStep`, checked and stored in one statement, so a code works once. The 10 recovery codes are stored as hashes and work once each. Between the password and the code the user holds only a short-lived two-factor or setup token, which nothing else accepts and which stops working when the password changes (D94). A code or recovery code is used up even if the sign-in is then refused. Until a required role has set it up, its access tokens are refused and its refresh tokens end.
- **Resets:** an Admin resets another account's two-factor authentication, never their own; `reset-2fa` on the server does it for a locked-out last Admin. Both clear the secret and the codes, revoke the account's refresh tokens and write a `TwoFactorEvent`.
- **A lost phone (D108):** a student or an evaluator, never an Admin or a representative, can ask for the same with the password and a code by email. It takes effect 48 hours later (`TwoFactor:ResetWait`). A second email with the time and a link to cancel goes out first; if it cannot be sent, nothing is saved. Until then the request ends with the button behind the link, a valid code or recovery code, a new password by email, an Admin's reset, or a disabled account. For 7 days after a new password by email (`Account.PasswordResetAt`) it cannot be asked for, so the mailbox alone does not open an account with two-factor authentication.
