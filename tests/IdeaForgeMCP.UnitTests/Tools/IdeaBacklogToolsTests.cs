using IdeaForgeMCP.Server.Infrastructure.Notion;
using IdeaForgeMCP.Server.Tools;
using Moq;
using Xunit;

namespace IdeaForgeMCP.UnitTests.Tools;

public sealed class IdeaBacklogToolsTests
{
    [Fact]
    public async Task ValidateNotionConnection_DelegatesToConnectionValidator()
    {
        var expected = new NotionConnectionResult(
            true,
            "Connected.",
            "test-data-source",
            22);

        var validator = new Mock<INotionConnectionValidator>(MockBehavior.Strict);
        validator
            .Setup(service => service.ValidateAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var repository = new Mock<INotionIdeaRepository>(MockBehavior.Strict);
        var tools = new IdeaBacklogTools(validator.Object, repository.Object);

        var result = await tools.ValidateNotionConnection(CancellationToken.None);

        Assert.Equal(expected, result);
        validator.Verify(
            service => service.ValidateAsync(CancellationToken.None),
            Times.Once);
        validator.VerifyNoOtherCalls();
    }
}
