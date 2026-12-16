public class AccessTests
{
    [Theory]
    [InlineData("", false)]
    [InlineData("Bearer key2", false)]
    [InlineData("Basic key1", false)]
    [InlineData("Bearer key1", true)]
    public void RequiresExactToken(string header, bool allowed)
        => Assert.Equal(allowed, Access.Accepts(header, "key1"));
}
