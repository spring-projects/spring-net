using System.Collections;
using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using Quartz;
using Spring.Context;
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Core.IO;
using Spring.Objects.Factory.Xml;
using Spring.Scheduling.Quartz;

namespace Shop.Jobs
{
    #region scheduling-service
    public class Exporter
    {
        public void Export() => Console.WriteLine("Orders exported");

        public Task Upload(CancellationToken cancellationToken)
        {
            Console.WriteLine("Orders uploaded");
            return Task.CompletedTask;
        }
    }
    #endregion

    #region scheduling-configuration
    [Configuration]
    public class JobConfiguration
    {
        [ObjectDef]
        public virtual Exporter Exporter() => new();

        // What to call.
        [ObjectDef]
        public virtual IJobDetail ExportJob()
        {
            var job = new MethodInvokingJobDetailFactoryObject
            {
                Name = "export",
                TargetObject = Exporter(),
                TargetMethod = "Export"
            };
            job.AfterPropertiesSet();
            return (IJobDetail) job.GetObject();
        }

        // When: each day at 6:00.
        [ObjectDef]
        public virtual ITrigger ExportTrigger() => new CronTriggerObject
        {
            CronExpressionString = "0 0 6 * * ?",
            JobDetail = ExportJob()
        };

        [ObjectDef]
        public virtual SchedulerFactoryObject Scheduler() => new()
        {
            Triggers = [ExportTrigger()]
        };
    }
    #endregion

    #region scheduling-job
    public class UploadJob : QuartzJobObject
    {
        // Set from the job data before each run.
        public Exporter Exporter { get; set; }

        protected override async ValueTask ExecuteInternal(
            IJobExecutionContext context, CancellationToken cancellationToken)
            => await Exporter.Upload(cancellationToken);
    }
    #endregion

    [Configuration]
    public class UploadConfiguration
    {
        [ObjectDef]
        public virtual Exporter Exporter() => new();

        #region scheduling-job-configuration
        [ObjectDef]
        public virtual IJobDetail UploadJob() => new JobDetailObject
        {
            JobType = typeof(UploadJob),
            JobDataAsMap = new Hashtable { ["Exporter"] = Exporter() }
        };

        // Every ten minutes, from the start of the application.
        [ObjectDef]
        public virtual ITrigger UploadTrigger() => new SimpleTriggerObject
        {
            RepeatInterval = TimeSpan.FromMinutes(10),
            JobDetail = UploadJob()
        };
        #endregion

        [ObjectDef]
        public virtual SchedulerFactoryObject Scheduler() => new() { Triggers = [UploadTrigger()] };
    }
}

namespace Shop.Tests
{
    using Shop.Jobs;

    // Each test has a scheduler of its own.
    public class JobTests
    {
        private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(30);

        [Test]
        public void Code()
        {
            var output = ConsoleOutput.Of(() =>
            {
                using var context = Start(typeof(JobConfiguration));
                RunNow(context.GetObject<IScheduler>(), "export");
            });

            Assert.That(output, Is.EqualTo(new[] { "Orders exported" }));
        }

        [Test]
        public void Xml()
        {
            var output = ConsoleOutput.Of(() =>
            {
                using var context = new XmlApplicationContext("file://Integration/jobs.xml");
                var scheduler = context.GetObject<IScheduler>("scheduler");
                Assert.That(NextRun(scheduler, "exportTrigger").LocalDateTime.TimeOfDay, Is.EqualTo(TimeSpan.FromHours(6)));
                RunNow(scheduler, "export");
            });

            // The other scheduler runs its job at the start.
            Assert.That(output.Distinct(), Is.EquivalentTo(new[] { "Orders exported", "Orders uploaded" }));
        }

