using System.Globalization;
using System.Net;
using System.Xml;
using HtmlAgilityPack;
using Microsoft.EntityFrameworkCore;

public sealed class Article
{
    public long Id { get; set; }
    public int SourceId { get; set; }
    public required string Origin { get; set; }
    public required string Url { get; set; }
    public required string Title { get; set; }
    public string? Content { get; set; }
    public DateTimeOffset? Published { get; set; }
    public DateTimeOffset Collected { get; set; }
}

public record ImportRequest(string? Url);
public record ImportCount(int Added, int Existing);

public static class Articles
{
    public static string? Normalize(string? url)
    {
        var clean = new SourceInput("manual", url?.Trim().Split('#')[0], true).Normalize();
        if (clean is null) return null;
        var parts = clean.Url.Split('?', 2);
        if (parts.Length == 1) return clean.Url;
        var query = string.Join("&", parts[1].Split('&').Where(pair =>
            !pair.StartsWith("utm_", StringComparison.OrdinalIgnoreCase) &&
            !pair.StartsWith("fbclid=", StringComparison.OrdinalIgnoreCase) &&
            !pair.StartsWith("gclid=", StringComparison.OrdinalIgnoreCase)));
        return query.Length == 0 ? parts[0] : parts[0] + "?" + query;
    }

    private static string Plain(string? raw) =>
        string.Join(' ', WebUtility.HtmlDecode(raw ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    public static FeedArticle Extract(string html, string url)
    {
        var doc = new HtmlDocument { OptionMaxNestedChildNodes = 128 };
        doc.LoadHtml(html);
        var root = doc.DocumentNode;
        foreach (var node in root.SelectNodes("//script|//style|//nav|//footer|//aside|//noscript")?.ToArray() ?? [])
            node.Remove();
        string? Meta(string name) => root.SelectSingleNode($"//meta[@property='{name}' or @name='{name}']")
            ?.GetAttributeValue("content", "");
        var title = Plain(Meta("og:title") ?? root.SelectSingleNode("//h1")?.InnerText
            ?? root.SelectSingleNode("//title")?.InnerText);
        var body = root.SelectSingleNode("//article") ?? root.SelectSingleNode("//main");
        var paragraphs = body?.SelectNodes(".//p")?.Select(p => Plain(p.InnerText)).Where(p => p.Length > 0);
        var content = string.Join("\n", paragraphs ?? []);
        if (content.Length == 0) content = Plain(Meta("og:description") ?? Meta("description"));
        if (title.Length is 0 or > 500 || content.Length == 0) throw new InvalidDataException();
        var raw = Meta("article:published_time") ?? root.SelectSingleNode("//time[@datetime]")?.GetAttributeValue("datetime", "");
        var dated = DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var published);
        return new(title, url, dated ? published : null, content[..Math.Min(content.Length, 16000)]);
    }

    public static void MapArticles(this WebApplication app)
    {
        app.MapGet("/api/v1/articles", (RadarDb db, CancellationToken ct) =>
            db.Articles.AsNoTracking().OrderByDescending(a => a.Id).Take(100).ToListAsync(ct));
        app.MapPost("/api/v1/sources/{id:int}/import", async (int id, ImportRequest input,
            RadarDb db, IHttpClientFactory factory, CancellationToken ct) =>
        {
            var source = await db.Sources.FindAsync([id], ct);
            if (source is null) return Results.NotFound();
            using var client = factory.CreateClient("feeds");
            return await Import(source, input, db, client, ct);
        });
    }

    public static async Task<IResult> Import(NewsSource source, ImportRequest input, RadarDb db,
        HttpClient client, CancellationToken ct)
    {
        if (!source.Enabled || new SourceInput(source.Name, source.Url, true).Normalize() is null)
            return Results.BadRequest();
        var feed = input.Url is null;
        var target = feed ? source.Url : Normalize(input.Url);
        var origin = new Uri(source.Url);
        if (target is null || new Uri(target).IdnHost != origin.IdnHost) return Results.BadRequest();
        try
        {
            using var response = await client.GetAsync(target, ct);
            if (response.StatusCode != HttpStatusCode.OK) return Results.StatusCode(502);
            IReadOnlyList<FeedArticle> items;
            if (feed)
            {
                await using var stream = await response.Content.ReadAsStreamAsync(ct);
                items = FeedReader.Read(stream, origin);
            }
            else
            {
                if (response.Content.Headers.ContentType?.MediaType is not ("text/html" or "application/xhtml+xml"))
                    return Results.UnprocessableEntity();
                items = [Extract(await response.Content.ReadAsStringAsync(ct), target)];
            }
            return Results.Ok(await Store(db, source, items, ct));
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return Results.StatusCode(504); }
        catch (HttpRequestException) { return Results.StatusCode(502); }
        catch (Exception ex) when (ex is XmlException or InvalidDataException || ex is InvalidOperationException
            && ex.Source == "HtmlAgilityPack") { return Results.UnprocessableEntity(); }
    }

    public static async Task<ImportCount> Store(RadarDb db, NewsSource source,
        IReadOnlyList<FeedArticle> items, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var added = 0;
        var now = DateTimeOffset.UtcNow;
        foreach (var item in items.OrderBy(i => i.Url, StringComparer.Ordinal))
        {
            var url = Normalize(item.Url) ?? throw new InvalidDataException();
            added += await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "Articles" ("SourceId","Origin","Url","Title","Content","Published","Collected")
                VALUES ({source.Id},{source.Url},{url},{item.Title},{item.Content},{item.Published},{now})
                ON CONFLICT ("Url") DO NOTHING
                """, ct);
            if (item.Content is not null)
                await db.Articles.Where(a => a.Url == url && a.Content == null)
                    .ExecuteUpdateAsync(set => set.SetProperty(a => a.Content, item.Content)
                        .SetProperty(a => a.Published, a => a.Published ?? item.Published), ct);
        }
        await tx.CommitAsync(ct);
        return new(added, items.Count-added);
    }
}
