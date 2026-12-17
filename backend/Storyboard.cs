using System.Text.Json;
using System.Text.RegularExpressions;

public record Template(string Id,string Role,int Version,int MinSeconds,int MaxSeconds,
    string Accent="#53efa4",string Animation="slide",string? Name=null);
public record Scene(string Role,string Template,int Version,string Narration,int Seconds,string Highlight);
public record Storyboard(int Version,string PromptVersion,string Model,Report Review,Scene[] Scenes);

public sealed class Planner(IEditorialModel model,string root)
{
    public const string Version="result.pt-BR.v1";
    public static readonly string[] Roles=["abertura","placar","retrospecto","retrospecto","análise","encerramento"];

    public static Template[] Catalog(string json)
    {
        var items=JsonSerializer.Deserialize<Template[]>(json,JsonSerializerOptions.Web);
        if(items==null || items.Length>100 || items.Any(t=>t is null ||
            !Regex.IsMatch(t.Id??"",@"\A[a-z][a-z0-9_-]{0,48}\z") || (!Roles.Contains(t.Role) && t.Role!="classificação") ||
            t.Version<1 || t.MinSeconds<1 || t.MaxSeconds<t.MinSeconds || t.MaxSeconds>90 ||
            !Regex.IsMatch(t.Accent??"",@"\A#[0-9a-fA-F]{6}\z") ||
            t.Animation is not ("slide" or "zoom" or "fade") || t.Name?.Length>80) ||
            items.Select(t=>t.Id).Distinct().Count()!=items.Length || Roles.Any(role=>!items.Any(t=>t.Role==role)))
            throw new InvalidDataException("Catálogo inválido");
        return items;
    }

    public static async Task<IResult> ListTemplates(IWebHostEnvironment environment,CancellationToken ct)
    {
        try
        {
            var json=await File.ReadAllTextAsync(Path.Combine(environment.ContentRootPath,"catalog.json"),ct);
            return Results.Ok(Catalog(json));
        }
        catch(Exception e) when(e is IOException or JsonException or InvalidDataException)
        { return Results.StatusCode(503); }
    }

    public static string[] Write(Report report,string angle)
    {
        if (!report.Confirmed || report.Fact is not { } m || report.Previous.Count!=2 ||
            report.Opinion is null || angle is not ("forma" or "placar"))
            throw new InvalidDataException("Apuração insuficiente");
        var focus=report.Previous[m.HomeGoals>=m.AwayGoals ? 0 : 1];
        string Form(FormSummary team) => team.Games==0
            ? $"Para {team.Team}, não há jogos anteriores no recorte disponível. Ainda é cedo para falar em tendência com esses dados."
            : $"No recorte anterior, {team.Team} fez {team.Points} de {3*team.Games} pontos em {team.Games} partidas. Marcou {team.Scored} e sofreu {team.Conceded}. O saldo nesse período foi de {team.Scored-team.Conceded}.";
        return [
            angle=="forma" ? $"O que mudou para {focus.Team} nesta rodada? Vamos comparar o resultado com os jogos anteriores no Brasileirão."
                : $"O que o placar entre {m.Home} e {m.Away} revela sobre as duas equipes? Vamos aos números do Brasileirão.",
            $"Na rodada {m.Round}, em {m.Date.Day} de {m.Date.ToString("MMMM",System.Globalization.CultureInfo.GetCultureInfo("pt-BR"))} de {m.Date.Year}, o resultado final foi {m.Home}, {m.HomeGoals}, {m.Away}, {m.AwayGoals}. "+
                (m.HomeGoals==m.AwayGoals ? "Cada equipe levou um ponto." : $"Três pontos para {focus.Team}."),
            Form(report.Previous[0]), Form(report.Previous[1]),
            $"Na nossa leitura, vale separar o resultado do desempenho. {report.Opinion} O placar sozinho não mostra quem criou as melhores chances.",
            $"Na sua avaliação, o resultado reflete a fase de {focus.Team}? Conte qual lance mais pesou nessa partida e por quê."
        ];
    }

    public static Scene[] Direct(string[] lines,Template[] catalog,IReadOnlyDictionary<string,string> choices)
    {
        if (lines.Length!=Roles.Length || choices.Count!=Roles.Length) throw new InvalidDataException();
        return lines.Select((line,i)=>{
            if (string.IsNullOrWhiteSpace(line) || !choices.TryGetValue($"s{i}",out var id) ||
                catalog.SingleOrDefault(t=>t.Id==id && t.Role==Roles[i]) is not { } template)
                throw new InvalidDataException("Cena incompatível");
            int seconds=(int)Math.Ceiling(line.Split(' ',StringSplitOptions.RemoveEmptyEntries).Length/2.2);
            if (seconds<template.MinSeconds || seconds>template.MaxSeconds) throw new InvalidDataException("Duração inválida");
            var highlight=line.Split(' ').MaxBy(w=>w.Length)!.Trim('.',',','?');
            return new Scene(Roles[i],id,template.Version,line,seconds,highlight);
        }).ToArray();
    }

    public async Task<Storyboard> Generate(Report review,CancellationToken ct)
    {
        if(!review.Confirmed) throw new InvalidDataException();
        var catalog=Catalog(await File.ReadAllTextAsync(Path.Combine(root,"catalog.json"),ct));
        var writer=await model.Select("Roteirista esportivo. Escolha forma para comparar tendências ou placar para focar no resultado. Responda apenas com o JSON solicitado.",
            new {review.Fact,review.Previous},new Dictionary<string,string[]> {["angle"]=["forma","placar"]},ct);
        var lines=Write(review,writer.Values["angle"]);
        var allowed=Roles.Select((role,i)=>(role,i)).ToDictionary(x=>$"s{x.i}",
            x=>catalog.Where(t=>t.Role==x.role).Select(t=>t.Id).ToArray());
        var director=await model.Select("Diretor de cenas. Escolha um identificador permitido para cada cena, conforme a narração. Retorne somente o objeto JSON solicitado.",
            new {lines,catalog=catalog.Select(t=>new {t.Id,t.Role,t.Name})},allowed,ct);
        return new(1,Version,writer.Model,review,Direct(lines,catalog,director.Values));
    }

    public static async Task<IResult> Create(long id,RadarDb db,IFootballData provider,Planner planner,CancellationToken ct)
    {
        var review=await ScoreReview.Evaluate(id,db,provider,ct);
        if(review is null) return Results.NotFound();
        if(!review.Confirmed) return Results.Conflict(review);
        try { return Results.Ok(await planner.Generate(review,ct)); }
        catch (ModelBusyException) { return Results.StatusCode(429); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return Results.StatusCode(504); }
        catch (HttpRequestException) { return Results.StatusCode(503); }
        catch (Exception ex) when (ex is JsonException or IOException or InvalidDataException)
        { return Results.StatusCode(502); }
    }
}
