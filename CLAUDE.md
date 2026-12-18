# CLAUDE.md: conventions for coding agents working on Caseline

Caseline is a demonstration complaint-to-case web app for a fictional insurance
regulator. It is built to the Commonwealth of Kentucky's published IT standards
(KITS and ENT-201), with a traceability matrix. Read these first:

- `docs/requirements.md`: what is being built (REQ-01 to REQ-38)
- `docs/traceability.md`: status and evidence for each requirement
- `docs/DECISIONS.md`: decisions made so far, and why
- `REVIEW.md`: the invariants every pull request is checked against

## Rules

1. **Honesty is the product.** Never mark a matrix row "Implemented" without a
   passing tagged test or a pointer to exact configuration. Never write
   "compliant with ENT-201".
2. **Read the source before you cite it.** Control wording comes from the PDFs in
   `docs/references/`, not from memory. Statutes are cited only after their text
   has been read.
3. **Boring, readable code.** Small files and few abstractions. The human
   reviewer must be able to explain every line in an interview.
4. **Fictional and synthetic only.** Use the agency name from
   `src/Caseline.Web/SiteInfo.cs`. No real agency branding, and no real personal
   data, even in tests.
5. **Audit first, fail closed.** A change to a case or an account and its audit
   record are saved in one transaction. Audit rows are never updated or deleted.
6. **Security settings come from configuration,** never from the database or a
   screen in the app.
7. **Tag every test** with its requirement: `[Category("REQ-07")]`.
8. **Record decisions** in `docs/DECISIONS.md` and new packages in
   `docs/dependencies.md`.
9. **Spend nothing** without the owner's explicit approval.
10. **Work on a branch and open a pull request.** Never push to `main`.

## Layout

```
src/Caseline.Web      Razor Pages app (UI, Identity, data access)
src/Caseline.Domain   entities and rules, no framework references
tests/Caseline.Tests  NUnit unit and integration tests, tagged by REQ
docs/                 requirements, matrix, decisions, guides, evidence, references
```

## Commands

```bash
dotnet build
dotnet test
cp .env.example .env && docker compose up --build   # app on https://localhost:8443 (local only)
```
