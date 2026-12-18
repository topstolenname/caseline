using Caseline.Web.Configuration;
using Caseline.Web.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// REQ-36: security settings come only from deployment configuration. If any is
// missing or invalid, this throws and the app does not start.
var security = SecuritySettings.Load(builder.Configuration);

// Administrative commands (setup-database, prune-audit) run and exit here,
// without starting the web server.
if (args.Length > 0 && DatabaseCommands.IsCommand(args[0]))
{
    return await DatabaseCommands.RunAsync(args[0], builder.Configuration, security);
}

var appConnectionString = builder.Configuration.GetConnectionString("App");
if (string.IsNullOrWhiteSpace(appConnectionString))
{
    throw new InvalidOperationException("ConnectionStrings:App is not set, so the app will not start.");
}

builder.Services.AddSingleton(security);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDbContext<CaselineDbContext>(options => options.UseSqlServer(appConnectionString));
builder.Services.AddRazorPages();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    // Users see a generic error page; details go only to the log (REQ-21, built out in M3).
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

// TLS and HTTP-to-HTTPS redirection are completed in M2 (REQ-22).
app.UseHttpsRedirection();

app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();

app.Run();
return 0;

// Lets the test project start the app in memory with WebApplicationFactory.
public partial class Program { }
