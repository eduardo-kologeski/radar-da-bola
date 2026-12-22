using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using System.Text;

[Collection("PostgreSQL")]
public class AutomaticTests
{
    private static readonly DateTimeOffset Day=new(2025,10,12,22,0,0,TimeSpan.Zero);
    private sealed class Clock:TimeProvider
    {
        public DateTimeOffset Now=Day;
        public override DateTimeOffset GetUtcNow()=>Now;
    }
    private sealed class Fixtures(bool coaches=false):HttpMessageHandler,IHttpClientFactory,IFootballData
    {
        public HttpClient CreateClient(string name)=>new(this,false);
        public Task<SeasonData> Season(int year,CancellationToken ct)=>Task.FromResult(
            new SeasonData("fixture",Day,[new(22,new(2025,10,12),"Grêmio FBPA","SE Palmeiras",3,2),
                new(22,new(2025,10,12),"Santos FC","EC Bahia",1,0)]));
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken ct)
        {
            var url=req.RequestUri!;
            var feed=url.AbsolutePath=="/feed";
            var body=url.Host.StartsWith("first") ? "O Brasileirão movimentou o estádio nesta rodada."
                : "Pelo campeonato brasileiro o mandante venceu em casa.";
            string Item(string slug,string title)=>$"<item><title>{title}</title><link>/{slug}</link><pubDate>{Day:R}</pubDate></item>";
            var text=feed ? "<rss><channel>"+Item("a","Brasileirão Grêmio 3 x 2 Palmeiras")+
                Item("b","Santos 1 x 0 Bahia")+"</channel></rss>" : $"<h1>Resultado</h1><article><p>{body}</p></article>";
            if(coaches)
            {
                var first=url.Host.StartsWith("first");
                text=feed ? "<rss><channel>"+Item("news",first ? "Inter contrata técnico João Silva" :
                    "Inter anuncia contratação de João Silva")+"</channel></rss>" :
                    "<h1>Comando</h1><article><p>"+(first ?
                        "O Internacional anunciou nesta terça-feira (15) a contratação do técnico carioca João Silva para a nova temporada. O próximo jogo será fora de casa." :
                        "O Internacional anunciou oficialmente, nesta terça-feira, a contratação do técnico João Silva para comandar a equipe. A diretoria apresentou o planejamento hoje.")+"</p></article>";
            }
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
                {Content=new StringContent(text,Encoding.UTF8,feed?"application/rss+xml":"text/html")});
        }
    }

    [Fact]
    public void PriorityAndSafeDefault()
    {
        Assert.Equal(0,AutomaticProduction.Limit(new ConfigurationBuilder().Build()));
        Assert.Equal(0,AutomaticProduction.Relevance("Transferências do dia"));
        Assert.Equal(1,AutomaticProduction.Relevance("Santos 1 x 0 Bahia"));
        Assert.Equal(2,AutomaticProduction.Relevance("Brasileirão Grêmio 3 a 2 Palmeiras"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TwoSourcesOneSlotAndNextBrazilianDay(bool coaches)
    {
        var connection=Environment.GetEnvironmentVariable("RADAR_TEST_DATABASE");
        if(connection==null) return;
        const string schema="rss_poll_fixture";
        await using var db=new RadarDb(new DbContextOptionsBuilder<RadarDb>().UseNpgsql(connection+";Search Path="+schema).Options);
        Assert.Equal("radar_tests",db.Database.GetDbConnection().Database);
        await db.Database.ExecuteSqlRawAsync("CREATE SCHEMA "+schema);
        try
        {
            await db.Database.MigrateAsync();
            foreach(var host in new[]{"first.test","second.test"})
                db.Sources.Add(new NewsSource{Name=host,Url=$"https://{host}/feed",Enabled=true});
            await db.SaveChangesAsync();
            var clock=new Clock();
            var fixture=new Fixtures(coaches);
            var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"RADAR_DAILY_LIMIT","1"}}).Build();
            var poll=new AutomaticProduction(db,fixture,fixture,config,clock,NullLogger<AutomaticProduction>.Instance);
            await poll.Poll(default);
            if(coaches)
            {
                await poll.Poll(default);
                var job=await db.Productions.SingleAsync();
                Assert.Contains("João Silva",job.AutomaticMatch);
                var report=await ScoreReview.Evaluate(job.ArticleId,db,fixture,default);
                Assert.True(report!.Confirmed);
                Assert.Null(report.Fact);
                Assert.Equal(6,Planner.Write(report,"forma").Length);
                await db.Sources.Where(s=>s.Name=="second.test").ExecuteUpdateAsync(s=>s.SetProperty(x=>x.Enabled,false));
                Assert.False((await ScoreReview.Evaluate(job.ArticleId,db,fixture,default))?.Confirmed==true);
                return;
            }
            Assert.Equal(4,await db.Articles.CountAsync(a=>a.Content!=null));
            Assert.Contains("Grêmio",(await db.Productions.SingleAsync()).AutomaticMatch);
            clock.Now=Day.AddHours(4);
            await poll.Poll(default);
            Assert.Equal(1,await db.Productions.CountAsync());
            clock.Now=Day.AddHours(5);
            await poll.Poll(default);
            await poll.Poll(default);
            Assert.Equal(2,await db.Productions.Select(p=>p.AutomaticMatch).Distinct().CountAsync());
        }
        finally {await db.Database.ExecuteSqlRawAsync("DROP SCHEMA "+schema+" CASCADE");}
    }
}
