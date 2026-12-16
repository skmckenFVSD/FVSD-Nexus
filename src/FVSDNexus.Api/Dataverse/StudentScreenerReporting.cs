using System.Text.Json;
using System.Text.Json.Serialization;

namespace FVSDNexus.Api.Dataverse;

public sealed record ScreenerReportAssessment(Guid Id, string Name, string Group, string ReportTitle, string Curriculum, int SortOrder, string? Description = null);
public sealed record ScreenerReportOptions(IReadOnlyList<string> SchoolYears, IReadOnlyList<ScreenerReportAssessment> AssessmentTypes);
public sealed record ScreenerReportRequest(Guid SchoolId, string SectionGroup, Guid TeacherSectionId, Guid? StudentId,
    string SchoolYear, IReadOnlyList<int> Periods, IReadOnlyList<int>? Grades, IReadOnlyList<string> AssessmentGroups,
    IReadOnlyList<Guid> AssessmentTypeIds, bool ObfuscateStudents = false);
public sealed record ScreenerReportScope(AssessmentTeacherSection Section, IReadOnlyList<AssessmentStudent> Students,
    ScreenerReportOptions Options, ScreenerReportRequest Request);
public sealed record ScreenerReportStudent(Guid Id, string Name, string? ObfuscatedName, string? Grade, int? GradeValue, int ResultCount);
public sealed record ScreenerReportResults(string SchoolYear, Guid TeacherSectionId, IReadOnlyList<ScreenerReportStudent> Students, IReadOnlyList<string> UnavailableTypes,
    string? ResultToken = null, [property: JsonIgnore] ScreenerReportDataset? Dataset = null);
public sealed record ScreenerReportEntry(Guid StudentId, Guid RecordId, Guid AssessmentTypeId, int Period, int? Score, int? RawScore,
    string DescriptiveTerm, string? Fill, string? Font, string? Teacher, DateTimeOffset? AssessmentDate, string? School, string? Grade, bool Exempt);
public sealed record ScreenerReportDataset(string SchoolYear, AssessmentTeacherSection Section, IReadOnlyList<AssessmentStudent> Students,
    IReadOnlyList<ScreenerReportAssessment> Types, IReadOnlyList<ScreenerReportEntry> Entries, IReadOnlyList<string> UnavailableTypes, bool ObfuscateStudents);

internal sealed record ScreenerReportField(string Score, string Raw, string Term = "fvsd_descriptiveterm");

public sealed partial class DataverseAssessmentWorkspaceClient
{
    internal static readonly string[] ScreenerReportGroups = ["TOSREC", "TOSWRF", "TOWRE", "WRAT-5", "CTOPP"];

    public async Task<ScreenerReportOptions> GetScreenerReportOptionsAsync(DataverseAccessContext accessContext,
        string? developmentRole, bool isDeveloper, CancellationToken cancellationToken = default)
    {
        _ = AssessmentAccessPolicy.Create(accessContext, developmentRole, isDeveloper);
        var allowed = string.Join(" or ", ScreenerReportGroups.Select(group => $"fvsd_assessmentgroup eq '{group}'"));
        using var types = await GetAllJsonAsync("fvsd_assessmenttypedetails?$select=fvsd_assessmenttypedetailid,fvsd_name,fvsd_assessmentgroup,fvsd_reporttitle,fvsd_sortorder,fvsd_description"
            + "&$filter=" + Uri.EscapeDataString($"statecode eq 0 and ({allowed})")
            + "&$expand=fvsd_curriculum($select=fvsd_name)", cancellationToken);
        using var years = await GetAllJsonAsync("fvsd_schoolyears?$select=fvsd_name&$filter=statecode%20eq%200&$orderby=fvsd_name%20desc", cancellationToken);
        return ParseScreenerReportOptions(types.RootElement, years.RootElement);
    }

