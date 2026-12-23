using System.Threading.RateLimiting;
using Caseline.Domain.Accounts;
using Caseline.Web.Accounts;
using Caseline.Web.Auditing;
using Caseline.Web.Cases;
using Caseline.Web.Configuration;
using Caseline.Web.Data;
using Caseline.Web.Encryption;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// REQ-36: security settings come only from deployment configuration. If any is
// missing or invalid, this throws and the app does not start.
var security = SecuritySettings.Load(builder.Configuration);

// REQ-24: the key for Confidential columns. Without a valid one, this throws too.
var cipher = FieldCipher.Load(builder.Configuration);

// Administrative commands (setup-database, prune-audit) run and exit here,
// without starting the web server.
if (args.Length > 0 && DatabaseCommands.IsCommand(args[0]))
{
    return await DatabaseCommands.RunAsync(args[0], builder.Configuration, security, cipher);
}

var appConnectionString = builder.Configuration.GetConnectionString("App");
if (string.IsNullOrWhiteSpace(appConnectionString))
{
    throw new InvalidOperationException("ConnectionStrings:App is not set, so the app will not start.");
}

// REQ-22: HTTPS endpoints accept TLS 1.2 and 1.3 only.
builder.WebHost.ConfigureKestrel(kestrel =>
    kestrel.ConfigureHttpsDefaults(https => https.SslProtocols = TlsPolicy.AllowedProtocols));

builder.Services.AddSingleton(security);
builder.Services.AddSingleton(cipher);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IAuditContextProvider, HttpAuditContextProvider>();
builder.Services.AddScoped<AuditLog>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<SignInRefusals>();
builder.Services.AddScoped<CaseWorkflow>();
builder.Services.AddScoped<StaffDirectory>();

// The public complaint form needs no sign-in, so limit how often one address can submit it.
// The check uses the page that routing resolved, not the URL text, so "/complaints/file/" and
// other spellings that reach the same page count towards the same limit (UseRateLimiter runs after UseRouting).
var complaintsPerWindow = builder.Configuration.GetValue("PublicForm:SubmissionsPerTenMinutes", 10);
if (complaintsPerWindow is < 1 or > 1000)
{
    // Fail closed at startup, like the security settings (REQ-36), not at the first complaint.
    throw new InvalidOperationException("PublicForm:SubmissionsPerTenMinutes must be between 1 and 1000, so the app will not start.");
}
builder.Services.AddRateLimiter(limits =>
{
    limits.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    limits.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
        HttpMethods.IsPost(http.Request.Method) && http.GetRouteValue("page") as string == "/Complaints/File"
            ? RateLimitPartition.GetFixedWindowLimiter(
                // No address: the page refuses to save the complaint, so this shared key limits nothing real.
                "complaint:" + (http.Connection.RemoteIpAddress?.ToString() ?? "no-address"),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = complaintsPerWindow, Window = TimeSpan.FromMinutes(10) })
            : RateLimitPartition.GetNoLimiter("not-limited"));
    limits.OnRejected = async (rejected, cancel) =>
    {
        rejected.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
        await rejected.HttpContext.Response.WriteAsync(
            "Too many complaints have been sent from this connection. Please wait a few minutes and try again.", cancel);
    };
});
builder.Services.AddDbContext<CaselineDbContext>(options => options.UseSqlServer(appConnectionString));

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options => IdentityConfiguration.Configure(options, security))
    .AddEntityFrameworkStores<CaselineDbContext>()
    .AddSignInManager<CaselineSignInManager>()
    .AddDefaultTokenProviders();

// Sessions (REQ-06, REQ-23): end after the configured idle time (sliding), never
// persist beyond the browser session, and use Secure, HttpOnly, SameSite=Strict cookies.
builder.Services.ConfigureApplicationCookie(cookie =>
{
    cookie.Cookie.Name = "Caseline.Session";
    cookie.Cookie.HttpOnly = true;
    cookie.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    cookie.Cookie.SameSite = SameSiteMode.Strict;
    cookie.ExpireTimeSpan = TimeSpan.FromMinutes(security.IdleTimeoutMinutes);
    cookie.SlidingExpiration = true;
    cookie.LoginPath = "/Account/SignIn";
    cookie.LogoutPath = "/Account/SignOut";
    cookie.AccessDeniedPath = "/Account/AccessDenied";
});

