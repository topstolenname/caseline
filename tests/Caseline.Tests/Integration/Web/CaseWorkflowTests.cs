using System.Net;
using Caseline.Domain.Accounts;
using Caseline.Domain.Auditing;
using Caseline.Domain.Cases;
using Caseline.Web.Accounts;
using Caseline.Web.Encryption;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Caseline.Tests.Integration.Web.CaseFlow;

namespace Caseline.Tests.Integration.Web;

/// <summary>
/// The complaint-to-case workflow through the real pages, as each role.
/// One app and one set of signed-in staff are shared by the tests in this fixture.
/// </summary>
[TestFixture]
public class CaseWorkflowTests
{
    private CaselineWebFactory _app = null!;
    private StaffBrowser _public = null!;
    private StaffBrowser _intake = null!;
    private StaffBrowser _supervisor = null!;
    private StaffBrowser _investigator = null!;
    private StaffBrowser _otherInvestigator = null!;
    private StaffBrowser _admin = null!;
    private StaffBrowser _auditor = null!;
    private TestAccount _supervisorAccount = null!;
    private TestAccount _investigatorAccount = null!;
    private TestAccount _otherInvestigatorAccount = null!;

    [OneTimeSetUp]
    public async Task StartAppAndSignInStaff()
    {
        _app = new CaselineWebFactory();
        _public = _app.NewBrowser();
        _supervisorAccount = await _app.CreateAccountAsync(Roles.Supervisor);
        _investigatorAccount = await _app.CreateAccountAsync(Roles.Investigator);
        _otherInvestigatorAccount = await _app.CreateAccountAsync(Roles.Investigator);
        _intake = await _app.SignedInBrowserAsync(await _app.CreateAccountAsync(Roles.IntakeSpecialist));
        _supervisor = await _app.SignedInBrowserAsync(_supervisorAccount);
        _investigator = await _app.SignedInBrowserAsync(_investigatorAccount);
        _otherInvestigator = await _app.SignedInBrowserAsync(_otherInvestigatorAccount);
        _admin = await _app.SignedInBrowserAsync(await _app.CreateAccountAsync(Roles.Administrator));
        _auditor = await _app.SignedInBrowserAsync(await _app.CreateAccountAsync(Roles.Auditor));
    }

    [OneTimeTearDown]
    public void StopApp()
    {
        _public.Dispose();
        _intake.Dispose();
        _supervisor.Dispose();
        _investigator.Dispose();
        _otherInvestigator.Dispose();
        _admin.Dispose();
        _auditor.Dispose();
        _app.Dispose();
    }

    /// <summary>Opens a case, routes it, and assigns it to <paramref name="investigatorId"/>.</summary>
    private async Task<int> AssignedCaseAsync(string investigatorId, string narrative = "A synthetic complaint narrative for a test.")
    {
        var caseId = await OpenCaseAsync(_public, _intake, narrative);
        await ActAndReadAsync(_intake, caseId, "Route", new() { ["Unit"] = ((int)CaseUnit.ConsumerServices).ToString() });
        await ActAndReadAsync(_supervisor, caseId, "Assign", new() { ["InvestigatorId"] = investigatorId });
        return caseId;
    }

    private static async Task<Case> LoadCaseAsync(int caseId)
    {
        await using var db = SqlServerFixture.CreateAdminContext();
        return await db.Cases.Include(c => c.Events).Include(c => c.Notes).AsSplitQuery().SingleAsync(c => c.Id == caseId);
    }

