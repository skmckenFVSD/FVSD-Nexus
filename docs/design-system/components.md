---
title: Shared Component Contracts
description: See the component gallery for markup examples shown beside their rendered target appearance.
type: design-system
status: current
icon: 🧩
area: design-system
audience: [designers, developers]
owner: Scott McKenzie
tags: [nexus, nexus/design-system]
aliases: [Components, Component contracts]
updated: 2026-12-15
related: ["[[design-system/README]]", "[[design-system/component-gallery]]", "[[design-system/foundations]]"]
---

# 🧩 Shared Component Contracts

[🏠 Home](../README.md) › [🎨 Design System](README.md) › Shared Component Contracts

**Status:** 🟢 Shared foundation implemented in Stage 2; feature-by-feature adoption remains pending

See the [component gallery](component-gallery.md) for markup examples shown beside their rendered target appearance.

The contracts below describe responsibilities and states, not final implementation names. A shared component is successful when feature code supplies content and behaviour without redefining its typography, spacing, focus, disabled, or status treatment.

## 🎨 Core controls

| Component | Required variants and states |
|---|---|
| Button | Primary, secondary, ghost, danger, danger-soft; small and medium sizes; hover, focus, busy and disabled. Icons use 16px sizing and labels inherit the shared control typography, including inside feature headers. Small controls have a 36px desktop minimum and 44px touch minimum. Feature-specific legacy button selectors must exclude `.ui-button`. |
| Icon button | Standard and compact; accessible name; tooltip; selected/pressed where applicable. |
| Field | Text, number, date, email, select and text area; label, required, helper, error and disabled. |
| InfoButton | Reuses the approved dark glass Help treatment with an information icon and an accessible label/tooltip. Opens feature information in a shared Dialog and remains visible when contextual help is hidden. First use: Student Screeners testing schedule. |
| Checkbox/toggle | Labelled binary state; neutral styling unless the state is genuinely success/danger. |
| Tabs/segmented control | Keyboard navigation, selected state and overflow behaviour. |
| Dialog | One header/body/footer shell; focus trap, return focus, unsaved-change confirmation and responsive sizing. |
| Confirm dialog | Styled replacement for browser-native confirms; destructive and non-destructive variants. |

## 🎨 Content and status

Card labels above the main heading use the shared `.ui-overline` treatment: uppercase with consistent letter spacing. Class Assignments, Student Screeners and Student Program Plans use it for their filter/card overlines. Apply it to the small category label, rather than the main heading, count, badge or record name.

| Component | Contract |
|---|---|
| Notice | Info, success, warning and error from one structure; optional action. |
| Status badge | Text plus semantic colour; never colour-only. |
| Panel/card | Standard border, radius and spacing; selectable and static variants. |
| Section header | Title, optional description, optional eyebrow and aligned actions. |
| Plan module group header | Full-width structural-blue band with white, bold 13px text and standard control-radius corners. Labels retain their supplied case and wrap for longer section names; module cards sit below each band. |
| Data table | Consistent header, row, empty state, responsive alternative and accessible actions heading. |
| Record card | Document-aligned record hierarchy for narrow screens and non-tabular module records. |
| Empty state | Title, explanation and optional primary action. |
| Loading state | Consistent spinner/skeleton choice based on whether layout is known. |

## 📐 Application layout primitives

| Component | Purpose |
|---|---|
| App shell | Expanded navigation, compact workspace navigation and responsive content boundary. |
| Page header | Standard capability page title, description and actions. |
| Workspace header | Compact breadcrumb/context/action row for high-density tasks. All breadcrumb segments share the 1rem heading-small size, semibold weight, 1.4 line height, and baseline alignment across dashboard, teacher, and student-plan views. |
| Context chip | Shows the active school, section/course and other essential context. |
| Context drawer | Workspace-specific filters and, where relevant, student roster. |
| Section navigation | Grouped, scrollable IEP/IPP module list with required and progress states. |

## 📄 Document-aligned module rendering

IEP/IPP module components should be driven by a canonical view model and expose explicit render modes:

```text
Module data + module definition
             ↓
      canonical view model
       ↙             ↘
screen mode       document mode
```

