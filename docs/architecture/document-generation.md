---
title: App-Native Document and PDF Generation
description: App-native document and PDF generation for FVSD Nexus.
type: architecture
status: confirmed
icon: 📄
area: architecture
audience: [architects, developers, leadership]
owner: Scott McKenzie
tags: [nexus, nexus/architecture, nexus/ipp]
aliases: [PDF generation, Document generation, Compiled documents]
updated: 2026-11-27
related: ["[[architecture/README]]", "[[capabilities/ipp/README]]"]
---

# 📄 App-Native Document and PDF Generation

[🏠 Home](../README.md) › [🏗️ Architecture](README.md) › App-Native Document and PDF Generation

**Status:** 🔵 Preview controls, authorized API transport, and provider-neutral renderer contract are wired. PDFsharp/MigraDoc is the confirmed renderer family; commercial licence delivery and complete document composition remain pending.

## 🎯 Objective

Nexus will generate IEP/IPP and other governed PDFs directly from the application. The target flow removes the current Power Automate, OneDrive HTML-file, and OneDrive PDF-conversion dependency.

The PDF is an output derived from structured Dataverse records. Stored HTML is not the operational source of truth.

## 🧩 Current preview integration

The plan toolbar uses shared button components for Back, Manage modules, Preview document, Exported documents, and module navigation. Preview document opens the same bounded rail as the export history, in a separate preview mode. It posts the current plan version and export-selection options to the authorized plan-specific `document-preview` endpoint.

The API reloads the authorized plan modules through the existing delegated Dataverse client, rejects stale plan versions and module IDs outside that selection, and invokes `IStudentPlanPdfRenderer` with the saved module order, export exclusions, and notes-placement choices. The approved provider must hydrate all included module records and compose the complete document before returning PDF bytes. Preview and final export must use the same composer, templates, fonts, and renderer. No export record is written by preview.

```mermaid
sequenceDiagram
    actor U as Authorized staff member
    participant N as Nexus
    participant A as Nexus API
    participant D as Dataverse
    participant R as PDF rendering service
    participant F as Governed file storage

    U->>N: Generate PDF
    N->>A: Request export for plan and version
    A->>A: Authorize user and validate plan state
    A->>D: Load structured plan, modules and evidence
    D-->>A: Authorized structured records
    A->>A: Compose document using template version
    A->>R: Render document model and assets
    R-->>A: PDF bytes and render metadata
    A->>F: Save PDF and immutable export metadata
    A->>D: Record export status, hash and audit correlation
    A-->>N: Download or completed export record
```

The current renderer implementation deliberately reports unavailability (HTTP 503 with `document_preview_unavailable`) until the licensed library and complete composer are connected. It does not return an old export or a partial sample document. The web client handles pending, loading, error, refresh, and PDF states, cancels closed requests, and revokes temporary PDF object URLs when the rail closes or the source changes. PDF responses use `private, no-store`; the application CSP permits same-origin and generated blob frames for inline viewing.

### Confirmed PDFsharp/MigraDoc integration target — November 27, 2026

- Use the cross-platform **PDFsharp-MigraDoc Core** package, targeting the stable **6.5** release family. The GDI+ and WPF variants are Windows-only and do not suit the existing Linux App Service.
- Compose paragraphs, tables, repeating headers/footers, and page breaks through **MigraDoc**; it renders PDF output through **PDFsharp**. PDFsharp alone provides lower-level drawing rather than automatic document pagination.
- PDFsharp 6.5 requires an explicit licence selection. The user has ordered a commercial licence. Load that licence server-side with `PdfSharpLicense.LoadLicense(...)` after delivery; do not select AGPL as a temporary fallback or place the key in frontend code or committed settings.
- The Core build needs a custom font resolver. Bundle approved, redistributable font files and implement `IFontResolver`; initialize it once before any PDF fonts are created. Do not depend on developer-machine Windows fonts.
- Connect the licensed provider to `IStudentPlanPdfRenderer`, hydrate every included module from the authorized Dataverse scope, and use the same document composer for preview and final export. Complete the templates and visual verification before enabling the renderer.

The PDFsharp package has not yet been installed, and no licence has been activated by this wiring work.

The earlier Playwright/container proposal remains research only. No additional Azure rendering resources or PDF package/licence have been installed for this integration.

## 📄 Rendering contract

The renderer receives only a controlled request from the Nexus API:

- a canonical document model composed server-side from authorized structured records;
- an allow-listed template and template version;
- bundled fonts, FVSD assets, print CSS, page size, margins, headers, and footers;
- accessibility and output options;
- a correlation identifier and timeout.

It returns:

- PDF bytes;
- page count and render duration where available;
- renderer and template versions;
- warnings or a structured failure code.

