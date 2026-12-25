using System.Data;
using NUnit.Framework;
using Spring.Aop.Framework.AutoProxy;
using Spring.Context;
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Data.Common;
using Spring.Data.Core;
using Spring.Objects.Factory.Attributes;
using Spring.Transaction;
using Spring.Transaction.Interceptor;
using AdoTemplate = Spring.Data.Generic.AdoTemplate;

namespace Shop.Transactions
{
    public interface IAccounts
    {
        void Add(string name, bool fail);
        long Count();
    }

    public class Accounts(AdoTemplate ado) : IAccounts
    {
        [Transaction]
        public void Add(string name, bool fail)
        {
            var parameters = ado.CreateDbParameters();
            parameters.AddWithValue("name", name);
            ado.ExecuteNonQuery(CommandType.Text, "insert into account(name) values (:name)", parameters);

            if (fail)
            {
                throw new InvalidOperationException("after the insert");
            }
        }

        public long Count() => (long) ado.ExecuteScalar(CommandType.Text, "select count(*) from account");
    }

    [Configuration]
    [ImportResource("file://Data/tx-attributes.xml")]
    public class TransactionConfiguration
    {
        [ObjectDef]
        public virtual IDbProvider DbProvider()
        {
            var provider = DbProviderFactory.GetDbProvider("System.Data.SQLite");
            provider.ConnectionString = "Data Source=transactions-code.db";
            return provider;
        }

        [ObjectDef]
        public virtual AdoTemplate AdoTemplate() => new(DbProvider());

        [ObjectDef(Names = "transactionManager")]
        public virtual IPlatformTransactionManager TransactionManager() => new AdoPlatformTransactionManager(DbProvider());

        [ObjectDef]
        public virtual IAccounts Accounts() => new Accounts(AdoTemplate());
    }

    // What <tx:attribute-driven/> registers, written in code. There is no attribute that switches it on.
    [Configuration]
    public class TransactionInfrastructure
    {
        [Autowired]
        public IPlatformTransactionManager TransactionManager { get; set; }

        [ObjectDef]
        public virtual DefaultAdvisorAutoProxyCreator AutoProxy() => new();

        [ObjectDef]
        public virtual TransactionInterceptor TransactionInterceptor() => new()
        {
            TransactionManager = TransactionManager,
            TransactionAttributeSource = new AttributesTransactionAttributeSource()
        };

        [ObjectDef]
        public virtual TransactionAttributeSourceAdvisor TransactionAdvisor() => new(TransactionInterceptor());
    }
}

namespace Shop.Tests
{
    using Shop.Transactions;

    public class TransactionTests
    {
        [Test]
        public void Code()
        {
            using var context = new CodeConfigApplicationContext();
            context.ScanWithTypeFilter(type => type == typeof(TransactionConfiguration));
            context.Refresh();

            Check(context);
        }

        [Test]
        public void Xml()
        {
            using var context = new XmlApplicationContext("file://Data/transactions.xml");

            Check(context);
        }

        private static void Check(IApplicationContext context)
        {
            context.GetObject<AdoTemplate>().ExecuteNonQuery(CommandType.Text, "drop table if exists account; create table account(name text)");
            var accounts = context.GetObject<IAccounts>();

            accounts.Add("kept", fail: false);
            Assert.That(() => accounts.Add("rolled back", fail: true), Throws.InvalidOperationException);

            Assert.That(accounts.Count(), Is.EqualTo(1));
        }
    }
}
