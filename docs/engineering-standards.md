# Engineering standards

- .NET 10 / C# with nullable reference types enabled.
- Microsoft's official MCP C# SDK, using the ASP.NET Core package for Streamable HTTP.
- TDD is mandatory for business behaviour and defect fixes.
- xUnit for tests; Moq for test doubles.
- Unit tests must be deterministic and independent of live Notion credentials.
- Contract tests validate Notion request/response assumptions.
- Integration tests use a dedicated test database and secrets supplied through protected CI configuration only when required.
- Playwright is the E2E choice if a browser interface is added.
- Treat compiler warnings as errors.
- CI build and tests plus CodeQL are required checks for pull requests and main.
- Keep logs structured and redact credentials, authorisation headers and idea/conversation content.
- All writes require preview and explicit confirmation at the application workflow layer.
- Use Given/When/Then acceptance criteria in feature specifications.