Screen mode may add Edit, Add, Delete, loading and validation controls. Document mode excludes interactive chrome and applies pagination rules. Both modes share:

- record order;
- headings and descriptions;
- semantic labels and formatting;
- tables/cards and status meaning;
- governed module metadata.

Generated HTML is an output, not the operational source of truth. Where descriptions or guidance come from Dataverse, the API must provide a safe, explicit presentation model rather than allowing arbitrary stored HTML to define application behaviour.

The code contract is defined in `src/FVSDNexus.Web/src/design-system/modulePresentation.ts`. Interactive controls are deliberately absent from `ModulePresentationModel`, preventing buttons, form state and dialogs from entering compiled output.

## 🧪 Acceptance criteria for every shared component

- Keyboard operable with a visible focus state.
- Screen-reader name, role and state are correct.
- Works at 200% browser zoom.
- Has defined loading, error, empty, busy and disabled behaviour where applicable.
- Uses semantic tokens instead of feature-local colour or spacing literals.
- Has desktop and touch sizing rules.
- Has a visual regression example before broad adoption.

---

*🏫 FVSD Nexus · Fort Vermilion School Division · Design system*


## Standard modal template - December 14, 2026

Shared Dialog and the native IPP form shell use the [modal foundation tokens](foundations.md#-standard-modal-refinement---december-14-2026): matching gradient header/footer, solid body, borderless outer containers, subtle bottom-right depth, 2pt corners and flat buttons. The shared component retains its existing focus trap, Escape handling, return focus and scrolling body; feature-specific confirmation and save logic stay unchanged. Primary footer actions use a light fill and dark text against the gradient, while destructive actions keep their semantic colours. Fields retain visible boundaries and validation. A data-free **Open standard dialog** example is available on localhost at `/?design-system` for visual, keyboard and narrow-screen review.

Standard Compose applies this presentation to its three panels, cards and actions. Its existing Hybrid comparison is preserved independently. Ordinary form actions remain flat; contextual Help uses the dedicated shared glass-style treatment below, approved December 15. Feature-specific inner grids and older modal layouts are reviewed during each screen's consistency pass; the shared shell does not assert that every legacy control has already migrated.

Student Screeners Copilot is the approved component-specific Hybrid exception: the trigger and panel controls reuse `ComposerButton` and its lazy glass renderer, with solid raised message surfaces, blue/teal chrome and 5px corners. `StudentScreenersCopilotHybrid.css` scopes the treatment to Copilot only. Native keyboard, disabled and busy behaviour, desktop/touch targets and the existing chat flow remain intact. CSS supplies a finish without WebGL; reduced motion and forced colours retain usable controls. This does not change the default Standard Compose appearance or general dashboard cards.

The TOSREC assessment editor uses the same presentation through `ui-dialog--native`, retaining native `showModal()` focus containment and its existing unsaved-change and deletion confirmations. `AssessmentEntry.css` supplies the inner layout; shared `Panel`, `Field`, `Notice` and `Button` components supply cards, labelled fields, errors and actions. Labels use 13px, section headings 16px, the dialog title 20px, and controls 14px on desktop or the shared 16px touch size. The body scrolls while the matching gradient header and footer stay visible. Class history and Program Plan screeners reuse this editor without separate visual overrides. TOSREC remains the reference form; scoring, exemption, period and permission rules are unchanged by the presentation migration.


## Contextual help from the User Guide - December 14, 2026

`ContextHelpProvider` supplies two presentations. The main header Help opens the larger modal User Guide with chapter/topic search, the full-guide link and printing. Contextual buttons and F1 open a compact nonmodal companion panel. It uses the visible filter rail's width, or a 288–352px fallback, and opens at the opposite body edge from the source. Both sides use the same shape and align with the workspace body's content bounds, excluding padding; left placement stays beyond the navigation menu. There is no fixed height cap; resize and body replacement update the bounds. Without a workspace shell it uses the viewport with a 16px inset. A move-side action is available. Position remains independent of page scrolling and is clamped when the viewport changes. It stays open across workspace navigation and form closure until explicitly dismissed or replaced by the larger guide.

The compact panel has no blocking backdrop and does not take focus on opening. Clicking its chrome or controls brings focus into help; clicking back into the workspace allows work to continue. Escape closes help only from inside it, including the embedded guide. Closing returns focus to the originating control when available and when focus was inside help. A manual popover provides top-layer positioning; a fixed-position portal is the fallback. The portal follows the active native or shared modal so help remains inside a native form's inert boundary. App pages and open forms stay mounted; help never submits them. Synthetic browser checks cover mouse and touch profiles, source controls remaining usable, stacked forms, focus recovery and viewport fit. Real iPad/Safari acceptance remains outstanding.

Content comes from `docs/user-guide/` through the existing guide builder. The same generated HTML document and assets supply both the full guide and an embedded single-topic view, with a generated metadata index. The embedded frame permits its guide script while keeping an opaque sandbox origin. Topic-navigation messages are accepted only from that frame and only for IDs in the guide index; they contain no student information. The app opens reviewed static guide topics, not generated advice or live student records. Draft guide status remains visible.

The compact frame adds `compact=1` to embedded mode and uses 13px body text, smaller headings/steps, wrapping table cells and proportional images. Future screenshots should use a readable crop at a suitable resolution; do not bake fixed-size text overlays into an image. Screenshot annotations already use percentage positions so they follow image scaling. The full guide remains available when a screenshot needs more space. Compact Escape messages are accepted only from the current sandboxed guide frame.

Bindings live in `helpTopics.ts`. Add `data-help-topic` to a screen/control for F1 help, use `ContextHelpButton` for an explicit help action, or pass `helpTopic` to shared Dialog for a portalled form. Native forms can carry the same data attribute. Initial links cover the main Class Assignments, Screeners, Program Plans, analytics and settings contexts, plus Class Assignment filters/section groups, TOSREC create/edit/view, Compose Plan, Save to Plan, document upload and existing external-team entry forms. Further control mappings are added as each screen is refined; coverage is not yet universal.

Assessment forms and saved-detail dialogs resolve their topic through `assessmentHelpTopic`. Every connected assessment type has a dedicated guide destination; TOSREC reuses the reviewed form instructions and the other nine have explicit placeholders for administration/scoring guidance. The history header retains general history help. Every explicit Help request carries a new request ID so a browser-hidden popover reopens even when the selected topic, source button and modal host are unchanged.

The guide build also writes `public/help/` for app packaging. Generated source hashes fail the frontend help checks if instructions change without a rebuild. Topic bindings are checked against the generated IDs so heading changes cannot silently strand contextual links. Run the docs check before the frontend tests after changing guide content, and commit the generated files with the Markdown source.

All contextual help triggers use `ContextHelpButton` from `src/FVSDNexus.Web/src/ContextHelpButton.tsx`. Its shared CSS glass-style finish uses the existing dark blue palette, a white question-mark icon and subtle gradient highlights. The face is borderless, with no inset bevel or offset shadow in normal, hover or pressed states. The radius is controlled by `--context-help-radius` (4px). Keyboard focus and forced-colour borders remain functional. CSS supplies the finish independently of the Compose Hybrid renderer. The same control is used in page headers, beside Filters, in shared dialog headers, and in both Standard and Hybrid Compose. Pass `topic`, an accessible `label`, and `iconOnly` where needed; keep placement rules in the containing layout.

Icon-only faces are 32px square for mouse input and 36px for coarse pointers, with a 44px touch target. This keeps Help visually smaller than the neighbouring Close action. Labelled header Help retains the standard 36px desktop / 44px touch minimum. Keyboard focus remains visible, reduced motion suppresses transitions, and forced colours use system button colours with a visible border. The local design-system examples show both light and dark host surfaces.

`ContextHelpVisibilityToggle` sits immediately beside the main header Help button and uses the same blue glass palette. Its pill contains the persistent **Context help** label, an explicit **On/Off** state, and a sliding circular button with a check or cross. This is a local CSS treatment inspired by the Bubble Card pattern, with no Home Assistant dependency. Its accessible switch state controls all `ContextHelpButton` instances through the root Help provider. Visibility defaults to on for each fresh app load and stays in effect across screens and dialogs for that React session. The main header Help uses `alwaysVisible`; F1 is independent of icon visibility. Do not persist this setting in module preferences or student records.
