# TalentBridge Use Case Diagram

This document shows who uses **TalentBridge** and what each actor can do. The use cases are the functions in `FUNCTION_DIAGRAM.md` seen from each actor's point of view, and they use the entities from `DATABASE_SCHEMA.md` and `DOMAIN_MODEL.md`.

- **Backend:** ASP.NET Core (C#)
- **Database:** PostgreSQL through Entity Framework Core

> Keep this document synchronized with `FUNCTION_DIAGRAM.md` whenever a use case or actor is added, removed, or renamed.

---

## Use Case Diagram

Mermaid has no dedicated use case diagram type, so this is drawn as a flowchart: actors are rectangles, use cases are ovals, and the large box is the system boundary. Solid lines connect an actor to a use case. Dotted arrows show `include` (the base use case always runs the included one) and `extend` (an optional extra step that adds to the base use case).

```mermaid
flowchart LR
    ST["Student"]
    RP["Company Representative"]
    EV["Evaluator"]
    AD["Admin"]
    AI["AI Service"]

    subgraph SYS["TalentBridge Platform"]
        direction TB

        subgraph G1["Accounts"]
            UC1(["Register account"])
            UC2(["Log in"])
            UC3(["Manage profile"])
        end

        subgraph G2["Organizations"]
            UC4(["Register organization"])
            UC5(["Manage representatives"])
            UC6(["Manage evaluators"])
        end

        subgraph G3["Challenges"]
            UC7(["Post challenge"])
            UC8(["Edit or close challenge"])
            UC9(["Browse challenges"])
            UC10(["Search and filter challenges"])
            UC11(["View recommended challenges"])
        end

        subgraph G4["Teams"]
            UC12(["Create team"])
            UC13(["Add or remove members"])
            UC14(["View team"])
        end

        subgraph G5["Submissions"]
            UC15(["Submit solution"])
            UC16(["Verify team membership"])
            UC17(["Track submission status"])
            UC18(["View submissions for a challenge"])
        end

        subgraph G6["Evaluation"]
            UC19(["Score submission"])
            UC20(["Write feedback"])
            UC21(["Select winner"])
            UC22(["Mark challenge completed"])
            UC23(["Grant reward"])
        end

        subgraph G7["Job Offers"]
            UC24(["Send job offer"])
            UC25(["Respond to job offer"])
        end

        subgraph G8["AI Services"]
            UC26(["Classify challenge"])
            UC27(["Filter low-effort project"])
            UC28(["Rank challenges for a student"])
        end
    end

    %% Student
    ST --- UC1
    ST --- UC2
    ST --- UC3
    ST --- UC9
    ST --- UC11
    ST --- UC12
    ST --- UC13
    ST --- UC14
    ST --- UC15
    ST --- UC17
    ST --- UC25

    %% Company Representative
    RP --- UC2
    RP --- UC7
    RP --- UC8
    RP --- UC18
    RP --- UC24

    %% Evaluator
    EV --- UC2
    EV --- UC18
    EV --- UC19
    EV --- UC21

    %% Admin
    AD --- UC2
    AD --- UC4
    AD --- UC5
    AD --- UC6

    %% AI Service
    UC26 --- AI
    UC27 --- AI
    UC28 --- AI

    %% Include relationships (base --> included)
    UC7 -.->|include| UC26
    UC7 -.->|include| UC27
    UC15 -.->|include| UC16
    UC19 -.->|include| UC20
    UC21 -.->|include| UC22
    UC11 -.->|include| UC28

    %% Extend relationships (extension --> base)
    UC10 -.->|extend| UC9
    UC23 -.->|extend| UC21
```

**How to read it**
- Every use case except "Register account" requires the actor to be logged in. That dependency is not drawn on each use case, to keep the diagram readable.
- "Post challenge" always runs the AI classification and the low-effort filter. "Select winner" always marks the challenge completed, which sets `CompletedByTeamId`.
- "Search and filter challenges" and "Grant reward" are optional extras, so they extend "Browse challenges" and "Select winner".

---

## Actors

| Actor | Type | Description |
| :--- | :--- | :--- |
| Student | Primary | A registered university student (`Student`, role `Student`). Joins or forms teams and submits solutions. |
| Company Representative | Primary | A person from a company (`Representative`) who posts challenges and sends job offers. |
| Evaluator | Primary | An organization member (`Evaluator`) who scores submissions and selects winners. |
| Admin | Primary | A user with the `Admin` role who manages organizations and their people. |
| AI Service | Secondary | The model-backed service that classifies, filters, and ranks challenges. |

---

## Use Case Descriptions

| ID | Use case | Actor | Description | Entities |
| :--- | :--- | :--- | :--- | :--- |
| UC1 | Register account | Student | Create an account with a university email that matches the organization's `EmailDomain`. | `Student`, `Organization` |
| UC2 | Log in | All human actors | Authenticate with email and password. | `Student` |
| UC3 | Manage profile | Student | Update name, phone number, and major. | `Student` |
| UC4 | Register organization | Admin | Add a company or university. | `Organization` |
| UC5 | Manage representatives | Admin | Add, edit, or remove representatives of an organization. | `Representative` |
| UC6 | Manage evaluators | Admin | Add, edit, or remove evaluators of an organization. | `Evaluator` |
| UC7 | Post challenge | Company Representative | Create a public or university-directed challenge. | `Challenge` |
| UC8 | Edit or close challenge | Company Representative | Change a challenge, or close it to new submissions. | `Challenge` |
| UC9 | Browse challenges | Student | List challenges the student is allowed to see. | `Challenge` |
| UC10 | Search and filter challenges | Student | Narrow the list by keyword or other criteria. | `Challenge` |
| UC11 | View recommended challenges | Student | See challenges ranked for the student by the AI service. | `Challenge`, `Student` |
| UC12 | Create team | Student | Create a team. The creator becomes its leader. | `Team`, `TeamMember` |
| UC13 | Add or remove members | Student (leader) | Change the team's members. The leader cannot be removed. | `TeamMember` |
| UC14 | View team | Student | See a team and its members. | `Team`, `TeamMember` |
| UC15 | Submit solution | Student | Send a solution URL to an open challenge on behalf of a team. | `Submission` |
| UC16 | Verify team membership | System | Check that the student belongs to the submitting team. | `TeamMember` |
| UC17 | Track submission status | Student | See the review state of the team's submissions. | `Submission` |
| UC18 | View submissions for a challenge | Company Representative, Evaluator | List the submissions a challenge received. | `Submission` |
| UC19 | Score submission | Evaluator | Give a numeric score to a submission. | `Evaluation` |
| UC20 | Write feedback | Evaluator | Add written feedback to the evaluation. | `Evaluation` |
| UC21 | Select winner | Evaluator | Mark a submission as the winner. | `Submission` |
| UC22 | Mark challenge completed | System | Set `Challenge.CompletedByTeamId` to the winning team. | `Challenge` |
| UC23 | Grant reward | Evaluator | Optionally attach a reward to the winning submission. | `Reward` |
| UC24 | Send job offer | Company Representative | Send a job offer to a student, identified by email. | `JobOffer` |
| UC25 | Respond to job offer | Student | Accept or decline an offer. | `JobOffer` |
| UC26 | Classify challenge | AI Service | Assign a category to a newly posted challenge. | `Challenge` |
| UC27 | Filter low-effort project | AI Service | Flag or reject company projects that look low-effort. | `Challenge` |
| UC28 | Rank challenges for a student | AI Service | Order challenges by fit for a student's profile. | `Challenge`, `Student` |
