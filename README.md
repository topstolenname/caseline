# Caseline

A small, working complaint-to-case web app for a **fictional** insurance
regulator, the Commonwealth of Juniper Insurance Bureau. It is built to the
Commonwealth of Kentucky's published IT standards, with a
[traceability matrix](docs/traceability.md) that maps every feature to the
standard it addresses and the test that proves it.

> Demonstration system. Not affiliated with any government agency. All data is
> fictional.

## Status

Under active development. **Milestones M0 (skeleton) and M1 (audit backbone) are complete.** The matrix
shows what is built and what is still planned; nothing is marked as
implemented before its test passes.

## Run it

You need Docker with Compose.

```bash
cp .env.example .env
docker compose up --build
```

Then open http://localhost:8080.

To run the tests you need the .NET 10 SDK, and Docker running, because the
integration tests start their own SQL Server: `dotnet test`.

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

## How it was built

The code is written by an AI coding agent (Claude Code). Every pull request
is reviewed and approved by the human owner against [REVIEW.md](REVIEW.md)
before it is merged.
