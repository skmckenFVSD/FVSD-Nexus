---
title: Individual Education and Individual Program Plans
description: The IEP/IPP capability will replace the current third-party user experience while retaining Dataverse as the FVSD operational truth store. IEP and IPP use the same underlying plan workflow. The displayed…
type: capability
status: confirmed
icon: 🎓
area: capabilities
audience: [leadership, product, architects]
owner: Scott McKenzie
tags: [nexus, nexus/capabilities, nexus/ipp]
aliases: [IEP, IPP, Annual student plans, Program Plans]
updated: 2026-12-14
related: ["[[capabilities/profiles/README]]", "[[architecture/data-and-integrations]]", "[[decisions/adr/0006-modular-annual-student-plans]]", "[[architecture/document-generation]]", "[[delivery/roadmap]]", "[[capabilities/pasi-connector/README]]", "[[capabilities/interventions/README]]", "[[user-guide/05-iep-ipp]]"]
---

# 🎓 Individual Education and Individual Program Plans

[🏠 Home](../../README.md) › [🧩 Capabilities](../README.md) › Individual Education and Individual Program Plans

**Status:** 🔵 Approved for implementation; Class Assignment plan history, annual-plan creation, and governed module composition are implemented as the first operational slice

The IEP/IPP capability will replace the current third-party user experience while retaining Dataverse as the FVSD operational truth store. IEP and IPP use the same underlying plan workflow. The displayed classification is expected to depend on the plan's selected modules and goals: a curriculum-only plan can be identified as an IEP, while a plan containing broader program modules can be identified as an IPP. The final classification rule remains to be confirmed before it becomes an enforced business rule.

## Reflection and Transition

The published `fvsd_studentippreflectionandtransition` table is connected through `fvsd_studentipp` and exposed in the **Reflection and Transition** module (Complexity, sort order `05-02`). Add, View and Edit use the Behaviour Plan dialog layout, with seven rich-text sections, each initially collapsed: Areas of success; Strategies that worked well; Goals and objectives requiring ongoing support; Behaviour issues; Behaviour strategies attempted and effective; Recommendations; and Transition plan. There are no date fields or Crisis Management Plan section. Draft content survives collapsing and reopening a section; closing a changed form requires discarding or keeping edits.

Names are generated on every save as `<Student IPP Name>|RT`, with the published 300-character limit. Each content field allows 10,000 characters including HTML formatting. `GET .../reflection-transition` and `POST .../reflection-transition/changes` retain the existing student/IPP access checks and current-year edit restriction. Updates validate ownership and the record ETag. Add is visible only when no record is attached to the selected IPP; the server also rejects a second record, including when an inactive or legacy record exists. New app records use an IPP-specific stable primary ID with POST rather than upsert, so simultaneous creates cannot overwrite or duplicate each other. Inactive records remain view-only. Existing duplicates remain visible for administrator review instead of being silently omitted. Compose Plan now renders Reflection and Transition through the same rich-text print styling as Behaviour Plan, with no date fields or crisis content. Details defaults on and prints all seven headings with `No {field name} details defined.` for blanks; off omits blank fields. The single plan does not need a repeated numbered parent heading. Inactive records do not print. A module page-break control is available when Behaviour Plan is included for printing (discretionary breaks follow the usual Full/Compressed rules). If Behaviour Plan is absent or excluded, Reflection starts on a new page in both layouts and its control is locked on, even for older clients or a saved false override. Re-including Behaviour restores the discretionary choice; the conditional lock does not overwrite saved preferences. Complexity appears once before its first printed module. The form removes the repeated toolbar label, save-status line and duplicate hero description. Development-only `--pdf-reflection-sample <folder>` produces synthetic normal, blank, stress and conditional-pagination proofs without reading student records.

## Behaviour Plan data connection

Published Dataverse metadata and read access verified on December 14, 2026. The connection follows Student IPP → Student Behaviour Plan → Student Crisis Management Plan:

- `fvsd_studentbehaviourplans`, primary ID `fvsd_studentbehaviourplanid`, links through `fvsd_studentipp`. Reads start/end dates, Key Understandings, Antecedent Events, Warning Signs, Encouragement of Appropriate Strategies, Help Peers Learn, Additional Supports and Plan for Involving Parents.
- `fvsd_studentcrisismanagementplans`, primary ID `fvsd_studentcrisismanagementplanid`, links through `fvsd_studentbehaviourplan`. Reads Added Order, Sort Order, Behavior (`fvsd_behavior`), Trigger, Effective Strategy and Effective Consequences. Children are sorted by Sort Order, then Added Order, with a stable ID tie-breaker.
- `GET /api/class-assignments/teacher-sections/{teacherSectionId}/students/{studentId}/plans/{planId}/behaviour-plans` uses the existing signed-in user, teacher-section scope and student/IPP ownership checks. Both Dataverse queries filter to the selected IPP and active records; children are nested under their own parent. Responses use `Cache-Control: no-store` and retain ETags for future editing.

The Behaviour Plan module now lists saved plans and provides Add, View and Edit dialogs. Date Started and Date Finished appear first. The seven content fields follow as separate rich-text sections with formatting controls; all sections start collapsed whenever a dialog is opened. Reopening a section within a form preserves unsaved content. The crisis subgrid at the bottom shows each item's immutable Added Order header and four columns: Behaviour, Trigger, Effective Strategy and Effective Consequences. Saved current-year Behaviour Plans provide Add, View, Edit and up/down order actions for crisis entries. Their separate modal opens above the parent with four compact rich-text editors in a two-column layout and a confirmed Delete action. Child saves, deletions and reorder operations preserve unsaved parent content and expanded sections. New Behaviour Plans must be saved before adding children. PDF output remains a separate step.

`POST .../behaviour-plans/changes` creates or updates the parent, applying the existing student/IPP access and current-year edit restrictions. Updates require the record ETag and confirm that the active parent belongs to the selected IPP. Names are generated on every save as `<Student IPP Name>|BP|<MMddyyyy>`; changing Date Started atomically renames the parent and existing crisis entry names without changing IDs or links. Date Started is required; Date Finished is optional and cannot precede it. Published limits are 300 characters for generated names, 10,000 per Behaviour Plan memo and 4,000 per Crisis Management Plan memo. Rich text is stored as HTML and displayed through a formatting allowlist that excludes embedded content and source attributes.

`POST .../crisis-management-plans/changes` supports create/update/delete/order. Names use `<Behaviour Plan Name>|CMP<Added Order padded to at least two digits>`. Added Order is allocated once from all previous entries, including inactive entries; deletion never renumbers remaining identities. Sort Order controls presentation independently. Delete removes the entry from the active plan by retaining an inactive identity record, matching Goals/Objectives. A parent ETag guard and all child writes share one Dataverse transaction, preventing concurrent creation or ordering from silently overwriting another session. Reordering requires every active child exactly once and checks each ETag. Previous-year entries remain read-only.

Display wording uses singular **Crisis Management Plan** for the section and card summary, **Add Plan Item** for adding an entry, and **0 Plan Items / 1 Plan Item** for counts. Individual entry headers and modal actions use **Plan Item 01**, retaining their immutable Added Order.

Each Plan Item starts collapsed when the Behaviour Plan dialog opens. **View details / Hide details** reveals or hides its four-column content inline, matching Goals/Objectives. Order and Edit controls remain in the item header. Disclosure state follows the item ID during reordering and resets when the parent dialog closes.

Compose Plan provides only **Print** and **Details** on the Behaviour Plan module card. Details defaults on: dates and all seven parent rich-text fields print, with `No {field name} details defined.` for blanks. Details off omits blank parent fields, including Date Finished, while retaining populated content. Crisis Management Plan and all active Plan Items print in Sort Order in both modes; their four columns always retain blank-field placeholders. An empty crisis section displays `No Crisis Management Items Assigned.`. The module always starts on a portrait page, in Full and Compressed, with no page-break switch. The PDF compiler reads the saved rich-text HTML through its shared parser; long item columns flow independently across pages with repeated headers. Development-only `--pdf-behaviour-sample <folder>` generates synthetic normal, blank, empty and stress proofs without reading or changing student records.

