#if NET
using FakeItEasy;
using NUnit.Framework;
using Spring.Aop.Framework;

namespace Spring.Transaction.Interceptor;

/// <summary>
/// <see cref="TransactionProxyFactoryObject"/> with a target that has an interface with a static abstract member.
/// </summary>
[TestFixture]
public class TransactionProxyOfStaticInterfaceMembersTests
{
    public interface IKinded
    {
        static abstract string Kind { get; }
    }

    public interface IStore
    {
        void Save();
    }

    public class Store : IStore, IKinded
    {
        static string IKinded.Kind => "store";

        public void Save()
        {
        }
    }

    [Test]
    public void ProxiesTheOtherInterfacesThatItFindsOnTheTarget()
    {
        IPlatformTransactionManager transactions = A.Fake<IPlatformTransactionManager>();

        object proxy = CreateProxy(transactions, proxyInterfaces: null);

        Assert.That(proxy, Is.Not.InstanceOf(typeof(IKinded)));
        ((IStore) proxy).Save();
        A.CallTo(() => transactions.GetTransaction(A<ITransactionDefinition>._)).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void ANamedInterfaceThatTheProxyCannotImplementIsAnError()
    {
        string[] proxyInterfaces = [typeof(IStore).AssemblyQualifiedName, typeof(IKinded).AssemblyQualifiedName];

        Assert.That(() => CreateProxy(A.Fake<IPlatformTransactionManager>(), proxyInterfaces),
            Throws.TypeOf<AopConfigException>().With.Message.Contains("IKinded"));
    }

    private static object CreateProxy(IPlatformTransactionManager transactions, string[] proxyInterfaces)
    {
        TransactionProxyFactoryObject factory = new()
        {
            PlatformTransactionManager = transactions,
            TransactionAttributeSource = new MatchAlwaysTransactionAttributeSource(),
            Target = new Store()
        };
        if (proxyInterfaces != null)
        {
            factory.ProxyInterfaces = proxyInterfaces;
        }

        factory.AfterPropertiesSet();
        return factory.GetObject();
    }
}
#endif
