# Administrator guide

For whoever installs, runs or administers Caseline (REQ-32, ENT-201 SA-5
item 1). Staff who use it to do their work need the [user guide](user-guide.md).

Caseline is a demonstration for a fictional agency. This guide describes how it
really behaves, including what it does not do. **Do not put real complaints in
it.**

Two different people are meant here. The **operator** runs the servers and holds
the passwords in the configuration. The **administrator** signs in to the app
with the Administrator role and manages staff accounts.

## 1. Install and configure it securely

### Start it

Follow "Run it" in the [README](../README.md#run-it). Three things happen, in
this order:

1. `setup-database` creates the tables, the restricted database login and the
   roles, using the database owner's password. Then it exits.
2. A self-signed TLS certificate is created, for local use only.
3. The web app starts with the restricted login. It never has the owner's
   password.

### Secrets

In the compose setup these are in `.env`, which git ignores. Change every value
that came from `.env.example`: that file is public.

| Name in `.env` | What it is | If it leaks |
|---|---|---|
| `MSSQL_SA_PASSWORD` | Database owner. Used by SQL Server and `setup-database` only | Everything in the database can be changed, audit records included |
| `CASELINE_APP_DB_PASSWORD` | The web app's restricted database login | Cases and accounts can be changed without an audit record (see section 3) |
| `CASELINE_FIELD_KEY` | Encrypts Confidential columns. Has no default | Encrypted columns can be read by anyone who also has the database |
| `CASELINE_CERT_PASSWORD` | Opens the TLS certificate file | The local certificate can be copied |
| `CASELINE_DEMO_PASSWORD` | Password of all six demo accounts | Anyone who can reach the app can try to sign in as them |

**Keep the encryption key somewhere other than the database backup.** If the key
is lost, the encrypted data is lost. If both are stored together, encryption
protects nothing.

### Security settings

They are in `appsettings.json` under `Security`. An environment variable such as
`Security__IdleTimeoutMinutes` overrides one. No screen in the app can change
them. If a value is missing or outside its range, the app does not start and
says which one is wrong.

| Setting | Shipped value | Allowed |
|---|---|---|
| `LockoutThreshold` | 3 failed attempts | 1 to 3 |
| `LockoutMinutes` | 120 | 120 to 10,080 |
| `RequireMfa` | true | true only |
| `IdleTimeoutMinutes` | 15 | 1 to 15 |
| `AuditRetentionDays` | 365 | 365 to 36,500 |
| `InactiveAccountDays` | 90 | 1 to 90 |

### Before letting anyone else reach it

The compose setup is for one machine. It listens on `127.0.0.1` only, and that
is deliberate (D-023). To run it anywhere else, at least:

- Replace the demo accounts. Set your own `CASELINE_DEMO_PASSWORD` before the
  first start, sign in as `admin.demo` straight away, and create real
  administrators. One of them then disables all six demo accounts. (Leaving the
  `Demo__` lines out of `compose.yaml` creates no accounts at all, and Caseline
  has no other way to create the first administrator.)
- Use a certificate from a real certificate authority, and verify SQL Server's
  certificate too (`TrustServerCertificate=True` is for local use, D-015).
- Set `AllowedHosts` to the real host name.
- Keep `ASPNETCORE_ENVIRONMENT` at `Production`. Development shows error details
  to users.

## 2. Use and maintain the security functions

### Staff accounts

Open **Staff accounts** as an administrator. Every action there is audited. You
cannot change your own account, so there should always be at least two
administrators.

| Task | How |
|---|---|
| Add a person | **Create an account**. One account per person. Give the temporary password to them **in person**, and have them sign in while you are there |
| Someone is locked out | Check with them that the failed attempts were theirs, then **Unlock**. Otherwise the account unlocks by itself after 120 minutes |
| Someone leaves, or an account may be compromised | **Disable**. Any open session ends within about a minute. Accounts are never deleted, so the audit log keeps making sense |
| Someone returns | **Enable**. This also restarts the 90-day inactivity count |
| Someone lost their authenticator or forgot their password | There is no reset. Disable the account and create a new one under a new user name |
| Someone changes jobs | There is no screen to change a role. Disable the account and create a new one |

### Regular jobs

Caseline does not schedule anything itself. Run the commands below from a
scheduler, or by hand with `docker compose run --rm db-setup <command>`. All of
them use the database owner's login, and all of them write to the audit log.

| Command | When | What it does |
|---|---|---|
| `setup-database` | At every upgrade | Updates the tables and permissions. Safe to repeat. Stops if the encryption key is not the one the database uses |
| `disable-inactive-accounts` | Daily | Disables accounts unused for 90 days. They are refused at sign-in even if this has not run |
| `prune-audit` | When your records schedule allows | Permanently deletes audit records older than the retention period. An auditor can download them first, up to 10,000 records at a time: use the dates to split a longer period |

### Watch

- **The audit log,** through an auditor: administrators cannot open it. Ask for a
  regular review of `Admin.AccountCreated`, and of outcomes `Denied` and
  `Failure`.
- **The app's own log** for entries at Critical level. A failed audit write is
  logged there and nowhere else: nothing alerts you by itself.
- **Audit details that "could not be decrypted".** The stored value was changed,
  or the key is wrong. Find out which.
- **Security scans** run daily in GitHub Actions. See
  [security findings](security-findings.md).

### Back up

Back up the database with SQL Server's own tools, and the encryption key
separately. Caseline has no backup function, and restoring has not been tested.

**Before the upgrade that adds encryption, take a backup.** That upgrade cannot
be undone: the older version cannot read encrypted data.

## 3. Known weaknesses in configuration and administration

SA-5 item 1.c asks for these. Each one is a real limit of this version.

1. **An administrator can create a second account** with a case or auditor role
   and use it. This is audited, not prevented (REQ-11). A second person must
   review new accounts.
2. **Whoever has a temporary password first can enrol their own authenticator,**
   and that includes the administrator who created the account (D-019). Hand it
   over in person.
3. **The temporary password stays in use.** Nobody is made to change it, and
   there is no screen to change it (D-018).
4. **The app's database login can change cases and accounts directly,** without
   an audit record (D-013). It cannot change audit records. Protect its
   password.
5. **The database owner can do anything,** audit records included. Limit who has
   that password.
6. **If every administrator is inactive for 90 days, all of them are disabled**
   and nobody can enable them in the app (D-031). In the demo, start again with
   an empty database.
7. **There is one encryption key and no way to change it** (D-033). If it leaks,
   the data must be treated as exposed.
8. **Internal information is not encrypted,** and neither are the audit columns
   used for searching (D-033).

The [matrix](traceability.md) has the full list of gaps, by requirement.
