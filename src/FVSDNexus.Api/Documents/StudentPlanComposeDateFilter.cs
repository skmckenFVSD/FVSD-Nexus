using System.Text.RegularExpressions;
using FVSDNexus.Api.Dataverse;
using static FVSDNexus.Api.Documents.StudentPlanPrintStyles;

namespace FVSDNexus.Api.Documents;

// Month indexes follow the plan's school year: September = 0, June = 9.
public sealed record StudentPlanComposeMonthFilter(int StartMonth = 0, int EndMonth = 9);

internal sealed record StudentPlanComposeDateRange(DateOnly Start, DateOnly EndExclusive)
{
    internal string Label => Start.ToString("MMMM yyyy", Canadian) + " – " + EndExclusive.AddDays(-1).ToString("MMMM yyyy", Canadian);

    internal static StudentPlanComposeDateRange? Create(string schoolYear, StudentPlanComposeMonthFilter? filter)
    {
        if (filter is null) return null; // Older clients keep their existing unfiltered behaviour.
        if (filter.StartMonth is < 0 or > 9 || filter.EndMonth is < 0 or > 9 || filter.StartMonth > filter.EndMonth)
            throw new ArgumentException("Choose a month range from September to June, with the start before or equal to the end.");
        var match = Regex.Match(schoolYear, @"^\s*(\d{4})\s*[/\-–]\s*(\d{4})\s*$");
        if (!match.Success || !int.TryParse(match.Groups[1].Value, out var firstYear)
            || !int.TryParse(match.Groups[2].Value, out var secondYear) || firstYear is < 1 or > 9998 || secondYear != firstYear + 1)
            throw new ArgumentException("Reload the plan's school year before filtering its document by month.");
        var september = new DateOnly(firstYear, 9, 1);
        return new(september.AddMonths(filter.StartMonth), september.AddMonths(filter.EndMonth + 1));
    }

    // These are recorded calendar dates, matching the dates displayed on the forms.
    internal bool Contains(DateTimeOffset? value) => value is { } date && DateOnly.FromDateTime(date.DateTime) >= Start
        && DateOnly.FromDateTime(date.DateTime) < EndExclusive;

    internal bool Overlaps(DateTimeOffset? termStart, DateTimeOffset? termEnd)
    {
        if (termStart is not { } first) return false;
        var start = DateOnly.FromDateTime(first.DateTime);
        var end = termEnd is { } last ? DateOnly.FromDateTime(last.DateTime) : (DateOnly?)null;
        return start < EndExclusive && (end is null || end >= Start && end >= start);
    }
}

internal static class StudentPlanComposeDateFilter
{
    internal static StudentPlanOralReadingFluencyResponse Apply(StudentPlanOralReadingFluencyResponse response, StudentPlanComposeDateRange? range) =>
        range is null ? response : response with { Results = response.Results.Where(item => range.Contains(item.AssessmentDate)).ToArray() };

    internal static StudentPlanWordStudyResponse Apply(StudentPlanWordStudyResponse response, StudentPlanComposeDateRange? range) =>
        range is null ? response : response with { Records = response.Records.Where(item => range.Overlaps(item.TermStartDate, item.TermEndDate)).ToArray() };

    internal static StudentPlanWritingSnapshotsResponse Apply(StudentPlanWritingSnapshotsResponse response, StudentPlanComposeDateRange? range) =>
        range is null ? response : response with { Snapshots = response.Snapshots.Where(item => range.Contains(item.CommentDate)).ToArray() };

    internal static StudentPlanStrengthsResponse Apply(StudentPlanStrengthsResponse response, StudentPlanComposeDateRange? range) =>
        range is null ? response : response with { Strengths = response.Strengths.Where(item => range.Contains(item.Date)).ToArray() };

    internal static StudentPlanTeacherCommentsResponse Apply(StudentPlanTeacherCommentsResponse response, StudentPlanComposeDateRange? range) =>
        range is null ? response : response with { Comments = response.Comments.Where(item => range.Contains(item.CommentDate)).ToArray() };
}
