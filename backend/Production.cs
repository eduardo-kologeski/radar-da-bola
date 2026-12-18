using System.Text.Json;
using System.Text.Json.Serialization;

[JsonConverter(typeof(JsonStringEnumConverter<Phase>))]
public enum Phase { Created, Verifying, Planning, Narrating, Rendering, Validating, Ready, Rejected, Failed }

public sealed class Production
{
    public long Id { get; set; }
    public long ArticleId { get; set; }
    public string? AutomaticMatch { get; set; }
    public Phase Phase { get; set; }
    public Phase? ResumeAt { get; set; }
    public DateTimeOffset Created { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset Updated { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset NextRun { get; set; } = DateTimeOffset.UtcNow;
    public int Failures { get; set; }
    public string? Error { get; set; }
    public int Progress { get; set; }
    public string? VoiceId { get; set; }
    public string? FilmId { get; set; }
    public string? PlanJson { get; set; }
    public string? QualityJson { get; set; }
    public string? ReviewJson { get; set; }
    public List<ProductionEvent> Events { get; set; } = [];

    public bool Finished => Phase is Phase.Ready or Phase.Failed or Phase.Rejected;

    public void Move(Phase phase,int progress,string? reason=null)
    {
        var valid=(Phase,phase) switch
        {
            (Phase.Created,Phase.Created or Phase.Verifying) => true,
            (Phase.Verifying,Phase.Planning) => true,
            (Phase.Planning,Phase.Narrating) => true,
            (Phase.Narrating,Phase.Rendering) => true,
            (Phase.Rendering,Phase.Validating or Phase.Narrating) => true,
            (Phase.Validating,Phase.Ready or Phase.Rendering) => true,
            (Phase.Rejected,Phase.Verifying) => true,
            (Phase.Failed,_) => phase==ResumeAt,
            (_,Phase.Rejected or Phase.Failed) => !Finished,
            _ => false
        };
        if(!valid || progress is <0 or >100) throw new InvalidOperationException("Transição de produção inválida.");
        if(phase!=Phase.Failed) ResumeAt=null;
        Phase=phase;
        Progress=progress;
        Updated=DateTimeOffset.UtcNow;
        NextRun=Updated;
        Error=reason;
        Failures=0;
        Events.Add(new ProductionEvent { Phase=phase, At=Updated, Detail=reason });
    }

    public void ErrorOrRetry(string reason)
    {
        if(++Failures>=3)
        {
            ResumeAt=Phase;
            Move(Phase.Failed,Progress,reason);
            return;
        }
        Error=reason;
        Updated=DateTimeOffset.UtcNow;
        NextRun=Updated.AddSeconds(10*Failures);
        Events.Add(new ProductionEvent { Phase=Phase, At=Updated, Detail=reason });
    }

    public bool Resume()
    {
        if(Phase==Phase.Rejected)
        {
            PlanJson=null;
            ReviewJson=null;
            QualityJson=null;
            VoiceId=null;
            FilmId=null;
            Move(Phase.Verifying,5);
            return true;
        }
        if(Phase!=Phase.Failed || ResumeAt==null) return false;
        Move(ResumeAt.Value,Progress);
        return true;
    }

    public Storyboard Plan() => JsonSerializer.Deserialize<Storyboard>(PlanJson!,JsonSerializerOptions.Web)
        ?? throw new JsonException();
}

public sealed class ProductionEvent
{
    public long Id { get; set; }
    public long ProductionId { get; set; }
    public Phase Phase { get; set; }
    public DateTimeOffset At { get; set; }
    public string? Detail { get; set; }
}
