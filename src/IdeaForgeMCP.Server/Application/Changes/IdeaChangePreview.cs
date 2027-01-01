using IdeaForgeMCP.Server.Domain.Ideas;

namespace IdeaForgeMCP.Server.Application.Changes;

public enum IdeaChangeKind
{
    Create,
    Update
}

/// <summary>
/// A proposed full canonical idea state. For updates, Current is the snapshot
/// used to construct the preview; Proposed contains the intended resulting state.
/// </summary>
public sealed record IdeaChangeProposal(
    IdeaChangeKind Kind,
    Idea? Current,
    Idea Proposed);

/// <summary>
/// A field-level, human-readable difference. A null After value means the field
/// is explicitly proposed to be cleared; it is not an omitted change.
/// </summary>
public sealed record IdeaFieldChange(
    string FieldName,
    string? Before,
    string? After);

/// <summary>
/// An immutable preview. PreviewHash binds confirmation to the exact diff,
/// while PreviewId identifies the one-time preview record held by the store.
/// </summary>
public sealed record IdeaChangePreview(
    Guid PreviewId,
    IdeaChangeKind Kind,
    string? TargetPageId,
    string PreviewHash,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    IReadOnlyList<IdeaFieldChange> Changes);

public sealed record ConfirmIdeaChangeRequest(
    Guid PreviewId,
    string PreviewHash,
    bool UserConfirmed);

/// <summary>
/// Implementations must make TryConsumeAsync atomic: a preview may be consumed
/// successfully at most once, only when its hash matches and it has not expired.
/// Store implementations must be shared/durable across stateless MCP requests.
/// </summary>
public interface IIdeaChangePreviewStore
{
    Task SaveAsync(IdeaChangePreview preview, CancellationToken cancellationToken);

    Task<IdeaChangePreview?> GetAsync(
        Guid previewId,
        CancellationToken cancellationToken);

    Task<bool> TryConsumeAsync(
        Guid previewId,
        string previewHash,
        DateTimeOffset now,
        CancellationToken cancellationToken);
}
