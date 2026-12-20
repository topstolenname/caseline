# Security scanning and findings (REQ-29)

## How the scans run

`.github/workflows/security.yml` runs on every pull request to `main`, on every
push to `main`, and daily at 10:23 UTC. The daily run finds newly published
vulnerabilities even when the code has not changed (RA-5(2): "update the system
vulnerabilities to be scanned daily").

| Scan | What it checks | Data source | Fails the run when |
|---|---|---|---|
| `dotnet list package --vulnerable` | Every NuGet package, test packages included | GitHub Advisory Database | Any package has a known vulnerability |
| Trivy, app image | The image that would be deployed: Ubuntu packages, .NET runtime, app packages | Trivy DB (NVD, Ubuntu, GitHub advisories) | A HIGH or CRITICAL finding has a fix available |
| Trivy, repository | Dockerfile and compose settings; committed secrets | Trivy's built-in checks | A HIGH or CRITICAL misconfiguration, or any secret |
| Trivy, SQL Server image | Microsoft's `mssql/server:2022-latest`, used only for local runs and tests | Trivy DB | Never: report only. Only Microsoft can rebuild it. |
| OWASP Dependency-Check | The published app (`dotnet publish` output) | NVD | A finding scores 7.0 (CVSS) or more |

Every run uploads all reports, at every severity, as the `security-reports`
artifact (kept 90 days), and writes a table of counts on the run page.

The scan is not a required check for merging: a Trivy or NVD outage would then
block unrelated changes. A failed run is still visible on the pull request, and
the daily run on `main` fails, with a notification to the owner, when anything
new appears.

Both scanners are downloaded at a fixed version and checked against a SHA-256
recorded in the workflow. Dependency-Check's zip is also checked against its
GPG signature, from the key its own install instructions name. The NVD API key
is a repository secret; forks do not receive it, and the scan is skipped with a
warning when it is missing. The workflow never uses `pull_request_target`.

This product uses the NVD API but is not endorsed or certified by the NVD.

## How a finding is handled

1. A new finding is added below with an ID, the decision, and a date.
2. **Fix** where Caseline can: upgrade the package or the base image.
3. **Accept** only with a reason, an exposure statement, and a review date no
   more than a month away (RA-5 item 4: "remediate legitimate vulnerabilities
   on a monthly basis").
4. When a later scan no longer shows it, the row moves to *Resolved* with the
   date and the run that showed it gone.

## Open findings

Baseline from the first full scan, 2026-12-20.

| ID | Scan | Finding | Severity | Decision | Review by |
|---|---|---|---|---|---|
| F-001 | SQL Server image | CVE-2026-136270 in glibc (`libc6`, `libc-bin`, `libc6-dbg`, `locales` 2.35-0ubuntu3.18). Ubuntu has a fix (3.19); Microsoft's image, built 2026-12-05, does not have it yet | HIGH | **Accepted until Microsoft rebuilds the image.** Used only on developer machines and in CI. The database port is not published to the host (`compose.yaml`), so only the app container can reach it. Not part of any deployment. | 2027-01-20 |
| F-002 | SQL Server image | CVE-2026-97044, -97047, -97048, -97049, -97050, -97053 in the Go standard library compiled into Microsoft's `launchpad`, `launchpadd` and `setnetbr` binaries | HIGH | **Accepted until Microsoft rebuilds the image.** Same exposure as F-001. `launchpad` serves SQL Server Machine Learning Services, which Caseline does not enable. | 2027-01-20 |
| F-003 | App image | CVE-2026-139841, -139842, -139843, -139845, -151128, -151129 in `perl-base` 5.38.2-3.2ubuntu0.8. Ubuntu has a fix (0.9); the .NET `aspnet:10.0` image, built 2026-12-18, does not have it yet | MEDIUM | **Fix by rebuilding** once Microsoft publishes a refreshed `aspnet:10.0` image (the Dockerfile follows the tag, so the next build picks it up). Caseline never runs Perl. | 2027-01-20 |
| F-004 | App image | 39 MEDIUM and 5 LOW in Ubuntu 24.04 base packages with **no fix published** by Ubuntu yet. Full list in `trivy-app-image.txt` in each run's reports | MEDIUM, LOW | **Monitor.** The daily scan shows when a fix is published; each then becomes a fix like F-003. | 2027-01-20 |
| F-005 | Repository | DS-0026: the Dockerfile has no `HEALTHCHECK` | LOW | **Accepted.** The runtime image has no `curl` or `wget`, and adding one only for a health check widens the image. A failed start already stops the container (the app fails closed on bad configuration, REQ-36). Revisit if the app is deployed behind an orchestrator. | 2027-01-20 |

## False positives (suppressed)

| ID | Scan | Finding | Evidence | Suppression expires |
|---|---|---|---|---|
| F-006 | Dependency-Check | CVE-2023-36415 and CVE-2023-36414 (CVSS 8.8), CVE-2024-35255, CVE-2024-29992 and CVE-2026-109461 (medium), reported against Azure.Identity 1.17.1, Azure.Core 1.50.0, System.ClientModel 1.8.0, Microsoft.Identity.Client 4.84.2, Microsoft.Identity.Client.Broker 4.84.2 and Microsoft.Identity.Client.Extensions.Msal 4.78.0 | The NVD entry for CVE-2023-36415 lists `azure_identity_sdk` with **no version range**, and Dependency-Check's name matching attaches it to any Azure package. Microsoft's own record (MSRC update guide API) gives "Azure Identity SDK for .NET" fixed in **1.10.2**, for both 2023 CVEs. The GitHub Advisory Database gives Azure.Identity below 1.11.0 (CVE-2024-29992) and below 1.11.4 (CVE-2024-35255), Microsoft.Identity.Client below 4.61.3 (CVE-2024-35255), and npm `@azure/msal-node` only (CVE-2026-109461). Installed versions are newer in every case, and Azure.Core and System.ClientModel are not the Identity SDK. `dotnet list package --vulnerable` reports none of them. | 2027-01-20 |

Suppressions are in `.github/dependency-check-suppressions.xml`. Each names the
exact package version, so an upgrade brings the finding back for a fresh check,
and each expires on its review date.

## Resolved findings

None yet.
