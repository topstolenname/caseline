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
example, REQ-11 covers the audit log screen, which does not exist until M4.

Control IDs refer to ENT-201 v5.26.10.30, and KITS references to the KITS report
dated 2026-12-11. The control text in the PDF is re-read before a row is marked
anything other than "Planned".

| REQ | Control | Where implemented | Test | Status | Note |
|---|---|---|---|---|---|
| REQ-01 | IA-2 | Identity enforces unique user names (`IdentityConfiguration`); each account records the one person it belongs to (`ApplicationUser.DisplayName`) and is created by an administrator | `SignInTests.A_user_name_can_belong_to_only_one_account` | Partial | Unique IDs are enforced. "No shared accounts" is a procedure (the create form asks for the one person's name), and no test can prove it. IA-2 item 2 (not using IDs on non-government sites) is organisational. |
| REQ-02 | IA-2(1), IA-2(2) | Every account is created with MFA on and a key generated (`AccountService.CreateAsync`); sign-in is two steps (`Pages/Account/SignIn`, `Pages/Account/Mfa`); a password-only success is refused | `SignInTests` (REQ-02 cases, all five roles) | Implemented | TOTP authenticator app. IA-2(8) (replay resistance) is not claimed: see D-019. `Security:RequireMfa` must be true or the app will not start. |
| REQ-03 | AC-7 | `IdentityConfiguration.Configure` (threshold and duration from `Security` settings); unlock in `Pages/Admin/Users` (not for one's own account); no self-service unlock | `LockoutTests` | Implemented | Wrong MFA codes count towards the 3 attempts. AC-7 item 2's optional self-service unlock is deliberately not offered (D-016). |
| REQ-04 | AC-8 | `Pages/Shared/_StaffSystemNotice.cshtml`, shown above the sign-in form | `SignInTests.The_sign_in_page_shows_the_system_use_notice_before_the_form` | Implemented | Covers items 1-4 and the privacy and security link. **Adapted:** item 5 ("a Kentucky state government system") names the fictional bureau and says it is a demonstration. The COPPA and network-device banner items do not apply to this app. |
| REQ-05 | AC-8 | `_PublicSystemNotice.cshtml` above the form on `/Complaints/File`: prohibited use and prosecution, monitoring and consent, and the form's authorized use, with a link to the privacy page | `PublicFormAndErrorTests.The_public_complaint_form_shows_the_public_system_notice_before_the_form` | Implemented | Adapted wording: it names the fictional bureau and says the system is a demonstration (see REQ-04 note). AC-8 item 3b asks for a link to the Commonwealth privacy and security notices; this links to the app's own privacy page instead. COPPA: the form is not aimed at children. |
| REQ-06 | AC-12, SC-10 | Session cookie with sliding 15-minute expiry from `Security:IdleTimeoutMinutes`; browser-session cookie; after expiry the full password and MFA sign-in is needed (`Program.cs`) | `SessionTests` (time moved forward with a test clock) | Implemented | SC-10's "network connection" is handled by the web server and proxy, not the app. |
| REQ-07 | IA-2 | `ApplicationUser.PreviousSignInAtUtc`, set at each successful sign-in; shown on `Pages/Staff/Index` | `SignInTests.After_sign_in_the_user_sees_when_their_account_was_last_used` | Implemented | IA-2 item 3. Shown in UTC (D-022). |
| REQ-08 | IA-6 | Password and MFA code fields are `type="password"`; neither is written back into the page after a failure | `SignInTests` (REQ-08 cases) | Implemented | |
| REQ-09 | AC-3, AC-6, AC-6(10) | Deny-by-default fallback policy; folder rules for `/Admin`, `/Intake` and `/Cases` (`Program.cs`); a per-case check before every case view and action (`CaseAccess`, `CaseWorkflow.ChangeAsync`); refusals are audited as Denied | `AccountAdministrationTests` (REQ-09 cases, including a forged POST), `CaseWorkflowTests` (REQ-09 cases: other investigator's case, six role/action pairs, intake queue), `CaseTests.Only_the_assigned_investigator_can_work_the_case` | Implemented | The roles table is in `requirements.md`. Hiding a button is never the control: every refused action is tested with a direct POST. |
| REQ-10 | AC-5 | `Case.ApproveClosure` refuses anyone who was ever assigned the case or proposed its closure (`Case.Investigated`) | `CaseTests` (REQ-10 cases), `CaseWorkflowTests.A_supervisor_who_investigated_the_case_cannot_approve_its_closure_but_another_supervisor_can` | Implemented | The rule does not rely on accounts having one role: the web test gives one account both roles. D-024 |
| REQ-11 | AC-5, AU-9(4) | Administrators and auditors hold none of the case-handling roles, so the `/Intake` and `/Cases` folder rules refuse them; an administrator cannot change their own account | `CaseWorkflowTests.Administrators_and_auditors_cannot_reach_any_complaint_or_case_page`, `LockoutTests.An_administrator_cannot_unlock_or_change_their_own_account` | Partial | Case content is tested. "Cannot manage the audit log" waits for the audit log screen (M4). An administrator could still give themselves a case role through the account screen; that change is audited (REQ-12) but not prevented. |
| REQ-12 | AC-2(4) | Automatic account audit in `CaselineDbContext` (D-017), plus explicit `Admin.*` events | `AccountAdministrationTests` (REQ-12 cases: create, disable, enable, remove) | Implemented | The app never deletes accounts (D-021). A test confirms that a deletion would still be audited. |
| REQ-13 | AC-2(3) | | | Planned (Phase 2) | |
| REQ-14 | IA-4(4) | `ApplicationUser.UserType` (Employee, Contractor, Temporary, Vendor), required on the create form and checked on the server | `AccountAdministrationTests` (REQ-14 cases) | Implemented | Interns are recorded as Temporary. |
| REQ-15 | AU-3 | `AuditRecord` (one field per AU-3 item) filled from each request by `HttpAuditContextProvider`: user ID or "anonymous", page path, client IP | `AuditRecordTests`, `SignInTests.Sign_in_audit_records_capture_the_page_the_source_and_the_outcome`, `AccountAdministrationTests` (actor is the administrator) | Implemented | Behind a reverse proxy, the source is the proxy's address unless forwarded headers are set up (Phase 3). |
| REQ-16 | AU-8 | `AuditRecord.Create` converts to UTC; database check constraint `CK_AuditRecords_OccurredAtUtc_IsUtc` rejects any non-zero offset; app time comes from `TimeProvider.System`, the server clock (AU-8 item 1) | `AuditRecordTests.A_local_time_is_converted_to_UTC`, `AuditProtectionTests` (REQ-16 cases) | Implemented | The constraint also applies to the database owner. |
| REQ-17 | AU-9 | `CaselineDbContext.EnforceAuditRules`; `DatabaseCommands.SetupAsync` grants `caseline_app` only SELECT and INSERT on schema `audit` and denies UPDATE, DELETE and ALTER | `AuditProtectionTests` (REQ-17 cases), run against real SQL Server | Implemented | Covers AU-9 item 1. A tampering attempt through the app is refused and logged at Critical level, but nobody is alerted, so AU-9 item 2 is not implemented. The database owner can still change audit rows, which is outside the app. D-013 |
| REQ-18 | AU-7, AU-7(1) | | | Planned (M4) | |
| REQ-19 | AC-6(9) | Administrator actions write `Admin.*` audit records naming the administrator; adding a user to a role is audited automatically | `AccountAdministrationTests` (REQ-19 cases) | Implemented | The only privileged role is Administrator (`Roles.Privileged`). |
| REQ-20 | SI-10 | Server-side validation on every form: lengths, patterns, allowed values (enums checked with `Enum.IsDefined`), and no control characters (`PlainTextAttribute`); the domain repeats the essential checks; the public form is rate-limited per address | `ComplaintFormTests` (REQ-20 cases), `CaseWorkflowTests` (REQ-20 cases), `CaseTests` (REQ-20 cases), `AccountAdministrationTests.The_server_rejects_a_user_type_or_role_that_is_not_in_the_list` | Implemented | A NUL character is refused by ASP.NET Core with an empty 400 before the page's own check runs; tested, but the user gets no friendly message. D-025 |
| REQ-21 | SI-11 | Generic sign-in failure message; field messages say how to fix the input; refused case actions explain why; `UseExceptionHandler("/Error")` outside Development shows a plain page with a request reference | `PublicFormAndErrorTests.When_the_database_is_unreachable_users_see_a_plain_error_page_with_no_internals`, `ComplaintFormTests.Invalid_input_is_refused_with_a_message_that_says_how_to_fix_it`, `SignInTests` (failure message) | Implemented | Full exception detail goes to the server log only. |
| REQ-22 | SC-8, SC-8(1), KITS 5515 | `TlsPolicy` (TLS 1.2 and 1.3 only), HTTPS redirection, and HSTS for one year (`Program.cs`); certificate set up in `compose.yaml` | `TransportAndCookieTests` (REQ-22 cases); evidence: `docs/evidence/tls-check-2026-12-18.txt` (TLS 1.0 and 1.1 refused by the server) | Implemented | The KITS 5515 Entrust certificate is "Not applicable in a demo": the certificate is self-signed (D-020). The connection to SQL Server inside compose is encrypted but trusts its certificate (D-015). |
| REQ-23 | SC-23 | Session, MFA-pending, anti-forgery and one-time-message (`Caseline.Notice`) cookies are Secure, HttpOnly and SameSite=Strict; Razor Pages checks anti-forgery tokens on every POST (`Program.cs`) | `TransportAndCookieTests` (REQ-23 cases) | Implemented | Sign-out is a POST with a token. |
| REQ-24 | SC-28, SC-28(1) | | | Planned (Phase 2) | |
| REQ-25 | RA-2, KITS 4080 | `Classifications` assigns Open, Internal or Confidential to each kind of data; `_Classification.cshtml` shows the label next to it on every screen that displays it | `CaseTests.Every_entity_has_a_classification_and_contact_details_and_notes_are_confidential`, `CaseWorkflowTests.Screens_label_data_with_its_classification`, `CaseWorkflowTests.Intake_sees_the_case_but_not_the_confidential_notes` | Implemented | The levels are this project's assignment: complainant details, narrative and notes are Confidential; case status counts are Open. RA-2 items 2 and 3 (a security plan, approval by an authorizing official) are organisational. The audit log screen (M4) will carry its label. |
| REQ-26 | KITS 2970 | `Case` (status rules and history), `CaseWorkflow`, `/Intake` and `/Cases` pages; a row version refuses changes made from an out-of-date page; the database refuses deletes of complaints and cases and changes to history and notes by the app login | `CaseTests` (REQ-26 cases), `CaseWorkflowTests.A_complaint_becomes_a_case_that_is_routed_assigned_worked_and_closed_with_a_full_history`, `CaseWorkflowTests.A_change_made_from_an_out_of_date_page_is_refused_not_applied`, `CaseWorkflowTests.The_database_refuses_to_delete_cases_or_rewrite_their_history_through_the_app_login`, `ComplaintFormTests.Anyone_can_file_a_complaint_and_gets_a_reference_number` | Implemented | Creating, routing, tracing, assignment, closing, and collaboration through notes. No statutory deadlines are encoded. The regulatory-basis lookup is not built (D-024). |
| REQ-27 | KITS 7025 | | | Planned (Phase 2) | |
| REQ-28 | CM-10 | | | Planned (Phase 2) | |
| REQ-29 | RA-5, SI-2, SA-11 | | | Planned (Phase 2) | |
| REQ-30 | SA-11, CM-3(2) | | | Planned (Phase 2) | |
| REQ-31 | AC-5 (item 1.f), SA-10 | GitHub ruleset "main: pull requests only" (no bypass); `REVIEW.md` | Configuration: repository ruleset on `main` | Partial | PR-only is enforced. Review by someone other than the author is a procedure: the author is the AI agent and the reviewer is the human, and the review is recorded as a PR comment, not an enforced approval. See D-010. |
| REQ-32 | SA-5 | | | Planned (Phase 2) | |
| REQ-33 | SA-22 | | | Planned (Phase 2) | |
| REQ-34 | AC-22 | | | Planned (Phase 2) | |
| REQ-35 | AU-5, AU-9, AU-12 | `CaselineDbContext.SaveChanges`/`SaveChangesAsync`: a case change needs an audit record from the caller; account changes get one automatically; both are saved in the same transaction | `AuditTransactionTests`, `CaseWorkflowTests.A_complaint_becomes_a_case_that_is_routed_assigned_worked_and_closed_with_a_full_history` (one audit record per history entry), `AccountAdministrationTests.An_account_change_whose_audit_record_cannot_be_written_does_not_happen` | Implemented | AU-5 item 1 (alerting personnel) is not implemented: a failure is logged at Critical level only. D-013, D-017 |
| REQ-36 | CM-5, CM-6 | `Caseline.Web/Configuration/SecuritySettings.cs`, loaded in `Program.cs` before anything else; values in `appsettings.json`, which environment variables can override | `SecuritySettingsTests`, `StartupConfigurationTests` | Implemented | Loading and validation are implemented. The settings take effect in M2 (lockout, MFA, idle timeout), and those rows test them. No screen or database table can change them. |
| REQ-37 | AU-3, SI-11 | `AuditText.Bound`; account audit records list field names, never values (D-017); sign-in pages never pass the password or code to the audit log; case audit records copy the history summary, which never holds narrative or note text | `AuditTextTests`, `SignInTests.Sign_in_audit_records_never_contain_passwords_codes_or_keys`, `AccountAdministrationTests.Automatic_account_audit_records_name_changed_fields_but_never_their_values`, `CaseWorkflowTests.Complaint_narrative_and_note_text_never_reach_the_audit_log`, `CaseTests.History_records_that_a_note_was_added_but_not_what_it_says` | Implemented | |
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
