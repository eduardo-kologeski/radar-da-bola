using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;

[Collection("PostgreSQL")]
public class ScoreReviewTests
{
    private static Article Primary(string title="Grêmio 2 x 1 Flamengo") => new() {
        Title=title,Content="O jogo do Brasileirão terminou com vitória dos donos da casa no domingo.",
        Url="https://sports.example.com.br/a",Origin="https://sports.example.com.br/rss",
        Published=new DateTimeOffset(2025,5,5,12,0,0,TimeSpan.Zero)
    };
    private static Article Second(long id=2) => new() {
        Id=id,Title="Grêmio vence o Flamengo por 2 a 1 pelo Brasileirão",
        Content="A equipe gaúcha superou o visitante na sétima rodada da competição nacional.",
        Url="https://news.example.org/b",Origin="https://news.example.org/rss",
        Published=new DateTimeOffset(2025,5,4,23,0,0,TimeSpan.Zero)
    };
    private static readonly SeasonData Season = new("https://data.example.net",DateTimeOffset.UtcNow,
        [new(6,new(2025,5,1),"Grêmio FBPA","X",1,1),new(7,new(2025,5,4),"Grêmio FBPA","CR Flamengo",2,1),
         new(8,new(2025,5,8),"Grêmio FBPA","Y",5,1)]);
    private static Report Check(Article a,params Article[] others) =>
        Verification.Check(a,others,Season,DateTimeOffset.UtcNow);

    [Theory]
    [InlineData("Grêmio 2 x 1 Flamengo",true)]
    [InlineData("Flamengo 1 × 2 Grêmio",true)]
    [InlineData("Grêmio venceu por 2 a 1 o Flamengo",true)]
    [InlineData("Grêmio 1 x 2 Flamengo",false)]
    [InlineData("Palpite Grêmio 2 x 1 Flamengo",false)]
    [InlineData("Grêmio vence Flamengo",false)]
    public void RequiresEvidence(string title,bool expected)
    {
        var article = Primary(title);
        var result = Check(article,Second());
        Assert.Equal(expected,result.Confirmed);
        Assert.Equal(expected,result.Fact!=null);
        Assert.Equal(expected,result.Opinion!=null);
        if(expected) Assert.Equal(1,result.Previous[0].Points);
        foreach(var text in new[]{"Brasileirão terminou 5 a 3.","Brasileirão série B","Palpite do Brasileirão"})
        {
            article.Content=text;
            Assert.False(Check(article,Second()).Confirmed);
        }
        article.Published=null;
        Assert.False(Check(article,Second()).Confirmed);
    }

    [Fact]
    public void ConflictVetoesMajority()
    {
        var third=Second(3);
        third.Url="https://example.net/news";
        third.Title="Grêmio 3 x 1 Flamengo pelo Campeonato Brasileiro";
        var report=Check(Primary(),Second(),third);
        Assert.False(report.Confirmed);
        Assert.Null(report.Opinion);
        Assert.Contains(report.Sources,s=>s.Status=="contradição" && s.Url==third.Url);
    }

    [Fact]
    public void RejectsSyndicationAndLateReports()
    {
        var second=Second();
        second.Url="https://regional.example.com.br/b";
        Assert.False(Check(Primary(),second).Confirmed);
        second=Second();
        second.Content=Primary().Content+" Texto adicional.";
        Assert.False(Check(Primary(),second).Confirmed);
        second=Second();
        second.Published=second.Published!.Value.AddDays(3);
        Assert.False(Check(Primary(),second).Confirmed);
        Assert.False(Check(Primary()).Confirmed);
    }

    private sealed class Provider:IFootballData
    {
        public Task<SeasonData> Season(int year,CancellationToken ct) => Task.FromResult(ScoreReviewTests.Season);
    }

    [Fact]
    public async Task StoresEvidenceAndRechecksDisabledPublishers()
    {
        var connection=Environment.GetEnvironmentVariable("RADAR_TEST_DATABASE");
        if(connection==null) return;
        await using var db=new RadarDb(new DbContextOptionsBuilder<RadarDb>().UseNpgsql(connection).Options);
        Assert.Equal("radar_tests",db.Database.GetDbConnection().Database);
        await db.Database.MigrateAsync();
        await using var transaction=await db.Database.BeginTransactionAsync();
        var a=Primary();
        var b=Second(0);
        var source=new NewsSource { Name="A",Url=a.Origin,Enabled=true };
        var second=new NewsSource { Name="B",Url=b.Origin,Enabled=true };
        db.Sources.AddRange(source,second);
        await db.SaveChangesAsync();
        a.SourceId=source.Id;
        b.SourceId=second.Id;
        db.Articles.AddRange(a,b);
        await db.SaveChangesAsync();
        var result=(IValueHttpResult)await ScoreReview.Record(a.Id,db,new Provider(),default);
        Assert.True(Assert.IsType<Report>(result.Value).Confirmed);
        Assert.Contains("example.org",(await db.Reviews.SingleAsync(r=>r.ArticleId==a.Id)).Report);
        second.Enabled=false;
        await db.SaveChangesAsync();
        Assert.False((await ScoreReview.Evaluate(a.Id,db,new Provider(),default))!.Confirmed);
    }
}
