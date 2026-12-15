---
title: Assessments
description: Reading assessment history, recording TOSREC assessments, editing and deleting records, and monitoring completion.
type: guide-chapter
status: draft
icon: 📋
area: user-guide
audience: [teachers, school-administration]
owner: Scott McKenzie
tags: [nexus, nexus/user-guide, nexus/assessments]
aliases: [Assessments guide, Guide chapter 4]
updated: 2026-12-15
related: ["[[capabilities/assessments/README]]", "[[user-guide/03-class-assignments]]"]
chapter: Recording assessments
order: 4
nav_title: "4 - Assessments"
---

# 📋 Assessments

[🏠 Home](../README.md) › [🧑‍🏫 Staff User Guide](README.md) › Assessments

## 📊 Student Screeners dashboard

Open **Student Screeners** from Administration to review assessment completion and follow-up for your permitted school and students.

1. Check **Filters**. Executive and Data Administrator users must select a school before completion data loads. Other roles may already have their assigned school selected.
   Choose **Assessment Type** from the school's active testing requirements. Literacy and Numeracy show their configured assessments; Foundations includes all configured assessments from both curricula. Changing Section Group selects an appropriate assessment for the new group.
2. Review **Eligible students**, **Completed**, **Missing** and **Completion rate** for the selected scope.
3. Select a card under **Completion by Period**, or use **Assessment Period** in Filters, to switch between Fall, Winter and Spring. Future period cards show **Upcoming window** and **Not started** while no results have been recorded. If results are recorded early, the card shows **Window not started** with its completion percentage. Closed periods show **Window closed**. These labels follow the school-year calendar, rather than the period you select.
4. Review **What needs attention**, the accountability summary and **Missing students**. Select **Review** beside a student to open their assessment history in a **Student review** popup. Use **Refresh** to reload the selected scope.
5. Select **Copilot** to open the assistant beside the dashboard. Opening or closing it keeps your filter selections.

Select the question-mark button in the dashboard header for this help. The Filters header has a separate help button. These panels stay open while you work.

Select the **Info (i)** button beside dashboard Help to open **Testing schedule**. After you select a school, the popup shows its current school-year requirements for all curricula: required assessments, grades and completion deadlines for Fall, Winter and Spring. School-specific changes are included automatically. This schedule does not change when you narrow the dashboard to a teacher, course or period. The Info button remains available when contextual help icons are hidden.

**Student review** keeps you in Student Screeners. Use **View** to inspect a saved assessment or **Add Assessment** to use the same entry form as Class Assignments. Editing and deletion follow the same role, school-year and period permissions. Closing an assessment returns to Student review; **Close review** returns to the same Screeners filters and period. Saving refreshes the history and dashboard counts. If the student's class assignment or your access has changed, refresh rather than choosing another class as a workaround.

The accountability panel says **Your completion** for a Teacher and **Teacher completion** when an administrator selects one teacher. It shows individual progress. **No assigned students match these filters** and **No assessments required** are separate states; neither means that all schools met the target. Missing testing requirements are identified explicitly, without reporting zero required assessments as a completed schedule.

> [!NOTE]
> Completion uses the school's active Testing Matrix for the current school year, including school-specific overrides, required grades and periods. ADLOF counts by period when its requirements are configured. NLM is not scheduled this year and stays out of the selector. Student review reuses the available history and forms; additional assessment entry forms remain for their refinement pass.

## 📋 Student Screeners filters

Use these filters to set the scope of the Student Screeners completion dashboard. Closing Filters keeps your current selections; use the top-bar **Filters** button to reopen them.

