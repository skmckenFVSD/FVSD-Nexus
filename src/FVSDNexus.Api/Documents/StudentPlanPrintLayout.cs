using System.Globalization;
using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Documents;

public sealed record StudentPlanPrintLayout(double BodyFontPoints, double CellPaddingPoints, bool BreakBeforeModules)
{
    public static StudentPlanPrintLayout Full { get; } = new(9, 5, true);
    public static StudentPlanPrintLayout Compressed { get; } = new(8, 3, false);
    // The opening page and all signing areas are deliberately invariant.
    public static StudentPlanPrintLayout OpeningPage { get; } = new(9, 3, false);
    public static StudentPlanPrintLayout For(bool compressed) => compressed ? Compressed : Full;
    public static bool UsesLandscape(string moduleName) => moduleName is
        "Empower Reading" or "SHES Foundations" or "FMCS Foundations" or "RLNS Foundations" or "Mathematics";
    public static bool RequiresPageBreak(string moduleName, bool behaviourIncluded = true) => UsesLandscape(moduleName)
        || moduleName is "Behaviour Plan" or StudentPlanCommentsPrintBlock.ModuleName
        || moduleName == StudentPlanReflectionTransitionPrintBlock.ModuleName && !behaviourIncluded;
    public const double SignatureHeightPoints = 42;
    public const double CommentHeightPoints = 38;
}

public sealed record StudentPlanSignatureAnchors(Guid SignatureId, int AddedOrder, string Signature, string Date, string? Comments)
{
    public static IReadOnlyList<StudentPlanSignatureAnchors> Assign(IReadOnlyList<StudentPlanSignature> signatories)
    {
        if (signatories.Any(signer => signer.SignatoryAddedOrder <= 0)
            || signatories.Select(signer => signer.SignatoryAddedOrder).Distinct().Count() != signatories.Count)
            throw new InvalidOperationException("Signature Added Order must be positive and unique before composing DocuSign placeholders. Review the signature records.");
        return signatories.Select(signer =>
        {
            var order = signer.SignatoryAddedOrder.ToString("D2", CultureInfo.InvariantCulture);
            return new StudentPlanSignatureAnchors(signer.Id, signer.SignatoryAddedOrder,
                $"\\sig_{order}_placeholder\\", $"\\date_{order}_placeholder\\",
                signer.AllowComments ? $"\\comment_{order}_placeholder\\" : null);
        }).ToArray();
    }
}
