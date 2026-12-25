using System.Data;
using Spring.Aop.Framework;
using Spring.Data.Common;
using Spring.Data.Generic;
using Spring.Transaction;
using Spring.Transaction.Interceptor;

namespace Shop.Tests;

// What the tests of the transaction pages need: a table, and a proxy without a container.
public static class SampleTransactions
{
    public static AdoTemplate CreateTable(string database)
    {
        var provider = DbProviderFactory.GetDbProvider("SQLite");
        // Fails after a second when the database is locked, not after 30.
        provider.ConnectionString = $"Data Source={database};Default Timeout=1";
        var ado = new AdoTemplate(provider);
        ado.ExecuteNonQuery(CommandType.Text, "drop table if exists product; create table product(name text)");
        return ado;
    }

    public static void Insert(this AdoTemplate ado, string name) =>
        ado.ExecuteNonQuery(CommandType.Text, "insert into product values (:name)", "name", DbType.String, 0, name);

    public static IList<string> Entries(this AdoTemplate ado) =>
        ado.QueryWithRowMapperDelegate(CommandType.Text, "select name from product order by name", (reader, _) => reader.GetString(0));

    // The same interceptor that <tx:attribute-driven/> adds.
    public static T Proxy<T>(T target, IPlatformTransactionManager manager)
    {
        var factory = new ProxyFactory(target);
        factory.AddAdvice(new TransactionInterceptor
        {
            TransactionManager = manager,
            TransactionAttributeSource = new AttributesTransactionAttributeSource()
        });
        return (T) factory.GetProxy();
    }
}
