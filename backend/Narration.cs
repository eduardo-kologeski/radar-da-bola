using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

public record VoiceRequest(Scene[] Scenes, double Speed, int PauseMs, Dictionary<string,string>? Pronunciations);

public static class Narration
{
    private static readonly Regex Id = new(@"\A[a-f0-9]{64}\z",RegexOptions.NonBacktracking);

    public static void MapNarration(this WebApplication app)
    {
        app.MapPost("/api/v1/articles/{id:long}/voice", Start);
        app.MapGet("/api/v1/voice/{job}/{kind?}", Get);
    }

    public static bool Valid(Report report,VoiceRequest request,Template[] catalog)
    {
        if (!report.Confirmed || request.Scenes is null || request.Scenes.Length!=Planner.Roles.Length ||
            request.Scenes.Any(s=>s is null) || !double.IsFinite(request.Speed) ||
            request.Speed is <0.7 or >1.3 || request.PauseMs is <0 or >1500 ||
            request.Pronunciations is {Count:>300} || request.Pronunciations?.Any(pair=>
                string.IsNullOrWhiteSpace(pair.Key) || pair.Key.Length>60 || string.IsNullOrWhiteSpace(pair.Value)
                || pair.Value.Length>100 || pair.Value.Any(char.IsControl))==true) return false;
        var ids=request.Scenes.Select((scene,i)=>(scene,i)).ToDictionary(x=>$"s{x.i}",x=>x.scene.Template);
        try
        {
            return new[]{"forma","placar"}.Any(angle =>
                Planner.Direct(Planner.Write(report,angle),catalog,ids).SequenceEqual(request.Scenes));
        }
        catch(InvalidDataException) { return false; }
    }

    public static async Task<IResult> Start(long id, VoiceRequest request, RadarDb db, IFootballData football,
        IWebHostEnvironment environment,IHttpClientFactory factory,CancellationToken ct)
    {
        var review=await ScoreReview.Evaluate(id,db,football,ct);
        if(review is null) return Results.NotFound();
        if(!review.Confirmed) return Results.Conflict(review);
        try
        {
            var catalog=Planner.Catalog(await File.ReadAllTextAsync(
                Path.Combine(environment.ContentRootPath,"catalog.json"),ct));
            if(!Valid(review,request,catalog)) return Results.BadRequest();
            var body=JsonSerializer.Serialize(Payload(request),JsonSerializerOptions.Web);
            using var message=new HttpRequestMessage(HttpMethod.Post,"/v1/voice")
                {Content=new StringContent(body,Encoding.UTF8,"application/json")};
            return await Send(factory,message,null,ct);
        }
        catch(Exception e) when(e is IOException or JsonException or InvalidDataException)
        { return Results.StatusCode(502); }
    }

    public static object Payload(VoiceRequest request) => new {
        plan=new {version=1,review=new {confirmed=true},scenes=request.Scenes},
        options=new {speed=request.Speed,pause_ms=request.PauseMs,pronunciations=request.Pronunciations??new()}
    };

    public static async Task<IResult> Get(string job,string? kind,IHttpClientFactory factory,CancellationToken ct)
    {
        if(!Id.IsMatch(job) || kind is not (null or "audio" or "timeline")) return Results.NotFound();
        using var message=new HttpRequestMessage(HttpMethod.Get,$"/v1/voice/{job}"+(kind==null?"":"/"+kind));
        return await Send(factory,message,kind,ct);
    }

    private static async Task<IResult> Send(IHttpClientFactory factory,HttpRequestMessage message,string? kind,CancellationToken ct)
    {
        try
        {
            using var client=factory.CreateClient("worker");
            client.MaxResponseContentBufferSize=12_000_000;
            using var response=await client.SendAsync(message,ct);
            if(!response.IsSuccessStatusCode) return Results.StatusCode((int)response.StatusCode);
            var data=await response.Content.ReadAsByteArrayAsync(ct);
            if(kind=="audio") return Results.File(data,"audio/wav","radar.wav");
            return Results.Content(Encoding.UTF8.GetString(data),"application/json",Encoding.UTF8,(int)response.StatusCode);
        }
        catch(OperationCanceledException) when (!ct.IsCancellationRequested) { return Results.StatusCode(504); }
        catch(HttpRequestException) { return Results.StatusCode(503); }
    }
}
