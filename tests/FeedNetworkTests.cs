using System.Net;

public class FeedNetworkTests
{
    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("169.254.169.254")]
    [InlineData("10.10.1.1")]
    [InlineData("172.31.255.1")]
    [InlineData("192.168.2.2")]
    [InlineData("100.64.1.1")]
    [InlineData("::ffff:127.0.0.1")]
    [InlineData("::1")]
    public void DeniesNonPublicDestinations(string ip) =>
        Assert.False(FeedPreview.Accepts(IPAddress.Parse(ip)));

    [Fact]
    public void DirectConnectionsOnly()
    {
        using var handler = FeedPreview.Handler();
        Assert.False(handler.AllowAutoRedirect);
        Assert.False(handler.UseProxy);
        Assert.NotNull(handler.ConnectCallback);
        Assert.True(FeedPreview.Accepts(IPAddress.Parse("1.1.1.1")));
    }
}
