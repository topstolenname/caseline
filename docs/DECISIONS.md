# Decision log

One entry per real decision: what was decided, why, and what was rejected.
Newest entries go at the bottom. Control references are to ENT-201 v5.26.10.30
and the KITS report dated 2026-12-11 unless stated otherwise.

---

## D-001: Target .NET 10 (LTS) instead of the KITS-listed .NET 8

**Date:** 2026-12-17
**Decision:** The app targets `net10.0`.
**Why:** KITS 8200 lists ".NET 8 (Long Term Support)". Microsoft ended support
for .NET 8 on 2026-11-10. ENT-201 SA-22 item 1 requires agencies to "replace
system components when support for the components is no longer available from
the developer, vendor, or manufacturer". .NET 10 is the current LTS release and
is supported until 2028-11-14. The code avoids .NET 10-only APIs where practical,
so retargeting to `net8.0` would be a small change.
**Rejected:** .NET 8, which matches the KITS listing literally but is past end of
support. .NET 11, which is a short-term-support release.

## D-002: ASP.NET Core Identity for sign-in instead of Keycloak or Entra ID

**Date:** 2026-12-17
**Decision:** Staff sign-in uses ASP.NET Core Identity with TOTP multi-factor
authentication.
**Why:** Lockout, MFA and session timeouts become the app's own code and tests,
which is what this project is meant to demonstrate. It also avoids running
another heavy container. Identity is part of ASP.NET Core (KITS 8200).
**Rejected:** Keycloak (KITS 7560) and Entra ID (KITS 5400). Both are the likely
production choices, but they would move these controls into another product's
settings.

## D-003: Server-rendered Razor Pages with no CSS or JavaScript framework

**Date:** 2026-12-17
**Decision:** Pages are rendered on the server. The default template's Bootstrap,
jQuery and jQuery Validation files were removed. The app uses one hand-written
stylesheet and no JavaScript.
**Why:** CM-10 item 3 requires open-source software to be "approved and listed in
the Kentucky Information Technology Standards (KITS)". jQuery is listed in KITS
8200, but Bootstrap and jQuery Validation are not, so every package left out is
one less deviation. Server-rendered pages are also simpler to make accessible
and easier to explain. Validation in the browser is only a convenience; the
control is server-side validation (REQ-20).
**Rejected:** keeping the template's front-end libraries, and a single-page
JavaScript front end.

## D-004: SQL Server 2022 Developer edition in a Linux container

**Date:** 2026-12-17
**Decision:** Local development and the compose stack run
`mcr.microsoft.com/mssql/server:2022-latest` with `MSSQL_PID=Developer`.
**Why:** KITS 2400 lists "Microsoft SQL Server Developer". The container lets the
whole stack start with one command on any machine with Docker.
**Deviation recorded:** KITS 2400 also lists "SQL Server – on Windows". This
project runs SQL Server on Linux inside a container, which is not listed
separately.
**Rejected:** SQL Server Express (no advantage for local development), and
installing SQL Server directly on the host.

## D-005: Fictional agency name

**Date:** 2026-12-17
**Decision:** The fictional agency is the "Commonwealth of Juniper Insurance
Bureau". The name is defined once, in `src/Caseline.Web/SiteInfo.cs`.
**Why:** The project must not use any real agency's name, seal, colours or web
template. Every page carries the footer "Demonstration system. Not affiliated
with any government agency. All data is fictional."
**Rejected:** "State of Franklin Insurance Bureau".

## D-006: Test packages not individually listed in KITS

**Date:** 2026-12-17
**Decision:** Tests use NUnit (listed in KITS 8200 as "Nunit"). They also need
packages that KITS does not list individually: `Microsoft.NET.Test.Sdk`,
`NUnit3TestAdapter`, `NUnit.Analyzers`, `coverlet.collector` and
`Microsoft.AspNetCore.Mvc.Testing`.
**Why:** NUnit cannot run under `dotnet test` without a test adapter and the test
SDK. `Mvc.Testing` starts the app in memory so that tests can make real HTTP
requests to it. Coverlet produces coverage evidence for REQ-30.
**Deviation recorded:** these packages are listed with their licences in
`dependencies.md` (REQ-28, CM-10).

## D-007: Design patterns borrowed from Cloudflare OS

**Date:** 2026-12-17
**Decision:** Four requirements, and the `REVIEW.md` checklist, adapt design ideas
from the open-source `cloudflare/cloudflare-os` project's documentation. Only
the ideas are borrowed, not code:
- REQ-35: write the audit record before the change takes effect, and fail closed.
  Caseline does this with one database transaction.
- REQ-36: security settings come from the deployment environment, and invalid
  values stop the app from starting.
- REQ-37: audit records are bounded in length and never contain secrets.
- REQ-38: a minimum audit retention period set by the deployment.
- `REVIEW.md`: a list of invariants that the reviewer checks on every pull request.

**Why:** these patterns are cheap to build in from the start and expensive to add
later.
**Rejected:** building on Cloudflare OS itself. Its apps run as TypeScript on
Cloudflare Workers, which would mean abandoning the KITS-listed stack.

## D-008: KITS overview page not kept as a reference

