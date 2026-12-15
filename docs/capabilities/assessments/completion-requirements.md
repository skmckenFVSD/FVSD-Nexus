---
title: Assessment completion requirements
description: Review contract for curriculum, assessment eligibility and required completion windows.
type: capability
status: draft
icon: 📋
area: capabilities
audience: [developers, school-administration]
tags: [nexus, nexus/assessments]
owner: Scott McKenzie
updated: 2026-12-15
---

# 📋 Assessment completion requirements

Student Screeners needs curriculum and assessment selection together with explicit grade, course and assessment-window requirements. A form being available for a student does not establish that the assessment is required.

## 📋 Current implementation inventory

- The dashboard reads effective Testing Matrix rules for the authenticated school year and permitted schools. The selector includes configured assessment groups that have at least one required period, using the published result-reader catalog.
- Required flags and grade choices replace the dashboard's old TOSREC Grade 2–10/course exceptions. Student Detail and matrix grade choices were verified to share values 0–14. Missing grades are excluded with a warning, rather than treated as required for all students.
- Completion uses an active saved assessment for the student, school year and period. Saved exemptions count as completed; duplicate records do not count more than once. The teacher who saved an assessment does not change whether it counts for the student's current roster.
- All supported type readers use their own allowlisted entity sets and the same period-based completion mechanism. The owner confirmed ADLOF is completed within a period. NLM is not running in 2026 / 2027 and currently has no matrix row, so it does not appear in the selector.
- Literacy and Numeracy use their corresponding assessment catalogs. The owner confirmed Foundations includes every configured Literacy and Numeracy assessment, including CTOPP. Review opens the selected assessment's curriculum history even for a Foundations assignment.
- All ten assessment history readers are connected. Their focus-area routing and displayed measures are documented in [Assessment history display rules](history-display-rules.md). These display rules are not completion requirements.
- The form selector contains grade-dependent availability rules. They must not be copied into completion denominators without confirming required assessments.
- Class Assignment status badges still contain older simulated non-TOSREC completions in `StudentAssessmentStatus.cs`. Replace those with real assessment reads and the same approved requirements used by the dashboard during this extension.

## 📋 Required source matrix

The project owner selected a new Dataverse requirements matrix with dates and school-year context on December 15, 2026. Existing formulas will supply the initial rows; runtime completion should read the maintained matrix.

Each rule needs the following information:

| Attribute | What must be established |
|---|---|
| Curriculum | The actual curriculum, such as English Language Arts and Literature or Mathematics. Literacy/Numeracy/Foundations remain separate section-group scope. |
| Assessment | A known assessment type and its published result table. |
| Grade | Applicable grade or grade range, including Kindergarten where relevant. |
| Course or section exceptions | Any requirement that depends on a course or section-group assignment. |
| Required window | Fall, Winter, Spring, months, forms or another explicitly defined schedule. |
| Requirement | Required, optional or not applicable for that student and window. |
| Completion evidence | Whether one saved record suffices or particular months/forms/components must be present. |
| Exemption | Whether an exempt record fulfils the requirement, and any exceptions. |
| Conditional rules | Requirements triggered by another score, result or student circumstance, if any. |
| Effective school year | Whether the rule varies by school year. |

ADLOF history displays a month, but its required completion is period-based, as confirmed by the owner. NLM form-count requirements are not introduced while it is not scheduled.

## 🧩 Integration contract

Section Group establishes the dashboard's curriculum scope alongside the permitted school, course and teacher filters. Assessment Type is populated from the effective matrix: Literacy/Numeracy use their corresponding configured assessments, and Foundations includes both curricula. Available assessments and the completion denominator are resolved by the same backend rules source.

Only students required to complete the selected assessment in the selected window enter its expected count. Optional and not-applicable students must not appear as missing. A type with requirements not yet configured must be labelled as such rather than showing an assumed completion percentage.

The approved rules must also drive Class Assignment completion badges. Result queries remain student/year scoped, paginated, and authorized through existing school and teacher boundaries. The selected assessment must be carried through summary labels, period cards, recommendations and the Copilot context. A curriculum change must clear an incompatible assessment selection.

The matrix configuration exists in Dataverse and is connected through a scoped read endpoint and the dashboard reader. Class Assignment completion indicators retain their separate migration task.

## 🗄️ Published Assessment Testing Matrix

The project owner created **Assessment Testing Matrix** (`fvsd_assessmenttestingmatrix`), entity set `fvsd_assessmenttestingmatrixes`, primary ID `fvsd_assessmenttestingmatrixid`. This replaces the earlier Assessment Requirement proposal. The published design has one annual assessment rule per school scope, with separate requirements for all three periods.

