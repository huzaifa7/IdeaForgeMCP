# IdeaForgeMCP — Remaining roadmap

This document is the working checklist for completing the first self-hosted release of IdeaForgeMCP. Phases 0–4 are treated as implemented; the remaining work is deployment (Phase 5), client validation (Phase 6), and release readiness. Keep this roadmap current as work is merged.

## Current position

- [x] Phase 0 — Repository, engineering standards and delivery foundations.
- [x] Phase 1 — Walking skeleton and MCP host foundation.
- [x] Phase 2 — Notion integration, schema mapping and read operations.
- [x] Phase 3 — Preview, explicit confirmation, PostgreSQL preview storage and Notion create/update operations.
- [x] Phase 4 — Per-client bearer authentication and request rate limiting.
- [ ] Phase 5 — Synology deployment.
- [ ] Phase 6 — Client compatibility validation and release readiness.

> Completion of a phase means its implementation has been merged. It does not imply that the hosted deployment or every client integration has been end-to-end tested.

## Phase 5 — Synology deployment

Target: Synology DS220+ (DSM 7.4.1, Container Manager, 6 GB RAM). Keep the deployment portable using Docker Compose so it can be moved to another Docker host or Azure later.

### 5A — Containerise the MCP server
- [ ] Add a production multi-stage Dockerfile for the .NET 10 ASP.NET Core server.
- [ ] Run as a non-root user and keep the runtime image minimal.
- [ ] Expose only the application port required inside the container network.
- [ ] Configure container health checks against the existing `/health` endpoint.
- [ ] Verify configuration is supplied at runtime and no secrets are baked into image layers.
- [ ] Build and smoke-test the image in CI.

### 5B — Docker Compose
- [ ] Add a production-oriented Compose definition for IdeaForgeMCP and PostgreSQL.
- [ ] Put the application and database on a private Docker network; do not publish the PostgreSQL port.
- [ ] Define restart policies, health-based startup dependencies and sensible resource limits for the DS220+.
- [ ] Use named/bind-mounted persistent storage for PostgreSQL data.
- [ ] Document image build, deployment and upgrade commands.

### 5C — PostgreSQL persistence and recovery
- [ ] Confirm the PostgreSQL version and persistent volume layout.
- [ ] Document database initialisation/schema creation and safe upgrade behaviour.
- [ ] Add a repeatable backup procedure and retention guidance.
- [ ] Document and test restore/recovery, including preview records and expected behaviour after a restore.
- [ ] Verify the application handles database unavailability safely (writes unavailable; no in-memory fallback).

### 5D — Secrets and configuration
- [ ] Define the complete production environment-variable configuration.
- [ ] Store the Notion integration token and separate ChatGPT/Claude client keys outside source control and container images.
- [ ] Restrict access to secret-bearing DSM/Container Manager configuration and backup files.
- [ ] Document independent key generation, replacement/rotation and revocation.
- [ ] Ensure logs and health responses never disclose secrets or sensitive Notion content.

### 5E — Secure remote access
- [ ] Configure Cloudflare Tunnel (or another explicitly approved HTTPS ingress) to the MCP container.
- [ ] Ensure the public endpoint uses HTTPS on port 443.
- [ ] Do not expose DSM, PostgreSQL or unnecessary NAS services to the internet.
- [ ] Do not treat the tunnel as authentication: retain the MCP bearer-token check.
- [ ] Confirm remote requests reach the expected `/mcp` endpoint and unauthenticated requests are rejected.
- [ ] Confirm the health endpoint does not disclose dependency or configuration details; restrict it at the edge where practical.

### 5F — Deployment and operations runbook
- [ ] Document first-time deployment and configuration on DSM 7.4.1 / Container Manager.
- [ ] Document safe updates, rollback, log inspection and service restart.
- [ ] Document backup scheduling, restore and disaster-recovery checks.
- [ ] Perform deployment smoke tests for health, authentication, Notion connectivity, preview/confirmation and actual create/update writes.
- [ ] Record measured resource use and confirm the stack is stable on the DS220+.

## Phase 6 — Client compatibility and release validation

The following is a documentation-based compatibility assessment, not yet an end-to-end test against the deployed server.

