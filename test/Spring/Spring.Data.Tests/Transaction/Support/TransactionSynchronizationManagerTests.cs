using System.Collections;
using FakeItEasy;
using NUnit.Framework;
using Spring.Core;
using Spring.Util;

namespace Spring.Transaction.Support;

[TestFixture]
public class TransactionSynchronizationManagerTests
{
    [SetUp]
    public void Init()
    {
        if (TransactionSynchronizationManager.SynchronizationActive)
        {
            TransactionSynchronizationManager.ClearSynchronization();
        }
    }

    [TearDown]
    public void Destory()
    {
        if (TransactionSynchronizationManager.SynchronizationActive)
        {
            TransactionSynchronizationManager.ClearSynchronization();
        }
    }

    [Test]
    public void SynchronizationsInvalid()
    {
        IList temp;
        Assert.Throws<InvalidOperationException>(() => temp = TransactionSynchronizationManager.Synchronizations);
    }

    [Test]
    public void InitSynchronizationsInvalid()
    {
        TransactionSynchronizationManager.InitSynchronization();
        Assert.Throws<InvalidOperationException>(() => TransactionSynchronizationManager.InitSynchronization());
    }

    [Test]
    public void SynchronizationsClearInvalid()
    {
        Assert.Throws<InvalidOperationException>(() => TransactionSynchronizationManager.ClearSynchronization());
    }

    [Test]
    public void RegisterSyncsInvalid()
    {
        Assert.Throws<InvalidOperationException>(() => TransactionSynchronizationManager.RegisterSynchronization(A.Fake<ITransactionSynchronization>()));
    }

    /// <summary>
    /// The job store of Quartz asks for its connection inside an async method. On .NET Framework, data of the thread that is
    /// created there is gone when the method returns.
    /// </summary>
    [Test]
    public void AResourceThatAnAsyncMethodBindsStaysBound()
    {
        object key = new object();
        object resource = new object();
        TransactionSynchronizationManager.InitSynchronization();

        BindAsync(key, resource).GetAwaiter().GetResult();

        Assert.That(TransactionSynchronizationManager.GetResource(key), Is.SameAs(resource));
        Assert.That(TransactionSynchronizationManager.UnbindResource(key), Is.SameAs(resource));
    }

    private static async Task BindAsync(object key, object resource)
    {
        TransactionSynchronizationManager.BindResource(key, resource);
        await Task.CompletedTask;
    }

    [Test]
    public void AResourceOutlivesTheSynchronization()
    {
        object key = new object();
        TransactionSynchronizationManager.InitSynchronization();
        TransactionSynchronizationManager.BindResource(key, "resource");

        TransactionSynchronizationManager.ClearSynchronization();

        Assert.That(TransactionSynchronizationManager.UnbindResource(key), Is.EqualTo("resource"));
        Assert.That(TransactionSynchronizationManager.ResourceDictionary, Is.Empty);
    }

    [Test]
    public void SynchronizationsLifeCycle()
    {
        TransactionSynchronizationManager.InitSynchronization();
        IList syncs = TransactionSynchronizationManager.Synchronizations;
        Assert.That(syncs.Count, Is.EqualTo(0));
        TransactionSynchronizationManager.RegisterSynchronization(A.Fake<ITransactionSynchronization>());
        syncs = TransactionSynchronizationManager.Synchronizations;
        Assert.That(syncs.Count, Is.EqualTo(1));
        TransactionSynchronizationManager.ClearSynchronization();
    }

    [Test(Description = "http://jira.springframework.org/browse/SPRNET-1160")]
    public void SynchronizationsExecuteInOrderOfRegistration()
    {
        TransactionSynchronizationManager.InitSynchronization();

        try
        {
            // expect syncs to be run A, B, C, D, E since all have order '1'
            TransactionSynchronizationManager.RegisterSynchronization(new Sync("A", 1));
            TransactionSynchronizationManager.RegisterSynchronization(new Sync("B", 1));
            TransactionSynchronizationManager.RegisterSynchronization(new Sync("C", 1));
            TransactionSynchronizationManager.RegisterSynchronization(new Sync("D", 1));
            TransactionSynchronizationManager.RegisterSynchronization(new Sync("E", 1));

            // simulate what APTM does
            Sync[] syncs = (Sync[]) CollectionUtils.ToArray(TransactionSynchronizationManager.Synchronizations, typeof(Sync));
            Assert.That(syncs[0].Name, Is.EqualTo("A"));
            Assert.That(syncs[1].Name, Is.EqualTo("B"));
            Assert.That(syncs[2].Name, Is.EqualTo("C"));
            Assert.That(syncs[3].Name, Is.EqualTo("D"));
            Assert.That(syncs[4].Name, Is.EqualTo("E"));
        }
        finally
        {
            TransactionSynchronizationManager.ClearSynchronization();
        }
    }

    private class Sync : TransactionSynchronizationAdapter, IOrdered
    {
        private readonly string name;
        private readonly int order;

        public Sync(string name, int order)
        {
            this.name = name;
            this.order = order;
        }

        public int Order
        {
            get { return order; }
        }

        public string Name
        {
            get { return name; }
        }

        public override string ToString()
        {
            return name;
        }
    }
}
