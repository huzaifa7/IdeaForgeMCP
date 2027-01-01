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

## Security boundaries and limitations

- The API key identifies a client application, not an individual human user. The assistant must still obtain explicit user approval for every idea write through the existing preview/confirmation workflow.
- Notion remains the only downstream authority; the MCP token does not grant direct Notion access.
- Keep the MCP endpoint behind HTTPS. A Cloudflare Tunnel or reverse proxy provides transport protection, but does not replace this application-level bearer authentication.
- Do not expose PostgreSQL publicly. Keep it on a private container network.
- The health endpoint should be limited at the edge where practical.
- This implementation does not yet provide OAuth 2.1, interactive user identity, per-tool permissions, or token self-service/rotation. Validate the actual authentication options supported by ChatGPT and Claude during Phase 6; if either requires OAuth for remote MCP, add an OAuth/OIDC provider rather than weakening the endpoint.
- Rate limiting is an abuse-control baseline, not a substitute for resource limits, monitoring, backups, patching or firewall rules.
