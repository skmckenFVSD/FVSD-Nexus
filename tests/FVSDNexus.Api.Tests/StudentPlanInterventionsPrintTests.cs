using FVSDNexus.Api.Documents;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.IO;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanInterventionsPrintTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Details_off_removes_only_additional_information_and_preserves_all_main_fields_and_context(bool compressed)
    {
        var document = new Document();
        StudentPlanInterventionsPrintBlock.Append(document.AddSection(), StudentPlanInterventionsSamples.Create(), StudentPlanPrintLayout.For(compressed), false, "");
        var ddl = DdlWriter.WriteToString(document);
        foreach (var value in new[] { "Multidisciplinary Team", "Demo Specialist", "Demo School", "Grade 5", "English Language Arts", "Demo Teacher",
            "December 1, 2026", "November 12, 2026", "Program completed" }) Assert.Contains(value, ddl);
        Assert.DoesNotContain("Additional Information", ddl);
        Assert.DoesNotContain("Coordinate classroom supports", ddl);
        Assert.DoesNotContain("Practise agreed reading", ddl);
    }

    [Fact]
    public void Details_on_prints_plain_text_and_orders_records_by_start_date_newest_first()
    {
        var response = StudentPlanInterventionsSamples.Create();
        var document = new Document();
        StudentPlanInterventionsPrintBlock.Append(document.AddSection(), response, StudentPlanPrintLayout.Full, true, "");
        var ddl = DdlWriter.WriteToString(document);
        Assert.Contains("Coordinate classroom supports", ddl);
        Assert.Contains("Practise agreed reading", ddl);
        Assert.True(ddl.IndexOf("Multidisciplinary Team", StringComparison.Ordinal) < ddl.IndexOf("Empower Decoding", StringComparison.Ordinal));
        Assert.True(ddl.IndexOf("Empower Decoding", StringComparison.Ordinal) < ddl.IndexOf("Earlier Reading Support", StringComparison.Ordinal));
        Assert.Equal(["Literal <goal>text</goal>"], StudentPlanInterventionsPrintBlock.AdditionalParagraphs("Literal <goal>text</goal>"));
    }

    [Fact]
    public void Teacher_is_used_when_interventionist_is_blank_and_duplicate_teacher_context_is_omitted()
    {
        var response = StudentPlanInterventionsSamples.Create();
        var fallback = response.Interventions.Single(item => item.Interventionist is null);
        Assert.Equal("Demo Support Teacher", StudentPlanInterventionsPrintBlock.Interventionist(fallback));
        Assert.DoesNotContain(StudentPlanInterventionsPrintBlock.Metadata(fallback), item => item.Label == "Teacher");
        Assert.Contains(StudentPlanInterventionsPrintBlock.Metadata(response.Interventions[0]), item => item.Label == "Teacher" && item.Value == "Demo Teacher");
        Assert.Equal("Demo Support Teacher", StudentPlanInterventionsPrintBlock.Interventionist(fallback with { Interventionist = "   " }));
    }

    [Fact]
    public void Long_additional_information_is_bounded_into_rows_without_dropping_words()
    {
        var words = Enumerable.Range(0, 1800).Select(i => $"word{i}").ToArray();
        var rows = StudentPlanInterventionsPrintBlock.AdditionalParagraphs(string.Join(" ", words));
        Assert.True(rows.Count > 1);
        Assert.All(rows, row => Assert.InRange(row.Length, 1, 1500));
        Assert.Equal(words, string.Join(" ", rows).Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public void Empty_year_has_a_clear_empty_state()
    {
        var document = new Document();
        StudentPlanInterventionsPrintBlock.Append(document.AddSection(), StudentPlanInterventionsSamples.Create() with { Interventions = [] }, StudentPlanPrintLayout.Full, true, "");
        Assert.Contains("No interventions recorded for this plan year", DdlWriter.WriteToString(document));
    }
}
