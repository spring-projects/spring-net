using System.Reflection;
using FakeItEasy;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using Spring.Context.Support;
using Spring.Core.IO;
using Spring.Objects.Factory.Xml;

namespace Spring.Transaction.Interceptor;

/// <summary>
/// <see cref="TransactionAttribute"/> on an interface or on its methods, behind each kind of proxy.
/// </summary>
[TestFixture]
public class TransactionOnInterfaceTests
{
    public interface IOnMethod
    {
        [Transaction] void Save();
        void Nothing();
    }

    public class OnMethod : IOnMethod
    {
        public virtual void Save()
        {
        }

        public virtual void Nothing()
        {
        }
    }

    [Transaction]
    public interface IOnInterface
    {
        void Save();
        [Transaction(TransactionPropagation.Mandatory)] void Special();
    }

    public class OnInterface : IOnInterface
    {
        public virtual void Save()
        {
        }

        public virtual void Special()
        {
        }

        public virtual void NotOnTheInterface()
        {
        }
    }

    [Transaction(TransactionPropagation.RequiresNew)]
    public class OnClass : IOnMethod, IOnInterface
    {
        [Transaction(TransactionPropagation.Supports)]
        public virtual void Save()
        {
        }

        public virtual void Nothing()
        {
        }

        public virtual void Special()
        {
        }
    }

    public class Explicit : IOnMethod
    {
        void IOnMethod.Save()
        {
        }

        void IOnMethod.Nothing()
        {
        }
    }

    [Transaction(TransactionPropagation.RequiresNew)]
    public class ExplicitWithClassAttribute : IOnMethod
    {
        [Transaction(TransactionPropagation.Supports)]
        void IOnMethod.Save()
        {
        }

        void IOnMethod.Nothing()
        {
        }
    }

    public interface IGeneric<T>
    {
        [Transaction] void Save(T item);
        [Transaction] void Convert<TOther>(T item, TOther other);
    }

    public class Generic : IGeneric<string>
    {
        public virtual void Save(string item)
        {
        }

        public virtual void Convert<TOther>(string item, TOther other)
        {
        }
    }

    public class ExplicitGeneric<T> : IGeneric<T>
    {
        void IGeneric<T>.Save(T item)
        {
        }

        void IGeneric<T>.Convert<TOther>(T item, TOther other)
        {
        }
    }

    [Transaction(TransactionPropagation.RequiresNew)]
    public interface IDerived : IOnMethod
    {
        void Own();
    }

    public class Derived : IDerived
    {
        public virtual void Save()
        {
        }

        public virtual void Nothing()
        {
        }

        public virtual void Own()
        {
        }
    }

    public class Overriding : OnMethod
    {
        public override void Save()
        {
        }
    }

    public interface ISameName
    {
        [Transaction(TransactionPropagation.Mandatory)] void Save();
    }

    public class TwoInterfaces : IOnMethod, ISameName
    {
        public virtual void Save()
        {
        }

        public virtual void Nothing()
        {
        }

        void ISameName.Save()
        {
        }
    }

    public interface IAsync
    {
        [Transaction] Task SaveAsync();
    }

    public class Async : IAsync
    {
        public int Calls { get; private set; }

        public virtual Task SaveAsync()
        {
            Calls++;
            return Task.CompletedTask;
        }
    }

    internal interface IHidden
    {
        [Transaction] void Save();
    }

    [Transaction]
    internal interface IHiddenType
    {
        void Load();
    }

    public class Hidden : IHidden, IHiddenType
    {
        private readonly List<string> _calls = [];

        public int Calls => _calls.Count;

        public void Save() => _calls.Add("save");

        public void Load() => _calls.Add("load");
    }

    public class HiddenExplicit : IHidden
    {
        void IHidden.Save()
        {
        }
    }

    public interface ITrim
    {
        [Transaction] void TrimExcess();
    }

    public interface IPlainTrim
    {
        void TrimExcess();
    }

    // List<T>.TrimExcess isn't virtual and is in another assembly, so the compiler adds a method that forwards to it.
    public class ForwardingList : List<string>, ITrim;

    public class PlainForwardingList : List<string>, IPlainTrim;

    public class HandWrittenList : List<string>, IPlainTrim
    {
        [Transaction(TransactionPropagation.Mandatory)]
        void IPlainTrim.TrimExcess()
        {
        }
    }

