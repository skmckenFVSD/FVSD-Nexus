using System.Text.Json;
using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanSignatureDesignationTests
{
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public void Only_teacher_and_principal_can_be_designated(int role, bool eligible)
    {
        var command = new StudentPlanSignatureCommand(1, role, "Signer", "signer@example.ca", 1, true,
            DesignatedInPersonAccount: true);
        Assert.Equal(eligible, StudentPlanSignatureDesignation.IsEligibleRole(role));
        if (eligible) StudentPlanSignatureDesignation.Validate(command);
        else Assert.Throws<ArgumentException>(() => StudentPlanSignatureDesignation.Validate(command));
        StudentPlanSignatureDesignation.Validate(command with { DesignatedInPersonAccount = false });
    }

    [Fact]
    public void Selecting_new_account_clears_previous_accounts_but_preserves_the_target()
    {
        var teacher = Signer(3, true);
        var principal = Signer(2, true);
        var guardian = Signer(1, false, 2);
        var current = new[] { teacher, principal, guardian };
        Assert.Equal(new[] { teacher }, StudentPlanSignatureDesignation.AccountsToClear(current, principal.Id, true));
        Assert.Equal(new[] { teacher, principal }, StudentPlanSignatureDesignation.AccountsToClear(current, null, true));
        Assert.Empty(StudentPlanSignatureDesignation.AccountsToClear(current, principal.Id, false));
    }

    [Fact]
    public void Missing_designation_blocks_in_person_signing_and_recovers_when_assigned()
    {
        var guardian = Signer(1, false, 2);
        var teacher = Signer(3, false);
        var missing = new StudentPlanSignaturesResponse(Guid.NewGuid(), "2026 / 2027", [guardian, teacher]);
        Assert.False(missing.CanSendForSignature);
        Assert.Single(missing.SignatureReadinessIssues);
        var ready = missing with { Signatures = [guardian, teacher with { DesignatedInPersonAccount = true }] };
        Assert.True(ready.CanSendForSignature);
        Assert.Empty(ready.SignatureReadinessIssues);
        Assert.False((ready with { Signatures = [guardian] }).CanSendForSignature);
        Assert.False((ready with { Signatures = [guardian, teacher with { DesignatedInPersonAccount = true, StateCode = 1 }] }).CanSendForSignature);
    }

    [Fact]
    public void Ordinary_signers_do_not_require_a_designation_and_invalid_existing_designations_are_flagged()
    {
        Assert.Empty(StudentPlanSignatureDesignation.ReadinessIssues([Signer(1, false)]));
        Assert.Single(StudentPlanSignatureDesignation.ReadinessIssues([Signer(1, true)]));
        Assert.Single(StudentPlanSignatureDesignation.ReadinessIssues([Signer(2, true), Signer(3, true)]));
    }

    [Fact]
    public void Signature_query_and_parser_round_trip_the_boolean_field_and_default_missing_values_to_false()
    {
        Assert.Contains("fvsd_designatedinpersonaccount", DataverseAssessmentWorkspaceClient.BuildStudentPlanSignaturesQuery(Guid.NewGuid()));
        using var document = JsonDocument.Parse("""
            { "value": [
                { "fvsd_studentippsignatureid":"00000000-0000-0000-0000-000000000001", "fvsd_designatedinpersonaccount":true },
                { "fvsd_studentippsignatureid":"00000000-0000-0000-0000-000000000002", "fvsd_designatedinpersonaccount":false },
                { "fvsd_studentippsignatureid":"00000000-0000-0000-0000-000000000003" }
            ] }
            """);
        var parsed = DataverseAssessmentWorkspaceClient.ParseStudentPlanSignatures(document.RootElement);
        Assert.Equal(new[] { true, false, false }, parsed.Select(signature => signature.DesignatedInPersonAccount));
    }

    [Fact]
    public void Transaction_places_all_writes_in_one_changeset_with_versions_and_crlf()
    {
        var payload = new Dictionary<string, object?> { ["fvsd_designatedinpersonaccount"] = true, ["fvsd_signatoryname"] = "A\r\nB" };
        var body = DataverseSignatureChangeSet.Build(new Uri("https://example.test/api/data/v9.2/"), "batch_test", "changeset_test",
            [new(HttpMethod.Patch, "fvsd_studentipps(1)", payload, "W/\"1\""),
             new(HttpMethod.Patch, "fvsd_studentippsignatures(2)", payload, "W/\"2\"")]);
        Assert.Contains("Content-Type: multipart/mixed; boundary=changeset_test\r\n", body);
        Assert.Contains("If-Match: W/\"1\"\r\n", body);
        Assert.Contains("If-Match: W/\"2\"\r\n", body);
        Assert.Contains("\"fvsd_signatoryname\":\"A\\r\\nB\"", body);
        Assert.EndsWith("--changeset_test--\r\n--batch_test--\r\n", body);
        Assert.DoesNotContain("\n", body.Replace("\r\n", ""));
    }

    [Fact]
    public void Batch_http_success_does_not_hide_failed_or_missing_inner_operations()
    {
        DataverseSignatureChangeSet.EnsureSuccess("HTTP/1.1 204 No Content\r\n\r\nHTTP/1.1 201 Created\r\n", 2);
        Assert.Throws<AssessmentWorkspaceConflictException>(() => DataverseSignatureChangeSet.EnsureSuccess("HTTP/1.1 412 Precondition Failed\r\n", 2));
        Assert.Throws<HttpRequestException>(() => DataverseSignatureChangeSet.EnsureSuccess("HTTP/1.1 403 Forbidden\r\n", 2));
        Assert.Throws<HttpRequestException>(() => DataverseSignatureChangeSet.EnsureSuccess("HTTP/1.1 204 No Content\r\n", 2));
        Assert.Throws<HttpRequestException>(() => DataverseSignatureChangeSet.EnsureSuccess("", 2));
    }

    private static StudentPlanSignature Signer(int role, bool designated, int recipient = 1) => new(
        Guid.NewGuid(), "Signature", recipient, "Recipient", role, "Role", "Signer", "signer@example.ca",
        1, 1, true, null, null, 0, "Active", 1, "Assigned", "W/\"1\"", designated);
}
