# TalentBridge Sequence Diagrams

This document shows how the main flows of **TalentBridge** run through the ASP.NET Core backend, from the client request to the PostgreSQL database. The flows follow the modules in `FUNCTION_DIAGRAM.md` and use the entities from `DATABASE_V2.md` and `DOMAIN_MODEL_V2.md`. The reasons behind them are recorded in [`DECISIONS.md`](../../DECISIONS.md).

- **Backend:** ASP.NET Core (C#), layered as Controller, Service, and EF Core `DbContext`
- **Database:** PostgreSQL
- **Participants:** `Client` is the web or mobile app, `API` is the controller, `Service` holds the business rules, `DB` is the EF Core `DbContext` with PostgreSQL behind it, `AI Service` is the separate model service, `Storage` is the private file storage behind `IFileStorage`, and `Hub` is the SignalR hub for real-time messages.

> Keep this document synchronized with `FUNCTION_DIAGRAM.md` whenever a flow, rule, or entity changes.

---

## 1. Student Registration (Partner University)

This route is for students of a **partner** university. The email must match the university's `EmailDomain`, and the account is created straight away. The email is the primary key of `Accounts` and `Students`, so it is normalized (trimmed, lowercase) before it is checked or saved. Applicants from non-partner universities use flow 9.

```mermaid
sequenceDiagram
    actor S as Student
    participant C as Client
    participant A as API
    participant SV as AuthService
    participant DB as DbContext

    S->>C: Fill in registration form
    C->>A: POST /api/auth/register
    A->>SV: Register(request)
    SV->>SV: Normalize email (trim, lowercase)
    SV->>DB: Find university by OrganizationId
    DB-->>SV: Organization
    alt University is not a partner
        SV-->>A: Use student ID verification instead
        A-->>C: 400 Bad Request
    else Email domain does not match EmailDomain
        SV-->>A: Validation error
        A-->>C: 400 Bad Request
    else Partner university and domain matches
        SV->>DB: Find account by Email
        DB-->>SV: null or existing account
        alt Email already registered
            SV-->>A: Conflict
            A-->>C: 409 Conflict
        else Email is free
            SV->>SV: Hash password
            SV->>SV: Create Account (Role Student, IsActive true)
            SV->>SV: Create Student (ProfileSetupCompleted false)
            SV->>SV: Create StudentVerification (EmailDomain, Verified)
            SV->>DB: Add all three and SaveChanges
            DB-->>SV: Saved
            SV-->>A: Student created
            A-->>C: 201 Created
        end
    end
    C-->>S: Show result, then the profile setup walkthrough
```

---

## 2. Login

All roles log in the same way, through `Accounts`. A disabled account cannot log in. A successful login returns a short-lived access token and a refresh token (flow 12). An applicant from a non-partner university has no account yet, so login also looks for their latest application and, if the password matches, shows whether it is pending or rejected (with the Admin's note).

```mermaid
sequenceDiagram
    actor U as User
    participant C as Client
    participant A as API
    participant SV as AuthService
    participant DB as DbContext

    U->>C: Enter email and password
    C->>A: POST /api/auth/login
    A->>SV: Login(request)
    SV->>SV: Normalize email
    SV->>DB: Find account by Email
    DB-->>SV: Account or null
    opt No account
        SV->>DB: Find latest StudentVerification by Email that still has a PasswordHash
        DB-->>SV: Application or null
        opt Application found and password matches
            SV-->>A: Application status (Pending or Rejected) and ReviewNote
            A-->>C: 403 Forbidden with the application status
        end
    end
    alt Account not found or password hash does not match
        SV-->>A: Invalid credentials
        A-->>C: 401 Unauthorized
    else Account is disabled (IsActive false)
        SV-->>A: Account disabled
        A-->>C: 403 Forbidden
    else Credentials are valid
        SV->>SV: Create access token with Email and Role
        SV->>SV: Create refresh token, keep only its hash
        SV->>DB: Add RefreshToken and SaveChanges
        SV-->>A: Access token and refresh token
        A-->>C: 200 OK with both tokens
    end
    C-->>U: Open dashboard or show error
```

---

## 3. Posting a Challenge

A representative or evaluator posts a challenge for their own organization, filling in the challenge template (D41): problem statement, goals, objectives, deliverables, evaluation criteria and required skills, plus optional difficulty, estimated hours and team size. A company challenge is either `Public` or goes through one partner university (`University`). A university's own `University` challenge targets the university itself. The challenge is created with a new `Guid` and `CompletedByTeamId` left null. New skill names are added to the shared skills list. The backend first runs the template rules (D41: required skill, description of at least 40 words, goals of at least 15 words, at least 2 objectives of at least 5 words, at least 2 evaluation criteria, no placeholder text, no text repeated across sections); a failure blocks the challenge with those reasons, even when the AI service is down. The AI service then assigns one or more categories and checks whether the challenge is low-effort. If the AI service is unavailable (for example during a mass failure), the challenge is saved in `PendingReview`, hidden from students, and Admins check it by hand (flow 10).

```mermaid
sequenceDiagram
    actor P as Representative or Evaluator
    participant C as Client
    participant A as API
    participant SV as ChallengeService
    participant AI as AI Service
    participant DB as DbContext

    P->>C: Fill in the challenge template
    C->>A: POST /api/challenges
    A->>A: Check role is Representative or Evaluator
    A->>SV: CreateChallenge(posterEmail, request)
    SV->>DB: Load poster profile with Organization
    DB-->>SV: Representative or Evaluator, Organization
    opt Visibility is University
        alt Poster organization is a Company
            SV->>DB: Load TargetUniversityId
            DB-->>SV: Organization
            opt Target is not a partner university
                SV-->>A: Validation error
                A-->>C: 400 Bad Request
            end
        else Poster organization is a University
            SV->>SV: TargetUniversityId = poster organization
        end
    end
    SV->>SV: Create Challenge (Draft) with new Guid, PostedByOrganizationId, PostedByEmail, ChallengeSkills
    SV->>SV: Run template rules (D41: skills, description, goals, objectives, criteria, placeholders, repeats)
    SV->>AI: POST /classify (template fields)
    opt AI service responds
        AI-->>SV: Categories with scores, or "unclear"
        opt Classifier is sure
            SV->>SV: Keep known categories (top 5); ignore names not in Categories
        end
    end
    alt Template rules fail
        SV->>SV: Challenge.Block(0, rule reasons)
    else AI service unavailable
        SV->>SV: Challenge.MarkPendingReview()
    else AI service responds
        SV->>AI: POST /quality (template fields)
        alt No answer
            SV->>SV: Challenge.MarkPendingReview()
        else Level is low_effort
            AI-->>SV: Score, level, reasons
            SV->>SV: Challenge.Block(score, reasons)
        else Passes (ok or warning)
            AI-->>SV: Score, level, reasons
            SV->>SV: Challenge.Open(score, reasons)
        end
    end
    SV->>DB: Add Challenge with ChallengeCategories and ChallengeSkills, and SaveChanges
    DB-->>SV: Saved
    SV-->>A: Challenge with status and reasons
    A-->>C: 201 Created (Open, Blocked or PendingReview)
    C-->>P: Show challenge, or the reasons it is blocked
```

---

## 4. Student Creates a Team and Adds a Member

`Team` is the aggregate root. Its constructor adds the creator as `Leader`, and members are added only through `Team.AddMember`. Only the team leader can add or remove members, which `TeamService` checks before calling the aggregate. Removing a member follows the same steps with `Team.RemoveMember`.

```mermaid
sequenceDiagram
    actor L as Student (Leader)
    participant C as Client
    participant A as API
    participant SV as TeamService
    participant T as Team (aggregate)
    participant DB as DbContext

    L->>C: Enter team name
    C->>A: POST /api/teams
    A->>SV: CreateTeam(leaderEmail, name)
    SV->>T: new Team(name, leaderEmail)
    T->>T: Add leader as first TeamMember
    SV->>DB: Add Team and SaveChanges
    DB-->>SV: Saved
    SV-->>A: Team
    A-->>C: 201 Created

    L->>C: Add member by email
    C->>A: POST /api/teams/{id}/members
    A->>SV: AddMember(teamId, callerEmail, memberEmail)
    SV->>DB: Load Team with Members
    DB-->>SV: Team
    alt Caller is not the team leader (CreatedByEmail)
        SV-->>A: Forbidden
        A-->>C: 403 Forbidden
    else Caller is the leader
        SV->>DB: Find student by Email
        DB-->>SV: Student or null
        alt Student not found
            SV-->>A: Not found
            A-->>C: 404 Not Found
        else Student exists
            SV->>T: AddMember(memberEmail)
            alt Already a member
                T-->>SV: Throws InvalidOperationException
                SV-->>A: Conflict
                A-->>C: 409 Conflict
            else New member
                T-->>SV: Member added
                SV->>DB: SaveChanges
                DB-->>SV: Saved
                A-->>C: 200 OK
            end
        end
    end
```

---

## 5. Team Submits a Solution

Only a member of the team can submit for it. The challenge must be open, before its deadline, and visible to the student: a `University` challenge is visible only to students of its partner university.

```mermaid
sequenceDiagram
    actor M as Student (Team Member)
    participant C as Client
    participant A as API
    participant SV as SubmissionService
    participant DB as DbContext

    M->>C: Enter solution URL
    C->>A: POST /api/challenges/{challengeId}/submissions
    A->>SV: Submit(challengeId, teamId, solutionUrl, studentEmail)
    SV->>DB: Load Team with Members
    DB-->>SV: Team
    alt Student is not a member of the team
        SV-->>A: Forbidden
        A-->>C: 403 Forbidden
    else Student is a member
        SV->>DB: Load Challenge and Student
        DB-->>SV: Challenge, Student
        alt Challenge is not visible to the student
            SV-->>A: Not found
            A-->>C: 404 Not Found
        else Challenge is not Open or Deadline has passed
            SV-->>A: Challenge closed
            A-->>C: 400 Bad Request
        else Challenge is open
            SV->>SV: Create Submission with status Submitted
            SV->>DB: Add Submission and SaveChanges
            DB-->>SV: Saved
            SV-->>A: Submission
            A-->>C: 201 Created
        end
    end
    C-->>M: Show submission status
```

---

## 6. Evaluation, Rejection and Selecting a Winner

Only evaluators of the organization that posted the challenge can do these steps. A submission moves from `Submitted` to `UnderReview` when an evaluator starts reviewing it, then to `Evaluated` once it is scored. An evaluator can reject a submission at any point of the review, with optional feedback for the team. Selecting a winner requires **at least one reward**. The submission is marked `Winner`, the challenge is marked completed by that team (`CompletedByTeamId`), the rewards are created with the evaluator who granted them, and the challenge's other submissions are marked `Rejected`, with optional feedback each. These steps run in one database transaction. Feedback on a rejected submission can also be added or changed later.

```mermaid
sequenceDiagram
    actor E as Evaluator
    participant C as Client
    participant A as API
    participant SV as EvaluationService
    participant DB as DbContext

    E->>C: Open a submission for review
    C->>A: POST /api/submissions/{id}/review
    A->>SV: StartReview(submissionId, evaluatorId)
    SV->>DB: Load Submission with Challenge and Evaluator
    DB-->>SV: Submission, Challenge, Evaluator
    alt Evaluator is not from the posting organization
        SV-->>A: Forbidden
        A-->>C: 403 Forbidden
    else Status is not Submitted
        SV-->>A: Conflict
        A-->>C: 409 Conflict
    else Allowed
        SV->>SV: Submission.StartReview()
        SV->>DB: SaveChanges
        DB-->>SV: Saved
        A-->>C: 200 OK
    end

    E->>C: Enter score and feedback
    C->>A: POST /api/submissions/{id}/evaluations
    A->>SV: Evaluate(submissionId, evaluatorId, score, feedback)
    SV->>DB: Load Submission with Challenge
    DB-->>SV: Submission
    alt Evaluator is not from the posting organization
        SV-->>A: Forbidden
        A-->>C: 403 Forbidden
    else Status is not UnderReview or Evaluated
        SV-->>A: Conflict
        A-->>C: 409 Conflict
    else Allowed
        SV->>SV: Create Evaluation, Submission.MarkEvaluated()
        SV->>DB: Add Evaluation and SaveChanges
        DB-->>SV: Saved
        A-->>C: 201 Created
    end

    E->>C: Reject a submission with optional feedback
    C->>A: POST /api/submissions/{id}/reject
    A->>SV: Reject(submissionId, evaluatorId, feedback)
    SV->>DB: Load Submission with Challenge
    DB-->>SV: Submission
    alt Evaluator is not from the posting organization
        SV-->>A: Forbidden
        A-->>C: 403 Forbidden
    else Submission is already Winner or Rejected
        SV-->>A: Conflict
        A-->>C: 409 Conflict
    else Allowed
        SV->>SV: Submission.Reject(feedback)
        SV->>DB: SaveChanges
        DB-->>SV: Saved
        A-->>C: 200 OK
    end

    E->>C: Select as winner, enter rewards and optional feedback for the others
    C->>A: POST /api/submissions/{id}/winner
    A->>SV: SelectWinner(submissionId, evaluatorId, rewards, feedbackPerSubmission)
    alt No reward in the request
        SV-->>A: At least one reward is required
        A-->>C: 400 Bad Request
    else One or more rewards
        SV->>DB: Begin transaction
        SV->>DB: Load Submission with Challenge and its other Submissions
        DB-->>SV: Submission, Challenge, other Submissions
        alt Evaluator is not from the posting organization
            SV->>DB: Roll back
            SV-->>A: Forbidden
            A-->>C: 403 Forbidden
        else Submission is not Evaluated or Challenge already has CompletedByTeamId
            SV->>DB: Roll back
            SV-->>A: Conflict
            A-->>C: 409 Conflict
        else Allowed
            SV->>SV: Submission.MarkWinner()
            SV->>SV: Challenge.MarkCompleted(submission.TeamId)
            SV->>SV: Create each Reward with GrantedByEvaluatorId
            SV->>SV: Reject(feedback) every other submission not already Rejected
            SV->>DB: SaveChanges and commit
            DB-->>SV: Committed
            SV-->>A: Winner selected
            A-->>C: 200 OK
        end
    end
    C-->>E: Show result
```

---

## 7. Company Sends a Job Offer

A company's representative or evaluator sends the offer. It can be attached to a win (`RewardId` and `SubmissionId`) or sent on its own, to one student, several, or a whole team. Each recipient answers separately. A representative of the company or an Admin can withdraw the offer.

```mermaid
sequenceDiagram
    actor E as Company Representative or Evaluator
    participant C as Client
    participant A as API
    participant SV as JobOfferService
    participant DB as DbContext
    actor S as Student
    actor R as Representative or Admin

    E->>C: Choose recipients and position title
    C->>A: POST /api/job-offers
    A->>A: Check role is Representative or Evaluator
    A->>SV: SendOffer(senderEmail, title, recipientEmails, rewardId, submissionId)
    SV->>DB: Load sender profile with Organization
    DB-->>SV: Representative or Evaluator, Organization
    alt Organization is not a Company
        SV-->>A: Forbidden
        A-->>C: 403 Forbidden
    else No recipients
        SV-->>A: Validation error
        A-->>C: 400 Bad Request
    else Company representative or evaluator
        opt Offer is attached to a win
            SV->>DB: Load Reward with Submission and Challenge
            DB-->>SV: Reward, Submission, Challenge
            opt Reward does not belong to the submission, or challenge not posted by this company
                SV-->>A: Validation error
                A-->>C: 400 Bad Request
            end
        end
        SV->>DB: Find students by recipient emails
        DB-->>SV: Students
        alt A recipient is not found
            SV-->>A: Not found
            A-->>C: 404 Not Found
        else All recipients exist
            SV->>SV: Create JobOffer (SentByEmail) and one JobOfferRecipient per student (Pending)
            SV->>DB: Add JobOffer and SaveChanges
            DB-->>SV: Saved
            A-->>C: 201 Created
        end
    end

    S->>C: Open offers
    C->>A: GET /api/job-offers
    A->>SV: GetOffers(studentEmail)
    SV->>DB: Query JobOfferRecipients by StudentEmail with JobOffer
    DB-->>SV: Offers
    A-->>C: 200 OK with offers

    S->>C: Accept or decline
    C->>A: PUT /api/job-offers/{id}/response
    A->>SV: Respond(offerId, studentEmail, accept)
    SV->>DB: Load JobOfferRecipient
    DB-->>SV: Recipient
    alt Status is not Pending
        SV-->>A: Conflict
        A-->>C: 409 Conflict
    else Pending
        SV->>SV: Recipient.Accept() or Decline()
        SV->>DB: SaveChanges
        DB-->>SV: Saved
        A-->>C: 200 OK
    end

    R->>C: Withdraw offer
    C->>A: POST /api/job-offers/{id}/withdraw
    A->>SV: Withdraw(offerId, callerEmail)
    SV->>DB: Load JobOffer with Recipients
    DB-->>SV: JobOffer
    alt Caller is not a representative of the company and not an Admin
        SV-->>A: Forbidden
        A-->>C: 403 Forbidden
    else Allowed
        SV->>SV: JobOffer.Withdraw() sets every Pending recipient to Withdrawn
        SV->>DB: SaveChanges
        DB-->>SV: Saved
        A-->>C: 200 OK
    end
```

---

## 8. AI Challenge Recommendation

The backend sends the student's profile and the categories of the challenges the student has contributed to through team submissions, so the AI service can recommend more of the same kind. A challenge with several categories can match students of any of those majors. The backend then loads the ranked challenges and keeps only those the student is allowed to see. If the AI service is unavailable, the backend falls back to a plain list of open challenges visible to the student. Only running challenges are candidates: `Open`, deadline not passed (D40).

```mermaid
sequenceDiagram
    actor S as Student
    participant C as Client
    participant A as API
    participant SV as RecommendationService
    participant AI as AI Service
    participant DB as DbContext

    S->>C: Open recommended challenges
    C->>A: GET /api/challenges/recommended
    A->>SV: GetRecommendations(studentEmail)
    SV->>DB: Load student profile, skills, and categories of past team submissions
    DB-->>SV: Profile data
    SV->>AI: POST /recommend (profile and contributed categories)
    alt AI service responds
        AI-->>SV: Ranked challenge ids
        SV->>DB: Load Open challenges by id that are visible to the student
        DB-->>SV: Challenges
    else AI service unavailable
        SV->>DB: Load Open challenges visible to the student
        DB-->>SV: Challenges
    end
    SV-->>A: Challenge list
    A-->>C: 200 OK
    C-->>S: Show recommendations
```

---

## 9. Student Application with ID Proof (Non-Partner University)

This route is **only** for applicants whose university is not a partner. If the email domain matches a partner university, the route is refused and the applicant is sent to flow 1. No account exists until an Admin approves: the application holds the applicant's data. The applicant picks the university from the list or types a new one, which is created only on approval. The AI service only adds a suspicious flag. The applicant sees the result by logging in with the email and password used to apply (flow 2). A rejected applicant applies again with new proof through the same endpoint, which adds a new `StudentVerifications` row.

```mermaid
sequenceDiagram
    actor S as Applicant
    participant C as Client
    participant A as API
    participant SV as VerificationService
    participant ST as Storage
    participant AI as AI Service
    participant DB as DbContext
    actor AD as Admin

    S->>C: Fill in form, pick or type university, upload student ID
    C->>A: POST /api/verifications
    A->>SV: Apply(request, proofFile)
    SV->>SV: Normalize email
    SV->>DB: Find partner university with this EmailDomain
    DB-->>SV: Organization or null
    alt Email domain matches a partner university
        SV-->>A: Use email registration instead
        A-->>C: 400 Bad Request
    else No partner match
        SV->>DB: Find account or Pending application by Email
        DB-->>SV: null or existing
        alt Email already has an account or a Pending application
            SV-->>A: Conflict
            A-->>C: 409 Conflict
        else Email is free
            opt University picked from the list is a partner
                SV-->>A: Use email registration instead
                A-->>C: 400 Bad Request
            end
            SV->>ST: Save image in private file storage
            ST-->>SV: ProofReference (object key)
            SV->>AI: POST /verify-id (image)
            alt AI service responds
                AI-->>SV: Suspicious flag, score, reasons
            else AI service unavailable
                SV->>SV: Leave AI fields empty
            end
            SV->>SV: Hash password
            SV->>SV: Create StudentVerification (StudentIdProof, Pending) with applicant data
            SV->>DB: Add and SaveChanges
            DB-->>SV: Saved
            A-->>C: 201 Created (application pending)
        end
    end

    AD->>C: Open pending applications
    C->>A: GET /api/verifications?status=Pending
    A->>SV: GetPending()
    SV->>DB: Query StudentVerifications with Status Pending
    DB-->>SV: Applications with AI flags
    A-->>C: 200 OK

    AD->>C: Approve or reject, with a note
    C->>A: PUT /api/verifications/{id}/review
    A->>SV: Review(id, adminId, approve, note)
    SV->>DB: Begin transaction
    SV->>DB: Load StudentVerification
    DB-->>SV: Application
    alt Status is not Pending
        SV->>DB: Roll back
        SV-->>A: Conflict
        A-->>C: 409 Conflict
    else Approve
        opt NewUniversityName is set
            SV->>SV: Create Organization (University, IsPartner false)
        end
        SV->>SV: Create Account (Role Student, PasswordHash from application) and Student
        SV->>SV: Application.Approve(adminId, organizationId)
        SV->>DB: SaveChanges and commit
        DB-->>SV: Committed
        A-->>C: 200 OK
    else Reject
        SV->>SV: Application.Reject(adminId, note)
        SV->>DB: SaveChanges and commit
        DB-->>SV: Committed
        A-->>C: 200 OK
    end

    Note over SV,ST: A scheduled job deletes ID images a set number of days after the decision, clears a rejected application's PasswordHash, and sets ProofDeletedAt.
```

---

## 10. Editing a Challenge: Re-check, Admin Unblock and Manual Check

Every content edit runs the template rules and the low-effort check again; a rule failure blocks the challenge even when the AI service is down. A failing check blocks the challenge (hidden from students, never deleted), and a passing check opens it. If the AI service is unavailable (for example during a mass failure), the edit is saved in `PendingReview`, hidden from students, so an unchecked version never goes live. Admins then check pending challenges by hand. An Admin can also unblock a blocked challenge directly. The posting organization can close a challenge to new submissions; a closed challenge can no longer be edited.

```mermaid
sequenceDiagram
    actor P as Representative or Evaluator
    actor AD as Admin
    participant C as Client
    participant A as API
    participant SV as ChallengeService
    participant AI as AI Service
    participant DB as DbContext

    P->>C: Edit the challenge
    C->>A: PUT /api/challenges/{id}
    A->>SV: UpdateChallenge(id, editorEmail, request)
    SV->>DB: Load Challenge and editor profile
    DB-->>SV: Challenge, Representative or Evaluator
    alt Editor is not from the posting organization
        SV-->>A: Forbidden
        A-->>C: 403 Forbidden
    else Challenge is Closed or Archived
        SV-->>A: Conflict
        A-->>C: 409 Conflict
    else Allowed
        SV->>SV: Apply edits and required skills
        SV->>SV: Run template rules (as in flow 3)
        SV->>AI: POST /classify and POST /quality (edited template fields)
        alt Template rules fail
            SV->>SV: Challenge.Block(0, rule reasons)
        else AI service unavailable
            SV->>SV: Challenge.MarkPendingReview()
        else AI service responds
            AI-->>SV: Categories, score, level, reasons
            SV->>SV: Replace categories if the classifier is sure, otherwise keep them
            alt Low-effort
                SV->>SV: Challenge.Block(score, reasons)
            else Passes
                SV->>SV: Challenge.Open(score, reasons)
            end
        end
        SV->>DB: SaveChanges
        DB-->>SV: Saved
        A-->>C: 200 OK with status and reasons
    end

    P->>C: Close the challenge
    C->>A: POST /api/challenges/{id}/close
    A->>SV: Close(id, editorEmail)
    alt Not the posting organization, or already Closed or Archived
        A-->>C: 403 Forbidden or 409 Conflict
    else Allowed
        SV->>SV: Challenge.Close()
        SV->>DB: SaveChanges
        A-->>C: 200 OK
    end

    AD->>C: Unblock challenge
    C->>A: POST /api/challenges/{id}/unblock
    A->>A: Check role is Admin
    A->>SV: Unblock(id, adminId)
    SV->>DB: Load Challenge
    DB-->>SV: Challenge
    alt Status is not Blocked
        SV-->>A: Conflict
        A-->>C: 409 Conflict
    else Blocked
        SV->>SV: Challenge.Unblock(adminId)
        SV->>DB: SaveChanges
        DB-->>SV: Saved
        A-->>C: 200 OK
    end

    AD->>C: Open challenges waiting for a manual check
    C->>A: GET /api/challenges?status=PendingReview
    A->>SV: GetPendingReview()
    SV->>DB: Query Challenges with Status PendingReview
    DB-->>SV: Challenges
    A-->>C: 200 OK

    AD->>C: Open or block, with reasons
    C->>A: PUT /api/challenges/{id}/manual-review
    A->>A: Check role is Admin
    A->>SV: ManualReview(id, adminId, approve, reasons)
    SV->>DB: Load Challenge
    DB-->>SV: Challenge
    alt Status is not PendingReview
        SV-->>A: Conflict
        A-->>C: 409 Conflict
    else Approve
        SV->>SV: Challenge.OpenByAdmin(adminId)
        SV->>DB: SaveChanges
        DB-->>SV: Saved
        A-->>C: 200 OK
    else Block
        SV->>SV: Challenge.BlockByAdmin(adminId, reasons)
        SV->>DB: SaveChanges
        DB-->>SV: Saved
        A-->>C: 200 OK
    end
```

---

## 11. Support Thread Between a Representative and Staff

A representative or an Admin opens a thread, and both sides exchange messages in it in real time. Both clients connect to the SignalR hub and join the thread's group; every saved message is pushed to the group at once. A client that was offline loads the stored messages when it opens the thread. A university representative also uses a thread to report a student.

```mermaid
sequenceDiagram
    actor R as Representative
    actor AD as Admin
    participant C as Client
    participant A as API
    participant SV as SupportService
    participant H as Hub
    participant DB as DbContext

    R->>C: Write subject and first message
    C->>A: POST /api/support/threads
    A->>SV: OpenThread(openerEmail, representativeId, subject, body)
    alt Caller is a representative opening for someone else
        SV-->>A: Forbidden
        A-->>C: 403 Forbidden
    else Allowed
        SV->>SV: Create SupportThread (Open) and first SupportMessage
        SV->>DB: Add and SaveChanges
        DB-->>SV: Saved
        A-->>C: 201 Created
    end

    AD->>C: Take the thread
    C->>A: PUT /api/support/threads/{id}/assign
    A->>SV: Assign(threadId, adminId)
    SV->>DB: Set AssignedAdminId and SaveChanges
    DB-->>SV: Saved
    A-->>C: 200 OK

    R->>H: Connect and join thread group (authenticated)
    AD->>H: Connect and join thread group (authenticated)
    H->>SV: Check each caller is the thread's representative or an Admin

    AD->>H: SendMessage(threadId, body)
    H->>SV: AddMessage(threadId, senderEmail, body)
    SV->>DB: Load SupportThread
    DB-->>SV: Thread
    alt Sender is not the thread's representative and not an Admin
        SV-->>H: Forbidden
        H-->>AD: Error
    else Thread is Closed
        SV-->>H: Conflict
        H-->>AD: Error
    else Allowed
        SV->>DB: Add SupportMessage and SaveChanges
        DB-->>SV: Saved
        SV->>H: Push message to the thread group
        H-->>R: New message
        H-->>AD: New message
    end

    AD->>C: Close the thread
    C->>A: PUT /api/support/threads/{id}/close
    A->>SV: Close(threadId, adminId)
    SV->>SV: SupportThread.Close()
    SV->>DB: SaveChanges
    DB-->>SV: Saved
    SV->>H: Push "thread closed" to the group
    A-->>C: 200 OK
```

---

## 12. Refreshing a Session, Logging Out and Disabled Accounts

The access token lasts a few minutes (`Jwt:AccessTokenMinutes`). The client then swaps its refresh token for a new pair. Each refresh token works once: the used token is revoked and linked to the one that replaced it. If a replaced token is presented again, it may have been stolen, so every token of the account is revoked and the user must log in again. Every authenticated request also checks `Accounts.IsActive`, so an account disabled by an Admin is locked out at once.

```mermaid
sequenceDiagram
    actor U as User
    actor AD as Admin
    participant C as Client
    participant A as API
    participant SV as AuthService
    participant ST as StaffService
    participant DB as DbContext

    Note over C,A: Every authenticated request
    C->>A: Request with access token
    A->>A: Validate signature, issuer, audience and expiry
    A->>DB: Is Accounts.IsActive true for the token's email?
    alt Token invalid or expired, or account disabled
        A-->>C: 401 Unauthorized
    else Valid and active
        A-->>C: Handle the request
    end

    Note over C,A: Refresh
    C->>A: POST /api/auth/refresh with refresh token
    A->>SV: Refresh(token)
    SV->>SV: Hash the token (SHA-256)
    SV->>DB: Find RefreshToken by TokenHash, with its Account
    DB-->>SV: Token or null
    alt Not found, or expired
        A-->>C: 401 Unauthorized
    else Already revoked and replaced (reuse)
        SV->>DB: Revoke every active token of the account and SaveChanges
        A-->>C: 401 Unauthorized
    else Account is disabled
        SV->>DB: Revoke every active token of the account and SaveChanges
        A-->>C: 403 Forbidden
    else Active token, active account
        SV->>SV: Create new access token and refresh token
        SV->>SV: Revoke the used token, linked to the new one
        SV->>DB: Add new RefreshToken and SaveChanges
        A-->>C: 200 OK with both tokens
    end

    Note over C,A: Logout
    U->>C: Log out
    C->>A: POST /api/auth/logout with refresh token
    A->>SV: Logout(token)
    SV->>DB: Revoke the token if found and SaveChanges
    A-->>C: 204 No Content
    C->>C: Forget both tokens

    Note over AD,A: Admin disables an account
    AD->>A: POST /api/admin/accounts/{email}/disable
    A->>ST: SetActive(email, false)
    alt Admin's own account
        A-->>AD: 400 Bad Request
    else Account not found
        A-->>AD: 404 Not Found
    else Account found
        ST->>DB: Set IsActive false, revoke all its refresh tokens, SaveChanges
        A-->>AD: 200 OK
    end
```

---

## Flow Summary

| # | Flow | Main actor | Entities touched |
| :--- | :--- | :--- | :--- |
| 1 | Student registration (partner university) | Student | `Account`, `Student`, `StudentVerification`, `Organization` |
| 2 | Login (and application status for applicants) | All roles, applicants | `Account`, `StudentVerification`, `RefreshToken` |
| 3 | Post a challenge | Representative or evaluator, AI service | `Challenge`, `ChallengeCategory`, `ChallengeSkill`, `Organization` |
| 4 | Create a team and add a member | Student (leader) | `Team`, `TeamMember`, `Student` |
| 5 | Submit a solution | Student | `Submission`, `Team`, `Challenge` |
| 6 | Review, evaluate, reject and select a winner | Evaluator | `Evaluation`, `Submission`, `Challenge`, `Reward` |
| 7 | Send, answer and withdraw a job offer | Company representative or evaluator, student, Admin | `JobOffer`, `JobOfferRecipient`, `Reward`, `Student` |
| 8 | AI challenge recommendation | Student, AI service | `Challenge`, `ChallengeCategory`, `Student` |
| 9 | Student application with ID proof | Applicant, Admin, AI service | `StudentVerification`, `Account`, `Student`, `Organization` |
| 10 | Edit or close a challenge, with re-check, Admin unblock and manual check | Representative or evaluator, Admin, AI service | `Challenge`, `ChallengeCategory` |
| 11 | Real-time support thread | Representative, Admin | `SupportThread`, `SupportMessage` |
| 12 | Refresh a session, log out, disable an account | All roles, Admin | `RefreshToken`, `Account` |