Both published date columns now have DateOnly behaviour and DateOnly display format (verified after the December 14 schema update). The connection reads and writes calendar dates directly, without time-zone conversion, so selected dates and the generated name remain consistent. Dataverse timestamp suffixes are ignored when reading these date-only values. Previous-year plans remain viewable. Cancel/Escape offers to discard unsaved edits and returns focus to the invoking button.

## 🎓 Dashboard text conventions

Student Plan actions use the shared Button component throughout module management, section editors, signature management, and edit dialogs. Standard small actions use 14px control text, 16px icons, 8px corners, and a 36px minimum height on desktop; touch controls have a 44px minimum target and the touch control-text token. Save/add actions use the primary variant, edit/cancel actions the secondary variant, and delete/remove actions the danger-soft variant. Legacy feature styles do not override shared controls. The document gallery retains its selectable-card presentation, and document download links use the shared action styling.

The plan toolbar and module navigation also use shared small buttons. **Compose Plan** sits between **Manage Modules** and **Document Management** and opens a workspace-bounded modal with PDF Preview on the left half, compact selected-section cards in the middle and Additional Controls on the right. Cards use matching compact heights, with names on the left and all icon controls in one row on the right, with tooltips; printing defaults green/on. Student Details has no controls and is always included. A page-break icon follows Print, using the section's Compiled Page Break default; it is hidden when Print is off, disabled in Compressed for discretionary breaks, and locked off for Signatures. Empower, SHES, FMCS, RLNS and Mathematics use landscape pages with mandatory page starts; their break icons are locked on in Full and Compressed. Subsequent ordinary modules return to portrait. Changes last only for the current composer session. Full/Compressed defaults to Full. Closing the dialog resets all choices. Full and Compressed use the same portrait opening page; later-page compression changes font sizes and padding. The five progression modules use the wider landscape page in both modes, with card/legend/footer widths adjusted to match. Landscape reduces wrapping but may not reduce page count because its page height is shorter. Document Management retains its existing history rail. Compose Plan reloads the saved IPP selection before opening and independently limits its cards to selected module GUIDs. Unselected available modules are omitted; selected modules with no progression records remain visible. Late responses from another student or plan are ignored. The authorized preview transport, licensed PDFsharp/MigraDoc renderer and bundled fonts now provide an explicitly labelled Builder preview in the left panel. Independent Student Details, Signatures, Student Conditions and Coding, Screener Results, Intervention Focus, Empower Reading, SHES Foundations, FMCS Foundations, RLNS Foundations and Mathematics builders supply reusable native document blocks. ELA and Mathematics parent blocks arrange included curriculum-linked children while keeping standalone intervention programs independent. Parent membership follows selected section GUIDs and curriculum links, with child Sort Order and print controls retained; Module Grouping menu labels do not assign output ownership. ORF, Word Study, Writing Snapshot, Goals, Strengths and Comments now supply native print blocks; the Comments reflow control can append section-assigned entries to their matching child output. Empower/SHES use the same four-column card width, with full strategy names/descriptions retained. Details shows Initial and Current ratings/dates when on and Current only when off, with each section's Show Levels Key setting honoured. All five programs use smaller card typography and padding even in Full. Compressed removes excess row minimum heights and tightens headings/gaps while keeping achievement pills larger than metadata. Empower/SHES show a single module introduction in Compressed. Empower places its enabled rating key once above the level sections in both layouts, with a 6pt gap below the key and a 12pt gap between levels, including Compressed. Its level sections flow naturally across pages in Full. With four cards across, the Compressed reference-text proofs fit Empower Grade 2 to 5 and SHES on one body page, while the complete 38-task FMCS selection uses two. Larger selections continue without truncation. Compact card dates use abbreviated months. With Details off, the repeated Current caption row is removed in both layouts. A thin white gap below subheaders and a stronger card top border separate headings from cards; Initial and Current captions remain when Details is on. Skill groups with up to four cards remain in one row, while any further tasks continue without truncation. FMCS uses four compact task cards across under subsection headings, with readable names and aligned Initial/Current ratings and dates. Its Details control switches between dual values and Current only; saved blank tasks remain visible, and subsections flow across pages. RLNS uses four compact task cards across under numerically sorted lesson headings, with the same Initial/Current versus Current-only Details control. Its task labels use the alias suffix while readable names form the titles; extra rows and saved blank ratings remain visible, and lesson headings repeat on continuation pages. Mathematics uses the same four-column cards under outcome and progression-grade headings, including the grade description from Sort Order 01. Details chooses Initial/Current or Current only. Full starts each named outcome/grade group on a separate page; Compressed flows naturally and retains all saved tasks, including blank ratings. ORF prints a portrait four-column table of assessment date, reading level, WPM and WPM change, newest first, with repeated continuation headings. It preserves blank and zero scores, compares against the previous earlier-dated scored result, shows change arrows and reading-level-change notes, and uses the existing page-break control without a new Details switch. Word Study prints the matching four-column portrait layout for Start Date, End Date, Starting Stage and Skill, and Finishing Stage and Skill. Readable skill names, optional Stage Reference/Expected Grade metadata, incomplete finishes and continuation headings are preserved. It uses the existing page-break control without a new Details switch. Writing Snapshot prints rich comments and attribution, followed by inline PNG/JPEG samples or all pages of supported PDFs from the existing image/file columns. Missing or unrenderable samples move to a final Attachments list with their comments and status. Its arrow icon can move every snapshot to the end for the current draft; numbering remains stable and the choice resets on close. Intervention Focus uses the five-column intervention summary with supporting context; its Details toggle suppresses Additional Information only. The screener print table uses exact saved Descriptive Term fill/font hex values and includes recorded standardized instruments, including CTOPP; PNSA and LeNS remain outside this printed module. Coding uses a full-width primary/accommodations block followed by additional groups in two columns; its Details toggle shows/hides Goals only, keeping Coding, Conditions and Accommodations visible. The opening page omits operational consent/support flags, uses compact attendance and two-column signatures with continuation pages, and assigns DocuSign anchors by Added Order. Complete-plan composition remains pending and cannot be requested as a finished export. Preview does not create an export record or replace the export history.

The Student Program Plans dashboard and Class overview dialog use sentence case for headings, cards, filters, status labels, and actions. The capability name **Student Program Plans** keeps this capitalization in navigation, breadcrumbs, back buttons, filters, dialogs, and messages. Labels such as “Principal review” and “Awaiting signatures” retain the existing underlying status values. Action messages and class counts use the appropriate singular or plural wording. Proper names and acronyms, including DocuSign, Empower Reading, IPP, PDF, and Excel, keep their established spelling and case.

## 🎓 Confirmed entry point and annual plan rule

The first document container presents **Student Details** followed by **Signatures**, with a distinct banner and content block for each. This is the shared screen/document composition: Signatures remains an independently selected module with its own records, management actions, export selection, and routing rules. It is shown beneath Student Details only when included in the plan. The Student Details tab opens the top of this combined container; the Signatures tab focuses its signature block. Both banners retain the established blue-to-teal gradient and white text.

Opening **Manage signatures** replaces the document output with a full-width manager bounded by the shell's available content area. Student Details and rendered signature output are temporarily hidden on screen; the manager has one X close control and its own internal scrolling. Closing it or selecting a module restores the document view. Cards use a responsive minimum width so additional signers wrap rather than compressing into narrow columns. The document output remains available for print.

Rendered signatures also use a shell-bounded panel with an internal scrolling area for the signatory blocks. Signatures are arranged in two columns in routing order, with the comment area and signature/date lines kept together in each block. Narrow screen panels use one column; the print layout retains two columns. Student Details stays fixed above Signatures within the shell-bounded opening panel; only the signatory list scrolls. The master panel does not scroll, and closing the manager restores this same layout.

Signature added order and routing order are separate. Additions save the next added order against the saved plan counter (`fvsd_lastsignatoryaddedorder`) with its ETag, taking the highest existing added order into account. The counter and new signature now save in one transaction. Deletion first removes the matching, authorized signature with its ETag, then resets the parent counter to the maximum remaining saved added order (zero when empty). Remaining signatures are sorted by routing order, added order, then signature GUID and only changed routing positions are saved as consecutive values starting at one. Existing added orders are never renumbered. A counter-reset failure does not prevent routing cleanup; partial cleanup failures are reported alongside the refreshed signature list. These rules port the supplied Canvas app deletion formula; no live signatures are changed by regression tests.

