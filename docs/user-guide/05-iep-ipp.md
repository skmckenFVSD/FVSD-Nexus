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
updated: 2026-12-11
related: ["[[capabilities/ipp/README]]", "[[decisions/adr/0006-modular-annual-student-plans]]", "[[user-guide/03-class-assignments]]"]
chapter: IEP / IPP annual plans
order: 5
nav_title: "5 - IEP / IPP Annual Plans"
---

# 🎓 IEP / IPP Annual Plans

[🏠 Home](../README.md) › [🧑‍🏫 Staff User Guide](README.md) › IEP / IPP Annual Plans

## 🎓 Open a student's plan history

Each student has at most **one annual plan per school year**. The same plan is shown as an IEP or an IPP depending on the modules and goals it contains.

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
| **Student Details** | Attendance for each reporting period | **Update attendance** |
| **Screener Results** | Nothing: screener results appear automatically from assessment records | View only |
| **Oral Reading Fluency (ORF)** | Level of reading and words correct per minute, with the change from the previous result | **Add ORF result** |
| **Word Study** | Words Their Way starting and finishing stage and skill for each term | **Add Word Study record** |
| **Empower Reading** | Initial and current goal level and date achieved | Select a goal |
| **Mathematics** / **FMCS Foundations** | Progress against outcomes and goal levels | Select an outcome |
| **Writing Snapshot** | Evidence of writing development, with an optional attached writing sample | **Add writing snapshot** |
| **Teacher Comment and Next Steps** | Comments and next steps for a plan section | **Add comment** |
| **Student Conditions and Coding** | Conditions for the primary SPED category and up to three additional categories | **Update coding and conditions** |
| **Intervention Focus** | Interventions: curriculum, section, type, start date, interventionist and outcome | **Add intervention** |
| **Signatures** | Signature recipients and their routing order | **Add signature** |

> [!NOTE]
> Attendance is entered as a whole-number percentage for each period. Leave a period blank when no value is available yet.

> [!TIP]
> In **Writing Snapshot**, you can exclude a snapshot from the compiled document. It stays in the plan as evidence but is not printed.

## ✍️ Manage signatures

The **Signatures** module lists everyone who needs to sign or receive the plan, in routing order.

1. Open the **Signatures** module and select **Add signature**.
2. Choose the **Recipient Type** and **Signatory Role**, then enter the **Signatory Name** and **Signatory Email**.
3. Set the **Signatory Order**. It controls the DocuSign routing order.
4. Save the recipient. The card shows its order, **Status**, and the **Requested** and **Signed** dates.

When the IPP has a saved DocuSign envelope and request date, select **Check status** to refresh the envelope's request/completion dates and each recipient's requested/signed dates from DocuSign. The cards refresh after the dates save. If the envelope's recipients no longer match the IPP, Nexus stops the update and asks you to review Signatures.

An existing envelope without a **Signature completed date** blocks another signature request. If that saved envelope is incorrect, contact a **System Admin** for correction. A completed envelope does not impose this lock.

> [!IMPORTANT]
> Enter and check parent or guardian contact details carefully. **Routing order is locked after signature requests begin.**

## 📄 Find compiled documents

1. In the plan, select **Exported Plans** to open the **Annual plan files** panel.
2. Select a document to preview it.
3. Select **Download PDF** to download a copy.

To request signatures, select **Get Signatures** beside Download PDF. Review the selected filename, sender, recipients, signing order and messages. Check that the names and signature areas in the PDF match those recipients, then select **Send Signatures**. Opening the review does not send a request. After confirmed sending, Nexus saves the envelope and request dates and locks another request until completion.

If sending is interrupted, retry from the same review to recover its retained envelope. Do not start a separate request. Sending currently requires the connected DocuSign sender to match your signed-in account; individual-user and Principal fallback configuration is needed for other staff.

To create an exported plan, open **Compose Plan**, check the preview and select **Save to Plan**. The PDF is attached to the current IPP and appears in **Exported Plans**.

> [!NOTE]
> The **Save** button inside the PDF viewer saves a local copy to your computer. It may suggest the filename `content.pdf`; enter a recognisable filename before saving. Saving from the viewer does not update the document attached to the IPP. Use **Save to Plan** in **Compose Plan** to attach a newly composed version.

---

*🏫 FVSD Nexus · Fort Vermilion School Division · Staff user guide*