    internal static ScreenerReportOptions ParseScreenerReportOptions(JsonElement types, JsonElement years)
    {
        var options = new List<ScreenerReportAssessment>();
        foreach (var row in types.GetProperty("value").EnumerateArray())
        {
            var id = ReadGuid(row, "fvsd_assessmenttypedetailid");
            var group = ReadString(row, "fvsd_assessmentgroup")?.Trim();
            var name = ReadString(row, "fvsd_name");
            if (id is null || name is null || !ScreenerReportGroups.Contains(group, StringComparer.OrdinalIgnoreCase)) continue;
            _ = int.TryParse(ReadString(row, "fvsd_sortorder"), out var order);
            options.Add(new(id.Value, name, ScreenerReportGroups.First(value => value.Equals(group, StringComparison.OrdinalIgnoreCase)),
                ReadString(row, "fvsd_reporttitle") ?? name, ReadString(row, "fvsd_curriculum", "fvsd_name") ?? "Curriculum not recorded", order, ReadString(row, "fvsd_description")));
        }
        return new(years.GetProperty("value").EnumerateArray().Select(row => ReadString(row, "fvsd_name"))
            .Where(year => year is not null && ValidReportYear(year)).Cast<string>().Distinct().OrderDescending().ToArray(),
            options.OrderBy(option => option.SortOrder).ThenBy(option => option.Name).ToArray());
    }

    internal static bool ValidReportYear(string? value)
    {
        var parts = (value ?? "").Split('/');
        return parts.Length == 2 && int.TryParse(parts[0].Trim(), out var first) && int.TryParse(parts[1].Trim(), out var last)
            && first is >= 2000 and <= 2100 && last == first + 1;
    }

    internal static void ValidateScreenerReportRequest(ScreenerReportRequest request)
    {
        if (request.SchoolId == Guid.Empty || request.TeacherSectionId == Guid.Empty || request.StudentId == Guid.Empty)
            throw new ArgumentException("Choose one teacher section or a student within that section before generating a report.");
        if (string.IsNullOrWhiteSpace(request.SectionGroup) || !ValidReportYear(request.SchoolYear))
            throw new ArgumentException("Choose a section group and a valid school year.");
        if (request.Periods is null || request.Periods.Count is < 1 or > 3 || request.Periods.Any(period => period is < 1 or > 3))
            throw new ArgumentException("Choose Fall, Winter or Spring for the report.");
        if (request.Grades is not null && (request.Grades.Count is < 1 or > 15 || request.Grades.Any(grade => grade is < 0 or > 14)))
            throw new ArgumentException("Choose at least one valid grade at assessment, or All grades.");
        if (request.AssessmentGroups is null || request.AssessmentGroups.Count is < 1 or > 5
            || request.AssessmentGroups.Any(group => !ScreenerReportGroups.Contains(group, StringComparer.OrdinalIgnoreCase)))
            throw new ArgumentException("Choose TOSREC, TOSWRF, TOWRE, WRAT-5 or CTOPP assessment groups.");
        if (request.AssessmentTypeIds is null || request.AssessmentTypeIds.Count is < 1 or > 100 || request.AssessmentTypeIds.Contains(Guid.Empty))
            throw new ArgumentException("Choose at least one assessment type.");
    }

    public async Task<ScreenerReportScope> PrepareScreenerReportAsync(DataverseAccessContext accessContext,
        string? developmentRole, bool isDeveloper, ScreenerReportRequest request, CancellationToken cancellationToken = default)
    {
        // Reject an unbounded request before any roster, reference or assessment query.
        ValidateScreenerReportRequest(request);
        var sections = await GetTeacherSectionsAsync(accessContext, developmentRole, isDeveloper, request.SchoolId, request.SectionGroup, cancellationToken);
        var section = sections.SingleOrDefault(section => section.Id == request.TeacherSectionId)
            ?? throw new AssessmentWorkspaceAccessException("The selected teacher section is outside the permitted report scope.");
        var roster = await GetStudentsAsync(accessContext, developmentRole, isDeveloper, section.Id, cancellationToken);
        if (request.StudentId is not null && !roster.Any(student => student.Id == request.StudentId))
            throw new AssessmentWorkspaceAccessException("The selected student is outside the permitted teacher section.");
        var options = await GetScreenerReportOptionsAsync(accessContext, developmentRole, isDeveloper, cancellationToken);
        if (!options.SchoolYears.Any(year => AssessmentGovernance.SameSchoolYear(year, request.SchoolYear)))
            throw new ArgumentException("Choose a school year from the report options.");
        if (request.AssessmentTypeIds.Any(id => !options.AssessmentTypes.Any(type => type.Id == id
            && request.AssessmentGroups.Contains(type.Group, StringComparer.OrdinalIgnoreCase))))
            throw new ArgumentException("Assessment types must belong to the selected assessment groups.");
        return new(section, roster.Where(student => request.StudentId is null || student.Id == request.StudentId)
            .DistinctBy(student => student.Id).ToArray(), options, request);
    }

