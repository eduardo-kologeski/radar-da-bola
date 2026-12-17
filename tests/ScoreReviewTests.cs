public class ScoreReviewTests
{
    [Theory]
    [InlineData("Grêmio 2 x 1 Flamengo",true)]
    [InlineData("Flamengo 1 × 2 Grêmio",true)]
    [InlineData("Grêmio 1 x 2 Flamengo",false)]
    [InlineData("Palpite Grêmio 2 x 1 Flamengo",false)]
    [InlineData("Grêmio vence Flamengo",false)]
    public void RequiresEvidence(string title,bool expected)
    {
        var article = new Article { Title=title,Content="Jogo do Brasileirão",Url="https://example.org/a",
            Origin="https://example.org/rss",Published=new DateTimeOffset(2025,5,5,12,0,0,TimeSpan.Zero) };
        var season = new SeasonData("fixture",DateTimeOffset.UtcNow,
            [new(7,new(2025,5,4),"Grêmio FBPA","CR Flamengo",2,1)]);
        var result = ScoreReview.Check(article,season);
        Assert.Equal(expected,result.Confirmed);
        Assert.Equal(expected,result.Fact!=null);
        Assert.Equal(expected,result.Opinion!=null);
        article.Content = "Brasileirão terminou 5 a 3.";
        Assert.False(ScoreReview.Check(article,season).Confirmed);
        article.Content = "Brasileirão série B";
        Assert.False(ScoreReview.Check(article,season).Confirmed);
        article.Content = "Palpite do Brasileirão";
        Assert.False(ScoreReview.Check(article,season).Confirmed);
        article.Content = "Brasileirão";
        article.Published = null;
        Assert.False(ScoreReview.Check(article,season).Confirmed);
    }
}