School, Section Group and Teacher carry across from Class Assignments and Student Program Plans where available. Course Name also carries from Class Assignments. Your Assessment Period stays selected when you leave and return. See [Class Assignment filters](03-class-assignments.md#-class-assignment-filters) for how shared selections reset.

| Filter | How it works |
|---|---|
| Dashboard View | Shows your role's dashboard view. It is read-only. |
| School | Choose a permitted school. Executive and Data Administrator users select this first. |
| Section Group | Narrows completion to a section group; changing it clears Course Name and Teacher. |
| Course Name | Narrows the course; changing it clears Teacher. |
| Teacher | Narrows the current scope to a teacher. For teachers, **Your assignments** is fixed to their permitted assignments. |
| Assessment Type | Choose a configured assessment for the selected school and section group. Foundations includes all configured Literacy and Numeracy assessments. |
| Assessment Period | Fall, Winter or Spring; matches the selected period card. |

Grey dropdowns are unavailable until the required scope loads, or are read-only. **Reset filters** appears when a selection differs from its default and restores the initial scope and Fall period. On smaller screens, scroll within Filters to reach the completion filters. You can focus a filter and press **F1** for this topic.

## 📋 Read a student's assessment history

Assessment history lists every saved screener result for the selected student, with the governed descriptive term and its colour.

1. Open the student from [Class Assignments](03-class-assignments.md#-open-a-student) in a Literacy, Numeracy or Foundations section.
2. Under **Assessment history**, **Current Year** opens first. Select **Previous Years** for earlier school years.
3. Assessments are grouped by type. Groups with no records for the selected years are hidden.
4. Each row shows the **School year**, its period, month or form, the applicable score and the **Descriptive term**. Exempt assessments show **Exempt** instead of a score.
5. Select **View** on a row to review the saved details. Select the question-mark button in the history header for help while you work.

| Assessment | Available in | Row context and score |
|---|---|---|
| TOSREC | Literacy, Foundations | Period; standard score |
| TOSWRF | Literacy, Foundations | Period; standard score |
| TOWRE | Literacy, Foundations | Period; standard score |
| CTOPP | Literacy | Period; composite score |
| LeNS | Literacy, Foundations | Period; total performance |
| ADLOF | Literacy | Assessment month; raw score |
| NLM | Literacy | Form; standard score |
| CELF-P | Literacy | Period; standard score |
| WRAT-5 | Numeracy, Foundations | Period; standard score |
| PNSA | Numeracy, Foundations | Period; weighted score |

School years appear newest first. Within a year, period-based results appear Spring, Winter, then Fall. ADLOF and NLM results appear in assessment-date order, earliest first.

> [!NOTE]
> TOSREC supports entry, editing and deletion as described below. The other assessment types currently provide read-only saved details in **View**.

## ✅ Add a TOSREC assessment

New assessments are recorded from the student's history. Nothing is saved until you select **Save Assessment**.

Required fields have an asterisk (*). Use the question-mark button beside Close for help while the form stays open. On a smaller screen, scroll inside the form to reach the remaining fields; the action buttons stay at the bottom.

1. Under **Assessment history**, select **Add Assessment**. **Add Student Assessment** opens.
2. Choose the **Assessment Type**. The list is filtered by the student's curriculum and grade.
3. Under **Assessment Detail**, enter the **Assessment Date**.
4. Choose the **Period**. Only the period that matches the date is offered:

   | Period | Assessment dates |
   |---|---|
   | Fall | September 1 to December 31 |
   | Winter | January 1 to March 31 |
   | Spring | April 1 to June 30 |

5. Set **Exempt**. If the student is exempt, enter the **Exempt Reason** and go to step 7.
6. Under **Assessment Scoring**, choose **Total Correct** and **Total Error**. Nexus looks up and shows the **Raw Score**, **Standard Score**, **Percentile Rank** and **Descriptive Term** from the governed reference tables.
7. Select **Save Assessment**. The form closes and the history refreshes with the new record.

![The Add Student Assessment form with Assessment Detail and Assessment Scoring.](assets/assessment-add.png "Complete Assessment Detail first, then Assessment Scoring.")

> [!IMPORTANT]
> July and August do not belong to an assessment period. Assessment Date must fall within the current school year. If **No assessment period is available for this date** appears, check the date.

> [!TIP]
> You never type a standard score or descriptive term. They are calculated from the governed reference tables and checked again when you save, so every school scores the same way.

## 🔄 Edit an assessment

Editing is available to Teachers, School Administrators and Data Administrators, within their permitted students and schools. Previous school years are read-only for everyone.

1. Select **View** on the record in **Assessment history**.
2. Select **Edit**. Teachers and School Administrators can edit only records in the current school year and current period. Data Administrators can edit any period within the current school year.
3. Make the change and select **Save Assessment**.

For Teachers and School Administrators, the assessment date must remain in the current period. If a current-year record from another period needs correction, contact a Data Administrator.

If you close the form with unsaved changes, Nexus asks **Discard unsaved changes?** Select **Discard changes** to leave without saving.

## ⚠️ Delete an assessment

Deleting is limited to School Administrator and Data Administrator roles, for records in the current school year only. It can be done in any period of that school year and cannot be undone. Previous-year records cannot be deleted.

1. Select **View** on the record.
2. Select **Delete Assessment**.
3. Read **Confirm Deletion of Record** and confirm. The record is permanently removed from Dataverse and the history refreshes.

> [!WARNING]
> Deletion is permanent. If you are unsure, edit the record instead or ask your school administrator.

## 📊 Check assessment completion

The **Assessments** page shows which students still need an assessment in each period.

1. In the navigation, open **School Administration** and select **Assessments**.
2. Choose the **School**, **Section Group**, **Course Name**, **Teacher** and **Assessment Type**.
3. Choose the period to review. Completion counts appear for the roster.

Which students count towards completion:

| Course | TOSREC required |
|---|---|
| Grades 2 to 10 | Every period |
| ELALIT1 | Winter and Spring only |
| ELA | Not required |

Exempt records count as complete.

![The Assessments completion view showing counts for a class roster by period.](assets/assessment-completion.png "Completion counts for the selected class and period.")

## 📋 TOSREC assessment guidance

TOSREC has a connected scoring form for adding, viewing and editing assessments. Its question-mark button and F1 open this topic in every mode.

1. Complete **Assessment Detail**: Assessment Date, Period and Exempt status. An exempt assessment requires an **Exempt Reason** and does not require scores.
2. For a non-exempt assessment, select **Total Correct** and **Total Error**. Nexus calculates the raw score and looks up the standard score, percentile rank and descriptive term.
3. Review the results before selecting **Save Assessment**. In View mode the fields are read-only; **Edit** and **Delete Assessment** appear only when your role and the record's school year/period permit them.

See [Add a TOSREC assessment](#-add-a-tosrec-assessment) for the full steps, [Edit an assessment](#-edit-an-assessment) for editing rules, and [Delete an assessment](#-delete-an-assessment) for deletion rules.

## 📋 TOSWRF assessment guidance

Saved TOSWRF results show the assessment period, standard score and descriptive term. Select **View** to inspect a saved record.

> [!NOTE]
> Guidance to add: TOSWRF administration, entry fields, scoring and worked examples. Assessment-specific instructions will be added here when reviewed.

## 📋 TOWRE assessment guidance

Saved TOWRE results show the assessment period, standard score and descriptive term. Select **View** to inspect a saved record.

> [!NOTE]
> Guidance to add: TOWRE administration, Real Word and Non Word results, scoring and worked examples. Assessment-specific instructions will be added here when reviewed.

## 📋 CTOPP assessment guidance

Saved CTOPP results show the assessment period, composite score and descriptive term. Select **View** to inspect a saved record.

> [!NOTE]
> Guidance to add: CTOPP administration, entry fields, composite scoring and worked examples. Assessment-specific instructions will be added here when reviewed.

## 📋 LeNS assessment guidance

Saved LeNS results show the assessment period, total performance and descriptive term. Select **View** to inspect a saved record.

> [!NOTE]
> Guidance to add: LeNS administration, entry fields, scoring and worked examples. Assessment-specific instructions will be added here when reviewed.

## 📋 ADLOF assessment guidance

Saved ADLOF results show the assessment month, raw score and descriptive term. Select **View** to inspect a saved record.

> [!NOTE]
> Guidance to add: ADLOF administration, monthly entries, scoring and worked examples. Assessment-specific instructions will be added here when reviewed.

## 📋 NLM assessment guidance

Saved NLM results show the form, standard score and descriptive term. Select **View** to inspect a saved record.

> [!NOTE]
> Guidance to add: NLM administration, form selection, scoring and worked examples. Assessment-specific instructions will be added here when reviewed.

## 📋 CELF-P assessment guidance

Saved CELF-P results show the assessment period, standard score and descriptive term. Select **View** to inspect a saved record.

> [!NOTE]
> Guidance to add: CELF-P administration, entry fields, scoring and worked examples. Assessment-specific instructions will be added here when reviewed.

## 📋 WRAT-5 assessment guidance

Saved WRAT-5 results show the assessment period, standard score and descriptive term in Numeracy and Foundations history. Select **View** to inspect a saved record.

> [!NOTE]
> Guidance to add: WRAT-5 Math Computation administration, entry fields, scoring and worked examples. Assessment-specific instructions will be added here when reviewed.

## 📋 PNSA assessment guidance

Saved PNSA results show the assessment period, weighted score and descriptive term in Numeracy and Foundations history. Select **View** to inspect a saved record.

> [!NOTE]
> Guidance to add: PNSA administration, entry fields, weighted scoring and worked examples. Assessment-specific instructions will be added here when reviewed.

---

*🏫 FVSD Nexus · Fort Vermilion School Division · Staff user guide*
