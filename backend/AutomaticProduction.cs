using Hangfire;
using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;

public sealed class AutomaticProduction(RadarDb db,IFootballData football,IHttpClientFactory clients,
    IConfiguration config,TimeProvider clock,ILogger<AutomaticProduction> log)
{
    public static int Limit(IConfiguration config) =>
        int.TryParse(config["RADAR_DAILY_LIMIT"],out var limit) && limit is >=1 and <=100 ? limit : 0;

    public static int Relevance(string title)
    {
        if(CoachNews.Candidate(title)) return 3;
        if(!Regex.IsMatch(title,@"\b\d{1,2}\s*(?:x|×|a)\s*\d{1,2}\b",RegexOptions.IgnoreCase)) return 0;
        return Regex.IsMatch(title,@"\b(brasileirão|campeonato brasileiro|série a)\b",RegexOptions.IgnoreCase) ? 2 : 1;
    }

    [AutomaticRetry(Attempts=0)]
    [DisableConcurrentExecution(1)]
    public async Task Poll(CancellationToken ct)
    {
        var limit=Limit(config);
        if(limit==0) return;
        using var budget=CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(TimeSpan.FromMinutes(3));
        var token=budget.Token;
        var now=clock.GetUtcNow();
        var since=now.AddDays(-7);
        using var client=clients.CreateClient("feeds");
        var sources=await db.Sources.AsNoTracking().Where(s=>s.Enabled).OrderBy(s=>s.Id).ToListAsync(token);
        foreach(var source in sources)
        {
            await Articles.Import(source,new(null),db,client,token);
            var recent=await db.Articles.AsNoTracking().Where(a=>a.SourceId==source.Id && a.Origin==source.Url &&
                a.Published>=since && a.Published<=now && a.Content==null)
                .OrderByDescending(a=>a.Published).ThenByDescending(a=>a.Id).Take(100).ToListAsync(token);
            foreach(var article in Ranked(recent).Take(8))
                await Articles.Import(source,new(article.Url),db,client,token);
        }
        var articles=await (from a in db.Articles.AsNoTracking()
            join s in db.Sources on a.SourceId equals s.Id
            where s.Enabled && a.Origin==s.Url && a.Published>=since && a.Published<=now && a.Content!=null
            orderby a.Published descending,a.Id descending select a).Take(500).ToListAsync(token);
        foreach(var article in Ranked(articles))
        {
            var report=await ScoreReview.Evaluate(article.Id,db,football,token);
            if(report is not {Confirmed:true}) continue;
            var key=report.Appointment is {} coach ? $"coach|{coach.Date.Year}|{coach.Team}|{coach.Coach}" :
                report.Fact is {} match ? $"{match.Date:yyyyMMdd}|{match.Home}|{match.Away}" : null;
            if(key==null) continue;
            if(!await Reserve(article.Id,key,report.Sources.Where(s=>s.Status=="corrobora").Select(s=>s.ArticleId).ToArray(),limit,token)) break;
        }
    }

    private static IEnumerable<Article> Ranked(IEnumerable<Article> articles) =>
        articles.Select(a=>(Article:a,Rank:Relevance(a.Title))).Where(x=>x.Rank>0)
            .OrderByDescending(x=>x.Rank).Select(x=>x.Article);

    private async Task<bool> Reserve(long id,string key,long[] related,int limit,CancellationToken ct)
    {
        // Serialize just the quota check and insert. Sweep picks up committed jobs after a restart.
        await using var transaction=await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(75410217)",ct);
        var now=clock.GetUtcNow();
        var start=new DateTimeOffset(Verification.Day(now).ToDateTime(TimeOnly.MinValue),
            TimeSpan.FromHours(-3)).ToUniversalTime();
        var used=await db.Productions.CountAsync(p=>p.AutomaticMatch!=null && p.Created>=start && p.Created<start.AddDays(1),ct);
        if(used>=limit) return false;
        if(await db.Productions.AnyAsync(p=>p.AutomaticMatch==key || related.Contains(p.ArticleId),ct)) return true;
        var job=new Production{ArticleId=id,Created=now,AutomaticMatch=key};
        job.Move(Phase.Created,0);
        job.Events.Single().Detail="Produção automática por RSS";
        db.Productions.Add(job);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        log.LogInformation("Produção automática {Id} criada",job.Id);
        return used+1<limit;
    }
}
