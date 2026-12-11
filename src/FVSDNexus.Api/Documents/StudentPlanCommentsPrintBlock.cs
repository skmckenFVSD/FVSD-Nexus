using FVSDNexus.Api.Dataverse;
using MigraDoc.DocumentObjectModel;
using static FVSDNexus.Api.Documents.StudentPlanPrintStyles;

namespace FVSDNexus.Api.Documents;

internal sealed record StudentPlanPreparedComment(StudentPlanTeacherCommentRecord Record, int Number, string SectionName);

internal static class StudentPlanCommentsPrintBlock
{
    internal const string ModuleName = "Teacher Comment and Next Steps";

    internal static IReadOnlyList<StudentPlanPreparedComment> Prepare(StudentPlanTeacherCommentsResponse response,
        IReadOnlyList<StudentPlanModuleState> modules)
    {
        var ordered = modules.OrderBy(module => StudentPlanModuleOrder.Key(module.SortOrderKey, module.SortOrder), StudentPlanModuleOrder.Comparer).ToArray();
        var positions = ordered.Select((module, index) => (module.Id, index)).ToDictionary(item => item.Id, item => item.index);
        var names = modules.ToDictionary(module => module.Id, module => module.Name);
        return response.Comments.Where(comment => comment.IncludeInExport)
            .GroupBy(comment => comment.SectionId ?? Guid.Empty)
            .OrderBy(group => positions.GetValueOrDefault(group.Key, int.MaxValue))
            .ThenBy(group => group.Key == Guid.Empty ? 1 : 0).ThenBy(group => group.Key)
            .SelectMany(group => group.OrderByDescending(comment => comment.CreatedOn).ThenByDescending(comment => comment.Id)
                .Select((comment, index) => new StudentPlanPreparedComment(comment, index + 1,
                    group.Key == Guid.Empty ? "General Comments" : names.GetValueOrDefault(group.Key)
                        ?? (string.IsNullOrWhiteSpace(comment.SectionName) ? "Plan section" : comment.SectionName))))
            .ToArray();
    }

    internal static Dictionary<Guid, StudentPlanBodyPrintBlock> Place(
        IReadOnlyDictionary<Guid, StudentPlanBodyPrintBlock> builders, StudentPlanModuleState commentsModule,
        IReadOnlyList<StudentPlanPreparedComment> comments, bool inline, bool details, bool requestedBreak)
    {
        var result = new Dictionary<Guid, StudentPlanBodyPrintBlock>(builders);
        var routed = new HashSet<Guid>();
        if (inline)
        foreach (var group in comments.Where(comment => comment.Record.SectionId is not null)
            .GroupBy(comment => comment.Record.SectionId!.Value))
        {
            // Exact GUID ownership only. Unprinted/pending/opening/self sections
            // retain their comments in the main block instead of losing them.
            if (group.Key == commentsModule.Id || !result.TryGetValue(group.Key, out var parent)) continue;
            var entries = group.ToArray();
            result[group.Key] = parent with { Append = (section, layout) => {
                var first = parent.Append(section, layout);
                Append(section, entries, layout, details, inline: true, "");
                return first;
            } };
            foreach (var entry in entries) routed.Add(entry.Record.Id);
        }
        var remaining = comments.Where(comment => !routed.Contains(comment.Record.Id)).ToArray();
        if (remaining.Length > 0 || comments.Count == 0)
            result[commentsModule.Id] = new(ModuleName, !inline && requestedBreak,
                (section, layout) => Append(section, remaining, layout, details, inline: false, commentsModule.FrontFacingDescription));
        return result;
    }

    internal static string Heading(StudentPlanPreparedComment entry, bool inline) => inline ? $"Comment {entry.Number}"
        : $"{entry.SectionName}: Comment {entry.Number}";

