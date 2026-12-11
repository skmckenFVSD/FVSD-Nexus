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
updated: 2026-12-11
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
- Authorised Student IPP tracking remains separate from connection setup. The main form's explicit Check status action synchronizes dates to Dataverse; reviewed sending is connected below. Automatic polling and completion/reset orchestration remain separate work.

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

## 🔗 Get Signatures workflow investigation - December 11, 2026

Authenticated production `tools/list` discovery succeeded and returned 30 tools. The live schema includes `createEnvelope`, `updateEnvelope`, `updateEnvelopeRecipients`, `updateEnvelopeTabs`, `getEnvelope` and `listRecipients`. This verifies discovery and the advertised schemas; no creation or sending operation was invoked. The public tool catalogue includes operations that are not present in this connection's discovered list, so discovery remains the implementation authority.

The live `createEnvelope` schema accepts documents with `documentId`, `name` and `remoteUrl`. Its description requires publicly accessible HTTPS URLs, rejects direct `documentBase64` uploads and says documents cannot be added to an existing envelope through `updateEnvelope`. It supports draft `created` and immediate `sent` statuses. Therefore a direct translation of the Power Automate sequence cannot use only these discovered MCP tools for a PDF held privately in Dataverse Notes.

The proposed sending path is the normal eSignature REST API from the Nexus backend, retaining MCP for supported read operations. It can supply the saved Note's PDF bytes as base64, recipients and tabs in a single draft-envelope request, then send that draft separately. Envelope subject/body map to `emailSubject`/`emailBlurb`; recipient-specific messages use `emailNotification`. Signature, signing date and optional multiline comments use the recipient's anchored `signHereTabs`, `dateSignedTabs` and `textTabs`. Recipient type and routing order remain independent of the stable Added Order used in PDF anchors. Copy/view recipients do not receive signer tabs. Before sending, the chosen saved PDF and its recipients/anchors must agree; current signatory edits must not silently reassign an older PDF's signature slots.

Proposed user flow: select the saved PDF, select Get Signatures, review the document, actual sender, recipients/order and composed messages, then explicitly send. Create the complete draft, retain its envelope ID for recoverable retries, verify document/recipient/tab setup and send; persist envelope tracking on the IPP. The reviewed sending flow below now connects Get Signatures to the private eSignature API. The project owner has supplied the email wording below; individual sender and Principal fallback governance fields still need to be supplied.

The project owner confirmed that some staff have DocuSign sending access and that a principal is available when a teacher does not. Future User Roles metadata can map an eligible sender to their actual DocuSign User ID and record sending eligibility; school/principal fallback must be explicit in the workflow. Requested By remains the initiating Nexus user, while Sender identifies the authenticated DocuSign user. No automatic transfer to FVSD HR is proposed. The existing single designated-user connection does not provide per-user sending today. Per-user Authorization Code grants or consented JWT impersonation require a sender-specific connection/token cache and server-validated user mapping; changing an email subject, reply address or displayed name cannot change the actual sender. JWT administrative consent also depends on the organisation's Access Management entitlement and claimed domain; individual consent is an alternative.

### 🔗 Email templates and IPP traceability

`StudentPlanEnvelopeContent` now prepares the project owner's exact wording with two paragraphs per message. The subject is always `Student Program Plan - (Student Full Name)`, with the student's full name substituted inside the parentheses. The envelope uses the generic body. Recipient messages select the Parent or Guardian, Principal, Teacher or Other body by the stable signatory role choice; the existing Specialist role and any further roles use Other. Recipient-specific messages expose `emailSubject` and `emailBody`; the generic envelope body uses `emailBlurb`. No writing assistance or automatic rewriting changes these templates.

The project owner explicitly confirmed the envelope custom text field name is `GUID: Student - IPP`; its value is the current Student IPP record GUID. Draft metadata includes this under `customFields.textCustomFields`, hidden from recipients, separately from the email text and document tabs. A missing IPP identity cannot produce a draft. Draft status is `created`; this content builder performs no network operations and does not send an envelope.

Eight focused backend cases cover role mapping, distinct recipient messages, the common subject, Unicode names, paragraph breaks, envelope versus recipient body keys, the confirmed custom-field name/value and missing identities. The review dialog and sending workflow reuse these builders.

### 🔗 Selected exported document preparation

`StudentPlanEnvelopePreparation` reads the exact Note GUID selected in the exported-document preview through the existing delegated IPP readers. It does not choose the latest export, regenerate a PDF, fetch a public URL or write to Dataverse/DocuSign. Both the authorised IPP identity and returned Note ID must match the requested context.

