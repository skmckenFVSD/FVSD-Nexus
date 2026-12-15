# Chromebook layout checkpoint - December 15, 2026

14 PNG captures cover seven Class Assignments states at two viewport sizes. All use synthetic fixtures and an isolated Chromium browser; no production APIs or personal browser sessions are used.

Reviewed the full contact sheet and representative full-resolution roster/filter/end-of-content captures. Per-image review metadata and SHA-256 hashes are recorded in `captures.json`.

- Filter and section title baselines align.
- The school and section-group prompts follow selection order; disabled dropdowns are visibly grey.
- Reset is hidden at defaults and available after a selection.
- Header actions remain separate from long breadcrumbs.
- Scrollable bodies reserve a 12px gutter and show a visible scrollbar thumb.
- Panels retain a 16px inset from the shell; the final student cards retain 16px of bottom padding.
- Stacked teacher summaries retain their content height at narrow widths.

Partial cards at the top or bottom of a scrolling viewport are expected. End-of-roster captures verify that the final cards can be reached with spacing below them. Real ChromeOS/iPadOS/Safari, on-screen keyboards, live identity, permissions and RLS remain separate checks.

Use this workflow at agreed screen-review checkpoints after related refinements, rather than after every small change. See [capture index](index.md) and [runner instructions](../tools/visual-review/README.md).
