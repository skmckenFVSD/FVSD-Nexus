using FVSDNexus.Api.Dataverse;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using static FVSDNexus.Api.Documents.StudentPlanPrintStyles;

namespace FVSDNexus.Api.Documents;

internal sealed record StudentPlanGoalProgressSlot(decimal? Stage, double LeftWidth, double Width,
    double BarTop, bool Dark);

internal static class StudentPlanGoalsPrintBlock
{
    internal const string ModuleName = "Goals and Objectives";
    internal static readonly string[] StageLabels = ["Not yet started", "Little progress", "Some progress", "Good progress", "Completed"];
    internal static readonly string[] StageColours = ["#CBD5E1", "#FF0000", "#ED7D31", "#92D050", "#00B050"];
    private const double ObjectiveIndent = 8;

    internal static Table Append(Section section, StudentPlanGoalsResponse response, StudentPlanPrintLayout layout,
        bool goalDetails, bool objectiveDetails, bool curriculumDetails, string description)
    {
        var first = Heading(section, ModuleName, layout);
        if (!string.IsNullOrWhiteSpace(description)) ModuleDescription(section.AddParagraph(description), layout);
        var goals = response.Goals.OrderBy(goal => goal.SortOrder).ThenBy(goal => goal.AddedOrder).ThenBy(goal => goal.Id).ToArray();
        if (goals.Length == 0) Text(section, "No goals and objectives have been recorded.", layout.BodyFontPoints, Muted);
        foreach (var (goal, goalIndex) in goals.Select((goal, index) => (goal, index)))
        {
            Gap(section, layout.CellPaddingPoints);
            var goalTitle = DisplayTitle(goal.Title, $"Goal {goalIndex + 1}" + Code("G", goal.AddedOrder));
            ProgressHeader(section, goalTitle,
                "Goal date: " + Date(goal.GoalDate), goal.ProgressRollup.MedianStage ?? 0,
                "Goal progress: " + StageLabel(goal.ProgressRollup.MedianStage, "Not yet started"),
                $"{goal.Objectives.Count(objective => objective.Progress == 5)} of {goal.Objectives.Count} objectives completed", layout, dark: true);
            Field(section, "Long-term goal", goal.Description, layout);
            if (!string.IsNullOrWhiteSpace(goal.SectionName))
                Text(section, "Section: " + goal.SectionName, layout.BodyFontPoints - 1, Muted);
            if (goalDetails)
            {
                Field(section, "Parent or Guardian responsibilities or actions", goal.Responsibilities, layout);
                Label(section, "Learning Outcomes", layout);
                var outcomes = goal.AssignedLearningOutcomes ?? [];
                if (outcomes.Count == 0) Text(section, string.IsNullOrWhiteSpace(goal.LearningOutcomes)
                    ? "No Learning Outcomes assigned." : "Assigned Learning Outcomes are unavailable.", layout.BodyFontPoints, Muted);
                foreach (var outcome in outcomes)
                {
                    Text(section, "• " + OutcomeTitle(outcome), layout.BodyFontPoints, Ink);
                    var extra = Plain(outcome.Description);
                    if (!string.IsNullOrWhiteSpace(extra) && extra != Title(outcome)) Text(section, extra, layout.BodyFontPoints - 1, Muted);
                    if (!outcome.Active) Text(section, "Unavailable in the current curriculum catalogue.", layout.BodyFontPoints - 1, Muted);
                }
            }
            var objectives = goal.Objectives.OrderBy(objective => objective.SortOrder).ThenBy(objective => objective.AddedOrder).ThenBy(objective => objective.Id).ToArray();
            if (objectives.Length == 0) Text(section, "No objectives added to this goal.", layout.BodyFontPoints, Muted, ObjectiveIndent);
            foreach (var (objective, index) in objectives.Select((objective, index) => (objective, index)))
            {
                Gap(section, layout.CellPaddingPoints);
                var stage = ObjectiveStage(objective.Progress);
                var objectiveTitle = DisplayTitle(objective.Title, $"Objective {index + 1}" + Code("O", objective.AddedOrder));
                ProgressHeader(section, objectiveTitle,
                    "Last assessment date: " + Date(objective.LastAssessmentDate), stage,
                    "Progress: " + StageLabel(stage), null, layout, dark: false);
                Field(section, "Short-term objective", objective.Description, layout, ObjectiveIndent);
                if (objectiveDetails)
                {
                    Field(section, "Learning Strategies", objective.LearningStrategies, layout, ObjectiveIndent);
                    Label(section, "Assessment Procedures", layout, ObjectiveIndent);
                    if (objective.AssessmentProcedures.Count == 0) Text(section, "Not recorded", layout.BodyFontPoints, Muted, ObjectiveIndent);
                    foreach (var value in objective.AssessmentProcedures)
                        Text(section, "• " + (response.AssessmentOptions.FirstOrDefault(option => option.Value == value)?.Label ?? $"Procedure {value}"),
                            layout.BodyFontPoints, Ink, ObjectiveIndent);
                }
                if (curriculumDetails)
                {
                    Label(section, "Knowledge, Understanding and Skills", layout, ObjectiveIndent);
                    var items = objective.AssignedKnowledge ?? [];
                    if (items.Count == 0) Text(section, string.IsNullOrWhiteSpace(objective.KnowledgeUnderstandingAndSkills)
                        ? "No curriculum details assigned." : "Assigned curriculum details are unavailable.", layout.BodyFontPoints, Muted, ObjectiveIndent);
                    foreach (var item in items) Curriculum(section, item, layout, goalTitle + " · " + objectiveTitle);
                }
            }
        }
        return first;
    }

