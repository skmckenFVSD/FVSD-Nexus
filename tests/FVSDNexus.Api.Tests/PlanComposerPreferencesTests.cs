using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using FVSDNexus.Api.Dataverse;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Identity.Web;

namespace FVSDNexus.Api.Tests;

public sealed class PlanComposerPreferencesTests
{
    private static readonly Guid ModuleId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid OtherModuleId = Guid.Parse("10000000-0000-0000-0000-000000000002");
    private static readonly Guid RoleId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static PlanComposerPreferences Preferences(bool print = false) => new(1,
        new() { [ModuleId] = new(Print: print, PageBreak: true, Details: false, ObjectiveDetails: true) });

    [Fact]
    public void Merge_preserves_other_Nexus_configuration_and_preferences_for_absent_modules()
    {
        var configuration = PlanComposerConfiguration.Parse("""{"anotherFeature":{"value":"keep"}}""");
        var initial = new PlanComposerPreferences(1, new() { [OtherModuleId] = new(Inline: true) });
        configuration = PlanComposerConfiguration.Parse(PlanComposerConfiguration.Merge(configuration, initial));
        var result = PlanComposerConfiguration.Merge(configuration, Preferences());
        using var document = JsonDocument.Parse(result);
        Assert.Equal("keep", document.RootElement.GetProperty("anotherFeature").GetProperty("value").GetString());
        var restored = PlanComposerConfiguration.Read(PlanComposerConfiguration.Parse(result))!;
        Assert.False(restored.Modules[ModuleId].Print);
        Assert.True(restored.Modules[ModuleId].ObjectiveDetails);
        Assert.True(restored.Modules[OtherModuleId].Inline);
    }

    [Theory]
    [InlineData("not JSON")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("{\"planComposer\":{\"version\":2,\"modules\":{}}}")]
    [InlineData("{\"planComposer\":{\"version\":1,\"modules\":null}}")]
    public void Unreadable_or_future_configuration_is_not_overwritten(string configuration)
    {
        Assert.Throws<AssessmentWorkspaceConflictException>(() =>
            PlanComposerConfiguration.Merge(PlanComposerConfiguration.Parse(configuration), Preferences()));
    }

