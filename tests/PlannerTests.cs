using Microsoft.Extensions.Configuration;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;

[CollectionDefinition("Ollama",DisableParallelization=true)]
public class LocalModelCollection {}

[Collection("Ollama")]
public class PlannerTests
{
    private sealed class LiveClient : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(FeedPreview.Handler())
            { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 2_000_000 };
    }

    [Fact]
    public async Task LivePlanRejectsLaterConflict()
    {
        var connection=Environment.GetEnvironmentVariable("RADAR_TEST_DATABASE");
        if (connection is null || Environment.GetEnvironmentVariable("RADAR_TEST_STORY")!="1") return;
        await using var db=new RadarDb(new DbContextOptionsBuilder<RadarDb>().UseNpgsql(connection).Options);
        Assert.Equal("radar_tests",db.Database.GetDbConnection().Database);
        await db.Database.MigrateAsync();
        await using var tx=await db.Database.BeginTransactionAsync();
        async Task<Article> Add(string host,string headline,string body)
        {
            var source=new NewsSource { Name="Fixture",Url=$"https://{host}/feed",Enabled=true };
            db.Sources.Add(source);
            await db.SaveChangesAsync();
            var article=new Article { Title=headline,Content=body,Published=new DateTimeOffset(2025,12,4,10,0,0,TimeSpan.Zero),
                Origin=source.Url,Url=$"https://{host}/article",SourceId=source.Id };
            db.Articles.Add(article);
            await db.SaveChangesAsync();
            return article;
        }
        var first=await Add("example.com","Flamengo 1 x 0 Ceará","O Brasileirão chegou à penúltima rodada.");
        await Add("example.net","Flamengo venceu por 1 a 0 o Ceará","Resultado da partida no Campeonato Brasileiro.");
        using var client=new HttpClient {BaseAddress=new Uri("http://127.0.0.1:11434/")};
        var planner=new Planner(new LocalEditorialModel(client,new ConfigurationBuilder().Build()),DirectoryPath);
        var provider=new OpenFootball(new LiveClient(),TimeProvider.System);
        var ok=(IValueHttpResult)await Planner.Create(first.Id,db,provider,planner,default);
        var plan=Assert.IsType<Storyboard>(ok.Value);
        Assert.Equal(37,plan.Review.Fact!.Round);
        Assert.Equal(6,plan.Scenes.Length);
        await Add("example.org","Flamengo 2 x 0 Ceará","Outro resultado para a partida do Brasileirão.");
        var conflict=(IStatusCodeHttpResult)await Planner.Create(first.Id,db,provider,planner,default);
        Assert.Equal(409,conflict.StatusCode);
    }
    private static readonly string DirectoryPath=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../backend"));
    private static readonly Report Review = new(true,"teste","fixture",DateTimeOffset.UtcNow,DateTimeOffset.UtcNow,
        new(8,new(2025,4,17),"Clube Azul","Clube Verde",2,1),[],
        [new("Clube Azul",5,8,6,4),new("Clube Verde",5,9,7,6)],
        "O resultado supera a média de pontos dos últimos jogos.");

    [Fact]
    public void CommentaryUsesClubNamesAndConditionalTactics()
    {
        var report=Review with {Fact=new(36,new(2025,11,25),"Grêmio FBPA","Fluminense FC",1,2),
            Previous=[new("Grêmio FBPA",5,4,6,8),new("Fluminense FC",5,7,5,3)]};
        foreach(var angle in new[]{"forma","placar"})
        {
            var lines=Planner.Write(report,angle);
            Assert.Contains("O Fluminense venceu o Grêmio por 2 a 1",lines[1]);
            Assert.Contains("simular",lines[4]);
            Assert.Contains("Se o lateral",lines[4]);
            Assert.DoesNotContain("FBPA",string.Join(" ",lines));
            Assert.DoesNotContain(" FC",string.Join(" ",lines));
        }
        Assert.Equal("Grêmio FBPA",report.Fact.Home);
        Assert.Equal("Vasco da Gama",ClubNames.Display("CR Vasco da Gama"));
        Assert.Equal("São Paulo",ClubNames.Display("São Paulo F.C."));
        Assert.Equal("Sport Recife",ClubNames.Display("SC Recife"));
        Assert.Equal("Atlético Mineiro",ClubNames.Display("CA Mineiro"));
    }

    [Fact]
    public void RejectsUnsupportedTemplatesAndUnverifiedScripts()
    {
        var catalog=Planner.Catalog(File.ReadAllText(Path.Combine(DirectoryPath,"catalog.json")));
        var lines=Planner.Write(Review,"placar");
        var choices=Planner.Roles.Select((role,i)=>(i,role))
            .ToDictionary(x=>$"s{x.i}",x=>catalog.First(t=>t.Role==x.role).Id);
        var scenes=Planner.Direct(lines,catalog,choices);
        Assert.Equal(6,scenes.Length);
        Assert.Contains("Clube Azul",scenes[1].Narration);
        var voice=new VoiceRequest(scenes,.92,200,null);
        Assert.True(Narration.Valid(Review,voice,catalog));
        Assert.False(Narration.Valid(Review,voice with {Speed=2},catalog));
        Assert.False(Narration.Valid(Review with {Confirmed=false},voice,catalog));
        var tampered=scenes.ToArray();
        tampered[0]=tampered[0] with { Narration="Texto não aprovado" };
        Assert.False(Narration.Valid(Review,voice with {Scenes=tampered},catalog));
        choices["s0"]="score";
        Assert.Throws<InvalidDataException>(()=>Planner.Direct(lines,catalog,choices));
        Assert.Throws<InvalidDataException>(()=>Planner.Write(Review with {Confirmed=false},"forma"));
        Assert.Throws<InvalidDataException>(()=>Planner.Catalog("[]"));
        Assert.Throws<JsonException>(()=>LocalEditorialModel.Validate("{}",new(){["angle"]=["forma"]}));
    }

    [Fact]
    public async Task RealPlan()
    {
        if(Environment.GetEnvironmentVariable("RADAR_TEST_OLLAMA")!="1") return;
        using var client=new HttpClient { BaseAddress=new Uri("http://127.0.0.1:11434/") };
        var model=new LocalEditorialModel(client,new ConfigurationBuilder().Build());
        var plan=await new Planner(model,DirectoryPath).Generate(Review,default);
        Assert.Equal(6,plan.Scenes.Length);
        Assert.All(plan.Scenes,s=>Assert.True(s.Seconds>0));
    }
}
