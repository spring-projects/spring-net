using System.Data;
using Microsoft.Extensions.Logging;
using NHibernate;
using NHibernate.Connection;
using NHibernate.Dialect;
using NHibernate.Driver;
using NUnit.Framework;
using Spring.Data.Common;
using Spring.Data.Core;
using Spring.Objects.Factory;
using Spring.Transaction;
using Spring.Transaction.Support;
using AdoTemplate = Spring.Data.Generic.AdoTemplate;
using Environment = NHibernate.Cfg.Environment;
using ILoggerFactory = Microsoft.Extensions.Logging.ILoggerFactory;

namespace Spring.Data.NHibernate;

/// <summary>
/// Which <see cref="IDbProvider"/> a <see cref="HibernateTransactionManager"/> or a
/// <see cref="HibernateTxScopeTransactionManager"/> uses when none is set, against SQLite.
/// </summary>
[TestFixture(typeof(HibernateTransactionManager))]
[TestFixture(typeof(HibernateTxScopeTransactionManager))]
[NonParallelizable] // replaces LogManager.LoggerFactory
public class HibernateTransactionManagerDbProviderTests(Type managerType)
{
    private string _file;
    private IDbProvider _dbProvider;
    private AdoTemplate _ado;
    private ISessionFactory _sessionFactory;
    private readonly List<ISessionFactory> _sessionFactories = [];
    private ILoggerFactory _originalLoggerFactory;
    private RecordingLoggerFactory _log;

    [SetUp]
    public void SetUp()
    {
        _file = Path.GetTempFileName();
        _dbProvider = Provider();
        _ado = new AdoTemplate(_dbProvider);
        _ado.ExecuteNonQuery(CommandType.Text, "create table item(name text)");

        _originalLoggerFactory = LogManager.LoggerFactory;
        _log = new RecordingLoggerFactory();
        LogManager.LoggerFactory = _log;
    }

    [TearDown]
    public void TearDown()
    {
        LogManager.LoggerFactory = _originalLoggerFactory;
        _log.Dispose();
        _sessionFactories.ForEach(factory => factory.Dispose());
        _sessionFactories.Clear();
        File.Delete(_file);
    }

    [Test]
    public void AdoTemplateIsRolledBackWithTheSession()
    {
        var transactions = SessionTransactions();

        Assert.That(() => transactions.Execute(_ =>
        {
            Insert();
            throw new InvalidOperationException("roll back");
        }), Throws.InvalidOperationException);

        Assert.That(Count(), Is.Zero);
    }

    [Test]
    public void AdoTemplateIsCommittedWithTheSession()
    {
        var transactions = SessionTransactions();

        transactions.Execute(_ =>
        {
            Insert();
            Assert.That(Count(), Is.EqualTo(2), "one connection sees both rows before the commit");
            return null;
        });

        Assert.That(Count(), Is.EqualTo(2));
    }

    [Test]
    public void TheProviderOfTheSessionFactoryIsUsed()
    {
        var manager = Manager(SessionFactory(_dbProvider));

        Assert.That(ProviderOf(manager), Is.SameAs(_dbProvider));
        Assert.That(_log.Warnings, Is.Empty);
    }

    [Test]
    public void AProviderThatIsSetWins()
    {
        IDbProvider other = Provider();
        var manager = Manager(SessionFactory(_dbProvider), other);

        Assert.That(ProviderOf(manager), Is.SameAs(other));
    }

    [Test]
    public void ASessionFactoryWithoutAProviderGivesAWarning()
    {
        var manager = Manager(SessionFactory(null));

        Assert.That(ProviderOf(manager), Is.Null);
        Assert.That(_log.Warnings, Has.One.Contains("AdoTemplate").And.Contains("DbProvider"));
    }

    [Test]
    public void AnotherConnectionProviderGivesAWarning()
    {
        // The connections of the session do not come from the provider then.
        var manager = Manager(SessionFactory(_dbProvider, ownConnections: true));

        Assert.That(ProviderOf(manager), Is.Null);
        Assert.That(_log.Warnings, Has.One.Contains("AdoTemplate").And.Contains("DbProvider"));
    }