**Date:** 2026-12-17
**Decision:** The planned `KITS_overview.md` (COT's description of KITS) was
dropped from `docs/references/`.
**Why:** It is background material. Every claim in the matrix cites the KITS
report PDF itself.

## D-009: First commit pushed directly to `main`

**Date:** 2026-12-17
**Decision:** The initial skeleton was pushed straight to `main` to create the
repository. A repository ruleset was then turned on for `main` (see D-010).
Every later change reaches `main` by pull request.
**Why:** A branch cannot be protected until it exists.

## D-010: How REQ-31 (reviewed pull requests) is enforced

**Date:** 2026-12-17
**Decision:** The repository is public. An active GitHub ruleset on `main`
requires every change to arrive by pull request, blocks force-pushes and branch
deletion, and has no bypass list, so the owner cannot bypass it either. The
human owner reviews each pull request against `REVIEW.md` and records that
review as a pull request review comment before merging.
**Why:** On a free GitHub account, branch rules are available only on public
repositories. GitHub does not let an account approve a pull request it opened.
The AI agent pushes with the owner's credentials, so the review is recorded as
a comment, not a formal approval, and GitHub does not require it.
**What this means for the matrix:** REQ-31 is "Partial". "Changes reach `main`
only by pull request" is enforced by GitHub. "Reviewed by someone other than
the author" (AC-5 item 1.f) is followed as a procedure and is visible in each
pull request's history, but GitHub does not enforce it.
**Rejected:** a separate machine-user account for the agent, which would let
GitHub enforce a formal approval (the owner may revisit this). GitHub Pro (a
paid plan) to keep the repository private with rules enforced.

## D-011: Entity Framework Core for data access

**Date:** 2026-12-17
**Decision:** The app uses EF Core 10 (`Microsoft.EntityFrameworkCore.SqlServer`)
with code-first migrations. Migration code is generated by the `dotnet-ef` tool,
which is pinned in `dotnet-tools.json`.
**Why:** It is Microsoft's standard data access library for ASP.NET Core.
Because one `SaveChanges` call is one database transaction, REQ-35 can be built
on it directly (D-013).
**Deviation recorded:** KITS 8200 does not list EF Core individually (it lists
LinqConnect, another ORM). EF Core, its SQL Server provider, the design-time
package and `dotnet-ef` are recorded in `dependencies.md`.
**Rejected:** hand-written ADO.NET, which means more code to review for the same
result. Dapper and LinqConnect, which are no closer to the KITS listing.

## D-012: Integration tests use a real SQL Server through Testcontainers

**Date:** 2026-12-17
**Decision:** Integration tests start a throwaway SQL Server container with
`Testcontainers.MsSql`, then run the app's own `setup-database` command against
it before the tests run.
**Why:** REQ-17 is about database permissions, and REQ-35 about real transaction
rollback. An in-memory fake database can show neither. Running the real setup
command means the tests check exactly the permissions a deployment gets.
**Cost:** `dotnet test` needs Docker running. The container takes about 15
seconds to start, once per test run.
**Deviation recorded:** Testcontainers is not listed in KITS (`dependencies.md`).
**Rejected:** the EF Core in-memory provider, which has no permissions or
transactions, and a shared test database, which would let tests affect each
other between runs.

## D-013: Audit-first saving and two database logins

**Date:** 2026-12-17
**Decision:**
1. `CaselineDbContext` checks every save. If any non-audit data changed and no
   audit record is being added, the save is refused. If any audit record is
   being changed or deleted, the save is refused. Otherwise the change and its
   audit record go to the database in one transaction, so if the audit insert
   fails the change rolls back (REQ-35).
2. The web app connects as `caseline_app`. That login has SELECT, INSERT, UPDATE
   and DELETE on the `dbo` schema, but only SELECT and INSERT on the `audit`
   schema, with UPDATE, DELETE and ALTER explicitly denied there (REQ-17).
3. Creating the schema and the login is a separate command, `setup-database`, run
   with the database owner's credentials. In compose it is the one-off
   `db-setup` service. The web container never receives the owner's password.

**Why:** If either the code check or the database permissions failed, the other
would still protect the audit trail itself. Putting the audit table in its own
schema keeps the permissions to three short statements.
**Limitation (found in the Phase 1 review):** the database protects the audit
records, not the rows they describe. `caseline_app` can still `UPDATE` rows in
`dbo.Cases`, `dbo.Complaints` and the Identity tables (`AspNetUsers` and the
rest). An `UPDATE` sent straight to the database with that login is not a
`SaveChanges` call, so it writes no audit record and no case history entry, and
the history then no longer matches the row. The rule that every change goes
through `CaseWorkflow` and `SaveChanges` is enforced by the C# code and by
review (`REVIEW.md` forbids raw SQL writes on cases and accounts), not by the
database. Anyone holding the app login's password, which is in the web
container's environment, could make such a change. A test
(`CaseWorkflowTests.Known_gap_the_app_login_can_update_case_and_account_rows_without_an_audit_record`)
pins today's grant, so it cannot widen or be closed without someone noticing.
Closing the gap would mean denying `UPDATE` on those tables and making changes
through stored procedures that write the audit record themselves; that is not
planned for Phase 1.
**Rejected:** an audit table without database-level protection, which leaves
tampering stopped only by app code. Writing the audit record in a separate
transaction, which could leave a change with no audit record. Running
migrations from the web app at startup, which would give the web app owner
rights.

## D-014: Audit retention floor of 365 days

**Date:** 2026-12-17
**Decision:** `Security:AuditRetentionDays` must be at least 365, and the shipped
value is 365. The `prune-audit` command deletes only records older than the
configured period. It runs under the owner's login, because the app login cannot
delete audit rows, and it writes its own audit record in the same transaction.
**Why:** ENT-201 AU-11 says to retain audit records "in accordance with risk
tolerance established by the agency, or as required by regulatory and records
retention requirements", and sets no number. **365 days is this project's
choice, not a COT requirement.** A real agency would take the number from its
records retention schedule.

## D-015: TLS to SQL Server inside the compose network trusts the server certificate

**Date:** 2026-12-17
**Decision:** Connection strings in `compose.yaml` use `Encrypt=True` with
`TrustServerCertificate=True`.
**Why:** Traffic to SQL Server is encrypted, but the container's certificate is
self-signed, so the client cannot validate it. This is acceptable only on a
local Docker network. A real deployment would install a certificate from a
trusted authority and remove `TrustServerCertificate`. This setting is recorded
against REQ-22 when that row is completed in M2.

## D-016: Nobody can unlock their own account

**Date:** 2026-12-17
**Decision:** A locked account stays locked for 120 minutes or until an
administrator unlocks it. There is no self-service unlock or password reset for
any account, and an administrator cannot unlock or change their own account.
**Why:** ENT-201 AC-7 item 2 says agencies shall ensure service providers
"permit non-privileged account users to unlock their respective account via
self-service prior to the 120 minutes lock out period if productivity is
hindered", and item 3 prohibits it for privileged accounts. This app does not
build item 2: leaving self-service out removes a whole feature (and its attack
surface) and keeps the rule easy to explain. The matrix records item 2 as not
implemented. A real deployment would add self-service unlock for non-privileged
users, with its own identity check.
**Rejected:** self-service unlock for non-privileged users.

## D-017: How account events and sign-in events are audited

**Date:** 2026-12-17
**Decision:**
- **Account changes** (user created or modified, role added, MFA key set, and so
  on) are audited **automatically** by `CaselineDbContext`. ASP.NET Core Identity
  saves these changes internally, so the database context is the one place that
  sees them all. Each record names the fields that changed, never their values,
  so password hashes, security stamps and MFA keys never reach the audit log
  (REQ-37). The record is saved in the same transaction as the change (REQ-35).
- **Sign-in events** (password accepted, failed, locked out, MFA failed,
  succeeded, signed out) and **administrator actions** (account created,
  unlocked, disabled, enabled, or refused because it was the administrator's
  own account) are audited **explicitly** by the page that handles them.
- Case changes (M3) must still add their own audit record. The automatic
  account records cannot stand in for one.
- **A successful sign-in** saves `SignIn.Succeeded` in the same transaction as
  the account's new "last used" time: the record is added to the database
  context before Identity's `UpdateAsync`, which saves both. Identity has
  already issued the session cookie by then, and a cookie cannot be part of a
  database transaction, so if that save fails the page signs the user out
  again before the error is shown. (Before the Phase 1 review these were two
  saves, and a failed second save left a signed-in user with no
  `SignIn.Succeeded` record.)
- **A wrong MFA code** is two saves: Identity raises the failed-attempt counter
  inside its own sign-in call (audited automatically as `Account.UserModified`,
  naming `AccessFailedCount`), and the page then writes `SignIn.MfaFailed`. If
  the second save fails, the user gets the error page and no session; the
  counter and its automatic record are already saved. Nothing is granted
  without a record, so this split is accepted.

**Why:** Field names are enough for an auditor to see what changed. Values
would put secrets into a log that many people can read.
**Unknown user names:** a failed sign-in for an unknown user name records the
typed name, because auditors need it to spot password-guessing. It is recorded
only if it exactly matches the user name format (`ApplicationUser.UserNamePattern`:
lowercase letters, digits, dots and hyphens). Otherwise it is recorded as
"(not a valid user name)". Every valid password must contain an uppercase letter
(D-018), so no valid password can match the format, and a password typed into
the user name box by mistake is never recorded. If the password rules ever stop
requiring an uppercase letter, this must be revisited. A test checks the link.
**Rejected:** recording before and after values, which would leak secrets.
Writing account audit records by hand at each call site, which would miss the
changes Identity makes internally, such as failed-attempt counters.

## D-018: Password rules are this project's choice until COT-156 is reviewed

**Date:** 2026-12-17
**Decision:** Passwords must be at least 12 characters and include an uppercase
letter, a lowercase letter, a digit and a symbol. New accounts get a random
16-character temporary password, shown once to the administrator.
**Why:** ENT-201 IA-5 and IA-5(1) defer to COT-156 *Password Management
Process*, which this project has not reviewed. **These values are this
project's own and are not attributed to COT.** The password rows in the matrix
are "Partial: COT-156 not reviewed".
**Not implemented:** forcing a change of the temporary password at first
sign-in, password expiry, and password history. COT-156 may require some of
these.

## D-019: MFA is set up at first sign-in, with no QR code

**Date:** 2026-12-17
**Decision:** Every account is created with MFA switched on and an authenticator
key already generated. At first sign-in, after the password, the user sees the
key as text (and an `otpauth://` link) and confirms it with a code from their
authenticator app. After that, every sign-in needs a code. "Remember this
browser" is not offered.
**Why:** Identity only asks for a second factor once a key exists, so creating
the key with the account means no account can ever sign in on a password alone.
As a further safeguard, if Identity ever reports a password-only sign-in
success, the page signs the user out and refuses (REQ-02).
**Known limitation:** anyone holding the temporary password before the real
owner signs in, including the administrator who created the account, could
enrol their own authenticator. The mitigation is procedural: the temporary
password is handed over in person, and the owner signs in straight away.
Forcing a password change at first sign-in would **not** close this gap,
because whoever signs in first could change the password and enrol anyway.
It would only stop the administrator knowing the password after the owner has
signed in, which is password hygiene (IA-5), not MFA protection. It is left
out for now (D-018). Closing the gap properly needs an enrolment step that only
the real owner can complete, such as a one-time link sent out-of-band or
in-person identity proofing.
**Not claimed:** IA-2(8) (replay-resistant authentication). ASP.NET Core
Identity accepts the same code more than once within its time window.
**Rejected:** a QR code library, which is another package not listed in KITS.

## D-020: TLS in the local stack

**Date:** 2026-12-17
**Decision:** Kestrel accepts only TLS 1.2 and 1.3 (`TlsPolicy`). Plain HTTP
gets a redirect to HTTPS, and HTTPS responses carry HSTS with a one-year
max-age. In compose, a one-off `certs` step creates a self-signed certificate
with `dotnet dev-certs`, and the app serves `https://localhost:8443`.
**Why:** This implements REQ-22 in code that a reviewer can test.
`TransportAndCookieTests.Kestrel_is_configured_to_accept_only_TLS_1_2_and_1_3`
reads the HTTPS defaults the running app gave Kestrel, so it fails if the line
in `Program.cs` is removed. (It replaced a test that only compared the
`TlsPolicy` constant with itself.) Evidence of a real handshake:
`docs/evidence/tls-check-2026-12-20.txt`, raw `openssl s_client` output showing
TLS 1.0 and 1.1 refused by the server and 1.2 and 1.3 accepted. It replaced a
hand-written summary that could not be checked.
**Not applicable in a demo:** KITS 5515 also calls for a server certificate
"available from Entrust". A local demo uses a self-signed certificate, so
browsers will warn. A real deployment would install a CA-issued certificate.

## D-021: Deny by default; accounts are disabled, never deleted

**Date:** 2026-12-17
**Decision:**
- Every page needs a signed-in user unless `Program.cs` lists it as public. The
  `/Admin` folder also needs the Administrator role. A user who is signed in
  but in the wrong role gets "Access denied". The check runs on the server for
  GET and POST alike.
- The account-creation form gives each account exactly one role, and there is
  no screen for changing it. Identity itself would accept a second role, and no
  database constraint stops it: the REQ-10 test adds one directly. So "one role
  per account" is how accounts are made, not a rule the app enforces, and
  separation of duties (REQ-10) is written so it does not depend on it (D-024).
- Accounts are disabled, not deleted, so the audit trail always resolves to a
  person. Disabling an account also changes its security stamp, so its open
  sessions end within a minute.

**Why:** A forgotten page fails safe (REQ-09).
**Rejected:** deleting accounts. A screen for giving an account several roles,
which would make separation of duties (REQ-10, REQ-11) harder to reason about.

## D-022: Sessions and the "last used" time

**Date:** 2026-12-17
**Decision:** The session cookie expires 15 minutes after the last request
(sliding expiry) and is a browser-session cookie, so it is never stored on
disk. The idle limit comes from `Security:IdleTimeoutMinutes`. After sign-in,
the staff home page shows when the previous session started, in UTC (REQ-07).
**Why:** Sliding expiry gives exactly "15 minutes of inactivity". UTC avoids
time-zone ambiguity in a demo. A real system would show local time.

## D-023: The local stack listens on this machine only

**Date:** 2026-12-17
**Decision:** `compose.yaml` publishes ports 8080 and 8443 on `127.0.0.1` only.
**Why:** The demo accounts, including `admin.demo`, share a password that is
published in `.env.example`. On a network-reachable machine, anyone could sign
in first and enrol their own authenticator. Raised by an automated security
review of the M2 commit. A hosted demo (Phase 3) needs its own answer: no demo
administrator, a per-deployment password, or both.

## D-024: The case workflow, and what was invented for it

**Date:** 2026-12-18
**Decision:**
- Case categories, units and dispositions are generic lists invented for the
  fictional bureau (`CaseEnums.cs`). They do not describe any real department's
  organisation or process.
- Separation of duties (REQ-10) is checked by the case itself: whoever was
  **ever** assigned the case, proposed its closure, or added a note to it,
  cannot approve it. A note is data input on the case, which is what AC-5 item
  1.b.v keeps apart from approval, so a supervisor who worked the case through
  notes counts as having investigated it. Assigning, routing and returning a
  closure are supervisory decisions and do not count. (Until the Phase 1 review
  the rule left notes out; that was narrower than REQ-10.) The rule does not
  rely on each account having one role (D-021), so it still holds if someone is
  given two roles.
- Supervisors may add notes, as well as the assigned investigator (KITS 2970:
  "collaboration among case handlers"). Intake sees cases, but not notes, which
  are Confidential and not needed for intake's work.
- Case history and notes are never changed or deleted, and complaints and cases
  are never deleted. The app's database login is denied those permissions, as
  it is for audit records.
- Each case has a row version. A change submitted from an out-of-date page is
  refused with a message, rather than overwriting someone else's change. Every
  change, including adding a note, increases the case's `Revision` counter, so
  the case row (and its row version) changes even when only a note was added.
- If two people open a case for the same complaint at once, the database's
  one-case-per-complaint index refuses the second, and the second person is told
  a case already exists. Conflicts like this are not logged as audit failures
  (`SaveConflicts`). That message is used only when the database names that
  index (`IX_Cases_ComplaintId`); any other duplicate on the same save, such as
  a repeated case reference number, reaches the error page instead of being
  reported as the wrong cause.
- Every refused case action is audited, opening a case included: Denied when
  the role may not do it, Failure when a case rule refuses it or the change
  was made from an out-of-date page or lost to someone else's save. A refusal
  changes nothing, so its record is saved on its own; if that save fails, the
  user gets the error page, never a refusal without its record.
- A repeated **complaint** reference number (8 random characters from 31, about
  850 billion values) is not retried: the save rolls back and the person filing
  sees the error page. At the volumes this demo handles, that is not worth the
  extra code.
- The role check always runs before input checks, so a caller who may not do an
  action is refused and audited as Denied whatever they send.
- Reference numbers are random (`CJ-` plus 8 characters for complaints, `K-year-`
  plus 6 for cases), so nobody can find other complaints by counting.
- The regulatory-basis lookup (statute citations) is **not built**. A statute is
  cited only after its text has been read, and none has been read yet.
- No statutory deadlines or legal rules are encoded.

**Why:** KITS 2970's sentence ("creating, routing, tracing, assignment and closing
of a case", plus collaboration) is the feature list. Everything beyond it is kept
generic so the app does not claim to model a real agency.

## D-025: Input validation and the NUL character

**Date:** 2026-12-18
**Decision:** Every form is checked on the server for length, pattern, allowed
values and character set (REQ-20). Text fields refuse control characters
(`PlainTextAttribute`); long text fields allow line breaks and tabs. A value
outside a list (for example a unit number that does not exist) is refused with
a message that says what to do.
**Observed:** a form that contains a NUL character is refused by ASP.NET Core
with an empty 400 response before the page's own check runs. The component that
refuses it was not identified (its log did not reach the test output). Nothing is
saved, and a test confirms that. The user sees no friendly message in that one
case; other control characters get the page's message.

## D-026: The public form is rate-limited

**Date:** 2026-12-18
**Decision:** `POST /Complaints/File` is limited per client address
(`PublicForm:SubmissionsPerTenMinutes`, default 10) using ASP.NET Core's built-in
rate limiter. Over the limit, the response is 429 with a plain message. The check uses the page
that routing resolved, not the URL text, so other spellings of the address share
the limit. A limit outside 1 to 1000 stops the app at startup. A submission
whose client address is unknown is refused with 400 rather than counted in one
shared "unknown" bucket, where one such client would use up the allowance of
all the others. Kestrel always knows a TCP client's address, so in practice
this only affects the in-memory test server, whose factory supplies an address.
**Why:** The form needs no sign-in, so without a limit one client could fill the
intake queue. **Limitation:** behind a proxy or load balancer every client would
share the proxy's address; the forwarded-address header would then need
configuring. The local stack has no proxy. There is no CAPTCHA, because it would
need an outside service.

## D-027: The auditor's screen

**Date:** 2026-12-18
**Decision:**
- `/Audit` is open to the Auditor role only. It reads audit records and never
  changes them; there is no button or handler that writes anything except the
  auditor's own `Audit.Searched` and `Audit.Exported` records, so use of the
  audit log can itself be reviewed.
- Filters: a UTC date range, event type (starts with, so `Case.` finds every case
  event), outcome, person (a staff user name, or an id such as `anonymous`), and
  subject (contains, for reference numbers). Sorts: newest first (default), oldest
  first, by event type, or by person; within a group, records stay in time order.
- Each case action has **one** event type whatever its outcome: `Case.` plus
  the history entry it adds when it succeeds (`Case.Opened`, `Case.Assigned`,
  `Case.NoteAdded`, `Case.Closed` and so on), with the outcome column saying
  Success, Failure or Denied. A search for `Case.Closed` therefore shows both
  approved and refused closures. (Before the Phase 1 review, refusals used the
  page's handler name, such as `Case.ApproveClosure`, and successes the history
  name.) `Case.View` is the one case event with no success record, because
  reading a case is not audited.
- The same search can be downloaded as a CSV report (up to 10,000 records). A cell
  that starts with `=`, `+`, `-` or `@` gets a leading apostrophe, so opening the
  report in a spreadsheet cannot run a formula that someone typed into the app.

**Why:** AU-7(1) asks for the capability "to process, sort, and search audit
records for events of interest"; AU-7 asks for on-demand reports that do "not
alter the original content or time-ordering of audit records". AU-6 (reviewing
the records and reporting findings) is the auditor's job, not the app's.

