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

## 4. Student Creates a Team and Invites a Member

A team is formed for one challenge (D46). `Team` is the aggregate root. Its constructor takes the challenge and adds the creator as `Leader`. A student is in at most one team per challenge, and joins only by accepting the leader's invitation (D42): `Team.Invite` creates a `Pending` `TeamInvitation`, and `Team.AcceptInvitation` closes it and adds the member. Only the team leader invites, cancels invitations, renames the team and removes members, which `TeamService` checks before calling the aggregate; any other member can leave. Members change only while the team is `Forming`: they are fixed once it submits, and the team is closed after the result or a missed deadline (D46). Removing a member and leaving follow the same stage check with `Team.RemoveMember`. The leader can ask to represent the university, and a representative of that university decides (D47).

```mermaid
sequenceDiagram
    actor L as Student (Leader)
    actor I as Student (Invited)
    actor R as University Representative
    participant C as Client
    participant A as API
    participant SV as TeamService
    participant T as Team (aggregate)
    participant DB as DbContext

    L->>C: Open a challenge, enter team name
    C->>A: POST /api/challenges/{challengeId}/teams
    A->>SV: Create(leader, challengeId, name)
    alt Challenge not browsable by the student (not running, or not for their university)
        A-->>C: 404 Not Found
    else Student already in a team for this challenge
        A-->>C: 409 Conflict
    else
        SV->>T: new Team(name, leaderEmail, challengeId)
        T->>T: Add leader as first TeamMember
        SV->>DB: Add Team and SaveChanges
        Note over SV,DB: The unique index (ChallengeId, StudentEmail) turns a racing duplicate into 409
        A-->>C: 201 Created (stage Forming)
    end

    L->>C: Invite a student by email
    C->>A: POST /api/teams/{id}/invitations
    A->>SV: Invite(teamId, leader, email)
    SV->>DB: Load Team with Members and pending Invitations
    alt Caller is not the team leader (CreatedByEmail)
        A-->>C: 403 Forbidden
    else Team is not Forming (submitted, finished or missed)
        A-->>C: 409 Conflict
    else Student not found
        A-->>C: 404 Not Found
    else Already a member, already invited, or in another team for this challenge
        A-->>C: 409 Conflict
    else Not eligible: University challenge or represented university, or team full (pending invitations count)
        A-->>C: 400 Bad Request
    else
        SV->>T: Invite(email)
        T-->>SV: TeamInvitation (Pending)
        SV->>DB: SaveChanges
        A-->>C: 201 Created
    end

    I->>C: Open my invitations
    C->>A: GET /api/invitations
    A-->>C: Pending invitations, each with its challenge
    I->>C: Accept
    C->>A: POST /api/invitations/{id}/accept
    A->>SV: Accept(invitationId, student)
    alt Not this student's invitation
        A-->>C: 404 Not Found
    else Invitation no longer Pending, team not Forming, or already in a team for this challenge
        A-->>C: 409 Conflict
    else Not eligible or team full (checked again)
        A-->>C: 400 Bad Request
    else
        SV->>T: AcceptInvitation(invitation)
        T->>T: Invitation Accepted, AddMember(email)
        SV->>DB: SaveChanges
        A-->>C: 200 OK (team)
    end
    Note over I,A: Declining (POST /api/invitations/{id}/decline) and the leader cancelling<br/>(DELETE /api/teams/{id}/invitations/{invitationId}) close a Pending invitation the same way.

    L->>C: Ask to represent my university
    C->>A: POST /api/teams/{id}/representation
    A->>SV: RequestRepresentation(teamId, leader)
    alt Not the leader
        A-->>C: 403 Forbidden
    else Team not Forming, or a request is already pending or approved
        A-->>C: 409 Conflict
    else A member, or a pending invitee, is from another university
        A-->>C: 400 Bad Request (names them)
    else
        SV->>T: RequestRepresentation(leader's universityId)
        SV->>DB: SaveChanges
        A-->>C: 200 OK (representation Pending)
    end

    R->>C: Open representation requests
    C->>A: GET /api/representation-requests
    A-->>C: Pending requests for the representative's university
    R->>C: Approve (or decline)
    C->>A: POST /api/teams/{id}/representation/approve
    A->>SV: DecideRepresentation(teamId, representative, approve)
    alt Team did not ask to represent this representative's university
        A-->>C: 404 Not Found
    else Request already decided, or the team is closed
        A-->>C: 409 Conflict
    else
        SV->>T: ApproveRepresentation(representativeEmail)
        SV->>DB: SaveChanges
        A-->>C: 200 OK (Approved, decided by and when)
    end
    Note over L,R: While a request is pending or approved, students from other universities cannot join.<br/>The leader can withdraw it while forming (DELETE /api/teams/{id}/representation) and ask again after a decline.
```