    [Test]
    public void WithoutAutodetectionThereIsNoWarning()
    {
        var manager = Manager(SessionFactory(_dbProvider), autodetect: false);

        Assert.That(ProviderOf(manager), Is.Null);
        Assert.That(_log.Warnings, Is.Empty);
    }

    [Test]
    public void TheConstructorDoesNotWarnBeforeAProviderCanBeSet([Values] bool autodetect)
    {
        // Detection is switched off, or a provider is set, right after the constructor.
        ConstructedManager(SessionFactory(null), autodetect, autodetect ? Provider() : null);

        Assert.That(_log.Warnings, Has.None.Contains("AdoTemplate"));
    }

    [Test]
    public void AConstructedManagerWithoutAProviderWarnsAtItsFirstTransaction()
    {
        var transactions = new TransactionTemplate(ConstructedManager(SessionFactory(null), autodetect: true));
        Assert.That(_log.Warnings, Has.None.Contains("AdoTemplate"));

        transactions.Execute(_ => null);
        transactions.Execute(_ => null);

        Assert.That(_log.Warnings, Has.One.Contains("AdoTemplate").And.Contains("DbProvider"));
    }

    [Test]
    public void AConstructedManagerThatIsInitializedWarnsOnce()
    {
        // As a container does with an object that it creates with a constructor argument.
        AbstractPlatformTransactionManager manager = ConstructedManager(SessionFactory(null), autodetect: true);
        ((IInitializingObject) manager).AfterPropertiesSet();

        new TransactionTemplate(manager).Execute(_ => null);

        Assert.That(_log.Warnings, Has.One.Contains("AdoTemplate").And.Contains("DbProvider"));
    }

    [Test]
    public void ExceptionsAreTranslatedWithoutAProvider()
    {
        var manager = Manager(SessionFactory(null));
        var translator = manager is HibernateTransactionManager hibernate
            ? hibernate.DefaultAdoExceptionTranslator
            : ((HibernateTxScopeTransactionManager) manager).DefaultAdoExceptionTranslator;

        Assert.That(translator, Is.InstanceOf<Spring.Data.Support.ErrorCodeExceptionTranslator>());
    }

    // An AdoPlatformTransactionManager on the same provider, inside a transaction of the session.

    [Test]
    public void AnInnerAdoTransactionIsRolledBackWithTheSession()
    {
        var outer = SessionTransactions();

        Assert.That(() => outer.Execute(_ =>
        {
            AdoTransactions().Execute(_ => InsertWithAdo());
            throw new InvalidOperationException("roll back");
        }), Throws.InvalidOperationException);

        Assert.That(Count(), Is.Zero);
    }

    [Test]
    public void WhatFollowsAnInnerAdoTransactionIsCommitted()
    {
        var outer = SessionTransactions();

        outer.Execute(_ =>
        {
            AdoTransactions().Execute(_ => InsertWithAdo());
            Insert();
            return null;
        });

        Assert.That(Count(), Is.EqualTo(3));
    }

    [Test]
    public void WhatFollowsAnInnerAdoTransactionIsRolledBack()
    {
        var outer = SessionTransactions();

        Assert.That(() => outer.Execute(_ =>
        {
            AdoTransactions().Execute(_ => InsertWithAdo());
            Insert();
            throw new InvalidOperationException("roll back");
        }), Throws.InvalidOperationException);

        Assert.That(Count(), Is.Zero);
    }

