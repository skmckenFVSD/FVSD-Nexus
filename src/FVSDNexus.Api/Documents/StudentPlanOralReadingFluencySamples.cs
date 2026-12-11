using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Documents;

// Synthetic local layout proofs only; no Dataverse reads or student records.
internal static class StudentPlanOralReadingFluencySamples
{
    internal const string Description = "This score counts how many words your child reads correctly in one minute from a grade-level passage, which helps us see how smoothly and accurately they read and track their progress over time.";

    internal static StudentPlanOralReadingFluencyResponse Reference()
    {
        var sample = Create();
        var template = sample.Results[0];
        return sample with { Results = [
            template with { Id = Guid.NewGuid(), AssessmentDate = new DateTimeOffset(2026, 11, 11, 0, 0, 0, TimeSpan.Zero), LevelOfReading = 5, LevelOfReadingLabel = "Grade 5", WordsPerMinute = 60 },
            template with { Id = Guid.NewGuid(), AssessmentDate = new DateTimeOffset(2026, 9, 15, 0, 0, 0, TimeSpan.Zero), LevelOfReading = 4, LevelOfReadingLabel = "Grade 4", WordsPerMinute = 30 }
        ] };
    }

    internal static StudentPlanOralReadingFluencyResponse Create(bool stress = false)
    {
        StudentPlanOralReadingFluencyResult Result(int day, int? score, int? level = 5, int createdHour = 1) =>
            new(Guid.NewGuid(), "Synthetic assessment", new DateTimeOffset(2026, 9, 1, 0, 0, 0, TimeSpan.Zero).AddDays(day),
                level, level is null ? "—" : $"Grade {level}", score, null,
                new DateTimeOffset(2026, 12, 1, createdHour, 0, 0, TimeSpan.Zero));
        var results = stress ? Enumerable.Range(0, 120).Select(day => Result(day, day, day % 6 + 1)).ToArray()
            : new[] { Result(0, 0, 4), Result(14, 30, 4), Result(35, null), Result(55, 60), Result(55, 70, 5, 2),
                Result(70, 60), Result(80, 45), Result(88, 45, null), Result(90, 50) with { AssessmentDate = null } };
        return new(Guid.NewGuid(), "2026 / 2027", results);
    }
}
