using Hangfire;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.Security.Cryptography;
using System.Text;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders().AddJsonConsole();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
var token = builder.Configuration["ADMIN_TOKEN"];
if (string.IsNullOrWhiteSpace(token) || token.Length < 24)
    throw new InvalidOperationException("Configure ADMIN_TOKEN com 24 caracteres ou mais.");

var connection = new NpgsqlConnectionStringBuilder {
    Host = "db", Database = "radar", Username = "postgres",
    Password = builder.Configuration["POSTGRES_PASSWORD"], Timeout = 4
};
builder.Services.AddDbContext<RadarDb>(options => options.UseNpgsql(connection.ConnectionString));
builder.Services.AddHttpClient("worker", client => {
    client.BaseAddress = new Uri("http://worker:8000");
    client.Timeout = TimeSpan.FromSeconds(16);
});
builder.Services.AddHttpClient("feeds", client => {
    client.Timeout = TimeSpan.FromSeconds(12);
    client.MaxResponseContentBufferSize = 2_000_000;
    client.DefaultRequestHeaders.UserAgent.ParseAdd("RadarDaBola/1.0");
}).ConfigurePrimaryHttpMessageHandler(FeedPreview.Handler);
builder.Services.AddEditorial();
builder.Services.AddProduction(connection.ConnectionString);
builder.Services.AddScoped<AutomaticProduction>();
builder.Services.AddScoped(sp=>new Planner(sp.GetRequiredService<IEditorialModel>(),builder.Environment.ContentRootPath));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IFootballData,OpenFootball>();
var app = builder.Build();
app.UseExceptionHandler();
app.UseDefaultFiles();
app.UseStaticFiles();
app.Use(async (context, next) => {
    if (!Access.Accepts(context.Request.Headers.Authorization.ToString(), token)) {
        context.Response.StatusCode = 401;
        return;
    }
    await next();
});
app.MapOpenApi();
app.MapGet("/api/v1/status", async (RadarDb db, IHttpClientFactory clients, CancellationToken ct) => {
    var database = db.Database.CanConnectAsync(ct);
    bool worker;
    try {
        using var result = await clients.CreateClient("worker").GetAsync("/v1/health", ct);
        worker = result.IsSuccessStatusCode;
    }
    catch (HttpRequestException) { worker = false; }
    catch (OperationCanceledException) when (!ct.IsCancellationRequested) { worker = false; }
    var connected=await database;
    var dailyLimit=AutomaticProduction.Limit(app.Configuration);
    var activeSources=connected ? await db.Sources.CountAsync(s=>s.Enabled,ct) : 0;
    return new { database=connected, worker, dailyLimit, activeSources };
});
app.MapSources();
app.MapArticles();
app.MapNarration();
app.MapFilms();
app.MapProduction();
app.MapGet("/api/v1/templates",Planner.ListTemplates);
app.MapPost("/api/v1/articles/{id:long}/storyboard", Planner.Create);
app.MapPost("/api/v1/articles/{id:long}/reviews", ScoreReview.Record);
app.MapGet("/api/v1/articles/{id:long}/reviews", ScoreReview.History);
app.MapGet("/api/v1/articles/{id:long}/score-review", ScoreReview.Review);
app.MapGet("/api/v1/football/serie-a/{year:int}", Football.Snapshot);
app.MapPost("/api/v1/articles/{id:long}/classify", Editorial.Classify);
app.MapPost("/api/v1/sources/{id:int}/preview", FeedPreview.Preview);
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<RadarDb>();
    await db.Database.MigrateAsync();
}
app.Services.GetRequiredService<IRecurringJobManager>().AddOrUpdate<ProductionRunner>(
    "production-recovery",r=>r.Sweep(CancellationToken.None),Cron.Minutely());
var recurring=app.Services.GetRequiredService<IRecurringJobManager>();
if(AutomaticProduction.Limit(app.Configuration)>0)
{
    recurring.AddOrUpdate<AutomaticProduction>("rss-production",r=>r.Poll(CancellationToken.None),"*/15 * * * *");
    recurring.Trigger("rss-production");
}
else recurring.RemoveIfExists("rss-production");
app.Run();

public sealed class RadarDb(DbContextOptions<RadarDb> options) : DbContext(options)
{
    public DbSet<Production> Productions => Set<Production>();
    public DbSet<ReviewRun> Reviews => Set<ReviewRun>();
    public DbSet<Article> Articles => Set<Article>();
    public DbSet<NewsSource> Sources => Set<NewsSource>();
    protected override void OnModelCreating(ModelBuilder builder)
    {
        var jobs = builder.Entity<Production>();
        jobs.HasIndex(j=>j.ArticleId).IsUnique();
        jobs.HasIndex(j=>j.AutomaticMatch).IsUnique();
        jobs.HasIndex(j=>new {j.Phase,j.NextRun});
        jobs.HasOne<Article>().WithMany().HasForeignKey(j=>j.ArticleId).OnDelete(DeleteBehavior.Restrict);
        jobs.Property(j=>j.Updated).IsConcurrencyToken();
        jobs.Property(j=>j.QualityJson).HasColumnType("jsonb");
        jobs.Property(j=>j.PlanJson).HasColumnType("jsonb");
        jobs.Property(j=>j.ReviewJson).HasColumnType("jsonb");
        jobs.HasMany(j=>j.Events).WithOne().HasForeignKey(e=>e.ProductionId);
        var reviews = builder.Entity<ReviewRun>();
        reviews.HasIndex(r => new { r.ArticleId, r.Id });
        reviews.HasOne<Article>().WithMany().HasForeignKey(r => r.ArticleId).OnDelete(DeleteBehavior.Restrict);
        reviews.Property(r => r.Report).HasColumnType("jsonb");
        builder.Entity<Article>().HasIndex(a=>a.Published);
        var articles = builder.Entity<Article>();
        articles.HasIndex(a => a.Url).IsUnique();
        articles.HasOne<NewsSource>().WithMany().HasForeignKey(a => a.SourceId).OnDelete(DeleteBehavior.Restrict);
        articles.Property(a => a.Url).HasMaxLength(1024);
        articles.Property(a => a.Title).HasMaxLength(500);
        articles.Property(a => a.Content).HasMaxLength(16000);
        var sources = builder.Entity<NewsSource>();
        sources.HasIndex(s => s.Url).IsUnique();
        sources.Property(s => s.Url).HasMaxLength(1024);
        sources.Property(s => s.Name).HasMaxLength(100);
    }
}

public static class Access
{
    public static bool Accepts(string header, string token) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(header),
            Encoding.UTF8.GetBytes("Bearer " + token));
}