// The short-lived cookie that carries a user between the password step and the MFA step.
builder.Services.Configure<CookieAuthenticationOptions>(IdentityConstants.TwoFactorUserIdScheme, cookie =>
{
    cookie.Cookie.Name = "Caseline.MfaPending";
    cookie.Cookie.HttpOnly = true;
    cookie.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    cookie.Cookie.SameSite = SameSiteMode.Strict;
    cookie.ExpireTimeSpan = TimeSpan.FromMinutes(5);
});

// Session timing uses the app's clock, so tests can move time forward.
foreach (var scheme in new[] { IdentityConstants.ApplicationScheme, IdentityConstants.TwoFactorUserIdScheme })
{
    builder.Services.AddOptions<CookieAuthenticationOptions>(scheme)
        .Configure<TimeProvider>((cookie, clock) => cookie.TimeProvider = clock);
}

// A disabled account's open sessions end within a minute (its security stamp is changed on disable).
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(1));

// The one-time "account unlocked" style messages travel in a cookie; give it the same flags (REQ-23).
builder.Services.Configure<Microsoft.AspNetCore.Mvc.CookieTempDataProviderOptions>(tempData =>
{
    tempData.Cookie.Name = "Caseline.Notice";
    tempData.Cookie.HttpOnly = true;
    tempData.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    tempData.Cookie.SameSite = SameSiteMode.Strict;
});

// REQ-22: browsers that have seen the site once must use HTTPS for a year.
builder.Services.AddHsts(hsts => hsts.MaxAge = TimeSpan.FromDays(365));

builder.Services.AddAntiforgery(antiforgery =>
{
    antiforgery.Cookie.Name = "Caseline.Antiforgery";
    antiforgery.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    antiforgery.Cookie.SameSite = SameSiteMode.Strict;
});

// REQ-09: deny by default. Every page needs a signed-in user unless it is
// listed here as public, and the folder rules add role checks on top.
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
    .AddPolicy("Administrators", p => p.RequireRole(Roles.Administrator))
    // REQ-11: administrators and auditors hold none of these roles, so they never reach complaint or case pages.
    .AddPolicy("Intake", p => p.RequireRole(Roles.IntakeSpecialist))
    // REQ-11, AU-9(4): only auditors read the audit log. Nobody can change it through the app (REQ-17).
    .AddPolicy("Auditors", p => p.RequireRole(Roles.Auditor))
    .AddPolicy("CaseWorkers", p => p.RequireRole(Roles.IntakeSpecialist, Roles.Investigator, Roles.Supervisor));

builder.Services.AddRazorPages(pages =>
{
    pages.Conventions.AllowAnonymousToPage("/Index");
    pages.Conventions.AllowAnonymousToPage("/Privacy");
    pages.Conventions.AllowAnonymousToPage("/Accessibility");
    pages.Conventions.AllowAnonymousToPage("/Error");
    pages.Conventions.AllowAnonymousToPage("/Account/SignIn");
    pages.Conventions.AllowAnonymousToPage("/Account/Mfa");
    pages.Conventions.AllowAnonymousToPage("/Account/SignOut");
    pages.Conventions.AllowAnonymousToPage("/Account/AccessDenied");
    pages.Conventions.AllowAnonymousToPage("/Complaints/File");
    pages.Conventions.AllowAnonymousToPage("/Complaints/Submitted");
    pages.Conventions.AuthorizeFolder("/Admin", "Administrators");
    pages.Conventions.AuthorizeFolder("/Intake", "Intake");
    pages.Conventions.AuthorizeFolder("/Cases", "CaseWorkers");
    pages.Conventions.AuthorizeFolder("/Audit", "Auditors");
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    // Users see a generic error page; details go only to the log (REQ-21).
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}
else
{
    // `dotnet run` uses the Development profile in launchSettings.json. Say so
    // loudly: the traceability matrix describes the Production configuration
    // that docker compose runs, not this one.
    app.Logger.LogWarning(DevelopmentWarning);
}

// REQ-22: plain HTTP requests are redirected to HTTPS.
app.UseHttpsRedirection();

app.UseRouting();

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets().AllowAnonymous();
app.MapRazorPages()
   .WithStaticAssets();

app.Run();
return 0;

// Lets the test project start the app in memory with WebApplicationFactory.
public partial class Program
{
    public const string DevelopmentWarning =
        "Running in the Development environment: the generic error page (REQ-21) and HSTS (REQ-22) are OFF, " +
        "and exception details are shown to users. Use docker compose (Production) for the configuration the traceability matrix describes.";
}
