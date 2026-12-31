# TalentBridge Function Diagram

This document breaks the **TalentBridge** platform into functional modules and lists the functions each module provides. The modules follow the entities in `DATABASE_V2.md` and `DOMAIN_MODEL_V2.md`, plus the AI services of the Talent Bridge project. The reasons behind them are recorded in [`DECISIONS.md`](../../DECISIONS.md).

- **Backend:** ASP.NET Core (C#)
- **Database:** PostgreSQL through Entity Framework Core

> Keep this document synchronized with `DATABASE_V2.md` and `DOMAIN_MODEL_V2.md` whenever a module or function is added, removed, or renamed.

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
    P --> M9
    P --> M10

    subgraph M1["1. Accounts and Access"]
        direction TB
        F1C["Confirm an email address with a code before registering or applying"]
        F11["Register student with partner university email (verified at once)"]
        F12["Log in and log out (one account per email; access and refresh tokens); change the password"]
        F13["Profile setup after a student's first sign-in"]
        F14["Student profile: pick skills from the list, with suggestions"]
        F15["Role-based authorization (Student, Representative, Evaluator, Admin)"]
        F16["Find any account by name, email, role or organization, and disable or re-enable it (Admin; takes effect at once)"]
        F17["Add, list and change admin staff profiles (Admin; first Admin seeded from configuration)"]
        F18["Two-factor authentication: set up with a QR code, sign in with a code or a recovery code, new recovery codes, turn off (required for Admins, suggested to Representatives)"]
        F19["Reset a user's two-factor authentication (Admin); server command for a locked-out last Admin"]
        F1A["Limit sign-ins, registrations, refreshes, codes and password changes per address, email or account"]
        F1B["Health check of the database and the AI services (hosts and monitoring)"]
        F1E["Choose a new password with a code by email (forgotten password)"]
        F1G["Turn off two-factor authentication after a lost phone, with a code by email and a wait of 48 hours; cancel it with the link in a second email (students and evaluators)"]
        F1F["Notifications on the site: a bell with the number of unread ones, and a list that leads to each page"]
        F1H["Photo and profile background: upload, replace, remove; the photo is shown wherever the site shows the person (not to evaluators for students)"]
        F1I["Remove the photo or background of an account (Admin); its owner is told"]
        F1J["Archive an account and restore it (Admin): no sign-in, in no list, everything kept"]
        F1K["Delete an account permanently when its owner asks for it (Admin); shared work keeps the name"]
        F1D["Numbers for the home page of each role; for Admins also registrations and submissions per week"]
    end

    subgraph M2["2. Organization Management"]
        direction TB
        F21["Register company or university, set partner status"]
        F22["Manage representatives (Admin; a university's lead adds its college representatives, renames, moves and disables them)"]
        F23["Manage evaluators (add, rename, disable, enable; by college at universities; D63, D64)"]
        F24["Representative console: staff, ongoing and evaluated challenges"]
        F25["Read-only list of students with their activity (the lead: whole university; a college representative: their college)"]
        F27["Appoint and replace a university's lead representative; the old lead moves to a college or is removed and disabled (Admin)"]
        F28["Manage a university's colleges (the lead and Admins) and each college's majors (its representatives)"]
        F29["Tell a student whether they may still pick their major, and let them pick it from the university's list once, which sets their college (not for students verified by ID card)"]
        F20["Change a student's major: within a college by its representatives, anywhere by the lead and Admins; between colleges by a transfer the receiving college accepts"]
        F26["Merge duplicate universities (future work; approval links a listed university instead)"]
    end

    subgraph M3["3. Challenge Management"]
        direction TB
        F31["Create challenge from the template (Public, or University: for the students of one partner university)"]
        F32["Edit, publish and close challenge (only an open one can be closed; every edit is re-checked; template rules run in the backend; Admin edits are not checked)"]
        F33["Browse, search and filter visible challenges"]
        F34["Mark challenge completed by the winning team"]
        F35["Unblock a blocked challenge (Admin)"]
        F36["Check challenges by hand when the AI service fails (Admin)"]
        F37["Choose categories when the classifier is unsure; manage the category list (Admin)"]
        F38["Ask a partner university to run a company's challenge together; its lead accepts, or declines with a reason (an Admin when there is no active lead; D135)"]
        F39["Go to another university or to all students until the first team exists; withdraw a challenge that waits or was declined"]
        F30["Follow an accepted collaboration, read only: teams, submissions sent, winner (the university's representatives)"]
    end

    subgraph M4["4. Team Management"]
        direction TB
        F41["Create a team for one challenge (leader added automatically; one team per student per challenge)"]
        F42["Invite members (leader only); students accept or decline; remove (leader) or leave"]
        F43["View team and its members"]
        F44["Solo team for individual work"]
        F45["Members change only while forming; fixed from submission to result, then closed"]
        F46["Ask to represent the university; its lead or the college of the leader's major approves or declines"]
    end

    subgraph M5["5. Submission Management"]
        direction TB
        F51["Submit solution URL for a challenge (once per team; all members eligible)"]
        F52["Track submission status and rejection feedback"]
        F53["View submissions per challenge"]
        F54["Edit the solution link until the deadline"]
        F55["Profile: every submission the student was recorded in, won or not"]
    end

    subgraph M6["6. Evaluation"]
        direction TB
        F61["Start review after the deadline (UnderReview)"]
        F62["Score 0-100 and write what worked well and what to improve (one per evaluator, editable until the result)"]
        F63["Reject an invalid submission with optional feedback"]
        F64["Select winning submission (at least one reward, others become NotSelected, challenge closed)"]
    end

    subgraph M7["7. Rewards and Job Offers"]
        direction TB
        F71["Grant one or more rewards, each with a description, to the winning team"]
        F72["Change or delete a reward (Admin override, change recorded)"]
        F73["Send job offer to one or more students (attached to a win: any of the recorded members, company's choice)"]
        F74["Accept or decline an offer (each recipient)"]
        F75["Withdraw an offer from pending recipients (Representative or Admin)"]
    end

    subgraph M8["8. AI Services"]
        direction TB
        F81["Recommend challenges by the categories a student contributes to"]
        F82["Classify challenges into one or more categories"]
        F83["Detect and block low-effort challenges (copies only within the organization's open challenges)"]
        F85["Re-send challenges missing from the text AI's index (at startup, every 6 hours, or when an Admin asks)"]
        F84["Flag student ID images that may be AI-generated (separate ID verification AI)"]
    end

    subgraph M9["9. Student Verification"]
        direction TB
        F91["Apply with a student ID image: JPEG, PNG or WebP up to 5 MB and 70 million pixels, with a clear error to upload a smaller one (non-partner university only, no account yet, limited per email and per IP)"]
        F92["Pick university from the list as it narrows while typing, or keep the typed name when nothing matches"]
        F93["Review application with the AI flag and the image; approve, or reject with a required note (Admin)"]
        F94["Create account, student and new university on approval, or link a listed university instead"]
        F98["Check the applicant's major against the ID image and correct it on approval (Admin)"]
        F95["Email the applicant that there is a decision; show it when they log in"]
        F96["Reapply with new proof after a rejection"]
        F97["Delete ID images 30 days (configurable) after the decision"]
        F99["Delete a rejected application permanently, with its image and everything in it (Admin)"]
    end

    subgraph M10["10. Support"]
        direction TB
        F101["Open a support thread (Representative for themself, or Admin naming the representative)"]
        F102["Exchange messages in real time (SignalR hub; the thread's college representatives and the lead, or the whole company, and every Admin)"]
        F103["Assign a thread to a staff member, close and reopen it (Admin)"]
        F104["Report a student to Admins (the lead: any of the university's students; a college representative: their college's)"]
        F105["Move a thread between a college and university-wide (college representatives to the lead; the lead and Admins to any college)"]
    end

    M1 --> M2
    M1 --> M9
    M2 --> M3
    M2 --> M10
    M3 --> M5
    M4 --> M5
    M5 --> M6
    M6 --> M7
    M8 -.-> M3
    M8 -.-> M9
```

**How to read it**
- Solid arrows show the main flow of the platform: accounts are created, organizations are registered, companies and universities post challenges, teams submit, evaluators score, and winning teams receive rewards and possibly job offers.
- Applicants from non-partner universities pass through Student Verification (module 9) and get an account only when an Admin approves them.
- Representatives and TalentBridge staff talk through Support (module 10).
- The dotted arrows mean the AI module supports other modules. It classifies, recommends and screens challenges, and it flags suspicious student ID images for the Admin. It never rejects anything on its own.

---

## Modules and Data

| Module | Main entities | Functions |
| :--- | :--- | :--- |
| 1. Accounts and Access | `Account`, `EmailConfirmation`, `RefreshToken`, `TwoFactorRecoveryCode`, `TwoFactorEvent`, `TwoFactorReset`, `Notification`, `OutgoingEmail`, `AccountPicture`, `Admin`, `Student`, `Skill`, `StudentSkill` | Confirm an email address with a code (D100), register, log in, refresh and log out, change the password (D92), choose a new one when it is forgotten (D103), two-factor authentication with recovery codes and resets (D86, D87), also by email after a wait (D108), limits on attempts (D70, D82), authorize by `AccountRole`, disable accounts, archive and restore them or delete them permanently (D130), add and list staff profiles, health check (D77), numbers for the home pages (D105), notifications on the site and emails that wait for room (D104), photos and profile backgrounds (D124), a student's profile with skills and the setup after the first sign-in (D12, D102) |
| 2. Organization Management | `Organization`, `Representative`, `Evaluator`, `Student`, `College`, `Major`, `MajorTransfer` | Register organizations and set partner status, appoint a university's lead (moving or removing the old one), manage representatives, colleges, majors and evaluators, representative console, college-scoped read-only student list, students pick their major once, representatives change majors and transfer students between colleges. Future work: merge duplicate universities (D53) |
| 3. Challenge Management | `Challenge`, `ChallengeCategory`, `ChallengeSkill`, `Collaboration` | Create from the template, edit with re-check, publish, close, search, mark completed, unblock, manual check by Admins when the AI service fails, ask a university to run a company's challenge together and follow it (D135) |
| 4. Team Management | `Team`, `TeamMember`, `TeamInvitation` | Create a team per challenge, invite members (leader only) who accept or decline, remove members or leave while forming, view teams, ask to represent the university and have the university's lead or the college of the leader's major decide (D66) |
| 5. Submission Management | `Submission`, `SubmissionMember` | Submit solutions (recording the team's members), edit the link until the deadline, track status and feedback on the profile, list submissions per challenge |
| 6. Evaluation | `Evaluation`, `Submission` | Start review after the deadline, score with two feedback texts, reject invalid work, select the winner (others NotSelected), team feedback without scores |
| 7. Rewards and Job Offers | `Reward`, `JobOffer`, `JobOfferRecipient` | Grant rewards; Admins change or delete them; send (to one, several or all of the winning team), answer and withdraw job offers |
| 8. AI Services | `Challenge`, `ChallengeCategory`, `Category`, `Student`, `StudentVerification` | Recommend, classify, block low-effort challenges, re-send missing challenges to the index (text AI); flag suspicious ID images (separate ID verification AI) |
| 9. Student Verification | `StudentVerification`, `Account`, `Student`, `Organization`, `Major` | Apply with ID proof and an optional major, Admin review checking the image and the major, create the account on approval, show the result at login, reapply, delete old images, delete a rejected application |
| 10. Support | `SupportThread`, `SupportMessage`, `Representative`, `Admin`, `College` | Open threads in a college or university-wide, exchange real-time messages, move threads between scopes, assign, close and reopen threads, report students |

---

## Actors and Modules

| Actor | Modules |
| :--- | :--- |
| Student | 1, 4, 5, 9 (applicants from non-partner universities), picking a major in 2, plus browsing in 3, answering offers in 7, and recommendations in 8 |
| Representative (company or university) | 1, 2 (console, evaluators, student list for universities; a university's lead also manages colleges and college representatives, college representatives their majors; changing students' majors and transfers between colleges), 3 (post and edit challenges), reading submissions in 5, sending (companies) and withdrawing offers in 7, 10 |
| Evaluator (company or university) | 1, 3 (post and edit challenges), 6, 7 (rewards; job offers for company evaluators) |
| Admin (`AccountRole.Admin`, TalentBridge staff with a profile) | 1 (staff, disabling accounts, resetting two-factor authentication), 2, 9 (review), 10, unblocking, checking by hand, editing, closing and re-categorizing any challenge and managing the category list in 3 (not posting, D62), changing and deleting rewards and withdrawing offers in 7, re-sending challenges to the text AI in 8 |
| Server operator (a shell on the server, no account) | The two-factor reset command for a locked-out last Admin in 1 (D86) |

---

## Key Business Rules

- Every login is one `Account`, identified by its normalized email, with one `AccountRole` and one matching profile. Admins have a staff profile (name, job title). A disabled account cannot log in, and its open sessions stop working at once. A session uses a short-lived access token and a refresh token that is replaced on every use. A replaced token used again ends every session of the account, except within 10 seconds, when several tabs renewing together get the same new one (D94).
- Admins must use two-factor authentication with an authenticator app; Representatives, Evaluators and Students may (D86, D123). A representative's home page suggests it until it is on or the suggestion is dismissed. A code works once, 10 one-time recovery codes replace a lost app, and an Admin can reset another account. Turning it on needs the password (D87).
- Every new password has at least 8 characters with a capital letter, a small letter and a number, English letters only. It is not one of the most common passwords and does not contain the owner's name or email. The page ticks the rules off while it is typed. Passwords from before this rule keep working (D129).
- An Admin can archive an account: nobody signs in with it, no list shows it, everything is kept, and it can be restored. When its owner asks for it, an Admin deletes it permanently: the profile, photo, background, skills, notifications, sessions and ID application are removed, and shared work stays with the name. This cannot be undone. Never the last Admin who can sign in, a university's lead, or the Admin's own account (D130).
- Changing the password needs the current one, and a code with two-factor authentication on. It ends every other session of the account (D92) and every sign-in still in progress with the old password (D94).
- A forgotten password is replaced with a code sent to the account's email address (D103). The answer never shows whether an address has an account, and takes the same time. Every session ends, and two-factor authentication stays on.
- A student or an evaluator who lost the phone and the recovery codes can have two-factor authentication turned off with the password and a code by email, 48 hours later (D108). A second email tells the time and has a link whose page cancels it with a button; a valid code cancels it too. Not possible for 7 days after a new password by email, and never for Admins and Representatives.
- Sign-ins, registrations, refreshes, codes, password changes, ID applications and health checks are limited per address, email or account; over a limit the answer is 429 with the time to wait (D70, D82, D86, D92). Behind the frontend server the address is the user's own, which the frontend forwards (D71, D88).
- Only verified students get an account.
- A student picks up to 20 skills from a list and cannot add new ones to it. The list starts with common skills of every field, and challenges add to it once they have opened. The skills improve the recommendations; nobody but the student sees them (D102).
- Students, representatives and evaluators are told on the site what others did that concerns them, never about their own actions (D104). That includes an Admin who closes or withdraws a challenge, and an early end of a challenge that a university had accepted (D136). An applicant gets one email when there is a decision, which says neither the decision nor the reason. At least 100 of the day's emails stay free for codes.
- Every account can have a photo and a profile background (D124). The photo is shown to those who already see the person, but evaluators never get students' photos, and a solution's members have none. The server keeps only its own small copies. An Admin can remove them.
- Nobody registers or applies with an ID without confirming the email address with a code sent to it (D100).
- A student of a partner university registers with an email that matches the university's `EmailDomain` and is verified at once.
- An applicant from a non-partner university applies with a student ID image (JPEG, PNG or WebP, at most 5 MB). This route is refused if the email domain matches a partner university, or a partner university is picked or typed, and attempts are limited per applicant email (5 per 15 minutes) with a wider per-IP guard. The university list narrows as the applicant types; when nothing matches, the typed name is kept. The ID image check runs on a separate ID verification AI, not the text AI. An Admin reviews every application, and the AI check only adds a suspicious flag. A rejection needs a note for the applicant. The account, the student and (if typed in) the university are created on approval; the Admin may link a listed university instead, so no duplicate is created. The applicant sees the result by logging in with the email and password used to apply. A rejected applicant can apply again.
- ID images are kept in private file storage on the server and deleted a set time after the decision.
- An Admin can delete a rejected application permanently, with its image and everything in it, after a question that says that it cannot be undone. Pending and approved applications cannot be deleted this way. The person may apply again (D132).
- Students of non-partner universities can use the whole site except `University` challenges.
- A team is formed for one challenge, with its creator as the `Leader`; a student is in at most one team per challenge and forms new teams for other challenges (D46). Only the leader invites and removes members; a student joins only by accepting an invitation, and any member except the leader can leave (D42). Members change only while the team is forming: they are fixed from submission to result, and the team is closed afterwards (D46). A team of one is allowed, so solo and group work use the same functions.
- Only a university's lead, or a representative of the college of the team leader's major, approves a team's request to represent it; every member must come from that university (D47, D66).
- A team submits once, to its own challenge, while it is `Open` and before the deadline, and can replace its link until then (D43). Every member must be eligible for the challenge and the team size must fit its optional limits (D44). Submitting records the members; a student's history comes from that record (D46).
- Challenges are shown only to signed-in users. Students browse only running challenges: `Open`, deadline not passed, `Public` or targeting their own university. A challenge that is closed or past its deadline drops out of browsing and is reachable only by students recorded in a submission to it, from their profile (D40, D46). Representatives and evaluators see `Open` and `Closed` challenges for their audience and every challenge of their own organization, and Admins see all. Check results and moderation details are shown only to the posting organization (at a university, the challenge's college and the lead, D64) and to Admins; the check's Admin notes only to Admins (D60).
- Representatives and evaluators of a company or university can post challenges using the challenge template. A university's college representatives and evaluators post for their own college; the lead chooses the college (D64). A company challenge is either `Public` or for the students of one partner university (`University`). A `University` challenge is visible only to students of that partner university.
- A company's challenge for one university is a collaboration (D135). When it has passed the check, the university gets a request, and students see the challenge only after its lead has accepted. The lead can decline with a reason. The college representatives read the requests. An Admin answers only while the university has no active lead. Nobody accepts after the deadline. An Admin's edit, unblocking or manual check never replaces the answer.
- Until the first team exists, the company can take the challenge to another university, which gets a new request, or open it to all students. The same university is asked again only about a changed challenge. A challenge that waits or was declined can be withdrawn, which is final. Any other edit keeps the acceptance, runs the check again and tells the university.
- After accepting, the university's representatives follow the challenge read only: the lead sees every team, a college representative those whose leader studies in the college, all of them the totals and the winner. The university cannot cancel by itself; it contacts support, and an Admin can close the challenge (D135).
- The AI service assigns one or more categories to every challenge, at most three, or marks it unclear so the poster chooses. Every post and every edit is checked for low effort; a failing challenge is blocked, not deleted, and an Admin can unblock it. Admins can edit and re-categorize any challenge, also a closed one; their edits are not checked and open the challenge (D62). The posting organization and Admins can close a challenge only while it is `Open` (D118). If the AI service fails, the challenge waits in `PendingReview` until an Admin checks it by hand.
- A challenge is blocked as a copy only when it nearly matches another challenge of the same organization that is open now or waits for a university (at a university, of the same college, D65); re-running a closed challenge and fixing a blocked, declined or withdrawn one are allowed (D135). A near match with another organization's challenge only adds a note that Admins see (D60).
- The text AI keeps each challenge's vector; the backend re-sends any published challenge it is missing, at startup, every 6 hours and when an Admin asks (D58).
- Only the posting organization's evaluators evaluate its challenges. For company challenges, they are always the final evaluators. A university's challenge belongs to one of its colleges, and only that college's evaluators evaluate it; its representatives, the lead and Admins manage it (D64).
- A submission moves from `Submitted` to `UnderReview` to `Evaluated`, then ends as `Winner` or `NotSelected`. `Rejected` is only for invalid submissions and can carry feedback. Review starts after the deadline, or once the challenge is closed.
- Each evaluator gives a submission at most one evaluation: a score from 0 to 100, "What worked well" and "What to improve". Students see only their own team's feedback texts once the result is out, never scores, rankings or other teams' evaluations.
- Every `Winner` or `NotSelected` submission counts as participation on its recorded members' profiles.
- Selecting a winner requires at least one reward and every other submission already `Evaluated` or `Rejected`. The other evaluated submissions become `NotSelected`, an open challenge is closed, and `Challenge.CompletedByTeamId` holds the winning team's `Id` (a team of that challenge).
- A reward goes to the whole team, has a description and records the evaluator who granted it. Rewards are never deleted by cascade. Only an Admin can change or delete one, through an explicit override that records who changed it; deleting a reward an offer is attached to keeps the offer as one on its own.
- Job offers are optional and are not rewards. A company's representatives or evaluators send them, attached to a win or on their own, to one or more students; an attached offer goes only to the winning submission's recorded members, and the company chooses which: one, several or the whole team. Each recipient answers separately and sees only their own status. Representatives and Admins can withdraw an offer, which affects only pending recipients.
- A university has one lead representative, appointed by an Admin, and colleges with their own representatives, added by the lead. A student's major places them in a college. The lead sees all of the university's students and a college representative their college's, but neither can change them, apart from their major (D56). They report problems to Admins through a support thread (D55).
- Students pick their own major only once, and students verified by ID card not at all: the Admin checks the major against the ID card at review. Afterwards a college representative changes majors within the college, a move to another college needs the receiving college to accept a transfer, and the lead and Admins change majors directly. A lead who leaves the university is removed and disabled, keeping their history (D56).
- Support threads are real-time: messages are stored, then pushed to everyone who joined the thread. Every Admin can read and reply. A company's threads are open to all its representatives. A university's thread belongs to a college (its representatives and the lead) or is university-wide (the lead only); a thread about a student goes to the student's college. College representatives can move their thread to the lead, and the lead and Admins move threads to any college. Only Admins assign, close and reopen; a closed thread is read-only until reopened (D54, D55).
