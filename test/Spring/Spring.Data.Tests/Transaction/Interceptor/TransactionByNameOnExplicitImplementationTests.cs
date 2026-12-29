using System.Collections.Specialized;
using System.Reflection;
using NUnit.Framework;
using Spring.Context.Support;
using Spring.Core.IO;
using Spring.Objects.Factory.Xml;

namespace Spring.Transaction.Interceptor;

/// <summary>
/// Transactions by method name for methods that implement an interface explicitly, whose names have the interface
/// in front.
/// </summary>
[TestFixture]
public class TransactionByNameOnExplicitImplementationTests
{
    private static readonly ITransactionAttribute s_first = new DefaultTransactionAttribute(TransactionPropagation.Mandatory);
    private static readonly ITransactionAttribute s_second = new DefaultTransactionAttribute(TransactionPropagation.Supports);

    [TestCase("Count")]
    [TestCase("Cou*")]
    [TestCase("*unt")]
    public void NameSourceMatches(string name)
    {
        var source = new NameMatchTransactionAttributeSource();
        source.AddTransactionMethod(name, s_first);

        Assert.That(source.ReturnTransactionAttribute(Explicit<Shelf>("Count"), typeof(Shelf)), Is.SameAs(s_first));
        Assert.That(source.ReturnTransactionAttribute(Explicit<Shelf>("Add"), typeof(Shelf)), Is.Null);
    }

    [TestCase("Count", "*.IShelf.Count", TestName = "An exact name in the interface beats a longer wildcard of the full name")]
    [TestCase("*Tests.IShelf.Count", "Cou*", TestName = "The longer wildcard of the full name wins")]
    [TestCase("*Count", "Cou*", TestName = "The longer wildcard of the name in the interface wins")]
    public void NameSourceTakesTheBestMatch(string winner, string other)
    {
        var source = new NameMatchTransactionAttributeSource();
        source.AddTransactionMethod(winner, s_first);
        source.AddTransactionMethod(other, s_second);

        Assert.That(source.ReturnTransactionAttribute(Explicit<Shelf>("Count"), typeof(Shelf)), Is.SameAs(s_first));
    }

    [Test]
    public void NameSourceTakesTheExactFullNameFirst()
    {
        var source = new NameMatchTransactionAttributeSource();
        source.AddTransactionMethod(Explicit<Shelf>("Count").Name, s_first);
        source.AddTransactionMethod("Count", s_second);

        Assert.That(source.ReturnTransactionAttribute(Explicit<Shelf>("Count"), typeof(Shelf)), Is.SameAs(s_first));
    }

    [Test]
    public void NameSourceMatchesAPublicMethodAsBefore()
    {
        var source = new NameMatchTransactionAttributeSource();
        source.AddTransactionMethod("*.Count", s_first);

        Assert.That(source.ReturnTransactionAttribute(typeof(Public).GetMethod(nameof(Public.Count)), typeof(Public)), Is.Null);
    }

    [TestCase(typeof(Shelf), "Count")]
    [TestCase(typeof(Shelf), "Cou*")]
    [TestCase(typeof(Shelf), "*unt")]
    [TestCase(typeof(IShelf), "Count")]
    public void MethodMapMatches(Type configured, string name)
    {
        var source = new MethodMapTransactionAttributeSource();
        source.AddTransactionalMethod(configured, name, s_first);

        Assert.That(source.ReturnTransactionAttribute(Explicit<Shelf>("Count"), typeof(Shelf)), Is.SameAs(s_first));
        Assert.That(source.ReturnTransactionAttribute(Explicit<Shelf>("Add"), typeof(Shelf)), Is.Null);
    }

    [Test]
    public void MethodMapMatchesAnInheritedMethod()
    {
        var source = new MethodMapTransactionAttributeSource();
        source.AddTransactionalMethod(typeof(DerivedShelf), "Count", s_first);

        MethodInfo method = typeof(DerivedShelf).GetInterfaceMap(typeof(IShelf)).TargetMethods[0];
        Assert.That(source.ReturnTransactionAttribute(method, typeof(DerivedShelf)), Is.SameAs(s_first));
    }

    [TestCase(typeof(Store))]
    [TestCase(typeof(IStore<int>))]
    public void MethodMapMatchesAGenericInterface(Type configured)
    {
        var source = new MethodMapTransactionAttributeSource();
        source.AddTransactionalMethod(configured, "Count", s_first);

        MethodInfo method = typeof(Store).GetInterfaceMap(typeof(IStore<int>)).TargetMethods[0];
        Assert.That(source.ReturnTransactionAttribute(method, typeof(Store)), Is.SameAs(s_first));
    }

    [TestCase(typeof(Shelf), "Count", "*Count*")]
    [TestCase(typeof(Shelf), "Count", "Cou*")]
    [TestCase(typeof(Shelf), "*Count", "Cou*")]
    [TestCase(typeof(Shelf), "Cou*", "*")]
    [TestCase(typeof(Shelf), "*.IShelf.Count", "Cou*")]
    [TestCase(typeof(Public), "Count", "*Count*")]
    [TestCase(typeof(Public), "Count", "Cou*")]
    [TestCase(typeof(Public), "*Count", "Cou*")]
    [TestCase(typeof(Public), "Cou*", "*")]
    [TestCase(typeof(IShelf), "Count", "Cou*")]
    public void MethodMapTakesTheMostSpecificName(Type configured, string winner, string other)
    {
        MethodInfo method = configured == typeof(Public) ? typeof(Public).GetMethod(nameof(Public.Count)) : Explicit<Shelf>("Count");
        Type target = method.DeclaringType;

        foreach (bool winnerFirst in new[] { true, false })
        {
            var source = new MethodMapTransactionAttributeSource();
            source.AddTransactionalMethod(configured, winnerFirst ? winner : other, winnerFirst ? s_first : s_second);
            source.AddTransactionalMethod(configured, winnerFirst ? other : winner, winnerFirst ? s_second : s_first);

            Assert.That(source.ReturnTransactionAttribute(method, target), Is.SameAs(s_first),
                winnerFirst ? "winner first" : "winner last");
        }
    }

