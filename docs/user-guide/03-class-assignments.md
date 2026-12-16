---
title: Class Assignments
description: Finding your class and students, how section groups change what you see, and working from a student's record.
type: guide-chapter
status: draft
icon: 🏫
area: user-guide
audience: [teachers, school-administration, student-support]
owner: Scott McKenzie
tags: [nexus, nexus/user-guide, nexus/class-assignments, nexus/profiles]
aliases: [Class Assignments guide, Guide chapter 3]
updated: 2026-12-16
related: ["[[capabilities/assessments/README]]", "[[user-guide/04-assessments]]", "[[user-guide/05-iep-ipp]]"]
chapter: Students and classes
order: 3
nav_title: "3 - Class Assignments"
---

# 🏫 Class Assignments

[🏠 Home](../README.md) › [🧑‍🏫 Staff User Guide](README.md) › Class Assignments

## 🏫 Find your class

Class Assignments is where you find a class roster and open a student. Assessment history, assessment entry and annual plans all start from here.

The question-mark Help button beside the section count opens this guidance. After you open a teacher section, that same button beside the student count opens **Open a student** guidance for the roster and student record.

1. In the navigation, open **School Administration** and select **Class Assignments**.
2. In **Filters**, check **School**. Your assigned school may already be selected. If the panel says **Select a School**, choose one first to enable **Section Group**. If you work at more than one school, choose the school you need.
3. Choose a **Section Group**: **Literacy**, **Numeracy**, **Foundations** or **Homeroom**.
4. Choose a **Course Name**, then a **Teacher**. The teacher sections that match appear as you narrow the choices.
5. Select a teacher section to load its current student roster under **Assigned students**.

![The Classroom Assignment Filters with School, Section Group, Course Name, Teacher and Student.](assets/class-filters.png "Work down the filters: school, section group, course, teacher.")

> [!TIP]
> Nexus waits until you choose a Section Group before it looks up courses and teachers. If the Course Name list is empty, check the Section Group first.

## 📄 Class Assignment reporting

Select **Reporting** at the top of Class Assignments to open the report workspace. **PDF Preview** is on the left and **Report Options** is on the right.

The first filters are **Report Type**, **School**, **Section Group**, **Course Name** and **Teacher**. They start from Class Assignments. **Course Name** appears only for Literacy and Numeracy. The teacher section stays in the report context and has no visible filter; the school year is locked to the current year. Your assigned school and teacher restrictions still apply.

For **Report Card**, below the divider choose **Period**, **Assessment Group** and **Assessment Type**, then select **Get Results**. These selectors become available after a teacher is selected. Each supports **All**, **Clear**, or several individual choices. Groups are **TOSREC**, **TOSWRF**, **TOWRE**, **WRAT-5** and **CTOPP**, where configured for the current school year in the selected school's Testing Matrix. Types come from the assessment reference table and follow those groups. CTOPP starts with Phonological Awareness (PA); choose other types or **All** to include subtests. Changing the groups restores this default within those groups.

A result query must be limited to one teacher section. The filters resolve that section automatically, or retain the section you opened in Class Assignments. If the choices still match several sections, open the intended section in Class Assignments before opening Reporting. School-wide queries are not available.

**Grade** and **Student** appear only after Get Results succeeds. Grades come from the assigned students who have matching results. Selecting grades narrows the student choices; both filters recompose the PDF from the loaded results without another assessment query. A student opened in Class Assignments is selected if that student has matching results. **Download PDF** saves the PDF currently shown in the preview.

You can adjust the report filters without changing Class Assignments behind the dialog. Changing a school or section group clears dependent choices. Changing any filter above Get Results clears the loaded results and hides Grade and Student until you select Get Results again.

Close Reporting to return to your class or student. Opening it again starts from the current Class Assignments selections.

Choose **Completions Report** for a landscape class checklist. Its **Period** and **Assessment** filters support All or several choices. Assessment choices include every assessment configured for the current year and section curriculum in the Testing Matrix; Foundations and Homeroom include configured Literacy and Numeracy assessments. Assessments not running this year are omitted. The current period is selected initially when an assessment period is in progress.

Select **Get Results** to include the whole class. There are no Grade or Student filters for Completions. Students are grouped by grade and listed alphabetically within each grade. Each period starts on a fresh page; large classes continue onto further pages with the grade and assessment column headings repeated. The report shows one column per assessment group, without subtests. A green check means a saved submission, a red cross means a required submission is absent, and **N/A** means the assessment is not required for that student's grade and period, or the student has a saved exemption. Monthly ADLOF submissions count within their recorded period.

> [!NOTE]
> Loaded results are available for 15 minutes. If they expire, select **Get Results** again. Some CTOPP types still need their dataset mapping and are identified in the preview and PDF when selected; their results are not silently substituted from another score.

The report uses the Program Plan masthead and footer with a report title. Each student starts on a separate page, with their name and details in the body, followed by Literacy and Numeracy. Assessment titles and descriptions come from the assessment reference table. TOWRE components and CTOPP subtests are indented; CTOPP PA appears last as **(Composite)**, and other CTOPP subtests use **(Sub Test)**. Result colours use the saved descriptive-term definitions.

