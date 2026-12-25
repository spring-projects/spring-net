using System.Data;
using NUnit.Framework;
using Spring.Aop.Framework.AutoProxy;
using Spring.Context;
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Dao;
using Spring.Data.Common;
using Spring.Data.Core;
using Spring.Transaction;
using Spring.Transaction.Interceptor;
using AdoTemplate = Spring.Data.Generic.AdoTemplate;

namespace Shop.Purchases;

public interface IStockService
{
    void Take(string product, bool fail);
    bool CountUsesTransaction();
}

// A class whose source has no attribute.
public class StockService(AdoTemplate ado) : IStockService
{
    public void Take(string product, bool fail)
    {
        ado.ExecuteNonQuery(CommandType.Text, "update product set stock = stock - 1 where name = :product", "product", DbType.String, 0, product);
        if (fail)
        {
            throw new InvalidOperationException("after the update");
        }
    }

    public bool CountUsesTransaction() => TransactionAspectSupport.CurrentTransactionStatus.IsNewTransaction;
}

[Configuration]
public class CodeOnlyConfiguration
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

    [ObjectDef]
    public virtual IPlatformTransactionManager TransactionManager() => new AdoPlatformTransactionManager(DbProvider());

    [ObjectDef]
    public virtual IOrderService OrderService() => new OrderService(AdoTemplate());

    #region transactions-without-xml
    // Does the same as <tx:attribute-driven />, and also applies all other advisors of the container.
    [ObjectDef]
    public virtual DefaultAdvisorAutoProxyCreator AutoProxy() => new();

    [ObjectDef]
    public virtual TransactionInterceptor TransactionInterceptor() => new()
    {
        TransactionManager = TransactionManager(),
        TransactionAttributeSource = new AttributesTransactionAttributeSource()
    };

    [ObjectDef]
    public virtual TransactionAttributeSourceAdvisor TransactionAdvisor() => new(TransactionInterceptor());
    #endregion
}

public class OrderPlacementTests
{
    [Test]
    public void Code()
    {
        using var context = Start(typeof(ShopConfiguration));

        Check(context);
    }

    [Test]
    public void Xml()
    {
        using var context = new XmlApplicationContext("file://~/Data/order-placement.xml");

        Check(context);
    }

    [Test]
    public void CodeWithoutXml()
    {
        using var context = Start(typeof(CodeOnlyConfiguration));

        Check(context);
    }

    [Test]
    public void AdviceInXml()
    {
        using var context = new XmlApplicationContext("file://~/Data/order-placement.xml", "file://~/Data/transaction-advice.xml");
        var ado = CreateTables(context);
        var stock = context.GetObject<IStockService>();

        Assert.That(() => stock.Take("tea", fail: true), Throws.InvalidOperationException);
        Assert.That(Stock(ado), Is.EqualTo(1));

        stock.Take("tea", fail: false);
        Assert.That(Stock(ado), Is.Zero);

        // "Count*" is closer than "*".
        Assert.That(stock.CountUsesTransaction(), Is.False);
    }

    private static CodeConfigApplicationContext Start(Type configuration)
    {
        var context = new CodeConfigApplicationContext();
        context.ScanWithTypeFilter(type => type == configuration);
        context.Refresh();
        return context;
    }

    private static AdoTemplate CreateTables(IApplicationContext context)
    {
        var ado = context.GetObject<AdoTemplate>();
        ado.ExecuteNonQuery(CommandType.Text, """
            drop table if exists orders;
            drop table if exists product;
            create table orders(id integer primary key, product text);
            create table product(name text primary key, stock integer check (stock >= 0));
            insert into product values ('tea', 1);
            """);
        return ado;
    }

    private static void Check(IApplicationContext context)
    {
        var ado = CreateTables(context);
        var orders = context.GetObject<IOrderService>();

        orders.Place("tea");
        Assert.That(() => orders.Place("tea"), Throws.InstanceOf<DataIntegrityViolationException>());

        // The second order was inserted, and undone.
        Assert.That(ado.ExecuteScalar(CommandType.Text, "select count(*) from orders"), Is.EqualTo(1));
        Assert.That(Stock(ado), Is.Zero);
    }

    private static object Stock(AdoTemplate ado) => ado.ExecuteScalar(CommandType.Text, "select stock from product");
}
