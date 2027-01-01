using System.ComponentModel;
using IdeaForgeMCP.Server.Infrastructure.Notion;
using ModelContextProtocol.Server;

namespace IdeaForgeMCP.Server.Tools;

[McpServerToolType]
public sealed class IdeaBacklogTools(
    INotionConnectionValidator connectionValidator,
    INotionIdeaRepository ideaRepository)
{
    [McpServerTool(Name = "notion_validate_connection")]
    [Description("Checks access to the configured Idea Backlog database, discovers its live schema and reports whether it is compatible with the canonical idea model. Does not modify Notion content.")]
    public Task<NotionConnectionResult> ValidateNotionConnection(
        CancellationToken cancellationToken) =>
        connectionValidator.ValidateAsync(cancellationToken);

    [McpServerTool(Name = "notion_search_ideas")]
    [Description("Searches the configured Notion Idea Backlog by title and returns a page of canonical ideas. Use the returned nextCursor to request the next page. This operation is read-only.")]
    public Task<NotionIdeaSearchResult> SearchIdeas(
        [Description("Optional title text to search for. Omit to browse all ideas.")] string? titleQuery = null,
        [Description("Number of ideas to return (1-100). Defaults to 25.")] int pageSize = 25,
        [Description("Cursor returned by the previous search page. Omit for the first page.")] string? cursor = null,
        CancellationToken cancellationToken = default) =>
        ideaRepository.SearchAsync(titleQuery, pageSize, cursor, cancellationToken);

    [McpServerTool(Name = "notion_get_idea")]
    [Description("Retrieves one idea from the configured Notion Idea Backlog by its Notion page ID. This operation is read-only.")]
    public Task<IdeaForgeMCP.Server.Domain.Ideas.Idea?> GetIdea(
        [Description("The Notion page ID of the idea to retrieve.")] string pageId,
        CancellationToken cancellationToken = default) =>
        ideaRepository.GetByIdAsync(pageId, cancellationToken);
}
