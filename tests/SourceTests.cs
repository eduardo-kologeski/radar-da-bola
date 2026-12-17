public class SourceTests
{
    [Theory]
    [InlineData("http://example.org/rss")]
    [InlineData("https://127.0.0.1/")]
    [InlineData("https://localhost/")]
    [InlineData("https://user@example.org/")]
    [InlineData("https://example.org/#feed")]
    [InlineData("https://example.org:8000/")]
    [InlineData("not a URL")]
    public void RejectsInvalidAddress(string input) =>
        Assert.Null(new SourceInput("Feed", input, true).Normalize());

    [Fact]
    public void NormalizesBeforeUniqueCheck()
    {
        var source = new SourceInput(" Feed ", "https://EXAMPLE.org:443", false).Normalize();
        Assert.Equal("https://example.org/", source?.Url);
        Assert.Equal("Feed", source?.Name);
        Assert.False(source?.Enabled);
    }
}
