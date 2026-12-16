namespace FVSDNexus.Api.Dataverse;

public interface IDataverseAssessmentWorkspaceClient
{
    Task<StudentConnectivityDashboard> GetStudentConnectivityDashboardAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid schoolId, Guid? teacherId, int period, string schoolYear, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    Task<IReadOnlyList<ConnectivitySurvey>> GetStudentConnectivitySurveysAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid teacherSectionId, Guid studentId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    Task<AssessmentTestingMatrixResponse> GetAssessmentTestingMatrixAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid schoolId, string schoolYear, CancellationToken cancellationToken = default);
    Task<StudentPlanReflectionTransitionResponse> GetStudentPlanReflectionTransitionAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid teacherSectionId, Guid studentId, Guid planId, string currentSchoolYear,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();
    Task<StudentPlanReflectionTransitionResponse> SaveStudentPlanReflectionTransitionAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid teacherSectionId, Guid studentId, Guid planId, string currentSchoolYear,
        StudentReflectionTransitionInput command, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    Task<StudentPlanBehaviourPlansResponse> GetStudentPlanBehaviourPlansAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid teacherSectionId, Guid studentId, Guid planId, string currentSchoolYear,
        CancellationToken cancellationToken = default);
    Task<StudentPlanBehaviourPlansResponse> SaveStudentPlanBehaviourPlanAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid teacherSectionId, Guid studentId, Guid planId, string currentSchoolYear,
        StudentBehaviourPlanInput command, CancellationToken cancellationToken = default);
    Task<StudentPlanBehaviourPlansResponse> ChangeStudentPlanCrisisManagementPlansAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid teacherSectionId, Guid studentId, Guid planId, string currentSchoolYear,
        StudentCrisisManagementPlanChange command, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StudentPlanCurriculumItem>> GetStudentPlanCurriculumAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper, Guid teacherSectionId,
        Guid studentId, Guid planId, string level, Guid? parentId, CancellationToken cancellationToken = default, Guid? curriculumId = null, int? grade = null);

    Task<StudentPlanGoalsResponse> GetStudentPlanGoalsAsync(DataverseAccessContext accessContext,
        string? developmentRole, bool isDeveloper, Guid teacherSectionId, Guid studentId, Guid planId,
        CancellationToken cancellationToken = default);
    Task<StudentPlanGoalsResponse> ChangeStudentPlanGoalsAsync(DataverseAccessContext accessContext,
        string? developmentRole, bool isDeveloper, Guid teacherSectionId, Guid studentId, Guid planId,
        string currentSchoolYear, StudentPlanGoalsChange command, CancellationToken cancellationToken = default);

    Task<EmpowerClassOverview> GetEmpowerClassOverviewAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid? schoolId, Guid teacherId, string? sectionGroup, string schoolYear,
        CancellationToken cancellationToken = default, string ippSection = "Empower Reading", string? currentSchoolYear = null);

    Task<StudentProgramPlansDashboard> GetStudentProgramPlansDashboardAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid? schoolId, string schoolYear, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StudentAssessmentStatus>> GetStudentAssessmentStatusesAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid teacherSectionId, string schoolYear, CancellationToken cancellationToken = default);

    Task<AssessmentCompletionSummary> GetCompletionAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid schoolId, string sectionGroup, string? courseNumber, Guid? teacherId,
        string schoolYear, CancellationToken cancellationToken = default);

    Task<StudentScreenersDashboard> GetStudentScreenersDashboardAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid? schoolId, string? sectionGroup, string? courseNumber, Guid? teacherId,
        int period, string schoolYear, string? assessmentType = null, CancellationToken cancellationToken = default);

    Task<AssessmentWorkspaceContext> GetWorkspaceContextAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AssessmentSectionGroupOption>> GetSectionGroupsAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid schoolId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AssessmentTeacherSection>> GetTeacherSectionsAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid schoolId,
        string sectionGroup,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AssessmentStudent>> GetStudentsAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AssessmentHistoryRecord>> GetTosrecAssessmentsAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        CancellationToken cancellationToken = default);

    Task<StudentAssessmentHistoryResponse> GetAssessmentHistoryAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid teacherSectionId, Guid studentId, string focusArea, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    Task<ScreenerReportOptions> GetScreenerReportOptionsAsync(DataverseAccessContext accessContext,
        string? developmentRole, bool isDeveloper, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    Task<ScreenerReportScope> PrepareScreenerReportAsync(DataverseAccessContext accessContext,
        string? developmentRole, bool isDeveloper, ScreenerReportRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    Task<ScreenerReportResults> GetScreenerReportResultsAsync(DataverseAccessContext accessContext,
        string? developmentRole, bool isDeveloper, ScreenerReportRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    Task<CompletionsReportOptions> GetCompletionsReportOptionsAsync(DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid schoolId, string sectionGroup, Guid teacherSectionId, string schoolYear, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    Task<CompletionsReportResults> GetCompletionsReportAsync(DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        CompletionsReportRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    Task<IReadOnlyList<StudentPlanHistoryRecord>> GetStudentPlansAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        CancellationToken cancellationToken = default);

    Task<StudentPlanHistoryRecord> CreateStudentPlanAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        string currentSchoolYear,
        CancellationToken cancellationToken = default);

    Task<StudentPlanModulesResponse> GetStudentPlanModulesAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        CancellationToken cancellationToken = default);

    Task<StudentPlanScreenersResponse> GetStudentPlanScreenersAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        string currentSchoolYear,
        CancellationToken cancellationToken = default);

    Task<StudentPlanOralReadingFluencyResponse> GetStudentPlanOralReadingFluencyAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        CancellationToken cancellationToken = default);

    Task<StudentPlanOralReadingFluencyOptionsResponse> GetStudentPlanOralReadingFluencyOptionsAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        CancellationToken cancellationToken = default);

    Task<StudentPlanOralReadingFluencyResponse> CreateStudentPlanOralReadingFluencyAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        string currentSchoolYear,
        StudentPlanOralReadingFluencyCommand command,
        CancellationToken cancellationToken = default);

    Task<StudentPlanOralReadingFluencyResponse> UpdateStudentPlanOralReadingFluencyAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        Guid resultId,
        string currentSchoolYear,
        StudentPlanOralReadingFluencyCommand command,
        CancellationToken cancellationToken = default);

    Task<StudentPlanOralReadingFluencyResponse> DeleteStudentPlanOralReadingFluencyAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        Guid resultId,
        string currentSchoolYear,
        string? eTag,
        CancellationToken cancellationToken = default);

    Task<StudentPlanWordStudyResponse> GetStudentPlanWordStudyAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        CancellationToken cancellationToken = default);

    Task<StudentPlanWordStudyOptionsResponse> GetStudentPlanWordStudyOptionsAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        CancellationToken cancellationToken = default);

    Task<StudentPlanWordStudyResponse> CreateStudentPlanWordStudyAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        string currentSchoolYear,
        StudentPlanWordStudyCommand command,
        CancellationToken cancellationToken = default);

    Task<StudentPlanWordStudyResponse> UpdateStudentPlanWordStudyAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        Guid recordId,
        string currentSchoolYear,
        StudentPlanWordStudyCommand command,
        CancellationToken cancellationToken = default);

    Task<StudentPlanWordStudyResponse> DeleteStudentPlanWordStudyAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        Guid recordId,
        string currentSchoolYear,
        string? eTag,
        CancellationToken cancellationToken = default);

    Task<StudentPlanEmpowerResponse> GetStudentPlanEmpowerAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        CancellationToken cancellationToken = default,
        string sectionName = "Empower Reading");

    Task<StudentPlanEmpowerResponse> SaveStudentPlanEmpowerProgressAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        Guid goalId,
        string currentSchoolYear,
        StudentPlanEmpowerProgressCommand command,
        CancellationToken cancellationToken = default);

    Task<StudentPlanMathematicsResponse> GetStudentPlanMathematicsAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        CancellationToken cancellationToken = default);

    Task<StudentPlanMathematicsResponse> SaveStudentPlanMathematicsProgressAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        Guid goalId,
        string currentSchoolYear,
        StudentPlanMathematicsProgressCommand command,
        CancellationToken cancellationToken = default);

    Task<StudentPlanFmcsResponse> GetStudentPlanFmcsAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        CancellationToken cancellationToken = default);

    Task<StudentPlanFmcsResponse> SaveStudentPlanFmcsProgressAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        Guid goalId,
        string currentSchoolYear,
        StudentPlanFmcsProgressCommand command,
        CancellationToken cancellationToken = default);

    Task<StudentPlanFmcsResponse> InitializeStudentPlanFmcsOutcomeAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        string currentSchoolYear,
        StudentPlanFmcsOutcomeCommand command,
        CancellationToken cancellationToken = default);

    Task<StudentPlanWritingSnapshotsResponse> GetStudentPlanWritingSnapshotsAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        CancellationToken cancellationToken = default);

    Task<StudentPlanWritingSnapshotsResponse> CreateStudentPlanWritingSnapshotAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        string currentSchoolYear,
        StudentPlanWritingSnapshotCommand command,
        StudentPlanWritingSnapshotUpload? writingSampleFile,
        StudentPlanWritingSnapshotUpload? writingSampleImage,
        CancellationToken cancellationToken = default);

    Task<StudentPlanWritingSnapshotsResponse> UpdateStudentPlanWritingSnapshotAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        Guid snapshotId,
        string currentSchoolYear,
        StudentPlanWritingSnapshotCommand command,
        StudentPlanWritingSnapshotUpload? writingSampleFile,
        StudentPlanWritingSnapshotUpload? writingSampleImage,
        CancellationToken cancellationToken = default);

    Task<StudentPlanWritingSnapshotsResponse> DeleteStudentPlanWritingSnapshotAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        Guid snapshotId,
        string currentSchoolYear,
        string? eTag,
        CancellationToken cancellationToken = default);

    Task<StudentPlanWritingSnapshotContent> GetStudentPlanWritingSnapshotContentAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        Guid snapshotId,
        bool image,
        CancellationToken cancellationToken = default);

    Task<StudentPlanTeacherCommentsResponse> GetStudentPlanTeacherCommentsAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        CancellationToken cancellationToken = default);

    Task<StudentPlanTeacherCommentsResponse> CreateStudentPlanTeacherCommentAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        string currentSchoolYear,
        StudentPlanTeacherCommentCommand command,
        CancellationToken cancellationToken = default);

    Task<StudentPlanTeacherCommentsResponse> UpdateStudentPlanTeacherCommentAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        Guid commentId,
        string currentSchoolYear,
        StudentPlanTeacherCommentCommand command,
        CancellationToken cancellationToken = default);

    Task<StudentPlanTeacherCommentsResponse> DeleteStudentPlanTeacherCommentAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        Guid commentId,
        string currentSchoolYear,
        string? eTag,
        CancellationToken cancellationToken = default);

    Task<StudentPlanInterventionsResponse> GetStudentPlanInterventionsAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        CancellationToken cancellationToken = default);

    Task<StudentPlanInterventionOptionsResponse> GetStudentPlanInterventionOptionsAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        CancellationToken cancellationToken = default);

    Task<StudentPlanInterventionsResponse> CreateStudentPlanInterventionAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        string currentSchoolYear,
        StudentPlanInterventionCommand command,
        CancellationToken cancellationToken = default);

    Task<StudentPlanInterventionsResponse> UpdateStudentPlanInterventionAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        Guid interventionId,
        string currentSchoolYear,
        StudentPlanInterventionCommand command,
        CancellationToken cancellationToken = default);

    Task<StudentPlanInterventionsResponse> DeleteStudentPlanInterventionAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        Guid interventionId,
        string currentSchoolYear,
        string? eTag,
        CancellationToken cancellationToken = default);

    Task<StudentPlanSignaturesResponse> SaveStudentPlanSignatureTrackingAsync(DataverseAccessContext accessContext,
        string? developmentRole, bool isDeveloper, Guid teacherSectionId, Guid studentId, Guid planId,
        StudentPlanSignatureTrackingCommand command, CancellationToken cancellationToken = default);

    Task<StudentPlanSignaturesResponse> GetStudentPlanSignaturesAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        CancellationToken cancellationToken = default);

    Task<StudentPlanSignatureOptionsResponse> GetStudentPlanSignatureOptionsAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        CancellationToken cancellationToken = default);

    Task<StudentPlanSignaturesResponse> CreateStudentPlanSignatureAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        string currentSchoolYear,
        StudentPlanSignatureCommand command,
        CancellationToken cancellationToken = default);

    Task<StudentPlanSignaturesResponse> UpdateStudentPlanSignatureAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        Guid signatureId,
        string currentSchoolYear,
        StudentPlanSignatureCommand command,
        CancellationToken cancellationToken = default);

    Task<StudentPlanSignaturesResponse> ReorderStudentPlanSignaturesAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        string currentSchoolYear,
        StudentPlanSignatureOrderCommand command,
        CancellationToken cancellationToken = default);

    Task<StudentPlanSignaturesResponse> DeleteStudentPlanSignatureAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        Guid signatureId,
        string currentSchoolYear,
        string? eTag,
        CancellationToken cancellationToken = default);

    Task<StudentPlanCodingResponse> GetStudentPlanCodingAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        CancellationToken cancellationToken = default);

    Task<StudentPlanCodingResponse> UpdateStudentPlanCodingAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        StudentPlanCodingCommand command,
        string eTag,
        CancellationToken cancellationToken = default);

    Task<StudentPlanExternalTeamResponse> GetStudentPlanExternalTeamAsync(DataverseAccessContext accessContext,
        string? developmentRole, bool isDeveloper, Guid teacherSectionId, Guid studentId, Guid planId, string currentSchoolYear,
        CancellationToken cancellationToken = default) => throw new NotSupportedException("External team members are not configured.");

    Task<StudentPlanExternalTeamResponse> ChangeStudentPlanExternalTeamAsync(DataverseAccessContext accessContext,
        string? developmentRole, bool isDeveloper, Guid teacherSectionId, Guid studentId, Guid planId, string currentSchoolYear,
        StudentPlanExternalTeamChange command, CancellationToken cancellationToken = default) => throw new NotSupportedException("External team members are not configured.");

    Task<IReadOnlyList<StudentPlanDocument>> GetStudentPlanDocumentsAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        CancellationToken cancellationToken = default);

    Task<StudentPlanDocument> SaveStudentPlanDocumentAsync(DataverseAccessContext accessContext,
        string? developmentRole, bool isDeveloper, Guid teacherSectionId, Guid studentId, Guid planId,
        StudentPlanComposedDocument document, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Saving composed plans is not configured.");

    Task<StudentPlanDocument> UploadStudentPlanDocumentAsync(DataverseAccessContext accessContext,
        string? developmentRole, bool isDeveloper, Guid teacherSectionId, Guid studentId, Guid planId,
        StudentPlanDocumentUpload document, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Document uploads are not configured.");

    Task<StudentPlanDocumentContent> GetStudentPlanDocumentContentAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        Guid documentId,
        CancellationToken cancellationToken = default);

    Task<StudentPlanModulesResponse> UpdateStudentPlanConsentSupportAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        StudentPlanConsentSupportCommand command,
        string eTag,
        CancellationToken cancellationToken = default);

    Task<StudentPlanModulesResponse> UpdateStudentPlanAttendanceAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        StudentPlanAttendanceCommand command,
        string eTag,
        CancellationToken cancellationToken = default);

    Task<StudentPlanModulesResponse> UpdateStudentPlanSignatureDetailsAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        StudentPlanSignatureDetailsCommand command,
        string eTag,
        CancellationToken cancellationToken = default);

    Task<StudentPlanModulesResponse> AddStudentPlanModuleAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        Guid moduleId,
        string eTag,
        CancellationToken cancellationToken = default);

    Task<StudentPlanModulesResponse> RemoveStudentPlanModuleAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid planId,
        Guid moduleId,
        string eTag,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TosrecReferenceOption>> GetTosrecReferenceOptionsAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        int period,
        CancellationToken cancellationToken = default);

    Task CreateTosrecAssessmentAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        string currentSchoolYear,
        TosrecAssessmentCommand command,
        CancellationToken cancellationToken = default);

    Task UpdateTosrecAssessmentAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid assessmentId,
        string currentSchoolYear,
        int? currentPeriod,
        TosrecAssessmentCommand command,
        CancellationToken cancellationToken = default);

    Task DeleteTosrecAssessmentAsync(
        DataverseAccessContext accessContext,
        string? developmentRole,
        bool isDeveloper,
        Guid teacherSectionId,
        Guid studentId,
        Guid assessmentId,
        string currentSchoolYear,
        string? eTag,
        CancellationToken cancellationToken = default);
    Task<StudentPlanStrengthsResponse> GetStudentPlanStrengthsAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid teacherSectionId, Guid studentId, Guid planId, string currentSchoolYear,
        CancellationToken cancellationToken = default);

    Task<StudentPlanStrengthsResponse> SaveStudentPlanStrengthAsync(
        DataverseAccessContext accessContext, string? developmentRole, bool isDeveloper,
        Guid teacherSectionId, Guid studentId, Guid planId, Guid? strengthId,
        string currentSchoolYear, StudentPlanStrengthCommand command,
        CancellationToken cancellationToken = default);
}