---

## 5. Team Submits a Solution

Only a member of the team can submit for it, and only to the challenge the team was formed for, while that challenge is `Open` and before its deadline. A team submits once and can replace its solution link until the deadline, while the submission is still `Submitted` (D43). The team size must fit the challenge's optional limits, and for a `University` challenge every member must be a student of its university (D44). Submitting records the team's members with the submission and cancels its pending invitations; the members stay fixed until the result (D46).

```mermaid
sequenceDiagram
    actor M as Student (Team Member)
    participant C as Client
    participant A as API
    participant SV as SubmissionService
    participant S as Submission
    participant DB as DbContext

    M->>C: Enter solution URL for my team
    C->>A: POST /api/challenges/{challengeId}/submissions
    A->>SV: Submit(challengeId, teamId, solutionUrl, student)
    SV->>DB: Load Team with Members and pending Invitations
    alt Team not found, or student is not a member
        A-->>C: 404 Not Found
    else Team was formed for another challenge
        A-->>C: 400 Bad Request
    else Challenge is not Open or Deadline has passed
        A-->>C: 400 Bad Request
    else Link is not a full http or https address
        A-->>C: 400 Bad Request
    else Team already submitted
        A-->>C: 409 Conflict
    else Team size outside the challenge's limits, or a member is not eligible
        A-->>C: 400 Bad Request (names the members)
    else
        SV->>S: Submission.For(team, url)
        S->>S: Status Submitted, record each member and role (SubmissionMembers)
        SV->>SV: team.CancelPendingInvitations()
        SV->>DB: Add Submission and SaveChanges
        Note over SV,DB: The unique index on TeamId turns a racing duplicate into 409
        A-->>C: 201 Created (with the recorded members)
    end

    M->>C: Replace the solution link
    C->>A: PUT /api/submissions/{id}
    A->>SV: Update(id, solutionUrl, student)
    alt Student is not recorded in the submission
        A-->>C: 404 Not Found
    else Review has started (status is not Submitted)
        A-->>C: 409 Conflict
    else Challenge closed or deadline passed
        A-->>C: 400 Bad Request
    else
        SV->>DB: Submission.UpdateSolution(url), SaveChanges
        A-->>C: 200 OK
    end
    C-->>M: Show submission status
```

The student's profile lists every submission they were recorded in, won or not, through `GET /api/submissions/mine` (D40, D46); later changes to a team never remove that history. The posting organization and Admins list a challenge's submissions with `GET /api/challenges/{challengeId}/submissions`; recorded members, the posting organization and Admins can open one with `GET /api/submissions/{id}`. After the result the team is `Finished` and closed; its students go on to other challenges in new teams, together or apart.

---

## 6. Evaluation, Rejection and Selecting a Winner

Only evaluators of the organization that posted the challenge can do these steps, and only once the **review window** is open: the deadline has passed, or the challenge was closed early (D48). A submission moves from `Submitted` to `UnderReview` when an evaluator starts reviewing it, then to `Evaluated` once it has at least one evaluation.

