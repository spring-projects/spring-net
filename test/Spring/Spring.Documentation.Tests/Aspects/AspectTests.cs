namespace Shop.Aspects
{
    #region aspects-interceptor
    using System.Diagnostics;
    using AopAlliance.Intercept;

    [AttributeUsage(AttributeTargets.Method)]
    public class TimedAttribute : Attribute;

    public class TimingInterceptor : IMethodInterceptor
    {
        public object Invoke(IMethodInvocation invocation)
        {
            var watch = Stopwatch.StartNew();
            try
            {
                return invocation.Proceed(); // calls the method
            }
            finally
            {
                Console.WriteLine($"{invocation.Method.Name} took {watch.ElapsedMilliseconds} ms");
            }
        }
    }
    #endregion

    #region aspects-service
    public interface IOrderService
    {
        void Place();
        void List();
    }

    public class OrderService : IOrderService
    {
        [Timed]
        public void Place() => Console.WriteLine("Order placed");

        public void List() => Console.WriteLine("No open orders");
    }
    #endregion
}

namespace Shop.Aspects
{
    #region aspects-configuration
    using Spring.Aop.Framework.AutoProxy;
    using Spring.Aop.Support;
    using Spring.Context.Attributes;

    [Configuration]
    public class AspectConfiguration
    {
        [ObjectDef]
        public virtual IOrderService OrderService() => new OrderService();

        // What to do, and where: on each method with [Timed].
        [ObjectDef]
        public virtual AttributeMatchMethodPointcutAdvisor TimingAdvisor()
            => new(typeof(TimedAttribute), true, new TimingInterceptor());

        // Applies all advisors of the container to all its objects.
        [ObjectDef]
        public virtual DefaultAdvisorAutoProxyCreator AutoProxy() => new();
    }
    #endregion
}

namespace Shop.Tests
{
    using NUnit.Framework;
    using Shop.Aspects;
    using Spring.Context;
    using Spring.Context.Support;

    public class AspectTests
    {
        [Test]
        public void Code()
        {
            using var context = AspectContainer.Start<AspectConfiguration>();

            Check(context);
        }

        [Test]
        public void Xml()
        {
            using var context = new XmlApplicationContext("file://~/Aspects/aspect.xml");

            Check(context);
        }

        private static void Check(IApplicationContext context)
        {
            var output = ConsoleOutput.Of(() =>
            {
                #region aspects-program
                var orders = context.GetObject<IOrderService>();
                orders.Place();
                orders.List();
                #endregion
            });

            Assert.That(output, Has.Length.EqualTo(3));
            Assert.That(output[0], Is.EqualTo("Order placed"));
            Assert.That(output[1], Does.Match(@"^Place took \d+ ms$"));
            Assert.That(output[2], Is.EqualTo("No open orders"));
        }
    }
}
