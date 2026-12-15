---
title: IEP / IPP Annual Plans
description: Opening plan history, creating an annual plan, choosing plan modules, recording plan evidence and finding compiled documents.
type: guide-chapter
status: draft
icon: 🎓
area: user-guide
audience: [teachers, school-administration, student-support]
owner: Scott McKenzie
tags: [nexus, nexus/user-guide, nexus/ipp]
aliases: [IEP / IPP guide, Guide chapter 5]
updated: 2026-12-14
related: ["[[capabilities/ipp/README]]", "[[decisions/adr/0006-modular-annual-student-plans]]", "[[user-guide/03-class-assignments]]"]
chapter: IEP / IPP annual plans
order: 5
nav_title: "5 - IEP / IPP Annual Plans"
---

# 🎓 IEP / IPP Annual Plans

[🏠 Home](../README.md) › [🧑‍🏫 Staff User Guide](README.md) › IEP / IPP Annual Plans

## 🎓 Open a student's plan history

Each student has at most **one annual plan per school year**. The same plan is shown as an IEP or an IPP depending on the modules and goals it contains.

The **Student Program Plans** landing page carries School, Section Group and Teacher from Class Assignments or Student Screeners where those choices are available. Its School year and Plan status stay selected when you leave and return. Shared selections reset when you reload the app, change role or preview user, or enter a new current school year.

