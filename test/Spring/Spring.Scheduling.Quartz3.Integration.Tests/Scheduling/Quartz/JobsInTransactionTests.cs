using System.Data;
using NUnit.Framework;
using Quartz;
using Spring.Data.Common;
using Spring.Data.Core;
using Spring.IntegrationTests;
using Spring.Transaction;
using Spring.Transaction.Support;
using AdoTemplate = Spring.Data.Generic.AdoTemplate;
using IDbProvider = Spring.Data.Common.IDbProvider;

namespace Spring.Scheduling.Quartz.Integration.Tests;

/// <summary>
/// Jobs that are scheduled in a transaction of Spring.NET are stored with it, in the SQL Server.
/// </summary>
[TestFixture]
public class JobsInTransactionTests
{
    private IDbProvider _dbProvider;
    private AdoTemplate _ado;
    private SchedulerFactoryObject _factory;
    private string _schedulerName;

    [SetUp]
    public void SetUp()
    {
#if NETFRAMEWORK
        _dbProvider = DbProviderFactory.GetDbProvider("SqlServer-2.0");
#else
        _dbProvider = DbProviderFactory.GetDbProvider("SqlServer");
#endif
        _dbProvider.ConnectionString = SqlServerTestEnvironment.GetConnectionString("quartz");
        _ado = new AdoTemplate(_dbProvider);
        _schedulerName = "tx-" + Guid.NewGuid().ToString("N");
    }

    [TearDown]
    public void TearDown()
    {
        _factory?.Dispose();
    }

    [Test]
    public void ACommitStoresTheJob([Values] Manager manager)
    {
        IScheduler scheduler = Scheduler();

        new TransactionTemplate(TransactionManager(manager)).Execute(_ =>
        {
            Schedule(scheduler, "first");
            Schedule(scheduler, "second");
            return null;
        });

        Assert.That(StoredJobs(), Is.EqualTo(2));
    }

    [Test]
    public void ARollbackRemovesTheJobAndTheOtherChanges([Values] Manager manager)
    {
        IScheduler scheduler = Scheduler();

        Assert.That(() => new TransactionTemplate(TransactionManager(manager)).Execute(_ =>
        {
            InsertCalendar();
            Schedule(scheduler, "first");
            Assert.That(StoredJobs(), Is.EqualTo(1), "AdoTemplate still works, in the same transaction");
            throw new InvalidOperationException("roll back");
        }), Throws.InvalidOperationException);

        Assert.That(StoredJobs(), Is.Zero);
        Assert.That(Calendars(), Is.Zero);
    }

    [Test]
    public void AnErrorOfTheSchedulerLeavesTheTransactionUsable([Values] Manager manager)
    {
        IScheduler scheduler = Scheduler();

        new TransactionTemplate(TransactionManager(manager)).Execute(_ =>
        {
            Schedule(scheduler, "first");
            Assert.That(() => Schedule(scheduler, "first"), Throws.InstanceOf<JobPersistenceException>().With.Message.Contains("already exists"));
            InsertCalendar();
            return null;
        });

        Assert.That(StoredJobs(), Is.EqualTo(1));
        Assert.That(Calendars(), Is.EqualTo(1));
    }

    [Test]
    public void WithoutATransactionTheJobIsStored()
    {
        Schedule(Scheduler(), "first");

        Assert.That(StoredJobs(), Is.EqualTo(1));
    }

    [Test]
    public void TheFactoryRegistersItsTriggersInATransaction([Values] Manager manager)
    {
        Scheduler(factory =>
        {
            factory.TransactionManager = TransactionManager(manager);
            factory.JobDetails = [Job("first"), Job("second")];
            factory.Triggers = [Trigger("first"), Trigger("second")];
        });

        Assert.That(StoredJobs(), Is.EqualTo(2));
        Assert.That(TransactionSynchronizationManager.HasResource(_dbProvider), Is.False);
        Assert.That(TransactionSynchronizationManager.SynchronizationActive, Is.False);
    }

    [Test]
    public void ARegistrationThatFailsIsRolledBack([Values] Manager manager)
    {
        Assert.That(() => Scheduler(factory =>
        {
            factory.TransactionManager = TransactionManager(manager);
            factory.JobDetails = [Job("first")];
            factory.Triggers = [Trigger("first"), Trigger("missing")];
        }), Throws.InstanceOf<SchedulerException>());

        Assert.That(StoredJobs(), Is.Zero);
        Assert.That(TransactionSynchronizationManager.HasResource(_dbProvider), Is.False);
        Assert.That(TransactionSynchronizationManager.SynchronizationActive, Is.False);
    }

    public enum Manager
    {
        Ado,
        TxScope,
        TxScopeWithOneConnection
    }

    private IPlatformTransactionManager TransactionManager(Manager manager) => manager switch
    {
        Manager.Ado => new AdoPlatformTransactionManager(_dbProvider),
        Manager.TxScope => new TxScopeTransactionManager(),
        _ => new TxScopeTransactionManager { TransactionSynchronization = TransactionSynchronizationState.Always }
    };

    private IScheduler Scheduler(Action<SchedulerFactoryObject> configure = null)
    {
        _factory = new SchedulerFactoryObject
        {
            SchedulerName = _schedulerName,
            AutoStartup = false,
            DbProvider = _dbProvider,
            QuartzProperties = new Dictionary<string, string>
            {
                ["quartz.serializer.type"] = "binary",
                ["quartz.jobStore.driverDelegateType"] = "Quartz.Impl.AdoJobStore.SqlServerDelegate, Quartz"
            }
        };
        configure?.Invoke(_factory);
        _factory.AfterPropertiesSet();
        return (IScheduler) _factory.GetObject();
    }

    private static IJobDetail Job(string name) => JobBuilder.Create<TestJob>().WithIdentity(name).StoreDurably().Build();

    private static ITrigger Trigger(string job) => TriggerBuilder.Create()
        .WithIdentity(job).ForJob(job).StartAt(DateTimeOffset.UtcNow.AddDays(1)).Build();

    private static void Schedule(IScheduler scheduler, string name) =>
        scheduler.ScheduleJob(Job(name), Trigger(name)).GetAwaiter().GetResult();

    private void InsertCalendar() => _ado.ExecuteNonQuery(CommandType.Text,
        "insert into QRTZ_CALENDARS(SCHED_NAME, CALENDAR_NAME, CALENDAR) values ('" + _schedulerName + "', 'c', 0x00)");

    private int StoredJobs() => Count("QRTZ_JOB_DETAILS");

    private int Calendars() => Count("QRTZ_CALENDARS");

    private int Count(string table) => (int) _ado.ExecuteScalar(CommandType.Text,
        "select count(*) from " + table + " where SCHED_NAME = '" + _schedulerName + "'");
}
