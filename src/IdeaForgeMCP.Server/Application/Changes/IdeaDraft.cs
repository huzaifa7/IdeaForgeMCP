using IdeaForgeMCP.Server.Domain.Ideas;

namespace IdeaForgeMCP.Server.Application.Changes;

/// <summary>
/// User-editable idea fields accepted by preview tools. System-managed Notion
/// identifiers and timestamps are deliberately excluded.
/// </summary>
public sealed record IdeaDraft
{
    public required string Title { get; init; }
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

    public Idea ToIdea(string notionPageId) => new()
    {
        Title = Title,
        Problem = Problem,
        TargetUser = TargetUser,
        ProposedSolution = ProposedSolution,
        ValueProposition = ValueProposition,
        MvpScope = MvpScope,
        Risks = Risks,
        Assumptions = Assumptions,
        OpenQuestions = OpenQuestions,
        EffortEstimate = EffortEstimate,
        Differentiation = Differentiation,
        Urgency = Urgency,
        ValidationStatus = ValidationStatus,
        LifecycleStatus = LifecycleStatus,
        Categories = Categories.ToArray(),
        SourceAssistant = SourceAssistant,
        SourceConversation = SourceConversation,
        ProvenanceNotes = ProvenanceNotes,
        UserDecision = UserDecision,
        NotionPageId = notionPageId
    };

    public Idea ApplyTo(Idea current) => current with
    {
        Title = Title,
        Problem = Problem,
        TargetUser = TargetUser,
        ProposedSolution = ProposedSolution,
        ValueProposition = ValueProposition,
        MvpScope = MvpScope,
        Risks = Risks,
        Assumptions = Assumptions,
        OpenQuestions = OpenQuestions,
        EffortEstimate = EffortEstimate,
        Differentiation = Differentiation,
        Urgency = Urgency,
        ValidationStatus = ValidationStatus,
        LifecycleStatus = LifecycleStatus,
        Categories = Categories.ToArray(),
        SourceAssistant = SourceAssistant,
        SourceConversation = SourceConversation,
        ProvenanceNotes = ProvenanceNotes,
        UserDecision = UserDecision
    };
}
