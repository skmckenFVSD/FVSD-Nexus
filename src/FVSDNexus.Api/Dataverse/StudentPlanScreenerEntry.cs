namespace FVSDNexus.Api.Dataverse;

public sealed partial class DataverseAssessmentWorkspaceClient
{
    internal static string BuildPlanPnsaScreenersQuery(Guid studentId, string schoolYear) =>
        "fvsd_studentpnsaassessments?$select=fvsd_period,fvsd_assessmentdate,fvsd_rawscore,fvsd_standardscore,fvsd_exempt,fvsd_exemptreason,modifiedon&" +
        $"$filter={Uri.EscapeDataString($"statecode eq 0 and _fvsd_student_value eq {studentId:D} and fvsd_schoolyear eq '{EscapeODataString(schoolYear)}'")}&" +
        "$expand=fvsd_descriptiveterm($select=fvsd_name,fvsd_fillhexcode,fvsd_fonthexcode)&$orderby=fvsd_assessmentdate desc,modifiedon desc&$top=50";

    internal static IReadOnlyList<string> PlanScreenerAssessments(IReadOnlyList<StudentPlanScreenerResult> results, string? grade, bool canAddTosrec)
    {
        // Display recorded assessments without inferring a mandatory testing timetable.
        var types = results.Select(result => result.AssessmentType.StartsWith("TOWRE ", StringComparison.Ordinal) ? "TOWRE" : result.AssessmentType).ToHashSet(StringComparer.Ordinal);
        if (canAddTosrec) types.Add("TOSREC");
        if (string.Equals(grade, "Kindergarten", StringComparison.OrdinalIgnoreCase) || GetGradeNumber(grade) is >= 1 and <= 6)
            types.Add("PNSA");
        return types.OrderBy(GetPlanScreenerOrder).ThenBy(type => type, StringComparer.Ordinal).ToArray();
    }

    internal static string? PlanTosrecEntryReason(string planYear, string currentYear, string? grade,
        string sectionGroup, DateTimeOffset? dateOfBirth, string? asn, string? courseNumber)
    {
        if (string.IsNullOrWhiteSpace(currentYear)) return "The current school year could not be confirmed. Reconnect Microsoft services and refresh.";
        if (!string.Equals(planYear, currentYear, StringComparison.Ordinal)) return "Assessment entry is available from the current school year's plan.";
        if (string.IsNullOrWhiteSpace(grade)) return "Record the student's current grade before adding a TOSREC assessment.";
        if (!IsTosrecAvailable(grade, sectionGroup)) return "TOSREC entry is not available for this student's grade and class section group.";
        if (dateOfBirth is null || string.IsNullOrWhiteSpace(asn) || string.IsNullOrWhiteSpace(courseNumber))
            return "The student date of birth, ASN and class course number must be recorded before assessment entry.";
        return null;
    }
}
