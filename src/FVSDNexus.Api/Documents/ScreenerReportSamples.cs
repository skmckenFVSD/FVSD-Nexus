using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Documents;

// Synthetic capacity proofs only. No operational student names or assessment data.
internal static class ScreenerReportSamples
{
    internal static readonly string[] LongTeacherNames = ["Alexandria Catherine Montgomery-Worthington",
        "Christopher Alexander van der Westhuizen-MacDonald", "Mary Elizabeth Christina von Hohenlohe-Schillingsfuerst"];

    internal static ScreenerReportDataset Create()
    {
        var section = new AssessmentTeacherSection(Guid.NewGuid(), "01", Guid.NewGuid(), "Example Community School", "Foundations", 5,
            "FND", "Foundations", 1, Guid.NewGuid(), "Example Teacher", 4);
        AssessmentStudent Student(string name, int grade) => new(Guid.NewGuid(), "01", Guid.NewGuid(), name, "Example learner (masked)", null, null,
            null, null, "Grade " + grade, grade, null, null, null, null, null);
        var students = new[] { Student("Example Learner - Eighteen Results", 5), Student("Example Learner - CTOPP Fourteen", 1),
            Student("Example Learner - Combined Thirty Two", 3), Student("Example Learner - Duplicate Period", 4) };
        ScreenerReportAssessment Type(string group, string name, string title, int sort, string? description = null) =>
            new(Guid.NewGuid(), name, group, title, group == "WRAT-5" ? "Mathematics" : "English Language Arts and Literature", sort, description);
        var description = "This assessment provides information about the student's learning and helps teachers plan appropriate support.";
        var types = new[] { Type("TOSREC", "TOSREC", "Comprehension (TOSREC)", 1, description), Type("TOSWRF", "TOSWRF", "Fluency (TOSWRF)", 2, description),
            Type("TOWRE", "TOWRE", "Decoding (TOWRE)", 3, description), Type("TOWRE", "TOWRE RW", "Decoding Real Words (TOWRE RW)", 4, description),
            Type("TOWRE", "TOWRE NW", "Decoding Nonsense Words (TOWRE NW)", 5, description), Type("WRAT-5", "WRAT-5", "Math Computation (WRAT-5)", 6, description),
            Type("CTOPP", "CTOPP", "Processing Abilities (CTOPP)", 8, description), Type("CTOPP", "Ellison (EL)", "Ellison (Sub Test)", 10),
            Type("CTOPP", "Blending Words (BW)", "Blending Words (Sub Test)", 11), Type("CTOPP", "Sound Matching (SM)", "Sound Matching (Sub Test)", 12),
            Type("CTOPP", "Phoneme Isolation (PI)", "Phoneme Isolation (Sub Test)", 13), Type("CTOPP", "Rapid Digit Naming (RD)", "Rapid Digit Naming (Sub Test)", 16),
            Type("CTOPP", "Phonological Awareness (PA)", "Phonological Awareness (Composite)", 21, description) };
        var entries = new List<ScreenerReportEntry>();
        void Add(AssessmentStudent student, IEnumerable<ScreenerReportAssessment> selected, int[] periods)
        {
            foreach (var type in selected)
            foreach (var period in periods)
            {
                var index = entries.Count;
                var fills = new[] { "#FF0000", "#F47B20", "#FFCC00", "#92D050" };
                var terms = new[] { "Very Poor", "Poor", "Below Average", "Average" };
                entries.Add(new(student.Id, Guid.NewGuid(), type.Id, period, index == 0 ? 0 : 70 + index % 35, 20,
                    terms[index % 4], fills[index % 4], index % 4 == 0 ? "#FFFFFF" : "#000000", "Example Teacher " + period,
                    new DateTimeOffset(period == 1 ? 2026 : 2027, period == 1 ? 10 : period == 2 ? 2 : 5, 15, 12, 0, 0, TimeSpan.Zero),
                    section.SchoolName, student.Grade, false));
            }
        }
        Add(students[0], types.Where(type => type.Group != "CTOPP"), [1, 2, 3]);
        Add(students[1], types.Where(type => type.Group == "CTOPP"), [2, 3]);
        Add(students[2], types.Where(type => type.Group != "CTOPP"), [1, 2, 3]);
        Add(students[2], types.Where(type => type.Group == "CTOPP"), [2, 3]);
        Add(students[3], types.Take(1), [1, 1, 2, 3]);
        return new("2026 / 2027", section, students, types, entries, [], false);
    }
}