    public class ExplicitBesidePublic : IPlainTrim
    {
        [Transaction(TransactionPropagation.Mandatory)]
        public virtual void TrimExcess()
        {
        }

        void IPlainTrim.TrimExcess()
        {
        }
    }

    [Transaction]
    public class AttributeOnDerivedList : List<string>, IPlainTrim;

    public interface IConvertAll
    {
        [Transaction] List<TOutput> ConvertAll<TOutput>(Converter<string, TOutput> converter);
    }

    public class ConvertingList : List<string>, IConvertAll;

    public interface IWithProperty
    {
        string Name { get; [Transaction] set; }
    }

    public class WithProperty : IWithProperty
    {
        public virtual string Name { get; set; }
    }

    /// <summary>
    /// The ways to make a transactional proxy.
    /// </summary>
    public enum Way
    {
        AttributeDriven,
        AttributeDrivenProxyTargetType,
        DefaultAdvisorAutoProxyCreator,
        TransactionProxyFactoryObject,
        ProxyFactoryObject,
        ProxyFactoryObjectProxyTargetType
    }

    private XmlApplicationContext _context;
    private RecordingTransactionManager _transactions;

    [TearDown]
    public void TearDown() => _context?.Dispose();

    [Test]
    public void AMethodOfTheInterface([Values] Way way)
    {
        var service = Proxy<IOnMethod>(way, typeof(OnMethod));

        AssertTransaction(service.Save, TransactionPropagation.Required);
        AssertNoTransaction(service.Nothing);
    }

    [Test]
    public void TheInterfaceItself([Values] Way way)
    {
        var service = Proxy<IOnInterface>(way, typeof(OnInterface));

        AssertTransaction(service.Save, TransactionPropagation.Required);
        AssertTransaction(service.Special, TransactionPropagation.Mandatory);
        if (service is OnInterface proxyOfTheClass)
        {
            AssertNoTransaction(proxyOfTheClass.NotOnTheInterface);
        }
    }

    [Test]
    public void TheClassAndItsMethodsWin([Values] Way way)
    {
        var service = Proxy<IOnMethod>(way, typeof(OnClass));

        AssertTransaction(service.Save, TransactionPropagation.Supports);
        AssertTransaction(service.Nothing, TransactionPropagation.RequiresNew);
        AssertTransaction(((IOnInterface) service).Special, TransactionPropagation.RequiresNew);
    }

    [Test]
    public void AnExplicitlyImplementedMethod([Values] Way way)
    {
        var service = Proxy<IOnMethod>(way, typeof(Explicit));

        AssertTransaction(service.Save, TransactionPropagation.Required);
        AssertNoTransaction(service.Nothing);
    }

    [Test]
    public void TheClassWinsForAnExplicitlyImplementedMethod([Values] Way way)
    {
        var service = Proxy<IOnMethod>(way, typeof(ExplicitWithClassAttribute));

        AssertTransaction(service.Save, TransactionPropagation.Supports);
        AssertTransaction(service.Nothing, TransactionPropagation.RequiresNew);
    }

    [Test]
    public void AGenericInterface([Values] Way way)
    {
        var service = Proxy<IGeneric<string>>(way, typeof(Generic));

        AssertTransaction(() => service.Save("a"), TransactionPropagation.Required);
        AssertTransaction(() => service.Convert("a", 1), TransactionPropagation.Required);
        AssertTransaction(() => service.Convert("a", "b"), TransactionPropagation.Required);
    }

    [Test]
    public void AnExplicitlyImplementedGenericInterface([Values] Way way)
    {
        var service = Proxy<IGeneric<string>>(way, typeof(ExplicitGeneric<string>));

        AssertTransaction(() => service.Save("a"), TransactionPropagation.Required);
        AssertTransaction(() => service.Convert("a", 1), TransactionPropagation.Required);
    }

    [Test]
    public void AnInheritedInterface([Values] Way way)
    {
        var service = Proxy<IDerived>(way, typeof(Derived));

        AssertTransaction(service.Save, TransactionPropagation.Required);
        AssertTransaction(service.Own, TransactionPropagation.RequiresNew);
        // As with a class, the attribute covers the methods that the interface declares itself.
        AssertNoTransaction(service.Nothing);
    }

    [Test]
    public void AnOverriddenMethod([Values] Way way)
    {
        var service = Proxy<IOnMethod>(way, typeof(Overriding));

        AssertTransaction(service.Save, TransactionPropagation.Required);
        AssertNoTransaction(service.Nothing);
    }

