using System.Transactions;
using NUnit.Framework;
using Spring.Data.Core;
using Spring.Transaction.Support;

namespace Shop.Tests;

public class DistributedTransactionTests
{
    // A second database connection asks for a transaction that MSDTC coordinates. Modern .NET refuses unless the
    // application sets TransactionManager.ImplicitDistributedTransactions, and only Windows can do it at all.
    [Test]
    public void NeedOptInOnModernDotNet()
    {
        var template = new TransactionTemplate(new TxScopeTransactionManager());

        template.Execute(status =>
        {
            Assert.That(Transaction.Current, Is.Not.Null);
            Assert.That(() => TransactionInterop.GetTransmitterPropagationToken(Transaction.Current), Throws.InstanceOf<NotSupportedException>());
            status.SetRollbackOnly();
            return null;
        });
    }
}
