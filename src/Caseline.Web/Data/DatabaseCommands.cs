using Caseline.Domain.Accounts;
using Caseline.Domain.Auditing;
using Caseline.Web.Accounts;
using Caseline.Web.Auditing;
using Caseline.Web.Configuration;
using Caseline.Web.Encryption;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Caseline.Web.Data;

/// <summary>
/// One-off administrative commands that run with the database owner's
/// connection string ("ConnectionStrings:Admin"), never with the app's own
/// login. The web app itself never has the owner's credentials.
///
///   dotnet Caseline.Web.dll setup-database   create or upgrade the schema, the app's login and the
///                                            five roles; with Demo:SeedAccounts=true, also demo accounts
///   dotnet Caseline.Web.dll prune-audit      delete audit records older than the retention period
///   dotnet Caseline.Web.dll disable-inactive-accounts
///                                            disable accounts unused for Security:InactiveAccountDays;
///                                            meant to run daily (REQ-13)
/// </summary>
public static class DatabaseCommands
{
    public const string SetupCommand = "setup-database";
    public const string PruneCommand = "prune-audit";
    public const string DisableInactiveCommand = "disable-inactive-accounts";

    /// <summary>The SQL Server login the web app uses.</summary>
    public const string AppLoginName = "caseline_app";

    public static bool IsCommand(string arg) => arg is SetupCommand or PruneCommand or DisableInactiveCommand;

    public static async Task<int> RunAsync(string command, IConfiguration configuration, SecuritySettings security, FieldCipher cipher)
    {
        using var loggerFactory = LoggerFactory.Create(b => b
            .AddConsole()
            .AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning));
        var logger = loggerFactory.CreateLogger(typeof(DatabaseCommands));

        var adminConnection = configuration.GetConnectionString("Admin");
        if (string.IsNullOrWhiteSpace(adminConnection))
        {
            logger.LogError("ConnectionStrings:Admin is not set.");
            return 1;
        }

        if (command == SetupCommand)
        {
            var appPassword = configuration["Database:AppLoginPassword"];
            if (string.IsNullOrWhiteSpace(appPassword))
            {
                logger.LogError("Database:AppLoginPassword is not set.");
                return 1;
            }

            await SetupAsync(adminConnection, appPassword, loggerFactory, security, cipher);
            logger.LogInformation("Database is up to date and the app login has its permissions.");

            if (string.Equals(configuration["Demo:SeedAccounts"], "true", StringComparison.OrdinalIgnoreCase))
            {
                var demoPassword = configuration["Demo:Password"];
                if (string.IsNullOrWhiteSpace(demoPassword))
                {
                    logger.LogError("Demo:SeedAccounts is true but Demo:Password is not set.");
                    return 1;
                }

                var created = await SeedDemoAccountsAsync(adminConnection, security, demoPassword, loggerFactory, cipher);
                logger.LogInformation("Created {Count} demo accounts.", created);
            }

            return 0;
        }

        // Both commands below write audit records, which must not be encrypted with a wrong key.
        await using (var db = CreateContext(adminConnection, loggerFactory, cipher))
        {
            await ExistingData.CheckKeyAsync(db, cipher);
        }

        if (command == DisableInactiveCommand)
        {
            var disabled = await DisableInactiveAccountsAsync(adminConnection, security, TimeProvider.System.GetUtcNow(), loggerFactory, cipher);
            logger.LogInformation("Disabled {Count} accounts unused for {Days} days.", disabled, security.InactiveAccountDays);
            return 0;
        }

