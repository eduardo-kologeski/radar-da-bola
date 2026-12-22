using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

public static class Publication
{
    public static async Task<IResult> Export(long id,string platform,RadarDb db,IHttpClientFactory clients,CancellationToken ct)
    {
        if(platform is not ("reels" or "shorts" or "tiktok")) return Results.BadRequest();
        var job=await db.Productions.FindAsync([id],ct);
        if(job==null) return Results.NotFound();
        if(job.Phase!=Phase.Ready || job.QualityJson==null || job.PlanJson==null ||
           JsonSerializer.Deserialize<QualityResult>(job.QualityJson,JsonSerializerOptions.Web)?.Approved!=true ||
           !Regex.IsMatch(job.FilmId??"",@"\A[a-f0-9]{64}\z")) return Results.Conflict();
        var plan=job.Plan();
        if(plan.PromptVersion!=Planner.Version || !plan.Review.Confirmed || (plan.Review.Fact==null && plan.Review.Appointment==null) || string.IsNullOrWhiteSpace(plan.Review.Evidence) ||
            plan.Review.Sources.Count(s=>s.Status=="corrobora")<2) return Results.Conflict();
        using var client=clients.CreateClient("worker");
        using var response=await client.GetAsync("/v1/films/"+job.FilmId+"/mp4",HttpCompletionOption.ResponseHeadersRead,ct);
        if(!response.IsSuccessStatusCode || response.Content.Headers.ContentType?.MediaType!="video/mp4")
            return Results.Conflict();
        var file=new FileStream(Path.Combine(Path.GetTempPath(),Path.GetRandomFileName()),FileMode.CreateNew,
            FileAccess.ReadWrite,FileShare.None,65536,FileOptions.DeleteOnClose|FileOptions.Asynchronous);
        try
        {
            await Write(file,await response.Content.ReadAsStreamAsync(ct),plan,platform,ct);
            file.Position=0;
            return Results.File(file,"application/zip",$"radar-{id}-{platform}.zip");
        }
        catch { await file.DisposeAsync(); throw; }
    }

    public static async Task Write(Stream output,Stream video,Storyboard plan,string platform,CancellationToken ct)
    {
        var review=plan.Review;
        var game=review.Fact is {} fact ? ClubNames.Display(fact) : null;
        var score=game==null ? "" : $"{game.Home} {game.HomeGoals} × {game.AwayGoals} {game.Away}";
        var (title,lead,tag)=platform switch {
            "shorts"=>($"{score} | Brasileirão, rodada {game?.Round}","Veja o resultado e o retrospecto das equipes.","#Shorts"),
            "reels"=>($"{score} • A leitura tática","Pelo meio ou pela ponta? Compare as opções no campo.","#Reels"),
            "tiktok"=>($"{score} • Como você marcaria?","Você acompanharia o ponta ou fecharia o meio?","#FutebolNoTikTok"),
            _=>throw new ArgumentException(nameof(platform))
        };
        static string Tag(string name)=>"#"+Regex.Replace(name,@"[^\p{L}\p{N}]","");
        var hashtags=game==null ? "" : $"{Tag(game.Home)} {Tag(game.Away)} #Brasileirão {tag}";
        var description=$"{lead}\n{score}, em {game?.Date:dd/MM/yyyy}. Rodada {game?.Round} do Brasileirão.\n"+
            "Jogadores ilustrados e voz sintética. A simulação tática mostra possibilidades de jogo.";
        if(review.Appointment is {} news)
        {
            title=$"{news.Coach} no {news.Team} • "+(platform=="shorts"?"Análise":platform=="reels"?"Saída de bola":"O que mudar?");
            description=$"Anúncio de {news.Date:dd/MM/yyyy}. Como aproximar os setores? Simulação ilustrativa com voz sintética.";
            hashtags=$"{Tag(news.Team)} #Futebol #Tática {tag}";
        }
        var links=review.Sources.Where(s=>s.Status=="corrobora").Select(s=>s.Url).Append(review.Evidence!).Distinct();
        using var zip=new ZipArchive(output,ZipArchiveMode.Create,true);
        void Text(string name,string value)
        {
            using var writer=new StreamWriter(zip.CreateEntry(name).Open(),new UTF8Encoding(false));
            writer.WriteLine(value);
        }
        Text("publicacao.txt",$"{title}\n\n{description}\n\n{hashtags}");
        Text("referencias.txt",string.Join("\n",links));
        Text("creditos.txt","Radar da Bola • Ilustrações locais e narração Kokoro.\n"+
            "Tema da Alegria, Sinfonia nº 9 de Beethoven, edição Schott de 1826. Síntese local.\n"+
            (game==null ? "Apuração jornalística. " : "Dados esportivos OpenFootball. ")+"Revise fontes, áudio e direitos antes de publicar.");
        Text("roteiro.txt",string.Join("\n\n",plan.Scenes.Select(s=>s.Narration)));
        Text("metadados.json",JsonSerializer.Serialize(new {platform,title,description,hashtags,sources=links,
            review.CheckedAt,plan.PromptVersion},JsonSerializerOptions.Web));
        using var target=zip.CreateEntry("video.mp4",CompressionLevel.NoCompression).Open();
        await video.CopyToAsync(target,ct);
    }
}
