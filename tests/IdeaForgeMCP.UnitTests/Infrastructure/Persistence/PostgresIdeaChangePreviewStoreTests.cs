using IdeaForgeMCP.Server.Application.Changes;
using IdeaForgeMCP.Server.Infrastructure.Persistence;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace IdeaForgeMCP.UnitTests.Infrastructure.Persistence;

[CollectionDefinition("PostgreSQL preview store")]
public sealed class PostgresPreviewStoreCollection : ICollectionFixture<PostgresPreviewStoreFixture>
{
}

public sealed class PostgresPreviewStoreFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres =
        new PostgreSqlBuilder().WithImage("postgres:17-alpine").Build();

    public NpgsqlDataSource DataSource { get; private set; } = null!;

    public PostgresIdeaChangePreviewStore Store { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        DataSource = NpgsqlDataSource.Create(_postgres.GetConnectionString());
        Store = new PostgresIdeaChangePreviewStore(DataSource);
        await Store.StartAsync(CancellationToken.None);
    }

    public async Task DisposeAsync()
    {
        await DataSource.DisposeAsync();
        await _postgres.DisposeAsync();
    }
}

[Collection("PostgreSQL preview store")]
public sealed class PostgresIdeaChangePreviewStoreTests(PostgresPreviewStoreFixture fixture)
{
    [Fact]
    public async Task SaveAsync_ThenGetAsync_ReturnsPersistedPreview()
    {
        var preview = CreatePreview();

        await fixture.Store.SaveAsync(preview, CancellationToken.None);
        var result = await fixture.Store.GetAsync(preview.PreviewId, CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(preview.PreviewId, result.PreviewId);
        Assert.Equal(preview.PreviewHash, result.PreviewHash);
        Assert.Equal(preview.Kind, result.Kind);
        Assert.Equal(preview.Changes, result.Changes);
    }

    [Fact]
    public async Task TryConsumeAsync_ConcurrentRequests_OnlyOneCanConsumePreview()
    {
        var preview = CreatePreview();
        await fixture.Store.SaveAsync(preview, CancellationToken.None);

        var first = fixture.Store.TryConsumeAsync(
            preview.PreviewId, preview.PreviewHash, DateTimeOffset.UtcNow, CancellationToken.None);
        var second = fixture.Store.TryConsumeAsync(
            preview.PreviewId, preview.PreviewHash, DateTimeOffset.UtcNow, CancellationToken.None);

        var results = await Task.WhenAll(first, second);

        Assert.Single(results, result => result);
        Assert.Single(results, result => !result);
        Assert.Null(await fixture.Store.GetAsync(preview.PreviewId, CancellationToken.None));
    }

    [Fact]
    public async Task TryConsumeAsync_WithWrongHash_DoesNotConsumePreview()
    {
        var preview = CreatePreview();
        await fixture.Store.SaveAsync(preview, CancellationToken.None);

        var wrongHashResult = await fixture.Store.TryConsumeAsync(
            preview.PreviewId, new string('B', 64), DateTimeOffset.UtcNow, CancellationToken.None);
        var correctHashResult = await fixture.Store.TryConsumeAsync(
            preview.PreviewId, preview.PreviewHash, DateTimeOffset.UtcNow, CancellationToken.None);

        Assert.False(wrongHashResult);
        Assert.True(correctHashResult);
    }

    [Fact]
    public async Task TryConsumeAsync_WhenExpired_ReturnsFalse()
    {
        var now = DateTimeOffset.UtcNow;
        var preview = CreatePreview(now.AddMinutes(-10), now.AddMinutes(-5));
        await fixture.Store.SaveAsync(preview, CancellationToken.None);

        var result = await fixture.Store.TryConsumeAsync(
            preview.PreviewId, preview.PreviewHash, now, CancellationToken.None);

        Assert.False(result);
        Assert.Null(await fixture.Store.GetAsync(preview.PreviewId, CancellationToken.None));
    }

    private static IdeaChangePreview CreatePreview(
        DateTimeOffset? createdAt = null,
        DateTimeOffset? expiresAt = null)
    {
        var created = createdAt ?? DateTimeOffset.UtcNow;
        return new IdeaChangePreview(
            Guid.NewGuid(),
            IdeaChangeKind.Create,
            null,
            new string('A', 64),
            created,
            expiresAt ?? created.AddMinutes(5),
            [new IdeaFieldChange("Title", null, "Example idea")]);
    }
}
