using FVSDNexus.Api.Documents;
using MigraDoc.DocumentObjectModel;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanOpeningBoundaryTests
{
    [Theory]
    [InlineData(true, false, false, true)]
    [InlineData(true, false, true, true)]
    [InlineData(true, true, false, true)]
    [InlineData(true, true, true, true)]
    [InlineData(false, false, false, false)]
    [InlineData(false, false, true, true)]
    [InlineData(false, true, false, false)]
    [InlineData(false, true, true, false)]
    public void Opening_boundary_is_mandatory_while_later_breaks_follow_the_layout(
        bool firstBodyBlock, bool compressed, bool requestedBreak, bool expectBreak)
    {
        var section = new Document().AddSection();
        section.AddParagraph("Opening content");
        StudentPlanPdfCompiler.StartBodyBlock(section, firstBodyBlock, compressed, requestedBreak);
        Assert.Equal(expectBreak ? 1 : 0, section.Elements.OfType<PageBreak>().Count());
    }
}