**Designated in-person account** (`fvsd_designatedinpersonaccount`) is a Yes/No field shown in the signature form only for Principal (role 2) and Teacher (role 3). Changing to another role clears the form value; the API rejects a designation for any other role. Selecting an account clears the previous designation within the same authorized IPP. Signature creation/updates, clearing prior designations, and an ETag-protected parent update save together in a Dataverse change set. Concurrent Nexus changes must reload rather than overwrite one another. This is enforced in the Nexus API; other applications writing directly to Dataverse would need equivalent enforcement.

The designated account has a labelled marker beside its name. Active **In Person Signer** recipients (type 2) are highlighted with a text warning when no active eligible account is designated. The API returns `signatureReadinessIssues` and `canSendForSignature` as the designation prerequisite for the future send action; multiple or invalid pre-existing designations are also flagged. This does not implement sending or replace other future send checks. The administrative warnings and markers are excluded from the printed document.

Each signature manager card displays read-only **Date requested** (`fvsd_daterequested`) and **Date signed** (`fvsd_datesigned`), with “Not requested” and “Not signed” when empty. These existing fields are read from Dataverse and remain outside the signature edit/create commands; request and signature automation owns their updates.

The parent **Student IPP** holds the current signature run: **DocuSign Envelope ID** (`fvsd_docusignenvelopeid`), **Signature request date** (`fvsd_signaturerequestdate`), and **Signature completed date** (`fvsd_signaturecompleteddate`). The envelope ID is retained only on the server for future status checking and is excluded from JSON responses. The signature manager shows the two dates as read-only calendar dates and exposes whether a request is in progress. Both Dataverse date fields are DateOnly with TimeZoneIndependent behavior. Each signature-list reload reads the parent tracking fields afresh; cleared values replace the previous run rather than retaining cached dates. An existing envelope makes `canSendForSignature` false as another prerequisite for the future send action.

**Envelope status** appears beside the current-run dates. **Check status** is offered only when both an envelope ID and request date are saved. The plan-scoped API authorizes the current student/plan before using the shared Docusign account, resolves the envelope on the server, and uses MCP `getEnvelope`. The browser cannot supply an alternate envelope ID. A second authorized plan read rejects a result if the run changed or was cleared while the request was in progress. The browser resets/aborts old results when an opaque run version changes; the raw envelope ID remains hidden. Status shows the last successful check time, and MCP approval/service errors are displayed explicitly. Checking never writes dates, clears tracking, or substitutes the REST API for MCP.

The confirmed workflow contract is to set the current envelope/request tracking when sending, record completion at the appropriate signature stage, then clear **all three parent fields** after signatures have been received and routing is complete, ready for the next run. This reset applies to parent run tracking, not the per-signatory dates. Signature editing, reordering, deletion, and page loading never set or clear these fields. The DocuSign send/status-check/completion integration is not connected yet; these reads and prerequisites prepare its contract without prematurely clearing an envelope that still needs status checks.

The [Docusign MCP connection](../../architecture/docusign-mcp.md) is now wired in the API for one designated shared account, with setup under Security and access. It provides OAuth/PKCE connection, encrypted refresh-token storage, optional service-account JWT authentication, and a read-only MCP discovery test. Registration, consent, and production Integration Key approval are still required before a live connection can be verified. This shared integration identity is separate from each IPP's designated in-person account.

- Plans are opened from the selected student's context, following the same interaction pattern as Student Assessment History and Intervention History.
- The student view lists the student's available plans and opens the selected plan without rebuilding school, teacher, or student filters.
- Foundations sections expose both relevant literacy/numeracy assessment history and IEP/IPP history. Homeroom exposes IEP/IPP history. Literacy and Numeracy expose their relevant assessment histories without adding a plan entry point.
- A student can have no more than one plan for a school year, regardless of whether the plan is displayed as an IEP or IPP.
- Nexus must enforce the student and school-year uniqueness rule on the server and through a Dataverse alternate key or equivalent database constraint. A user-interface check alone is insufficient.
- Historical school years remain available from the student plan list and are distinct from the current editable plan.
- Student-level intervention work is represented by the existing **Intervention Focus** plan module rather than a separate School Administration intervention page. Aggregate intervention analytics can remain a separate governed analytics concern.

## 🧩 Functional source baseline

The working **Educational Framework** Canvas app is the current functional reference. Its `conIPP` layout container contains the principal plan editor: section navigation, student context, SPED coding, goals and rubric levels, ORF and Word Study, writing snapshots, comments and next steps, intervention and screener evidence, signatures, document compilation, and export history.

Nexus will preserve the functional rules and structured Dataverse records without reproducing the Canvas app's large client-side formula graph or treating generated HTML as operational truth. The selected student, teacher, school-year, and plan context currently supplied by the surrounding Canvas screen must become explicit Nexus navigation and API inputs.

Nexus will also replace the Canvas/Power Automate/OneDrive HTML-to-PDF chain with app-native server-side document generation. The plan screen and PDF will share semantic templates derived from the same structured records; see [App-native document and PDF generation](../../architecture/document-generation.md).

## 🎓 Modular plan model

`fvsd_ippsection` (`IPP Sections`) is the module-definition catalogue. It is not a fixed list of pages that every student receives.

- Each plan selects only the modules required for that student.
- A plan can contain multiple distinct modules.
- Module definitions can be added as requirements are confirmed and as existing Dossier functionality is migrated.
- School-specific and curriculum-specific availability remains supported.
- Required, locked, optional, display-order, and export behaviour belong to module configuration rather than hard-coded page navigation.
- Module order comes from the governed `fvsd_ippsection.fvsd_sortorder` value rather than the allocation-string order.

`fvsd_studentipp.fvsd_ippsections` remains the module-allocation field. It stores the selected `fvsd_ippsection` GUIDs as a pipe-delimited string. This is intentionally a lightweight membership list, not storage for module content.

```text
Student
  `-- Annual Plan (one per student + school year)
        |-- fvsd_ippsections: guid|guid|guid
        |       `-- resolves to governed fvsd_ippsection definitions
        `-- structured module data in activities, goals, levels, notes,
            student details, assessments, and bounded module tables
