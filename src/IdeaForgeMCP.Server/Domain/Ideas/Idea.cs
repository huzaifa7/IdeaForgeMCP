namespace IdeaForgeMCP.Server.Domain.Ideas;

public sealed record Idea
{
    public required string Title { get; init; }
    public string? IdeaId { get; init; }
    public string? Problem { get; init; }
    public string? TargetUser { get; init; }
    public string? ProposedSolution { get; init; }
    public string? ValueProposition { get; init; }
    public string? MvpScope { get; init; }
    public string? Risks { get; init; }
    public string? Assumptions { get; init; }
    public string? OpenQuestions { get; init; }
    public string? EffortEstimate { get; init; }
    public string? Differentiation { get; init; }
    public string? Urgency { get; init; }
    public string? ValidationStatus { get; init; }
    public string? LifecycleStatus { get; init; }
    public IReadOnlyList<string> Categories { get; init; } = [];
    public string? SourceAssistant { get; init; }
    public Uri? SourceConversation { get; init; }
    public string? ProvenanceNotes { get; init; }
    public string? UserDecision { get; init; }
    public DateTimeOffset? CreatedAt { get; init; }
    public DateTimeOffset? UpdatedAt { get; init; }
    public required string NotionPageId { get; init; }
}
