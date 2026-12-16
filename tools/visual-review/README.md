# Visual layout review

This developer test runner launches an isolated headless Chromium browser and captures the real Nexus UI at exact CSS viewport dimensions. It is independent of the interactive desktop/browser-control plugin. It never opens the user's browser profile or reads its cookies.

## Run

Requires Node 22.6 or later, the web project's dependencies and a running local Vite server at `http://127.0.0.1:5173`. The API is not needed: all API calls are intercepted using the synthetic fixtures before navigation. Unknown APIs, write requests and external HTTP origins fail closed.

```powershell
npm ci --prefix tools/visual-review
npm run capture --prefix tools/visual-review
```

Microsoft Edge must already be installed; it is used headlessly by default. To use an installed Chrome instead, set `$env:NEXUS_VISUAL_BROWSER = 'chrome'`. `NEXUS_VISUAL_URL` may point to another localhost development port; non-local origins are rejected. No browser installer or existing user session is invoked. Node 22 requires the script's `--experimental-strip-types` flag to read the shared TypeScript viewport presets.

## Captures

- Repository-root `Chromebook/`: 1024 × 768, plus 1024 × 640 with mouse/keyboard input.
- Repository-root `Tablet/`: 1024 × 768 and 1194 × 834 with touch capability enabled. This remains Chromium, not iPadOS/Safari.
- Filenames: `<screen>__<role>__<state>__<width>x<height>.png`.
- `captures.json`: viewport, timestamp, browser, fixture source and layout measurements/checks.
- `index.md`: screen/state descriptions and image links.

Only the viewport is captured (`fullPage: false`, device scale 1). Images are not resized or stitched. They show the real current components and stylesheet against clearly synthetic names, IDs and rosters. These are layout and interaction checks, not authentication, authorization, RLS or live-Dataverse tests.

The initial scenarios cover Class Assignments: no school selected, school selected, teacher sections with filters open/closed, a selected teacher's student roster with filters open/closed, and the roster scrolled to the end. Assertions check prompts, disabled/enabled dependent controls, reset visibility, absence of application errors, viewport overflow, header action placement, filter/section heading alignment, scrollbar gutters and end-of-content spacing. The headless default `--hide-scrollbars` flag is excluded so scrollbars remain part of the image evidence.

Inspect every generated image before acceptance. Record the visual review separately from the capture result; a zero exit code alone is not visual sign-off. Future screen refinements should extend the fixture scenarios and add consistently labelled captures in the same two folders. Regenerate at screen-review checkpoints after related refinements or significant layout changes, rather than after every small edit.

## Contextual filter-help check

`npm run check:filter-help --prefix tools/visual-review` checks the filter-panel question-mark button at 1024 × 768 with mouse/keyboard and touch-capable Chromium profiles. It verifies the glass controls, global visibility switch, dedicated guide topic and F1. Context help must be nonmodal, filter-width and opposite its source; filters and forms must remain usable, with focus moving between work and help. It checks persistence into a roster and out of forms, side switching, Escape in help versus the workspace, native modal boundaries, proportional scaling of a synthetic large image, compact text wrapping and the larger User Guide. It uses the same synthetic fixtures and creates no screenshots by default, so small interaction changes do not regenerate the checkpoint image set. Set `NEXUS_HELP_STYLE_PROOF=1` only for an explicit design review; header and floating-panel proofs go to ignored `.azure/` storage.

Set `NEXUS_HELP_POPOVER_FALLBACK=1` to run the same checks with `showPopover` disabled, exercising the fixed-position fallback. This is a feature-fallback test in Chromium, not a Safari compatibility claim.

## Student Screeners landing page

`npm run check:connectivity-history --prefix tools/visual-review` reviews student Connectivity and Program Plan history alongside Assessments at desktop, Chromebook and touch-tablet sizes. It verifies Foundations/Homeroom panel order, exclusion from Literacy/Numeracy, shared plan controls and the Open/return handoff with a locally denied preview, current/previous years, BES display, read-only survey viewing, access denial/retry and contextual help. API tests verify the actual BES mapping and every concern boundary. All browser records are synthetic and every service write is blocked. Set `NEXUS_CONNECTIVITY_HISTORY_PROOF=1` for ignored `.azure/connectivity-history-*.png` proofs.