```

The existing allocation column is an audited, writable 2,000-character Dataverse text field. Canonical 36-character GUIDs plus separators permit approximately 54 module allocations, which is comfortably above the current catalogue. Nexus must monitor this limit as Dossier modules are added.

### Allocation defaults

When an annual plan is created:

1. **Student Details** is always allocated.
2. **Screener Results** is always allocated.
3. **Student Conditions and Coding** is also allocated when the synchronized student record is SPED Coded at creation time.
4. The teacher adds or removes the remaining applicable modules.

The coded-state check establishes the creation-time default. A later coding change must not silently rewrite an existing plan; any required reconciliation behaviour remains to be defined. Required and locked behaviour should use the module catalogue's existing configuration.

### Nexus allocation contract

The browser will not directly concatenate or patch the string. A purpose-built API operation will:

- Parse only non-empty pipe-separated values as GUIDs.
- Reject unknown, inactive, school-inapplicable, or curriculum-inapplicable module definitions.
- Add the creation defaults and prevent required or locked modules from being removed.
- De-duplicate allocations and persist a canonical `guid|guid|guid` value without spaces or a trailing separator.
- Use Dataverse optimistic concurrency so two editors cannot silently overwrite one another's module changes.
- Resolve display order and labels from `fvsd_ippsection` after reading the allocation list.

The text field is not filterable and should not be used for cross-plan module reporting. If Nexus later needs repeated instances of the same module, per-allocation status or dates, cross-plan module queries, or more than the column can safely hold, that requirement will trigger reconsideration of a related allocation table.

Module content remains structured. Shared module data should use existing plan, goal, progress, activity, note, student-detail, assessment, and attachment records. A genuinely different data shape can use a bounded module-specific related table and frontend/backend handler. It should not be placed into generated HTML or unvalidated JSON merely to avoid modelling it.

### HTML retirement direction

Nexus will not add a dedicated multi-line HTML column for each module. Existing `IPP Section - ...` HTML columns can remain temporarily for Canvas compatibility and migration comparison, but they are legacy output caches rather than authoritative module data. Nexus will render the interactive plan and generate print/export output from structured records at request time.

## 🗄️ Current Dataverse foundation

| Table | Role in Nexus |
|---|---|
| `fvsd_studentipp` | Annual student plan master, historical context snapshot, and pipe-delimited module allocation list. |
| `fvsd_ippsection` | Module-definition catalogue. |
| `fvsd_ippgoal` | Governed goal definitions associated with modules. |
| `fvsd_ipplevel` | Governed progress/rubric definitions. |
| `fvsd_studentipplevel` | Student-specific goal, level, and achievement-date records. |
| `fvsd_ippactivity` | Comments, writing snapshots, evidence, and other plan activity. |
| `fvsd_spedcondition` | Governed condition definitions used with synchronized student details. |
| Dataverse Notes | Exported plans and supporting attachments. |

No new allocation table is required for the initial Nexus design. Additional module-specific tables will be introduced only when a migrated Dossier module has a distinct structured data requirement.

## 🎯 Dossier migration direction

Dossier migration will be incremental and module-led:

1. Inventory a Dossier module and its historical data, documents, rules, and output requirements.
2. Map it to an existing `fvsd_ippsection` definition or add a governed definition.
3. Reuse common Nexus plan structures where the data meaning matches.
4. Add a module-specific structure and handler only for genuinely different content.
5. Preserve source system, legacy identifier, migration batch, and reconciliation status.
6. Validate representative current and historical plans against Dossier before enabling the module broadly.

This permits new modules to enter Nexus without redesigning the annual plan or creating a separate page for each plan type.

## 🧩 Current Nexus implementation

The first operational plan slice is available from the selected student in Class Assignment:

- Current and previous annual plans load from `fvsd_studentipp`.
- **Add IEP / IPP** opens an explicit creation confirmation; navigation alone never creates a record.
- Creation is limited to Foundations and Homeroom sections and uses the active school year and authorized student/class context.
- The API rejects a second active plan for the same student and school year.
- New plans receive Student Details and Screener Results, plus Student Conditions and Coding when the student is SPED Coded.
- Selected modules appear in a compact horizontal navigator. Opening a module is separate from changing membership.
- **Manage modules** expands a grouped, full-width catalogue using live `fvsd_ippsection` configuration, including curriculum, school-specific, availability, sort-order, required, and lock-on-select rules.
- Teachers can add or remove applicable modules. Required and locked modules cannot be removed.
- Module allocation updates use the plan ETag and `If-Match`; a concurrent update is reloaded rather than silently overwritten.
- Selected definitions that later become inactive or inapplicable remain visible and locked so an existing plan is not silently stripped.
- Student Details has the first live section renderer. Other selected modules currently show an honest migration placeholder until their structured tables and forms are connected.

The earlier static Foundations 1 document remains the print/design reference when no Class Assignment plan context is supplied. Its values are illustrative and are not written to Dataverse.

## 💡 Current premise

- Existing Dataverse structures and the working Canvas implementation cover most of the currently understood IEP/IPP information and behaviour.
- The modular model retains the audited pipe-delimited allocation field and may add bounded module-specific tables as Dossier discovery proceeds; table count is not treated as a fixed design target.
- Required PowerSchool demographic context already synchronizes to Dataverse.
- The principal delivery work is expected to be UX, workflow, and controlled migration rather than foundational integration.

## 🧩 Capability areas

- Student plan history and annual-plan creation, with one plan per student per school year.
- Modular plan composition using governed `fvsd_ippsection` definitions.
- Goals, objectives, and baselines.
- Progress observations and evidence.
- Assigned staff and collaborative work.
- Review cycles, status, and approval history.
- Attachments and supporting documentation.
- Printable or exportable plans and progress summaries.
- Role-aware student and school access.
- Incremental, provenance-preserving migration from Dossier.

## 🎯 Experience direction

- Start from the authorized student's profile or staff caseload.
- Allow an authorized Class Assignment user to open the selected student's current plan without rebuilding the student context as a separate filter workflow.
- Present the current plan, required actions, and recent progress clearly.
- Use progressive disclosure so occasional users are not confronted with the entire data structure.
- Reuse the same form, validation, audit, and status patterns established for assessment entry.
- Separate current operational values from Fabric analytics that update through OneLake.

## 🎯 Discovery priorities

1. Inventory every current vendor workflow, including less-visible administrative behaviour.
2. Confirm the remaining Dataverse tables and relationships.
3. Determine plan versioning and amendment rules.
4. Confirm attachment, evidence, retention, and export requirements.
5. Obtain and validate a complete historical-data export.
6. Define the staff, school, student, and administrative access matrix.
7. Establish parallel-run and migration acceptance criteria.

## ⚠️ Primary risks

- Incomplete vendor exports or undocumented workflows.
- Historical plan and progress versioning.
- Attachment volume and retention requirements.
- Concurrent editing and approval behaviour.
- Reproducing printable outputs relied upon by staff.
- Support and product ownership after vendor retirement.

## 🔌 PASI relationship

The Phase 4 [PASI connector](../pasi-connector/README.md) can support replacement of overlapping third-party student-support functions, but the boundaries must remain explicit:

- Nexus IPP owns plan, goal, progress, review, approval, and export workflows.
- PASI integration owns only provincially supported and FVSD-authorized exchanges.
- Discovery must identify which current Intellimedia, Jigsaw, and PowerSchool functions depend on PASI.
- No assumption has been made that an IPP document or every IPP field is submitted to PASI.
- PASI connector tables and IPP tables should be designed only after the provincial operation and retention requirements are confirmed.

## 🔗 Related documentation

- [Profiles](../profiles/README.md)
- [Data and integrations](../../architecture/data-and-integrations.md)
- [ADR-0006: Modular annual student plans](../../decisions/adr/0006-modular-annual-student-plans.md)
- [App-native document and PDF generation](../../architecture/document-generation.md)
- [Phased delivery plan](../../delivery/roadmap.md)
- [PASI provincial connector](../pasi-connector/README.md)

---

*🏫 FVSD Nexus · Fort Vermilion School Division · Capabilities*

Student Details displays parent or guardian consent (`fvsd_parentalguardianconsent`) and behaviour support plan in place (`fvsd_behavioursupportplaninplace`) from the Student IPP. The **Update consent and support** dialog uses Yes/No selections and saves only these two fields through a scoped, ETag-protected update. Missing values display as a dash and require an explicit selection when saving; attendance and other student information are unchanged.

Plan sections share a compact gradient banner with the section title, a 12px description directly beneath it, and the primary section action. Lock indicators remain in module navigation and management, rather than the document banners. Descriptions and action rows are removed from the document body to preserve content space. On narrow screens, header actions wrap beneath the title and description.

All plan module pages use the same outer frame and inset spacing as the combined Student Details and Signatures page. A single-module page contains one bordered section inside that frame, keeps its banner fixed, and scrolls within the section body. Goal-based modules retain their dedicated inner goal scrolling.

The section selector omits Signatures because its document and manager live within Student Details. Signatures remains an independently selectable module in Manage modules and retains its export settings. The plan action bar uses a dark brand background above the white section selector, with a highlighted expanded state for Manage modules and document panels.

Student Conditions and Coding supports four additional SPED categories on Student Details, including the `fvsd_additionalspedcategoryfour` lookup, `fvsd_additionalspedconditionsfour`, and `fvsd_additionalspedobservationsfour`. The editor presents additional groups in two columns (one on narrow screens), with Coding, Conditions, and Goals labels. Primary coding remains full width. Categories must be selected in sequence; clearing a category clears dependent groups in the form.

The full-width Accommodations block reads the Student Details `fvsd_accomodations` text column as comma-separated accommodation names. Its picker loads active SPED Accommodation records (`fvsd_spedaccomodation`), groups and sorts by `fvsd_accommodationcategory`, then sorts by `fvsd_name`. Searches match both category and name. Multiple names may be ticked/unticked; saving writes the selected names using the same comma-separated convention as Conditions. Existing saved names remain available for retention. Source table set and primary key names are resolved from Dataverse metadata. The API validates selected names and retains the existing student-scope and ETag checks.

The coding editor shows selected condition names only for primary and all four additional SPED groups. A **Choose conditions** button is shown only when active governed conditions match that category. It opens a searchable right-hand rail with full condition details, checked and highlighted selections, and immediate draft-list updates on tick/untick. Accommodations uses the same rail interaction with multiple selected names saved as comma-separated text. Rail and editor scroll independently within the dialog; Done closes the rail, Save persists the form, and Cancel discards draft changes. PowerSchool primary labels prefixed with a code resolve to the matching governed category code.

Coding dropdowns display **Code number: category name**. Form and document labels use **Coding**, **Conditions**, and **Goals**; Goals continues to use the existing observations columns pending future Goals and Objectives work. The Accommodations button stays visible and reloads current choices when opened, reporting loading, empty, and error states. Opening the coding editor also refreshes its source data.

The Conditions and Coding HTML output keeps Primary SPED coding full width, lays out additional coding groups 1–4 in two columns in order, and places Accommodations full width below. Each additional group keeps its coding, conditions, and goals together. Narrow screens use one column; the print stylesheet retains the two-column grouping.

Screener Results uses compact app-style assessment cards with larger assessment names and governed result colours. See the screener entry and card behaviour below.

Intervention Focus screen output uses larger intervention names and field labels, clearer date and status text, and spaced context and additional-information rows. Column labels use sentence case. These screen typography rules preserve the compact print styles; the intervention form is unchanged.

Only the highest populated additional SPED coding group shows **Remove coding** in the editor. Removing it clears that group’s coding, conditions, and goals in the draft, then exposes removal on the next highest group. Dropdowns select coding and cannot clear earlier groups; saving persists the draft and Cancel discards it. Primary coding has no remove action.


## 🧩 Goals and Objectives

The **Goals and Objectives** module now reads and manages `fvsd_studentippgoal` records linked to the annual Student IPP and `fvsd_studentippobjective` records linked to each goal. Its screen uses goal cards with their objectives underneath, the common inset module frame and banner, a bounded content scroll area, shared action buttons, and separate goal/objective modal editors.

- Goal fields: long-term goal, parent or guardian responsibilities or actions, and goal date.
- Objective fields: short-term objective, learning strategies, assessment procedures (Dataverse multiselect), objective progress (Dataverse choice), and last assessment date. Choice values and labels come from table metadata; the Dossier screenshot's percentage achievement is not inferred from these choices.
- Goal record names are `<Student IPP name>|G01`; objective record names are `<Student IPP name>|G01|O01`. Added order supplies the suffix, scoped to the plan for goals and to the parent goal for objectives. Display order is stored independently in `fvsd_goalsortorder` and `fvsd_objectivesortorder` and can be changed with drag handles or the keyboard-accessible up/down controls. Objectives can only be dragged within their own parent goal.
- Removing a goal or objective deactivates its Dataverse record. Removing a goal deactivates its active objectives in the same transaction. These inactive records preserve the highest Added order so a later addition does not reuse an identity; surviving names, Added order values and parent lookups remain unchanged. Remaining display order is compacted. Removed records can be recovered through Dataverse administration; no restore interface is included in this slice.
- Reads and writes validate teacher-section, student and annual-plan ownership. Writes require the current school year, the original plan version and relevant record versions. An atomic Dataverse change set updates the plan version alongside all child changes, preventing partial reorder/removal and concurrent Nexus additions using the same Added order. New records append after the highest active Sort order.
- Objective creation/reordering checks that `fvsd_objectiveaddedorder` and `fvsd_objectivesortorder` are published. The API tolerates their absence for reads while schema work is in progress, and explains the unavailable actions. Both columns were verified on December 7, 2026.

Alberta curriculum source fields and the selection rail are connected as described below. This module does not modify the existing coding Goals text or the Empower/Mathematics goal tables. PDF-provider integration remains part of the document-generation work; populated cards and dialogs were visually checked with synthetic local records without saving student data.


Goal **Section** uses the `fvsd_section` lookup to IPP Section and is editable independently of goal text. Choices follow the plan's available section catalogue; an existing inactive/unavailable assignment can be retained or cleared. Older editor requests that omit an explicit section change preserve the lookup.

Goal **Learning Outcomes** (`fvsd_learningoutcomes`) is multiline plain text containing pipe-separated Alberta Education Learning Outcome record IDs (`fvsd_albertaeducationlearningoutcomeId`). The API reads and preserves the original text. Goal content/section updates do not write that column unless the user explicitly changes the assigned outcomes. Outcome resolution and assignment now use the curriculum picker described below; raw IDs are not displayed as curriculum descriptions.


The goal learning-outcome picker follows **Organizing idea → Guiding question → Learning outcome → Knowledge**. Curriculum and Grade filter the organizing ideas. The right rail keeps selections across filters and shows Knowledge grouped by the local choice labels **Knowledge**, **Understanding**, and **Skills and Procedures**. Knowledge descriptions are converted to readable plain text. Knowledge rows are reference material; only Learning Outcome IDs are assigned to the goal.

Selections stay in the goal draft until Save. The API resolves assigned IDs to titles/descriptions for display, validates new assignments against active outcomes and active parent questions/ideas, deduplicates IDs, and writes pipe-separated GUIDs to `fvsd_learningoutcomes` (4,000-character limit verified from metadata). Omitted assignments preserve existing text; an explicit empty selection clears it. Previously assigned unavailable references remain visible and can be removed. Malformed existing references require correction before assignment edits; other goal content remains editable. Curriculum reference reads validate the annual plan's teacher-section/student scope, follow Dataverse pagination, and sort the text Sort Order values numerically.


The goal editor orders content as Long-term goal, Parent or guardian responsibilities or actions, Learning outcomes (picker launcher), Section, then Goal date. In the rail, Curriculum comes first and Grade second. Grade defaults to the student's current grade from their context (annual-plan grade is a fallback); all grade choices come from the Organizing Idea Grade metadata, including grades with no imported content. Kindergarten remains a manual testing choice when the student's grade has no content. Changing curriculum preserves the chosen grade.

Curriculum and Grade directly filter Guiding questions through their Organizing Idea lookup. Questions are grouped by Organizing Idea title; choosing an organizing idea is not an extra step. Selecting a question loads its multi-select Learning outcomes, with existing selections highlighted. Selections survive filter changes and are saved only with the goal.


Curriculum controls are enabled in sequence: Grade waits for Curriculum; Guiding question waits for Curriculum and Grade; Learning outcomes waits for Guiding question. Requests for child data are gated by those prerequisite values, and stale results are hidden while a changed parent reloads. Learning outcomes uses a checkbox dropdown instead of a search box, retaining multiple selections and highlighting those already assigned. Knowledge is fetched only when View knowledge and skills is selected.


Objective **Knowledge, understanding and skills** (`fvsd_knowledgeunderstandingandskills`) has its own form launcher and right rail. The rail starts with a **Learning outcome** dropdown restricted to the current goal's assigned outcomes. Choosing an outcome loads its active Knowledge reference rows, grouped by the Dataverse category labels Knowledge, Understanding, and Skills and Procedures. Checkboxes support multiple selections across those outcomes, with existing selections highlighted; data is requested only after an outcome is chosen. The goal remains at learning-outcome level, while individual objectives can optionally drill down to specific curriculum items.

Objective assignments use pipe-separated Knowledge record IDs, with titles and readable descriptions resolved for screen output and grouped by category. Selections save with the objective; Cancel discards the draft. Omitted assignments preserve the column, while an explicit empty list clears it. Writes validate new references against active curriculum rows and the current goal's assigned outcomes, use existing plan/objective concurrency checks, and enforce the verified 4,000-character limit. Existing unavailable references or references whose outcome was later removed from the goal remain visible and removable; they are not silently cleared by unrelated edits.


The Goals and Objectives landing view uses dark blue Goal headers and pale teal Objective headers. Goal summaries show the long-term goal, section and outcome count; objective summaries show the short-term objective, progress and last assessment date. Each header has **View details / Hide details** for the remaining form information. Each goal's objective list starts collapsed with a **Show objectives / Hide objectives** control and count, while Add objective remains available. Creating an objective opens its parent list so the new record is visible. Disclosure state follows record IDs across reordering and refreshes within the workspace; toggles do not write to Dataverse. Screen summaries are limited to three lines until expanded. Print styling includes all details and objectives irrespective of the screen's collapsed state.


Objective Progress uses a five-stage horizontal slider in the form and a matching read-only indicator in the landing view: Not yet started (neutral), Little progress (`#FF0000`), Some progress (`#ED7D31`), Good progress (`#92D050`), and Completed (`#00B050`). The four progress colours match the existing Descriptive Terms palette; the two blues are unused. Labels and a position marker convey progress independently of colour. The form supports keyboard arrows/Home/End; changes save with the objective. Clear progress has been removed. Existing unrecorded values remain unrecorded until a stage is selected.

