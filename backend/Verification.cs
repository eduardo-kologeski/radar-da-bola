using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

public record Citation(long ArticleId, string Url, DateTimeOffset? Published, string Status, string? Claim);
public record FormSummary(string Team, int Games, int Points, int Scored, int Conceded);
public record Report(bool Confirmed, string Reason, string? Evidence, DateTimeOffset? Retrieved,
    DateTimeOffset CheckedAt, MatchScore? Fact, IReadOnlyList<Citation> Sources,
    IReadOnlyList<FormSummary> Previous, string? Opinion, string Version="br-score.v2",CoachNews? Appointment=null);

public static class Verification
{
    private const string Number = @"(?<a>[0-9]{1,2})\s*(?:x|×|a)\s*(?<b>[0-9]{1,2})";
    private static readonly Regex Scores = new(@"\b"+Number+@"\b", RegexOptions.NonBacktracking);
    private static readonly Regex Other = new(@"\b(serie [bcd]|feminino|sub[- ]?\d+|rumor|previsao|palpite|simulacao|projecao|provavel|poderia|hipotese|amistoso|apostas?)\b");
    private static readonly Regex League = new(@"\b(brasileirao|campeonato brasileiro|brasileiro serie a)\b");
    private static readonly Regex Space = new(@"\s+");
    private static string Key(string text) => Space.Replace(string.Concat(text.ToLowerInvariant()
        .Normalize(NormalizationForm.FormD).Where(c=>CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark)), " ").Trim();

    public static DateOnly Day(DateTimeOffset date) =>
        DateOnly.FromDateTime(date.ToOffset(TimeSpan.FromHours(-3)).Date);

    internal static string Publisher(string url)
    {
        var parts = new Uri(url).IdnHost.Split('.');
        var count = parts.Length>=3 && (parts[^1]=="br" || parts[^2] is "co" or "com" or "org" or "net") ? 3 : 2;
        return string.Join(".",parts.TakeLast(count));
    }

    private static string Club(string team)
    {
        var key = Key(team);
        var shortName = key switch {
            "ca mineiro" => "atletico-mg", "sc recife" => "sport",
            "sc corinthians paulista" => "corinthians", "cr vasco da gama" => "vasco",
            "rb bragantino" => "bragantino",
            _ => string.Join(" ",key.Split(' ').Where(t=>t is not ("ec" or "sc" or "fc" or "se" or "cr" or "fbpa" or "fr")))
        };
        return "(?:" + Regex.Escape(key) + "|" + Regex.Escape(shortName) + ")";
    }

    private static Regex Pattern(string first, string second)
    {
        const string win = @"(?<win>venceu|vence|bateu|bate|derrotou|derrota|superou|supera)";
        const string verb = "(?:" + win + @"|(?<loss>perdeu para|perde para)|(?<draw>empatou com|empata com))";
        var names = verb + @" (?:o |a )?" + second + " por " + Number;
        var before = win + " por " + Number + " (?:o |a )?" + second;
        return new Regex(@"\b" + first + " (?:" + Number + " " + second + "|" + names + "|" + before + @")\b",
            RegexOptions.None,TimeSpan.FromMilliseconds(150));
    }

    private sealed record Reading(string Status,string? Claim,string Body);

    private static Reading? Read(Article article, MatchScore game, Regex home, Regex away)
    {
        if (article.Published is not { } when || Day(when)<game.Date || Day(when)>game.Date.AddDays(1)) return null;
        var body = Key(article.Content ?? "");
        var text = Key(article.Title)+". "+body;
        if (!League.IsMatch(text)) return null;
        var match = home.Match(text);
        var reverse = !match.Success;
        if (reverse) match=away.Match(text);
        if (!match.Success) return null;
        if (Other.IsMatch(text) || text.Contains("nao venceu") || text.Contains("nao foi"))
            return new("não conclusiva",null,body);
        var a = int.Parse(match.Groups["a"].Value,CultureInfo.InvariantCulture);
        var b = int.Parse(match.Groups["b"].Value,CultureInfo.InvariantCulture);
        var claim = reverse ? $"{game.Away} {a} × {b} {game.Home}" : $"{game.Home} {a} × {b} {game.Away}";
        var score = reverse ? (b,a) : (a,b);
        if (score!=(game.HomeGoals,game.AwayGoals) || match.Groups["win"].Success && a<=b ||
            match.Groups["loss"].Success && a>=b || match.Groups["draw"].Success && a!=b)
            return new("contradição",claim,body);
        foreach (Match extra in Scores.Matches(text))
            if (extra.Groups["a"].Value!=match.Groups["a"].Value || extra.Groups["b"].Value!=match.Groups["b"].Value)
                return new("placares divergentes",claim,body);
        foreach (Match opposite in (reverse ? home : away).Matches(text))
            if (a!=b) return new("contradição",claim,body);
        return new("corrobora",claim,body);
    }

