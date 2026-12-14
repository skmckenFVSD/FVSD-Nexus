using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Documents;

public sealed class PdfSharpStudentPlanRenderer(PdfSharpRuntime runtime, IDataverseAssessmentWorkspaceClient assessments, TimeProvider clock) : IStudentPlanPdfRenderer
{
    public async Task<StudentPlanPdfDocument?> RenderAsync(StudentPlanPdfSource source, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // Partial proofs are explicit. Complete exports remain unavailable until
        // every included module has its authorized reader and print builder.
        if (!runtime.Licensed || !(source.OpeningPageOnly || source.BuilderPreview)) return null;
        var identity = source.Plan.DocumentIdentity ?? throw new InvalidOperationException("Reload the student plan before composing its preview.");
        var dateRange = source.DateRange;
        var includeSignatures = source.IncludedModules.Any(module => module.Name == "Signatures");
        var signatures = includeSignatures ? (await assessments.GetStudentPlanSignaturesAsync(source.AccessContext,
            source.DevelopmentRole, source.IsDeveloper, source.TeacherSectionId, source.StudentId, source.Plan.PlanId, cancellationToken)).Signatures : [];
        var opening = new StudentPlanOpeningPageModel(identity, source.Plan.Details, signatures, includeSignatures, clock.GetUtcNow(),
            source.IncludedModules.First(module => module.Name == "Student Details").FrontFacingDescription,
            source.IncludedModules.FirstOrDefault(module => module.Name == "Signatures")?.FrontFacingDescription ?? "",
            PrintedModuleNames: source.IncludedModules.Select(module => module.Name).ToArray(), ReportingPeriod: dateRange?.Label);
        if (!source.BuilderPreview) return StudentPlanOpeningPage.Render(opening, source.Compressed);
        var blocks = new Dictionary<Guid, StudentPlanBodyPrintBlock>();
        var writingAttachments = new List<StudentPlanPreparedSnapshot>();
        foreach (var module in source.IncludedModules)
        {
            // Comments are placed only after all candidate parent blocks exist.
            if (module.Name == StudentPlanCommentsPrintBlock.ModuleName) continue;
            StudentPlanBodyPrintBlock? block = null;
            if (module.Name == StudentPlanCodingPrintBlock.ModuleName)
            {
                var coding = await assessments.GetStudentPlanCodingAsync(source.AccessContext, source.DevelopmentRole,
                    source.IsDeveloper, source.TeacherSectionId, source.StudentId, source.Plan.PlanId, cancellationToken);
                block = new(module.Name, source.PageBreakBeforeModuleIds.Contains(module.Id),
                    (section, layout) => StudentPlanCodingPrintBlock.Append(section, coding, layout, source.ShowDetails(module.Id), module.FrontFacingDescription));
            }
            else if (module.Name == StudentPlanScreenersPrintBlock.ModuleName)
            {
                var screeners = await assessments.GetStudentPlanScreenersAsync(source.AccessContext, source.DevelopmentRole,
                    source.IsDeveloper, source.TeacherSectionId, source.StudentId, source.Plan.PlanId, source.Plan.Details.SchoolYear, cancellationToken);
                block = new(module.Name, source.PageBreakBeforeModuleIds.Contains(module.Id),
                    (section, layout) => StudentPlanScreenersPrintBlock.Append(section, screeners, layout, module.FrontFacingDescription));
            }
            else if (module.Name == StudentPlanInterventionsPrintBlock.ModuleName)
            {
                var interventions = await assessments.GetStudentPlanInterventionsAsync(source.AccessContext, source.DevelopmentRole,
                    source.IsDeveloper, source.TeacherSectionId, source.StudentId, source.Plan.PlanId, cancellationToken);
                block = new(module.Name, source.PageBreakBeforeModuleIds.Contains(module.Id),
                    (section, layout) => StudentPlanInterventionsPrintBlock.Append(section, interventions, layout, source.ShowDetails(module.Id), module.FrontFacingDescription));
            }
            else if (module.Name == StudentPlanOralReadingFluencyPrintBlock.ModuleName)
            {
                var results = await assessments.GetStudentPlanOralReadingFluencyAsync(source.AccessContext, source.DevelopmentRole,
                    source.IsDeveloper, source.TeacherSectionId, source.StudentId, source.Plan.PlanId, cancellationToken);
                results = StudentPlanComposeDateFilter.Apply(results, dateRange);
                block = new(module.Name, source.PageBreakBeforeModuleIds.Contains(module.Id),
                    (section, layout) => StudentPlanOralReadingFluencyPrintBlock.Append(section, results, layout, module.FrontFacingDescription));
            }
            else if (module.Name == StudentPlanWordStudyPrintBlock.ModuleName)
            {
                var records = await assessments.GetStudentPlanWordStudyAsync(source.AccessContext, source.DevelopmentRole,
                    source.IsDeveloper, source.TeacherSectionId, source.StudentId, source.Plan.PlanId, cancellationToken);
                records = StudentPlanComposeDateFilter.Apply(records, dateRange);
                block = new(module.Name, source.PageBreakBeforeModuleIds.Contains(module.Id),
                    (section, layout) => StudentPlanWordStudyPrintBlock.Append(section, records, layout, module.FrontFacingDescription));
            }
            else if (module.Name == StudentPlanStrengthsPrintBlock.ModuleName)
            {
                var strengths = await assessments.GetStudentPlanStrengthsAsync(source.AccessContext, source.DevelopmentRole,
                    source.IsDeveloper, source.TeacherSectionId, source.StudentId, source.Plan.PlanId, source.Plan.Details.SchoolYear, cancellationToken);
                strengths = StudentPlanComposeDateFilter.Apply(strengths, dateRange);
                block = new(module.Name, source.PageBreakBeforeModuleIds.Contains(module.Id),
                    (section, layout) => StudentPlanStrengthsPrintBlock.Append(section, strengths, layout,
                        source.ShowDetails(module.Id), module.FrontFacingDescription));
            }
            else if (module.Name == StudentPlanReflectionTransitionPrintBlock.ModuleName)
            {
                var reflection = await assessments.GetStudentPlanReflectionTransitionAsync(source.AccessContext, source.DevelopmentRole,
                    source.IsDeveloper, source.TeacherSectionId, source.StudentId, source.Plan.PlanId,
                    source.Plan.Details.SchoolYear, cancellationToken);
                block = new(module.Name, source.PageBreakBeforeModuleIds.Contains(module.Id),
                    (section, layout) => StudentPlanReflectionTransitionPrintBlock.Append(section, reflection, layout,
                        source.ShowDetails(module.Id), module.FrontFacingDescription));
            }
            else if (module.Name == StudentPlanBehaviourPlanPrintBlock.ModuleName)
            {
                var behaviour = await assessments.GetStudentPlanBehaviourPlansAsync(source.AccessContext, source.DevelopmentRole,
                    source.IsDeveloper, source.TeacherSectionId, source.StudentId, source.Plan.PlanId,
                    source.Plan.Details.SchoolYear, cancellationToken);
                block = new(module.Name, true,
                    (section, layout) => StudentPlanBehaviourPlanPrintBlock.Append(section, behaviour, layout,
                        source.ShowDetails(module.Id), module.FrontFacingDescription));
            }
            else if (module.Name == StudentPlanGoalsPrintBlock.ModuleName)
            {
                var goals = await assessments.GetStudentPlanGoalsAsync(source.AccessContext, source.DevelopmentRole,
                    source.IsDeveloper, source.TeacherSectionId, source.StudentId, source.Plan.PlanId, cancellationToken);
                block = new(module.Name, source.PageBreakBeforeModuleIds.Contains(module.Id),
                    (section, layout) => StudentPlanGoalsPrintBlock.Append(section, goals, layout,
                        source.ShowDetails(module.Id), source.GoalObjectiveDetails, source.GoalCurriculumDetails, module.FrontFacingDescription));
            }
            else if (module.Name == StudentPlanWritingSnapshotPrintBlock.ModuleName)
            {
                var snapshots = await assessments.GetStudentPlanWritingSnapshotsAsync(source.AccessContext, source.DevelopmentRole,
                    source.IsDeveloper, source.TeacherSectionId, source.StudentId, source.Plan.PlanId, cancellationToken);
                snapshots = StudentPlanComposeDateFilter.Apply(snapshots, dateRange);
                var prepared = await StudentPlanWritingSnapshotMedia.PrepareAsync(snapshots.Snapshots, source.WritingSnapshotsAtEnd,
                    (snapshot, image, token) => assessments.GetStudentPlanWritingSnapshotContentAsync(source.AccessContext, source.DevelopmentRole,
                        source.IsDeveloper, source.TeacherSectionId, source.StudentId, source.Plan.PlanId, snapshot.Id, image, token), cancellationToken,
                    wordOnlyAtEnd: source.WritingWordSnapshotsAtEnd);
                var inline = prepared.Where(snapshot => !snapshot.AtEnd).ToArray();
                writingAttachments.AddRange(prepared.Where(snapshot => snapshot.AtEnd));
                if (inline.Length > 0 || prepared.Count == 0)
                    block = new(module.Name, source.PageBreakBeforeModuleIds.Contains(module.Id),
                        (section, layout) => StudentPlanWritingSnapshotPrintBlock.Append(section, inline, layout, module.FrontFacingDescription));
            }
            else if (module.Name == StudentPlanMathematicsProgressionPrintBlock.ModuleName)
            {
                var progression = await assessments.GetStudentPlanMathematicsAsync(source.AccessContext, source.DevelopmentRole,
                    source.IsDeveloper, source.TeacherSectionId, source.StudentId, source.Plan.PlanId, cancellationToken);
                block = new(module.Name, source.PageBreakBeforeModuleIds.Contains(module.Id),
                    (section, layout) => StudentPlanMathematicsProgressionPrintBlock.Append(section, progression, layout,
                        source.ShowDetails(module.Id), module.ShowLevelsKey, module.FrontFacingDescription));
            }
            else if (module.Name == StudentPlanFmcsPrintBlock.ModuleName)
            {
                var progression = await assessments.GetStudentPlanFmcsAsync(source.AccessContext, source.DevelopmentRole,
                    source.IsDeveloper, source.TeacherSectionId, source.StudentId, source.Plan.PlanId, cancellationToken);
                block = new(module.Name, source.PageBreakBeforeModuleIds.Contains(module.Id),
                    (section, layout) => StudentPlanFmcsPrintBlock.Append(section, progression, layout, source.ShowDetails(module.Id), module.ShowLevelsKey, module.FrontFacingDescription));
            }
            else if (module.Name == StudentPlanRlnsPrintBlock.ModuleName)
            {
                var progression = await assessments.GetStudentPlanEmpowerAsync(source.AccessContext, source.DevelopmentRole,
                    source.IsDeveloper, source.TeacherSectionId, source.StudentId, source.Plan.PlanId, cancellationToken, module.Name);
                block = new(module.Name, source.PageBreakBeforeModuleIds.Contains(module.Id),
                    (section, layout) => StudentPlanRlnsPrintBlock.Append(section, progression, layout, source.ShowDetails(module.Id), module.ShowLevelsKey, module.FrontFacingDescription));
            }
            else if (module.Name is "Empower Reading" or "SHES Foundations")
            {
                var progression = await assessments.GetStudentPlanEmpowerAsync(source.AccessContext, source.DevelopmentRole,
                    source.IsDeveloper, source.TeacherSectionId, source.StudentId, source.Plan.PlanId, cancellationToken, module.Name);
                block = new(module.Name, source.PageBreakBeforeModuleIds.Contains(module.Id),
                    (section, layout) => StudentPlanLiteracyPrintBlock.Append(section, progression, layout, source.ShowDetails(module.Id), module.ShowLevelsKey, module.FrontFacingDescription));
            }
            if (block is not null) blocks.Add(module.Id, block);
        }
        cancellationToken.ThrowIfCancellationRequested();
        var commentsModule = source.IncludedModules.FirstOrDefault(module => module.Name == StudentPlanCommentsPrintBlock.ModuleName);
        if (commentsModule is not null)
        {
            var comments = await assessments.GetStudentPlanTeacherCommentsAsync(source.AccessContext, source.DevelopmentRole,
                source.IsDeveloper, source.TeacherSectionId, source.StudentId, source.Plan.PlanId, cancellationToken);
            comments = StudentPlanComposeDateFilter.Apply(comments, dateRange);
            blocks = StudentPlanCommentsPrintBlock.Place(blocks, commentsModule,
                StudentPlanCommentsPrintBlock.Prepare(comments, source.Plan.Modules), source.CommentsInline,
                source.ShowDetails(commentsModule.Id), source.PageBreakBeforeModuleIds.Contains(commentsModule.Id));
        }
        var groups = StudentPlanPrintComposition.Compose(source.DocumentSections, blocks);
        return StudentPlanPdfCompiler.RenderComposedBuilder(opening, source.Compressed,
            StudentPlanWritingSnapshotPrintBlock.WithAttachments(groups, writingAttachments,
                source.IncludedModules.Any(module => module.Name == StudentPlanWritingSnapshotPrintBlock.ModuleName
                    && source.PageBreakBeforeModuleIds.Contains(module.Id))));
    }
}
