using System.Text.RegularExpressions;

public record QualityResult(int Score,bool Approved,string[] Reasons)
{
    public static QualityResult Block(string reason) => new(0,false,[reason]);

    private static IEnumerable<string> Phrases(string text)
    {
        var words=Regex.Matches(text.ToLowerInvariant().Normalize(),@"[\p{L}\p{N}]+")
            .Select(m=>m.Value).ToArray();
        for(int i=0;i+12<=words.Length;i++) yield return string.Join(" ",words,i,12);
    }

    public static QualityResult Assess(Storyboard plan,Report current,WorkerState film,Article[] articles)
    {
        var errors=new List<string>();
        var sources=current.Sources.Where(s=>s.Status=="corrobora").ToArray();
        var original=plan.Review.Sources.Where(s=>s.Status=="corrobora").Select(s=>s.Url).ToHashSet();
        if(!current.Confirmed || string.IsNullOrWhiteSpace(current.Evidence) || current.Evidence!=plan.Review.Evidence ||
            !original.SetEquals(sources.Select(s=>s.Url)) ||
            sources.Select(s=>new Uri(s.Url).Host).Distinct().Count()<2 ||
            sources.Any(s=>!articles.Any(a=>a.Id==s.ArticleId && a.Url==s.Url && !string.IsNullOrWhiteSpace(a.Content))))
            errors.Add("Referências divergentes ou insuficientes.");
        if((current.Fact==null && current.Appointment==null) || current.Appointment!=plan.Review.Appointment || current.Fact!=plan.Review.Fact || !current.Previous.SequenceEqual(plan.Review.Previous))
            errors.Add("O placar ou retrospecto mudou durante a produção.");
        if(!film.Licensed) errors.Add("Manifesto ou créditos de áudio inválidos.");
        if(film.State!="ready" || !film.Narrated || !double.IsFinite(film.Seconds) || film.Seconds<=0 ||
            film.Frames<=0 || Math.Abs(film.Frames/30d-film.Seconds)>.04)
            errors.Add("O MP4 não passou na verificação técnica.");
        var speech=Phrases(string.Join(" ",plan.Scenes.Select(s=>s.Narration))).ToHashSet();
        if(articles.Any(a=>Phrases(a.Title+" "+a.Content).Any(speech.Contains)))
            errors.Add("A narração repete pelo menos 12 palavras consecutivas de uma fonte.");
        return new(100-errors.Count*20,errors.Count==0,errors.ToArray());
    }
}
