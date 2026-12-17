using System.Globalization;
using System.Text.Json;

public record MatchScore(int Round, DateOnly Date, string Home, string Away, int HomeGoals, int AwayGoals);
public record SeasonData(string Source, DateTimeOffset Retrieved, List<MatchScore> Matches);
public record Standing(string Team, int Games, int Wins, int Draws, int Losses, int GoalsFor, int GoalsAgainst)
{
    public int Points => 3*Wins+Draws;
    public int Difference => GoalsFor-GoalsAgainst;
}
public record TableSnapshot(string Source, DateTimeOffset Retrieved, int Season, int Round, DateOnly Through,
    bool Partial, List<Standing> Standings, List<MatchScore> Matches);

public interface IFootballData
{
    Task<SeasonData> Season(int year, CancellationToken ct);
}

public sealed class OpenFootball(IHttpClientFactory factory, TimeProvider clock) : IFootballData
{
    private readonly SemaphoreSlim gate = new(1);
    private readonly Dictionary<int,SeasonData> cache = [];
    private DateTimeOffset retryAfter;

    public async Task<SeasonData> Season(int year, CancellationToken ct)
    {
        if (year is not (2025 or 2026)) throw new ArgumentOutOfRangeException(nameof(year));
        await gate.WaitAsync(ct);
        try
        {
            var now = clock.GetUtcNow();
            if (cache.TryGetValue(year,out var data) && now-data.Retrieved < TimeSpan.FromMinutes(30))
                return data;
            if (now < retryAfter) throw new HttpRequestException("Aguarde a próxima consulta.");
            var url = $"https://raw.githubusercontent.com/openfootball/football.json/master/{year}/br.1.json";
            using var client = factory.CreateClient("feeds");
            try
            {
                using var response = await client.GetAsync(url,ct);
                if (response.StatusCode != System.Net.HttpStatusCode.OK) throw new HttpRequestException();
                var matches = Parse(await response.Content.ReadAsStringAsync(ct),year);
                return cache[year] = new(url,clock.GetUtcNow(),matches);
            }
            catch
            {
                retryAfter = clock.GetUtcNow().AddSeconds(30);
                throw;
            }
        }
        finally { gate.Release(); }
    }

    public static List<MatchScore> Parse(string json,int year)
    {
        using var doc = JsonDocument.Parse(json);
        List<MatchScore> result = [];
        HashSet<(string,string)> pairs = [];
        foreach (var game in doc.RootElement.GetProperty("matches").EnumerateArray())
        {
            if (!game.TryGetProperty("score",out var score) || score.ValueKind==JsonValueKind.Null) continue;
            if (score.ValueKind==JsonValueKind.Object && !score.TryGetProperty("ft",out score)) continue;
            var a = game.GetProperty("team1").GetString()?.Trim();
            var b = game.GetProperty("team2").GetString()?.Trim();
            var label = game.GetProperty("round").GetString();
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b) || a==b || !pairs.Add((a,b)) ||
                label is null || !label.StartsWith("Matchday ",StringComparison.Ordinal) ||
                !int.TryParse(label.AsSpan(9),out var round) || round is <1 or >38 ||
                !DateOnly.TryParseExact(game.GetProperty("date").GetString(),"yyyy-MM-dd",
                    CultureInfo.InvariantCulture,DateTimeStyles.None,out var date) || date.Year!=year ||
                score.GetArrayLength()!=2 || !score[0].TryGetInt32(out int home) ||
                !score[1].TryGetInt32(out int away) || home is <0 or >30 || away is <0 or >30)
                throw new InvalidDataException("Placar ou partida inconsistente");
            result.Add(new(round,date,a,b,home,away));
        }
        if (result.Count==0 || result.Count>380 || result.SelectMany(m=>new[]{m.Home,m.Away}).Distinct().Count()>20)
            throw new InvalidDataException("Temporada inválida");
        return result;
    }
}

public static class Football
{
    public static TableSnapshot Calculate(SeasonData season,int year,int round,DateOnly through)
    {
        var matches = season.Matches.Where(m=>m.Date.Year==year && m.Date<=through && m.Round<=round)
            .OrderBy(m=>m.Date).ThenBy(m=>m.Round).ToList();
        var table = matches.SelectMany(m=>new[] {
            (Team:m.Home, Scored:m.HomeGoals, Conceded:m.AwayGoals),
            (Team:m.Away, Scored:m.AwayGoals, Conceded:m.HomeGoals)
        }).GroupBy(row=>row.Team).Select(g=>new Standing(g.Key,g.Count(),
            g.Count(x=>x.Scored>x.Conceded),g.Count(x=>x.Scored==x.Conceded),
            g.Count(x=>x.Scored<x.Conceded),g.Sum(x=>x.Scored),g.Sum(x=>x.Conceded)))
            .OrderByDescending(s=>s.Points).ThenByDescending(s=>s.Wins)
            .ThenByDescending(s=>s.Difference).ThenByDescending(s=>s.GoalsFor)
            .ThenBy(s=>s.Team,StringComparer.Ordinal).ToList();
        return new(season.Source,season.Retrieved,year,round,through,
            matches.Count!=10*round || table.Any(s=>s.Games!=round),table,matches);
    }

    public static async Task<IResult> Snapshot(int year,int round,DateOnly through,
        IFootballData provider, CancellationToken ct)
    {
        if (year is not (2025 or 2026) || round is <1 or >38 || through.Year!=year ||
            through>DateOnly.FromDateTime(DateTime.UtcNow.AddHours(-3))) return Results.BadRequest();
        try
        {
            var snapshot = Calculate(await provider.Season(year,ct),year,round,through);
            return snapshot.Matches.Count==0 ? Results.NotFound() : Results.Ok(snapshot);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return Results.StatusCode(504); }
        catch (Exception ex) when (ex is HttpRequestException or InvalidDataException or JsonException
            or KeyNotFoundException or InvalidOperationException) { return Results.StatusCode(502); }
    }
}
