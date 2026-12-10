using FVSDNexus.Api.Documents;

namespace FVSDNexus.Api.Tests;

public sealed class PdfSharpRuntimeTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Missing_licence_leaves_rendering_unlicensed_without_blocking_the_app(string? key)
    {
        Assert.False(PdfSharpRuntime.Initialize(key).Licensed);
    }

    [Fact]
    public void Invalid_licence_fails_with_a_safe_configuration_message()
    {
        const string suppliedKey = "invalid-private-licence-sentinel";
        var error = Assert.Throws<InvalidOperationException>(() => PdfSharpRuntime.Initialize(suppliedKey));
        Assert.Contains("PdfRendering:LicenseKey", error.Message);
        Assert.DoesNotContain(suppliedKey, error.ToString());
        Assert.Null(error.InnerException);
    }
}
