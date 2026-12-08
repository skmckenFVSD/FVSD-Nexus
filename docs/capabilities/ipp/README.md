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
updated: 2026-12-07
related: ["[[capabilities/profiles/README]]", "[[architecture/data-and-integrations]]", "[[decisions/adr/0006-modular-annual-student-plans]]", "[[architecture/document-generation]]", "[[delivery/roadmap]]", "[[capabilities/pasi-connector/README]]", "[[capabilities/interventions/README]]", "[[user-guide/05-iep-ipp]]"]
---

# 🎓 Individual Education and Individual Program Plans

[🏠 Home](../../README.md) › [🧩 Capabilities](../README.md) › Individual Education and Individual Program Plans

**Status:** 🔵 Approved for implementation; Class Assignment plan history, annual-plan creation, and governed module composition are implemented as the first operational slice

The IEP/IPP capability will replace the current third-party user experience while retaining Dataverse as the FVSD operational truth store. IEP and IPP use the same underlying plan workflow. The displayed classification is expected to depend on the plan's selected modules and goals: a curriculum-only plan can be identified as an IEP, while a plan containing broader program modules can be identified as an IPP. The final classification rule remains to be confirmed before it becomes an enforced business rule.

## 🎓 Dashboard text conventions

Student Plan actions use the shared Button component throughout module management, section editors, signature management, and edit dialogs. Standard small actions use 14px control text, 16px icons, 8px corners, and a 36px minimum height on desktop; touch controls have a 44px minimum target and the touch control-text token. Save/add actions use the primary variant, edit/cancel actions the secondary variant, and delete/remove actions the danger-soft variant. Legacy feature styles do not override shared controls. The document gallery retains its selectable-card presentation, and document download links use the shared action styling.

The plan toolbar and module navigation also use shared small buttons. **Preview document** sits between **Manage modules** and **Exported documents** and opens the bounded document rail in preview mode. The authorized preview transport is wired, but PDF rendering and full module composition remain unavailable until the confirmed PDFsharp/MigraDoc renderer is connected with the commercial licence. Preview does not create an export record or replace the export history.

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

Screener Results uses larger 14px assessment names, 12px indented TOWRE subscore labels, and clearer score, term, and date typography. The Fall/Winter/Spring comparison table retains its existing data and governed result colours, with increased cell spacing for readability.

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


IPP Section **Module Grouping** (`fvsd_modulegrouping`, local choice) drives presentation groups in the top module selector and Manage modules. The top selector shows group buttons followed by modules in the active group; group selection opens its first module, and opening a module selects its group. Group order follows choice values and children retain the existing Sort Order. Unassigned definitions remain under Ungrouped. Signatures remains part of Student Details navigation and retains its independent module setting. This presentation grouping is separate from the curriculum grouping used by existing availability rules.

IPP Section **Can Have Goals** (`fvsd_canhavegoals`, Yes/No) filters Goal form Section choices on the server. New assignments must be goal-eligible and available or already selected in this plan. False/null flags do not appear in new choices. Existing goal section references that later lose eligibility can be retained or cleared so unrelated goal edits do not silently erase data. Definitions and assignments remain managed in Dataverse; Nexus does not rewrite group placement.


The Knowledge reference schema now treats **Knowledge**, **Understanding**, and **Skills and procedures** as three linked rich-text fields on one record: `fvsd_knowledge`, `fvsd_understanding`, and `fvsd_skillsandprocedures`. The former Category and Description columns are no longer queried for Knowledge. One checkbox selects the entire record, saving one record ID per combined item in the existing pipe-separated objective field. The picker, goal reference preview, and expanded objective output present each item as three side-by-side panels, stacking on narrow containers. Rich-text paragraphs, emphasis, and lists are reconstructed as React elements with source attributes/styles/embedded content discarded. Deleted old records remain unavailable references until explicitly removed or replaced; they are not automatically mapped to new records.


The Goal form places Section before Learning outcomes. A section linked to a curriculum automatically selects and locks that curriculum in the learning outcome picker; sections without a curriculum leave the choice available. Grade remains adjustable. Changing sections resets picker filters while retaining already assigned outcomes for explicit review/removal.


Goal cards use the label Learning Outcomes (singular for a count of one). Outcome titles on the card and Goal form are prefixed with the curriculum grade, resolved through Guiding Question to Organizing Idea, for example **Grade 1: Children explore…**. Kindergarten uses its configured grade label. Missing grade metadata leaves the title unprefixed rather than substituting the student grade.


The Goal form includes **Review with Copilot** writing support for both the Long-term goal and Parent or Guardian responsibilities or actions. A local prompt uses the current unsaved statements, selected section, goal date and grade-labelled Learning Outcomes. It asks for supportive, strengths-based alternatives without inventing evidence or numerical targets. Cross-grade outcomes are expected and accepted; detailed baselines and measures can live in linked Objectives. The enrolled student grade is omitted from the review prompt, and the helper requests concise statements without bracketed placeholders or a mandatory missing-information checklist. The prompt can be inspected before copying. The **Copy prompt and open Copilot** action copies it and opens school Copilot Chat in a separate tab. A separate **Copy prompt** button supports an already open chat. Numbered steps explain clicking the Copilot message box, Ctrl + V, and Send; the school Chat link only opens Chat. Teachers bring their chosen wording back and Save goal. Draft text never appears in the destination URL, and this helper makes no model/API request or automatic Dataverse write. It does not add app record IDs or plan names; names or other information already typed into the draft remain in the source prompt. Clipboard/popup failures offer a prompt selected automatically for Ctrl + C and a manual school Copilot link. A changed draft requires a fresh copy.