    internal static bool Copied(string first,string second)
    {
        if (first==second || first.Length==0 || second.Length==0) return true;
        static HashSet<string> Phrases(string text)
        {
            var tokens = text.Split(' ');
            return Enumerable.Range(0,Math.Max(0,tokens.Length-3))
                .Select(i=>string.Join(" ",tokens,i,4)).ToHashSet();
        }
        var x=Phrases(first);
        var y=Phrases(second);
        var size=Math.Min(x.Count,y.Count);
        return size>0 && x.Intersect(y).Count()>=size*.75;
    }

    public static Report Check(Article article,IEnumerable<Article> candidates,SeasonData season,DateTimeOffset now)
    {
        List<Citation> citations=[];
        Report Reject(string reason) => new(false,reason,season.Source,season.Retrieved,now,null,citations,[],null);
        if (article.Published is not { } publication || publication>now)
            return Reject("Data ausente ou futura");
        var date = Day(publication);
        var games = season.Matches.Where(m=>m.Date==date || m.Date==date.AddDays(-1))
            .Select(m=>(Game:m, Home:Pattern(Club(m.Home),Club(m.Away)), Away:Pattern(Club(m.Away),Club(m.Home))))
            .Where(g=>Read(article,g.Game,g.Home,g.Away)!=null).ToList();
        if (games.Count!=1) return Reject("Identifique um único placar da Série A na data da publicação ou na véspera.");
        var (game,home,away) = games.Single();
        var accepted = new List<(string Publisher,string Body)>();
        var conflict=false;
        foreach (var item in candidates.Where(a=>a.Id!=article.Id).Prepend(article))
        {
            if (item.Published>now) continue;
            var result = Read(item,game,home,away);
            if (result==null) continue;
            var status=result.Status;
            var publisher=Publisher(item.Url);
            if (status=="corrobora")
            {
                if (result.Body.Length==0) status="sem texto";
                else if (accepted.Any(x=>x.Publisher==publisher)) status="mesma origem";
                else if (accepted.Any(x=>Copied(x.Body,result.Body))) status="possível republicação";
                else accepted.Add((publisher,result.Body));
            }
            if (status is "contradição" or "placares divergentes") conflict=true;
            citations.Add(new(item.Id,item.Url,item.Published,status,result.Claim));
        }
        if (conflict) return Reject("Há divergência de placar. Revise as referências antes de prosseguir.");
        if (citations.FirstOrDefault()?.Status!="corrobora") return Reject("A notícia principal não sustenta o resultado.");
        if (accepted.Count<2) return Reject("Falta outra publicação de origem distinta com texto próprio e placar explícito.");
        var previous = new[]{game.Home,game.Away}.Select(team=>Form(team,game,season)).ToArray();
        var focus = previous[game.HomeGoals>=game.AwayGoals ? 0 : 1];
        var points = game.HomeGoals==game.AwayGoals ? 1 : 3;
        var take = focus.Games==0 ? "O placar isolado não permite avaliar uma tendência." :
            $"Nos {focus.Games} jogos anteriores disponíveis, {focus.Team} somou {focus.Points} de {focus.Games*3} pontos. " +
            (points*focus.Games>focus.Points ? "O retorno em pontos nesta partida ficou acima da média desse recorte." :
             points*focus.Games<focus.Points ? "O retorno ficou abaixo da média desse recorte." :
             "A pontuação deste jogo manteve a média desse recorte.");
        return new(true,"Somente o resultado da partida foi corroborado.",season.Source,season.Retrieved,now,game,citations,previous,take);
    }

    private static FormSummary Form(string team,MatchScore game,SeasonData season)
    {
        var matches = season.Matches.Where(m=>m.Date<game.Date && m.Round<game.Round && (m.Home==team || m.Away==team))
            .OrderByDescending(m=>m.Date).Take(5)
            .Select(m=>m.Home==team ? (m.HomeGoals,m.AwayGoals) : (m.AwayGoals,m.HomeGoals)).ToArray();
        return new(team,matches.Length,matches.Sum(m=>m.Item1==m.Item2 ? 1 : m.Item1>m.Item2 ? 3 : 0),
            matches.Sum(m=>m.Item1),matches.Sum(m=>m.Item2));
    }
}
