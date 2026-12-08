using System.Text.Json;
using FVSDNexus.Api.Dataverse;
namespace FVSDNexus.Api.Tests;
public sealed class StudentPlanObjectiveKnowledgeTests
{
    [Fact]
    public void New_knowledge_must_belong_to_an_outcome_assigned_to_its_goal()
    {
        var outcome=Guid.NewGuid(); var itemId=Guid.NewGuid();
        StudentPlanCurriculumItem[] options=[new(itemId,"Knowledge","","",1,LearningOutcomeId:outcome)];
        DataverseAssessmentWorkspaceClient.ValidateObjectiveKnowledge([itemId],[],[outcome],options);
        Assert.Throws<ArgumentException>(()=>DataverseAssessmentWorkspaceClient.ValidateObjectiveKnowledge([itemId],[],[Guid.NewGuid()],options));
        Assert.Throws<ArgumentException>(()=>DataverseAssessmentWorkspaceClient.ValidateObjectiveKnowledge([Guid.NewGuid()],[],[outcome],options));
        Assert.Throws<ArgumentException>(()=>DataverseAssessmentWorkspaceClient.ValidateObjectiveKnowledge([itemId],[],[outcome],[options[0] with { Active=false }]));
    }
    [Fact]
    public void Existing_references_can_be_retained_or_removed_after_a_goal_outcome_changes()
    {
        var existing=Guid.NewGuid();
        DataverseAssessmentWorkspaceClient.ValidateObjectiveKnowledge([existing],[existing],[],[]);
        DataverseAssessmentWorkspaceClient.ValidateObjectiveKnowledge([],[existing],[],[]);
        Assert.Null(DataverseAssessmentWorkspaceClient.SerializeKnowledgeIds([]));
    }
    [Fact]
    public void Storage_is_pipe_separated_deduplicated_and_limited_to_the_actual_column_size()
    {
        var a=Guid.NewGuid(); var b=Guid.NewGuid();
        Assert.Equal($"{a:D}|{b:D}", DataverseAssessmentWorkspaceClient.SerializeKnowledgeIds([a,b,a]));
        Assert.Throws<ArgumentException>(()=>DataverseAssessmentWorkspaceClient.SerializeKnowledgeIds([Guid.Empty]));
        Assert.Throws<ArgumentException>(()=>DataverseAssessmentWorkspaceClient.SerializeKnowledgeIds(Enumerable.Range(0,110).Select(_=>Guid.NewGuid()).ToArray()));
        var response=new StudentPlanGoalsResponse(Guid.NewGuid(),"version",[],[],[],true);
        Assert.DoesNotContain("fvsd_knowledgeunderstandingandskills",DataverseAssessmentWorkspaceClient.ObjectivePayload(new("Objective",null,[],null,null),response).Keys);
    }
    [Fact]
    public void Knowledge_choices_keep_the_linked_rich_text_fields_together_under_one_id()
    {
        var id=Guid.NewGuid(); var parent=Guid.NewGuid();
        using var rows=JsonDocument.Parse($$"""{"value":[{"id":"{{id}}","_fvsd_learningoutcome_value":"{{parent}}","fvsd_knowledge":"<p>Knowledge text</p>","fvsd_understanding":"<p>Understanding text</p>","fvsd_skillsandprocedures":"<ul><li>Skill text</li></ul>"}]}""");
        var item=Assert.Single(DataverseAssessmentWorkspaceClient.ParseCurriculum(rows.RootElement,"id"));
        Assert.Equal(parent,item.LearningOutcomeId);
        Assert.Equal(id,item.Id);
        Assert.Equal("<p>Knowledge text</p>",item.Knowledge);
        Assert.Equal("<p>Understanding text</p>",item.Understanding);
        Assert.Equal("<ul><li>Skill text</li></ul>",item.SkillsAndProcedures);
        Assert.DoesNotContain("fvsd_category",DataverseAssessmentWorkspaceClient.KnowledgeSelect);
        Assert.DoesNotContain("fvsd_description",DataverseAssessmentWorkspaceClient.KnowledgeSelect);
        Assert.Contains("fvsd_knowledge",DataverseAssessmentWorkspaceClient.KnowledgeSelect);
        Assert.Contains("fvsd_understanding",DataverseAssessmentWorkspaceClient.KnowledgeSelect);
        Assert.Contains("fvsd_skillsandprocedures",DataverseAssessmentWorkspaceClient.KnowledgeSelect);
        Assert.Contains("fvsd_knowledgeunderstandingandskills",DataverseAssessmentWorkspaceClient.ObjectiveQuery(Guid.NewGuid(),true));
    }
    [Fact]
    public void Reading_objective_assignments_preserves_the_original_pipe_separated_text()
    {
        var goal=Guid.NewGuid(); var one=Guid.NewGuid(); var two=Guid.NewGuid(); var text=$"{one:D}|{two:D}";
        using var goals=JsonDocument.Parse($$"""{"value":[{"fvsd_studentippgoalid":"{{goal}}"}]}""");
        using var objectives=JsonDocument.Parse($$"""{"value":[{"fvsd_studentippobjectiveid":"{{Guid.NewGuid()}}","_fvsd_studentippgoal_value":"{{goal}}","fvsd_knowledgeunderstandingandskills":"{{text}}"}]}""");
        var row=Assert.Single(Assert.Single(DataverseAssessmentWorkspaceClient.ParseGoals(goals.RootElement,objectives.RootElement)).Objectives);
        Assert.Equal(text,row.KnowledgeUnderstandingAndSkills);
    }
}
