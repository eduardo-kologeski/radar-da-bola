using System.IO.Compression;
using System.Text.Json;

public class PublicationTests
{
    [Theory]
    [InlineData("shorts","#Shorts")]
    [InlineData("reels","#Reels")]
    [InlineData("tiktok","#FutebolNoTikTok")]
    public async Task PackageHasVideoAndCorroboratingSources(string platform,string tag)
    {
        var review=new Report(true,"ok","https://sports.test",null,default,
            new(36,new(2025,11,25),"Grêmio FBPA","SE Palmeiras",3,2),
            [new(1,"https://a.test",null,"corrobora",null),new(2,"https://b.test",null,"corrobora",null),
             new(3,"https://wrong.test",null,"mesma origem",null)],[],null);
        var plan=new Storyboard(1,Planner.Version,"local",review,[new("placar","score",1,"Teste",5,"")]);
        using var output=new MemoryStream();
        using var video=new MemoryStream([1,2,3]);
        await Publication.Write(output,video,plan,platform,default);
        using var zip=new ZipArchive(output,ZipArchiveMode.Read);
        Assert.Equal(6,zip.Entries.Count);
        Assert.Equal(3,zip.GetEntry("video.mp4")!.Length);
        using var doc=JsonDocument.Parse(zip.GetEntry("metadados.json")!.Open());
        var fields=doc.RootElement;
        Assert.Contains(tag,fields.GetProperty("hashtags").GetString());
        Assert.Contains("Grêmio 3 × 2 Palmeiras",fields.GetProperty("title").GetString());
        using var reader=new StreamReader(zip.GetEntry("referencias.txt")!.Open());
        var sources=reader.ReadToEnd();
        Assert.Contains("https://a.test",sources);
        Assert.Contains("https://b.test",sources);
        Assert.Contains("https://sports.test",sources);
        Assert.DoesNotContain("wrong",sources);
    }
}
