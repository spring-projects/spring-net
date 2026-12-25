using System.Reflection;
using AopAlliance.Aop;
using AopAlliance.Intercept;
using Spring.Aop;
using Spring.Aop.Framework.AutoProxy;
using Spring.Aop.Support;
using Spring.Context.Attributes;

namespace Shop.PriceAudit
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method | AttributeTargets.Interface)]
    public class AuditedAttribute : Attribute;

    // Notes the methods that it is applied to.
    public class AuditInterceptor : IMethodInterceptor
    {
        public object Invoke(IMethodInvocation invocation)
        {
            Console.WriteLine(invocation.Method.Name);
            return invocation.Proceed();
        }
    }

    public interface IPrices
    {
        void Change(string product, decimal price);
        decimal Find(string product);
    }

    [Audited]
    public class Prices : IPrices
    {
        [Audited]
        public void Change(string product, decimal price)
        {
        }

        public decimal Find(string product) => 0;
    }

    public class DiscountPrices : Prices;

    public interface IStock
    {
        [Audited]
        void Remove(string product);
    }

    public class Stock : IStock
    {
        public void Remove(string product)
        {
        }
    }

    #region pointcuts-own
    public class DecimalMethodsAdvisor(IAdvice advice) : StaticMethodMatcherPointcutAdvisor(advice)
    {
        public override bool Matches(MethodInfo method, Type targetType)
            => method.ReturnType == typeof(decimal);
    }
    #endregion

    #region pointcuts-arguments
    public class LargeAmountAdvisor(IAdvice advice) : DynamicMethodMatcherPointcutAdvisor(advice)
    {
        // Once for each method: leave out what can never match.
        public override bool Matches(MethodInfo method, Type targetType)
            => method.Name == "Change";

        // With each call.
        public override bool Matches(MethodInfo method, Type targetType, object[] args)
            => (decimal) args[1] > 1000;
    }
    #endregion

    [Configuration]
    public class PointcutConfiguration
    {
        [ObjectDef]
        public virtual IPrices Prices() => new Prices();

        [ObjectDef]
        public virtual AuditInterceptor Audit() => new();

        #region pointcuts-attribute
        [ObjectDef]
        public virtual AttributeMatchMethodPointcutAdvisor AuditAdvisor()
            => new(typeof(AuditedAttribute), true, Audit());
        #endregion

        [ObjectDef]
        public virtual DefaultAdvisorAutoProxyCreator AutoProxy() => new();
    }
}

namespace Shop.Tests
{
    using NUnit.Framework;
    using Shop.PriceAudit;
    using Spring.Aop.Framework;

    public class PointcutTests
    {
        private static readonly AuditInterceptor s_advice = new();

        [Test]
        public void Attribute()
        {
            using var context = AspectContainer.Start<PointcutConfiguration>();
            var prices = context.GetObject<IPrices>();

            Assert.That(ConsoleOutput.Of(() => UseAll(prices)), Is.EqualTo(new[] { "Change" }));
        }

        [Test]
        public void AttributeOfTheClass()
        {
            var advice = s_advice;
            var advisor =
                #region pointcuts-class
                new DefaultPointcutAdvisor(new AttributeMatchingPointcut(typeof(AuditedAttribute)), advice);
                #endregion

            Assert.That(CallsOf<Prices>(advisor), Is.EqualTo(new[] { "Change", "Find" }));
            Assert.That(CallsOf<DiscountPrices>(advisor), Is.Empty, "the attribute of a base class does not count");
        }

        [TestCase(false, 0)]
        [TestCase(true, 1)]
        public void AttributeOfAnInterface(bool checkInterfaces, int calls)
        {
            var advisor = new AttributeMatchMethodPointcutAdvisor(typeof(AuditedAttribute), true, s_advice) { CheckInterfaces = checkInterfaces };
            var stock = (IStock) Proxy(new Stock(), advisor);

            Assert.That(ConsoleOutput.Of(() => stock.Remove("coffee")), Has.Length.EqualTo(calls));
        }

