using IdeaForgeMCP.Server.Domain.Ideas;
using IdeaForgeMCP.Server.Application.Ideas;

namespace IdeaForgeMCP.Server.Application.Changes;

public enum IdeaChangeConfirmationStatus
{
    Confirmed,
    UserConfirmationRequired,
    PreviewNotFoundOrExpired,
    PreviewAlreadyConsumed,
    PreviewHashMismatch,
    PreviewStoreUnavailable,
    WriterUnavailable,
    WriteFailed,
    OutcomeUnknown,
    PreviewStale,
    TargetNotFound
}

public sealed record IdeaChangeConfirmationResult(
    IdeaChangeConfirmationStatus Status,
    string Message,
    string? NotionPageId = null,
    string? IdeaId = null);

public sealed record IdeaChangePreviewLookupResult(
    bool Found,
    string Message,
    IdeaChangePreview? Preview);

/// <summary>
/// Coordinates preview persistence, explicit confirmation and a single Notion write attempt.
/// </summary>
public sealed class IdeaChangePreviewWorkflow(
    IIdeaLookup ideaRepository,
    IIdeaChangePreviewStore? previewStore = null,
    IIdeaChangeWriter? changeWriter = null)
{
    private static readonly TimeSpan PreviewLifetime = TimeSpan.FromMinutes(10);

    public async Task<IdeaChangePreview> PreviewCreateAsync(
        IdeaDraft draft,
        CancellationToken cancellationToken)
    {
        var store = GetStore();
        ArgumentNullException.ThrowIfNull(draft);

        // The placeholder is never persisted to Notion. Create previews have no target page.
        var proposed = draft.ToIdea("pending-create");
        var preview = IdeaChangePreviewBuilder.Build(
            new IdeaChangeProposal(IdeaChangeKind.Create, null, proposed),
            DateTimeOffset.UtcNow,
            PreviewLifetime);

        await store.SaveAsync(preview, cancellationToken);
        return preview;
    }

    public async Task<IdeaChangePreview?> PreviewUpdateAsync(
        string pageId,
        IdeaDraft draft,
        CancellationToken cancellationToken)
    {
        var store = GetStore();
        ArgumentException.ThrowIfNullOrWhiteSpace(pageId);
        ArgumentNullException.ThrowIfNull(draft);

        var current = await ideaRepository.GetByIdAsync(pageId, cancellationToken);
        if (current is null)
        {
            return null;
        }

        var proposed = draft.ApplyTo(current);
        var preview = IdeaChangePreviewBuilder.Build(
            new IdeaChangeProposal(IdeaChangeKind.Update, current, proposed),
            DateTimeOffset.UtcNow,
            PreviewLifetime);

        await store.SaveAsync(preview, cancellationToken);
        return preview;
    }

    public async Task<IdeaChangeConfirmationResult> ConfirmAsync(
        ConfirmIdeaChangeRequest request,
        CancellationToken cancellationToken)
    {
        if (previewStore is null)
        {
            return new(IdeaChangeConfirmationStatus.PreviewStoreUnavailable,
                "Preview storage is not configured. Configure ConnectionStrings__IdeaForge and restart the server.");
        }

        if (!request.UserConfirmed)
        {
            return new(IdeaChangeConfirmationStatus.UserConfirmationRequired,
                "No change was made. Explicit user confirmation is required.");
        }

        var preview = await previewStore.GetAsync(request.PreviewId, cancellationToken);
        if (preview is null)
        {
            return new(IdeaChangeConfirmationStatus.PreviewNotFoundOrExpired,
                "The preview was not found, has expired, or has already been consumed. Create a new preview.");
        }

        if (!string.Equals(preview.PreviewHash, request.PreviewHash, StringComparison.Ordinal))
        {
            return new(IdeaChangeConfirmationStatus.PreviewHashMismatch,
                "The supplied preview hash does not match. No change was made.");
        }

        var consumed = await previewStore.TryConsumeAsync(
            request.PreviewId,
            request.PreviewHash,
            DateTimeOffset.UtcNow,
            cancellationToken);

        if (!consumed)
        {
            return new(IdeaChangeConfirmationStatus.PreviewAlreadyConsumed,
                "The preview could not be consumed because it expired or another request already consumed it. No Notion write was attempted.");
        }

        if (changeWriter is null)
        {
            return new(IdeaChangeConfirmationStatus.WriterUnavailable,
                "The preview was consumed, but Notion write execution is not configured.");
        }

        var execution = await changeWriter.ExecuteAsync(preview, cancellationToken);
        var status = execution.Status switch
        {
            IdeaChangeExecutionStatus.Written => IdeaChangeConfirmationStatus.Confirmed,
            IdeaChangeExecutionStatus.PreviewStale => IdeaChangeConfirmationStatus.PreviewStale,
            IdeaChangeExecutionStatus.TargetNotFound => IdeaChangeConfirmationStatus.TargetNotFound,
            IdeaChangeExecutionStatus.OutcomeUnknown => IdeaChangeConfirmationStatus.OutcomeUnknown,
            _ => IdeaChangeConfirmationStatus.WriteFailed
        };

        return new(status, execution.Message, execution.NotionPageId, execution.IdeaId);
    }

    private IIdeaChangePreviewStore GetStore() =>
        previewStore ?? throw new InvalidOperationException(
            "Preview storage is not configured. Configure ConnectionStrings__IdeaForge and restart the server.");
}
