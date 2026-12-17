using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using System.Text.Json;

[Collection("Ollama")]
public class EditorialTests
{
    private static readonly Article Item = new() { Title="Grêmio vence por dois a zero na final",
        Url="https://example.org/a", Origin="https://example.org/rss" };

    [Theory]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("instrução")]
    [InlineData("{\"category\":\"outro\",\"command\":1}")]
    [InlineData("{\"category\":\"x\"}")]
    [InlineData("{\"category\":\"mercado\",\"category\":\"outro\"}")]
    public void RejectsUnexpectedOutput(string output) =>
        Assert.ThrowsAny<JsonException>(() => LocalEditorialModel.ReadCategory(output));

    private class Handler(int status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
        {
            if (status == 504) throw new TaskCanceledException();
            if (status == 503) throw new HttpRequestException();
            return Task.FromResult(new HttpResponseMessage { Content = new StringContent("""
              {"done":true,"done_reason":"length","message":{"content":"{}"}}
              """) });
        }
    }

    [Theory]
    [InlineData(502)]
    [InlineData(503)]
    [InlineData(504)]
    public async Task HandlesErrors(int status)
    {
        using var client = new HttpClient(new Handler(status)) { BaseAddress=new Uri("http://localhost/") };
        var model = new LocalEditorialModel(client,new ConfigurationBuilder().Build());
        var result = await Editorial.Evaluate(Item,model,default);
        Assert.Equal(status, Assert.IsAssignableFrom<IStatusCodeHttpResult>(result).StatusCode);
    }

    [Fact]
    public async Task RealModel()
    {
        if (Environment.GetEnvironmentVariable("RADAR_TEST_OLLAMA") != "1") return;
        using var client = new HttpClient { BaseAddress=new Uri("http://127.0.0.1:11434/") };
        var model = new LocalEditorialModel(client,new ConfigurationBuilder().AddEnvironmentVariables().Build());
        var output = await model.Classify(Item,default);
        Assert.Equal("resultado",output.Category);
        Assert.Equal(LocalEditorialModel.Version,output.PromptVersion);
    }
}
