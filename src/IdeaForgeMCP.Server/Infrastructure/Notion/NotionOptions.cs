namespace IdeaForgeMCP.Server.Infrastructure.Notion;

public sealed class NotionOptions
{
    public const string SectionName = "Notion";

    public string? ApiKey { get; init; }

    public string? DatabaseId { get; init; }

    public string? DataSourceId { get; init; }

    public string ApiVersion { get; init; } = "2026-12-01";
}
