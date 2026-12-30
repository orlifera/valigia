using Xunit;

public class CoreTests
{
    [Fact]
    public void LinksCanBeMade()
    {
        var d = Directory.CreateTempSubdirectory().FullName; File.WriteAllText(d + "/a", "x"); File.CreateSymbolicLink(d + "/b", d + "/a"); Assert.Equal("x", File.ReadAllText(d + "/b"));
    }
}
