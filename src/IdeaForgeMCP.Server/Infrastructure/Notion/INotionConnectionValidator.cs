namespace IdeaForgeMCP.Server.Infrastructure.Notion;

public interface INotionConnectionValidator
{
    Task<NotionConnectionResult> ValidateAsync(CancellationToken cancellationToken);
}

public sealed record NotionConnectionResult(
    bool Success,
    string Message,
    string? DataSourceId = null,
    int PropertyCount = 0,
    bool SchemaCompatible = false,
    IReadOnlyList<string>? SchemaErrors = null,
    IReadOnlyList<string>? MissingOptionalProperties = null)
{
    public bool WriteCapabilityEnabled => Success && SchemaCompatible;
}
