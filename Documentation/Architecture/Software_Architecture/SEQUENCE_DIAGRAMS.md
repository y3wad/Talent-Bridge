# TalentBridge Sequence Diagrams

This document shows how the main flows of **TalentBridge** run through the ASP.NET Core backend, from the client request to the PostgreSQL database. The flows follow the modules in `FUNCTION_DIAGRAM.md` and use the entities from `DATABASE_SCHEMA.md` and `DOMAIN_MODEL.md`.

- **Backend:** ASP.NET Core (C#), layered as Controller, Service, and EF Core `DbContext`
- **Database:** PostgreSQL
- **Participants:** `Client` is the web or mobile app, `API` is the controller, `Service` holds the business rules, and `DB` is the EF Core `DbContext` with PostgreSQL behind it.

> Keep this document synchronized with `FUNCTION_DIAGRAM.md` whenever a flow, rule, or entity changes.

---

## 1. Student Registration

The email must match the `EmailDomain` of the chosen university. The email is also the primary key, so it is normalized (trimmed, lowercase) before it is checked or saved.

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
    alt Email domain does not match EmailDomain
        SV-->>A: Validation error
        A-->>C: 400 Bad Request
    else Domain matches
        SV->>DB: Find student by Email
        DB-->>SV: null or existing student
        alt Email already registered
            SV-->>A: Conflict
            A-->>C: 409 Conflict
        else Email is free
            SV->>SV: Hash password
            SV->>DB: Add Student and SaveChanges
            DB-->>SV: Saved
            SV-->>A: Student created
            A-->>C: 201 Created
        end
    end
    C-->>S: Show result
```

---

## 2. Login

```mermaid
sequenceDiagram
    actor S as Student
    participant C as Client
    participant A as API
    participant SV as AuthService
    participant DB as DbContext

    S->>C: Enter email and password
    C->>A: POST /api/auth/login
    A->>SV: Login(request)
    SV->>DB: Find student by Email
    DB-->>SV: Student or null
    alt Student not found or password hash does not match
        SV-->>A: Invalid credentials
        A-->>C: 401 Unauthorized
    else Credentials are valid
        SV->>SV: Create access token with Email and Role
        SV-->>A: Token
        A-->>C: 200 OK with token
    end
    C-->>S: Open dashboard or show error
```

---

## 3. Company Posts a Challenge

A challenge is either `Public` or directed at one university through `TargetUniversityId`. It is created with a new `Guid` and `CompletedByTeamId` left null.

```mermaid
sequenceDiagram
    actor R as Company Representative
    participant C as Client
    participant A as API
    participant SV as ChallengeService
    participant DB as DbContext

    R->>C: Fill in challenge form
    C->>A: POST /api/challenges
    A->>A: Check authorization
    A->>SV: CreateChallenge(request)
    SV->>DB: Load company Organization
    DB-->>SV: Organization
    alt Organization is not a Company
        SV-->>A: Forbidden
        A-->>C: 403 Forbidden
    else Organization is a Company
        opt Visibility is University
            SV->>DB: Check TargetUniversityId is a University
            DB-->>SV: Organization
        end
        SV->>SV: Create Challenge with new Guid and null CompletedByTeamId
        SV->>DB: Add Challenge and SaveChanges
        DB-->>SV: Saved
        SV-->>A: Challenge
        A-->>C: 201 Created
    end
    C-->>R: Show challenge
```

---

## 4. Student Creates a Team and Adds a Member

`Team` is the aggregate root. Its constructor adds the creator as `Leader`, and members are added only through `Team.AddMember`.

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
    A->>SV: AddMember(teamId, memberEmail)
    SV->>DB: Load Team with Members
    DB-->>SV: Team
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
```

---

## 5. Team Submits a Solution

Only a member of the team can submit for it. The challenge must be open and before its deadline.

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
        SV->>DB: Load Challenge
        DB-->>SV: Challenge
        alt Challenge is not Open or Deadline has passed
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

## 6. Evaluation and Selecting a Winner

An evaluator scores a submission. When a winner is selected, the submission is marked `Winner`, the challenge is marked completed by that team (`CompletedByTeamId`), and an optional reward is created. These steps run in one database transaction.

```mermaid
sequenceDiagram
    actor E as Evaluator
    participant C as Client
    participant A as API
    participant SV as EvaluationService
    participant DB as DbContext

    E->>C: Enter score and feedback
    C->>A: POST /api/submissions/{id}/evaluations
    A->>SV: Evaluate(submissionId, evaluatorId, score, feedback)
    SV->>DB: Load Submission
    DB-->>SV: Submission
    SV->>SV: Create Evaluation
    SV->>DB: Add Evaluation, set status to Evaluated, SaveChanges
    DB-->>SV: Saved
    A-->>C: 201 Created

    E->>C: Select as winner
    C->>A: POST /api/submissions/{id}/winner
    A->>SV: SelectWinner(submissionId, rewardType, amount)
    SV->>DB: Begin transaction
    SV->>DB: Load Submission with Challenge
    DB-->>SV: Submission and Challenge
    alt Challenge already has CompletedByTeamId
        SV->>DB: Roll back
        SV-->>A: Conflict
        A-->>C: 409 Conflict
    else Challenge not completed yet
        SV->>SV: Submission status = Winner
        SV->>SV: Challenge.MarkCompleted(submission.TeamId)
        opt Reward is given
            SV->>SV: Create Reward for the submission
        end
        SV->>DB: SaveChanges and commit
        DB-->>SV: Committed
        SV-->>A: Winner selected
        A-->>C: 200 OK
    end
    C-->>E: Show result
```

---

## 7. Company Sends a Job Offer

The offer is addressed to the student by email.

```mermaid
sequenceDiagram
    actor R as Company Representative
    participant C as Client
    participant A as API
    participant SV as JobOfferService
    participant DB as DbContext
    actor S as Student

    R->>C: Choose student and position title
    C->>A: POST /api/job-offers
    A->>SV: SendOffer(companyId, studentEmail, title)
    SV->>DB: Find student by Email
    DB-->>SV: Student or null
    alt Student not found
        SV-->>A: Not found
        A-->>C: 404 Not Found
    else Student exists
        SV->>SV: Create JobOffer with status Pending
        SV->>DB: Add JobOffer and SaveChanges
        DB-->>SV: Saved
        A-->>C: 201 Created
    end

    S->>C: Open offers
    C->>A: GET /api/job-offers
    A->>SV: GetOffers(studentEmail)
    SV->>DB: Query JobOffers by StudentEmail
    DB-->>SV: Offers
    A-->>C: 200 OK with offers

    S->>C: Accept or decline
    C->>A: PUT /api/job-offers/{id}/response
    A->>SV: Respond(offerId, studentEmail, accept)
    SV->>DB: Update status to Accepted or Declined and SaveChanges
    DB-->>SV: Saved
    A-->>C: 200 OK
```

---

## 8. AI Challenge Recommendation

The backend asks the AI service for a ranked list of challenge ids, then loads the challenges and returns them. If the AI service is unavailable, the backend falls back to a plain list of open challenges.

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
    SV->>DB: Load student profile and past submissions
    DB-->>SV: Profile data
    SV->>AI: Request ranked challenges for the profile
    alt AI service responds
        AI-->>SV: Ranked challenge ids
        SV->>DB: Load Challenges by id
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

## Flow Summary

| # | Flow | Main actor | Entities touched |
| :--- | :--- | :--- | :--- |
| 1 | Student registration | Student | `Student`, `Organization` |
| 2 | Login | Student | `Student` |
| 3 | Post a challenge | Company representative | `Challenge`, `Organization` |
| 4 | Create a team and add a member | Student | `Team`, `TeamMember`, `Student` |
| 5 | Submit a solution | Student | `Submission`, `Team`, `Challenge` |
| 6 | Evaluate and select a winner | Evaluator | `Evaluation`, `Submission`, `Challenge`, `Reward` |
| 7 | Send and answer a job offer | Company representative, student | `JobOffer`, `Student` |
| 8 | AI challenge recommendation | Student | `Challenge`, `Student` |
