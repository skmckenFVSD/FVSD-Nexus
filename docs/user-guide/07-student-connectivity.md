---
title: Student Connectivity
description: Review Homeroom wellness survey completion and view saved Fall and Spring surveys.
type: guide-chapter
status: draft
icon: 📋
area: user-guide
audience: [teachers, school-administration]
owner: Scott McKenzie
tags: [nexus, nexus/user-guide, nexus/connectivity]
aliases: [Connectivity guide]
updated: 2026-12-16
related: ["[[user-guide/03-class-assignments]]", "[[user-guide/04-assessments]]"]
chapter: Student wellness surveys
order: 7
nav_title: "7 - Student Connectivity"
---

# 📋 Student Connectivity

[🏠 Home](../README.md) › [🧑‍🏫 Staff User Guide](README.md) › Student Connectivity

## 📊 Student Connectivity

In **Administration**, open **Student Connectivity**, between **Student Screeners** and **Student Program Plans**. This page reviews the wellness surveys completed through the existing survey process. It does not create, edit or delete surveys.

1. Choose a permitted **School**, if one is not already selected.
2. Review **Eligible students**, **Completed**, **Not recorded** and **Completion rate**. Completion covers Grades 1–12 in the selected Homeroom assignments. A saved survey record counts as completed, including a record with unanswered questions. Multiple records for one student count once per period.
3. Select **Fall** or **Spring** under **Completion by Period**, or change **Survey Period** in Filters. Completion totals use the current school year. A future window shows **Not started**, rather than treating students as missing. Early saved surveys remain available.
4. Review **Homeroom follow-up**. Teachers see **Your completion**; selecting one teacher shows **Teacher completion**. These figures describe survey completion, not student wellness scores or an interpretation of responses.
5. The **Student follow-up** block shows only students with **Not recorded** for the selected period. Completed students are excluded. Use **Previous** and **Next** for longer lists. Upcoming windows show a Not started message rather than listing students for follow-up.
6. Select **View history** to check a student's earlier saved surveys without leaving the page.

Select **Refresh** to reload completion after surveys are recorded through the existing process. The header and Filters question-mark buttons open contextual guidance that stays beside your work.

## 📋 Student Connectivity filters

| Filter | How it works |
|---|---|
| Dashboard View | Shows your role. It is read-only. |
| School | Shares the selected school with Class Assignments, Student Screeners and Student Program Plans, within your permitted scope. |
| Section Group | Locked to **Homeroom**. |
| Teacher | Narrows the Homeroom roster. Teachers are locked to their own assignments. This selection stays local to Connectivity. |
| Survey Period | **Fall** or **Spring** only. This selection stays local to Connectivity. |

Course Name is hidden because this page uses Homeroom. There is no Assessment Type filter. School is the only shared filter at the Connectivity boundary: its Homeroom, teacher and period selections do not replace the selections on other pages. Returning at the same school preserves those pages' local selections; changing school clears their dependent filters. **Reset filters** appears only when selections differ from the page's defaults.

## 📖 View a Connectivity survey

Select **View history** on a student card to open **View survey**. The dialog rechecks your access to that student's Homeroom before loading any responses.

Use **Saved survey** to choose an available Fall or Spring record, including records from earlier school years. Review its school year, period, survey date, grade, school and teacher at the time of the survey, followed by its recorded questions and responses.

Saved question wording is preserved. If wording is absent, Nexus uses the Connectivity Reference question bank for the grade at the time of the survey: Grades 1–3 or Grades 4–12. Empty responses say **Not recorded**. Response text is displayed as saved. The **Benevolent Experiences Scale (BES)** result is calculated from these saved values using the approved Fabric mapping below; it is not a separate editable field.

Use **Close** to return to the same school, teacher, period and Not recorded list. There is no Add, Edit or Delete action. If access or class membership has changed, refresh the page and check the assignment rather than trying another section.

## 📋 Student Connectivity history

In **Class Assignments**, open a student in a **Foundations** or **Homeroom** section. **Student Connectivity History** appears after Assessment History in Foundations and after Program Plan History in Homeroom. It is hidden in Literacy and Numeracy sections.

Choose **Current Year** or **Previous Years**. Each saved survey shows its school year, period, survey date, **BES score** and **BES concern**. Select **View** to open the same read-only survey dialog. Your section access and student membership are rechecked before responses load. Closing returns to the selected student's history without changing the year view. Program Plan History uses the same header, year controls and row actions as Assessment History.

BES counts YES answers after trimming surrounding spaces and ignoring letter case. Other and unanswered values contribute zero. The grade at the time of the survey determines the scored questions:

| Grade at survey | Scored questions | High Concern | Moderate Concern | Low Concern |
|---|---|---|---|---|
| Grades 1–3 | Q1–5, maximum 5 | 0–2 | 3–4 | 5 |
| Grades 4–12 | Q1–10, maximum 10 | 0–4 | 5–7 | 8–10 |

Questions 11 and 12 remain visible when recorded but do not contribute to BES. The survey viewer shows the calculated score and concern alongside the saved responses. These results do not change the survey-completion counts or write a new field to the record.