    [Fact]
    public void Empty_configuration_has_no_preferences_and_limits_protect_the_shared_text_column()
    {
        Assert.Null(PlanComposerConfiguration.Read(PlanComposerConfiguration.Parse(null)));
        Assert.Throws<ArgumentException>(() => new PlanComposerPreferences(2, []).Validate());
        Assert.Throws<ArgumentException>(() => new PlanComposerPreferences(1,
            new() { [ModuleId] = new(SnapshotsAtEnd: true, WordSnapshotsAtEnd: true) }).Validate());
        Assert.Throws<AssessmentWorkspaceConflictException>(() => PlanComposerConfiguration.Merge(
            PlanComposerConfiguration.Parse(JsonSerializer.Serialize(new { otherFeature = new string('x', 9900) })), Preferences()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Dataverse_save_reads_then_merges_and_updates_only_the_configuration_column_with_exact_ETag(bool conflict)
    {
        var handler = new ConfigurationHandler(conflict);
        var client = new DataversePlanComposerPreferencesClient(new HttpClient(handler),
            DispatchProxy.Create<ITokenAcquisition, TokenProxy>(), Options.Create(new DataverseOptions()));
        if (conflict)
            await Assert.ThrowsAsync<AssessmentWorkspaceConflictException>(() => client.SaveAsync(RoleId, Preferences(), default));
        else
        {
            await client.SaveAsync(RoleId, Preferences(), default);
            var restored = await client.ReadAsync(RoleId, default);
            Assert.False(restored!.Modules[ModuleId].Print);
            Assert.True(restored.Modules[ModuleId].PageBreak);
        }
        Assert.Equal(1, handler.Patches);
        Assert.Contains("anotherFeature", handler.Configuration);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Anonymous_requests_cannot_read_or_write_preferences(bool save)
    {
        using var factory = CreateFactory(out var access, out var store);
        using var client = factory.CreateClient();
        using var request = Request(save, authenticated: false);
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, access.Calls);
        Assert.Equal(0, store.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Disabled_account_cannot_read_or_write_preferences(bool save)
    {
        using var factory = CreateFactory(out var access, out var store);
        access.Enabled = false;
        using var client = factory.CreateClient();
        using var request = Request(save);
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, store.Calls);
    }

    [Fact]
    public async Task Endpoint_roundtrip_uses_the_signed_in_users_role_and_no_student_or_school_scope()
    {
        using var factory = CreateFactory(out var access, out var store);
        using var client = factory.CreateClient();
        using var read = Request(false);
        var initial = await client.SendAsync(read);
        Assert.Equal(HttpStatusCode.OK, initial.StatusCode);
        Assert.True(initial.Headers.CacheControl?.NoStore);
        Assert.Contains("\"preferences\":null", await initial.Content.ReadAsStringAsync());
        using var save = Request(true);
        // A client-supplied target is ignored; only the server-resolved role is used.
        save.Content = JsonContent.Create(new { version = 1, modules = Preferences().Modules, userRoleId = Guid.NewGuid() });
        var saved = await client.SendAsync(save);
        Assert.Equal(HttpStatusCode.NoContent, saved.StatusCode);
        Assert.Equal(RoleId, store.Target);
        Assert.Equal("test@fvsd.ab.ca", access.Email);
        using var recall = Request(false);
        var recalled = await client.SendAsync(recall);
        using var json = JsonDocument.Parse(await recalled.Content.ReadAsStringAsync());
        Assert.False(json.RootElement.GetProperty("preferences").GetProperty("modules").GetProperty(ModuleId.ToString()).GetProperty("print").GetBoolean());
    }

    [Fact]
    public async Task Invalid_version_is_rejected_before_store_and_conflicts_are_actionable()
    {
        using var factory = CreateFactory(out _, out var store);
        using var client = factory.CreateClient();
        using var invalid = Request(true);
        invalid.Content = JsonContent.Create(new PlanComposerPreferences(2, []));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(invalid)).StatusCode);
        Assert.Equal(0, store.Calls);
        store.Conflict = true;
        using var save = Request(true);
        var response = await client.SendAsync(save);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("changed", await response.Content.ReadAsStringAsync());
    }

    private static HttpRequestMessage Request(bool save, bool authenticated = true)
    {
        var request = new HttpRequestMessage(save ? HttpMethod.Put : HttpMethod.Get, "/api/me/plan-composer-preferences");
        if (save) request.Content = JsonContent.Create(Preferences());
        if (authenticated) request.Headers.Add("X-Test-Object-Id", "00000000-0000-0000-0000-000000000002");
        return request;
    }

    private static Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> CreateFactory(out Access access, out Store store)
    {
        var testAccess = new Access();
        var testStore = new Store();
        access = testAccess; store = testStore;
        return new DevelopmentRoleEndpointTests.RoleWebApplicationFactory().WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IDataverseAccessContextClient>(testAccess);
                services.AddSingleton<IPlanComposerPreferencesClient>(testStore);
            }));
    }

    private sealed class Access : IDataverseAccessContextClient
    {
        internal int Calls; internal bool Enabled = true; internal string? Email;
        public Task<DataverseAccessContext> GetAccessContextAsync(string email, Guid? entraObjectId, CancellationToken cancellationToken = default)
        {
            Calls++; Email = email;
            return Task.FromResult(new DataverseAccessContext(true, RoleId, null, email, entraObjectId,
                "Teacher", "Teacher", false, Enabled, false, null, null));
        }
    }

    private sealed class Store : IPlanComposerPreferencesClient
    {
        internal int Calls; internal Guid Target; internal bool Conflict;
        private PlanComposerPreferences? _preferences;
        public Task<PlanComposerPreferences?> ReadAsync(Guid userRoleId, CancellationToken cancellationToken)
        { Calls++; Target = userRoleId; return Task.FromResult(_preferences); }
        public Task SaveAsync(Guid userRoleId, PlanComposerPreferences preferences, CancellationToken cancellationToken)
        {
            Calls++; Target = userRoleId;
            if (Conflict) throw new AssessmentWorkspaceConflictException("Configuration changed while saving.");
            _preferences = preferences;
            return Task.CompletedTask;
        }
    }

    public class TokenProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            targetMethod?.Name == nameof(ITokenAcquisition.GetAccessTokenForUserAsync)
                ? Task.FromResult("test-token") : throw new InvalidOperationException();
    }

    private sealed class ConfigurationHandler(bool conflict) : HttpMessageHandler
    {
        internal string Configuration = """{"anotherFeature":{"keep":true}}""";
        internal int Patches;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal("test-token", request.Headers.Authorization?.Parameter);
            Assert.Contains($"fvsd_userroles({RoleId:D})", request.RequestUri!.AbsoluteUri);
            if (request.Method == HttpMethod.Get)
            {
                Assert.Contains("$select=fvsd_fvsdnexusexusconfiguration", request.RequestUri.Query);
                return new(HttpStatusCode.OK) { Content = JsonContent.Create(new Dictionary<string, object>
                { ["@odata.etag"] = "W/\"123\"", [DataversePlanComposerPreferencesClient.ConfigurationColumn] = Configuration }) };
            }
            Assert.Equal(HttpMethod.Patch, request.Method);
            Assert.Equal("W/\"123\"", request.Headers.GetValues("If-Match").Single());
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
            Assert.Single(body.RootElement.EnumerateObject());
            Patches++;
            if (conflict) return new(HttpStatusCode.PreconditionFailed);
            Configuration = body.RootElement.GetProperty(DataversePlanComposerPreferencesClient.ConfigurationColumn).GetString()!;
            return new(HttpStatusCode.NoContent);
        }
    }
}
