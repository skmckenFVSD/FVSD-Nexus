using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Documents;

// Development layout proofs only. These samples never read or write student data.
internal static class StudentPlanWordStudySamples
{
    internal const string Description = "This section reflects the student's current stage of word study development. Word study instruction helps students build spelling knowledge, recognize patterns in words, and understand how words work in reading and writing. Goals and supports are tailored to the student's current stage of development and are designed to strengthen literacy skills while working toward grade-level expectations.";

    internal static StudentPlanWordStudyResponse Create(bool stress = false)
    {
        StudentPlanWordStudyRecord Record(int month, int day, int endDay, string starting, string finishing) =>
            new(Guid.NewGuid(), "Internal sample name", new DateTimeOffset(2026, month, day, 0, 0, 0, TimeSpan.Zero),
                new DateTimeOffset(2026, 11, endDay, 0, 0, 0, TimeSpan.Zero), Guid.NewGuid(), starting,
                "Emergent", "Pre-Kindergarten to Grade 1", Guid.NewGuid(), finishing,
                "Letter Name - Alphabetic", "Kindergarten to Grade 2", null);
        var records = new[] {
            Record(9, 12, 11, "Concept of word in text", "R- and L-influenced CVC words"),
            Record(11, 7, 21, "Beginning sounds", "Preconsonantal nasals")
        };
        if (stress) records = Enumerable.Range(0, 80).Select(i => records[0] with {
            Id = Guid.NewGuid(), TermStartDate = records[0].TermStartDate!.Value.AddDays(i), TermEndDate = null,
            StartingLevelName = $"Saved skill {i:D3}: Recognizing and applying spelling patterns within connected reading and writing activities",
            FinishingLevelName = "Using spelling patterns independently in unfamiliar words and everyday classroom writing",
        }).ToArray();
        return new(Guid.NewGuid(), "2026 / 2027", records);
    }
}
