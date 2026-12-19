using System.Text.Json;
using Ipm.Domain.Config;
using Ipm.Domain.Projects;
using Ipm.Domain.Work;

namespace Ipm.Domain.UnitTests.Parity;

/// <summary>The domain rules of docs/modules/14-openproject-parity.md (R1, R4–R6, R9, R13, R14, R16, R17).</summary>
public sealed class OpenProjectParityTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 9, 0, 0, TimeSpan.Zero);

    private static JsonElement Json(string raw) => JsonDocument.Parse(raw).RootElement.Clone();

    private static Project NewProject(string code = "ERP") =>
        Project.Create(code, "مشروع", "", Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), [Guid.Empty], Guid.Empty).Value;

    private static ProjectField Select(string key, bool multiple = false, bool required = false) =>
        ProjectField.Create(key, "الأقسام", FieldType.Select, multiple, required, null, 0,
            [new FieldOption("gis", "GIS"), new FieldOption("fs", "Full Stack")], null, null, null, true).Value;

    [Fact]
    public void R1_a_project_cannot_be_its_own_parent_and_null_clears_the_parent()
    {
        var project = NewProject();
        Assert.Equal(ProjectErrors.ParentCycle, project.SetParent(project.Id).Error);

        var parent = Guid.NewGuid();
        Assert.True(project.SetParent(parent).IsSuccess);
        Assert.Equal(parent, project.ParentId);
        Assert.True(project.SetParent(null).IsSuccess);
        Assert.Null(project.ParentId);
    }

    [Fact]
    public void R6_health_keeps_who_and_when_and_refuses_a_long_note()
    {
        var project = NewProject();
        var by = Guid.NewGuid();
        Assert.True(project.SetHealth(ProjectHealth.AtRisk, "  تأخر المورد  ", Now, by).IsSuccess);
        Assert.Equal(ProjectHealth.AtRisk, project.Health);
        Assert.Equal("تأخر المورد", project.HealthNote);
        Assert.Equal(Now, project.HealthUpdatedAt);
        Assert.Equal(by, project.HealthUpdatedBy);

        Assert.Equal(ProjectErrors.HealthInvalid, project.SetHealth(ProjectHealth.OnTrack, new string('x', 4001), Now, by).Error);
        Assert.Equal(ProjectErrors.HealthInvalid, project.SetHealth((ProjectHealth)42, "", Now, by).Error);
        Assert.True(project.SetHealth(null, null, Now, by).IsSuccess);
        Assert.Null(project.Health);
    }

    [Fact]
    public void R5_field_key_must_be_valid_and_multiple_is_only_for_select_and_user()
    {
        Assert.Equal(ProjectFieldErrors.KeyInvalid,
            ProjectField.Create("Bad Key", "x", FieldType.Text, false, false, null, 0, null, null, null, null, true).Error);
        Assert.True(ProjectField.Create("text_field", "x", FieldType.Text, true, false, null, 0, null, null, null, null, true).IsFailure);
        Assert.True(ProjectField.Create("sponsors", "x", FieldType.User, true, false, null, 0, null, null, null, null, true).IsSuccess);
        Assert.True(ProjectField.Create("kind", "x", FieldType.Select, false, false, null, 0, [], null, null, null, true).IsFailure);
        Assert.True(ProjectField.Create("kind", "x", FieldType.Select, false, false, null, 0,
            [new FieldOption("a", "A"), new FieldOption("a", "B")], null, null, null, true).IsFailure);
    }

    [Fact]
    public void R5_key_and_type_never_change()
    {
        var field = Select("department");
        Assert.True(field.EnsureKeyAndTypeUnchanged("DEPARTMENT", FieldType.Select).IsSuccess);
        Assert.Equal(ProjectFieldErrors.KeyOrTypeImmutable, field.EnsureKeyAndTypeUnchanged("dept", null).Error);
        Assert.Equal(ProjectFieldErrors.KeyOrTypeImmutable, field.EnsureKeyAndTypeUnchanged(null, FieldType.Text).Error);
    }

    [Fact]
    public void R4_values_are_checked_against_the_definitions()
    {
        ProjectField[] definitions =
        [
            Select("department", multiple: true),
            Select("kind", required: true),
            ProjectField.Create("target", "التاريخ", FieldType.Date, false, false, null, 0, null, null, null, null, true).Value,
        ];

        var ok = ProjectFieldValues.Normalize(new Dictionary<string, JsonElement>
        {
            ["department"] = Json("""["gis","fs"]"""),
            ["kind"] = Json("\"gis\""),
            ["target"] = Json("\"2026-10-01\""),
            ["empty"] = Json("[]"),
        });
        Assert.False(ok.ContainsKey("empty"));
        Assert.Empty(ProjectFieldValues.Validate(definitions, ok, null));

        var bad = new Dictionary<string, JsonElement>
        {
            ["department"] = Json("""["gis","gis"]"""),
            ["target"] = Json("\"01/10/2026\""),
            ["unknown"] = Json("\"x\""),
        };
        var problems = ProjectFieldValues.Validate(definitions, bad, null).Select(p => p.Path).ToList();
        Assert.Contains("fields.department", problems);
        Assert.Contains("fields.kind", problems);
        Assert.Contains("fields.target", problems);
        Assert.Contains("fields.unknown", problems);

        // A value of a field that no longer exists is kept as it was saved.
        var kept = new Dictionary<string, JsonElement> { ["kind"] = Json("\"fs\""), ["old"] = Json("\"x\"") };
        Assert.Empty(ProjectFieldValues.Validate(definitions, kept, kept));
    }

    [Fact]
    public void R16_version_name_dates_and_status()
    {
        var project = Guid.NewGuid();
        Assert.Equal(ProjectVersionErrors.NameInvalid, ProjectVersion.Create(project, " ", "", null, null, VersionStatus.Open).Error);
        Assert.Equal(ProjectVersionErrors.InvalidDates,
            ProjectVersion.Create(project, "1.0", "", new DateOnly(2026, 2, 1), new DateOnly(2026, 1, 1), VersionStatus.Open).Error);

        var version = ProjectVersion.Create(project, " 1.0.4 ", "", null, null, VersionStatus.Open).Value;
        Assert.Equal("1.0.4", version.Name);
        Assert.True(version.TakesNewItems);
        version.Update("1.0.4", "", null, null, VersionStatus.Locked);
        Assert.False(version.TakesNewItems);
    }

    [Fact]
    public void R13_R14_hours_and_progress()
    {
        var item = WorkItem.Create(Guid.NewGuid(), "ERP", 101, Guid.NewGuid(), Guid.NewGuid(), "t", "", Priority.Medium, null, null, null, [], null).Value;

        Assert.Equal(WorkItemErrors.HoursInvalid, item.SetPlanning(null, null, 4, 6, null).Error);
        Assert.Equal(WorkItemErrors.HoursInvalid, item.SetPlanning(null, null, -1, null, null).Error);
        Assert.Equal(WorkItemErrors.ProgressInvalid, item.SetPlanning(null, null, null, null, 101).Error);

        var accountable = Guid.NewGuid();
        Assert.True(item.SetPlanning(accountable, null, 12.555m, 2, 35).IsSuccess);
        Assert.Equal(12.56m, item.EstimateHours);
        Assert.Equal(accountable, item.AccountableId);
        Assert.Equal(35, item.ProgressPercent);

        item.SetProgressFromStatus(null);
        Assert.Equal(0, item.ProgressPercent);
    }

    [Fact]
    public void R14_status_progress_is_for_work_item_statuses_only()
    {
        var workItem = Status.Create("doing", "قيد التنفيذ", "", "#123456", StatusCategory.Active, StatusScope.WorkItem, 1, true).Value;
        var project = Status.Create("doing", "نشط", "", "#123456", StatusCategory.Active, StatusScope.Project, 1, true).Value;

        Assert.True(workItem.SetProgressPercent(40).IsSuccess);
        Assert.Equal(StatusErrors.ProgressInvalid, workItem.SetProgressPercent(140).Error);
        Assert.Equal(StatusErrors.ProgressInvalid, project.SetProgressPercent(40).Error);
        Assert.True(project.SetProgressPercent(null).IsSuccess);
    }

    [Fact]
    public void R8_R9_attachment_types_and_soft_delete()
    {
        var video = WorkItemAttachment.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "66.mp4", 10, new string('a', 64), "k", null, Guid.NewGuid());
        var doc = WorkItemAttachment.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "a.docx", 10, new string('a', 64), "k2", null, Guid.NewGuid());
        var png = WorkItemAttachment.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "a.png", 10, new string('a', 64), "k3", null, Guid.NewGuid());

        Assert.True(video.IsVideo);
        Assert.Equal("video/mp4", video.ServedContentType);
        Assert.Equal(CommentAttachment.OctetStream, doc.ServedContentType);
        Assert.True(png.IsInlineImage);

        var by = Guid.NewGuid();
        doc.Delete(by, Now);
        doc.Delete(Guid.NewGuid(), Now.AddHours(1));
        Assert.True(doc.IsDeleted);
        Assert.Equal(by, doc.DeletedBy);
        Assert.Equal(Now, doc.DeletedAt);
        Assert.StartsWith("work-items/2026/12/", WorkItemAttachment.StorageKeyFor(Guid.NewGuid(), Now));
    }
}