    [Test]
    [Category("REQ-26")]
    [Category("REQ-35")]
    public async Task A_complaint_becomes_a_case_that_is_routed_assigned_worked_and_closed_with_a_full_history()
    {
        var caseId = await AssignedCaseAsync(_investigatorAccount.Id);
        await ActAndReadAsync(_investigator, caseId, "StartReview");
        await ActAndReadAsync(_investigator, caseId, "RequestResponse");
        await ActAndReadAsync(_investigator, caseId, "RecordResponse");
        await ActAndReadAsync(_investigator, caseId, "AddNote", new() { ["NoteText"] = "Synthetic note: reviewed the fictional policy." });
        await ActAndReadAsync(_investigator, caseId, "ProposeClosure", new() { ["Disposition"] = ((int)CaseDisposition.NoViolationFound).ToString() });
        var html = await ActAndReadAsync(_supervisor, caseId, "ApproveClosure");

        var closed = await LoadCaseAsync(caseId);
        Assert.Multiple(() =>
        {
            Assert.That(closed.Status, Is.EqualTo(CaseStatus.Closed));
            Assert.That(closed.ClosedById, Is.EqualTo(_supervisorAccount.Id));
            Assert.That(closed.Events.Select(e => e.Kind), Is.EqualTo(new[]
            {
                CaseEventKind.Opened, CaseEventKind.Routed, CaseEventKind.Assigned, CaseEventKind.ReviewStarted,
                CaseEventKind.ResponseRequested, CaseEventKind.ResponseRecorded, CaseEventKind.NoteAdded,
                CaseEventKind.ClosureProposed, CaseEventKind.Closed,
            }));
            Assert.That(html, Does.Contain("Closure approved: NoViolationFound"), "the history is shown on the page");
        });

        // Every history entry has a matching audit record, saved in the same transaction (REQ-35).
        await using var db = SqlServerFixture.CreateAdminContext();
        var audited = await db.AuditRecords
            .Where(a => a.SubjectType == "Case" && a.SubjectId == closed.ReferenceNumber && a.Outcome == AuditOutcome.Success)
            .Select(a => a.EventType).ToListAsync();
        Assert.That(audited, Is.EquivalentTo(closed.Events.Select(e => $"Case.{e.Kind}")));
    }

    [Test]
    [Category("REQ-10")]
    public async Task A_supervisor_who_investigated_the_case_cannot_approve_its_closure_but_another_supervisor_can()
    {
        // One person holding both roles: the case where the rule matters.
        var both = await _app.CreateAccountAsync(Roles.Investigator);
        using (var scope = _app.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            await users.AddToRoleAsync((await users.FindByIdAsync(both.Id))!, Roles.Supervisor);
        }

        using var investigatorSupervisor = await _app.SignedInBrowserAsync(both);
        var caseId = await AssignedCaseAsync(both.Id);
        await ActAndReadAsync(investigatorSupervisor, caseId, "StartReview");
        await ActAndReadAsync(investigatorSupervisor, caseId, "ProposeClosure", new() { ["Disposition"] = "1" });

        var refused = await ActAndReadAsync(investigatorSupervisor, caseId, "ApproveClosure");

        Assert.That(refused, Does.Contain("another supervisor must approve"));
        Assert.That((await LoadCaseAsync(caseId)).Status, Is.EqualTo(CaseStatus.PendingClosure));
        await using (var db = SqlServerFixture.CreateAdminContext())
        {
            Assert.That(await db.AuditRecords.AnyAsync(a =>
                a.EventType == "Case.Closed" && a.Outcome == AuditOutcome.Failure && a.ActorId == both.Id), Is.True,
                "a refusal uses the same event type as the success record");
        }

        await ActAndReadAsync(_supervisor, caseId, "ApproveClosure");
        Assert.That((await LoadCaseAsync(caseId)).Status, Is.EqualTo(CaseStatus.Closed));
    }

