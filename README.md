# IdeaForgeMCP

A purpose-built Model Context Protocol server for capturing, organising, evaluating and maintaining a personal idea backlog in Notion from AI assistants such as ChatGPT and Claude.

## Project status

**Phase 2 — Notion integration foundation**

The dedicated Notion Idea Backlog database and initial seed migration are complete. This repository contains the implementation of the custom MCP and its Notion integration.

## Architecture direction

- .NET 10 and C#.
- Microsoft's official MCP C# SDK: ModelContextProtocol.AspNetCore.
- Streamable HTTP transport as the initial server transport, suitable for remote assistant integrations.
- Provider-neutral domain and application layers.
- Notion API behind a dedicated infrastructure adapter.
- TDD, unit/contract/integration testing, and independent review.
- Explicit preview and user confirmation before consequential writes.

## Non-goals

This is not a generic Notion MCP or a general-purpose Notion CRUD wrapper. It exposes idea-management workflows only.

## Source specification

See the [Phase 2 Notion integration implementation specification](https://app.notion.com/p/4488326088c281ac8f5cf1d3aa89c8af) and the [overall delivery plan](https://app.notion.com/p/4488326088c281139ecadf2564d4ddc1).

## Status

No implementation or test result should be considered complete until it is backed by code and recorded verification evidence.
