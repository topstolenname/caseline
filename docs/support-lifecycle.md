# Support lifecycle (REQ-33, SA-22)

Every runtime, framework, image, operating system and database in use, with
the date its vendor stops supporting it. Each date was read from the vendor's
own published source on **2026-12-20**; nothing here is from memory.

`SupportLifecycleTests` reads the table below. It fails when any "Support ends"
date is less than 60 days away, so an approaching end of support breaks the
build with two months to act. When a component is upgraded, update its row and
the "Checked" date.

| Component | Version in use | Where | Support ends | Source | Checked |
|---|---|---|---|---|---|
| .NET 10 runtime and ASP.NET Core 10 | 10.0.16 (latest patch, 2026-12-08) | app, tests, CI | 2028-11-14 | [releases-index.json](https://dotnetcli.blob.core.windows.net/dotnet/release-metadata/releases-index.json): LTS, "support-phase": "active", "eol-date": "2028-11-14" | 2026-12-20 |
| EF Core 10, ASP.NET Core Identity 10, `Microsoft.Extensions.*` 10 | 10.0.16 | app | 2028-11-14 | Ship with .NET 10 and follow its support ([.NET support policy](https://dotnet.microsoft.com/platform/support/policy/dotnet-core)) | 2026-12-20 |
| Microsoft.Data.SqlClient | 6.1.8 (latest patch of 6.1) | app (through EF Core) | 2028-08-14 | [SqlClient support lifecycle](https://learn.microsoft.com/sql/connect/ado-net/sqlclient-driver-support-lifecycle): 6.1 is LTS, end of support "August 14, 2028" | 2026-12-20 |
| SQL Server 2022 (Developer edition, Linux) | `mcr.microsoft.com/mssql/server:2022-latest` | compose, tests, CI | 2033-01-12 | [Microsoft lifecycle](https://learn.microsoft.com/lifecycle/products/sql-server-2022): Fixed policy; mainstream ends 1/12/2028, extended ends 1/12/2033 | 2026-12-20 |
| Ubuntu 24.04 LTS (base of the .NET `sdk` and `aspnet` images, and the CI runner) | 24.04.5 | app image, CI | 2029-05-01 | [Ubuntu release cycle](https://ubuntu.com/about/release-cycle): standard security maintenance to "May 2029" (the page gives a month only; the first of the month is used) | 2026-12-20 |
| Ubuntu 22.04 LTS (base of the SQL Server 2022 image) | 22.04.5 | database image | 2027-05-01 | [Ubuntu release cycle](https://ubuntu.com/about/release-cycle): standard security maintenance to "May 2027" (first of the month used) | 2026-12-20 |
| GitHub-hosted runner `ubuntu-24.04` | as provided by GitHub | CI | No announced date | [actions/runner-images](https://github.com/actions/runner-images): listed as available, no deprecation notice | 2026-12-20 |

The operating system inside each image is read from the image itself
(`/etc/os-release`), not assumed from its tag.

## Watch list

- **Ubuntu 22.04 under SQL Server 2022 (May 2027).** This is the nearest date.
  The SQL Server image is Microsoft's, and Microsoft updates its base. Before
  the test's 60-day alarm in March 2027, check which Ubuntu the current
  `2022-latest` image uses and which platforms SQL Server 2022 on Linux
  supports, then pin a supported image. Ubuntu Pro (expanded security
  maintenance to May 2032) is the alternative source of support SA-22 item 2
  asks for, but it is a paid subscription.
- **SQL Server 2022 mainstream support ends 2028-01-12.** After that it gets
  security fixes only, until 2033.
- **NUnit 4.6.1 (tests only, not shipped).** NUnit publishes no support policy.
  4.6.1 (2026-05-18) is the newest 4.x release; 5.0.0 came out on 2026-09-27,
  and there has been no 4.x release since. Not past any announced end of
  support, but an upgrade to 5.x should be planned.
- **Test-only packages** (Testcontainers, coverlet, the test SDK and adapters)
  are community or Microsoft tools with no published end-of-support dates. On
  2026-12-20 each was the newest stable release on nuget.org, except NUnit as
  above. They run on developer machines and in CI only.

## Alternative sources of support (SA-22 item 2)

| Component | If vendor support ends |
|---|---|
| .NET 10 | Move to the next .NET LTS release. No third-party support is planned. |
| SQL Server 2022 | Microsoft's paid Extended Security Updates, if offered for 2022, or move to SQL Server 2025, which current SqlClient lines support. |
| Ubuntu | Ubuntu Pro expanded security maintenance (paid), or a newer LTS base image. |
