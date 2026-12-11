using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Documents;

// Synthetic grouped composition proofs only; no Dataverse reads or writes.
internal static class StudentPlanGroupedPrintSamples
{
    internal static IReadOnlyList<StudentPlanPrintGroup> Create(bool landscapeFirst = true, bool inline = false)
    {
        var modules = new List<StudentPlanModuleState>();
        var builders = new Dictionary<Guid, StudentPlanBodyPrintBlock>();
        void Add(string name, string grouping, Func<MigraDoc.DocumentObjectModel.Section, StudentPlanPrintLayout,
            MigraDoc.DocumentObjectModel.DocumentObject> append, string? curriculum = null)
        {
            var module = StudentPlanCommentsPrintSamples.Module(Guid.NewGuid(), name, modules.Count + 1)
                with { ModuleGrouping = grouping, CurriculumName = curriculum };
            modules.Add(module);
            builders.Add(module.Id, new(name, false, append));
        }
        Add("Screener Results", "Student Overview", (section, layout) => StudentPlanScreenersPrintBlock.Append(section,
            StudentPlanScreenersSamples.Create(), layout, "Standardized assessment evidence informs planning and classroom support."));
        void Empower() => Add("Empower Reading", "Literacy", (section, layout) => StudentPlanLiteracyPrintBlock.Append(section,
            StudentPlanLiteracySamples.Create("Empower Reading"), layout, true, true, "Synthetic program description. Skills and strategies guide teaching and progress review."));
        if (landscapeFirst) Empower();
        Add("Oral Reading Fluency (ORF)", "Literacy", (section, layout) => StudentPlanOralReadingFluencyPrintBlock.Append(section,
            StudentPlanOralReadingFluencySamples.Reference(), layout, StudentPlanOralReadingFluencySamples.Description), StudentPlanDocumentSections.EnglishLanguageArts);
        Add("Word Study", "Literacy", (section, layout) => StudentPlanWordStudyPrintBlock.Append(section,
            StudentPlanWordStudySamples.Create(), layout, StudentPlanWordStudySamples.Description), StudentPlanDocumentSections.EnglishLanguageArts);
        if (!landscapeFirst) Empower();
        Add("Mathematics", "Numeracy", (section, layout) => StudentPlanMathematicsProgressionPrintBlock.Append(section,
            StudentPlanMathematicsSamples.Create(), layout, true, false, "Mathematics progress reflects the student's developing skills and understanding."));
        Add("Goals and Objectives", "Progress", (section, layout) => StudentPlanGoalsPrintBlock.Append(section,
            StudentPlanGoalsPrintSamples.Create(), layout, true, false, false, "Long-term goals and short-term objectives guide learning, support and progress."));
        Add("Strengths", "Progress", (section, layout) => StudentPlanStrengthsPrintBlock.Append(section,
            StudentPlanStrengthsPrintSamples.Create(), layout, true, StudentPlanStrengthsPrintSamples.Description));
        var commentsModule = StudentPlanCommentsPrintSamples.Module(Guid.NewGuid(), StudentPlanCommentsPrintBlock.ModuleName, modules.Count + 1)
            with { ModuleGrouping = "Progress" };
        modules.Add(commentsModule);
        var original = StudentPlanCommentsPrintSamples.Create("all-inline");
        var comments = original with { Comments = original.Comments.Select(comment => comment with {
            SectionId = modules.Single(module => module.Name == (comment.SectionName == "Screener Results" ? "Screener Results" : "Empower Reading")).Id
        }).ToArray() };
        builders = StudentPlanCommentsPrintBlock.Place(builders, commentsModule,
            StudentPlanCommentsPrintBlock.Prepare(comments, modules), inline, true, false);
        return StudentPlanPrintComposition.Compose(StudentPlanDocumentSections.Compose(modules), builders);
    }
}
