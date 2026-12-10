using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Documents;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.IO;
using System.Text.Json;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanFmcsPrintTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Details_control_initial_values_without_hiding_titles_current_results_or_subsections(bool dual, bool compressed)
    {
        var response = StudentPlanFmcsSamples.Create();
        response = response with { Goals = response.Goals.Select((goal, index) => index == 0
            ? goal with { InitialLevelName = "Initial-only result", CurrentLevelName = "Current-only result" } : goal).ToArray() };
        var document = new Document();
        StudentPlanFmcsPrintBlock.Append(document.AddSection(), response, StudentPlanPrintLayout.For(compressed), dual, false, "");
        var ddl = DdlWriter.WriteToString(document);
        Assert.Equal(dual, ddl.Contains("Initial-only result", StringComparison.Ordinal));
        Assert.Equal(dual, ddl.Contains(new DateTimeOffset(2026, 9, 13, 0, 0, 0, TimeSpan.Zero).ToString("MMM d, yyyy", System.Globalization.CultureInfo.GetCultureInfo("en-CA")), StringComparison.Ordinal));
        Assert.Contains("Current-only result", ddl);
        Assert.Contains(new DateTimeOffset(2026, 11, 20, 0, 0, 0, TimeSpan.Zero).ToString("MMM d, yyyy", System.Globalization.CultureInfo.GetCultureInfo("en-CA")), ddl);
        Assert.DoesNotContain("INTERNAL-", ddl);
        Assert.DoesNotContain("Unsaved reference-only task", ddl);
        Assert.DoesNotContain("Literacy Continuum Progression", ddl);
        // The fifth task and the final task prove that incomplete and subsequent card rows are retained.
        Assert.Contains("Answer why and how questions", ddl);
        Assert.Contains("Reviews writing for meaning", ddl);
        foreach (var group in StudentPlanFmcsPrintBlock.Groups(response)) Assert.Contains(group.Subsection, ddl);
        Assert.Contains("Vowel teams", ddl); // saved task with no rating still prints
        Assert.DoesNotContain("Rating Levels", ddl);
    }

    [Fact]
    public void Groups_normalize_subheadings_preserve_progression_grades_and_sort_tasks()
    {
        var response = StudentPlanFmcsSamples.Create();
        var goal = response.Goals[0];
        var groups = StudentPlanFmcsPrintBlock.Groups(response with { Goals = [
            goal with { Outcome = "Oral  Language", ProgressionGrade = "Grade 10" },
            goal with { Outcome = "Oral Language", ProgressionGrade = "Grade 2", SortOrder = 4 },
            goal with { Outcome = " Oral Language ", ProgressionGrade = "Grade 2", SortOrder = 1 },
            goal with { Outcome = "Comprehension", ProgressId = null }
        ] });
        Assert.Equal(["Grade 2", "Grade 10"], groups.Select(group => group.Grade));
        Assert.All(groups, group => Assert.Equal("Oral Language", group.Subsection));
        Assert.Equal([1, 4], groups[0].Goals.Select(item => item.SortOrder));
    }

    [Fact]
    public void Parser_preserves_reference_grade_for_print_grouping()
    {
        using var goals = JsonDocument.Parse(JsonSerializer.Serialize(new { value = new[] {
            new Dictionary<string, object> { ["fvsd_ippgoalid"] = Guid.NewGuid(), ["fvsd_name"] = "Readable statement",
                ["fvsd_alias"] = "FMCS-INTERNAL", ["fvsd_subsection@OData.Community.Display.V1.FormattedValue"] = "Oral Language",
                ["fvsd_grade@OData.Community.Display.V1.FormattedValue"] = "Grade 2", ["fvsd_sortorder"] = "01" }
        } }));
        using var progress = JsonDocument.Parse("""{"value": []}""");
        var goal = Assert.Single(DataverseAssessmentWorkspaceClient.ParseStudentPlanFmcsGoals(goals.RootElement, progress.RootElement));
        Assert.Equal("Grade 2", goal.ProgressionGrade);
        Assert.Equal("Readable statement", goal.Name);
        Assert.Equal("FMCS-INTERNAL", goal.Alias);
    }

    [Fact]
    public void Rating_key_follows_module_setting_and_empty_saved_selection_is_explicit()
    {
        var response = StudentPlanFmcsSamples.Create();
        var document = new Document();
        StudentPlanFmcsPrintBlock.Append(document.AddSection(), response, StudentPlanPrintLayout.Full, false, true, "Configured introduction");
        var ddl = DdlWriter.WriteToString(document);
        Assert.Contains("Rating Levels", ddl);
        Assert.Contains("The skill is developing with support", ddl);
        Assert.Contains("Configured introduction", ddl);
        document = new Document();
        StudentPlanFmcsPrintBlock.Append(document.AddSection(), response with { Goals = [] }, StudentPlanPrintLayout.Full, true, true, "");
        Assert.Contains("No saved progression goals", DdlWriter.WriteToString(document));
    }
}
