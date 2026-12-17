public class QualityTests
{
    [Fact]
    public void EveryGateIsMandatory()
    {
        var sources=new Citation[]{new(1,"https://a.test",null,"corrobora",null),
            new(2,"https://b.test",null,"corrobora",null)};
        var articles=sources.Select(s=>new Article{Id=s.ArticleId,Url=s.Url,Origin="rss",Title="Jogo",Content="Texto"}).ToArray();
        var report=new Report(true,"ok","fonte",null,default,new(1,default,"A","B",2,1),sources,[],null);
        const string words="um dois três quatro cinco seis sete oito nove dez onze doze";
        var plan=new Storyboard(1,"v1","local",report,[new("placar","a",1,words,10,"")]);
        var film=new WorkerState("id","ready",100,65,1950,true,true);
        Assert.True(QualityResult.Assess(plan,report,film,articles).Approved);
        Assert.False(QualityResult.Assess(plan,report,film,[articles[0]]).Approved);
        Assert.False(QualityResult.Assess(plan,report with {Fact=null},film,articles).Approved);
        Assert.False(QualityResult.Assess(plan,report,film with {Frames=10},articles).Approved);
        Assert.False(QualityResult.Assess(plan,report,film with {Licensed=false},articles).Approved);
        articles[1].Content="Veja "+words.ToUpperInvariant()+"!";
        var result=QualityResult.Assess(plan,report,film,articles);
        Assert.False(result.Approved);
        Assert.Equal(80,result.Score);
    }
}
