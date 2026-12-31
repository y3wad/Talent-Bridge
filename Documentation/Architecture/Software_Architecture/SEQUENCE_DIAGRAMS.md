# TalentBridge Sequence Diagrams

This document shows how the main flows of **TalentBridge** run through the ASP.NET Core backend, from the client request to the PostgreSQL database. The flows follow the modules in `FUNCTION_DIAGRAM.md` and use the entities from `DATABASE_V2.md` and `DOMAIN_MODEL_V2.md`. The reasons behind them are recorded in [`DECISIONS.md`](../../DECISIONS.md).

- **Backend:** ASP.NET Core (C#), layered as Controller, Service, and EF Core `DbContext`
- **Database:** PostgreSQL
- **Participants:** `Client` is the web or mobile app, `API` is the controller, `Service` holds the business rules, `DB` is the EF Core `DbContext` with PostgreSQL behind it, `AI Service` is the separate model service, `Storage` is the private file storage behind `IFileStorage`, and `Hub` is the SignalR hub for real-time messages.

> Keep this document synchronized with `FUNCTION_DIAGRAM.md` whenever a flow, rule, or entity changes. Do not write a semicolon inside a diagram: Mermaid reads it as the end of the line and the diagram does not show.

---

## 1. Student Registration (Partner University)

This route is for students of a **partner** university. The email must match the university's `EmailDomain`, and the account is created straight away. The email is the primary key of `Accounts` and `Students`, so it is normalized (trimmed, lowercase) before it is checked or saved. The student may name a major from the university's list (flow 13). Applicants from non-partner universities use flow 9. After the first sign-in the student sets up the profile (flow 17).

- **Limits (D70, D82):** at most 100 registrations per IP address (more for addresses in a configured trusted network, such as a partner campus) and 5 attempts per email in 15 minutes; more answer 429 with a Retry-After header. An IPv6 address counts with its whole network of 64 bits, here and in every other limit per address (D125).

```mermaid
sequenceDiagram
    actor S as Student
    participant C as Client
    participant A as API
    participant SV as AuthService
    participant DB as DbContext

    Note over S,DB: First the email address is confirmed (flow 15), which gives an email proof
    S->>C: Fill in registration form
    C->>A: POST /api/auth/register (with the email proof)
    Note over C,A: Over the per-IP or per-email limit: 429 Too Many Requests (D70, D82)
    A->>SV: Register(request)
    SV->>SV: Normalize email (trim, lowercase)
    SV->>DB: Find university by OrganizationId
    DB-->>SV: Organization
    alt University or major not found
        SV-->>A: Validation error
        A-->>C: 400 Bad Request
    else University is not a partner
        SV-->>A: Use student ID verification instead
        A-->>C: 400 Bad Request
    else Email domain does not match EmailDomain
        SV-->>A: Validation error
        A-->>C: 400 Bad Request
    else Email proof missing, expired or for another email
        SV-->>A: Forbidden
        A-->>C: 403 Forbidden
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
    C-->>S: Show result, then the login page
```

---

## 2. Login

All roles log in the same way, through `Accounts`. A disabled account cannot log in. A successful login returns a short-lived access token and a refresh token (flow 12). An applicant from a non-partner university has no account yet, so login also looks for their latest application and, if the password matches, shows whether it is pending or rejected (with the Admin's note).

- **Two-factor authentication (D86):** with 2FA on, a correct password returns only a 2FA token (5 minutes) for `/api/auth/2fa/verify`; a role that must use 2FA and has not set it up gets a setup token (15 minutes) instead (flow 14). Neither opens any other endpoint, and both stop working when the password changes (D94).
- **One change at a time (D94):** after the password check, the account's row is held and read again before any token is issued. If the password changed in that moment, the sign-in is refused.
- **Limits (D70, D82):** at most 60 attempts per IP address per minute. Failed attempts are counted per email and address: after 10 in 15 minutes that pair answers 429 with a Retry-After header, and a successful login resets it. Across addresses, past 50 failures for one email in an hour every attempt for it waits 2 to 5 seconds first, but is never refused, so the owner can still sign in.

```mermaid
sequenceDiagram
    actor U as User
    participant C as Client
    participant A as API
    participant SV as AuthService
    participant DB as DbContext

    U->>C: Enter email and password
    C->>A: POST /api/auth/login
    Note over C,A: Over the per-IP limit, or 10 failures for this email and address: 429 Too Many Requests (D70, D82)
    Note over A: Past 50 failures for the email across addresses: wait 2-5 s first (D82)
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
    opt Account found and password matches its hash
        SV->>DB: Hold the account's row (FOR UPDATE) and read it again (D94)
    end
    alt Account not found, wrong password, or password changed since the check
        SV-->>A: Invalid credentials
        A-->>C: 401 Unauthorized
    else Account is disabled (IsActive false)
        SV-->>A: Account disabled
        A-->>C: 403 Forbidden
    else Valid, 2FA on (D86)
        SV->>SV: Create a 2FA token (own audience, 5 minutes)
        Note over SV,A: For a student or evaluator also the state of a reset by email (flow 19)
        A-->>C: 200 OK with twoFactor Required and the 2FA token, no access or refresh token
    else Valid, 2FA required for the role but not set up (D86)
        SV->>SV: Create a setup token (own audience, 15 minutes)
        A-->>C: 200 OK with twoFactor SetupRequired and the setup token
    else Credentials are valid
        SV->>SV: Create access token with Email and Role
        SV->>SV: Create refresh token, keep only its hash
        SV->>DB: Set LastSignInAt (D106), add RefreshToken and SaveChanges
        SV-->>A: Access token and refresh token
        A-->>C: 200 OK with both tokens
    end
    C-->>U: Open dashboard or show error
```

---

## 3. Posting a Challenge

A representative or evaluator posts a challenge for their own organization, filling in the challenge template (D41): problem statement, goals, objectives, deliverables, evaluation criteria and required skills, plus optional difficulty, estimated hours and team size. A company challenge is either `Public` or for the students of one partner university (`University`), which has to accept it before they see it (D135, flow 22). A university's own `University` challenge targets the university itself. Every university challenge belongs to one of its colleges: college representatives and evaluators post for their own college, and the lead chooses one (D64). The challenge is created with a new `Guid` and `CompletedByTeamId` left null. New skill names are added to the shared skills list, by one request at a time, so two challenges with the same new skill share it (D114). The backend first runs the template rules (D41: required skill, description of at least 40 words, goals of at least 15 words, at least 2 objectives of at least 5 words, at least 2 evaluation criteria, no placeholder text, no text repeated across sections); a failure blocks the challenge with those reasons, even when the AI service is down. The AI service then assigns one or more categories (at most three, or "unclear" so the poster chooses) and checks whether the challenge is low-effort. A challenge is a copy only if it nearly matches another challenge of the same organization that is open now or waits for a university (at a university, of the same college, D65); a near match with another organization's challenge only adds a note for Admins (D60). If the AI service is unavailable (for example during a mass failure), the challenge is saved in `PendingReview`, hidden from students, and Admins check it by hand (flow 10).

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
    SV->>SV: Create Challenge (Draft) with new Guid, PostedByOrganizationId, PostedByEmail
    SV->>SV: Run template rules (D41: skills, description, goals, objectives, criteria, placeholders, repeats)
    SV->>AI: POST /classify (template fields, organizationId, category names)
    opt AI service responds
        AI-->>SV: Categories with scores, or "unclear"
        opt Classifier is sure
            SV->>SV: Keep the known categories returned (at most 3), ignore names not in Categories
        end
    end
    alt Template rules fail
        SV->>SV: Challenge.Block(0, rule reasons)
    else AI service unavailable
        SV->>SV: Challenge.MarkPendingReview()
    else AI service responds
        SV->>DB: Load the ids of the organization's other challenges that are Open or PendingUniversity
        DB-->>SV: Ids
        SV->>AI: POST /quality (template fields, organizationId, openChallengeIds)
        alt No answer
            SV->>SV: Challenge.MarkPendingReview()
        else Level is low_effort
            AI-->>SV: Score, level, reasons, adminNotes
            SV->>SV: Challenge.Block(score, reasons, adminNotes)
        else Passes (ok or warning)
            AI-->>SV: Score, level, reasons, adminNotes
            SV->>SV: Challenge.Open(score, reasons, adminNotes)
            opt Company's challenge for one university (D135)
                SV->>SV: Status is PendingUniversity, add a Collaboration (Pending) and a notification for the university's lead (flow 22)
            end
        end
    end
    SV->>DB: Load the named skills
    DB-->>SV: The skills that exist
    opt A skill is new (D114)
        SV->>DB: Begin a transaction, wait for the lock on new skills, load the skills again
        DB-->>SV: Also those another request has just added
    end
    SV->>DB: Add Challenge with ChallengeCategories, ChallengeSkills and the skills still missing, and SaveChanges
    DB-->>SV: Saved
    SV-->>A: Challenge with status and reasons
    A-->>C: 201 Created (Open, PendingUniversity, Blocked or PendingReview)
    C-->>P: Show challenge, or the reasons it is blocked
```

---

## 4. Student Creates a Team and Invites a Member

A team is formed for one challenge (D46). `Team` is the aggregate root. Its constructor takes the challenge and adds the creator as `Leader`. A student is in at most one team per challenge, and joins only by accepting the leader's invitation (D42): `Team.Invite` creates a `Pending` `TeamInvitation`, and `Team.AcceptInvitation` closes it and adds the member. Only the team leader invites, cancels invitations, renames the team and removes members, which `TeamService` checks before calling the aggregate; any other member can leave. Members change only while the team is `Forming`: they are fixed once it submits, and the team is closed after the result or a missed deadline (D46). Removing a member and leaving follow the same stage check with `Team.RemoveMember`. `GET /api/teams` lists a student's teams; `GET /api/teams/{id}` opens one for its members, an Admin, or the representatives who decide its representation request. The leader can ask to represent the university, and the university's lead or a representative of the college of the leader's major decides (D47, D66).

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
    Note over I,A: Declining (POST /api/invitations/{id}/decline) and the leader cancelling<br/>(DELETE /api/teams/{id}/invitations/{invitationId}) close a Pending invitation the same way.<br/>While the team is Forming the leader renames it (PUT /api/teams/{id}) and removes a member<br/>(DELETE /api/teams/{id}/members/{email}), and a member leaves (POST /api/teams/{id}/leave).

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
    A-->>C: Pending requests: all of the university's for its lead, those of teams<br/>whose leader's major is in their college for a college representative (D66)
    R->>C: Approve (or decline)
    C->>A: POST /api/teams/{id}/representation/approve
    A->>SV: DecideRepresentation(teamId, representative, approve)
    alt No request to this university, or another college's (for a college representative, D66)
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

Only evaluators of the organization that posted the challenge can do these steps (for a university's challenge, only evaluators of its college, D64), and only once the **review window** is open: the deadline has passed, or the challenge was closed early (D48). A submission moves from `Submitted` to `UnderReview` when an evaluator starts reviewing it, then to `Evaluated` once it has at least one evaluation.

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

A company's representative or evaluator sends the offer. It can be sent on its own to one student or several, or attached to a win with both `SubmissionId` and `RewardId` (D51). An attached offer must use a reward of that submission, on one of the company's own challenges, and can go only to the submission's recorded members; the company chooses which of them receive it, from one member to the whole team. If an Admin later deletes the reward (`DELETE /api/rewards/{id}`; `PUT` changes one), the offer and its answers are kept and it becomes an offer on its own (D52). Each recipient answers separately and sees only their own status. The company's representatives and evaluators follow their offers and every answer with `GET /api/job-offers` and `GET /api/job-offers/{id}`; Admins see all. A representative of the company or an Admin can withdraw the offer, which affects only recipients who have not answered yet.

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

The backend sends the student's profile and the categories of the challenges the student has contributed to through team submissions, so the AI service can recommend more of the same kind. A challenge with several categories can match students of any of those majors. The backend first collects the challenges the student is allowed to see and sends their ids as the only candidates. If the AI service is unavailable, the backend falls back to the newest of them. Only running challenges are candidates: `Open`, deadline not passed (D40). The service ranks the challenges it has a stored vector for; the backend keeps that store complete by re-sending missing published challenges at startup, every 6 hours and on an Admin's request (`POST /api/ai/index-sync`, D58).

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
    SV->>DB: Load the ids of the running challenges the student may see (newest 200)
    DB-->>SV: Candidate ids
    SV->>AI: POST /recommend (major, skills, contributed categories, candidate ids, limit 20)
    alt AI service responds
        AI-->>SV: Ranked challenge ids (ids outside the candidates are dropped)
    else AI service unavailable
        SV->>SV: Take the newest 20 candidates (source "fallback")
    end
    SV->>DB: Load the chosen challenges
    DB-->>SV: Challenges
    SV-->>A: Challenge list
    A-->>C: 200 OK
    C-->>S: Show recommendations
```

---

## 9. Student Application with ID Proof (Non-Partner University)

This route is **only** for applicants whose university is not a partner. If the email domain matches a partner university, or the applicant picks or types a partner university, the route is refused and the applicant is sent to flow 1. No account exists until an Admin approves: the application holds the applicant's data (D10). The applicant picks the university from the list or types a new one; a typed name that matches a listed university counts as picking it.

- **The image (D53):** a JPEG, PNG or WebP image of at most 5 MB and 70 million pixels (D125), recognised by its content. It is stored under a random key in private file storage (D11). The server reads uploads up to 25 MB, so a larger photo gets a clear 400 asking for a smaller image; above 25 MB the answer is 413 with the same advice (D57).
- **University list:** the form searches `GET /api/universities?search=` as the applicant types; the list narrows to universities whose name contains every typed word. When nothing matches, the typed name is kept, as GitHub Education and Gemini student verification do.
- **Limits:** each applicant email may make 5 attempts per 15 minutes, refused ones included; a wider per-IP guard (30 per 15 minutes) stops floods without blocking students who share a campus network. More answer 429.
- **AI check:** a separate ID verification AI, not the text AI of the challenge flows, only adds a suspicious flag (`POST /verify-id`, D53). The backend sends the image with the applicant's name and university and waits up to 30 seconds. The service scores the face, a text area and the whole card with an AI-image detector and adds MRZ, barcode, name, metadata and screen-photo checks (D59). When it is unavailable the fields stay empty and the application still goes to an Admin.
- **The result:** an email says that there is a decision, with a link to the sign-in page (flow 18). It says neither the decision nor the reason: the applicant sees both by logging in with the email and password used to apply (flow 2). A rejected applicant applies again with new proof through the same endpoint, which adds a new `StudentVerifications` row.
- **Admin review:** Admins list applications (oldest first when listing `Pending` ones, otherwise newest first), open one with the AI flag and the same email's other attempts, and view the ID image while it is kept. A rejection needs a note for the applicant. On approval the Admin may link a listed non-partner university instead of the one chosen or typed, so no duplicate is created.
- **Deleting a rejected application (D132):** an Admin deletes it permanently, in the list or on its own page, after a question that says that it cannot be undone. The image, the row, the used email code and the email about the decision are removed. The applicant has no account, so this is how a request for deletion is answered; they may apply again. A pending or approved application answers 409.
- **The major (D56):** with a listed university the applicant may pick a major from its list. The Admin checks it against the ID image and may correct it on approval; the student gets the final major. When the Admin links another university, the major is matched by name there (D67). With a typed university there is no list yet, so the lead or an Admin sets the major later (flow 13).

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
    S->>C: Pick one, or keep the typed name
    Note over S,DB: The email address is confirmed (flow 15), which gives an email proof
    S->>C: Fill in the form and attach the student ID image
    C->>A: POST /api/verifications (multipart form with the email proof)
    alt Too many applications from this IP address
        A-->>C: 429 Too Many Requests
    else Request over 25 MB
        A-->>C: 413 Payload Too Large ("make it smaller and upload it again")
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
        else Both or neither of university and typed name, a partner chosen or typed, or a major with a typed name
            SV-->>A: Validation error
            A-->>C: 400 Bad Request
        else Picked university, or picked major at that university, does not exist
            A-->>C: 404 Not Found
        else Email has an account or a Pending application
            SV-->>A: Conflict
            A-->>C: 409 Conflict
        else Email proof missing, expired or for another email
            SV-->>A: Forbidden
            A-->>C: 403 Forbidden
        else Image missing, over 5 MB or 70 million pixels, or not JPEG, PNG or WebP by content
            SV-->>A: Validation error
            A-->>C: 400 Bad Request ("make it smaller and upload it again")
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

    AD->>C: Check the major against the ID image, approve (optionally linking a listed university or correcting the major) or reject with a note
    C->>A: PUT /api/verifications/{id}/review
    A->>SV: Review(viewer, id, approve, note, universityId, majorId)
    alt Reject without a note, or reject with a university or a major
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
            SV->>DB: Add the email that there is a decision, SaveChanges and commit
            A-->>C: 200 OK
        else Approve
            alt Email already has an account
                SV->>DB: Roll back
                A-->>C: 409 Conflict
            else Linked or chosen university is a partner (or not a university)
                SV->>DB: Roll back
                A-->>C: 400 or 404
            else Corrected major is not of the final university
                SV->>DB: Roll back
                A-->>C: 404 Not Found
            else Allowed
                opt No listed university: typed name not found in the list
                    SV->>SV: Create Organization (University, IsPartner false)
                end
                SV->>SV: Final major = corrected major, else the applied one if it belongs to the final university
                SV->>SV: Create Account (Role Student, PasswordHash from application) and Student (MajorId)
                SV->>SV: Application.Approve(adminId, universityId, note)
                SV->>DB: Add the email that there is a decision, SaveChanges and commit
                DB-->>SV: Committed
                A-->>C: 200 OK
            end
        end
    end

    opt Delete a rejected application (D132)
        AD->>C: Delete application, then confirm
        C->>A: DELETE /api/verifications/{id}
        A->>SV: DeleteRejected(viewer, id)
        SV->>DB: Begin transaction, SELECT application FOR UPDATE (row lock)
        alt No such application
            A-->>C: 404 Not Found
        else Status is not Rejected
            A-->>C: 409 Conflict
        else Rejected
            SV->>ST: Delete the image
            SV->>DB: Delete the used email code, the email about the decision and the application, then commit
            A-->>C: 204 No Content
        end
    end

    Note over SV,ST: ProofRetentionService runs at startup and daily: 30 days (configurable) after the decision it deletes the ID image, clears a rejected application's PasswordHash and sets ProofDeletedAt.
```

---

## 10. Editing a Challenge: Re-check, Admin Unblock and Manual Check

Every content edit runs the template rules and the low-effort check again; a rule failure blocks the challenge even when the AI service is down. A failing check blocks the challenge (hidden from students, never deleted), and a passing check opens it. If the AI service is unavailable (for example during a mass failure), the edit is saved in `PendingReview`, hidden from students, so an unchecked version never goes live. Admins then check pending challenges by hand. An Admin can also unblock a blocked challenge directly. The posting organization (at a university, the challenge's college and the lead, D64) can close a challenge to new submissions and replace its categories (`PUT /api/challenges/{id}/categories`); a closed challenge can no longer be edited by it. Admins can edit, close and re-categorize any challenge, also a closed one; an Admin's edit runs no checks, opens the challenge (a closed one stays closed) and re-sends its text to the AI service (D62).

Where a university has to accept the challenge (flow 22), "opens" below means: it opens if the university has accepted, and waits for the university otherwise (D135). That holds for a passing check and for an Admin's edit, unblocking and manual check. A company changes who its challenge is for in the same edit. This is possible until the first team exists.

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
    else Challenge is Closed, Archived or Withdrawn
        SV-->>A: Conflict
        A-->>C: 409 Conflict
    else Company's challenge goes to other students, and has a team (D135)
        A-->>C: 409 Conflict
    else University that declined is asked again, and the text is the same (D135)
        A-->>C: 409 Conflict
    else Allowed
        SV->>SV: Apply edits
        SV->>SV: Run template rules (as in flow 3)
        SV->>AI: POST /classify and POST /quality (edited template fields, as in flow 3)
        alt Template rules fail
            SV->>SV: Challenge.Block(0, rule reasons)
        else AI service unavailable
            SV->>SV: Challenge.MarkPendingReview()
        else AI service responds
            AI-->>SV: Categories, score, level, reasons
            SV->>SV: Replace categories if the classifier is sure, otherwise keep them
            alt Low-effort
                SV->>SV: Challenge.Block(score, reasons, adminNotes)
            else Passes
                SV->>SV: Challenge.Open(score, reasons, adminNotes)
            end
        end
        SV->>DB: Hold the challenge's row, read its status and revision again
        opt Somebody else decided or changed something meanwhile (D135)
            A-->>C: 409 Conflict, nothing is saved
        end
        SV->>DB: Save with the required skills (new ones as in flow 3)
        DB-->>SV: Saved
        A-->>C: 200 OK with status and reasons
    end

    AD->>C: Edit any challenge (D62)
    C->>A: PUT /api/challenges/{id}
    A->>SV: UpdateChallenge(id, adminId, request)
    SV->>DB: Load Challenge
    DB-->>SV: Challenge (any organization, also Closed or Archived)
    SV->>SV: Apply edits, no checks
    SV->>SV: Challenge.EditByAdmin(adminId) (Open unless Closed or Archived)
    SV->>DB: Save with the required skills (new ones as in flow 3)
    SV->>AI: POST /index (new text, a failure is only logged)
    A-->>C: 200 OK

    P->>C: Close the challenge
    C->>A: POST /api/challenges/{id}/close
    A->>SV: Close(id, editorEmail)
    alt Not the posting organization or an Admin, or not Open (D118)
        A-->>C: 403 Forbidden or 409 Conflict
    else Allowed
        SV->>SV: Challenge.Close()
        opt Closed by an Admin
            SV->>DB: Notifications for its representatives and its poster (D136)
        end
        opt Before the deadline
            SV->>DB: Notifications for the lead of a university that had accepted it (D136) and for the evaluators, if solutions wait
        end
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

A representative (for themself) or an Admin (naming the representative) opens a thread with its first message (D23, D54, D55). An Admin's thread follows the same rules as if that representative opened it.

- **Where a thread belongs (D55):**
  - **Company:** every representative of the company sees it.
  - **University:** the thread belongs to one college (that college's representatives and the university's lead see it) or is university-wide (only the lead sees it).
  - **Opening:**
    - A thread about a student goes to the student's college, or is university-wide when the student has no college.
    - Otherwise a college representative picks their own college or university-wide.
    - The lead picks university-wide or any of the university's colleges.
  - **Moving:** a college's representatives can make its thread university-wide; the lead and Admins move a thread to any of the university's colleges.
- **Who takes part:** every Admin reads and replies in every thread. Assigning only shows which Admin owns the thread. Only Admins assign, close and reopen; a closed thread takes no messages until it is reopened.
- **Reporting a student (UC44):** a representative can name a student of the university; a college representative only one of their college's students. Any other email answers 404, like an unknown email.
- **Real time:** clients connect to the hub at `/hubs/support` with their access token (`access_token` in the query string for WebSockets).
  - On connect each client joins its inbox group: Admins `admins`, company representatives their company's group, the lead the university's lead group, a college representative their college's group. Inbox groups get `ThreadOpened` and `ThreadListChanged` for the threads they can see.
  - `JoinThread` adds the caller to the thread's group, which gets `MessageAdded` and `ThreadUpdated`.
  - Messages sent through the hub (`SendMessage`) or through REST (`POST /api/support/threads/{id}/messages`) are stored first, then pushed.
  - When a thread moves, connections that can no longer see it leave its group. When a representative moves college, becomes or stops being the lead, or is disabled, their connections change groups at once and get `AccessChanged`.
  - Every hub call re-checks that the account is still active, so a disabled account stops at once.
- **Offline clients** load the stored messages with `GET /api/support/threads/{id}`.

```mermaid
sequenceDiagram
    actor R as College representative
    actor L as University lead
    actor AD as Admin
    participant C as Client
    participant A as API
    participant SV as SupportService
    participant H as SupportHub
    participant DB as DbContext

    R->>H: Connect with access token (joins the college's group)
    L->>H: Connect (joins the university's lead group)
    AD->>H: Connect (joins the admins group)

    R->>C: Write subject and first message (optionally name a student, or mark it university-wide)
    C->>A: POST /api/support/threads
    A->>SV: Open(viewer, subject, body, representativeId, reportedStudentEmail, collegeId, universityWide)
    alt Representative names another representative, or another college
        A-->>C: 403 Forbidden
    else Blank subject or message, college and university-wide together, or a company thread with a college
        A-->>C: 400 Bad Request
    else Reported student is not a student of this college (or university, for the lead)
        A-->>C: 404 Not Found
    else Allowed
        SV->>SV: Scope = student's college, or the chosen college, or university-wide
        SV->>SV: Create SupportThread (Open) and first SupportMessage
        SV->>DB: Add and SaveChanges
        DB-->>SV: Saved
        SV->>H: ThreadOpened to admins, the lead's group and the college's group
        H-->>L: ThreadOpened
        H-->>AD: ThreadOpened
        A-->>C: 201 Created (thread and messages)
    end

    AD->>C: Take the thread (or give it to another Admin)
    C->>A: PUT /api/support/threads/{id}/assign
    A->>SV: Assign(viewer, threadId, adminId)
    SV->>DB: Set AssignedAdminId and SaveChanges
    SV->>H: ThreadUpdated to the thread, ThreadListChanged to its inboxes
    A-->>C: 200 OK

    R->>H: JoinThread(threadId)
    H->>SV: CanAccess(viewer, threadId)
    alt Not an Admin, the lead, or a representative of the thread's college (or company)
        H-->>R: HubException "Thread not found."
    else Allowed
        H->>H: Add to the thread group
    end

    AD->>H: SendMessage(threadId, body)
    H->>H: Re-check the account is active
    H->>SV: AddMessage(viewer, threadId, body)
    SV->>DB: Load SupportThread visible to the viewer
    alt Not visible to the sender
        H-->>AD: HubException "Thread not found."
    else Blank or over 4000 characters
        H-->>AD: HubException
    else Thread is Closed
        H-->>AD: HubException "closed"
    else Allowed
        SV->>DB: Add SupportMessage and SaveChanges
        SV->>H: MessageAdded to the thread group
        H-->>R: MessageAdded
        SV->>H: ThreadUpdated to the thread, ThreadListChanged to its inboxes
    end

    opt The problem is university-wide
        R->>C: Move the thread to the lead
        C->>A: PUT /api/support/threads/{id}/scope (no college)
        A->>SV: Move(viewer, threadId, null)
        SV->>DB: Set CollegeId null and SaveChanges
        SV->>H: Take connections that can no longer see it out of the thread group
        SV->>H: ThreadUpdated to the thread, ThreadListChanged to the old and new inboxes
        H-->>L: ThreadUpdated (university-wide)
        A-->>C: 200 OK
        L->>C: Later, move it to the right college
        C->>A: PUT /api/support/threads/{id}/scope (collegeId)
        alt Called by a college representative, or the college is not the university's
            A-->>C: 403 Forbidden or 404 Not Found
        else Lead or Admin
            SV->>DB: Set CollegeId and SaveChanges
            A-->>C: 200 OK
        end
    end

    AD->>C: Close the thread
    C->>A: PUT /api/support/threads/{id}/close
    alt Already closed
        A-->>C: 409 Conflict
    else Open
        SV->>SV: SupportThread.Close()
        SV->>DB: SaveChanges
        SV->>H: ThreadUpdated (Closed)
        A-->>C: 200 OK
    end

    opt The problem comes back
        AD->>C: Reopen the thread
        C->>A: PUT /api/support/threads/{id}/reopen
        SV->>SV: SupportThread.Reopen() (history kept)
        SV->>DB: SaveChanges
        SV->>H: ThreadUpdated (Open)
        A-->>C: 200 OK
    end
```

---

## 12. Refreshing a Session, Logging Out, Changing the Password and Disabled Accounts

The access token lasts a few minutes (`Jwt:AccessTokenMinutes`). The client then swaps its refresh token for a new pair. Each refresh token works once: the used token is revoked and linked to the one that replaced it. If a replaced token is presented again, it may have been stolen, so every token of the account is revoked and the user must log in again. The one exception is the grace window below. Every authenticated request also checks `Accounts.IsActive`, so an account disabled by an Admin is locked out at once.

- **Limits (D70):** at most 120 refreshes per IP address per minute; more answer 429 with a Retry-After header. A refresh carries no email, so there is no per-email limit.
- **Grace window (D94):** a token presented again less than 10 seconds after its swap (`Jwt:RefreshReuseGraceSeconds`) gets the same new refresh token and its own access token, as long as that new token is still active. Tabs of one browser that renew together stay signed in this way. The new token is computed from the used one with a key only the server has, because the database keeps only hashes.
- **One change at a time (D94):** refresh, logout, password change, disabling and a two-factor reset hold the account's row first, so none of them works with sessions another one is changing.
- **The password standard (D129):** every new password, here, in flows 1, 9 and 16, and for accounts that Admins and representatives make, has at least 8 characters with a capital letter, a small letter and a number, English letters only, is not one of the most common ones and does not contain the owner's name or email. Otherwise the answer is 400 with the rule. Existing passwords keep working.
- **Changing the password (D92):** needs the current password, and a code when 2FA is on. It revokes every refresh token of the account and returns a new pair, so only the session that made the change goes on. At most 10 per IP address in 15 minutes; wrong passwords and codes share the account's limit of 5 in 15 minutes with the 2FA codes (flow 14).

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
    A->>DB: Is Accounts.IsActive true for the token's email, and is 2FA on if the role requires it (D86)?
    alt Token invalid or expired, account disabled, or 2FA required but not set up
        A-->>C: 401 Unauthorized
    else Valid and active
        A-->>C: Handle the request
    end

    Note over C,A: Refresh
    C->>A: POST /api/auth/refresh with refresh token
    Note over C,A: Over the per-IP limit: 429 Too Many Requests (D70)
    A->>SV: Refresh(token)
    SV->>SV: Hash the token (SHA-256)
    SV->>DB: Find the account by TokenHash and hold its row (FOR UPDATE, D94)
    SV->>DB: Read the RefreshToken and the token that replaced it
    DB-->>SV: Token or null
    alt Not found, expired, or revoked without a replacement (logged out, password changed)
        A-->>C: 401 Unauthorized
    else Already replaced, more than 10 s ago or by a token no longer active (reuse)
        SV->>DB: Revoke every active token of the account and SaveChanges
        A-->>C: 401 Unauthorized
    else Account is disabled
        SV->>DB: Revoke every active token of the account and SaveChanges
        A-->>C: 403 Forbidden
    else Role requires 2FA but it is not set up (D86)
        SV->>DB: Revoke every active token of the account and SaveChanges
        A-->>C: 401 Unauthorized: sign in again and set up 2FA
    else Replaced less than 10 s ago by a token still active (D94)
        SV->>SV: Compute the same new refresh token again, create a new access token
        A-->>C: 200 OK with the same new refresh token and its own access token
    else Active token, active account
        SV->>SV: Create a new access token, compute the new refresh token from the used one
        SV->>SV: Revoke the used token, linked to the new one
        SV->>DB: Add new RefreshToken and SaveChanges
        A-->>C: 200 OK with both tokens
    end

    Note over C,A: Logout
    U->>C: Log out
    C->>A: POST /api/auth/logout with refresh token
    A->>SV: Logout(token)
    SV->>DB: Hold the account's row, revoke the token if found and SaveChanges
    A-->>C: 204 No Content
    C->>C: Forget both tokens

    Note over U,A: Changing the password (D92)
    C->>A: POST /api/auth/password with the current and new password (and a code when 2FA is on)
    Note over C,A: Over the per-IP or per-account limit: 429 Too Many Requests
    A->>SV: Change password (PasswordChangeService)
    alt New password equal to the current one or against the password standard, or code missing with 2FA on
        A-->>C: 400 Bad Request
    else Current password or code wrong, or another change was faster
        A-->>C: 400 Bad Request, counts against the account's limit
    else All right
        SV->>DB: Hold the account's row, save the new hash, revoke every active token of the account, add a new RefreshToken, SaveChanges
        A-->>C: 200 OK with new access and refresh tokens
    end

    Note over AD,A: Admin finds an account and disables it (D106)
    AD->>A: GET /api/admin/accounts?search=&role=&organizationId=&active=&page=
    A->>ST: List accounts, the newest first, 50 on a page
    ST->>DB: Load Accounts with their profile's name and organization
    A-->>AD: 200 OK with one page and the total
    AD->>A: POST /api/admin/accounts/{email}/disable
    A->>ST: SetActive(email, false)
    alt Admin's own account
        A-->>AD: 400 Bad Request
    else Account not found
        A-->>AD: 404 Not Found
    else The last Admin who can sign in, or the account is archived (flow 21)
        A-->>AD: 409 Conflict
    else Account found
        ST->>DB: Hold the account's row, set IsActive false, revoke all its refresh tokens, SaveChanges
        A-->>AD: 200 OK
    end
    Note over AD,A: POST /api/admin/accounts/{email}/enable turns the account on again, the user signs in anew.<br/>GET and POST /api/admin/staff list and add Admins, PUT /api/admin/staff/{id} changes a name and a job title (D107).
```

---

## 13. Setting Up a University: Lead, Colleges, Representatives and Majors

An Admin adds the organization and appoints the university's one lead representative (D55). The lead adds the colleges and each college's representatives; the college's representatives keep its list of majors. Students pick a major from that list, which places them in its college, and representatives see a read-only list of their students (D22).

- **Admins:** add and change organizations (`POST`, `PUT /api/organizations`), add any representative, and appoint a new lead (`PUT /api/organizations/{id}/lead`). In the same transaction the old lead either moves into a college or is removed: no lead role, no college and a disabled account, with their history kept (D56).
- **The lead and Admins:** add and rename colleges, add college representatives, rename them (`PUT /api/organizations/{id}/representatives/{repId}`, D107), move them between colleges, and disable or enable them (`.../active`).
- **Evaluators (D63, D64):** `POST /api/organizations/{id}/evaluators`, `PUT .../evaluators/{evaluatorId}` (rename) and `.../active`. Admins do it for any organization and a company's representatives for their company; at a university, a college's representatives do it for their college, and the lead only for a college without an active representative.
- **College representatives, the lead and Admins:** add, rename and remove the college's majors (a major students have cannot be removed). A major may link to a challenge category for recommendations.
- **Anyone:** reads a university's colleges and majors, for the registration form.
- **Students:** pick a major once, when registering or later with `PUT /api/students/me/major`. Students verified by ID card do not pick it: the Admin checked it at review (flow 9), or the lead or an Admin sets it (D56).
- **Changing a major (D56):** `PUT /api/universities/{id}/students/{email}/major`. A college representative changes it within their college; the lead and Admins change it to any major. A move to another college is a transfer (`/api/universities/{id}/major-transfers`): the student's college requests it, the receiving college accepts or declines it, and the requesting college can cancel it.
- **Student list:** the lead sees all of the university's students (optionally one college's), a college representative their own college's, each with their activity.

```mermaid
sequenceDiagram
    actor AD as Admin
    actor L as University lead
    actor R as College representative
    actor R2 as Receiving college's representative
    actor S as Student
    participant C as Client
    participant A as API
    participant OS as OrganizationService
    participant CS as CollegeService
    participant MT as MajorTransferService
    participant SV as SupportService
    participant DB as DbContext

    AD->>C: Add the university
    C->>A: POST /api/organizations
    A->>OS: Create(name, type, city, isPartner, emailDomain)
    alt Partner company, partner without a domain, or a bad domain
        A-->>C: 400 Bad Request
    else Same name and type, or another partner's domain
        A-->>C: 409 Conflict
    else Valid
        OS->>DB: Add Organization and SaveChanges
        A-->>C: 201 Created
    end

    AD->>C: Appoint the lead
    C->>A: POST /api/organizations/{id}/representatives (isLead)
    A->>OS: AddRepresentative(viewer, orgId, email, password, name, isLead)
    alt The university already has a lead, or the email is taken
        A-->>C: 409 Conflict
    else
        OS->>DB: Add Account (Representative) and Representative (IsLead), SaveChanges
        A-->>C: 201 Created
    end

    L->>C: Add a college
    C->>A: POST /api/universities/{id}/colleges
    A->>CS: CreateCollege(viewer, universityId, name)
    alt Not the university's lead or an Admin
        A-->>C: 403 Forbidden
    else Name already used in the university (ignoring case)
        A-->>C: 409 Conflict
    else
        CS->>DB: Add College and SaveChanges
        A-->>C: 201 Created
    end

    L->>C: Add a college representative
    C->>A: POST /api/organizations/{id}/representatives (collegeId)
    A->>OS: AddRepresentative(viewer, orgId, email, password, name, collegeId)
    alt College of another university
        A-->>C: 404 Not Found
    else
        OS->>DB: Add Account and Representative (CollegeId), SaveChanges
        A-->>C: 201 Created
    end

    R->>C: Add a major
    C->>A: POST /api/colleges/{collegeId}/majors
    A->>CS: CreateMajor(viewer, collegeId, name, categoryId)
    alt Representative of another college
        A-->>C: 403 Forbidden
    else Name already used in the university
        A-->>C: 409 Conflict
    else
        CS->>DB: Add Major and SaveChanges
        A-->>C: 201 Created
    end

    S->>C: Open the home page
    C->>A: GET /api/auth/me
    A-->>C: 200 OK (major, college, mayChooseMajor)
    Note over C: The choice is offered only while mayChooseMajor is true
    S->>C: Pick a major
    C->>A: PUT /api/students/me/major
    A->>CS: SetStudentMajor(viewer, majorId)
    alt Major already set
        A-->>C: 409 Conflict
    else Verified by ID card (the major was checked at review)
        A-->>C: 403 Forbidden
    else Major of another university
        A-->>C: 404 Not Found
    else
        CS->>DB: Set Student.MajorId and SaveChanges
        A-->>C: 200 OK (major and college)
    end

    R->>C: Change a student's major within the college
    C->>A: PUT /api/universities/{id}/students/{email}/major
    A->>MT: ChangeMajor(viewer, universityId, email, majorId)
    alt Not a student of the representative's college
        A-->>C: 404 Not Found
    else Major in another college (a college representative)
        A-->>C: 409 Conflict (request a transfer)
    else Same college, or the lead or an Admin
        MT->>DB: Set Student.MajorId, cancel a pending transfer, SaveChanges
        A-->>C: 200 OK (major and college)
    end

    R->>C: Request a move to another college's major
    C->>A: POST /api/universities/{id}/major-transfers
    A->>MT: Request(viewer, universityId, studentEmail, toMajorId, note)
    alt The lead or an Admin, or a major of the same college
        A-->>C: 400 Bad Request (change it directly)
    else Student already has a pending transfer
        A-->>C: 409 Conflict
    else
        MT->>DB: Add MajorTransfer (Pending) and SaveChanges
        A-->>C: 201 Created
    end
    R2->>C: Open transfers reaching the college
    C->>A: GET /api/universities/{id}/major-transfers?status=Pending
    A-->>C: 200 OK
    R2->>C: Accept or decline
    C->>A: PUT /api/universities/{id}/major-transfers/{tid}/accept (or decline)
    A->>MT: Accept(viewer, universityId, tid)
    alt Not the receiving college, the lead or an Admin
        A-->>C: 403 Forbidden
    else Already decided
        A-->>C: 409 Conflict
    else Student's major changed since the request (no longer needed)
        MT->>DB: Transfer Cancelled ("No longer needed"), major untouched, SaveChanges
        A-->>C: 200 OK (status Cancelled)
    else
        MT->>DB: Transfer Accepted, Student.MajorId = ToMajorId, SaveChanges
        A-->>C: 200 OK
    end

    R->>C: Open the student list
    C->>A: GET /api/universities/{id}/students
    A->>CS: ListStudents(viewer, universityId, collegeId, search)
    CS->>DB: Students of the university, only the viewer's college for a college representative
    A-->>C: 200 OK (students with major, college and activity)

    L->>C: Move a representative to another college
    C->>A: PUT /api/organizations/{id}/representatives/{repId}/college
    A->>OS: SetCollege(viewer, orgId, repId, collegeId)
    OS->>DB: Set CollegeId and SaveChanges
    OS->>SV: RefreshAccess(email)
    SV->>SV: Move live connections to the new college's group, leave threads they can no longer see, send AccessChanged
    A-->>C: 200 OK

    AD->>C: Appoint a new lead
    C->>A: PUT /api/organizations/{id}/lead
    A->>OS: AppointLead(viewer, orgId, representativeId, formerLeadCollegeId, removeFormerLead)
    alt Current lead and neither or both of a college and removal
        A-->>C: 400 Bad Request
    else
        OS->>DB: Begin transaction
        alt Move the old lead
            OS->>DB: Old lead: IsLead false, CollegeId = formerLeadCollegeId, SaveChanges
        else Remove the old lead
            OS->>DB: Old lead: IsLead false, CollegeId null, SaveChanges
        end
        OS->>DB: New lead: IsLead true, CollegeId null, SaveChanges
        opt Remove the old lead
            OS->>OS: Disable the old lead's account (refresh tokens revoked, history kept)
        end
        OS->>DB: Commit
        OS->>SV: RefreshAccess(new lead), RefreshAccess(old lead)
        A-->>C: 200 OK
    end
```

---

## 14. Two-Factor Authentication: Setup, Codes, Recovery and Resets

Admins must use two-factor authentication (the roles in `TwoFactor:RequiredRoles`); Representatives, Evaluators and Students may turn it on and off (D86, D123). It is suggested on a representative's home page until it is on or the suggestion is dismissed. Codes are TOTP (RFC 6238: 6 digits, 30-second steps, one step of tolerance), as in Google Authenticator. The secret is generated by the server and kept encrypted with ASP.NET Core Data Protection. Two short-lived tokens with their own audience carry a user between the password and the code: a **setup token** (15 minutes) for a required role without 2FA, and a **2FA token** (5 minutes) when 2FA is on. The rest of the API refuses both, and both stop working when the password changes (D94).

- **Limits (D86):** code attempts are limited per account (5 wrong codes in 15 minutes; a success resets them) and per IP address (30 attempts in 15 minutes); over either, 429 with a Retry-After header.
- **Replay:** the last accepted time step is stored per account; a code of the same or an earlier step is refused, in one database statement.
- **Used stays used (D94):** a code or recovery code is used up and saved before the account's row is held for the sign-in. If the sign-in is then refused, because the password changed or 2FA was reset in that moment, the code cannot be used again.
- **Lost authenticator and recovery codes:** an Admin resets the account (for a Representative, after confirming with the organization's lead representative). For a locked-out last Admin, `dotnet backend.dll reset-2fa <email>` runs in a shell on the server. A student or an evaluator can also do it alone, with a wait (flow 19).

```mermaid
sequenceDiagram
    actor U as User
    actor AD as Admin
    actor OP as Server operator
    participant C as Client
    participant A as API
    participant TF as TwoFactorService
    participant SV as AuthService
    participant DB as DbContext

    Note over U,A: Setup (after login answered SetupRequired, or any role with a normal token)
    C->>A: POST /api/auth/2fa/setup (setup token, or access token with the password, D87)
    A->>TF: BeginSetup(email, password when an access token is used)
    alt 2FA already on
        A-->>C: 409 Conflict
    else Access token without the right password (D87)
        A-->>C: 400 Bad Request, counts against the account's code limit
    else
        TF->>TF: New 20-byte secret, encrypted with Data Protection
        TF->>DB: Save Accounts.TwoFactorSecret (TwoFactorEnabledAt stays null)
        A-->>C: 200 OK with the otpauth:// URI, the key to type in and a QR code (PNG)
    end
    U->>U: Scan the QR code in an authenticator app
    C->>A: POST /api/auth/2fa/confirm with the first code
    Note over C,A: Over the code limits: 429 Too Many Requests (D86)
    A->>TF: Confirm(email, code)
    TF->>DB: Set TwoFactorLastTimeStep where it is earlier than the code's step
    alt Code not valid or step already used
        A-->>C: 400 Bad Request
    else Code accepted
        TF->>DB: Hold the account's row (FOR UPDATE) and read it again (D94)
        alt Came from a setup token, and the password changed since
            A-->>C: 401 Unauthorized, sign in again (the code stays used)
        else
            TF->>TF: 10 recovery codes
            TF->>DB: Set TwoFactorEnabledAt, add the hashed codes, add TwoFactorEvent Enabled
            opt Came from a setup token
                TF->>SV: Sign in (access and refresh tokens), in the same transaction
            end
            A-->>C: 200 OK with the recovery codes (shown once) and the tokens
        end
    end

    Note over U,A: Sign-in with 2FA on (after login answered Required)
    C->>A: POST /api/auth/2fa/verify (2FA token) with a code or a recovery code
    A->>TF: Verify(email, code or recovery code)
    alt Code
        TF->>DB: Set TwoFactorLastTimeStep where it is earlier than the code's step
    else Recovery code
        TF->>DB: Set UsedAt on the matching unused code hash
        TF->>DB: Add TwoFactorEvent RecoveryCodeUsed (also logged, without the code)
    end
    opt Accepted
        TF->>DB: Hold the account's row (FOR UPDATE) and read it again (D94)
    end
    alt Not valid, or already used
        A-->>C: 401 Unauthorized
    else Password changed since the first step (D94)
        A-->>C: 401 Unauthorized, sign in again (the code stays used)
    else 2FA reset or turned off in that moment (D94)
        A-->>C: 409 Conflict, sign in again (the code stays used)
    else Accepted
        TF->>SV: Sign in
        A-->>C: 200 OK with access and refresh tokens
    end

    Note over U,A: New recovery codes, or turning 2FA off
    C->>A: POST /api/auth/2fa/recovery-codes with a current code
    A-->>C: 200 OK with 10 new codes, the old set stops working
    C->>A: POST /api/auth/2fa/disable with the password and a current code
    alt Role requires 2FA
        A-->>C: 409 Conflict
    else Password or code wrong
        A-->>C: 400 Bad Request
    else Both right
        TF->>DB: Clear the secret and the recovery codes, add TwoFactorEvent Disabled
        A-->>C: 204 No Content
    end

    Note over AD,A: Admin reset of another account
    AD->>A: POST /api/admin/accounts/{email}/2fa/reset
    alt Own account
        A-->>AD: 400 Bad Request
    else Account not found
        A-->>AD: 404 Not Found
    else
        TF->>DB: Hold the account's row, clear the secret and recovery codes, revoke every refresh token, add TwoFactorEvent ResetByAdmin (Admin and time)
        A-->>AD: 204 No Content
    end

    Note over OP,DB: Break-glass, last Admin locked out
    OP->>OP: dotnet backend.dll reset-2fa <email> (shell on the server, server environment)
    OP->>TF: ResetByServerCommand(email), no web server started
    TF->>DB: Hold the account's row, clear the secret and recovery codes, revoke every refresh token, add TwoFactorEvent ResetByServerCommand
```

---

## 15. Confirm an Email Address

Nobody registers (flow 1) or applies with an ID (flow 9) without proving that the email address is theirs (D100). The email holds a 6-digit code and no link.

- **The code** works once, only with its own attempt, for 15 minutes and at most 5 tries. A newer code cancels it. Only a keyed hash is stored, and rows are deleted after 24 hours.
- **The proof** is a signed token for this one address, valid for 1 hour, with its own audience. It is not stored.
- **Limits:** 60 seconds between codes, 5 per address in an hour and 10 in a day, per IP address as for registrations and 100 in a day, and a total for the whole site (270 in a day). More answer 429 with a Retry-After header. What a test site keeps in its folder instead of sending it does not count in that total (D122).
- **The mail server (D122):** looking up its name, connecting and signing in are tried up to five times within 20 seconds. The email itself is handed over once.
- **Nothing is skipped:** when email is not set up, or cannot be sent, the answer is 503 and nobody registers.

```mermaid
sequenceDiagram
    actor S as Student
    participant C as Client
    participant A as API
    participant SV as EmailCodeService
    participant DB as DbContext
    participant M as Mail server

    S->>C: Choose the university, type the email
    C->>A: POST /api/auth/email-code (email, university, language)
    A->>SV: Send(request)
    SV->>DB: Same checks as a registration: university, domain, account, Pending application
    alt One of them refuses
        A-->>C: 400 Bad Request or 409 Conflict
    else Email is not set up
        A-->>C: 503 Service Unavailable
    else Accepted
        SV->>DB: Take the lock, count the codes of the address and of the site
        alt Over a limit
            A-->>C: 429 Too Many Requests
        else Within the limits
            SV->>DB: Add EmailConfirmation (hash of the code), release the lock
            SV->>M: The email with the code, over TLS
            alt Not sent
                SV->>DB: Delete the row, the last code still works
                A-->>C: 503 Service Unavailable
            else Sent
                SV->>DB: Cancel the address's older codes
                A-->>C: 200 OK (attempt ID, until when it works, when to ask again)
            end
        end
    end
    M-->>S: Email with the code
    S->>C: Type the code
    C->>A: POST /api/auth/email-code/confirm (attempt ID, code)
    A->>SV: Confirm(attempt ID, code)
    SV->>DB: Count the try, then read the attempt
    alt Unknown attempt
        A-->>C: 404 Not Found
    else Wrong, expired, used, replaced or tried too often
        A-->>C: 400 Bad Request (says which)
    else Right
        SV->>DB: Set ConfirmedAt
        A-->>C: 200 OK (email proof, valid for 1 hour)
    end
```

---

## 16. A Forgotten Password

Every role can choose a new password with a code sent to the account's email address (D103). The code comes from the same service as in flow 15, with the same lifetime, tries and limits; the limits are counted together.

- **Nobody learns who has an account.** For an address without an active account the answer, the limits and the time are the same (at least half a second, `EmailCodes:ResetAnswerMilliseconds`), but no email is sent and no code fits. The email goes out after the answer, so sending does not make it slower.
- **A code works only for its purpose:** one from a registration does not set a password, and the other way round.
- **The new password ends every session** of the account and every sign-in still in progress with the old one. It signs nobody in, and two-factor authentication stays on.
- An applicant whose ID application is still under review has no account yet, and gets no email.

```mermaid
sequenceDiagram
    actor U as User
    participant C as Client
    participant A as API
    participant SV as PasswordResetService
    participant DB as DbContext
    participant M as Mail server

    U->>C: Forgot your password? Type the email
    C->>A: POST /api/auth/password-reset (email, language)
    A->>SV: Send(request)
    alt Email is not set up
        A-->>C: 503 Service Unavailable
    else Set up
        SV->>DB: Is there an active account?
        SV->>DB: Take the lock, count the codes of the address and of the site
        alt Over a limit
            A-->>C: 429 Too Many Requests (after the same time)
        else Within the limits
            SV->>DB: Add EmailConfirmation (PasswordReset), cancel the older ones
            Note over SV,DB: Without an account: SendsEmail is false, and no code fits
            SV->>SV: Wait until half a second has passed
            A-->>C: 200 OK (attempt ID, until when it works, when to ask again)
            opt The address has an active account
                SV->>M: The email with the code, in the background
                M-->>U: Email with the code
            end
        end
    end
    U->>C: Type the code and the new password
    C->>A: POST /api/auth/password-reset/confirm (attempt ID, code, new password)
    Note over C,A: Against the password standard: 400 Bad Request, and the try does not count
    A->>SV: Confirm(request)
    SV->>DB: Count the try, then read the attempt
    alt Unknown attempt, or a code for something else
        A-->>C: 404 Not Found
    else Wrong, expired, used, replaced or tried too often, or the account was disabled
        A-->>C: 400 Bad Request (says which)
    else Right, but the new password contains the owner's name or email
        A-->>C: 400 Bad Request, and the code still works
    else Right
        SV->>DB: Hold the account's row, set ConfirmedAt and the new hash, revoke every refresh token
        A-->>C: 204 No Content
        U->>C: Sign in with the new password (flow 2)
    end
```

---

## 17. A Student's Profile, Skills and Setup

After the first sign-in the website leads a student through a short setup: the major (when the university has a list and none is chosen yet), the skills, done (D102). "Later" is always possible, and a card on the dashboard then reminds the student. The skills can be changed at any time on the profile page.

- **Only skills of the list.** It starts with common skills of every field and grows with the skills of challenges. A student gets a challenge's new skill only once that challenge has opened, so a skill that a check refused never reaches students.
- **Suggestions:** first the skills that open challenges of the student's field ask for, the most wanted first, then common ones of the field. At most 12, without those the student has.
- **Nobody else sees a student's skills.** The backend sends them to the text AI for the recommendations (flow 8).

```mermaid
sequenceDiagram
    actor S as Student
    participant C as Client
    participant A as API
    participant SV as StudentProfileService
    participant DB as DbContext

    S->>C: Sign in for the first time (flow 2, the answer says firstSignIn)
    C->>A: GET /api/students/me/profile
    A->>SV: Get(student)
    SV->>DB: Load the name, university, major, college and skills
    A-->>C: 200 OK (profile, whether the major may be chosen, whether the setup is finished)
    opt No major yet, and the university has a list
        S->>C: Choose the major
        C->>A: PUT /api/students/me/major (flow 13)
    end
    C->>A: GET /api/students/me/skill-suggestions
    A-->>C: 200 OK (up to 12 names)
    loop Search the list
        S->>C: Type a part of a name, in Arabic or English
        C->>A: GET /api/skills?search=
        A-->>C: 200 OK (skills a student can pick)
    end
    S->>C: Save
    C->>A: PUT /api/students/me/skills (the whole list, at most 20)
    A->>SV: SetSkills(student, names)
    SV->>DB: Hold the student's row, load the skills
    alt A name is not in the list
        A-->>C: 400 Bad Request (says which)
    else All are in the list
        SV->>DB: Remove and add StudentSkills
        A-->>C: 200 OK (profile)
    end
    C->>A: POST /api/students/me/setup/finish
    alt No skill yet
        A-->>C: 400 Bad Request
    else At least one
        SV->>DB: Set ProfileSetupCompleted
        A-->>C: 200 OK (profile)
    end
```

---

## 18. Notifications and Waiting Emails

An action that concerns somebody else tells them on the site (D104). `DOMAIN_MODEL_V2.md` lists who is told about what. Admins have numbers on their home page instead.

- **Saved together:** the service that does the action adds the notification to the same save. When the action fails, nobody is told.
- **The text** is written by the website from the kind, so it follows the chosen language, also for old notifications.
- **The bell** asks for the number once a minute while a page is open. Opening a notification marks it as read. "Mark all as read" names the newest one that is shown, so one that came in the meantime stays unread.
- **The upkeep** runs every 5 minutes: it tells evaluators about challenges whose deadline has passed with solutions to score, once per deadline, and deletes what is older than 90 days.
- **Emails without a code** (so far only "there is a decision about your application") wait in a table. Codes may use all of the day's emails (270); the others go out only while fewer than 170 were sent in the last 24 hours. They wait up to 7 days.

```mermaid
sequenceDiagram
    actor U as User
    actor O as Another user
    participant C as Client
    participant A as API
    participant SV as Service of the action
    participant N as NotificationService
    participant W as Workers
    participant DB as DbContext
    participant M as Mail server

    O->>A: An action, for example an invitation to a team (flow 4)
    A->>SV: Do it
    SV->>DB: Add the Notification for the user, save it with the action
    A-->>O: 200 OK

    loop Once a minute while a page is open
        C->>A: GET /api/notifications/unread
        A-->>C: 200 OK (how many)
    end
    U->>C: Open the bell
    C->>A: GET /api/notifications (page, only unread ones or all)
    A->>N: List(user)
    N->>DB: Load the user's own, the newest first
    A-->>C: 200 OK (kind, names, target, read or not)
    alt Open one
        U->>C: Click it
        C->>A: POST /api/notifications/{id}/read
        N->>DB: Set ReadAt
        A-->>C: 200 OK (how many are left), or 404 when it is not the user's
        C-->>U: The page it is about
    else Mark all as read
        C->>A: POST /api/notifications/read (up to which one)
        N->>DB: Set ReadAt up to that one
        A-->>C: 200 OK (how many are left)
    end

    loop Every 5 minutes
        W->>DB: Challenges whose deadline has passed with solutions to score, not told yet
        W->>DB: Add a Notification for each of their evaluators
        W->>DB: Delete notifications older than 90 days
    end

    loop Every minute
        W->>DB: Take the lock, count the emails of the last 24 hours
        alt No room beside the emails kept for codes
            W->>W: Wait for the next minute
        else Room, and an OutgoingEmail waits
            W->>DB: Mark the oldest as sent, release the lock
            W->>M: The email, over TLS
            opt Refused, or the server cannot be reached
                W->>DB: Try again later (5, 10, 20 minutes, at most 6 hours)
            end
        end
    end
```

---

## 19. A Lost Phone: Two-Factor Authentication Reset by Email

A student or an evaluator who lost the phone and the recovery codes can have two-factor authentication turned off without an Admin (D108). It needs the password and a code from the account's mailbox, and it happens only 48 hours later (`TwoFactor:ResetWait`). Admins and Representatives still go to an Admin (flow 14), because their accounts control other people's data.

- **The owner is told before it counts.** The second email has the time and a link to cancel. If it cannot be sent, nothing is saved, not even that the code was used.
- **Opening the link changes nothing,** because programs that check emails for viruses open links by themselves. The page behind it has a button, and only that cancels.
- **Whoever finds the phone or a recovery code** signs in with it, and the request ends.
- **The mailbox alone is not enough:** for 7 days after a new password by email (flow 16, `TwoFactor:NoResetAfterNewPassword`) nobody can ask for this, and a new password ends a request that waits.
- **The code** comes from the same service as in flow 15, with the same lifetime, tries and limits, and works only for this.

```mermaid
sequenceDiagram
    actor U as Student or evaluator
    participant C as Client
    participant A as API
    participant SV as TwoFactorResetService
    participant DB as DbContext
    participant M as Mail server

    U->>C: Sign in with the password (flow 2, the answer says Required)
    U->>C: Lost your phone and your recovery codes?
    C->>A: POST /api/auth/2fa/reset (2FA token, language)
    A->>SV: SendCode(account)
    alt Another role, a request already waits, or a new password by email in the last 7 days
        A-->>C: 409 Conflict
    else Email is not set up, or the email cannot be sent
        A-->>C: 503 Service Unavailable
    else Over a limit
        A-->>C: 429 Too Many Requests
    else
        SV->>DB: Add EmailConfirmation (TwoFactorReset), cancel the older ones
        SV->>M: The email with the code
        M-->>U: Email with the code
        A-->>C: 200 OK (attempt ID, until when it works, when to ask again)
    end
    U->>C: Type the code
    C->>A: POST /api/auth/2fa/reset/confirm (attempt ID, code, language)
    A->>SV: Confirm(request)
    SV->>DB: Count the try, then read the attempt
    alt Unknown attempt, or a code for something else
        A-->>C: 404 Not Found
    else Wrong, expired, used, replaced or tried too often, or the account was disabled
        A-->>C: 400 Bad Request (says which)
    else Right
        SV->>DB: Hold the account's row, use the code, add TwoFactorReset, TwoFactorEvent ResetRequested and the count of the email
        SV->>M: The email with the time and the link
        alt It cannot be sent
            SV->>DB: Roll everything back
            A-->>C: 503 Service Unavailable, the same code still works
        else Sent
            SV->>DB: Commit
            M-->>U: Email with the time and the link
            A-->>C: 200 OK (when it takes effect)
        end
    end

    alt The link in the email
        U->>C: Open the link (nothing happens), press the button
        C->>A: POST /api/auth/2fa/reset/cancel (the secret from the link)
        A->>SV: Cancel(secret)
        alt Unknown secret, or ended more than 30 days ago
            A-->>C: 404 Not Found
        else Two-factor authentication is already off
            A-->>C: 409 Conflict
        else
            SV->>DB: Set CancelledAt if it still waits, add TwoFactorEvent ResetCancelled
            A-->>C: 204 No Content
        end
    else A valid code or recovery code at the sign-in (flow 14), or a new password by email (flow 16)
        A->>DB: Set CancelledAt, add TwoFactorEvent ResetCancelled
    else Nobody cancels
        loop Every minute, and at startup
            SV->>DB: Requests whose time has come
            SV->>DB: Hold the account's row, set DoneAt if it still waits, clear the secret and recovery codes, revoke every refresh token, add TwoFactorEvent ResetByOwner
        end
        U->>C: Sign in with the password alone, and set it up again in the Settings
    end
```

---

## 20. A Photo or a Profile Background

Every signed-in user can have both (D124). The backend makes its own images from the upload and keeps nothing else of it. There is no address for a person's picture: an answer that shows the person carries a ticket, which works only for the account that got the answer, for one to two hours.

```mermaid
sequenceDiagram
    autonumber
    actor U as User
    participant C as Client
    participant A as API
    participant S as PictureService
    participant FS as Picture folder
    participant DB as Database

    U->>C: Choose a picture on the profile page
    C->>A: PUT /api/account/pictures/Photo (form field Picture)
    A->>S: UploadAsync
    alt More than 10 uploads in one hour
        S-->>A: Refused
        A-->>C: 429 with the time to wait
    else Not a JPEG, PNG or WebP by its content, too small, too many pixels, or damaged
        S-->>A: Refused
        A-->>C: 400 with the reason, nothing changed
    else A picture
        S->>S: Decode, turn it upright, crop the middle, save two sizes as WebP
        S->>FS: Write both under a new random name
        S->>DB: Save the name in AccountPictures
        S->>FS: Delete the files of the picture before
        A-->>C: 200 with new tickets for both pictures
    end

    Note over U,DB: Somebody who may see this person
    U->>C: Open the team page
    C->>A: GET /api/teams/{id}
    A->>DB: The team, then the photos of the people in the answer
    A-->>C: The team, with a ticket for each photo (never a student's photo for an evaluator)
    C->>A: GET /api/pictures/{ticket}?size=Small
    A->>S: Check the signature, the hour and the account of the ticket
    alt Valid, and the picture is still there
        S->>FS: Read the image
        A-->>C: 200 image/webp, no-store
    else
        A-->>C: 404, the initials are shown
    end

    Note over U,DB: An Admin removes an unsuitable picture
    U->>C: Open the account's pictures, remove one
    C->>A: DELETE /api/admin/accounts/{email}/pictures/Photo
    S->>DB: Delete the row, add a Notification for the owner
    S->>FS: Delete the files
    A-->>C: 200 with the pictures that are left
```

---

## 21. Archiving, Restoring and Permanently Deleting an Account

Two ways in which an Admin closes an account (D130). Archiving hides it and keeps everything. Deleting is for when the person asks for it, and cannot be undone. Neither works for the Admin's own account, the last Admin who can sign in, or a university's lead.

```mermaid
sequenceDiagram
    autonumber
    actor AD as Admin
    participant C as Client
    participant A as API
    participant S as AccountArchiveService
    participant FS as File storage
    participant DB as Database

    AD->>C: Archive an account in the list, confirm
    C->>A: POST /api/admin/accounts/{email}/archive
    A->>S: ArchiveAsync
    S->>DB: Hold the rows of all active Admins (for an Admin's account) and the account's row
    alt Admin's own account
        A-->>C: 400 Bad Request
    else Account not found, or deleted
        A-->>C: 404 Not Found
    else The last Admin who can sign in, or a university's lead
        A-->>C: 409 with what to do first
    else
        S->>DB: Set ArchivedAt, IsActive false, revoke all refresh tokens
        A-->>C: 200, the account is in no list any more
    end

    Note over AD,DB: Restore
    C->>A: GET /api/admin/accounts?archived=true
    A-->>C: The archived accounts
    C->>A: POST /api/admin/accounts/{email}/restore
    S->>DB: Clear ArchivedAt, IsActive true
    A-->>C: 200, its owner signs in with the same password as before

    Note over AD,DB: Delete permanently, because the owner asked for it
    AD->>C: Read what goes and what stays, type the account's email
    C->>A: DELETE /api/admin/accounts/{email}
    A->>S: DeleteAsync, with the same rules as for archiving
    S->>DB: Leave the teams without a submission, hand over the lead, withdraw offers that wait
    S->>FS: Delete the pictures of the university ID
    Note over S,FS: If one cannot be deleted, nothing is changed and the answer is 500
    S->>DB: Delete the application, pictures, skills, notifications, sessions, codes and emails that wait
    alt Nothing shared points to the person
        S->>DB: Delete the profile and the account
    else Submissions, reviews, challenges, answered offers or conversations
        S->>DB: Keep the name, organization and role, replace the email with a random address, clear the rest
    end
    S->>FS: Delete the photo and the background
    A-->>C: 204 No Content
```

At startup and once a day a job deletes files older than an hour that no row names, for example after a restore.

---

## 22. A Company's Challenge Together With a University

A company's challenge for the students of one partner university is a collaboration of the two (D135). The university is asked once the challenge has passed the check, and students see it only after the university has accepted.

- **Who answers:** the university's lead. Its college representatives read the request. An Admin answers while the university has no active lead, and sees on the home page that such a request waits.
- **What is answered:** the revision of the text that was read. When the company has changed the challenge meanwhile, the answer is refused with 409, and the page shows the new text.
- **One at a time:** answering, editing, withdrawing, closing and an Admin's decisions hold the challenge's row, so none of them overlap.
- **The company, before the first team exists:** it can ask another university, or open the challenge to all students. The university that was asked, or had accepted, is told.
- **The university, after accepting:** it cannot cancel by itself. It contacts support (flow 11), and an Admin can close the challenge. The page says so before the lead accepts. When the challenge is closed before its deadline, by the company or an Admin, the lead is told (D136).
- **Not affected:** a university's own challenge for its students, and challenges that were open before this rule. Those stay open, and no page calls them a collaboration.

```mermaid
sequenceDiagram
    autonumber
    actor CO as Company
    actor L as University's lead (or an Admin when there is none)
    participant A as API
    participant CS as ChallengeService
    participant S as CollaborationService
    participant DB as DbContext

    CO->>A: POST /api/challenges for one university (flow 3)
    A->>CS: The template rules and the AI check
    alt The check blocks it, or the AI service is down
        CS->>DB: Blocked or PendingReview, no request
        Note over CS,DB: An Admin who approves it sends the request (flow 10)
    else It passes
        CS->>DB: PendingUniversity, a Collaboration (Pending), a notification for the lead
    end

    L->>A: GET /api/challenges/{id}/collaboration
    A->>S: GetAsync
    A-->>L: The request, and whether this account can answer it
    L->>A: GET /api/challenges/{id} (the full challenge with its revision)

    alt Accept
        L->>A: POST /api/challenges/{id}/collaboration/accept with the revision
        A->>S: AcceptAsync
        S->>DB: Begin a transaction and hold the challenge's row
        alt Not the lead, or an Admin although there is an active lead
            A-->>L: 403 Forbidden or 409 Conflict
        else Answered or taken back already, changed since it was read, or being checked again
            A-->>L: 409 Conflict
        else Deadline has passed, or the university is no longer a partner
            A-->>L: 409 Conflict
        else
            S->>DB: Accepted, the challenge is Open, a notification for the company, commit
            A-->>L: 200 OK
        end
        Note over CO,L: Card and page show both names. Students of the university form teams (flow 4)
    else Decline
        L->>A: POST /api/challenges/{id}/collaboration/decline with the revision and a reason
        A->>S: DeclineAsync, with the same checks but without the last one
        S->>DB: Declined, the challenge is DeclinedByUniversity, a notification for the company
        A-->>L: 200 OK
    end

    opt Declined, or still waiting
        CO->>A: PUT /api/challenges/{id} for another university, for all students, or changed for the same one
        A->>CS: UpdateAsync, with the checks (flow 10)
        CS->>DB: The old request is Cancelled if it was waiting, a new Collaboration for the other university
        CO->>A: POST /api/challenges/{id}/withdraw
        A->>CS: WithdrawAsync
        CS->>DB: Withdrawn (final), the waiting request is Cancelled, a notification for the lead<br/>(when an Admin withdraws it, also for the company, D136)
    end

    opt Accepted
        CO->>A: PUT /api/challenges/{id}
        A->>CS: The checks again, the acceptance stays
        CS->>DB: Open with the new text, a notification for the lead
        L->>A: GET /api/challenges/{id}/collaboration
        A->>S: The teams (a college representative: those of its college), which have submitted, the winner
        A-->>L: 200 OK, read only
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
| 9 | Student application with ID proof (image checks, rate limit, AI flag, optional major), Admin review with the image and a required rejection note, checking and correcting the major, approval linking or creating the university, deleting a rejected application, retention job | Applicant, Admin, AI service | `StudentVerification`, `Account`, `Student`, `Organization`, `Major` |
| 10 | Edit or close a challenge, with re-check, Admin edit, unblock and manual check | Representative or evaluator, Admin, AI service | `Challenge`, `ChallengeCategory` |
| 11 | Real-time support thread: open in a college or university-wide (optionally reporting a student), college-scoped access with the lead and shared staff, hub groups and events, move between scopes, assign, close and reopen | Representative (college or lead), Admin | `SupportThread`, `SupportMessage`, `Student`, `College` |
| 12 | Refresh a session, log out, change the password, disable an account | All roles, Admin | `RefreshToken`, `Account` |
| 13 | Set up a university: organization, lead, colleges, college representatives, majors, students' first pick, changing majors and transfers between colleges, the student list, moving representatives, replacing the lead (moving or removing the old one) | Admin, university lead, college representatives, student | `Organization`, `Representative`, `Account`, `College`, `Major`, `Student`, `MajorTransfer` |
| 14 | Two-factor authentication: setup with a QR code, sign-in with a code or a recovery code, replay protection, new recovery codes, turning it off, Admin reset, break-glass server command | All roles (required for Admins and Representatives), Admin, server operator | `Account`, `TwoFactorRecoveryCode`, `TwoFactorEvent`, `RefreshToken` |
| 15 | Confirm an email address with a code, before a registration or an ID application | Student, applicant, mail server | `EmailConfirmation`, `Organization`, `Account`, `StudentVerification` |
| 16 | Choose a new password with a code by email | All roles, mail server | `EmailConfirmation`, `Account`, `RefreshToken` |
| 17 | A student's profile, skills and the setup after the first sign-in | Student | `Student`, `StudentSkill`, `Skill`, `Major`, `Challenge` |
| 18 | Notifications on the site, and emails that wait for room | Student, representative, evaluator, mail server | `Notification`, `OutgoingEmail`, `EmailConfirmation`, `Challenge` |
| 19 | A lost phone: two-factor authentication turned off with the password, a code by email and a wait of 48 hours; the link that cancels | Student, evaluator, mail server | `TwoFactorReset`, `TwoFactorEvent`, `EmailConfirmation`, `Account`, `OutgoingEmail` |
| 20 | Upload, replace, remove and show a photo or a profile background; removal by an Admin | All roles, Admin | `AccountPicture`, `Notification`, `Account` |
| 21 | Archive, restore and permanently delete an account | Admin | `Account`, the profiles, and everything that belongs to the person |
| 22 | A company's challenge together with a university: request, accept or decline, another university, withdraw, follow it | Company, the university's lead, Admin | `Collaboration`, `Challenge`, `Notification`, `Team`, `Submission` |

---

## Endpoint Index

Every endpoint of the API, who may call it and the flow above it belongs to. "Who" names the role the endpoint checks first; the service then checks the scope (own organization, own college, own team), and answers 403 or 404 outside it. Request and response bodies are in Swagger (development only). A new or changed endpoint is added here in the same commit (`CLAUDE.md`).

### Accounts and sessions

| Endpoint | Who | Flow | Purpose |
| :--- | :--- | :--- | :--- |
| `POST /api/auth/email-code` | Anyone | 15 | Send a code to an email address, before registering or applying |
| `POST /api/auth/email-code/confirm` | Anyone | 15 | Give the code and get the email proof |
| `POST /api/auth/password-reset` | Anyone | 16 | Send a code for a new password; the same answer for every address |
| `POST /api/auth/password-reset/confirm` | Anyone | 16 | Set the new password with the code; ends every session of the account |
| `POST /api/auth/register` | Anyone | 1 | Register a student of a partner university |
| `POST /api/auth/login` | Anyone | 2 | Sign in; answers with tokens, a two-factor step, or the state of an ID application |
| `POST /api/auth/refresh` | Anyone with a refresh token | 12 | Swap a refresh token for a new pair; within 10 seconds of the swap, the same new one again |
| `POST /api/auth/logout` | Anyone with a refresh token | 12 | End one session |
| `POST /api/auth/password` | Any signed-in user | 12 | Change the password; ends the other sessions |
| `GET /api/auth/me` | Any signed-in user | 2 | The account and its profile; for a student also the major, its college, and whether they may still choose the major themselves (D101) |
| `GET /api/auth/2fa` | Any signed-in user | 14 | Whether two-factor authentication is on or required, and how many recovery codes are left |
| `POST /api/auth/2fa/setup` | Any signed-in user, or a setup token | 14 | Start setup: QR code and key |
| `POST /api/auth/2fa/confirm` | Any signed-in user, or a setup token | 14 | Confirm the first code; returns the recovery codes |
| `POST /api/auth/2fa/verify` | A two-factor token | 14 | Finish signing in with a code or a recovery code |
| `POST /api/auth/2fa/reset` | A two-factor token of a student or evaluator | 19 | After a lost phone: send the code to the account's email |
| `POST /api/auth/2fa/reset/confirm` | Anyone with the attempt's ID | 19 | Give the code; two-factor authentication is turned off 48 hours later |
| `POST /api/auth/2fa/reset/cancel` | Anyone with the secret from the email | 19 | Cancel that |
| `POST /api/auth/2fa/recovery-codes` | Any signed-in user | 14 | Replace the recovery codes |
| `POST /api/auth/2fa/suggestion/dismiss` | Any signed-in user | 14 | Do not suggest two-factor authentication to this account again (D123) |
| `GET /api/account/pictures` | Any signed-in user | 20 | Tickets for the own photo and background (D124) |
| `PUT /api/account/pictures/{kind}` | Any signed-in user | 20 | Upload or replace one (`Photo` or `Background`; at most 10 an hour) |
| `DELETE /api/account/pictures/{kind}` | Any signed-in user | 20 | Remove one |
| `GET /api/pictures/{ticket}` | The account that got the ticket | 20 | The image in WebP; `size` is `Small` or `Large` |
| `POST /api/auth/2fa/disable` | Any signed-in user | 14 | Turn it off (roles that may) |
| `GET /api/admin/staff` | Admin | 12 | List the Admins |
| `POST /api/admin/staff` | Admin | 12 | Add an Admin |
| `PUT /api/admin/staff/{id}` | Admin | 12 | Change an Admin's name and job title |
| `GET /api/admin/accounts` | Admin | 12, 21 | Every account, with search, filters and pages; the archived ones with `archived=true` |
| `POST /api/admin/accounts/{email}/disable` | Admin | 12 | Disable an account and end its sessions |
| `POST /api/admin/accounts/{email}/enable` | Admin | 12 | Enable it again |
| `POST /api/admin/accounts/{email}/archive` | Admin | 21 | Archive an account: no sign-in, in no list |
| `POST /api/admin/accounts/{email}/restore` | Admin | 21 | Restore an archived account |
| `DELETE /api/admin/accounts/{email}` | Admin | 21 | Delete an account permanently, when its owner asked for it |
| `POST /api/admin/accounts/{email}/2fa/reset` | Admin | 14 | Reset another account's two-factor authentication |
| `GET /api/admin/accounts/{email}/pictures` | Admin | 20 | Tickets for the photo and background of an account |
| `DELETE /api/admin/accounts/{email}/pictures/{kind}` | Admin | 20 | Remove one; the owner gets a notification |

### Student applications with an ID

| Endpoint | Who | Flow | Purpose |
| :--- | :--- | :--- | :--- |
| `GET /api/universities` | Anyone | 9 | Search the university list |
| `POST /api/verifications` | Anyone | 9 | Apply with a student ID image |
| `GET /api/verifications` | Admin | 9 | List applications |
| `GET /api/verifications/{id}` | Admin | 9 | One application with the email's other attempts |
| `GET /api/verifications/{id}/proof` | Admin | 9 | The ID image, while it is kept |
| `PUT /api/verifications/{id}/review` | Admin | 9 | Approve or reject |
| `DELETE /api/verifications/{id}` | Admin | 9 | Delete a rejected application permanently |

### Organizations, colleges and majors

| Endpoint | Who | Flow | Purpose |
| :--- | :--- | :--- | :--- |
| `GET /api/organizations` | Admin | 13 | List organizations |
| `POST /api/organizations` | Admin | 13 | Add a company or university |
| `GET /api/organizations/{id}` | Representative (own), Admin | 13 | One organization with its representatives and evaluators |
| `PUT /api/organizations/{id}` | Admin | 13 | Change an organization |
| `POST /api/organizations/{id}/representatives` | University lead, Admin | 13 | Add a representative |
| `PUT /api/organizations/{id}/representatives/{representativeId}` | University lead, Admin | 13 | Rename a representative |
| `PUT /api/organizations/{id}/representatives/{representativeId}/college` | University lead, Admin | 13 | Move a representative to another college |
| `PUT /api/organizations/{id}/representatives/{representativeId}/active` | University lead, Admin | 13 | Disable or enable a representative |
| `PUT /api/organizations/{id}/lead` | Admin | 13 | Appoint a new lead |
| `POST /api/organizations/{id}/evaluators` | Representative (as in D64), Admin | 13 | Add an evaluator |
| `PUT /api/organizations/{id}/evaluators/{evaluatorId}` | Representative (as in D64), Admin | 13 | Rename an evaluator |
| `PUT /api/organizations/{id}/evaluators/{evaluatorId}/active` | Representative (as in D64), Admin | 13 | Disable or enable an evaluator |
| `GET /api/universities/{universityId}/colleges` | Anyone | 13 | Colleges with their majors |
| `POST /api/universities/{universityId}/colleges` | University lead, Admin | 13 | Add a college |
| `PUT /api/universities/{universityId}/colleges/{collegeId}` | University lead, Admin | 13 | Rename a college |
| `POST /api/colleges/{collegeId}/majors` | Representative (own college or lead), Admin | 13 | Add a major |
| `PUT /api/colleges/{collegeId}/majors/{majorId}` | Representative (own college or lead), Admin | 13 | Rename a major or change its category |
| `DELETE /api/colleges/{collegeId}/majors/{majorId}` | Representative (own college or lead), Admin | 13 | Remove an unused major |
| `GET /api/universities/{universityId}/students` | Representative (own scope), Admin | 13 | Read-only student list |
| `PUT /api/students/me/major` | Student | 13 | Pick a major, once |
| `GET /api/students/me/profile` | Student | 17 | The student's own profile with the skills |
| `PUT /api/students/me/skills` | Student | 17 | Replace the student's skills |
| `GET /api/students/me/skill-suggestions` | Student | 17 | Up to 12 skills that fit the student's field |
| `POST /api/students/me/setup/finish` | Student | 17 | Finish the setup; needs one skill |
| `PUT /api/universities/{universityId}/students/{email}/major` | Representative (own scope), Admin | 13 | Change a student's major |
| `GET /api/universities/{universityId}/major-transfers` | Representative (own scope), Admin | 13 | List transfers |
| `POST /api/universities/{universityId}/major-transfers` | College representative | 13 | Ask to move a student to another college |
| `PUT /api/universities/{universityId}/major-transfers/{id}/accept` | Receiving college, lead, Admin | 13 | Accept a transfer |
| `PUT /api/universities/{universityId}/major-transfers/{id}/decline` | Receiving college, lead, Admin | 13 | Decline a transfer |
| `PUT /api/universities/{universityId}/major-transfers/{id}/cancel` | Requesting college, lead, Admin | 13 | Cancel a pending transfer |

### Challenges, categories and skills

| Endpoint | Who | Flow | Purpose |
| :--- | :--- | :--- | :--- |
| `GET /api/challenges` | Any signed-in user | 8, 10 | Browse, search and filter what the user may see; `mine=true` for the own organization |
| `GET /api/challenges/recommended` | Student | 8 | Challenges ranked for the student |
| `GET /api/challenges/{id}` | Any signed-in user | 3, 10 | One challenge |
| `POST /api/challenges` | Representative, Evaluator | 3, 22 | Post a challenge |
| `PUT /api/challenges/{id}` | Representative, Evaluator, Admin | 10, 22 | Edit a challenge; for a company's also who it is for, until the first team exists (D135) |
| `POST /api/challenges/{id}/close` | Representative, Evaluator, Admin | 10 | Close an open one to new submissions; 409 when it is not open (D118). It tells those it concerns (D136) |
| `POST /api/challenges/{id}/withdraw` | Representative, Evaluator, Admin | 22 | Give up a challenge that waits for a university or was declined; final (D135). It tells those it concerns (D136) |
| `GET /api/collaborations` | Representative, Admin | 22 | The requests to the own university; for Admins all, with `withoutLead=true` those that an Admin has to answer |
| `GET /api/challenges/{id}/collaboration` | Representative of the university, Admin | 22 | The last request about a challenge and, once accepted, its teams, their submissions and the winner |
| `POST /api/challenges/{id}/collaboration/accept` | University lead, Admin without one | 22 | Accept; the challenge opens to the university's students |
| `POST /api/challenges/{id}/collaboration/decline` | University lead, Admin without one | 22 | Decline with a reason |
| `PUT /api/challenges/{id}/categories` | Representative, Evaluator, Admin | 3, 10 | Choose its categories |
| `POST /api/challenges/{id}/unblock` | Admin | 10 | Open a blocked challenge, or send it to its university (D135) |
| `PUT /api/challenges/{id}/manual-review` | Admin | 10 | Open or block a challenge that waits for review; an approved one may go to its university first (D135) |
| `GET /api/categories` | Any signed-in user | 3 | List categories |
| `POST /api/categories` | Admin | 3 | Add a category |
| `PUT /api/categories/{id}` | Admin | 3 | Rename a category |
| `GET /api/skills` | Any signed-in user | 3, 17 | Search the list of skills; `inUse=true` gives those that open challenges ask for. A student gets only skills they can pick |
| `POST /api/ai/index-sync` | Admin | 8 | Re-send published challenges the text AI is missing |

### Teams and submissions

| Endpoint | Who | Flow | Purpose |
| :--- | :--- | :--- | :--- |
| `POST /api/challenges/{challengeId}/teams` | Student | 4 | Form a team for a challenge |
| `GET /api/teams` | Student | 4 | The student's teams |
| `GET /api/teams/{id}` | Members, deciding Representative, Admin | 4 | One team |
| `PUT /api/teams/{id}` | Team leader | 4 | Rename the team |
| `POST /api/teams/{id}/invitations` | Team leader | 4 | Invite a student |
| `DELETE /api/teams/{id}/invitations/{invitationId}` | Team leader | 4 | Cancel an invitation |
| `DELETE /api/teams/{id}/members/{email}` | Team leader | 4 | Remove a member |
| `POST /api/teams/{id}/leave` | Team member | 4 | Leave the team |
| `GET /api/invitations` | Student | 4 | The student's pending invitations |
| `POST /api/invitations/{id}/accept` | Student | 4 | Accept an invitation |
| `POST /api/invitations/{id}/decline` | Student | 4 | Decline an invitation |
| `POST /api/teams/{id}/representation` | Team leader | 4 | Ask to represent the university |
| `DELETE /api/teams/{id}/representation` | Team leader | 4 | Withdraw the request |
| `GET /api/representation-requests` | Representative (as in D66) | 4 | Requests to decide |
| `POST /api/teams/{id}/representation/approve` | Representative (as in D66) | 4 | Approve a request |
| `POST /api/teams/{id}/representation/decline` | Representative (as in D66) | 4 | Decline a request |
| `POST /api/challenges/{challengeId}/submissions` | Team member | 5 | Submit the team's solution |
| `GET /api/challenges/{challengeId}/submissions` | Representative, Evaluator, Admin | 5 | A challenge's submissions |
| `GET /api/submissions/mine` | Student | 5 | Submissions the student is recorded in |
| `GET /api/submissions/{id}` | Recorded members, Representative, Evaluator, Admin | 5 | One submission |
| `PUT /api/submissions/{id}` | Recorded member | 5 | Replace the solution link |

### Evaluation, rewards and job offers

| Endpoint | Who | Flow | Purpose |
| :--- | :--- | :--- | :--- |
| `POST /api/submissions/{id}/review` | Evaluator | 6 | Start reviewing |
| `POST /api/submissions/{id}/evaluations` | Evaluator | 6 | Score with two feedback texts |
| `GET /api/submissions/{id}/evaluations` | Representative, Evaluator, Admin | 6 | A submission's evaluations |
| `PUT /api/evaluations/{evaluationId}` | Evaluator | 6 | Change the own evaluation |
| `GET /api/submissions/{id}/feedback` | Recorded member | 6 | Feedback texts after the result |
| `POST /api/submissions/{id}/reject` | Evaluator | 6 | Reject an invalid submission |
| `PUT /api/submissions/{id}/rejection-feedback` | Evaluator | 6 | Add or change its feedback |
| `POST /api/submissions/{id}/winner` | Evaluator | 6 | Select the winner and grant rewards |
| `PUT /api/rewards/{rewardId}` | Admin | 6, 7 | Change a reward |
| `DELETE /api/rewards/{rewardId}` | Admin | 6, 7 | Delete a reward |
| `POST /api/job-offers` | Representative, Evaluator (company) | 7 | Send a job offer |
| `GET /api/job-offers` | Representative, Evaluator (company), Admin | 7 | Offers sent, with every answer |
| `GET /api/job-offers/{id}` | Representative, Evaluator (company), Admin | 7 | One sent offer |
| `GET /api/job-offers/received` | Student | 7 | Offers received |
| `PUT /api/job-offers/{id}/response` | Student | 7 | Accept or decline |
| `POST /api/job-offers/{id}/withdraw` | Representative (company), Admin | 7 | Withdraw it from those who have not answered |

### Support

| Endpoint | Who | Flow | Purpose |
| :--- | :--- | :--- | :--- |
| `POST /api/support/threads` | Representative, Admin | 11 | Open a thread |
| `GET /api/support/threads` | Representative, Admin | 11 | The threads the user may see |
| `GET /api/support/threads/{id}` | Representative, Admin | 11 | One thread with its messages |
| `POST /api/support/threads/{id}/messages` | Representative, Admin | 11 | Send a message |
| `PUT /api/support/threads/{id}/assign` | Admin | 11 | Assign the thread to an Admin |
| `PUT /api/support/threads/{id}/close` | Admin | 11 | Close it |
| `PUT /api/support/threads/{id}/reopen` | Admin | 11 | Reopen it |
| `PUT /api/support/threads/{id}/scope` | Representative, Admin | 11 | Move it between a college and university-wide |

### Numbers

| Endpoint | Who | Flow | Purpose |
| :--- | :--- | :--- | :--- |
| `GET /api/statistics` | Any signed-in user | none | The numbers for the home page of the own role, kept for one minute (D105) |

### Notifications

| Endpoint | Who | Flow | Purpose |
| :--- | :--- | :--- | :--- |
| `GET /api/notifications` | Student, Representative, Evaluator | 18 | The own notifications in pages, the newest first; `unread=true` gives only the unread ones |
| `GET /api/notifications/unread` | Student, Representative, Evaluator | 18 | How many are unread |
| `POST /api/notifications/{id}/read` | Student, Representative, Evaluator | 18 | Mark one as read |
| `POST /api/notifications/read` | Student, Representative, Evaluator | 18 | Mark everything up to one of them as read |

### Outside the API routes

| Path | Who | Flow | Purpose |
| :--- | :--- | :--- | :--- |
| `/hubs/support` | Representative, Admin | 11 | The SignalR hub for live support threads (`JoinThread`, `LeaveThread`, `SendMessage`) |
| `GET /health` | Anyone (limited per address) | none | State of the database and the AI services for hosts and monitoring (D77) |
| `/swagger`, `/openapi/v1.json` | Anyone, in Development only | none | API documentation |
| `dotnet backend.dll reset-2fa <email>` | A shell on the server | 14 | Two-factor reset for a locked-out last Admin; not reachable over HTTP (D86) |
| `dotnet backend.dll send-test-email <address> [ar\|en]` | A shell on the server | none | Sends a test email and shows the mail server's answer (D100) |
| `dotnet backend.dll check-email-server [times]` | A shell on the server | none | Connects to the mail server and signs in, without sending an email (D122) |
