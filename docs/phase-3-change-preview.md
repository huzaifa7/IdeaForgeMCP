# Phase 3 — Change preview and confirmation contract

## Scope of this slice

Define a provider-neutral contract for reviewing proposed idea creates and updates before any Notion mutation. This slice does not expose write-capable MCP tools and does not write to Notion.

## Behaviour

- Create proposals have no current idea and produce a preview containing populated user-editable fields.
- Update proposals require a current idea and the proposed idea must target the same Notion page.
- Updates contain only fields whose values changed; clearing a field is represented explicitly by a before value and a null after value.
- System-managed fields (Idea ID, Notion page ID, Created and Last Updated) are not editable through this contract.
- Empty/no-op updates are rejected.
- Previews expire after a caller-selected lifetime greater than zero and no more than 30 minutes.
- A SHA-256 content hash binds confirmation to the exact operation, target and field diff. The preview ID is a separate random identifier.
- The confirmation request requires an explicit user-confirmed flag and both preview ID and preview hash.
- The preview-store port requires atomic, one-time consumption, hash matching and expiry enforcement.

## Stateless transport constraint

The production preview store must be durable and shared across requests and server instances. An in-memory store would lose previews on restart and would not provide reliable one-time consumption when multiple instances are running. A concrete store and MCP tools are deliberately deferred to the next implementation slice.

## Acceptance criteria

- Given a valid create proposal, when a preview is built, then only populated user-editable fields are included and no Notion write is performed.
- Given an update proposal, when a preview is built, then only changed user-editable fields are included.
- Given a field is cleared, when an update preview is built, then its previous value and explicit null after-value are represented.
- Given an update proposal references a different Notion page, when a preview is built, then it is rejected.
- Given an update contains no changes, when a preview is built, then it is rejected.
- Given an invalid or excessive lifetime, when a preview is built, then it is rejected.
- Given the same proposal is previewed twice, when hashes are calculated, then equivalent diffs have the same content hash but distinct preview IDs.
- Given a preview is confirmed, when its store consumes it, then the implementation must atomically validate its hash and expiry and prevent a second consumption.

## Deferred

- Persistent preview-store implementation.
- MCP preview and confirmation tools.
- Notion create/update calls.
- Idempotency and ambiguous-timeout reconciliation.
- Conflict detection against the latest Notion page.
- Dedicated test-database integration tests.
