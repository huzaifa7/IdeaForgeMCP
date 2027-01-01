using Microsoft.Extensions.Options;

namespace IdeaForgeMCP.Server.Infrastructure.Security;

public sealed class McpSecurityOptionsValidator : IValidateOptions<McpSecurityOptions>
{
    public ValidateOptionsResult Validate(string? name, McpSecurityOptions options)
    {
        var failures = new List<string>();

        if (options.ApiKeys.Count == 0)
        {
            failures.Add("At least one MCP API key must be configured.");
        }

        var clientIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var keys = new HashSet<string>(StringComparer.Ordinal);

        foreach (var apiKey in options.ApiKeys)
        {
            if (string.IsNullOrWhiteSpace(apiKey.ClientId))
            {
                failures.Add("Every MCP API key must have a client ID.");
            }
            else if (!clientIds.Add(apiKey.ClientId))
            {
                failures.Add($"The MCP client ID '{apiKey.ClientId}' is configured more than once.");
            }

            if (string.IsNullOrWhiteSpace(apiKey.Key) || apiKey.Key.Length < 32)
            {
                failures.Add($"The API key for client '{apiKey.ClientId}' must contain at least 32 characters.");
            }
            else if (!keys.Add(apiKey.Key))
            {
                failures.Add("MCP API keys must be unique.");
            }
        }

        if (options.RateLimitPermitLimit is < 1 or > 1000)
        {
            failures.Add("The MCP rate limit must be between 1 and 1000 requests.");
        }

        if (options.RateLimitWindowSeconds is < 1 or > 3600)
        {
            failures.Add("The MCP rate limit window must be between 1 and 3600 seconds.");
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}
