# Phase 3A — Persistent preview storage

## Goal

Implement the preview-store port using PostgreSQL so preview records survive process restarts and can be safely consumed across stateless MCP requests.

## Design

- PostgreSQL stores operational workflow state only. Notion remains the source of truth for idea records.
- Preview payloads are stored as JSONB with indexed preview ID, hash, expiry and consumption state.
- The server reads the connection string from ConnectionStrings:IdeaForge (environment variable form: ConnectionStrings__IdeaForge).
- When the connection string is configured, the server registers the PostgreSQL adapter and creates its table/index during host startup.
- When no connection string is configured, the current read-only server remains startable; no in-memory preview-store fallback is registered.
- TryConsumeAsync uses one conditional UPDATE ... RETURNING statement. PostgreSQL row-level concurrency ensures at most one request can consume a matching, unexpired preview.
- All timestamps passed to PostgreSQL are normalised to UTC.
- Duplicate preview IDs fail at the primary-key constraint rather than overwriting an existing preview.

## Acceptance criteria

- Given a valid preview, when it is saved, then the complete preview can be retrieved with the same values.
- Given a preview is consumed successfully, when another request attempts to consume it, then the second request returns false.
- Given a mismatched hash, when a preview is consumed, then the operation returns false and leaves the preview available.
- Given an expired preview, when it is retrieved or consumed, then it is unavailable.
- Given two requests concurrently attempt to consume the same preview, when PostgreSQL processes them, then exactly one request succeeds.
- Given the server is configured with a PostgreSQL connection string, when the host starts, then the preview table and expiry index are created idempotently.
- Given the server is not configured with a PostgreSQL connection string, when the host starts, then it does not register an unsafe in-memory store.

## Verification

- PostgreSQL integration tests use a disposable PostgreSQL 17 container through Testcontainers.
- CI runs the same test suite on GitHub-hosted Ubuntu runners.
- The tests cover persistence round-trip, one-time consumption, hash mismatch and expiry.
- No live Notion writes or preview MCP tools are included in this slice.

## Deferred

- MCP tools to create and inspect previews.
- Confirmation workflow orchestration.
- Notion create/update calls, idempotency and conflict detection.
- Production Docker Compose and Synology deployment configuration.
- Remote authentication and public endpoint exposure.