Goal progress is a server-derived **mathematical median**, equally weighting every included objective's stage. Dataverse Progress values 2–5 map to visual stages 1–4; Not Yet Started (1), Not recorded (null), and unrecognized values are excluded. For an even number, the two central stages are averaged, allowing a halfway marker rather than rounding to a category. When no objectives have assessed progress, the marker starts at **Not yet started**. A separate completion count reports completed objectives against the total. A goal rollup is calculated from its child objective records on read, without writing a separate goal progress field or treating excluded objectives as zero.


Goal progress always displays a position marker, starting at Not yet started when no assessed objectives exist. Its caption reports **X of Y objectives completed**, counting only Progress = Completed (5) against all objectives. The marker continues to use the median of assessed stages; the completion count is independent of that median.


Progress markers account for both the segment gaps and the native slider thumb width so each of the five stage positions is centred on its coloured segment. Selecting a stage changes the objective form draft; **Save objective** persists the corresponding `fvsd_objectiveprogress` choice value, then refreshes the goal rollup.


Collapsing a goal's objective list also resets every objective in that goal to its compact view. Reopening the list shows all child details collapsed; other goals retain their own disclosure state.


IPP Section **Module Grouping** (`fvsd_modulegrouping`, local choice) drives presentation groups in the top module selector and Manage modules. The top selector shows group buttons followed by modules in the active group; group selection opens its first module, and opening a module selects its group. Group order follows the earliest section Sort Order within each group; child sections use that same order. Sort Order supports hierarchical numeric segments such as `01-01`, `01-02`, `02-01`, so item numbering can restart for each module group. Choice values and group/module names do not override it; names only break ties for equal or missing order. Legacy numeric values remain supported. The API retains the original value as `sortOrderKey`. Unassigned definitions remain under Ungrouped. Signatures remains part of Student Details navigation and retains its independent module setting. This presentation grouping is separate from the curriculum grouping used by existing availability rules. **Can Be Inline** (`fvsd_canbeinline`, Yes/No) is loaded as `canBeInline`, defaulting false, and passed through plan metadata for future Builder use. It does not yet change composition, exports or screen layout.

