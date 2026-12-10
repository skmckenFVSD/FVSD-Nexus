using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Documents;

// Synthetic renderer fixtures only; no operational student results.
internal static class StudentPlanScreenersSamples
{
    internal static StudentPlanScreenersResponse Create()
    {
        var date = new DateTimeOffset(2026, 9, 16, 0, 0, 0, TimeSpan.Zero);
        StudentPlanScreenerResult Result(string type, int score, string term, string fill, string font) =>
            new(type, "Fall", 1, date, score, term, fill, font);
        return new(Guid.NewGuid(), "2026 / 2027", [
            Result("TOSREC", 71, "Poor", "#F47B20", "#071940"),
            Result("TOWRE", 70, "Poor", "#F47B20", "#071940"),
            Result("TOWRE RW", 55, "Very Poor", "#FF0000", "#FFFFFF"),
            Result("TOWRE NW", 88, "Below Average", "#FFCC00", "#071940"),
            Result("WRAT-5", 95, "Average", "#92D050", "#071940"),
            Result("CTOPP", 110, "Above Average", "#00B050", "#FFFFFF"),
            new("TOSREC", "Winter", 2, date.AddMonths(4), 0, "Recorded zero", "#FF0000", "#FFFFFF"),
            new("WRAT-5", "Spring", 3, date.AddMonths(8), 55, "Stale term", "#FF0000", "#FFFFFF", true),
            Result("PNSA", 1234, "Excluded PNSA result", "#000000", "#FFFFFF"),
            Result("LeNS", 4321, "Excluded LeNS result", "#000000", "#FFFFFF")
        ]);
    }
}
