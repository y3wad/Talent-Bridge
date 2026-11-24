# TalentBridge Function Diagram

This document breaks the **TalentBridge** platform into functional modules and lists the functions each module provides. The modules follow the entities in `DATABASE_SCHEMA.md` and `DOMAIN_MODEL.md`, plus the AI services of the Talent Bridge project.

- **Backend:** ASP.NET Core (C#)
- **Database:** PostgreSQL through Entity Framework Core

> Keep this document synchronized with `DATABASE_SCHEMA.md` and `DOMAIN_MODEL.md` whenever a module or function is added, removed, or renamed.

---

## Function Diagram

```mermaid
flowchart TB
    P(["TalentBridge Platform"])

    P --> M1
    P --> M2
    P --> M3
    P --> M4
    P --> M5
    P --> M6
    P --> M7
    P --> M8

    subgraph M1["1. Accounts and Access"]
        direction TB
        F11["Register student (email must match organization EmailDomain)"]
        F12["Log in and log out"]
        F13["Manage student profile"]
        F14["Role-based authorization"]
    end

    subgraph M2["2. Organization Management"]
        direction TB
        F21["Register company or university"]
        F22["Manage representatives"]
        F23["Manage evaluators"]
    end

    subgraph M3["3. Challenge Management"]
        direction TB
        F31["Create challenge (public or university-directed)"]
        F32["Edit, publish and close challenge"]
        F33["Browse, search and filter challenges"]
        F34["Mark challenge completed by a team"]
    end

    subgraph M4["4. Team Management"]
        direction TB
        F41["Create team (leader added automatically)"]
        F42["Add and remove members"]
        F43["View team and its members"]
        F44["Solo team for individual work"]
    end

    subgraph M5["5. Submission Management"]
        direction TB
        F51["Submit solution URL for a challenge"]
        F52["Track submission status"]
        F53["View submissions per challenge"]
    end

    subgraph M6["6. Evaluation"]
        direction TB
        F61["Score a submission"]
        F62["Write feedback"]
        F63["Update submission status"]
        F64["Select winning submission"]
    end

    subgraph M7["7. Rewards and Job Offers"]
        direction TB
        F71["Grant reward to a winning submission"]
        F72["Send job offer to a student"]
        F73["Accept, decline or withdraw offer"]
    end

    subgraph M8["8. AI Services"]
        direction TB
        F81["Recommend challenges to students"]
        F82["Classify challenges"]
        F83["Filter low-effort company projects"]
    end

    M1 --> M2
    M2 --> M3
    M3 --> M5
    M4 --> M5
    M5 --> M6
    M6 --> M7
    M8 -.-> M3
```

**How to read it**
- Solid arrows show the main flow of the platform: organizations are registered, companies post challenges, teams submit, evaluators score, and strong results lead to rewards and job offers.
- The dotted arrow means the AI module supports challenge management. It recommends and classifies challenges, and it screens out low-effort projects before they reach students.

---

## Modules and Data

| Module | Main entities | Functions |
| :--- | :--- | :--- |
| 1. Accounts and Access | `Student` | Register, log in, manage profile, authorize by `StudentRole` |
| 2. Organization Management | `Organization`, `Representative`, `Evaluator` | Register organizations, manage their representatives and evaluators |
| 3. Challenge Management | `Challenge` | Create, edit, publish, close, search, and mark a challenge completed |
| 4. Team Management | `Team`, `TeamMember` | Create teams, add and remove members, view teams |
| 5. Submission Management | `Submission` | Submit solutions, track status, list submissions per challenge |
| 6. Evaluation | `Evaluation`, `Submission` | Score, write feedback, update status, select winners |
| 7. Rewards and Job Offers | `Reward`, `JobOffer` | Grant rewards, send and answer job offers |
| 8. AI Services | `Challenge`, `Student` | Recommend, classify, and filter challenges |

---

## Actors and Modules

| Actor | Modules |
| :--- | :--- |
| Student | 1, 4, 5, plus the browse and recommendation functions in 3 and 8 |
| Company representative | 1, 3, 7 (job offers), and reading submissions in 5 |
| Evaluator | 6 |
| Admin (`StudentRole.Admin`) | 2, plus oversight of 1 and 3 |

---

## Key Business Rules

- A student registers only with an email that matches the `EmailDomain` of their university.
- A team is created with its creator as the `Leader`. A team of one is allowed, so solo and group work use the same functions.
- A challenge is either `Public` or directed at one university through `TargetUniversityId`.
- `Challenge.CompletedByTeamId` stays null until a team completes the challenge, then holds that team's `Id`.
- A submission can have several evaluations, and at most one reward.
- Job offers go from a company to a student, identified by the student's email.
