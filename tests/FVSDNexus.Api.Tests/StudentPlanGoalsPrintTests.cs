using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Documents;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.IO;
using MigraDoc.DocumentObjectModel.Tables;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanGoalsPrintTests
{
    private static Document Build(StudentPlanGoalsResponse response, bool compressed, bool goals, bool objectives, bool curriculum)
    {
        StudentPlanBodyPrintBlock[] blocks = [new(StudentPlanGoalsPrintBlock.ModuleName, false,
            (section, layout) => StudentPlanGoalsPrintBlock.Append(section, response, layout, goals, objectives, curriculum, "Saved goal module description"))];
        return StudentPlanPdfCompiler.BuildBuilder(StudentPlanOpeningPageSamples.Create(0), compressed, blocks, out _);
    }

    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(false, true, false, false)]
    [InlineData(false, false, true, false)]
    [InlineData(false, false, false, true)]
    [InlineData(false, true, true, false)]
    [InlineData(false, true, false, true)]
    [InlineData(false, false, true, true)]
    [InlineData(false, true, true, true)]
    [InlineData(true, false, false, false)]
    [InlineData(true, true, false, false)]
    [InlineData(true, false, true, false)]
    [InlineData(true, false, false, true)]
    [InlineData(true, true, true, false)]
    [InlineData(true, true, false, true)]
    [InlineData(true, false, true, true)]
    [InlineData(true, true, true, true)]
    public void Detail_switches_are_independent_and_primary_fields_always_print(bool compressed, bool goalDetails, bool objectiveDetails, bool curriculumDetails)
    {
        var doc = Build(StudentPlanGoalsPrintSamples.Create(), compressed, goalDetails, objectiveDetails, curriculumDetails);
        var ddl = DdlWriter.WriteToString(doc);
        foreach (var text in new[] { "Goal 1 (G03)", "Goal 2 (G01)", "Goal date: June 4, 2027", "LONG TERM EVIDENCE", "OBJECTIVE 1 EVIDENCE", "Last assessment date: November 27, 2026", "1 of 3 objectives completed", "1 of 2 objectives completed", "Section: Empower Reading", "Saved goal module description" })
            Assert.Contains(text, ddl);
        Assert.Equal(goalDetails, ddl.Contains("FAMILY EVIDENCE", StringComparison.Ordinal));
        Assert.Equal(goalDetails, ddl.Contains("Kindergarten: Children explore", StringComparison.Ordinal));
        Assert.Equal(goalDetails, ddl.Contains("Grade 1: Students communicate", StringComparison.Ordinal));
        Assert.Equal(objectiveDetails, ddl.Contains("STRATEGY EVIDENCE", StringComparison.Ordinal));
        Assert.Equal(objectiveDetails, ddl.Contains("Teacher Observation", StringComparison.Ordinal));
        Assert.Equal(objectiveDetails, ddl.Contains("Weekly Testing", StringComparison.Ordinal));
        Assert.Equal(curriculumDetails, ddl.Contains("Messages and organization", StringComparison.Ordinal));
        Assert.Equal(curriculumDetails, ddl.Contains("Ideas and information", StringComparison.Ordinal));
        foreach (var internalName in new[] { "INTERNAL GOAL RECORD", "INTERNAL OBJECTIVE RECORD", "INTERNAL OUTCOME KEY", "INTERNAL KNOWLEDGE KEY" })
            Assert.DoesNotContain(internalName, ddl);
        Assert.True(ddl.IndexOf("Goal 1 (G03)", StringComparison.Ordinal) < ddl.IndexOf("Goal 2 (G01)", StringComparison.Ordinal));
        Assert.True(ddl.IndexOf("OBJECTIVE 1 EVIDENCE", StringComparison.Ordinal) < ddl.IndexOf("OBJECTIVE 2 EVIDENCE", StringComparison.Ordinal));
        var slots = doc.LastSection.Elements.OfType<Table>().Select(table => table.Tag).OfType<StudentPlanGoalProgressSlot>().ToArray();
        Assert.Equal(7, slots.Length);
        Assert.Equal(2m, slots[0].Stage);
        Assert.Equal(2.5m, slots[4].Stage);
        Assert.True(slots[0].Dark);
        Assert.False(slots[1].Dark);
    }

    [Theory]
    [InlineData(null, "Not recorded")]
    [InlineData(0, "Not yet started")]
    [InlineData(1, "Little progress")]
    [InlineData(2, "Some progress")]
    [InlineData(3, "Good progress")]
    [InlineData(4, "Completed")]
    [InlineData(9, "Not recorded")]
    public void Progress_labels_preserve_unknown_and_unstarted_states(int? stage, string label) =>
        Assert.Equal(label, StudentPlanGoalsPrintBlock.StageLabel(stage));

    [Fact]
    public void Progress_rollup_uses_existing_median_excludes_unstarted_and_unrecorded_and_keeps_fractional_marker()
    {
        Assert.Equal("Between some progress and good progress", StudentPlanGoalsPrintBlock.StageLabel(2.5m));
        Assert.Null(StudentPlanGoalsPrintBlock.ObjectiveStage(99));
        Assert.Null(StudentPlanGoalsPrintBlock.ObjectiveStage(null));
        Assert.Equal(0, StudentPlanGoalsPrintBlock.ObjectiveStage(1));
        var sample = StudentPlanGoalsPrintSamples.Create();
        var goal = sample.Goals.First() with {
            Objectives = sample.Goals.First().Objectives.Select(objective => objective with { Progress = 1 }).Concat([
                sample.Goals.First().Objectives.First() with { Progress = 2 }, sample.Goals.First().Objectives.First() with { Progress = 5 },
                sample.Goals.First().Objectives.First() with { Progress = null }, sample.Goals.First().Objectives.First() with { Progress = 99 }
            ]).ToArray()
        };
        Assert.Equal(2.5m, goal.ProgressRollup.MedianStage);
        Assert.Equal(2, goal.ProgressRollup.IncludedObjectives);
        var ddl = DdlWriter.WriteToString(Build(sample with { Goals = [goal] }, true, false, false, false));
        Assert.Contains("1 of 6 objectives completed", ddl);
        Assert.Contains("Between some progress and good progress", ddl);
        Assert.Equal(["#CBD5E1", "#FF0000", "#ED7D31", "#92D050", "#00B050"], StudentPlanGoalsPrintBlock.StageColours);
    }

    [Fact]
    public void Curriculum_columns_retain_original_rich_text_and_repeat_context_headers()
    {
        var doc = Build(StudentPlanGoalsPrintSamples.Create(stress: true), false, true, true, true);
        var tables = doc.LastSection.Elements.OfType<Table>().Where(table => table.Columns.Count == 3
            && table.Rows.Count > 2 && table.Rows[0].HeadingFormat && table.Rows[1].HeadingFormat).ToArray();
        Assert.Equal(3, tables.Length);
        foreach (var table in tables)
        {
            Assert.True(table.Rows[0].HeadingFormat);
            Assert.True(table.Rows[1].HeadingFormat);
            var flow = Assert.IsType<StudentPlanCurriculumColumnFlow>(table.Tag);
            Assert.Contains("KNOWLEDGE 079", flow.Sources[0]);
            Assert.Contains("UNDERSTANDING 069", flow.Sources[1]);
            Assert.Contains("SKILL 089", flow.Sources[2]);
            Assert.Equal(table.Columns[0].Width, table.Columns[2].Width);
        }
        var ddl = DdlWriter.WriteToString(doc);
        foreach (var count in new[] { 0, 79 }) Assert.Contains($"KNOWLEDGE {count:000}", ddl);
        foreach (var count in new[] { 0, 69 }) Assert.Contains($"UNDERSTANDING {count:000}", ddl);
        foreach (var count in new[] { 0, 89 }) Assert.Contains($"SKILL {count:000}", ddl);
        Assert.Contains("Bold = true", ddl);
        Assert.Contains("LONG GOAL 044", ddl);
    }

    [Fact]
    public void Rich_column_lines_preserve_text_and_formatting_without_loading_source_markup()
    {
        var text = string.Concat(Enumerable.Repeat("A complete statement with clear words. ", 100));
        var source = "<p>" + text + "<strong>Bold evidence</strong></p><script>UNSAFE_SCRIPT</script><img src='https://example.invalid/private.png'>";
        var lines = StudentPlanCurriculumRichColumns.Lines(source, 80, runs => runs.Sum(run => run.Text.Length));
        var rendered = string.Join(" ", lines.Select(line => string.Concat(line.Runs.Select(run => run.Text))));
        Assert.Equal((text + "Bold evidence").Trim(), rendered.Trim());
        Assert.All(lines, line => Assert.InRange(line.Runs.Sum(run => run.Text.Length), 1, 80));
        Assert.Contains(lines.SelectMany(line => line.Runs), run => run.Bold && run.Text == "evidence");
        Assert.DoesNotContain("UNSAFE_SCRIPT", rendered);
    }

    [Fact]
    public void Human_titles_replace_numbered_PDF_headings_and_legacy_records_keep_a_fallback()
    {
        var sample = StudentPlanGoalsPrintSamples.Create();
        var goal = sample.Goals[1] with { Title = "Literacy growth", Objectives = [sample.Goals[1].Objectives[0] with { Title = "Read familiar words" }] };
        var ddl = DdlWriter.WriteToString(Build(sample with { Goals = [goal] }, true, true, true, true));
        Assert.Contains("Literacy growth", ddl);
        Assert.Contains("Read familiar words", ddl);
        Assert.DoesNotContain("Goal 1 (G03)", ddl);
        Assert.DoesNotContain("Objective 1 (O03)", ddl);
        Assert.Equal("Goal 1", StudentPlanGoalsPrintBlock.DisplayTitle(" ", "Goal 1"));
    }

    [Fact]
    public void Empty_and_unavailable_data_is_explicit_and_no_progress_is_invented()
    {
        var sample = StudentPlanGoalsPrintSamples.Create();
        Assert.Contains("No goals and objectives have been recorded.", DdlWriter.WriteToString(Build(sample with { Goals = [] }, true, true, false, false)));
        var goal = sample.Goals.First() with { Description = "", Responsibilities = "", GoalDate = null, Objectives = [], AssignedLearningOutcomes = [] };
        var ddl = DdlWriter.WriteToString(Build(sample with { Goals = [goal] }, false, true, true, true));
        Assert.Contains("Goal progress: Not yet started", ddl);
        Assert.Contains("0 of 0 objectives completed", ddl);
        Assert.Contains("No objectives added", ddl);
        Assert.Contains("Goal date: Not recorded", ddl);
        Assert.Contains("Not recorded", ddl);
        var objective = sample.Goals.First().Objectives.First() with {
            Progress = 99, LastAssessmentDate = null, AssessmentProcedures = [999],
            AssignedKnowledge = [new(Guid.NewGuid(), "Unavailable item", "", "", 0, Active: false)]
        };
        ddl = DdlWriter.WriteToString(Build(sample with { Goals = [goal with { Objectives = [objective] }] }, false, true, true, true));
        Assert.Contains("Progress: Not recorded", ddl);
        Assert.Contains("Procedure 999", ddl);
        Assert.Contains("no longer available", ddl);
        Assert.Contains("Last assessment date: Not recorded", ddl);
    }

    [Fact]
    public void New_options_default_off_and_are_scoped_to_an_included_goals_module()
    {
        var access = new DataverseAccessContext(true, Guid.NewGuid(), null, "teacher@example.test", null,
            "Teacher", "Teacher", false, true, false, null, null);
        StudentPlanModuleState Module(string name, int order) => new(Guid.NewGuid(), name, "General", "", "", order,
            true, true, false, false, true, null);
        var details = Module("Student Details", 1);
        var goals = Module(StudentPlanGoalsPrintBlock.ModuleName, 2);
        var plan = new StudentPlanModulesResponse(Guid.NewGuid(), "v1", StudentPlanOpeningPageSamples.Create(0).Details, [details, goals]);
        StudentPlanPdfSource Source(StudentPlanPreviewOptions options) => StudentPlanPdfSource.Create(access, null, false,
            Guid.NewGuid(), Guid.NewGuid(), plan, options);
        var defaults = Source(new(null, null));
        Assert.True(defaults.ShowDetails(goals.Id));
        Assert.False(defaults.GoalObjectiveDetails);
        Assert.False(defaults.GoalCurriculumDetails);
        var enabled = Source(new(null, null, GoalObjectiveDetails: true, GoalCurriculumDetails: true));
        Assert.True(enabled.GoalObjectiveDetails);
        Assert.True(enabled.GoalCurriculumDetails);
        var excluded = Source(new([goals.Id], null, GoalObjectiveDetails: true, GoalCurriculumDetails: true));
        Assert.False(excluded.GoalObjectiveDetails);
        Assert.False(excluded.GoalCurriculumDetails);
        Assert.DoesNotContain(excluded.IncludedModules, module => module.Id == goals.Id);
    }
}
