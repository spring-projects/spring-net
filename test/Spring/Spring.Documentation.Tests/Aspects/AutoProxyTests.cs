namespace Shop.AutoProxy
{
    public interface IStore
    {
        void Save();
    }

    public class OrderStore : IStore
    {
        public void Save() => Console.WriteLine("order saved");
    }

    public class CustomerStore : IStore
    {
        public void Save() => Console.WriteLine("customer saved");
    }
}

namespace Shop.AutoProxy
{
    using AopAlliance.Intercept;

    public class NoteInterceptor(string note = "called") : IMethodInterceptor
    {
        public object Invoke(IMethodInvocation invocation)
        {
            Console.WriteLine(note);
            return invocation.Proceed();
        }
    }

    // An aspect that needs an object of the container.
    public class SavingInterceptor(IStore store) : IMethodInterceptor
    {
        public IStore Store => store;

        public object Invoke(IMethodInvocation invocation) => invocation.Proceed();
    }
}

namespace Shop.AutoProxy
{
    #region auto-proxy-names
    using Spring.Aop.Framework.AutoProxy;
    using Spring.Context.Attributes;

    [Configuration]
    public class StoreConfiguration
    {
        [ObjectDef]
        public virtual IStore OrderStore() => new OrderStore();

        [ObjectDef]
        public virtual IStore CustomerStore() => new CustomerStore();

        [ObjectDef]
        public virtual NoteInterceptor Note() => new();

        [ObjectDef]
        public virtual ObjectNameAutoProxyCreator AutoProxy() => new()
        {
            ObjectNames = new[] { "*Store" },
            InterceptorNames = ["Note"]
        };
    }
    #endregion
}

namespace Shop.AutoProxy
{
    using Spring.Aop.Framework.AutoProxy;
    using Spring.Aop.Support;
    using Spring.Context.Attributes;

    [Configuration]
    public class OrderedConfiguration
    {
        [ObjectDef]
        public virtual IStore OrderStore() => new OrderStore();

        [ObjectDef]
        public virtual DefaultPointcutAdvisor Inner() => new(new NoteInterceptor("inner")) { Order = 2 };

        #region auto-proxy-order
        [ObjectDef]
        public virtual DefaultPointcutAdvisor Outer() => new(new NoteInterceptor("outer")) { Order = 1 };
        #endregion

        [ObjectDef]
        public virtual DefaultAdvisorAutoProxyCreator AutoProxy() => new();
    }

    [Configuration]
    public class DependencyConfiguration
    {
        [ObjectDef]
        public virtual IStore OrderStore() => new OrderStore();

        [ObjectDef]
        public virtual IStore CustomerStore() => new CustomerStore();

        [ObjectDef]
        public virtual SavingInterceptor Saving() => new(OrderStore());

        [ObjectDef]
        public virtual DefaultPointcutAdvisor SavingAdvisor() => new(Saving());

        [ObjectDef]
        public virtual DefaultAdvisorAutoProxyCreator AutoProxy() => new();
    }

    // The interceptor needs an object that the creator applies it to.
    [Configuration]
    public class NamesDependencyConfiguration
    {
        [ObjectDef]
        public virtual SavingInterceptor Saving() => new(OrderStore());

        [ObjectDef]
        public virtual IStore OrderStore() => new OrderStore();

        [ObjectDef]
        public virtual ObjectNameAutoProxyCreator AutoProxy() => new() { ObjectNames = new[] { "*Store" }, InterceptorNames = ["Saving"] };
    }

    public class Till
    {
        public virtual void Open()
        {
        }
    }

    [Configuration]
    public class TwoCreatorsConfiguration
    {
        [ObjectDef]
        public virtual Till Till() => new();

        [ObjectDef]
        public virtual NoteInterceptor Note() => new();

        [ObjectDef]
        public virtual DefaultPointcutAdvisor Advisor() => new(new NameMatchMethodPointcut { MappedName = "Open" }, new NoteInterceptor());

        [ObjectDef]
        public virtual DefaultAdvisorAutoProxyCreator AutoProxy() => new();

        [ObjectDef]
        public virtual ObjectNameAutoProxyCreator SecondAutoProxy() => new() { ObjectNames = new[] { "Till" }, InterceptorNames = ["Note"] };
    }
}

namespace Shop.Tests
{
    using NUnit.Framework;
    using Shop.AutoProxy;
    using Spring.Aop.Framework;
    using Spring.Context;
    using Spring.Context.Support;
    using Spring.Objects.Factory;

    public class AutoProxyTests
    {
        [Test]
        public void NamesInCode()
        {
            using var context = AspectContainer.Start<StoreConfiguration>();

            CheckNames(context, "OrderStore", "CustomerStore");
        }

        [Test]
        public void NamesInXml()
        {
            using var context = new XmlApplicationContext("file://~/Aspects/auto-proxy.xml");

            CheckNames(context, "orderStore", "customerStore");
        }

        private static void CheckNames(IApplicationContext context, string orders, string customers)
        {
            Assert.That(ConsoleOutput.Of(() => ((IStore) context.GetObject(orders)).Save()), Is.EqualTo(new[] { "called", "order saved" }));
            Assert.That(ConsoleOutput.Of(() => ((IStore) context.GetObject(customers)).Save()), Is.EqualTo(new[] { "called", "customer saved" }));
        }

        [Test]
        public void LowestOrderIsOutermost()
        {
            using var context = AspectContainer.Start<OrderedConfiguration>();

            Assert.That(ConsoleOutput.Of(() => context.GetObject<IStore>().Save()), Is.EqualTo(new[] { "outer", "inner", "order saved" }));
        }

        [Test]
        public void WhatAnAspectNeedsGetsNoProxy()
        {
            using var context = AspectContainer.Start<DependencyConfiguration>();

            Assert.That(AopUtils.IsAopProxy(context.GetObject("OrderStore")), Is.False);
            Assert.That(AopUtils.IsAopProxy(context.GetObject("CustomerStore")), Is.True);
        }

        [Test]
        public void WhatAnInterceptorNeedsWithNames()
        {
            var error = Assert.Throws<ObjectCreationException>(() => AspectContainer.Start<NamesDependencyConfiguration>());

            Assert.That(error.GetBaseException(), Is.TypeOf<ObjectCurrentlyInCreationException>());
        }

        [Test]
        public void AopConfigIgnoresAdvisorObjects()
        {
            using var context = new XmlApplicationContext("file://~/Aspects/auto-proxy-aop-config.xml");

            Assert.That(AopUtils.IsAopProxy(context.GetObject("orderStore")), Is.False);
        }

        [Test]
        public void ClassWithoutAnInterfaceAndTwoCreators()
        {
            using var context = AspectContainer.Start<TwoCreatorsConfiguration>();

            Assert.That(context.GetObject("Till"), Is.Not.InstanceOf<Till>());
        }
    }
}
