using NUnit.Framework;
using Quartz;
using Spring.Context.Support;
using Spring.Scheduling.Quartz;

// The samples of docs/_content/docs/4.x/integration/quartz3.md. Spring.Documentation.Tests can't have them: it uses Quartz 4.
namespace Shop.Scheduling;

public class Exporter
{
    public TaskCompletionSource<bool> Uploaded { get; } = new();

    public Task Upload(CancellationToken cancellationToken)
    {
        Uploaded.TrySetResult(cancellationToken.CanBeCanceled);
        return Task.CompletedTask;
    }
}

#region quartz3-job
public class UploadJob : QuartzJobObject
{
    // Set from the job data before each run.
    public Exporter Exporter { get; set; }

    protected override async Task ExecuteInternal(IJobExecutionContext context)
        => await Exporter.Upload(context.CancellationToken);
}
#endregion

[TestFixture]
public class DocumentationSampleTests
{
    [Test]
    public void TheJobRunsWithItsDataAndACancellationToken()
    {
        using var context = new XmlApplicationContext("documentationSamples.xml");

        var uploaded = context.GetObject<Exporter>().Uploaded.Task;

        Assert.That(uploaded.Wait(TimeSpan.FromSeconds(30)), Is.True, "The job did not run.");
        Assert.That(uploaded.Result, Is.True, "The job got a token that nobody can cancel.");
    }
}