    [Test]
    public void AnInnerAdoTransactionThatRequiresANewOneIsOnItsOwnOnlyWithoutATransactionScope()
    {
        var outer = SessionTransactions();
        bool ownConnection = managerType == typeof(HibernateTransactionManager);

        Assert.That(() => outer.Execute(_ =>
        {
            // Before the outer transaction writes: SQLite has one writer at a time.
            AdoTransactions(TransactionPropagation.RequiresNew).Execute(_ => InsertWithAdo());
            // The TransactionScope manager does not suspend its scope, so the new connection enlists in it.
            // SQLite does not let the session write after that.
            if (ownConnection)
            {
                Insert();
            }

            throw new InvalidOperationException("roll back");
        }), Throws.InvalidOperationException);

        Assert.That(Count(), Is.EqualTo(ownConnection ? 1 : 0));
    }

    [Test]
    public void AnInnerAdoTransactionThatFailsRollsTheSessionBack()
    {
        var outer = SessionTransactions();

        Assert.That(() => outer.Execute(_ =>
        {
            Insert();
            Assert.That(() => AdoTransactions().Execute(_ =>
            {
                InsertWithAdo();
                throw new InvalidOperationException("roll back");
            }), Throws.InvalidOperationException);
            return null;
        }), Throws.TypeOf<UnexpectedRollbackException>());

        Assert.That(Count(), Is.Zero);
    }

    [Test]
    public void TheSessionTransactionIsRefusedInsideAnAdoTransaction()
    {
        var inner = SessionTransactions();

        Assert.That(() => AdoTransactions().Execute(_ => inner.Execute(_ => null)),
            Throws.TypeOf<IllegalTransactionStateException>().With.Message.Contains("AutodetectDbProvider"));
    }

    [Test]
    public void TheManagersOfTwoSessionFactoriesWithOneProviderCannotBeNested()
    {
        var outer = SessionTransactions();
        var inner = SessionTransactions();

        Assert.That(() => outer.Execute(_ => inner.Execute(_ => null)),
            Throws.TypeOf<IllegalTransactionStateException>().With.Message.Contains("AutodetectDbProvider"));
    }

    private TransactionTemplate SessionTransactions() => new TransactionTemplate(Manager(SessionFactory(_dbProvider)));

    private AbstractPlatformTransactionManager Manager(ISessionFactory sessionFactory, IDbProvider dbProvider = null, bool autodetect = true)
    {
        if (managerType == typeof(HibernateTransactionManager))
        {
            var manager = new HibernateTransactionManager { SessionFactory = sessionFactory, DbProvider = dbProvider, AutodetectDbProvider = autodetect };
            manager.AfterPropertiesSet();
            return manager;
        }

        var txScope = new HibernateTxScopeTransactionManager { SessionFactory = sessionFactory, DbProvider = dbProvider, AutodetectDbProvider = autodetect };
        txScope.AfterPropertiesSet();
        return txScope;
    }

    // With the constructor that detects the provider at once.
    private AbstractPlatformTransactionManager ConstructedManager(ISessionFactory sessionFactory, bool autodetect, IDbProvider dbProvider = null)
    {
        if (managerType == typeof(HibernateTransactionManager))
        {
            var manager = new HibernateTransactionManager(sessionFactory);
            if (dbProvider != null)
            {
                manager.DbProvider = dbProvider;
            }

            manager.AutodetectDbProvider = autodetect;
            return manager;
        }

        var txScope = new HibernateTxScopeTransactionManager(sessionFactory);
        if (dbProvider != null)
        {
            txScope.DbProvider = dbProvider;
        }

        txScope.AutodetectDbProvider = autodetect;
        return txScope;
    }

    private static IDbProvider ProviderOf(AbstractPlatformTransactionManager manager) =>
        manager is HibernateTransactionManager hibernate ? hibernate.DbProvider : ((HibernateTxScopeTransactionManager) manager).DbProvider;

    private TransactionTemplate AdoTransactions(TransactionPropagation propagation = TransactionPropagation.Required) =>
        new TransactionTemplate(new AdoPlatformTransactionManager(_dbProvider)) { PropagationBehavior = propagation };

