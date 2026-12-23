using Caseline.Domain.Auditing;
using Caseline.Web.Auditing;
using Caseline.Web.Encryption;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Logging.Abstractions;

namespace Caseline.Web.Data;

/// <summary>
/// Used only by the "dotnet ef migrations" tool to build the model when
/// generating migration code. It never connects to a database.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<CaselineDbContext>
{
    public CaselineDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<CaselineDbContext>()
            .UseSqlServer("Server=design-time-only;Database=Caseline")
            .Options;
        return new CaselineDbContext(options, NullLogger<CaselineDbContext>.Instance,
            new FixedAuditContextProvider(new AuditContext(AuditContext.SystemActor, "design-time", "local")),
            TimeProvider.System,
            new FieldCipher(new byte[32])); // never encrypts anything: no database is used here
    }
}
