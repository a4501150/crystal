using Xunit;

namespace Crystal.Tests;

public sealed class SmokeTests
{
    [Fact]
    public void SolutionReferencesLoad()
    {
        Assert.NotNull(typeof(Packet));
    }
}
