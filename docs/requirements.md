# Requirements

These are the requirements Caseline is built and tested against. Each one names
the control it comes from. "Source" means ENT-201 (*Enterprise Security Controls
and Best Practices*, v5.26.10.30) unless the row says KITS. See
[`references/SOURCES.md`](references/SOURCES.md) for the source documents.

Every NUnit test is tagged with the requirement it proves, for example
`[Category("REQ-07")]`. Status and evidence for each row are in
[`traceability.md`](traceability.md).

The wording here is this project's own requirement, not a quotation of the
control. Matrix rows are checked against the control text in the PDF before
they are marked anything other than "Planned".

| ID | Requirement | Source |
|---|---|---|
| REQ-01 | Each user has a unique ID tied to one person; no shared accounts | IA-2 |
| REQ-02 | Every staff account, privileged or not, must complete MFA (TOTP) to sign in | IA-2(1), IA-2(2) |
| REQ-03 | Account locks after 3 consecutive invalid logons and stays locked at least 120 minutes or until an administrator unlocks it; privileged accounts cannot self-unlock | AC-7 |
| REQ-04 | A system-use notice is shown before sign-in and stays until the user acts. It states: authorised users only; proceeding represents authorisation; unauthorised use is prohibited and may be prosecuted; use may be monitored and logged and implies consent; whose system it is; link to privacy and security notices | AC-8 |
| REQ-05 | The public complaint form shows the shorter public-system notice | AC-8 |
| REQ-06 | A session ends after 15 minutes of inactivity and requires full re-authentication | AC-12, SC-10 |
| REQ-07 | After sign-in the user sees the date and time their account was last used | IA-2 |
| REQ-08 | Password fields and MFA codes are never echoed back | IA-6 |
| REQ-09 | Each role can do only what the roles table below allows; every denied attempt is refused server-side | AC-3, AC-6, AC-6(10) |
| REQ-10 | The user who investigated a case cannot approve its closure | AC-5 (item 1.b.v) |
| REQ-11 | The administrator who manages accounts cannot read case content or manage the audit log | AC-5 (items 1.b.ii, 1.e), AU-9(4) |
| REQ-12 | Account creation, modification, enabling, disabling, and removal are audited | AC-2(4) |
| REQ-13 | Accounts unused for 90 days are disabled | AC-2(3) |
| REQ-14 | Each user record carries a user type (employee, contractor, temporary, intern, vendor) | IA-4(4) |
| REQ-15 | Every audit record states what happened, when, where, the source, the outcome, and who or what was involved | AU-3 |
| REQ-16 | Audit timestamps are stored in UTC | AU-8 |
| REQ-17 | Audit records cannot be changed or deleted through the app, and the app's database login has no UPDATE or DELETE permission on the audit table | AU-9 |
| REQ-18 | Auditors can sort, filter, and search audit records without altering them | AU-7, AU-7(1) |
| REQ-19 | Use of privileged functions is audited | AC-6(9) |
| REQ-20 | All input is validated server-side for character set, length, range, and allowed values | SI-10 |
| REQ-21 | Errors shown to users help them correct the problem and reveal no internals; full detail goes only to the log | SI-11 |
| REQ-22 | All traffic uses TLS 1.2 or higher; plain HTTP redirects | SC-8, SC-8(1), KITS 5515 |
| REQ-23 | Session cookies are Secure, HttpOnly, SameSite, and forms carry anti-forgery tokens | SC-23 |
| REQ-24 | Confidential fields are encrypted at rest | SC-28, SC-28(1) |
| REQ-25 | Each entity carries a data classification label shown in the UI | RA-2, KITS 4080 |
| REQ-26 | A case can be created, routed, assigned, traced, and closed, with a complete history | KITS 2970 |
| REQ-27 | Pages pass axe and Lighthouse accessibility checks with zero serious issues; reports saved | KITS 7025 |
| REQ-28 | A dependency inventory lists every third-party package, its licence, and whether KITS lists it | CM-10 |
| REQ-29 | OWASP Dependency-Check and Trivy run in CI; reports saved; findings tracked to resolution | RA-5, SI-2, SA-11 |
| REQ-30 | Unit, integration, and regression tests run in CI and their results are kept as evidence | SA-11, CM-3(2) |
| REQ-31 | Changes reach `main` only by pull request with a recorded review by someone other than the author | AC-5 (item 1.f), SA-10 |
| REQ-32 | Administrator and user documentation exists and covers secure setup and use | SA-5 |
| REQ-33 | No runtime, framework, or image in use is past vendor end of support | SA-22 |
| REQ-34 | Only synthetic data appears anywhere, including seed data and screenshots | AC-22 |
| REQ-35 | Every state-changing action on a case or an account writes its audit record in the same database transaction as the change; if the audit record cannot be written, the action does not happen | AU-5, AU-9, AU-12 (design choice, stricter than the text) |
| REQ-36 | Security settings (lockout threshold and duration, MFA requirement, idle timeout, audit retention floor) come from deployment configuration, never from a screen in the app; a missing or invalid value makes the app refuse to start | CM-5, CM-6 |
| REQ-37 | Audit records never contain passwords, MFA codes, session tokens, or complaint narrative; any user-supplied text copied into an audit record is length-bounded | AU-3 |
| REQ-38 | Audit records are kept for at least a configured minimum number of days and cannot be pruned sooner | AU-11 |

