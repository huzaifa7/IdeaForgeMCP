using IdeaForgeMCP.Server.Domain.Ideas;

namespace IdeaForgeMCP.Server.Application.Ideas;

/// <summary>
/// Narrow application port for retrieving an idea snapshot by its provider page ID.
/// </summary>
public interface IIdeaLookup
{
    Task<Idea?> GetByIdAsync(string pageId, CancellationToken cancellationToken);
}
