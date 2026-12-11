using System.Net;
using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Documents;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.IO;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanWritingSnapshotPrintTests
{
    // The licensed decoder is exercised by the Development PDF proofs. These
    // routing tests inject prepared-media outcomes and require no private key.
    private static Task<IReadOnlyList<StudentPlanPreparedSnapshot>> Prepare(
        IReadOnlyList<StudentPlanWritingSnapshotRecord> snapshots, bool atEnd,
        Func<StudentPlanWritingSnapshotRecord, bool, CancellationToken, Task<StudentPlanWritingSnapshotContent>> load,
        CancellationToken token, bool wordOnlyAtEnd = false) => StudentPlanWritingSnapshotMedia.PrepareAsync(snapshots, atEnd, load, token, InspectFixture, wordOnlyAtEnd);

    private static (IReadOnlyList<StudentPlanSnapshotMediaPage> Pages, string? Reason) InspectFixture(StudentPlanWritingSnapshotContent file)
    {
        if (file.FileName.EndsWith(".png", StringComparison.Ordinal))
            return ([new(file.Content, file.FileName, false, 1, 1, 840, 520)], null);
        if (file.FileName == "synthetic-sample.pdf")
            return ([new(file.Content, file.FileName, true, 1, 2, 420, 300), new(file.Content, file.FileName, true, 2, 2, 300, 420)], null);
        return ([], file.FileName.EndsWith(".docx", StringComparison.Ordinal) ? "Unsupported file format." : "The file could not be displayed.");
    }

    [Theory]
    [InlineData("")]
    [InlineData("PK fake Word document")]
    [InlineData("%PDF-1.7 unreadable")]
    public void Empty_unsupported_and_unreadable_files_become_explicit_fallbacks(string content)
    {
        var (pages, reason) = StudentPlanWritingSnapshotMedia.Inspect(new(System.Text.Encoding.ASCII.GetBytes(content), "application/pdf", "sample"));
        Assert.Empty(pages);
        Assert.False(string.IsNullOrWhiteSpace(reason));
    }

    [Fact]
    public async Task Automatic_placement_numbers_exported_snapshots_in_evidence_order_and_moves_only_unavailable_samples()
    {
        var sample = StudentPlanWritingSnapshotSamples.Create();
        var entries = await Prepare(sample.Snapshots, false, StudentPlanWritingSnapshotSamples.Load, CancellationToken.None);
        Assert.Equal([1, 2, 3, 4, 5, 6], entries.Select(entry => entry.Number));
        Assert.Equal([1, 2, 3, 4, 5, 6], entries.Select(entry => entry.Snapshot.CommentDate!.Value.Day));
        Assert.True(entries[0].Snapshot.IncludeInExport);
        Assert.False(entries[0].AtEnd);
        Assert.False(entries[1].AtEnd);
        Assert.Equal(2, entries[1].Pages.Count);
        Assert.All(entries.Skip(2), entry => { Assert.True(entry.AtEnd); Assert.Empty(entry.Pages); Assert.NotNull(entry.UnavailableReason); });
        Assert.Contains("No sample", entries[2].UnavailableReason);
        Assert.Contains("Word documents", entries[3].UnavailableReason);
        Assert.Contains("could not", entries[4].UnavailableReason);
        Assert.Contains("could not be loaded", entries[5].UnavailableReason);
    }

    [Fact]
    public async Task Arrow_moves_all_entries_without_changing_numbering_or_discarding_renderable_content()
    {
        var sample = StudentPlanWritingSnapshotSamples.Create();
        var entries = await Prepare(sample.Snapshots, true, StudentPlanWritingSnapshotSamples.Load, CancellationToken.None);
        Assert.All(entries, entry => Assert.True(entry.AtEnd));
        Assert.Equal([1, 2, 3, 4, 5, 6], entries.Select(entry => entry.Number));
        Assert.Single(entries[0].Pages);
        Assert.Equal(2, entries[1].Pages.Count);
        Assert.All(entries, entry => Assert.Same(sample.Snapshots.Single(snapshot => snapshot.Id == entry.Snapshot.Id), entry.Snapshot));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Word_only_placement_keeps_other_snapshots_inline_and_moves_Word_after_comments(bool compressed)
    {
        var entries = await Prepare(StudentPlanWritingSnapshotSamples.Create().Snapshots, false,
            StudentPlanWritingSnapshotSamples.Load, CancellationToken.None, wordOnlyAtEnd: true);
        Assert.Equal([1, 2, 3, 4, 5, 6], entries.Select(entry => entry.Number));
        Assert.Equal(4, Assert.Single(entries, entry => entry.AtEnd).Number);
        Assert.Single(entries[0].Pages);
        Assert.Equal(2, entries[1].Pages.Count);
        Assert.All(entries.Where(entry => entry.Number is 3 or 5 or 6), entry => {
            Assert.False(entry.AtEnd);
            Assert.NotNull(entry.UnavailableReason);
        });
        Assert.Contains("Attach the original document separately", entries[3].UnavailableReason);
        var groups = StudentPlanWritingSnapshotPrintBlock.WithAttachments([
            new("Writing", [new("Writing Snapshot", false, (section, layout) =>
                StudentPlanWritingSnapshotPrintBlock.Append(section, entries.Where(entry => !entry.AtEnd).ToArray(), layout, ""))]),
            new("Teacher Comments", [new("Teacher Comments", false, (section, _) => section.AddParagraph("FINAL TEACHER COMMENTS"))])
        ], entries.Where(entry => entry.AtEnd).ToArray());
        var document = StudentPlanPdfCompiler.BuildComposedBuilder(StudentPlanOpeningPageSamples.Create(0), compressed, groups, out _);
        var ddl = DdlWriter.WriteToString(document);
        Assert.True(ddl.IndexOf("MISSING SAMPLE COMMENT", StringComparison.Ordinal) < ddl.IndexOf("FINAL TEACHER COMMENTS", StringComparison.Ordinal));
        Assert.True(ddl.IndexOf("FINAL TEACHER COMMENTS", StringComparison.Ordinal) < ddl.IndexOf("WORD FILE COMMENT", StringComparison.Ordinal));
        var allAtEnd = await Prepare(StudentPlanWritingSnapshotSamples.Create().Snapshots, true,
            StudentPlanWritingSnapshotSamples.Load, CancellationToken.None, wordOnlyAtEnd: true);
        Assert.All(allAtEnd, entry => Assert.True(entry.AtEnd));
    }

    [Theory]
    [InlineData("SAMPLE.DOCX", "application/octet-stream", true)]
    [InlineData("sample.doc", null, true)]
    [InlineData("sample.docm", null, true)]
    [InlineData("download", "application/msword; charset=binary", true)]
    [InlineData(null, "application/vnd.openxmlformats-officedocument.wordprocessingml.document", true)]
    [InlineData("sample.docx.pdf", "application/pdf", false)]
    [InlineData("sample.png", "image/png", false)]
    public void Word_detection_uses_filename_or_download_content_type(string? name, string? mime, bool expected) =>
        Assert.Equal(expected, StudentPlanWritingSnapshotMedia.IsWordDocument(name, mime));

    [Fact]
    public async Task Word_only_placement_recognises_download_metadata_and_preserves_image_fallbacks()
    {
        var record = StudentPlanWritingSnapshotSamples.Create().Snapshots.First() with {
            HasWritingSampleFile = true, HasWritingSampleImage = true, WritingSampleFileName = null
        };
        var entries = await Prepare([record], false, (_, image, _) => Task.FromResult(new StudentPlanWritingSnapshotContent(
            [80, 75], image ? "image/png" : "application/msword", image ? "preview.png" : "download")),
            CancellationToken.None, wordOnlyAtEnd: true);
        Assert.True(Assert.Single(entries).AtEnd);
        Assert.Equal("preview.png", Assert.Single(entries[0].Pages).FileName);
        var missingWord = record with { WritingSampleFileName = "sample.docx", HasWritingSampleImage = false };
        entries = await Prepare([missingWord], false, (_, _, _) => throw new HttpRequestException("Missing", null, HttpStatusCode.NotFound),
            CancellationToken.None, wordOnlyAtEnd: true);
        Assert.True(Assert.Single(entries).AtEnd);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task Attachment_authorization_failure_is_not_hidden_as_a_missing_sample(HttpStatusCode status)
    {
        var snapshot = StudentPlanWritingSnapshotSamples.Create().Snapshots.First(snapshot => snapshot.HasWritingSampleFile);
        await Assert.ThrowsAsync<HttpRequestException>(() => Prepare([snapshot], false,
            (_, _, _) => throw new HttpRequestException("Denied", null, status), CancellationToken.None));
    }

    [Fact]
    public async Task Missing_files_do_not_trigger_reads_and_cancellation_and_plan_access_errors_propagate()
    {
        var sample = StudentPlanWritingSnapshotSamples.Create();
        var missing = sample.Snapshots.Single(snapshot => !snapshot.HasWritingSampleFile && !snapshot.HasWritingSampleImage);
        var entries = await Prepare([missing], false, (_, _, _) => throw new InvalidOperationException("No file read expected"), CancellationToken.None);
        Assert.True(Assert.Single(entries).AtEnd);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Prepare(sample.Snapshots, false,
            StudentPlanWritingSnapshotSamples.Load, new CancellationToken(canceled: true)));
        var attached = sample.Snapshots.First(snapshot => snapshot.HasWritingSampleFile);
        await Assert.ThrowsAsync<AssessmentWorkspaceAccessException>(() => Prepare([attached], false,
            (_, _, _) => throw new AssessmentWorkspaceAccessException("Other plan"), CancellationToken.None));
    }

    [Fact]
    public async Task Legacy_image_can_supply_the_sample_when_an_older_file_representation_is_unreadable()
    {
        var entry = StudentPlanWritingSnapshotSamples.Create().Snapshots.First() with { HasWritingSampleImage = true, HasWritingSampleFile = true };
        var entries = await Prepare([entry], false, (_, image, _) => Task.FromResult(
            new StudentPlanWritingSnapshotContent(image ? StudentPlanWritingSnapshotSamples.Png : [80, 75], "application/octet-stream", image ? "preview.png" : "sample.docx")), CancellationToken.None);
        Assert.False(Assert.Single(entries).AtEnd);
        Assert.Equal("preview.png", Assert.Single(entries[0].Pages).FileName);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Comments_and_attribution_stay_with_samples_and_attachments_are_last_after_comments(bool compressed)
    {
        var entries = await Prepare(StudentPlanWritingSnapshotSamples.Create().Snapshots, false,
            StudentPlanWritingSnapshotSamples.Load, CancellationToken.None);
        var inline = entries.Where(entry => !entry.AtEnd).ToArray();
        var atEnd = entries.Where(entry => entry.AtEnd).ToArray();
        StudentPlanBodyPrintBlock writing = new("Writing Snapshot", false,
            (section, layout) => StudentPlanWritingSnapshotPrintBlock.Append(section, inline, layout, "Saved description"));
        StudentPlanBodyPrintBlock comments = new("Teacher Comments and Notes", false, (section, _) => section.AddParagraph("Last teacher comments"));
        var groups = StudentPlanWritingSnapshotPrintBlock.WithAttachments([StudentPlanElaPrintBlock.Compose([writing]), new("Teacher Comments", [comments])], atEnd);
        Assert.Equal("Attachments", groups.Last().Name);
        Assert.False(StudentPlanWritingSnapshotPrintBlock.WithAttachments([], atEnd, breakBefore: false).Single().Blocks.Single().BreakBefore);
        var doc = StudentPlanPdfCompiler.BuildComposedBuilder(StudentPlanOpeningPageSamples.Create(0) with { IncludeSignatures = false }, compressed, groups, out var printed);
        var ddl = DdlWriter.WriteToString(doc);
        Assert.Equal(["Writing Snapshot", "Teacher Comments and Notes", "Attachments"], printed.Select(block => block.Name));
        Assert.True(ddl.IndexOf("INLINE IMAGE COMMENT", StringComparison.Ordinal) < ddl.IndexOf("Last teacher comments", StringComparison.Ordinal));
        Assert.True(ddl.IndexOf("Last teacher comments", StringComparison.Ordinal) < ddl.IndexOf("MISSING SAMPLE COMMENT", StringComparison.Ordinal));
        foreach (var text in new[] { "Attachment 1", "Attachment 6", "Evidence Date:", "Added By:", "Synthetic Teacher", "Saved description", "synthetic-sample.docx" })
            Assert.Contains(text, ddl);
        Assert.Contains("Bold = true", ddl);
        Assert.Equal(3, doc.Sections.Cast<Section>().SelectMany(section => section.Elements.Cast<DocumentObject>())
            .Count(element => element.Tag is StudentPlanSnapshotMediaSlot));
        Assert.DoesNotContain("Included in export", ddl);
    }

    [Fact]
    public void Empty_snapshot_section_has_a_clear_message_and_does_not_add_attachments()
    {
        var document = new Document();
        StudentPlanWritingSnapshotPrintBlock.Append(document.AddSection(), [], StudentPlanPrintLayout.Full, "");
        Assert.Contains("No writing snapshots are included in this export.", DdlWriter.WriteToString(document));
        Assert.Empty(StudentPlanWritingSnapshotPrintBlock.WithAttachments([], []));
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, true)]
    public async Task Each_attached_snapshot_starts_a_page_independently_of_profile_module_break_and_placement(
        bool compressed, bool requestedBreak, bool attachments)
    {
        var entries = await Prepare(StudentPlanWritingSnapshotSamples.Create().Snapshots, false,
            StudentPlanWritingSnapshotSamples.Load, CancellationToken.None);
        StudentPlanBodyPrintBlock[] blocks = [
            new("Previous module", false, (section, _) => section.AddParagraph("PREVIOUS MODULE CONTENT")),
            new("Writing Snapshot", requestedBreak, (section, layout) =>
                StudentPlanWritingSnapshotPrintBlock.Append(section, entries, layout, "Saved introduction", attachments))
        ];
        var document = StudentPlanPdfCompiler.BuildBuilder(StudentPlanOpeningPageSamples.Create(0), compressed, blocks, out _);
        var elements = document.LastSection.Elements.Cast<DocumentObject>().ToList();
        int LabelIndex(int number) => elements.FindIndex(element => element is Paragraph paragraph
            && paragraph.Elements.OfType<Text>().Any(text => text.Content == $"Attachment {number}"));
        foreach (var number in new[] { 2, 4, 5, 6 })
            Assert.IsType<PageBreak>(elements[LabelIndex(number) - 1]);
        Assert.IsNotType<PageBreak>(elements[LabelIndex(3) - 1]); // No attached file or image.
        var title = elements.FindIndex(element => element is MigraDoc.DocumentObjectModel.Tables.Table table
            && table.Rows.Count == 1 && table.Rows[0][0].Elements.OfType<Paragraph>()
                .Any(paragraph => paragraph.Elements.OfType<Text>().Any(text => text.Content == "  " + (attachments ? "Attachments" : "Writing Snapshot"))));
        Assert.IsType<PageBreak>(elements[title - 1]);
        // Opening boundary + first sample + four subsequent attached samples.
        Assert.Equal(6, elements.OfType<PageBreak>().Count());
        Assert.DoesNotContain(elements.Zip(elements.Skip(1)), pair => pair.First is PageBreak && pair.Second is PageBreak);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_fresh_section_or_existing_page_break_does_not_gain_a_duplicate_break(bool existingBreak)
    {
        var entries = await Prepare(StudentPlanWritingSnapshotSamples.Create().Snapshots, false,
            StudentPlanWritingSnapshotSamples.Load, CancellationToken.None);
        var document = new Document();
        var section = document.AddSection();
        if (existingBreak) section.AddPageBreak();
        StudentPlanWritingSnapshotPrintBlock.Append(section, [entries[0]], StudentPlanPrintLayout.Compressed, "Saved introduction");
        Assert.Equal(existingBreak ? 1 : 0, section.Elements.OfType<PageBreak>().Count());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_mandatory_sample_boundary_replaces_in_flow_spacing_instead_of_stranding_it(bool compressed)
    {
        var entries = await Prepare(StudentPlanWritingSnapshotSamples.Create().Snapshots, false,
            StudentPlanWritingSnapshotSamples.Load, CancellationToken.None);
        StudentPlanBodyPrintBlock[] blocks = [
            new("Previous module", false, (section, _) => section.AddParagraph("Previous comments")),
            new("Attachments", false, (section, layout) => StudentPlanWritingSnapshotPrintBlock.Append(section, [entries[0]], layout, "Sample introduction", true))
        ];
        var document = StudentPlanPdfCompiler.BuildBuilder(StudentPlanOpeningPageSamples.Create(0), compressed, blocks, out _);
        Assert.DoesNotContain(document.LastSection.Elements.Cast<DocumentObject>(), element => ReferenceEquals(element.Tag, StudentPlanPrintStyles.FlowBlockGapTag));
        Assert.Equal(2, document.LastSection.Elements.OfType<PageBreak>().Count());
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, false)]
    [InlineData(false, false, true)]
    [InlineData(true, false, true)]
    public async Task Export_flag_filters_before_file_reads_numbering_page_breaks_and_all_placement_modes(
        bool compressed, bool allAtEnd, bool wordOnly)
    {
        var snapshots = StudentPlanWritingSnapshotSamples.Create().Snapshots.Select(snapshot => snapshot with {
            IncludeInExport = snapshot.CommentDate!.Value.Day is 2 or 5 or 6
        }).ToArray();
        var loaded = new List<Guid>();
        var entries = await Prepare(snapshots, allAtEnd, (snapshot, image, token) => {
            Assert.True(snapshot.IncludeInExport);
            loaded.Add(snapshot.Id);
            return StudentPlanWritingSnapshotSamples.Load(snapshot, image, token);
        }, CancellationToken.None, wordOnly);
        Assert.Equal([1, 2, 3], entries.Select(entry => entry.Number));
        Assert.Equal([2, 5, 6], entries.Select(entry => entry.Snapshot.CommentDate!.Value.Day));
        Assert.Equal(entries.Select(entry => entry.Snapshot.Id), loaded);
        var inline = entries.Where(entry => !entry.AtEnd).ToArray();
        var groups = StudentPlanWritingSnapshotPrintBlock.WithAttachments([
            new("Writing", [new("Writing Snapshot", false, (section, layout) =>
                StudentPlanWritingSnapshotPrintBlock.Append(section, inline, layout, ""))])
        ], entries.Where(entry => entry.AtEnd).ToArray(), breakBefore: false);
        var doc = StudentPlanPdfCompiler.BuildComposedBuilder(StudentPlanOpeningPageSamples.Create(0), compressed, groups, out _);
        var ddl = DdlWriter.WriteToString(doc);
        foreach (var excluded in new[] { "INLINE IMAGE COMMENT", "MISSING SAMPLE COMMENT", "WORD FILE COMMENT", "synthetic-sample.docx" })
            Assert.DoesNotContain(excluded, ddl);
        foreach (var included in new[] { "INLINE PDF COMMENT", "UNREADABLE FILE COMMENT", "UNAVAILABLE FILE COMMENT" })
            Assert.Contains(included, ddl);
        Assert.DoesNotContain("Attachment 4", ddl);
    }

    [Fact]
    public async Task No_exported_snapshots_loads_no_files_or_attachment_pages()
    {
        var snapshots = StudentPlanWritingSnapshotSamples.Create().Snapshots.Select(snapshot => snapshot with { IncludeInExport = false }).ToArray();
        var entries = await Prepare(snapshots, true, (_, _, _) => throw new InvalidOperationException("Excluded file read"),
            CancellationToken.None, wordOnlyAtEnd: true);
        Assert.Empty(entries);
        Assert.Empty(StudentPlanWritingSnapshotPrintBlock.WithAttachments([], entries));
        var doc = new Document();
        var section = doc.AddSection();
        StudentPlanWritingSnapshotPrintBlock.Append(section, entries, StudentPlanPrintLayout.Compressed, "");
        Assert.Empty(section.Elements.OfType<PageBreak>());
        Assert.Contains("No writing snapshots are included in this export.", DdlWriter.WriteToString(doc));
    }

    [Fact]
    public void Placement_option_is_draft_only_and_cannot_load_an_excluded_writing_module()
    {
        var access = new DataverseAccessContext(true, Guid.NewGuid(), null, "teacher@example.test", null,
            "Teacher", "Teacher", false, true, false, null, null);
        StudentPlanModuleState Module(string name, int order) => new(Guid.NewGuid(), name, "General", "", "", order,
            true, true, false, false, true, null);
        var details = Module("Student Details", 1);
        var writing = Module("Writing Snapshot", 2);
        var plan = new StudentPlanModulesResponse(Guid.NewGuid(), "v1", StudentPlanOpeningPageSamples.Create(0).Details, [details, writing]);
        StudentPlanPdfSource Source(StudentPlanPreviewOptions options) => StudentPlanPdfSource.Create(access, null, false,
            Guid.NewGuid(), Guid.NewGuid(), plan, options);
        Assert.False(Source(new(null, null)).WritingSnapshotsAtEnd);
        Assert.True(Source(new(null, null, WritingSnapshotsAtEnd: true)).WritingSnapshotsAtEnd);
        Assert.False(Source(new([writing.Id], null, WritingSnapshotsAtEnd: true)).WritingSnapshotsAtEnd);
        Assert.False(Source(new(null, null)).WritingWordSnapshotsAtEnd);
        Assert.True(Source(new(null, null, WritingWordSnapshotsAtEnd: true)).WritingWordSnapshotsAtEnd);
        Assert.False(Source(new([writing.Id], null, WritingWordSnapshotsAtEnd: true)).WritingWordSnapshotsAtEnd);
        Assert.False(Source(new(null, null, WritingSnapshotsAtEnd: true, WritingWordSnapshotsAtEnd: true)).WritingWordSnapshotsAtEnd);
        Assert.True(writing.Selected);
    }
}
