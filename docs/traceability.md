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
example, REQ-35 covers account actions, which do not exist until M2.

Control IDs refer to ENT-201 v5.26.10.30, and KITS references to the KITS report
dated 2026-12-11. The control text in the PDF is re-read before a row is marked
anything other than "Planned".

| REQ | Control | Where implemented | Test | Status | Note |
|---|---|---|---|---|---|
| REQ-01 | IA-2 | | | Planned (M2) | |
| REQ-02 | IA-2(1), IA-2(2) | | | Planned (M2) | |
| REQ-03 | AC-7 | | | Planned (M2) | |
| REQ-04 | AC-8 | | | Planned (M2) | |
| REQ-05 | AC-8 | | | Planned (M3) | |
| REQ-06 | AC-12, SC-10 | | | Planned (M2) | |
| REQ-07 | IA-2 | | | Planned (M2) | |
| REQ-08 | IA-6 | | | Planned (M2) | |
| REQ-09 | AC-3, AC-6, AC-6(10) | | | Planned (M3) | |
| REQ-10 | AC-5 | | | Planned (M3) | |
| REQ-11 | AC-5, AU-9(4) | | | Planned (M2) | |
| REQ-12 | AC-2(4) | | | Planned (M2) | |
| REQ-13 | AC-2(3) | | | Planned (Phase 2) | |
| REQ-14 | IA-4(4) | | | Planned (Phase 2) | |
| REQ-15 | AU-3 | `Caseline.Domain/Auditing/AuditRecord.cs` (one field for each of the six AU-3 items; actor required, event type validated) | `AuditRecordTests` | Partial | The record's structure is complete. Capturing the signed-in user, page and client IP from each web request arrives with sign-in in M2. |
| REQ-16 | AU-8 | `AuditRecord.Create` converts to UTC; database check constraint `CK_AuditRecords_OccurredAtUtc_IsUtc` rejects any non-zero offset; app time comes from `TimeProvider.System`, the server clock (AU-8 item 1) | `AuditRecordTests.A_local_time_is_converted_to_UTC`, `AuditProtectionTests` (REQ-16 cases) | Implemented | The constraint also applies to the database owner. |
| REQ-17 | AU-9 | `CaselineDbContext.EnforceAuditRules`; `DatabaseCommands.SetupAsync` grants `caseline_app` only SELECT and INSERT on schema `audit` and denies UPDATE, DELETE and ALTER | `AuditProtectionTests` (REQ-17 cases), run against real SQL Server | Implemented | Covers AU-9 item 1. A tampering attempt through the app is refused and logged at Critical level, but nobody is alerted, so AU-9 item 2 is not implemented. The database owner can still change audit rows, which is outside the app. D-013 |
| REQ-18 | AU-7, AU-7(1) | | | Planned (M4) | |
| REQ-19 | AC-6(9) | | | Planned (Phase 2) | |
| REQ-20 | SI-10 | | | Planned (M3) | |
| REQ-21 | SI-11 | | | Planned (M3) | |
| REQ-22 | SC-8, SC-8(1), KITS 5515 | | | Planned (M2) | |
| REQ-23 | SC-23 | | | Planned (M2) | |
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
| REQ-35 | AU-5, AU-9, AU-12 | `CaselineDbContext.SaveChanges`/`SaveChangesAsync`: a data change without an audit record is refused; the change and its audit record are saved in one transaction | `AuditTransactionTests` | Partial | Enforced for every save through `CaselineDbContext`. Account changes arrive in M2 and will go through the same check. AU-5 item 1 (alerting personnel) is not implemented: a failure is logged at Critical level only. D-013 |
| REQ-36 | CM-5, CM-6 | `Caseline.Web/Configuration/SecuritySettings.cs`, loaded in `Program.cs` before anything else; values in `appsettings.json`, which environment variables can override | `SecuritySettingsTests`, `StartupConfigurationTests` | Implemented | Loading and validation are implemented. The settings take effect in M2 (lockout, MFA, idle timeout), and those rows test them. No screen or database table can change them. |
| REQ-37 | AU-3, SI-11 | `AuditText.Bound`: every text field of an audit record is length-bounded, with control characters replaced | `AuditTextTests` | Partial | Bounding is implemented. That sign-in and complaint events never record passwords, MFA codes, tokens or narrative will be tested for each feature in M2 and M3. |
| REQ-38 | AU-11 | `Security:AuditRetentionDays` (minimum 365, checked at startup); `DatabaseCommands.PruneAuditAsync` deletes only older records, re-checks the minimum itself, and audits itself | `SecuritySettingsTests.A_retention_period_below_the_project_minimum_stops_the_app`, `AuditRetentionTests` (including a direct call with 30 days, which is refused) | Implemented | 365 days is this project's choice, not COT's (D-014). |

## Out of scope: not applicable to an application developer's deliverable

These are infrastructure and organisational controls: physical and
environmental protection (PE), contingency planning sites (CP), personnel
security (PS), media protection (MP), maintenance (MA), and supply chain risk
management (SR). They belong to the hosting organisation, not to the
application, and are left out on purpose.
