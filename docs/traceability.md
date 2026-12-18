# Traceability matrix

Maps each requirement in [`requirements.md`](requirements.md) to the control it
comes from, where it is implemented, the test that proves it, and its status.

**Statuses**
- **Implemented:** built, with a passing tagged test or a pointer to the exact
  configuration.
- **Partial:** some of the requirement is built. The note says what is missing.
- **Planned (Mx):** scheduled for a milestone, not yet built.
- **Not implemented:** deliberately not built. The note says why.
- **Not applicable in a demo:** the control only makes sense in a real
  deployment.

**How status is judged.** A row's status measures the requirement as worded in
`requirements.md`. Parts of the source control that the requirement does not
cover, such as AU-9 item 2's alerting, are not counted in the status. Each one
is stated in the Note, so that a row marked Implemented never hides a gap in the
control. A row stays Partial while part of its own wording is unproven: for
example, REQ-37 covers complaint narrative, which does not exist until M3.

Control IDs refer to ENT-201 v5.26.10.30, and KITS references to the KITS report
dated 2026-12-11. The control text in the PDF is re-read before a row is marked
anything other than "Planned".

| REQ | Control | Where implemented | Test | Status | Note |
|---|---|---|---|---|---|
| REQ-01 | IA-2 | Identity enforces unique user names (`IdentityConfiguration`); each account records the one person it belongs to (`ApplicationUser.DisplayName`) and is created by an administrator | `SignInTests.A_user_name_can_belong_to_only_one_account` | Partial | Unique IDs are enforced. "No shared accounts" is a procedure (the create form asks for the one person's name), and no test can prove it. IA-2 item 2 (not using IDs on non-government sites) is organisational. |
| REQ-02 | IA-2(1), IA-2(2) | Every account is created with MFA on and a key generated (`AccountService.CreateAsync`); sign-in is two steps (`Pages/Account/SignIn`, `Pages/Account/Mfa`); a password-only success is refused | `SignInTests` (REQ-02 cases, all five roles) | Implemented | TOTP authenticator app. IA-2(8) (replay resistance) is not claimed: see D-019. `Security:RequireMfa` must be true or the app will not start. |
| REQ-03 | AC-7 | `IdentityConfiguration.Configure` (threshold and duration from `Security` settings); unlock in `Pages/Admin/Users` (not for one's own account); no self-service unlock | `LockoutTests` | Implemented | Wrong MFA codes count towards the 3 attempts. AC-7 item 2's optional self-service unlock is deliberately not offered (D-016). |
| REQ-04 | AC-8 | `Pages/Shared/_StaffSystemNotice.cshtml`, shown above the sign-in form | `SignInTests.The_sign_in_page_shows_the_system_use_notice_before_the_form` | Implemented | Covers items 1-4 and the privacy and security link. **Adapted:** item 5 ("a Kentucky state government system") names the fictional bureau and says it is a demonstration. The COPPA and network-device banner items do not apply to this app. |
| REQ-05 | AC-8 | | | Planned (M3) | |
| REQ-06 | AC-12, SC-10 | Session cookie with sliding 15-minute expiry from `Security:IdleTimeoutMinutes`; browser-session cookie; after expiry the full password and MFA sign-in is needed (`Program.cs`) | `SessionTests` (time moved forward with a test clock) | Implemented | SC-10's "network connection" is handled by the web server and proxy, not the app. |
| REQ-07 | IA-2 | `ApplicationUser.PreviousSignInAtUtc`, set at each successful sign-in; shown on `Pages/Staff/Index` | `SignInTests.After_sign_in_the_user_sees_when_their_account_was_last_used` | Implemented | IA-2 item 3. Shown in UTC (D-022). |
| REQ-08 | IA-6 | Password and MFA code fields are `type="password"`; neither is written back into the page after a failure | `SignInTests` (REQ-08 cases) | Implemented | |
| REQ-09 | AC-3, AC-6, AC-6(10) | Deny-by-default fallback policy and `/Admin` restricted to the Administrator role (`Program.cs`) | `AccountAdministrationTests` (REQ-09 cases, including a forged POST) | Partial | Done for staff pages and account administration. Case-handling roles arrive in M3. |
| REQ-10 | AC-5 | | | Planned (M3) | |
| REQ-11 | AC-5, AU-9(4) | Administrators have their own role and folder; an administrator cannot change their own account | `LockoutTests.An_administrator_cannot_unlock_or_change_their_own_account` | Partial | Case content (M3) and the audit log screen (M4) do not exist yet, so "cannot read case content or manage the audit log" is not yet tested. |
| REQ-12 | AC-2(4) | Automatic account audit in `CaselineDbContext` (D-017), plus explicit `Admin.*` events | `AccountAdministrationTests` (REQ-12 cases: create, disable, enable, remove) | Implemented | The app never deletes accounts (D-021). A test confirms that a deletion would still be audited. |
| REQ-13 | AC-2(3) | | | Planned (Phase 2) | |
| REQ-14 | IA-4(4) | `ApplicationUser.UserType` (Employee, Contractor, Temporary, Vendor), required on the create form and checked on the server | `AccountAdministrationTests` (REQ-14 cases) | Implemented | Interns are recorded as Temporary. |
| REQ-15 | AU-3 | `AuditRecord` (one field per AU-3 item) filled from each request by `HttpAuditContextProvider`: user ID or "anonymous", page path, client IP | `AuditRecordTests`, `SignInTests.Sign_in_audit_records_capture_the_page_the_source_and_the_outcome`, `AccountAdministrationTests` (actor is the administrator) | Implemented | Behind a reverse proxy, the source is the proxy's address unless forwarded headers are set up (Phase 3). |
| REQ-16 | AU-8 | `AuditRecord.Create` converts to UTC; database check constraint `CK_AuditRecords_OccurredAtUtc_IsUtc` rejects any non-zero offset; app time comes from `TimeProvider.System`, the server clock (AU-8 item 1) | `AuditRecordTests.A_local_time_is_converted_to_UTC`, `AuditProtectionTests` (REQ-16 cases) | Implemented | The constraint also applies to the database owner. |
| REQ-17 | AU-9 | `CaselineDbContext.EnforceAuditRules`; `DatabaseCommands.SetupAsync` grants `caseline_app` only SELECT and INSERT on schema `audit` and denies UPDATE, DELETE and ALTER | `AuditProtectionTests` (REQ-17 cases), run against real SQL Server | Implemented | Covers AU-9 item 1. A tampering attempt through the app is refused and logged at Critical level, but nobody is alerted, so AU-9 item 2 is not implemented. The database owner can still change audit rows, which is outside the app. D-013 |
| REQ-18 | AU-7, AU-7(1) | | | Planned (M4) | |
| REQ-19 | AC-6(9) | Administrator actions write `Admin.*` audit records naming the administrator; adding a user to a role is audited automatically | `AccountAdministrationTests` (REQ-19 cases) | Implemented | The only privileged role is Administrator (`Roles.Privileged`). |
| REQ-20 | SI-10 | Server-side validation on the sign-in, MFA and create-account forms (lengths, patterns, allowed values) | `AccountAdministrationTests.The_server_rejects_a_user_type_or_role_that_is_not_in_the_list` | Partial | The complaint and case forms arrive in M3. |
| REQ-21 | SI-11 | Generic sign-in failure message; the model binder's message is replaced with one that says how to fix the input; generic error page | `SignInTests` (failure message), `AccountAdministrationTests` (replaced message) | Partial | A test that an unhandled error shows no internals arrives in M3. |
| REQ-22 | SC-8, SC-8(1), KITS 5515 | `TlsPolicy` (TLS 1.2 and 1.3 only), HTTPS redirection, and HSTS for one year (`Program.cs`); certificate set up in `compose.yaml` | `TransportAndCookieTests` (REQ-22 cases); evidence: `docs/evidence/tls-check-2026-12-18.txt` (TLS 1.0 and 1.1 refused by the server) | Implemented | The KITS 5515 Entrust certificate is "Not applicable in a demo": the certificate is self-signed (D-020). The connection to SQL Server inside compose is encrypted but trusts its certificate (D-015). |
| REQ-23 | SC-23 | Session, MFA-pending, anti-forgery and one-time-message (`Caseline.Notice`) cookies are Secure, HttpOnly and SameSite=Strict; Razor Pages checks anti-forgery tokens on every POST (`Program.cs`) | `TransportAndCookieTests` (REQ-23 cases) | Implemented | Sign-out is a POST with a token. |
| REQ-24 | SC-28, SC-28(1) | | | Planned (Phase 2) | |
| REQ-25 | RA-2, KITS 4080 | | | Planned (M3) | |
| REQ-26 | KITS 2970 | | | Planned (M3) | |
| REQ-27 | KITS 7025 | | | Planned (Phase 2) | |
| REQ-28 | CM-10 | | | Planned (Phase 2) | |
| REQ-29 | RA-5, SI-2, SA-11 | | | Planned (Phase 2) | |
| REQ-30 | SA-11, CM-3(2) | | | Planned (Phase 2) | |
| REQ-31 | AC-5 (item 1.f), SA-10 | GitHub ruleset "main: pull requests only" (no bypass); `REVIEW.md` | Configuration: repository ruleset on `main` | Partial | PR-only is enforced. Review by someone other than the author is a procedure: the author is the AI agent and the reviewer is the human, and the review is recorded as a PR comment, not an enforced approval. See D-010. |
| REQ-32 | SA-5 | | | Planned (Phase 2) | |
| REQ-33 | SA-22 | | | Planned (Phase 2) | |
| REQ-34 | AC-22 | | | Planned (Phase 2) | |
| REQ-35 | AU-5, AU-9, AU-12 | `CaselineDbContext.SaveChanges`/`SaveChangesAsync`: a case change needs an audit record from the caller; account changes get one automatically; both are saved in the same transaction | `AuditTransactionTests`, `AccountAdministrationTests.An_account_change_whose_audit_record_cannot_be_written_does_not_happen` | Implemented | AU-5 item 1 (alerting personnel) is not implemented: a failure is logged at Critical level only. D-013, D-017 |
| REQ-36 | CM-5, CM-6 | `Caseline.Web/Configuration/SecuritySettings.cs`, loaded in `Program.cs` before anything else; values in `appsettings.json`, which environment variables can override | `SecuritySettingsTests`, `StartupConfigurationTests` | Implemented | Loading and validation are implemented. The settings take effect in M2 (lockout, MFA, idle timeout), and those rows test them. No screen or database table can change them. |
| REQ-37 | AU-3, SI-11 | `AuditText.Bound`; account audit records list field names, never values (D-017); sign-in pages never pass the password or code to the audit log | `AuditTextTests`, `SignInTests.Sign_in_audit_records_never_contain_passwords_codes_or_keys`, `AccountAdministrationTests.Automatic_account_audit_records_name_changed_fields_but_never_their_values` | Partial | Sign-in and account events are tested. Leaving complaint narrative out of the audit log is tested in M3. |
| REQ-38 | AU-11 | `Security:AuditRetentionDays` (minimum 365, checked at startup); `DatabaseCommands.PruneAuditAsync` deletes only older records, re-checks the minimum itself, and audits itself | `SecuritySettingsTests.A_retention_period_below_the_project_minimum_stops_the_app`, `AuditRetentionTests` (including a direct call with 30 days, which is refused) | Implemented | 365 days is this project's choice, not COT's (D-014). |

## Other controls touched by the code (no REQ number)

| Control | Where implemented | Test | Status | Note |
|---|---|---|---|---|
| IA-5, IA-5(1) (password rules) | `IdentityConfiguration` (12+ characters with upper, lower, digit and symbol); random 16-character temporary passwords | `PasswordRuleTests` (category IA-5) | Partial: COT-156 not reviewed | ENT-201 defers to COT-156. The values are this project's choice, not COT's (D-018). No forced change of the temporary password, no expiry, no history. |
| IA-2(8) (replay resistance) | | | Not implemented | ASP.NET Core Identity accepts the same TOTP code more than once within its time window (D-019). |
| AC-11 (device lock) | | | Not applicable to an application developer's deliverable | Device locking is a workstation setting. The app's own idle timeout is REQ-06. |

## Out of scope: not applicable to an application developer's deliverable

These are infrastructure and organisational controls: physical and
environmental protection (PE), contingency planning sites (CP), personnel
security (PS), media protection (MP), maintenance (MA), and supply chain risk
management (SR). They belong to the hosting organisation, not to the
application, and are left out on purpose.
