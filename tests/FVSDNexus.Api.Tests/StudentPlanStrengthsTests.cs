using System.Text.Json;
using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanStrengthsTests
{
    [Fact]
    public void Queries_scope_both_list_and_record_to_the_selected_ipp_and_strengths_subject()
    {
        var plan = Guid.NewGuid(); var strength = Guid.NewGuid();
        var list = Uri.UnescapeDataString(DataverseAssessmentWorkspaceClient.BuildStudentPlanStrengthsQuery(plan));
        var single = Uri.UnescapeDataString(DataverseAssessmentWorkspaceClient.BuildStudentPlanStrengthsQuery(plan, strength));
        foreach (var query in new[] { list, single })
        {
            Assert.Contains($"_regardingobjectid_value eq {plan:D} and subject eq 'Strengths'", query);
            Assert.Contains("$orderby=actualstart asc,createdon asc,activityid asc", query);
            Assert.DoesNotContain("subject eq 'Writing Snapshot'", query);
        }
        Assert.Contains($"activityid eq {strength:D}", single);
    }

    [Theory]
    [InlineData(0, 1, true)]
    [InlineData(3, 4, true)]
    [InlineData(1, 2, false)]
    [InlineData(2, 3, false)]
    [InlineData(0, 4, false)]
    [InlineData(null, null, false)]
    public void Only_open_and_scheduled_activities_are_editable(int? state, int? status, bool editable)
    {
        var record = Record(state, status);
        Assert.Equal(editable, record.Editable);
        if (editable) DataverseAssessmentWorkspaceClient.ValidateStudentPlanStrengthUpdate(record, record.ETag);
        else Assert.Throws<AssessmentWorkspaceAccessException>(() => DataverseAssessmentWorkspaceClient.ValidateStudentPlanStrengthUpdate(record, record.ETag));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("*")]
    [InlineData("W/\"old\"")]
    public void Updates_reject_missing_wildcard_or_stale_versions(string? eTag) =>
        Assert.Throws<AssessmentWorkspaceConflictException>(() => DataverseAssessmentWorkspaceClient.ValidateStudentPlanStrengthUpdate(Record(0, 1), eTag));

    [Fact]
    public void Payload_keeps_the_fixed_subject_and_does_not_modify_hidden_completion_or_activity_state()
    {
        var payload = DataverseAssessmentWorkspaceClient.BuildStudentPlanStrengthPayload(new("  Enjoys drawing.  ", new DateOnly(2026, 12, 9), true));
        Assert.Equal("Strengths", payload["subject"]);
        Assert.Equal("Enjoys drawing.", payload["description"]);
        Assert.Equal("2026-12-09T12:00:00Z", payload["actualstart"]);
        Assert.Equal(true, payload["fvsd_includeinexport"]);
        Assert.Equal(4, payload.Count);
        var optional = DataverseAssessmentWorkspaceClient.BuildStudentPlanStrengthPayload(new(null, null, false));
        Assert.Equal("", optional["description"]);
        Assert.Null(optional["actualstart"]);
        Assert.Equal(false, optional["fvsd_includeinexport"]);
    }

    [Fact]
    public void Export_choice_is_required_and_comments_respect_the_verified_dataverse_limit()
    {
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.BuildStudentPlanStrengthPayload(new("Text", null, null)));
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.BuildStudentPlanStrengthPayload(new(new string('a', 4001), null, true)));
        Assert.Equal(4000, ((string)DataverseAssessmentWorkspaceClient.BuildStudentPlanStrengthPayload(new(new string('a', 4000), null, true))["description"]!).Length);
    }

    [Fact]
    public void Parsing_preserves_comments_author_dates_and_export_exclusions_and_closed_records()
    {
        var id = Guid.NewGuid();
        using var document = JsonDocument.Parse($$"""{"value":[{"activityid":"{{id}}","description":"<p>Enjoys &amp; shares art.</p>","actualstart":"2026-12-09T12:00:00Z","fvsd_includeinexport":false,"createdby":{"fullname":"Teacher"},"statecode":1,"statuscode":2,"@odata.etag":"W/\"42\""},{"description":"No identifier"}]}""");
        var record = Assert.Single(DataverseAssessmentWorkspaceClient.ParseStudentPlanStrengths(document.RootElement));
        Assert.Equal(id, record.Id);
        Assert.Equal("<p>Enjoys &amp; shares art.</p>", record.Description);
        Assert.Equal("Teacher", record.AddedBy);
        Assert.False(record.IncludeInExport);
        Assert.False(record.Editable);
        Assert.Equal("Completed", record.StatusLabel);
        Assert.Equal("W/\"42\"", record.ETag);
        Assert.Equal(DateTimeOffset.Parse("2026-12-09T12:00:00Z"), record.Date);
    }

    private static StudentPlanStrength Record(int? state, int? status) =>
        new(Guid.NewGuid(), "Strength", null, true, "Teacher", null, state, status, "", "W/\"42\"");
}
