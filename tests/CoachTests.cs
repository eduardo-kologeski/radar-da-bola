public class CoachTests
{
    [Fact]
    public void RequiresSameTeamAndNamedCoach()
    {
        var article=new Article{Title="Inter anuncia contratação de João Silva",Origin="feed",Url="https://a.test",
            Published=DateTimeOffset.UtcNow,Content="O Internacional anunciou oficialmente, nesta terça-feira, a contratação do técnico João Silva para comandar a equipe."};
        var news=Assert.IsType<CoachNews>(CoachNews.Read(article));
        Assert.Equal("João Silva",news.Coach);
        Assert.InRange(news.Script().Sum(line=>line.Split(' ').Length),175,205);
        article.Content="O Internacional anunciou nesta terça-feira a contratação do técnico carioca João Silva para o próximo ano.";
        Assert.Equal(news,CoachNews.Read(article));
        article.Title="Inter anuncia contratação de Pedro Silva";
        Assert.Null(CoachNews.Read(article));
        article.Title="Inter pode anunciar contratação de João Silva";
        Assert.Null(CoachNews.Read(article));
    }
}
