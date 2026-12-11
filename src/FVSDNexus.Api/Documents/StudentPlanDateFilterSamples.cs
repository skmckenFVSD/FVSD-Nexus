using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Documents;

internal sealed record StudentPlanDateFilterSample(IReadOnlyList<StudentPlanPrintGroup> Groups,
    string Label, IReadOnlyList<string> AllMarkers, IReadOnlyList<string> ExpectedMarkers,
    IReadOnlyList<int> AllScores, IReadOnlyList<int> ExpectedScores, int FileReads);

internal static class StudentPlanDateFilterSamples
{
    internal static async Task<StudentPlanDateFilterSample> Create(StudentPlanComposeMonthFilter filter, bool relocated)
    {
        var range = StudentPlanComposeDateRange.Create("2026 / 2027", filter)!;
        DateTimeOffset?[] dates = [new(2026, 9, 30, 12, 0, 0, TimeSpan.Zero), new(2026, 10, 1, 12, 0, 0, TimeSpan.Zero),
            new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero), new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero),
            new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero), new(2027, 6, 30, 12, 0, 0, TimeSpan.Zero),
            new(2027, 7, 1, 12, 0, 0, TimeSpan.Zero), null];
        var orfBase = StudentPlanOralReadingFluencySamples.Create();
        var orf = orfBase with { Results = dates.Select((date, index) => orfBase.Results[0] with {
            Id = Guid.NewGuid(), AssessmentDate = date, WordsPerMinute = 601 + index }).ToArray() };
        var wordBase = StudentPlanWordStudySamples.Create();
        var word = wordBase with { Records = [
            wordBase.Records[0] with { StartingLevelName = "WORD OVERLAP", TermStartDate = dates[0], TermEndDate = dates[2] },
            wordBase.Records[0] with { StartingLevelName = "WORD ONGOING", TermStartDate = dates[1], TermEndDate = null },
            wordBase.Records[0] with { StartingLevelName = "WORD WINTER", TermStartDate = dates[3], TermEndDate = dates[4] },
            wordBase.Records[0] with { StartingLevelName = "WORD OUTSIDE", TermStartDate = dates[6], TermEndDate = null },
            wordBase.Records[0] with { StartingLevelName = "WORD UNDATED", TermStartDate = null, TermEndDate = null }
        ] };
        var strengthsBase = StudentPlanStrengthsPrintSamples.Create();
        var strengths = strengthsBase with { Strengths = dates.Select((date, index) => strengthsBase.Strengths[0] with {
            Id = Guid.NewGuid(), Date = date, Description = $"STRENGTH MARKER {index:00}", IncludeInExport = index != 2 }).ToArray() };
        var snapshotsBase = StudentPlanWritingSnapshotSamples.Create();
        var snapshots = snapshotsBase with { Snapshots = snapshotsBase.Snapshots.Select(snapshot => snapshot with {
            CommentDate = snapshot.CommentDate!.Value.Day switch {
                1 => new(2026, 9, 1, 12, 0, 0, TimeSpan.Zero), 2 => new(2026, 10, 2, 12, 0, 0, TimeSpan.Zero),
                3 => new(2027, 2, 3, 12, 0, 0, TimeSpan.Zero), 4 => new(2027, 1, 4, 12, 0, 0, TimeSpan.Zero),
                5 => new(2027, 6, 5, 12, 0, 0, TimeSpan.Zero), _ => new(2027, 7, 6, 12, 0, 0, TimeSpan.Zero)
            }, Description = $"SNAPSHOT MARKER {snapshot.CommentDate.Value.Day:00}"
        }).ToArray() };

        var modules = new List<StudentPlanModuleState>();
        var builders = new Dictionary<Guid, StudentPlanBodyPrintBlock>();
        void Add(string name, string grouping, Func<MigraDoc.DocumentObjectModel.Section, StudentPlanPrintLayout, MigraDoc.DocumentObjectModel.DocumentObject> append)
        {
            var module = StudentPlanCommentsPrintSamples.Module(Guid.NewGuid(), name, modules.Count + 1) with { ModuleGrouping = grouping };
            modules.Add(module); builders.Add(module.Id, new(name, false, append));
        }
        var selectedOrf = StudentPlanComposeDateFilter.Apply(orf, range);
        var selectedWord = StudentPlanComposeDateFilter.Apply(word, range);
        var selectedStrengths = StudentPlanComposeDateFilter.Apply(strengths, range);
        var selectedSnapshots = StudentPlanComposeDateFilter.Apply(snapshots, range);
        Add("Screener Results", "Student Overview", (section, _) => section.AddParagraph("SCREENERS REMAIN UNFILTERED"));
        Add("Oral Reading Fluency (ORF)", "Literacy", (section, layout) => StudentPlanOralReadingFluencyPrintBlock.Append(section, selectedOrf, layout, StudentPlanOralReadingFluencySamples.Description));
        Add("Word Study", "Literacy", (section, layout) => StudentPlanWordStudyPrintBlock.Append(section, selectedWord, layout, StudentPlanWordStudySamples.Description));
        var reads = 0;
        var prepared = await StudentPlanWritingSnapshotMedia.PrepareAsync(selectedSnapshots.Snapshots, relocated, (snapshot, image, token) => {
            reads++; return StudentPlanWritingSnapshotSamples.Load(snapshot, image, token);
        }, CancellationToken.None);
        var inlineSnapshots = prepared.Where(entry => !entry.AtEnd).ToArray();
        if (inlineSnapshots.Length > 0 || prepared.Count == 0)
            Add("Writing Snapshot", "Literacy", (section, layout) => StudentPlanWritingSnapshotPrintBlock.Append(section, inlineSnapshots, layout, StudentPlanWritingSnapshotSamples.Description));
        Add("Strengths", "Progress", (section, layout) => StudentPlanStrengthsPrintBlock.Append(section, selectedStrengths, layout, true, StudentPlanStrengthsPrintSamples.Description));
        var commentsModule = StudentPlanCommentsPrintSamples.Module(Guid.NewGuid(), StudentPlanCommentsPrintBlock.ModuleName, modules.Count + 1) with { ModuleGrouping = "Progress" };
        modules.Add(commentsModule);
        var commentBase = StudentPlanCommentsPrintSamples.Create().Comments[0];
        var comments = new StudentPlanTeacherCommentsResponse(Guid.NewGuid(), "2026 / 2027", dates.Select((date, index) => commentBase with {
            Id = Guid.NewGuid(), CommentDate = date, SectionId = index % 2 == 0 ? modules.Single(module => module.Name == "Word Study").Id : null,
            CommentsAndNextSteps = $"COMMENT MARKER {index:00}", AdditionalObservations = "Selected comment observations.", IncludeInExport = index != 2
        }).ToArray());
        var selectedComments = StudentPlanComposeDateFilter.Apply(comments, range);
        builders = StudentPlanCommentsPrintBlock.Place(builders, commentsModule, StudentPlanCommentsPrintBlock.Prepare(selectedComments, modules),
            !relocated, true, false);
        var groups = StudentPlanWritingSnapshotPrintBlock.WithAttachments(StudentPlanPrintComposition.Compose(StudentPlanDocumentSections.Compose(modules), builders),
            prepared.Where(entry => entry.AtEnd).ToArray());
        var allMarkers = word.Records.Select(item => item.StartingLevelName).Concat(strengths.Strengths.Select(item => item.Description))
            .Concat(snapshots.Snapshots.Select(item => item.Description)).Concat(comments.Comments.Select(item => item.CommentsAndNextSteps)).ToArray();
        var expected = selectedWord.Records.Select(item => item.StartingLevelName).Concat(selectedStrengths.Strengths.Where(item => item.IncludeInExport).Select(item => item.Description))
            .Concat(selectedSnapshots.Snapshots.Where(item => item.IncludeInExport).Select(item => item.Description))
            .Concat(selectedComments.Comments.Where(item => item.IncludeInExport).Select(item => item.CommentsAndNextSteps)).ToArray();
        return new(groups, range.Label, allMarkers, expected, orf.Results.Select(item => item.WordsPerMinute!.Value).ToArray(),
            selectedOrf.Results.Select(item => item.WordsPerMinute!.Value).ToArray(), reads);
    }
}
