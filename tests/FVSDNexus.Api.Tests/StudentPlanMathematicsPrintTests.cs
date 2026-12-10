using FVSDNexus.Api.Documents;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.IO;
using System.Globalization;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanMathematicsPrintTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Details_keep_current_ratings_and_all_saved_tasks_and_grades_while_controlling_initial_values(bool dual, bool compressed)
    {
        var response = StudentPlanMathematicsSamples.Create();
        var section = new Document().AddSection();
        StudentPlanMathematicsProgressionPrintBlock.Append(section, response, StudentPlanPrintLayout.For(compressed), dual, false, "");
        var ddl = DdlWriter.WriteToString(section);
        Assert.Equal(dual, ddl.Contains("Initial-only result", StringComparison.Ordinal));
        Assert.Equal(dual, ddl.Contains(new DateTimeOffset(2026, 9, 13, 0, 0, 0, TimeSpan.Zero).ToString("MMM d, yyyy", CultureInfo.GetCultureInfo("en-CA")), StringComparison.Ordinal));
        Assert.Contains("Current result", ddl);
        Assert.Contains("Nov 20, 2026", ddl);
        Assert.Contains("Kindergarten: Quantity to 10", ddl);
        Assert.Contains("Grade 1: Quantity to 100", ddl);
        Assert.Contains("Kindergarten: Composing Quantities within 10", ddl);
        Assert.DoesNotContain("INTERNAL-MATH", ddl);
        Assert.DoesNotContain("Unassigned reference-only task", ddl);
        Assert.DoesNotContain("Rating Levels", ddl);
        foreach (var goal in response.Goals.Where(goal => goal.ProgressId.HasValue)) Assert.Contains(goal.Name, ddl);
        Assert.Equal(compressed ? 0 : 2, section.Elements.OfType<PageBreak>().Count());
    }

    [Fact]
    public void Outcome_and_progression_grade_order_are_numeric_and_independent_of_enrolled_grade()
    {
        var response = StudentPlanMathematicsSamples.Create();
        var template = response.Goals[0];
        response = response with { Goals = [
            template with { Outcome = "Number Outcome 10", Grade = "Kindergarten" },
            template with { Outcome = "Number Outcome 2", Grade = "Grade 10" },
            template with { Outcome = "Number Outcome 2", Grade = "Grade 2" },
            template with { Outcome = "Number Outcome 2", Grade = "Kindergarten", SortOrder = 1, Description = "Quantity to 10" },
            template with { Outcome = "Number Outcome 1", ProgressId = null }
        ] };
        var groups = StudentPlanMathematicsProgressionPrintBlock.GoalSets(response);
        Assert.Equal(["Number Outcome 2", "Number Outcome 2", "Number Outcome 2", "Number Outcome 10"], groups.Select(group => group.Outcome));
        Assert.Equal(["Kindergarten", "Grade 2", "Grade 10", "Kindergarten"], groups.Select(group => group.Grade));
        Assert.Equal("Quantity to 10", groups[0].GradeDescription);
        Assert.Empty(groups[1].GradeDescription);
    }

    [Fact]
    public void Key_uses_the_Mathematics_scale_and_empty_saved_selection_has_an_explicit_message()
    {
        var response = StudentPlanMathematicsSamples.Create();
        var section = new Document().AddSection();
        StudentPlanMathematicsProgressionPrintBlock.Append(section, response, StudentPlanPrintLayout.Compressed, true, true, "Configured introduction");
        var ddl = DdlWriter.WriteToString(section);
        Assert.Contains("Rating Levels", ddl);
        Assert.Contains("The skill is developing with support", ddl);
        Assert.Contains("Configured introduction", ddl);
        section = new Document().AddSection();
        StudentPlanMathematicsProgressionPrintBlock.Append(section, response with { Goals = [] }, StudentPlanPrintLayout.Full, true, true, "");
        Assert.Contains("No saved progression goals", DdlWriter.WriteToString(section));
    }
}
