# IdeaForgeMCP

A purpose-built Model Context Protocol server for capturing, organising, evaluating and maintaining a personal idea backlog in Notion from AI assistants such as ChatGPT and Claude.

## Current implementation

The first foundation branch establishes:

- .NET 10 / C# ASP.NET Core host.
- Microsoft's official MCP C# SDK through the ModelContextProtocol.AspNetCore package.
- Stateless Streamable HTTP transport at /mcp and a health endpoint at /health.
- A Notion connection-validation tool that retrieves the configured database, resolves its data source, and reads the live schema.
- Safe error messages that do not return credentials or raw Notion error payloads.
- Unit tests using xUnit and Moq.
- GitHub Actions build/test CI and CodeQL analysis.

This is an initial foundation, not a completed Phase 2 implementation. Search/read/create/update, idempotency, conflict detection, retry policy, dedicated test-database integration tests, authentication for remote deployment, and assistant compatibility remain outstanding.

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

## Product boundary

This is not a generic Notion MCP or a general-purpose Notion CRUD wrapper. It exposes idea-management workflows only.