Draft content includes one document with `documentId=1`, `fileExtension=pdf`, unchanged saved bytes encoded as `documentBase64`, and `transformPdfFields=false`. Its name uses the Note's saved filename, with `Document.pdf` as the fallback for a missing filename; blank names also use the fallback. The Note content reader uses the same missing-name fallback. No document-level recipient assignment is supplied: signature/date/comment tabs are attached to their individual recipients using the existing anchors in the saved PDF.

Ten new document-preparation cases cover exact bytes/filename preservation, missing/blank filenames, PDF validation, scope and returned-ID checks, and choosing an older selected Note without loading a latest export or invoking a write. The document and email/custom-field builders remain preparation components; the review/send workflow consumes their prepared content.

### 🔗 Recipient requirements and the in-person host stop

`StudentPlanEnvelopeRecipients` prepares recipient JSON from the IPP's active Assigned signatories. The four saved Recipient Type choices map to `signers` (Needs to Sign), `inPersonSigners` (In Person Signer), `carbonCopies` (Receives a Copy) and `certifiedDeliveries` (Needs to View). Each recipient retains its role name, saved routing order and role-specific email notification. Recipient IDs use stable Added Order, independently of routing order, so tab assignment targets the existing PDF anchors without renumbering them. Same-order recipients remain parallel. No `clientUserId` or embedded signing URL is supplied.

An in-person recipient uses its own signatory name as `signerName`. `hostName` and `hostEmail` come only from the active Teacher/Principal row explicitly marked Designated In Person Account; the requester's identity and envelope sender are not implicit substitutes. This matches DocuSign's separate host and signer identities. The hosted signer's email is not required for the host notification. Missing, ambiguous, inactive or ineligible host designations, or missing/invalid host contact details, stop preparation. Existing Signatures readiness messages are reused.

The complete `PrepareEnvelopeAsync` path reads authorised plan and signature data, applies all recipient/host checks, then reads the explicitly selected PDF and adds recipient groups to the draft. A missing host therefore stops before attachment loading and before any future envelope creation. Empty or invalid recipient lists, unsupported types, invalid routing orders, duplicate IDs/anchor slots, non-Assigned active rows and an existing envelope also stop preparation. Inactive recipients are omitted. Signers/in-person signers retain signature/date/optional-comment anchor bindings used to construct their recipient tabs; copy/view recipients have no signing bindings. Neither this builder nor the preparer creates or sends an envelope.

Nineteen focused cases cover all four recipient types, host versus signer details/messages, missing and invalid hosts, parallel routing, stable anchor IDs, omitted inactive recipients, invalid data, existing-envelope protection, and a hard stop before any PDF read when the host is absent. The connected review/send UI uses these preparations.

### 🔗 Anchored recipient tabs

`StudentPlanEnvelopeTabs` adds tabs to each signer/in-person signer in the prepared recipient JSON. Signature uses `signHereTabs`, label `Signature`, and `optional=false`. Date uses `dateSignedTabs`, label `Date Signed`, and is always included with the required signature. DocuSign automatically fills DateSigned when the recipient signs; its REST model has no separate `required` property. Comments use editable `textTabs`, label `Any Comments`, and `required=false`, only when that signatory allows comments. Copy/view recipients receive no tabs.

All three anchor values remove every backslash, matching the existing Power Automate replacement. Saved PDFs retain their original markers, so `anchorMatchWholeWord=false` permits matching the inner marker text. `anchorIgnoreIfNotPresent=false` makes a missing anchor an error rather than silently dropping a tab. Tabs carry the selected document's ID (`1`) and the recipient's stable Added Order ID. No offsets, page numbers or absolute coordinates are supplied; the saved PDF controls placement and is not modified.

Nine focused tab cases cover signer and hosted-signer payloads, exact labels, required signature and automatic date semantics, optional/omitted comments, backslash removal, recipient/document identity, missing placeholders, rejected copy/view tabs, and absence of offsets. Complete envelope preparation is also checked for nested signer tabs. These are local payload tests; the send workflow now checks resolved tab presence in its draft; actual visual placement still needs review in a controlled live test. Matching current signatories to an older saved PDF remains a prerequisite for that workflow.

### 🔗 Successful-send tracking and manual date synchronization

