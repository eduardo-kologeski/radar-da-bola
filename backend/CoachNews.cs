using System.Text.RegularExpressions;

public record CoachNews(string Team,string Coach,DateOnly Date)
{
    private const string Clubs="Internacional|Grêmio|Fluminense|Santos|Palmeiras|Botafogo|Corinthians|São Paulo|Flamengo|Vasco|Cruzeiro|Bahia|Fortaleza|Atlético Mineiro|Athletico Paranaense";
    private static readonly Regex Event=new(
        @"^(?:O )?(?<team>"+Clubs+@") (?:anunciou|confirmou|oficializou)(?: oficialmente)?(?:, nesta [a-zç-]+,| nesta [a-zç-]+| nesta [a-zç-]+ \(\d{1,2}\))? (?:a contratação d[oae] |como novo treinador )(?:(?:novo )?(?:técnico|treinador) )(?:[a-zá-ú-]+ )?(?<coach>[A-ZÀ-Ü][\p{L}']+(?: (?:de |da |dos )?[A-ZÀ-Ü][\p{L}']+){1,3})(?: para | nesta | neste |[,.])",
        RegexOptions.None,TimeSpan.FromMilliseconds(100));

    public static bool Candidate(string title)=>Regex.IsMatch(title,
        @"\b(contrata|anuncia|anunciou|confirma|confirmou|oficializa|oficializou)\b",RegexOptions.IgnoreCase);

    public static CoachNews? Read(Article a)
    {
        if(a.Published==null || !Candidate(a.Title) || string.IsNullOrWhiteSpace(a.Content)) return null;
        var body=a.Content[..Math.Min(a.Content.Length,450)];
        var m=Event.Match(body);
        if(!m.Success || Regex.IsMatch(a.Title+" "+body,@"\b(desmente|nega|rumor|pode|feminino|sub[- ]?\d+|futsal|vôlei|basquete|não|hipótese)\b",RegexOptions.IgnoreCase)) return null;
        var team=m.Groups["team"].Value;
        var coach=m.Groups["coach"].Value;
        bool Named(string name)=>Regex.IsMatch(a.Title,@"\b"+Regex.Escape(name)+@"\b",RegexOptions.IgnoreCase);
        if(!Named(coach) || !(Named(team) || team=="Internacional" && Named("Inter"))) return null;
        return new(team,coach,Verification.Day(a.Published.Value));
    }

    public string[] Script() => [
        $"O {Team} anunciou a contratação de {Coach} como técnico. Agora, se você estivesse no lugar dele, o que mudaria primeiro?",
        $"Eu começaria pela distância entre os setores. Repara como a posição de um jogador muda as opções de quem está com a bola.",
        "Imagina o zagueiro recebendo perto da área. Se o meio de campo já correu lá pra frente, sobra o passe longo. E se a bola volta? Com os jogadores tão distantes, o adversário pode recolher a sobra antes de qualquer um chegar pra disputar.",
        "Agora olha a alternativa. Um volante se aproxima, o lateral abre e o zagueiro ganha duas saídas curtas. Esse triângulo ajuda a escapar da pressão. Se o marcador fechar um lado, dá pra inverter o jogo pelo outro.",
        $"Tem um risco também. Se os dois laterais sobem juntos e o time perde a bola, quem protege o meio? Eu deixaria um volante por trás da jogada.",
        $"Essa é uma possibilidade tática. Vamos ver o que {Coach} vai escolher. E você, começaria ajustando a saída de bola ou a marcação do {Team}?"
    ];
}
