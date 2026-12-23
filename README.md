# Caseline

[![CI](https://github.com/topstolenname/caseline/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/topstolenname/caseline/actions/workflows/ci.yml)

A small, working complaint-to-case web app for a **fictional** insurance
regulator, the Commonwealth of Juniper Insurance Bureau. It is built to the
Commonwealth of Kentucky's published IT standards, with a
[traceability matrix](docs/traceability.md) that maps every feature to the
standard it addresses and the test that proves it.

> Demonstration system. Not affiliated with any government agency. All data is
> fictional.

## Status

**Phase 1 is complete:** the public complaint form, staff sign-in with
multi-factor authentication, the full case workflow, the audit trail and the
auditor's screen. Of the 38 requirements in the
[matrix](docs/traceability.md), 34 are implemented with passing tests and 4 are
partial (each note says exactly what is missing). Nothing is marked as implemented
before its test passes. Every pull request runs the full test suite in CI.

| Area | Requirements | Where to look |
|---|---|---|
| Sign-in, MFA, lockout, sessions | REQ-01 to REQ-08 | `Pages/Account`, `Accounts/`, `SignInTests`, `LockoutTests` |
| Roles and separation of duties | REQ-09 to REQ-11 | `Domain/Cases/CaseAccess.cs`, `Case.ApproveClosure`, `CaseWorkflowTests` |
| Audit trail | REQ-15 to REQ-19, REQ-35 to REQ-38 | `Data/CaselineDbContext.cs`, `Data/DatabaseCommands.cs`, `AuditLogTests` |
| Guides | REQ-32 | [Administrator guide](docs/admin-guide.md), [user guide](docs/user-guide.md), `GuideTests` |
| Encryption at rest | REQ-24 | `Encryption/`, `EncryptionAtRestTests`, `EncryptionTests` |
| Case workflow and data labels | REQ-05, REQ-20, REQ-21, REQ-25, REQ-26 | `Cases/CaseWorkflow.cs`, `Pages/Cases`, `Pages/Complaints` |

## Run it

You need Docker with Compose.

```bash
cp .env.example .env
echo "CASELINE_FIELD_KEY=$(openssl rand -base64 32)" >> .env   # your own encryption key
docker compose up --build
```

Then open https://localhost:8443. The certificate is self-signed for local use,
so your browser will warn you once. Plain HTTP on port 8080 redirects to HTTPS.

**Demo accounts.** Setup creates six synthetic staff accounts: `intake.demo`,
`investigator.demo`, `investigator2.demo`, `supervisor.demo`, `admin.demo` and
`auditor.demo`. They all use the password set as `CASELINE_DEMO_PASSWORD` in
`.env`. Every account needs multi-factor authentication. At first sign-in you
add the account to an authenticator app (such as Microsoft Authenticator or
Google Authenticator) using the setup key shown, then enter its 6-digit code.

**Try the workflow.** File a complaint from the home page (no sign-in) and note
its reference number. Then sign in as `intake.demo` to open and route a case,
`supervisor.demo` to assign it to `investigator.demo`, `investigator.demo` to
work it and propose closure, and `supervisor.demo` again to approve closing it.
Each account is easiest in its own private browser window. The case page shows
the full history, and each section carries its data classification label.
Finally, sign in as `auditor.demo` and open **Audit log**: search for the case's
reference number to see every step, who took it, from where, and with what
outcome, or download the search as CSV.

To start again from an empty database: `docker compose down -v`.

**The encryption key** is `CASELINE_FIELD_KEY` in `.env` (REQ-24). If your
`.env` is older than this setting, run the `echo` line above once; the next
start encrypts the data you already have.
Keep the key as long as the database: data cannot be read without it, and setup
stops if the key does not match.

**Accounts unused for 90 days are disabled** (REQ-13). An account past the
limit is refused at its next sign-in attempt and disabled there. To disable
every such account at once, as a daily scheduled job would in a real
deployment, run `docker compose run --rm db-setup disable-inactive-accounts`.
An administrator can re-enable an account, which gives it a fresh 90 days. If
the demo has sat unused long enough that `admin.demo` itself is disabled, start
again with `docker compose down -v`.

**`dotnet run` is not the configuration the matrix describes.** The launch
profiles in `Properties/launchSettings.json` use the Development environment,
which shows exception details to users and sends no HSTS header (REQ-21,
REQ-22), and the app logs a warning saying so at startup. Compose runs the
Production environment, and that is what the traceability matrix and the tests
describe.

To run the tests you need the .NET 10 SDK, and Docker running, because the
integration tests start their own SQL Server: `dotnet test`. If a run stops at
once with "Internal CLR error (0x80131506)", run `dotnet build-server shutdown`
and try again; it has happened occasionally when old build processes were still
running.

The same suite runs in GitHub Actions on every pull request
(`.github/workflows/ci.yml`, D-028).

**Accessibility checks** (REQ-27) run axe and Lighthouse on every page, signed
in as each role, against the running compose stack. With the stack up and
Node.js 22.19 or later:

```bash
cd tests/accessibility
npm ci --ignore-scripts && npx playwright install chromium
CASELINE_DEMO_PASSWORD=... node check.mjs    # the value from your .env
```

It signs in as the demo accounts, so use a fresh database
(`docker compose down -v` first): an account already enrolled in MFA with a
real authenticator app cannot be signed in by the script. Reports are written
to `tests/accessibility/reports/`.

**A guided tour with Postman.** The collection in
[`tests/postman`](tests/postman/README.md) follows a complaint through the app
and shows the server refusing what each role may not do.

## What it is

- Case management as KITS 2970 defines it: "creating, routing, tracing,
  assignment and closing of a case".
- A stack chosen from the Kentucky Information Technology Standards (KITS):
  C#, ASP.NET Core Razor Pages, SQL Server and NUnit. See
  [dependencies](docs/dependencies.md) and [decisions](docs/DECISIONS.md),
  including where the project departs from KITS and why.
- Security controls drawn from ENT-201 *Enterprise Security Controls and Best
  Practices*. See [requirements](docs/requirements.md).

## What it is not

- It is not a real system, and it is not affiliated with any agency.
- It does not model any real agency's internal process. It does not encode
  statutory deadlines or other legal rules.
- It does not claim compliance with any standard. The matrix states which
  controls are implemented, which are partial, and which are not, with
  evidence.

## How to review it

1. Read [requirements](docs/requirements.md) (38 requirements and the roles
   table), then the [matrix](docs/traceability.md). Each row names the
   ENT-201 or KITS control, the code, the tests, and any gap.
2. Run `dotnet test`. Every test is tagged with its requirement, so
   `dotnet test --filter Category=REQ-10` runs the tests behind one row.
3. Read [decisions](docs/DECISIONS.md) for the trade-offs, including where the
   project departs from KITS and which parts of a control are not built.

## How it was built

The code is written by an AI coding agent (Claude Code). Every pull request
is reviewed by the human owner against [REVIEW.md](REVIEW.md)
before it is merged.
