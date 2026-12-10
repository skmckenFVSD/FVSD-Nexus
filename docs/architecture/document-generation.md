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
updated: 2026-12-10
related: ["[[architecture/README]]", "[[capabilities/ipp/README]]"]
---

# 📄 App-Native Document and PDF Generation

[🏠 Home](../README.md) › [🏗️ Architecture](README.md) › App-Native Document and PDF Generation

**Status:** 🔵 Preview controls, authorized API transport, and provider-neutral renderer contract are wired. PDFsharp/MigraDoc Core 6.5.0 is installed with commercial licence initialization. Bundled Noto Sans fonts and an explicitly labelled Builder preview now compose Student Details, Signatures, Student Conditions and Coding, Screener Results, Intervention Focus, Empower Reading, SHES Foundations, FMCS Foundations, RLNS Foundations and Mathematics locally. ELA and Mathematics parent composition blocks arrange their reusable child builders. Remaining module builders and final export remain pending.

## 🎯 Objective

Nexus will generate IEP/IPP and other governed PDFs directly from the application. The target flow removes the current Power Automate, OneDrive HTML-file, and OneDrive PDF-conversion dependency.

The PDF is an output derived from structured Dataverse records. Stored HTML is not the operational source of truth.

## 🧩 Current preview integration

The plan toolbar uses shared button components for Back, Manage Modules, Compose Plan, Exported Plans, and module navigation. Compose Plan opens a native modal bounded by the IPP workspace, covering the module toolbar/groups while staying clear of the shell menu and top header. Half the desktop width holds PDF Preview; a selected-module list and Additional Controls sit alongside it. Exported Plans retains its history rail. Preview posts the current plan version and session-only module exclusions to the authorized plan-specific `document-preview` endpoint.

The composer lists every selected section in Sort Order. Compact cards use a roughly equal left/right split: the section name on the left and one right-aligned, non-wrapping icon row on the right. All cards, including Student Details, share a 60px desktop height (64px for touch); long titles are limited to two lines with the complete name in a tooltip. The printer icon defaults green/on; toggling it changes this PDF draft only. The next icon controls a page break before the section, initially read from `fvsd_compiledpagebreak` (verified Boolean metadata). It appears only while Print is on. Discretionary breaks are disabled in Compressed layout; Full-mode choices are retained while switching layouts. Empower, SHES, FMCS, RLNS and Mathematics use mandatory landscape page starts, so their break controls remain selected and locked in both layouts. Student Details has no icon controls; Signatures has a locked-off page-break control because it belongs on the opening page. Tooltips explain the controls and disabled states. Overrides are session-only, validated against the authorized selected modules, and passed to the compiler without updating Dataverse defaults. The Coding and Screeners builders consume the effective page-break settings, subject to the mandatory opening boundary; remaining section builders will use the same contract. The Details icon appears alongside the other controls on supported modules, defaulting on and hidden when Print is off. Coding hides only Goals; Intervention Focus hides only Additional Information. For Empower Reading, SHES Foundations, FMCS Foundations, RLNS Foundations and Mathematics, Details chooses Initial + Current versus Current only. Its reusable policy can be extended as other builders gain a details variant. Print, page-break and Details toggles use green/on and red/off; the disabled rules for page breaks are unchanged. An empty selection pauses preview requests. Additional Controls begins with a Full/Compressed switch, defaulting to Full; the opening page deliberately uses identical geometry in both modes. The later-page Full/Compressed profiles change font sizes and padding. The five progression modules use landscape pages in both profiles; other modules remain portrait. X, Close or Escape unmounts the composer and discards all choices, so each opening starts fresh. No preferences are written to Dataverse or browser storage, and legacy module-manager export/notes choices are not carried into the composer. Panels scroll internally, the modal follows workspace resizing, and native modality contains focus. Preview requests and temporary PDF URLs are cleaned up on close. Full PDF composition, later-page print variants and the remaining icon mechanics are subsequent Builder work.

The API reloads the authorized plan modules through the existing delegated Dataverse client, rejects stale plan versions and module IDs outside that selection, and invokes `IStudentPlanPdfRenderer` with the saved module order, export exclusions, and notes-placement choices. The full-plan path must hydrate all included module records and compose the complete document before returning PDF bytes. An explicit opening-page-only request can return the limited proof described below. Preview and final export must use the same composer, templates, fonts, and renderer. No export record is written by preview.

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