    [Test]
    public void MethodsOfTheSameNameKeepTheirOwnAttribute([Values] Way way)
    {
        var service = Proxy<IOnMethod>(way, typeof(TwoInterfaces));

        AssertTransaction(service.Save, TransactionPropagation.Required);
        AssertTransaction(((ISameName) service).Save, TransactionPropagation.Mandatory);
    }

    [Test]
    public void AnAsyncMethodIsRefused([Values] Way way)
    {
        var service = Proxy<IAsync>(way, typeof(Async));

        Assert.That(() => { _ = service.SaveAsync(); },
            Throws.TypeOf<TransactionUsageException>().With.Message.Contains("SaveAsync"));
        Assert.That(_transactions.Begun, Is.Empty);
    }

    [Test]
    public void AnAccessorOfAProperty([Values] Way way)
    {
        var service = Proxy<IWithProperty>(way, typeof(WithProperty));

        AssertTransaction(() => service.Name = "a", TransactionPropagation.Required);
        AssertNoTransaction(() => _ = service.Name);
    }

    [Test]
    public void AProxyInsideAnotherOne()
    {
        var inner = new Spring.Aop.Framework.ProxyFactory(new OnMethod()).GetProxy();
        _transactions = new RecordingTransactionManager();
        var factory = new Spring.Aop.Framework.ProxyFactory(inner);
        factory.AddAdvice(new TransactionInterceptor
        {
            TransactionManager = _transactions,
            TransactionAttributeSource = new AttributesTransactionAttributeSource()
        });

        AssertTransaction(((IOnMethod) factory.GetProxy()).Save, TransactionPropagation.Required);
    }

    [Test]
    public void TheMethodOfTheInterfaceAndTheOneOfTheClassHaveTheSameAnswer()
    {
        var source = new AttributesTransactionAttributeSource();
        MethodInfo onInterface = typeof(IOnMethod).GetMethod(nameof(IOnMethod.Save));

        Assert.That(source.ReturnTransactionAttribute(onInterface, typeof(OnMethod)), Is.Not.Null);
        Assert.That(source.ReturnTransactionAttribute(typeof(OnMethod).GetMethod(nameof(OnMethod.Save)), typeof(OnMethod)), Is.Not.Null);
        Assert.That(source.ReturnTransactionAttribute(onInterface, typeof(OnClass)).PropagationBehavior, Is.EqualTo(TransactionPropagation.Supports));
        Assert.That(source.ReturnTransactionAttribute(onInterface, typeof(ExplicitWithClassAttribute)).PropagationBehavior,
            Is.EqualTo(TransactionPropagation.Supports));
        Assert.That(source.ReturnTransactionAttribute(onInterface, null), Is.Not.Null, "without a target class");
        Assert.That(source.ReturnTransactionAttribute(onInterface, typeof(IOnMethod)), Is.Not.Null, "a target source that only knows the interface");
    }

    [Test]
    [NonParallelizable] // replaces LogManager.LoggerFactory
    public void AnAttributeOnAnInterfaceThatIsNotVisibleIsIgnoredWithAWarning()
    {
        ILoggerFactory original = LogManager.LoggerFactory;
        using var log = new RecordingLoggerFactory();
        LogManager.LoggerFactory = log;
        try
        {
            var service = Proxy<object>(Way.AttributeDriven, typeof(Hidden));

            Assert.That(Spring.Aop.Framework.AopUtils.IsAopProxy(service), Is.False, "no proxy, as before");
            ((Hidden) service).Save();
            ((Hidden) service).Load();
            Assert.That(((Hidden) service).Calls, Is.EqualTo(2));
            Assert.That(_transactions.Begun, Is.Empty);
            Assert.That(log.Warnings, Has.Some.Contains("IHidden").And.Contains("Save"));
            Assert.That(log.Warnings, Has.Some.Contains("IHiddenType").And.Contains("Load"));

            var source = new AttributesTransactionAttributeSource();
            MethodInfo onInterface = typeof(IHidden).GetMethod(nameof(IHidden.Save));
            Assert.That(source.ReturnTransactionAttribute(onInterface, typeof(Hidden)), Is.Null);
        }
        finally
        {
            LogManager.LoggerFactory = original;
        }
    }

