using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanSignatureOrderingTests
{
    [Fact]
    public void Added_counter_uses_maximum_not_count_and_resets_to_zero_when_empty()
    {
        var signatures = new[] { Signer(1, 1, 2), Signer(2, 2, 7) };
        Assert.Equal(7, StudentPlanSignatureOrdering.LastAddedOrder(signatures));
        Assert.Equal(0, StudentPlanSignatureOrdering.LastAddedOrder([]));
        Assert.Equal(8, StudentPlanSignatureOrdering.NextAddedOrder(7, signatures));
        Assert.Equal(11, StudentPlanSignatureOrdering.NextAddedOrder(10, signatures));
        Assert.Equal(8, StudentPlanSignatureOrdering.NextAddedOrder(0, signatures));
        Assert.Equal(1, StudentPlanSignatureOrdering.NextAddedOrder(0, []));
    }

    [Fact]
    public void Routing_cleanup_uses_added_order_then_guid_for_ties_without_renumbering_added_order()
    {
        var signatures = new[] { Signer(3, 8, 7), Signer(2, 4, 3), Signer(1, 4, 3) };
        var changes = StudentPlanSignatureOrdering.RoutingChanges(signatures);
        Assert.Equal(new[] { 1, 2, 3 }, changes.Select(change => change.Order));
        Assert.Equal(new[] { signatures[2].Id, signatures[1].Id, signatures[0].Id }, changes.Select(change => change.Signature.Id));
        Assert.Equal(new[] { 3, 3, 7 }, changes.Select(change => change.Signature.SignatoryAddedOrder));
        Assert.Empty(StudentPlanSignatureOrdering.RoutingChanges([Signer(1, 1, 5), Signer(2, 2, 9)]));
    }

    [Fact]
    public async Task Failed_delete_does_not_reset_counter_load_or_reorder()
    {
        await Assert.ThrowsAsync<HttpRequestException>(() => StudentPlanSignatureOrdering.DeleteAndCompactAsync(
            () => throw new HttpRequestException("Delete failed"),
            () => throw new InvalidOperationException("Must not load"),
            () => throw new InvalidOperationException("Must not reset"),
            (_, _) => throw new InvalidOperationException("Must not reorder")));
    }

    [Fact]
    public async Task Successful_delete_resets_counter_before_compacting_only_changed_positions()
    {
        var steps = new List<string>();
        var warnings = await StudentPlanSignatureOrdering.DeleteAndCompactAsync(
            () => { steps.Add("delete"); return Task.CompletedTask; },
            () => { steps.Add("reload"); return Task.FromResult<IReadOnlyList<StudentPlanSignature>>([Signer(1, 1, 2), Signer(3, 3, 9)]); },
            () => { steps.Add("counter"); return Task.CompletedTask; },
            (signature, order) => { steps.Add($"order:{signature.SignatoryAddedOrder}:{order}"); return Task.CompletedTask; });
        Assert.Equal(new[] { "delete", "counter", "reload", "order:9:2" }, steps);
        Assert.Empty(warnings);
    }

    [Fact]
    public async Task Counter_failure_does_not_prevent_routing_cleanup()
    {
        var saved = false;
        var warnings = await StudentPlanSignatureOrdering.DeleteAndCompactAsync(
            () => Task.CompletedTask,
            () => Task.FromResult<IReadOnlyList<StudentPlanSignature>>([Signer(2, 2, 6)]),
            () => throw new HttpRequestException("Counter failed"),
            (_, order) => { Assert.Equal(1, order); saved = true; return Task.CompletedTask; });
        Assert.True(saved);
        Assert.Single(warnings);
        Assert.Contains("added-order counter", warnings[0]);
    }

    [Fact]
    public async Task Routing_conflict_reports_partial_success_without_retrying_the_delete()
    {
        var deleted = 0;
        var warnings = await StudentPlanSignatureOrdering.DeleteAndCompactAsync(
            () => { deleted++; return Task.CompletedTask; },
            () => Task.FromResult<IReadOnlyList<StudentPlanSignature>>([Signer(2, 2, 6)]),
            () => Task.CompletedTask,
            (_, _) => throw new AssessmentWorkspaceConflictException("Changed"));
        Assert.Equal(1, deleted);
        Assert.Single(warnings);
        Assert.Contains("routing order", warnings[0]);
    }

    private static StudentPlanSignature Signer(int id, int order, int addedOrder) => new(
        Guid.Parse($"00000000-0000-0000-0000-{id:000000000000}"), "Signature", 1, "Needs to Sign",
        1, "Teacher", "Teacher", "teacher@example.ca", order, addedOrder, true,
        null, null, 0, "Active", 1, "Assigned", "W/\"1\"");
}