    internal static decimal? ObjectiveStage(int? progress) => progress is >= 1 and <= 5 ? progress.Value - 1 : null;
    internal static string StageLabel(decimal? stage, string empty = "Not recorded") => stage is null or < 0 or > 4 ? empty
        : stage == decimal.Truncate(stage.Value) ? StageLabels[(int)stage.Value]
        : $"Between {StageLabels[(int)decimal.Floor(stage.Value)].ToLowerInvariant()} and {StageLabels[(int)decimal.Ceiling(stage.Value)].ToLowerInvariant()}";
    internal static string Title(StudentPlanCurriculumItem item) => Plain(!string.IsNullOrWhiteSpace(item.Title) ? item.Title
        : !string.IsNullOrWhiteSpace(item.Description) ? item.Description : item.Name);
    internal static string OutcomeTitle(StudentPlanCurriculumItem item)
    {
        var grade = !string.IsNullOrWhiteSpace(item.GradeLabel) ? item.GradeLabel : item.Grade == 0 ? "Kindergarten"
            : item.Grade is not null ? $"Grade {item.Grade}" : "";
        return (grade.Length > 0 ? grade + ": " : "") + Title(item);
    }
    private static string Plain(string? value) => string.Join(" ", StudentPlanRichText.Paragraphs(value).Select(paragraph => string.Concat(paragraph.Select(run => run.Text)))).Trim();
    internal static string DisplayTitle(string? title, string fallback) => string.IsNullOrWhiteSpace(title) ? fallback : title.Trim();
    private static string Code(string prefix, int order) => order > 0 ? $" ({prefix}{order:00})" : "";
    private static string Date(string? value) => CalendarDate(value);

    private static void ProgressHeader(Section section, string title, string date, decimal? stage, string status,
        string? count, StudentPlanPrintLayout layout, bool dark)
    {
        var indent = dark ? 0 : ObjectiveIndent;
        var width = ContentWidthFor(section) - indent;
        var left = width * .52;
        var header = Table(section, left, width - left);
        header.Rows.LeftIndent = indent;
        header.TopPadding = header.BottomPadding = layout.CellPaddingPoints;
        header.Format.KeepWithNext = true;
        var row = header.AddRow();
        row.Shading.Color = dark ? Blue : Color.Parse("#E1F1EE");
        var ink = dark ? Colors.White : Ink;
        Style(row[0].AddParagraph(title), dark ? 10 : 9, true, ink);
        var dateText = row[0].AddParagraph(date);
        Style(dateText, 7, false, ink);
        dateText.Format.SpaceBefore = 3;
        var caption = row[1].AddParagraph(status);
        Style(caption, 7, true, ink);
        caption.Format.Alignment = ParagraphAlignment.Right;
        caption.Format.LineSpacingRule = LineSpacingRule.Exactly;
        caption.Format.LineSpacing = 9;
        var track = row[1].AddParagraph(" ");
        track.Format.Font.Size = 1;
        track.Format.LineSpacingRule = LineSpacingRule.Exactly;
        track.Format.LineSpacing = 27;
        if (count is not null)
        {
            var completion = row[1].AddParagraph(count);
            Style(completion, 6.5, false, ink);
            completion.Format.Alignment = ParagraphAlignment.Right;
        }
        header.Tag = new StudentPlanGoalProgressSlot(stage, left, width - left - 8, layout.CellPaddingPoints + 12, dark);
    }

    private static void Label(Section section, string value, StudentPlanPrintLayout layout, double indent = 0)
    {
        var label = section.AddParagraph(value);
        Style(label, layout.BodyFontPoints, true, Ink);
        label.Format.LeftIndent = indent;
        label.Format.SpaceBefore = layout.CellPaddingPoints;
        label.Format.SpaceAfter = 3;
        label.Format.KeepWithNext = true;
    }
    private static void Text(Section section, string value, double size, Color colour, double indent = 0)
    {
        foreach (var line in value.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var paragraph = section.AddParagraph(line);
            Style(paragraph, size, false, colour);
            paragraph.Format.LeftIndent = indent;
            paragraph.Format.SpaceAfter = 3;
        }
    }
    private static void Field(Section section, string label, string value, StudentPlanPrintLayout layout, double indent = 0)
    {
        Label(section, label, layout, indent);
        Text(section, string.IsNullOrWhiteSpace(value) ? "Not recorded" : value, layout.BodyFontPoints, Ink, indent);
    }
    private static void Gap(Section section, double height)
    {
        var gap = section.AddParagraph();
        gap.Format.Font.Size = 1;
        gap.Format.SpaceAfter = height;
        gap.Format.KeepWithNext = true;
    }

