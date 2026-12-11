using System.Reflection;
using System.Text.Json;
using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Docusign;
using FVSDNexus.Api.Documents;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanSignatureWorkflowTests
{
    [Fact]
    public async Task Get_signatures_reviews_the_exact_saved_PDF_and_fixed_messages_without_creating_or_sending()
    {
        using var fixture = new Fixture();
        var review = await fixture.Review();
        Assert.Equal("Selected.pdf", review.FileName);
        Assert.Equal(Fixture.Owner, review.SenderEmail);
        Assert.True(review.CanSend);
        Assert.Equal("Student Program Plan - (Student, Demo)", review.EmailSubject);
        Assert.Single(review.Recipients);
        Assert.Equal(0, fixture.Sending.Creates);
        Assert.Equal(0, fixture.Proxy.Writes);
    }

    [Fact]
    public async Task Explicit_send_creates_one_draft_validates_tabs_sends_and_saves_tracking_and_repeated_clicks_reuse_success()
    {
        using var fixture = new Fixture();
        var review = await fixture.Review();
        var first = await fixture.Send(review.ReviewId);
        var second = await fixture.Send(review.ReviewId);
        Assert.Equal(first.Envelope, second.Envelope);
        Assert.Equal(fixture.Sending.Id.ToString(), first.Envelope!.DocuSignEnvelopeId);
        Assert.Equal(new DateOnly(2026, 12, 11), first.Envelope.SignatureRequestDate);
        Assert.Null(first.Envelope.SignatureCompletedDate);
        Assert.Equal(1, fixture.Sending.Creates);
        Assert.Equal(1, fixture.Sending.Sends);
        Assert.Equal(1, fixture.Proxy.Writes);
        Assert.Equal(new[] { "lookup", "create", "validate", "send" }, fixture.Sending.Events);
        Assert.Equal("created", fixture.Sending.Draft!["status"]);
        using var draft = JsonDocument.Parse(JsonSerializer.Serialize(fixture.Sending.Draft));
        Assert.Equal("Selected.pdf", draft.RootElement.GetProperty("documents")[0].GetProperty("name").GetString());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Retry_after_a_lost_send_response_or_failed_tracking_does_not_send_twice(bool lostSend)
    {
        using var fixture = new Fixture();
        var review = await fixture.Review();
        fixture.Sending.LoseSendResponse = lostSend;
        fixture.Proxy.FailWriteOnce = !lostSend;
        await Assert.ThrowsAsync<HttpRequestException>(() => fixture.Send(review.ReviewId));
        var recovered = await fixture.Send(review.ReviewId);
        Assert.Equal(fixture.Sending.Id.ToString(), recovered.Envelope!.DocuSignEnvelopeId);
        Assert.Equal(1, fixture.Sending.Creates);
        Assert.Equal(1, fixture.Sending.Sends);
        Assert.Equal(1, fixture.Proxy.Writes);
    }

    [Fact]
    public async Task A_draft_with_missing_resolved_tabs_is_never_sent_and_does_not_update_Dataverse()
    {
        using var fixture = new Fixture();
        var review = await fixture.Review();
        fixture.Sending.InvalidTabs = true;
        await Assert.ThrowsAsync<DocusignConnectionException>(() => fixture.Send(review.ReviewId));
        Assert.Equal(1, fixture.Sending.Creates);
        Assert.Equal(0, fixture.Sending.Sends);
        Assert.Equal(0, fixture.Proxy.Writes);
    }

    [Fact]
    public async Task Changed_PDF_and_new_unfinished_envelope_block_send_after_the_review()
    {
        using var fixture = new Fixture();
        var review = await fixture.Review();
        fixture.Proxy.Pdf = "%PDF-changed"u8.ToArray();
        await Assert.ThrowsAsync<AssessmentWorkspaceConflictException>(() => fixture.Send(review.ReviewId));
        fixture.Proxy.Pdf = Fixture.Pdf;
        fixture.Proxy.Plan = fixture.Proxy.Plan with { Envelope = new(Guid.NewGuid().ToString(), new(2026, 12, 11), null) };
        await Assert.ThrowsAsync<AssessmentWorkspaceConflictException>(() => fixture.Send(review.ReviewId));
        Assert.Equal(0, fixture.Sending.Creates);
    }

    [Fact]
    public async Task Other_users_missing_confirmation_and_changed_sender_cannot_send_a_review()
    {
        using var fixture = new Fixture();
        var review = await fixture.Review();
        await Assert.ThrowsAsync<AssessmentWorkspaceAccessException>(() => fixture.Workflow.SendAsync(fixture.Access, null, false,
            "someone@example.test", fixture.Teacher, fixture.Student, fixture.Proxy.Plan.PlanId, new(review.ReviewId, true), default));
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Workflow.SendAsync(fixture.Access, null, false,
            Fixture.Owner, fixture.Teacher, fixture.Student, fixture.Proxy.Plan.PlanId, new(review.ReviewId, false), default));
        fixture.Sender.Email = "principal@example.test";
        await Assert.ThrowsAsync<AssessmentWorkspaceAccessException>(() => fixture.Send(review.ReviewId));
        Assert.Equal(0, fixture.Sending.Creates);
    }

    [Fact]
    public async Task A_different_connected_sender_is_shown_but_cannot_be_used_as_an_implicit_fallback()
    {
        using var fixture = new Fixture();
        fixture.Sender.Email = "principal@example.test";
        var review = await fixture.Review();
        Assert.False(review.CanSend);
        Assert.Contains("Principal fallback", review.SendUnavailableReason);
    }

    private sealed class Fixture : IDisposable
    {
        internal const string Owner = "teacher@example.test";
        internal static readonly byte[] Pdf = "%PDF-synthetic"u8.ToArray();
        private readonly string directory = Path.Combine(Path.GetTempPath(), "Nexus-signature-tests-" + Guid.NewGuid().ToString("N"));
        private readonly MemoryCache cache = new(new MemoryCacheOptions());
        internal readonly Guid Teacher = Guid.NewGuid(), Student = Guid.NewGuid(), Document = Guid.NewGuid();
        internal readonly DataverseAccessContext Access = new(true, Guid.NewGuid(), null, Owner, null, "Teacher", "Teacher", false, true, false, null, null);
        internal readonly Reader Proxy;
        internal readonly Sender Sender = new();
        internal readonly Sending Sending = new();
        internal readonly StudentPlanSignatureWorkflow Workflow;
        internal Fixture()
        {
            var reader = DispatchProxy.Create<IDataverseAssessmentWorkspaceClient, Reader>();
            Proxy = (Reader)(object)reader;
            Proxy.Document = Document;
            var store = new StudentPlanSignatureReviewStore(cache, new EphemeralDataProtectionProvider(),
                Options.Create(new DocusignOptions { TokenStorePath = Path.Combine(directory, "connection.protected") }));
            Workflow = new(new(reader), reader, new(reader), store, Sending, new Status(Sending), Sender, TimeProvider.System);
        }
        internal Task<StudentPlanSignatureReview> Review() => Workflow.ReviewAsync(Access, null, false, Owner, Teacher, Student,
            Proxy.Plan.PlanId, Document, default);
        internal Task<StudentPlanSignaturesResponse> Send(Guid review) => Workflow.SendAsync(Access, null, false, Owner, Teacher, Student,
            Proxy.Plan.PlanId, new(review, true), default);
        public void Dispose() { cache.Dispose(); if (Directory.Exists(directory)) Directory.Delete(directory, true); }
    }

    public class Reader : DispatchProxy
    {
        internal StudentPlanSignaturesResponse Plan = StudentPlanSignatureTrackingTests.Plan(StudentPlanSignatureTrackingTests.Signer(17, 1));
        internal Guid Document;
        internal byte[] Pdf = Fixture.Pdf;
        internal int Writes;
        internal bool FailWriteOnce;
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(Plan.PlanId, args![5]);
            if (method?.Name == nameof(IDataverseAssessmentWorkspaceClient.GetStudentPlanModulesAsync))
                return Task.FromResult(new StudentPlanModulesResponse(Plan.PlanId, "W/\"1\"", StudentPlanOpeningPageSamples.Create(0).Details, [], new("Student, Demo", "999999")));
            if (method?.Name == nameof(IDataverseAssessmentWorkspaceClient.GetStudentPlanSignaturesAsync)) return Task.FromResult(Plan);
            if (method?.Name == nameof(IDataverseAssessmentWorkspaceClient.GetStudentPlanDocumentContentAsync))
            { Assert.Equal(Document, args[6]); return Task.FromResult(new StudentPlanDocumentContent(Document, "Selected.pdf", "application/pdf", Pdf)); }
            Assert.Equal(nameof(IDataverseAssessmentWorkspaceClient.SaveStudentPlanSignatureTrackingAsync), method?.Name);
            if (FailWriteOnce) { FailWriteOnce = false; throw new HttpRequestException("Synthetic Dataverse interruption"); }
            var command = (StudentPlanSignatureTrackingCommand)args[6]!;
            StudentPlanSignatureTracking.BuildWrites(Plan.PlanId, "W/\"1\"", Plan, command);
            Writes++;
            Plan = Plan with { Envelope = new(command.EnvelopeId.ToString(), DateOnly.Parse(StudentPlanSignatureTracking.LocalDate(command.RequestedAt!.Value)), null) };
            return Task.FromResult(Plan);
        }
    }
    private sealed class Sender : IDocusignSenderIdentity
    {
        internal string Email = Fixture.Owner;
        public Task<string> EmailAsync(CancellationToken cancellationToken) => Task.FromResult(Email);
    }
    private sealed class Sending : IDocusignEnvelopeSendingClient
    {
        internal readonly Guid Id = Guid.NewGuid();
        internal readonly List<string> Events = [];
        internal Dictionary<string, object?>? Draft;
        internal int Creates, Sends;
        internal bool Sent, InvalidTabs, LoseSendResponse;
        public Task<Guid?> FindAsync(string transactionId, CancellationToken cancellationToken) { Events.Add("lookup"); return Task.FromResult<Guid?>(null); }
        public Task<Guid> CreateAsync(Dictionary<string, object?> draft, string transactionId, CancellationToken cancellationToken)
        { Events.Add("create"); Creates++; Draft = draft; return Task.FromResult(Id); }
        public Task ValidateDraftAsync(Guid envelopeId, StudentPlanPreparedEnvelopeDocument prepared, CancellationToken cancellationToken)
        { Assert.Equal(Id, envelopeId); Events.Add("validate"); if (InvalidTabs) throw new DocusignConnectionException("Synthetic missing tabs"); return Task.CompletedTask; }
        public Task SendAsync(Guid envelopeId, CancellationToken cancellationToken)
        { Assert.Equal(Id, envelopeId); Events.Add("send"); Sends++; Sent = true; if (LoseSendResponse) { LoseSendResponse = false; throw new HttpRequestException("Synthetic lost send response"); } return Task.CompletedTask; }
    }
    private sealed class Status(Sending sending) : IDocusignMcpClient
    {
        public Task<DocusignEnvelopeStatus> GetEnvelopeStatusViaApiAsync(Guid envelopeId, CancellationToken cancellationToken)
        { Assert.Equal(sending.Id, envelopeId); return Task.FromResult(new DocusignEnvelopeStatus(envelopeId, sending.Sent ? "sent" : "created", sending.Sent ? "2026-12-11T20:00:00Z" : null, null, null)); }
        public Task<IReadOnlyList<DocusignMcpTool>> ListToolsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<DocusignEnvelopeStatus> GetEnvelopeStatusAsync(Guid envelopeId, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
