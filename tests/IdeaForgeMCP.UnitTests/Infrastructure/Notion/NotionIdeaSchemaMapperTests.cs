using System.Text.Json;
using IdeaForgeMCP.Server.Infrastructure.Notion;
using Xunit;

namespace IdeaForgeMCP.UnitTests.Infrastructure.Notion;

public sealed class NotionIdeaSchemaMapperTests
{
    [Fact]
    public void Validate_WhenLiveIdeaBacklogSchemaIsProvided_MapsAllCanonicalFields()
    {
        using var document = JsonDocument.Parse(LiveSchema);
        var schema = NotionDatabaseSchema.Parse(document.RootElement);

        var result = NotionIdeaSchemaMapper.Validate(schema);

        Assert.True(result.IsCompatible);
        Assert.Equal(22, result.Mappings.Count);
        Assert.Empty(result.Errors);
        Assert.Empty(result.MissingOptionalProperties);
        Assert.Contains("Validated", schema.Properties["Validation Status"].Options);
    }

    [Fact]
    public void Validate_WhenOptionalPropertyIsMissing_LeavesItUnmapped()
    {
        using var document = JsonDocument.Parse("""
        {
          "properties": {
            "Idea": { "type": "title", "title": {} }
          }
        }
        """);
        var schema = NotionDatabaseSchema.Parse(document.RootElement);

        var result = NotionIdeaSchemaMapper.Validate(schema);

        Assert.True(result.IsCompatible);
        Assert.Single(result.Mappings);
        Assert.Contains("Problem", result.MissingOptionalProperties);
    }

    [Fact]
    public void Validate_WhenRequiredTitleIsMissing_DisablesCompatibility()
    {
        using var document = JsonDocument.Parse("""{ "properties": {} }""");
        var schema = NotionDatabaseSchema.Parse(document.RootElement);

        var result = NotionIdeaSchemaMapper.Validate(schema);

        Assert.False(result.IsCompatible);
        Assert.Contains(result.Errors, error => error.Contains("Required property 'Idea' is missing."));
    }

    [Fact]
    public void Validate_WhenMappedPropertyHasWrongType_ReportsMismatch()
    {
        using var document = JsonDocument.Parse("""
        {
          "properties": {
            "Idea": { "type": "rich_text", "rich_text": {} }
          }
        }
        """);
        var schema = NotionDatabaseSchema.Parse(document.RootElement);

        var result = NotionIdeaSchemaMapper.Validate(schema);

        Assert.False(result.IsCompatible);
        Assert.Contains(result.Errors, error => error.Contains("expected 'title'"));
    }

    private const string LiveSchema = """
    {
      "properties": {
        "Assumptions": { "type": "rich_text", "rich_text": {} },
        "Category": { "type": "multi_select", "multi_select": { "options": [{"name":"Micro-SaaS"}] } },
        "Created": { "type": "created_time", "created_time": {} },
        "Differentiation": { "type": "rich_text", "rich_text": {} },
        "Effort Estimate": { "type": "select", "select": { "options": [{"name":"XS"}] } },
        "Idea": { "type": "title", "title": {} },
        "Idea ID": { "type": "unique_id", "unique_id": {} },
        "Last Updated": { "type": "last_edited_time", "last_edited_time": {} },
        "Lifecycle Status": { "type": "select", "select": { "options": [{"name":"Inbox"}] } },
        "MVP Scope": { "type": "rich_text", "rich_text": {} },
        "Open Questions": { "type": "rich_text", "rich_text": {} },
        "Problem": { "type": "rich_text", "rich_text": {} },
        "Proposed Solution": { "type": "rich_text", "rich_text": {} },
        "Provenance Notes": { "type": "rich_text", "rich_text": {} },
        "Risks": { "type": "rich_text", "rich_text": {} },
        "Source Assistant": { "type": "select", "select": { "options": [{"name":"ChatGPT"}] } },
        "Source Conversation": { "type": "url", "url": {} },
        "Target User": { "type": "rich_text", "rich_text": {} },
        "Urgency": { "type": "select", "select": { "options": [{"name":"Low"}] } },
        "User Decision": { "type": "select", "select": { "options": [{"name":"Unreviewed"}] } },
        "Validation Status": { "type": "status", "status": { "groups": { "to_do": [{"name":"Unvalidated"}], "complete": [{"name":"Validated"}] } } },
        "Value Proposition": { "type": "rich_text", "rich_text": {} }
      }
    }
    """;
}
