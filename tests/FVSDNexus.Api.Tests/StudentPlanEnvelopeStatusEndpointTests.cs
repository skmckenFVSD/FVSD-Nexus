using System.Net;
using System.Reflection;
using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Docusign;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanEnvelopeStatusEndpointTests
{
    [Theory]
    [InlineData(false, false, false, 401)]
    [InlineData(true, true, true, 403)]
    [InlineData(true, false, false, 400)]
    [InlineData(true, false, true, 200)]
    public async Task Status_button_POST_saves_and_returns_dates_only_with_authorized_same_origin_action(
        bool authenticated, bool denied, bool actionHeader, int expected)
    {
        var assessments = DispatchProxy.Create<IDataverseAssessmentWorkspaceClient, SignaturesProxy>();
        var proxy = (SignaturesProxy)(object)assessments;
        proxy.DenyAccess = denied;
        var docusign = new StatusClient(proxy.EnvelopeId);
        using var factory = new DevelopmentRoleEndpointTests.RoleWebApplicationFactory().WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IDataverseAccessContextClient, AccessContext>();
                services.AddSingleton(assessments);
                services.AddSingleton<IDocusignMcpClient>(docusign);
            }));
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"/api/class-assignments/teacher-sections/{Guid.NewGuid()}/students/{Guid.NewGuid()}/plans/{Guid.NewGuid()}/signatures/envelope-status");
        if (authenticated) request.Headers.Add("X-Test-Object-Id", "00000000-0000-0000-0000-000000000002");
        if (actionHeader) request.Headers.Add("X-FVSD-Nexus-Integration", "1");
        using var response = await client.SendAsync(request);
        Assert.Equal(expected, (int)response.StatusCode);
        Assert.Equal(expected == 200 ? 1 : 0, proxy.Writes);
        Assert.Equal(expected == 200 ? 2 : 0, docusign.ApiCalls);
        if (expected == 200)
        {
            var body = await response.Content.ReadAsStringAsync();
            Assert.Contains("signatures", body);
            Assert.Contains("2026-12-11", body);
            Assert.DoesNotContain(proxy.EnvelopeId.ToString(), body);
        }
    }

    [Theory]
    [InlineData(false, false, 401)]
    [InlineData(true, true, 403)]
    [InlineData(true, false, 200)]
    public async Task Status_requires_plan_access_before_using_the_shared_account(bool authenticated, bool denied, int expected)
    {
        var assessmentClient = DispatchProxy.Create<IDataverseAssessmentWorkspaceClient, SignaturesProxy>();
        var proxy = (SignaturesProxy)(object)assessmentClient;
        proxy.DenyAccess = denied;
        var mcp = new StatusClient(proxy.EnvelopeId);
        using var factory = new DevelopmentRoleEndpointTests.RoleWebApplicationFactory().WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IDataverseAccessContextClient, AccessContext>();
                services.AddSingleton(assessmentClient);
                services.AddSingleton<IDocusignMcpClient>(mcp);
            }));
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"/api/class-assignments/teacher-sections/{Guid.NewGuid()}/students/{Guid.NewGuid()}/plans/{Guid.NewGuid()}/signatures/envelope-status");
        if (authenticated) request.Headers.Add("X-Test-Object-Id", "00000000-0000-0000-0000-000000000002");
        using var response = await client.SendAsync(request);
        Assert.Equal(expected, (int)response.StatusCode);
        Assert.Equal(expected == 200 ? 1 : 0, mcp.Calls);
        if (expected == 200)
        {
            var body = await response.Content.ReadAsStringAsync();
            Assert.Contains("completed", body);
            Assert.DoesNotContain(proxy.EnvelopeId.ToString(), body);
            Assert.True(response.Headers.CacheControl?.NoStore);
            Assert.Equal(2, proxy.Calls);
        }
    }

    public class SignaturesProxy : DispatchProxy
    {
        public Guid EnvelopeId { get; } = Guid.NewGuid();
        public bool DenyAccess { get; set; }
        public int Calls { get; private set; }
        public int Writes { get; private set; }
        private readonly StudentPlanSignature signer = StudentPlanSignatureTrackingTests.Signer(17, 1);
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method?.Name == nameof(IDataverseAssessmentWorkspaceClient.SaveStudentPlanSignatureTrackingAsync))
            {
                if (DenyAccess) throw new AssessmentWorkspaceAccessException("Out of scope");
                var command = (StudentPlanSignatureTrackingCommand)args![6]!;
                Assert.False(command.NewRun);
                Assert.Equal(EnvelopeId, command.EnvelopeId);
                Assert.Equal(signer.Id, command.Recipients.Single().SignatureId);
                Writes++;
                return Task.FromResult(new StudentPlanSignaturesResponse((Guid)args[5]!, "2026 / 2027",
                    [signer with { DateSigned = "2026-12-11" }], Envelope: new(EnvelopeId.ToString(), new(2026, 12, 11), new(2026, 12, 11))));
            }
            if (method?.Name != nameof(IDataverseAssessmentWorkspaceClient.GetStudentPlanSignaturesAsync))
                throw new InvalidOperationException("Status checks must not write or query unrelated data.");
            Calls++;
            if (DenyAccess) throw new AssessmentWorkspaceAccessException("Out of scope");
            return Task.FromResult(new StudentPlanSignaturesResponse((Guid)args![5]!, "2026 / 2027", [signer],
                Envelope: new(EnvelopeId.ToString(), new DateOnly(2026, 12, 7), null)));
        }
    }
    private sealed class AccessContext : IDataverseAccessContextClient
    {
        public Task<DataverseAccessContext> GetAccessContextAsync(string email, Guid? entraObjectId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new DataverseAccessContext(true, Guid.NewGuid(), null, email, entraObjectId, "Teacher", "Teacher", false, true, false, null, null));
    }
    private sealed class StatusClient(Guid expectedId) : IDocusignMcpClient
    {
        public int ApiCalls { get; private set; }
        public int Calls { get; private set; }
        public Task<DocusignEnvelopeStatus> GetEnvelopeStatusAsync(Guid envelopeId, CancellationToken cancellationToken)
        { Assert.Equal(expectedId, envelopeId); Calls++; return Task.FromResult(new DocusignEnvelopeStatus(envelopeId, "completed", null, null, null)); }
        public Task<IReadOnlyList<DocusignMcpTool>> ListToolsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<DocusignEnvelopeStatus> GetEnvelopeStatusViaApiAsync(Guid envelopeId, CancellationToken cancellationToken)
        { Assert.Equal(expectedId, envelopeId); ApiCalls++; return Task.FromResult(new DocusignEnvelopeStatus(envelopeId, "completed", "2026-12-11T17:00:00Z", "2026-12-11T19:00:00Z", null)); }
        public Task<IReadOnlyList<DocusignRecipientStatus>> GetEnvelopeRecipientsViaApiAsync(Guid envelopeId, CancellationToken cancellationToken)
        { Assert.Equal(expectedId, envelopeId); ApiCalls++; return Task.FromResult<IReadOnlyList<DocusignRecipientStatus>>(
            [new("17", 1, "Person 17", "person17@example.test", "completed", "2026-12-11T17:00:00Z", "2026-12-11T19:00:00Z")]); }
    }
}