IPP Section **Can Have Goals** (`fvsd_canhavegoals`, Yes/No) filters Goal form Section choices on the server. New assignments must be goal-eligible and available or already selected in this plan. False/null flags do not appear in new choices. Existing goal section references that later lose eligibility can be retained or cleared so unrelated goal edits do not silently erase data. Definitions and assignments remain managed in Dataverse; Nexus does not rewrite group placement.


The Knowledge reference schema now treats **Knowledge**, **Understanding**, and **Skills and procedures** as three linked rich-text fields on one record: `fvsd_knowledge`, `fvsd_understanding`, and `fvsd_skillsandprocedures`. The former Category and Description columns are no longer queried for Knowledge. One checkbox selects the entire record, saving one record ID per combined item in the existing pipe-separated objective field. The picker, goal reference preview, and expanded objective output present each item as three side-by-side panels, stacking on narrow containers. Rich-text paragraphs, emphasis, and lists are reconstructed as React elements with source attributes/styles/embedded content discarded. Deleted old records remain unavailable references until explicitly removed or replaced; they are not automatically mapped to new records.


The Goal form places Section before Learning outcomes. A section linked to a curriculum automatically selects and locks that curriculum in the learning outcome picker; sections without a curriculum leave the choice available. Grade remains adjustable. Changing sections resets picker filters while retaining already assigned outcomes for explicit review/removal.


Goal cards use the label Learning Outcomes (singular for a count of one). Outcome titles on the card and Goal form are prefixed with the curriculum grade, resolved through Guiding Question to Organizing Idea, for example **Grade 1: Children explore…**. Kindergarten uses its configured grade label. Missing grade metadata leaves the title unprefixed rather than substituting the student grade.


The Goal form includes **Review with Copilot** writing support for both the Long-term goal and Parent or Guardian responsibilities or actions. A local prompt uses the current unsaved statements, selected section, goal date and grade-labelled Learning Outcomes. It asks for supportive, strengths-based alternatives without inventing evidence or numerical targets. Cross-grade outcomes are expected and accepted; detailed baselines and measures can live in linked Objectives. The enrolled student grade is omitted from the review prompt, and the helper requests concise statements without bracketed placeholders or a mandatory missing-information checklist. The prompt can be inspected before copying. The **Copy prompt and open Copilot** action copies it and opens school Copilot Chat in a separate tab. A separate **Copy prompt** button supports an already open chat. Numbered steps explain clicking the Copilot message box, Ctrl + V, and Send; the school Chat link only opens Chat. Teachers bring their chosen wording back and Save goal. Draft text never appears in the destination URL, and this helper makes no model/API request or automatic Dataverse write. It does not add app record IDs or plan names; names or other information already typed into the draft remain in the source prompt. Clipboard/popup failures offer a prompt selected automatically for Ctrl + C and a manual school Copilot link. A changed draft requires a fresh copy.


Conditions and Coding now uses the same screen hierarchy as Goals and Objectives: a dark blue Primary SPED coding card, always-visible accommodations at the parent level, and a full-width list of pale teal additional coding cards. The additional list starts collapsed; each coding card offers View details / Hide details for conditions and its existing simple Goals text. Summary counts indicate recorded conditions and goals. Hiding the additional list resets all child detail disclosures; the primary disclosure is independent. Body text and labels use the Goals and Objectives 13px scale, with 17px parent and 14px child headings. Category summaries include the code number when available. Disclosure state is scoped to the student and plan and never writes data. The existing editor and highest-additional removal rule remain unchanged. Current print styling includes all disclosures; document/export layout consolidation remains a separate Builder task.


Screener Results uses compact app-style assessment cards. Each Fall/Winter/Spring tile shows its assessed date in the period heading and a two-row, three-column table for raw score, standard score and descriptive term. Measures are configured per assessment so future formats can differ. TOWRE Real Word and Non Word subscores appear side by side beneath their parent assessment and can be collapsed. Missing periods are distinguished from missing score values; recorded exemptions show the exemption and reason. Cards follow recorded assessments and supported entry availability, with PNSA included for Kindergarten through Grade 6. This does not define the future student testing schedule or connect CTOPP, LeNS or TOSWRF results. All result queries filter active records to the student and the exact school year read from the selected IPP. The redundant year/context and future-form explanatory lines are omitted. All cards remain within the existing bounded module scroll area.

**Add assessment** opens the shared Class Assignments assessment editor in the IPP workspace, with TOSREC selected and the current student/class snapshot supplied by the authorized server response. It reuses the existing reference-score queries, create endpoint, duplicate protection and discard handling. Successful saves refresh Screener Results in place. Entry availability preserves the current school year and the existing TOSREC grade/section rules; missing required student/class metadata produces a reason on the disabled entry button. This adds no new assessment write route and does not infer authority from an IPP display label. The shared editor retains its existing Class Assignments behaviour when no initial assessment type is supplied. Current print styling includes all subscore content; final document-layout consolidation remains with the Builder work.


### Strengths activity cards

