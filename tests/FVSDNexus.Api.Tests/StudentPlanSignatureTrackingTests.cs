using System.Text.Json;
using System.Reflection;
using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Docusign;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanSignatureTrackingTests
{
    internal static StudentPlanSignature Signer(int added, int order, int type = 1) => new(Guid.NewGuid(), "Internal", type, "Type", 3,
        "Teacher", $"Person {added}", $"person{added}@example.test", order, added, false,
        DateTimeOffset.Parse("2025-01-01T12:00:00Z"), "2025-01-02", 0, "Active", 1, "Assigned", "W/\"1\"");
    internal static StudentPlanSignaturesResponse Plan(params StudentPlanSignature[] signatures) =>
        new(Guid.NewGuid(), "2026 / 2027", signatures, Envelope: new(Guid.NewGuid().ToString(), new(2025, 1, 1), new(2025, 1, 2)));
    internal static DocusignEnvelopeStatus Sent(Guid id) => new(id, "sent", "2026-12-12T01:30:00Z", null, null);

    [Fact]
    public void Confirmed_send_replaces_parent_run_clears_completion_and_updates_only_first_active_row_in_one_transaction()
    {
        var later = Signer(1, 2);
        var first = Signer(17, 1);
        var inactive = Signer(2, 0) with { StateCode = 1 };
        var plan = Plan(later, inactive, first);
        var envelope = Guid.NewGuid();
        var command = StudentPlanEnvelopeTracking.Sent(plan, Sent(envelope));
        var writes = StudentPlanSignatureTracking.BuildWrites(plan.PlanId, "W/\"parent\"", plan, command);
        Assert.Equal(2, writes.Count);
        Assert.Equal(envelope.ToString(), writes[0].Payload["fvsd_docusignenvelopeid"]);
        Assert.Equal("2026-12-11", writes[0].Payload["fvsd_signaturerequestdate"]); // Alberta date, not UTC date.
        Assert.Null(writes[0].Payload["fvsd_signaturecompleteddate"]);
        Assert.Equal($"fvsd_studentippsignatures({first.Id:D})", writes[1].RelativeUri);
        Assert.Null(writes[1].Payload["fvsd_datesigned"]);
        Assert.Equal(DateTimeOffset.Parse("2026-12-12T01:30:00Z"), DateTimeOffset.Parse((string)writes[1].Payload["fvsd_daterequested"]!));
        var batch = DataverseSignatureChangeSet.Build(new("https://example.test/api/data/v9.2/"), "batch", "changeset", writes);
        Assert.Contains("If-Match: W/\"parent\"", batch);
        Assert.Contains("If-Match: W/\"1\"", batch);
        Assert.DoesNotContain(later.Id.ToString(), batch);
        Assert.DoesNotContain(inactive.Id.ToString(), batch);
    }

    [Theory]
    [InlineData("created")]
    [InlineData("declined")]
    [InlineData("voided")]
    public void Draft_and_unsuccessful_send_states_do_not_produce_tracking_updates(string status) =>
        Assert.Throws<DocusignConnectionException>(() => StudentPlanEnvelopeTracking.Sent(Plan(Signer(1, 1)), Sent(Guid.NewGuid()) with { Status = status }));

    [Fact]
    public void No_sent_timestamp_or_no_active_signatory_stops_success_tracking()
    {
        Assert.Throws<DocusignConnectionException>(() => StudentPlanEnvelopeTracking.Sent(Plan(Signer(1, 1)), Sent(Guid.NewGuid()) with { SentDateTime = null }));
        Assert.Throws<AssessmentWorkspaceConflictException>(() => StudentPlanEnvelopeTracking.Sent(Plan(), Sent(Guid.NewGuid())));
    }

    [Fact]
    public void Incomplete_existing_run_cannot_be_replaced_through_the_post_send_hook_or_tracking_writer()
    {
        var complete = Plan(Signer(1, 1));
        var command = StudentPlanEnvelopeTracking.Sent(complete, Sent(Guid.NewGuid()));
        var incomplete = complete with { Envelope = complete.Envelope! with { SignatureCompletedDate = null } };
        Assert.Throws<AssessmentWorkspaceConflictException>(() => StudentPlanEnvelopeTracking.Sent(incomplete, Sent(Guid.NewGuid())));
        Assert.Throws<AssessmentWorkspaceConflictException>(() => StudentPlanSignatureTracking.BuildWrites(incomplete.PlanId,
            "W/\"1\"", incomplete, command));
    }

    [Fact]
    public void Status_maps_dates_by_identity_and_stable_id_clears_pending_old_dates_and_sets_parent_completion()
    {
        var first = Signer(17, 1);
        var second = Signer(4, 2, 2);
        var copy = Signer(9, 3, 3);
        var plan = Plan(first, second, copy);
        var envelope = Sent(Guid.Parse(plan.Envelope!.DocuSignEnvelopeId!)) with { Status = "completed", CompletedDateTime = "2026-12-13T02:00:00Z" };
        var recipients = new[] {
            new DocusignRecipientStatus("4", 2, second.SignatoryName, null, "completed", "2026-12-12T18:00:00Z", "2026-12-12T22:00:00Z"),
            new DocusignRecipientStatus("17", 1, first.SignatoryName, first.SignatoryEmail, "completed", envelope.SentDateTime, "2026-12-12T02:00:00Z"),
            new DocusignRecipientStatus("9", 3, copy.SignatoryName, copy.SignatoryEmail, "completed", null, null),
        };
        var command = StudentPlanEnvelopeTracking.Status(plan, envelope, recipients);
        var writes = StudentPlanSignatureTracking.BuildWrites(plan.PlanId, "W/\"parent\"", plan, command);
        Assert.Equal(4, writes.Count);
        Assert.Equal("2026-12-12", writes[0].Payload["fvsd_signaturecompleteddate"]);
        Assert.Equal("2026-12-11", writes.Single(write => write.RelativeUri.Contains(first.Id.ToString())).Payload["fvsd_datesigned"]);
        Assert.Equal("2026-12-12", writes.Single(write => write.RelativeUri.Contains(second.Id.ToString())).Payload["fvsd_datesigned"]);
        Assert.Null(writes.Single(write => write.RelativeUri.Contains(copy.Id.ToString())).Payload["fvsd_datesigned"]);
        Assert.Null(writes.Single(write => write.RelativeUri.Contains(copy.Id.ToString())).Payload["fvsd_daterequested"]);
    }

    [Fact]
    public void Legacy_auto_assigned_ids_use_unique_full_identity_never_position_and_incomplete_lists_are_rejected()
    {
        var signer = Signer(17, 1);
        var plan = Plan(signer);
        var envelope = Sent(Guid.Parse(plan.Envelope!.DocuSignEnvelopeId!));
        var recipient = new DocusignRecipientStatus("1", 1, signer.SignatoryName, signer.SignatoryEmail, "sent", envelope.SentDateTime, null);
        Assert.Equal(signer.Id, StudentPlanEnvelopeTracking.Status(plan, envelope, [recipient]).Recipients.Single().SignatureId);
        Assert.Throws<AssessmentWorkspaceConflictException>(() => StudentPlanEnvelopeTracking.Status(plan, envelope, []));
        Assert.Throws<AssessmentWorkspaceConflictException>(() => StudentPlanEnvelopeTracking.Status(plan, envelope, [recipient with { Name = "Someone else" }]));
        Assert.Throws<AssessmentWorkspaceConflictException>(() => StudentPlanEnvelopeTracking.Status(plan, envelope, [recipient, recipient]));
    }

    [Fact]
    public void Mismatched_run_changed_signatory_versions_missing_completion_and_invalid_timestamps_stop_updates()
    {
        var signer = Signer(1, 1);
        var plan = Plan(signer);
        var envelope = Sent(Guid.Parse(plan.Envelope!.DocuSignEnvelopeId!));
        var recipient = new DocusignRecipientStatus("1", 1, signer.SignatoryName, signer.SignatoryEmail, "sent", envelope.SentDateTime, null);
        var command = StudentPlanEnvelopeTracking.Status(plan, envelope, [recipient]);
        Assert.Throws<AssessmentWorkspaceConflictException>(() => StudentPlanSignatureTracking.BuildWrites(plan.PlanId, "W/\"2\"",
            plan with { Signatures = [signer with { ETag = "W/\"2\"" }] }, command));
        Assert.Throws<AssessmentWorkspaceConflictException>(() => StudentPlanSignatureTracking.BuildWrites(plan.PlanId, "W/\"2\"",
            plan with { Envelope = new(Guid.NewGuid().ToString(), new(2026, 12, 11), null) }, command));
        Assert.Throws<DocusignConnectionException>(() => StudentPlanEnvelopeTracking.Status(plan, envelope with { Status = "completed" }, [recipient]));
        Assert.Throws<DocusignConnectionException>(() => StudentPlanEnvelopeTracking.Status(plan, envelope, [recipient with { SignedDateTime = "invalid" }]));
        Assert.Throws<AssessmentWorkspaceConflictException>(() => StudentPlanEnvelopeTracking.Status(plan, envelope with { EnvelopeId = Guid.NewGuid() }, [recipient]));
    }

    [Theory]
    [InlineData("created")]
    [InlineData("sent")]
    public async Task Post_send_hook_performs_no_save_for_a_draft_and_passes_only_a_confirmed_send_to_scoped_persistence(string status)
    {
        var client = DispatchProxy.Create<IDataverseAssessmentWorkspaceClient, TrackingProxy>();
        var proxy = (TrackingProxy)(object)client;
        var plan = Plan(Signer(17, 1));
        var prepared = new StudentPlanPreparedEnvelopeDocument(plan.PlanId, Guid.NewGuid(), "Selected.pdf", new(),
            SignaturesAtPreparation: plan);
        var access = new DataverseAccessContext(true, Guid.NewGuid(), null, "teacher@example.test", null,
            "Teacher", "Teacher", false, true, false, null, null);
        var hook = new StudentPlanEnvelopePostSend(client);
        var confirmation = Sent(Guid.NewGuid()) with { Status = status };
        if (status == "created")
            await Assert.ThrowsAsync<DocusignConnectionException>(() => hook.RecordAsync(access, null, false, Guid.NewGuid(), Guid.NewGuid(), prepared, confirmation));
        else
        {
            await hook.RecordAsync(access, null, false, Guid.NewGuid(), Guid.NewGuid(), prepared, confirmation);
            Assert.Equal(plan.PlanId, proxy.PlanId);
            Assert.Equal(confirmation.EnvelopeId, proxy.Command!.EnvelopeId);
            Assert.True(proxy.Command.NewRun);
        }
        Assert.Equal(status == "sent" ? 1 : 0, proxy.Writes);
    }

    public class TrackingProxy : DispatchProxy
    {
        internal int Writes;
        internal Guid PlanId;
        internal StudentPlanSignatureTrackingCommand? Command;
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(IDataverseAssessmentWorkspaceClient.SaveStudentPlanSignatureTrackingAsync), method?.Name);
            PlanId = (Guid)args![5]!;
            Command = (StudentPlanSignatureTrackingCommand)args[6]!;
            Writes++;
            return Task.FromResult(new StudentPlanSignaturesResponse(PlanId, "2026 / 2027", []));
        }
    }
}
