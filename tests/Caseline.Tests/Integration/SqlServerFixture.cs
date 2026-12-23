using Caseline.Domain.Auditing;
using Caseline.Web.Auditing;
using Caseline.Web.Configuration;
using Caseline.Web.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Testcontainers.MsSql;

namespace Caseline.Tests.Integration;

/// <summary>
/// Starts one real SQL Server container for all integration tests, then runs the
/// app's own setup command against it, so the tests check the same schema and
/// permissions that a deployment gets. Requires Docker.
/// </summary>
[SetUpFixture]
public class SqlServerFixture
{
    private static MsSqlContainer? _container;

    /// <summary>The database owner's connection (what setup-database and prune-audit use).</summary>
    public static string AdminConnectionString { get; private set; } = "";

    /// <summary>The shipped security settings, for code that needs them directly.</summary>
    public static readonly SecuritySettings Settings = new()
    {
        LockoutThreshold = 3,
        LockoutMinutes = 120,
        RequireMfa = true,
        IdleTimeoutMinutes = 15,
        AuditRetentionDays = 365,
        InactiveAccountDays = 90,
    };

    /// <summary>The restricted login the web app uses.</summary>
    public static string AppConnectionString { get; private set; } = "";

    /// <summary>
    /// A second login with the app's permissions, except that it may not insert
    /// audit records. Tests that simulate an audit-write failure use it, so they
    /// never change the permissions of the login every other test shares.
    /// </summary>
    public static string NoAuditInsertConnectionString { get; private set; } = "";

    private const string NoAuditInsertLogin = "caseline_app_no_audit_insert";

    [OneTimeSetUp]
    public async Task StartSqlServer()
    {
        _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
        await _container.StartAsync();

        AdminConnectionString = new SqlConnectionStringBuilder(_container.GetConnectionString())
        {
            InitialCatalog = "CaselineTests",
        }.ConnectionString;

        var appPassword = "App-" + Guid.NewGuid().ToString("N") + "!";
        await DatabaseCommands.SetupAsync(AdminConnectionString, appPassword, NullLoggerFactory.Instance, Settings, TestKey.Cipher);

        AppConnectionString = new SqlConnectionStringBuilder(AdminConnectionString)
        {
            UserID = DatabaseCommands.AppLoginName,
            Password = appPassword,
        }.ConnectionString;

        var noAuditPassword = "NoAudit-" + Guid.NewGuid().ToString("N") + "!";
        await ExecuteAsAdminAsync(
            $"CREATE LOGIN [{NoAuditInsertLogin}] WITH PASSWORD = '{noAuditPassword}';" +
            DatabaseCommands.AppUserPermissionsSql(NoAuditInsertLogin) +
            $"DENY INSERT ON SCHEMA::audit TO [{NoAuditInsertLogin}];");
        NoAuditInsertConnectionString = new SqlConnectionStringBuilder(AdminConnectionString)
        {
            UserID = NoAuditInsertLogin,
            Password = noAuditPassword,
        }.ConnectionString;
    }

    [OneTimeTearDown]
    public async Task StopSqlServer()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    /// <summary>A context that connects the way the web app does.</summary>
    public static CaselineDbContext CreateAppContext(ILogger<CaselineDbContext>? logger = null) =>
        CreateContext(AppConnectionString, logger);

    public static CaselineDbContext CreateAdminContext() => CreateContext(AdminConnectionString);

    /// <summary>A context like the app's, whose audit inserts the database refuses.</summary>
    public static CaselineDbContext CreateNoAuditInsertContext() => CreateContext(NoAuditInsertConnectionString);

    /// <summary>Runs one SQL statement as the database owner.</summary>
    public static Task ExecuteAsAdminAsync(string sql) => ExecuteAsync(AdminConnectionString, sql);

    public static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    public static CaselineDbContext CreateContext(string connectionString, ILogger<CaselineDbContext>? logger = null) =>
        new(new DbContextOptionsBuilder<CaselineDbContext>().UseSqlServer(connectionString).AddInterceptors(new EncryptedQueryGuard()).Options,
            logger ?? NullLogger<CaselineDbContext>.Instance,
            new FixedAuditContextProvider(new AuditContext("test-runner", "/tests", "192.0.2.1")),
            TimeProvider.System, TestKey.Cipher);
}