    [Test]
    [NonParallelizable] // replaces LogManager.LoggerFactory
    public void AnExplicitMethodOfAnInterfaceThatIsNotVisibleGivesTheWarningToo()
    {
        ILoggerFactory original = LogManager.LoggerFactory;
        using var log = new RecordingLoggerFactory();
        LogManager.LoggerFactory = log;
        try
        {
            var service = Proxy<object>(Way.AttributeDriven, typeof(HiddenExplicit));

            Assert.That(Spring.Aop.Framework.AopUtils.IsAopProxy(service), Is.False);
            Assert.That(log.Warnings, Has.Some.Contains("IHidden").And.Contains("Save"));
        }
        finally
        {
            LogManager.LoggerFactory = original;
        }
    }

    [Test]
    public void AnInterfaceMethodThatAForwardingMethodImplements([Values] Way way)
    {
        AssertForwards(typeof(ForwardingList), typeof(ITrim));
        var service = Proxy<ITrim>(way, typeof(ForwardingList));

        AssertTransaction(service.TrimExcess, TransactionPropagation.Required);
    }

    [TestCase(typeof(ForwardingList), typeof(ITrim))]
    [TestCase(typeof(PlainForwardingList), typeof(IPlainTrim))]
    public void TheAttributeOfTheInheritedMethodWinsForAForwardingMethod(Type type, Type intf)
    {
        AssertForwards(type, intf);
        var source = new AttributeOnMethodsOfList();
        MethodInfo onInterface = intf.GetMethod(nameof(ITrim.TrimExcess));
        MethodInfo forwarding = type.GetInterfaceMap(intf).TargetMethods[0];

        Assert.That(source.ReturnTransactionAttribute(onInterface, type)?.PropagationBehavior, Is.EqualTo(TransactionPropagation.Supports));
        Assert.That(source.ReturnTransactionAttribute(forwarding, type)?.PropagationBehavior, Is.EqualTo(TransactionPropagation.Supports),
            "the method that a proxy asks about");
    }

    [Test]
    public void TheAttributeOfAHandWrittenMethodComesBeforeTheInheritedOne([Values] Way way)
    {
        MethodInfo onInterface = typeof(IPlainTrim).GetMethod(nameof(IPlainTrim.TrimExcess));
        Assert.That(new AttributeOnMethodsOfList().ReturnTransactionAttribute(onInterface, typeof(HandWrittenList))?.PropagationBehavior,
            Is.EqualTo(TransactionPropagation.Mandatory));

        var service = Proxy<IPlainTrim>(way, typeof(HandWrittenList));

        AssertTransaction(service.TrimExcess, TransactionPropagation.Mandatory);
    }

    // So it was before interfaces counted, when the source was asked about the method of the interface.
    [Test]
    public void AnExplicitMethodGetsTheAttributeOfThePublicOneBesideIt()
    {
        MethodInfo onInterface = typeof(IPlainTrim).GetMethod(nameof(IPlainTrim.TrimExcess));

        ITransactionAttribute attribute = new AttributesTransactionAttributeSource()
            .ReturnTransactionAttribute(onInterface, typeof(ExplicitBesidePublic));

        Assert.That(attribute?.PropagationBehavior, Is.EqualTo(TransactionPropagation.Mandatory));
    }

    [Test]
    public void AProxyGivesAnExplicitMethodTheAttributeOfThePublicOne([Values] Way way)
    {
        var service = Proxy<IPlainTrim>(way, typeof(ExplicitBesidePublic));

        AssertTransaction(service.TrimExcess, TransactionPropagation.Mandatory);
    }

    [Test]
    public void TheClassOfThePublicMethodComesBeforeTheImplementingClass()
    {
        MethodInfo onInterface = typeof(IPlainTrim).GetMethod(nameof(IPlainTrim.TrimExcess));
        var source = new AttributeOnMethodsOfList { OnTheClass = true };

        ITransactionAttribute attribute = source.ReturnTransactionAttribute(onInterface, typeof(AttributeOnDerivedList));

        Assert.That(attribute?.PropagationBehavior, Is.EqualTo(TransactionPropagation.Supports));
    }

    [Test]
    public void TheClassThatAddsTheInterfaceToAForwardedMethodCounts([Values] Way way)
    {
        AssertForwards(typeof(AttributeOnDerivedList), typeof(IPlainTrim));
        var service = Proxy<IPlainTrim>(way, typeof(AttributeOnDerivedList));

        AssertTransaction(service.TrimExcess, TransactionPropagation.Required);
    }

