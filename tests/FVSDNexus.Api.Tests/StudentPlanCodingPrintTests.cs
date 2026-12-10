using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Documents;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.IO;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanCodingPrintTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Hiding_details_omits_only_goals_and_preserves_primary_and_additional_conditions_and_accommodations(bool compressed)
    {
        var coding = StudentPlanOpeningPageSamples.Coding();
        var document = new Document();
        StudentPlanCodingPrintBlock.Append(document.AddSection(), coding, StudentPlanPrintLayout.For(compressed), false, "");
        var ddl = DdlWriter.WriteToString(document);
        Assert.Contains("Code 42: Severe Emotional", ddl);
        Assert.Contains("Code 56: Visual Disability", ddl);
        for (var i = 1; i <= 5; i++) Assert.Contains($"Example condition {i}", ddl);
        Assert.DoesNotContain("participation and independence", ddl);
        Assert.Contains("Alternative Keyboard", ddl);
    }

    [Fact]
    public void Details_include_primary_goals_accommodations_and_all_four_additional_groups()
    {
        var document = new Document();
        StudentPlanCodingPrintBlock.Append(document.AddSection(), StudentPlanOpeningPageSamples.Coding(), StudentPlanPrintLayout.Full, true, "");
        var ddl = DdlWriter.WriteToString(document);
        Assert.Contains("Example condition 1", ddl);
        Assert.Contains("participation and independence", ddl);
        Assert.Contains("Alternative Keyboard", ddl);
        for (var i = 1; i <= 4; i++) Assert.Contains($"Additional SPED Coding {i}", ddl);
        Assert.DoesNotContain("<strong>", ddl);
    }

    [Theory]
    [InlineData("Code 45: Deafness", "Code 45: Deafness")]
    [InlineData("Code (45): Deafness", "Code 45: Deafness")]
    [InlineData("Deafness", "Deafness")]
    public void Older_code_prefixes_are_normalized_without_duplicate_labels(string name, string expected)
    {
        var group = new StudentPlanCodingGroup("One", "Additional", null, name, [], null);
        Assert.Equal(expected, StudentPlanCodingPrintBlock.CodingLabel(group, []));
    }

    [Fact]
    public void Rich_text_retains_paragraphs_lists_and_emphasis_without_executable_or_external_content()
    {
        var parsed = StudentPlanRichText.Paragraphs("<p>First &amp; <strong>important</strong>.</p><ul><li>One</li><li><em>Two</em></li></ul><script>bad script</script><img src='https://invalid.test/secret'>");
        Assert.Equal(3, parsed.Count);
        Assert.Contains(parsed[0], run => run.Bold && run.Text == "important");
        Assert.Contains(parsed[2], run => run.Italic && run.Text == "Two");
        var text = string.Concat(parsed.SelectMany(paragraph => paragraph).Select(run => run.Text));
        Assert.Contains("First &", text);
        Assert.DoesNotContain("bad script", text);
        Assert.DoesNotContain("https://", text);
    }

    [Fact]
    public void Plain_text_goals_keep_their_line_breaks()
    {
        var paragraphs = StudentPlanRichText.Paragraphs("First goal\r\nSecond goal\n\nThird goal");
        Assert.Equal(3, paragraphs.Count);
        Assert.Equal("Second goal", Assert.Single(paragraphs[1]).Text);
    }
}
