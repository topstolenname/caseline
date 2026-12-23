using System.Text.RegularExpressions;
using Caseline.Domain.Accounts;
using Caseline.Domain.Cases;
using Microsoft.Data.SqlClient;
using static Caseline.Tests.Integration.Web.CaseFlow;

namespace Caseline.Tests.Integration.Web;

/// <summary>
/// REQ-24, SC-28(1): what people type into Confidential fields is nowhere in the
/// database as plain text, and the people allowed to read it still can.
/// </summary>
[TestFixture]
[Category("REQ-24")]
public class EncryptionAtRestTests
{
    /// <summary>
    /// Looks for a piece of text in every text column of every table, so a column
    /// that someone forgot to encrypt is found too. Returns the columns that hold it.
    /// </summary>
    private static async Task<List<string>> ColumnsContainingAsync(string text)
    {
        await using var connection = new SqlConnection(SqlServerFixture.AdminConnectionString);
        await connection.OpenAsync();

        var columns = new List<(string Schema, string Table, string Column)>();
        await using (var list = new SqlCommand(
            "SELECT TABLE_SCHEMA, TABLE_NAME, COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE DATA_TYPE IN ('nvarchar', 'varchar', 'nchar', 'char')",
            connection))
        await using (var reader = await list.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                columns.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2)));
            }
        }

        var found = new List<string>();
        foreach (var (schema, table, column) in columns)
        {
            await using var count = new SqlCommand($"SELECT COUNT(*) FROM [{schema}].[{table}] WHERE CHARINDEX(@text, [{column}]) > 0", connection);
            count.Parameters.AddWithValue("@text", text);
            if ((int)(await count.ExecuteScalarAsync())! > 0)
            {
                found.Add($"{table}.{column}");
            }
        }

        return found;
    }

    [Test]
    public async Task Confidential_text_and_MFA_keys_are_nowhere_in_the_database_but_staff_can_read_the_text()
    {
        using var app = new CaselineWebFactory();
        using var anyone = app.NewBrowser();
        var investigatorAccount = await app.CreateAccountAsync(Roles.Investigator);
        using var intake = await app.SignedInBrowserAsync(await app.CreateAccountAsync(Roles.IntakeSpecialist));
        using var supervisor = await app.SignedInBrowserAsync(await app.CreateAccountAsync(Roles.Supervisor));
        using var investigator = await app.SignedInBrowserAsync(investigatorAccount);

        var complaint = ValidComplaint("Synthetic narrative with ATREST-NARRATIVE inside.", "Pat Atrest-Name");
        complaint["Input.ContactEmail"] = "atrest-email@example.test";
        complaint["Input.ContactPhone"] = "555-0142";
        complaint["Input.SubjectName"] = "Atrest-Subject Mutual (fictional)";
        var (posted, _) = await anyone.PostFormAsync("/Complaints/File", complaint);
        var (_, confirmation) = await anyone.GetAsync(posted.Headers.Location!.OriginalString);
        var complaintId = await ComplaintIdAsync(Regex.Match(confirmation, "CJ-[A-Z0-9]{8}").Value);
        var (opened, _) = await intake.PostFormAsync($"/Intake/Complaint/{complaintId}", new() { ["Category"] = "1" });
        var caseId = int.Parse(opened.Headers.Location!.OriginalString.Split('/').Last());
        await ActAndReadAsync(intake, caseId, "Route", new() { ["Unit"] = ((int)CaseUnit.ConsumerServices).ToString() });
        await ActAndReadAsync(supervisor, caseId, "Assign", new() { ["InvestigatorId"] = investigatorAccount.Id });
        var page = await ActAndReadAsync(investigator, caseId, "AddNote", new() { ["NoteText"] = "Synthetic note ATREST-NOTE." });

        foreach (var text in new[] { "ATREST-NARRATIVE", "Atrest-Name", "atrest-email", "555-0142", "ATREST-NOTE" })
        {
            Assert.That(page, Does.Contain(text), "the assigned investigator can read it");
            Assert.That(await ColumnsContainingAsync(text), Is.Empty, text);
        }

        Assert.That(await ColumnsContainingAsync(investigatorAccount.Key!), Is.Empty, "the MFA key");
        Assert.That(await ColumnsContainingAsync("Atrest-Subject"), Is.EqualTo(new[] { "Complaints.SubjectName" }),
            "the search does find text: this Internal field is not encrypted (D-033)");
    }
}
