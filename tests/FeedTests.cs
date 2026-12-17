using System.Text;
using System.Xml;

public class FeedTests
{
    private static IReadOnlyList<FeedArticle> Parse(string text) =>
        FeedReader.Read(new MemoryStream(Encoding.UTF8.GetBytes(text)), new Uri("https://example.org/feed"));

    [Fact]
    public void KeepsOnlyFirstSameOriginStory()
    {
        var article = Assert.Single(Parse("""
            <rss><channel>
              <item><title> Gol </title><link>/a</link><pubDate>Wed, 29 Nov 2017 23:00:00 -0300</pubDate></item>
              <item><title>Outro</title><link>https://EXAMPLE.org/a</link></item>
              <item><title>Externo</title><link>https://example.net/a</link></item>
            </channel></rss>
            """));
        Assert.Equal("Gol", article.Title);
        Assert.Equal(30, article.Published?.Day);
    }

    [Fact]
    public void ReadsAtomWithoutGuessingPublicationDate()
    {
        var item = Assert.Single(Parse("""
            <feed xmlns="http://www.w3.org/2005/Atom"><entry><title>Final</title>
              <link rel="self" href="/entry"/><link href="/final"/>
            </entry></feed>
            """));
        Assert.Equal("https://example.org/final", item.Url);
        Assert.Null(item.Published);
    }

    [Fact]
    public void RejectsDocumentTypes() =>
        Assert.Throws<XmlException>(() => Parse("<!DOCTYPE rss><rss/>"));
}
