public class ProductionTests
{
    [Fact]
    public void FailureKeepsPreviousArtifacts()
    {
        var job=new Production {Phase=Phase.Narrating,PlanJson="{}",VoiceId="previous"};
        job.Move(Phase.Rendering,60);
        for(var i=0;i<2;i++)
        {
            job.ErrorOrRetry("falha de conexão");
            Assert.False(job.Finished);
            Assert.True(job.NextRun>job.Updated);
        }
        job.ErrorOrRetry("falha de conexão");
        Assert.Equal(Phase.Failed,job.Phase);
        Assert.True(job.Resume());
        Assert.Equal(Phase.Rendering,job.Phase);
        Assert.Equal("previous",job.VoiceId);
        Assert.Equal("{}",job.PlanJson);
        Assert.Equal(0,job.Failures);
        Assert.False(job.Resume());
    }

    [Fact]
    public void RejectedPlanMustBeReverified()
    {
        var job=new Production {PlanJson="{}",VoiceId="previous",FilmId="obsolete"};
        job.Move(Phase.Rejected,96,"contradição");
        Assert.True(job.Resume());
        Assert.Equal(Phase.Verifying,job.Phase);
        Assert.Null(job.PlanJson);
        Assert.Null(job.FilmId);
        Assert.Null(job.VoiceId);
    }

    [Fact]
    public void CompletedJobsCannotRestart()
    {
        var job=new Production {Phase=Phase.Validating};
        job.Move(Phase.Ready,100);
        Assert.True(job.Finished);
        Assert.False(job.Resume());
        Assert.Throws<InvalidOperationException>(()=>job.Move(Phase.Rendering,60));
        Assert.Throws<InvalidOperationException>(()=>new Production().Move(Phase.Ready,100));
    }
}