The scoped PDFsharp renderer accepts explicit `builderPreview` requests for the implemented section builders; the earlier `openingPageOnly` proof remains available separately. Both the PDF footer and preview toolbar identify the limited scope; remaining selected modules are not silently presented as a complete plan. Full-plan requests still return HTTP 503 with `document_preview_unavailable`. The web client handles loading, errors, refresh and PDF states, cancels closed requests, and revokes temporary PDF object URLs when the composer closes or its source changes. PDF responses use `private, no-store`; the application CSP permits same-origin and generated blob frames for inline viewing.

### Reusable section blocks and opening-page preview — December 10, 2026

The supplied Canvas builders establish the composition pattern: each section owns its content, and a compiler assembles included sections. Nexus uses native MigraDoc blocks for this same separation. `StudentPlanDetailsPrintBlock` and `StudentPlanSignaturesPrintBlock` each append their own heading, description and content; `StudentPlanPrintStyles` supplies shared typography and table helpers. `StudentPlanOpeningPage` owns the opening page setup, masthead, footers and opening block assembly. `StudentPlanPdfCompiler` assembles reusable body builders in the authorized source order, renders the native document, and labels continuation headers with the blocks actually present on each page. New modules should get their own builders rather than expand one document-sized HTML string. Saved Dataverse records remain the content source; generated markup is not written back as an operational dependency.

The opening page uses Letter portrait, an FVSD masthead, Student Details and the independently included Signatures block. Consent/support flags remain operational fields and are excluded from printed output. Attendance has a heading followed by one six-cell label/value row. Signatories occupy two content columns with a narrow gutter, smaller names/dates, borderless comment spaces and aligned signature lines. Minimum comment/signing row heights are 38/42 points. Additional signatory pairs continue onto clearly labelled signature continuation pages. Last printed uses America/Edmonton time; footer text and page number share one baseline. Full and Compressed share this opening-page geometry.

