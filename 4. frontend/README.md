# TalentBridge frontend

Blazor Server app (.NET 10) with the TalentBridge pages, in Arabic and English. Every page is interactive over a live connection to this server, and this server calls the backend API for each user: browsers never call the API themselves (D88). It can be installed as an app, which needs a connection like the site (D138).

## Run

Start the backend first (`backend/Readme.md`, "Run"; it listens on `http://localhost:5076`), then, from this folder:

```bash
dotnet run
```

and open http://localhost:5049. In Development, `appsettings.Development.json` points `Api:BaseUrl` at the backend, and the Data Protection keys stay in the user profile.

## Settings

Set them as environment variables (a double underscore for each `:`):

| Setting | Required | What it is |
|---|---|---|
| `Api__BaseUrl` | Always (Development has it in `appsettings.Development.json`) | The backend's address **as this server reaches it**, for example `http://127.0.0.1:8080`, or `http://backend:8080` inside Docker Compose. The live support connection goes there too (`/hubs/support`, D120). The startup stops without it. |
| `Api__Host` | When `Api__BaseUrl` is not the API's public host name | The API's public host name (for example `api.talentbridge.example`), sent as the `Host` header so the backend's `AllowedHosts` accepts the call (D74). |
| `Api__TimeoutSeconds` | No (30) | How long one API call may take. |
| `Api__UploadTimeoutSeconds` | No (90) | How long a call with a file may take. Keep it longer than the API's wait for the check of an ID (`IdVerificationAi__TimeoutSeconds`, 30), or a slow check looks like a failed application (D98). |
| `DataProtection__KeysPath` | Outside Development | A private, persistent folder for this server's Data Protection keys (D90). The startup stops when it is missing or not writable. See "Sessions". |
| `Sessions__MaxTabSessions` | No (10000) | How many sign-ins without "Remember me" this server keeps in memory at most (D97). An entry is about 1 to 2 KB. When it is full, the oldest one with no open tab is dropped first. |
| `Sessions__EndAfterClosing` | No (00:01:00) | How long after its last tab was closed a sign-in without "Remember me" ends (D109). At least 10 seconds: a page that is loaded again must be back by then. |
| `Sessions__EndWhenUnused` | No (08:00:00) | How long such a sign-in lasts when no tab is connected and none said that it closed: a sleeping computer, a lost connection, a browser that crashed (D109). |
| `ForwardedHeaders__KnownProxies__0`, `ForwardedHeaders__KnownNetworks__0`, `ForwardedHeaders__ForwardLimit` | Behind a reverse proxy | The proxy in front of **this** server, as for the backend (D71). Only its `X-Forwarded-For` is believed. |
| `AllowedHosts` | Outside Development | The frontend's public host name. More than one are separated by `;`; the first one is the one the container's health check asks for. |
| `Site__Host` | No | The site's one name, without the scheme (D133). Whoever comes by another name in `AllowedHosts`, such as `www.talentbridge.company`, is sent to the same page there (301, or 308 when it is not GET or HEAD). Without it every name in `AllowedHosts` shows the site. A value that is not a host name stops the startup. |
| `Contact__Email` | No | The address that the privacy policy and the terms name, for questions and for asking that an account be deleted (D126). `appsettings.json` has it: support@talentbridge.company. If it is emptied, both pages say that it is missing. A value that is not an email address stops the startup. |
| `Hsts__MaxAgeDays` | No (365) | How long browsers keep to HTTPS after a visit (D74). 7 for a first deployment, 365 once HTTPS has been stable for a few weeks. |

## Docker and the staging site (D99)

`Dockerfile` builds the website as a container that runs as a non-root user on port 8080. `docker-compose.yml` starts it next to the backend as the service `frontend`, with these settings from `.env` and its Data Protection keys on the volume `frontend-keys` (`backend/Readme.md`, "Docker"). It must stand behind a reverse proxy with HTTPS that passes WebSockets.

`GET /health` says that this server is up, and nothing about the API. Docker calls it every 30 seconds, with the first name in `AllowedHosts`, because any other is refused.

