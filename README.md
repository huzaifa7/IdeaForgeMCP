# IdeaForgeMCP

A purpose-built Model Context Protocol server for capturing, organising, evaluating and maintaining a personal idea backlog in Notion from AI assistants such as ChatGPT and Claude.

## Current implementation

The current implementation includes:

- .NET 10 / C# ASP.NET Core host and Microsoft's official MCP C# SDK.
- Stateless Streamable HTTP transport at /mcp and a health endpoint at /health.
- Notion schema validation, idea search/read, and preview-confirmed create/update workflows.
- PostgreSQL-backed, expiring, one-time preview storage.
- Per-client bearer authentication and fixed-window request limiting on /mcp.
- Unit tests using xUnit and Moq, plus PostgreSQL integration tests.
- GitHub Actions build/test CI and CodeQL analysis.

Phases 0–4 are implemented. Synology deployment and end-to-end client validation remain outstanding. OAuth 2.1 is deliberately parked; do not add it unless ChatGPT web is selected as a target and its current authentication requirements have been tested. See [to-do.md](to-do.md) for the remaining roadmap and current client-compatibility assessment.

## Prerequisites

- .NET 10 SDK.
- A Notion internal integration with access only to the dedicated Idea Backlog database.
- The Notion integration token and database ID supplied through environment variables or a secret store.

## Local configuration

Set these environment variables before running:

- NOTION__APIKEY
- NOTION__DATABASEID
- Optional: NOTION__DATASOURCEID
- Optional: NOTION__APIVERSION (defaults to 2026-12-01)
- Required for server startup: MCPSECURITY__APIKEYS__0__CLIENTID and MCPSECURITY__APIKEYS__0__KEY. Add further clients using index 1, 2, and so on.
- Optional: MCPSECURITY__RATELIMITPERMITLIMIT (defaults to 60)
- Optional: MCPSECURITY__RATELIMITWINDOWSECONDS (defaults to 60)

Generate a different random bearer token for each assistant client (for example, `openssl rand -hex 32`). Each key must be at least 32 characters. Do not reuse the Notion token, place real credentials in appsettings files, or commit them.

## Run locally

```bash
dotnet restore IdeaForgeMCP.sln
dotnet build IdeaForgeMCP.sln
dotnet test IdeaForgeMCP.sln
dotnet run --project src/IdeaForgeMCP.Server/IdeaForgeMCP.Server.csproj --urls http://localhost:3001
```

The MCP endpoint is http://localhost:3001/mcp and requires `Authorization: Bearer <client-token>`. The health endpoint is http://localhost:3001/health and remains unauthenticated for container health checks.

The MCP endpoint is protected by per-client bearer authentication and a per-client fixed-window rate limit. Keep it behind HTTPS for remote use. See [Phase 4 security](docs/phase-4-security.md) before deploying.

## Source specification

- [Phase 2 Notion integration implementation specification](https://app.notion.com/p/4488326088c281ac8f5cf1d3aa89c8af)
- [Overall delivery plan](https://app.notion.com/p/4488326088c281139ecadf2564d4ddc1)
- [Remaining roadmap](to-do.md)

## Product boundary

This is not a generic Notion MCP or a general-purpose Notion CRUD wrapper. It exposes idea-management workflows only.