Signature anchors retain the existing `\sig_01_placeholder\`, `\date_01_placeholder\` and optional `\comment_01_placeholder\` convention. Tokens use immutable Signatory Added Order, independent of routing order, and remain searchable white PDF text. Invalid/duplicate added orders stop compilation. This assigns placeholders only; sending, recipient tabs and signature completion remain separate integration work.

The renderer obtains student identity only from server-side authorized plan data and loads authorized signatories only when Signatures is included. Preview creates no export record, sends no envelope and writes no Dataverse data. Four Noto Sans faces are embedded under the SIL Open Font License; the FVSD mark comes from the supplied template. No developer-machine font installation is required.

Validation: all 408 backend tests passed. Synthetic four-signatory proofs fit one page; eight-signatory proofs use two pages with intact pairs. Rendered pages were visually inspected, all 12/24 placeholders were unique/searchable/white, attendance and footer alignment were checked, and Full/Compressed word geometry matched exactly. The web build passed. Authenticated in-app viewing could not be visually verified because browser access was unavailable; the local API is connected to the real renderer. Development-only `--pdf-opening-sample <folder> [count]` produces synthetic layout proofs without loading student records.

### Student Conditions and Coding builder — December 10, 2026

The authorized Coding reader supplies a standalone print block. Primary SPED Coding, Conditions, Goals and student-wide Accommodations occupy a full-width table at the top. All populated additional groups (1–4) follow in two content columns with a gutter. Ordinary pairs stay together; longer groups can continue onto later pages. The heading stays with its introduction and primary code. Category mappings supply the same `Code 45: Deafness` convention for primary and additional coding, including normalization of older code-prefixed labels.

Primary Goals now reads `fvsd_spedobservations`; this adds no editing/write behaviour. Additional Goals continue to use the four existing observations fields. Saved HTML is parsed with AngleSharp as data only, without a browsing context or external-resource loading. The print block preserves paragraphs, list items and basic bold/italic/underline emphasis; plain-text goals preserve line breaks. Images, CSS and executable content are excluded.

Details defaults on. Turning it off removes only Goals from the generated document model. Coding, all selected Conditions and student-wide Accommodations remain visible for primary and additional groups. The icon tooltip and accessible name describe its Goals-only scope. This is a per-session choice and applies in Full and Compressed. The latter uses smaller body type and cell padding and ignores discretionary page breaks; signing areas retain their original geometry. The opening Student Details/Signatures block is a mandatory exception: the first body section always starts on a new page, after the final signature continuation page or after Student Details when Signatures is excluded. This boundary applies in both layouts regardless of the first body module's page-break toggle; discretionary controls govern later body boundaries. Excluding Coding skips its authorized reader entirely. Preview creates no Dataverse writes or export records.

Validation: 426 backend tests, four composition-control tests and the web build passed. Twenty-four synthetic PDFs covered Full/Compressed, Details on/off, break on/off and 0/4/8 signatories. Checks confirmed expected content removal, complete additional groups, intact DocuSign anchors, visible footer text, page boundaries and break behaviour; representative detailed, summary and signature-continuation pages were rendered and visually inspected. The dependency audit reported no known vulnerable packages. Development-only `--pdf-coding-sample <folder> [signer-count]` regenerates these proofs without student data. Authenticated in-app interaction remains for user review.

### Standardized screener print block — December 10, 2026

`StudentPlanScreenersPrintBlock` uses assessment rows and Fall/Winter/Spring columns with Standard Score, Descriptive Term and Assessment Date. TOWRE total, Real Word and Non Word retain separate rows. Rows follow recorded standardized instruments rather than a presumed testing schedule. CTOPP uses the same verified Dataverse score, term and colour relationship as the other assessments; its reader is scoped to the authorized student and the exact IPP year. The shared operational reader now includes CTOPP, and its screen card uses the existing measure structure.

The printed allow-list is CTOPP, TOSREC, TOWRE, TOWRE RW, TOWRE NW and WRAT-5. PNSA and LeNS are excluded from this printed module; the operational PNSA display and assessment-entry behaviour remain unchanged. Missing periods show a dash; exemptions suppress stale scores/terms; recorded zero scores remain visible. The latest result is retained for each assessment/period.

Term cells use the exact saved `fvsd_fillhexcode` and `fvsd_fonthexcode`, with opaque fills and no tint/blending. Invalid or missing values use a neutral fill and contrast fallback; valid saved font colours are not replaced. Dates use a neutral background. Header rows repeat when the table flows over pages, and each score row stays with its date row. Full uses the configured page-break defaults/overrides between body modules; Compressed ignores discretionary breaks while retaining the mandatory break after the opening block. Excluding Screeners skips its reader.

Validation: 443 backend tests and the web build passed. Sixteen initial synthetic PDFs covered both layouts, inclusion of Coding, the Screeners break option and 0/4 signatories. PDF drawing/text inspection confirmed the exact five RGB fills, opacity 1, saved font colours, standardized-only filtering, exemptions, zero scores, page boundaries and footers. Representative Full and Compressed pages were visually inspected; eight-signatory variants additionally retained their anchors and labelled continuation page. The Development-only `--pdf-screeners-sample <folder> [signer-count]` diagnostic uses synthetic data only. Live authenticated UI remains for user review.

### Intervention Focus print block — December 10, 2026

`StudentPlanInterventionsPrintBlock` uses the shared native print styles with Intervention Type, Interventionist, Date Started, Date Withdrawn and Withdrawal Reason columns. Records are read through the existing authorized student/IPP-year route and sorted by start date descending; withdrawn entries remain included. School, Grade, Curriculum and a distinct Teacher are retained in a supporting context line. Teacher is the fallback when Interventionist is blank, and that fallback name is not repeated in the context line. The existing operational cards, add/edit forms and write routes are unchanged.

The per-session Details icon suppresses **only Additional Information**, preserving the main fields and context in both layouts. This field remains plain text, with line breaks preserved as paragraphs; long prose is divided into bounded table rows without dropping words so it can continue across pages. Headers repeat, and the intervention row stays with its context and first additional-information paragraph. Full follows the effective section break setting; Compressed ignores discretionary breaks, while the mandatory opening boundary remains in force. Excluding the module skips its reader.

Validation: 449 backend tests, five composition-control tests and the web build passed. Thirty-two synthetic PDFs covered both layouts, Details on/off, preceding Screeners on/off, break on/off and 0/4 signatories. Core fields, context, withdrawal information, order, exact Details suppression, page boundaries and footers were checked. Representative detailed and compact summary pages were rendered and visually inspected. The Development-only `--pdf-interventions-sample <folder> [signer-count]` diagnostic uses synthetic data only. The authenticated UI remains for user review.

### Empower Reading and SHES Foundations print blocks — December 10, 2026

`StudentPlanLiteracyPrintBlock` implements the shared Empower/SHES four-column card format. Each goal-set heading uses its section, subsection, foundation level and, when several divisions are present, division. Sets sort by the numeric foundation level, then division and subsection. Within sets, goals group by their **progression grade** (`fvsd_ippgoal.fvsd_grade`) and sort by goal order/alias. The enrolled grade and active screen filters do not restrict these saved goal sets.

The existing authorized Empower reader now accepts an optional, allow-listed section name for Empower Reading, SHES Foundations or RLNS Foundations. RLNS uses a separate lesson-card print block. Reference and saved-progress queries are section-specific, and progress remains scoped to the current IPP. Existing Empower read/edit calls keep their default section and write behaviour. The print block includes saved progress records only, including saved blank ratings; reference goals with no saved IPP record are omitted. An unassigned section has an explicit empty state rather than creating progress records.

Each compact card holds the readable goal Name and full description; Alias is the internal reference code and is never used as the printed heading. Eight equal card slots fit across a landscape page in both Full and Compressed. Ratings use independent Initial and Current columns, or a Current-only band. Details defaults to dual values; switching off removes the initial rating and date from the generated document, while names, descriptions, current values and dates stay visible. Missing phases remain blank placeholders, with no copy-forward from the other phase. Rating fills/fonts use the saved exact hex values. The configured **Show Levels Key** flag is now read from module metadata; live defaults were confirmed as Empower on and SHES off. Legend content repeats with continuation headers when needed.

Empower goal sets now flow below a single top-level key in both profiles, with natural continuation pages; SHES sets retain their existing flow. All use the mandatory opening-page boundary and the shared section break contract. Native merged cells provide four equal card slots and independent legend columns without nested tables. A supported directional chevron replaces an unavailable arrow glyph in the bundled Noto Sans face. FMCS and RLNS have the separate card layouts described below.

Validation: 460 backend tests, six composition-control tests and the web build passed. Thirty-two synthetic PDFs covered both sections, Full/Compressed, single/dual values, key on/off and 4/8 signatories. Checks confirmed saved-record filtering, independent phase/date suppression, exact rating colours, supported glyphs, mandatory opening boundaries, preserved signature anchors, continuation labels, footers and page bounds; representative Full dual-value and Compressed Current-only pages were visually inspected. Reference metadata and catalogs were read without student-data writes. `--pdf-literacy-sample <folder> [signer-count]` is a Development-only synthetic proof generator. Authenticated UI remains for user review.

### Confirmed PDFsharp/MigraDoc integration target — November 27, 2026

- Use the cross-platform **PDFsharp-MigraDoc Core** package, targeting the stable **6.5** release family. The GDI+ and WPF variants are Windows-only and do not suit the existing Linux App Service.
- Compose paragraphs, tables, repeating headers/footers, and page breaks through **MigraDoc**; it renders PDF output through **PDFsharp**. PDFsharp alone provides lower-level drawing rather than automatic document pagination.
- PDFsharp 6.5 requires an explicit licence selection. `PdfSharpRuntime` loads the supplied commercial key at startup using `PdfSharpLicense.LoadLicense(...)`, from `PdfRendering:LicenseKey` in server secret configuration. No key leaves rendering unlicensed while the rest of Nexus starts normally; an invalid configured key fails startup with a redacted configuration error. There is no AGPL fallback, frontend key or committed licence value.
- The Core build needs a custom font resolver. Bundle approved, redistributable font files and implement `IFontResolver`; initialize it once before any PDF fonts are created. Do not depend on developer-machine Windows fonts.
- Connect the licensed provider to `IStudentPlanPdfRenderer`, hydrate every included module from the authorized Dataverse scope, and use the same document composer for preview and final export. Complete the templates and visual verification before enabling the renderer.

### Local commercial licence setup — December 10, 2026

`scripts/configure-pdfsharp-license.ps1 -LicensePath <local-vendor-file>` reads the vendor document as data, extracts one complete encoded licence and stores it as `PdfRendering:LicenseKey` using JSON stdin to .NET user secrets. It never executes the vendor sample code or places the key in process arguments. `PDFSharp.txt` is also ignored by Git as a safeguard. Production requires the same setting from the managed server secret store (`PdfRendering__LicenseKey` for an App Service setting); local user secrets are not deployed.

`dotnet run --project src/FVSDNexus.Api --launch-profile http -- --check-pdf-license` is a Development-only operator check. It validates the commercial licence, confirms both library versions and generates a blank PDFsharp PDF in memory, reporting only versions, page count and byte length. It does not load student records, create an export, expose an API route or substitute a sample for a plan preview. MigraDoc now uses the bundled `NexusPdfFonts` resolver, including its predefined error-font alias. Only complete-plan rendering remains unavailable; explicit opening-page proofs are connected as described above.

The library is pinned to the licence-covered stable 6.5.0 Core build. Microsoft.Bcl.Cryptography is pinned to patched 10.0.16 after the current dependency audit flagged its older transitive version.

The commercial licence was accepted locally on December 10, 2026. The operator check loaded PDFsharp and MigraDoc 6.5.0 and generated a one-page, 2,470-byte PDF in memory. All 388 backend tests passed; dependency audit reported no known vulnerable packages. These checks establish licence loading and basic PDFsharp serialization, not completed MigraDoc font/layout or student-plan export behaviour.

The earlier Playwright/container proposal remains research only. This integration uses the in-process Core package; no additional Azure rendering resources have been created and the local licence has not been deployed to Azure.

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

Opening-boundary validation (December 10): 434 backend tests passed. Sixteen rendered proof variants with 0/8 signatories confirmed that body content begins on a fresh page in Full and Compressed, with Details and the discretionary break both on/off.


### FMCS Foundations print block - December 10, 2026

`StudentPlanFmcsPrintBlock` consumes the existing authorized FMCS reader, without changing progression initialization or rating saves. It includes saved IPP progress records only, including saved tasks with blank ratings. Subsections are normalized and sorted alphabetically, then grouped by the reference progression grade and sorted by task order/alias. The optional progression-grade response field preserves the existing `fvsd_grade` query value for print grouping; enrolled grade does not filter the output.

The main title and introduction appear once. Pale subsection headings repeat on continuation pages while the tasks themselves print once. Four native card columns show the task label and readable goal Name, with aligned question, rating and date rows. Alias remains an internal code. Incomplete rows leave empty columns; additional rows are retained. Each row of up to four cards stays together. FMCS subsections flow naturally in Full and Compressed, while the compiler owns the section break and mandatory opening boundary.

Details on shows independent Initial and Current ratings/dates; Details off omits Initial entirely. Missing phases remain placeholders rather than copying the other phase. Exact saved rating fill/font colours are reused. The existing Show Levels Key flag is honoured; its live FMCS default is off. RLNS has its separate lesson-card layout described below. A Development-only `--pdf-fmcs-sample <folder> [signer-count]` generates synthetic proofs without reading or writing student data.

Validation: seven new backend cases cover phase suppression, readable titles, saved-record filtering, subsection normalization, progression-grade parsing/order, extra rows and the configured key. Eight rendered synthetic PDF variants cover Full/Compressed, single/dual and key on/off; all 38 saved tasks were confirmed present exactly once, including continuation pages. Page bounds, dates, footers and the opening-page boundary were checked. Representative Full dual and Compressed Current-only pages were visually inspected. Authenticated in-app preview remains for user review.


### RLNS Foundations print block - December 10, 2026

`StudentPlanRlnsPrintBlock` prints four cards across under dark lesson headings. Lessons sort by their first number, then name; missing lessons are retained last as Lesson not recorded. Within a lesson, task order then alias controls the cards. Task labels use the last two numeric alias characters, with the per-lesson position as fallback. Readable goal Name is the title; internal aliases and reference descriptions are not printed. Incomplete rows remain four columns wide and further rows are retained.

The existing authorized progression reader now allow-lists RLNS alongside Empower/SHES and filters both reference and progress queries to that section, with saved progress scoped to the selected IPP. RLNS reuses the existing governed Met/Not Met scale query. No initialization or save paths change. Saved tasks with no ratings remain visible; unsaved reference tasks are excluded. The Empower/SHES goal-set builder explicitly rejects RLNS so the two print styles cannot be mixed accidentally.

Details on shows independent Initial/Current ratings and dates; off emits Current only. Full/Compressed change font sizes and padding while keeping four cards across. Colours use the saved rating hex values; optional key follows Show Levels Key (live default off). FMCS and RLNS reuse `StudentPlanProgressionCards` for native aligned card rows and keeping a card row together. Only the lesson heading repeats on continuation pages. The main title/introduction appear once and compiler page-break rules are unchanged.

Validation: ten new tests cover single/dual phases, numeric lesson ordering, task-label fallback, extra rows, readable names, saved blanks, scoped queries, the governed scale and print-style isolation. Eight synthetic RLNS PDF variants cover Full/Compressed, single/dual and key on/off, with 45 tasks across incomplete rows and a 30-task continuation lesson; each task was confirmed present once. Dates, page bounds, supported text, opening boundary and footers were checked and representative PDFs visually reviewed. Eight FMCS proofs were regenerated and retained all 38 tasks once. `--pdf-rlns-sample <folder> [signer-count]` is Development-only and uses synthetic records. Authenticated in-app preview remains for user review.


### Landscape progression sections - December 10, 2026

Empower Reading, SHES Foundations, FMCS Foundations and RLNS Foundations now each start a Letter landscape document section in both Full and Compressed. `StudentPlanPrintLayout.UsesLandscape` governs this server-side policy. Each module starts a new page even after another landscape module; the next ordinary module starts a new portrait section. These orientation boundaries override false break overrides and compression. Student Details and Signatures retain the original portrait opening geometry and continuation pages. Other discretionary break behaviour is unchanged.

The native compiler clones the opening margins/distances, resets the new section's page size, disables first-page-specific headers/footers for body sections, and continues page numbering. Heading/legend/card widths now use the active section width (180pt wider on landscape Letter). Footer tab stops also follow that width. All four landscape modules now use four equal card slots per skill group; Empower/SHES include their strategy descriptions within the cards. Details behaviour is unchanged. The UI locks these four page-break icons on and explains the requirement in a tooltip; no choices or defaults are written to Dataverse.

Wider pages have less vertical space, so orientation alone does not promise fewer pages. The subsequent eight-column card layout reduces wrapping to later card rows and uses smaller card typography and padding. In the synthetic dual-value proofs, FMCS dropped from four to three pages in both modes; Empower Compressed dropped from three to two pages, including the opening page. Counts remain content-dependent.

Validation: five new backend cases cover mandatory break policy despite older false overrides, module exclusions, orientation transitions, and all four builders using the full landscape width. The composition-control tests cover the locked UI state in both profiles. Forty rendered synthetic PDFs cover all four modules, single/dual values, key on/off, mixed portrait/landscape sequencing and 4/8-signatory opening pages. Checks confirmed orientation, no blank pages, continuous page numbers, full-width footers, page bounds, supported text, signature anchors and retained task rows; representative wider pages were visually inspected. `--pdf-orientation-sample <folder> [signer-count]` generates synthetic mixed-orientation proofs in Development only.


### Compact eight-column progression cards - December 10, 2026

Empower, SHES, FMCS and RLNS share `StudentPlanProgressionCards` with eight fixed equal card slots. Groups with up to eight tasks stay in one native card row, including all eight FMCS Phonics tasks and all eight Empower Level 1 strategies. Skill/subsection, lesson, foundation, division and progression-grade boundaries remain intact; unrelated groups are not combined. Unexpected groups over eight continue to another row without losing tasks. Incomplete rows retain the same card width.

Full card titles are 7pt and descriptions 6.25pt; Compressed uses 6.5pt and 6pt respectively. Card vertical padding is 1.5pt in Full and 0.6pt in Compressed. Compressed has no fixed minimum question height, and empty cells use a 5.25pt default so gutter paragraphs do not inflate the metadata rows. Rating pills remain 6.5pt, larger than the metadata. Dates use abbreviated months (`MMM d, yyyy`) to fit the paired Initial/Current bands. Full names and Empower/SHES descriptions remain visible without truncation or rewriting. The Details switch still controls Initial only; current results and dates remain visible. Native band alignment and row keeping ensure an entire group of eight is kept together. Legend boundaries are merged independently of the eight card columns, preserving exact saved colours and repeating heading/key rows on continuation pages.

Validation: twenty new cases cover all four modules in Full/Compressed and single/dual modes, ensuring eight titles share one row and an unexpected ninth continues without truncation. Forty synthetic PDFs were regenerated; checks confirmed all saved tasks once, phase/date behaviour, page bounds, footers, signatures and eight distinct horizontal positions in the same printed row for Empower/SHES and FMCS Phonics. Representative Full and Compressed pages, including legends and Current-only cards, were visually inspected. No student data or operational screen layouts were changed.


### Composer module selection consistency - December 10, 2026

Compose Plan refreshes the selected student's saved IPP modules before opening. Its dialog independently filters the supplied module response to `selected === true`; availability, school eligibility, print defaults and reference/progression records do not add modules. Selection is derived server-side from the GUIDs in `fvsd_studentipp.fvsd_ippsections` matching IPP Sections. An assigned module with no progression records therefore remains selected until the saved IPP selection changes. Saved selections that are now unavailable remain visible rather than silently hiding plan data.

Module loads bypass browser cache and ignore aborted, superseded or previous-student/plan responses. A failed refresh leaves the composer closed. Local preview controls only exclude already selected modules, and the existing API rejects module options outside the selected plan. These checks do not modify saved module selections. Validation: all eight composition-control tests and the production web build passed; the selection regression covers an available but unselected Empower module being omitted and a selected unavailable module being retained.


### Compressed progression card height - December 10, 2026

Compressed card height now follows actual text. The previous 8pt table default caused empty gutter/merged cells to inflate every label, phase, rating and date row. Its 5.25pt empty-cell default, 0.6pt vertical padding, natural title height and smaller inter-group gaps remove that unused space. Visible names remain 6.5pt, strategy descriptions 6pt and metadata 5.75pt. Achievement pills are 6.5pt and retain the saved fill/font colours. Reference description whitespace is collapsed only in Compressed, preserving every word and leaving source data and Full formatting unchanged.

FMCS/RLNS compressed headings, introductions and optional rating legends have less padding and smaller supporting text. Empower/SHES Compressed prints the module introduction and rating key once, then uses compact headings for later goal sets; it retains all foundation, division, grade and subsection boundaries. Full continues to print the introduction/key per goal set and retains its existing page-break behaviour. Mandatory landscape boundaries and the invariant portrait opening/signature layout remain unchanged.

One body page was verified for the actual reference text of FMCS (38 tasks), Empower's Grade 2 to 5 division (17 strategies) and SHES (12 items), in Current-only and Initial/Current modes, with optional key both on and off. These proofs used synthetic ratings and identities, with no student-record reads or writes. All names and full descriptions were checked against the reference source, along with dates, bounds and footers; representative PDFs were visually inspected. Larger selections, such as combining several divisions or many RLNS lessons, can still continue without dropping text. This is denser flow rather than arbitrary scaling to a single page.

Three new regression cases cover the shared compressed introduction/key and description whitespace preservation. The synthetic literacy fixture now includes 17 saved goals to exercise an eight-plus-nine strategy set. Development-only `--pdf-catalog-sample <output-folder> <synthetic-catalogue-json>` supports reference-text proofs without querying a student or modifying Dataverse.


### Single-value captions and card separation - December 10, 2026

For all four progression modules, Details off now omits the entire phase-caption row in Full and Compressed: the current achievement pill and date remain, with no repeated Current label. Details on retains both Initial and Current captions, ratings and dates. RLNS also omits its redundant Current-only introductory hint. Card-row keeping is calculated from the remaining bands so removing the caption row actually reduces the height.

A white spacer separates subheaders from the first card row (1pt Compressed, 2pt Full), and card top borders use a slightly stronger blue-grey. Spacer rows repeat with continuation headings without repeating task cards. The sixteen phase/layout combinations in the eight-column tests now assert exact presence or absence of Initial/Current captions, while retaining all eight titles and current ratings. Actual FMCS and Empower reference-text proofs still fit on one Compressed body page with key on/off and Details on/off; pages were rendered and visually inspected.

Empower's Level 1 and Level 2 headings use the same blue band, white text and heading size (9pt Compressed, 10pt Full). Its card titles use 6pt Compressed/6.25pt Full, and descriptions use 5.5pt/5.75pt, while achievement pills remain 6.5pt. Other modules keep the shared default typography. All 17 reference strategy titles and complete descriptions were verified in both layouts and all Details/key variants; the Compressed variants retain one body page. The 38 literacy, eight-column and landscape tests passed, and the rendered Compressed page was visually inspected.


### Four-column progression cards - December 10, 2026

The later four-column decision supersedes the eight-column geometry and Empower-specific smaller fonts described above. Empower, SHES, FMCS and RLNS now share four equal card slots in Full and Compressed, retaining the existing landscape boundaries. Longer groups continue in rows of four, with incomplete rows retaining the same width. The skill, subsection, lesson and progression-grade grouping remains intact. Mathematics is still a pending print builder; its supplied reference follows this same four-column convention.

Card titles use 7pt Full/6.5pt Compressed and Empower/SHES descriptions use 6.25pt/6pt. Full's minimum title height is reduced from 20pt to 14pt, while Compressed remains natural height. Compact padding, abbreviated dates, the Details-off caption removal and 6.5pt achievement pills remain. Empower Level 1 and Level 2 keep equal heading styles.

Validation: all 505 backend tests passed, including updated four-column cases for every program, layout and Details mode and a partial third row. Thirty-two PDF proofs covered all four programs and both layouts, Details modes and key settings. Reference-text titles/descriptions and page bounds were checked. Compressed Empower (17 strategies) and SHES (12 items) use one body page; the complete FMCS (38 tasks) and larger synthetic RLNS (45 tasks) use two. Representative Full and Compressed pages were rendered and visually inspected. No operational forms or student data were changed.


### Empower shared top key and section spacing - December 10, 2026

When enabled, Empower's Rating Levels key prints once at the top of the module in Full and Compressed, above both level sections. A 6pt white gap separates the key from Level 1, and a 12pt gap separates successive goal sets in both profiles. Empower's explicit per-goal-set Full page breaks are replaced by natural flow below the shared key; mandatory module landscape boundaries remain. The level headings, four-column cards, ratings, dates and section descriptions are unchanged. Other programs retain their existing key placement and configuration.

Validation: the 38 literacy, four-column and landscape tests passed. Sixteen Empower/SHES reference-text proofs covered Full/Compressed, Details and key settings, with complete names/descriptions and page bounds checked. Full and Compressed Empower pages were rendered and visually inspected. All Compressed Empower variants still use one body page; Full uses two natural continuation pages.

Empower also uses a 4pt white gap after each card row in both profiles, giving the rows more separation without changing card contents or the 12pt inter-level spacer. Other programs retain their current row spacing for later review. The 34 literacy/four-column tests passed; eight Empower proofs retained all strategy text, with Compressed still on one body page. Full and Compressed pages were rendered and visually checked.


### Curriculum parent composition and Mathematics - December 10, 2026

`StudentPlanDocumentSections.Compose` now groups included ELA and Mathematics modules under curriculum parents, using the existing curriculum lookup name (or its existing Group projection), independently of the editable Module Grouping menu headings. Only selected, Print-enabled section GUIDs enter the source. Children retain hierarchical Sort Order and are emitted once; each parent occupies its first child's position. The opening Student Details/Signatures group and the standalone Empower/SHES/FMCS/RLNS programs remain independent. `ContainsSection` retains exact Section GUID ownership for attaching Goals and Comments when those content builders are added. Can Be Inline is preserved as metadata without inventing new behaviour for it.

`StudentPlanElaPrintBlock` and `StudentPlanMathematicsPrintBlock` compose reusable child builders. The renderer hydrates authorised included modules by GUID, then passes these parent groups to `StudentPlanPdfCompiler.RenderComposedBuilder`. The compiler retains each child's effective break/Details choices and orientation boundaries. Curriculum names appear once in a parent heading and once in continuation headers, with the applicable child names. A Mathematics progression heading already identifies its parent, so it does not gain a duplicate Mathematics banner. Empty parents with no implemented child are omitted from this partial Builder preview. Production ORF, Word Study, Writing Snapshot, Goals and Comments print builders remain pending; the parent API is ready to receive them. No student records, module choices or stored HTML are updated by composition.

`StudentPlanMathematicsProgressionPrintBlock` uses the existing authorised Mathematics reader and rating scale. It includes saved progress records only, retaining saved blank ratings. Named groups are subsection/outcome then progression grade, ordered numerically (including Outcome 2 before Outcome 10 and Grade 2 before Grade 10), independently of enrolled grade or screen filters. The grade heading appends the description from saved Sort Order 01, matching the supplied single/dual Canvas builders. Cards use readable Name, Precursor/Level labels, four equal columns, aligned rating/date bands and 4pt row gaps. Incomplete and additional rows are retained; Alias is never printed. Details on shows Initial and Current; off omits Initial and the redundant Current caption. Exact saved rating fill/font colours and Show Levels Key are honoured. Full preserves separate named outcome/grade pages; Compressed flows between groups. Group headings repeat on continuation pages while task cards appear once. Mathematics uses the same mandatory landscape boundary and locked green page-break control as the other progression modules; subsequent portrait children return to portrait.

Validation: 521 backend tests passed, including curriculum ownership, selected/excluded children, ordering, standalone programs, parent headers, orientation changes, Mathematics semantics, all five programs' four-column rows and partial third rows. All 36 frontend tests and the production build passed. Eight synthetic Mathematics proofs covered both layouts, Details and optional keys; all 22 saved tasks, phase/date behaviour, grade descriptions, bounds and footers were checked. Eight 84-task stress proofs retained each task exactly once with no empty continuation pages. Two composition proofs exercised ELA parents, Mathematics and later portrait content; synthetic child placeholders are explicitly labelled and never used by the production renderer. Representative Full, Compressed and continuation PDFs were rendered and visually inspected. Development-only `--pdf-mathematics-sample <folder>`, `--pdf-curriculum-sample <folder>` and Mathematics input to `--pdf-catalog-sample` support these checks without Dataverse reads or writes. Authenticated in-app viewing remains for user review.
