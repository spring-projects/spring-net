using System.Data;
using NUnit.Framework;
using Spring.Context.Support;
using Spring.Dao;
using Spring.Data.Common;
using Spring.Data.Generic;

namespace Shop.Ado
{
    public record Customer(string Name, long Orders);

    public class CustomerDao(AdoTemplate ado)
    {
        public void CreateSchema() => ado.ExecuteNonQuery(CommandType.Text,
            "drop table if exists customer; create table customer(name text primary key, orders integer)");

        public void Add(Customer customer)
        {
            var parameters = ado.CreateDbParameters();
            parameters.AddWithValue("name", customer.Name);
            parameters.AddWithValue("orders", customer.Orders);
            ado.ExecuteNonQuery(CommandType.Text, "insert into customer values (:name, :orders)", parameters);
        }

        public IList<Customer> WithAtLeast(long orders)
        {
            var parameters = ado.CreateDbParameters();
            parameters.AddWithValue("orders", orders);
            return ado.QueryWithRowMapperDelegate(CommandType.Text,
                "select name, orders from customer where orders >= :orders order by name",
                (reader, rowNumber) => new Customer(reader.GetString(0), reader.GetInt64(1)), parameters);
        }
    }
}

namespace Shop.Tests
{
    using Shop.Ado;

    public class AdoTemplateTests
    {
        [Test]
        public void Code()
        {
            var provider = DbProviderFactory.GetDbProvider("SQLite");
            provider.ConnectionString = "Data Source=ado-code.db";

            Check(new CustomerDao(new AdoTemplate(provider)));
        }

        [Test]
        public void Xml()
        {
            using var context = new XmlApplicationContext("file://Data/ado.xml");

            Check(context.GetObject<CustomerDao>("customerDao"));
        }

        // The names in upgrade/what-differs.md.
        [TestCase("MicrosoftSqlServer")]
        [TestCase("Microsoft.Data.SqlClient")]
        [TestCase("System.Data.SqlClient")]
        [TestCase("MySql.Data")]
        [TestCase("Npgsql")]
        [TestCase("SQLite")]
        [TestCase("Firebird")]
        public void ProvidersOnBothRuntimes(string name) =>
            Assert.That(DbProviderFactory.ApplicationContext.ContainsObject(name));

#if !NETFRAMEWORK
        [Test]
        public void ProvidersOnModernDotNet() =>
            Assert.That(DbProviderFactory.ApplicationContext.GetObjectNamesForType(typeof(IDbProvider)),
                Is.EquivalentTo(new[] { "SqlServer", "MicrosoftSqlServer", "Oracle", "MySql", "MySql.Data", "Npgsql", "SQLite", "Firebird" }));
#endif

        private static void Check(CustomerDao dao)
        {
            dao.CreateSchema();
            dao.Add(new Customer("Ada", 3));
            dao.Add(new Customer("Bob", 1));

            Assert.That(dao.WithAtLeast(2), Is.EqualTo(new[] { new Customer("Ada", 3) }));
            // SQLite reports no error codes that Spring.NET translates.
            Assert.That(() => dao.Add(new Customer("Ada", 0)), Throws.InstanceOf<DataAccessException>());
        }
    }
}
