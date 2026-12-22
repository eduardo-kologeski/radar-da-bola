using Microsoft.EntityFrameworkCore;
using System.Text.Json;

public static class ScoreReview
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static async Task<Report?> Evaluate(long id, RadarDb db, IFootballData provider, CancellationToken ct)
    {
        var active = from a in db.Articles.AsNoTracking()
                     join s in db.Sources on a.SourceId equals s.Id
                     where s.Enabled && a.Origin == s.Url
                     select a;
        var article = await active.SingleOrDefaultAsync(a=>a.Id==id,ct);
        if (article is null) return null;
        var now=DateTimeOffset.UtcNow;
        Report Block(string reason) => new(false,reason,null,null,now,null,
            [new(id,article.Url,article.Published,"não conclusiva",null)],[],null);
        if (article.Published is not { } published || published>now)
            return Block("Data ausente, futura ou fora da cobertura");
        var day = Verification.Day(published);
        var start = new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue),TimeSpan.FromHours(-3))
            .ToUniversalTime().AddDays(-1);
        var end = start.AddDays(3);
        var candidates = await active.Where(a=>a.Published>=start && a.Published<end && a.Id!=id)
            .OrderBy(a=>a.Id).Take(501).ToListAsync(ct);
        if (candidates.Count>500) return Block("Excesso de referências. Revisão manual necessária.");
        if(CoachNews.Read(article) is {} news)
        {
            var support=candidates.Where(a=>a.Published<=now && CoachNews.Read(a) is {} other &&
                other.Team==news.Team).ToList();
            if(support.Any(a=>CoachNews.Read(a)!.Coach!=news.Coach)) return Block("Divergência sobre o técnico.");
            var second=support.FirstOrDefault(a=>Verification.Publisher(a.Url)!=Verification.Publisher(article.Url)
                && !Verification.Copied(article.Content!.ToLowerInvariant(),a.Content!.ToLowerInvariant()));
            if(second==null) return Block("Falta confirmação independente do anúncio.");
            Citation Cite(Article a)=>new(a.Id,a.Url,a.Published,"corrobora",news.Team+" • "+news.Coach);
            return new(true,"Anúncio de técnico confirmado em duas fontes.",article.Url,null,now,null,
                [Cite(article),Cite(second)],[],"O desenho tático é uma hipótese.","coach.v1",news);
        }
        if(day.Year is not (2025 or 2026)) return Block("Temporada sem cobertura de placares.");
        try
        {
            return Verification.Check(article,candidates,await provider.Season(day.Year,ct),now);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        { return Block("Consulta esportiva expirou"); }
        catch (Exception ex) when (ex is HttpRequestException or InvalidDataException or JsonException
            or KeyNotFoundException or InvalidOperationException or System.Text.RegularExpressions.RegexMatchTimeoutException)
        { return Block("Evidência indisponível ou inválida"); }
    }

    public static async Task<IResult> Review(long id,RadarDb db,IFootballData provider,CancellationToken ct)
    {
        var report=await Evaluate(id,db,provider,ct);
        return report is null ? Results.NotFound() : Results.Ok(report);
    }

    public static async Task<IResult> Record(long id,RadarDb db,IFootballData provider,CancellationToken ct)
    {
        var report=await Evaluate(id,db,provider,ct);
        if (report is null) return Results.NotFound();
        db.Reviews.Add(new ReviewRun { ArticleId=id,CheckedAt=report.CheckedAt,Report=JsonSerializer.Serialize(report,Json) });
        await db.SaveChangesAsync(ct);
        return Results.Ok(report);
    }

    public static async Task<IResult> History(long id,RadarDb db,CancellationToken ct)
    {
        var runs=await db.Reviews.AsNoTracking().Where(r=>r.ArticleId==id).OrderByDescending(r=>r.Id)
            .Take(10).ToListAsync(ct);
        return Results.Ok(runs.Select(r=>JsonSerializer.Deserialize<Report>(r.Report,Json)));
    }
}
