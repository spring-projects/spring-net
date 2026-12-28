using NUnit.Framework;
using Spring.Aop.Framework;
using Spring.Caching;
using Spring.Context.Support;

namespace Spring.Aspects.Cache;

/// <summary>
/// The attributes of the cache mean the same on a synchronous method and on one that returns a task.
/// </summary>
[TestFixture]
public class AsyncCacheTests
{
    public enum Kind
    {
        Synchronous,
        Task,
        ValueTask
    }

    public enum Fails
    {
        AfterAnAwait,
        BeforeTheFirstAwait,
        WithACancellation,
        WithoutATask
    }

    public class Item
    {
        public int Id;
    }

    public interface ICatalog
    {
        string Change(int id);
        Task<string> ChangeTask(int id);
        ValueTask<string> ChangeValueTask(int id);

        void Save(Item item);
        Task SaveTask(Item item);
        ValueTask SaveValueTask(Item item);
    }

    public class Catalog : ICatalog
    {
        public Func<Task<string>> Work { get; set; } = () => Task.FromResult("tea");

        private Task<string> Next() => Work();

        [InvalidateCache("cache", Keys = "#id")]
        public string Change(int id) => Next().GetAwaiter().GetResult();

        [InvalidateCache("cache", Keys = "#id")]
        public Task<string> ChangeTask(int id) => Next();

        [InvalidateCache("cache", Keys = "#id")]
        public ValueTask<string> ChangeValueTask(int id) => new(Next());

        private async Task Store(Item item)
        {
            await Next().ConfigureAwait(false);
            item.Id = 7;
        }

        public void Save([CacheParameter("cache", "Id")] Item item) => Store(item).GetAwaiter().GetResult();

        public Task SaveTask([CacheParameter("cache", "Id")] Item item) => Store(item);

        public ValueTask SaveValueTask([CacheParameter("cache", "Id")] Item item) => new(Store(item));
    }

    private GenericApplicationContext _context;
    private NonExpiringCache _cache;
    private Catalog _target;
    private ICatalog _catalog;

    [SetUp]
    public void SetUp()
    {
        _context = new GenericApplicationContext();
        _cache = new NonExpiringCache();
        _context.ObjectFactory.RegisterSingleton("cache", _cache);
        _target = new Catalog();
        var factory = new ProxyFactory(_target);
        factory.AddAdvisors(new CacheAspect { ApplicationContext = _context });
        _catalog = (ICatalog) factory.GetProxy();
    }

    [TearDown]
    public void TearDown() => _context.Dispose();

    private static Func<Task<string>> Giving(string result, bool afterAnAwait) => afterAnAwait
        ? async () =>
        {
            await Task.Delay(1).ConfigureAwait(false);
            return result;
        }
        : () => Task.FromResult(result);

    private static Func<Task<string>> Failing(Fails fails) => fails switch
    {
        Fails.AfterAnAwait => async () =>
        {
            await Task.Delay(1).ConfigureAwait(false);
            throw new TimeoutException();
        },
        Fails.BeforeTheFirstAwait => () => Task.FromException<string>(new TimeoutException()),
        Fails.WithACancellation => () => Task.FromCanceled<string>(new CancellationToken(true)),
        _ => () => throw new TimeoutException()
    };

    private Task<string> Change(Kind kind, int id) => kind switch
    {
        Kind.Synchronous => Task.FromResult(_catalog.Change(id)),
        Kind.Task => _catalog.ChangeTask(id),
        _ => _catalog.ChangeValueTask(id).AsTask()
    };

    private Task Save(Kind kind, Item item)
    {
        switch (kind)
        {
            case Kind.Synchronous:
                _catalog.Save(item);
                return Task.CompletedTask;
            case Kind.Task:
                return _catalog.SaveTask(item);
            default:
                return _catalog.SaveValueTask(item).AsTask();
        }
    }

    [Test]
    public async Task AnEntryIsRemovedAfterTheMethodHasSucceeded([Values] Kind kind, [Values] bool afterAnAwait)
    {
        _cache.Insert(1, "tea");
        _cache.Insert(2, "milk");
        _target.Work = Giving("changed", afterAnAwait);

        await Change(kind, 1);

        Assert.That(_cache.Keys, Is.EquivalentTo(new[] { 2 }));
    }

    [Test]
    public async Task AnEntryStaysWhileTheMethodRunsAndWhenItFails([Values(Kind.Task, Kind.ValueTask)] Kind kind, [Values] bool cancelled)
    {
        _cache.Insert(1, "tea");
        var work = new TaskCompletionSource<string>();
        _target.Work = () => work.Task;

        Task change = Change(kind, 1);
        Assert.That(_cache.Get(1), Is.EqualTo("tea"));

        if (cancelled)
        {
            work.SetCanceled();
        }
        else
        {
            work.SetException(new TimeoutException());
        }

        await Assert.ThatAsync(() => change, Throws.Exception);
        Assert.That(_cache.Get(1), Is.EqualTo("tea"));
    }

    [Test]
    public async Task AParameterIsCachedAsTheMethodHasLeftIt([Values] Kind kind, [Values] bool afterAnAwait)
    {
        _target.Work = Giving("saved", afterAnAwait);

        await Save(kind, new Item());

        Assert.That(_cache.Keys, Is.EquivalentTo(new[] { 7 }));
        Assert.That(((Item) _cache.Get(7)).Id, Is.EqualTo(7));
    }

    [Test]
    public async Task AParameterOfAFailureIsNotCached([Values] Kind kind, [Values] Fails fails)
    {
        _target.Work = Failing(fails);

        await Assert.ThatAsync(async () => await Save(kind, new Item()), Throws.Exception);

        Assert.That(_cache.Count, Is.Zero);
    }
}
