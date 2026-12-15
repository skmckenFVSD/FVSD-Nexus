---
title: Screen-by-Screen Adoption Plan
description: This is a controlled migration, not a single stylesheet rewrite. Working functionality and Dataverse behaviour remain unchanged unless separately scoped.
type: design-system
status: confirmed
icon: 🗺️
area: design-system
audience: [designers, developers]
owner: Scott McKenzie
tags: [nexus, nexus/design-system]
aliases: [Design system adoption, Migration plan]
updated: 2026-12-14
related: ["[[design-system/README]]", "[[delivery/phase-1-product-build]]"]
---

# 🗺️ Screen-by-Screen Adoption Plan

[🏠 Home](../README.md) › [🎨 Design System](README.md) › Screen-by-Screen Adoption Plan

**Status:** 🔵 Active sequence — Stage 1 completed November 13, 2026

This is a controlled migration, not a single stylesheet rewrite. Working functionality and Dataverse behaviour remain unchanged unless separately scoped.

## ✅ Stage 1 — Agree foundations — Complete

Completed November 13, 2026:

- [x] Reviewed current and candidate brand assets; approved the new Nexus logo and favicon.
- [x] Retained structural blue as the default action/focus basis; the concept action blue is not an application default.
- [x] Approved typography, spacing, radius, elevation and focus targets.
- [x] Approved the `600 / 900 / 1200 / 1400` viewport bands and component container-query thresholds.
- [x] Approved the fluid-sizing contract: full available page/workspace regions, fractional Grid/Flex layout, bounded chrome and controls, and fixed geometry only for print output.
- [x] Approved the viewport-shell contract: no browser-document scrolling, persistent shell controls remain visible, and only explicitly assigned navigation, content, drawer and dialog bodies scroll.
- [x] Approved how labels, descriptions, actions, tables and navigation treatments change in each responsive state.
- [x] Approved terminology, date and missing-value conventions represented by the design-system contracts.
- [x] Separated Screener Term Value colours from semantic application-state colours.

Changes to an approved foundation now follow design-system change control. Stage 2 may tune implementation mechanics and browser rendering without silently changing the confirmed contract.

## 🚀 Stage 2 — Establish the code foundation

**Status:** 🔵 Complete — approved for Stage 3 progression November 13, 2026

- [x] Introduce the semantic token stylesheet without changing feature behaviour; retain temporary aliases for current feature CSS.
- [x] Add shared breakpoint definitions, responsive helpers and named container roots.
- [x] Add shared viewport-shell and scroll-region primitives; move the current shell to explicit internal scroll ownership.
- [x] Add shared Button, Field, Dialog, Notice, Badge, Panel, Table and empty/loading/error state components.
- [x] Define the screen/document module-presentation contract.
- [x] Add a data-free accessibility and visual-regression example surface at `/?design-system` in local development.
- [x] Carried the visual review forward into the reversible Stage 3 shell prototype, where the approved boundaries can be assessed with the actual navigation states.

## 📐 Stage 3 — Prototype the high-density shell

**Status:** 🟢 Promoted to the default application shell on November 27, 2026. The former application remains available as **Archive Preview** at `/archive-preview`.

Build a reversible prototype using current production data and behaviour:

1. [x] Expanded navigation with every current destination.
2. [x] Compact workspace rail.
3. [x] Scrollable navigation destinations with branding and footer/account controls retained inside the shell.
4. [x] Responsive transition across compact, small, medium, large and wide viewport bands.
5. [ ] Context chip and drawer using existing Class Assignment filters and roster.
6. [ ] Workspace container-query changes with the drawer open, closed and pinned.
7. [ ] Simplified IEP/IPP header and student strip.
8. [ ] Vertical grouped module navigation representing at least 20 modules.
9. [ ] ORF as a straightforward record table.
10. [ ] Mathematics or FMCS Foundations as a wide, complex goals module.
11. [ ] Existing Compiled Documents and Manage Modules experiences.

The current shell uses the existing authenticated Dataverse and Fabric APIs and is included in the production release. The shell loads at `/`; `/shell-preview` and `/?shell-preview` remain compatible entry points. The former application is lazy-loaded at `/archive-preview` (or `/?archive-preview`) for reference while individual areas are reviewed and completed. An Archive Preview link is available in the shell header, and the archive includes a Return to Nexus link. Sign-in and sign-out return to the selected experience.

Review at `599/600`, `899/900`, `1199/1200`, and `1399/1400` px as well as representative phone, iPad, desktop and wide-desktop sizes before replacing the current shell.

## 🚀 Stage 4 — School Administration migration

Suggested order:

1. Shared application shell and headers.
2. Class Assignment filters, section listing, student cards and history panels.
3. Assessments completion filters, period cards and missing-student list.
4. Assessment entry dialogs.
5. IEP/IPP workspace shell and module navigation.
6. IEP/IPP dialogs and shared module records.
7. Compiled Documents, signatures, module management and export controls.

Each screen receives keyboard, 200% zoom, responsive boundary, open-panel/container-width, and visual-regression review before moving to the next.