Send eligibility blocks a new request when `fvsd_docusignenvelopeid` is nonblank and `fvsd_signaturecompleteddate` is blank, regardless of whether the request date exists. `HasIncompleteEnvelope` supplies this rule to the frontend readiness flag, recipient preparation, successful-send hook and atomic tracking writer. A completed envelope remains traceable and can be checked, but does not itself prevent another request. Existing recipient/host validations still apply. No developer, simulated role or normal send action bypasses the unfinished-run lock. Correcting an incorrect unfinished run is reserved for a separate real System Admin action; no reset/clear endpoint or ordinary-user override is exposed. The connected Get Signatures button opens review when these eligibility checks pass.

`StudentPlanEnvelopePostSend.RecordAsync` is the persistence hook for a confirmed `sent` response, using the signatory snapshot captured during preparation. A draft, failed send, missing sent timestamp or missing active signatory cannot start tracking. The new envelope GUID replaces `fvsd_docusignenvelopeid`; its Alberta-local sent date replaces `fvsd_signaturerequestdate`; `fvsd_signaturecompleteddate` is explicitly cleared. Only the first active signature row (routing order, then Added Order) receives the sent timestamp in `fvsd_daterequested` and has `fvsd_datesigned` cleared. Other signature rows are left for subsequent status synchronization. The reviewed workflow invokes this hook after confirmed sending; the hook itself does not create or send envelopes.

The main form's Check status action uses POST on the existing scoped `signatures/envelope-status` route with the Nexus same-origin integration header. GET remains a read-only status lookup. POST reads the saved envelope and recipients through the private eSignature API, then updates the IPP request/completion dates and each matched active recipient's requested/signed dates. Unreached recipients have empty request/signed dates; copy/view recipients receive no signing date. Date-only fields use America/Edmonton; the recipient request timestamp retains its actual instant. No date is invented from the time of checking. A completed envelope without its completion timestamp, malformed timestamps, missing recipients or identity mismatches stop all writes. Recipient matching uses stable Added Order plus type/name/email; legacy automatically assigned IDs can use a unique complete identity match. Hosted signers match the actual signer name rather than their host.

The Dataverse client rechecks delegated student/assignment/IPP access and current envelope/run identity. Signatory ETags captured before contacting DocuSign must still match. Parent and recipient PATCH operations share one atomic changeset with If-Match versions, so a conflict rolls back the entire update. An older check cannot overwrite a newer envelope run. POST returns refreshed signature cards without exposing the envelope ID; no DocuSign envelope is modified by this action. Focused tests cover successful-send replacement/reset, draft rejection, recipient mapping, Alberta dates, clearing pending dates, stale-run/signatory rejection, recipient API parsing, authorization and atomic payload structure. Live student records are not used in these tests.

### 🔗 Connected Get Signatures review and sending

Get Signatures opens a modal for the exact selected saved Note. The scoped POST `documents/{documentId}/signature-review` reuses authorised preparation and returns only filename, verified connected sender email, subject/body, recipient names/types/roles/routing, in-person host and optional-comment settings. PDF bytes and DocuSign credentials remain on the server. A 30-minute opaque review session is bound to the real initiating email, class assignment, student and IPP. Reviewing creates no envelope and sends no messages. Staff confirm that the PDF's printed names and signature areas match the reviewed recipients, which also supports older exports without a saved recipient manifest.

The modal's separate Send Signatures action calls `signatures/send`. The server reauthorizes access, reloads the same saved PDF, compares the reviewed payload/document fingerprint, rechecks unfinished-envelope and signatory concurrency state, and requires the authenticated DocuSign sender email to match the real initiating user's email. Simulated users and differing simulated roles cannot send. Other staff can review, but sending stays unavailable until their personal sender or explicit Principal fallback mapping exists. No implicit shared-sender fallback or transfer to HR occurs.

Sending uses the configured account's verified HTTPS eSignature endpoint. It creates a draft containing private base64 PDF bytes, the approved messages/custom field, recipients and anchored tabs. Before sending, it reads `recipients?include_tabs=true` and requires the expected recipient identities, host, signature/date/comment tab counts, labels and document IDs; required signatures and optional comments are checked. Only then is the separate `status=sent` update issued. A subsequent envelope read must confirm sending before the atomic Dataverse tracking hook runs. Status/recovery checks do not resend an already sent envelope.

Requests for one IPP are serialized within the API process. An encrypted recovery journal beside the configured connection store records only payload fingerprint, transaction ID, envelope ID when known, sender and creation time. It is written before creation and after the draft ID is known. Retries look up the same transaction or reuse that draft, including lost send responses and failed Dataverse persistence. Unresolved transactions older than six days stop for System Admin review rather than outliving DocuSign's seven-day transaction lookup window. In-memory successful-review markers and saved IPP envelope identity handle repeated clicks after successful persistence. A changed pending payload is not silently replaced. Before horizontal scaling, the in-process gate and review-session cache require a shared coordination design.

