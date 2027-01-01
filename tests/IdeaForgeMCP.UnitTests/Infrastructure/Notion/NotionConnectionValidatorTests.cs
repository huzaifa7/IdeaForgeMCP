using System.Net;
using System.Net.Http.Json;
using IdeaForgeMCP.Server.Infrastructure.Notion;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Moq.Protected;
using Xunit;

namespace IdeaForgeMCP.UnitTests.Infrastructure.Notion;

public sealed class NotionConnectionValidatorTests
{
    [Fact]
    public async Task ValidateAsync_WhenNotConfigured_ReturnsActionableResultWithoutCallingNotion()
    {
        // HttpClient disposes its handler; a loose mock allows that normal lifecycle call.
        // The explicit SendAsync verification below still proves no HTTP request was made.
        var handler = new Mock<HttpMessageHandler>(MockBehavior.Loose);
        using var client = new HttpClient(handler.Object)
        {
            BaseAddress = new Uri("https://api.notion.com/v1/")
        };
        var validator = new NotionConnectionValidator(
            client,
            Options.Create(new NotionOptions()),
            NullLogger<NotionConnectionValidator>.Instance);

        var result = await validator.ValidateAsync(CancellationToken.None);

        Assert.False(result.Success);
        Assert.Contains("Notion is not configured", result.Message);
        handler.Protected().Verify(
            "SendAsync",
            Times.Never(),
            ItExpr.IsAny<HttpRequestMessage>(),
            ItExpr.IsAny<CancellationToken>());
    }

    [Fact]
    public async Task ValidateAsync_WhenDatabaseAndSchemaAreAccessible_ReturnsDataSourceAndPropertyCount()
    {
        var properties = Enumerable.Range(1, 22)
            .ToDictionary(index => $"property-{index}", _ => new { type = "rich_text" });

        // HttpClient disposes its handler; request-count verification remains strict about HTTP calls.
        var handler = new Mock<HttpMessageHandler>(MockBehavior.Loose);
        handler.Protected()
            .SetupSequence<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new
                {
                    data_sources = new[] { new { id = "test-data-source" } }
                })
            })
            .ReturnsAsync(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { properties })
            });

        using var client = new HttpClient(handler.Object)
        {
            BaseAddress = new Uri("https://api.notion.com/v1/")
        };
        var validator = new NotionConnectionValidator(
            client,
            Options.Create(new NotionOptions
            {
                ApiKey = "unit-test-token",
                DatabaseId = "test-database"
            }),
            NullLogger<NotionConnectionValidator>.Instance);

        var result = await validator.ValidateAsync(CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal("test-data-source", result.DataSourceId);
        Assert.Equal(22, result.PropertyCount);
        handler.Protected().Verify(
            "SendAsync",
            Times.Exactly(2),
            ItExpr.IsAny<HttpRequestMessage>(),
            ItExpr.IsAny<CancellationToken>());
    }
}
