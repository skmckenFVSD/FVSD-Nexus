using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Documents;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.IO;
using System.Text.Json;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanCommentsPrintTests
{
    [Theory]
    [InlineData(false, false)] [InlineData(false, true)]
    [InlineData(true, false)] [InlineData(true, true)]
    public void Commentary_follows_Complexity_on_a_new_page_and_attachments_follow_all_comments(bool compressed, bool inline)
    {
        var groups = StudentPlanBehaviourPlanPrintSamples.Commentary(inline);
        Assert.Equal(["Strengths", "Behaviour Plan", StudentPlanCommentsPrintBlock.ModuleName, "Attachments"],
            groups.SelectMany(group => group.Blocks).Select(block => block.Name));
        var doc = StudentPlanPdfCompiler.BuildComposedBuilder(StudentPlanOpeningPageSamples.Create(0), compressed, groups, out var printed);
        var ddl = DdlWriter.WriteToString(doc);
        Assert.True(ddl.IndexOf("Complexity", StringComparison.Ordinal) < ddl.IndexOf("Commentary", StringComparison.Ordinal));
        Assert.True(ddl.IndexOf("Commentary", StringComparison.Ordinal) < ddl.IndexOf("General Comments: Comment 1", StringComparison.Ordinal));
        Assert.True(ddl.IndexOf("General Comments: Comment 1", StringComparison.Ordinal) < ddl.IndexOf("MISSING SAMPLE COMMENT", StringComparison.Ordinal));
        Assert.Equal(inline, ddl.IndexOf("BEHAVIOUR ASSIGNED COMMENT", StringComparison.Ordinal) < ddl.IndexOf("Commentary", StringComparison.Ordinal));
        var elements = doc.LastSection.Elements.Cast<DocumentObject>().ToArray();
        var commentElements = printed.Single(block => block.Name == StudentPlanCommentsPrintBlock.ModuleName).Elements;
        var start = Array.FindIndex(elements, element => commentElements.Contains(element));
        Assert.True(start > 0);
        Assert.IsType<PageBreak>(elements[start - 1]);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Collected_comments_require_a_page_start_despite_old_false_preferences(bool compressed)
    {
        var access = new DataverseAccessContext(true, Guid.NewGuid(), null, "teacher@example.test", null, "Teacher", "Teacher", false, true, false, null, null);
        var comments = StudentPlanCommentsPrintSamples.Module(Guid.NewGuid(), StudentPlanCommentsPrintBlock.ModuleName, 6);
        var plan = new StudentPlanModulesResponse(Guid.NewGuid(), "v1", StudentPlanOpeningPageSamples.Create(0).Details, [comments]);
        var source = StudentPlanPdfSource.Create(access, null, false, Guid.NewGuid(), Guid.NewGuid(), plan,
            new(null, null, Compressed: compressed, PageBreakOverrides: new Dictionary<Guid, bool> { [comments.Id] = false }));
        Assert.Contains(comments.Id, source.PageBreakBeforeModuleIds);
    }

    [Theory]
    [InlineData(false, false, false)] [InlineData(false, false, true)]
    [InlineData(false, true, false)] [InlineData(false, true, true)]
    [InlineData(true, false, false)] [InlineData(true, false, true)]
    [InlineData(true, true, false)] [InlineData(true, true, true)]
    public void Placement_preserves_comments_once_numbering_details_and_exact_section_ownership(bool compressed, bool inline, bool details)
    {
        var modules = StudentPlanCommentsPrintSamples.Modules;
        var source = StudentPlanCommentsPrintSamples.Create();
        var prepared = StudentPlanCommentsPrintBlock.Prepare(source, modules);
        Assert.Equal(7, prepared.Count);
        Assert.Equal(1, prepared.Single(comment => comment.Record.CommentsAndNextSteps.Contains("EMPOWER NEWER")).Number);
        Assert.Equal(2, prepared.Single(comment => comment.Record.CommentsAndNextSteps.Contains("EMPOWER OLDER")).Number);
        var parents = StudentPlanCommentsPrintSamples.Parents();
        var commentsModule = modules.Single(module => module.Id == StudentPlanCommentsPrintSamples.CommentsId);
        var blocks = StudentPlanCommentsPrintBlock.Place(parents, commentsModule, prepared, inline, details, requestedBreak: true);
        Assert.Equal(!inline, blocks[commentsModule.Id].BreakBefore);
        Assert.Equal(3, parents.Count); // Placement never changes the original builders or saved options.
        var groups = StudentPlanPrintComposition.Compose(StudentPlanDocumentSections.Compose(modules), blocks);
        var doc = StudentPlanPdfCompiler.BuildComposedBuilder(StudentPlanOpeningPageSamples.Create(0), compressed, groups, out _);
        var ddl = DdlWriter.WriteToString(doc);
        Assert.DoesNotContain("HIDDEN COMMENT", ddl);
        foreach (var marker in new[] { "EMPOWER NEWER", "EMPOWER OLDER", "SCREENER COMMENT", "GENERAL COMMENT", "GENERAL OLDER", "UNPRINTED COMMENT", "UNKNOWN COMMENT" })
        {
            Assert.Contains(marker, ddl);
            Assert.Equal(details, ddl.Contains("OBSERVATION " + marker, StringComparison.Ordinal));
        }
        Assert.Equal(details, ddl.Contains("Additional Observations", StringComparison.Ordinal));
        Assert.Contains("General Comments: Comment 1", ddl);
        Assert.Contains("General Comments: Comment 2", ddl);
        Assert.Contains("Unprinted Section: Comment 1", ddl);
        Assert.Contains("Unavailable Section: Comment 1", ddl);
        Assert.Equal(!inline, ddl.Contains("Empower Reading: Comment 1", StringComparison.Ordinal));
        Assert.True(ddl.IndexOf("EMPOWER TABLE END", StringComparison.Ordinal) < ddl.IndexOf("EMPOWER NEWER", StringComparison.Ordinal));
        Assert.Equal(inline, ddl.IndexOf("EMPOWER OLDER", StringComparison.Ordinal) < ddl.IndexOf("SCREENERS TABLE END", StringComparison.Ordinal));
        Assert.Contains("Date of Comment:", ddl);
        Assert.Contains("Added By:", ddl);
        Assert.DoesNotContain("Old Empower label", ddl);
    }

    [Fact]
    public void All_assigned_comments_inline_omit_the_empty_main_block_and_cannot_route_by_name()
    {
        var modules = StudentPlanCommentsPrintSamples.Modules;
        var commentsModule = modules.Single(module => module.Id == StudentPlanCommentsPrintSamples.CommentsId);
        var prepared = StudentPlanCommentsPrintBlock.Prepare(StudentPlanCommentsPrintSamples.Create("all-inline"), modules);
        var placed = StudentPlanCommentsPrintBlock.Place(StudentPlanCommentsPrintSamples.Parents(), commentsModule, prepared, true, false, true);
        Assert.False(placed.ContainsKey(commentsModule.Id));
        var fakeParentId = Guid.NewGuid();
        var sameName = new Dictionary<Guid, StudentPlanBodyPrintBlock> { [fakeParentId] = new("Empower Reading", false, (section, _) => section.AddParagraph("OTHER GUID")) };
        placed = StudentPlanCommentsPrintBlock.Place(sameName, commentsModule, prepared, true, false, true);
        Assert.True(placed.ContainsKey(commentsModule.Id));
        var doc = new Document(); placed[fakeParentId].Append(doc.AddSection(), StudentPlanPrintLayout.Full);
        Assert.DoesNotContain("EMPOWER NEWER", DdlWriter.WriteToString(doc));
    }

    [Fact]
    public void Empty_and_long_data_keeps_real_content_and_sanitizes_markup()
    {
        var modules = StudentPlanCommentsPrintSamples.Modules;
        foreach (var details in new[] { false, true })
        {
            var entries = StudentPlanCommentsPrintBlock.Prepare(StudentPlanCommentsPrintSamples.Create("long"), modules);
            var doc = new Document();
            StudentPlanCommentsPrintBlock.Append(doc.AddSection(), entries, StudentPlanPrintLayout.Compressed, details, false, "");
            var ddl = DdlWriter.WriteToString(doc);
            Assert.Contains("LONG COMMENT 089", ddl);
            Assert.Equal(details, ddl.Contains("LONG OBSERVATION 069", StringComparison.Ordinal));
        }
        var empty = new Document();
        StudentPlanCommentsPrintBlock.Append(empty.AddSection(), [], StudentPlanPrintLayout.Full, false, false, "");
        Assert.Contains("No comments are included", DdlWriter.WriteToString(empty));
        var original = StudentPlanCommentsPrintSamples.Create("general").Comments[0];
        var unsafeText = original with { CommentsAndNextSteps = "<p>Retain <strong>evidence</strong></p><script>UNSAFE SCRIPT</script><img src='https://invalid.test/image'>" };
        var safe = new Document();
        StudentPlanCommentsPrintBlock.Append(safe.AddSection(), [new(unsafeText, 1, "General Comments")], StudentPlanPrintLayout.Full, false, false, "");
        var result = DdlWriter.WriteToString(safe);
        Assert.Contains("evidence", result);
        Assert.DoesNotContain("UNSAFE SCRIPT", result);
        Assert.DoesNotContain("invalid.test", result);
    }

    [Fact]
    public void General_comments_are_read_and_writable_without_an_assigned_section()
    {
        using var json = JsonDocument.Parse($$"""{"value":[{"activityid":"{{Guid.NewGuid()}}","description":"General text","fvsd_includeinexport":true},{"description":"No activity identity"}]}""");
        var general = Assert.Single(DataverseAssessmentWorkspaceClient.ParseStudentPlanTeacherComments(json.RootElement));
        Assert.Null(general.SectionId);
        Assert.Equal("General Comments", general.SectionName);
        var modules = StudentPlanCommentsPrintSamples.Modules;
        DataverseAssessmentWorkspaceClient.ValidateStudentPlanTeacherCommentCommand(new(null, new(2026, 12, 11), "General text", null, true), modules);
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.ValidateStudentPlanTeacherCommentCommand(new(Guid.Empty, new(2026, 12, 11), "Text", null, true), modules));
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.ValidateStudentPlanTeacherCommentCommand(new(null, new(2026, 12, 11), "Text", null, true), []));
        var payload = new Dictionary<string, object?>();
        DataverseAssessmentWorkspaceClient.ApplyTeacherCommentSection(payload, "fvsd_section", null, true);
        Assert.Empty(payload);
        DataverseAssessmentWorkspaceClient.ApplyTeacherCommentSection(payload, "fvsd_section", null, false);
        Assert.Null(payload["fvsd_section@odata.bind"]);
        DataverseAssessmentWorkspaceClient.ApplyTeacherCommentSection(payload, "fvsd_section", StudentPlanCommentsPrintSamples.EmpowerId, false);
        Assert.Contains(StudentPlanCommentsPrintSamples.EmpowerId.ToString("D"), Assert.IsType<string>(payload["fvsd_section@odata.bind"]));
    }

    [Fact]
    public void Inline_defaults_off_is_scoped_to_printed_comments_and_suppresses_its_page_split()
    {
        var access = new DataverseAccessContext(true, Guid.NewGuid(), null, "teacher@example.test", null, "Teacher", "Teacher", false, true, false, null, null);
        var comments = StudentPlanCommentsPrintSamples.Modules.Single(module => module.Id == StudentPlanCommentsPrintSamples.CommentsId) with { CompiledPageBreak = true };
        var student = StudentPlanCommentsPrintSamples.Module(Guid.NewGuid(), "Student Details", 0);
        var plan = new StudentPlanModulesResponse(Guid.NewGuid(), "v1", StudentPlanOpeningPageSamples.Create(0).Details, [student, comments]);
        StudentPlanPdfSource Source(StudentPlanPreviewOptions options) => StudentPlanPdfSource.Create(access, null, false, Guid.NewGuid(), Guid.NewGuid(), plan, options);
        Assert.False(Source(new(null, null)).CommentsInline);
        Assert.Contains(comments.Id, Source(new(null, null)).PageBreakBeforeModuleIds);
        var inline = Source(new(null, null, PageBreakOverrides: new Dictionary<Guid, bool> { [comments.Id] = true }, CommentsInline: true));
        Assert.True(inline.CommentsInline);
        Assert.DoesNotContain(comments.Id, inline.PageBreakBeforeModuleIds);
        Assert.False(Source(new([comments.Id], null, CommentsInline: true)).CommentsInline);
    }
}