The real site runs from the same image behind Pangolin: `backend/Readme.md`, "The real site" (D133).

Finished parts are tested on the staging VM, https://10.0.30.20: how to open it, the accounts, updates and resets are in `backend/Readme.md`, "Staging site". When a page needs data to be tested, add it to `make_test_data()` in `deploy/staging/seed.py`.

`RequiresAspNetWebAssets` in `TalentBridge.csproj` must stay: without it, an image that restores the packages before the pages are copied has no `_framework/blazor.web.js`. The site then opens, but nothing on it works.

## The user's address and the API's per-IP limits (D88)

The backend limits sign-in, registration, ID applications, two-factor codes and more **per IP address** (D70, D82, D86). Because this server makes the calls, the backend would see this server's address on every call, and all users would share one limit: a few failed sign-ins would block everyone. So:

1. This server learns the user's address from the page request (`HttpContext.Connection.RemoteIpAddress`). Behind a reverse proxy it must trust that proxy (`ForwardedHeaders` above), or it would see the proxy's address.
2. `App.razor` passes the address into the interactive part as a root component parameter. Blazor protects those parameters with Data Protection, so the browser cannot change it.
3. The API client (`Api/ApiClient.cs`) sets `X-Forwarded-For: <user's address>` on **every** request (sign-in, refresh and sign-out included), replacing any other value.
4. **The backend must list this server** in `ForwardedHeaders:KnownProxies` (its address) or `KnownNetworks` (its network), so it believes the header from this server and from no one else. See `backend/Readme.md`, "Reverse proxy" and "Deployment checklist".

`frontend.Tests` checks steps 3 and 4's frontend side: every request carries the address, it cannot change once set, and none is invented when it is unknown (the call is then counted under this server's address, and a warning is logged). The backend's side (`ForwardedHeadersTests`) checks that clients behind a known proxy are counted separately and that anyone else's header is ignored.

**Check after deploying:** sign in with a wrong password from two different networks (for example a phone without Wi-Fi and a computer). Each gets its own 429 after the limit; if the second is blocked by the first's attempts, the backend does not trust this server yet.

## Sessions (D90, D97, D109)

- After sign-in the **access token** stays in this server's memory for that tab's connection and is renewed shortly before it runs out (15 minutes).
- The **refresh token** is also kept in the browser, encrypted with this server's Data Protection keys: with "Remember me" in local storage (kept until it expires, 14 days), otherwise in session storage (it ends with the tab, see "Closed tabs"). A page reload reads it back and signs in again.
- When the API refuses the refresh token (expired, revoked, account disabled), the session ends and the user is sent to sign in, then back to the same page.
- **The Data Protection keys must persist and be backed up.** They encrypt the stored sessions and protect the interactive connections. Lost keys sign everyone out (stored sessions can no longer be read) but lose no data. Keep `DataProtection__KeysPath` on a persistent volume, readable only by this server's account, and include it in the nightly backup (`backend/Readme.md`, "Backups").
- **Tabs with "Remember me"** share one refresh token through the browser's local storage. Before renewing, a tab reads the browser's copy and uses the newer one if another tab renewed it already. Tabs that renew at the same moment (for example when the browser restarts and reopens them) all send the same token, and the backend gives them the same new one within 10 seconds (D94).
  - When **another account** signs in with "Remember me" in a second tab, the first tab goes over to it (D90): the page is loaded again on that account's home page, with a notice that names both accounts. What the old account had started is cancelled, never sent as the new one, and the notice says so. The browser tells the tab at once; a tab that missed it finds out when it renews its token. Tabs without "Remember me" keep their own account.
