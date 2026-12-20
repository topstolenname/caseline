# Security scan evidence, 2026-12-20 (REQ-29)

Workflow `.github/workflows/security.yml`, on pull request #9.
Run reports are kept 90 days as the `security-reports` artifact; this file is
the permanent record of the baseline.

## Run 1: 50584813843 (failed, as it should)

- First NVD download: 450,204 records in about 6 minutes, with the API key.
- Dependency-Check failed the run (`--failOnCVSS 7`): CVE-2023-36415 (8.8)
  against Azure.Core 1.50.0, Azure.Identity 1.17.1 and System.ClientModel 1.8.0.
  Ten findings in total across five packages.
- Every finding was checked against Microsoft's record (MSRC update guide API)
  and the GitHub Advisory Database. All are false positives: the NVD entry has
  no version range, and installed versions are newer than every fix. See F-006
  in `docs/security-findings.md`.
- The caches were not saved because the job failed. Fixed by saving them in
  separate steps.

## Run 2: 50585743594 (passed)

Commit `639a572`, 2026-12-20 05:24 to 05:32 UTC, with the NVD data restored
from cache.

| Scan | Critical | High | Medium | Low |
|---|---|---|---|---|
| NuGet `--vulnerable` (all packages) | none | | | |
| Trivy, app image | 0 | 0 | 45 | 5 |
| Trivy, repository | 0 | 0 | 0 | 1 |
| Trivy, SQL Server image (report only) | 0 | 22 | 206 | 36 |
| Dependency-Check, published app (32 files) | 0 | 0 | 1 | 0 |

- 10 findings were suppressed (F-006).
- The one medium was the same false positive (CVE-2026-109461, MSAL for
  Node.js), reported against `Microsoft.Identity.Client.Broker` 4.84.2. That
  file was listed on its own for the first time in this run. It is now
  suppressed as well.
- The app image and repository findings are F-003, F-004 and F-005. The SQL
  Server image's 22 HIGH are F-001 and F-002 (4 glibc packages, and 6 Go CVEs
  in 3 binaries).

## Run 3: 50586485785 (passed)

Commit `f6c33e5`, with the Broker suppression added. Dependency-Check: 0
findings at any severity. Every other scan is unchanged from run 2.

This product uses the NVD API but is not endorsed or certified by the NVD.
