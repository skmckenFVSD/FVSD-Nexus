using System.Text.Json;
using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Documents;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanOpeningPageTests
{
    [Fact]
    public void Placeholders_follow_added_order_when_routing_order_changes()
    {
        var original = StudentPlanOpeningPageSamples.Create(2).Signatures;
        var reordered = new[] { original[1] with { SignatoryOrder = 1 }, original[0] with { SignatoryOrder = 2 } };
        var assigned = StudentPlanSignatureAnchors.Assign(reordered);
        Assert.Equal(original[1].Id, assigned[0].SignatureId);
        Assert.Equal("\\sig_02_placeholder\\", assigned[0].Signature);
        Assert.Equal("\\date_02_placeholder\\", assigned[0].Date);
        Assert.Equal("\\comment_02_placeholder\\", assigned[0].Comments);
        Assert.Equal("\\sig_01_placeholder\\", assigned[1].Signature);
    }

    [Fact]
    public void Disabled_comments_get_no_comment_anchor_and_added_orders_are_not_renumbered()
    {
        var signer = StudentPlanOpeningPageSamples.Create(1).Signatures[0] with { SignatoryAddedOrder = 17, AllowComments = false };
        var anchors = Assert.Single(StudentPlanSignatureAnchors.Assign([signer]));
        Assert.Equal("\\sig_17_placeholder\\", anchors.Signature);
        Assert.Equal("\\date_17_placeholder\\", anchors.Date);
        Assert.Null(anchors.Comments);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Invalid_added_order_cannot_generate_an_ambiguous_document(int order)
    {
        var signer = StudentPlanOpeningPageSamples.Create(1).Signatures[0] with { SignatoryAddedOrder = order };
        Assert.Throws<InvalidOperationException>(() => StudentPlanSignatureAnchors.Assign([signer]));
    }

    [Fact]
    public void Duplicate_added_orders_are_rejected_instead_of_assigning_the_same_anchor_to_two_people()
    {
        var signers = StudentPlanOpeningPageSamples.Create(2).Signatures;
        Assert.Throws<InvalidOperationException>(() => StudentPlanSignatureAnchors.Assign([signers[0], signers[1] with { SignatoryAddedOrder = 1 }]));
    }

    [Theory]
    [InlineData(false, false, "NotoSans-Regular")]
    [InlineData(true, false, "NotoSans-Bold")]
    [InlineData(false, true, "NotoSans-Italic")]
    [InlineData(true, true, "NotoSans-BoldItalic")]
    public void Every_supported_typeface_is_bundled_for_cross_platform_rendering(bool bold, bool italic, string face)
    {
        var resolver = new NexusPdfFonts();
        Assert.Equal(face, resolver.ResolveTypeface(NexusPdfFonts.Family, bold, italic)!.FaceName);
        var bytes = resolver.GetFont(face);
        Assert.Equal(new byte[] { 0, 1, 0, 0 }, bytes.Take(4));
        Assert.True(bytes.Length > 100_000);
        Assert.NotNull(resolver.ResolveTypeface("Courier New", false, false));
        Assert.Null(resolver.ResolveTypeface("Unapproved external font", false, false));
    }

    [Fact]
    public void Trusted_document_identity_is_not_serialized_into_module_responses()
    {
        var model = StudentPlanOpeningPageSamples.Create(0);
        var response = new StudentPlanModulesResponse(Guid.NewGuid(), "version", model.Details, [], new("Private document name", "Private ASN"));
        var json = JsonSerializer.Serialize(response);
        Assert.DoesNotContain("Private document name", json);
        Assert.DoesNotContain("Private ASN", json);
        Assert.DoesNotContain("DocumentIdentity", json);
    }
}
