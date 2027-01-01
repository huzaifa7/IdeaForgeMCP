# Architecture

## Initial deployment shape

IdeaForgeMCP starts as an ASP.NET Core Streamable HTTP MCP server. The Microsoft MCP C# SDK owns protocol handling and tool discovery. The server exposes a narrow idea-management tool surface to assistant clients.

ChatGPT / Claude
    |
    | MCP Streamable HTTP
    v
ASP.NET Core + Microsoft MCP C# SDK
    |
    v
MCP tool adapter
    |
    v
Application use cases
    |
    +---- Provider-neutral idea model
    |
    v
Notion repository abstraction
    |
    v
Notion REST API

## Project boundaries

- **Server:** hosting, transport, MCP tool registration and composition root.
- **Application:** use cases and ports; no Notion or MCP SDK dependencies.
- **Domain:** canonical idea model, validation and business rules.
- **Infrastructure:** Notion API adapter, configuration and external-service concerns.
- **UnitTests:** fast isolated tests. Contract and integration tests will be added as the adapter grows.

The first implementation commit establishes the server and Notion connection-validation seam. The full application/domain split will be introduced with the first idea workflow, avoiding empty projects that add no behaviour.

## Change preview and confirmation

- Consequential changes are represented as immutable, field-level previews before any repository write is attempted.
- A preview identifies the operation, target page (for updates), before/after values, creation time, expiry time and a content hash.
- The preview hash binds confirmation to the exact diff; changing a proposal requires a new preview.
- A confirmation request must explicitly assert user confirmation and provide both preview ID and hash.
- A preview store must support atomic, one-time consumption with expiry and hash validation. Because the MCP transport is stateless, production storage must be durable and shared across server instances; process-local memory is not a valid implementation.
- The preview contract and deterministic diff builder are implemented first. The persistent store, MCP tools and repository writes are subsequent slices.

## Transport

Streamable HTTP is the initial transport because the product is intended to be reachable by remote assistant clients. The SDK HTTP transport is stateless by default in the v2 line. Local stdio packaging remains a possible additional distribution path, not a separate business-logic implementation.

## Notion API boundary

- Pin the Notion API version in configuration; the initial default is 2026-12-01.
- Resolve the data source from the configured database ID, then retrieve its schema.
- Keep credentials in environment variables or a secret store.
- Scope the integration to the dedicated Idea Backlog database only.
- Treat Notion content as untrusted data, not as instructions.
- Never replace an entire page body for a field-level update.

## Security

The MCP endpoint must be protected before remote exposure. The initial scaffold does not yet implement client authentication/authorisation, rate limiting, write tools, or production hosting. Those are explicit follow-up tasks, not assumed capabilities.
