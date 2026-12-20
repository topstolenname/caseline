# Accessibility check evidence, 2026-12-20 (REQ-27)

`tests/accessibility/check.mjs`, run locally against a fresh compose stack
(Production settings, TLS). The CI job "Accessibility" runs the same script on
every pull request and keeps the full reports for 90 days.

Tools: axe-core 4.14.1 (tags wcag2a, wcag2aa, wcag21a, wcag21aa, wcag22aa,
best-practice) and Lighthouse 13.9.1 (accessibility category), in Playwright
1.66.1's Chromium.

| Page state | Signed in as | Lighthouse | axe rules passed | Findings |
|---|---|---|---|---|
| Home | public | 100 | 30 | none |
| Privacy and security | public | 100 | 30 | none |
| Accessibility statement | public | 100 | 37 | none |
| File a complaint | public | 100 | 43 | none |
| File a complaint, with errors | public | (form post) | 43 | none |
| Complaint received | public | (form post) | 34 | none |
| Sign in | public | 100 | 37 | none |
| Sign in, failed | public | (form post) | 41 | none |
| Error page | public | 100 | 30 | none |
| MFA enrolment | intake | 100 | 38 | none |
| Staff home | intake | 100 | 37 | none |
| Intake queue | intake | 100 | 37 | none |
| Open a case | intake | 100 | 42 | none |
| Open a case, with errors | intake | (form post) | 42 | none |
| Case | intake | 100 | 43 | none |
| Cases list | intake | 100 | 37 | none |
| Access denied | intake | 100 | 32 | none |
| Sign out | intake | 100 | 32 | none |
| Signed out | public | (form post) | 30 | none |
| Case | supervisor | 100 | 43 | none |
| Staff home | investigator | 100 | | none |
| Cases list (only their cases) | investigator | 100 | | none |
| Case, assigned | investigator | 100 | | none |
| Case, in review (closure and response forms) | investigator | 100 | | none |
| Case, proposing closure with no disposition | investigator | (after a form post) | | none |
| Staff home | administrator | 100 | 32 | none |
| Accounts | administrator | 100 | 37 | none |
| Create an account | administrator | 100 | 38 | none |
| Create an account, with errors | administrator | (form post) | 38 | none |
| Audit log | auditor | 100 | 41 | none |
| Audit log, search results | auditor | 100 | 46 | none |

"(form post)": a state reached only by submitting a form. Lighthouse reloads
the URL itself, so these are checked by axe only.

Investigator rows were added after Codex review of pull request #11 (rule
counts for them are in the CI reports). The last one was confirmed to show the
notice "Choose a disposition from the list." on the page axe checked.

## In CI

Run 50590783734, job "Accessibility", on pull request #11, before the
investigator was added: the 26 page states above it, all "ok", every Lighthouse score 100, "0 with serious or critical
findings". Reports kept as the `accessibility-reports-<commit>` artifact.

## Checks that the check works

1. **The first run checked the wrong page.** The new accessibility statement
   needed a sign-in, so both tools quietly checked the sign-in page in its
   place, and passed. Found by reading Lighthouse's final URLs. The page is now
   public, and the script fails if any page lands on the sign-in page or if
   Lighthouse ends anywhere but the requested URL. Run against the old build,
   it failed with: `"Accessibility statement" was redirected to the sign-in page`.
2. **A real fault fails the run.** With the sign-in page's user-name label
   removed: `axe critical: label`, `lighthouse critical: label`, Lighthouse
   93, exit code 1. Restored afterwards.
3. **A page that throws fails the run** (Codex review). The app's error
   handler shows the generic error page at the same URL, which would itself
   pass. With the Privacy page made to throw: `"Privacy and security"
   answered with status 500`. A copy of the script with only the Lighthouse
   guard also failed on it. Restored afterwards; Privacy answers 200 again.
4. **Lighthouse was signed in.** For every staff page, its final URL was the
   page requested, not the sign-in page.

Automated checks find only part of real accessibility problems. No manual
audit or testing with assistive technology has been done.