### Claude
- [ ] Add the remote MCP connector in Claude using the deployed HTTPS `/mcp` URL and the Claude-specific bearer key.
- [ ] Verify connector discovery and every exposed tool from Claude web.
- [ ] Verify the same configured connector is available in the Claude Android app and test read and write workflows there.
- [ ] Verify the connector is available in Claude Desktop if that client is part of the intended setup.
- [ ] Record the exact setup steps and any plan/account restrictions.

Current assessment: Anthropic documents remote MCP custom connectors, API-key authentication using an `Authorization: Bearer` header, and remote connector use from its mobile apps. The server must be reachable by Anthropic's cloud infrastructure over HTTPS/443. See [Claude custom connectors](https://support.claude.com/en/articles/11176164-use-connectors-to-extend-claude-s-capabilities) and [remote MCP setup](https://support.claude.com/en/articles/11175166-get-started-with-custom-connectors-using-remote-mcp).

### ChatGPT
- [ ] Decide which ChatGPT client/surface is actually required before implementing another authentication scheme.
- [ ] For ChatGPT web custom MCP apps, confirm workspace-plan eligibility and the authentication methods offered by the current connection UI.
- [ ] Test whether the existing bearer-key endpoint can be configured directly. If not, decide whether an OAuth/OIDC implementation is worth the additional operational complexity.
- [ ] Verify tool discovery, read operations, preview/confirmation and writes in an eligible ChatGPT web workspace if that target is selected.
- [ ] Treat ChatGPT mobile custom MCP connection as unsupported unless OpenAI updates its documented support.
- [ ] Investigate ChatGPT Desktop separately; distinguish local MCP/plugin support from a remote custom-server connection and do not assume the two are interchangeable.

Current assessment: OpenAI documents custom remote MCP connections on ChatGPT web for Business and Enterprise/Edu workspaces, and states that custom MCP server connections are web-only (not mobile). The current documentation requires configuring authentication but does not establish here that this server's static bearer-token scheme is accepted by every ChatGPT connection path. See [Connecting custom MCP servers in ChatGPT](https://help.openai.com/en/articles/12584461-connecting-custom-mcp-servers-in-chatgpt).

**Parked decision:** Do not implement OAuth 2.1 or change the Phase 4 bearer authentication solely for a hypothetical ChatGPT web integration. Revisit only when ChatGPT web is an explicit target and the current UI/plan requirements have been tested. Keep separate client credentials and do not weaken the existing authentication boundary.

### End-to-end behaviour and safety
- [ ] Verify search and get-idea operations against the live Notion Idea Backlog database.
- [ ] Verify create and update require an exact, unexpired preview ID/hash and explicit confirmation.
- [ ] Verify previews are one-time use, including concurrent confirmation attempts.
- [ ] Verify stale update detection when the Notion page changes after preview.
- [ ] Verify ambiguous write outcomes are clearly reported; follow the agreed manual reconciliation approach. Do not add automatic retries without a separate decision.
- [ ] Verify separate ChatGPT and Claude credentials can be rotated independently.
- [ ] Verify per-client rate limiting and that invalid credentials cannot access MCP tools.
- [ ] Run the full automated test suite and review GitHub Actions and CodeQL results for the final release commit.

## Release completion criteria

- [ ] The Compose stack deploys reliably on the DS220+ and survives container restart.
- [ ] PostgreSQL data persists across container replacement and a documented restore has been tested.
- [ ] The MCP endpoint is reachable only through the intended HTTPS ingress and requires client authentication.
- [ ] At least one intended Claude client (including Android if that remains the primary mobile target) has passed end-to-end tests.
- [ ] Any ChatGPT target is explicitly selected and validated; unsupported surfaces are documented rather than assumed.
- [ ] Operational, backup, recovery, credential-rotation and client-setup instructions are committed.
- [ ] CI, tests and CodeQL are green on the release candidate.

## Out of scope unless separately approved

- OAuth 2.1 / OIDC implementation for ChatGPT web.
- ChatGPT mobile custom MCP support (provider capability, not something this repository can enable).
- Multi-user tenancy, public SaaS hosting, billing or a public control plane.
- Automatic retries or a complex distributed write-execution ledger for ambiguous Notion outcomes.
- Migration away from Notion as the idea backlog source of truth.