        [Test]
        public void Name()
        {
            var advice = s_advice;
            var advisor =
                #region pointcuts-name
                new NameMatchMethodPointcutAdvisor(advice)
                {
                    MappedNames = ["Find*", "*Order"],
                    TypeFilter = new RootTypeFilter(typeof(IPrices)) // only classes that implement it
                };
                #endregion

            Assert.That(CallsOf<Prices>(advisor), Is.EqualTo(new[] { "Find" }));
            Assert.That(ConsoleOutput.Of(() => ((IStock) Proxy(new Stock(), advisor)).Remove("coffee")), Is.Empty);
            Assert.That(CallsOf<Prices>(new NameMatchMethodPointcutAdvisor(advice) { MappedName = "F*d" }), Is.Empty, "a * in the middle");
        }

        [Test]
        public void RegularExpression()
        {
            var advice = s_advice;
            var advisor =
                #region pointcuts-regex
                new RegularExpressionMethodPointcutAdvisor(advice)
                {
                    Pattern = @"^Shop\.PriceAudit\.Prices\.(Change|Remove)$"
                };
                #endregion

            Assert.That(CallsOf<Prices>(advisor), Is.EqualTo(new[] { "Change" }));
            Assert.That(CallsOf<DiscountPrices>(advisor), Is.EqualTo(new[] { "Change" }), "the class that declares the method counts");
            Assert.That(CallsOf<DiscountPrices>(new RegularExpressionMethodPointcutAdvisor(advice) { Pattern = "DiscountPrices" }), Is.Empty);
            Assert.That(CallsOf<Prices>(new RegularExpressionMethodPointcutAdvisor(advice) { Pattern = "ind" }), Is.EqualTo(new[] { "Find" }), "a part is enough");
        }

        [Test]
        public void Combination()
        {
            var advice = s_advice;
            var advisor =
                #region pointcuts-combination
                new DefaultPointcutAdvisor(
                    Pointcuts.Intersection(
                        new AttributeMatchingPointcut(typeof(AuditedAttribute)),
                        new NameMatchMethodPointcut { MappedName = "Find*" }),
                    advice);
                #endregion

            Assert.That(CallsOf<Prices>(advisor), Is.EqualTo(new[] { "Find" }));
        }

        [Test]
        public void OwnPointcuts()
        {
            Assert.That(CallsOf<Prices>(new DecimalMethodsAdvisor(s_advice)), Is.EqualTo(new[] { "Find" }));

            var prices = (IPrices) Proxy(new Prices(), new LargeAmountAdvisor(s_advice));
            Assert.That(ConsoleOutput.Of(() => prices.Change("coffee", 5)), Is.Empty);
            Assert.That(ConsoleOutput.Of(() => prices.Change("yacht", 5000)), Is.EqualTo(new[] { "Change" }));
        }

        [Test]
        public void UnionAndIntersectionWithAPointcutThatLooksAtArguments()
        {
            var names = new NameMatchMethodPointcut { MappedName = "Find" };
            var arguments = new LargeAmountAdvisor(s_advice);

            var union = (IPrices) Proxy(new Prices(), new DefaultPointcutAdvisor(Pointcuts.Union(names, arguments), s_advice));
            Assert.That(ConsoleOutput.Of(() => union.Change("coffee", 5)), Is.Empty);
            Assert.That(ConsoleOutput.Of(() => union.Change("yacht", 5000)), Is.EqualTo(new[] { "Change" }));
            Assert.That(ConsoleOutput.Of(() => union.Find("coffee")), Is.EqualTo(new[] { "Find" }));

            names = new NameMatchMethodPointcut { MappedName = "Change" };
            var intersection = (IPrices) Proxy(new Prices(), new DefaultPointcutAdvisor(Pointcuts.Intersection(names, arguments), s_advice));
            Assert.That(ConsoleOutput.Of(() => intersection.Change("coffee", 5)), Is.Empty);
            Assert.That(ConsoleOutput.Of(() => intersection.Change("yacht", 5000)), Is.EqualTo(new[] { "Change" }));
        }

        private static string[] CallsOf<TPrices>(IAdvisor advisor) where TPrices : IPrices, new()
        {
            var prices = (IPrices) Proxy(new TPrices(), advisor);
            return ConsoleOutput.Of(() => UseAll(prices));
        }

        private static void UseAll(IPrices prices)
        {
            prices.Change("coffee", 5);
            prices.Find("coffee");
        }

        private static object Proxy(object target, IAdvisor advisor)
        {
            var factory = new ProxyFactory(target);
            factory.AddAdvisor(advisor);
            return factory.GetProxy();
        }
    }
}
