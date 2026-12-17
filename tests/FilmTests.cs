public class FilmTests
{
    [Fact]
    public void RequiresExactProviderResultAndVersion()
    {
        var game=new MatchScore(4,new(2025,4,10),"Clube A","Clube B",2,0);
        var season=new SeasonData("fixture",DateTimeOffset.UtcNow,[game]);
        Template[] catalog=[new("score","placar",2,2,35)];
        var request=new PreviewRequest("score",2,game);
        Assert.NotNull(Films.Resolve(request,catalog,season));
        Assert.Null(Films.Resolve(request with {Game=game with {AwayGoals=5}},catalog,season));
        Assert.Null(Films.Resolve(request with {Version=1},catalog,season));
    }
}