    // Verified saved columns, not inferred from a reference label. Remaining CTOPP
    // definitions stay selectable and are reported explicitly as not connected.
    internal static ScreenerReportField? ReportField(ScreenerReportAssessment type) => type.Group switch
    {
        "TOSREC" or "TOSWRF" or "WRAT-5" => new("fvsd_standardscore", "fvsd_rawscore"),
        "TOWRE" when type.Name == "TOWRE RW" => new("fvsd_rwstandardscore", "fvsd_rwrawscore", "fvsd_rwdescriptiveterm"),
        "TOWRE" when type.Name == "TOWRE NW" => new("fvsd_nwstandardscore", "fvsd_nwrawscore", "fvsd_nwdescriptiveterm"),
        "TOWRE" when type.Name == "TOWRE" => new("fvsd_standardscore", "fvsd_rawscore"),
        "CTOPP" when type.Name == "CTOPP" => new("fvsd_standardscore", "fvsd_rawscore"),
        "CTOPP" when type.Name.EndsWith("(PA)") => new("fvsd_pacs", "fvsd_pars", "fvsd_padt"),
        "CTOPP" when type.Name.EndsWith("(EL)") => new("fvsd_elss", "fvsd_elrs", "fvsd_eldt"),
        "CTOPP" when type.Name.EndsWith("(BW)") => new("fvsd_bwss", "fvsd_bwrs", "fvsd_bwdt"),
        "CTOPP" when type.Name.EndsWith("(SM)") => new("fvsd_smss", "fvsd_smrs", "fvsd_smdt"),
        "CTOPP" when type.Name.EndsWith("(PI)") => new("fvsd_piss", "fvsd_pirs", "fvsd_pidt"),
        "CTOPP" when type.Name.EndsWith("(RD)") => new("fvsd_rdss", "fvsd_rdrs", "fvsd_rddt"),
        _ => null
    };

    internal static string BuildReportResultQuery(string group, IReadOnlyList<Guid> studentIds, ScreenerReportRequest request,
        IReadOnlyList<ScreenerReportAssessment> types)
    {
        if (studentIds.Count is < 1 or > 40) throw new ArgumentException("Report result reads require a bounded student batch.");
        var definition = HistoryDefinitions.Single(definition => definition.Type == group);
        var fields = types.Select(ReportField).Where(field => field is not null).Cast<ScreenerReportField>().ToArray();
        var columns = new[] { definition.IdColumn, "_fvsd_student_value", "fvsd_schoolyear", "fvsd_period", "fvsd_exempt", "fvsd_teacheratassessment", "fvsd_assessmentdate", "fvsd_schoolatassessment", "fvsd_gradeatassessment" }
            .Concat(fields.SelectMany(field => new[] { field.Score, field.Raw })).Distinct();
        var canonicalYear = string.Join(" / ", request.SchoolYear.Split('/').Select(part => part.Trim()));
        var compactYear = canonicalYear.Replace(" ", "");
        var filter = "statecode eq 0 and (" + string.Join(" or ", studentIds.Select(id => $"_fvsd_student_value eq {id:D}")) + ")"
            + $" and (fvsd_schoolyear eq '{EscapeODataString(canonicalYear)}' or fvsd_schoolyear eq '{EscapeODataString(compactYear)}')"
            + " and (" + string.Join(" or ", request.Periods.Distinct().Select(period => $"fvsd_period eq {period}")) + ")";
        return definition.EntitySet + "?$select=" + string.Join(',', columns) + "&$filter=" + Uri.EscapeDataString(filter)
            + "&$expand=" + string.Join(',', fields.Select(field => field.Term).Distinct().Select(term => term + "($select=fvsd_name,fvsd_fillhexcode,fvsd_fonthexcode)"));
    }

