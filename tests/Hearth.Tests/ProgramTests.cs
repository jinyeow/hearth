namespace Hearth.Tests;

public class ProgramTests
{
    [Fact]
    public void Main_WithNoArguments_ReturnsZero()
    {
        Assert.Equal(0, Program.Main([]));
    }
}
