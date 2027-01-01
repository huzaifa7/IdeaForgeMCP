namespace IdeaForgeMCP.Server.Infrastructure.Security;

public sealed class McpSecurityOptions
{
    public const string SectionName = "McpSecurity";

    public List<McpApiKey> ApiKeys { get; init; } = [];

    public int RateLimitPermitLimit { get; init; } = 60;

    public int RateLimitWindowSeconds { get; init; } = 60;
}

public sealed class McpApiKey
{
    public string ClientId { get; init; } = string.Empty;

    public string Key { get; init; } = string.Empty;
}
