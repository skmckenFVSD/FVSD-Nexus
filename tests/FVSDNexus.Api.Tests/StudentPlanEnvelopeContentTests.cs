using System.Text.Json;
using FVSDNexus.Api.Docusign;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanEnvelopeContentTests
{
    [Theory]
    [InlineData(1, "your child’s strengths", "Where available, you may also provide comments or feedback")]
    [InlineData(2, "the student’s strengths", "confirm the school’s review")]
    [InlineData(3, "the student’s strengths", "development and implementation")]
    [InlineData(4, "the student’s strengths", "Individual Education Plan process")]
    [InlineData(99, "the student’s strengths", "Individual Education Plan process")]
    public void Recipient_messages_follow_the_stable_signatory_role_and_keep_two_paragraphs(int role, string introduction, string purpose)
    {
        var email = StudentPlanEnvelopeContent.Recipient("Demo, Student", role);
        Assert.Equal("Student Program Plan - (Demo, Student)", email.Subject);
        Assert.Contains(introduction, email.Body);
        Assert.Contains(purpose, email.Body);
        Assert.Equal(2, email.Body.Split("\n\n").Length);
        Assert.DoesNotContain("\r", email.Body);
        var notification = email.RecipientNotification();
        Assert.Equal(email.Subject, notification["emailSubject"]);
        Assert.Equal(email.Body, notification["emailBody"]);
        Assert.DoesNotContain("emailBlurb", notification.Keys);
    }

    [Fact]
    public void Envelope_keeps_the_generic_wording_while_recipient_messages_are_role_specific()
    {
        var generic = StudentPlanEnvelopeContent.Envelope("  Élodie O’Neil-Smith  ");
        Assert.Equal("Student Program Plan - (Élodie O’Neil-Smith)", generic.Subject);
        Assert.EndsWith("Please review the plan and complete the requested acknowledgement or signature. The plan will continue to be reviewed and updated as the student progresses.", generic.Body);
        Assert.Equal(2, generic.Body.Split("\n\n").Length);
        foreach (var role in new[] { 1, 2, 3, 4 })
        {
            var recipient = StudentPlanEnvelopeContent.Recipient("Élodie O’Neil-Smith", role);
            Assert.Equal(generic.Subject, recipient.Subject);
            Assert.NotEqual(generic.Body, recipient.Body);
        }
    }

    [Fact]
    public void IPP_traceability_is_an_envelope_custom_field_and_never_changes_the_email_text()
    {
        var planId = Guid.NewGuid();
        var metadata = StudentPlanEnvelopeContent.DraftMetadata(planId, "Demo, Student");
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(metadata));
        var root = json.RootElement;
        Assert.Equal("created", root.GetProperty("status").GetString());
        Assert.Equal("Student Program Plan - (Demo, Student)", root.GetProperty("emailSubject").GetString());
        Assert.Equal(StudentPlanEnvelopeContent.Envelope("Demo, Student").Body, root.GetProperty("emailBlurb").GetString());
        var field = Assert.Single(root.GetProperty("customFields").GetProperty("textCustomFields").EnumerateArray());
        Assert.Equal("GUID: Student - IPP", field.GetProperty("name").GetString());
        Assert.Equal(planId.ToString("D"), field.GetProperty("value").GetString());
        Assert.Equal("false", field.GetProperty("show").GetString());
        Assert.DoesNotContain(planId.ToString(), root.GetProperty("emailSubject").GetString());
        Assert.DoesNotContain(planId.ToString(), root.GetProperty("emailBlurb").GetString());
    }

    [Fact]
    public void Missing_identity_cannot_produce_an_untraceable_draft()
    {
        Assert.Throws<ArgumentException>(() => StudentPlanEnvelopeContent.DraftMetadata(Guid.Empty, "Demo, Student"));
        Assert.Throws<ArgumentException>(() => StudentPlanEnvelopeContent.Envelope(" "));
        Assert.Throws<ArgumentException>(() => StudentPlanEnvelopeContent.Recipient("", 1));
    }
}