Strengths reads IPP Activities scoped to the authorized student plan (`Regarding` equals the selected IPP and `Subject` equals `Strengths`), ordered by actual start then creation date. Three-column cards reflow to two and one columns based on available panel width. Cards show comments, date added, author/creation date, activity status and Include in export, with View and Edit actions. View reveals the full comment when its card preview is clipped. Excluded activities remain visible to staff with a clear export marker.

The form keeps Section fixed to Strengths, supports plain-text Comments (the verified Dataverse 4,000-character limit), Date added and the required Include in export choice. Additional Parameters, completion date, state and writing attachments remain outside this Strengths form, matching their visibility in the supplied Power App. Existing formatted comments are converted to readable plain text in the form. Only Open and Scheduled activities can be updated; completed/canceled activities and previous-year plans can be viewed. Writes recheck student/plan access, current year, selected Strengths module and activity ownership; updates require the current activity ETag and preserve hidden activity fields. A changed draft prompts before discarding it.

Strengths uses the same copy-and-open school Copilot workflow as Goals. Its separate prompt reviews the current unsaved comment, preserves teacher observations and asks for supportive wording without invented abilities, evidence, diagnoses or grade comparisons. Teachers paste their chosen wording into Comments and explicitly save. The helper adds no record identifiers and makes no model API call or automatic Dataverse write. Final document compilation and layout remain separate Builder work; this card/form change does not regenerate saved section HTML or establish PDF export behaviour.


### Teacher comments and next steps cards

Teacher comments retain their existing section grouping and data/edit/delete routes. The screen uses a dark section header, teal card headers with comment dates, and a responsive three-column grid that reflows to two or one columns with the available panel width. Comments, next steps and additional observations use the same 13px reading text and labels as Strengths; author and export inclusion remain visible. View details expands the full comment and observations in place, while Edit opens the existing form. Detail expansion resets when the plan changes. The comment count and standard body padding stay fixed; a nested scroll area holds the grouped cards so the scrollbar and final card stay inside the body frame. The form adopts the same 13px labels, 14px regular-weight fields and sentence-case field headings. This is a presentation change; save behaviour and compiled-document generation are unchanged.


### Oral reading fluency cards

ORF uses compact date-headed cards with a three-column, two-row measures table for Reading level, Words per minute and WPM change. Cards reflow from three columns to two and one according to available body width. The existing newest-first order, comparison against the previous strictly earlier-dated result, change arrows, first-result label and reading-level-change notice are retained. Each card shows its comparison date and opens the existing Edit form. The form uses 13px labels, 14px regular-weight fields and sentence-case headings. The result count stays fixed above a nested scroll area, preserving standard body padding even with many records. Assessment reads, save/delete rules and document compilation are unchanged.


### Word Study cards

Word Study follows the ORF card standard: a blue start-date header, two-column starting/finishing stage and skill details, and an end-date/Edit footer. Stage references and expected grade ranges remain visible with readable type. Missing finishing stages or end dates show Not recorded without implying completion. Cards reflow from three columns to two and one based on available panel width, and their nested scroll area preserves the standard body padding. The form uses matching 13px labels, 14px regular-weight fields and sentence-case headings. Existing record ordering, stage catalogue, optional completion rules and save/delete behaviour are retained.


### Writing Snapshot activity cards

Writing Snapshot follows the Strengths card standard with three columns that reflow to two and one, blue snapshot/date headers, evidence-of-development text, export inclusion, author/creation details and View/Edit actions. Its existing IPP Activities connection (`Regarding` equals the selected plan, `Subject` equals `Writing Snapshot`) and upload/download routes are retained. Image thumbnails stay within their cards; View opens the complete evidence and larger sample in a bounded read-only dialog, and file downloads remain available. A nested scroll area preserves the standard body padding and keeps the snapshot count fixed.

The existing edit form adopts 13px labels, 14px regular-weight fields and sentence-case headings. It retains evidence date, export inclusion, evidence text, file/image uploads and replacement behaviour. The shared Copilot helper uses only the teacher's current evidence comment; neither sample files/images nor record metadata are added to its prompt. The prompt asks for clearer observation-based language without inventing attainment or rewriting the student's own work. The teacher reviews and pastes chosen wording, then explicitly saves. This does not change saved section HTML or establish final PDF rendering.

Compose Plan also provides a W-document icon on Writing Snapshot: it moves only snapshots containing Word documents to final Attachments and keeps the other snapshots in place, with explicit status notes for missing/unreadable samples. It is mutually exclusive with the move-all arrow and resets on close. Word originals must be attached separately on export; the entry form explains this beneath the upload fields.

Only snapshots marked Include in export appear in the PDF, in any placement mode. Unchecked snapshots are omitted before files are loaded, attachment numbers assigned or page breaks added. Snapshots with attached files/images each start a fresh page, whether inline or moved to final Attachments. These sample boundaries are mandatory even in Compressed or when the module page-break control is off. Comment-only snapshots without a sample continue to flow normally.

### Intervention Focus cards

Intervention Focus follows the same three-column card grid as Strengths, reflowing to two and one columns with available panel width. Blue headers show the intervention type; cards retain the interventionist, start and withdrawal dates, withdrawal reason and a five-line preview of additional information. View details reveals the full information and school, grade, curriculum, course and distinct teacher context. The count stays above a nested scroll area within the standard body padding. Edit opens the existing form, now with matching 13px labels, 14px regular-weight fields and sentence-case headings. Add intervention, data ordering and all existing save/delete and class-context rules are unchanged. Document compilation remains separate Builder work.


Returning to Class Assignment from an IPP preserves the original class workspace and its filter/student selection. The shell hides that mounted workspace while the IPP is open, with a scoped key that resets it when role, effective user or current school year changes. This prevents the IPP navigation from recreating blank Class Assignment filters. No browser persistence or Dataverse writes are involved. The web production build and all 36 existing frontend tests passed; authenticated browser navigation remains for user review.

### Goals and Objectives in Compose Plan

The PDF builder now includes the selected Goals and Objectives module using its existing authorised data reader. Blue goal and teal objective headers carry dates and matching five-stage progress indicators. Goals retain the long-term statement, Section and completed-objective count; objectives retain their short-term statement. Goal Details (eye) defaults on for Parent or Guardian responsibilities and Learning Outcomes. Objective Details (list) and Curriculum Details (book) each default off and independently show strategies/assessment procedures and linked Knowledge, Understanding and Skills & Procedures in three columns. Grade labels, saved ordering, unavailable items and unknown progress are preserved. All switches are temporary and reset on close. Full/Compressed profiles and the existing module page-break setting apply; long statements and curriculum text continue naturally over pages. The operational editing forms are unchanged.

Goal Title and Objective Title are now available on create/edit dialogs and used as the primary headings on module cards and PDF output. Existing untitled records retain an ordinal fallback. Title edits preserve internal record identities and sorting; field lengths follow Dataverse metadata. The curriculum PDF panel uses the assigned Knowledge table's rich-text values directly, with independent three-column flow, compact lists and the same gold header icons as the module grid, removing the gaps caused by matching paragraph rows.

### Strengths in Compose Plan

Strengths now prints its included activity entries with Identified Strengths, optional Areas for Improvement and an author/evidence-date footer, using the shared print styling. The eye Details control defaults on and hides only Areas for Improvement when off. Only activities marked Include in export appear; newest-created entries print first. Rich text continues naturally across pages, and normal Full/Compressed and module page-break choices apply. Final Attachments follow Strengths. Areas for Improvement is read from the existing Activity Additional Parameters field; operational forms and save behaviour remain unchanged. Curriculum learning objectives remain pending Executive direction.

### Comments and Next Steps in Compose Plan

Comments use the Strengths print styling, with author/date footers and an eye Details switch for Additional Observations, default on. The reflow icon defaults off: section-assigned entries print as `Empower Reading: Comment 1`, for example, in the main Comments block. Turn it on to place those comments directly after their matching module, headed `Comment 1`, without a comment page split. Details applies in either location. Numbering is stable within each section, newest-created first; only entries marked Include in export print. If the assigned module is not printed, its comments remain in the main block.