Every loaded result for a selected student is retained, including multiple saved results in the same period. The renderer checks that the entire student block fits on one page. If an exceptional set cannot fit, it returns an explicit layout error instead of cutting off or dropping results.

## ❓ Class Assignment filters

Use the filters from top to bottom to find the teacher section and student you need. Select the question-mark **Help** icon beside **Filters** to open this guidance without losing your current selections.

The compact help panel opens on the right so you can continue using Filters on the left. It stays open while you make selections or open a teacher's roster. Use its two-arrow button to move it to the other side, or **Open guide** to browse more topics.

If contextual icons are hidden, use the blue **Context help** switch beside **Help** in the application header to show them again. You can also focus a filter and press **F1**.

| Filter | How it works |
|---|---|
| **School** | Your assigned school may already be selected. If no school is selected, choose a permitted school first. |
| **Section Group** | Becomes available after you select a school. Choose the group for the work you need to do. |
| **Course Name** | Becomes available after you choose a section group. Leave **All course names** selected to see every available course, or choose one to narrow the list. |
| **Teacher** | Leave **All teachers** selected to see all matching teacher sections, or choose a teacher. For teachers whose scope is locked to their own assignment, this choice is set automatically and cannot be changed. |
| **Student** | Appears after you open a teacher section. Choose a student here or select their roster card. |

Grey dropdowns are unavailable until their preceding choices are made, while options are loading, or because the choice is fixed by your role. Changing **School** or **Section Group** clears dependent selections. Changing **Course Name** refreshes the available teachers.

**Reset filters** appears when a filter differs from its default. It restores your default school and clears the remaining choices. Closing help leaves your selections unchanged. You can also focus a filter and press **F1** to open this topic; Section Group has its own specific guidance.

When you switch between **Class Assignments**, **Student Screeners** and **Student Program Plans**, your **School**, **Section Group** and **Teacher** carry across where available. **Course Name** also carries between Class Assignments and Student Screeners. A choice that the destination does not support is cleared there without changing the page you came from.

Returning to Class Assignments keeps your selected class and student unless you changed the shared filters elsewhere. Screeners keeps its Assessment Period, and Program Plans keeps its School year and Plan status. Selections last until you reload or leave the signed-in session; changing role, preview user or the current school year starts a fresh set of selections.

**Student Connectivity** shares **School only** with these pages. Its locked Homeroom context, Teacher and Survey Period stay local. Returning at the same school preserves this page's class filters; changing school clears dependent selections. See [Student Connectivity filters](07-student-connectivity.md#-student-connectivity-filters).

## 🧩 What each section group shows

The section group you choose decides which histories and actions open for a student.

| Section group | Assessment history and entry | IEP / IPP annual plans |
|---|---|---|
| **Literacy** | Literacy assessments | Not shown here |
| **Numeracy** | Numeracy assessments | Not shown here |
| **Foundations** | Literacy and numeracy assessments | Plan history and new plans |
| **Homeroom** | Not shown | Plan history and new plans |

If you are looking for a student's annual plan, open them from a **Foundations** or **Homeroom** section.

## 👤 Open a student

Each student card shows the student's name, grade, date of birth, gender and SPED coding.

1. Find the student in **Assigned students**, or pick them from the **Student** filter.
2. Select the student card. The roster is replaced by that student's record, with the panels for your section group:
   - **Assessment completion** and **Assessment history** for Literacy, Numeracy and Foundations sections.
   - **Student IEP / IPP History** for Foundations and Homeroom sections.
   - **Student Connectivity History** for Foundations and Homeroom only. In Foundations it follows Assessment History; in Homeroom it follows Program Plan History. Current Year and Previous Years show saved surveys, calculated BES score and BES concern. Use **View** to open a read-only survey.
3. To go back, select **Back to class list**. The full roster returns and the history resets to **Current Year**.

![A selected student's record with assessment completion, assessment history and IEP / IPP history.](assets/student-record.png "A selected student, with the panels for a Foundations section.")

> [!NOTE]
> **Not coded** under SPED means no SPED category is recorded for the student. **Grade not recorded** means PowerSchool has not supplied a grade.

## 🔄 Reset or change filters

- Changing **School** or **Section Group** clears the choices beneath it, because the courses and teachers depend on it.
- **Reset filters** appears only when a filter differs from its default. Select it to restore your default school and clear the remaining choices.
- If **No teacher sections match these filters** appears, widen the **Course Name** or **Teacher** choice.

## 🔌 Reconnect Microsoft services

Sometimes your Nexus sign-in is still valid but the connection Nexus uses to read Dataverse on your behalf has expired.

1. When you see **Reconnect your Microsoft session**, select **Reconnect Microsoft services**.
2. Sign in again if asked. Nexus returns you to the same page.

This is expected after a long session and does not mean anything has been lost.

---

*🏫 FVSD Nexus · Fort Vermilion School Division · Staff user guide*
