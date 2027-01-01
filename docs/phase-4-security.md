# Phase 4 — MCP authentication and request protection

## Scope

This slice adds a simple, explicit server-to-server security boundary for the remote Streamable HTTP MCP endpoint. It is designed to be deployable behind a Synology-hosted reverse proxy or Cloudflare Tunnel without relying on network location as authentication.

## Authentication

- The `/mcp` endpoint requires an `Authorization: Bearer <token>` header.
- Tokens are configured per client under `McpSecurity:ApiKeys`; use a different random token for each assistant/client.
- The authenticated client ID is placed in the claims principal and is never derived from a client-supplied header.
- Token comparison uses SHA-256 digests and a fixed-time comparison.
- Invalid or missing credentials are rejected by ASP.NET Core authentication/authorization.
- Configuration validation fails application startup when no API key is configured, a key is shorter than 32 characters, client IDs or keys are duplicated, or rate-limit settings are invalid.
- The `/health` endpoint remains unauthenticated for container health checks and should not expose application or dependency details.

## Request limiting

- The MCP endpoint uses a fixed-window rate limit partitioned by authenticated client ID.
- Defaults are 60 requests per 60 seconds per client.
- Queueing is disabled; excess requests receive HTTP 429.
- Limits can be configured with `MCPSECURITY__RATELIMITPERMITLIMIT` and `MCPSECURITY__RATELIMITWINDOWSECONDS`.

## Configuration

Configure one key per client using environment variables or a secret manager:

```text
MCPSECURITY__APIKEYS__0__CLIENTID=chatgpt
MCPSECURITY__APIKEYS__0__KEY=<at-least-32-character-random-secret>
MCPSECURITY__APIKEYS__1__CLIENTID=claude
MCPSECURITY__APIKEYS__1__KEY=<a-different-at-least-32-character-random-secret>
```

Generate independent secrets, for example with `openssl rand -hex 32`. Do not commit tokens, put them in appsettings files, or reuse the Notion integration token. On Synology, supply them through protected container environment configuration and restrict access to the DSM/Container Manager administrators.

## Security boundaries and client compatibility

- The API key identifies a client application, not an individual human user. The assistant must still obtain explicit user approval for every idea write through the existing preview/confirmation workflow.
- Notion remains the only downstream authority; the MCP token does not grant direct Notion access.
- Keep the MCP endpoint behind HTTPS. A Cloudflare Tunnel or reverse proxy provides transport protection, but does not replace this application-level bearer authentication.
- Do not expose PostgreSQL publicly. Keep it on a private container network.
- The health endpoint should be limited at the edge where practical.
- The implementation does not provide OAuth 2.1, interactive user identity, per-tool permissions, or token self-service/rotation.
- Anthropic's current documentation describes remote MCP custom connectors, API-key authentication using an `Authorization: Bearer` header, and use of remote connectors from its mobile apps. The remote server must be reachable from Anthropic's cloud infrastructure over HTTPS/443. This is a documentation-based compatibility assessment; end-to-end validation against the deployed IdeaForgeMCP instance remains in Phase 6.
- OpenAI's current documentation describes custom remote MCP connections on ChatGPT web for Business and Enterprise/Edu workspaces and says custom MCP server connections are web-only, not mobile. Its setup requires authentication configuration, but compatibility of this server's static bearer-token scheme must be confirmed against the current ChatGPT connection UI. ChatGPT Desktop support must be assessed separately; do not conflate local MCP support with remote custom-server support.
- OAuth 2.1/OIDC is deliberately parked. Do not add it solely on assumption. Revisit only if ChatGPT web is selected as a target and its actual authentication requirements have been tested.
- See [to-do.md](../to-do.md) for the remaining deployment, client-validation and release checklist.

## Request safety and operations

- Rate limiting is an abuse-control baseline, not a substitute for resource limits, monitoring, backups, patching or firewall rules.
- Keep separate credentials for each client so they can be rotated or revoked independently.
- Never log bearer tokens or include them in diagnostic responses.
