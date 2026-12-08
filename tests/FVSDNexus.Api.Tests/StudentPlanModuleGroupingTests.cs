using System.Text.Json;
using FVSDNexus.Api.Dataverse;
namespace FVSDNexus.Api.Tests;
public sealed class StudentPlanModuleGroupingTests
{
    [Fact]
    public void Presentation_grouping_is_independent_of_curriculum_availability_rules()
    {
        var curriculumId = Guid.NewGuid();
        using var rows=JsonDocument.Parse($$"""{"value":[{"fvsd_ippsectionid":"{{Guid.NewGuid()}}","fvsd_name":"Empower Reading","_fvsd_curriculum_value":"{{curriculumId}}","fvsd_curriculum":{"fvsd_name":"English Language Arts and Literature"},"fvsd_modulegrouping":2,"fvsd_modulegrouping@OData.Community.Display.V1.FormattedValue":"Literacy","fvsd_canhavegoals":true}]}""");
        var item=Assert.Single(DataverseAssessmentWorkspaceClient.ParseIppSections(rows.RootElement));
        Assert.Equal("English Language Arts and Literature",item.Group);
        Assert.Equal("Literacy",item.ModuleGrouping);
        Assert.Equal(2,item.ModuleGroupingOrder);
        Assert.True(item.CanHaveGoals);
        Assert.Equal(curriculumId, item.CurriculumId);
        Assert.Equal("English Language Arts and Literature", item.CurriculumName);
    }
    [Fact]
    public void Missing_metadata_is_ungrouped_and_not_implicitly_eligible_for_goals()
    {
        using var rows=JsonDocument.Parse($$"""{"value":[{"fvsd_ippsectionid":"{{Guid.NewGuid()}}","fvsd_name":"Intervention Focus"}]}""");
        var item=Assert.Single(DataverseAssessmentWorkspaceClient.ParseIppSections(rows.RootElement));
        Assert.Null(item.ModuleGrouping);
        Assert.Null(item.ModuleGroupingOrder);
        Assert.False(item.CanHaveGoals);
    }
    [Fact]
    public void Goal_section_choices_require_both_goal_eligibility_and_available_or_retained_module_scope()
    {
        StudentPlanModuleState Module(string name,bool eligible,bool available,bool selected)=>new(Guid.NewGuid(),name,"Old curriculum group","","",1,selected,available,false,false,false,null,"General",1,eligible);
        var allowed=Module("Coding",true,true,false) with { CurriculumId = Guid.NewGuid(), CurriculumName = "Language arts" };
        var retained=Module("Older selected module",true,false,true);
        StudentPlanModuleState[] modules=[allowed,retained,Module("Student Details",false,true,true),Module("Unavailable",true,false,false)];
        var response=new StudentPlanModulesResponse(Guid.NewGuid(),"version",new("2026 / 2027",null,null,null,null,null,null,null,null,null,null,null),modules);
        var choices=DataverseAssessmentWorkspaceClient.GoalSections(response);
        Assert.Equal([allowed.Id,retained.Id],choices.Select(item=>item.Id));
        Assert.Equal(allowed.CurriculumId, choices[0].CurriculumId);
        Assert.Equal(allowed.CurriculumName, choices[0].CurriculumName);
        Assert.Null(choices[1].CurriculumId);
        var payload=new Dictionary<string,object?>();
        Assert.Throws<ArgumentException>(()=>DataverseAssessmentWorkspaceClient.ApplyGoalSection(payload,new("Goal",null,null,modules[2].Id,true),choices,null));
        DataverseAssessmentWorkspaceClient.ApplyGoalSection(payload,new("Goal",null,null,modules[2].Id,true),choices,modules[2].Id);
    }
}