    [TestCase(TransactionPropagation.RequiresNew)]
    [TestCase(TransactionPropagation.NotSupported)]
    public void TheSessionTransactionIsSuspendedAlsoWhenTheConnectionAlreadyIs(TransactionPropagation propagation)
    {
        ISessionFactory sessionFactory = SessionFactory(_dbProvider);
        AbstractPlatformTransactionManager manager = Manager(sessionFactory);
        var outer = new TransactionTemplate(manager);
        var inner = new TransactionTemplate(manager) { PropagationBehavior = propagation };

        outer.Execute(_ => AdoTransactions(TransactionPropagation.NotSupported).Execute(_ => inner.Execute(_ => InsertWithAdo())));

        Assert.That(Count(), Is.EqualTo(1));
        Assert.That(TransactionSynchronizationManager.HasResource(_dbProvider), Is.False);
        Assert.That(TransactionSynchronizationManager.HasResource(sessionFactory), Is.False);
    }

    [Test]
    public void NotSupportedLeavesTheTransactionOfTheSession()
    {
        AbstractPlatformTransactionManager manager = Manager(SessionFactory(_dbProvider));
        var outer = new TransactionTemplate(manager);
        var outside = new TransactionTemplate(manager) { PropagationBehavior = TransactionPropagation.NotSupported };

        Assert.That(() => outer.Execute(_ =>
        {
            var ambient = System.Transactions.Transaction.Current;
            // Before the outer transaction writes: SQLite has one writer at a time.
            outside.Execute(_ =>
            {
                Assert.That(System.Transactions.Transaction.Current, Is.Null);
                InsertWithAdo();
                return new TransactionTemplate(manager).Execute(_ => InsertWithAdo());
            });
            Assert.That(System.Transactions.Transaction.Current, Is.EqualTo(ambient));
            throw new InvalidOperationException("roll back");
        }), Throws.InvalidOperationException);

        Assert.That(Count(), Is.EqualTo(2));
    }

    [Test]
    public void NotSupportedStaysInATransactionScopeOfTheApplication()
    {
        // The manager sees no transaction there, as it has no session for one.
        var outside = new TransactionTemplate(Manager(SessionFactory(_dbProvider)))
        {
            PropagationBehavior = TransactionPropagation.NotSupported
        };

        using (new System.Transactions.TransactionScope())
        {
            var ambient = System.Transactions.Transaction.Current;
            outside.Execute(_ =>
            {
                Assert.That(System.Transactions.Transaction.Current, Is.EqualTo(ambient));
                return null;
            });
        }
    }

    [Test]
    public void ANewSessionTransactionStillLeavesTheOuterOneAmbientAfterItsCommit()
    {
        AbstractPlatformTransactionManager manager = Manager(SessionFactory(_dbProvider));
        manager.TransactionSynchronization = TransactionSynchronizationState.Always;
        var inner = new TransactionTemplate(manager) { PropagationBehavior = TransactionPropagation.RequiresNew };
        System.Transactions.Transaction ambient = null, afterCommit = null;

        new TransactionTemplate(manager).Execute(_ =>
        {
            ambient = System.Transactions.Transaction.Current;
            return inner.Execute(_ =>
            {
                TransactionSynchronizationManager.RegisterSynchronization(
                    new AfterCommitDo(() => afterCommit = System.Transactions.Transaction.Current));
                return null;
            });
        });

        Assert.That(afterCommit, Is.EqualTo(ambient));
    }

    private sealed class AfterCommitDo(Action action) : TransactionSynchronizationAdapter
    {
        public override void AfterCommit() => action();
    }

    [TestCase(TransactionPropagation.Never, typeof(IllegalTransactionStateException))]
    [TestCase(TransactionPropagation.Nested, typeof(NestedTransactionNotSupportedException))]
    public void AnInnerAdoTransactionIsRefusedWithNeverAndNested(TransactionPropagation propagation, Type exception)
    {
        var outer = SessionTransactions();

        Assert.That(() => outer.Execute(_ => AdoTransactions(propagation).Execute(_ => InsertWithAdo())),
            Throws.TypeOf(exception));
        Assert.That(Count(), Is.Zero);
    }