    internal static DocumentObject Append(Section section, IReadOnlyList<StudentPlanPreparedComment> entries,
        StudentPlanPrintLayout layout, bool details, bool inline, string description)
    {
        var width = ContentWidthFor(section);
        var size = layout.BodyFontPoints - 1;
        DocumentObject? first = null;
        if (!inline)
        {
            var header = Table(section, width);
            first = header;
            header.TopPadding = header.BottomPadding = layout.CellPaddingPoints;
            header.Format.KeepWithNext = true;
            var row = header.AddRow(); row.Shading.Color = Blue;
            var title = row[0].AddParagraph();
            var icon = title.AddImage("base64:" + Convert.ToBase64String(NexusPdfFonts.Asset("Brand.comments-white.png")));
            icon.Width = icon.Height = 10;
            title.AddText("  " + ModuleName);
            Style(title, 11, true, Colors.White);
            if (!string.IsNullOrWhiteSpace(description))
            {
                var intro = section.AddParagraph(description);
                ModuleDescription(intro, layout);
                intro.Format.SpaceBefore = layout.CellPaddingPoints;
            }
        }
        if (entries.Count == 0)
        {
            var empty = section.AddParagraph("No comments are included in this export.");
            Style(empty, size, false, Muted);
            return first ?? empty;
        }
        foreach (var entry in entries)
        {
            var label = section.AddParagraph(Heading(entry, inline));
            first ??= label;
            Style(label, layout.BodyFontPoints, true, Ink);
            label.Format.Shading.Color = Color.Parse("#F2F8FA");
            label.Format.Borders.Top.Width = .8;
            label.Format.Borders.Top.Color = Color.Parse("#0097BC");
            label.Format.Borders.DistanceFromTop = 3;
            label.Format.SpaceBefore = layout.CellPaddingPoints + 2;
            label.Format.SpaceAfter = 4;
            label.Format.LeftIndent = label.Format.RightIndent = 4;
            label.Format.KeepWithNext = true;
            var primary = StudentPlanRichText.Paragraphs(entry.Record.CommentsAndNextSteps);
            var additional = details ? StudentPlanRichText.Paragraphs(entry.Record.AdditionalObservations) : [];
            var total = primary.Concat(additional).ToArray();
            var shortEntry = total.Length <= 12 && total.Sum(paragraph => paragraph.Sum(run => run.Text.Length)) <= 1200;
            void Body(IReadOnlyList<IReadOnlyList<StudentPlanRichText.Run>> paragraphs, bool lastField)
            {
                for (var index = 0; index < paragraphs.Count; index++)
                {
                    var paragraph = section.AddParagraph();
                    Style(paragraph, size, false, Ink);
                    StudentPlanRichText.Append(paragraph, paragraphs[index]);
                    paragraph.Format.LeftIndent = paragraph.Format.RightIndent = 4;
                    paragraph.Format.SpaceAfter = 3;
                    paragraph.Format.KeepTogether = false;
                    paragraph.Format.KeepWithNext = shortEntry || lastField && index == paragraphs.Count - 1;
                }
            }
            Body(primary, additional.Count == 0);
            if (additional.Count > 0)
            {
                var additionalLabel = section.AddParagraph("Additional Observations");
                Style(additionalLabel, size, true, Ink);
                additionalLabel.Format.LeftIndent = 4;
                additionalLabel.Format.SpaceBefore = additionalLabel.Format.SpaceAfter = 3;
                additionalLabel.Format.KeepWithNext = true;
                Body(additional, lastField: true);
            }
            var metadata = Table(section, width * .55, width * .45);
            metadata.TopPadding = metadata.BottomPadding = 3;
            var attribution = metadata.AddRow(); attribution.Shading.Color = Color.Parse("#F2F8FA");
            var author = attribution[0].AddParagraph();
            Style(author, Math.Max(6, size - 1), false, Ink);
            author.AddFormattedText("Added By: ", TextFormat.Bold);
            author.AddText(string.IsNullOrWhiteSpace(entry.Record.AddedBy) ? "—" : entry.Record.AddedBy);
            var date = attribution[1].AddParagraph();
            Style(date, Math.Max(6, size - 1), false, Muted);
            date.Format.Alignment = ParagraphAlignment.Right;
            date.AddFormattedText("Date of Comment: ", TextFormat.Bold);
            date.AddText(entry.Record.CommentDate?.ToString("MMMM dd, yyyy", Canadian) ?? "—");
            var gap = section.AddParagraph(); gap.Format.Font.Size = 1; gap.Format.SpaceAfter = layout.CellPaddingPoints;
        }
        return first!;
    }
}
