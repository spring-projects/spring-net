using NUnit.Framework;
using Spring.Aop.Framework.AutoProxy;
using Spring.Aop.Support;
using Spring.Aspects;
using Spring.Context;
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Transaction;
using Spring.Transaction.Interceptor;
using Spring.Transaction.Support;

namespace Shop.Purchases;

public interface ITransfer
{
    void Run();
}

public class Transfer : ITransfer
{
    public int Failures { get; set; } = 2;

    [Transaction]
    public void Run()
    {
        if (Failures-- > 0)
        {
            throw new TimeoutException();
        }
    }
}

public class CountingTransactionManager : IPlatformTransactionManager
{
    public List<string> Calls { get; } = [];

    public ITransactionStatus GetTransaction(ITransactionDefinition definition)
    {
        Calls.Add("begin");
        return new DefaultTransactionStatus(new object(), true, false, false, false, null);
    }

    public void Commit(ITransactionStatus transactionStatus) => Calls.Add("commit");

    public void Rollback(ITransactionStatus transactionStatus) => Calls.Add("rollback");
}

public abstract class RetryConfiguration
{
    [ObjectDef(Names = "transactionManager")]
    public virtual CountingTransactionManager TransactionManager() => new();

    [ObjectDef]
    public virtual ITransfer Transfer() => new Transfer();

    [ObjectDef]
    public virtual DefaultAdvisorAutoProxyCreator AutoProxy() => new();

    #region auto-proxy-retry-transaction
    [ObjectDef]
    public virtual RetryAdvice Retry() => new()
    {
        RetryExpression = "on exception name TimeoutException retry 3x delay 100ms"
    };

    // Outside of the transaction, whose advisor has no order.
    [ObjectDef]
    public virtual DefaultPointcutAdvisor RetryAdvisor()
        => new(new AttributeMatchMethodPointcut(typeof(TransactionAttribute)), Retry()) { Order = 1 };
    #endregion
}

[Configuration]
public class OneCreatorConfiguration : RetryConfiguration
{
    [ObjectDef]
    public virtual TransactionInterceptor TransactionInterceptor() => new()
    {
        TransactionManager = TransactionManager(),
        TransactionAttributeSource = new AttributesTransactionAttributeSource()
    };

    [ObjectDef]
    public virtual TransactionAttributeSourceAdvisor TransactionAdvisor() => new(TransactionInterceptor());
}

// <tx:attribute-driven> brings a creator of its own.
[Configuration]
[ImportResource("file://~/Data/transaction-aspect.xml")]
public class TwoCreatorsConfiguration : RetryConfiguration;

public class TransactionsAndAspectsTests
{
    private static readonly string[] s_oneTransactionForEachAttempt = ["begin", "rollback", "begin", "rollback", "begin", "commit"];

    [Test]
    public void Code()
    {
        using var context = Start(typeof(OneCreatorConfiguration));

        Assert.That(Run(context), Is.EqualTo(s_oneTransactionForEachAttempt));
    }

    [Test]
    public void Xml()
    {
        using var context = new XmlApplicationContext("file://~/Data/retry-transaction-objects.xml", "file://~/Data/retry-transaction.xml");

        Assert.That(Run(context), Is.EqualTo(s_oneTransactionForEachAttempt));
    }

    [Test]
    public void TheOrderDoesNotCountBetweenTwoCreators()
    {
        using var context = Start(typeof(TwoCreatorsConfiguration));

        Assert.That(Run(context), Is.EqualTo(new[] { "begin", "commit" }), "all attempts in one transaction");
    }

    private static List<string> Run(IApplicationContext context)
    {
        context.GetObject<ITransfer>().Run();
        return context.GetObject<CountingTransactionManager>().Calls;
    }

    private static CodeConfigApplicationContext Start(Type configuration)
    {
        var context = new CodeConfigApplicationContext();
        context.ScanWithTypeFilter(type => type == configuration);
        context.Refresh();
        return context;
    }
}