    [Test]
    public void AnInnerAdoTransactionThatWritesIsRefusedInAReadOnlyOne()
    {
        var manager = Manager(SessionFactory(_dbProvider));
        // The manager records that a transaction is read-only with synchronization only, which is off by default.
        manager.TransactionSynchronization = TransactionSynchronizationState.Always;
        var outer = new TransactionTemplate(manager) { ReadOnly = true };

        Assert.That(() => outer.Execute(_ => AdoTransactions().Execute(_ => InsertWithAdo())),
            Throws.TypeOf<IllegalTransactionStateException>().With.Message.Contains("read-only"));
        Assert.That(Count(), Is.Zero);
    }

    [Test]
    public void SwitchingAutodetectionOffAfterTheConstructorDropsTheProvider()
    {
        AbstractPlatformTransactionManager manager = ConstructedManager(SessionFactory(_dbProvider), autodetect: false);

        Assert.That(ProviderOf(manager), Is.Null);
        // The connection of the manager stays its own, so it runs inside an ADO.NET transaction.
        Assert.That(() => AdoTransactions().Execute(_ => new TransactionTemplate(manager).Execute(_ => null)), Throws.Nothing);
    }

    [Test]
    public void SwitchingAutodetectionOffKeepsAProviderThatWasSet()
    {
        IDbProvider other = Provider();
        AbstractPlatformTransactionManager manager = ConstructedManager(SessionFactory(_dbProvider), autodetect: false, other);

        Assert.That(ProviderOf(manager), Is.SameAs(other));
    }

    private object InsertWithAdo()
    {
        _ado.ExecuteNonQuery(CommandType.Text, "insert into item values ('inner')");
        return null;
    }

    private void Insert()
    {
        _ado.ExecuteNonQuery(CommandType.Text, "insert into item values ('ado')");
        SessionFactoryUtils.GetSession(_sessionFactory, false)
            .CreateSQLQuery("insert into item values ('hibernate')").ExecuteUpdate();
    }

    private long Count() => (long) _ado.ExecuteScalar(CommandType.Text, "select count(*) from item");

    private string ConnectionString => "Data Source=" + _file + ";Pooling=False";

    private IDbProvider Provider()
    {
        IDbProvider provider = DbProviderFactory.GetDbProvider("SQLite");
        provider.ConnectionString = ConnectionString;
        return provider;
    }

    private ISessionFactory SessionFactory(IDbProvider dbProvider, bool ownConnections = false)
    {
        var properties = new Dictionary<string, string>
        {
            [Environment.Dialect] = typeof(SQLiteDialect).AssemblyQualifiedName,
            [Environment.ConnectionDriver] = typeof(SQLite20Driver).AssemblyQualifiedName,
            [Environment.Hbm2ddlKeyWords] = "none"
        };
        if (dbProvider == null || ownConnections)
        {
            properties[Environment.ConnectionProvider] = typeof(DriverConnectionProvider).AssemblyQualifiedName;
        }

        if (dbProvider == null)
        {
            properties[Environment.ConnectionString] = ConnectionString;
        }

        var factoryObject = new LocalSessionFactoryObject { DbProvider = dbProvider, HibernateProperties = properties };
        factoryObject.AfterPropertiesSet();
        _sessionFactory = (ISessionFactory) factoryObject.GetObject();
        _sessionFactories.Add(_sessionFactory);
        return _sessionFactory;
    }

    private sealed class RecordingLoggerFactory : ILoggerFactory, ILogger
    {
        public List<string> Warnings { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;

        public void AddProvider(ILoggerProvider provider)
        {
        }

        public IDisposable BeginScope<TState>(TState state) => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
        {
            if (logLevel >= LogLevel.Warning)
            {
                Warnings.Add(formatter(state, exception));
            }
        }

        public void Dispose()
        {
        }
    }
}
