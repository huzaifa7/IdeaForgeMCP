using IdeaForgeMCP.Server.Application.Changes;
using IdeaForgeMCP.Server.Domain.Ideas;
using Xunit;

namespace IdeaForgeMCP.UnitTests.Application;

public sealed class IdeaChangePreviewBuilderTests
{
    private static readonly DateTimeOffset Now =
        new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Build_CreateProposal_ReturnsOnlyPopulatedUserEditableFields()
    {
        var proposed = CreateIdea(title: "Renewal tracker", problem: "Missed renewals");

        var preview = IdeaChangePreviewBuilder.Build(
            new IdeaChangeProposal(IdeaChangeKind.Create, null, proposed),
            Now,
            TimeSpan.FromMinutes(10));

        Assert.Equal(IdeaChangeKind.Create, preview.Kind);
        Assert.Null(preview.TargetPageId);
        Assert.Equal(Now, preview.CreatedAt);
        Assert.Equal(Now.AddMinutes(10), preview.ExpiresAt);
        Assert.Collection(
            preview.Changes,
            change =>
            {
                Assert.Equal("Title", change.FieldName);
                Assert.Null(change.Before);
                Assert.Equal("Renewal tracker", change.After);
            },
            change =>
            {
                Assert.Equal("Problem", change.FieldName);
                Assert.Null(change.Before);
                Assert.Equal("Missed renewals", change.After);
            });
    }

    [Fact]
    public void Build_UpdateProposal_IncludesOnlyChangedFields()
    {
        var current = CreateIdea(title: "Old title", problem: "Same problem");
        var proposed = current with { Title = "New title" };

        var preview = IdeaChangePreviewBuilder.Build(
            new IdeaChangeProposal(IdeaChangeKind.Update, current, proposed),
            Now,
            TimeSpan.FromMinutes(5));

        Assert.Equal(current.NotionPageId, preview.TargetPageId);
        var change = Assert.Single(preview.Changes);
        Assert.Equal("Title", change.FieldName);
        Assert.Equal("Old title", change.Before);
        Assert.Equal("New title", change.After);
    }

    [Fact]
    public void Build_UpdateProposal_RepresentsClearingAField()
    {
        var current = CreateIdea(title: "Idea", problem: "Existing problem");
        var proposed = current with { Problem = null };

        var preview = IdeaChangePreviewBuilder.Build(
            new IdeaChangeProposal(IdeaChangeKind.Update, current, proposed),
            Now,
            TimeSpan.FromMinutes(5));

        var change = Assert.Single(preview.Changes);
        Assert.Equal("Problem", change.FieldName);
        Assert.Equal("Existing problem", change.Before);
        Assert.Null(change.After);
    }

    [Fact]
    public void Build_UpdateProposalWithNoChanges_Throws()
    {
        var current = CreateIdea();

        Assert.Throws<ArgumentException>(() =>
            IdeaChangePreviewBuilder.Build(
                new IdeaChangeProposal(IdeaChangeKind.Update, current, current),
                Now,
                TimeSpan.FromMinutes(5)));
    }

    [Fact]
    public void Build_UpdateProposalForDifferentPage_Throws()
    {
        var current = CreateIdea();
        var proposed = current with { NotionPageId = "another-page", Title = "Changed" };

        Assert.Throws<ArgumentException>(() =>
            IdeaChangePreviewBuilder.Build(
                new IdeaChangeProposal(IdeaChangeKind.Update, current, proposed),
                Now,
                TimeSpan.FromMinutes(5)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(31)]
    public void Build_InvalidPreviewLifetime_Throws(int minutes)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            IdeaChangePreviewBuilder.Build(
                new IdeaChangeProposal(IdeaChangeKind.Create, null, CreateIdea()),
                Now,
                TimeSpan.FromMinutes(minutes)));
    }

    [Fact]
    public void Build_CategoriesWithCommas_RemainUnambiguousInDiff()
    {
        var proposed = CreateIdea() with { Categories = ["finance", "a, b"] };

        var preview = IdeaChangePreviewBuilder.Build(
            new IdeaChangeProposal(IdeaChangeKind.Create, null, proposed),
            Now,
            TimeSpan.FromMinutes(5));

        var change = Assert.Single(preview.Changes.Where(item => item.FieldName == "Categories"));
        Assert.Equal("""["finance","a, b"]""", change.After);
    }

    [Fact]
    public void Build_UnsupportedChangeKind_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            IdeaChangePreviewBuilder.Build(
                new IdeaChangeProposal((IdeaChangeKind)99, null, CreateIdea()),
                Now,
                TimeSpan.FromMinutes(5)));
    }

    [Fact]
    public void Build_SameProposal_ProducesSameContentHash()
    {
        var proposal = new IdeaChangeProposal(
            IdeaChangeKind.Create,
            null,
            CreateIdea(title: "Stable hash"));

        var first = IdeaChangePreviewBuilder.Build(proposal, Now, TimeSpan.FromMinutes(5));
        var second = IdeaChangePreviewBuilder.Build(proposal, Now, TimeSpan.FromMinutes(5));

        Assert.NotEqual(first.PreviewId, second.PreviewId);
        Assert.Equal(first.PreviewHash, second.PreviewHash);
    }

    private static Idea CreateIdea(
        string title = "Example idea",
        string? problem = null) =>
        new()
        {
            Title = title,
            Problem = problem,
            NotionPageId = "notion-page-123"
        };
}
