namespace FVSDNexus.Api.Dataverse;

internal static class StudentPlanSignatureDesignation
{
    internal static bool IsEligibleRole(int role) => role is 2 or 3;

    internal static void Validate(StudentPlanSignatureCommand command)
    {
        if (command.DesignatedInPersonAccount && !IsEligibleRole(command.SignatoryRole))
        {
            throw new ArgumentException("Only a Teacher or Principal can be the designated in-person account.");
        }
    }

    internal static IReadOnlyList<StudentPlanSignature> AccountsToClear(
        IReadOnlyList<StudentPlanSignature> signatures, Guid? targetId, bool designate) =>
        designate
            ? signatures.Where(signature => signature.Id != targetId && signature.DesignatedInPersonAccount).ToArray()
            : [];

    internal static IReadOnlyList<string> ReadinessIssues(IReadOnlyList<StudentPlanSignature> signatures)
    {
        var designated = signatures.Where(signature => signature.DesignatedInPersonAccount).ToArray();
        if (designated.Length > 1)
        {
            return ["More than one account is designated for in-person signing. Select one Teacher or Principal before sending for signature."];
        }
        if (designated.Any(signature => !IsEligibleRole(signature.SignatoryRole)))
        {
            return ["The designated in-person account must be a Teacher or Principal."];
        }
        if (signatures.Any(signature => signature.RecipientType == 2 && signature.StateCode == 0)
            && !designated.Any(signature => signature.StateCode == 0))
        {
            return ["In-person signers need a designated Teacher or Principal account before sending for signature."];
        }
        return [];
    }
}
