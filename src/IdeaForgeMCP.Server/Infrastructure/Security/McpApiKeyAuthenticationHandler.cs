using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace IdeaForgeMCP.Server.Infrastructure.Security;

public class McpApiKeyAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> schemeOptions,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IOptionsMonitor<McpSecurityOptions> securityOptions)
    : AuthenticationHandler<AuthenticationSchemeOptions>(schemeOptions, logger, encoder)
{
    public const string SchemeName = "McpApiKey";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("Authorization", out var authorizationHeader))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        if (!System.Net.Http.Headers.AuthenticationHeaderValue.TryParse(
                authorizationHeader.ToString(),
                out var parsedHeader) ||
            !string.Equals(parsedHeader.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(parsedHeader.Parameter))
        {
            return Task.FromResult(AuthenticateResult.Fail("A valid bearer token is required."));
        }

        var presentedKeyHash = SHA256.HashData(Encoding.UTF8.GetBytes(parsedHeader.Parameter));
        McpApiKey? matchingClient = null;
        foreach (var apiKey in securityOptions.CurrentValue.ApiKeys)
        {
            if (string.IsNullOrWhiteSpace(apiKey.Key))
            {
                continue;
            }

            var configuredKeyHash = SHA256.HashData(Encoding.UTF8.GetBytes(apiKey.Key));
            if (CryptographicOperations.FixedTimeEquals(presentedKeyHash, configuredKeyHash))
            {
                matchingClient = apiKey;
            }
        }

        if (matchingClient is null)
        {
            return Task.FromResult(AuthenticateResult.Fail("The supplied bearer token is invalid."));
        }

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, matchingClient.ClientId),
            new Claim(ClaimTypes.Name, matchingClient.ClientId)
        };
        var identity = new ClaimsIdentity(claims, SchemeName);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, SchemeName);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