## D-028: Tests run in CI on every pull request

**Date:** 2026-12-20
**Decision:**
- `.github/workflows/ci.yml` runs on every pull request to `main`, on every push
  to `main`, and on demand. It restores, builds in Release with warnings
  treated as errors, and runs the whole test suite. The integration tests
  start SQL Server 2022 in the runner's Docker through Testcontainers, as they
  do locally, so CI tests the same schema and permissions.
- The whole suite is the regression suite: nothing is skipped in CI, and no
  test is marked as local-only.
- Results (the TRX file and coverage data) are uploaded as an artifact named
  after the commit, kept for 90 days, the longest GitHub allows. Each run's
  page also shows a summary table. Because artifacts expire, `docs/evidence`
  keeps a dated record of a CI run with its link and totals.
- The workflow's token is read-only, checkout does not keep credentials, and
  every action is pinned to a full commit SHA.
- The check is required before merging to `main` (CM-3(2): changes are tested
  and validated "before finalizing the implementation"). The `main` ruleset
  requires the "Build and test" check from GitHub Actions (so no other app can
  report a check of the same name) and requires the branch to be up to date
  with `main`, so what merges is what was tested. There is no bypass.
- A newer push to a pull request cancels its older run; runs on `main` are
  never cancelled, so each merge keeps a complete result.

