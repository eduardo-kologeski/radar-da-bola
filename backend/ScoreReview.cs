using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

// Only explicit scoreboard headlines from the morning after a match are eligible.
// A score check never approves the rest of the article.
public record ScoreReview(bool Confirmed, string Reason, string Reference, string? Evidence,
    DateTimeOffset? Retrieved, MatchScore? Fact, string? Opinion)
{
    private static readonly Regex Headline = new(
        @"^(?<first>[a-z ]{2,60}) (?<a>\d{1,2})\s*[x×]\s*(?<b>\d{1,2}) (?<second>[a-z ]{2,60})$",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    private static string Key(string text) => string.Concat(text.Trim().ToLowerInvariant()
        .Normalize(NormalizationForm.FormD).Where(c=>CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark));

    private static bool Named(string name,string team)
    {
        var key = Key(team);
        return name==key || name==string.Join(" ",key.Split(' ').Where(t=>
            t is not ("ec" or "sc" or "fc" or "se" or "cr" or "fbpa" or "fr")));
    }

    public static ScoreReview Check(Article article, SeasonData season)
    {
        ScoreReview Reject(string reason) => new(false,reason,article.Url,season.Source,season.Retrieved,null,null);
        if (article.Published is not { } published || published>DateTimeOffset.UtcNow)
            return Reject("Data ausente ou futura");
        var title = Headline.Match(Key(article.Title));
        if (!title.Success) return Reject("Placar não explícito ou ambíguo");
        var content = Key(article.Content ?? "");
        if (!content.Contains("brasileirao") && !content.Contains("campeonato brasileiro"))
            return Reject("Competição não identificada");
        if (Regex.IsMatch(content, @"\b(serie [bcd]|feminino|sub[- ]?\d+)\b"))
            return Reject("Competição fora da cobertura");
        if (content.Contains("rumor") || content.Contains("previsao") || content.Contains("palpite") ||
            content.Contains("simulacao") || content.Contains("projecao"))
            return Reject("Conteúdo especulativo");
        var date = DateOnly.FromDateTime(published.ToOffset(TimeSpan.FromHours(-3)).Date).AddDays(-1);
        var first = title.Groups["first"].Value.Trim();
        var second = title.Groups["second"].Value.Trim();
        var games = season.Matches.Where(m=>m.Date==date && (
            Named(first,m.Home) && Named(second,m.Away) || Named(first,m.Away) && Named(second,m.Home))).ToList();
        if (games.Count!=1) return Reject("Sem confronto único no dia anterior");
        var match = games.Single();
        var a = int.Parse(title.Groups["a"].Value,CultureInfo.InvariantCulture);
        var b = int.Parse(title.Groups["b"].Value,CultureInfo.InvariantCulture);
        foreach (Match score in Regex.Matches(content, @"\b(\d{1,2})\s*(?:x|×|a)\s*(\d{1,2})\b"))
        {
            if (score.Groups[1].Value!=title.Groups["a"].Value ||
                score.Groups[2].Value!=title.Groups["b"].Value)
                return Reject("Outro placar no texto exige revisão");
        }
        var homeFirst = Named(first,match.Home);
        if ((homeFirst ? (a,b) : (b,a)) != (match.HomeGoals,match.AwayGoals))
            return Reject("Placar contradiz a base de resultados");
        var comment = a==b ? "O empate distribuiu dois dos três pontos em disputa. Nenhum time abriu vantagem sobre o outro nesta partida."
            : $"A vitória de {(match.HomeGoals>match.AwayGoals ? match.Home : match.Away)} valeu três pontos. " +
              (Math.Abs(a-b)==1 ? "Um gol de diferença decidiu o jogo. O placar sozinho não demonstra domínio."
                                : "A margem de gols favorece o vencedor também no critério de saldo.");
        return new(true,"Somente o placar foi corroborado",article.Url,season.Source,season.Retrieved,match,comment);
    }

    public static async Task<IResult> Review(long id,RadarDb db,IFootballData provider,CancellationToken ct)
    {
        var article = await db.Articles.AsNoTracking().SingleOrDefaultAsync(a=>a.Id==id,ct);
        if (article is null) return Results.NotFound();
        var year = article.Published?.ToOffset(TimeSpan.FromHours(-3)).AddDays(-1).Year;
        if (year is not (2025 or 2026) || article.Published>DateTimeOffset.UtcNow)
            return Results.Ok(new ScoreReview(false,"Data fora da cobertura",article.Url,null,null,null,null));
        try { return Results.Ok(Check(article,await provider.Season(year.Value,ct))); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return Results.StatusCode(504); }
        catch (Exception ex) when (ex is HttpRequestException or InvalidDataException or System.Text.Json.JsonException
            or KeyNotFoundException or InvalidOperationException) { return Results.StatusCode(502); }
    }
}
