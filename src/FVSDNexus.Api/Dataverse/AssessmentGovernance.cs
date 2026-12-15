namespace FVSDNexus.Api.Dataverse;

// Shared by assessment adapters; the operational school year comes from the session.
internal static class AssessmentGovernance
{
    internal static int? Period(DateOnly date) => date.Month switch
    {
        >= 9 and <= 12 => 1,
        >= 1 and <= 3 => 2,
        >= 4 and <= 6 => 3,
        _ => null
    };

    internal static bool SameSchoolYear(string? recordYear, string? currentYear) =>
        !string.IsNullOrWhiteSpace(recordYear) && !string.IsNullOrWhiteSpace(currentYear)
        && string.Equals(recordYear.Replace(" ", ""), currentYear.Replace(" ", ""), StringComparison.Ordinal);

    internal static bool DateInSchoolYear(DateOnly date, string schoolYear)
    {
        var years = schoolYear.Split('/', StringSplitOptions.TrimEntries);
        return years.Length == 2 && int.TryParse(years[0], out var start) && int.TryParse(years[1], out var end)
            && end == start + 1 && (date.Month >= 9 ? date.Year == start : date.Month <= 6 && date.Year == end);
    }
}
