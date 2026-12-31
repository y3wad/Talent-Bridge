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
    OP["Server operator"]

    subgraph SYS["TalentBridge Platform"]
        direction TB

        subgraph G1["Accounts"]
            UC1(["Register account"])
            UC58(["Confirm email address"])
            UC2(["Log in"])
            UC3(["Manage profile and skills"])
            UC29(["Complete profile setup"])
            UC49(["Use two-factor authentication"])
            UC50(["Enter two-factor code"])
            UC51(["Change password"])
            UC60(["Set a new password with an email code"])
            UC39(["Disable or enable account"])
            UC40(["Manage admin staff"])
            UC52(["Reset two-factor authentication"])
            UC59(["See own numbers"])
            UC61(["Read notifications"])
            UC62(["Turn off two-factor authentication after a lost phone"])
            UC63(["Manage own photo and background"])
            UC64(["Remove an account's photo or background"])
            UC65(["Archive or restore account"])
            UC66(["Delete account permanently"])
        end

        subgraph G9["Student Verification"]
            UC30(["Apply with student ID proof"])
            UC31(["Review student application"])
            UC32(["Check ID image authenticity"])
            UC45(["See application result"])
            UC67(["Delete rejected application"])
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
            UC34(["Merge duplicate universities (future work)"])
        end

        subgraph G3["Challenges"]
            UC7(["Post challenge"])
            UC8(["Edit or close challenge"])
            UC9(["Browse challenges"])
            UC10(["Search and filter challenges"])
            UC11(["View recommended challenges"])
            UC35(["Unblock or manually check challenge"])
            UC53(["Manage category list"])
            UC68(["Read requests from companies"])
            UC69(["Accept or decline a company's challenge"])
            UC70(["Follow a collaboration"])
            UC71(["Withdraw challenge"])
        end

        subgraph G4["Teams"]
            UC12(["Create team"])
            UC13(["Invite or remove members"])
            UC54(["Answer invitation or leave team"])
            UC14(["View team"])
            UC55(["Ask to represent the university"])
            UC56(["Decide representation request"])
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
            UC57(["Re-send challenges to the text AI"])
        end
    end

    %% Student
    ST --- UC1
    ST --- UC2
    ST --- UC49
    ST --- UC51
    ST --- UC60
    ST --- UC59
    ST --- UC61
    ST --- UC62
    ST --- UC63
    ST --- UC3
    ST --- UC29
    ST --- UC30
    ST --- UC45
    ST --- UC47
    ST --- UC9
    ST --- UC11
    ST --- UC12
    ST --- UC13
    ST --- UC54
    ST --- UC14
    ST --- UC55
    ST --- UC15
    ST --- UC17
    ST --- UC25

    %% Representative
    RP --- UC2
    RP --- UC49
    RP --- UC51
    RP --- UC60
    RP --- UC59
    RP --- UC61
    RP --- UC63
    RP --- UC5
    RP --- UC6
    RP --- UC33
    RP --- UC46
    RP --- UC48
    RP --- UC42
    RP --- UC7
    RP --- UC8
    RP --- UC9
    RP --- UC14
    RP --- UC56
    RP --- UC18
    RP --- UC24
    RP --- UC38
    RP --- UC43
    RP --- UC44
    RP --- UC68
    RP --- UC69
    RP --- UC70
    RP --- UC71

    %% Evaluator
    EV --- UC2
    EV --- UC49
    EV --- UC51
    EV --- UC60
    EV --- UC59
    EV --- UC61
    EV --- UC62
    EV --- UC63
    EV --- UC7
    EV --- UC8
    EV --- UC9
    EV --- UC18
    EV --- UC36
    EV --- UC19
    EV --- UC41
    EV --- UC21
    EV --- UC24
    EV --- UC71

    %% Admin
    AD --- UC2
    AD --- UC49
    AD --- UC51
    AD --- UC60
    AD --- UC59
    AD --- UC63
    AD --- UC64
    AD --- UC52
    AD --- UC4
    AD --- UC5
    AD --- UC6
    AD --- UC42
    AD --- UC46
    AD --- UC48
    AD --- UC31
    AD --- UC67
    AD --- UC34
    AD --- UC35
    AD --- UC8
    AD --- UC9
    AD --- UC14
    AD --- UC18
    AD --- UC53
    AD --- UC57
    AD --- UC37
    AD --- UC38
    AD --- UC39
    AD --- UC65
    AD --- UC66
    AD --- UC40
    AD --- UC43
    AD --- UC68
    AD --- UC69
    AD --- UC70
    AD --- UC71

    %% Server operator (a shell on the server, no account)
    OP --- UC52

    %% AI Service
    UC26 --- AI
    UC27 --- AI
    UC28 --- AI
    UC57 --- AI
    %% ID Verification AI (a separate service)
    UC32 --- IDAI

    %% Include relationships (base --> included)
    UC1 -.->|include| UC58
    UC30 -.->|include| UC58
    UC30 -.->|include| UC32
    UC7 -.->|include| UC26
    UC7 -.->|include| UC27
    UC8 -.->|include| UC26
    UC8 -.->|include| UC27
    UC15 -.->|include| UC16
    UC19 -.->|include| UC20
    UC21 -.->|include| UC22
    UC21 -.->|include| UC23
    UC44 -.->|include| UC43
    UC11 -.->|include| UC28

    %% Extend relationships (extension --> base)
    UC10 -.->|extend| UC9
    UC45 -.->|extend| UC2
    UC50 -.->|extend| UC2
    UC29 -.->|extend| UC1