Unassigned entries print as `General Comments: Comment 1` and remain in the main block in either mode. General Comments is also available in the entry form without selecting a section. Inline placement preserves the parent module's landscape/portrait layout. The Comments module has no page-break button: its collected block, including any General Comments left after inline placement, always starts on a new page in Full and Compressed layouts, regardless of recalled break preferences. Module ordering and grouping follow the configured IPP Sections (Complexity `05-01`, then Commentary `06-01`). All composer choices reset on close. Writing Snapshots moved to final Attachments always follow every other comment and the other printed modules. These changes apply to the Builder preview; finished export finalisation remains pending.

### Document Management

Document Management replaces the Exported Plans toolbar action and gallery heading. It lists the current IPP's standard Dataverse Note (`annotation`) attachments, including composed PDFs and manually uploaded documents. Upload document accepts one non-empty PDF, Word, Excel, PowerPoint, text, OpenDocument or supported image file up to 20 MB, subject to Dataverse attachment limits. The form provides a required title, optional description and Attach file control, preserves the original filename, and creates a Note linked only to the authorized Student IPP. Upload retries reuse the Note identity and do not overwrite existing attachments. There is no Power Automate or Copilot request.

PDFs retain their preview, download and existing Get Signatures flow. Other file types show document details and Download document; they are served as attachments, never relabelled as PDFs or displayed as active web content. Upload success uses a dismissible five-second banner over the gallery header. Upload errors remain in the form for correction or retry. Cancel warns before discarding a selected file or entered details.

The gallery filters All Documents, Composed Plans, Uploaded Documents and Signed Plans. All unmarked Notes default to Composed Plans, including documents written by the existing system. New composed PDFs remain unmarked. Uploads append a versioned classification marker to `notetext` in the same create request; Nexus removes valid metadata from the displayed description and returns `documentKind` separately. This classification does not establish that a document is signed or change permissions. No custom Note fields or inactive-state writes are used, and no existing Notes are rewritten. All attachment types remain in the gallery after reload.

The marker occupies its own final line, for example `[[FVSD-NEXUS-DOCUMENT:{"v":1,"kind":"uploaded"}]]`. A completed DocuSign PDF writer can use `kind: "signed"`, with optional `envelopeId` and `sourceDocumentId` GUIDs. The signed-return writer still needs to append that marker at the point it saves its Note; the gallery does not infer signature status from filenames or historical descriptions. Legacy signed files without markers consequently remain in Composed Plans. Malformed, unsupported-version or embedded marker-like text is preserved as ordinary description text. The marker can remain visible in raw Notes outside Nexus.

### IPP External Team Members

External Team Members appears within Student Details, between the student information and Signatures, without adding a selectable module. Cards show each member's name, External User Role and email in three columns, reflowing to two and one as the available panel width narrows. Roles use sentence case and dark text against the pale card header. Manage external team opens a modal with Add, Edit and Remove controls; there are no order or Added Order fields. Add/Edit opens a second modal above the manager and warns before discarding changed inputs. Previous-year teams remain visible and read-only.

Student Details, External Team Members and the displayed Signatures share one bounded scroll area beneath the plan navigation. Each block keeps its natural content height; longer team lists do not shrink Signatures to the viewport space left over. The main team/signature lists have no nested vertical scrollers. The separate signature manager retains its own full-height editing layout.

On current-year plans, Add as signatory is available only in the Edit/View dialog for an existing team member. It is absent from the cards and the Add member form. Cards provide View, while the manager provides Edit/Remove for current-year members. The action opens the existing Add Signature dialog with Signatory Name and Signatory Email populated from the displayed contact fields. The team member dialog and any unsaved edits remain underneath the signature form. The signatory role defaults to Specialist for this external-team action. The action refreshes the current signature list and sets Signatory Order to its maximum existing order plus one, or one for an empty list. Other signature choices retain their usual defaults for the user to review. This starts a new signature draft; it does not create a signature or send a DocuSign request until the user completes the existing actions. Closing the signature form or switching plans clears the contact prefill, and editing an existing signature retains its saved fields.

Records use the published `fvsd_studentippexternalteammember` table, scoped by its `fvsd_studentipp` lookup. The optional `fvsd_externaluser` lookup points to User Roles. Its choices include active User Roles with `fvsd_externalteammember = true` across all school assignments. A linked user's name/email come from the related System User, while `fvsd_powerappssignin` supplies the UPN for naming. An existing linked selection can be retained after it becomes unavailable for new selection. Without a linked user, Full Name and Email Address are required. External User Role is required in both modes and uses the table's published choice metadata.

The internal name is `<IPP name>|<UPN>` for linked users or `<IPP name>|<lowercase email>` for manual contacts, regenerated on each save. Linked contacts clear the manual name/email fields; switching back to manual clears the user lookup. Updates/removals require the matching record ETag and selected IPP ownership. Remove inactivates the record instead of deleting it. Adding a team member records their involvement and does not change User Role assignments, application permissions or signature routing. No PDF/module output is added by this panel.

Compose Plan prints the saved Module Grouping names, such as Literacy, Numeracy and Progress, as larger teal headings above the blue module titles. Each named group starts a fresh page in Full and Compressed; Student Overview has no extra group heading. A gap separates the group banner and its first module, and each module description has a line of space before its details. Existing landscape pages and mandatory Writing Snapshot sample boundaries are retained. The footer omits the preview prefix and uses Last Composed with the Alberta local clock and requested ABT label.

When module pagination is off or suppressed by Compressed, two lines of space separate the flowing module blocks. Mandatory group, landscape and sample page starts still apply.

PDFs use 10mm margins on all sides. Compose Plan adds a clickable Contents section after Student Details and any signature continuation pages, grouped by Module Grouping then Module Name, with automatically resolved page numbers and matching PDF bookmarks. Only printed blocks are listed; fully inline comments stay with their parent modules, and moved Writing Snapshots appear under Attachments. The PDF Subject contains the student name, IEP and local ABT composition date/time. Keywords contain the Print-enabled module names, including relocated content, and refresh with the composition choices.

Under Additional Controls, School year filter has two month handles from September to June. Move the left handle to choose the first month and the right handle to choose the last month; ticks show each intervening month. The full IPP school year is selected initially. The PDF updates after dragging settles, and Contents shows the selected reporting period. ORF uses Assessment Date, Writing Snapshot uses Evidence Date, Strengths uses Date Added and Teacher Comments uses Date of Comment. Word Study includes any term overlapping the chosen period, including ongoing records with no end date. Undated entries are omitted. The filter applies equally to inline comments and final writing Attachments, affects no other modules or saved records, and resets when Compose Plan closes.

The month control is titled Filter Between Months. Additional Controls has a fixed footer matching PDF Preview, with Recall Preferences then Save Preferences aligned right (Save at the right edge). Save Preferences stores the current module-card choices in the signed-in user's User Role configuration. Recall Preferences explicitly applies saved choices to matching modules on the current IPP and refreshes the preview. Closing the composer or changing students still resets the draft; preferences are never applied automatically. Layout and month filters remain session choices.

PDF Preview has Save to Plan beside Refresh preview. It attaches the exact displayed PDF as a standard Note on the current IPP, available from Document Management. The title is `Student Name - IEP (December 11, 2026)` and the filename adds `.pdf`, using the Alberta composition date. The description records Requested By with the real signed-in user's full name, the local composition date/time and the same module keywords as the PDF properties. Save is unavailable until the latest preview, including pending month filtering, is ready. Controls are temporarily disabled while attaching it. Save to Plan and preference actions report through one standard Notice banner overlaid on the Compose Plan hero: green success, blue information or red error. It dismisses after five seconds or immediately with its close button, without moving panels or adding a notification scrollbar. Panel footers contain only their action buttons. A saved composition cannot be saved twice from the same preview; refresh or change options to compose a new document. Interrupted retries reuse the same Note ID. Expired previews and changed plans require a refresh before saving.

A compact read-only Button Key follows Filter Between Months in the same scroll area, above the fixed footer. It shows only module-card controls: Print, Page break, Module/Objective/Curriculum details, inline comments and both Writing Snapshot placement controls. Its 26px glass icon samples, short descriptions and tight rows reduce scrolling. Green/on, red/off and unavailable appearances are explained. Samples are presentation spans without button roles, focus stops or action handlers; the key cannot change composition settings.
