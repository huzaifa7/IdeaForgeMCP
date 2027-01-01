using System.Net;
using System.Text;
using IdeaForgeMCP.Server.Application.Changes;
using IdeaForgeMCP.Server.Application.Ideas;
using IdeaForgeMCP.Server.Domain.Ideas;
using IdeaForgeMCP.Server.Infrastructure.Notion;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace IdeaForgeMCP.UnitTests.Infrastructure.Notion;

public sealed class NotionIdeaChangeWriterTests
{
    [Fact]
    public async Task ExecuteAsync_CreatePreviewPostsOnlyPreviewFieldsToConfiguredDataSource()
    {
        var handler = new QueueHttpMessageHandler(
            Response("""{"properties":{"Idea":{"type":"title","title":{}}}}"""),
            Response("""{"id":"new-page","properties":{"Idea":{"title":[{"plain_text":"New idea"}]}}}"""));
        var lookup = new Mock<IIdeaLookup>();
        var writer = CreateWriter(handler, lookup.Object);
        var preview = CreatePreview(IdeaChangeKind.Create, null,
            new IdeaFieldChange("Title", null, "New idea"));

        var result = await writer.ExecuteAsync(preview, CancellationToken.None);

        Assert.Equal(IdeaChangeExecutionStatus.Written, result.Status);
        Assert.Equal("new-page", result.NotionPageId);
        Assert.Equal(HttpMethod.Post, handler.Requests[1].Method);
        Assert.Contains("\"data_source_id\":\"ds-1\"", handler.Bodies[1]);
        Assert.Contains("\"Idea\":{\"title\":[{\"text\":{\"content\":\"New idea\"}}]}", handler.Bodies[1]);
        lookup.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ExecuteAsync_UpdatePreviewRejectsChangedBeforeValueWithoutSendingPatch()
    {
        var handler = new QueueHttpMessageHandler(
            Response("""{"properties":{"Idea":{"type":"title","title":{}}}}"""));
        var lookup = new Mock<IIdeaLookup>();
        lookup.Setup(x => x.GetByIdAsync("page-1", CancellationToken.None))
            .ReturnsAsync(new Idea { NotionPageId = "page-1", Title = "Changed elsewhere" });
        var writer = CreateWriter(handler, lookup.Object);
        var preview = CreatePreview(IdeaChangeKind.Update, "page-1",
            new IdeaFieldChange("Title", "Original title", "Proposed title"));

        var result = await writer.ExecuteAsync(preview, CancellationToken.None);

        Assert.Equal(IdeaChangeExecutionStatus.PreviewStale, result.Status);
        Assert.Single(handler.Requests);
        lookup.VerifyAll();
    }

    private static NotionIdeaChangeWriter CreateWriter(
        QueueHttpMessageHandler handler,
        IIdeaLookup lookup)
    {
        var client = new HttpClient(handler) { BaseAddress = new Uri("https://api.notion.com/v1/") };
        return new NotionIdeaChangeWriter(
            client,
            Options.Create(new NotionOptions
            {
                ApiKey = "test-token",
                DatabaseId = "db-1",
                DataSourceId = "ds-1",
                ApiVersion = "2026-12-01"
            }),
            lookup);
    }

    private static IdeaChangePreview CreatePreview(
        IdeaChangeKind kind,
        string? pageId,
        params IdeaFieldChange[] changes)
    {
        var now = DateTimeOffset.UtcNow;
        return new IdeaChangePreview(Guid.NewGuid(), kind, pageId, new string('A', 64),
            now, now.AddMinutes(10), changes);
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
