---
title: Docusign shared-account MCP connection
description: Server-side OAuth and MCP connection for the designated Nexus signature account.
type: architecture
status: confirmed
icon: ✍️
area: architecture
audience: [architects, developers]
owner: Scott McKenzie
tags: [nexus, nexus/ipp, integrations]
updated: 2026-12-07
---

# 🔗 Docusign shared-account MCP connection

Nexus connects to Docusign from the API using a single designated account. The connection does not follow the current Nexus user and does not reuse an Entra access token as a Docusign token. The account-level integration is separate from the individual IPP's designated in-person signing account. Administrative setup is available to the real configured Nexus developer identity under **Security and access → Access overview → Docusign connection**; simulated roles cannot grant access.

## 🔗 Current implementation

- Production MCP endpoint: `https://mcp.docusign.com/mcp`; demo: `https://mcp-d.docusign.com/mcp`.
- Authorization Code with PKCE, protected state, browser correlation, and server-held refresh tokens. The initial connection requires the designated Docusign account's consent. Existing Docusign SSO can handle that sign-in; Entra authentication alone cannot replace this consent.
- Administrative connection/test actions require the integration request header and accept only the API's own origin or the configured callback's public origin. This supports the local Vite reverse proxy and deployed proxies that change the backend Host header; arbitrary forwarded-host headers do not establish trust.
- The API validates the designated email and membership in the configured Docusign account. A configured Docusign user ID adds an explicit subject check; an established authorization-code connection also pins the saved subject on reconnect.
- One encrypted shared connection is stored outside the repository. ASP.NET Data Protection protects its contents; credentials are not stored in user cookies or returned to the browser. Token refresh is serialized within the API process, and rotated refresh tokens are persisted atomically.
- MCP uses Streamable HTTP initialization, initialized notification, session/version headers, JSON or SSE responses, and paginated `tools/list` discovery. The connection test only discovers tools; it does not call tools, send envelopes, or mutate agreements.
- MCP JSON-RPC request bodies are buffered with an explicit content length because the production gateway rejects chunked bodies with HTTP 411. HTTP failures identify the status and failing protocol step without returning vendor bodies or credentials.
- Local operator diagnostics support discovery (`dotnet run --project src/FVSDNexus.Api -- --docusign-mcp-tools`) and a single read-only envelope status check (`--docusign-envelope-status <id>`). The latter calls only MCP `getEnvelope` with the configured account ID and requested envelope ID. An explicit `--docusign-envelope-api-status <id>` alternative reads the standard eSignature REST API at the verified account base URI. Output includes status and dates only, excluding document and recipient metadata. These CLI diagnostics are limited to Development and never expose an arbitrary tool-call endpoint.
- Live verification on 2026-12-07 confirmed successful OAuth/userinfo and MCP discovery (30 tools). MCP `getEnvelope` returned a separate MCP-specific production approval requirement; successful API go-live does not satisfy it. A read-only eSignature API check succeeded for the user-supplied test envelope. No live envelope was changed.
- The existing authorized Student IPP envelope tracking remains separate. Sending, automatic envelope-status polling, Dataverse workflow updates, and completion/reset orchestration are not implemented by this connection setup.

## 🔗 Register and connect

1. Create an Integration Key named **FVSD Nexus** in the [Docusign Developer Console](https://devconsole.docusign.com/). Use the Confidential Authorization Code flow with PKCE and generate a client secret.
2. Register the exact local callback: `http://localhost:5173/api/integrations/docusign/callback`. Add the deployed Nexus HTTPS callback separately when preparing deployment.
3. Record the designated user's Docusign account ID and optionally their Docusign user ID. These are Docusign identifiers, not Entra tenant/object IDs. `AccountBaseUri` can pin the account's regional URI (for example `https://ca.docusign.net`); Nexus validates it against that account's OAuth userinfo entry. The MCP endpoint and OAuth authority remain the Docusign MCP and account domains, respectively.
4. Set `DocusignMcp:ClientId`, `DocusignMcp:AccountId`, and, if available, `DocusignMcp:DesignatedUserId` in server configuration. Put `DocusignMcp:ClientSecret` in .NET user secrets locally or the production secret store; never commit it or paste it into chat.
5. Local development enables the integration and designates `ScottM@fvsd.ab.ca`. Default production configuration disables it until explicitly configured. `Environment` is `Production` for the supplied endpoint or `Demo` for sandbox testing; account identities and consent must match that environment.
6. Open Nexus **Security and access**, select **Connect designated account**, complete Docusign sign-in/consent, then select **Test MCP connection**.

Authorization Code requests only `signature extended`. The extended scope allows refresh-token renewal; this is a persistent shared-account grant, not a grant for each Nexus user. Production use of a custom MCP client requires an approved production Integration Key and the account's MCP access to be enabled. Registration and approval are external prerequisites; an unregistered connection displays its missing configuration and cannot be presented as connected.

## 🔗 Service-account transition before deployment

Nexus also supports `AuthenticationMode: JwtGrant`. Configure the Integration Key, designated Docusign user ID, account ID, designated account email, and `PrivateKeyPem` from the server secret store. Register the corresponding RSA public key with Docusign and obtain consent for `signature impersonation`. JWT assertions are signed with RS256 for the matching Docusign authorization-server audience; tokens are renewed without a refresh token.

For local setup, save a fresh RSA private key to a local file outside the repository and run `./scripts/configure-docusign-jwt.ps1 -PrivateKeyPath <local-file-path>`. The helper validates the RSA private key and writes it to .NET user secrets through JSON stdin, keeping it out of command-line arguments and console output. Restart the API, then use **Authorize designated account** in Security and access for the one-time consent. JWT consent uses the protected browser correlation/state checks and verifies the resulting JWT token's designated identity before saving the shared connection. Never paste private keys into chat or commit them; replace a key pair if its private key has been disclosed.

A Docusign service integration impersonates a designated **Docusign user**. An Entra service principal or managed identity can govern Nexus hosting and secret access, but is not itself a Docusign signing identity. Moving to the service account requires an explicit configuration change and the service user's Docusign permissions/consent; an ordinary Nexus sign-in never switches the shared identity.

The current protected file store is appropriate for local development and one API process. Before running multiple production instances, replace it with an appropriate durable shared store and distributed token-refresh coordination, persist/share Data Protection keys securely, and source client secrets or RSA keys from the deployment's managed secret store. `TokenStorePath` can choose an explicit durable location for a single-instance deployment. Do not deploy the local fallback path as a multi-instance credential store.

## 🔗 Reference

- [MCP authentication and scopes](https://developers.docusign.com/platform/mcp-server/authentication-scopes)
- [Production Integration Key setup and MCP approval](https://developers.docusign.com/platform/mcp-server/create-ik-mcp-connector)
- [Authorization Code and refresh-token behavior](https://developers.docusign.com/platform/auth/confidential-authcode-get-token)
- [JWT service integrations](https://developers.docusign.com/platform/auth/jwt/)
- [MCP Streamable HTTP transport](https://modelcontextprotocol.io/specification/2025-11-25/basic/transports)