- **Duplicated tabs without "Remember me"** share one session on this server (D97). "Duplicate tab" copies the session storage, which holds a random session ID next to the refresh token. By that ID `Auth/TabSessions.cs` keeps the newest tokens in memory: the tabs renew once, every open tab gets the new tokens, and a tab that slept or reloaded takes them from there. Signing out in one of them ends all of them. Signing in again in one of them starts a session of its own.
  - The entry belongs to the browser that signed in, by the cookie `tb-browser` (random, HttpOnly, SameSite=Lax, ends with the browser). Outside Development it is `Secure`, so the site must be opened over HTTPS. A copy in a browser with another cookie never gets newer tokens.
  - **Known limitation:** a tab that slept through a renewal, followed by a restart of this server, must sign in again, and this ends the account's other sessions. (Not when it slept for more than 8 hours: then only this tab signs in again.)
  - The list is in this server's memory. With more than one frontend server, a browser must always reach the same one (Blazor Server needs that anyway).
- **Closed tabs without "Remember me"** stay signed out (D109). The browser's "Reopen closed tab" (Ctrl+Shift+T) brings a tab back with its session storage, so this server ends the session itself:
  - Each page load gets a random key. When the page goes away, `js/app.js` sends it to `POST /tab-closed`. If no tab of that session is back within a minute, `Auth/ClosedTabs.cs` ends the session here and revokes its token at the API. Loading the page again takes a second or two, so nobody notices.
  - A tab that sleeps or loses its connection says nothing and stays signed in, for up to 8 hours. The same goes for a browser that crashes, and for phones that end the browser without a word.
  - Opening another site in the same tab counts as closing it: "Back" works for a minute.
- Tokens, session IDs, page keys and the cookie are never logged.

## What the browser may do (D125)

`Startup/SecurityHeaders.cs` sends the same headers with every answer. The content policy names every place a page loads something from:

- **Scripts** come only from files of this site. A `<script>` with code in it, `onclick="…"` in the HTML and `eval` do not run. Put scripts in `wwwroot/js/app.js`.
- **Fonts and their styles** come only from this site too (D128): the files and their licences are in `wwwroot/fonts/`, and `wwwroot/css/fonts.css` names them. **Pictures** may also come from `data:` and `blob:` addresses. Anything from another place stays empty until it is added there; the browser's console names what was blocked.
- No other site can show ours in a frame, and links to other sites do not tell them which page the user came from.

A page to return to after signing in always goes through `LoginPaths.SafeReturn`, which only lets pages of this site through.

## The installable app (D138)

Phones and computers can install the site: an icon with our logo, and a window without the browser's bars. It is the same site on the same server, so an update reaches it like any browser. Without a connection it shows "You are offline" and a button to try again; no page works then.

- **`wwwroot/manifest.webmanifest`** has the name, the colours and the icons. `App.razor` links it with `crossorigin="use-credentials"`, or a login in front of the site (Pangolin) would refuse it.
- **`wwwroot/assets/app/`** has the icons, made from `assets/logo.svg`. A new logo needs new ones: 192 and 512 pixels on a clear background; 512 on white with the logo at 78 % (Android cuts it into its own shape); 180 on white with the logo at 82 % (iPhone).
- **`wwwroot/service-worker.js`** shows the offline page, and does nothing else. The page is text in that file, with copies of the logo and the colours; a test compares them with the originals.
  - **It must never store anything.** A stored page could belong to someone else, and a stored file could be from before an update. `InstallableAppTests` fails when the file names a store.
  - It looks only at the opening of a page and passes on every answer. Files, the live connection and `POST /tab-closed` are left to the browser.
  - Browsers run it only over HTTPS and on `localhost`, so not with a certificate they don't know.
  - To take it away one day, don't delete the file: browsers would keep the worker they have. Replace its content with `self.registration.unregister()`, and remove the line in `js/app.js` that starts it.
- **The colour of the bar** at the top of the screen is that of our header: `showTheme` in `js/app.js` changes it with the theme.

**The sign-in in the app** follows the rules under "Sessions". Closing the app is closing a tab: without "Remember me" it asks for the sign-in when it is opened again, with it the app stays signed in. On Android and on computers the app shares "Remember me" with the browser it was installed from. On an iPhone it has a storage of its own, so people sign in once in the app.

## Errors (D91)