**Why:** SA-11 item 2 asks for "integration, system, regression testing" at a
set frequency, and item 3 for "evidence of the execution". Running on every
pull request makes the frequency "every change".
**Not covered here:** SA-11 items 1, 4 and 5 (an assessment plan, flaw
remediation, correcting flaws) belong with the security scans (REQ-29).
**Rejected:** Azure DevOps, which KITS names, because the repository already
lives on GitHub and Azure DevOps would need a second account. Running only on
`main`, which would test a change after it is merged rather than before.

## D-029: The inventory is generated, and support dates are tested

**Date:** 2026-12-20
**Decision:**
- The full package list (`docs/package-inventory.md`) is generated by
  `scripts/inventory.py`, never typed. It runs `dotnet list package
  --include-transitive` and reads each licence from the package's published
  `.nuspec` in the local NuGet folder. CI runs it with `--check` and fails if
  the file is out of date. The same check fails if a container image or GitHub
  Action named in the Dockerfile, `compose.yaml`, the test fixture or a workflow
  is missing from `dependencies.md`, or if an action is not pinned to a SHA.
- Which packages KITS names is a short, hand-checked list in the script
  (three packages), read from `docs/references/KITS_Report.pdf`.
- End-of-support dates (`docs/support-lifecycle.md`) are read from each
  vendor's own source, with the URL and the date checked. Where a source gives
  only a month, the first day of that month is used. A test reads the table
  and fails 60 days before any date, and when a row has not been rechecked
  for a year.