    [Test]
    public void AForwardedGenericMethod([Values] Way way)
    {
        AssertForwards(typeof(ConvertingList), typeof(IConvertAll));
        var service = Proxy<IConvertAll>(way, typeof(ConvertingList));

        AssertTransaction(() => service.ConvertAll(text => text.Length), TransactionPropagation.Required);
    }

    [Test]
    public void AProxyGetsNoProxyForTheAttributesThatItCopied()
    {
        var factory = new Spring.Aop.Framework.ProxyFactory(new Explicit());
        Type proxyType = factory.GetProxy().GetType();
        var advisor = new TransactionAttributeSourceAdvisor(new TransactionInterceptor
        {
            TransactionAttributeSource = new AttributesTransactionAttributeSource()
        });
        MethodInfo getType = typeof(object).GetMethod(nameof(GetType));

        Assert.That(advisor.Matches(getType, typeof(Explicit)), Is.True);
        Assert.That(advisor.Matches(getType, proxyType), Is.False);
    }

    private static void AssertForwards(Type type, Type intf)
    {
        MethodInfo target = type.GetInterfaceMap(intf).TargetMethods[0];
        Assert.That(target.DeclaringType, Is.EqualTo(type), "the compiler added a forwarding method");
        Assert.That(target.IsPrivate);
    }

    [Test]
    public void TheAttributeIsComputedOncePerMethod()
    {
        var source = new CountingSource();
        MethodInfo method = typeof(OnMethod).GetMethod(nameof(OnMethod.Save));

        ITransactionAttribute first = source.ReturnTransactionAttribute(method, typeof(OnMethod));
        int lookups = source.Lookups;

        Assert.That(source.ReturnTransactionAttribute(method, typeof(OnMethod)), Is.SameAs(first));
        Assert.That(source.Lookups, Is.EqualTo(lookups).And.GreaterThan(0));
    }

    // Types whose interfaces are unusual: static abstract members, variance, arrays.
    [TestCase(typeof(string))]
    [TestCase(typeof(int))]
    [TestCase(typeof(decimal))]
    [TestCase(typeof(int[]))]
    [TestCase(typeof(string[,]))]
    [TestCase(typeof(List<string>))]
    [TestCase(typeof(Dictionary<string, object>))]
    [TestCase(typeof(System.Collections.Hashtable))]
    [TestCase(typeof(Func<string>))]
    [TestCase(typeof(IOnMethod))]
    [TestCase(typeof(IGeneric<>))]
    [TestCase(typeof(Stream))]
    public void ATypeWithoutTheAttributeHasNoTransactions(Type type)
    {
        var advisor = new TransactionAttributeSourceAdvisor(new TransactionInterceptor
        {
            TransactionAttributeSource = new AttributesTransactionAttributeSource()
        });

        Assert.That(Spring.Aop.Framework.AopUtils.CanApply(advisor.Pointcut, type, null),
            Is.EqualTo(type == typeof(IOnMethod) || type == typeof(IGeneric<>)));
    }

    private void AssertTransaction(Action call, TransactionPropagation propagation)
    {
        _transactions.Begun.Clear();
        call();
        Assert.That(_transactions.Begun, Is.EqualTo(new[] { propagation }));
    }

    private void AssertNoTransaction(Action call)
    {
        _transactions.Begun.Clear();
        call();
        Assert.That(_transactions.Begun, Is.Empty);
    }

