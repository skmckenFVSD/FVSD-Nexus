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
        var includeSignatures = source.IncludedModules.Any(module => module.Name == "Signatures");
        var signatures = includeSignatures ? (await assessments.GetStudentPlanSignaturesAsync(source.AccessContext,
            source.DevelopmentRole, source.IsDeveloper, source.TeacherSectionId, source.StudentId, source.Plan.PlanId, cancellationToken)).Signatures : [];
        var opening = new StudentPlanOpeningPageModel(identity, source.Plan.Details, signatures, includeSignatures, clock.GetUtcNow(),
            source.IncludedModules.First(module => module.Name == "Student Details").FrontFacingDescription,
            source.IncludedModules.FirstOrDefault(module => module.Name == "Signatures")?.FrontFacingDescription ?? "");
        if (!source.BuilderPreview) return StudentPlanOpeningPage.Render(opening, source.Compressed);
        var blocks = new Dictionary<Guid, StudentPlanBodyPrintBlock>();
        foreach (var module in source.IncludedModules)
        {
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
        return StudentPlanPdfCompiler.RenderComposedBuilder(opening, source.Compressed,
            StudentPlanPrintComposition.Compose(source.DocumentSections, blocks));
    }
}
