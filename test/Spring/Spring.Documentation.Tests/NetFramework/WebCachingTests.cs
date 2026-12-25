using NUnit.Framework;
using Spring.Caching;
using Spring.Context;
using Spring.Context.Attributes;
using Spring.Context.Support;

namespace Shop.WebCaching
{
    [Configuration]
    public class CachingConfiguration
    {
        #region web-caching-code
        [ObjectDef]
        public virtual ICache ProductCache() => new AspNetCache
        {
            TimeToLive = TimeSpan.FromMinutes(5)
        };
        #endregion
    }
}

namespace Shop.Tests
{
    public class WebCachingTests
    {
        [Test]
        public void BothConfigurationsAreTheSame()
        {
            using var code = new CodeConfigApplicationContext();
            var scanner = new AssemblyObjectDefinitionScanner(_ => false);
            scanner.IncludeTypes([typeof(Shop.WebCaching.CachingConfiguration)]);
            code.Scan(scanner);
            code.Refresh();
            using var xml = new XmlApplicationContext("NetFramework/web-caching.xml");

            foreach (IApplicationContext context in new IApplicationContext[] { code, xml })
            {
                var cache = context.GetObject<AspNetCache>("ProductCache");
                Assert.That(cache.TimeToLive, Is.EqualTo(TimeSpan.FromMinutes(5)));
            }
        }

        [Test]
        public void EachCacheEmptiesItself()
        {
            var products = new AspNetCache();
            var prices = new AspNetCache();
            products.Insert(1, "books");
            prices.Insert(1, 12);

            products.Clear();

            Assert.That(products.Get(1), Is.Null);
            Assert.That(prices.Get(1), Is.EqualTo(12));
        }

        [Test]
        public async Task ValueExpires()
        {
            var cache = new AspNetCache { TimeToLive = TimeSpan.FromMilliseconds(100) };
            cache.Insert(1, "books");
            Assert.That(cache.Get(1), Is.EqualTo("books"));

            await Task.Delay(300);
            Assert.That(cache.Get(1), Is.Null);
        }
    }
}