        var deleted = await PruneAuditAsync(adminConnection, security, TimeProvider.System.GetUtcNow(), loggerFactory, cipher);
        logger.LogInformation("Pruned {Count} audit records older than {Days} days.", deleted, security.AuditRetentionDays);
        return 0;
    }

    /// <summary>
    /// Applies migrations, then creates (or updates the password of) the app's
    /// login and gives it only the permissions it needs. On the audit schema the
    /// app may read and add rows, and is explicitly denied UPDATE, DELETE and
    /// ALTER (REQ-17). Safe to run repeatedly.
    /// </summary>
    public static async Task SetupAsync(
        string adminConnectionString, string appLoginPassword, ILoggerFactory loggerFactory, SecuritySettings security, FieldCipher cipher)
    {
        await using var db = CreateContext(adminConnectionString, loggerFactory, cipher);
        await db.Database.MigrateAsync();
        await ExistingData.EncryptAsync(db, cipher, TimeProvider.System.GetUtcNow());

        // CREATE LOGIN cannot take parameters, so the name and password are
        // passed as parameters and quoted safely with QUOTENAME inside SQL.
        await db.Database.ExecuteSqlRawAsync(
            """
            DECLARE @sql nvarchar(max);
            IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = @login)
                SET @sql = N'CREATE LOGIN ' + QUOTENAME(@login) + N' WITH PASSWORD = ' + QUOTENAME(@password, '''') + N', CHECK_POLICY = ON';
            ELSE
                SET @sql = N'ALTER LOGIN ' + QUOTENAME(@login) + N' WITH PASSWORD = ' + QUOTENAME(@password, '''');
            EXEC (@sql);
            """,
            new SqlParameter("@login", AppLoginName),
            new SqlParameter("@password", appLoginPassword));

        await db.Database.ExecuteSqlRawAsync(AppUserPermissionsSql(AppLoginName));

        // The five staff roles. Creating them is audited automatically.
        await using var services = BuildAccountServices(adminConnectionString, loggerFactory, security, cipher);
        using var scope = services.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                var result = await roleManager.CreateAsync(new IdentityRole(role));
                if (!result.Succeeded)
                {
                    throw new InvalidOperationException($"Could not create role {role}.");
                }
            }
        }
    }

    /// <summary>
    /// Creates the database user for a login, if it does not exist, and gives it
    /// the app's permissions. <paramref name="userName"/> is always one of this
    /// code's own constants, never user input. The tests use the same SQL to make
    /// a second login with the same rights, so they never change the app's own.
    /// <para>
    /// Note what is <em>not</em> denied: UPDATE on cases, complaints and the
    /// Identity tables. That is a known gap (D-013).
    /// </para>
    /// </summary>
    public static string AppUserPermissionsSql(string userName) =>
        $"""
        IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'{userName}')
            CREATE USER [{userName}] FOR LOGIN [{userName}];
        GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::dbo TO [{userName}];
        GRANT SELECT, INSERT ON SCHEMA::{CaselineDbContext.AuditSchema} TO [{userName}];
        DENY UPDATE, DELETE, ALTER ON SCHEMA::{CaselineDbContext.AuditSchema} TO [{userName}];
        -- Complaints and cases are closed, never deleted; history and notes are never changed (REQ-26).
        DENY DELETE ON OBJECT::dbo.Complaints TO [{userName}];
        DENY DELETE ON OBJECT::dbo.Cases TO [{userName}];
        DENY UPDATE, DELETE ON OBJECT::dbo.CaseEvents TO [{userName}];
        DENY UPDATE, DELETE ON OBJECT::dbo.CaseNotes TO [{userName}];
        """;

    /// <summary>Creates the synthetic demo accounts if no accounts exist yet.</summary>
    public static async Task<int> SeedDemoAccountsAsync(
        string adminConnectionString, SecuritySettings security, string password, ILoggerFactory loggerFactory, FieldCipher cipher)
    {
        await using var services = BuildAccountServices(adminConnectionString, loggerFactory, security, cipher);
        using var scope = services.CreateScope();
        return await DemoAccounts.SeedAsync(
            scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(),
            scope.ServiceProvider.GetRequiredService<AccountService>(),
            password);
    }

    /// <summary>
    /// The account-management services (Identity's user and role managers)
    /// without the web server, so the command line can create roles and accounts
    /// with the same rules and the same automatic auditing as the web app.
    /// </summary>
    private static ServiceProvider BuildAccountServices(
        string connectionString, ILoggerFactory loggerFactory, SecuritySettings security, FieldCipher cipher)
    {
        var services = new ServiceCollection();
        services.AddSingleton(loggerFactory);
        services.AddLogging();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(cipher);
        services.AddSingleton<IAuditContextProvider>(new FixedAuditContextProvider(
            new AuditContext(AuditContext.SystemActor, SetupCommand, Environment.MachineName)));
        services.AddDbContext<CaselineDbContext>(o => o.UseSqlServer(connectionString));
        services.AddIdentityCore<ApplicationUser>(o => IdentityConfiguration.Configure(o, security))
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<CaselineDbContext>();
        services.AddScoped<AccountService>();
        return services.BuildServiceProvider();
    }

    /// <summary>
    /// Deletes audit records older than the configured retention period (REQ-38).
    /// The period was validated at startup, so it is never shorter than
    /// <see cref="SecuritySettings.MinimumAuditRetentionDays"/>, and this method
    /// checks again in case it is called directly. The prune is
    /// itself audited, in the same transaction as the delete.
    /// </summary>
    public static async Task<int> PruneAuditAsync(
        string adminConnectionString, SecuritySettings security, DateTimeOffset now, ILoggerFactory loggerFactory, FieldCipher cipher)
    {
        // Fail closed even if called with settings that did not come from SecuritySettings.Load.
        if (security.AuditRetentionDays < SecuritySettings.MinimumAuditRetentionDays)
        {
            throw new InvalidOperationException(
                $"Refusing to prune: retention of {security.AuditRetentionDays} days is below the minimum of {SecuritySettings.MinimumAuditRetentionDays}.");
        }

        var cutoff = now.ToUniversalTime().AddDays(-security.AuditRetentionDays);

        await using var db = CreateContext(adminConnectionString, loggerFactory, cipher);
        await using var transaction = await db.Database.BeginTransactionAsync();

        var deleted = await db.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM audit.AuditRecords WHERE OccurredAtUtc < {cutoff}");

        db.AuditRecords.Add(AuditRecord.Create(
            "Audit.Pruned",
            AuditOutcome.Success,
            new AuditContext(AuditContext.SystemActor, PruneCommand, Environment.MachineName),
            now,
            details: $"Deleted {deleted} records older than {cutoff:yyyy-MM-dd} (retention {security.AuditRetentionDays} days)."));
        await db.SaveChangesAsync();

        await transaction.CommitAsync();
        return deleted;
    }

    /// <summary>
    /// Disables every enabled account that has not been active for
    /// <see cref="SecuritySettings.InactiveAccountDays"/> days (REQ-13, AC-2(3)).
    /// Each account gets its own audit record saying why, and the run records
    /// how many accounts it checked. Everything is saved in one transaction.
    /// Meant to run daily; the sign-in page applies the same rule in between,
    /// so an account past the limit can never sign in, even if this has not run.
    /// </summary>
    public static async Task<int> DisableInactiveAccountsAsync(
        string adminConnectionString, SecuritySettings security, DateTimeOffset now, ILoggerFactory loggerFactory, FieldCipher cipher)
    {
        var context = new AuditContext(AuditContext.SystemActor, DisableInactiveCommand, Environment.MachineName);
        await using var db = CreateContext(adminConnectionString, loggerFactory, cipher, context);

        var enabled = await db.Users.Where(u => !u.IsDisabled).ToListAsync();
        var inactive = enabled.Where(u => u.IsInactive(now, security.InactiveAccountDays)).ToList();
        foreach (var user in inactive)
        {
            InactiveAccounts.Disable(db, user, context, now, security.InactiveAccountDays);
        }

        db.AuditRecords.Add(AuditRecord.Create(
            "Account.InactivityCheck", AuditOutcome.Success, context, now,
            details: $"Checked {enabled.Count} enabled accounts; disabled {inactive.Count} unused for {security.InactiveAccountDays} days."));
        await db.SaveChangesAsync();
        return inactive.Count;
    }

    private static CaselineDbContext CreateContext(
        string connectionString, ILoggerFactory loggerFactory, FieldCipher cipher, AuditContext? context = null)
    {
        var options = new DbContextOptionsBuilder<CaselineDbContext>().UseSqlServer(connectionString).Options;
        return new CaselineDbContext(options, loggerFactory.CreateLogger<CaselineDbContext>(),
            new FixedAuditContextProvider(context ?? new AuditContext(AuditContext.SystemActor, "database-command", Environment.MachineName)),
            TimeProvider.System, cipher);
    }
}
