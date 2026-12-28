namespace Shop.Proxies
{
    public interface IStock
    {
        void Remove(string product);
        void Count();
    }

    public class NoteInterceptor : AopAlliance.Intercept.IMethodInterceptor
    {
        public object Invoke(AopAlliance.Intercept.IMethodInvocation invocation)
        {
            Console.WriteLine($"[{invocation.Method.Name}]");
            return invocation.Proceed();
        }
    }

    #region proxies-self
    public class Stock : IStock
    {
        public void Remove(string product)
        {
            Console.WriteLine($"{product} removed");
            Count(); // an ordinary call: no aspect
        }

        public void Count() => Console.WriteLine("counted");
    }
    #endregion

    #region proxies-expose
    public class ExposedStock : IStock
    {
        public void Remove(string product)
        {
            Console.WriteLine($"{product} removed");
            ((IStock) Spring.Aop.Framework.AopContext.CurrentProxy).Count();
        }

        public void Count() => Console.WriteLine("counted");
    }
    #endregion

    #region proxies-virtual
    public class Till(List<string> receipts)
    {
        public virtual void Open() => receipts.Add("opened");

        public int Receipts() => receipts.Count; // not virtual
    }
    #endregion

    public class DisposableTill(List<string> receipts) : Till(receipts), IDisposable
    {
        public void Dispose()
        {
        }
    }

    public sealed class SealedTill;

    internal class HiddenTill;

    internal class HiddenStock : Stock;

    internal interface IHidden
    {
        void Count();
    }

    public class StockWithHiddenInterface : IHidden
    {
        public void Count() => Console.WriteLine("counted");
    }

    public class NotedDesk(NoteInterceptor note) : Desk
    {
        public NoteInterceptor Note => note;
    }

    public class Desk
    {
        public virtual void Sell()
        {
            Console.WriteLine("sold");
            Print();
        }

        public virtual void Print() => Console.WriteLine("printed");
    }

    public class ExpressDesk : Desk
    {
        public virtual void Hurry()
        {
        }
    }

    [Spring.Context.Attributes.Configuration]
    public class ProxyConfiguration
    {
        [Spring.Context.Attributes.ObjectDef]
        public virtual Stock Stock() => new();

        [Spring.Context.Attributes.ObjectDef]
        public virtual NoteInterceptor Note() => new();

        [Spring.Context.Attributes.ObjectDef]
        public virtual Spring.Aop.Framework.AutoProxy.ObjectNameAutoProxyCreator AutoProxy() => new()
        {
            ObjectNames = new[] { "Stock" },
            InterceptorNames = ["Note"]
        };
    }

    [Spring.Context.Attributes.Configuration]
    public class CallsTheMethodOfAProxiedObject : ProxyConfiguration
    {
        [Spring.Context.Attributes.ObjectDef, Spring.Context.Attributes.Lazy]
        public virtual List<IStock> Stocks() => [Stock()];
    }

    [Spring.Context.Attributes.Configuration]
    public class InheritanceConfiguration
    {
        [Spring.Context.Attributes.ObjectDef]
        public virtual Desk Desk() => new();

        [Spring.Context.Attributes.ObjectDef]
        public virtual Spring.Aop.Framework.AutoProxy.InheritanceBasedAopConfigurer Configurer() => new() { ObjectNames = new[] { "Desk" } };
    }
}

namespace Shop.Tests
{
    using NUnit.Framework;
    using Shop.Proxies;
    using Spring.Aop.Framework;
    using Spring.Context.Support;
    using Spring.Objects.Factory;

    public class ProxyLimitTests
    {
        [Test]
        public void AskForTheInterface()
        {
            using var context = AspectContainer.Start<ProxyConfiguration>();

            Assert.That(context.GetObject<IStock>(), Is.Not.InstanceOf<Stock>());
            Assert.That(() => context.GetObject<Stock>(), Throws.TypeOf<NoSuchObjectDefinitionException>());
            Assert.That(() => context.GetObject<Stock>("Stock"), Throws.TypeOf<ObjectNotOfRequiredTypeException>());
        }

        [Test]
        public void CallOfAMethodThatReturnsTheClass()
        {
            using var context = AspectContainer.Start<CallsTheMethodOfAProxiedObject>();

            var exception = Assert.Catch(() => context.GetObject("Stocks"));
            Assert.That(exception.GetBaseException(), Is.TypeOf<InvalidCastException>());
        }

