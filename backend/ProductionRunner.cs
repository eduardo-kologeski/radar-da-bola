using Hangfire;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

public record WorkerState(string Id,string State,int Progress=0,double Seconds=0,int Frames=0,bool Narrated=false,bool Licensed=false);

public sealed class ProductionRunner(RadarDb db, IFootballData football, Planner planner,
    IHttpClientFactory factory, IWebHostEnvironment env, IBackgroundJobClient queue, ILogger<ProductionRunner> logger)
{
    private static readonly JsonSerializerOptions Json=JsonSerializerOptions.Web;
    private static readonly Phase[] Pending=[Phase.Created,Phase.Verifying,Phase.Planning,Phase.Narrating,
        Phase.Rendering,Phase.Validating];

    // Reconcile committed jobs even if the app exited before scheduling the next invocation.
    public async Task Sweep(CancellationToken ct)
    {
        var now=DateTimeOffset.UtcNow;
        var ids=await db.Productions.AsNoTracking().Where(p=>Pending.Contains(p.Phase) && p.NextRun<=now)
            .OrderBy(p=>p.NextRun).Select(p=>p.Id).Take(50).ToListAsync(ct);
        foreach(var id in ids) queue.Enqueue<ProductionRunner>(r=>r.Run(id,CancellationToken.None));
    }

    [AutomaticRetry(Attempts=0)]
    [DisableConcurrentExecution(240)]
    public async Task Run(long id,CancellationToken ct)
    {
        var job=await db.Productions.FindAsync([id],ct);
        if(job==null || job.Finished) return;
        // The delayed queue uses whole seconds, while PostgreSQL preserves fractions.
        var remaining=job.NextRun-DateTimeOffset.UtcNow;
        if(remaining>TimeSpan.FromSeconds(1)) return;
        if(remaining>TimeSpan.Zero) await Task.Delay(remaining,ct);
        try
        {
            await Advance(job,ct);
        }
        catch(OperationCanceledException) when(ct.IsCancellationRequested) { throw; }
        catch(ModelBusyException) { Wait(job,10); }
        catch(Exception ex)
        {
            logger.LogWarning("Produção {Job} falhou em {Step} ({Kind})",id,job.Phase,ex.GetType().Name);
            job.ErrorOrRetry(ex switch {
                OperationCanceledException => "Tempo de processamento esgotado.",
                HttpRequestException => "Serviço local ou fonte indisponível.",
                JsonException => "Resposta incompatível com o contrato.",
                _ => "Etapa interrompida. Confira os serviços e os modelos."
            });
        }
        try { await db.SaveChangesAsync(ct); }
        catch(DbUpdateConcurrencyException) { return; }
        if(!job.Finished)
            queue.Schedule<ProductionRunner>(r=>r.Run(id,CancellationToken.None),job.NextRun);
    }

    private static void Wait(Production job,int seconds=5)
    {
        job.Updated=DateTimeOffset.UtcNow;
        job.NextRun=job.Updated.AddSeconds(seconds);
    }

    private async Task<Report?> Verify(Production job,CancellationToken ct)
    {
        var report=await ScoreReview.Evaluate(job.ArticleId,db,football,ct);
        if(report!=null) job.ReviewJson=JsonSerializer.Serialize(report,Json);
        if(report?.Confirmed==true) return report;
        if(report?.Reason is "Consulta esportiva expirou" or "Evidência indisponível ou inválida")
            throw new HttpRequestException();
        Reject(job,report?.Reason ?? "Fonte inativa ou notícia indisponível.");
        return null;
    }

    private static void Reject(Production job,string reason)
    {
        job.QualityJson=JsonSerializer.Serialize(QualityResult.Block(reason),Json);
        job.Move(Phase.Rejected,job.Progress,reason);
    }

    private async Task<WorkerState?> Send(Production job,string service,string? key,object? payload,CancellationToken ct)
    {
        using var client=factory.CreateClient("worker");
        using var message=new HttpRequestMessage(key is null ? HttpMethod.Post : HttpMethod.Get,
            "/v1/"+service+(key==null?"":"/"+key));
        if(payload!=null) message.Content=new StringContent(JsonSerializer.Serialize(payload,Json),Encoding.UTF8,"application/json");
        using var response=await client.SendAsync(message,ct);
        if(response.StatusCode==HttpStatusCode.TooManyRequests) { Wait(job,10); return null; }
        if(response.StatusCode==HttpStatusCode.Conflict && service=="films")
        {
            job.VoiceId=null;
            job.FilmId=null;
            job.Move(Phase.Narrating,30);
            return null;
        }
        if(response.StatusCode==HttpStatusCode.NotFound && key!=null)
        {
            if(service=="voice") job.VoiceId=null;
            else job.FilmId=null;
            if(job.Phase==Phase.Validating) job.Move(Phase.Rendering,60);
            job.ErrorOrRetry("Artefato ausente. Recriando a etapa.");
            return null;
        }
        if(response.StatusCode is HttpStatusCode.UnprocessableEntity or HttpStatusCode.BadRequest)
        {
            Reject(job,"Parâmetros, créditos ou duração incompatíveis com o catálogo.");
            return null;
        }
        response.EnsureSuccessStatusCode();
        var state=await response.Content.ReadFromJsonAsync<WorkerState>(ct) ?? throw new JsonException();
        if(!Regex.IsMatch(state.Id??"",@"\A[a-f0-9]{64}\z") || key!=null && state.Id!=key ||
            state.State is not ("ready" or "running" or "failed" or "rejected")) throw new JsonException();
        if(state.State=="rejected")
        {
            Reject(job,"Manifesto, referências ou créditos inválidos.");
            return null;
        }
        if(state.State=="failed")
        {
            if(service=="voice") job.VoiceId=null;
            else job.FilmId=null;
            job.ErrorOrRetry("Falha no worker. Confira os modelos ou o espaço em disco.");
            return null;
        }
        return state;
    }

    internal async Task Advance(Production job,CancellationToken ct)
    {
        switch(job.Phase)
        {
            case Phase.Created:
                job.Move(Phase.Verifying,5);
                break;
            case Phase.Verifying:
                if(await Verify(job,ct)!=null) job.Move(Phase.Planning,15);
                break;
            case Phase.Planning:
                var report=JsonSerializer.Deserialize<Report>(job.ReviewJson!,Json) ?? throw new JsonException();
                job.PlanJson=JsonSerializer.Serialize(await planner.Generate(report,ct),Json);
                job.Move(Phase.Narrating,30);
                break;
            case Phase.Narrating:
            case Phase.Rendering:
                var audio=job.Phase==Phase.Narrating;
                var key=audio ? job.VoiceId : job.FilmId;
                object? payload=null;
                if(key==null)
                {
                    var current=await Verify(job,ct);
                    if(current==null) return;
                    var voice=new VoiceRequest(job.Plan().Scenes,.85,240,null);
                    var catalog=Planner.Catalog(await File.ReadAllTextAsync(Path.Combine(env.ContentRootPath,"catalog.json"),ct));
                    if(!Narration.Valid(current,voice,catalog))
                    {
                        Reject(job,"Dados ou catálogo alterados. Refaça a apuração.");
                        return;
                    }
                    payload=audio ? Narration.Payload(voice) :
                        Films.Payload(new FilmRequest(voice,job.VoiceId!,"beethoven-9",true),current,catalog);
                }
                var worker=await Send(job,audio?"voice":"films",key,payload,ct);
                if(worker==null) return;
                job.Error=null;
                if(audio) job.VoiceId=worker.Id;
                else job.FilmId=worker.Id;
                if(worker.State=="ready")
                    job.Move(audio?Phase.Rendering:Phase.Validating,audio?60:96);
                else
                {
                    job.Progress=audio?35:60+Math.Clamp(worker.Progress,0,100)*35/100;
                    Wait(job);
                }
                break;
            case Phase.Validating:
                var final=await Send(job,"films",job.FilmId,null,ct);
                if(final==null) return;
                var verified=await Verify(job,ct);
                if(verified==null) return;
                var plan=job.Plan();
                var ids=verified.Sources.Where(s=>s.Status=="corrobora").Select(s=>s.ArticleId).ToArray();
                var articles=await db.Articles.AsNoTracking().Where(a=>ids.Contains(a.Id)).ToArrayAsync(ct);
                var quality=QualityResult.Assess(plan,verified,final,articles);
                job.QualityJson=JsonSerializer.Serialize(quality,Json);
                if(!quality.Approved) job.Move(Phase.Rejected,96,quality.Reasons[0]);
                else job.Move(Phase.Ready,100);
                break;
        }
    }
}
