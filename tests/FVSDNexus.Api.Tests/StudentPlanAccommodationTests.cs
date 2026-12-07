using System.Text.Json;
using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanAccommodationTests
{
    [Fact]
    public void Primary_condition_options_resolve_a_powerschool_code_label_to_the_governed_category()
    {
        StudentPlanCodingCategoryOption[] categories = [new(Guid.NewGuid(), "42", "Severe Emotional / Behavioural Disability"), new(Guid.NewGuid(), "45", "Deafness")];
        Assert.Equal(categories[0], DataverseAssessmentWorkspaceClient.ResolvePrimarySpedCategory("Code 42: Severe Emotional / Behavioural Disability", categories));
        Assert.Equal(categories[1], DataverseAssessmentWorkspaceClient.ResolvePrimarySpedCategory("Deafness", categories));
        Assert.Null(DataverseAssessmentWorkspaceClient.ResolvePrimarySpedCategory("Code 999: Unknown", categories));
    }

    [Fact]
    public void Options_use_guid_identity_and_sort_by_formatted_category_then_name()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var third = Guid.NewGuid();
        using var document = JsonDocument.Parse($$"""
        {"value":[
          {"fvsd_spedaccomodationid":"{{third}}","fvsd_name":"Extra time","fvsd_accommodationcategory":2,"fvsd_accommodationcategory@OData.Community.Display.V1.FormattedValue":"Testing"},
          {"fvsd_spedaccomodationid":"{{second}}","fvsd_name":"Quiet workspace","fvsd_accommodationcategory":"Classroom"},
          {"fvsd_spedaccomodationid":"{{first}}","fvsd_name":"Audio support","fvsd_accommodationcategory":"Classroom"},
          {"fvsd_name":"Missing ID","fvsd_accommodationcategory":"Classroom"}
        ]}
        """);
        var options = DataverseAssessmentWorkspaceClient.ParseAccommodationOptions(document.RootElement, "fvsd_spedaccomodationid");
        Assert.Equal([first, second, third], options.Select(option => option.Id));
        Assert.Equal("Testing", options[2].Category);
    }

    [Fact]
    public void Accommodation_names_are_normalized_validated_and_retained_without_guid_storage()
    {
        StudentPlanAccommodationOption[] options = [new(Guid.NewGuid(), "Audio support", "Classroom")];
        var selected = DataverseAssessmentWorkspaceClient.ValidateAccommodationSelections([" audio support ", "AUDIO SUPPORT", "Older saved name"], ["Older saved name"], options);
        Assert.Equal(["Audio support", "Older saved name"], selected);
        Assert.Empty(DataverseAssessmentWorkspaceClient.ValidateAccommodationSelections([], ["Older saved name"], options));
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.ValidateAccommodationSelections(["Unknown"], [], options));
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.ValidateAccommodationSelections(null, [], options));
    }

    [Fact]
    public void Accommodation_text_uses_the_existing_comma_separated_name_format()
    {
        var names = DataverseAssessmentWorkspaceClient.ParseConditionNames(" Audio support, Quiet workspace, audio support ");
        Assert.Equal(["Audio support", "Quiet workspace"], names);
    }

    [Fact]
    public void Omitted_lookup_is_rejected_so_an_older_form_cannot_accidentally_clear_it()
    {
        var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<StudentPlanCodingCommand>("{}", jsonOptions));
        var clear = JsonSerializer.Deserialize<StudentPlanCodingCommand>("{\"accommodations\":[]}", jsonOptions);
        Assert.NotNull(clear);
        Assert.Empty(clear.Accommodations!);
    }

    [Fact]
    public void Lookup_read_and_options_query_use_guid_and_governed_source_columns()
    {
        Assert.Contains("fvsd_accomodations", DataverseAssessmentWorkspaceClient.BuildStudentPlanCodingQuery(Guid.NewGuid()));
        var query = DataverseAssessmentWorkspaceClient.BuildAccommodationOptionsQuery("actual_entity_set", "actual_id");
        Assert.StartsWith("actual_entity_set?", query);
        Assert.Contains("$select=actual_id,fvsd_name,fvsd_accommodationcategory", query);
        Assert.Contains("$filter=statecode eq 0", query);
        Assert.Contains("$orderby=fvsd_accommodationcategory asc,fvsd_name asc", query);
    }
}