`Components/Shared/ApiProblem.razor` shows a failed call: a short message by status in the language of the page (validation 400, 401, 403, 404, 429, 500 and an unreachable API), the API's title, the field errors and the trace id to quote to support. For 429 it counts down `Retry-After` and the form stays disabled until then (`ApiProblem.Blocks`).

The API's titles are in English. `Api/ApiTitles.cs` has the Arabic of every one (D110). `ApiTitlesTests` reads the titles from the backend's code and fails when a new one has no text there, and when a text there is no longer in the backend. The messages on single fields (`Api/FieldErrors.cs`) are in plain words in both languages; `FieldErrorsTests` compares them with the fields and rules of the backend's request bodies. A title that only names the status, such as "Not Found", is left out.

The backend writes its titles for programmers. Where the site has other words ("solution" for "submission", "platform admin" for "Admin"), `Api/ApiTitles.English.cs` has the text of the English pages (D134). `ApiTitlesTests` fails when a title would show one of the old words, and `TranslationTests` when a text of the site has one.

Some titles say everything: `ApiTitles.SaysItAll`, for now those about the email code (D100). They are shown alone, without the message by status.

## Registration in two steps (D100)

`/register` and `/apply` ask first for the university and the email address. The API sends a 6-digit code there, and for the right code it gives a signed proof, which the second step sends with the form.

- `Auth/StartedRegistration.cs` keeps how far the registration is in the tab's session storage, encrypted like the session (D90): the university, the address, the attempt and the proof. A reload or a new connection goes on at the same step. The name, the passwords and the picture are never kept there.
- When the API says that the proof ran out or is missing, the page goes back to the first step and keeps what was typed.
- `Components/Shared/WaitButton.razor` is a button that works again only after a wait, which it counts down.
- In Development the backend writes the emails to its folder `App_Data/emails`; read the code there.

## A forgotten password (D103)

`/forgot-password` asks for the email address, then for the code from the email and the new password. The page never says whether the address has an account, because the API does not say it either; it tells what to check when no email comes.

- `Auth/TabStore.cs` keeps an object in the tab's session storage, encrypted. The registration (`StartedRegistration`) and the new password (`StartedPasswordReset`) use it, so a reload goes on at the same step. Passwords and codes are never kept.
- The styles of `.one-card` in `wwwroot/css/common.css` are for a page with one small form in the middle.

## A lost phone (D108)

On the page that asks for the two-factor code, a student or an evaluator finds "Lost your phone and your recovery codes?". It leads to `/lost-phone`, which explains the wait, sends a code and takes it. The sign-in page hands over its two-factor token in memory (`SignInService.LostPhone`), so the page works only after the right password. What was asked for is kept in the tab (`StartedTwoFactorReset`): after a reload the code can still be entered, but another one needs the password again.

- `/keep-two-step?token=…` is the page behind the link in the second email. Opening it sends nothing; only its button calls the API, because programs that check emails open links by themselves. The backend writes this address (`EmailOptions.KeepTwoFactorAddress`), so change both together.
- While a request waits, the sign-in page shows its time. For Admins and representatives, whose accounts only an Admin can reset, it says so.

## Forms (D98)

- **Text fields use `@bind`**, or `@bind` with `@bind:event="oninput"` where the page must react to every key. Never `value="@text"` with `@oninput`: over a real network the server's answer is older than what the field holds by then, and letters get lost. On localhost it looks fine. `InputTests` fails on such a field.
- **A password that somebody chooses** has the field `Components/Shared/NewPasswordInput.razor`. It lists the rules of the password standard (D129) and ticks each off while the password is typed. The form calls its `Accepts()` before it sends anything. The rules are in `Data/PasswordStandard.cs`, the same file as in `backend/Auth/`; `PasswordStandardTests` fails when the two, or their lists of common passwords, differ.
- The browser checks `required`, `type="email"` and `minlength` before the form is sent. What it cannot check goes under the field as `<p class="field-problem">`, with `aria-invalid="true"` on the field. After sending, `tb.focusProblem` puts the cursor in the first such field.
- Keep the button disabled while the form is sent, and also return at once when the form is already being sent: two quick presses arrive before the button is drawn as disabled.
- Picking from a list: `Components/Shared/SearchField.razor`. It finds the names through a function of the page, in the API or in a list the page already has.
- A file: check its size and type before sending, show how much has arrived, and call the API with `PostFormAsync`, which has the longer time limit.
- After a form is sent, show the result in its place with `tb.showResult`.

