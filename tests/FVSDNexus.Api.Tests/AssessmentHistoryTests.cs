using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using FVSDNexus.Api.Dataverse;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Identity.Web;

namespace FVSDNexus.Api.Tests;

public sealed class AssessmentHistoryTests
{
    [Theory]
    [InlineData("Literacy", "TOSREC,TOSWRF,TOWRE,CTOPP,LeNS,ADLOF,NLM,CELF-P")]
    [InlineData("Numeracy", "WRAT-5,PNSA")]
    [InlineData(" Mathematics ", "WRAT-5,PNSA")]
    [InlineData("Foundations", "TOSREC,TOSWRF,TOWRE,LeNS,WRAT-5,PNSA")]
    public void History_groups_preserve_the_source_grid_order_and_focus_routing(string focus, string types) =>
        Assert.Equal(types.Split(','), DataverseAssessmentWorkspaceClient.HistoryForFocus(focus).Select(item => item.Type));

    [Theory]
    [InlineData("ADLOF", "Month", "Raw score")]
    [InlineData("NLM", "Form", "Standard score")]
    [InlineData("CTOPP", "Period", "Composite score")]
    [InlineData("LeNS", "Period", "Total performance")]
    [InlineData("PNSA", "Period", "Weighted score")]
    public void History_labels_and_saved_score_mapping_match_the_source(string type, string context, string label)
    {
        var definition = DataverseAssessmentWorkspaceClient.HistoryDefinitions.Single(item => item.Type == type);
        Assert.Equal(context, definition.ContextLabel); Assert.Equal(label, definition.ScoreLabel);
        Assert.Equal("standardScore", definition.ScoreField);
    }

    [Fact]
    public void Queries_scope_all_ten_tables_and_keep_hidden_date_raw_score_and_form_available()
    {
        var student = Guid.NewGuid();
        foreach (var definition in DataverseAssessmentWorkspaceClient.HistoryDefinitions)
        {
            var query = Uri.UnescapeDataString(DataverseAssessmentWorkspaceClient.BuildAssessmentHistoryQuery(definition, student));
            Assert.Contains($"statecode eq 0 and _fvsd_student_value eq {student:D}", query);
            Assert.Contains("fvsd_rawscore,fvsd_standardscore", query);
            Assert.Contains("fvsd_assessmentdate", query); Assert.Contains("$expand=fvsd_descriptiveterm", query);
            Assert.DoesNotContain("$top", query);
            if (definition.Type == "CELF-P") Assert.StartsWith("fvsd_studentcelpassessments?", query);
            if (definition.Type == "NLM") Assert.Contains("fvsd_form", query);
        }
    }

    [Theory]
    [InlineData("TOSREC", 3)] [InlineData("ADLOF", 1)] [InlineData("NLM", 1)]
    public void Parsing_preserves_form_colours_zero_scores_and_the_assessment_specific_order(string type, int firstPeriod)
    {
        var definition = DataverseAssessmentWorkspaceClient.HistoryDefinitions.Single(item => item.Type == type);
        var rows = new[] { Row(definition.IdColumn, 3, "2026-05-12", 0), Row(definition.IdColumn, 1, "2026-01-12", 88) };
        using var document = JsonSerializer.SerializeToDocument(new { value = rows });
        var records = DataverseAssessmentWorkspaceClient.ParseAssessmentHistory(document.RootElement, definition);
        Assert.Equal(firstPeriod, records[0].PeriodSortOrder);
        var zero = Assert.Single(records, record => record.StandardScore == 0);
        Assert.Equal("A", zero.Form); Assert.Equal("#92D050", zero.DescriptiveTermFill?.ToUpperInvariant());
    }

    [Fact]
    public void Exempt_and_missing_classifications_are_distinct()
    {
        var definition = DataverseAssessmentWorkspaceClient.HistoryDefinitions[0];
        var exempt = Row(definition.IdColumn, 1, "2026-09-12", 95);
        exempt["fvsd_exempt"] = true;
        var missing = Row(definition.IdColumn, 2, "2027-01-12", 0);
        missing.Remove("fvsd_descriptiveterm");
        using var document = JsonSerializer.SerializeToDocument(new { value = new[] { exempt, missing } });
        var records = DataverseAssessmentWorkspaceClient.ParseAssessmentHistory(document.RootElement, definition);
        Assert.Equal("Exempt", records.Single(record => record.Exempt).DescriptiveTerm);
        Assert.Equal("#ffffff", records.Single(record => record.Exempt).DescriptiveTermFill);
        Assert.Equal("Unassigned", records.Single(record => !record.Exempt).DescriptiveTerm);
    }

