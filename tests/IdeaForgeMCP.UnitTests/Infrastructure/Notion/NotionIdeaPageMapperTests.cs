using System.Text.Json;
using IdeaForgeMCP.Server.Infrastructure.Notion;
using Xunit;

namespace IdeaForgeMCP.UnitTests.Infrastructure.Notion;

public sealed class NotionIdeaPageMapperTests
{
    [Fact]
    public void Map_WhenAllSupportedPropertiesArePresent_MapsThemToCanonicalIdea()
    {
        using var schemaDocument = JsonDocument.Parse("""
        {
          "properties": {
            "Idea": {"type":"title","title":{}},
            "Problem": {"type":"rich_text","rich_text":{}},
            "Target User": {"type":"rich_text","rich_text":{}},
            "Proposed Solution": {"type":"rich_text","rich_text":{}},
            "Value Proposition": {"type":"rich_text","rich_text":{}},
            "MVP Scope": {"type":"rich_text","rich_text":{}},
            "Risks": {"type":"rich_text","rich_text":{}},
            "Assumptions": {"type":"rich_text","rich_text":{}},
            "Open Questions": {"type":"rich_text","rich_text":{}},
            "Effort Estimate": {"type":"select","select":{}},
            "Differentiation": {"type":"rich_text","rich_text":{}},
            "Urgency": {"type":"select","select":{}},
            "Validation Status": {"type":"status","status":{}},
            "Lifecycle Status": {"type":"select","select":{}},
            "Category": {"type":"multi_select","multi_select":{}},
            "Source Assistant": {"type":"select","select":{}},
            "Source Conversation": {"type":"url","url":{}},
            "Provenance Notes": {"type":"rich_text","rich_text":{}},
            "User Decision": {"type":"select","select":{}},
            "Idea ID": {"type":"unique_id","unique_id":{}},
            "Created": {"type":"created_time","created_time":{}},
            "Last Updated": {"type":"last_edited_time","last_edited_time":{}}
          }
        }
        """);
        var schema = NotionIdeaSchemaMapper.Validate(NotionDatabaseSchema.Parse(schemaDocument.RootElement));
        using var page = JsonDocument.Parse("""
        {
          "id":"page-123",
          "properties": {
            "Idea":{"title":[{"plain_text":"IdeaForgeMCP"}]},
            "Problem":{"rich_text":[{"plain_text":"Fragmented ideas"}]},
            "Target User":{"rich_text":[{"plain_text":"Solo builder"}]},
            "Proposed Solution":{"rich_text":[{"plain_text":"A dedicated MCP"}]},
            "Value Proposition":{"rich_text":[{"plain_text":"Capture ideas reliably"}]},
            "MVP Scope":{"rich_text":[{"plain_text":"Notion integration"}]},
            "Risks":{"rich_text":[{"plain_text":"API changes"}]},
            "Assumptions":{"rich_text":[{"plain_text":"Notion remains source of truth"}]},
            "Open Questions":{"rich_text":[{"plain_text":"Which assistant next?"}]},
            "Effort Estimate":{"select":{"name":"M"}},
            "Differentiation":{"rich_text":[{"plain_text":"Purpose-built"}]},
            "Urgency":{"select":{"name":"High"}},
            "Validation Status":{"status":{"name":"Validated"}},
            "Lifecycle Status":{"select":{"name":"In Progress"}},
            "Category":{"multi_select":[{"name":"Developer Tools"},{"name":"AI"}]},
            "Source Assistant":{"select":{"name":"ChatGPT"}},
            "Source Conversation":{"url":"https://example.com/conversation"},
            "Provenance Notes":{"rich_text":[{"plain_text":"Captured during planning"}]},
            "User Decision":{"select":{"name":"Approved"}},
            "Idea ID":{"unique_id":{"prefix":"IDEA","number":42}},
            "Created":{"created_time":"2026-12-01T10:00:00.000Z"},
            "Last Updated":{"last_edited_time":"2026-12-02T11:30:00.000Z"}
          }
        }
        """);

        var idea = NotionIdeaPageMapper.Map(page.RootElement, schema);

        Assert.Equal("IdeaForgeMCP", idea.Title);
        Assert.Equal("IDEA-42", idea.IdeaId);
        Assert.Equal("Fragmented ideas", idea.Problem);
        Assert.Equal("Solo builder", idea.TargetUser);
        Assert.Equal("A dedicated MCP", idea.ProposedSolution);
        Assert.Equal("Capture ideas reliably", idea.ValueProposition);
        Assert.Equal("Notion integration", idea.MvpScope);
        Assert.Equal("API changes", idea.Risks);
        Assert.Equal("Notion remains source of truth", idea.Assumptions);
        Assert.Equal("Which assistant next?", idea.OpenQuestions);
        Assert.Equal("M", idea.EffortEstimate);
        Assert.Equal("Purpose-built", idea.Differentiation);
        Assert.Equal("High", idea.Urgency);
        Assert.Equal("Validated", idea.ValidationStatus);
        Assert.Equal("In Progress", idea.LifecycleStatus);
        Assert.Equal(new[] { "Developer Tools", "AI" }, idea.Categories);
        Assert.Equal("ChatGPT", idea.SourceAssistant);
        Assert.Equal(new Uri("https://example.com/conversation"), idea.SourceConversation);
        Assert.Equal("Captured during planning", idea.ProvenanceNotes);
        Assert.Equal("Approved", idea.UserDecision);
        Assert.Equal(DateTimeOffset.Parse("2026-12-01T10:00:00.000Z"), idea.CreatedAt);
        Assert.Equal(DateTimeOffset.Parse("2026-12-02T11:30:00.000Z"), idea.UpdatedAt);
        Assert.Equal("page-123", idea.NotionPageId);
    }

    [Fact]
    public void Map_WhenOptionalPropertiesAreAbsent_LeavesThemNullOrEmpty()
    {
        using var schemaDocument = JsonDocument.Parse("""
        {"properties":{"Idea":{"type":"title","title":{}}}}
        """);
        var schema = NotionIdeaSchemaMapper.Validate(NotionDatabaseSchema.Parse(schemaDocument.RootElement));
        using var page = JsonDocument.Parse("""
        {"id":"page-456","properties":{"Idea":{"title":[{"plain_text":"Minimal idea"}]}}}
        """);

        var idea = NotionIdeaPageMapper.Map(page.RootElement, schema);

        Assert.Equal("Minimal idea", idea.Title);
        Assert.Null(idea.Problem);
        Assert.Empty(idea.Categories);
        Assert.Null(idea.IdeaId);
        Assert.Equal("page-456", idea.NotionPageId);
    }

    [Fact]
    public void Map_WhenSchemaIsIncompatible_ThrowsInsteadOfReturningPartialIdea()
    {
        using var schemaDocument = JsonDocument.Parse("""{"properties":{}}""");
        var schema = NotionIdeaSchemaMapper.Validate(NotionDatabaseSchema.Parse(schemaDocument.RootElement));
        using var page = JsonDocument.Parse("""{"id":"page-789","properties":{}}""");

        Assert.Throws<InvalidOperationException>(() => NotionIdeaPageMapper.Map(page.RootElement, schema));
    }
}
