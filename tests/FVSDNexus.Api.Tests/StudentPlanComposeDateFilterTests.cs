using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Documents;
using MigraDoc.DocumentObjectModel.IO;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanComposeDateFilterTests
{
    private static DateTimeOffset Date(int year, int month, int day) => new(year, month, day, 12, 0, 0, TimeSpan.Zero);
    private static StudentPlanComposeDateRange Range(int start, int end, string year = "2026 / 2027") => StudentPlanComposeDateRange.Create(year, new(start, end))!;

    [Fact]
    public void Whole_months_follow_the_IPP_year_across_December_and_include_leap_day()
    {
        Assert.Equal(new(new(2026, 9, 1), new(2027, 7, 1)), Range(0, 9));
        Assert.Equal(new(new(2026, 12, 1), new(2027, 2, 1)), Range(3, 4));
        var february = Range(5, 5, "2027-2028");
        Assert.True(february.Contains(Date(2028, 2, 29)));
        Assert.False(february.Contains(Date(2028, 3, 1)));
        Assert.False(february.Contains(Date(2028, 1, 31)));
        Assert.Equal("February 2028 – February 2028", february.Label);
        Assert.Equal(new(new(2024, 9, 1), new(2025, 7, 1)), Range(0, 9, "2024 / 2025"));
    }

    [Theory]
    [InlineData(-1, 0)] [InlineData(0, 10)] [InlineData(7, 6)]
    public void Out_of_bounds_or_crossed_handles_are_rejected(int start, int end) =>
        Assert.Throws<ArgumentException>(() => Range(start, end));

    [Theory]
    [InlineData("")] [InlineData("2026")] [InlineData("2026/2028")] [InlineData("0000/0001")] [InlineData("9999/10000")]
    public void Invalid_school_years_are_rejected_instead_of_using_the_current_year(string year) =>
        Assert.Throws<ArgumentException>(() => Range(0, 9, year));

    [Fact]
    public void Inclusive_calendar_month_boundaries_use_the_recorded_date_and_exclude_undated_entries()
    {
        var range = Range(0, 9);
        Assert.True(range.Contains(Date(2026, 9, 1)));
        Assert.True(range.Contains(new DateTimeOffset(2027, 6, 30, 23, 59, 59, TimeSpan.FromHours(-7))));
        Assert.False(range.Contains(Date(2026, 8, 31)));
        Assert.False(range.Contains(Date(2027, 7, 1)));
        Assert.False(range.Contains(null));
    }

    [Theory]
    [InlineData(9, 1, 10, 1, true)]
    [InlineData(9, 1, 9, 30, false)]
    [InlineData(10, 31, 12, 1, true)]
    [InlineData(11, 1, 12, 1, false)]
    [InlineData(9, 1, 0, 0, true)]
    [InlineData(10, 15, 0, 0, true)]
    [InlineData(11, 1, 0, 0, false)]
    [InlineData(10, 15, 10, 1, false)]
    public void Word_Study_uses_overlap_including_ongoing_terms_and_boundary_dates(int startMonth, int startDay, int endMonth, int endDay, bool included)
    {
        var range = Range(1, 1);
        Assert.Equal(included, range.Overlaps(Date(2026, startMonth, startDay), endMonth == 0 ? null : Date(2026, endMonth, endDay)));
        Assert.False(range.Overlaps(null, Date(2026, 10, 20)));
    }

    [Fact]
    public void Each_point_module_uses_its_business_date_and_preserves_export_flags_order_and_original_data()
    {
        var range = Range(1, 1);
        var before = Date(2026, 9, 30); var inside = Date(2026, 10, 31); var after = Date(2026, 11, 1);
        var orf = StudentPlanOralReadingFluencySamples.Create();
        var template = orf.Results[0];
        orf = orf with { Results = [template with { AssessmentDate = before }, template with { Id = Guid.NewGuid(), AssessmentDate = inside }, template with { AssessmentDate = after }, template with { AssessmentDate = null }] };
        var selected = Assert.Single(StudentPlanComposeDateFilter.Apply(orf, range).Results);
        Assert.Equal(inside, selected.AssessmentDate);
        Assert.Equal("First result", Assert.Single(StudentPlanOralReadingFluencyPrintBlock.Rows([selected])).ChangeLabel);
        Assert.Equal(4, orf.Results.Count);

        var strengths = StudentPlanStrengthsPrintSamples.Create();
        var strength = strengths.Strengths[0];
        strengths = strengths with { Strengths = [strength with { Date = inside, CreatedOn = before, IncludeInExport = false }, strength with { Date = before, CreatedOn = inside }] };
        Assert.False(Assert.Single(StudentPlanComposeDateFilter.Apply(strengths, range).Strengths).IncludeInExport);

        var snapshots = StudentPlanWritingSnapshotSamples.Create();
        var snapshot = snapshots.Snapshots[0];
        snapshots = snapshots with { Snapshots = [snapshot with { CommentDate = inside, CreatedOn = before }, snapshot with { CommentDate = after, CreatedOn = inside }] };
        Assert.Equal(inside, Assert.Single(StudentPlanComposeDateFilter.Apply(snapshots, range).Snapshots).CommentDate);

        var comments = StudentPlanCommentsPrintSamples.Create();
        var comment = comments.Comments[0];
        comments = comments with { Comments = [comment with { CommentDate = inside, CreatedOn = before }, comment with { CommentDate = before, CreatedOn = inside }] };
        Assert.Equal(inside, Assert.Single(StudentPlanComposeDateFilter.Apply(comments, range).Comments).CommentDate);
        Assert.Same(orf, StudentPlanComposeDateFilter.Apply(orf, null));
        Assert.Same(strengths, StudentPlanComposeDateFilter.Apply(strengths, null));
        Assert.Same(snapshots, StudentPlanComposeDateFilter.Apply(snapshots, null));
        Assert.Same(comments, StudentPlanComposeDateFilter.Apply(comments, null));
    }

    [Fact]
    public void Filter_is_carried_by_the_authorised_source_and_its_reporting_period_is_printed_in_Contents()
    {
        var access = new DataverseAccessContext(true, Guid.NewGuid(), null, "teacher@example.test", null, "Teacher", "Teacher", false, true, false, null, null);
        var opening = StudentPlanOpeningPageSamples.Create(0);
        var modules = StudentPlanCommentsPrintSamples.Modules;
        var plan = new StudentPlanModulesResponse(Guid.NewGuid(), "v1", opening.Details, modules);
        var source = StudentPlanPdfSource.Create(access, null, false, Guid.NewGuid(), Guid.NewGuid(), plan, new(null, null, MonthFilter: new(3, 4)));
        Assert.Equal(new(3, 4), source.MonthFilter);
        Assert.Same(access, source.AccessContext);
        Assert.Equal("December 2026 – January 2027", source.DateRange!.Label);
        Assert.Throws<ArgumentException>(() => StudentPlanPdfSource.Create(access, null, false, Guid.NewGuid(), Guid.NewGuid(), plan, new(null, null, MonthFilter: new(8, 1))));
        var document = StudentPlanPdfCompiler.BuildComposedBuilder(opening with { ReportingPeriod = source.DateRange.Label }, true,
            StudentPlanGroupedPrintSamples.Create(), out _, includeContents: true);
        Assert.Contains("Reporting period: December 2026 – January 2027", DdlWriter.WriteToString(document.Sections[1]));
    }

    [Fact]
    public async Task Date_filter_runs_before_snapshot_file_reads_numbering_and_final_placement()
    {
        var original = StudentPlanWritingSnapshotSamples.Create();
        var image = original.Snapshots.First(item => item.HasWritingSampleImage);
        var response = original with { Snapshots = [
            image with { Id = Guid.NewGuid(), CommentDate = Date(2026, 9, 30) },
            image with { Id = Guid.NewGuid(), CommentDate = Date(2026, 10, 1) },
            image with { Id = Guid.NewGuid(), CommentDate = Date(2026, 10, 15), IncludeInExport = false },
            image with { Id = Guid.NewGuid(), CommentDate = Date(2026, 11, 1) }
        ] };
        var filtered = StudentPlanComposeDateFilter.Apply(response, Range(1, 1));
        var reads = new List<Guid>();
        var prepared = await StudentPlanWritingSnapshotMedia.PrepareAsync(filtered.Snapshots, true, (snapshot, _, _) => {
            reads.Add(snapshot.Id);
            return Task.FromResult(new StudentPlanWritingSnapshotContent([], "image/png", "synthetic.png"));
        }, CancellationToken.None, _ => ([], "Synthetic fallback"));
        Assert.Equal(response.Snapshots[1].Id, Assert.Single(reads));
        var entry = Assert.Single(prepared);
        Assert.Equal(1, entry.Number);
        Assert.True(entry.AtEnd);
        Assert.Equal(4, response.Snapshots.Count);
    }
}