    private static void Curriculum(Section section, StudentPlanCurriculumItem item, StudentPlanPrintLayout layout, string context)
    {
        var width = (ContentWidthFor(section) - ObjectiveIndent) / 3;
        var table = Table(section, width, width, width);
        table.Rows.LeftIndent = ObjectiveIndent;
        table.TopPadding = table.BottomPadding = layout.CellPaddingPoints;
        table.Format.Font.Size = layout.BodyFontPoints - 1;
        var title = table.AddRow();
        title.HeadingFormat = true;
        title[0].MergeRight = 2;
        title.Shading.Color = Colors.White;
        var name = title[0].AddParagraph(Title(item));
        Style(name, layout.BodyFontPoints - 1, true, Ink);
        Style(title[0].AddParagraph(context), 6, false, Muted);
        if (!item.Active) Style(title[0].AddParagraph("This assigned curriculum item is no longer available."), layout.BodyFontPoints - 1, false, Muted);
        var headings = table.AddRow();
        headings.HeadingFormat = true;
        headings.Shading.Color = Colors.White;
        string[] labels = ["Knowledge", "Understanding", "Skills and procedures"];
        string[] icons = ["graduation-cap", "lightbulb", "wrench"];
        for (var col = 0; col < 3; col++)
        {
            headings[col].Borders.Width = .5;
            headings[col].Borders.Color = Line;
            var label = headings[col].AddParagraph();
            var icon = label.AddImage("base64:" + Convert.ToBase64String(NexusPdfFonts.Asset($"Brand.curriculum-{icons[col]}.png")));
            icon.Width = icon.Height = 8;
            label.AddText("  " + labels[col]);
            Style(label, layout.BodyFontPoints - 1, true, Ink);
        }
        title.KeepWith = 2;
        // Retain source paragraphs in the DOM; the licensed compiler replaces
        // this row with independently measured column lines before pagination.
        string?[] sources = [item.Knowledge, item.Understanding, item.SkillsAndProcedures];
        table.Tag = new StudentPlanCurriculumColumnFlow(sources, layout.BodyFontPoints - 1);
        var body = table.AddRow();
        for (var col = 0; col < 3; col++)
        foreach (var runs in StudentPlanRichText.Paragraphs(sources[col]))
        {
            var paragraph = body[col].AddParagraph();
            Style(paragraph, layout.BodyFontPoints - 1, false, Ink);
            StudentPlanRichText.Append(paragraph, runs);
        }
        Gap(section, layout.CellPaddingPoints);
    }

    internal static void DrawProgress(PdfDocumentRenderer renderer, PdfDocument pdf)
    {
        for (var page = 1; page <= pdf.PageCount; page++)
        foreach (var info in renderer.DocumentRenderer.GetRenderInfoFromPage(page) ?? [])
        {
            if (info.DocumentObject.Tag is not StudentPlanGoalProgressSlot slot) continue;
            var area = info.LayoutInfo.ContentArea;
            var x = area.X.Point + slot.LeftWidth + 4;
            var y = area.Y.Point + slot.BarTop;
            var cell = slot.Width / 5;
            using var graphics = XGraphics.FromPdfPage(pdf.Pages[page - 1]);
            var foreground = new XSolidBrush(slot.Dark ? XColors.White : XColor.FromArgb(23, 59, 86));
            var font = new XFont(NexusPdfFonts.Family, 5.2, XFontStyleEx.Regular);
            for (var i = 0; i < 5; i++)
            {
                var fill = XColor.FromArgb(Convert.ToInt32(StageColours[i][1..3], 16), Convert.ToInt32(StageColours[i][3..5], 16), Convert.ToInt32(StageColours[i][5..7], 16));
                graphics.DrawRectangle(new XSolidBrush(fill), x + i * cell + 1, y, cell - 2, 6);
                string[] lines = i switch { 0 => ["Not yet", "started"], 4 => ["Completed"], _ => [StageLabels[i].Split(' ')[0], "progress"] };
                for (var line = 0; line < lines.Length; line++)
                    graphics.DrawString(lines[line], font, foreground, new XRect(x + i * cell, y + 8 + line * 6, cell, 7), XStringFormats.TopCenter);
            }
            if (slot.Stage is >= 0 and <= 4)
            {
                var centre = x + ((double)slot.Stage.Value + .5) * cell;
                graphics.DrawRoundedRectangle(new XPen(XColor.FromArgb(23, 59, 86), 1.2), XBrushes.White,
                    centre - 3.5, y - 2, 7, 10, 2, 2);
            }
        }
    }
}
