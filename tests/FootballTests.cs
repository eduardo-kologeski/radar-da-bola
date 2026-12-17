using System.Text;
using Microsoft.AspNetCore.Http;

public class FootballTests
{
    private const string Data = """
      {"matches":[
        {"date":"2025-05-01","round":"Matchday 1","team1":"A","team2":"B","score":[2,1]},
        {"date":"2025-05-20","round":"Matchday 1","team1":"C","team2":"D","score":{"ft":[1,1]}},
        {"date":"2025-05-04","round":"Matchday 2","team1":"A","team2":"C","score":{"ft":[0,3]}},
        {"date":"2025-05-05","round":"Matchday 2","team1":"B","team2":"D"}]}
      """;

    [Fact]
    public void ExcludesFutureRoundsAndPostponedGames()
    {
        var season = new SeasonData("fixture",DateTimeOffset.UtcNow,OpenFootball.Parse(Data,2025));
        var cut = Football.Calculate(season,2025,1,new(2025,5,10));
        Assert.Single(cut.Matches);
        Assert.Equal(3,cut.Standings.First().Points);
        Assert.Equal(-1,cut.Standings.Last().Difference);
        Assert.True(cut.Partial);
        Assert.Equal(1,Football.Calculate(season,2025,1,new(2025,5,21)).Standings.Single(s=>s.Team=="D").Points);
        Assert.Throws<InvalidDataException>(()=>OpenFootball.Parse(Data.Replace("[2,1]","[-1,1]"),2025));
    }

    private sealed class Factory(bool live) : IHttpClientFactory
    {
        public int Calls;
        public HttpClient CreateClient(string name)
        {
            Calls++;
            return new HttpClient(live ? FeedPreview.Handler() : new Handler()) { MaxResponseContentBufferSize=2000000 };
        }
    }

    private sealed class Handler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage { Content=new StringContent(Data,Encoding.UTF8,"application/json") });
    }

    [Fact]
    public async Task CachesSeasonAndTracksOrigin()
    {
        var live = Environment.GetEnvironmentVariable("RADAR_TEST_FOOTBALL")=="1";
        var factory = new Factory(live);
        var provider = new OpenFootball(factory,TimeProvider.System);
        var season = await provider.Season(2025,default);
        Assert.Same(season,await provider.Season(2025,default));
        Assert.Equal(1,factory.Calls);
        Assert.Contains("/2025/br.1.json",season.Source);
        if (live)
        {
            Assert.Equal(380,season.Matches.Count);
            var final = Football.Calculate(season,2025,38,new(2025,12,31));
            Assert.False(final.Partial);
            Assert.Equal(20,final.Standings.Count);
            Assert.True((await provider.Season(2026,default)).Matches.Count>0);
        }
    }
}