    [TestCase(typeof(Shelf))]
    [TestCase(typeof(Public))]
    public void MethodMapTakesTheLaterOfTwoNamesOfTheSameLength(Type type)
    {
        MethodInfo method = type == typeof(Public) ? typeof(Public).GetMethod(nameof(Public.Count)) : Explicit<Shelf>("Count");

        foreach (var (earlier, later) in new[] { ("Cou*", "*unt"), ("*unt", "Cou*") })
        {
            var source = new MethodMapTransactionAttributeSource();
            source.AddTransactionalMethod(type, earlier, s_first);
            source.AddTransactionalMethod(type, later, s_second);

            Assert.That(source.ReturnTransactionAttribute(method, type), Is.SameAs(s_second), later + " added last");
        }
    }

    [TestCase(typeof(Shelf))]
    [TestCase(typeof(Public))]
    public void MethodMapKeepsTheAttributeOfAMethodThatWasAddedItself(Type type)
    {
        MethodInfo method = type == typeof(Public) ? typeof(Public).GetMethod(nameof(Public.Count)) : Explicit<Shelf>("Count");
        var source = new MethodMapTransactionAttributeSource();

        source.AddTransactionalMethod(method, s_first);
        source.AddTransactionalMethod(type, "*", s_second);

        Assert.That(source.ReturnTransactionAttribute(method, type), Is.SameAs(s_first));
    }

    [TestCase(typeof(Shelf))]
    [TestCase(typeof(Public))]
    public void MethodMapKeepsTheFirstAttributeOfARepeatedName(Type type)
    {
        MethodInfo method = type == typeof(Public) ? typeof(Public).GetMethod(nameof(Public.Count)) : Explicit<Shelf>("Count");
        var source = new MethodMapTransactionAttributeSource();

        source.AddTransactionalMethod(type, "Count", s_first);
        source.AddTransactionalMethod(type, "Count", s_second);

        Assert.That(source.ReturnTransactionAttribute(method, type), Is.SameAs(s_first));
    }

    [Test]
    public void TransactionProxyFactoryObjectBeginsATransaction()
    {
        var transactions = new CallCountingTransactionManager();
        var factory = new TransactionProxyFactoryObject
        {
            Target = new Shelf(),
            PlatformTransactionManager = transactions,
            TransactionAttributes = new NameValueCollection { { "Cou*", "PROPAGATION_REQUIRED" } }
        };
        factory.AfterPropertiesSet();
        var shelf = (IShelf) factory.GetObject();

        shelf.Count();
        shelf.Add();

        Assert.That(transactions.begun, Is.EqualTo(1));
    }

    [TestCase("Count")]
    [TestCase("Cou*")]
    public void TxAdviceWithAnAutoProxyBeginsATransaction(string name)
    {
        string assembly = typeof(Shelf).Assembly.GetName().Name;
        string xml = $"""
                      <objects xmlns="http://www.springframework.net" xmlns:tx="http://www.springframework.net/tx">
                        <object id="transactionManager" type="{typeof(CallCountingTransactionManager).FullName}, {assembly}" />
                        <tx:advice id="txAdvice" transaction-manager="transactionManager">
                          <tx:attributes>
                            <tx:method name="{name}" />
                          </tx:attributes>
                        </tx:advice>
                        <object type="Spring.Aop.Framework.AutoProxy.DefaultAdvisorAutoProxyCreator, Spring.Aop" />
                        <object type="Spring.Transaction.Interceptor.TransactionAttributeSourceAdvisor, Spring.Data">
                          <constructor-arg ref="txAdvice" />
                        </object>
                        <object id="shelf" type="{typeof(Shelf).FullName}, {assembly}" />
                      </objects>
                      """;
        using var context = new GenericApplicationContext();
        new XmlObjectDefinitionReader(context).LoadObjectDefinitions(new StringResource(xml));
        context.Refresh();
        var shelf = (IShelf) context.GetObject("shelf");

        shelf.Count();
        shelf.Add();

        Assert.That(((CallCountingTransactionManager) context.GetObject("transactionManager")).begun, Is.EqualTo(1));
    }

    private static MethodInfo Explicit<T>(string name)
    {
        InterfaceMapping map = typeof(T).GetInterfaceMap(typeof(IShelf));
        return map.TargetMethods[Array.FindIndex(map.InterfaceMethods, m => m.Name == name)];
    }

    public interface IShelf
    {
        void Count();
        void Add();
    }

    public class Shelf : IShelf
    {
        void IShelf.Count()
        {
        }

        void IShelf.Add()
        {
        }
    }

    public class DerivedShelf : Shelf;

    public class Public
    {
        public void Count()
        {
        }
    }

    public interface IStore<T>
    {
        T Count();
    }

    public class Store : IStore<int>
    {
        int IStore<int>.Count() => 1;
    }
}