## 🚀 Stage 5 — Analytics and remaining capabilities

- Apply the same shell, typography, fields, buttons, notices and status language.
- Define analytics-specific chart and matrix primitives separately.
- Migrate Settings, authentication, governance and future capabilities after the shared patterns stabilize.

## 🚀 Stage 6 — Document presentation alignment

- Apply approved semantic module presentation to PDF generation.
- Verify page breaks, repeated table headers, contents, appendices, signatures, headers and footers.
- Confirm that screen-only controls never appear in compiled output.
- Preserve historical output requirements and Canvas migration comparisons where required.

## 🧪 Review gate

A screen is complete only when:

- functionality and authorization are unchanged or explicitly approved;
- design-system primitives replace feature-local variants;
- desktop and supported touch layouts are reviewed;
- every supported viewport band and relevant component container state is verified;
- the root document does not scroll and persistent controls remain visible while assigned regions handle overflow;
- keyboard and assistive-technology behaviour is verified;
- the relevant documentation status is updated;
- document-aligned module content is checked against its compiled form where applicable.

---

*🏫 FVSD Nexus · Fort Vermilion School Division · Design system*


## Next consistency pass - agreed December 14, 2026

The immediate foundation is the flat Standard modal template, with the existing Hybrid Compose retained as a comparison. The next page-by-page sequence is:

1. **Class Assignments:** refine landing-page and grid depth, card padding, hierarchy and labels.
2. **Screeners:** refine the existing assessment forms using the shared modal template, then add the missing screeners.
3. **Program Plans:** complete a final consistency pass across modal forms, module grids, spacing and terminology.

Use the same named spacing and surface tokens across these families. Align action wording and capitalisation while preserving official assessment/module names and previously agreed labels. Project sponsor confirmation establishes that current required Dossier functionality is present; further working-group requests remain changes to that baseline. These page-specific refinements are queued for the next session and are not claimed complete by the shared modal restyling.


### Tablet review requirement

The minimum layout review baseline is 1024 × 768 CSS pixels, including Chromebook mouse/keyboard use and iPad-sized landscape tablets; no phone support is planned. Apply the [tablet emulator review matrix](responsive.md#tablet-emulator-review-matrix) as each screen family is refined, including the 1024 × 640 reduced-height check. A local viewport preview is available at `http://localhost:5173/?viewport-review` for interactive comparisons. The isolated headless screenshot runner saves synthetic-data layout evidence in repository-root `Tablet/` and `Chromebook/` folders. Capture at screen-review checkpoints after related refinements, not after every minor change. Portrait tablets show a rotate prompt while retaining open forms. Native orientation locking is best effort where the browser permits fullscreen locking, not a guaranteed iPadOS device lock. Actual ChromeOS/iPadOS and live identity/security checks remain separate from the headless layout review.


### Contextual help during the consistency pass

Use the repository Nexus staff guide as the starting source, as confirmed by the project owner. With each Class Assignments, Screener and Program Plans refinement, update the guide steps and labels, link the screen and its important controls/forms to guide topics, rebuild the full/in-app guide, and verify the contextual links. Help remains a view of the same guide, with draft status and outstanding screenshot work retained. The shared mechanism is implemented; screen-by-screen help completeness and browser/tablet review remain part of the next review pass.

### Student Screeners landing presentation - December 15, 2026

The live landing page uses shared Buttons, Fields, Notice and contextual Help. The filter rail, completion cards, period windows and follow-up panels use the approved 2pt corners, borderless outer surfaces, offset depth and consistent padding. Dashboard and filter headings align from the top; their small category labels use the shared uppercase `.ui-overline` treatment, consistent with Class Assignments and Student Program Plans. The shared workspace area label preserves sentence case. Completed and Missing summary cards use subtle semantic green/red fills matching their side accents; other summary cards retain neutral fills. The body retains scrollbar space and bottom padding. Small-screen layouts and the Copilot side panel use the common readable type and desktop/touch target sizes. Reset appears only outside the initial filter state. Dedicated guide topics cover dashboard and filters.

The dashboard now uses Testing Matrix eligibility and the selected assessment's result reader, while retaining governed role scope and the default Fall selection. Foundations includes both curricula, and teacher accountability uses individual language. Missing-student Review opens the shared history and assessment forms in a native modal, with class membership revalidated and filters retained; other follow-up actions remain for their functional review. Dashboard response rows include their authorized class context for that review. This does not add assessment entry adapters. Layout checks use synthetic data; real-device acceptance remains separate.

Copilot alone now uses the Compose Hybrid approach: shared glass-rendered native controls, blue/teal chrome, solid raised conversation surfaces and 5px corners. The surrounding dashboard retains its standard styling. Desktop, Chromebook and touch-tablet checks cover keyboard suggestions, disabled/busy/send/error states, locally simulated handoff cancellation, reduced motion, a disabled-WebGL fallback and forced colours. These checks send no service chat requests or writes and do not establish real-device or Safari compatibility.