- **Evaluations.** Each evaluator writes at most one evaluation per submission: one overall score from 0 to 100 and two required texts, "What worked well" and "What to improve". The author can change it until the submission has its result.
- **Who sees what.** The posting organization and Admins see every evaluation and each submission's score summary (count and average). Students see only their own team's feedback texts, without scores and only once the result is out. They never see rankings or other teams' evaluations.
- **Rejecting.** `Rejected` is only for invalid submissions (off-topic, broken link, rule breach), with optional feedback that can be changed later.
- **Selecting a winner.** This needs **at least one reward**, each with a description. Every other submission of the challenge must already be `Evaluated` or `Rejected`. In one transaction, holding a row lock on the challenge:
  - the submission is marked `Winner`;
  - the challenge is marked completed by that team (`CompletedByTeamId`, checked by a composite foreign key so the team belongs to the challenge);
  - the rewards are created with the evaluator who granted them;
  - every other `Evaluated` submission becomes `NotSelected`;
  - an `Open` challenge is closed.

`Winner` and `NotSelected` submissions count as participation on their recorded members' profiles (D49).

```mermaid
sequenceDiagram
    actor E as Evaluator
    participant C as Client
    participant A as API
    participant SV as EvaluationService
    participant DB as DbContext
    actor S as Student (recorded member)

    E->>C: Open a submission for review
    C->>A: POST /api/submissions/{id}/review
    A->>SV: StartReview(viewer, submissionId)
    SV->>DB: Load Submission with Challenge and evaluator profile
    DB-->>SV: Submission, Challenge, Evaluator
    alt Evaluator is not from the posting organization
        SV-->>A: Forbidden
        A-->>C: 403 Forbidden
    else Deadline not passed and challenge not closed
        SV-->>A: Review starts after the deadline
        A-->>C: 409 Conflict
    else Status is not Submitted
        SV-->>A: Conflict
        A-->>C: 409 Conflict
    else Allowed
        SV->>SV: Submission.StartReview()
        SV->>DB: SaveChanges
        DB-->>SV: Saved
        A-->>C: 200 OK
    end

    E->>C: Enter score (0-100), what worked well, what to improve
    C->>A: POST /api/submissions/{id}/evaluations
    A->>SV: Evaluate(viewer, submissionId, score, whatWorkedWell, whatToImprove)
    SV->>DB: Load Submission with Challenge
    DB-->>SV: Submission
    alt Evaluator not from the posting organization, or window not open
        SV-->>A: Forbidden or Conflict
        A-->>C: 403 or 409
    else Status is Submitted
        SV-->>A: Start the review first
        A-->>C: 409 Conflict
    else Submission already Winner, NotSelected or Rejected
        SV-->>A: Conflict
        A-->>C: 409 Conflict
    else This evaluator already evaluated it
        SV-->>A: Conflict (unique SubmissionId, EvaluatorId)
        A-->>C: 409 Conflict
    else Allowed
        SV->>SV: new Evaluation(...), Submission.MarkEvaluated()
        SV->>DB: Add Evaluation and SaveChanges
        DB-->>SV: Saved
        A-->>C: 201 Created
    end

    opt Change an evaluation before the result
        E->>C: Edit score or texts
        C->>A: PUT /api/evaluations/{evaluationId}
        A->>SV: UpdateEvaluation(viewer, evaluationId, ...)
        alt Not the author
            A-->>C: 403 Forbidden
        else Submission already has its result
            A-->>C: 409 Conflict
        else Allowed
            SV->>SV: Evaluation.Update(...) sets UpdatedAt
            SV->>DB: SaveChanges
            A-->>C: 200 OK
        end
    end

    E->>C: Reject an invalid submission with optional feedback
    C->>A: POST /api/submissions/{id}/reject
    A->>SV: Reject(viewer, submissionId, feedback)
    SV->>DB: Load Submission with Challenge
    DB-->>SV: Submission
    alt Evaluator not from the posting organization, or window not open
        SV-->>A: Forbidden or Conflict
        A-->>C: 403 or 409
    else Submission already Winner, NotSelected or Rejected
        SV-->>A: Conflict
        A-->>C: 409 Conflict
    else Allowed
        SV->>SV: Submission.Reject(feedback)
        SV->>DB: SaveChanges
        DB-->>SV: Saved
        A-->>C: 200 OK
    end
    Note over E,A: PUT /api/submissions/{id}/rejection-feedback changes the feedback later

    E->>C: Select as winner and enter rewards (type, description, amount)
    C->>A: POST /api/submissions/{id}/winner
    A->>SV: SelectWinner(viewer, submissionId, rewards)
    alt No reward, a reward without description, or a wrong amount
        SV-->>A: Validation error
        A-->>C: 400 Bad Request
    else Rewards are valid
        SV->>DB: Begin transaction
        SV->>DB: SELECT challenge FOR UPDATE (row lock)
        SV->>DB: Load Submission and the challenge's other Submissions
        DB-->>SV: Submission, Challenge, other Submissions
        alt Evaluator not from the posting organization, or window not open
            SV->>DB: Roll back
            SV-->>A: Forbidden or Conflict
            A-->>C: 403 or 409
        else Challenge already has CompletedByTeamId
            SV->>DB: Roll back
            A-->>C: 409 Conflict
        else Submission is not Evaluated
            SV->>DB: Roll back
            A-->>C: 409 Conflict
        else Another submission is still Submitted or UnderReview
            SV->>DB: Roll back
            SV-->>A: Conflict naming those submissions
            A-->>C: 409 Conflict
        else Allowed
            SV->>SV: Submission.MarkWinner()
            SV->>SV: Challenge.MarkCompleted(submission.TeamId)
            SV->>SV: Create each Reward with GrantedByEvaluatorId
            SV->>SV: MarkNotSelected() every other Evaluated submission
            SV->>SV: Close the challenge if it is still Open
            SV->>DB: SaveChanges and commit
            DB-->>SV: Committed
            SV-->>A: Winner, NotSelected count, challenge status
            A-->>C: 200 OK
        end
    end
    C-->>E: Show result

    S->>C: Open my team's feedback
    C->>A: GET /api/submissions/{id}/feedback
    A->>SV: Feedback(student, submissionId)
    SV->>DB: Load Submission with SubmissionMembers and Evaluations
    alt Student is not a recorded member
        A-->>C: 404 Not Found
    else Result not out yet
        A-->>C: 200 OK, Available = false, no texts
    else Result is out
        A-->>C: 200 OK, status and feedback texts (no scores, no rankings)
    end
```

