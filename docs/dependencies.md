# Dependency inventory

Every third-party component Caseline uses, with its licence and whether the
KITS report dated 2026-12-11 lists it (REQ-28, CM-10).

- **This file** covers the runtime, the packages referenced directly (with why
  each is used), .NET tools, container images and GitHub Actions.
- **[`package-inventory.md`](package-inventory.md)** lists every NuGet package,
  transitive ones included (111 on 2026-12-20). `scripts/inventory.py`
  generates it from `dotnet list package --include-transitive` and reads each
  licence from the package's published `.nuspec`. CI fails if it is out of date,
  or if an image or action used anywhere is missing from this file.
- **[`support-lifecycle.md`](support-lifecycle.md)** gives each component's
  vendor end-of-support date (REQ-33).

**KITS and CM-10 item 3.** CM-10 says open-source software "must be approved and
listed in" KITS. Three packages are named in KITS 8200 (NUnit, Newtonsoft.Json,
Bouncy Castle), and .NET, SQL Server Developer and GitHub are listed as
products. The other packages are **not** individually listed: in an agency they
would each need approval. They are recorded, not approved (D-006, D-029).

**Two packages are not open source:** `Microsoft.Data.SqlClient.SNI.runtime` and
`Microsoft.Identity.Client.NativeInterop` ship under the Microsoft Software
License Terms (proprietary, redistributable). Both come in through EF Core's SQL
Server provider.

## Runtime and framework

