# Review checklist

The reviewer checks every pull request against this list before merging it
(REQ-31). Any "no" blocks the merge until it is fixed or explained in the pull
request.

## Audit (REQ-15 to REQ-17, REQ-35, REQ-37)
- [ ] Every code path that changes a case or an account writes an audit record
      **in the same transaction** as the change.
- [ ] If the audit write fails, the change does not happen. There is no
      try/catch that hides an audit failure.
- [ ] Nothing updates or deletes audit rows, whether in C#, in SQL, or in a
      migration. The one exception is `DatabaseCommands.PruneAuditAsync`
      (REQ-38): it runs under the owner's login, deletes only records older than
      the retention period, and audits itself. No other exception is allowed.
- [ ] No bulk `ExecuteUpdate`/`ExecuteDelete` (or raw SQL writes) on cases or
      accounts. They bypass `SaveChanges`, and with it the audit check. The one
      exception is `ExistingData.EncryptAsync` (REQ-24): it runs under the
      owner's login during setup, once per database, only replaces plain text
      with the same text encrypted, and audits itself in the same transaction.
- [ ] Audit records contain no passwords, MFA codes, session tokens, or
      complaint narrative. Any user-supplied text is length-bounded.
- [ ] Audit timestamps are UTC.

## Access control (REQ-09 to REQ-11)
- [ ] Every role check happens on the server, in the page handler or a policy.
      Hiding a button doesn't count.
- [ ] An investigator cannot approve closure of a case they investigated, and
      that is enforced in the domain rule, not only in the UI.
- [ ] Every case change goes through `CaseWorkflow` (role check, then the
      case's own rules, then the change and its audit record in one save).
      No page changes a case directly.
- [ ] A new case action is refused for every role the roles table does not
      allow, and a test posts to it directly as **each** of those roles.
- [ ] Every refusal of a case action is audited (Denied for the wrong role,
      Failure for a broken rule), under the same event type as the action's
      success record (D-027).
- [ ] Administrators cannot reach case content or change the audit log.
- [ ] Any new public page (one that needs no sign-in) is added deliberately to
      the `AllowAnonymous` list in `Program.cs`, and nothing else is.
- [ ] No sign-in or account code logs or audits a password, MFA code, setup key
      or cookie value.

## Configuration (REQ-36)
- [ ] No security setting is read from the database or changed from a screen in
      the app.
- [ ] New security settings are validated at startup and stop the app if missing
      or invalid.

## Encryption at rest (REQ-24)
- [ ] Any new Confidential column is marked `IsEncrypted` in `CaselineDbContext`,
      with its own table and column name.
- [ ] No query compares or searches an encrypted column in SQL. It would find
      nothing, and a test written that way would pass without checking anything.
- [ ] The key is never logged, audited, shown in an error or committed.

## Input and errors (REQ-20, REQ-21, REQ-23)
- [ ] Complaint narrative and note text never reach the audit log or the case
      history summary (REQ-37).
- [ ] All input is validated on the server for length, character set and allowed
      values.
- [ ] Error pages and messages reveal no stack traces, SQL, or file paths.
- [ ] Forms that change state carry anti-forgery tokens.

## Honesty and data (REQ-34, ground rules)
- [ ] Seed data, screenshots and test data are synthetic. `SyntheticDataTests`
      cannot recognise a real name: look for one. Look at every new image or
      data file before adding it to that test's list.
- [ ] A changed screen, setting or command is also changed in the guides.
- [ ] Every new or changed matrix row points to a passing test or to exact
      configuration. Nothing is marked "Implemented" without one.
- [ ] Nothing claims to be "compliant with ENT-201".
- [ ] New third-party packages are added to `docs/dependencies.md`, with the KITS
      status noted (CM-10).
- [ ] Any real decision is recorded in `docs/DECISIONS.md`.

## Tests
- [ ] New behaviour has NUnit tests tagged with `[Category("REQ-xx")]`.
- [ ] `dotnet test` passes locally.
