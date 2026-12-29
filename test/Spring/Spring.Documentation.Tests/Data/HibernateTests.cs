using System.Data;
using NHibernate;
using NUnit.Framework;
using Spring.Context;
using Spring.Context.Support;
using Spring.Dao;
using Spring.Data.Common;
using Spring.Data.Generic;
using Spring.Data.NHibernate;
using Spring.Data.NHibernate.Support;
using Spring.Stereotype;
using Spring.Transaction;
using Spring.Transaction.Support;

namespace Shop.Hibernate;

public interface IFlush
{
    void Add(Customer customer);
}

public class FlushWithoutAttribute(ISessionFactory sessionFactory) : IFlush
{
    public void Add(Customer customer)
    {
        sessionFactory.GetCurrentSession().Save(customer);
        sessionFactory.GetCurrentSession().Flush();
    }
}

[Repository]
public class FlushRepository(ISessionFactory sessionFactory) : FlushWithoutAttribute(sessionFactory);

public class HibernateTests
{
    private XmlApplicationContext _context;
    private AdoTemplate _ado;
    // The container disposes it.
    private ISessionFactory SessionFactory => _context.GetObject<ISessionFactory>();
    private ICustomerDao _customers;
    private TransactionTemplate _transactions;

    [SetUp]
    public void SetUp()
    {
        _ado = CreateTable();
        _context = new XmlApplicationContext("file://~/Data/hibernate.xml");
        _ado = new AdoTemplate(_context.GetObject<IDbProvider>());
        _customers = _context.GetObject<ICustomerDao>();
        _transactions = new TransactionTemplate(_context.GetObject<IPlatformTransactionManager>());
    }

    [TearDown]
    public void TearDown() => _context.Dispose();

    private static AdoTemplate CreateTable()
    {
        var provider = DbProviderFactory.GetDbProvider("SQLite");
        provider.ConnectionString = "Data Source=hibernate.db";
        var ado = new AdoTemplate(provider);
        ado.ExecuteNonQuery(CommandType.Text, "drop table if exists customer; create table customer(id integer primary key, name text not null unique)");
        return ado;
    }

    private object Count() => _ado.ExecuteScalar(CommandType.Text, "select count(*) from customer");

    [Test]
    public void Xml() => Check(_context);

    [Test]
    public void Code()
    {
        using var context = new CodeConfigApplicationContext();
        context.ScanWithTypeFilter(type => type == typeof(SessionFactoryConfiguration) || type == typeof(HibernateConfiguration));
        context.Refresh();

        Check(context);
    }

    private void Check(IApplicationContext context)
    {
        var customers = context.GetObject<ICustomerDao>();

        customers.Add(new Customer { Id = 1, Name = "Ada" });

        Assert.That(customers.ById(1).Name, Is.EqualTo("Ada"));
        Assert.That(() => customers.Add(new Customer { Id = 2, Name = "Ada" }), Throws.InstanceOf<DataIntegrityViolationException>());
        Assert.That(Count(), Is.EqualTo(1));
    }

    [Test]
    public void OneTransactionForBoth()
    {
        Assert.That(() => _transactions.Execute(_ =>
        {
            _customers.Add(new Customer { Id = 1, Name = "Ada" });
            Assert.That(Count(), Is.Zero, "not written yet");

            SessionFactory.GetCurrentSession().Flush();
            Assert.That(Count(), Is.EqualTo(1));

            _ado.ExecuteNonQuery(CommandType.Text, "insert into customer values (2, 'Bob')");
            throw new InvalidOperationException("roll back");
        }), Throws.InvalidOperationException);

        Assert.That(Count(), Is.Zero);
    }

    [Test]
    public void AdoTemplateIsInTheTransactionWithoutADbProvider()
    {
        var manager = new HibernateTransactionManager(SessionFactory);
        Assert.That(manager.DbProvider, Is.SameAs(_context.GetObject<IDbProvider>()));

        Assert.That(() => new TransactionTemplate(manager).Execute(_ =>
        {
            _ado.ExecuteNonQuery(CommandType.Text, "insert into customer values (1, 'Ada')");
            throw new InvalidOperationException("roll back");
        }), Throws.InvalidOperationException);

        Assert.That(Count(), Is.Zero);
    }

    [Test]
    public void ASessionNeedsATransaction() =>
        Assert.That(() => SessionFactory.GetCurrentSession(), Throws.InstanceOf<HibernateException>());

    [Test]
    public void ReadOnlyWritesNothing()
    {
        _transactions.ReadOnly = true;
        _transactions.Execute(_ =>
        {
            Assert.That(SessionFactory.GetCurrentSession().FlushMode, Is.EqualTo(FlushMode.Manual));
            _customers.Add(new Customer { Id = 1, Name = "Ada" });
            return null;
        });

        Assert.That(Count(), Is.Zero);
    }

