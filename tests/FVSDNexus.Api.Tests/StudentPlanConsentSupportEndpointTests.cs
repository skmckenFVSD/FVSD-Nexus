using System.Net.Http.Json;
using System.Reflection;
using FVSDNexus.Api.Dataverse;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanConsentSupportEndpointTests
{
    [Theory]
    [InlineData(false, false, false, 401)]
    [InlineData(true, true, false, 403)]
    [InlineData(true, false, true, 409)]
    [InlineData(true, false, false, 200)]
    public async Task Independent_update_preserves_scope_concurrency_and_explicit_no(bool authenticated, bool denied, bool conflict, int expected)
    {
        var assessments = DispatchProxy.Create<IDataverseAssessmentWorkspaceClient, ConsentProxy>();
        var proxy = (ConsentProxy)(object)assessments;
        proxy.DenyAccess = denied;
        proxy.Conflict = conflict;
        using var factory = new DevelopmentRoleEndpointTests.RoleWebApplicationFactory().WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IDataverseAccessContextClient, AccessContext>();
                services.AddSingleton(assessments);
            }));
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Patch,
            $"/api/class-assignments/teacher-sections/{Guid.NewGuid()}/students/{Guid.NewGuid()}/plans/{Guid.NewGuid()}/consent-support")
        {
            Content = JsonContent.Create(new { parentalGuardianConsent = false, behaviourSupportPlanInPlace = true })
        };
        request.Headers.TryAddWithoutValidation("If-Match", "W/\"123\"");
        if (authenticated) request.Headers.Add("X-Test-Object-Id", "00000000-0000-0000-0000-000000000002");
        using var response = await client.SendAsync(request);
        Assert.Equal(expected, (int)response.StatusCode);
        Assert.Equal(authenticated ? 1 : 0, proxy.Calls);
        if (expected == 200)
        {
            Assert.True(response.Headers.CacheControl?.NoStore);
            var body = await response.Content.ReadAsStringAsync();
            Assert.Contains("\"parentalGuardianConsent\":false", body);
            Assert.Contains("\"behaviourSupportPlanInPlace\":true", body);
        }
    }

    public class ConsentProxy : DispatchProxy
    {
        public bool DenyAccess { get; set; }
        public bool Conflict { get; set; }
        public int Calls { get; private set; }
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(IDataverseAssessmentWorkspaceClient.UpdateStudentPlanConsentSupportAsync), method?.Name);
            Calls++;
            Assert.Equal("W/\"123\"", args![7]);
            var command = Assert.IsType<StudentPlanConsentSupportCommand>(args[6]);
            Assert.False(command.ParentalGuardianConsent);
            Assert.True(command.BehaviourSupportPlanInPlace);
            if (DenyAccess) throw new AssessmentWorkspaceAccessException("Out of scope");
            if (Conflict) throw new AssessmentWorkspaceConflictException("Plan changed");
            return Task.FromResult(new StudentPlanModulesResponse((Guid)args[5]!, "W/\"124\"",
                new("2026 / 2027", null, null, null, null, null, null, null, null, null, null, null, false, true), []));
        }
    }

    private sealed class AccessContext : IDataverseAccessContextClient
    {
        public Task<DataverseAccessContext> GetAccessContextAsync(string email, Guid? entraObjectId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new DataverseAccessContext(true, Guid.NewGuid(), null, email, entraObjectId, "Teacher", "Teacher", false, true, false, null, null));
    }
}
