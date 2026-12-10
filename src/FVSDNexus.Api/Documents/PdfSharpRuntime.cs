using PdfSharp;

namespace FVSDNexus.Api.Documents;

// Process-wide licensing is initialized before rendering services can use PDFsharp.
// Absence of a key leaves document generation pending without blocking the app.
public sealed class PdfSharpRuntime
{
    public bool Licensed { get; }

    private PdfSharpRuntime(bool licensed) => Licensed = licensed;

    public static PdfSharpRuntime Initialize(string? licenseKey)
    {
        if (string.IsNullOrWhiteSpace(licenseKey)) return new(false);
        try
        {
            PdfSharpLicense.LoadLicense(licenseKey.Trim());
            PdfSharp.Fonts.GlobalFontSettings.FontResolver ??= new NexusPdfFonts();
            return new(true);
        }
        catch (Exception)
        {
            // Vendor exceptions must never echo supplied licence material in logs.
            throw new InvalidOperationException("The PDFsharp commercial licence could not be loaded. Check PdfRendering:LicenseKey in server secret configuration.");
        }
    }
}
