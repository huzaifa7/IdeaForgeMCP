using IdeaForgeMCP.Server.Application.Changes;
using IdeaForgeMCP.Server.Domain.Ideas;
using IdeaForgeMCP.Server.Infrastructure.Notion;
using Moq;
using Xunit;

namespace IdeaForgeMCP.UnitTests.Application.Changes;

public sealed class IdeaChangePreviewWorkflowTests
{
    [Fact]
    public async Task PreviewCreateAsync_PersistsCreatePreviewWithoutTargetPage()
    {
        var store = CreateStore();
        var workflow = CreateWorkflow(store: store.Object);

        var preview = await workflow.PreviewCreateAsync(
            new IdeaDraft { Title = "A new idea", Problem = "A real problem" },
            CancellationToken.None);

        Assert.Equal(IdeaChangeKind.Create, preview.Kind);
        Assert.Null(preview.TargetPageId);
        Assert.Contains(preview.Changes, change =>
            change.FieldName == "Title" && change.Before is null && change.After == "A new idea");
        store.Verify(x => x.SaveAsync(preview, CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task PreviewUpdateAsync_LoadsCurrentIdeaFromRepositoryAndPersistsDiff()
    {
        var current = CreateIdea("page-123", "Old title");
        var repository = new Mock<INotionIdeaRepository>();
        repository.Setup(x => x.GetByIdAsync("page-123", CancellationToken.None))
            .ReturnsAsync(current);
        var store = CreateStore();
        var workflow = CreateWorkflow(repository.Object, store.Object);

        var preview = await workflow.PreviewUpdateAsync(
            "page-123",
            new IdeaDraft { Title = "New title" },
            CancellationToken.None);

        Assert.NotNull(preview);
        Assert.Equal(IdeaChangeKind.Update, preview.Kind);
        Assert.Equal("page-123", preview.TargetPageId);
        Assert.Contains(preview.Changes, change =>
            change.FieldName == "Title" && change.Before == "Old title" && change.After == "New title");
        repository.VerifyAll();
        store.Verify(x => x.SaveAsync(preview!, CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task PreviewUpdateAsync_WhenIdeaDoesNotExist_ReturnsNullAndDoesNotSave()
    {
        var repository = new Mock<INotionIdeaRepository>();
        repository.Setup(x => x.GetByIdAsync("missing", CancellationToken.None))
            .ReturnsAsync((Idea?)null);
        var store = CreateStore();
        var workflow = CreateWorkflow(repository.Object, store.Object);

        var preview = await workflow.PreviewUpdateAsync(
            "missing",
            new IdeaDraft { Title = "New title" },
            CancellationToken.None);

        Assert.Null(preview);
        store.Verify(x => x.SaveAsync(It.IsAny<IdeaChangePreview>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ConfirmAsync_WithoutExplicitUserConfirmation_DoesNotReadOrConsumePreview()
    {
        var store = CreateStore();
        var workflow = CreateWorkflow(store: store.Object);

        var result = await workflow.ConfirmAsync(
            new ConfirmIdeaChangeRequest(Guid.NewGuid(), new string('A', 64), false),
            CancellationToken.None);

        Assert.Equal(IdeaChangeConfirmationStatus.UserConfirmationRequired, result.Status);
        store.Verify(x => x.GetAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        store.Verify(x => x.TryConsumeAsync(
            It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ConfirmAsync_WithMismatchedHash_DoesNotConsumePreview()
    {
        var preview = CreatePreview();
        var store = CreateStore();
        store.Setup(x => x.GetAsync(preview.PreviewId, CancellationToken.None)).ReturnsAsync(preview);
        var workflow = CreateWorkflow(store: store.Object);

        var result = await workflow.ConfirmAsync(
            new ConfirmIdeaChangeRequest(preview.PreviewId, new string('B', 64), true),
            CancellationToken.None);

        Assert.Equal(IdeaChangeConfirmationStatus.PreviewHashMismatch, result.Status);
        store.Verify(x => x.TryConsumeAsync(
            It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ConfirmAsync_WithMatchingHash_ConsumesPreviewExactlyOnce()
    {
        var preview = CreatePreview();
        var store = CreateStore();
        store.Setup(x => x.GetAsync(preview.PreviewId, CancellationToken.None)).ReturnsAsync(preview);
        store.Setup(x => x.TryConsumeAsync(
                preview.PreviewId, preview.PreviewHash, It.IsAny<DateTimeOffset>(), CancellationToken.None))
            .ReturnsAsync(true);
        var workflow = CreateWorkflow(store: store.Object);

        var result = await workflow.ConfirmAsync(
            new ConfirmIdeaChangeRequest(preview.PreviewId, preview.PreviewHash, true),
            CancellationToken.None);

        Assert.Equal(IdeaChangeConfirmationStatus.Confirmed, result.Status);
        store.Verify(x => x.TryConsumeAsync(
            preview.PreviewId, preview.PreviewHash, It.IsAny<DateTimeOffset>(), CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task ConfirmAsync_WithoutConfiguredStore_ReturnsUnavailable()
    {
        var workflow = CreateWorkflow();

        var result = await workflow.ConfirmAsync(
            new ConfirmIdeaChangeRequest(Guid.NewGuid(), new string('A', 64), true),
            CancellationToken.None);

        Assert.Equal(IdeaChangeConfirmationStatus.PreviewStoreUnavailable, result.Status);
    }

    private static Mock<IIdeaChangePreviewStore> CreateStore()
    {
        var store = new Mock<IIdeaChangePreviewStore>();
        store.Setup(x => x.SaveAsync(It.IsAny<IdeaChangePreview>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        return store;
    }

    private static IdeaChangePreviewWorkflow CreateWorkflow(
        INotionIdeaRepository? repository = null,
        IIdeaChangePreviewStore? store = null)
    {
        var repositoryMock = new Mock<INotionIdeaRepository>();
        return new IdeaChangePreviewWorkflow(repository ?? repositoryMock.Object, store);
    }

    private static Idea CreateIdea(string pageId, string title) => new()
    {
        NotionPageId = pageId,
        Title = title,
        Problem = "Existing problem",
        Categories = ["SaaS"]
    };

    private static IdeaChangePreview CreatePreview()
    {
        var now = DateTimeOffset.UtcNow;
        return new IdeaChangePreview(
            Guid.NewGuid(),
            IdeaChangeKind.Create,
            null,
            new string('A', 64),
            now,
            now.AddMinutes(10),
            [new IdeaFieldChange("Title", null, "A new idea")]);
    }
}