---

## 7. Company Sends a Job Offer

A company's representative or evaluator sends the offer. It can be sent on its own to one student or several, or attached to a win with both `SubmissionId` and `RewardId` (D51). An attached offer must use a reward of that submission, on one of the company's own challenges, and can go only to the submission's recorded members; the company chooses which of them receive it, from one member to the whole team. If an Admin later deletes the reward, the offer and its answers are kept and it becomes an offer on its own (D52). Each recipient answers separately and sees only their own status. A representative of the company or an Admin can withdraw the offer, which affects only recipients who have not answered yet.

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
    A->>SV: Send(viewer, title, recipientEmails, submissionId, rewardId)
    SV->>DB: Load sender's Organization
    DB-->>SV: Organization
    alt Organization is not a Company
        SV-->>A: Forbidden
        A-->>C: 403 Forbidden
    else No title or no recipients, or only one of SubmissionId and RewardId
        SV-->>A: Validation error
        A-->>C: 400 Bad Request
    else Company representative or evaluator
        opt Offer is attached to a win
            SV->>DB: Load Reward with Submission and Challenge
            DB-->>SV: Reward, Submission, Challenge
            opt Reward is not on that submission, or challenge not posted by this company
                SV-->>A: Validation error
                A-->>C: 400 Bad Request
            end
        end
        SV->>DB: Find students by recipient emails
        DB-->>SV: Students
        alt A recipient is not a student
            SV-->>A: Not found, naming the emails
            A-->>C: 404 Not Found
        else Attached offer and a recipient is not a recorded member
            SV-->>A: Validation error, naming the emails
            A-->>C: 400 Bad Request
        else All recipients valid
            SV->>SV: Create JobOffer (SentByEmail) and one JobOfferRecipient per student (Pending)
            SV->>DB: Add JobOffer and SaveChanges
            DB-->>SV: Saved
            A-->>C: 201 Created
        end
    end

    S->>C: Open my offers
    C->>A: GET /api/job-offers/received
    A->>SV: ListReceived(student)
    SV->>DB: Query JobOfferRecipients by StudentEmail with JobOffer
    DB-->>SV: Offers
    A-->>C: 200 OK, each with my own status only

    S->>C: Accept or decline
    C->>A: PUT /api/job-offers/{id}/response
    A->>SV: Respond(student, offerId, accept)
    SV->>DB: Load JobOfferRecipient
    DB-->>SV: Recipient
    alt Student is not a recipient
        A-->>C: 404 Not Found
    else Status is not Pending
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
    A->>SV: Withdraw(viewer, offerId)
    SV->>DB: Load JobOffer with Recipients
    DB-->>SV: JobOffer
    alt Offer is from another company
        A-->>C: 404 Not Found
    else Caller is an evaluator
        SV-->>A: Forbidden
        A-->>C: 403 Forbidden
    else Every recipient has already answered
        SV-->>A: Conflict
        A-->>C: 409 Conflict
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