    private T Proxy<T>(Way way, Type target)
    {
        string name = target.AssemblyQualifiedName.Replace("&", "&amp;");
        string proxyTargetType = way is Way.AttributeDrivenProxyTargetType or Way.ProxyFactoryObjectProxyTargetType ? "true" : "false";
        string definitions = way switch
        {
            Way.AttributeDriven or Way.AttributeDrivenProxyTargetType =>
                $"<object id='service' type='{name}' /><tx:attribute-driven proxy-target-type='{proxyTargetType}' />",
            Way.DefaultAdvisorAutoProxyCreator =>
                $@"<object id='service' type='{name}' />
                   <object type='Spring.Aop.Framework.AutoProxy.DefaultAdvisorAutoProxyCreator, Spring.Aop' />
                   <object type='Spring.Transaction.Interceptor.TransactionAttributeSourceAdvisor, Spring.Data'>
                     <property name='TransactionInterceptor' ref='interceptor' />
                   </object>",
            Way.TransactionProxyFactoryObject =>
                $@"<object id='service' type='Spring.Transaction.Interceptor.TransactionProxyFactoryObject, Spring.Data'>
                     <property name='PlatformTransactionManager' ref='transactionManager' />
                     <property name='TransactionAttributeSource'>
                       <object type='Spring.Transaction.Interceptor.AttributesTransactionAttributeSource, Spring.Data' />
                     </property>
                     <property name='Target'><object type='{name}' /></property>
                   </object>",
            _ =>
                $@"<object id='service' type='Spring.Aop.Framework.ProxyFactoryObject, Spring.Aop'>
                     <property name='ProxyTargetType' value='{proxyTargetType}' />
                     <property name='InterceptorNames' value='interceptor' />
                     <property name='Target'><object type='{name}' /></property>
                   </object>"
        };

        string xml = $@"<?xml version='1.0' encoding='utf-8' ?>
            <objects xmlns='http://www.springframework.net' xmlns:tx='http://www.springframework.net/tx'>
              <object id='transactionManager' type='{typeof(RecordingTransactionManager).AssemblyQualifiedName}' />
              <object id='interceptor' type='Spring.Transaction.Interceptor.TransactionInterceptor, Spring.Data'>
                <property name='TransactionManager' ref='transactionManager' />
                <property name='TransactionAttributeSource'>
                  <object type='Spring.Transaction.Interceptor.AttributesTransactionAttributeSource, Spring.Data' />
                </property>
              </object>
              {definitions}
            </objects>";

        _context = new ContextFromString(xml);
        _transactions = _context.GetObject<RecordingTransactionManager>();
        return (T) _context.GetObject("service");
    }

    private sealed class ContextFromString : XmlApplicationContext
    {
        private readonly string _xml;

        public ContextFromString(string xml) : base(false, "transactions", true, null)
        {
            _xml = xml;
            Refresh();
        }

        protected override void LoadObjectDefinitions(XmlObjectDefinitionReader objectDefinitionReader) =>
            objectDefinitionReader.LoadObjectDefinitions(new StringResource(_xml));
    }

    public class RecordingTransactionManager : IPlatformTransactionManager
    {
        public List<TransactionPropagation> Begun { get; } = [];

        public ITransactionStatus GetTransaction(ITransactionDefinition definition)
        {
            Begun.Add(definition.PropagationBehavior);
            return A.Fake<ITransactionStatus>();
        }

        public void Commit(ITransactionStatus transactionStatus)
        {
        }

        public void Rollback(ITransactionStatus transactionStatus)
        {
        }
    }

    // As if TrimExcess of List<string>, which is in another assembly, had the attribute, or List<string> itself.
    private sealed class AttributeOnMethodsOfList : AttributesTransactionAttributeSource
    {
        // The method would win over its class, so only one of the two has the attribute.
        public bool OnTheClass { get; set; }

        protected override Attribute[] FindAllAttributes(MethodInfo method) =>
            !OnTheClass && method.DeclaringType == typeof(List<string>) && method.Name == nameof(List<string>.TrimExcess)
                ? [new TransactionAttribute(TransactionPropagation.Supports)]
                : base.FindAllAttributes(method);

        protected override Attribute[] FindAllAttributes(Type targetType) =>
            OnTheClass && targetType == typeof(List<string>)
                ? [new TransactionAttribute(TransactionPropagation.Supports)]
                : base.FindAllAttributes(targetType);
    }

    private sealed class RecordingLoggerFactory : ILoggerFactory, ILogger
    {
        public List<string> Warnings { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;

        public void AddProvider(ILoggerProvider provider)
        {
        }

        public IDisposable BeginScope<TState>(TState state) => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
        {
            if (logLevel >= LogLevel.Warning)
            {
                Warnings.Add(formatter(state, exception));
            }
        }

        public void Dispose()
        {
        }
    }

    private sealed class CountingSource : AttributesTransactionAttributeSource
    {
        public int Lookups { get; private set; }

        protected override Attribute[] FindAllAttributes(MethodInfo method)
        {
            Lookups++;
            return base.FindAllAttributes(method);
        }

        protected override Attribute[] FindAllAttributes(Type targetType)
        {
            Lookups++;
            return base.FindAllAttributes(targetType);
        }
    }
}
