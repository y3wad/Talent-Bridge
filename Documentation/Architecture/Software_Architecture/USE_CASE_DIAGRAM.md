# TalentBridge Use Case Diagram

This document shows who uses **TalentBridge** and what each actor can do. The use cases are the functions in `FUNCTION_DIAGRAM.md` seen from each actor's point of view, and they use the entities from `DATABASE_V2.md` and `DOMAIN_MODEL_V2.md`. The reasons behind them are recorded in [`DECISIONS.md`](../../DECISIONS.md).

- **Backend:** ASP.NET Core (C#)
- **Database:** PostgreSQL through Entity Framework Core

> Keep this document synchronized with `FUNCTION_DIAGRAM.md` whenever a use case or actor is added, removed, or renamed.

---

## Use Case Diagram

Mermaid has no dedicated use case diagram type, so this is drawn as a flowchart: actors are rectangles, use cases are ovals, and the large box is the system boundary. Solid lines connect an actor to a use case. Dotted arrows show `include` (the base use case always runs the included one) and `extend` (an optional extra step that adds to the base use case).

```mermaid
flowchart LR
    ST["Student"]
    RP["Representative"]
    EV["Evaluator"]
    AD["Admin"]
    AI["AI Service (text)"]
    IDAI["ID Verification AI"]

    subgraph SYS["TalentBridge Platform"]
        direction TB

        subgraph G1["Accounts"]
            UC1(["Register account"])
            UC2(["Log in"])
            UC3(["Manage profile and skills"])
            UC29(["Complete profile setup"])
            UC39(["Disable or enable account"])
            UC40(["Manage admin staff"])
        end

        subgraph G9["Student Verification"]
            UC30(["Apply with student ID proof"])
            UC31(["Review student application"])
            UC32(["Check ID image authenticity"])
            UC45(["See application result"])
        end

        subgraph G2["Organizations"]
            UC4(["Register organization"])
            UC5(["Manage representatives"])
            UC6(["Manage evaluators"])
            UC33(["Use representative console"])
            UC42(["View university students"])
            UC46(["Manage colleges and majors"])
            UC47(["Pick major"])
            UC48(["Change student major"])
            UC34(["Merge duplicate universities"])
        end

        subgraph G3["Challenges"]
            UC7(["Post challenge"])
            UC8(["Edit or close challenge"])
            UC9(["Browse challenges"])
            UC10(["Search and filter challenges"])
            UC11(["View recommended challenges"])
            UC35(["Unblock or manually check challenge"])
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
            UC36(["Start review"])
            UC19(["Score submission"])
            UC20(["Write feedback"])
            UC41(["Reject submission"])
            UC21(["Select winner"])
            UC22(["Mark challenge completed"])
            UC23(["Grant reward"])
            UC37(["Change or delete reward"])
        end

        subgraph G7["Job Offers"]
            UC24(["Send job offer"])
            UC25(["Respond to job offer"])
            UC38(["Withdraw job offer"])
        end

        subgraph G10["Support"]
            UC43(["Use support thread"])
            UC44(["Report a student"])
        end

        subgraph G8["AI Services"]
            UC26(["Classify challenge"])
            UC27(["Block low-effort challenge"])
            UC28(["Rank challenges for a student"])
        end
    end

    %% Student
    ST --- UC1
    ST --- UC2
    ST --- UC3
    ST --- UC29
    ST --- UC30
    ST --- UC45
    ST --- UC47
    ST --- UC9
    ST --- UC11
    ST --- UC12
    ST --- UC13
    ST --- UC14
    ST --- UC15
    ST --- UC17
    ST --- UC25

    %% Representative
    RP --- UC2
    RP --- UC5
    RP --- UC6
    RP --- UC33
    RP --- UC46
    RP --- UC48
    RP --- UC42
    RP --- UC7
    RP --- UC8
    RP --- UC18
    RP --- UC24
    RP --- UC38
    RP --- UC43
    RP --- UC44

    %% Evaluator
    EV --- UC2
    EV --- UC7
    EV --- UC8
    EV --- UC18
    EV --- UC36
    EV --- UC19
    EV --- UC41
    EV --- UC21
    EV --- UC24

    %% Admin
    AD --- UC2
    AD --- UC4
    AD --- UC5
    AD --- UC6
    AD --- UC46
    AD --- UC48
    AD --- UC31
    AD --- UC34
    AD --- UC35
    AD --- UC8
    AD --- UC37
    AD --- UC38
    AD --- UC39
    AD --- UC40
    AD --- UC43

    %% AI Service
    UC26 --- AI
    UC27 --- AI
    UC28 --- AI
    %% ID Verification AI (a separate service)
    UC32 --- IDAI

    %% Include relationships (base --> included)
    UC1 -.->|include| UC29
    UC30 -.->|include| UC32
    UC7 -.->|include| UC26
    UC7 -.->|include| UC27
    UC8 -.->|include| UC26
    UC8 -.->|include| UC27
    UC15 -.->|include| UC16
    UC19 -.->|include| UC20
    UC21 -.->|include| UC22
    UC21 -.->|include| UC23
    UC21 -.->|include| UC41
    UC44 -.->|include| UC43
    UC11 -.->|include| UC28

    %% Extend relationships (extension --> base)
    UC10 -.->|extend| UC9
    UC45 -.->|extend| UC2
```

**How to read it**
- Every use case except "Register account" and "Apply with student ID proof" requires the actor to be logged in. That dependency is not drawn on each use case, to keep the diagram readable.
- "Register account" is for students of partner universities. "Apply with student ID proof" is for applicants from non-partner universities: it always runs the AI image check, and no account exists until an Admin approves. An applicant who logs in before having an account sees the application result instead (an extension of "Log in").
- "Post challenge" and "Edit or close challenge" always run the AI classification and the low-effort check, except an Admin's edit, which opens the challenge directly (D62). If the AI service fails, the challenge waits for an Admin to check it by hand.
- "Select winner" always marks the challenge completed (sets `CompletedByTeamId`), grants at least one reward with a description, marks the other evaluated submissions `NotSelected` and closes the challenge. It needs every other submission evaluated or rejected first.
- Review starts after the deadline, or once the challenge is closed. Students see only their own team's feedback texts once the result is out, never scores, rankings or other teams' evaluations.
- "Report a student" always opens a support thread.
- "Search and filter challenges" is an optional extra, so it extends "Browse challenges".
- Representatives and evaluators can belong to a company or a university. Only company representatives and evaluators send job offers.

---

## Actors

| Actor | Type | Description |
| :--- | :--- | :--- |
| Student | Primary | A verified university student (`Student`, role `Student`). Joins or forms teams and submits solutions. Applicants from non-partner universities apply with student ID proof before they have an account. |
| Representative | Primary | A person from a company or university (`Representative`) who maintains the organization's presence and relations, manages its evaluators, posts challenges, sends (companies) and withdraws job offers, and talks to staff through support threads. A university has one lead representative for the whole university; its other representatives each belong to one college (D55). |
| Evaluator | Primary | A person from a company or university (`Evaluator`) who posts challenges, scores and rejects submissions, selects winners and grants rewards. Company evaluators also send job offers. |
| Admin | Primary | TalentBridge staff (site moderators and managers, role `Admin`) with a staff profile. Manages organizations, people and staff, reviews student applications, unblocks, manually checks, edits and closes challenges (not posting, D62), changes and deletes rewards, withdraws job offers, and answers support threads. |
| AI Service (text) | Secondary | The model-backed text service (TalentBridge AI model) that classifies, screens and ranks challenges. |
| ID Verification AI | Secondary | A separate model-backed service that flags student ID images that may be AI-generated or edited (D53). It never decides. |

---

## Use Case Descriptions

| ID | Use case | Actor | Description | Entities |
| :--- | :--- | :--- | :--- | :--- |
| UC1 | Register account | Student | Create an account with a university email that matches a partner university's `EmailDomain`. The student is verified at once. | `Account`, `Student`, `StudentVerification`, `Organization` |
| UC2 | Log in | All human actors | Authenticate with email and password. Disabled accounts are refused. | `Account` |
| UC3 | Manage profile and skills | Student | Update name, phone number, major and skills. | `Student`, `StudentSkill` |
| UC4 | Register organization | Admin | Add a company or university and set whether a university is a partner. | `Organization` |
| UC5 | Manage representatives | Admin, Representative (university lead) | Add, edit, or disable representatives of an organization. Admins add any representative and appoint or replace a university's lead; the lead adds college representatives, moves them between colleges and disables or enables them (D55). When replacing the lead, the Admin moves the old lead to a college or removes them: no lead role, no college and a disabled account, with their history kept (D56). | `Representative`, `Account`, `College` |
| UC6 | Manage evaluators | Admin, Representative | Add, rename, disable or enable evaluators. A company's representatives manage their own company's evaluators. A university's evaluators belong to a college and are managed by that college's representatives; the lead manages them only for a college without a representative (D63, D64). | `Evaluator`, `Account` |
| UC7 | Post challenge | Representative, Evaluator | Create a challenge for their organization from the template (description, deliverables, evaluation criteria, required skills), `Public` or through a partner university (`University`). | `Challenge`, `ChallengeCategory`, `ChallengeSkill` |
| UC8 | Edit or close challenge | Representative, Evaluator, Admin | Change a challenge, or close it to new submissions. Every edit runs the AI checks again, except an Admin's edit, which opens the challenge directly; Admins can also edit a closed challenge (D62). | `Challenge` |
| UC9 | Browse challenges | Student | List challenges the student is allowed to see. `University` challenges are shown only to students of that partner university. | `Challenge` |
| UC10 | Search and filter challenges | Student | Narrow the list by keyword, category or other criteria. | `Challenge`, `ChallengeCategory` |
| UC11 | View recommended challenges | Student | See challenges ranked for the student by the AI service. | `Challenge`, `Student` |
| UC12 | Create team | Student | Create a team. The creator becomes its leader. | `Team`, `TeamMember` |
| UC13 | Add or remove members | Student (leader) | Change the team's members. Only the leader can do this, and the leader cannot be removed. | `TeamMember` |
| UC14 | View team | Student | See a team and its members. | `Team`, `TeamMember` |
| UC15 | Submit solution | Student | Send a solution URL to an open challenge on behalf of a team. | `Submission` |
| UC16 | Verify team membership | System | Check that the student belongs to the submitting team. | `TeamMember` |
| UC17 | Track submission status | Student | See the review state of the team's submissions and any rejection feedback. | `Submission` |
| UC18 | View submissions for a challenge | Representative, Evaluator | List the submissions a challenge of their organization received. | `Submission` |
| UC19 | Score submission | Evaluator | Give a submission one overall score from 0 to 100, at most one evaluation per evaluator, editable until the result. Only evaluators of the posting organization can do this, after the deadline. | `Evaluation` |
| UC20 | Write feedback | Evaluator | Write the two required feedback texts of the evaluation, "What worked well" and "What to improve". The team sees them once the result is out. | `Evaluation` |
| UC21 | Select winner | Evaluator | Mark a submission as the winner. Requires at least one reward and every other submission evaluated or rejected; the others become `NotSelected`. | `Submission` |
| UC22 | Mark challenge completed | System | Set `Challenge.CompletedByTeamId` to the winning team. | `Challenge` |
| UC23 | Grant reward | Evaluator | Attach one or more rewards for the whole team to the winning submission, each with a description, recording the evaluator. | `Reward` |
| UC24 | Send job offer | Representative, Evaluator (company) | Send an optional job offer to one student or several, on its own or attached to a win; an attached offer goes only to the winning submission's recorded members, any of them at the company's choice (one, several or the whole team). | `JobOffer`, `JobOfferRecipient` |
| UC25 | Respond to job offer | Student | Accept or decline an offer. Each recipient answers separately. | `JobOfferRecipient` |
| UC26 | Classify challenge | AI Service | Assign one or more categories to a posted or edited challenge. | `Challenge`, `ChallengeCategory`, `Category` |
| UC27 | Block low-effort challenge | AI Service | Check a challenge and block it if it looks low-effort. A blocked challenge is hidden, not deleted. | `Challenge` |
| UC28 | Rank challenges for a student | AI Service | Order challenges by fit for a student, based on the categories the student contributes to. | `Challenge`, `Student` |
| UC29 | Complete profile setup | Student | Walk through the profile setup after registration, including skills. | `Student`, `StudentSkill` |
| UC30 | Apply with student ID proof | Student (applicant) | Apply as a student of a non-partner university: pick the university from the list as it narrows while typing, or keep the typed name when nothing matches, and upload a student ID image (JPEG, PNG or WebP, at most 5 MB). A larger image is refused with a clear message to make it smaller and upload it again (D57). With a listed university the applicant may also pick a major from its list (D56). Limited per email and per IP address. Refused if the email domain matches a partner university, or a partner university is picked or typed. No account exists until approval. A rejected applicant can apply again. | `StudentVerification` |
| UC31 | Review student application | Admin | Look at the ID image and the AI flag, then approve, or reject with a required note for the applicant. Approval creates the account, the student and, if typed in, the university, unless the Admin links a listed university instead. The Admin checks the applicant's major against the ID image and may correct it; the student gets the final major (D56). | `StudentVerification`, `Account`, `Student`, `Organization`, `Major` |
| UC32 | Check ID image authenticity | ID Verification AI | Check whether the ID image may be AI-generated or edited, and add a suspicious flag with a score and reasons. Never rejects on its own. | `StudentVerification` |
| UC33 | Use representative console | Representative | See and manage the organization's evaluators, see its representatives, and see its ongoing and evaluated challenges. | `Organization`, `Evaluator`, `Representative`, `Challenge` |
| UC34 | Merge duplicate universities | Admin | Merge universities that were created twice. | `Organization` |
| UC35 | Unblock or manually check challenge | Admin | Open a challenge that the AI blocked by mistake, or, when the AI service fails, check `PendingReview` challenges by hand and open or block them. | `Challenge` |
| UC36 | Start review | Evaluator | Move a submission from `Submitted` to `UnderReview`. | `Submission` |
| UC37 | Change or delete reward | Admin | Change a reward's type, description or amount, or delete it, through an explicit override. A change records the Admin; an offer attached to a deleted reward is kept on its own. | `Reward` |
| UC38 | Withdraw job offer | Representative, Admin | Withdraw an offer. Every recipient who has not answered becomes `Withdrawn`. | `JobOffer`, `JobOfferRecipient` |
| UC39 | Disable or enable account | Admin | Disable an account so it cannot log in, or enable it again. Used instead of deleting accounts with history. | `Account` |
| UC40 | Manage admin staff | Admin | Add or edit TalentBridge staff profiles (name, job title). | `Admin`, `Account` |
| UC41 | Reject submission | Evaluator | Reject an invalid submission (off-topic, broken, against the rules), with optional feedback for the team. | `Submission` |
| UC42 | View university students | Representative (university), Admin | See a read-only list of the university's students with their major, college and activity. The lead sees the whole university, a college representative only their college (D55). | `Student`, `Major`, `College`, `TeamMember`, `SubmissionMember`, `Reward`, `JobOfferRecipient` |
| UC43 | Use support thread | Representative, Admin | Open a thread in a college or university-wide, exchange real-time messages (the thread's college representatives and the university's lead, or the whole company, and every Admin), move it between scopes (D55), and (Admin) assign, close and reopen it. | `SupportThread`, `SupportMessage` |
| UC44 | Report a student | Representative (university) | Report a problem with one of the university's students (for a college representative, one of their college's) to TalentBridge staff through a support thread that names the student; the thread goes to the student's college (D55). | `SupportThread`, `SupportMessage` |
| UC45 | See application result | Student (applicant) | Log in with the email and password used to apply and see whether the application is pending or rejected, with the Admin's note. Approved applicants simply log in. | `StudentVerification` |
| UC46 | Manage colleges and majors | Representative (university), Admin | The university's lead adds and renames colleges. Admins, the lead and a college's representatives add, rename and remove the college's majors, optionally linking each to a challenge category; a major students have cannot be removed (D55). | `College`, `Major`, `Category` |
| UC47 | Pick major | Student | Pick a major from the university's list, at registration or later; it places the student in its college (D55). Only once, and not for students verified by ID card, whose major the Admin checked at review (D56). | `Student`, `Major` |
| UC48 | Change student major | Representative (university), Admin | A college representative changes the major of their college's students to another major of the same college. To move a student to another college's major, they request a transfer, which the receiving college's representatives accept or decline and the requesting college can cancel. The lead and Admins change any student's major directly, which cancels a pending transfer (D56). | `Student`, `Major`, `MajorTransfer` |