    [Test]
    [Category("REQ-10")]
    public async Task A_supervisor_who_worked_the_case_through_notes_cannot_approve_its_closure_but_another_supervisor_can()
    {
        using var noteWriter = await _app.SignedInBrowserAsync(await _app.CreateAccountAsync(Roles.Supervisor));
        var caseId = await AssignedCaseAsync(_investigatorAccount.Id);
        await ActAndReadAsync(_investigator, caseId, "StartReview");
        await ActAndReadAsync(noteWriter, caseId, "AddNote", new() { ["NoteText"] = "Synthetic note: the finding the closure relies on." });
        await ActAndReadAsync(_investigator, caseId, "ProposeClosure", new() { ["Disposition"] = "1" });

        var refused = await ActAndReadAsync(noteWriter, caseId, "ApproveClosure");

        Assert.That(refused, Does.Contain("another supervisor must approve"));
        Assert.That((await LoadCaseAsync(caseId)).Status, Is.EqualTo(CaseStatus.PendingClosure));

        await ActAndReadAsync(_supervisor, caseId, "ApproveClosure");
        Assert.That((await LoadCaseAsync(caseId)).Status, Is.EqualTo(CaseStatus.Closed));
    }

    [Test]
    [Category("REQ-09")]
    public async Task An_investigator_cannot_see_or_work_a_case_assigned_to_someone_else_and_the_attempt_is_audited()
    {
        var caseId = await AssignedCaseAsync(_investigatorAccount.Id);
        var reference = (await LoadCaseAsync(caseId)).ReferenceNumber;

        var (view, _) = await _otherInvestigator.GetAsync($"/Cases/Details/{caseId}");
        var (list, listHtml) = await _otherInvestigator.GetAsync("/Cases");
        var (work, _) = await ActAsync(_otherInvestigator, caseId, "StartReview", version: "AAAAAAAAAAA=");

        Assert.That(IsAccessDenied(view), Is.True, "viewing");
        Assert.That(list.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(listHtml, Does.Not.Contain(reference), "the case list");
        Assert.That(IsAccessDenied(work), Is.True, "working");
        Assert.That((await LoadCaseAsync(caseId)).Status, Is.EqualTo(CaseStatus.Assigned));

        await using var db = SqlServerFixture.CreateAdminContext();
        Assert.That(await db.AuditRecords.CountAsync(a =>
            a.SubjectId == reference && a.Outcome == AuditOutcome.Denied && a.ActorId == _otherInvestigatorAccount.Id), Is.EqualTo(2));
    }

    /// <summary>Every handler, posted directly by every case-handling role the roles table does not allow.</summary>
    [TestCase("Route", "investigator")]
    [TestCase("Route", "supervisor")]
    [TestCase("Assign", "investigator")]
    [TestCase("Assign", "intake")]
    [TestCase("StartReview", "intake")]
    [TestCase("StartReview", "supervisor")]
    [TestCase("RequestResponse", "intake")]
    [TestCase("RequestResponse", "supervisor")]
    [TestCase("RecordResponse", "intake")]
    [TestCase("RecordResponse", "supervisor")]
    [TestCase("ProposeClosure", "intake")]
    [TestCase("ProposeClosure", "supervisor")]
    [TestCase("ApproveClosure", "investigator")]
    [TestCase("ApproveClosure", "intake")]
    [TestCase("Return", "investigator")]
    [TestCase("Return", "intake")]
    [TestCase("AddNote", "intake")]
    [Category("REQ-09")]
    public async Task Each_role_is_refused_actions_its_role_does_not_allow(string handler, string role)
    {
        var caseId = await AssignedCaseAsync(_investigatorAccount.Id);
        var who = role switch { "investigator" => _investigator, "intake" => _intake, _ => _supervisor };
        var before = await LoadCaseAsync(caseId);

        var (response, _) = await ActAsync(who, caseId, handler, new()
        {
            ["InvestigatorId"] = _otherInvestigatorAccount.Id,
            ["Unit"] = "2",
            ["Disposition"] = "1",
            ["NoteText"] = "A synthetic note that must not be saved.",
        });

        Assert.That(IsAccessDenied(response), Is.True);
        var after = await LoadCaseAsync(caseId);
        Assert.That(after.Events, Has.Count.EqualTo(before.Events.Count), "nothing changed");
    }

    [Test]
    [Category("REQ-09")]
    public async Task Only_intake_specialists_can_see_the_complaint_queue()
    {
        var (investigator, _) = await _investigator.GetAsync("/Intake");
        var (supervisor, _) = await _supervisor.GetAsync("/Intake");
        var (intake, _) = await _intake.GetAsync("/Intake");

        Assert.That(IsAccessDenied(investigator), Is.True);
        Assert.That(IsAccessDenied(supervisor), Is.True);
        Assert.That(intake.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    [Category("REQ-11")]
    [Category("REQ-09")]
    public async Task Administrators_and_auditors_cannot_reach_any_complaint_or_case_page()
    {
        var caseId = await OpenCaseAsync(_public, _intake);
        var complaintId = (await LoadCaseAsync(caseId)).ComplaintId;

        foreach (var browser in new[] { _admin, _auditor })
        {
            foreach (var path in new[] { "/Cases", $"/Cases/Details/{caseId}", "/Intake", $"/Intake/Complaint/{complaintId}" })
            {
                var (response, html) = await browser.GetAsync(path);
                Assert.That(IsAccessDenied(response), Is.True, path);
                Assert.That(html, Does.Not.Contain("A synthetic complaint narrative"), path);
            }

            var (post, _) = await ActAsync(browser, caseId, "AddNote", new() { ["NoteText"] = "Should not be saved." }, version: "AAAAAAAAAAA=");
            Assert.That(IsAccessDenied(post), Is.True);

            // Staff home is open to every signed-in user, but shows these roles no case information.
            var (home, homeHtml) = await browser.GetAsync("/Staff");
            Assert.That(home.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(homeHtml, Does.Not.Contain("Cases by status"), "staff home");
            Assert.That(homeHtml, Does.Not.Contain(nameof(CaseStatus.PendingClosure)), "staff home");
        }

        var (_, caseWorkerHome) = await _intake.GetAsync("/Staff");
        Assert.That(caseWorkerHome, Does.Contain("Cases by status"), "case-handling roles still see the counts");

        Assert.That((await LoadCaseAsync(caseId)).Notes, Is.Empty);
    }

    [Test]
    [Category("REQ-09")]
    [Category("REQ-25")]
    public async Task Intake_sees_the_case_but_not_the_confidential_notes()
    {
        var caseId = await AssignedCaseAsync(_investigatorAccount.Id);
        await ActAndReadAsync(_investigator, caseId, "AddNote", new() { ["NoteText"] = "Synthetic note only for case workers 9142." });

        var (_, intakeView) = await _intake.GetAsync($"/Cases/Details/{caseId}");
        var (_, supervisorView) = await _supervisor.GetAsync($"/Cases/Details/{caseId}");

        Assert.That(intakeView, Does.Not.Contain("9142"));
        Assert.That(supervisorView, Does.Contain("9142"));
    }

    [Test]
    [Category("REQ-37")]
    public async Task Complaint_narrative_and_note_text_never_reach_the_audit_log()
    {
        const string narrativeMarker = "NARRATIVE-MARKER-5531 the fictional adjuster never called back.";
        const string noteMarker = "NOTE-MARKER-7720";
        var caseId = await AssignedCaseAsync(_investigatorAccount.Id, narrativeMarker);
        await ActAndReadAsync(_investigator, caseId, "AddNote", new() { ["NoteText"] = noteMarker });

        await using var db = SqlServerFixture.CreateAdminContext();
        // Details are encrypted (REQ-24), so they are checked here, after decryption, not in SQL.
        var records = await db.AuditRecords.ToListAsync();
        Assert.That(records.Any(a => $"{a.Details}|{a.SubjectId}|{a.Location}".Contains("MARKER", StringComparison.OrdinalIgnoreCase)), Is.False);
        Assert.That(records.Any(a => a.EventType == "Complaint.Submitted"), Is.True);
        Assert.That(records.Any(a => a.Details is not null and not EncryptedColumns.UnreadableDetails), Is.True, "details were decrypted");
    }

    [Test]
    [Category("REQ-25")]
    public async Task Screens_label_data_with_its_classification()
    {
        var caseId = await AssignedCaseAsync(_investigatorAccount.Id);

        var (_, casePage) = await _investigator.GetAsync($"/Cases/Details/{caseId}");
        var (_, home) = await _investigator.GetAsync("/Staff");

        Assert.That(casePage, Does.Contain("classification-confidential"), "complainant, narrative and notes");
        Assert.That(casePage, Does.Contain("classification-internal"), "case details and history");
        Assert.That(home, Does.Contain("classification-open"), "status counts");
    }

    [Test]
    [Category("REQ-26")]
    public async Task A_change_made_from_an_out_of_date_page_is_refused_not_applied()
    {
        var caseId = await AssignedCaseAsync(_investigatorAccount.Id);
        var staleVersion = VersionOn((await _investigator.GetAsync($"/Cases/Details/{caseId}")).Html);
        await ActAndReadAsync(_supervisor, caseId, "Assign", new() { ["InvestigatorId"] = _otherInvestigatorAccount.Id });
        await ActAndReadAsync(_supervisor, caseId, "Assign", new() { ["InvestigatorId"] = _investigatorAccount.Id });

        await ActAsync(_investigator, caseId, "StartReview", version: staleVersion);
        var (_, html) = await _investigator.GetAsync($"/Cases/Details/{caseId}");

        var current = await LoadCaseAsync(caseId);
        Assert.That(html, Does.Contain("Someone else changed this case"));
        Assert.That(current.Status, Is.EqualTo(CaseStatus.Assigned));
        await using var db = SqlServerFixture.CreateAdminContext();
        Assert.That(await db.AuditRecords.AnyAsync(a => a.EventType == "Case.ReviewStarted" && a.Outcome == AuditOutcome.Failure
            && a.SubjectId == current.ReferenceNumber && a.ActorId == _investigatorAccount.Id), Is.True, "the refusal is audited");
    }

    [Test]
    [Category("REQ-09")]
    public async Task A_caller_who_may_not_add_notes_is_refused_and_audited_even_when_the_note_is_invalid()
    {
        var caseId = await AssignedCaseAsync(_investigatorAccount.Id);
        var reference = (await LoadCaseAsync(caseId)).ReferenceNumber;

        var (response, _) = await ActAsync(_otherInvestigator, caseId, "AddNote",
            new() { ["NoteText"] = "bad\u001Bnote" }, version: "AAAAAAAAAAA=");

        Assert.That(IsAccessDenied(response), Is.True, "the role check comes before input checks");
        await using var db = SqlServerFixture.CreateAdminContext();
        Assert.That(await db.AuditRecords.AnyAsync(a => a.EventType == "Case.NoteAdded" && a.SubjectId == reference
            && a.Outcome == AuditOutcome.Denied && a.ActorId == _otherInvestigatorAccount.Id), Is.True);
    }

    [Test]
    [Category("REQ-26")]
    public async Task A_page_opened_before_a_note_was_added_is_out_of_date()
    {
        var caseId = await AssignedCaseAsync(_investigatorAccount.Id);
        await ActAndReadAsync(_investigator, caseId, "StartReview");
        var staleVersion = VersionOn((await _investigator.GetAsync($"/Cases/Details/{caseId}")).Html);
        await ActAndReadAsync(_supervisor, caseId, "AddNote", new() { ["NoteText"] = "Please check the synthetic policy dates first." });

        await ActAsync(_investigator, caseId, "ProposeClosure", new() { ["Disposition"] = "1" }, version: staleVersion);
        var (_, html) = await _investigator.GetAsync($"/Cases/Details/{caseId}");

        Assert.That(html, Does.Contain("Someone else changed this case"));
        Assert.That((await LoadCaseAsync(caseId)).Status, Is.EqualTo(CaseStatus.InReview));
    }

    [Test]
    [Category("REQ-26")]
    [Category("REQ-35")]
    public async Task Two_cases_for_one_complaint_are_refused_by_the_database_without_a_false_audit_failure_alarm()
    {
        // Two intake specialists who both loaded the complaint before either opened a case.
        var complaintId = await ComplaintIdAsync(await FileComplaintAsync(_public, "A synthetic complaint for the double-open test."));
        var logger = new RecordingLogger<Caseline.Web.Data.CaselineDbContext>();
        await using var first = SqlServerFixture.CreateAppContext();
        await using var second = SqlServerFixture.CreateAppContext(logger);
        var complaintA = await first.Complaints.SingleAsync(c => c.Id == complaintId);
        var complaintB = await second.Complaints.SingleAsync(c => c.Id == complaintId);

        first.Cases.Add(Case.Open(complaintA, ReferenceNumbers.NewCaseReference(DateTimeOffset.UtcNow), CaseCategory.Other, "intake-a", DateTimeOffset.UtcNow));
        first.AuditRecords.Add(AuditRecord.Create("Case.Opened", AuditOutcome.Success, TestData.Context, DateTimeOffset.UtcNow));
        await first.SaveChangesAsync();
        second.Cases.Add(Case.Open(complaintB, ReferenceNumbers.NewCaseReference(DateTimeOffset.UtcNow), CaseCategory.Other, "intake-b", DateTimeOffset.UtcNow));
        second.AuditRecords.Add(AuditRecord.Create("Case.Opened", AuditOutcome.Success, TestData.Context, DateTimeOffset.UtcNow));

        var ex = Assert.ThrowsAsync<DbUpdateException>(() => second.SaveChangesAsync());

        Assert.That(Caseline.Web.Data.SaveConflicts.IsConflict(ex!), Is.True, "not logged as an audit failure");
        Assert.That(Caseline.Web.Data.SaveConflicts.IsDuplicateIn(ex!, Caseline.Web.Cases.CaseWorkflow.CaseComplaintIndex), Is.True,
            "CaseWorkflow turns this one into a message");
        Assert.That(logger.Entries.Any(e => e.Level == Microsoft.Extensions.Logging.LogLevel.Critical), Is.False);
        await using var check = SqlServerFixture.CreateAdminContext();
        Assert.That(await check.Cases.CountAsync(c => c.ComplaintId == complaintId), Is.EqualTo(1));
    }

    [Test]
    [Category("REQ-26")]
    [Category("REQ-15")]
    public async Task Opening_a_second_case_for_a_complaint_is_refused_and_audited()
    {
        var caseId = await OpenCaseAsync(_public, _intake);
        var complaintId = (await LoadCaseAsync(caseId)).ComplaintId;
        string complaintReference;
        await using (var db = SqlServerFixture.CreateAdminContext())
        {
            complaintReference = await db.Complaints.Where(c => c.Id == complaintId).Select(c => c.ReferenceNumber).SingleAsync();
        }

        var (response, html) = await _intake.PostFormAsync("/Staff", new() { ["Category"] = "1" }, $"/Intake/Complaint/{complaintId}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(WebUtility.HtmlDecode(html), Does.Contain("A case has already been opened for this complaint."));
        await using var check = SqlServerFixture.CreateAdminContext();
        Assert.That(await check.Cases.CountAsync(c => c.ComplaintId == complaintId), Is.EqualTo(1));
        Assert.That(await check.AuditRecords.AnyAsync(a => a.EventType == "Case.Opened" && a.Outcome == AuditOutcome.Failure
            && a.SubjectId == complaintReference), Is.True);
    }

    [Test]
    [Category("REQ-26")]
    public async Task A_repeated_case_reference_is_not_mistaken_for_a_second_case_on_the_same_complaint()
    {
        var existing = await LoadCaseAsync(await OpenCaseAsync(_public, _intake));
        var otherComplaintId = await ComplaintIdAsync(await FileComplaintAsync(_public, "A synthetic complaint for the reference test."));
        await using var db = SqlServerFixture.CreateAppContext();
        var complaint = await db.Complaints.SingleAsync(c => c.Id == otherComplaintId);
        db.Cases.Add(Case.Open(complaint, existing.ReferenceNumber, CaseCategory.Other, "intake-a", DateTimeOffset.UtcNow));
        db.AuditRecords.Add(AuditRecord.Create("Case.Opened", AuditOutcome.Success, TestData.Context, DateTimeOffset.UtcNow));

        var ex = Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

        Assert.That(Caseline.Web.Data.SaveConflicts.IsDuplicateIn(ex!, Caseline.Web.Cases.CaseWorkflow.CaseComplaintIndex), Is.False,
            "so the user is not told a case already exists");
        Assert.That(Caseline.Web.Data.SaveConflicts.IsDuplicateIn(ex!, "IX_Cases_ReferenceNumber"), Is.True);
    }

    [Test]
    [Category("REQ-20")]
    public async Task A_note_with_control_characters_is_refused()
    {
        var caseId = await AssignedCaseAsync(_investigatorAccount.Id);

        await ActAsync(_investigator, caseId, "AddNote", new() { ["NoteText"] = "bad\u001Bnote" });
        var (_, html) = await _investigator.GetAsync($"/Cases/Details/{caseId}");

        Assert.That(html, Does.Contain("Remove special control characters"));
        Assert.That((await LoadCaseAsync(caseId)).Notes, Is.Empty);
    }

    [Test]
    [Category("REQ-20")]
    [Category("REQ-21")]
    public async Task A_value_that_is_not_in_the_list_is_refused_with_a_message_that_says_what_to_do()
    {
        var caseId = await OpenCaseAsync(_public, _intake);

        var html = await ActAndReadAsync(_intake, caseId, "Route", new() { ["Unit"] = "99" });

        Assert.That(html, Does.Contain("Choose a unit from the list."));
        Assert.That((await LoadCaseAsync(caseId)).Status, Is.EqualTo(CaseStatus.New));
    }

    [Test]
    [Category("REQ-26")]
    public async Task The_database_refuses_to_delete_cases_or_rewrite_their_history_through_the_app_login()
    {
        var caseId = await OpenCaseAsync(_public, _intake);

        await using var db = SqlServerFixture.CreateAppContext();
        var deleteCase = Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM dbo.Cases WHERE Id = {caseId}"));
        var rewriteHistory = Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.CaseEvents SET Summary = N'changed' WHERE CaseId = {caseId}"));

        Assert.That(deleteCase!.Number, Is.EqualTo(229), "permission denied");
        Assert.That(rewriteHistory!.Number, Is.EqualTo(229), "permission denied");
    }

    /// <summary>
    /// Not a control: this pins a known gap (D-013). The app login may update case
    /// and account rows directly, and such an update writes no audit record. If the
    /// grants change, in either direction, this test fails and D-013 must be updated.
    /// </summary>
    [Test]
    [Category("REQ-26")]
    public async Task Known_gap_the_app_login_can_update_case_and_account_rows_without_an_audit_record()
    {
        var caseId = await OpenCaseAsync(_public, _intake);
        var reference = (await LoadCaseAsync(caseId)).ReferenceNumber;
        int auditBefore;
        await using (var admin = SqlServerFixture.CreateAdminContext())
        {
            auditBefore = await admin.AuditRecords.CountAsync(a => a.SubjectId == reference);
        }

        await using var db = SqlServerFixture.CreateAppContext();
        var casesUpdated = await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE dbo.Cases SET Category = Category WHERE Id = {caseId}");
        var complaintsUpdated = await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE dbo.Complaints SET SubjectName = SubjectName WHERE Id = (SELECT ComplaintId FROM dbo.Cases WHERE Id = {caseId})");
        var usersUpdated = await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE dbo.AspNetUsers SET DisplayName = DisplayName WHERE Id = {_supervisorAccount.Id}");

        Assert.That((casesUpdated, complaintsUpdated, usersUpdated), Is.EqualTo((1, 1, 1)), "the grant still allows it");
        await using var check = SqlServerFixture.CreateAdminContext();
        Assert.That(await check.AuditRecords.CountAsync(a => a.SubjectId == reference), Is.EqualTo(auditBefore),
            "and nothing was audited");
    }
}
