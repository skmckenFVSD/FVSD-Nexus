using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Documents;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.IO;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanRlnsPrintTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Details_selects_phases_while_all_assigned_tasks_and_readable_titles_remain(bool dual, bool compressed)
    {
        var response = StudentPlanRlnsSamples.Create();
        var document = new Document();
        StudentPlanRlnsPrintBlock.Append(document.AddSection(), response, StudentPlanPrintLayout.For(compressed), dual, false, "");
        var ddl = DdlWriter.WriteToString(document);
        Assert.Equal(dual, ddl.Contains(new DateTimeOffset(2026, 9, 13, 0, 0, 0, TimeSpan.Zero).ToString("MMM d, yyyy", System.Globalization.CultureInfo.GetCultureInfo("en-CA")), StringComparison.Ordinal));
        Assert.Equal(dual, ddl.Contains("Initial and Current", StringComparison.Ordinal));
        Assert.Equal(dual, ddl.Contains("Not Met", StringComparison.Ordinal));
        Assert.Contains(new DateTimeOffset(2026, 11, 20, 0, 0, 0, TimeSpan.Zero).ToString("MMM d, yyyy", System.Globalization.CultureInfo.GetCultureInfo("en-CA")), ddl);
        Assert.Contains("Letter Sound Recognition", ddl);
        Assert.Contains("[2.7]", ddl); // seventh task must not be truncated
        Assert.Contains("[10.30]", ddl); // further rows must all be retained
        Assert.Contains("[2.4]", ddl); // saved task with both phases blank
        Assert.Contains("[2.5]", ddl); // saved initial with no current must remain
        Assert.DoesNotContain("RLNS-L", ddl);
        Assert.DoesNotContain("Unassigned reference-only task", ddl);
        Assert.DoesNotContain("Synthetic reference description", ddl);
        Assert.DoesNotContain("Rating Levels", ddl);
    }

    [Fact]
    public void Lessons_sort_numerically_and_missing_lesson_is_retained_last()
    {
        var response = StudentPlanRlnsSamples.Create();
        var goal = response.Goals[0];
        var groups = StudentPlanRlnsPrintBlock.Lessons(response with { Goals = [
            goal with { Subsection = "Lesson 10" }, goal with { Subsection = "Lesson 2", SortOrder = 4 },
            goal with { Subsection = " Lesson 2 ", SortOrder = 1 }, goal with { Subsection = null },
            goal with { Subsection = "Lesson 1", ProgressId = null }
        ] });
        Assert.Equal(["Lesson 2", "Lesson 10", "Lesson not recorded"], groups.Select(group => group.Name));
        Assert.Equal([1, 4], groups[0].Goals.Select(task => task.SortOrder));
    }

    [Theory]
    [InlineData("RLNS-L10-02", 6, "Task 2")]
    [InlineData(" RLNS-L2-07 ", 1, "Task 7")]
    [InlineData("RLNS-invalid", 7, "Task 7")]
    public void Task_labels_use_alias_suffix_with_per_lesson_position_fallback(string alias, int fallback, string expected) =>
        Assert.Equal(expected, StudentPlanRlnsPrintBlock.TaskLabel(alias, fallback));

    [Fact]
    public void Queries_scope_rlns_to_selected_plan_and_governed_met_not_met_scale()
    {
        DataverseAssessmentWorkspaceClient.ValidateSharedLiteracySection("RLNS Foundations");
        var plan = Guid.NewGuid();
        var goals = Uri.UnescapeDataString(DataverseAssessmentWorkspaceClient.BuildStudentPlanEmpowerGoalsQuery("RLNS Foundations"));
        var progress = Uri.UnescapeDataString(DataverseAssessmentWorkspaceClient.BuildStudentPlanEmpowerProgressQuery(plan, "RLNS Foundations"));
        var levels = Uri.UnescapeDataString(DataverseAssessmentWorkspaceClient.BuildStudentPlanEmpowerLevelsQuery("RLNS Foundations"));
        Assert.Contains("fvsd_name eq 'RLNS Foundations'", goals);
        Assert.Contains("fvsd_subsection", goals);
        Assert.Contains($"_fvsd_studentipp_value eq {plan:D}", progress);
        Assert.Contains("fvsd_name eq 'RLNS Foundations'", progress);
        Assert.Contains("fvsd_name eq 'Met'", levels);
        Assert.Contains("fvsd_name eq 'Not Met'", levels);
        Assert.DoesNotContain("Developing", levels);
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.ValidateSharedLiteracySection("Unsupported section"));
    }

    [Fact]
    public void Key_is_configured_and_row_format_builder_cannot_accidentally_render_rlns()
    {
        var response = StudentPlanRlnsSamples.Create();
        var document = new Document();
        StudentPlanRlnsPrintBlock.Append(document.AddSection(), response, StudentPlanPrintLayout.Full, false, true, "Configured introduction");
        var ddl = DdlWriter.WriteToString(document);
        Assert.Contains("Rating Levels", ddl);
        Assert.Contains("The skill has not yet been demonstrated", ddl);
        Assert.Contains("Configured introduction", ddl);
        Assert.Throws<ArgumentException>(() => StudentPlanLiteracyPrintBlock.Append(new Document().AddSection(), response,
            StudentPlanPrintLayout.Full, true, false, ""));
        document = new Document();
        StudentPlanRlnsPrintBlock.Append(document.AddSection(), response with { Goals = [] }, StudentPlanPrintLayout.Full, false, false, "");
        Assert.Contains("No saved progression goals", DdlWriter.WriteToString(document));
    }
}
