using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.Text.Json;

public static class ProductionApi
{
    public static void AddProduction(this IServiceCollection services,string connection)
    {
        services.AddScoped<ProductionRunner>();
        services.AddHangfire(c=>c.UseSimpleAssemblyNameTypeSerializer().UseRecommendedSerializerSettings()
            .UsePostgreSqlStorage(o=>o.UseNpgsqlConnection(connection),
                new PostgreSqlStorageOptions { QueuePollInterval=TimeSpan.FromSeconds(3) }));
        services.AddHangfireServer(options=>{
            options.WorkerCount=1;
            options.SchedulePollingInterval=TimeSpan.FromSeconds(3);
        });
    }

    public static void MapProduction(this WebApplication app)
    {
        app.MapPost("/api/v1/articles/{articleId:long}/production",Create);
        app.MapPost("/api/v1/productions/{id:long}/retry",Retry);
        app.MapGet("/api/v1/productions/{id:long}/export/{platform}",Publication.Export);
        app.MapGet("/api/v1/productions",async (RadarDb db,CancellationToken ct)=>
            await (from job in db.Productions.AsNoTracking()
                   join article in db.Articles on job.ArticleId equals article.Id
                   orderby job.Updated descending
                   select new {job.Id,job.ArticleId,article.Title,job.Phase,job.Created,job.Updated,
                       job.Progress,job.Error,job.Failures,
                       FilmId=job.Phase==Phase.Ready ? job.FilmId : null}).Take(100).ToArrayAsync(ct));
        app.MapGet("/api/v1/productions/{id:long}",async(long id,RadarDb db,CancellationToken ct)=>{
            var job=await db.Productions.AsNoTracking().Include(p=>p.Events).SingleOrDefaultAsync(p=>p.Id==id,ct);
            if(job==null) return Results.NotFound();
            return Results.Ok(new {job.Id,job.ArticleId,job.Phase,job.Created,job.Updated,job.Progress,job.Error,
                Quality=job.QualityJson==null ? null : JsonSerializer.Deserialize<QualityResult>(job.QualityJson,JsonSerializerOptions.Web),
                Events=job.Events.OrderBy(e=>e.Id),Plan=job.PlanJson==null ? null : job.Plan(),
                Review=job.ReviewJson==null ? null : JsonSerializer.Deserialize<Report>(job.ReviewJson,JsonSerializerOptions.Web),
                FilmId=job.Phase==Phase.Ready ? job.FilmId : null});
        });
    }

    private static async Task<IResult> Create(long articleId,RadarDb db,IBackgroundJobClient queue,CancellationToken ct)
    {
        if(!await db.Articles.AnyAsync(a=>a.Id==articleId,ct)) return Results.NotFound();
        var job=await db.Productions.SingleOrDefaultAsync(p=>p.ArticleId==articleId,ct);
        if(job==null)
        {
            job=new Production {ArticleId=articleId};
            job.Move(Phase.Created,0);
            db.Productions.Add(job);
            try { await db.SaveChangesAsync(ct); }
            catch(DbUpdateException ex) when(ex.InnerException is PostgresException {SqlState:PostgresErrorCodes.UniqueViolation})
            {
                db.ChangeTracker.Clear();
                job=await db.Productions.SingleAsync(p=>p.ArticleId==articleId,ct);
            }
        }
        if(!job.Finished) queue.Enqueue<ProductionRunner>(r=>r.Run(job.Id,CancellationToken.None));
        return Results.Accepted($"/api/v1/productions/{job.Id}",new {job.Id,job.Phase});
    }

    private static async Task<IResult> Retry(long id,RadarDb db,IBackgroundJobClient queue,CancellationToken ct)
    {
        var job=await db.Productions.FindAsync([id],ct);
        if(job==null) return Results.NotFound();
        if(!job.Resume()) return Results.Conflict();
        try { await db.SaveChangesAsync(ct); }
        catch(DbUpdateConcurrencyException) { return Results.Conflict(); }
        queue.Enqueue<ProductionRunner>(r=>r.Run(id,CancellationToken.None));
        return Results.Accepted($"/api/v1/productions/{id}",new {job.Id,job.Phase});
    }
}
