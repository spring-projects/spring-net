using NUnit.Framework;
using Quartz;
using Spring.Context;
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Scheduling.Quartz;

namespace Shop.Scheduling
{
    public class Exporter
    {
        public ManualResetEventSlim Exported { get; } = new();

        public void Export() => Exported.Set();
    }

    public static class Reports
    {
        public static readonly TaskCompletionSource<string> Published = new();

        public static ValueTask Publish(string title, CancellationToken cancellationToken)
        {
            Published.TrySetResult(title);
            return default;
        }
    }

    #region quartz4-job
    public class ReportJob : QuartzJobObject
    {
        // Set from the data of the job.
        public string Title { get; set; }

        protected override ValueTask ExecuteInternal(IJobExecutionContext context, CancellationToken cancellationToken) =>
            Reports.Publish(Title, cancellationToken);
    }
    #endregion

    [Configuration]
    public class SchedulingConfiguration
    {
        [ObjectDef]
        public virtual Exporter Exporter() => new();

        [ObjectDef]
        public virtual IJobDetail ExportJob()
        {
            // Returns the product: another [ObjectDef] method cannot call one that returns a factory object.
            var factory = new MethodInvokingJobDetailFactoryObject { Name = "export", TargetObject = Exporter(), TargetMethod = "Export" };
            factory.AfterPropertiesSet();
            return (IJobDetail) factory.GetObject();
        }

        [ObjectDef]
        public virtual ITrigger ExportTrigger() => new SimpleTriggerObject
        {
            JobDetail = ExportJob(),
            RepeatInterval = TimeSpan.FromMilliseconds(200),
            RepeatCount = 5
        };

        [ObjectDef]
        public virtual SchedulerFactoryObject Scheduler() => new() { SchedulerName = "code", Triggers = [ExportTrigger()] };
    }
}

namespace Shop.Tests
{
    using Shop.Scheduling;

    public class SchedulingTests
    {
        private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(30);

        [Test]
        public void Code()
        {
            using var context = new CodeConfigApplicationContext();
            context.ScanWithTypeFilter(type => type == typeof(SchedulingConfiguration));
            context.Refresh(); // starts the scheduler

            Assert.That(context.GetObject<Exporter>().Exported.Wait(s_patience), Is.True);
        }

        [Test]
        public async Task Xml()
        {
            using var context = new XmlApplicationContext("file://Integration/scheduling.xml");

            Assert.That(context.GetObject<Exporter>().Exported.Wait(s_patience), Is.True);
            Assert.That(await Reports.Published.Task.WaitAsync(s_patience), Is.EqualTo("Sales"));
        }
    }
}