    [Theory]
    [InlineData(false, true)] [InlineData(true, false)]
    public async Task Student_or_school_outside_scope_never_queries_assessment_tables(bool studentAllowed, bool schoolAllowed)
    {
        var handler = new HistoryHandler(studentAllowed, schoolAllowed);
        await Assert.ThrowsAsync<AssessmentWorkspaceAccessException>(() => Client(handler).GetAssessmentHistoryAsync(
            Access(), null, false, handler.Section, handler.Student, "Literacy"));
        Assert.Empty(handler.HistoryRequests);
    }

    [Fact]
    public async Task Authorized_history_follows_every_server_page_and_returns_each_applicable_group()
    {
        var handler = new HistoryHandler(true, true);
        var history = await Client(handler).GetAssessmentHistoryAsync(Access(), null, false, handler.Section, handler.Student, "Literacy");
        Assert.Equal(8, history.Groups.Count);
        Assert.Equal(2, history.Groups.Single(group => group.AssessmentType == "TOSREC").Records.Count);
        Assert.Equal(9, handler.HistoryRequests.Count);
    }

    private static Dictionary<string, object?> Row(string idColumn, int period, string date, int score) => new() {
        [idColumn] = Guid.NewGuid(), ["fvsd_schoolyear"] = "2026 / 2027", ["fvsd_period"] = period,
        ["fvsd_assessmentdate"] = date, ["fvsd_standardscore"] = score, ["fvsd_rawscore"] = 12,
        ["fvsd_form@OData.Community.Display.V1.FormattedValue"] = "A",
        ["fvsd_descriptiveterm"] = new { fvsd_name = "Average", fvsd_fillhexcode = "#92d050", fvsd_fonthexcode = "#000000" }
    };
    private static DataverseAssessmentWorkspaceClient Client(HttpMessageHandler handler) => new(new HttpClient(handler),
        DispatchProxy.Create<ITokenAcquisition, PlanComposerPreferencesTests.TokenProxy>(), Options.Create(new DataverseOptions()),
        NullLogger<DataverseAssessmentWorkspaceClient>.Instance);
    private static DataverseAccessContext Access() => new(true, Guid.NewGuid(), null, "test@example.invalid", null,
        "Executive", "Executive", false, true, false, null, null);

    private sealed class HistoryHandler(bool studentAllowed, bool schoolAllowed) : HttpMessageHandler
    {
        internal readonly Guid Student = Guid.NewGuid(), Section = Guid.NewGuid();
        private readonly Guid school = Guid.NewGuid();
        internal readonly ConcurrentBag<string> HistoryRequests = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            var path = request.RequestUri!.AbsolutePath.Split('/').Last();
            object result = path switch {
                "businessunits" => new { value = new[] { new { businessunitid = school, name = "Example school" } } },
                "fvsd_teachersections" => new { value = new[] { new Dictionary<string, object?> { ["fvsd_teachersectionid"] = Section, ["_fvsd_school_value"] = schoolAllowed ? school : Guid.NewGuid() } } },
                "fvsd_studentsections" => new { value = studentAllowed ? new[] { new { fvsd_studentsectionid = Guid.NewGuid(), fvsd_student = new { fvsd_studentdetailid = Student, fvsd_name = "Example student" } } } : [] },
                _ => History(request)
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(result) });
        }
        private object History(HttpRequestMessage request)
        {
            HistoryRequests.Add(request.RequestUri!.AbsoluteUri);
            if (!request.RequestUri.AbsolutePath.EndsWith("/fvsd_studenttosrecassessments")) return new { value = Array.Empty<object>() };
            if (request.RequestUri.Query.Contains("skiptoken")) return new { value = new[] { Row("fvsd_studenttosrecassessmentid", 1, "2026-09-12", 90) } };
            return new Dictionary<string, object?> { ["value"] = new[] { Row("fvsd_studenttosrecassessmentid", 3, "2027-05-12", 95) },
                ["@odata.nextLink"] = "https://fvsdef.crm3.dynamics.com/api/data/v9.2/fvsd_studenttosrecassessments?$skiptoken=page2" };
        }
    }
}
