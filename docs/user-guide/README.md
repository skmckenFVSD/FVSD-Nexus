---
title: FVSD Nexus Staff User Guide
description: Source of the staff user guide. Each chapter is markdown; the guide build exports the full HTML guide and the same content for in-app contextual help.
type: guide
status: draft
icon: 🧑‍🏫
area: user-guide
audience: [staff, school-leaders, executive, support]
owner: Scott McKenzie
tags: [nexus, nexus/user-guide]
aliases: [Nexus user guide, Staff guide, User guidance]
updated: 2026-12-16
related: ["[[user-guide/review-notes]]", "[[capabilities/README]]", "[[standards/brand-and-voice]]", "[[CONTRIBUTING]]"]
guide:
  output: user-guide
  title: FVSD Nexus
  subtitle: Clear steps for finding your students, reading governed analytics, recording assessments and building annual plans.
  eyebrow: FVSD · Staff user guide
  wordmark_sub: Fort Vermilion School Division · Staff user guide
  launch_url: https://app-fvsd-insights-iwmpkez4.azurewebsites.net/
  launch_label: Open FVSD Nexus
  status_note: Working draft · Updated alongside Nexus screens · Screenshots being added
  draft: true
  search_placeholder: Try TOSREC or signatures
  chapters:
    - 01-getting-started.md
    - 02-leadership-analytics.md
    - 03-class-assignments.md
    - 04-assessments.md
    - 05-iep-ipp.md
    - 06-settings-and-support.md
    - 07-student-connectivity.md
---

# 🧑‍🏫 FVSD Nexus Staff User Guide

[🏠 Home](../README.md) › Staff User Guide

This folder is the **single source** of the FVSD Nexus staff guide and contextual help. Staff never read these files directly: the guide build turns them into one self-contained HTML guide for SharePoint and copies the same generated guide into the application help assets. Contextual help opens a selected topic from that document; it does not keep a separate set of instructions.

> [!IMPORTANT]
> Update the guide **in the same change** that alters a screen, label or rule in the app. The markdown is reviewed with the code; the HTML is rebuilt from it.

## 🗺️ Chapters

| # | Chapter | Covers | Who it is for |
|---|---|---|---|
| 1 | [Getting started](01-getting-started.md) | Signing in, navigation, roles and what is coming | Everyone |
| 2 | [Leadership analytics](02-leadership-analytics.md) | Analysis context, focus area, signals, school comparison, charts | Executive, school leaders |
| 3 | [Class Assignments](03-class-assignments.md) | Finding a class and student, section groups, the student record | Teachers, school administration, support staff |
| 4 | [Assessments](04-assessments.md) | Assessment history, adding, editing and deleting TOSREC, completion monitoring | Teachers, school administration |
| 5 | [IEP / IPP annual plans](05-iep-ipp.md) | Plan history, creating a plan, modules, plan sections, documents | Foundations and homeroom teachers, school administration |
| 6 | [Settings and support](06-settings-and-support.md) | Your role and assignment, connections, reconnecting, getting help | Everyone |
| 7 | [Student Connectivity](07-student-connectivity.md) | Homeroom wellness survey completion, Fall/Spring periods and viewing saved responses | Teachers, school administration |

Before publishing, work through the [review notes](review-notes.md). They list everything this draft could not confirm from the code alone.

## 🔄 How the guide is built

```mermaid
flowchart LR
    SRC["📝 Chapter markdown<br>docs/user-guide/*.md"]
    MAP["🗺️ Screenshot map<br>assets/screenshots.yml"]
    IMG["🖼️ Screenshots<br>assets/*.png"]
    BUILD["⚙️ Guide build<br>npm run docs:guide"]
    OUT["📦 SharePoint package<br>publish/user-guide/"]
    SP["🏫 SharePoint<br>staff site"]

    SRC --> BUILD
    MAP --> BUILD
    IMG --> BUILD
    BUILD --> OUT
    OUT -->|upload index.html + assets| SP

    classDef source fill:#EAF3FF,stroke:#4A90E2,color:#071940
    classDef build fill:#071940,stroke:#4A90E2,color:#F4F7FC
    classDef out fill:#EFFAF3,stroke:#17633A,color:#17633A
    class SRC,MAP,IMG source
    class BUILD build
    class OUT,SP out
```

1. Edit a chapter. Each `##` heading becomes one guide topic; its first paragraph becomes the topic introduction.
2. Add or replace screenshots in [`assets/`](assets/) and describe them, with any numbered markers, in [`assets/screenshots.yml`](assets/screenshots.yml).
3. Run `npm run docs:guide` from `tools/docs/`. The guide is written to `publish/user-guide/index.html` with its `assets/` folder and topic index. The same document, index and assets are copied to `src/FVSDNexus.Web/public/help/` for the app. Commit those generated outputs with the source change. The docs check also rebuilds them.
4. Upload `index.html` and `assets/` together to the SharePoint location, keeping the folder name.

Help bindings live in `src/FVSDNexus.Web/src/helpTopics.ts`. The application header opens the current screen topic; help buttons and `data-help-topic` on controls support specific topics and F1. Shared Dialog accepts `helpTopic` for forms rendered outside the page container. Topic IDs are validated against the generated index, and source hashes detect stale guide builds. New screens and controls gain bindings during each consistency pass.

## Printable guide

**Printable PDF** is available in the full guide and the contextual-help footer. It downloads the complete guide, including when help is displaying a single topic. Staff must be signed in to Nexus. The SharePoint copy links to the configured Nexus application for this download.

PDFsharp/MigraDoc reads the same packaged guide HTML and local assets used by contextual help. The print layout provides a cover, clickable contents, chapter and topic headings, page numbers, steps, tables and screenshots. It does not reproduce the browser navigation or run the guide's scripts. Missing screenshots retain labelled placeholders, and draft status carries into the PDF. Replace the original guide's wording and screenshots in the source chapters and screenshot map, then rebuild both outputs together.

The server caches one PDF and regenerates it when the packaged HTML or asset file metadata changes. A Development-only proof command generates the current guide using the configured PDF licence without signing in or reading student records:

```powershell
dotnet run --project src/FVSDNexus.Api --launch-profile http -- --pdf-user-guide <output-file.pdf>
```

The writing conventions (steps, callouts, screenshots and markers) are in [Writing guide topics](../standards/writing-guide-topics.md).

---

*🏫 FVSD Nexus · Fort Vermilion School Division · Staff user guide*
