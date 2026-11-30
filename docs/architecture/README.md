---
title: Architecture
description: FVSD Nexus is a custom user experience over FVSD's existing Microsoft data and identity platforms.
type: hub
status: current
icon: 🏗️
area: architecture
audience: [architects, developers, leadership]
owner: Scott McKenzie
tags: [nexus, nexus/architecture]
aliases: [Architecture hub]
updated: 2026-11-05
---

# 🏗️ Architecture

[🏠 Home](../README.md) › Architecture

FVSD Nexus is a custom user experience over FVSD's existing Microsoft data and identity platforms.

## 🗺️ Architecture documents

- [Overview](overview.md)
- [Data and integrations](data-and-integrations.md)
- [PASI connector](pasi-connector.md)
- [Data governance and agent integration](purview-governance.md): OneLake catalog and Purview protection
- [Copilot and agent interoperability](copilot-interoperability.md)
- [App-native document and PDF generation](document-generation.md)
- [Identity, licensing, and security](identity-licensing-security.md)
- [Residency and platform options](residency-and-platform-options.md)

## 💡 Core premises

1. Dataverse is the operational truth store.
2. The Fabric semantic model is the governed analytical layer.
3. Users access interactive data with named identities and delegated tokens.
4. Backend and destination-service authorization are authoritative.
5. Canadian data residency is a non-negotiable production boundary.
6. Existing stable structures and calculations are reused.
7. Operational confirmation comes from Dataverse; Fabric analytics update asynchronously.
8. Nexus is the Azure application; Microsoft Foundry provides its approved AI, API, service, evaluation, agent, toolbox, and MCP component plane.

Material changes to these premises should be recorded in an [architecture decision record](../decisions/adr/README.md).

---

*🏫 FVSD Nexus · Fort Vermilion School Division · Architecture*
