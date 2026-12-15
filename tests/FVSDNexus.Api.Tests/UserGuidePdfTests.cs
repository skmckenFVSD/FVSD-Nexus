using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using FVSDNexus.Api.Documents;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.IO;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FVSDNexus.Api.Tests;

public sealed class UserGuidePdfTests
{
    private const string Html = """
        <html><head><meta name="nexus-guide-updated" content="2026-12-14"></head><body>
        <div class="draft">Working draft</div><div class="hero"><p class="subtitle">Guide introduction</p></div>
        <article class="topic" id="first" data-title="First topic"><header class="topic-head"><p class="chapter-kicker">Chapter A</p><p class="intro">Topic introduction</p></header>
        <div class="topic-body"><p>Paragraph with <strong>bold words</strong> and <em>italic words</em>.<br>Next line.</p>
        <ol start="3"><li>First step</li><li>Next step<ul><li>Nested step</li></ul></li></ol>
        <div class="callout note"><div><span class="label">Note</span><p>Important note content</p></div></div>
        <div class="table-scroll"><table><thead><tr><th>Field</th><th>Action</th></tr></thead><tbody><tr><td>Record</td><td>Save</td></tr></tbody></table></div>
        <p><a href="#second">Related topic</a> <a href="https://example.test/guide">External guide</a><a href="javascript:alert(1)">Safe visible text</a></p>
        <figure class="placeholder"><figcaption>Example screenshot</figcaption></figure>
        <script>FORBIDDEN SCRIPT BODY</script><style>FORBIDDEN STYLE BODY</style><iframe>FORBIDDEN FRAME BODY</iframe>
        </div></article>
        <article class="topic" id="second" data-title="Second topic"><header class="topic-head"><p class="chapter-kicker">Chapter B</p></header><div class="topic-body"><p>SECOND CHAPTER END</p></div></article>
        </body></html>
        """;

    [Fact]
    public void Html_becomes_a_print_document_with_contents_chapters_steps_tables_and_safe_links()
    {
        var document = UserGuidePdfRenderer.Build(Html, Path.GetTempPath());
        var ddl = DdlWriter.WriteToString(document);
        foreach (var value in new[] { "Staff User Guide", "Contents", "Chapter A", "Chapter B", "First topic", "Topic introduction",
            "Guide introduction", "bold words", "italic words", "3. ", "4. ", "Nested step", "Important note content", "SECOND CHAPTER END", "2026-12-14", "Screenshot to be added: Example screenshot" }) Assert.Contains(value, ddl);
        Assert.Equal(4, document.Sections.Count);
        Assert.Contains("WORKING DRAFT", ddl);
        var runs = document.Sections.Cast<Section>().SelectMany(section => section.Elements.OfType<Paragraph>())
            .SelectMany(paragraph => paragraph.Elements.OfType<FormattedText>()).ToArray();
        Assert.Contains(runs, run => run.Bold);
        Assert.Contains(runs, run => run.Italic);
        Assert.Contains("guide_topic_001", ddl); Assert.Contains("https://example.test/guide", ddl);
        Assert.DoesNotContain("javascript:", ddl);
        foreach (var value in new[] { "FORBIDDEN SCRIPT BODY", "FORBIDDEN STYLE BODY", "FORBIDDEN FRAME BODY" }) Assert.DoesNotContain(value, ddl);
        Assert.All(document.Sections.Cast<Section>(), section => Assert.Equal(10, section.PageSetup.LeftMargin.Millimeter, 5));
    }

    [Fact]
    public void Invalid_or_duplicate_guide_topics_cannot_create_ambiguous_destinations()
    {
        Assert.Throws<UserGuideUnavailableException>(() => UserGuidePdfRenderer.Build("<p>No guide topics</p>", Path.GetTempPath()));
        Assert.Throws<UserGuideUnavailableException>(() => UserGuidePdfRenderer.Build(Html.Replace("id=\"second\"", "id=\"first\""), Path.GetTempPath()));
    }

