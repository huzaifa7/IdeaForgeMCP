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

Do not place real credentials in appsettings files or commit them.

## Run locally

```bash
dotnet restore IdeaForgeMCP.sln
dotnet build IdeaForgeMCP.sln
dotnet test IdeaForgeMCP.sln
dotnet run --project src/IdeaForgeMCP.Server/IdeaForgeMCP.Server.csproj --urls http://localhost:3001
```

The MCP endpoint is http://localhost:3001/mcp. The health endpoint is http://localhost:3001/health.

The HTTP endpoint is for local development only until authentication, authorisation, rate limiting and production hosting controls are implemented.

## Source specification

- [Phase 2 Notion integration implementation specification](https://app.notion.com/p/4488326088c281ac8f5cf1d3aa89c8af)
- [Overall delivery plan](https://app.notion.com/p/4488326088c281139ecadf2564d4ddc1)

## Product boundary

This is not a generic Notion MCP or a general-purpose Notion CRUD wrapper. It exposes idea-management workflows only.