- Packages that KITS does not list are recorded, not treated as approved.

**Why:** CM-10 asks for software use to be tracked; SA-22 asks for components
to be replaced when support ends. A typed list goes stale without anyone
noticing; a generated list and a dated test do not.
**Found while doing this:** `Microsoft.Data.SqlClient.SNI.runtime` is 6.0.3, which
looks like the out-of-support 6.0 driver line but is the native library that
SqlClient 6.1.8 (LTS, supported to 2028-08-14) depends on. NUnit 5.0 is out and
4.x has no published support policy; it is on the watch list.
**Rejected:** a commercial licence scanner, which would cost money (CLAUDE.md
rule 9). Checking nuget.org for newer versions in CI, which would make the
build depend on the network for something that is not a failure.

## D-030: Security scans: what fails, what is report-only

**Date:** 2026-12-20
**Decision:**
- A separate workflow, `security.yml`, runs OWASP Dependency-Check (KITS 9994)
  and Trivy (KITS 5530) on every pull request, every push to `main`, and daily.
  NuGet's own vulnerability check (`dotnet list package --vulnerable`) runs too,
  because it also covers the test packages, which are not published.
- It fails on: any vulnerable NuGet package; a HIGH or CRITICAL app image
  finding that has a fix; a HIGH or CRITICAL misconfiguration or any secret in
  the repository; a Dependency-Check finding scoring CVSS 7.0 or more.
