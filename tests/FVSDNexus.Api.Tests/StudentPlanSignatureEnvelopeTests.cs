using System.Text.Json;
using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanSignatureEnvelopeTests
{
    [Fact]
    public void Tracking_query_loads_the_three_fields_from_the_selected_parent_ipp()
    {
        var planId = Guid.NewGuid();
        var query = DataverseAssessmentWorkspaceClient.BuildStudentPlanSignatureEnvelopeQuery(planId);
        Assert.StartsWith($"fvsd_studentipps({planId:D})?", query);
        Assert.Contains("fvsd_docusignenvelopeid", query);
        Assert.Contains("fvsd_signaturerequestdate", query);
        Assert.Contains("fvsd_signaturecompleteddate", query);
    }

    [Fact]
    public void Envelope_id_stays_on_the_server_while_dates_and_active_state_are_serialized()
    {
        var envelope = Parse("""
            { "fvsd_docusignenvelopeid":"private-envelope-id",
              "fvsd_signaturerequestdate":"2026-12-07T00:00:00Z",
              "fvsd_signaturecompleteddate":"2026-12-09T00:00:00Z" }
            """);
        Assert.Equal("private-envelope-id", envelope.DocuSignEnvelopeId);
        Assert.Equal(new DateOnly(2026, 12, 7), envelope.SignatureRequestDate);
        Assert.Equal(new DateOnly(2026, 12, 9), envelope.SignatureCompletedDate);
        Assert.True(envelope.HasActiveEnvelope);
        Assert.False(envelope.HasIncompleteEnvelope);
        var json = JsonSerializer.Serialize(envelope, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.DoesNotContain("private-envelope-id", json);
        Assert.DoesNotContain("docuSignEnvelopeId", json);
        Assert.Contains("\"signatureRequestDate\":\"2026-12-07\"", json);
        Assert.Contains("\"hasActiveEnvelope\":true", json);
    }

    [Fact]
    public void Clearing_all_three_tracking_fields_removes_the_previous_run()
    {
        var cleared = Parse("""
            { "fvsd_docusignenvelopeid":null, "fvsd_signaturerequestdate":null,
              "fvsd_signaturecompleteddate":null }
            """);
        Assert.Null(cleared.DocuSignEnvelopeId);
        Assert.Null(cleared.SignatureRequestDate);
        Assert.Null(cleared.SignatureCompletedDate);
        Assert.False(cleared.HasActiveEnvelope);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"fvsd_docusignenvelopeid\":\"  \"}")]
    public void Blank_tracking_is_ready_for_another_run(string json)
    {
        var envelope = Parse(json);
        Assert.False(envelope.HasActiveEnvelope);
        Assert.Null(envelope.SignatureRequestDate);
        Assert.Null(envelope.SignatureCompletedDate);
    }

    [Fact]
    public void Existing_envelope_prevents_a_new_send_even_with_no_designation_issues()
    {
        var response = new StudentPlanSignaturesResponse(Guid.NewGuid(), "2026 / 2027", [],
            Envelope: new("envelope-id", new DateOnly(2026, 12, 7), null));
        Assert.Empty(response.SignatureReadinessIssues);
        Assert.False(response.CanSendForSignature);
        Assert.True((response with { Envelope = new(null, null, null) }).CanSendForSignature);
    }

    [Theory]
    [InlineData(null, false, false)]
    [InlineData(null, true, false)]
    [InlineData("envelope-id", false, true)]
    [InlineData("envelope-id", true, false)]
    public void Send_lock_requires_an_envelope_without_a_completion_date_even_if_request_date_is_missing(
        string? envelopeId, bool completed, bool blocked)
    {
        var envelope = new StudentPlanSignatureEnvelope(envelopeId, null, completed ? new(2026, 12, 11) : null);
        var response = new StudentPlanSignaturesResponse(Guid.NewGuid(), "2026 / 2027", [], Envelope: envelope);
        Assert.Equal(blocked, envelope.HasIncompleteEnvelope);
        Assert.Equal(!blocked, response.CanSendForSignature);
    }

    private static StudentPlanSignatureEnvelope Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return DataverseAssessmentWorkspaceClient.ParseStudentPlanSignatureEnvelope(document.RootElement);
    }
}
