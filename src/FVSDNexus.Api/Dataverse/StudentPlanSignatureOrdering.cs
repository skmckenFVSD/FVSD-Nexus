namespace FVSDNexus.Api.Dataverse;

internal static class StudentPlanSignatureOrdering
{
    internal static int LastAddedOrder(IReadOnlyList<StudentPlanSignature> signatures) =>
        signatures.Select(signature => signature.SignatoryAddedOrder).DefaultIfEmpty(0).Max();

    internal static int NextAddedOrder(int savedCounter, IReadOnlyList<StudentPlanSignature> signatures) =>
        checked(Math.Max(savedCounter, LastAddedOrder(signatures)) + 1);

    internal static IReadOnlyList<(StudentPlanSignature Signature, int Order)> RoutingChanges(
        IReadOnlyList<StudentPlanSignature> signatures) =>
        signatures.OrderBy(signature => signature.SignatoryOrder)
            .ThenBy(signature => signature.SignatoryAddedOrder)
            .ThenBy(signature => signature.Id.ToString("D"), StringComparer.Ordinal)
            .Select((signature, index) => (Signature: signature, Order: index + 1))
            .Where(item => item.Signature.SignatoryOrder != item.Order)
            .ToArray();

    // A failed counter reset must not prevent routing cleanup after the row was deleted.
    internal static async Task<IReadOnlyList<string>> DeleteAndCompactAsync(
        Func<Task> delete,
        Func<Task<IReadOnlyList<StudentPlanSignature>>> load,
        Func<Task> resetCounter,
        Func<StudentPlanSignature, int, Task> saveOrder)
    {
        await delete();
        var warnings = new List<string>();
        try
        {
            await resetCounter();
        }
        catch (Exception exception) when (IsWriteFailure(exception))
        {
            warnings.Add("The signatory was deleted, but the added-order counter could not be reset. Reload the signatures before making further changes.");
        }

        var remaining = await load();
        foreach (var (signature, order) in RoutingChanges(remaining))
        {
            try
            {
                await saveOrder(signature, order);
            }
            catch (Exception exception) when (IsWriteFailure(exception))
            {
                warnings.Add("The signatory was deleted, but routing order could not be fully updated. Reload the signatures and check their order.");
                break;
            }
        }

        return warnings;
    }

    private static bool IsWriteFailure(Exception exception) =>
        exception is HttpRequestException or AssessmentWorkspaceConflictException;
}