This route is **only** for applicants whose university is not a partner. If the email domain matches a partner university, or the applicant picks or types a partner university, the route is refused and the applicant is sent to flow 1. No account exists until an Admin approves: the application holds the applicant's data (D10). The applicant picks the university from the list or types a new one; a typed name that matches a listed university counts as picking it.

- **The image (D53):** a JPEG, PNG or WebP image of at most 5 MB, recognised by its content. It is stored under a random key in private file storage (D11).
- **University list:** the form searches `GET /api/universities?search=` as the applicant types; the list narrows to universities whose name contains every typed word. When nothing matches, the typed name is kept, as GitHub Education and Gemini student verification do.
- **Limits:** each applicant email may make 5 attempts per 15 minutes, refused ones included; a wider per-IP guard (30 per 15 minutes) stops floods without blocking students who share a campus network. More answer 429.
- **AI check:** a separate ID verification AI, not the text AI of the challenge flows, only adds a suspicious flag (`POST /verify-id`, D53). When it is unavailable the fields stay empty and the application still goes to an Admin.
- **The result:** the applicant sees it by logging in with the email and password used to apply (flow 2). A rejected applicant applies again with new proof through the same endpoint, which adds a new `StudentVerifications` row.
- **Admin review:** Admins list applications (pending ones oldest first), open one with the AI flag and the same email's other attempts, and view the ID image while it is kept. A rejection needs a note for the applicant. On approval the Admin may link a listed non-partner university instead of the one chosen or typed, so no duplicate is created.

