using MigraDoc.DocumentObjectModel;

namespace FVSDNexus.Api.Documents;

internal static class StudentPlanDocumentProperties
{
    internal static void Apply(Document document, StudentPlanOpeningPageModel opening, IEnumerable<string>? bodyNames = null)
    {
        var names = opening.PrintedModuleNames ?? new[] { "Student Details" }
            .Concat(opening.IncludeSignatures ? ["Signatures"] : [])
            .Concat(bodyNames ?? []).ToArray();
        document.Info.Title = $"{opening.Identity.StudentName} | Individual Education Plan";
        document.Info.Author = "Fort Vermilion School Division";
        document.Info.Subject = $"{opening.Identity.StudentName} | IEP | Composed {StudentPlanOpeningPage.CompositionTime(opening.PrintedAt)}";
        document.Info.Keywords = string.Join("; ", names.Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name.Trim()).Distinct(StringComparer.OrdinalIgnoreCase));
    }
}
