# Repository working agreement

## Product boundaries

- This is a purpose-built idea-management MCP, not a generic Notion MCP or arbitrary Notion CRUD surface.
- Notion is the only initial destination. Claude and ChatGPT are the first assistant clients to validate independently.
- Preserve provenance, user decisions, unknown values and unrelated Notion content.
- Consequential writes must be previewed and explicitly confirmed by the user. Never infer confirmation.

## Architecture

- Keep the domain and application layers independent of Notion API types and MCP transport types.
- Keep Notion API access behind infrastructure interfaces.
- Keep MCP tool methods thin: validate inputs, call an application use case, return a safe result.
- Do not expose raw page update, block update or generic database CRUD tools.
- Use the official Microsoft/Anthropic Model Context Protocol C# SDK.

## Engineering workflow

- TDD is required: add or update a failing test before implementing behaviour, then run the focused test and full suite.
- Use xUnit and Moq for unit tests. Use integration tests against a dedicated Notion test database; never use production idea data in CI.
- Use Playwright for browser-based end-to-end tests if a browser UI is introduced.
- Keep changes small and independently reviewable.
- Development, testing and review are separate responsibilities. Delegate implementation, test design/execution, and independent code review to separate subagents when the agent environment supports subagents. The implementing agent must not self-certify its own work.
- Do not claim a build, test, security scan or review passed unless its output was observed.
- Never commit credentials, access tokens, real conversation transcripts or production idea content.
- Redact secrets and user content from logs.

## Delivery

- Trunk-based development: short-lived feature branches and pull requests into main.
- CI and CodeQL must run on pull requests and main.
- Acceptance criteria are written as Given/When/Then.
- Update the Notion Phase 2 implementation specification with evidence and blockers; distinguish planned, implemented and verified work.
