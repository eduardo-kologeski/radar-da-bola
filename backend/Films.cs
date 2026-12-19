using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

public record PreviewRequest(string TemplateId, int Version, MatchScore Game);
public record FilmRequest(VoiceRequest Voice,string VoiceId,string Track,bool Effects);

public static class Films
{
    public static void MapFilms(this WebApplication app)
    {
        app.MapPost("/api/v1/templates/preview", Preview);
        app.MapPost("/api/v1/articles/{id:long}/films", Export);
        app.MapGet("/api/v1/films/{job}/{kind?}", Get);
    }

    public static async Task<IResult> Export(long id,FilmRequest request,RadarDb db,IFootballData provider,
        IWebHostEnvironment env,IHttpClientFactory factory,CancellationToken ct)
    {
        if(request.Voice is null || !Regex.IsMatch(request.VoiceId??"", @"\A[a-f0-9]{64}\z") ||
            request.Track is not ("off" or "beethoven-9")) return Results.BadRequest();
        var review=await ScoreReview.Evaluate(id,db,provider,ct);
        if(review==null) return Results.NotFound();
        if(!review.Confirmed) return Results.Conflict(review);
        try
        {
            var catalog=Planner.Catalog(await File.ReadAllTextAsync(Path.Combine(env.ContentRootPath,"catalog.json"),ct));
            if(!Narration.Valid(review,request.Voice,catalog)) return Results.Conflict();
            return await Submit(Payload(request,review,catalog),factory,ct);
        }
        catch(OperationCanceledException) when(!ct.IsCancellationRequested) { return Results.StatusCode(504); }
        catch(Exception ex) when(ex is IOException or InvalidDataException or JsonException or HttpRequestException)
        { return Results.StatusCode(502); }
    }

    public static object Payload(FilmRequest request,Report review,Template[] catalog)
    {
            var templates=request.Voice.Scenes.Select(s=>catalog.Single(t=>t.Id==s.Template)).ToArray();
            return new {
                version=1,visualVersion=2,game=review.Fact==null ? null : ClubNames.Display(review.Fact),review.Appointment,templates,source=review.Evidence,
                previous=review.Previous.Select(t=>t with {Team=ClubNames.Display(t.Team)}),
                references=review.Sources.Where(s=>s.Status=="corrobora").Select(s=>s.Url).OrderBy(u=>u),
                voice=Narration.Payload(request.Voice),request.VoiceId,request.Track,request.Effects
            };
    }

    public static Template? Resolve(PreviewRequest request, Template[] catalog, SeasonData season)
    {
        if(!season.Matches.Contains(request.Game)) return null;
        return catalog.SingleOrDefault(t=>t.Id==request.TemplateId && t.Version==request.Version);
    }

    public static async Task<IResult> Preview(PreviewRequest request, IFootballData provider,
        IWebHostEnvironment env,IHttpClientFactory factory,CancellationToken ct)
    {
        if(request.Game is null || request.Game.Date.Year is not (2025 or 2026) ||
            request.Game.Date>Verification.Day(DateTimeOffset.UtcNow)) return Results.BadRequest();
        try
        {
            var season=await provider.Season(request.Game.Date.Year,ct);
            var catalog=Planner.Catalog(await File.ReadAllTextAsync(Path.Combine(env.ContentRootPath,"catalog.json"),ct));
            var item=Resolve(request,catalog,season);
            if(item is null) return Results.Conflict();
            var game=request.Game;
            var table=item.Role=="classificação" ? Football.Calculate(season,game.Date.Year,game.Round,game.Date) : null;
            return await Submit(new {version=1,visualVersion=2,game=ClubNames.Display(game),templates=new[]{item},source=season.Source,
                standings=table?.Standings.Take(5).Select(t=>t with {Team=ClubNames.Display(t.Team)}),partial=table?.Partial},factory,ct);
        }
        catch(OperationCanceledException) when(!ct.IsCancellationRequested) { return Results.StatusCode(504); }
        catch(Exception ex) when(ex is IOException or InvalidDataException or JsonException or HttpRequestException
            or KeyNotFoundException or InvalidOperationException) { return Results.StatusCode(502); }
    }

    private static async Task<IResult> Submit(object payload,IHttpClientFactory factory,CancellationToken ct)
    {
        using var client=factory.CreateClient("worker");
        using var body=new StringContent(JsonSerializer.Serialize(payload,JsonSerializerOptions.Web),Encoding.UTF8,"application/json");
        using var response=await client.PostAsync("/v1/films",body,ct);
        return await JsonResult(response,ct);
    }

    private static async Task<IResult> JsonResult(HttpResponseMessage response,CancellationToken ct) =>
        !response.IsSuccessStatusCode ? Results.StatusCode((int)response.StatusCode) :
        Results.Content(await response.Content.ReadAsStringAsync(ct),"application/json",Encoding.UTF8,(int)response.StatusCode);

    public static async Task<IResult> Get(string job,string? kind,IHttpClientFactory factory,CancellationToken ct)
    {
        if(!Regex.IsMatch(job,@"\A[a-f0-9]{64}\z") || kind is not (null or "mp4")) return Results.NotFound();
        try
        {
            using var client=factory.CreateClient("worker");
            var path="/v1/films/"+job+(kind==null?"":"/mp4");
            var response=await client.GetAsync(path,HttpCompletionOption.ResponseHeadersRead,ct);
            if(kind==null || !response.IsSuccessStatusCode)
            {
                using(response) return await JsonResult(response,ct);
            }
            return Results.Stream(async output=>{
                using(response) await response.Content.CopyToAsync(output,ct);
            },"video/mp4","radar.mp4");
        }
        catch(HttpRequestException) { return Results.StatusCode(503); }
        catch(OperationCanceledException) when(!ct.IsCancellationRequested) { return Results.StatusCode(504); }
    }
}