`npm run check:connectivity --prefix tools/visual-review` checks Student Connectivity at desktop, Chromebook and touch-tablet sizes, plus Teacher and single-school Executive states. It covers menu placement, locked Homeroom, hidden course/assessment controls, Fall/Spring only, School-only sharing with all three retained administration pages, pagination, read-only current/historical surveys, safe response text and scope denial/retry. Every service write is blocked. Set `NEXUS_CONNECTIVITY_PROOF=1` for ignored `.azure/connectivity-*.png` proofs. This uses synthetic records and Chromium simulations, not live wellness responses or real Safari/device acceptance.

`npm run check:copilot-hybrid --prefix tools/visual-review` checks the scoped Copilot Hybrid finish at desktop, Chromebook and touch-tablet sizes, plus reduced motion, disabled WebGL and forced colours. It exercises native keyboard suggestions, empty/busy/send/error states, handoff cancellation and preserved assessment scope. Chat and cancellation POSTs are intercepted and fulfilled locally with synthetic responses; no message or write reaches a service. Other writes, unknown APIs and external origins fail closed. Set `NEXUS_COPILOT_HYBRID_PROOF=1` for ignored `.azure/copilot-hybrid-*.png` proofs. The browser remains Chromium; real Safari/device acceptance is separate.

`npm run check:matrix-dashboard --prefix tools/visual-review` exercises Executive and Teacher views with configured assessment options, Literacy/Numeracy/Foundations switching, all Foundations curricula, changing counts, ADLOF period selection, inactive NLM exclusion, scoped review and explicit individual/empty/unconfigured messages. All service writes are blocked. Set `NEXUS_MATRIX_DASHBOARD_PROOF=1` for ignored `.azure/matrix-dashboard-*.png` proofs. API tests cover each reader, matrix grades and school overrides, duplicate records, year-scoped queries and calendar boundaries.

`npm run check:student-review --prefix tools/visual-review` checks in-place review with Class Assignments already holding a student selection, unique history headings, class-membership authorization/removal failures, nested native assessment forms and help, Escape, a rejected/retried save, refreshed history/dashboard counts and unchanged Screeners filters at desktop, Chromebook and touch-tablet sizes. Two save POSTs are intercepted and fulfilled locally using synthetic data; no service writes are sent. All other writes, unknown APIs and external origins are blocked. Set `NEXUS_STUDENT_REVIEW_PROOF=1` for ignored `.azure/student-screener-review-*.png` proofs.

`npm run check:screener-windows --prefix tools/visual-review` fixes the browser date in Fall, Winter and Spring to check period-card language against the school-year calendar. Future empty windows show Not started without missing labels, selecting one does not open it, and closed windows keep their outstanding counts. Reads use synthetic fixtures; writes and unknown APIs are blocked. Unit tests separately cover Edmonton midnight transitions and the summer gap.

`npm run check:testing-schedule --prefix tools/visual-review` checks the glass Info control and Testing schedule modal with synthetic matrix data at desktop, Chromebook and touch-tablet sizes. It covers calendar dates, grades, all curricula/periods, school changes, no selection, loading, empty schedules, access/configuration errors, retry, scrolling, closing/focus recovery and independence from the contextual-help switch. All writes and unknown APIs fail closed. Set `NEXUS_SCHEDULE_STYLE_PROOF=1` for ignored `.azure/testing-schedule-*.png` proofs.

`npm run check:screeners-landing --prefix tools/visual-review` reviews the actual landing page with synthetic completion data at desktop, Chromebook 1024 × 768 and 1024 × 640, and touch-tablet 1024 × 768 and 1194 × 834. It checks shared button/field sizing, card shapes and shadows, aligned headings, read-only dropdown states, reset visibility, scrolling and bottom padding, period-card/filter synchronization, contextual help and Copilot panel fit. Opening Copilot sends no chat requests; all writes and unknown APIs are blocked. Assessment calculations, data permissions and follow-up actions require their separate functional review.

Set `NEXUS_SCREENERS_CAPTURE=1` at a screen-review checkpoint to write state-labelled images, `screeners-captures.json` and `screeners.md` in `Tablet/` and `Chromebook/`. The existing Class Assignments captures/index remain intact. Desktop proof images go to ignored `.azure/` storage. These captures simulate viewport/input sizes in Chromium and do not establish real iPad/Safari compatibility.

## Assessment history foundation

