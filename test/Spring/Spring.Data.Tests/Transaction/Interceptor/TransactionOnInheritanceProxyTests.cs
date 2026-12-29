using FakeItEasy;
using NUnit.Framework;
using Spring.Aop.Framework.AutoProxy;
using Spring.Objects.Factory.Support;

namespace Spring.Transaction.Interceptor;

/// <summary>
/// Transactions of the virtual methods behind the proxy of <see cref="InheritanceBasedAopConfigurer"/>. The pointcut
/// and the interceptor have to ask the attribute source about the same class.
/// </summary>
[TestFixture]
public class TransactionOnInheritanceProxyTests
{
    public interface IStore
    {
        void Save();

        [Transaction(TransactionPropagation.Mandatory)]
        void Delete();
    }

    public class Store : IStore
    {
        public virtual void Save()
        {
        }

        public virtual void Delete()
        {
        }
    }

    public class DerivedStore : Store;

    private IPlatformTransactionManager _transactions;
    private List<TransactionPropagation> _begun;

    [SetUp]
    public void Record()
    {
        _begun = [];
        _transactions = A.Fake<IPlatformTransactionManager>();
        A.CallTo(() => _transactions.GetTransaction(A<ITransactionDefinition>._))
            .Invokes((ITransactionDefinition definition) => _begun.Add(definition.PropagationBehavior));
    }

    [Test]
    public void AnAttributeOnTheInterfaceAppliesToAVirtualMethod()
    {
        Create(typeof(Store), new AttributesTransactionAttributeSource()).Delete();

        Assert.That(_begun, Is.EqualTo(new[] { TransactionPropagation.Mandatory }));
    }

    [Test]
    public void AMethodMapThatNamesTheMethodOfTheInterfaceApplies()
    {
        Create(typeof(Store), Map(typeof(IStore))).Save();

        Assert.That(_begun, Is.EqualTo(new[] { TransactionPropagation.Required }));
    }

    [Test]
    public void AMethodMapThatNamesTheMethodOfABaseClassApplies()
    {
        Create(typeof(DerivedStore), Map(typeof(Store))).Save();

        Assert.That(_begun, Is.EqualTo(new[] { TransactionPropagation.Required }));
    }

    private static MethodMapTransactionAttributeSource Map(Type type)
    {
        MethodMapTransactionAttributeSource source = new();
        source.AddTransactionalMethod(type.GetMethod(nameof(IStore.Save)), new DefaultTransactionAttribute(TransactionPropagation.Required));
        return source;
    }

    private IStore Create(Type type, ITransactionAttributeSource source)
    {
        DefaultListableObjectFactory factory = new();
        TransactionInterceptor interceptor = new() { TransactionManager = _transactions, TransactionAttributeSource = source };
        factory.RegisterSingleton("transaction", interceptor);
        factory.RegisterObjectDefinition("store", new RootObjectDefinition(type));

        InheritanceBasedAopConfigurer configurer = new()
        {
            ObjectNames = new[] { "store" },
            InterceptorNames = ["transaction"],
            // the virtual methods of a base class count, too
            ProxyDeclaredMembersOnly = false,
            ObjectFactory = factory
        };
        configurer.PostProcessObjectFactory(factory);

        return (IStore) factory.GetObject("store");
    }
}
