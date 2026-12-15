---
title: Assessment history display rules
description: Source Power Apps history rules and published table mappings for the student assessment grid.
type: capability
status: confirmed
icon: 📋
area: capabilities
audience: [developers, school-administration]
tags: [nexus, nexus/assessments]
owner: Scott McKenzie
updated: 2026-12-15
---

# 📋 Assessment history display rules

The source is the `conAssessmentDetails` Power Apps control supplied December 15, 2026. Published metadata was checked for all ten entities, their primary keys, selected history columns and descriptive-term relationships. The endpoint authorizes the teacher section and student before querying any assessment table, and follows server pagination without a fixed record cap.

| Order | Assessment | Entity set | Focus areas | Row context | Score label |
|---|---|---|---|---|---|
| 1 | TOSREC | fvsd_studenttosrecassessments | Literacy, Foundations | Period | Standard score |
| 2 | TOSWRF | fvsd_studenttoswrfassessments | Literacy, Foundations | Period | Standard score |
| 3 | TOWRE | fvsd_studenttowreassessments | Literacy, Foundations | Period | Standard score |
| 4 | CTOPP | fvsd_studentctoppassessments | Literacy | Period | Composite score |
| 5 | LeNS | fvsd_studentlensassessments | Literacy, Foundations | Period | Total performance |
| 6 | ADLOF | fvsd_studentadlofassessments | Literacy | Assessment month | Raw score |
| 7 | NLM | fvsd_studentnlmassessments | Literacy | Form | Standard score |
| 8 | CELF-P | fvsd_studentcelpassessments | Literacy | Period | Standard score |
| 9 | WRAT-5 | fvsd_studentwratassessments | Numeracy, Foundations | Period | Standard score |
| 10 | PNSA | fvsd_studentpnsaassessments | Numeracy, Foundations | Period | Weighted score |

All score labels currently bind the saved `fvsd_standardscore` field, matching the source grid. This includes ADLOF's **Raw score** label: its source uses `ADSS` from Standard Score, while the separate Raw Score control is hidden. That mapping is retained pending the project owner's answer about using the actual Raw Score field. Values are never recalculated for history display.

**Numeracy** is the section-group routing name; **Mathematics** is the saved curriculum name. History uses the selected section-group filter rather than an independently formatted teacher-section label. Both frontend and API boundaries accept Mathematics as a Numeracy alias so older callers cannot suppress WRAT-5/PNSA history. This does not rename or modify saved curriculum values.

Only nonempty groups for the selected year view appear. School years sort descending. Period-based groups sort by period descending and date descending. ADLOF/NLM sort by actual assessment date ascending within a year; the old control sorts its formatted month/day string, which could produce alphabetic month ordering. Nexus retains the intended date order without using that presentation string as a sort key.

School year, context, score and classification form the compact row. Assessment date and raw score remain available in the data contract. NLM uses the formatted `fvsd_form` choice; ADLOF month uses the stored assessment calendar date without converting it to the viewer's time zone. Ordinary results retain their governed descriptive-term fill/font colours; exempt results use an explicit Exempt label and a white classification background.

TOSREC's existing endpoint remains available for compatibility, and its existing View/Edit/Delete workflow is unchanged. The new aggregate endpoint is `GET /api/assessments/teacher-sections/{teacherSectionId}/students/{studentId}/history?focusArea=Literacy|Numeracy|Foundations`. The remaining assessment types expose read-only saved details; their scoring and edit forms are separate implementation work.

Validation covers focus routing, labels, date/form context, empty-group/year filtering, zero and exempt scores, classification colours, unauthorized school/student rejection and pagination. Synthetic browser profiles cover desktop, Chromebook and tablet layouts and opening the history views.
