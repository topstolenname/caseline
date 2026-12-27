using System.Globalization;
using System.Text;
using Caseline.Domain.Auditing;
using Caseline.Web.Auditing;
using Caseline.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Caseline.Web.Pages.Audit;

/// <summary>
/// The audit log, for auditors only (folder rule in Program.cs; REQ-11, REQ-18).
/// Read-only: there is nothing here that changes a record. Each search and
/// export is itself audited, so the use of the audit log can be reviewed too.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class IndexModel(CaselineDbContext db, AuditLog audit, TimeProvider clock) : PageModel
{
    // The explicit name stops the binder falling back to unprefixed values, where
    // Search.Page would pick up the "page" route value ("/Audit/Index").
    [BindProperty(Name = "Search", SupportsGet = true)]
    public AuditSearch Search { get; set; } = new();

    public List<AuditRecord> Results { get; private set; } = [];

    public int Total { get; private set; }

    public Dictionary<string, (string UserName, string DisplayName)> People { get; private set; } = [];

    public int PageCount => Math.Max(1, (int)Math.Ceiling(Total / (double)AuditSearch.PageSize));

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await ValidateAsync())
        {
            return Page();
        }

        var query = Search.Apply(db.AuditRecords, await ActorIdsAsync());
        Total = await query.CountAsync();
        Results = await query.Skip((Search.Page - 1) * AuditSearch.PageSize).Take(AuditSearch.PageSize).ToListAsync();
        await audit.WriteAsync("Audit.Searched", AuditOutcome.Success, details: Search.Describe());
        return Page();
    }

    /// <summary>AU-7: the same search as a CSV report (up to 10,000 records), for after-the-fact investigation.</summary>
    public async Task<IActionResult> OnGetCsvAsync()
    {
        if (!await ValidateAsync())
        {
            return Page();
        }

        var records = await Search.Apply(db.AuditRecords, await ActorIdsAsync()).Take(AuditSearch.ExportLimit).ToListAsync();
        await audit.WriteAsync("Audit.Exported", AuditOutcome.Success, details: $"{records.Count} records. {Search.Describe()}");

        var csv = new StringBuilder("Id,OccurredAtUtc,EventType,Outcome,ActorId,ActorUserName,SubjectType,SubjectId,Location,Source,Details\r\n");
        foreach (var r in records)
        {
            var userName = People.TryGetValue(r.ActorId, out var person) ? person.UserName : "";
            csv.AppendJoin(',', new[]
            {
                r.Id.ToString(CultureInfo.InvariantCulture),
                // All seven decimal places SQL Server stores, so the report keeps the recorded time exactly (AU-7 item 2).
                r.OccurredAtUtc.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffffffZ", CultureInfo.InvariantCulture),
                r.EventType, r.Outcome.ToString(), r.ActorId, userName, r.SubjectType ?? "", r.SubjectId ?? "", r.Location, r.Source, r.Details ?? "",
            }.Select(CsvCell)).Append("\r\n");
        }

        var name = $"caseline-audit-{clock.GetUtcNow().UtcDateTime.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}.csv";
        return File(Encoding.UTF8.GetBytes(csv.ToString()), "text/csv; charset=utf-8", name);
    }

    public string Who(string actorId) =>
        People.TryGetValue(actorId, out var person) ? $"{person.DisplayName} ({person.UserName})" : actorId;

    private async Task<bool> ValidateAsync()
    {
        // REQ-20: allowed values, checked on the server. The binder's own messages for
        // a bad date or an unknown value do not say how to fix them, so they are replaced (REQ-21).
        foreach (var (field, message) in new[]
        {
            ("Search.From", "Enter the 'from' date as YYYY-MM-DD."),
            ("Search.To", "Enter the 'to' date as YYYY-MM-DD."),
            ("Search.Outcome", "Choose an outcome from the list."),
            ("Search.Sort", "Choose a sort order from the list."),
            ("Search.Page", "Page numbers start at 1."),
        })
        {
            if (ModelState[field]?.Errors.Count > 0)
            {
                ModelState.Remove(field);
                ModelState.AddModelError(field, message);
            }
        }

        foreach (var (field, message) in Search.Problems())
        {
            ModelState.AddModelError($"Search.{field}", message);
        }

        People = await db.Users.ToDictionaryAsync(u => u.Id, u => (u.UserName ?? "", u.DisplayName));
        return ModelState.IsValid;
    }

    /// <summary>The Actor box matches a staff user name, or an actor id exactly. Null means "anyone".</summary>
    private async Task<IReadOnlyCollection<string>?> ActorIdsAsync()
    {
        if (string.IsNullOrWhiteSpace(Search.Actor))
        {
            return null;
        }

        var typed = Search.Actor.Trim();
        var ids = await db.Users.Where(u => u.UserName == typed.ToLower()).Select(u => u.Id).ToListAsync();
        ids.Add(typed);
        return ids;
    }

    /// <summary>
    /// Quotes a CSV value. A value that starts with a character a spreadsheet would
    /// treat as a formula gets a leading apostrophe, so opening the report cannot run anything.
    /// </summary>
    private static string CsvCell(string value)
    {
        if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            value = "'" + value;
        }

        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
