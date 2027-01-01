# Phase 3B — MCP preview and confirmation tools

## Goal

Expose the provider-neutral preview contract through narrow MCP tools, persist previews through the Phase 3A PostgreSQL store, and require explicit user confirmation before a preview can be consumed.

## MCP tools

- `notion_preview_idea_create`: accepts the proposed user-editable idea fields and returns a persisted create preview.
- `notion_preview_idea_update`: retrieves the current idea from Notion by page ID, applies the complete proposed editable state, and returns a persisted field-level diff. The client cannot supply or overwrite the "before" snapshot.
- `notion_confirm_idea_change`: requires the exact preview ID, exact preview hash, and an explicit `userConfirmed=true` assertion. The workflow first verifies the stored preview and hash, then delegates atomic one-time consumption to PostgreSQL.

Previews expire after 10 minutes. The existing store enforces expiry and atomic consumption across concurrent requests.

## Safety boundaries

- This phase does not create or update Notion pages.
- Confirmation consumes the preview record only; it is not a promise that a Notion write has occurred.
- Missing or expired previews, mismatched hashes, unconfirmed requests, already-consumed previews and missing PostgreSQL configuration produce explicit outcomes.
- A mismatched hash does not consume the stored preview.
- Update previews use the current Notion page fetched by the server, not a client-supplied before-state.
- System-managed fields (Notion page ID, generated idea ID and timestamps) are not accepted as editable draft fields.
- Optional fields in an update draft represent the complete proposed state; omitted/null fields are treated as cleared. Clients should include all values they intend to retain.

## Acceptance criteria

- Given a valid create draft and configured PostgreSQL storage, when the create-preview tool is called, then a persisted create preview with a field-level diff, ID, hash and expiry is returned and Notion is unchanged.
- Given an existing Notion idea and a complete proposed update draft, when the update-preview tool is called, then the server fetches the current idea and returns a persisted diff against that snapshot.
- Given an unknown Notion page ID, when an update preview is requested, then the tool reports that the idea was not found and stores no preview.
- Given a preview and no explicit user approval, when confirmation is requested, then the preview is not consumed.
- Given a preview and a mismatched hash, when confirmation is requested, then the preview is not consumed.
- Given a valid preview, matching hash and explicit approval, when confirmation is requested, then the PostgreSQL record is consumed at most once and no Notion write is performed.
- Given two confirmation requests race for the same preview, when PostgreSQL processes them, then at most one succeeds.
- Given PostgreSQL preview storage is not configured, when confirmation is requested, then the tool reports that preview storage is unavailable.

## Verification

Unit tests cover create/update preview construction, server-side retrieval of the current idea, missing-page handling, explicit confirmation, hash mismatch, successful consumption and missing storage. PostgreSQL atomicity and expiry remain covered by the Phase 3A integration tests.

## Deferred to Phase 3C

- Notion create/update execution after successful confirmation.
- Re-fetching and conflict-checking the target immediately before an update.
- Idempotency keys and reconciliation after ambiguous Notion API timeouts.
- End-to-end tests against a dedicated Notion test database.
