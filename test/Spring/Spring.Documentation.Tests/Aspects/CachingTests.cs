namespace Shop.Caching
{
    public interface IProducts
    {
        string Find(int id);
        void Change(int id, string name);
    }

    public interface ISuppliers
    {
        string Find(int id);
        string FindAgain(int id);
        IList<int> Newest();
        int Name(int id);
        void Remember(string name);
        void Forget();
        string FindByCode(string code);

        [Spring.Caching.CacheResult("ProductCache", "'marked-' + #id")]
        string FindMarked(int id);
    }

    public interface IRemoteProducts
    {
        Task<string> FindAsync(int id);
        Task ChangeAsync(int id, string name);
    }

    public interface IShop
    {
        Task<string> Read(int id);
        Task Write(int id, string name);
    }
}

namespace Shop.Caching
{
    #region caching-attributes
    using Spring.Caching;

    public class Products : IProducts
    {
        private int _reads;

        [CacheResult("ProductCache", "'product-' + #id", TimeToLive = "5m")]
        public string Find(int id) => $"product {id}, read {++_reads}";

        [InvalidateCache("ProductCache", Keys = "'product-' + #id")]
        public void Change(int id, string name) => Console.WriteLine($"{id} is now {name}");
    }
    #endregion

    #region caching-async
    public class RemoteProducts(IShop shop) : IRemoteProducts
    {
        [CacheResult("ProductCache", "'product-' + #id", TimeToLive = "5m")]
        public async Task<string> FindAsync(int id) => await shop.Read(id);

        [InvalidateCache("ProductCache", Keys = "'product-' + #id")]
        public async Task ChangeAsync(int id, string name) => await shop.Write(id, name);
    }
    #endregion

    // Changes the product while a read of it is under way, as another thread can.
    public class BusyProducts : IProducts
    {
        private string _name = "coffee";

        public Action WhileReading { get; set; } = () => { };

        [CacheResult("ProductCache", "'product-' + #id")]
        public string Find(int id)
        {
            var name = _name;
            WhileReading();
            return name;
        }

        [InvalidateCache("ProductCache", Keys = "'product-' + #id")]
        public void Change(int id, string name) => _name = name;
    }

    public class Suppliers : ISuppliers
    {
        public int Reads { get; private set; }

        [CacheResult("ProductCache", "'supplier-' + #id")]
        public string Find(int id)
        {
            Reads++;
            return null;
        }

        #region caching-condition
        [CacheResult("ProductCache", "'supplier-' + #id", Condition = "#this != null")]
        #endregion
        public string FindAgain(int id)
        {
            Reads++;
            return null;
        }

        [CacheResultItems("ProductCache", "'number-' + #this")]
        public IList<int> Newest() => [1, 2];

        [CacheResult("ProductCache", "'number-' + #id")]
        public int Name(int id) => -id;

        public void Remember([CacheParameter("ProductCache", "'name-' + #this")] string name)
        {
        }

        [InvalidateCache("ProductCache")]
        public void Forget()
        {
        }

        [CacheResult("ProductCache", "#code")]
        public string FindByCode(string code) => code;

        public string FindMarked(int id) => $"read {++Reads}";
    }
}

namespace Shop.Caching
{
    #region caching-configuration
    using Spring.Aop.Framework.AutoProxy;
    using Spring.Aspects.Cache;
    using Spring.Caching;
    using Spring.Context.Attributes;

    [Configuration]
    public class CachingConfiguration
    {
        [ObjectDef]
        public virtual IProducts Products() => new Products();

        [ObjectDef]
        public virtual ICache ProductCache() => new ExpiringCache();

        [ObjectDef]
        public virtual CacheAspect CacheAspect() => new();

        [ObjectDef]
        public virtual DefaultAdvisorAutoProxyCreator AutoProxy() => new();
    }
    #endregion

    [Configuration]
    public class BusyConfiguration : CachingConfiguration
    {
        [ObjectDef]
        public virtual IProducts BusyProducts() => new BusyProducts();
    }

    [Configuration]
    public class SuppliersConfiguration : CachingConfiguration
    {
        [ObjectDef]
        public virtual ISuppliers Suppliers() => new Suppliers();
    }
}

namespace Shop.Caching
{
    #region caching-expiring
    using System.Collections;
    using System.Collections.Concurrent;
    using Spring.Caching;

    public class ExpiringCache : AbstractCache
    {
        private readonly ConcurrentDictionary<object, (object Value, DateTime Until)> _items = new();

        public override ICollection Keys => _items.Keys.ToArray();

        public override object Get(object key)
            => _items.TryGetValue(key, out var item) && item.Until > DateTime.UtcNow ? item.Value : null;

        public override void Remove(object key) => _items.TryRemove(key, out _);

        protected override void DoInsert(object key, object value, TimeSpan timeToLive)
            => _items[key] = (value, timeToLive > TimeSpan.Zero ? DateTime.UtcNow + timeToLive : DateTime.MaxValue);
    }
    #endregion
}

namespace Shop.Tests
{
    using NUnit.Framework;
    using Shop.Caching;
    using Spring.Caching;
    using Spring.Context;
    using Spring.Context.Support;

