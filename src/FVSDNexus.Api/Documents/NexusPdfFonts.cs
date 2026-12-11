using PdfSharp.Fonts;

namespace FVSDNexus.Api.Documents;

public sealed class NexusPdfFonts : IFontResolver
{
    public const string Family = "Nexus Sans";
    public const string SymbolsFamily = "Nexus Symbols";

    public FontResolverInfo? ResolveTypeface(string familyName, bool bold, bool italic) =>
        familyName == SymbolsFamily ? new FontResolverInfo("NotoSansMath-Regular") :
        familyName is Family or "Noto Sans" or "Arial" or "Courier New" or "Symbol" or "Wingdings"
            ? new FontResolverInfo($"NotoSans-{(bold ? "Bold" : "")}{(italic ? "Italic" : "")}{(!bold && !italic ? "Regular" : "")}")
            : null;

    public byte[] GetFont(string faceName) => Asset($"Fonts.{faceName}.ttf");

    internal static byte[] Asset(string name)
    {
        using var stream = typeof(NexusPdfFonts).Assembly.GetManifestResourceStream($"FVSDNexus.Api.Documents.Assets.{name}")
            ?? throw new InvalidOperationException("A required bundled PDF asset is missing.");
        using var output = new MemoryStream();
        stream.CopyTo(output);
        return output.ToArray();
    }
}
