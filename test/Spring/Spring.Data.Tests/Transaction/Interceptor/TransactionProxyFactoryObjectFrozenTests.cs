using NUnit.Framework;
using Spring.Aop.Framework;

namespace Spring.Transaction.Interceptor;

/// <summary>
/// A <see cref="TransactionProxyFactoryObject"/> with IsFrozen makes a frozen proxy.
/// </summary>
[TestFixture]
public class TransactionProxyFactoryObjectFrozenTests
{
    public interface IOrders
    {
        [Transaction] void Save();
    }

    public class Orders : IOrders
    {
        public virtual void Save()
        {
        }
    }

    [Test]
    public void MakesAFrozenProxyThatBeginsTransactions([Values] bool namedInterfaces)
    {
        CallCountingTransactionManager transactions = new();
        TransactionProxyFactoryObject factory = new()
        {
            Target = new Orders(),
            PlatformTransactionManager = transactions,
            TransactionAttributeSource = new AttributesTransactionAttributeSource(),
            IsFrozen = true
        };
        if (namedInterfaces)
        {
            factory.ProxyInterfaces = [typeof(IOrders).AssemblyQualifiedName];
        }

        factory.AfterPropertiesSet();
        IOrders proxy = (IOrders) factory.GetObject();
        proxy.Save();

        Assert.That(((IAdvised) proxy).IsFrozen, Is.True);
        Assert.That(transactions.commits, Is.EqualTo(1));
    }
}
