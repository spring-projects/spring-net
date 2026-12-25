using NUnit.Framework;
using Spring.Aop.Framework;
using Spring.Aop.Framework.AutoProxy;
using Spring.Aspects;
using Spring.Aspects.Cache;
using Spring.Caching;
using Spring.Context.Attributes;
using Spring.Context.Support;

namespace Shop.Caching
{
    public interface ICatalog
    {
        string Find(int id);
        void Change(int id);
    }

    public class Catalog : ICatalog
    {
        private int _reads;

        [CacheResult("cache", "'item-' + #id")]
        public string Find(int id) => $"item {id}, read {++_reads}";

        [InvalidateCache("cache", Keys = "'item-' + #id")]
        public void Change(int id)
        {
        }
    }

    [Configuration]
    public class CachingConfiguration
    {
        [ObjectDef(Names = "cache")]
        public virtual ICache Cache() => new NonExpiringCache();

        [ObjectDef]
        public virtual ICatalog Catalog() => new Catalog();

        [ObjectDef]
        public virtual CacheAspect CacheAspect() => new();

        [ObjectDef]
        public virtual ObjectNameAutoProxyCreator AutoProxy() => new()
        {
            ObjectNames = new[] { "Catalog" },
            InterceptorNames = new[] { "CacheAspect" }
        };
    }

    public interface ISupplier
    {
        string Order();
    }

    public class UnreliableSupplier : ISupplier
    {
        private int _calls;

        public string Order() => ++_calls < 3 ? throw new TimeoutException() : $"ordered after {_calls} calls";
    }
}

namespace Shop.Tests
{
    using Shop.Caching;

    public class CachingAndRetryTests
    {
        [Test]
        public void CacheResults()
        {
            using var context = new CodeConfigApplicationContext();
            context.ScanWithTypeFilter(type => type == typeof(CachingConfiguration));
            context.Refresh();
            var catalog = context.GetObject<ICatalog>();

            Assert.That(catalog.Find(1), Is.EqualTo("item 1, read 1"));
            Assert.That(catalog.Find(1), Is.EqualTo("item 1, read 1"));
            catalog.Change(1);
            Assert.That(catalog.Find(1), Is.EqualTo("item 1, read 2"));
        }

        [Test]
        public void Retry()
        {
            var retry = new RetryAdvice { RetryExpression = "on exception name TimeoutException retry 3x delay 10ms" };
            retry.AfterPropertiesSet();
            var factory = new ProxyFactory(new UnreliableSupplier());
            factory.AddAdvice(retry);
            var supplier = (ISupplier) factory.GetProxy();

            Assert.That(supplier.Order(), Is.EqualTo("ordered after 3 calls"));
        }
    }
}