| Component | Version | Licence | KITS | Note |
|---|---|---|---|---|
| .NET / ASP.NET Core | 10.0 (LTS) | MIT | 8200 lists ASP.NET (C# or VB) and ".NET 8 (Long Term Support)" | .NET 10 instead of 8: see D-001 |

## NuGet packages: application

| Package | Version | Licence | KITS | Note |
|---|---|---|---|---|
| Microsoft.EntityFrameworkCore.SqlServer | 10.0.16 | MIT | Not listed individually | Data access. D-011 |
| Microsoft.AspNetCore.Identity.EntityFrameworkCore | 10.0.16 | MIT | Part of ASP.NET Core (8200 lists ASP.NET); not listed as a separate package | Stores Identity accounts with EF Core. D-002 |
| Microsoft.EntityFrameworkCore.Design | 10.0.16 | MIT | Not listed | Design-time only (`PrivateAssets=all`). Used to generate migrations, not used at run time. D-011 |

EF Core brings in 45 transitive packages, including `Microsoft.Data.SqlClient`
6.1.8, `Azure.Identity` and `Newtonsoft.Json`. All are in
[`package-inventory.md`](package-inventory.md). (`Microsoft.Data.SqlClient.SNI.runtime`
is version 6.0.3: it is the native library that SqlClient 6.1.8 itself depends
on, not the out-of-support 6.0 driver line.)

## .NET tools

| Tool | Version | Licence | KITS | Note |
|---|---|---|---|---|
| dotnet-ef | 10.0.16 | MIT | Not listed | Pinned in `dotnet-tools.json`. Generates migrations. D-011 |

## NuGet packages: tests only (not shipped)

| Package | Version | Licence | KITS | Note |
|---|---|---|---|---|
| NUnit | 4.6.1 | MIT | Listed (8200, "Nunit") | |
| NUnit3TestAdapter | 6.4.0 | MIT | Not listed | Runs NUnit under `dotnet test`. D-006 |
| NUnit.Analyzers | 4.16.0 | MIT | Not listed | Compile-time checks on test code. D-006 |
| Microsoft.NET.Test.Sdk | 18.13.0 | MIT | Not listed | Required by `dotnet test`. D-006 |
| coverlet.collector | 10.1.1 | MIT | Not listed | Coverage evidence for REQ-30. D-006 |
| Microsoft.AspNetCore.Mvc.Testing | 10.0.16 | MIT | Not listed | Starts the app in memory for tests. D-006 |
| Testcontainers.MsSql | 4.17.0 | MIT | Not listed | Starts a throwaway SQL Server for integration tests. D-012 |

## Container images

| Image | Licence | KITS | Note |
|---|---|---|---|
| `mcr.microsoft.com/dotnet/sdk:10.0` | MIT | Part of .NET (8200) | Build stage, and the one-off `certs` step that makes the local self-signed certificate (D-020) |
| `mcr.microsoft.com/dotnet/aspnet:10.0` | MIT | Part of .NET (8200) | Runtime image |
| `mcr.microsoft.com/mssql/server:2022-latest` | Microsoft SQL Server Developer edition licence (non-production use) | 2400 lists "Microsoft SQL Server Developer" | Runs on Linux. D-004 |

## CI (GitHub Actions)

Each action is pinned to a full commit SHA in the workflows (`ci.yml`,
`security.yml`), so a moved tag cannot change what runs. The tag is noted beside
the SHA.

| Component | Version | Licence | KITS | Note |
|---|---|---|---|---|
| GitHub Actions (hosted runner `ubuntu-24.04`) | n/a | GitHub terms of service | 8200 lists "Git Hub (Bash/GUI) - distributed version-control platform"; Actions is not named | Free for public repositories. D-028 |
| `actions/checkout` | v7.0.1 (`3d3c42e`) | MIT | Not listed | D-028 |
| `actions/setup-dotnet` | v6.1.0 (`0f4a354`) | MIT | Not listed | D-028 |
| `actions/upload-artifact` | v7.0.2 (`cf430e0`) | MIT | Not listed | D-028 |
| `actions/cache` | v6.1.0 (`55cc834`) | MIT | Not listed | Keeps the scanners' vulnerability data between runs. D-030 |

## Security scanners (CI only)

Downloaded by `security.yml` at a fixed version and checked against the SHA-256
recorded there. Neither is part of the app.

| Component | Version | Licence | KITS | Note |
|---|---|---|---|---|
| Trivy (Aqua Security) | 0.77.0 | Apache-2.0 | 5530 lists "Trivy" (filed under Virus Protection) | Scans images and repository configuration. Run as the release binary, not through `aquasecurity/trivy-action`. D-030 |
| OWASP Dependency-Check | 13.1.0 | Apache-2.0 | 9994 lists "OWASP Dependency Check" | Also checked against its GPG signature (key `259A5540...D2D1ED`). Needs Java 11+, present on the runner. Uses the NVD API with a free key held as a repository secret. D-030 |
| `mcr.microsoft.com/mssql/server:2022-latest` | as above | | | Also scanned (report only); see `security-findings.md` |

## Accessibility checks (CI only)

Used by `tests/accessibility/check.mjs` (REQ-27, D-032). None of it is part of
the app, which still ships no JavaScript. Every npm package, transitive ones
included, is in [`package-inventory.md`](package-inventory.md), generated from
`package-lock.json`.

| Component | Version | Licence | KITS | Note |
|---|---|---|---|---|
| Node.js | as on the runner (22.23 on 2026-12-20; 22.19+ needed) | MIT | 8200 lists "Node.js" | Preinstalled on GitHub's `ubuntu-24.04` runner |
| axe-core and `@axe-core/playwright` | 4.14.1 | MPL-2.0 | 7025 lists "Axe Accessibility Checker Tool" | The page checks |
| Lighthouse | 13.9.1 | Apache-2.0 | 7025 lists "Google Lighthouse" | Accessibility category only |
| Playwright | 1.66.1 | Apache-2.0 | Not listed | Drives the browser and signs in, so axe and Lighthouse reach the staff pages. No listed tool does this. D-032 |
| Chromium (headless shell, from Playwright) | the build Playwright 1.66.1 pins | BSD-3-Clause | Not listed | Downloaded by `npx playwright install` |

**Postman** (8300 lists "Postman") opens the collection in `tests/postman`. It is
optional, nothing in the build uses it, and it is not installed by this project.

## Front-end

None. The template's Bootstrap, jQuery and jQuery Validation files were
removed (D-003).
