using AopAlliance.Intercept;
using NUnit.Framework;
using Spring.Aop.Framework.AutoProxy;
using Spring.Aop.Support;
using Spring.Context;
using Spring.Context.Attributes;
using Spring.Context.Support;

namespace Shop.Aspects
{
    [AttributeUsage(AttributeTargets.Method)]
    public class TimedAttribute : Attribute;

    public class TimingInterceptor : IMethodInterceptor
    {
        public object Invoke(IMethodInvocation invocation)
        {
            Console.WriteLine($"before {invocation.Method.Name}");
            try
            {
                return invocation.Proceed();
            }
            finally
            {
                Console.WriteLine($"after {invocation.Method.Name}");
            }
        }
    }

    public interface ICounter
    {
        void Buy();
        void Browse();
    }

    public class Counter : ICounter
    {
        [Timed]
        public void Buy() => Console.WriteLine("buying");

        public void Browse() => Console.WriteLine("browsing");
    }

    [Configuration]
    public class AspectConfiguration
    {
        [ObjectDef]
        public virtual ICounter Counter() => new Counter();

        [ObjectDef]
        public virtual DefaultAdvisorAutoProxyCreator AutoProxy() => new();

        [ObjectDef]
        public virtual AttributeMatchMethodPointcutAdvisor TimingAdvisor() => new(typeof(TimedAttribute), true, new TimingInterceptor());
    }
}

namespace Shop.Tests
{
    using Shop.Aspects;

    public class AspectTests
    {
        [Test]
        public void Code()
        {
            using var context = new CodeConfigApplicationContext();
            context.ScanWithTypeFilter(type => type == typeof(AspectConfiguration));
            context.Refresh();

            Check(context);
        }

        [Test]
        public void Xml()
        {
            using var context = new XmlApplicationContext("file://Aspects/aspect.xml");

            Check(context);
        }

        private static void Check(IApplicationContext context)
        {
            var output = ConsoleOutput.Of(() =>
            {
                var counter = context.GetObject<ICounter>();
                counter.Buy();
                counter.Browse();
            });

            Assert.That(output, Is.EqualTo(new[] { "before Buy", "buying", "after Buy", "browsing" }));
        }
    }
}