- Microsoft's SQL Server image is scanned but never fails the run. Caseline
  cannot change it, and it is used only for local runs and tests. Its findings
  are tracked in `docs/security-findings.md` like any other.
- It is **not** a required merge check. Trivy's database and the NVD are
  outside services; an outage would block every merge. The daily run on `main`
  makes a new finding visible within a day instead.
- The scanners are downloaded from their release pages at a pinned version,
  with the SHA-256 checked, and Dependency-Check's GPG signature verified. Not
  `aquasecurity/trivy-action`: a pinned binary is one less third-party action
  with access to the job.
- The NVD API key is a repository secret, passed only to the Dependency-Check
  step. Forks get no secrets, and the step is skipped with a warning when the
  key is missing. `pull_request_target` is never used.
- False positives are suppressed in `.github/dependency-check-suppressions.xml`
  only after checking the vendor's fixed version, one entry per exact package
  version, each with an expiry date. The first run's five CVEs against Azure
  packages were all false positives (F-006 in `security-findings.md`).
- Dependency-Check's OSS Index analyzer is turned off: it now needs a Sonatype
  account. The NVD and the other scans cover the same packages.

**Why:** RA-5 asks for scanning when new vulnerabilities are reported and for
reports to be analysed; RA-5(2) asks for the vulnerability data to be updated
daily; SI-2 asks for flaws to be identified, reported and corrected.
**Found while doing this:** `trivy convert` does not accept `--ignore-unfixed`,
and with a misconfiguration report it printed "No enabled scanners found",
so its exit code could not be trusted. The gates run the scan directly instead.
Codex review found that the repository gate filtered secrets by severity too,
so a secret Trivy rates MEDIUM (a JWT, a Slack webhook) would have passed. The
secret gate now has no severity filter; checked with fake tokens outside the
repository.
Each gate was checked to fail on a known finding before relying on it.

