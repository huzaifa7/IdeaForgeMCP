namespace IdeaForgeMCP.Server.Application.Changes;

public enum IdeaChangeExecutionStatus
{
    Written,
    TargetNotFound,
    PreviewStale,
    WriteFailed,
    OutcomeUnknown
}

public sealed record IdeaChangeExecutionResult(
    IdeaChangeExecutionStatus Status,
    string Message,
    string? NotionPageId = null,
    string? IdeaId = null);

/// <summary>
/// Executes a previously confirmed change. Implementations must not retry writes
/// automatically because a timed-out create may already have succeeded.
/// </summary>
public interface IIdeaChangeWriter
{
    Task<IdeaChangeExecutionResult> ExecuteAsync(
        IdeaChangePreview preview,
        CancellationToken cancellationToken);
}