The renderer must not accept a user-supplied URL, arbitrary remote assets, scripts, or unsanitized client HTML. Network access should be denied or allow-listed because the service is rendering trusted Nexus content, not browsing the internet.

## 📝 Export record

Each completed export should retain enough metadata to reproduce and defend the document:

- plan and student identifiers;
- school year and plan classification;
- source plan version or Dataverse row version;
- selected module definitions and display order;
- template and renderer version;
- generated-by identity and generated timestamp;
- PDF filename, content type, byte length, and SHA-256 hash;
- correlation identifier, status, warning, and failure detail;
- signature-envelope or DocuSign relationship where applicable.

## 🗄️ Storage choice

The first implementation should assess two governed options:

| Option | Best fit | Considerations |
|---|---|---|
| Dataverse file column attached to the export/plan record | Direct relationship, delegated Dataverse security, and a simple operational history | File-size limits, storage cost, chunked upload, retention, and document-version design |
| Azure Blob Storage with a Dataverse export record | Larger document volumes, lifecycle policies, versioning, and optional immutable retention | Separate authorization/download service, storage account controls, and record/blob reconciliation |

Do not use temporary OneDrive files as the production integration boundary. Temporary local/container files, if required by a rendering library, must be isolated and deleted immediately after the response.

## 📐 Layout and accessibility

The opening document section groups Student Details and Signatures as two separate content blocks, in that order. Signatures remains a distinct module and appears only when included in the export. `StudentPlanPdfSource.DocumentSections` supplies this composition to the future renderer, while retaining each module ID and its export/notes settings. Other included modules follow in their configured order. The on-screen first container uses the same grouping; screen-only controls remain outside exported content.

- Use shared semantic content contracts as the basis for the on-screen plan and the exported document.
- Use provider-specific print templates with controlled page breaks, repeated headings, and print-safe colour contrast.
- Bundle approved fonts so output does not change with network or host configuration.
- Enable tagged PDF generation and test the result with accessibility tools; the renderer option alone does not guarantee an accessible document.
- Validate long names, long notes, tables, signatures, attachments, empty sections, and modules spanning multiple pages.
- Preserve required DocuSign anchors without making visible layout depend on hidden uncontrolled content.

## 🔐 Reliability and security

- Enforce request size, render time, memory, page-count, and concurrency limits.
- Use an internal authenticated endpoint and managed identity where supported.
- Isolate each render and scope all temporary content to the authorized request.
- Queue or return `202 Accepted` for long-running or bulk document generation.
- Make requests idempotent for the same plan version and template version.
- Do not place student names or document content in application logs.
- Scan uploaded attachments before they are incorporated and never execute attachment content in the browser renderer.
- Monitor success rate, duration, memory, queue depth, timeouts, and document-size distributions.

## 🚀 Phase 1 implementation spike

1. Render the existing Student Details, Screener Results, Intervention Focus, and Signatures modules from a fixed test plan.
2. Compare the generated PDF visually with the Nexus plan view and the existing Canvas/Power Automate output.
3. Test page breaks, fonts, colours, tagged output, long content, DocuSign anchors, and download behaviour.
4. Measure cold-start, warm-render time, memory, PDF size, and concurrent renders in the chosen hosting environment.
5. Validate Dataverse file-column and Blob-storage options using non-production data.
6. Confirm retention, historical immutability, regeneration, and signature-envelope requirements.
7. Select synchronous versus queued generation and approve the production hosting option.

## 🔗 References

- [PDFsharp/MigraDoc introduction and layout responsibilities](https://docs.pdfsharp.net/General/Overview/Introduction.html)
- [PDFsharp/MigraDoc NuGet packages and platform variants](https://docs.pdfsharp.net/General/Overview/NuGet-Packages.html)
- [PDFsharp 6.5 release and licence initialization](https://docs.pdfsharp.net/General/History.html)
- [PDFsharp Core font resolver requirements](https://docs.pdfsharp.net/PDFsharp/Topics/Fonts/Font-Resolving.html)

- [Playwright .NET `Page.PdfAsync`](https://playwright.dev/dotnet/docs/api/class-page#page-pdf-async)
- [Playwright .NET Docker guidance](https://playwright.dev/dotnet/docs/docker)
- [Azure Container Apps overview](https://learn.microsoft.com/en-us/azure/container-apps/overview)
- [Azure Container Apps scaling](https://learn.microsoft.com/en-us/azure/container-apps/scale-app)
- [Dataverse file columns](https://learn.microsoft.com/en-us/power-apps/developer/data-platform/file-column-data)
- [Azure Blob immutable storage](https://learn.microsoft.com/en-us/azure/storage/blobs/immutable-storage-overview)

---

*🏫 FVSD Nexus · Fort Vermilion School Division · Architecture*