        [Test]
        public void JobClass()
        {
            var output = ConsoleOutput.Of(() =>
            {
                using var context = Start(typeof(UploadConfiguration));
                RunNow(context.GetObject<IScheduler>(), "UploadJob");
            });

            Assert.That(output.Distinct(), Is.EqualTo(new[] { "Orders uploaded" }));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Overlap(bool concurrent)
        {
            var work = new Work { Duration = TimeSpan.FromMilliseconds(300) };
            using var scheduler = Run(Method(work, "Block", concurrent), TimeSpan.FromMilliseconds(50));

            Assert.That(SpinWait.SpinUntil(() => work.Runs >= 3, s_patience), Is.True);
            Assert.That(work.MostAtOnce, concurrent ? Is.GreaterThan(1) : Is.EqualTo(1));
        }

        [Test]
        public void NoOverlapOfAJobClass()
        {
            var work = OneAtATime.Work = new Work { Duration = TimeSpan.FromMilliseconds(300) };
            var detail = new JobDetailObject { JobType = typeof(OneAtATime), Name = "one" };
            detail.AfterPropertiesSet();
            using var scheduler = Run(detail, TimeSpan.FromMilliseconds(50));

            Assert.That(SpinWait.SpinUntil(() => work.Runs >= 3, s_patience), Is.True);
            Assert.That(work.MostAtOnce, Is.EqualTo(1));
        }

        [TestCase("0 0 6 * * ?", "2026-01-03 06:00")]
        [TestCase("0 0/15 * * * ?", "2026-01-02 19:15")]
        [TestCase("0 30 18 ? * MON-FRI", "2026-01-05 18:30")]
        [TestCase("0 0 0 1 * ?", "2026-02-01 00:00")]
        public void CronExpressions(string expression, string next)
        {
            var friday = new DateTimeOffset(2026, 1, 2, 19, 5, 0, TimeSpan.Zero);
            var cron = new CronExpression(expression, TimeZoneInfo.Utc);

            Assert.That(cron.GetNextValidTimeAfter(friday).Value.ToString("yyyy-MM-dd HH:mm"), Is.EqualTo(next));
        }

        [Test]
        public void AsyncMethodsAreNotWaitedFor()
        {
            var work = new Work { Duration = TimeSpan.FromMilliseconds(300) };
            using var scheduler = Run(Method(work, "WaitAsync", concurrent: false), TimeSpan.FromMilliseconds(50));

            Assert.That(SpinWait.SpinUntil(() => work.Runs >= 3, s_patience), Is.True);
            Assert.That(work.MostAtOnce, Is.GreaterThan(1));
        }

        [Test]
        public void AFailureDoesNotEndTheSchedule()
        {
            var work = new Work { Fail = true };
            using var scheduler = Run(Method(work, "Block", concurrent: true), TimeSpan.FromMilliseconds(50));

            Assert.That(SpinWait.SpinUntil(() => work.Runs >= 3, s_patience), Is.True);
        }

        // Without the setting a job that ends soon can still end in time.
        [TestCase(true, 300)]
        [TestCase(false, 3000)]
        public void Shutdown(bool wait, int milliseconds)
        {
            LongJob.Reset(TimeSpan.FromMilliseconds(milliseconds));
            var detail = new JobDetailObject { JobType = typeof(LongJob), Name = "long" };
            detail.AfterPropertiesSet();
            var scheduler = Run(detail, TimeSpan.FromHours(1), wait);
            Assert.That(LongJob.Started.Wait(s_patience), Is.True);

            scheduler.Dispose();

            Assert.That(LongJob.Ended.IsSet, Is.EqualTo(wait));
            Assert.That(LongJob.Cancelled, Is.False);
        }

        // In a configuration class, the order is right without more.
        [TestCase("", "disposed, ended")]
        [TestCase("depends-on='exporter'", "ended, disposed")]
        public void ShutdownInXml(string dependsOn, string order)
        {
            SlowExporter.Reset();
            var context = new GenericApplicationContext();
            new XmlObjectDefinitionReader(context).LoadObjectDefinitions(new StringResource($"""
                <objects xmlns="http://www.springframework.net">
                  <object id="exporter" type="Shop.Tests.JobTests+SlowExporter, Shop" />
                  <object id="exportTrigger" type="Spring.Scheduling.Quartz.SimpleTriggerObject, Spring.Scheduling.Quartz4">
                    <property name="RepeatInterval" value="1h" />
                    <property name="JobDetail">
                      <object id="export" type="Spring.Scheduling.Quartz.MethodInvokingJobDetailFactoryObject, Spring.Scheduling.Quartz4">
                        <property name="TargetObject" ref="exporter" />
                        <property name="TargetMethod" value="Export" />
                      </object>
                    </property>
                  </object>
                  <object id="scheduler" type="Spring.Scheduling.Quartz.SchedulerFactoryObject, Spring.Scheduling.Quartz4" {dependsOn}>
                    <property name="SchedulerName" value="{Guid.NewGuid()}" />
                    <property name="WaitForJobsToCompleteOnShutdown" value="true" />
                    <property name="Triggers" ref="exportTrigger" />
                  </object>
                </objects>
                """));
            context.Refresh();
            Assert.That(SlowExporter.Started.Wait(s_patience), Is.True);

            context.Dispose();

            Assert.That(string.Join(", ", SlowExporter.Events), Is.EqualTo(order));
        }

        [Test]
        public void AMissingKeyOfTheJobData() =>
            Assert.That(() => new JobDataMap()["missing"], Throws.TypeOf<KeyNotFoundException>());

        [Test]
        public void AJobClassNeedsAConstructorWithoutParameters()
        {
            NeedsExporter.Created = false;
            var errors = new RecordingLoggerProvider();
            var original = Spring.LogManager.LoggerFactory;
            Spring.LogManager.LoggerFactory = LoggerFactory.Create(logging => logging.AddProvider(errors));
            try
            {
                var detail = new JobDetailObject { JobType = typeof(NeedsExporter), Name = "constructor" };
                detail.AfterPropertiesSet();
                using var scheduler = Run(detail, TimeSpan.FromHours(1));

                Assert.That(SpinWait.SpinUntil(() => HasError(errors), s_patience), Is.True);
                Assert.That(NeedsExporter.Created, Is.False);
            }
            finally
            {
                Spring.LogManager.LoggerFactory = original;
            }
        }

        private static bool HasError(RecordingLoggerProvider provider)
        {
            try
            {
                return provider.Entries.Any(x => x.Level >= LogLevel.Error);
            }
            catch (InvalidOperationException)
            {
                return false; // written to at the same time
            }
        }

        private static CodeConfigApplicationContext Start(Type configuration)
        {
            var context = new CodeConfigApplicationContext();
            context.ScanWithTypeFilter(type => type == configuration);
            context.Refresh();
            return context;
        }

        private static DateTimeOffset NextRun(IScheduler scheduler, string trigger) =>
            scheduler.GetTrigger(new TriggerKey(trigger)).AsTask().GetAwaiter().GetResult().NextFireTimeUtc.Value;

        // Runs the job outside its schedule, and waits for its end.
        private static void RunNow(IScheduler scheduler, string job)
        {
            var listener = new EndOfJob();
            scheduler.ListenerManager.AddJobListener(listener);
            scheduler.TriggerJob(new JobKey(job)).AsTask().GetAwaiter().GetResult();
            Assert.That(listener.Ended.Wait(s_patience), Is.True);
        }

        private static IJobDetail Method(object target, string method, bool concurrent)
        {
            var factory = new MethodInvokingJobDetailFactoryObject { Name = method, TargetObject = target, TargetMethod = method, Concurrent = concurrent };
            factory.AfterPropertiesSet();
            return (IJobDetail) factory.GetObject();
        }

        private static SchedulerFactoryObject Run(IJobDetail job, TimeSpan interval, bool wait = false)
        {
            var trigger = new SimpleTriggerObject { Key = new TriggerKey("trigger"), JobDetail = job, RepeatInterval = interval };
            trigger.AfterPropertiesSet();
            var factory = new SchedulerFactoryObject { SchedulerName = Guid.NewGuid().ToString(), Triggers = [trigger], WaitForJobsToCompleteOnShutdown = wait };
            factory.AfterPropertiesSet();
            factory.Start().GetAwaiter().GetResult();
            return factory;
        }

        private class EndOfJob : IJobListener
        {
            public ManualResetEventSlim Ended { get; } = new();
            public string Name => "end";
            public ValueTask JobToBeExecuted(IJobExecutionContext context, CancellationToken cancellationToken = default) => default;
            public ValueTask JobExecutionVetoed(IJobExecutionContext context, CancellationToken cancellationToken = default) => default;

            public ValueTask JobWasExecuted(IJobExecutionContext context, JobExecutionException jobException, CancellationToken cancellationToken = default)
            {
                Ended.Set();
                return default;
            }
        }

        public class Work
        {
            private readonly object _lock = new();
            private int _now;

            public TimeSpan Duration { get; set; }
            public bool Fail { get; set; }
            public int Runs { get; private set; }
            public int MostAtOnce { get; private set; }

            public void Block()
            {
                Begin();
                Thread.Sleep(Duration);
                End();
            }

            public async Task WaitAsync()
            {
                Begin();
                await Task.Delay(Duration);
                End();
            }

            private void Begin()
            {
                lock (_lock)
                {
                    Runs++;
                    _now++;
                    MostAtOnce = Math.Max(MostAtOnce, _now);
                }

                if (Fail)
                {
                    throw new InvalidOperationException("no");
                }
            }

            private void End()
            {
                lock (_lock)
                {
                    _now--;
                }
            }
        }

        [DisallowConcurrentExecution]
        public class OneAtATime : IJob
        {
            public static Work Work { get; set; }

            public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default) => await Work.WaitAsync();
        }

        public class LongJob : IJob
        {
            public static ManualResetEventSlim Started { get; private set; }
            public static ManualResetEventSlim Ended { get; private set; }
            public static bool Cancelled { get; private set; }

            private static TimeSpan s_duration;

            public static void Reset(TimeSpan duration)
            {
                s_duration = duration;
                Started = new();
                Ended = new();
                Cancelled = false;
            }

            public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default)
            {
                Started.Set();
                try
                {
                    await Task.Delay(s_duration, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    Cancelled = true;
                }

                Ended.Set();
            }
        }

        public sealed class SlowExporter : IDisposable
        {
            public static ManualResetEventSlim Started { get; private set; }
            public static ConcurrentQueue<string> Events { get; private set; }

            public static void Reset()
            {
                Started = new();
                Events = new();
            }

            public void Export()
            {
                Started.Set();
                Thread.Sleep(500);
                Events.Enqueue("ended");
            }

            public void Dispose() => Events.Enqueue("disposed");
        }

        public class NeedsExporter : IJob
        {
            public static bool Created { get; set; }

            public NeedsExporter(Exporter exporter) => Created = exporter != null;

            public ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default) => default;
        }
    }
}
