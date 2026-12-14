using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using FVSDNexus.Api.Dataverse;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanCrisisManagementPlanTests
{
    private static StudentBehaviourPlan Parent()
    {
        var id = Guid.NewGuid();
        StudentCrisisManagementPlan[] children = [
            new(Guid.NewGuid(), "IPP|BP|12142026|CMP04", id, 4, 1, "A", "B", "C", "D", "W/\"2\""),
            new(Guid.NewGuid(), "IPP|BP|12142026|CMP02", id, 2, 2, "E", "F", "G", "H", "W/\"3\"")
        ];
        return new(id, "IPP|BP|12142026", Guid.NewGuid(), "2026-12-14", null,
            "Draft-independent parent content", "", "", "", "", "", "", "W/\"1\"", children);
    }

    [Fact]
    public void Create_uses_saved_parent_name_and_next_added_order_including_deleted_entries()
    {
        var parent = Parent();
        using var history = JsonDocument.Parse("""{"value":[{"fvsd_addedorder":4,"statecode":0},{"fvsd_addedorder":8,"statecode":1}]}""");
        var writes = DataverseAssessmentWorkspaceClient.CrisisManagementWrites(parent,
            new("create", parent.Id, parent.ETag!, Entry: new("<p><strong>Observed behaviour</strong></p>", "Trigger", "Strategy", "Response")), history.RootElement);
        Assert.Equal(2, writes.Count);
        Assert.Equal($"fvsd_studentbehaviourplans({parent.Id:D})", writes[0].RelativeUri);
        Assert.Equal(parent.ETag, writes[0].ETag);
        Assert.Equal(new[] { "fvsd_name" }, writes[0].Payload.Keys);
        Assert.Equal(HttpMethod.Post, writes[1].Method);
        Assert.Equal("IPP|BP|12142026|CMP09", writes[1].Payload["fvsd_name"]);
        Assert.Equal(9, writes[1].Payload["fvsd_addedorder"]);
        Assert.Equal(3, writes[1].Payload["fvsd_sortorder"]);
        Assert.Equal($"/fvsd_studentbehaviourplans({parent.Id:D})", writes[1].Payload["fvsd_studentbehaviourplan@odata.bind"]);
        Assert.Equal("<p><strong>Observed behaviour</strong></p>", writes[1].Payload["fvsd_behavior"]);
        var body = DataverseSignatureChangeSet.Build(new("https://example.test/api/data/v9.2/"), "batch", "changes", writes);
        Assert.Contains("If-Match: W/\"1\"", body);
        Assert.Contains("POST https://example.test/api/data/v9.2/fvsd_studentcrisismanagementplans", body);
    }

    [Fact]
    public void Update_preserves_added_order_parent_links_and_sort_order()
    {
        var parent = Parent(); var child = parent.CrisisManagementPlans[0];
        var writes = DataverseAssessmentWorkspaceClient.CrisisManagementWrites(parent,
            new("update", parent.Id, parent.ETag!, child.Id, child.ETag, new("<p>Changed</p>", null, null, null)));
        var update = writes[1];
        Assert.Equal(HttpMethod.Patch, update.Method);
        Assert.Equal(child.ETag, update.ETag);
        Assert.Equal(child.Name, update.Payload["fvsd_name"]);
        Assert.Equal(5, update.Payload.Count);
        Assert.DoesNotContain("fvsd_addedorder", update.Payload.Keys);
        Assert.DoesNotContain("fvsd_sortorder", update.Payload.Keys);
        Assert.DoesNotContain("fvsd_studentbehaviourplan@odata.bind", update.Payload.Keys);
    }

    [Fact]
    public void Reorder_updates_sort_only_while_names_and_added_orders_stay_immutable()
    {
        var parent = Parent();
        var order = parent.CrisisManagementPlans.Reverse().Select(row => new StudentPlanSignatureOrderItem(row.Id, row.ETag)).ToArray();
        var writes = DataverseAssessmentWorkspaceClient.CrisisManagementWrites(parent,
            new("order", parent.Id, parent.ETag!, Order: order));
        Assert.Equal(3, writes.Count);
        for (var i = 0; i < order.Length; i++)
        {
            Assert.Equal($"fvsd_studentcrisismanagementplans({order[i].Id:D})", writes[i + 1].RelativeUri);
            Assert.Equal(new[] { "fvsd_sortorder" }, writes[i + 1].Payload.Keys);
            Assert.Equal(i + 1, writes[i + 1].Payload["fvsd_sortorder"]);
        }
    }

    [Fact]
    public void Delete_keeps_identity_tombstone_and_compacts_display_order_only()
    {
        var parent = Parent(); var removed = parent.CrisisManagementPlans[0];
        var writes = DataverseAssessmentWorkspaceClient.CrisisManagementWrites(parent,
            new("delete", parent.Id, parent.ETag!, removed.Id, removed.ETag));
        Assert.Equal(3, writes.Count);
        Assert.Equal(1, writes[1].Payload["statecode"]);
        Assert.Equal(2, writes[1].Payload["statuscode"]);
        Assert.DoesNotContain("fvsd_addedorder", writes[1].Payload.Keys);
        Assert.Equal(new[] { "fvsd_sortorder" }, writes[2].Payload.Keys);
        Assert.Equal(1, writes[2].Payload["fvsd_sortorder"]);
    }

    [Fact]
    public void Stale_versions_cross_parent_ids_and_incomplete_orders_are_rejected_before_writes()
    {
        var parent = Parent(); var child = parent.CrisisManagementPlans[0];
        Assert.Throws<AssessmentWorkspaceConflictException>(() => DataverseAssessmentWorkspaceClient.CrisisManagementWrites(parent,
            new("delete", parent.Id, "W/\"old\"", child.Id, child.ETag)));
        Assert.Throws<AssessmentWorkspaceConflictException>(() => DataverseAssessmentWorkspaceClient.CrisisManagementWrites(parent,
            new("delete", parent.Id, parent.ETag!, child.Id, "W/\"old\"")));
        Assert.Throws<AssessmentWorkspaceAccessException>(() => DataverseAssessmentWorkspaceClient.CrisisManagementWrites(parent,
            new("delete", Guid.NewGuid(), parent.ETag!, child.Id, child.ETag)));
        Assert.Throws<AssessmentWorkspaceAccessException>(() => DataverseAssessmentWorkspaceClient.CrisisManagementWrites(parent,
            new("delete", parent.Id, parent.ETag!, Guid.NewGuid(), child.ETag)));
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.CrisisManagementWrites(parent,
            new("order", parent.Id, parent.ETag!, Order: [new(child.Id, child.ETag)])));
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.CrisisManagementWrites(parent,
            new("order", parent.Id, parent.ETag!, Order: [new(child.Id, child.ETag), new(child.Id, child.ETag)])));
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.CrisisManagementWrites(parent,
            new("unsupported", parent.Id, parent.ETag!)));
    }

    [Fact]
    public void Names_and_all_four_rich_text_fields_enforce_published_limits()
    {
        Assert.Equal("BP|CMP01", DataverseAssessmentWorkspaceClient.CrisisManagementName("BP", 1));
        Assert.Equal("BP|CMP101", DataverseAssessmentWorkspaceClient.CrisisManagementName("BP", 101));
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.CrisisManagementName(new string('x', 300), 1));
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.CrisisManagementName("BP", 0));
        var longText = new string('x', 4001);
        StudentCrisisManagementPlanInput[] invalid = [new(longText, null, null, null), new(null, longText, null, null), new(null, null, longText, null), new(null, null, null, longText)];
        foreach (var input in invalid) Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.CrisisManagementPayload(input));
        Assert.Equal(4000, ((string)DataverseAssessmentWorkspaceClient.CrisisManagementPayload(new(new string('x', 4000), null, null, null))["fvsd_behavior"]!).Length);
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.CrisisManagementPayload(null));
    }

    [Theory]
    [InlineData(false, true, false, false, 401, 0)]
    [InlineData(true, false, false, false, 403, 0)]
    [InlineData(true, true, true, false, 403, 1)]
    [InlineData(true, true, false, true, 409, 1)]
    [InlineData(true, true, false, false, 200, 1)]
    public async Task Changes_require_sign_in_scope_and_concurrency(bool authenticated, bool enabled,
        bool denied, bool conflict, int status, int calls)
    {
        var assessments = DispatchProxy.Create<IDataverseAssessmentWorkspaceClient, CrisisProxy>();
        var proxy = (CrisisProxy)(object)assessments; proxy.Denied = denied; proxy.Conflict = conflict;
        using var factory = new DevelopmentRoleEndpointTests.RoleWebApplicationFactory().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        { services.AddSingleton<IDataverseAccessContextClient>(new AccessContext(enabled)); services.AddSingleton(assessments); }));
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"/api/class-assignments/teacher-sections/{Guid.NewGuid()}/students/{Guid.NewGuid()}/plans/{Guid.NewGuid()}/crisis-management-plans/changes")
        { Content = JsonContent.Create(new StudentCrisisManagementPlanChange("create", Guid.NewGuid(), "W/\"1\"", Entry: new("Observed behaviour", null, null, null))) };
        if (authenticated) request.Headers.Add("X-Test-Object-Id", "00000000-0000-0000-0000-000000000002");
        using var response = await client.SendAsync(request);
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal(calls, proxy.Calls);
        if (status == 200) Assert.True(response.Headers.CacheControl?.NoStore);
    }

    public class CrisisProxy : DispatchProxy
    {
        public bool Denied; public bool Conflict; public int Calls;
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(IDataverseAssessmentWorkspaceClient.ChangeStudentPlanCrisisManagementPlansAsync), method?.Name);
            Calls++;
            if (Denied) throw new AssessmentWorkspaceAccessException("Out of scope");
            if (Conflict) throw new AssessmentWorkspaceConflictException("Record changed");
            return Task.FromResult(new StudentPlanBehaviourPlansResponse((Guid)args![5]!, []));
        }
    }
    private sealed class AccessContext(bool enabled) : IDataverseAccessContextClient
    {
        public Task<DataverseAccessContext> GetAccessContextAsync(string email, Guid? entraObjectId,
            CancellationToken cancellationToken = default) => Task.FromResult(new DataverseAccessContext(
                true, Guid.NewGuid(), null, email, entraObjectId, "Teacher", "Teacher", false, enabled, false, null, null));
    }
}