## Roles

| Role | Can | Cannot |
|---|---|---|
| Intake Specialist | read new complaints, create a case and classify it, route it to a unit | assign, work or close cases; read case notes |
| Investigator | work cases assigned to them (status changes, notes, requests for response), propose closure | see other investigators' cases; approve closure |
| Supervisor | assign and reassign investigators, add notes, approve or return a proposed closure | approve closure of a case they investigated, which includes adding a note to it (REQ-10) |
| Administrator | manage staff accounts and roles | read or edit complaints and cases, manage the audit log (REQ-11) |
| Auditor | read, search and export the audit log | change anything; read complaints and cases |

The case flow is: a member of the public files a complaint and gets a reference
number; intake opens a case and routes it; a supervisor assigns an investigator;
the investigator works it and proposes a disposition; a supervisor who did not
investigate it approves closing it. Statuses: New, In Triage, Assigned, In Review,
Awaiting Response, Pending Closure, Closed.

## Notes on specific requirements

- **REQ-04:** ENT-201 requires the notice to say that the user is on a Kentucky
  state government system. Caseline is not one. The notice names the fictional
  Commonwealth of Juniper Insurance Bureau and says that the system is a
  demonstration. The matrix records this adaptation.
- **REQ-24:** this project does not claim FIPS 140-2 validation. The matrix states
  the encryption mechanism used and marks the FIPS aspect "Not applicable in a demo".
  SC-28(1) covers internal and confidential information. This requirement covers
  Confidential fields only, and the matrix note says so.
- **REQ-31:** the project has one human developer. Code is written by an AI coding
  agent, and the developer reviews each pull request before merging it. The
  review is recorded as a pull request review comment, because GitHub does not
  allow a formal approval from the account that opened the pull request (see
  D-010). The matrix describes it as "author is the AI agent, reviewer is the
  human".
- **Password rules (IA-5):** ENT-201 defers to COT-156 *Password Management
  Process*, which this project has not reviewed. Password rules are marked
  "Partial: COT-156 not reviewed". No values are attributed to COT.
- **REQ-35 to REQ-38:** these design patterns are adapted from the open-source
  Cloudflare OS project (see `DECISIONS.md`). REQ-35, REQ-36 and REQ-37 are
  built in from the first milestone.
- **REQ-38:** ENT-201 leaves the retention period to the agency. The number used
  here is this project's choice, not COT's.

## Out of scope

Infrastructure and organisational controls (physical security, contingency
sites, personnel screening, supply chain, and similar) are not part of an
application developer's deliverable. They are listed as a group in the matrix
so that the omission is visibly deliberate.

## Statutory vocabulary

The complaint form and case screens may cite sections of KRS Chapter 304 as a
"regulatory basis" reference list, with links. A section is cited only after
its text has been read. Caseline models a generic workflow, not Kentucky law.
It does not encode statutory deadlines or legal rules as business logic.