    [Fact]
    public void Image_loading_is_limited_to_local_guide_assets()
    {
        var root = Directory.CreateTempSubdirectory("nexus-guide-");
        var image = Path.Combine(root.FullName, "example.png");
        File.WriteAllBytes(image, Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAQAAAAECAIAAAAmkwkpAAAAE0lEQVR4nGNkYGhggAEmOAsvBwAZhACIfojS8QAAAABJRU5ErkJggg=="));
        try
        {
            Assert.Equal(image, UserGuidePdfRenderer.ResolveImage(root.FullName, "example.png"));
            var withImage = Html.Replace("<figure class=\"placeholder\">", "<figure><img src=\"example.png\" alt=\"Example\">");
            var rendered = UserGuidePdfRenderer.Build(withImage, root.FullName);
            Assert.Contains(rendered.Sections.Cast<Section>().SelectMany(section => section.Elements.OfType<MigraDoc.DocumentObjectModel.Shapes.Image>()), picture => picture.Name == image);
            Assert.DoesNotContain("Screenshot to be added:", DdlWriter.WriteToString(rendered));
            foreach (var path in new[] { "../outside.png", "%2e%2e/outside.png", "https://example.test/image.png", "data:image/png;base64,AAAA", "file:///private/image.png", image })
                Assert.Null(UserGuidePdfRenderer.ResolveImage(root.FullName, path));
        }
        finally { File.Delete(image); root.Delete(); }
    }

    [Fact]
    public void Guide_script_policy_allows_only_its_exact_hash_and_same_origin_embedding()
    {
        const string script = "\nconst guide = true;\n";
        var expected = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(script)));
        var policy = UserGuideAssets.ContentSecurityPolicy("<script>" + script.Replace("\n", "\r\n") + "</script>");
        Assert.Contains("script-src 'self' 'sha256-" + expected + "'", policy);
        Assert.Contains("frame-ancestors 'self'", policy);
        Assert.DoesNotContain("script-src 'unsafe-inline'", policy);
    }

    [Theory]
    [InlineData(false, false, 401, 0)]
    [InlineData(true, false, 200, 1)]
    [InlineData(true, true, 503, 1)]
    public async Task Pdf_download_requires_sign_in_and_uses_the_guide_service(bool signedIn, bool unavailable, int status, int calls)
    {
        var guides = new FakeGuides(unavailable);
        using var factory = new DevelopmentRoleEndpointTests.RoleWebApplicationFactory().WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<IUserGuideDocuments>(guides)));
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/help/user-guide.pdf");
        if (signedIn) request.Headers.Add("X-Test-Object-Id", "00000000-0000-0000-0000-000000000002");
        using var response = await client.SendAsync(request);
        Assert.Equal(status, (int)response.StatusCode); Assert.Equal(calls, guides.Calls);
        if (status == 200)
        {
            Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
            Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
            Assert.Equal(FakeGuides.Bytes, await response.Content.ReadAsByteArrayAsync());
            Assert.True(response.Headers.CacheControl?.NoStore);
        }
    }

    [Fact]
    public async Task Served_guide_can_embed_with_its_script_hash_without_relaxing_the_app_policy()
    {
        using var factory = new DevelopmentRoleEndpointTests.RoleWebApplicationFactory();
        using var client = factory.CreateClient();
        using var guide = await client.GetAsync("/help/index.html?embed=1");
        Assert.Equal(HttpStatusCode.OK, guide.StatusCode);
        var html = await guide.Content.ReadAsStringAsync();
        var script = Regex.Match(html, @"<script>([\s\S]*?)</script>").Groups[1].Value.Replace("\r\n", "\n");
        var hash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(script)));
        Assert.Contains("'sha256-" + hash + "'", guide.Headers.GetValues("Content-Security-Policy").Single());
        using var health = await client.GetAsync("/health");
        Assert.Contains("frame-ancestors 'none'", health.Headers.GetValues("Content-Security-Policy").Single());
    }

    private sealed class FakeGuides(bool unavailable) : IUserGuideDocuments
    {
        internal static readonly byte[] Bytes = Encoding.ASCII.GetBytes("%PDF-1.7 synthetic test");
        internal int Calls;
        public Task<UserGuidePdf> GetPdfAsync(CancellationToken cancellationToken = default)
        {
            Calls++;
            if (unavailable) throw new UserGuideUnavailableException("Guide rendering is not configured.");
            return Task.FromResult(new UserGuidePdf(Bytes));
        }
    }
}