Student registration (`/register`, `/apply`) is the example for all of this, in two steps (D100). To try such a page as on a real connection, add 50 to 100 ms each way; most faults of this kind do not show on localhost.

## Pages with data from the API (D101)

The student's pages are the example (`Components/Pages/Student`).

- `@inherits DataPage` (`Components/Shared/DataPage.cs`) gives the page the API client, the navigation and the visitor's clock. Pass `Leaving` to the calls that only read: they stop when the visitor leaves. Calls that change something run to their end.
- `<Loading Error="error" OnRetry="LoadAsync" />` stands in the page's place until the data is there, and shows what went wrong with a button to try again.
- What a list shows (search, filter, page) goes into the address with `Query.Of(...)` and is read back with `[SupplyParameterFromQuery]`, so Back, a reload and a shared link work. `<Pager>` links to the other pages.
- **Times:** the API's are UTC. Show them with `When(...)`, `Day(...)` and `TimeLeft(...)`, and turn a typed one back with `Clock.ToUtc(...)`. They use the browser's time zone, or `Asia/Amman` when it gives none.
- **Numbers with a noun:** `L.Count(5, Noun.Day)`. Arabic has other forms for 1, 2, 3 to 10, 11 to 99 and 100. A new noun goes into `Services/Noun.cs`.
- **What cannot be undone** gets a `<ConfirmButton>`, which asks once more in its own place.
- When the API refuses an action, read the data again: it is no longer what the page showed.
- `frontend.Tests/Infrastructure/StudentRig.cs` shows a page with a faked API and `Samples.cs` has the answers. `ApiShapesTests` compares the records in `Api/` with those of the backend, so a renamed field fails a test instead of staying empty on the page.

### Lists and people of an organization (D113)

