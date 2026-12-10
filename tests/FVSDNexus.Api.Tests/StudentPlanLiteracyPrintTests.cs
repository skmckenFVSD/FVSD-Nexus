using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Documents;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.IO;
using System.Text.Json;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanLiteracyPrintTests
{
    [Theory]
    [InlineData("Empower Reading")]
    [InlineData("SHES Foundations")]
    public void Compressed_reuses_one_module_introduction_and_key_without_losing_any_goal_set(string sectionName)
    {
        var response = StudentPlanLiteracySamples.Create(sectionName);
        foreach (var compressed in new[] { false, true })
        {
            var document = new Document();
            StudentPlanLiteracyPrintBlock.Append(document.AddSection(), response, StudentPlanPrintLayout.For(compressed), true, true, "Shared module introduction");
            var ddl = DdlWriter.WriteToString(document);
            Assert.Equal(compressed ? 1 : 2, System.Text.RegularExpressions.Regex.Matches(ddl, "Shared module introduction").Count);
            Assert.Equal(sectionName == "Empower Reading" || compressed ? 1 : 2, System.Text.RegularExpressions.Regex.Matches(ddl, "Rating Levels").Count);
            if (sectionName == "Empower Reading")
                Assert.True(ddl.IndexOf("Rating Levels", StringComparison.Ordinal) < ddl.IndexOf("Decoding and Spelling", StringComparison.Ordinal));
            foreach (var goal in response.Goals.Where(goal => goal.ProgressId.HasValue)) Assert.Contains(goal.Name, ddl);
        }
    }

    [Fact]
    public void Compressed_removes_extra_description_whitespace_without_rewriting_or_dropping_words()
    {
        var response = StudentPlanLiteracySamples.Create("Empower Reading");
        response = response with { Goals = [response.Goals[0] with { Description = "First line\n\nSecond    line" }] };
        var document = new Document();
        StudentPlanLiteracyPrintBlock.Append(document.AddSection(), response, StudentPlanPrintLayout.Compressed, true, false, "");
        Assert.Contains("First line Second line", DdlWriter.WriteToString(document));
        Assert.Equal("First line\n\nSecond    line", response.Goals[0].Description);
    }

    [Theory]
    [InlineData("Empower Reading", false)]
    [InlineData("Empower Reading", true)]
    [InlineData("SHES Foundations", false)]
    [InlineData("SHES Foundations", true)]
    public void Current_only_omits_initial_values_and_dates_but_retains_current_names_descriptions_and_saved_blank_rows(string section, bool compressed)
    {
        var document = new Document();
        StudentPlanLiteracyPrintBlock.Append(document.AddSection(), StudentPlanLiteracySamples.Create(section), StudentPlanPrintLayout.For(compressed), false, true, "");
        var ddl = DdlWriter.WriteToString(document);
        Assert.DoesNotContain("Initial-only rating", ddl);
        Assert.DoesNotContain(new DateTimeOffset(2026, 9, 13, 0, 0, 0, TimeSpan.Zero).ToString("MMM d, yyyy", System.Globalization.CultureInfo.GetCultureInfo("en-CA")), ddl);
        Assert.DoesNotContain("Unassigned reference-only goal", ddl);
        Assert.Contains("Current rating", ddl);
        Assert.Contains(new DateTimeOffset(2026, 11, 20, 0, 0, 0, TimeSpan.Zero).ToString("MMM d, yyyy", System.Globalization.CultureInfo.GetCultureInfo("en-CA")), ddl);
        Assert.Contains("Story Comprehension: Beginner", ddl);
        Assert.DoesNotContain("DEMO-FL", ddl);
        Assert.Contains("Applies sound knowledge", ddl);
    }

    [Fact]
    public void Dual_values_retain_distinct_phase_values_and_dates()
    {
        var document = new Document();
        StudentPlanLiteracyPrintBlock.Append(document.AddSection(), StudentPlanLiteracySamples.Create("Empower Reading"), StudentPlanPrintLayout.Full, true, true, "");
        var ddl = DdlWriter.WriteToString(document);
        Assert.Contains("Initial-only rating", ddl);
        Assert.Contains("Current rating", ddl);
        Assert.Contains(new DateTimeOffset(2026, 9, 13, 0, 0, 0, TimeSpan.Zero).ToString("MMM d, yyyy", System.Globalization.CultureInfo.GetCultureInfo("en-CA")), ddl);
        Assert.Contains(new DateTimeOffset(2026, 11, 20, 0, 0, 0, TimeSpan.Zero).ToString("MMM d, yyyy", System.Globalization.CultureInfo.GetCultureInfo("en-CA")), ddl);
    }

    [Fact]
    public void Level_key_follows_configuration_independently_of_single_or_dual_values()
    {
        var response = StudentPlanLiteracySamples.Create("SHES Foundations");
        var document = new Document();
        StudentPlanLiteracyPrintBlock.Append(document.AddSection(), response, StudentPlanPrintLayout.Full, true, false, "");
        var ddl = DdlWriter.WriteToString(document);
        Assert.DoesNotContain("Rating Levels", ddl);
        Assert.DoesNotContain("Considerable teacher support is needed", ddl);
        Assert.Contains("Initial-only rating", ddl);
    }

    [Fact]
    public void Only_saved_progress_is_grouped_and_foundation_numbers_sort_numerically()
    {
        var response = StudentPlanLiteracySamples.Create("Empower Reading");
        var goal = response.Goals[0];
        var groups = StudentPlanLiteracyPrintBlock.GoalSets(response with { Goals = [
            goal with { FoundationLevel = "Level 10", Division = "Grade 6", Subsection = "Ten" },
            goal with { FoundationLevel = "Level 2", Subsection = "Two" },
            goal with { FoundationLevel = "Level 1", Subsection = "One", ProgressId = null }
        ] });
        Assert.Equal(["Level 2", "Level 10"], groups.Select(group => group.Foundation));
    }

    [Fact]
    public void Progression_grades_are_preserved_and_ordered_without_using_enrolled_grade()
    {
        var response = StudentPlanLiteracySamples.Create("SHES Foundations");
        var goal = response.Goals[0];
        var document = new Document();
        StudentPlanLiteracyPrintBlock.Append(document.AddSection(), response with { Goals = [
            goal with { Name = "Later progression task", ProgressionGrade = "Grade 10" },
            goal with { Name = "Earlier progression task", ProgressionGrade = "Grade 2" }
        ] }, StudentPlanPrintLayout.Full, true, false, "");
        var ddl = DdlWriter.WriteToString(document);
        Assert.True(ddl.IndexOf("Earlier progression task", StringComparison.Ordinal) < ddl.IndexOf("Later progression task", StringComparison.Ordinal));
    }

    [Fact]
    public void Shared_queries_scope_shes_references_and_progress_to_the_correct_section_and_ipp()
    {
        var plan = Guid.NewGuid();
        var goals = Uri.UnescapeDataString(DataverseAssessmentWorkspaceClient.BuildStudentPlanEmpowerGoalsQuery("SHES Foundations"));
        var progress = Uri.UnescapeDataString(DataverseAssessmentWorkspaceClient.BuildStudentPlanEmpowerProgressQuery(plan, "SHES Foundations"));
        Assert.Contains("fvsd_name eq 'SHES Foundations'", goals);
        Assert.Contains("fvsd_grade", goals);
        Assert.Contains($"_fvsd_studentipp_value eq {plan:D}", progress);
        Assert.Contains("fvsd_name eq 'SHES Foundations'", progress);
        Assert.DoesNotContain("Empower Reading", progress);
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.ValidateSharedLiteracySection("FMCS Foundations"));
        DataverseAssessmentWorkspaceClient.ValidateSharedLiteracySection("RLNS Foundations");
    }

    [Fact]
    public void Section_level_key_setting_is_read_from_the_existing_metadata()
    {
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(new { value = new[] {
            new { fvsd_ippsectionid = Guid.NewGuid(), fvsd_name = "Empower Reading", fvsd_showlevelskey = true },
            new { fvsd_ippsectionid = Guid.NewGuid(), fvsd_name = "SHES Foundations", fvsd_showlevelskey = false }
        }}));
        var sections = DataverseAssessmentWorkspaceClient.ParseIppSections(json.RootElement);
        Assert.True(sections.Single(section => section.Name == "Empower Reading").ShowLevelsKey);
        Assert.False(sections.Single(section => section.Name == "SHES Foundations").ShowLevelsKey);
    }

    [Fact]
    public void Ratings_use_exact_saved_fill_and_font_colours()
    {
        var colours = StudentPlanLiteracyPrintBlock.Colours("D2DCE4", "#071940");
        Assert.Equal(Color.Parse("#D2DCE4"), colours.Fill);
        Assert.Equal(Color.Parse("#071940"), colours.Font);
    }
}
