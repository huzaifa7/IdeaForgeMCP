using System.Net;
using System.Text;
using IdeaForgeMCP.Server.Infrastructure.Notion;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace IdeaForgeMCP.UnitTests.Infrastructure.Notion;

public sealed class NotionIdeaRepositoryTests
{
    [Fact]
    public async Task SearchAsync_WhenResultsContainMorePages_ReturnsIdeasAndCursor()
    {
        var handler = new QueueHttpMessageHandler(
            Response("""{"properties":{"Idea":{"type":"title","title":{}}}}"""),
            Response("""{"results":[{"id":"page-1","properties":{"Idea":{"title":[{"plain_text":"First idea"}]}}}],"has_more":true,"next_cursor":"cursor-2"}"""));
        var repository = CreateRepository(handler);

        var result = await repository.SearchAsync(null, 25, null, CancellationToken.None);

        var idea = Assert.Single(result.Ideas);
        Assert.Equal("First idea", idea.Title);
        Assert.Equal("page-1", idea.NotionPageId);
        Assert.True(result.HasMore);
        Assert.Equal("cursor-2", result.NextCursor);
        Assert.Equal(HttpMethod.Post, handler.Requests[1].Method);
        Assert.Contains("/data_sources/ds-1/query", handler.Requests[1].RequestUri!.ToString());
        Assert.Contains("\"page_size\":25", handler.Bodies[1]);
    }

    [Fact]
    public async Task SearchAsync_WhenTitleQueryProvided_AddsNotionTitleFilter()
    {
        var handler = new QueueHttpMessageHandler(
            Response("""{"properties":{"Idea":{"type":"title","title":{}}}}"""),
            Response("""{"results":[],"has_more":false,"next_cursor":null}"""));
        var repository = CreateRepository(handler);

        await repository.SearchAsync("renewal", 10, null, CancellationToken.None);

        Assert.Contains("\"title\":{\"contains\":\"renewal\"}", handler.Bodies[1]);
    }

    [Fact]
    public async Task GetByIdAsync_WhenPageExists_MapsCanonicalIdea()
    {
        var handler = new QueueHttpMessageHandler(
            Response("""{"properties":{"Idea":{"type":"title","title":{}}}}"""),
            Response("""{"id":"page-1","properties":{"Idea":{"title":[{"plain_text":"Retrieved idea"}]}}}"""));
        var repository = CreateRepository(handler);

        var idea = await repository.GetByIdAsync("page-1", CancellationToken.None);

        Assert.NotNull(idea);
        Assert.Equal("Retrieved idea", idea.Title);
        Assert.Equal("page-1", idea.NotionPageId);
        Assert.Equal(HttpMethod.Get, handler.Requests[1].Method);
        Assert.Contains("/pages/page-1", handler.Requests[1].RequestUri!.ToString());
    }

    [Fact]
    public async Task SearchAsync_WhenPageSizeIsOutsideSupportedRange_Throws()
    {
        var handler = new QueueHttpMessageHandler();
        var repository = CreateRepository(handler);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => repository.SearchAsync(null, 101, null, CancellationToken.None));
        Assert.Empty(handler.Requests);
    }

    private static NotionIdeaRepository CreateRepository(QueueHttpMessageHandler handler)
    {
        var client = new HttpClient(handler) { BaseAddress = new Uri("https://api.notion.com/v1/") };
        return new NotionIdeaRepository(
            client,
            Options.Create(new NotionOptions
            {
                ApiKey = "test-token",
                DatabaseId = "db-1",
                DataSourceId = "ds-1",
                ApiVersion = "2026-12-01"
            }));
    }

    private static HttpResponseMessage Response(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private sealed class QueueHttpMessageHandler(params HttpResponseMessage[] responses) : HttpMessageHandler
    {
        private readonly Queue<HttpResponseMessage> _responses = new(responses);
        public List<HttpRequestMessage> Requests { get; } = [];
        public List<string> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Requests.Add(request);
            Bodies.Add(request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken));
            return _responses.Dequeue();
        }
    }
}