`npm run check:assessment-history --prefix tools/visual-review` exercises all ten assessment-history types and source-grid focus routing with synthetic scored, exempt and previous-year records at desktop, Chromebook and tablet sizes. It checks shared action sizing, readable labels, preserved descriptive-term colours, month/form context, score labels, current/previous year selection, TOSREC entry points, read-only details for other types, contextual help and returning to the roster. Unknown APIs and all writes fail closed. Set `NEXUS_ASSESSMENT_STYLE_PROOF=1` for ignored `.azure/assessment-history-*.png` review images.

## Shared administration filters

`npm run check:class-reporting --prefix tools/visual-review` checks Reporting at desktop, Chromebook and touch-tablet sizes, including a Teacher profile. It checks the filter order, teacher gating, hidden current year and section, conditional course, All/Clear/multiple selections, CTOPP PA default, explicit Get Results, matched Grade/Student refinement without further assessment reads, PDF preview/download, upstream invalidation, empty/denied results, role locks, help and two-panel fit. Only the read-only result and PDF POSTs are fulfilled locally; all other writes and unknown APIs are blocked. The browser fixture PDF tests transport, not print layout. Set `NEXUS_REPORTING_PROOF=1` for ignored `.azure/class-reporting-*.png` proofs.

For actual print layout, build the API and run `--preview-screener-report <output-folder>` in Development with the configured PDFsharp licence. The synthetic capacity dataset covers 18 results, 14 CTOPP results, a combined 32-result stress case, and duplicate results in one period. The combined output must contain exactly one Letter page per student, with 68 teacher/result rows retained, PA last, indented subtests, exact saved colour fills and shared Program Plan chrome. Proof PDFs and rendered PNGs stay under ignored `.azure/report-card-proof/`; no live student records are used.

`npm run check:administration-filters --prefix tools/visual-review` checks navigation between Class Assignments, Student Screeners and Student Program Plans at 1024 × 768 with mouse and touch profiles. It covers shared school/group/course/teacher selections, retained class/student and page-specific filters, incompatible destination choices, dependent resets and role isolation. API reads use synthetic fixtures. The role switch POST is intercepted and fulfilled locally; no service write is sent. All other writes and unknown APIs fail closed. State is retained only in the mounted React session.

## Shared assessment modal

The Reporting check also covers Completions: matrix assessment options (including PNSA and LeNS), whole-class requests without grade/student/subtest filters, period multi-selection, clearing assessments, snapshot PDF preview and download. Current-year matrix filtering is verified by the API tests, including school overrides and exemptions. Native print proofs are generated from the licensed Development API using `--preview-completions-report ../../.azure/completions-proof` from `src/FVSDNexus.Api`; run `python tools/visual-review/check-completions-pdf.py` from the repository root to verify landscape size, period page boundaries, every synthetic student exactly once, masking, repeating headings and icon colours. The capacity fixture deliberately includes all ten supported families; operational choices only include the current year's configured assessments.

`npm run check:assessment-help --prefix tools/visual-review` checks TOSREC View/Edit and F1, opening with help already active, restoring a browser-hidden popover on another Help click, and the nine other assessment-specific placeholder topics. It exercises Chromebook and touch-tablet layouts with synthetic responses and all writes blocked. Set `NEXUS_HELP_POPOVER_FALLBACK=1` to check the fixed-position fallback as well.

`npm run check:assessment-governance --prefix tools/visual-review` checks action visibility for Data Administrator, School Administrator, Teacher, Executive, Student Support and Specialist Support roles, current/other periods and previous years. It also checks that changing the date cannot bypass period/year limits and that March 31 belongs to Winter. Synthetic API responses only; writes are blocked. The API tests separately verify denied updates/deletes never reach Dataverse writes and authorized operations retain ETag protection.

`npm run check:assessment-modal --prefix tools/visual-review` checks the TOSREC Add, View and Edit presentations at 1600 × 1000, 1024 × 768 and 1024 × 640, plus a touch-capable 1024 × 768 tablet profile. It verifies the shared header/footer, corners, type scale, touch targets, scrolling body, fixed footer, contextual help inside the native dialog, exemptions, score calculation, unsaved-change confirmation and cancellation of deletion. It also loads the Program Plan screener stylesheet last to check that reuse does not override the shared presentation. API data and scoring references are synthetic; writes and unknown calls are blocked. Set `NEXUS_ASSESSMENT_STYLE_PROOF=1` for ignored `.azure/assessment-modal-*.png` proofs. This does not establish live save/delete behaviour or real iPad/Safari compatibility.
