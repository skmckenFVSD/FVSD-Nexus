---
title: Front Matter
description: The YAML properties every FVSD Nexus documentation page carries, so the docs work as an Obsidian vault and feed the guide and deck builds.
type: standard
status: confirmed
icon: 🏷️
area: standards
audience: [maintainers]
owner: Scott McKenzie
tags: [nexus, nexus/standards, nexus/obsidian]
aliases: [YAML front matter, Obsidian properties, Page properties]
updated: 2026-11-17
related: ["[[standards/README]]", "[[CONTRIBUTING]]"]
---

# 🏷️ Front Matter

[🏠 Home](../README.md) › [📐 Standards](README.md) › Front Matter

**Status:** 🔵 Confirmed — validated by `npm run docs:check`.

Every markdown page in `docs/` starts with YAML front matter. Obsidian shows it as **Properties** and can query it with Bases or Dataview; GitHub shows it as a small table at the top of the page; the builds read it to decide titles, order and output.

## 🗃️ Opening the vault

Open the **`docs/`** folder as an Obsidian vault. Its `.obsidian/` settings are committed so links stay as relative markdown links (which GitHub understands) rather than wikilinks, and new attachments go beside the note that uses them. Personal workspace files are ignored by git.

Wikilinks are used only **inside front matter** (`related`), written as paths from the vault root, for example `"[[architecture/overview]]"`. They give Obsidian a link graph without changing how pages read on GitHub.

## 🧩 Properties

| Property | Required | Type | Values and notes |
|---|---|---|---|
| `title` | Yes | text | Title Case: capitalise main words; keep short words (and, of, the, to, for…) lower-case unless first. Matches the H1 without its icon. ADR and deck titles keep their own form. |
| `description` | Yes | text | One sentence, under about 200 characters. Used in Obsidian search and HTML meta descriptions. |
| `type` | Yes | text | `hub`, `overview`, `capability`, `architecture`, `adr`, `decision-register`, `delivery`, `design-system`, `governance`, `philosophy`, `reference`, `standard`, `template`, `guide`, `guide-chapter`, `guide-review`, `deck`, `presentation`, `contributing` |
| `status` | Yes | text | `current`, `confirmed`, `proposed`, `open`, `accepted`, `superseded`, `draft` |
| `icon` | Yes | text | The page's registered emoji, also used in its H1. |
| `area` | Yes | text | The top-level folder: `architecture`, `capabilities`, `decisions`, `delivery`, `design-system`, `governance`, `philosophy`, `presentation`, `reference`, `standards`, `user-guide`, or `docs` for root pages. |
| `audience` | Yes | list | Who the page is written for, e.g. `leadership`, `architects`, `developers`, `staff`, `maintainers`. |
| `owner` | Yes | text | Accountable person. |
| `tags` | Yes | list | Always `nexus`, plus the area tag (`nexus/architecture`, `nexus/user-guide`…) and any [topic tags](#-topic-tags) the page covers. Every tag sits under `nexus/`; no loose tags. |
| `updated` | Yes | date | `YYYY-MM-DD` of the last meaningful content change. |
| `related` | No | list | Wikilinks to closely related pages. Keep them two-way: when page A lists B, B lists A, unless B already links to A in its body. A section README is not listed on pages in its own folder; the breadcrumb links it. |
| `aliases` | Recommended | list | One to three other names people use: acronyms, everyday names, e.g. `ADR-0003`, `IEP`, `TOSREC`. Do not repeat the title, and do not reuse another page's alias. Obsidian matches links and search on these. |
| `chapter`, `order` | Guide chapters | text, number | Navigation group label and position in the staff guide. |
| `nav_title` | Guide chapters | text | Display name in Obsidian's file explorer, graph and tabs, as `<order> - <title>`, e.g. `4 - Assessments`. Other pages fall back to `title`. File names stay as they are, so links and GitHub folder READMEs keep working. |
| `guide` | Guide README | object | Guide title, launch URL and chapter order. |
| `deck` | Decks | object | Output folder, presenter and social-preview metadata. |
| `publish` | No | boolean | `false` keeps a page out of every generated output. |

## 🗃️ Topic tags

Topic tags connect pages about the same subject across areas, so one tag brings together the capability, its architecture, its ADRs and its staff guide chapter. Use only these; add a new one here before using it.

| Tag | Use on pages about |
|---|---|
| `nexus/assessments` | Assessment entry, TOSREC, screeners and completion |
| `nexus/class-assignments` | Class Assignments, section groups and class lists |
| `nexus/ipp` | IEP / IPP annual plans, plan modules and compiled plan documents |
| `nexus/interventions` | Intervention tracking and Intervention Focus |
| `nexus/profiles` | School and student profiles and the student record |
| `nexus/analytics` | Leadership analytics, the semantic model and measures |
| `nexus/pasi` | PASI and provincial exchange |
| `nexus/identity` | Sign-in, Entra ID, roles, licensing and delegated access |
| `nexus/administration` | Settings and platform administration |
| `nexus/data` | Dataverse, Fabric and the data platform |
| `nexus/governance` | The OneLake catalog, Purview protection and data governance |
| `nexus/privacy` | FOIP, privacy controls and student information |
| `nexus/residency` | Canadian data residency and platform options |
| `nexus/copilot` | Copilot, Microsoft Foundry, agents and Work IQ |
| `nexus/brand` | Brand, palette, iconography and imagery |
| `nexus/diagrams` | Diagram conventions |
| `nexus/obsidian` | The Obsidian vault and documentation tooling |

## 📝 Example

```yaml
---
title: Assessment Entry and Scoring
description: Class Assignment, TOSREC lifecycle and the shared assessment adapter pattern.
type: capability
status: current
icon: 📋
area: capabilities
audience: [leadership, product, architects]
owner: Scott McKenzie
tags: [nexus, nexus/capabilities, nexus/assessments]
aliases: [Assessments, TOSREC]
updated: 2026-11-12
related: ["[[architecture/data-and-integrations]]", "[[user-guide/04-assessments]]"]
---
```

## 🔄 Status in front matter and body

`status` is the page's overall position for filtering. The body still opens with a `**Status:**` line that explains it in words, because a reader on GitHub or SharePoint should not need to read properties to know whether something is real.

| `status` | Body marker | Meaning |
|---|---|---|
| `current` | 🟢 | Implemented and available in the active build. |
| `confirmed` | 🔵 | Agreed premise, constraint or scheduled work. |
| `accepted` | 🟢 | An ADR that is in force. |
| `proposed` | 🟠 | Intended direction that still needs approval or design. |
| `open` | ⚪ | Unresolved decision, dependency or requirement. |
| `draft` | 🟠 | Content written but not yet reviewed for publication. |
| `superseded` | ⚪ | Replaced; link to the replacement. |

---

*🏫 FVSD Nexus · Fort Vermilion School Division · Documentation standards*
