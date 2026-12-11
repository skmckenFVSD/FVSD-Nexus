using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Docusign;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanSignatureReviewEndpointTests
{
    [Theory]
    [InlineData(false, false, 401)]
    [InlineData(true, false, 400)]
    [InlineData(true, true, 200)]
    public async Task Review_endpoint_requires_authentication_and_an_app_action_and_returns_no_PDF_bytes(bool authenticated, bool actionHeader, int expected)
    {
        var assessments = DispatchProxy.Create<IDataverseAssessmentWorkspaceClient, StudentPlanSignatureWorkflowTests.Reader>();
        var reader = (StudentPlanSignatureWorkflowTests.Reader)(object)assessments;
        reader.Document = Guid.NewGuid();
        var sender = new Sender();
        using var factory = new DevelopmentRoleEndpointTests.RoleWebApplicationFactory().WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton(assessments);
                services.AddSingleton<IDataverseAccessContextClient, Access>();
                services.AddSingleton<IDocusignSenderIdentity>(sender);
            }));
        using var client = factory.CreateClient();
        var prefix = $"/api/class-assignments/teacher-sections/{Guid.NewGuid()}/students/{Guid.NewGuid()}/plans/{reader.Plan.PlanId}";
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{prefix}/documents/{reader.Document}/signature-review");
        if (authenticated) request.Headers.Add("X-Test-Object-Id", "00000000-0000-0000-0000-000000000002");
        if (actionHeader) request.Headers.Add("X-FVSD-Nexus-Integration", "1");
        using var response = await client.SendAsync(request);
        Assert.Equal(expected, (int)response.StatusCode);
        Assert.Equal(expected == 200 ? 1 : 0, sender.Calls);
        Assert.Equal(0, reader.Writes);
        if (expected != 200) return;
        var body = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(body);
        Assert.True(json.RootElement.GetProperty("canSend").GetBoolean());
        Assert.DoesNotContain("documentBase64", body);
        Assert.DoesNotContain("%PDF", body);
        Assert.True(response.Headers.CacheControl?.NoStore);
        using var sendRequest = new HttpRequestMessage(HttpMethod.Post, $"{prefix}/signatures/send")
        {
            Content = JsonContent.Create(new { reviewId = json.RootElement.GetProperty("reviewId").GetGuid(), confirmDocument = false })
        };
        sendRequest.Headers.Add("X-Test-Object-Id", "00000000-0000-0000-0000-000000000002");
        sendRequest.Headers.Add("X-FVSD-Nexus-Integration", "1");
        using var rejected = await client.SendAsync(sendRequest);
        Assert.Equal(400, (int)rejected.StatusCode);
        Assert.Equal(0, reader.Writes);
    }

    private sealed class Sender : IDocusignSenderIdentity
    {
        internal int Calls;
        public Task<string> EmailAsync(CancellationToken cancellationToken) { Calls++; return Task.FromResult("test@fvsd.ab.ca"); }
    }
    private sealed class Access : IDataverseAccessContextClient
    {
        public Task<DataverseAccessContext> GetAccessContextAsync(string email, Guid? entraObjectId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new DataverseAccessContext(true, Guid.NewGuid(), null, email, entraObjectId, "Teacher", "Teacher", false, true, false, null, null));
    }
}