## D-031: Disabling accounts unused for 90 days

**Date:** 2026-12-20
**Decision:**
- An account is inactive once 90 days (`Security:InactiveAccountDays`, which
  the app refuses to start with above 90) have passed since the latest of: its
  creation, its last sign-in, and an administrator re-enabling it.
- **Two places enforce it.** The `disable-inactive-accounts` command disables
  every such account, each with its own audit record
  (`Account.DisabledInactive`) and one record for the run, in one transaction.
  It is meant to run daily. And the sign-in manager refuses any account past
  the limit, at the password step and again at the MFA step, so an account
  cannot sign in in between runs. Whichever step refuses it then disables it
  and records why, in the same save (`SignInRefusals`, shared by both pages).
  An account can cross the limit between the two steps; Codex review found
  that the MFA step at first refused it without disabling it.
- Disabling also replaces the account's security stamp, which ends any session
  it still has, and its concurrency stamp, so an edit made from an old copy of
  the account fails instead of quietly re-enabling it.
- `CreatedAtUtc` is new. Accounts that existed before the migration get the
  migration's date, so none is disabled the moment it runs.
- `EnabledAtUtc` is new. Without it, an administrator could not re-enable an
  inactive account: the next sign-in attempt would disable it again at once.

**Why:** ENT-201 AC-2(3) item 4: disable accounts "immediately when the
accounts ... have been inactive for 90 days". A daily job alone would leave up
to a day's gap; the sign-in check alone would leave inactive accounts showing
as enabled forever. Together, an inactive account can never be used, and the
account list is right within a day.
**Activity means signing in.** Sessions end after 15 minutes idle (REQ-06), so
nobody stays signed in long enough for the difference to matter.
**Side effect, accepted:** anyone who types the user name of an account that is
already past the limit causes it to be disabled, whatever the password. That
account should already be disabled, so nothing is lost.
**Limitation:** if every administrator account becomes inactive, none can
re-enable the others. Recovery then needs the database owner. A real
deployment would keep a monitored break-glass account.
**Not done:** the command is not scheduled here. Compose has no scheduler, and
a real deployment would use its own (cron, Task Scheduler, a Kubernetes CronJob).

## D-032: Accessibility checks: axe and Lighthouse through a real browser

**Date:** 2026-12-20
**Decision:**
- `tests/accessibility/check.mjs` runs axe and Lighthouse, both KITS 7025
  approved products, on every page of the running app. It runs against the
  compose stack, so the pages are checked as deployed (Production, TLS).
- Playwright drives one Chromium. It signs in as the public and as all five
  demo roles, computing MFA codes from the key on the enrolment page. It
  checks 31 page states, including forms showing their errors, the case page
  as intake, supervisor and an assigned investigator (before and during
  review; Codex review pointed out the investigator was missing at first),
  and refusal and error pages. Lighthouse loads each page in a
  new tab of the same browser, so it is signed in too. States only reachable
  by a form post are checked by axe alone, because Lighthouse reloads the URL.
