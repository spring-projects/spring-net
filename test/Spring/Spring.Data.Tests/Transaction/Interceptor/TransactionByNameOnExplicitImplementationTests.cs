using System.Collections.Specialized;
using System.Reflection;
using System.Reflection.Emit;
using NUnit.Framework;
using Spring.Context.Support;
using Spring.Core.IO;
using Spring.Objects.Factory.Xml;
using Spring.Util;

namespace Spring.Transaction.Interceptor;

/// <summary>
/// Transactions by method name for methods that implement an interface explicitly, whose names have the interface
/// in front. The classes of F# and Visual Basic are emitted here, as those compilers write them.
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

    [Test]
    public void NameSourceMatchesOtherLanguages([Values] Language language, [Values("Count", "Cou*")] string name)
    {
        Type type = Compile(language);
        var source = new NameMatchTransactionAttributeSource();
        source.AddTransactionMethod(name, s_first);

        Assert.That(source.ReturnTransactionAttribute(Implementation(type, "Count"), type), Is.SameAs(s_first));
        Assert.That(source.ReturnTransactionAttribute(Implementation(type, "Add"), type), Is.Null);
    }

    [Test]
    public void MethodMapMatchesOtherLanguages(
        [Values] Language language, [Values("Count", "Cou*")] string name, [Values] bool byInterface)
    {
        Type type = Compile(language);
        var source = new MethodMapTransactionAttributeSource();
        source.AddTransactionalMethod(byInterface ? typeof(IShelf) : type, name, s_first);

        Assert.That(source.ReturnTransactionAttribute(Implementation(type, "Count"), type), Is.SameAs(s_first));
        Assert.That(source.ReturnTransactionAttribute(Implementation(type, "Add"), type), Is.Null);
    }

    // Visual Basic lets one method implement several
    [Test]
    public void AMethodGetsTheAttributeOfEachOfItsNames([Values("Count", "Add")] string name, [Values] bool methodMap)
    {
        Type type = Compile(Language.VisualBasic, oneMethod: true);
        ITransactionAttributeSource source;
        if (methodMap)
        {
            var map = new MethodMapTransactionAttributeSource();
            map.AddTransactionalMethod(type, name, s_first);
            source = map;
        }
        else
        {
            var names = new NameMatchTransactionAttributeSource();
            names.AddTransactionMethod(name, s_first);
            source = names;
        }

        Assert.That(source.ReturnTransactionAttribute(Implementation(type, name), type), Is.SameAs(s_first));
    }

    [Test]
    public void NameSourceTakesTheExactNameInTheInterfaceBeforeAWildcardOfTheOwnName()
    {
        Type type = Compile(Language.VisualBasic);
        var source = new NameMatchTransactionAttributeSource();
        source.AddTransactionMethod("Count", s_first);
        source.AddTransactionMethod("Tally*", s_second);

        Assert.That(source.ReturnTransactionAttribute(Implementation(type, "Count"), type), Is.SameAs(s_first));
        Assert.That(source.ReturnTransactionAttribute(Implementation(type, "Add"), type), Is.SameAs(s_second));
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

    private static MethodInfo Explicit<T>(string name) => Implementation(typeof(T), name);

    private static MethodInfo Implementation(Type type, string name)
    {
        InterfaceMapping map = type.GetInterfaceMap(typeof(IShelf));
        return map.TargetMethods[Array.FindIndex(map.InterfaceMethods, m => m.Name == name)];
    }

    // A class that implements IShelf with virtual methods that aren't public. F# names them with the interface in front
    // and doesn't always make them final; Visual Basic takes any name, and one method can implement both.
    private static Type Compile(Language language, bool oneMethod = false)
    {
        TypeBuilder type = DynamicCodeManager.GetModuleBuilder("Spring.Data.Tests.OtherLanguages")
            .DefineType($"Shop{Guid.NewGuid():N}.Shelf", TypeAttributes.Public, typeof(object), [typeof(IShelf)]);
        MethodAttributes attributes = language == Language.VisualBasicFriend ? MethodAttributes.Assembly : MethodAttributes.Private;
        attributes |= MethodAttributes.HideBySig | MethodAttributes.NewSlot | MethodAttributes.Virtual;

        MethodBuilder body = null;
        int number = 0;
        foreach (MethodInfo method in typeof(IShelf).GetMethods())
        {
            if (body == null || !oneMethod)
            {
                string name = language == Language.FSharp
                    ? $"{typeof(IShelf).FullName!.Replace('+', '.')}.{method.Name}"
                    : $"Tally{number++}";
                body = type.DefineMethod(name, attributes, typeof(void), Type.EmptyTypes);
                body.GetILGenerator().Emit(OpCodes.Ret);
            }

            type.DefineMethodOverride(body, method);
        }

        type.DefineDefaultConstructor(MethodAttributes.Public);
        return type.CreateTypeInfo();
    }

    public enum Language
    {
        FSharp,
        VisualBasic,
        VisualBasicFriend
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