    public async Task<ScreenerReportResults> GetScreenerReportResultsAsync(DataverseAccessContext accessContext,
        string? developmentRole, bool isDeveloper, ScreenerReportRequest request, CancellationToken cancellationToken = default)
    {
        var scope = await PrepareScreenerReportAsync(accessContext, developmentRole, isDeveloper, request, cancellationToken);
        var selected = scope.Options.AssessmentTypes.Where(type => request.AssessmentTypeIds.Contains(type.Id)).ToArray();
        var unavailable = selected.Where(type => ReportField(type) is null).Select(type => type.Name).ToArray();
        var counts = new Dictionary<Guid, int>();
        var entries = new List<ScreenerReportEntry>();
        var permittedIds = scope.Students.Select(student => student.Id).ToHashSet();
        // One read per selected assessment family and 40-student batch, rather
        // than ten history reads per pupil. Cancellation stops the remaining reads.
        foreach (var family in selected.Where(type => ReportField(type) is not null).GroupBy(type => type.Group))
        foreach (var batch in permittedIds.Chunk(40))
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var rows = await GetAllJsonAsync(BuildReportResultQuery(family.Key, batch, request, family.ToArray()), cancellationToken);
            foreach (var row in rows.RootElement.GetProperty("value").EnumerateArray())
            {
                var studentId = ReadGuid(row, "_fvsd_student_value");
                if (studentId is null || !batch.Contains(studentId.Value)
                    || !AssessmentGovernance.SameSchoolYear(ReadString(row, "fvsd_schoolyear"), request.SchoolYear)
                    || !request.Periods.Contains(ReadInteger(row, "fvsd_period") ?? 0)) continue;
                var matches = 0;
                foreach (var type in family)
                {
                    var field = ReportField(type)!;
                    var score = ReadInteger(row, field.Score); var raw = ReadInteger(row, field.Raw); var exempt = ReadBoolean(row, "fvsd_exempt") == true;
                    if (score is null && raw is null && !exempt) continue;
                    matches++;
                    var term = row.TryGetProperty(field.Term, out var value) && value.ValueKind == JsonValueKind.Object ? value : default;
                    entries.Add(new(studentId.Value, ReadGuid(row, HistoryDefinitions.Single(definition => definition.Type == family.Key).IdColumn) ?? Guid.Empty,
                        type.Id, ReadInteger(row, "fvsd_period")!.Value, score, raw,
                        exempt ? "Exempt" : term.ValueKind == JsonValueKind.Object ? ReadString(term, "fvsd_name") ?? "Unassigned" : "Unassigned",
                        exempt ? null : term.ValueKind == JsonValueKind.Object ? NormalizeHexColour(ReadString(term, "fvsd_fillhexcode")) : null,
                        exempt ? null : term.ValueKind == JsonValueKind.Object ? NormalizeHexColour(ReadString(term, "fvsd_fonthexcode")) : null,
                        ReadString(row, "fvsd_teacheratassessment"), ReadDateTimeOffset(row, "fvsd_assessmentdate"),
                        ReadString(row, "fvsd_schoolatassessment"), ReadFormattedString(row, "fvsd_gradeatassessment"), exempt));
                }
                if (matches > 0) counts[studentId.Value] = counts.GetValueOrDefault(studentId.Value) + matches;
            }
        }
        return new(request.SchoolYear, scope.Section.Id, scope.Students.Where(student => counts.ContainsKey(student.Id))
            .Select(student => new ScreenerReportStudent(student.Id, student.Name, student.ObfuscatedName, student.Grade, student.GradeValue, counts[student.Id])).ToArray(), unavailable,
            Dataset: new(request.SchoolYear, scope.Section, scope.Students, scope.Options.AssessmentTypes, entries, unavailable, request.ObfuscateStudents));
    }
}
