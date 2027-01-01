namespace IdeaForgeMCP.Server.Infrastructure.Notion;

public sealed record NotionPropertyMapping(
    string CanonicalName,
    string NotionName,
    string ExpectedType,
    bool Required);

public sealed record NotionSchemaValidationResult(
    bool IsCompatible,
    IReadOnlyDictionary<string, NotionPropertyMapping> Mappings,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> MissingOptionalProperties);

public static class NotionIdeaSchemaMapper
{
    private static readonly NotionPropertyMapping[] ExpectedMappings =
    [
        new("Title", "Idea", "title", true),
        new("Problem", "Problem", "rich_text", false),
        new("TargetUser", "Target User", "rich_text", false),
        new("ProposedSolution", "Proposed Solution", "rich_text", false),
        new("ValueProposition", "Value Proposition", "rich_text", false),
        new("MvpScope", "MVP Scope", "rich_text", false),
        new("Risks", "Risks", "rich_text", false),
        new("Assumptions", "Assumptions", "rich_text", false),
        new("OpenQuestions", "Open Questions", "rich_text", false),
        new("EffortEstimate", "Effort Estimate", "select", false),
        new("Differentiation", "Differentiation", "rich_text", false),
        new("Urgency", "Urgency", "select", false),
        new("ValidationStatus", "Validation Status", "status", false),
        new("LifecycleStatus", "Lifecycle Status", "select", false),
        new("Categories", "Category", "multi_select", false),
        new("SourceAssistant", "Source Assistant", "select", false),
        new("SourceConversation", "Source Conversation", "url", false),
        new("ProvenanceNotes", "Provenance Notes", "rich_text", false),
        new("UserDecision", "User Decision", "select", false),
        new("IdeaId", "Idea ID", "unique_id", false),
        new("CreatedAt", "Created", "created_time", false),
        new("UpdatedAt", "Last Updated", "last_edited_time", false)
    ];

    public static NotionSchemaValidationResult Validate(NotionDatabaseSchema schema)
    {
        var mappings = new Dictionary<string, NotionPropertyMapping>(StringComparer.Ordinal);
        var errors = new List<string>();
        var missingOptional = new List<string>();

        foreach (var expected in ExpectedMappings)
        {
            if (!schema.Properties.TryGetValue(expected.NotionName, out var actual))
            {
                if (expected.Required)
                {
                    errors.Add($"Required property '{expected.NotionName}' is missing.");
                }
                else
                {
                    missingOptional.Add(expected.NotionName);
                }

                continue;
            }

            if (!string.Equals(actual.Type, expected.ExpectedType, StringComparison.Ordinal))
            {
                errors.Add(
                    $"Property '{expected.NotionName}' has type '{actual.Type}', expected '{expected.ExpectedType}'.");
                continue;
            }

            mappings.Add(expected.CanonicalName, expected);
        }

        return new NotionSchemaValidationResult(
            errors.Count == 0,
            mappings,
            errors,
            missingOptional);
    }
}
