# Dependency inventory

Every third-party component Caseline uses, with its licence and whether the
KITS report dated 2026-12-11 lists it (REQ-28, CM-10). Licences are taken from
each package's own metadata. Keep this file up to date whenever a package or
image is added, removed or upgraded.

**Status:** started in M0. The full REQ-28 inventory, including transitive
packages, is Phase 2.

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

EF Core brings in transitive packages, including `Microsoft.Data.SqlClient`,
`Azure.Identity`, `Microsoft.Identity.Client` and `Newtonsoft.Json`. The last is
listed in KITS 8200. A full transitive inventory with licences is a Phase 2 item
(REQ-28).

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

Each action is pinned to a full commit SHA in `.github/workflows/ci.yml`, so a
moved tag cannot change what runs. The tag is noted beside the SHA.

| Component | Version | Licence | KITS | Note |
|---|---|---|---|---|
| GitHub Actions (hosted runner `ubuntu-24.04`) | n/a | GitHub terms of service | 8200 lists "Git Hub (Bash/GUI) - distributed version-control platform"; Actions is not named | Free for public repositories. D-028 |
| `actions/checkout` | v7.0.1 (`3d3c42e`) | MIT | Not listed | D-028 |
| `actions/setup-dotnet` | v6.1.0 (`0f4a354`) | MIT | Not listed | D-028 |
| `actions/upload-artifact` | v7.0.2 (`cf430e0`) | MIT | Not listed | D-028 |

## Front-end

None. The template's Bootstrap, jQuery and jQuery Validation files were
removed (D-003).
