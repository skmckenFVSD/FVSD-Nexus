---
title: Student Connectivity
description: Read-only Homeroom wellness survey completion and saved survey viewing.
type: capability
status: current
icon: 📋
area: capabilities
audience: [leadership, product, developers]
owner: Scott McKenzie
tags: [nexus, nexus/connectivity]
aliases: [Student wellness surveys, Connectivity]
updated: 2026-12-16
related: ["[[capabilities/assessments/README]]", "[[user-guide/07-student-connectivity]]", "[[design-system/adoption-plan]]"]
---

# 📋 Student Connectivity

[🏠 Home](../../README.md) › [🧩 Capabilities](../README.md) › Student Connectivity

**Student Connectivity** sits after Student Screeners and before Student Program Plans in Administration. Its landing page follows the shared Screeners presentation, with completion cards, period cards, Homeroom accountability and a paged Not recorded list. The bottom block excludes completed students and has no status selector. Upcoming windows show a Not started message instead of follow-up rows. View history opens the read-only survey viewer for a listed student. Survey collection remains in the existing process; Nexus exposes no Add, Edit or Delete operation for Connectivity.

## 🗄️ Operational source

Published metadata was verified read-only on December 16, 2026:

- `fvsd_studentconnectivity` / `fvsd_studentconnectivities`, primary ID `fvsd_studentconnectivityid`; Student is a lookup to `fvsd_studentdetail`.
- School Year is text, Period uses Fall = 1, Winter = 2 and Spring = 3, and Grade at Survey uses the shared grade choices 0–14. This feature accepts and displays Fall/Spring only.
- Survey Date uses User Local behaviour with Date Only presentation; display it in the established Edmonton context.
- Questions and responses are stored in twelve string pairs, `fvsd_q1question` / `fvsd_q1value` through `fvsd_q12question` / `fvsd_q12value`.
- `fvsd_connectivityreference` / `fvsd_connectivityreferences` contains Name, Bank, Question No and Sort Order. Active banks are `GR13` (five questions for Grades 1–3) and `GR412` (twelve for Grades 4–12).

## 📊 Completion and filters

The owner confirmed Grades 1–12 are expected to have a survey in each Fall/Spring period. A saved active record counts as completed even with unanswered questions. Distinct students, rather than survey-row counts, determine completion. Duplicate survey records do not inflate the rate. Kindergarten, Collegiate, Graduated and unrecognized grades are excluded; unrecognized grades produce a visible notice.

The server fixes Section Group to Homeroom and applies the existing role, school and teacher-identity policy before loading active Homeroom memberships. Course Name is hidden; there is no Assessment Type filter. The session school year supplies completion context. The page does not use the assessment Testing Matrix or impose the Screeners 95% target.

School is the only shared filter at this page's boundary. Connectivity teacher, Homeroom and period choices stay local. A School-only update preserves the destination's own filters at the same school, while changing school clears its dependent selections. The existing Class Assignments/Screeners/Program Plans sharing continues unchanged. Role, identity and current-school-year changes reset the retained workspaces.

Survey windows use the existing Edmonton school-year calendar: Fall is September–December and Spring is April–June. Upcoming windows show Not started and suppress missing-student alerts; early records can still be viewed. These are calendar states, not configurable survey collection deadlines.

## 🔐 Read-only API and survey viewing

- `GET /api/connectivity/dashboard?schoolId=...&teacherId=...&period=...` returns authorized completion metadata and student review context. It never queries question or response columns.
- `GET /api/connectivity/teacher-sections/{sectionId}/students/{studentId}/surveys` rechecks school/teacher scope, student membership and an allowed Homeroom or Foundations section before loading references or responses. It returns that student's active Fall/Spring records, including earlier school years.
- `GET /api/connectivity/teacher-sections/{sectionId}/students/{studentId}/history` uses the same authorized reader and returns survey metadata and computed BES, excluding individual response values. All three endpoints use private, no-store responses; none accepts client-supplied authorization or a school-year override for completion.

The viewer preserves saved question wording. When wording is absent it resolves a stored reference ID or the question number in the bank for the grade at survey time. It does not use the student's current grade to rewrite an old survey. Unknown grades do not guess a question-label bank. Missing answers say Not recorded. Values are plain text, including strings that resemble HTML. Answers and BES results are not sent to the Screeners Copilot endpoint.

## 📊 Benevolent Experiences Scale and student history

The project owner's Fabric SQL mapping, supplied December 16, is reproduced in `CalculateConnectivityBes`. For `fvsd_gradeatsurvey <= 3`, count YES values in Q1–5; otherwise count Q1–10. Each answer is cast/truncated to 100 characters, surrounding ASCII spaces are trimmed and matching is case-insensitive. NULL, empty and non-YES values contribute zero. SQL's NULL-grade ELSE branch and grade-zero primary branch are preserved rather than inventing different results. Q11–12 never contribute to BES. No field or record is written.

| Bank | Maximum | Low Concern | Moderate Concern | High Concern |
|---|---|---|---|---|
| Grade 1 to 3 | 5 | 5 | 3–4 | 0–2 |
| Grade 4 to 12 | 10 | 8–10 | 5–7 | 0–4 |

`StudentConnectivityHistory` uses the shared Assessment History shell, Current Year/Previous Years controls and native View action. It appears only for Homeroom and Foundations, after Assessment History in Foundations and Program Plan History in Homeroom. The shared `ConnectivitySurveyViewer` refetches within the selected section on opening; the initial record ID selects the requested survey without changing the history's year control. BES and its concern appear in the history row and viewer; no Descriptive term is added. Program Plan History now reuses the same shell and shared Buttons while retaining its existing plan creation/opening behavior.

## 🧪 Verification

API tests cover grade boundaries, saved blank surveys, duplicate records, school-year/period filtering, Homeroom and teacher identity, scope denial before survey reads, historical question banks and retained wording. Browser checks cover School-only sharing with all three workspaces, retained local period/teacher choices, read-only current/historical dialogs, safe text, denial/retry, pagination and desktop/Chromebook/touch-tablet placement. Existing shared-filter regression checks remain applicable. Fixtures contain synthetic data and block service writes; real-device and authenticated live-workflow acceptance remain separate.

See the [staff guide](../../user-guide/07-student-connectivity.md) and [visual runner instructions](../../../tools/visual-review/README.md).
