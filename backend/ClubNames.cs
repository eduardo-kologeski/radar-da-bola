public static class ClubNames
{
    public static string Display(string raw)
    {
        var name=raw.Trim();
        var known=name.ToUpperInvariant() switch {
            "CA MINEIRO"=>"Atlético Mineiro", "CA PARANAENSE"=>"Athletico Paranaense",
            "SC RECIFE"=>"Sport Recife", "SC CORINTHIANS PAULISTA"=>"Corinthians",
            "RB BRAGANTINO"=>"Red Bull Bragantino", "CLUBE DO REMO"=>"Remo",
            _=>null
        };
        if(known!=null) return known;
        var parts=name.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        static bool Tag(string s) => s.Replace(".","").ToUpperInvariant() is
            "FC" or "EC" or "SC" or "SE" or "CR" or "FR" or "FBPA" or "FBC" or "AF";
        while(parts.Length>1 && Tag(parts[0])) parts=parts[1..];
        while(parts.Length>1 && Tag(parts[^1])) parts=parts[..^1];
        return string.Join(' ',parts);
    }

    public static string Article(string name) => name is "Chapecoense" or "Portuguesa" ? "a" : "o";

    public static MatchScore Display(MatchScore m) => m with {Home=Display(m.Home),Away=Display(m.Away)};
}
