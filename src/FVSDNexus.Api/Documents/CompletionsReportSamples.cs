using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Documents;

// Synthetic split-grade class, including a grade large enough to span pages.
internal static class CompletionsReportSamples
{
    internal static CompletionsReportDataset Create(int count = 84)
    {
        var source = ScreenerReportSamples.Create();
        var students = Enumerable.Range(1, count).Select(index => source.Students[0] with {
            Id = Guid.NewGuid(), Name = index == 2 ? "Example Montgomery-Worthington van der Westhuizen-MacDonald, Alexandria Catherine" : $"Example Student, {index:000}",
            ObfuscatedName = $"Learner {index:000}", Grade = index <= 65 ? "Grade 2" : "Grade 3", GradeValue = index <= 65 ? 2 : 3,
        }).ToArray();
        string[] names = ["TOSREC", "TOSWRF", "TOWRE", "CTOPP", "LeNS", "ADLOF", "NLM", "CELF-P", "WRAT-5", "PNSA"];
        var assessments = names.Select(name => new CompletionsReportAssessment(name, name, name is "WRAT-5" or "PNSA" ? "Numeracy" : "Literacy")).ToArray();
        var periods = new[] { "Fall", "Winter", "Spring" }.Select((label, period) => new CompletionsReportPeriod(period + 1, label,
            students.Reverse().Select((student, index) => new CompletionsReportRow(student.Id, student.Name, student.ObfuscatedName, student.GradeValue!.Value, student.Grade!,
                names.Select((name, column) => new CompletionsReportCell(name, (index + column) % 3 == 0 ? "not-applicable" : (index + column) % 3 == 1 ? "submitted" : "not-submitted")).ToArray())).ToArray())).ToArray();
        return new(source.SchoolYear, source.Section with { StudentCount = count }, students, assessments, periods, false);
    }
}
