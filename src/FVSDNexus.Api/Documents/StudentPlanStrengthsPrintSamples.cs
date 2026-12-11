using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Documents;

internal static class StudentPlanStrengthsPrintSamples
{
    internal const string Description = "This section highlights the student's strengths, interests and abilities and identifies areas for continued growth.";
    internal static StudentPlanStrengthsResponse Create(string variant = "normal")
    {
        StudentPlanStrength Record(int day, string text, string? areas, bool include = true) => new(
            Guid.Parse($"98000000-0000-0000-0000-{day:D12}"), text,
            new DateTimeOffset(2026, day == 1 ? 12 : 9, day, 12, 0, 0, TimeSpan.Zero), include, "Synthetic Teacher",
            new DateTimeOffset(2026, 11, day, 9, 0, 0, TimeSpan.Zero), 1, 2, "Completed", null, areas);
        var older = Record(1, "<p>OLDER STRENGTH: Enjoys sharing <strong>ideas</strong> through drawings and discussion.</p><ul><li>Explains a familiar activity.</li><li>Works cooperatively.</li></ul>",
            "<p>OLDER IMPROVEMENT: Continue practising how to organize and communicate ideas.</p>");
        var newer = Record(15, "<p>NEWER STRENGTH: Builds on familiar skills and <em>contributes</em> to classroom conversations.</p>",
            "<p>NEWER IMPROVEMENT: Develop independence by using agreed supports.</p>");
        var excluded = Record(20, "EXCLUDED STRENGTH", "EXCLUDED IMPROVEMENT", false);
        var entries = new[] { older, excluded, newer };
        if (variant == "empty") entries = [];
        if (variant == "excluded") entries = [excluded];
        if (variant == "blank") entries = [older with { Description = "<p><br></p>", AreasForImprovement = "", AddedBy = "", Date = null, CreatedOn = null }];
        if (variant == "areas-only") entries = [older with { Description = "" }];
        if (variant == "long") entries = [newer with {
            Description = string.Concat(Enumerable.Range(0, 100).Select(i => $"<p>STRENGTH {i:000}: Preserve all evidence about the student's interests, participation, collaboration and <strong>learning</strong> across page boundaries.</p>")),
            AreasForImprovement = "<p>" + string.Concat(Enumerable.Range(0, 80).Select(i => $"IMPROVEMENT {i:000}: Retain the complete observation and suggested area for continued development. ")) + "</p>"
        }];
        if (variant == "short-lines") entries = [newer with { Description = string.Concat(Enumerable.Range(0, 100).Select(i => $"<p>{i:000}</p>")), AreasForImprovement = "" }];
        return new(Guid.NewGuid(), "2026 / 2027", false, entries);
    }
}
