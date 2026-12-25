#region nhibernate-configuration
using NHibernate;
using Spring.Context.Attributes;
using Spring.Dao.Attributes;
using Spring.Data.Common;
using Spring.Data.NHibernate;
using Spring.Objects.Factory.Attributes;
using Spring.Transaction;

namespace Shop.Hibernate;

[Configuration]
public class SessionFactoryConfiguration
{
    [ObjectDef]
    public virtual IDbProvider DbProvider()
    {
        var provider = DbProviderFactory.GetDbProvider("SQLite");
        provider.ConnectionString = "Data Source=hibernate.db";
        return provider;
    }

    [ObjectDef]
    public virtual LocalSessionFactoryObject SessionFactory() => new()
    {
        DbProvider = DbProvider(),
        MappingResources = ["file://~/Data/customer.hbm.xml"],
        HibernateProperties = new Dictionary<string, string>
        {
            ["dialect"] = "NHibernate.Dialect.SQLiteDialect",
            ["connection.driver_class"] = "NHibernate.Driver.SQLite20Driver"
        },
        ExposeTransactionAwareSessionFactory = true // for GetCurrentSession()
    };

    // Translates the exceptions of classes with [Repository].
    [ObjectDef]
    public virtual PersistenceExceptionTranslationPostProcessor Translation() => new();
}

[Configuration]
[ImportResource("file://~/Data/transaction-aspect.xml")]
public class HibernateConfiguration
{
    [Autowired]
    public IDbProvider DbProvider { get; set; }

    [Autowired]
    public ISessionFactory SessionFactory { get; set; }

    [ObjectDef(Names = "transactionManager")]
    public virtual IPlatformTransactionManager TransactionManager()
        => new HibernateTransactionManager(SessionFactory) { DbProvider = DbProvider };

    [ObjectDef]
    public virtual ICustomerDao CustomerDao() => new CustomerDao(SessionFactory);
}
#endregion