Synthetic workflow/HTTP tests cover read-only review, distinct draft/send requests, private document transport, required resolved tabs, changed documents/runs, ownership, confirmation, sender mismatch, repeat clicks and retries after send/tracking interruptions. Endpoint tests cover authentication, the app action header, no-store responses and rejection without confirmation. No live envelope was created or sent during implementation; actual DocuSign delivery and visual tab placement are not established by these tests.

### 🔗 Production secrets and the December 11 live test

The existing App Service reads secrets through its system-assigned managed identity's vault-scoped Key Vault Secrets User role. An operator needs a separate secret-data role to create values; Subscription Owner alone does not grant secret-data access. Approved temporary Key Vault Secrets Officer access is removed after setup. Credentials are entered by an authorised operator, not copied into source, deployment packages, application-setting literals or chat.

| App Service setting | Key Vault secret |
|---|---|
| `DocusignMcp__PrivateKeyPem` | `nexus-docusign-private-key` |
| `PdfRendering__LicenseKey` | `nexus-pdfsharp-license-key` |

Use versionless `@Microsoft.KeyVault(SecretUri=https://kv-fvsdi-iwmpkez4.vault.azure.net/secrets/<name>/)` references. Configure the existing DocuSign integration/account/user IDs, verified regional API URI, `AuthenticationMode=JwtGrant`, designated account email and production callback separately as non-secret settings. Persist the encrypted connection and pending-envelope journal with `DocusignMcp__TokenStorePath=/home/data/docusign/shared-account.protected`. Enable DocuSign only after the required private-key reference resolves. PDFsharp/MigraDoc licensing uses the same existing licence value as localhost. Raw multiline PEM and PEM with literal `\n`/`\r\n` separators are supported for secret-entry UIs; the JWT signature is checked for both representations in synthetic tests.

On December 11, the project owner sent the first live request through localhost and confirmed it appeared in DocuSign with the expected PDF and routing. A read-only API check independently confirmed Sent. Its audit trail showed creation by the initiating user, then transfer of ownership to FVSD Human Resources while still a draft, then invitations sent as HR. Nexus makes no ownership-transfer request. The project owner will ask DocuSign about retaining the originating sender; this account-side behaviour is unresolved and is separate from the successful API send. This evidence does not establish every recipient's final tab placement or completed signing.

## 🔗 Reference

- [MCP authentication and scopes](https://developers.docusign.com/platform/mcp-server/authentication-scopes)
- [Production Integration Key setup and MCP approval](https://developers.docusign.com/platform/mcp-server/create-ik-mcp-connector)
- [Authorization Code and refresh-token behavior](https://developers.docusign.com/platform/auth/confidential-authcode-get-token)
- [JWT service integrations](https://developers.docusign.com/platform/auth/jwt/)
- [Create a draft or sent envelope with documents, recipients and tabs](https://developers.docusign.com/docs/esign-rest-api/v2/reference/envelopes/envelopes/create)
- [Send an existing draft](https://developers.docusign.com/docs/esign-rest-api/reference/envelopes/envelopes/update/)
- [Transaction lookup and seven-day transaction validity](https://developers.docusign.com/docs/esign-rest-api/v2/reference/envelopes/envelopes/liststatuschanges)
- [Recipient tab types](https://developers.docusign.com/docs/esign-rest-api/v2/reference/envelopes/enveloperecipienttabs)
- [SignHere anchor and optional properties](https://docusign.github.io/docusign-esign-node-client/module-model_SignHere.html)
- [Automatically populated DateSigned tabs](https://docusign.github.io/docusign-esign-node-client/module-model_DateSigned.html)
- [Text tab required properties](https://docusign.github.io/docusign-esign-node-client/module-model_Text.html)
- [Recipient type mapping](https://developers.docusign.com/docs/esign-rest-api/esign101/concepts/recipients)
- [Recipient statuses and sent/signed dates](https://developers.docusign.com/docs/esign-rest-api/reference/envelopes/enveloperecipients/list/)
- [In-person host and signer details](https://developers.docusign.com/docs/esign-rest-api/how-to/send-envelope-to-in-person-signer)
- [JWT consent and user mapping](https://developers.docusign.com/platform/auth/jwt/jwt-best-practice)
- [MCP Streamable HTTP transport](https://modelcontextprotocol.io/specification/2025-11-25/basic/transports)
