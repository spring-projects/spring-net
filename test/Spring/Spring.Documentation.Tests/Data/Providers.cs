using System.Data;
using NUnit.Framework;
using Spring.Context;
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Data;
using Spring.Data.Common;
using Spring.Data.Generic;
using Spring.Objects.Factory;

namespace Shop.Providers;

#region providers-code
[Configuration]
public class DatabaseConfiguration
{
    [ObjectDef]
    public virtual IDbProvider DbProvider()
    {
        var provider = DbProviderFactory.GetDbProvider("SQLite");
        provider.ConnectionString = "Data Source=shop.db";
        return provider;
    }

    [ObjectDef]
    public virtual AdoTemplate AdoTemplate() => new(DbProvider());
}
#endregion

public class ProviderTests
{
    [Test]
    public void Code()
    {
        using var context = new CodeConfigApplicationContext();
        context.ScanWithTypeFilter(type => type == typeof(DatabaseConfiguration));
        context.Refresh();

        Check(context);
    }

    [Test]
    public void Xml()
    {
        using var context = new XmlApplicationContext("file://~/Data/providers.xml");

        Check(context);
    }

    private static void Check(IApplicationContext context) =>
        Assert.That(context.GetObject<AdoTemplate>().ExecuteScalar(CommandType.Text, "select 1"), Is.EqualTo(1));

    [Test]
    public void ConnectionStringFromAppConfig()
    {
        using var context = new XmlApplicationContext("file://~/Data/providers-app-config.xml");

        Assert.That(context.GetObject<IDbProvider>().ConnectionString, Is.EqualTo("Data Source=shop.db"));
    }

    // The names in upgrade/what-differs.md.
    [TestCase("MicrosoftSqlServer")]
    [TestCase("Microsoft.Data.SqlClient")]
    [TestCase("System.Data.SqlClient")]
    [TestCase("MySql.Data")]
    [TestCase("Npgsql")]
    [TestCase("SQLite")]
    [TestCase("Firebird")]
    [TestCase("Oracle")]
    public void NamesOnBothRuntimes(string name) =>
        Assert.That(DbProviderFactory.ApplicationContext.ContainsObject(name));

#if !NETFRAMEWORK
    [Test]
    public void NamesOnModernDotNet() =>
        Assert.That(DbProviderFactory.ApplicationContext.GetObjectNamesForType(typeof(IDbProvider)),
            Is.EquivalentTo(new[] { "SqlServer", "MicrosoftSqlServer", "Oracle", "MySql", "MySql.Data", "Npgsql", "SQLite", "Firebird" }));
#endif

    [Test]
    public void EachCallGivesANewProvider()
    {
        var first = DbProviderFactory.GetDbProvider("SQLite");
        Assert.That(DbProviderFactory.GetDbProvider("SQLite"), Is.Not.SameAs(first));
    }

    [Test]
    public void Errors()
    {
        Assert.That(() => DbProviderFactory.GetDbProvider("Sqlite"), Throws.InstanceOf<NoSuchObjectDefinitionException>());
        // The driver is not among the packages of this project.
        Assert.That(() => DbProviderFactory.GetDbProvider("Npgsql"), Throws.InstanceOf<UnsatisfiedDependencyException>().With.Message.Contains("Npgsql"));

        var provider = DbProviderFactory.GetDbProvider("SQLite");
        provider.ConnectionString = "Data Source=no/such/folder/shop.db";
        Assert.That(() => new AdoTemplate(provider).ExecuteScalar(CommandType.Text, "select 1"), Throws.InstanceOf<CannotGetAdoConnectionException>());
    }

    [Test]
    public void ChooseTheDatabaseForEachCall()
    {
        #region providers-multi
        var provider = new MultiDelegatingDbProvider
        {
            TargetDbProviders = new Dictionary<string, IDbProvider>
            {
                ["north"] = Database("north.db"),
                ["south"] = Database("south.db")
            },
            DefaultDbProvider = Database("north.db")
        };
        provider.AfterPropertiesSet(); // the container calls this for an object of its own

        MultiDelegatingDbProvider.CurrentDbProviderName = "south";
        #endregion

        try
        {
            Assert.That(provider.ConnectionString, Is.EqualTo("Data Source=south.db"));
            Assert.That(Task.Run(() => provider.ConnectionString).Result, Is.EqualTo("Data Source=north.db"), "another thread");

            MultiDelegatingDbProvider.CurrentDbProviderName = "west";
            Assert.That(provider.ConnectionString, Is.EqualTo("Data Source=north.db"), "an unknown name");
        }
        finally
        {
            MultiDelegatingDbProvider.CurrentDbProviderName = null;
        }

        static IDbProvider Database(string file)
        {
            var provider = DbProviderFactory.GetDbProvider("SQLite");
            provider.ConnectionString = "Data Source=" + file;
            return provider;
        }
    }
}
