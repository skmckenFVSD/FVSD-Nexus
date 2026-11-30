---
title: Glossary
description: Add terms when they become important to understanding product behaviour. Do not use the glossary to define rules that belong in a capability or architecture document.
type: reference
status: current
icon: 📚
area: reference
audience: [staff, architects, developers]
owner: Scott McKenzie
tags: [nexus, nexus/reference]
aliases: [Terms, Definitions]
updated: 2026-11-05
related: ["[[reference/pasi-resources]]", "[[reference/purview-resources]]", "[[standards/brand-and-voice]]"]
---

# 📚 Glossary

[🏠 Home](../README.md) › Glossary

| Term | Meaning in FVSD Nexus |
|---|---|
| Assessment Group | A governed grouping such as TOSREC, TOWRE, or CTOPP used to select analytical or operational content. |
| Canvas App | The existing Power Apps assessment-entry application using stable Dataverse structures. |
| Cohort Group | The `Term` table label used to group descriptive terms into Foundation and Curriculum. |
| CTOPP | An assessment used in applicable contexts, including Kindergarten. Exact operational scoring specification remains to be documented. |
| Dataverse | The authoritative operational data platform for assessment, IPP, reference, and related records. |
| Descriptive Term | A score classification such as Very Poor, Poor, Average, or Good, governed by reference data. |
| Fabric RLS | Row-level security enforced when the signed-in user's identity queries the Fabric semantic model. |
| Foundation | Cohort group replacing the previous Below Average group label. |
| Product build | The approved implementation of Nexus, delivered through phased scope and evidence-based release gates. |
| IPP | Individual Program Plan. |
| Nexus experience role | A role used to adapt navigation and UX. It cannot grant destination-service permission. |
| OneLake catalog | The Fabric catalog for discovering and governing data: meaning, ownership, endorsement, domains, lineage, security and protection, across Fabric, Azure and connected third-party sources. FVSD's governance catalogue ([ADR-0008](../decisions/adr/0008-onelake-catalog-governance-purview-protection.md)). Catalog access never grants access to the underlying data. |
| OneLake link | The established Dataverse-to-Fabric integration used to make operational data available analytically. |
| PASI | Provincial Approach to Student Information, Alberta Education's provincial student-information services and contracts. |
| PASI client certificate | A certificate registered with Alberta Education and used by a PASI client for system authentication. It is separate from a Nexus user's interactive Entra identity. |
| `CallerInfo` | PASI request context that identifies the calling system/user context and the school, school authority, or organization represented for the service call. |
| `PASICoreVersion` | PASI's optimistic-concurrency version used to detect stale updates and coordinate synchronization. |
| Core Alert | A PASI business-status condition such as an error, warning, or advice that may require operational attention or acknowledgement. |
| Period | Fall, Winter, or Spring. Summer is not an active assessment period. |
| Power Apps Premium | Per-user Power Apps licence proposed as a fallback if pay-as-you-go metering is unsuitable. |
| Protection scope | A Microsoft Purview policy result describing whether and how a known user's application activity should be evaluated. |
| Purview | Microsoft's data security and compliance solution: sensitivity labels, DLP, audit, retention and risk. At FVSD it is the protection layer, not the catalogue. |
| Purview Data Map / Unified Catalog | Purview Data Governance capabilities for metadata, domains and data products. ⚪ **Retiring**: support ends November 12, 2027; replaced by the OneLake catalog and not used for new FVSD work. |
| `processContent` | A Microsoft Graph Purview operation used by a policy-aware application to evaluate approved text or file activity for a known user and action. |
| PR | Percentile Rank. |
| RLS | Row-level security. |
| SS | Standard Score. |
| TOSREC | Test of Silent Reading Efficiency and Comprehension. Scoring uses correct minus incorrect followed by a grade, period, and raw-score reference lookup. |
| TOSWRF | Test of Silent Word Reading Fluency. Scoring uses chronological age, period, and raw score. |
| TOWRE | Test of Word Reading Efficiency. Scoring includes SWE/RW, PDE/NW, and a composite lookup chain. |
| Truth store | The authoritative system in which operational records are created and maintained; Dataverse for Nexus. |
| WRAT-5 | Wide Range Achievement Test, Fifth Edition. The documented scoring pattern currently covers Math Computation. |

Add terms when they become important to understanding product behaviour. Do not use the glossary to define rules that belong in a capability or architecture document.

---

*🏫 FVSD Nexus · Fort Vermilion School Division · Reference*
