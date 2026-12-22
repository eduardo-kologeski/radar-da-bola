using System.Text.Json;
using System.Text.RegularExpressions;

public record Template(string Id,string Role,int Version,int MinSeconds,int MaxSeconds,
    string Accent="#53efa4",string Animation="slide",string? Name=null);
public record Scene(string Role,string Template,int Version,string Narration,int Seconds,string Highlight);
public record Storyboard(int Version,string PromptVersion,string Model,Report Review,Scene[] Scenes);

public sealed class Planner(IEditorialModel model,string root)
{
    public const string Version="result.pt-BR.v2";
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
        if(report.Confirmed && report.Appointment is {} news) return news.Script();
        if (!report.Confirmed || report.Fact is not { } m || report.Previous.Count!=2 ||
            report.Opinion is null || angle is not ("forma" or "placar"))
            throw new InvalidDataException("Apuração insuficiente");
        var game=ClubNames.Display(m);
        string Club(string name) => ClubNames.Article(name)+" "+name;
        var home=Club(game.Home);
        var away=Club(game.Away);
        var attack=m.HomeGoals>=m.AwayGoals ? home : away;
        var defense=m.HomeGoals>=m.AwayGoals ? away : home;
        var total=m.HomeGoals+m.AwayGoals;
        string Goals(int n) => n==1 ? "um gol" : n+" gols";
        string Form(FormSummary team)
        {
            var club=Club(ClubNames.Display(team.Team));
            if(team.Games==0) return $"E como vinha {club}? Ainda não temos partidas anteriores nesse campeonato para fazer essa comparação.";
            var period=team.Games==1 ? "Na partida anterior" : $"Nos {team.Games} jogos anteriores";
            var points=team.Points==1 ? "um ponto" : $"{team.Points} pontos";
            return $"{period}, {club} somou {points} de {3*team.Games} possíveis. Marcou {Goals(team.Scored)} e sofreu {Goals(team.Conceded)}.";
        }
        var result=m.HomeGoals==m.AwayGoals ? $"{game.Home} e {game.Away} empataram em {m.HomeGoals} a {m.AwayGoals}."
            : $"{char.ToUpperInvariant(attack[0])}{attack[1..]} venceu {defense} por {Math.Max(m.HomeGoals,m.AwayGoals)} a {Math.Min(m.HomeGoals,m.AwayGoals)}.";
        return [
            angle=="forma" ? $"Como vinham {home} e {away} antes desse confronto pelo Brasileirão? Vamos comparar o ataque e a defesa dos dois times."
                : $"Quando {home} e {away} se enfrentam, onde pode aparecer espaço pra atacar? Olha essa opção pelo lado do campo.",
            $"Vamos ao placar da rodada {m.Round} do Brasileirão. {result} "+
                (total==0 ? "Ninguém conseguiu tirar o zero do placar." : total==1 ? "Um único gol decidiu a partida." : $"Foram {Goals(total)} na partida."),
            Form(report.Previous[0]), Form(report.Previous[1]),
            $"Vamos simular uma saída para {attack}. Repara no ponta bem aberto. Se o lateral acompanha, abre um corredor por dentro. Aí o meia acelera e recebe a bola nas costas da marcação. O segredo é esperar o lateral sair antes de soltar o passe. Se a bola sai cedo, ele ainda consegue voltar.",
            $"E se o lateral fechar por dentro? Aí sobra espaço pro ponta receber livre. Eu traria o volante pra cobertura. Enquanto o lateral volta pra pressionar o ponta, o volante ocupa o espaço que ficou livre no meio. Se você treinasse {defense}, como protegeria esse lado do campo?"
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
        var writer=review.Appointment!=null ? null : await model.Select("Roteirista esportivo. Escolha forma para comparar tendências ou placar para focar no resultado. Responda apenas com o JSON solicitado.",
            new {review.Fact,review.Previous},new Dictionary<string,string[]> {["angle"]=["forma","placar"]},ct);
        var lines=Write(review,writer?.Values["angle"] ?? "forma");
        var allowed=Roles.Select((role,i)=>(role,i)).ToDictionary(x=>$"s{x.i}",
            x=>catalog.Where(t=>t.Role==x.role).Select(t=>t.Id).ToArray());
        var director=await model.Select("Diretor de cenas. Escolha um identificador permitido para cada cena, conforme a narração. Retorne somente o objeto JSON solicitado.",
            new {lines,catalog=catalog.Select(t=>new {t.Id,t.Role,t.Name})},allowed,ct);
        return new(1,Version,director.Model,review,Direct(lines,catalog,director.Values));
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