        [Test]
        public void CallsToSelf()
        {
            var stock = Proxy<IStock>(new Stock());
            Assert.That(ConsoleOutput.Of(() => stock.Remove("coffee")), Is.EqualTo(new[] { "[Remove]", "coffee removed", "counted" }));

            var exposed = Proxy<IStock>(new ExposedStock(), factory => factory.ExposeProxy = true);
            Assert.That(ConsoleOutput.Of(() => exposed.Remove("coffee")), Is.EqualTo(new[] { "[Remove]", "coffee removed", "[Count]", "counted" }));

            Assert.That(() => Proxy<IStock>(new ExposedStock()).Remove("coffee"), Throws.TypeOf<AopConfigException>());
        }

        [Test]
        public void MethodThatIsNotVirtual()
        {
            var receipts = new List<string>();
            var till = Proxy<Till>(new Till(receipts));

            Assert.That(ConsoleOutput.Of(till.Open), Is.EqualTo(new[] { "[Open]" }));
            Assert.That(receipts, Has.Count.EqualTo(1));
            Assert.That(() => till.Receipts(), Throws.TypeOf<NullReferenceException>());
        }

        [Test]
        public void AnyInterfaceHidesTheClass()
        {
            Assert.That(Proxy<object>(new DisposableTill([])), Is.InstanceOf<IDisposable>().And.Not.InstanceOf<Till>());
            Assert.That(Proxy<object>(new DisposableTill([]), factory => factory.ProxyTargetType = true), Is.InstanceOf<DisposableTill>());
        }

        [Test]
        public void SealedAndInternalClasses()
        {
            Assert.That(() => Proxy<object>(new SealedTill()), Throws.TypeOf<AopConfigException>());
            Assert.That(() => Proxy<object>(new HiddenTill()), Throws.TypeOf<AopConfigException>());
            Assert.That(ConsoleOutput.Of(() => Proxy<IStock>(new HiddenStock()).Count()), Is.EqualTo(new[] { "[Count]", "counted" }));
        }

        [Test]
        public void InternalInterface() =>
            Assert.That(Proxy<object>(new StockWithHiddenInterface()), Is.Not.InstanceOf<IHidden>());

        [Test]
        public void MethodOfAnInterfaceWithProxyTargetType()
        {
            var stock = Proxy<Stock>(new Stock(), factory => factory.ProxyTargetType = true);

            Assert.That(ConsoleOutput.Of(((IStock) stock).Count), Is.EqualTo(new[] { "[Count]", "counted" }));
            Assert.That(ConsoleOutput.Of(stock.Count), Is.EqualTo(new[] { "counted" }), "not virtual");
        }

        [Test]
        public void InheritanceProxyOfAnAutowiredConstructor() =>
            Assert.That(() => new XmlApplicationContext("file://~/Aspects/inheritance-proxy-autowire.xml"), Throws.TypeOf<UnsatisfiedDependencyException>());

        [Test]
        public void InheritanceProxy()
        {
            using var context = new XmlApplicationContext("file://~/Aspects/inheritance-proxy.xml");

            var desk = context.GetObject<Desk>("cashDesk");
            Assert.That(ConsoleOutput.Of(desk.Sell), Is.EqualTo(new[] { "[Sell]", "sold", "[Print]", "printed" }));

            var express = context.GetObject<ExpressDesk>("expressDesk");
            Assert.That(ConsoleOutput.Of(express.Hurry), Is.EqualTo(new[] { "[Hurry]" }));
            Assert.That(ConsoleOutput.Of(express.Print), Is.EqualTo(new[] { "printed" }), "declared in the base class");
        }

        [Test]
        public void InheritanceProxyOfAnObjectDefMethod() =>
            Assert.That(() => AspectContainer.Start<InheritanceConfiguration>(), Throws.TypeOf<ApplicationException>());

        [Test]
        public void LookBehindAProxy()
        {
            var stock = new Stock();
            var proxy = Proxy<IStock>(stock);

            Assert.That(AopUtils.IsAopProxy(proxy), Is.True);
            Assert.That(AopUtils.GetTargetType(proxy), Is.EqualTo(typeof(Stock)));
            Assert.That(((IAdvised) proxy).TargetSource.GetTarget(), Is.SameAs(stock));
        }

        private static T Proxy<T>(object target, Action<ProxyFactory> configure = null)
        {
            var factory = new ProxyFactory(target);
            factory.AddAdvice(new NoteInterceptor());
            configure?.Invoke(factory);
            return (T) factory.GetProxy();
        }
    }
}
