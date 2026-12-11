using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Documents;

internal static class StudentPlanCommentsPrintSamples
{
    internal static readonly Guid EmpowerId = Guid.Parse("99000000-0000-0000-0000-000000000001");
    internal static readonly Guid ScreenersId = Guid.Parse("99000000-0000-0000-0000-000000000002");
    internal static readonly Guid StrengthsId = Guid.Parse("99000000-0000-0000-0000-000000000003");
    internal static readonly Guid CommentsId = Guid.Parse("99000000-0000-0000-0000-000000000004");
    internal static readonly Guid ExcludedId = Guid.Parse("99000000-0000-0000-0000-000000000005");
    internal static StudentPlanModuleState Module(Guid id, string name, int order) => new(id, name, "General", "",
        name == StudentPlanCommentsPrintBlock.ModuleName ? "Teacher comments and next steps supporting the student's continuing learning." : "",
        order, true, true, false, false, true, null);
    internal static StudentPlanModuleState[] Modules => [Module(EmpowerId, "Empower Reading", 1), Module(ScreenersId, "Screener Results", 2),
        Module(StrengthsId, "Strengths", 3), Module(CommentsId, StudentPlanCommentsPrintBlock.ModuleName, 4), Module(ExcludedId, "Unprinted Section", 5)];

    internal static StudentPlanTeacherCommentsResponse Create(string variant = "normal")
    {
        StudentPlanTeacherCommentRecord Entry(int order, Guid? section, string name, string marker, bool include = true) => new(
            Guid.Parse($"99000001-0000-0000-0000-{order:D12}"), section, name,
            $"<p>{marker}: Builds on <strong>familiar strategies</strong> and applies skills in classroom learning.</p>",
            $"<p>OBSERVATION {marker}: Continue offering guided practice and opportunities to share ideas.</p>", include,
            new DateTimeOffset(2026, 11, order, 12, 0, 0, TimeSpan.Zero), "Synthetic Teacher",
            new DateTimeOffset(2026, 11, order, 14, 0, 0, TimeSpan.Zero), null);
        var entries = new[] {
            Entry(1, EmpowerId, "Old Empower label", "EMPOWER OLDER"), Entry(3, EmpowerId, "Empower Reading", "EMPOWER NEWER"),
            Entry(2, ScreenersId, "Screener Results", "SCREENER COMMENT"), Entry(4, null, "", "GENERAL COMMENT"),
            Entry(5, ExcludedId, "Unprinted Section", "UNPRINTED COMMENT"),
            Entry(6, Guid.Parse("99000000-0000-0000-0000-000000000099"), "Unavailable Section", "UNKNOWN COMMENT"),
            Entry(7, null, "", "GENERAL OLDER") with { CreatedOn = null, CommentDate = null, AddedBy = "" },
            Entry(8, EmpowerId, "Empower Reading", "HIDDEN COMMENT", false)
        };
        if (variant == "empty") entries = [];
        if (variant == "all-inline") entries = entries.Where(entry => entry.SectionId == EmpowerId || entry.SectionId == ScreenersId).ToArray();
        if (variant == "general") entries = entries.Where(entry => entry.SectionId is null).ToArray();
        if (variant == "long") entries = [entries[0] with {
            CommentsAndNextSteps = string.Concat(Enumerable.Range(0, 90).Select(i => $"<p>LONG COMMENT {i:000}: Retain the complete observation, evidence and <em>next steps</em> when the text continues over pages.</p>")),
            AdditionalObservations = "<p>" + string.Concat(Enumerable.Range(0, 70).Select(i => $"LONG OBSERVATION {i:000}: Preserve every additional observation and its context. ")) + "</p>"
        }];
        return new(Guid.NewGuid(), "2026 / 2027", entries.Reverse().ToArray());
    }

    internal static Dictionary<Guid, StudentPlanBodyPrintBlock> Parents(bool realEmpower = false)
    {
        StudentPlanBodyPrintBlock Parent(string name, string marker) => new(name, false, (section, layout) => {
            var table = StudentPlanPrintStyles.Table(section, StudentPlanPrintStyles.ContentWidthFor(section));
            var row = table.AddRow();
            StudentPlanPrintStyles.Style(row[0].AddParagraph(marker), layout.BodyFontPoints, true, StudentPlanPrintStyles.Ink);
            return table;
        });
        return new() {
            [EmpowerId] = realEmpower ? new("Empower Reading", false, (section, layout) => StudentPlanLiteracyPrintBlock.Append(section,
                StudentPlanLiteracySamples.Create("Empower Reading"), layout, false, false, "Synthetic Empower reference proof.")) : Parent("Empower Reading", "EMPOWER TABLE END"),
            [ScreenersId] = Parent("Screener Results", "SCREENERS TABLE END"),
            [StrengthsId] = new("Strengths", false, (section, layout) => StudentPlanStrengthsPrintBlock.Append(section,
                StudentPlanStrengthsPrintSamples.Create(), layout, true, ""))
        };
    }
}
