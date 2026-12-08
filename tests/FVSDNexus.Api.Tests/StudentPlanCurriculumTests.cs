using System.Text.Json;
using FVSDNexus.Api.Dataverse;
namespace FVSDNexus.Api.Tests;
public sealed class StudentPlanCurriculumTests
{
    [Theory]
    [InlineData("questions", "fvsd_organizingidea")]
    [InlineData("outcomes", "fvsd_guidingquestion")]
    [InlineData("knowledge", "fvsd_learningoutcome")]
    public void Hierarchy_uses_the_verified_parent_lookups(string level, string lookup)
    {
        Assert.Equal(lookup, DataverseAssessmentWorkspaceClient.CurriculumLevel(level).Parent);
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.CurriculumLevel("arbitrary-table"));
    }
    [Fact]
    public void Guiding_questions_filter_through_organizing_idea_curriculum_and_grade_without_an_idea_selection()
    {
        var curriculum = Guid.NewGuid();
        var filter = DataverseAssessmentWorkspaceClient.CurriculumFilter("questions", null, curriculum, 0);
        Assert.Contains($"fvsd_organizingidea/_fvsd_curriculum_value eq {curriculum:D}", filter);
        Assert.Contains("fvsd_organizingidea/fvsd_grade eq 0", filter);
        Assert.Contains("fvsd_organizingidea/statecode eq 0", filter);
        Assert.Contains("fvsd_organizingidea/fvsd_grade eq 5", DataverseAssessmentWorkspaceClient.CurriculumFilter("questions", null, curriculum, 5));
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.CurriculumFilter("questions", null, curriculum, null));
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.CurriculumFilter("questions", null, null, 0));
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.CurriculumFilter("outcomes", null, curriculum, 0));
    }
    [Fact]
    public void Guiding_question_groups_use_the_organizing_idea_title()
    {
        using var document = JsonDocument.Parse("""{"value":[{"id":"11111111-1111-1111-1111-111111111111","fvsd_organizingidea":{"fvsd_title":"Text forms and structures"}}]}""");
        Assert.Equal("Text forms and structures", Assert.Single(DataverseAssessmentWorkspaceClient.ParseCurriculum(document.RootElement,"id")).OrganizingIdeaTitle);
    }
    [Fact]
    public void Assignments_use_distinct_pipe_separated_ids_and_explicit_empty_clears()
    {
        var one = Guid.NewGuid(); var two = Guid.NewGuid();
        Assert.Equal($"{one:D}|{two:D}", DataverseAssessmentWorkspaceClient.SerializeOutcomeIds([one,two,one]));
        Assert.Equal([one,two], DataverseAssessmentWorkspaceClient.ReadOutcomeIds($" {one:D} | {two:D}|{one:D}"));
        Assert.Null(DataverseAssessmentWorkspaceClient.SerializeOutcomeIds([]));
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.SerializeOutcomeIds([Guid.Empty]));
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.SerializeOutcomeIds(Enumerable.Range(0,110).Select(_=>Guid.NewGuid()).ToArray()));
        var payload = DataverseAssessmentWorkspaceClient.GoalPayload(new("Goal", null, null));
        Assert.DoesNotContain("fvsd_learningoutcomes",payload.Keys);
    }
    [Fact]
    public void Numeric_text_order_and_grade_zero_are_preserved()
    {
        using var rows = JsonDocument.Parse("""{"value":[{"id":"11111111-1111-1111-1111-111111111111","fvsd_sortorder":"10"},{"id":"22222222-2222-2222-2222-222222222222","fvsd_sortorder":"2","fvsd_grade":0,"fvsd_grade@OData.Community.Display.V1.FormattedValue":"Kindergarten"}]}""");
        var result = DataverseAssessmentWorkspaceClient.ParseCurriculum(rows.RootElement,"id");
        Assert.Equal(2,result[0].SortOrder);
        Assert.Equal(0,result[0].Grade);
        Assert.Equal("Kindergarten",result[0].GradeLabel);
    }
    [Theory]
    [InlineData(0, "Kindergarten")]
    [InlineData(1, "Grade 1")]
    [InlineData(6, "Grade 6")]
    public void Outcome_grade_comes_from_its_organizing_idea(int grade, string label)
    {
        using var rows = JsonDocument.Parse($$$$"""{"value":[{"id":"11111111-1111-1111-1111-111111111111","fvsd_guidingquestion":{"fvsd_organizingidea":{"fvsd_grade":{{{{grade}}}},"fvsd_grade@OData.Community.Display.V1.FormattedValue":"{{{{label}}}}"}}}]}""");
        var item = Assert.Single(DataverseAssessmentWorkspaceClient.ParseCurriculum(rows.RootElement, "id"));
        Assert.Equal(grade, item.Grade);
        Assert.Equal(label, item.GradeLabel);
    }
    [Fact]
    public void Outcome_with_missing_parent_has_no_invented_grade()
    {
        using var rows = JsonDocument.Parse("""{"value":[{"id":"11111111-1111-1111-1111-111111111111","fvsd_guidingquestion":null}]}""");
        var item = Assert.Single(DataverseAssessmentWorkspaceClient.ParseCurriculum(rows.RootElement, "id"));
        Assert.Null(item.Grade);
        Assert.Null(item.GradeLabel);
    }

}
