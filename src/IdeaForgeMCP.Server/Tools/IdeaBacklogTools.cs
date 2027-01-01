using System.ComponentModel;
using IdeaForgeMCP.Server.Infrastructure.Notion;
using ModelContextProtocol.Server;

namespace IdeaForgeMCP.Server.Tools;

[McpServerToolType]
public sealed class IdeaBacklogTools(INotionConnectionValidator connectionValidator)
{
    [McpServerTool(Name = "notion_validate_connection")]
    [Description("Checks access to the configured Idea Backlog database, discovers its live schema and reports whether it is compatible with the canonical idea model. Does not modify Notion content.")]
    public Task<NotionConnectionResult> ValidateNotionConnection(
        CancellationToken cancellationToken) =>
        connectionValidator.ValidateAsync(cancellationToken);
}