```mermaid
sequenceDiagram
    actor S as Applicant
    participant C as Client
    participant A as API
    participant SV as VerificationService
    participant ST as Storage
    participant AI as ID Verification AI
    participant DB as DbContext
    actor AD as Admin

    S->>C: Type the university name
    C->>A: GET /api/universities?search=...
    A-->>C: 200 OK, matching universities (partners show their email domain)
    S->>C: Pick one, or keep the typed name; fill in the form and attach the student ID image
    C->>A: POST /api/verifications (multipart form)
    alt Too many applications from this IP address
        A-->>C: 429 Too Many Requests
    else Within the rate limit
        A->>SV: Apply(form)
        SV->>SV: Normalize email
        alt Too many attempts for this email
            SV-->>A: Too many requests
            A-->>C: 429 Too Many Requests
        end
        SV->>DB: Find partner university with this EmailDomain
        DB-->>SV: Organization or null
        alt Email domain matches a partner university
            SV-->>A: Use email registration instead
            A-->>C: 400 Bad Request
        else Both or neither of university and typed name, or a partner chosen or typed
            SV-->>A: Validation error
            A-->>C: 400 Bad Request
        else Picked university does not exist
            A-->>C: 404 Not Found
        else Email has an account or a Pending application
            SV-->>A: Conflict
            A-->>C: 409 Conflict
        else Image missing, over 5 MB, or not JPEG, PNG or WebP by content
            SV-->>A: Validation error
            A-->>C: 400 Bad Request
        else Valid
            SV->>ST: Save image under a random key
            ST-->>SV: ProofReference
            SV->>AI: POST /verify-id (multipart field "image")
            alt AI service responds
                AI-->>SV: suspicious, score, reasons
                SV->>SV: RecordAiCheck(...)
            else AI service unavailable
                SV->>SV: Leave AI fields empty
            end
            SV->>SV: Hash password, ApplyWithProof(...) (Pending)
            SV->>DB: Add and SaveChanges
            alt Unique index: a parallel Pending application
                SV->>ST: Delete the image
                A-->>C: 409 Conflict
            else Saved
                A-->>C: 201 Created (id, email, Pending)
            end
        end
    end

    AD->>C: Open pending applications
    C->>A: GET /api/verifications?status=Pending
    A->>SV: List(status, method)
    SV->>DB: Query StudentVerifications with University and ReviewedBy
    DB-->>SV: Applications with AI flags, oldest first
    A-->>C: 200 OK
    AD->>C: Open one application and its ID image
    C->>A: GET /api/verifications/{id}
    A-->>C: 200 OK (application and the email's other attempts)
    C->>A: GET /api/verifications/{id}/proof
    A->>SV: OpenProof(id)
    SV->>ST: Open file by ProofReference
    alt Image deleted after retention, or none
        A-->>C: 404 Not Found
    else Kept
        A-->>C: 200 OK (image, Cache-Control: no-store)
    end

    AD->>C: Approve (optionally linking a listed university) or reject with a note
    C->>A: PUT /api/verifications/{id}/review
    A->>SV: Review(viewer, id, approve, note, universityId)
    alt Reject without a note, or reject with a university
        A-->>C: 400 Bad Request
    else Request valid
        SV->>DB: Begin transaction
        SV->>DB: SELECT application FOR UPDATE (row lock)
        DB-->>SV: Application
        alt Status is not Pending
            SV->>DB: Roll back
            A-->>C: 409 Conflict
        else Reject
            SV->>SV: Application.Reject(adminId, note)
            SV->>DB: SaveChanges and commit
            A-->>C: 200 OK
        else Approve
            alt Email already has an account
                SV->>DB: Roll back
                A-->>C: 409 Conflict
            else Linked or chosen university is a partner (or not a university)
                SV->>DB: Roll back
                A-->>C: 400 or 404
            else Allowed
                opt No listed university: typed name not found in the list
                    SV->>SV: Create Organization (University, IsPartner false)
                end
                SV->>SV: Create Account (Role Student, PasswordHash from application) and Student
                SV->>SV: Application.Approve(adminId, universityId, note)
                SV->>DB: SaveChanges and commit
                DB-->>SV: Committed
                A-->>C: 200 OK
            end
        end
    end

    Note over SV,ST: ProofRetentionService runs at startup and daily: 30 days (configurable) after the decision it deletes the ID image, clears a rejected application's PasswordHash and sets ProofDeletedAt.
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
| 4 | Create a team for a challenge, invite and accept a member, ask to represent the university | Student (leader), Student (invited), university representative | `Team`, `TeamMember`, `TeamInvitation`, `Student`, `Challenge`, `Organization` |
| 5 | Submit or edit a solution | Student | `Submission`, `SubmissionMember`, `Team`, `TeamInvitation`, `Challenge` |
| 6 | Review after the deadline, evaluate (score and two feedback texts), reject invalid work, select a winner (others become NotSelected), team reads its feedback | Evaluator, Student | `Evaluation`, `Submission`, `SubmissionMember`, `Challenge`, `Reward` |
| 7 | Send a job offer (attached ones only to recorded members), list received offers, answer, withdraw pending recipients | Company representative or evaluator, student, Admin | `JobOffer`, `JobOfferRecipient`, `Reward`, `SubmissionMember`, `Student` |
| 8 | AI challenge recommendation | Student, AI service | `Challenge`, `ChallengeCategory`, `Student` |
| 9 | Student application with ID proof (image checks, rate limit, AI flag), Admin review with the image and a required rejection note, approval linking or creating the university, retention job | Applicant, Admin, AI service | `StudentVerification`, `Account`, `Student`, `Organization` |
| 10 | Edit or close a challenge, with re-check, Admin unblock and manual check | Representative or evaluator, Admin, AI service | `Challenge`, `ChallengeCategory` |
| 11 | Real-time support thread | Representative, Admin | `SupportThread`, `SupportMessage` |
| 12 | Refresh a session, log out, disable an account | All roles, Admin | `RefreshToken`, `Account` |
