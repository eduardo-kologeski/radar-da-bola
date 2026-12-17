using System.Globalization;
using System.Xml;
using System.Xml.Linq;

public record FeedArticle(string Title, string Url, DateTimeOffset? Published);

public static class FeedReader
{
    public static IReadOnlyList<FeedArticle> Read(Stream stream, Uri source)
    {
        using var xml = XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = 2_000_000,
            CloseInput = false
        });
        var root = XElement.Load(xml);
        XNamespace atom = "http://www.w3.org/2005/Atom";
        var isAtom = root.Name == atom + "feed";
        var entries = isAtom ? root.Elements(atom + "entry")
            : root.Name == "rss" && root.Element("channel") is XElement channel
                ? channel.Elements("item") : throw new InvalidDataException("Formato de feed inválido.");
        var result = new Dictionary<string, FeedArticle>(StringComparer.Ordinal);
        foreach (var entry in entries.Take(100))
        {
            var title = (string?)entry.Element(isAtom ? atom + "title" : "title");
            var link = isAtom ? (string?)entry.Elements(atom + "link")
                .FirstOrDefault(x => (string?)x.Attribute("rel") is null or "alternate")?.Attribute("href")
                : (string?)entry.Element("link");
            if (string.IsNullOrWhiteSpace(title) || title.Length > 500 ||
                string.IsNullOrWhiteSpace(link) || !Uri.TryCreate(source, link.Trim(), out var uri) ||
                uri.IdnHost != source.IdnHost) continue;
            var address = new SourceInput("feed", uri.AbsoluteUri, false).Normalize();
            if (address is null) continue;
            var date = (string?)entry.Element(isAtom ? atom + "published" : "pubDate");
            var parsed = DateTimeOffset.TryParse(date, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var published);
            result.TryAdd(address.Url, new FeedArticle(title.Trim(), address.Url, parsed ? published : null));
        }
        return result.Values.ToArray();
    }
}
