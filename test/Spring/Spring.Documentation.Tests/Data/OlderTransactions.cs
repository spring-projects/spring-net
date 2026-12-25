using NUnit.Framework;
using Shop.Tests;
using Spring.Context.Support;
using Spring.Objects.Factory;
using Spring.Transaction.Interceptor;
using AdoTemplate = Spring.Data.Generic.AdoTemplate;
using IsolationLevel = System.Data.IsolationLevel;

namespace Shop.OlderTransactions;

public interface IOrderService
{
    void Place(string product);
    void PlaceAll(params string[] products);
}

public class OrderService(AdoTemplate ado) : IOrderService
{
    public void Place(string product) => PlaceAll(product);

    public void PlaceAll(params string[] products)
    {
        foreach (var product in products)
        {
            ado.Insert(product ?? throw new ArgumentNullException(nameof(products)));
        }
    }
}

public class OlderTransactionTests
{
    [Test]
    public void ProxyFactoryObject()
    {
        var ado = SampleTransactions.CreateTable("older-transactions.db");
        using var context = new XmlApplicationContext("file://~/Data/older-transactions.xml");
        var orders = context.GetObject<IOrderService>("orderService");

        orders.PlaceAll("tea", "milk");
        Assert.That(() => orders.PlaceAll("coffee", null), Throws.ArgumentNullException);

        Assert.That(ado.Entries(), Is.EqualTo(new[] { "milk", "tea" }));
    }

    [Test]
    public void TheFormatOfAnAttribute()
    {
        var attribute = Parse("PROPAGATION_REQUIRES_NEW,ISOLATION_SERIALIZABLE,timeout_30,-ArgumentException,+TimeoutException");

        Assert.That(attribute.PropagationBehavior, Is.EqualTo(Spring.Transaction.TransactionPropagation.RequiresNew));
        Assert.That(attribute.TransactionIsolationLevel, Is.EqualTo(IsolationLevel.Serializable));
        Assert.That(attribute.TransactionTimeout, Is.EqualTo(30));
        Assert.That(attribute.RollbackOn(new ArgumentNullException()));
        Assert.That(attribute.RollbackOn(new TimeoutException()), Is.False);

        Assert.That(() => Parse("PROPAGATION_REQUIRED,nonsense"), Throws.ArgumentException);
    }

    // The text is wrong or not known, and there is no error.
    [TestCase("ISOLATION_SERIALISABLE")]
    [TestCase("ISOLATION_SNAPSHOT")]
    [TestCase("ISOLATION_REPEATABLE_READ")]
    public void AnUnknownIsolationLevelIsReadCommitted(string level) =>
        Assert.That(Parse("PROPAGATION_REQUIRED," + level).TransactionIsolationLevel, Is.EqualTo(IsolationLevel.ReadCommitted));

    [Test]
    public void KnownIsolationLevels()
    {
        Assert.That(Parse("PROPAGATION_REQUIRED,ISOLATION_READUNCOMMITTED").TransactionIsolationLevel, Is.EqualTo(IsolationLevel.ReadUncommitted));
        Assert.That(Parse("PROPAGATION_REQUIRED,ISOLATION_REPEATABLEREAD").TransactionIsolationLevel, Is.EqualTo(IsolationLevel.RepeatableRead));
    }

    [Test]
    public void AMistakeStopsTheContainer() => Assert.That(
        () => new XmlApplicationContext("file://~/Data/older-transactions-mistake.xml"), Throws.TypeOf<ObjectCreationException>());

    private static ITransactionAttribute Parse(string text)
    {
        var editor = new TransactionAttributeEditor();
        editor.SetAsText(text);
        return editor.Value;
    }
}
