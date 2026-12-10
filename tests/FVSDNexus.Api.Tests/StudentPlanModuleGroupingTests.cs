using System.Text.Json;
using FVSDNexus.Api.Dataverse;
namespace FVSDNexus.Api.Tests;
public sealed class StudentPlanModuleGroupingTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Compiled_page_break_defaults_are_read_from_the_section_definition(bool pageBreak)
    {
        using var rows = JsonDocument.Parse(JsonSerializer.Serialize(new { value = new[] {
            new { fvsd_ippsectionid = Guid.NewGuid(), fvsd_name = "Strengths", fvsd_compiledpagebreak = pageBreak }
        }}));
        Assert.Equal(pageBreak, Assert.Single(DataverseAssessmentWorkspaceClient.ParseIppSections(rows.RootElement)).CompiledPageBreak);
    }
    [Fact]
    public void Presentation_grouping_is_independent_of_curriculum_availability_rules()
    {
        var curriculumId = Guid.NewGuid();
        using var rows=JsonDocument.Parse($$"""{"value":[{"fvsd_ippsectionid":"{{Guid.NewGuid()}}","fvsd_name":"Empower Reading","_fvsd_curriculum_value":"{{curriculumId}}","fvsd_curriculum":{"fvsd_name":"English Language Arts and Literature"},"fvsd_modulegrouping":2,"fvsd_modulegrouping@OData.Community.Display.V1.FormattedValue":"Literacy","fvsd_canhavegoals":true,"fvsd_canbeinline":true,"fvsd_sortorder":"02-01"}]}""");
        var item=Assert.Single(DataverseAssessmentWorkspaceClient.ParseIppSections(rows.RootElement));
        Assert.Equal("English Language Arts and Literature",item.Group);
        Assert.Equal("Literacy",item.ModuleGrouping);
        Assert.Equal(2,item.ModuleGroupingOrder);
        Assert.True(item.CanHaveGoals);
        Assert.True(item.CanBeInline);
        Assert.Equal("02-01", item.SortOrderKey);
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
        Assert.False(item.CanBeInline);
    }
    [Fact]
    public void Hierarchical_sort_order_is_authoritative_over_module_names_and_group_choice_values()
    {
        using var rows = JsonDocument.Parse(JsonSerializer.Serialize(new { value = new[] {
            new { fvsd_ippsectionid = Guid.NewGuid(), fvsd_name = "A later item", fvsd_sortorder = "01-10", fvsd_modulegrouping = 90 },
            new { fvsd_ippsectionid = Guid.NewGuid(), fvsd_name = "Z first item", fvsd_sortorder = "01-02", fvsd_modulegrouping = 90 },
            new { fvsd_ippsectionid = Guid.NewGuid(), fvsd_name = "A second module", fvsd_sortorder = "02-01", fvsd_modulegrouping = 1 },
            new { fvsd_ippsectionid = Guid.NewGuid(), fvsd_name = "Unknown", fvsd_sortorder = "", fvsd_modulegrouping = 0 }
        } }));
        var items = DataverseAssessmentWorkspaceClient.ParseIppSections(rows.RootElement);
        Assert.Equal(["01-02", "01-10", "02-01", ""], items.Select(item => item.SortOrderKey));
    }

    [Theory]
    [InlineData("01-02", "01-10", -1)]
    [InlineData("01-99", "02-01", -1)]
    [InlineData("02-100", "02-9", 1)]
    [InlineData("10", "2", 1)]
    [InlineData("01-02", "1-2", 0)]
    [InlineData("bad", "01-01", 1)]
    [InlineData(null, "01-01", 1)]
    public void Sort_comparison_supports_hierarchies_legacy_values_and_missing_order(string? left, string? right, int expected)
    {
        Assert.Equal(expected, Math.Sign(StudentPlanModuleOrder.Comparer.Compare(left, right)));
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
