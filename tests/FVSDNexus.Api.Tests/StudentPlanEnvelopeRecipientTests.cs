using System.Reflection;
using System.Text.Json;
using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Docusign;
using FVSDNexus.Api.Documents;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanEnvelopeRecipientTests
{
    private static StudentPlanSignature Recipient(int type = 1, int role = 1, int added = 1, int order = 1,
        bool host = false, bool comments = false) => new(Guid.NewGuid(), "Internal signature name", type, "Recipient type", role,
        role switch { 1 => "Parent / Guardian", 2 => "Principal", 3 => "Teacher", _ => "Specialist" },
        $"Recipient {added}", $"person{added}@example.test", order, added, comments,
        null, null, 0, "Active", 1, "Assigned", "\"v1\"", host);
    private static StudentPlanSignaturesResponse Response(params StudentPlanSignature[] recipients) => new(Guid.NewGuid(), "2026 / 2027", recipients);
    private static JsonDocument Json(StudentPlanPreparedRecipients prepared) => JsonDocument.Parse(JsonSerializer.Serialize(prepared.Payload));

    [Fact]
    public void Four_recipient_types_keep_their_actual_roles_messages_and_routing_order_and_use_the_designated_host()
    {
        var host = Recipient(1, 3, 7, 2, host: true);
        var parent = Recipient(2, 1, 1, 4, comments: true) with { SignatoryEmail = "" };
        var copy = Recipient(3, 4, 12, 3, comments: true);
        var view = Recipient(4, 2, 2, 1, comments: true);
        var prepared = StudentPlanEnvelopeRecipients.Prepare("Student, Demo", Response(parent, host, copy, view));
        using var json = Json(prepared);
        var remote = Assert.Single(json.RootElement.GetProperty("signers").EnumerateArray());
        Assert.Equal(host.SignatoryEmail, remote.GetProperty("email").GetString());
        Assert.Equal("7", remote.GetProperty("recipientId").GetString());
        Assert.Equal("2", remote.GetProperty("routingOrder").GetString());
        Assert.Contains("development and implementation", remote.GetProperty("emailNotification").GetProperty("emailBody").GetString());
        var inPerson = Assert.Single(json.RootElement.GetProperty("inPersonSigners").EnumerateArray());
        Assert.Equal(host.SignatoryName, inPerson.GetProperty("hostName").GetString());
        Assert.Equal(host.SignatoryEmail, inPerson.GetProperty("hostEmail").GetString());
        Assert.Equal(parent.SignatoryName, inPerson.GetProperty("signerName").GetString());
        Assert.Equal("inPersonSigner", inPerson.GetProperty("inPersonSigningType").GetString());
        Assert.Equal("Parent / Guardian", inPerson.GetProperty("roleName").GetString());
        Assert.Contains("your child’s strengths", inPerson.GetProperty("emailNotification").GetProperty("emailBody").GetString());
        Assert.False(inPerson.TryGetProperty("email", out _));
        Assert.Equal("sig_07_placeholder", Assert.Single(remote.GetProperty("tabs").GetProperty("signHereTabs").EnumerateArray())
            .GetProperty("anchorString").GetString());
        Assert.False(remote.GetProperty("tabs").TryGetProperty("textTabs", out _));
        Assert.Equal("comment_01_placeholder", Assert.Single(inPerson.GetProperty("tabs").GetProperty("textTabs").EnumerateArray())
            .GetProperty("anchorString").GetString());
        Assert.Equal(copy.SignatoryEmail, Assert.Single(json.RootElement.GetProperty("carbonCopies").EnumerateArray()).GetProperty("email").GetString());
        Assert.Equal(view.SignatoryEmail, Assert.Single(json.RootElement.GetProperty("certifiedDeliveries").EnumerateArray()).GetProperty("email").GetString());
        foreach (var group in json.RootElement.EnumerateObject())
        foreach (var recipient in group.Value.EnumerateArray())
        {
            Assert.Equal("Student Program Plan - (Student, Demo)", recipient.GetProperty("emailNotification").GetProperty("emailSubject").GetString());
            Assert.False(recipient.TryGetProperty("clientUserId", out _));
            Assert.False(recipient.TryGetProperty("embeddedRecipientStartURL", out _));
            Assert.Equal(group.Name is "signers" or "inPersonSigners", recipient.TryGetProperty("tabs", out _));
        }
        var parentBinding = prepared.Bindings.Single(binding => binding.SignatureId == parent.Id);
        Assert.Equal("\\sig_01_placeholder\\", parentBinding.SignatureAnchor);
        Assert.Equal("\\date_01_placeholder\\", parentBinding.DateAnchor);
        Assert.Equal("\\comment_01_placeholder\\", parentBinding.CommentsAnchor);
        Assert.Null(prepared.Bindings.Single(binding => binding.SignatureId == host.Id).CommentsAnchor);
        Assert.All(prepared.Bindings.Where(binding => binding.RecipientType is 3 or 4), binding =>
        { Assert.Null(binding.SignatureAnchor); Assert.Null(binding.DateAnchor); Assert.Null(binding.CommentsAnchor); });
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("multiple")]
    [InlineData("inactive")]
    [InlineData("wrong-role")]
    [InlineData("missing-name")]
    [InlineData("missing-email")]
    [InlineData("invalid-email")]
    public void In_person_signing_cannot_proceed_without_one_valid_active_designated_host(string problem)
    {
        var parent = Recipient(2, 1);
        var host = Recipient(1, 3, 2, 2, host: problem != "missing");
        host = problem switch
        {
            "inactive" => host with { StateCode = 1 },
            "wrong-role" => host with { SignatoryRole = 4 },
            "missing-name" => host with { SignatoryName = " " },
            "missing-email" => host with { SignatoryEmail = "" },
            "invalid-email" => host with { SignatoryEmail = "not an address" },
            _ => host,
        };
        var response = problem == "multiple" ? Response(parent, host, Recipient(1, 2, 3, 3, host: true)) : Response(parent, host);
        var error = Assert.Throws<ArgumentException>(() => StudentPlanEnvelopeRecipients.Prepare("Demo", response));
        Assert.True(error.Message.Contains("designated", StringComparison.OrdinalIgnoreCase)
            || error.Message.Contains("in-person", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Email_recipients_need_no_host_and_inactive_rows_do_not_get_added_or_renumber_the_others()
    {
        var first = Recipient(1, 3, 17, 1);
        var second = Recipient(1, 2, 4, 1);
        var inactive = Recipient(2, 1, 6, 2) with { StateCode = 1 };
        var prepared = StudentPlanEnvelopeRecipients.Prepare("Demo", Response(first, inactive, second));
        using var json = Json(prepared);
        Assert.False(json.RootElement.TryGetProperty("inPersonSigners", out _));
        var signers = json.RootElement.GetProperty("signers").EnumerateArray().ToArray();
        Assert.Equal(new[] { "4", "17" }, signers.Select(signer => signer.GetProperty("recipientId").GetString()));
        Assert.All(signers, signer => Assert.Equal("1", signer.GetProperty("routingOrder").GetString()));
        Assert.Equal("\\sig_17_placeholder\\", prepared.Bindings.Single(binding => binding.SignatureId == first.Id).SignatureAnchor);
    }

    [Theory]
    [InlineData("unsupported-type")]
    [InlineData("missing-name")]
    [InlineData("missing-email")]
    [InlineData("display-email")]
    [InlineData("invalid-order")]
    [InlineData("already-requested")]
    [InlineData("empty-id")]
    public void Invalid_recipient_data_stops_preparation(string problem)
    {
        var recipient = Recipient();
        recipient = problem switch
        {
            "unsupported-type" => recipient with { RecipientType = 99 },
            "missing-name" => recipient with { SignatoryName = "" },
            "missing-email" => recipient with { SignatoryEmail = "" },
            "display-email" => recipient with { SignatoryEmail = "Someone Else <someone@example.test>" },
            "invalid-order" => recipient with { SignatoryOrder = 0 },
            "already-requested" => recipient with { StatusCode = 2 },
            _ => recipient with { Id = Guid.Empty },
        };
        Assert.Throws<ArgumentException>(() => StudentPlanEnvelopeRecipients.Prepare("Demo", Response(recipient)));
    }

    [Fact]
    public void Duplicate_recipients_or_anchor_slots_empty_lists_and_an_existing_envelope_cannot_start_a_new_request()
    {
        var first = Recipient();
        Assert.Throws<ArgumentException>(() => StudentPlanEnvelopeRecipients.Prepare("Demo", Response(first, first with { SignatoryAddedOrder = 2 })));
        Assert.Throws<InvalidOperationException>(() => StudentPlanEnvelopeRecipients.Prepare("Demo", Response(first, Recipient())));
        Assert.Throws<InvalidOperationException>(() => StudentPlanEnvelopeRecipients.Prepare("Demo", Response(first with { SignatoryAddedOrder = 0 })));
        Assert.Throws<ArgumentException>(() => StudentPlanEnvelopeRecipients.Prepare("Demo", Response()));
        Assert.Throws<AssessmentWorkspaceConflictException>(() => StudentPlanEnvelopeRecipients.Prepare("Demo", Response(first) with
            { Envelope = new(Guid.NewGuid().ToString(), new DateOnly(2026, 12, 11), null) }));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Missing_host_is_a_hard_stop_before_reading_the_PDF_and_valid_host_prepares_the_selected_document(bool hostAvailable)
    {
        var client = DispatchProxy.Create<IDataverseAssessmentWorkspaceClient, PreparationProxy>();
        var reader = (PreparationProxy)(object)client;
        reader.HostAvailable = hostAvailable;
        var access = new DataverseAccessContext(true, Guid.NewGuid(), null, "requester@example.test", null,
            "Teacher", "Teacher", false, true, false, null, null);
        var prepare = new StudentPlanEnvelopePreparation(client);
        if (!hostAvailable)
        {
            var error = await Assert.ThrowsAsync<ArgumentException>(() => prepare.PrepareEnvelopeAsync(access, null, false,
                reader.Teacher, reader.Student, reader.Plan, reader.Document));
            Assert.Contains("designated", error.Message);
            Assert.Equal(0, reader.DocumentReads);
        }
        else
        {
            var prepared = await prepare.PrepareEnvelopeAsync(access, null, false,
                reader.Teacher, reader.Student, reader.Plan, reader.Document);
            Assert.Equal(1, reader.DocumentReads);
            Assert.Equal(reader.Document, prepared.DocumentId);
            Assert.Equal(2, prepared.RecipientBindings!.Count);
            using var json = JsonDocument.Parse(JsonSerializer.Serialize(prepared.Draft));
            Assert.Equal("created", json.RootElement.GetProperty("status").GetString());
            var inPerson = Assert.Single(json.RootElement.GetProperty("recipients").GetProperty("inPersonSigners").EnumerateArray());
            Assert.Equal("sig_01_placeholder", Assert.Single(inPerson.GetProperty("tabs").GetProperty("signHereTabs").EnumerateArray())
                .GetProperty("anchorString").GetString());
        }
    }

    [Fact]
    public void Completed_envelopes_allow_preparation_but_unfinished_ones_require_administrator_correction()
    {
        var plan = Response(Recipient()) with { Envelope = new(Guid.NewGuid().ToString(), null, new(2026, 12, 11)) };
        Assert.Single(StudentPlanEnvelopeRecipients.Prepare("Demo", plan).Bindings);
        var error = Assert.Throws<AssessmentWorkspaceConflictException>(() => StudentPlanEnvelopeRecipients.Prepare("Demo",
            plan with { Envelope = plan.Envelope with { SignatureCompletedDate = null } }));
        Assert.Contains("System Admin", error.Message);
    }

    public class PreparationProxy : DispatchProxy
    {
        internal readonly Guid Teacher = Guid.NewGuid(), Student = Guid.NewGuid(), Plan = Guid.NewGuid(), Document = Guid.NewGuid();
        internal bool HostAvailable; internal int DocumentReads;
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(Teacher, args![3]); Assert.Equal(Student, args[4]); Assert.Equal(Plan, args[5]);
            if (method?.Name == nameof(IDataverseAssessmentWorkspaceClient.GetStudentPlanModulesAsync))
                return Task.FromResult(new StudentPlanModulesResponse(Plan, "\"v1\"", StudentPlanOpeningPageSamples.Create(0).Details,
                    [], new("Student, Demo", "999999")));
            if (method?.Name == nameof(IDataverseAssessmentWorkspaceClient.GetStudentPlanSignaturesAsync))
                return Task.FromResult(new StudentPlanSignaturesResponse(Plan, "2026 / 2027",
                    [Recipient(2, 1), Recipient(1, 3, 2, 2, host: HostAvailable)]));
            if (method?.Name != nameof(IDataverseAssessmentWorkspaceClient.GetStudentPlanDocumentContentAsync))
                throw new InvalidOperationException("No envelope creation, send or Dataverse write is allowed during preparation.");
            Assert.Equal(Document, args[6]); DocumentReads++;
            return Task.FromResult(new StudentPlanDocumentContent(Document, "Selected.pdf", "application/pdf", "%PDF-example"u8.ToArray()));
        }
    }
}
