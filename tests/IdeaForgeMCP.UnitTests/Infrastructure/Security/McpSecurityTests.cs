using System.Text.Encodings.Web;
using IdeaForgeMCP.Server.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace IdeaForgeMCP.UnitTests.Infrastructure.Security;

public sealed class McpSecurityTests
{
    private const string ValidKey = "ideaforge-test-key-with-at-least-32-characters";

    [Fact]
    public void Validator_RejectsMissingApiKeys()
    {
        var result = new McpSecurityOptionsValidator().Validate(
            Options.DefaultName,
            new McpSecurityOptions());

        Assert.False(result.Succeeded);
        Assert.Contains(result.Failures!, failure => failure.Contains("At least one MCP API key"));
    }

    [Fact]
    public void Validator_RejectsDuplicateClientIds()
    {
        var options = new McpSecurityOptions
        {
            ApiKeys =
            [
                new McpApiKey { ClientId = "chatgpt", Key = ValidKey },
                new McpApiKey { ClientId = "ChatGPT", Key = "another-test-key-with-at-least-32-characters" }
            ]
        };

        var result = new McpSecurityOptionsValidator().Validate(Options.DefaultName, options);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Failures!, failure => failure.Contains("configured more than once"));
    }

    [Fact]
    public void Validator_RejectsWeakKeysAndInvalidRateLimits()
    {
        var options = new McpSecurityOptions
        {
            ApiKeys = [new McpApiKey { ClientId = "chatgpt", Key = "too-short" }],
            RateLimitPermitLimit = 0,
            RateLimitWindowSeconds = 3601
        };

        var result = new McpSecurityOptionsValidator().Validate(Options.DefaultName, options);

        Assert.False(result.Succeeded);
        Assert.Equal(3, result.Failures!.Count());
    }

    [Fact]
    public async Task AuthenticationHandler_AuthenticatesConfiguredClient()
    {
        var result = await AuthenticateAsync($"Bearer {ValidKey}");

        Assert.True(result.Succeeded);
        Assert.Equal("chatgpt", result.Principal?.Identity?.Name);
        Assert.Equal("chatgpt", result.Principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value);
    }

    [Fact]
    public async Task AuthenticationHandler_RejectsUnknownKey()
    {
        var result = await AuthenticateAsync("Bearer an-unknown-key-that-is-not-configured");

        Assert.False(result.Succeeded);
        Assert.Equal("The supplied bearer token is invalid.", result.Failure?.Message);
    }

    [Fact]
    public async Task AuthenticationHandler_ReturnsNoResultWhenHeaderIsMissing()
    {
        var result = await AuthenticateAsync(null);

        Assert.False(result.Succeeded);
        Assert.Null(result.Failure);
        Assert.True(result.None);
    }

    private static async Task<AuthenticateResult> AuthenticateAsync(string? authorizationHeader)
    {
        var schemeOptions = new Mock<IOptionsMonitor<AuthenticationSchemeOptions>>();
        schemeOptions.Setup(options => options.Get(It.IsAny<string>()))
            .Returns(new AuthenticationSchemeOptions());

        var securityOptions = new Mock<IOptionsMonitor<McpSecurityOptions>>();
        securityOptions.Setup(options => options.CurrentValue)
            .Returns(new McpSecurityOptions
            {
                ApiKeys = [new McpApiKey { ClientId = "chatgpt", Key = ValidKey }]
            });

        var handler = new TestMcpApiKeyAuthenticationHandler(
            schemeOptions.Object,
            NullLoggerFactory.Instance,
            UrlEncoder.Default,
            securityOptions.Object);
        var context = new DefaultHttpContext();
        if (authorizationHeader is not null)
        {
            context.Request.Headers.Authorization = authorizationHeader;
        }

        await handler.InitializeAsync(
            new AuthenticationScheme(
                McpApiKeyAuthenticationHandler.SchemeName,
                McpApiKeyAuthenticationHandler.SchemeName,
                typeof(McpApiKeyAuthenticationHandler)),
            context);

        return await handler.AuthenticateAsync();
    }

    private sealed class TestMcpApiKeyAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> schemeOptions,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IOptionsMonitor<McpSecurityOptions> securityOptions)
        : McpApiKeyAuthenticationHandler(schemeOptions, logger, encoder, securityOptions);
}
