var builder = WebApplication.CreateBuilder(args);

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

// Lets the test project start the app in memory with WebApplicationFactory.
public partial class Program { }
