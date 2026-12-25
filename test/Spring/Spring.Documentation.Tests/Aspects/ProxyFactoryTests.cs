namespace Shop.ProxyFactories
{
    using AopAlliance.Intercept;

    public interface IPriceList
    {
        decimal Find(string product);
    }

    public class PriceList(decimal price) : IPriceList
    {
        public PriceList() : this(3)
        {
        }

        public decimal Find(string product) => price;
    }

    public class DiscountInterceptor : IMethodInterceptor
    {
        public object Invoke(IMethodInvocation invocation) => (decimal) invocation.Proceed() * 0.9m;
    }

    public class FixedPriceInterceptor : IMethodInterceptor
    {
        public object Invoke(IMethodInvocation invocation) => 1m;
    }
}

namespace Shop.ProxyFactories
{
    #region proxy-factory-object
    using Spring.Aop.Framework;
    using Spring.Context.Attributes;

    [Configuration]
    public class PriceConfiguration
    {
        [ObjectDef]
        public virtual DiscountInterceptor Discount() => new();

        [ObjectDef]
        public virtual ProxyFactoryObject PriceList() => new()
        {
            Target = new PriceList(),
            InterceptorNames = ["Discount"]
        };
    }
    #endregion
}

namespace Shop.ProxyFactories
{
    using Spring.Aop.Framework;
    using Spring.Aop.Target;
    using Spring.Context.Attributes;

    [Configuration]
    public class SwapConfiguration
    {
        #region proxy-factory-swap
        [ObjectDef]
        public virtual HotSwappableTargetSource Prices() => new(new PriceList(3));

        [ObjectDef]
        public virtual ProxyFactoryObject PriceList() => new() { TargetSource = Prices() };
        #endregion
    }
}

namespace Shop.Tests
{
    using NUnit.Framework;
    using Shop.ProxyFactories;
    using Spring.Aop.Framework;
    using Spring.Aop.Support;
    using Spring.Aop.Target;
    using Spring.Context.Support;

    public class ProxyFactoryTests
    {
        [Test]
        public void InCode()
        {
            #region proxy-factory-code
            var factory = new ProxyFactory(new PriceList());
            factory.AddAdvice(new DiscountInterceptor());
            var prices = (IPriceList) factory.GetProxy();
            #endregion

            Assert.That(prices.Find("coffee"), Is.EqualTo(2.7m));
            Assert.That(factory.GetProxy().GetType(), Is.SameAs(prices.GetType()));
        }

        [Test]
        public void WithoutATarget()
        {
            #region proxy-factory-no-target
            var prices = (IPriceList) ProxyFactory.GetProxy(typeof(IPriceList), new FixedPriceInterceptor());
            #endregion

            Assert.That(prices.Find("coffee"), Is.EqualTo(1));
            var unanswered = (IPriceList) ProxyFactory.GetProxy(typeof(IPriceList), new DiscountInterceptor());
            Assert.That(() => unanswered.Find("coffee"), Throws.TypeOf<NotSupportedException>());
        }

        [Test]
        public void InTheContainer()
        {
            using var context = AspectContainer.Start<PriceConfiguration>();
            Assert.That(context.GetObject<IPriceList>("PriceList").Find("coffee"), Is.EqualTo(2.7m));
            Assert.That(context.GetObject<IPriceList>().Find("coffee"), Is.EqualTo(2.7m));

            using var xml = new XmlApplicationContext("file://~/Aspects/proxy-factory.xml");
            Assert.That(xml.GetObject<IPriceList>().Find("coffee"), Is.EqualTo(2.7m));
        }

        [Test]
        public void Swap()
        {
            using var context = AspectContainer.Start<SwapConfiguration>();
            var prices = context.GetObject<IPriceList>();
            Assert.That(prices.Find("coffee"), Is.EqualTo(3));

            #region proxy-factory-swap-call
            context.GetObject<HotSwappableTargetSource>().Swap(new PriceList(4));
            #endregion

            Assert.That(prices.Find("coffee"), Is.EqualTo(4));
        }

        [Test]
        public void FirstAddedIsOutermost()
        {
            var factory = new ProxyFactory(new PriceList());
            factory.AddAdvisor(new DefaultPointcutAdvisor(new DiscountInterceptor()) { Order = 2 });
            factory.AddAdvisor(new DefaultPointcutAdvisor(new FixedPriceInterceptor()) { Order = 1 });

            Assert.That(((IPriceList) factory.GetProxy()).Find("coffee"), Is.EqualTo(0.9m));
        }

        [Test]
        public void ChangeAProxy()
        {
            var factory = new ProxyFactory(new PriceList());
            var prices = (IPriceList) factory.GetProxy();

            #region proxy-factory-change
            ((IAdvised) prices).AddAdvice(new DiscountInterceptor());
            #endregion

            Assert.That(prices.Find("coffee"), Is.EqualTo(2.7m));
            factory.IsFrozen = true;
            Assert.That(() => ((IAdvised) prices).AddAdvice(new DiscountInterceptor()), Throws.TypeOf<AopConfigException>());
        }
    }
}