- **What fails:** any axe or Lighthouse finding of serious or critical impact
  (the requirement's "zero serious issues"). Every finding at every impact is
  in the saved reports.
- **Guards against checking the wrong page:** the run fails if a page lands on
  the sign-in page; if the browser's page load answered 400 or above; if a
  page shows the error page's heading; if Lighthouse ends anywhere but the
  requested URL; or if Lighthouse's `http-status-code` audit fails. Without
  them, the generic error page (shown at the same URL when a page throws) or
  the sign-in page would pass in place of the real page. The first version did
  exactly that for the new accessibility statement, which wrongly needed a
  sign-in. Codex review pointed out the error-page case. Checked: with the
  Privacy page made to throw, the run failed on the status (500), and a copy
  with only the Lighthouse guard failed on that too.
- **Proof the gate fails:** with the sign-in page's user-name label removed,
  axe and Lighthouse both reported it critical and the run failed.
- An accessibility statement at `/Accessibility`, linked from every page's
  footer: KITS 7025 asks that every page link to the accessibility policy. It
  says what is checked and that no manual audit has been done.
- Runs as a second job in `ci.yml`. Packages are pinned in
  `package-lock.json` with integrity hashes and installed with
  `npm ci --ignore-scripts`.

**Why:** KITS 7025 incorporates Section 508 and WCAG at level AA, and lists axe
and Lighthouse as approved tools. Checking signed-out pages only would miss
the tables and forms where problems usually hide.
**Rejected:** the .NET axe packages, which would still need Lighthouse from
Node; one Node script runs both through the same browser. Playwright is not in
KITS, but no listed tool can sign in through MFA.
**Limitation:** automated checks find a minority of real accessibility
problems. No manual audit or screen reader testing has been done, and the
statement says so.

## D-033: Confidential columns are encrypted by the app with AES-256-GCM

**Date:** 2026-12-23
**Decision:**
- `FieldCipher` encrypts each value before it is stored and decrypts it when it
  is read. It uses AES-256-GCM from .NET's own library, with a new random nonce
  for every value. GCM also detects changes, which SC-28(1) asks for
  ("unauthorized disclosure and modification"). Each value is tied to its
  column, so it cannot be moved to another one.
- **Encrypted:** the complainant's name, email, phone and narrative; case note
  text; audit record details; and the MFA keys, which ASP.NET Core Identity
  would otherwise store as plain text. The MFA keys were not in the Confidential
  list, but anyone who read them could produce valid codes.
- **The key** is a setting (`Encryption:FieldKey`, 32 bytes in base64). The app
  and every database command refuse to start without a valid one, and the error
  never repeats the value. `.env.example` has no default key: a published one
  would protect nothing while looking as if it did.
- **Existing databases:** `setup-database` encrypts what was stored as plain
  text, in one transaction with one audit record (`Database.FieldsEncrypted`).
  It does this once, and marks the database as done in the same transaction.
  The first version looked for values without the `v1:` prefix on every run; an
  automated review pointed out that older text starting with `v1:` would be
  missed. It would also have encrypted, and so made to look genuine, any plain
  text written straight into the database later.
- **On every later run,** setup checks the key and stops if it is not the one the
  database uses. The marker holds a short encrypted text for this. The first
  version tried the newest encrypted audit record instead; Codex review pointed
  out that pruning can remove every one of those. `prune-audit` and
  `disable-inactive-accounts` make the same check. The conversion above is raw SQL under the owner's login, and `REVIEW.md` lists
  it as an exception.
- **Existing audit records are not changed,** because audit records never are
  (REQ-17). Older details stay in plain text and are shown as they are.
- **A value that fails its check** is never shown. For a complaint or note the
  page fails. For an audit record the screen says that the details could not be
  read, so that one bad record cannot hide the rest of the log.

**Why in the app and not in SQL Server:** a stolen database file, a backup and
a database administrator's query all show only encrypted values. Transparent
Data Encryption would protect only the files and backups.
**Rejected:** Always Encrypted, which needs a certificate or key store on each
client and more setup than a local demo can carry; it would be the first option
to look at for a real deployment. ASP.NET Core Data Protection, whose own
documentation says it is not primarily intended for keeping confidential data
indefinitely.
**Effect on tests:** some tests searched these columns in SQL to prove that a
password or a narrative was not there. With encryption they would have passed
whatever was stored, so they now decrypt first and then look. Two were missed
at first, and Codex review found them. `EncryptedQueryGuard` now fails any test
query that compares an encrypted column.
**Limitations:**
- SC-28(1) covers internal and confidential information. Only Confidential
  fields are encrypted here, and not the audit columns used for searching.
- There is one key and no way to rotate it. KITS 5100 asks for a full key life
  cycle. A real deployment would hold the key in a vault and would need
  rotation, backup and recovery. The `v1:` prefix leaves room for a second key.
- The web app checks that its key is valid, not that it is the database's key.
  Compose gives setup and the app the same value and runs setup first. If they
  differed, the app could not read older data and would write new data that
  only its own key can read.
- The upgrade cannot be undone. Rolling the migration back is refused, because
  the older version could not read the data; the way back is a backup taken
  before the upgrade. Raised by Codex review.
- No FIPS 140 validation is claimed.
- The app holds the key, so this does not protect against someone who controls
  the running app.
- Someone who can write to the database could swap two values of the same column
  between rows, or replace audit details with plain text, and the check would
  not notice. The database permissions (D-013) are what guards against that.
- Random nonces are safe for about 4 billion values per key, far beyond a demo.
- Encrypted columns cannot be searched in SQL. No screen needs to: `/Audit`
  searches other columns.

## D-034: Guides and a synthetic-data check that the build enforces

**Date:** 2026-12-23
**Decision:**
- Two guides in `docs/`, one for administrators and one for users, following
  the items of ENT-201 SA-5. The administrator guide lists the known weaknesses
  in configuration and administration, because item 1.c asks for them.
- `GuideTests` compares the guides with the code: settings and their shipped
  values, commands, secrets, roles and labels.
- `SyntheticDataTests` reads every file git tracks and refuses email addresses,
  telephone numbers and Social Security numbers that could be real. Images and
  data files must be on a list, which a person adds to after looking.
- Both are ordinary NUnit tests, so they are part of the check that `main`
  already requires.

**Why:** a guide that has fallen behind the code is worse than none, and nobody
notices until they rely on it.
**REQ-34 is Partial:** the requirement says "anywhere", and neither a real name
in a file nor what a visitor types can be ruled out by a test.
**Not checked:** the two published state documents in `docs/references`, which
contain public contact details, and npm's lock file.