1. In [Class Assignments](03-class-assignments.md#-find-your-class), choose a **Foundations** or **Homeroom** section group and open the student.
2. Find **Student IEP / IPP History**. **Current Year** opens first; select **Previous Years** for earlier plans.
3. Each row shows the **Plan**, **School year**, **Grade**, **School** and **Last updated** date. Select **Open** to open a plan.

> [!WARNING]
> If you see **More than one plan exists for the current school year**, the records need to be reconciled before another plan can be created. Contact your school administrator; do not create a workaround plan.

## ✅ Create this year's annual plan

1. In **Student IEP / IPP History**, select **Add IEP / IPP**. The button is only offered when the student has no plan for the current school year.
2. Check the confirmation: the **Student**, **Grade**, **School** and **Class** are shown.
3. Select **Create annual plan**, or **Cancel** to go back without creating anything.

Opening the confirmation never creates a record. Only **Create annual plan** does.

Every new plan starts with these modules:

- **Student Details** and **Screener Results**, always.
- **Student Conditions and Coding**, when the student is SPED coded at the time the plan is created.

![The Create annual plan confirmation showing the student, grade, school and class.](assets/ipp-create.png "Confirm the student and class, then create the annual plan.")

## 🧩 Choose the plan modules

A plan contains only the modules this student needs. The selected modules appear across the top of the plan, in the division's standard order.

1. Select **Manage modules** to open the module catalogue, grouped by area.
2. Select a module to add it to the plan. Added modules show **Included**.
3. Select an included module again to remove it.
4. Select **Manage modules** again to close the catalogue.

- Modules marked **Locked** are required and cannot be removed.
- Selecting a module in the top navigator **opens** it. It does not add or remove it.
- If someone else changes the plan's modules at the same time, Nexus reloads the plan instead of overwriting their change.

![The Manage modules catalogue with included and locked modules.](assets/ipp-modules.png "Add or remove modules; locked modules stay in the plan.")

## 📝 Record evidence in plan sections

Open a module from the navigator to work in it. Each module records its own evidence; you add or edit entries with the button at the top of the section and save them in a side form.

| Module | What you record | Action |
|---|---|---|
| **Student Details** | Consent, support and attendance for each reporting period | **Update Consent and Support** / **Update Attendance** |
| **Screener Results** | Nothing: screener results appear automatically from assessment records | View only |
| **Oral Reading Fluency (ORF)** | Level of reading and words correct per minute, with the change from the previous result | **Add ORF result** |
| **Word Study** | Words Their Way starting and finishing stage and skill for each term | **Add Word Study record** |
| **Empower Reading** | Initial and current goal level and date achieved | Select a goal |
| **Mathematics** / **FMCS Foundations** | Progress against outcomes and goal levels | Select an outcome |
| **Writing Snapshot** | Evidence of writing development, with an optional attached writing sample | **Add writing snapshot** |
| **Teacher Comment and Next Steps** | Comments and next steps for a plan section | **Add comment** |
| **Student Conditions and Coding** | Conditions for the primary SPED category and up to three additional categories | **Update coding and conditions** |
| **Intervention Focus** | Interventions: curriculum, section, type, start date, interventionist and outcome | **Add intervention** |
| **Behaviour Plan** | Dates and rich-text behaviour support sections, with Crisis Management Plan items | **Add Behaviour Plan** |
| **Reflection and Transition** | Successes, effective strategies, ongoing support, recommendations and transition planning | **Add Reflection and Transition Plan** (only when no plan exists) |
| **Signatures** | Signature recipients and their routing order | **Manage signatures** |

> [!NOTE]
> Attendance is entered as a whole-number percentage for each period. Leave a period blank when no value is available yet.

> [!TIP]
> In **Writing Snapshot**, you can exclude a snapshot from the compiled document. It stays in the plan as evidence but is not printed.

## 🧭 Behaviour, reflection and transition

**Behaviour Plan** and **Reflection and Transition** appear under **Complexity**. Open a saved plan with **View** or **Edit**. The rich-text sections start collapsed each time you open a form; select a section heading to expand it. Collapsing a section preserves your unsaved text. Previous school-year plans are available to view.

In a saved Behaviour Plan, the **Crisis Management Plan** section provides **Add Plan Item**. Each item opens in a separate form above the Behaviour Plan and contains Behaviour, Trigger, Effective strategy and Effective consequences. Use the arrows to change presentation order. Deleting an item requires confirmation and does not renumber the other items.

There is only one Reflection and Transition Plan per IPP. Its Add button disappears once a record exists.

In **Compose Plan**, **Details** includes blank fields with placeholders when on and omits blank fields when off. Behaviour Plan always starts a new page. Reflection and Transition has an optional page break when Behaviour Plan is included for printing; when Behaviour Plan is absent or excluded, Reflection's break is required and locked on in both Full and Compressed layouts. Optional breaks are suppressed in Compressed layout.

## 👥 External team members

On **Student Details**, select **Manage external team**, then **Add member**. Choose an eligible external user or enter Full Name and Email Address manually, and select their role. External team members are contacts for the IPP; they are managed separately from plan modules.

From a saved member's **View** or **Edit** form, **Add as signatory** opens the signature form with the member's name and email filled in. The role defaults to **Specialist**, and signing order defaults to the highest current order plus one. Review the fields and save the signature separately.

## ✍️ Manage signatures

The **Signatures** module lists everyone who needs to sign or receive the plan, in routing order.

1. On **Student Details**, select **Manage signatures**, then **Add signature**.
2. Choose the **Recipient Type** and **Signatory Role**, then enter the **Signatory Name** and **Signatory Email**.
3. Set the **Signatory Order**. It controls the DocuSign routing order.
4. Save the recipient. The card shows its order, **Status**, and the **Requested** and **Signed** dates.

When the IPP has a saved DocuSign envelope and request date, select **Check status** to refresh the envelope's request/completion dates and each recipient's requested/signed dates from DocuSign. The cards refresh after the dates save. If the envelope's recipients no longer match the IPP, Nexus stops the update and asks you to review Signatures.

An existing envelope without a **Signature completed date** blocks another signature request. If that saved envelope is incorrect, contact a **System Admin** for correction. A completed envelope does not impose this lock.

> [!IMPORTANT]
> Enter and check parent or guardian contact details carefully. **Routing order is locked after signature requests begin.**

## 📄 Compose a plan

**Compose Plan** builds a PDF from the saved sections selected for the student. Changes in the composer affect this document; they do not edit the source records.

1. Select **Compose Plan** and check the PDF Preview.
2. Use each module's **Print** button to include or exclude it. Student Details stays included.
3. Use **Details** where available to control optional content or blank-field placeholders. The **Button Key** explains the module controls.
4. Choose **Full** or **Compressed** layout. Optional page breaks are suppressed in Compressed; required breaks remain.
5. Use **Filter Between Months** to limit dated ORF, Word Study, Writing Snapshot, Strengths and Teacher Comments entries. Word Study includes overlapping and ongoing records.
6. Review the composed document and select **Save to Plan** to attach that displayed PDF to the IPP. Find it in **Document Management**.

**Save Preferences** stores the module-card choices for your account. **Recall Preferences** applies those saved choices to matching modules for another student. A new composer session starts with its defaults until you recall preferences. These controls do not save changes to the student's evidence records.

Use the question-mark button for help with the composer, or focus a linked control and press **F1**. Close Help to return to the current composition.

## 📄 Manage documents

1. In the plan, select **Document Management**.
2. Use the category filter to find composed plans or uploaded documents.
3. Select a PDF to preview it, then **Download PDF** to download a copy. Other supported attachments are available to download.

To attach another document, select **Upload document** beside **Close**. Enter a required **Title**, an optional **Description**, and choose one file up to 20 MB. Save the upload to attach it to the selected IPP. New uploads appear in the Uploaded category. Existing unmarked documents remain in Composed; the category does not establish whether a PDF has been signed.

To request signatures, select **Get Signatures** beside Download PDF. Review the selected filename, sender, recipients, signing order and messages. Check that the names and signature areas in the PDF match those recipients, then select **Send Signatures**. Opening the review does not send a request. After confirmed sending, Nexus saves the envelope and request dates and locks another request until completion.

If sending is interrupted, retry from the same review to recover its retained envelope. Do not start a separate request. Sending currently requires the connected DocuSign sender to match your signed-in account; individual-user and Principal fallback configuration is needed for other staff.

To create an exported plan, open **Compose Plan**, check the preview and select **Save to Plan**. The PDF is attached to the current IPP and appears in **Document Management**.

> [!NOTE]
> The **Save** button inside the PDF viewer saves a local copy to your computer. It may suggest the filename `content.pdf`; enter a recognisable filename before saving. Saving from the viewer does not update the document attached to the IPP. Use **Save to Plan** in **Compose Plan** to attach a newly composed version.

---

*🏫 FVSD Nexus · Fort Vermilion School Division · Staff user guide*