- The styles of these pages are in `wwwroot/css/common.css`, "Lists and boxes": `.page-title`, `.panel`, `.pill-tabs`, `.row-card`, `.review-head`, `.facts`, `.account-form`.
- `<RepresentativesCard>` and `<EvaluatorsCard>` show and change the people of an organization, for an Admin, a company or a university. `<NewAccountForm>` adds one, `<AddedAccount>` shows the first password once, and `<RenameForm>` changes a name (and an Admin's job title, D107).
- `<PersonRow>` is one account with its buttons, on those cards and in the list of all accounts at `/admin/users` (D106). There `<AccountRow>` wraps it, adds `Facts` (role, organization, dates and two-factor) and the buttons that archive, restore and delete an account (D130).
- `<DeleteApplication>` deletes a rejected ID application, in the list and on its page, after a question (D132).
- `<ChallengeText>` shows what a challenge says, for every role.
- `Data/ReviewReasons.cs` has the Arabic of the automatic check's reasons. When a rule in the backend or a note in `ai/text-service` changes, `ReviewReasonsTests` fails until its Arabic is there.

### Posting and following a challenge (D114)

- The pages of companies and universities are thin: they give their addresses to a shared part in `Components/Shared`. `<PostedChallenges>` is the list, `<NewChallenge>` the form's page, `<PostedChallenge>` one challenge with its solutions, `<SolutionDetails>` one solution.
- `<ChallengeForm>` posts a new challenge, or changes the one it gets in `Existing`. The numbers in `Data/ChallengeTemplate.cs` are the backend's; a test compares them.
- `<TextList>` is a list of single lines (objectives, deliverables, criteria). `<SkillPicker>` finds skills by their Arabic or English name and adds new ones; with `OnlyListed`, for students, it adds none.
- `<RewardList>`, `<SolutionMembers>` and `<FeedbackTexts>` show the parts of a result, for students too.
- `Api.SendCheckedAsync` is for calls that wait for the AI: it has the longer time limit of an upload.
- **A company's challenge together with a university (D135):** `ChallengeResponse.OtherUniversity` is the university that a company's challenge is for, `Partner` the one that has accepted. `<ChallengeUniversity>` writes the first as "for students of" and the second as "in collaboration with". `<WithdrawChallenge>` gives up a challenge that never opened; an open one is closed with `<CloseChallenge>`.
- **Evaluators (D115)** get the same parts with one more parameter: `Evaluates` on `<PostedChallenge>`, `SolutionsAddress` on `<SolutionDetails>`. The latter then shows `<ScoreSolution>`, `<RejectSolution>` and `<ChooseWinner>`. After an action it reads the solution again in place, so that what is typed elsewhere on the page stays.

### The Admin's review of ID applications (D116)

- `<IdPicture>` shows the picture of a card. The server reads it from the API and sends it over the page's own connection (`tb.showPicture` in `js/app.js`): it has no address, and the browser does not store it. Use the same way for any other private file; only small photos are written into the page itself (D124).
- `<ApplicationDecision>` collects the decision and `AdminApplication` sends it. `UniversitySearch.AlikeAsync` finds the listed universities whose names are like a typed one (`Data/UniversityNames.cs`).
- `Data/IdCheckReasons.cs` has the Arabic of what the ID check noticed. When a text in `ai/id-service` changes, `IdCheckReasonsTests` fails until its Arabic is there.
- `AdminCounts` holds the numbers in the sidebar and the oldest application that waits.

### The university representatives' pages (D117)

- `<CollegeList>` and `<StudentList>` are for a university and for an Admin. What a visitor may change comes from the account: the lead and an Admin everything, a college representative the own college.
- `<StudentRow>` holds the form for another major. It decides between a direct change and a transfer request, and says so before saving. `MajorTransferResponse.MayBeDecidedBy(account)` and `MayBeCancelledBy(account)` hold the rules for a transfer. The API checks them all again.
- `Data/TransferNotes.cs` has the Arabic of the notes that the backend writes into a transfer itself.
- `UniversityCounts` holds the numbers in the sidebar. Read it again after an answer.
- **Companies' requests (D135):** `<CollaborationDecision>` accepts or declines, for the lead and, with `ForAdmin`, for an Admin. It sends the `Revision` of the challenge that is on the screen, and the API refuses an answer to an older text. `<CollaborationTeams>` shows what came of an accepted one.

### Closing, fields and the Admin's other work (D118)

- `<CloseChallenge>` and `<ChallengeFields>` stand on the page of a challenge for its poster and for an Admin. "Close" is offered only for an open challenge (D118 says why).
- `<SolutionList>` is the list of a challenge's solutions. `<SolutionDetails ForAdmin>` shows one solution to an Admin, with a `<RewardEditor>` on each reward.
- `<RewardFields>` holds the fields of one reward (`RewardDraft`), for the evaluator who chooses the winner and for the Admin who corrects it.
- `<ChallengeForm ByAdmin>` changes any challenge without a check.
- `<PersonRow>` works for Admins too: without a `Path` it disables, enables and resets by email address.
- `/admin/fields` holds the categories. The Arabic of the 27 default ones is in `Data/CategoryNames.cs`; a new or renamed one is shown as typed, in both languages.

### Job offers (D119)

- `<JobOffers>` is the list for a company and for an Admin, `<SendJobOffer>` the form. With `?solution=…` in its address the form shows the members of that team, otherwise a field for email addresses (`Data/EmailList.cs` reads them).
- `<ReceivedOffer>` is an offer as the student sees it. After a refusal it calls `OnAnswered` with null: read the offers again.
- **Somebody else's email address** is shown with `<PersonEmail Address="@x" />` where the account may be deleted: on challenges, solutions, job offers and transfers. It then says "Deleted account" (D130).
- `<ConfirmButton Good="true">` is for something that is final but takes nothing away: its button is not red.
- A page for part of a role puts a `<RoleGuard When="…">` around its content, such as `EvaluatorOffers` for the evaluators of a company.

### Support chat (D120)

- The pages of the three roles are thin: `<SupportThreads>` is the list, `<SupportChat>` one conversation with `<SupportFacts>` and `<SupportActions>`, `<NewSupportThread>` the form. `?student=…` in the form's address reports a student; `?organization=…&representative=…` is an Admin who writes to somebody.
- `ISupportLive` (`Services/SupportLive.cs`) brings the news of the support hub, over one connection for each tab that this server holds. `Open()` starts it, `JoinAsync(id)` adds a conversation's messages. Its events come on any thread: answer them inside `InvokeAsync`.
- On `Missed` read everything again: it is raised after every connection, the first one included. `<SupportLost>` shows that the connection is gone.
- Never send through the hub. `Api.PostAsync` protects against a changed account and shows the API's errors.
- In tests, `rig.Live` (`Infrastructure/FakeSupportLive.cs`) raises the events. `SupportLiveTests` runs the connection itself against a hub in memory.

### Settings, profiles, home pages and unknown addresses (D121, D105)

- `<AccountSettings Address="…">` is the Settings page of every role. `<SecuritySettings>` reads whether two-step verification is on and shows `<PasswordSettings>` and `<TwoFactorSettings>`. What a role may not do comes from the API (`Required`).
- `<ProfileHead>` is the head of every profile page; `<OrganizationProfile>` is the page for a company and a university.
- `<HomeNumbers />` shows the numbers of `GET /api/statistics` for the signed-in role, and for an Admin `<WeeklyCharts>`. A new number needs a field in the backend's `StatisticsDtos.cs`, the same in `Api/StatisticsDtos.cs`, and a box here.
- An address without a page shows `Pages/NotFound.razor`. `Program.cs` sends it with the status 404, only for a request that wants a page.
- **A student's setup and skills (D102):** a first sign-in goes to `/welcome` (`SignInService`). `<FirstMajor>` and `<StudentSkills>` are its two steps. `<MySkills>` shows and changes the skills on the profile, and `<SetupCard>` reminds the student on the dashboard.
- **Notifications (D104):** `<NotificationBell>` stands in the top bar and asks once a minute; `<NotificationList>` is the page of every role. Both share the number through `UnreadNotifications`. `Data/NotificationTexts.cs` has the icon, the text and the page of each kind: a new kind in the backend's `NotificationKind` needs a line there and in `Api/NotificationDtos.cs`, or a test fails.
- **Photos and backgrounds (D124):** the API's answers carry a ticket under `Photo` for each person. Show it with `<span class="tile round @Initial.Color(email)" aria-hidden="true"><Photo Ticket="@p.Photo" Name="@p.Name" /></span>`: it draws the initials when there is none. `Photos` reads each picture once per page connection and writes it into the page, so it has no address. `OwnPictures` holds the visitor's own two for the menu and `<MyPictures>`, which stands on every profile page. `<AccountPictures>` is the Admins' part in the list of accounts. A solution's members have no photo on purpose. `Data/PickedImage.cs` checks a chosen picture before it is sent, here and for an ID card.
- `Components/ErrorDocument.razor` is what the browser gets when the server fails. It holds both languages, and `common.css` shows one. In Development the framework's own page with the details appears instead.
- **A new endpoint needs a page:** `EndpointCoverageTests` reads the calls from the source of the pages and compares them with the backend. Write the address in the call itself, or in a constant, so that it can be read. What has no page on purpose goes into its list, with the reason.

## Arabic and English (D95)

Every header has the switch (`Components/Shared/LanguageSwitch.razor`). It works without a reload and keeps what was typed. The choice is kept in the browser (`tb-language` in local storage); the default is Arabic.

**To write a page in both languages:**

1. Add `@attribute [Translated]` and `@inherits TranslatedComponent` (a layout: `@inherits TranslatedLayout`). Without the attribute the page, layout included, is shown in Arabic, right to left, whatever the visitor chose.
2. Write every text as `@L.T("عربي", "English")`: the title in `<PageTitle>`, placeholders, `aria-label`, `alt` and texts in `@code` too. Read them when the page is drawn, not into a field once, or they stay in the old language.
3. Format with `L.Date(...)`, `L.Time(...)` and `L.Number(...)`.
4. Text that people wrote (names, challenges, feedback) is shown as typed, with `dir="auto"` on its element or field.
5. Show a category with `L.Category(name)`. Send and compare the stored English name: the AI service matches on it. Arabic names of the 27 default categories are in `Data/CategoryNames.cs`.
6. Show a skill with `L.Skill(name)` and, as with categories, send the stored name. The Arabic names of the backend's starting skills are in `Data/SkillNames.cs`; a test fails when one is missing. `SkillSearch` searches in both languages.
7. In the CSS use `inline-start` and `inline-end`, not left and right. For the rest use `html[dir="ltr"]`. The icons `arrow-left` and `chevron-left` mean "forward" and are turned round in English.
8. Clean up in `OnDispose()`, not in a `Dispose()` of your own.

The box shown when the connection to the server is lost (`Components/ReconnectBox.razor`) and the error bar (`Components/App.razor`) work without that connection, so they hold both languages in the HTML and `common.css` shows one.

The search field of a list needs no code for a click on a link right after typing: `js/app.js` holds the search back when the link is followed. It works for every `<input type="search">` inside `<main>`.

Form messages such as "This field is required" are in `wwwroot/js/app.js`, because the browser would write them in its own language.

`frontend.Tests/TranslationTests.cs` checks the marked pages, the layouts and the shared components: it fails when Arabic text is outside `T(...)`, and when a page drawn in one language shows text in the other.

## Privacy policy and terms (D126)

`/privacy` and `/terms` are drafts for legal review, in both languages. `Components/Shared/LegalPage.razor` holds the note that says so and the date of the last change: set it with every change of either text.

- **The policy must describe what the site does.** Whoever changes what is stored, for how long, who sees it, or which other service gets it, changes the policy in the same commit. `LegalPagesTests` notices a changed time and a new table of the database.
- `<OpenPoint>` marks what is still to be decided. Before the pages come into force there must be none left.
- `<LegalLinks>` are the links to both, in the footer, under the registration and in the settings.

## Sign-in and roles

`/login` signs in every role. After the password it asks for a code from the authenticator app or a recovery code, or, for Admins whose two-factor authentication is not set up yet (D123), shows the QR code, confirms the first code and shows the 10 recovery codes once (D86). ID applicants whose application is not approved see its status. Each role has its layout and home page; a layout shows its pages only to its role (`RoleGuard`) and sends others to their own home page:

| Role | Home | Layout |
|---|---|---|
| Student | `/dashboard` | `AppLayout` |
| Representative of a company | `/company` | `CompanyLayout` |
| Representative of a university (lead or college) | `/university` | `UniversityLayout` |
| Evaluator | `/evaluator` | `EvaluatorLayout` |
| Admin | `/admin` | `AdminLayout` |

## Tests

From the repository root:

```bash
dotnet test frontend.Tests
```

Pages with a form are tested with [bUnit](https://bunit.dev): `Infrastructure/FormRig.cs` gives the page its services with a faked API, and the test types, picks and sends. `InstallableAppTests` runs the service worker with [Jint](https://github.com/sebastienros/jint), a JavaScript engine. CI runs them on every push (`.github/workflows/ci.yml`, job *Frontend*).

## Pages and scope

What each role needs and what is done: `Documentation/FRONTEND_GAPS.md`, with the languages and the data of each page. Before the release, every page shows real data in both languages; an old design page is removed when its real replacement works (D93, D96). The last pages of the design prototype were replaced on 30 December 2026 (D104); there is no mock data left.