    public class CachingTests
    {
        [Test]
        public void Code()
        {
            using var context = AspectContainer.Start<CachingConfiguration>();

            Check(context);
        }

        [Test]
        public void Xml()
        {
            using var context = new XmlApplicationContext("file://~/Aspects/caching.xml");

            Check(context);
        }

        private static void Check(IApplicationContext context)
        {
            var products = context.GetObject<IProducts>();

            Assert.That(products.Find(1), Is.EqualTo("product 1, read 1"));
            Assert.That(products.Find(1), Is.EqualTo("product 1, read 1"));
            products.Change(1, "tea");
            Assert.That(products.Find(1), Is.EqualTo("product 1, read 2"));
        }

        [Test]
        public void OldValueComesBack()
        {
            using var context = AspectContainer.Start<BusyConfiguration>();
            var products = context.GetObject<IProducts>("BusyProducts");
            var target = (BusyProducts) ((Spring.Aop.Framework.IAdvised) products).TargetSource.GetTarget();

            target.WhileReading = () => products.Change(1, "tea");
            products.Find(1);

            Assert.That(products.Find(1), Is.EqualTo("coffee"));
        }

        [Test]
        public void NullIsCachedUnlessAConditionForbidsIt()
        {
            using var context = AspectContainer.Start<SuppliersConfiguration>();
            var suppliers = context.GetObject<ISuppliers>();
            var target = (Suppliers) ((Spring.Aop.Framework.IAdvised) suppliers).TargetSource.GetTarget();

            suppliers.Find(1);
            suppliers.Find(1);
            Assert.That(target.Reads, Is.EqualTo(1));

            suppliers.FindAgain(2);
            suppliers.FindAgain(2);
            Assert.That(target.Reads, Is.EqualTo(3));
        }

        [Test]
        public void ItemsParametersAndTheWholeCache()
        {
            using var context = AspectContainer.Start<SuppliersConfiguration>();
            var suppliers = context.GetObject<ISuppliers>();
            var cache = context.GetObject<ICache>();

            suppliers.Newest();
            suppliers.Remember("tea");

            Assert.That(cache.Keys, Is.EquivalentTo(new[] { "number-1", "number-2", "name-tea" }));
            Assert.That(suppliers.Name(1), Is.EqualTo(1), "an item of the list answers");

            suppliers.Forget();
            Assert.That(cache.Keys, Is.Empty);
        }

        [Test]
        public void KeyThatIsNullAndAttributeOfTheInterface()
        {
            using var context = AspectContainer.Start<SuppliersConfiguration>();
            var suppliers = context.GetObject<ISuppliers>();

            Assert.That(() => suppliers.FindByCode(null), Throws.ArgumentNullException);
            Assert.That(suppliers.FindMarked(1), Is.EqualTo("read 1"));
            Assert.That(suppliers.FindMarked(1), Is.EqualTo("read 2"));
        }

        [Test]
        public async Task AsyncMethods()
        {
            var shop = new RemoteShop();
            var cache = new ExpiringCache();
            var context = new StaticApplicationContext();
            context.ObjectFactory.RegisterSingleton("ProductCache", cache);
            var factory = new Spring.Aop.Framework.ProxyFactory(new RemoteProducts(shop));
            factory.AddAdvisors(new Spring.Aspects.Cache.CacheAspect { ApplicationContext = context });
            var products = (IRemoteProducts) factory.GetProxy();

            shop.IsOpen = false;
            await Assert.ThatAsync(() => products.FindAsync(1), Throws.TypeOf<TimeoutException>());
            Assert.That(cache.Keys, Is.Empty);

            shop.IsOpen = true;
            Assert.That(await products.FindAsync(1), Is.EqualTo("coffee"));
            Assert.That(cache.Get("product-1"), Is.EqualTo("coffee"));

            shop.IsOpen = false;
            await Assert.ThatAsync(() => products.ChangeAsync(1, "tea"), Throws.TypeOf<TimeoutException>());
            Assert.That(await products.FindAsync(1), Is.EqualTo("coffee"), "from the cache");

            shop.IsOpen = true;
            await products.ChangeAsync(1, "tea");
            Assert.That(await products.FindAsync(1), Is.EqualTo("tea"));
        }

        private sealed class RemoteShop : IShop
        {
            private string _name = "coffee";

            public bool IsOpen { get; set; }

            public async Task<string> Read(int id)
            {
                await Task.Yield();
                return IsOpen ? _name : throw new TimeoutException();
            }

            public async Task Write(int id, string name)
            {
                await Read(id);
                _name = name;
            }
        }

        [Test]
        public void TimeToLive()
        {
            var cache = new ExpiringCache();
            cache.Insert("short", "tea", TimeSpan.FromMilliseconds(1));
            cache.Insert("without", "tea");
            var forever = new NonExpiringCache();
            forever.Insert("short", "tea", TimeSpan.FromMilliseconds(1));

            Thread.Sleep(50);

            Assert.That(cache.Get("short"), Is.Null);
            Assert.That(cache.Get("without"), Is.EqualTo("tea"));
            Assert.That(forever.Get("short"), Is.EqualTo("tea"));
        }
    }
}