| Column | Logical name | Published type |
|---|---|---|
| Name | `fvsd_name` | Primary text |
| School Year | `fvsd_schoolyear` | Lookup to `fvsd_schoolyear` |
| Assessment Type | `fvsd_assessmenttype` | Lookup to `fvsd_assessmenttypedetail` |
| School Specific | `fvsd_schoolspecific` | Optional lookup to `businessunit` |
| Fall Required | `fvsd_fallrequired` | Yes/No |
| Fall Required Grades | `fvsd_fallrequiredgrades` | Multi-select `fvsd_gradechoice` |
| Fall Complete By Date | `fvsd_fallcompletebydate` | Date Only |
| Winter Required | `fvsd_winterrequired` | Yes/No |
| Winter Required Grades | `fvsd_winterrequiredgrades` | Multi-select `fvsd_gradechoice` |
| Winter Complete By Date | `fvsd_wintercompletebydate` | Date Only |
| Spring Required | `fvsd_springrequired` | Yes/No |
| Spring Required Grades | `fvsd_springrequiredgrades` | Multi-select `fvsd_gradechoice` |
| Spring Complete By Date | `fvsd_springcompletebydate` | Date Only |

All three deadlines now have Date Only behaviour, verified after the project owner corrected and republished Spring on December 15. Read dates as calendar values without UTC/local conversion. The grade choice includes Kindergarten (0), Grades 1–12, Collegiate (13) and Graduated (14); preserve the actual selected values.

Curriculum comes from the Assessment Type Detail row's existing `fvsd_curriculum` lookup. Resolve the assessment key from its `fvsd_assessmentgroup`, because the detail table contains component rows as well as parent-name rows. This supports a component such as Core Language Score resolving to CELF-P rather than a separate assessment. Unknown result adapters are explicitly labelled `resultReaderAvailable=false`.

The owner confirmed that blank School Specific applies division-wide. A matching school-specific row replaces the entire division row for the same assessment group and school year, including periods explicitly set to Required = No. Multiple rows at the same specificity are rejected as conflicting configuration. A missing rule does not imply that all students require an assessment. Required = Yes with no selected grades is also rejected rather than treating blank grades as all grades.

The table currently has no course-exception, monthly-count or required-form columns. Their treatment must be settled as the matrix is applied to completion; do not silently carry earlier formula assumptions into its grade lists.

## 🔌 Read connection

`GET /api/assessments/testing-matrix/{schoolId}` returns effective annual rules, curriculum identifiers, assessment keys and typed period/grade/deadline data. The endpoint uses the authenticated session's school year; the client cannot substitute another year. It authorizes the selected school before querying the matrix, includes only active matrix/year/assessment rows, and follows all Dataverse pages. It uses the existing delegated Dataverse connection and returns no student records.

`AssessmentTestingMatrix.cs` implements the reader and resolver. Synthetic tests cover scope denial before matrix reads, complete pagination, whole-row school overrides, duplicate rules, required-but-empty or invalid grade lists, Kindergarten and high-grade values, component/group resolution, unknown readers and calendar-date preservation. A read-only live query verified the expanded relationships and school/year filter against seven applicable configuration rows. No Dataverse schema or record writes were performed by Codex.

Student Screeners now exposes the effective matrix through an Info button and Testing schedule modal. It reads only on opening for a selected school, shows all curricula and three periods for the session school year, and preserves Date Only deadlines without local-day shifts. Empty schedules, access/configuration errors and retry are explicit. The schedule remains available when contextual help is hidden. Dashboard group/course/teacher/period filters do not narrow it.

The dashboard now consumes this source through `ScreenersMatrixDashboard.cs`. Group discovery retains all authorized groups while course/teacher options narrow within the selected group. Switching Literacy, Numeracy or Foundations reconciles the assessment choice rather than submitting an incompatible TOSREC-only request. The response includes configured assessment choices, explicit requirement state, window status and applicable deadline metadata. Missing or conflicting matrix configuration never falls back to the old eligibility formulas. Upcoming windows do not issue missing-student alerts. Individual teachers receive individual progress language, including a distinct zero-roster state. Copilot recomputes the selected assessment from the same governed endpoint and identifies upcoming periods as not started.

Read-only live verification found eight active 2026 / 2027 rows: TOSREC, two school-specific TOSWRF rules, TOWRE, WRAT-5, PNSA, CTOPP and LeNS. ADLOF has no active row yet; its reader becomes selectable once requirements are published. No requirement rows were created or changed by Codex. Class Assignment status badges still need their separate migration from the older rules. Testing Matrix dates do not alter the approved assessment edit/delete governance.