```

**How to read it**
- Every use case except "Register account", "Apply with student ID proof" and "Set a new password with an email code" requires the actor to be logged in. That dependency is not drawn on each use case, to keep the diagram readable.
- "Confirm email address" is part of both ways to join: without the code from the email there is no account and no application (D100).
- "Register account" is for students of partner universities. "Apply with student ID proof" is for applicants from non-partner universities: it always runs the AI image check, and no account exists until an Admin approves. An applicant who logs in before having an account sees the application result instead (an extension of "Log in").
- "Post challenge" and "Edit or close challenge" always run the AI classification and the low-effort check, except an Admin's edit, which opens the challenge directly (D62). If the AI service fails, the challenge waits for an Admin to check it by hand.
- "Select winner" always marks the challenge completed (sets `CompletedByTeamId`), grants at least one reward with a description, marks the other evaluated submissions `NotSelected` and closes the challenge. It needs every other submission evaluated or rejected first.
- Review starts after the deadline, or once the challenge is closed. Students see only their own team's feedback texts once the result is out, never scores, rankings or other teams' evaluations.
- "Report a student" always opens a support thread.
- "Enter two-factor code" extends "Log in" for accounts with two-factor authentication on. Admins must use it, so their first login goes to its setup (D86, D123).
- "Merge duplicate universities" is future work (D53). No endpoint exists for it.
- "Search and filter challenges" is an optional extra, so it extends "Browse challenges".
- Representatives and evaluators can belong to a company or a university. Only company representatives and evaluators send job offers.

---

## Actors

| Actor | Type | Description |
| :--- | :--- | :--- |
| Student | Primary | A verified university student (`Student`, role `Student`). Joins or forms teams and submits solutions. Applicants from non-partner universities apply with student ID proof before they have an account. |
| Representative | Primary | A person from a company or university (`Representative`) who maintains the organization's presence and relations, manages its evaluators, posts challenges, sends (companies) and withdraws job offers, decides teams' requests to represent the university (the lead, or the college of the team leader's major, D66), and talks to staff through support threads. A university has one lead representative for the whole university; its other representatives each belong to one college (D55). |
| Evaluator | Primary | A person from a company or university (`Evaluator`) who posts challenges, scores and rejects submissions, selects winners and grants rewards. Company evaluators also send job offers. |
| Admin | Primary | TalentBridge staff (site moderators and managers, role `Admin`) with a staff profile. Manages organizations, people and staff, reviews student applications, unblocks, manually checks, edits and closes challenges (not posting, D62), changes and deletes rewards, withdraws job offers, manages the category list, resets users' two-factor authentication, and answers support threads. |
| Server operator | Secondary | Someone with a shell on the server. Runs the `reset-2fa` command when no Admin can sign in (D86). Has no account and no access through the API. |
| AI Service (text) | Secondary | The model-backed text service (TalentBridge AI model) that classifies, screens and ranks challenges. |
| ID Verification AI | Secondary | A separate model-backed service that flags student ID images that may be AI-generated or edited (D53). It never decides. |

---

## Use Case Descriptions

| ID | Use case | Actor | Description | Entities |
| :--- | :--- | :--- | :--- | :--- |
| UC1 | Register account | Student | Create an account with a university email that matches a partner university's `EmailDomain`. The student is verified at once. | `Account`, `Student`, `StudentVerification`, `Organization` |
| UC2 | Log in | Student, Representative, Evaluator, Admin | Authenticate with email and password, and a two-factor code where it is on (UC50). Disabled accounts are refused. Failed attempts are limited per email and address (D82). | `Account`, `RefreshToken` |
| UC3 | Manage profile and skills | Student | See the own profile and change the skills, picked from the list (D102). The name stays as it was checked at registration, and the major is chosen once. Nobody else sees the skills. | `Student`, `StudentSkill`, `Skill` |
| UC4 | Register organization | Admin | Add a company or university and set whether a university is a partner. | `Organization` |
| UC5 | Manage representatives | Admin, Representative (university lead) | Add representatives to an organization, rename them (D107), move them between colleges, disable or enable them. Admins add and rename any representative and appoint or replace a university's lead; the lead adds and renames college representatives, moves them between colleges and disables or enables them (D55). When replacing the lead, the Admin moves the old lead to a college or removes them: no lead role, no college and a disabled account, with their history kept (D56). | `Representative`, `Account`, `College` |
| UC6 | Manage evaluators | Admin, Representative | Add, rename, disable or enable evaluators. A company's representatives manage their own company's evaluators. A university's evaluators belong to a college and are managed by that college's representatives; the lead manages them only for a college without a representative (D63, D64). | `Evaluator`, `Account` |
| UC7 | Post challenge | Representative, Evaluator | Create a challenge for their organization from the template (description, deliverables, evaluation criteria, required skills), `Public` or for the students of one partner university (`University`). A company's challenge for one university goes to that university first, as a request (D135). | `Challenge`, `ChallengeCategory`, `ChallengeSkill`, `Collaboration` |
| UC8 | Edit or close challenge | Representative, Evaluator, Admin | Change a challenge, or close it to new submissions while it is open (D118). Every edit runs the AI checks again, except an Admin's edit, which opens the challenge directly; Admins can also edit a closed challenge (D62). A company can also change who its challenge is for, until the first team exists; another university gets a new request (D135). When an Admin closes it, its representatives and its poster are told; before its deadline also the lead of a university that had accepted it, whoever closes it (D136). | `Challenge`, `Collaboration`, `Notification` |
| UC9 | Browse challenges | Student, Representative, Evaluator, Admin | List the challenges the user may see. Students see running challenges, `University` ones only for students of that partner university; representatives and evaluators see `Open` and `Closed` ones for their audience and all of their own organization's; Admins see all (D36, D40). | `Challenge` |
| UC10 | Search and filter challenges | Student, Representative, Evaluator, Admin | Narrow the list by keyword, category or other criteria. | `Challenge`, `ChallengeCategory` |
| UC11 | View recommended challenges | Student | See challenges ranked for the student by the AI service. | `Challenge`, `Student` |
| UC12 | Create team | Student | Create a team for one challenge. The creator becomes its leader. A student is in at most one team per challenge (D46). | `Team`, `TeamMember` |
| UC13 | Invite or remove members | Student (leader) | Invite students by email, cancel an invitation, rename the team or remove a member, while the team is forming. Only the leader can do this, and the leader cannot be removed (D42, D46). | `TeamInvitation`, `TeamMember` |
| UC14 | View team | Student (member), Representative (deciding its representation request), Admin | See a team, its members and its stage. | `Team`, `TeamMember` |
| UC15 | Submit solution | Student | Send a solution URL to an open challenge on behalf of a team. | `Submission` |
| UC16 | Verify team membership | System | Check that the student belongs to the submitting team. | `TeamMember` |
| UC17 | Track submission status | Student | See the review state of the team's submissions and any rejection feedback. | `Submission` |
| UC18 | View submissions for a challenge | Representative, Evaluator, Admin | List the submissions a challenge received: their own organization's (at a university, their college's, the lead all, D64), or any for an Admin. | `Submission` |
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
| UC29 | Complete profile setup | Student | After the first sign-in: choose the major if none is chosen, then skills. It can be left for later; a card on the dashboard reminds the student (D102). | `Student`, `StudentSkill` |
| UC30 | Apply with student ID proof | Student (applicant) | Apply as a student of a non-partner university: pick the university from the list as it narrows while typing, or keep the typed name when nothing matches, and upload a student ID image (JPEG, PNG or WebP, at most 5 MB). A larger image is refused with a clear message to make it smaller and upload it again (D57). With a listed university the applicant may also pick a major from its list (D56). Limited per email and per IP address. Refused if the email domain matches a partner university, or a partner university is picked or typed. No account exists until approval. A rejected applicant can apply again. | `StudentVerification` |
| UC31 | Review student application | Admin | Look at the ID image and the AI flag, then approve, or reject with a required note for the applicant. Approval creates the account, the student and, if typed in, the university, unless the Admin links a listed university instead. The Admin checks the applicant's major against the ID image and may correct it; the student gets the final major (D56). | `StudentVerification`, `Account`, `Student`, `Organization`, `Major` |
| UC32 | Check ID image authenticity | ID Verification AI | Check whether the ID image may be AI-generated or edited, and add a suspicious flag with a score and reasons. Never rejects on its own. | `StudentVerification` |
| UC33 | Use representative console | Representative | See and manage the organization's evaluators, see its representatives, and see its ongoing and evaluated challenges. | `Organization`, `Evaluator`, `Representative`, `Challenge` |
| UC34 | Merge duplicate universities | Admin | *Future work (D53).* Merge universities that were created twice. Until then an Admin avoids duplicates by linking a listed university at approval. | `Organization` |
| UC35 | Unblock or manually check challenge | Admin | Open a challenge that the AI blocked by mistake, or, when the AI service fails, check `PendingReview` challenges by hand and open or block them. A company's challenge for one university goes to that university instead of opening, unless it has accepted (D135). | `Challenge`, `Collaboration` |
| UC36 | Start review | Evaluator | Move a submission from `Submitted` to `UnderReview`. | `Submission` |
| UC37 | Change or delete reward | Admin | Change a reward's type, description or amount, or delete it, through an explicit override. A change records the Admin; an offer attached to a deleted reward is kept on its own. | `Reward` |
| UC38 | Withdraw job offer | Representative, Admin | Withdraw an offer. Every recipient who has not answered becomes `Withdrawn`. | `JobOffer`, `JobOfferRecipient` |
| UC39 | Disable or enable account | Admin | Find an account in the list of all accounts, by name, email, role, organization or state (D106), and disable it so it cannot log in, or enable it again. It stays in the lists. Not for the own account or the last Admin who can sign in. | `Account` |
| UC40 | Manage admin staff | Admin | Add TalentBridge staff accounts with their profile (name, job title), list them, and change the name and job title of any Admin, the own ones included (D107). | `Admin`, `Account` |
| UC41 | Reject submission | Evaluator | Reject an invalid submission (off-topic, broken, against the rules), with optional feedback for the team. | `Submission` |
| UC42 | View university students | Representative (university), Admin | See a read-only list of the university's students with their major, college and activity. The lead sees the whole university, a college representative only their college (D55). | `Student`, `Major`, `College`, `TeamMember`, `SubmissionMember`, `Reward`, `JobOfferRecipient` |
| UC43 | Use support thread | Representative, Admin | Open a thread in a college or university-wide, exchange real-time messages (the thread's college representatives and the university's lead, or the whole company, and every Admin), move it between scopes (D55), and (Admin) assign, close and reopen it. | `SupportThread`, `SupportMessage` |
| UC44 | Report a student | Representative (university) | Report a problem with one of the university's students (for a college representative, one of their college's) to TalentBridge staff through a support thread that names the student; the thread goes to the student's college (D55). | `SupportThread`, `SupportMessage` |
| UC45 | See application result | Student (applicant) | Log in with the email and password used to apply and see whether the application is pending or rejected, with the Admin's note. Approved applicants simply log in. | `StudentVerification` |
| UC46 | Manage colleges and majors | Representative (university), Admin | The university's lead and Admins add and rename colleges. Admins, the lead and a college's representatives add, rename and remove the college's majors, optionally linking each to a challenge category; a major students have cannot be removed (D55). | `College`, `Major`, `Category` |
| UC47 | Pick major | Student | Pick a major from the university's list, at registration or later; it places the student in its college (D55). Only once, and not for students verified by ID card, whose major the Admin checked at review (D56). The home page offers it for as long as the student may do it (D101). | `Student`, `Major` |
| UC48 | Change student major | Representative (university), Admin | A college representative changes the major of their college's students to another major of the same college. To move a student to another college's major, they request a transfer, which the receiving college's representatives accept or decline and the requesting college can cancel. The lead and Admins change any student's major directly, which cancels a pending transfer (D56). | `Student`, `Major`, `MajorTransfer` |
| UC49 | Use two-factor authentication | Student, Representative, Evaluator, Admin | Set it up with a QR code or a typed key in an authenticator app, confirm the first code and keep the 10 recovery codes; later make new recovery codes or turn it off. Required for Admins, who cannot turn it off; optional for the others, who give their password to start (D86, D87, D123). Representatives get a suggestion on their home page, which they can dismiss. | `Account`, `TwoFactorRecoveryCode`, `TwoFactorEvent` |
| UC50 | Enter two-factor code | Student, Representative, Evaluator, Admin | After the password, give the code from the authenticator app or a one-time recovery code. Each code works once; attempts are limited per account and per address (D86). | `Account`, `TwoFactorRecoveryCode`, `TwoFactorEvent` |
| UC51 | Change password | Student, Representative, Evaluator, Admin | Give the current password (and a code when two-factor authentication is on) and a new one that meets the password standard (D129). Every other session of the account ends (D92), and a sign-in still in progress with the old password is refused (D94). | `Account`, `RefreshToken` |
| UC52 | Reset two-factor authentication | Admin, Server operator | An Admin clears another account's two-factor authentication after checking who is asking; the account's sessions end and it sets up again. The server operator does it from a shell for the last Admin who is locked out (D86). | `Account`, `TwoFactorRecoveryCode`, `TwoFactorEvent`, `RefreshToken` |
| UC53 | Manage category list | Admin | Add and rename the categories (majors) challenges are classified into (D34). | `Category` |
| UC54 | Answer invitation or leave team | Student | Accept or decline an invitation to a team; leave a team that is still forming, except as its leader (D42). | `TeamInvitation`, `TeamMember` |
| UC55 | Ask to represent the university | Student (leader) | Ask that the team represents the leader's university, or withdraw the request. Every member must be a student of that university (D47). | `Team` |
| UC56 | Decide representation request | Representative (university) | Approve or decline a team's request. The lead decides any request; a college representative those of teams whose leader's major is in their college (D66). | `Team`, `Major` |
| UC57 | Re-send challenges to the text AI | Admin | Send the published challenges the text AI is missing at once, instead of waiting for the regular run (D58). | `Challenge` |
| UC58 | Confirm email address | Student (applicant) | Give the 6-digit code that was sent to the address, before registering (UC1) or applying (UC30). It works once, for 15 minutes and 5 tries; a new one can be asked for after a minute (D100). | `EmailConfirmation` |
| UC59 | See own numbers | Student, Representative, Evaluator, Admin | See numbers about the own work on the home page: what waits, what is open and what was reached. Each role gets its own, for exactly what it may see (a college's representatives and evaluators only their college); an Admin also gets registrations and submissions per week (D105). | `Challenge`, `Submission`, `Team`, `JobOfferRecipient`, `Student`, `StudentVerification`, `SupportThread` |
| UC60 | Set a new password with an email code | Student, Representative, Evaluator, Admin | For a forgotten password: ask for a code, then give it with a new password that meets the password standard (D129). The answer is the same for an address without an account, which gets no email. Every session of the account ends; two-factor authentication stays on (D103). | `EmailConfirmation`, `Account`, `RefreshToken` |
| UC61 | Read notifications | Student, Representative, Evaluator | See what others did that concerns the own work: invitations and answers, decisions, results, offers, requests that wait. The bell shows how many are unread. Each one leads to its page and is then read; all can be marked at once. They are deleted after 90 days (D104). | `Notification` |
| UC62 | Turn off two-factor authentication after a lost phone | Student, Evaluator | For somebody without the phone and the recovery codes: after the password, ask for a code by email and give it. It is turned off 48 hours later. A second email has the time and a link; the page behind it cancels the request with a button. A valid code cancels it too. Refused for 7 days after a new password by email. Admins and Representatives go to an Admin (UC52) (D108). | `TwoFactorReset`, `EmailConfirmation`, `Account`, `TwoFactorRecoveryCode`, `TwoFactorEvent` |
| UC63 | Manage own photo and background | Student, Representative, Evaluator, Admin | Upload, replace or remove a photo and a background on the profile page: a JPEG, PNG or WebP picture up to 5 MB. Without a photo the initials are shown. Those who already see the person see the photo; the background is seen only by its owner and by Admins (D124). | `AccountPicture` |
| UC64 | Remove an account's photo or background | Admin | Open the pictures of an account in the list of accounts and remove an unsuitable one. Its owner gets a notification and may upload another one (D124). | `AccountPicture`, `Notification` |
| UC65 | Archive or restore account | Admin | Close an account without losing anything: nobody can log in with it, no list shows it, and shared work still shows the name. The archived accounts have their own list, from which one is restored. Not for the own account, the last Admin who can sign in or a university's lead (D130). | `Account`, `RefreshToken` |
| UC66 | Delete account permanently | Admin | When its owner asks for it: remove the profile, photo, background, skills, notifications, sessions and ID application. The page says what goes, what stays and that it cannot be undone, and asks for the account's email address. Shared work stays with the name. The same accounts are excepted as in UC65 (D130). | `Account`, the profiles, `StudentVerification`, `AccountPicture`, `Notification`, `RefreshToken`, `StudentSkill`, `Team` |
| UC67 | Delete rejected application | Admin | Remove a rejected ID application permanently, with the picture and everything in it. The page asks first and says that it cannot be undone. Pending and approved applications cannot be deleted this way. The person can apply again (D132). | `StudentVerification`, `EmailConfirmation`, `OutgoingEmail` |
| UC68 | Read requests from companies | Representative (university), Admin | See the companies' requests to run a challenge with the university, waiting and answered ones, and read the full challenge. An Admin sees those of every university, and separately those that wait although the university has no active lead (D135). | `Collaboration`, `Challenge` |
| UC69 | Accept or decline a company's challenge | Representative (the university's lead), Admin | Accept, which opens the challenge to the university's students, or decline with a reason that the company reads. An Admin does it only while the university has no active lead. Accepting is not possible after the deadline. The university cannot cancel afterwards; it contacts support (D135). | `Collaboration`, `Challenge`, `Notification` |
| UC70 | Follow a collaboration | Representative (university), Admin | See, read only, the teams of an accepted challenge, which of them have submitted, and the winner. The lead sees every team, a college representative those whose leader studies in the college; the totals and the winner are for all of them (D135). | `Collaboration`, `Team`, `TeamMember`, `Submission` |
| UC71 | Withdraw challenge | Representative, Evaluator (company), Admin | Give up a challenge that waits for a university or that it declined. It is final. A university that was still asked is told (D135), and the company when an Admin does it (D136). | `Challenge`, `Collaboration`, `Notification` |
