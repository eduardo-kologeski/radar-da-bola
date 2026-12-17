using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Text;

[Collection("PostgreSQL")]
public class ArticleTests
{
    [Fact]
    public void ExtractsTextAndDate()
    {
        var result = Articles.Extract("""
            <h1> Grêmio &amp; Inter </h1><article><time datetime="2025-05-06T21:00:00-03:00"></time>
            <p>Uma <b>final</b>.</p><aside><p>Anúncio</p></aside><script>ignore</script></article>
            """, "https://example.org/final");
        Assert.Equal("Grêmio & Inter",result.Title);
        Assert.Equal("Uma final.",result.Content);
        Assert.Equal(7,result.Published?.Day);
    }

    [Fact]
    public void KeepsMeaningfulQuery()
    {
        Assert.Equal("https://example.org/a?id=5",
            Articles.Normalize("https://EXAMPLE.org/a?utm_source=r&id=5#fim"));
        Assert.Null(Articles.Normalize("https://127.0.0.1/a"));
    }

    private sealed class Fixture : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path == "/redirect") return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Redirect)
                { Headers = { Location = new Uri("https://localhost/") } });
            var feed = path == "/feed";
            var data = feed ? "<rss><channel><item><title>Gol</title><link>/gol?utm_source=r</link></item></channel></rss>"
                : "<h1>Gol</h1><article><p>Texto verificado pelo teste.</p></article>";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                { Content = new StringContent(data, Encoding.UTF8, feed ? "application/rss+xml" : "text/html") });
        }
    }

    [Fact]
    public async Task BlocksOtherHostsAndRedirects()
    {
        using var client = new HttpClient(new Fixture());
        var source = new NewsSource { Url="https://example.org/feed", Name="Teste", Enabled=true };
        foreach (var (target, code) in new[] { ("https://example.net/a",400), ("https://example.org/redirect",502) })
        {
            var result = await Articles.Import(source,new(target),null!,client,default);
            Assert.Equal(code, Assert.IsAssignableFrom<IStatusCodeHttpResult>(result).StatusCode);
        }
    }

    [Fact]
    public async Task ImportTwice()
    {
        var connection = Environment.GetEnvironmentVariable("RADAR_TEST_DATABASE");
        if (connection is null) return;
        var options = new DbContextOptionsBuilder<RadarDb>().UseNpgsql(connection).Options;
        await using var db = new RadarDb(options);
        Assert.Equal("radar_tests", db.Database.GetDbConnection().Database);
        await db.Database.MigrateAsync();
        var live = Environment.GetEnvironmentVariable("RADAR_LIVE_RSS");
        var source = new NewsSource { Url=live ?? $"https://{Guid.NewGuid():N}.example.org/feed", Name="Teste", Enabled=true };
        db.Sources.Add(source);
        await db.SaveChangesAsync();
        using var client = new HttpClient(live is null ? new Fixture() : FeedPreview.Handler())
            { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 2_000_000 };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("RadarDaBola/1.0");
        async Task<ImportCount> Run(string? link)
        {
            var response = await Articles.Import(source, new(link), db, client, default);
            return Assert.IsType<ImportCount>(Assert.IsAssignableFrom<IValueHttpResult>(response).Value);
        }
        var first = await Run(null);
        Assert.True(first.Added > 0);
        Assert.Equal(new ImportCount(0,first.Added),await Run(null));
        var item = await db.Articles.AsNoTracking().FirstAsync(a=>a.SourceId==source.Id);
        Assert.Equal(new ImportCount(0,1),await Run(item.Url));
        Assert.Equal(new ImportCount(0,1),await Run(item.Url+"#fragment"));
        var enriched = await db.Articles.AsNoTracking().SingleAsync(a=>a.Url==item.Url);
        Assert.False(string.IsNullOrWhiteSpace(enriched.Content));
        Assert.Equal(source.Url,enriched.Origin);
        Assert.Equal(first.Added,await db.Articles.CountAsync(a=>a.SourceId==source.Id));
    }
}