    [Test]
    public void ReadOnlyIsNoProtection()
    {
        _customers.Add(new Customer { Id = 1, Name = "Ada" });

        _transactions.ReadOnly = true;
        _transactions.Execute(_ => SessionFactory.GetCurrentSession().CreateQuery("update Customer set Name = 'Eve'").ExecuteUpdate());

        Assert.That(Name(), Is.EqualTo("Eve"));
    }

    private object Name() => _ado.ExecuteScalar(CommandType.Text, "select name from customer where id = 1");

    [Test]
    public void AnErrorAtTheCommitOfATransactionScopeDoesNotNameTheCause()
    {
        _customers.Add(new Customer { Id = 1, Name = "Ada" });
        var transactions = new TransactionTemplate(new HibernateTxScopeTransactionManager(SessionFactory));

        var exception = Assert.Throws<UnexpectedRollbackException>(
            () => transactions.Execute(_ => SessionFactory.GetCurrentSession().Save(new Customer { Id = 2, Name = "Ada" })));

        Assert.That(exception.Message, Does.Contain("timeout").And.Not.Contain("constraint"));
        Assert.That(Count(), Is.EqualTo(1));
    }

    // At the commit, the transaction manager translates. Before it, only the proxy of a [Repository] does.
    [Test]
    public void WhereExceptionsAreTranslated()
    {
        using var context = new XmlApplicationContext("file://~/Data/hibernate.xml", "file://~/Data/hibernate-flush.xml");
        _customers.Add(new Customer { Id = 1, Name = "Ada" });
        var sessionFactory = context.GetObject<ISessionFactory>();
        var transactions = new TransactionTemplate(context.GetObject<IPlatformTransactionManager>());

        Exception repository = null, other = null;
        Assert.That(() => transactions.Execute(_ => sessionFactory.GetCurrentSession().Save(new Customer { Id = 2, Name = "Ada" })),
            Throws.InstanceOf<DataIntegrityViolationException>());
        Assert.That(() => transactions.Execute(_ =>
        {
            repository = Assert.Catch(() => context.GetObject<IFlush>("repository").Add(new Customer { Id = 2, Name = "Ada" }));
            throw new InvalidOperationException("roll back");
        }), Throws.InvalidOperationException);
        Assert.That(() => transactions.Execute(_ =>
        {
            other = Assert.Catch(() => context.GetObject<IFlush>("other").Add(new Customer { Id = 2, Name = "Ada" }));
            throw new InvalidOperationException("roll back");
        }), Throws.InvalidOperationException);

        Assert.That(repository, Is.InstanceOf<DataIntegrityViolationException>());
        Assert.That(other, Is.InstanceOf<HibernateException>());
    }

    [Test]
    public void AScopeKeepsTheSession()
    {
        _customers.Add(new Customer { Id = 1, Name = "Ada" });
        var alone = _customers.ById(1);
        Assert.That(_customers.ById(1), Is.Not.SameAs(alone));

        var sessionFactory = SessionFactory;
        var customers = _customers;
        Customer first, second;
        #region nhibernate-scope
        using (new SessionScope(sessionFactory, true))
        {
            first = customers.ById(1);
            second = customers.ById(1); // another transaction, but the same session and the same object
        }
        #endregion
        Assert.That(second, Is.SameAs(first));
    }

    [Test]
    public void AScopeAloneSavesNothing()
    {
        using (new SessionScope(SessionFactory, true))
        {
            SessionFactory.GetCurrentSession().Save(new Customer { Id = 1, Name = "Ada" });
        }

        Assert.That(Count(), Is.Zero);
    }

    [Test]
    public void AScopeSavesAnEarlierChangeInTheNextTransaction()
    {
        _customers.Add(new Customer { Id = 1, Name = "Ada" });

        using (new SessionScope(SessionFactory, true))
        {
            _customers.ById(1).Name = "Eve"; // ById has a transaction that is ReadOnly
            Assert.That(Name(), Is.EqualTo("Ada"));

            _transactions.Execute(_ => null);
        }

        Assert.That(Name(), Is.EqualTo("Eve"));
    }

    [Test]
    public void TemplateForExistingCode()
    {
        var dao = new CustomerTemplateDao(new Spring.Data.NHibernate.Generic.HibernateTemplate(SessionFactory));

        dao.Add(new Customer { Id = 1, Name = "Ada" }); // without a transaction
        Assert.That(dao.WithName("Ada"), Has.Count.EqualTo(1));
        Assert.That(dao.Count(), Is.EqualTo(1));
        Assert.That(() => dao.Add(new Customer { Id = 2, Name = "Ada" }), Throws.InstanceOf<DataIntegrityViolationException>());

        Assert.That(() => _transactions.Execute(_ =>
        {
            dao.Add(new Customer { Id = 3, Name = "Bob" });
            throw new InvalidOperationException("roll back");
        }), Throws.InvalidOperationException);
        Assert.That(Count(), Is.EqualTo(1));
    }
}
