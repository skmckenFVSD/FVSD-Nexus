using System.Globalization;
using FVSDNexus.Api.Dataverse;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using static FVSDNexus.Api.Documents.StudentPlanPrintStyles;

namespace FVSDNexus.Api.Documents;

internal static class StudentPlanDetailsPrintBlock
{
    public static void Append(Section section, StudentPlanDocumentIdentity identity, StudentPlanDetails details, string descriptionText)
    {
        Heading(section, "Student Details");
        var description = section.AddParagraph(string.IsNullOrWhiteSpace(descriptionText)
            ? "Please review these student details and notify the school if any information is incorrect."
            : descriptionText);
        Style(description, 8, false, Muted);
        description.Format.SpaceAfter = 5;
        StudentDetails(section, identity, details);
    }

    private static void StudentDetails(Section section, StudentPlanDocumentIdentity identity, StudentPlanDetails details)
    {
        var table = Table(section, ContentWidth * .18, ContentWidth * .32, ContentWidth * .18, ContentWidth * .32);
        DetailRow(table, "Student Name", identity.StudentName, "ASN", identity.Asn);
        DetailRow(table, "Student Grade", details.GradeAtPlan, "School", details.SchoolAtPlan);
        DetailRow(table, "School Year", details.SchoolYear, "Course", details.CourseName);
        DetailRow(table, "Teacher", details.TeacherAtPlan, "Principal", details.PrincipalAtPlan);
        SmallHeading(section, "Attendance");
        var attendance = Table(section, ContentWidth / 6, ContentWidth / 6, ContentWidth / 6, ContentWidth / 6, ContentWidth / 6, ContentWidth / 6);
        var values = attendance.AddRow();
        string[] periods = ["Fall", "Winter", "Spring"];
        decimal?[] scores = [details.FallAttendance, details.WinterAttendance, details.SpringAttendance];
        for (var i = 0; i < 3; i++)
        {
            Style(values[i * 2].AddParagraph(periods[i]), 7.5, true, Muted);
            values[i * 2 + 1].AddParagraph(scores[i] is { } score ? score.ToString("0.#", Canadian) + "%" : "Not recorded");
            for (var col = i * 2; col <= i * 2 + 1; col++)
            {
                values[col].Borders.Bottom.Width = .5;
                values[col].Borders.Bottom.Color = Line;
            }
        }
        var updated = section.AddParagraph("Last updated: " + CalendarDate(details.ModifiedOn?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
        Style(updated, 6.5, false, Muted);
        updated.Format.Alignment = ParagraphAlignment.Right;
        updated.Format.SpaceBefore = 3;
        updated.Format.SpaceAfter = 6;
    }

}
