using System.Text.Json;
using FVSDNexus.Api.Docusign;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanEnvelopeTabTests
{
    private static StudentPlanEnvelopeRecipientBinding Binding(int type = 1, bool comments = true) =>
        new(Guid.NewGuid(), "17", type, 17, 2, "\\sig_17_placeholder\\", "\\date_17_placeholder\\",
            comments ? "\\comment_17_placeholder\\" : null);

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Signer_and_hosted_signer_tabs_use_stable_anchor_slot_labels_and_requirements_without_offsets(int type)
    {
        var binding = Binding(type);
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(StudentPlanEnvelopeTabs.Prepare(binding)));
        var signature = Assert.Single(json.RootElement.GetProperty("signHereTabs").EnumerateArray());
        var date = Assert.Single(json.RootElement.GetProperty("dateSignedTabs").EnumerateArray());
        var comments = Assert.Single(json.RootElement.GetProperty("textTabs").EnumerateArray());
        Assert.Equal("Signature", signature.GetProperty("tabLabel").GetString());
        Assert.Equal("false", signature.GetProperty("optional").GetString());
        Assert.Equal("sig_17_placeholder", signature.GetProperty("anchorString").GetString());
        Assert.Equal("Date Signed", date.GetProperty("tabLabel").GetString());
        Assert.Equal("date_17_placeholder", date.GetProperty("anchorString").GetString());
        // DateSigned is a platform-populated field, not an editable required Text field.
        Assert.False(date.TryGetProperty("required", out _));
        Assert.Equal("Any Comments", comments.GetProperty("tabLabel").GetString());
        Assert.Equal("comment_17_placeholder", comments.GetProperty("anchorString").GetString());
        Assert.Equal("false", comments.GetProperty("required").GetString());
        Assert.Equal("false", comments.GetProperty("locked").GetString());
        foreach (var tab in new[] { signature, date, comments })
        {
            Assert.Equal("1", tab.GetProperty("documentId").GetString());
            Assert.Equal("17", tab.GetProperty("recipientId").GetString());
            Assert.Equal("false", tab.GetProperty("anchorMatchWholeWord").GetString());
            Assert.Equal("false", tab.GetProperty("anchorIgnoreIfNotPresent").GetString());
            Assert.DoesNotContain('\\', tab.GetProperty("anchorString").GetString()!);
            Assert.DoesNotContain(tab.EnumerateObject(), property =>
                property.Name.Contains("Offset", StringComparison.OrdinalIgnoreCase)
                || property.Name is "xPosition" or "yPosition" or "pageNumber");
        }
    }

    [Fact]
    public void Disallowed_comments_are_omitted_and_backslashes_are_removed_everywhere_like_the_existing_flow()
    {
        var binding = Binding(comments: false) with { SignatureAnchor = "\\sig_\\17_placeholder\\" };
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(StudentPlanEnvelopeTabs.Prepare(binding)));
        Assert.False(json.RootElement.TryGetProperty("textTabs", out _));
        Assert.Equal("sig_17_placeholder", Assert.Single(json.RootElement.GetProperty("signHereTabs").EnumerateArray())
            .GetProperty("anchorString").GetString());
    }

    [Theory]
    [InlineData("signature")]
    [InlineData("date")]
    [InlineData("comments")]
    [InlineData("recipient")]
    public void Missing_tab_identity_or_enabled_placeholder_stops_preparation(string missing)
    {
        var binding = missing switch
        {
            "signature" => Binding() with { SignatureAnchor = null },
            "date" => Binding() with { DateAnchor = "\\\\" },
            "comments" => Binding() with { CommentsAnchor = " " },
            _ => Binding() with { RecipientId = "" },
        };
        Assert.Throws<ArgumentException>(() => StudentPlanEnvelopeTabs.Prepare(binding));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    public void Copy_and_view_recipients_cannot_receive_signing_tabs(int type) =>
        Assert.Throws<ArgumentException>(() => StudentPlanEnvelopeTabs.Prepare(Binding(type)));
}
