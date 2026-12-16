using System.Text.Json;
using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Tests;

public sealed class ConnectivityBesTests
{
    [Theory]
    [InlineData(1, 0, 5, "High Concern")][InlineData(3, 2, 5, "High Concern")]
    [InlineData(1, 3, 5, "Moderate Concern")][InlineData(3, 4, 5, "Moderate Concern")]
    [InlineData(3, 5, 5, "Low Concern")]
    [InlineData(4, 0, 10, "High Concern")][InlineData(12, 4, 10, "High Concern")]
    [InlineData(4, 5, 10, "Moderate Concern")][InlineData(12, 7, 10, "Moderate Concern")]
    [InlineData(4, 8, 10, "Low Concern")][InlineData(12, 10, 10, "Low Concern")]
    public void Scores_and_every_risk_boundary_match_the_supplied_Fabric_SQL(int grade, int yes, int maximum, string concern)
    {
        using var row = Row(grade, Enumerable.Range(1, 12).Select(number => number <= yes ? "YES" : "NO").ToArray());
        var bes = DataverseAssessmentWorkspaceClient.CalculateConnectivityBes(row.RootElement);
        Assert.Equal(yes, bes.Value);
        Assert.Equal(maximum, bes.Maximum);
        Assert.Equal(concern, bes.Risk);
        Assert.Equal(maximum == 5 ? "Grade 1 to 3" : "Grade 4 to 12", bes.QuestionBank);
    }

    [Theory]
    [InlineData("YES", 1)][InlineData(" yes ", 1)][InlineData("YeS", 1)]
    [InlineData(null, 0)][InlineData("", 0)][InlineData("   ", 0)][InlineData("NO", 0)]
    [InlineData("true", 0)][InlineData("1", 0)][InlineData("YES please", 0)][InlineData("\tYES\t", 0)]
    public void Only_yes_after_SQL_space_trimming_and_case_normalization_counts(string? value, int score)
    {
        using var row = Row(1, [value]);
        Assert.Equal(score, DataverseAssessmentWorkspaceClient.CalculateConnectivityBes(row.RootElement).Value);
    }

    [Fact]
    public void Questions_6_to_12_are_excluded_for_primary_and_11_to_12_are_excluded_for_secondary()
    {
        using var primary = Row(3, ["NO", "NO", "NO", "NO", "NO", "YES", "YES", "YES", "YES", "YES", "YES", "YES"]);
        using var secondary = Row(4, ["NO", "NO", "NO", "NO", "NO", "NO", "NO", "NO", "NO", "NO", "YES", "YES"]);
        Assert.Equal(0, DataverseAssessmentWorkspaceClient.CalculateConnectivityBes(primary.RootElement).Value);
        Assert.Equal(0, DataverseAssessmentWorkspaceClient.CalculateConnectivityBes(secondary.RootElement).Value);
    }

    [Theory]
    [InlineData(0, 5)][InlineData(null, 10)][InlineData(13, 10)]
    public void Nonstandard_grades_follow_the_exact_SQL_less_than_or_equal_branch(int? grade, int maximum)
    {
        using var row = Row(grade, []);
        var bes = DataverseAssessmentWorkspaceClient.CalculateConnectivityBes(row.RootElement);
        Assert.Equal(maximum, bes.Maximum);
        Assert.Equal(0, bes.Value);
        Assert.Equal("High Concern", bes.Risk);
    }

    [Fact]
    public void Varchar_100_cast_is_applied_before_space_trimming()
    {
        using var row = Row(1, ["YES" + new string(' ', 97) + "NO"]);
        Assert.Equal(1, DataverseAssessmentWorkspaceClient.CalculateConnectivityBes(row.RootElement).Value);
    }

    private static JsonDocument Row(int? grade, string?[] values)
    {
        var fields = new Dictionary<string, object?> { ["fvsd_gradeatsurvey"] = grade };
        for (var i = 0; i < values.Length; i++) fields[$"fvsd_q{i + 1}value"] = values[i];
        return JsonSerializer.SerializeToDocument(fields);
    }
}
