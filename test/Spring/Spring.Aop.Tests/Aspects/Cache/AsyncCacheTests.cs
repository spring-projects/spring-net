using System.Collections;
using System.Collections.Concurrent;
using System.Runtime.Serialization;
using NUnit.Framework;
using Spring.Aop.Framework;
using Spring.Caching;
using Spring.Context.Support;

namespace Spring.Aspects.Cache;

/// <summary>
/// The attributes of the cache mean the same on a synchronous method and on one that returns a task: the cache holds
/// results, and only those of a call that has succeeded.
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

    [Serializable]
    public class Item
    {
        public int Id;
    }

    /// <summary>Keeps bytes, as a cache in another process does.</summary>
    private sealed class SerializingCache : AbstractCache
    {
        private readonly ConcurrentDictionary<object, (Type Type, byte[] Bytes)> _entries = new();

        public ConcurrentDictionary<object, TimeSpan> TimesToLive { get; } = new();

        public override ICollection Keys => _entries.Keys.ToArray();

        public override object Get(object key)
        {
            return _entries.TryGetValue(key, out var entry)
                ? new DataContractSerializer(entry.Type).ReadObject(new MemoryStream(entry.Bytes))
                : null;
        }

        public override void Remove(object key) => _entries.TryRemove(key, out _);

        protected override void DoInsert(object key, object value, TimeSpan timeToLive)
        {
            if (value is Task)
            {
                throw new SerializationException("A task that is read back never ends.");
            }

            var stream = new MemoryStream();
            new DataContractSerializer(value.GetType()).WriteObject(stream, value);
            _entries[key] = (value.GetType(), stream.ToArray());
            TimesToLive[key] = timeToLive;
        }
    }

    public class CustomTask() : Task(() => { });

    public interface ICatalog
    {
        string Find(int id);
        Task<string> FindTask(int id);
        ValueTask<string> FindValueTask(int id);

        string FindExisting(int id);
        Task<string> FindExistingTask(int id);
        ValueTask<string> FindExistingValueTask(int id);

        int Count(int id);
        Task<int> CountTask(int id);
        ValueTask<int> CountValueTask(int id);
        Task<int?> CountNullable(int id);

        void Do(int id);
        Task DoTask(int id);
        ValueTask DoValueTask(int id);

        IList<string> All();
        Task<IList<string>> AllTask();
        ValueTask<string[]> AllValueTask();

        string Change(int id);
        Task<string> ChangeTask(int id);
        ValueTask<string> ChangeValueTask(int id);
        Task Clear();
        Task<string> Forget();

        void Save(Item item);
        Task SaveTask(Item item);
        ValueTask SaveValueTask(Item item);

        Task<string> FindLong(int id);
        Task<T> Generic<T>(int id);
        object Undeclared(int id);
        Task<object> Boxed(int id);
        CustomTask Custom(int id);
        Task<Task<string>> Nested(int id);
        IAsyncEnumerable<string> Stream(int id);
        IList<Task<string>> Tasks();
        Task<string> NoTask(int id);
    }

    public class Catalog : ICatalog
    {
        private int _calls;

        public int Calls => _calls;

        public Func<Task<string>> Work { get; set; } = () => Task.FromResult("tea");

        private Task<string> Next()
        {
            Interlocked.Increment(ref _calls);
            return Work();
        }

        [CacheResult("cache", "#id", TimeToLive = "5m")]
        public string Find(int id) => Next().GetAwaiter().GetResult();

        [CacheResult("cache", "#id", TimeToLive = "5m")]
        public Task<string> FindTask(int id) => Next();

        [CacheResult("cache", "#id", TimeToLive = "5m")]
        public ValueTask<string> FindValueTask(int id) => new(Next());

        [CacheResult("cache", "#id", Condition = "#this != null")]
        public string FindExisting(int id) => Next().GetAwaiter().GetResult();

        [CacheResult("cache", "#id", Condition = "#this != null")]
        public Task<string> FindExistingTask(int id) => Next();

        [CacheResult("cache", "#id", Condition = "#this != null")]
        public ValueTask<string> FindExistingValueTask(int id) => new(Next());

        private async Task<int> Length() => (await Next().ConfigureAwait(false)).Length;

        [CacheResult("cache", "#id")]
        public int Count(int id) => Length().GetAwaiter().GetResult();

        [CacheResult("cache", "#id")]
        public Task<int> CountTask(int id) => Length();

        [CacheResult("cache", "#id")]
        public ValueTask<int> CountValueTask(int id) => new(Length());

        [CacheResult("cache", "#id")]
        public async Task<int?> CountNullable(int id) => (await Next().ConfigureAwait(false))?.Length;

        [CacheResult("cache", "#id")]
        public void Do(int id) => Next().GetAwaiter().GetResult();

        [CacheResult("cache", "#id")]
        public Task DoTask(int id) => Next();

        [CacheResult("cache", "#id")]
        public ValueTask DoValueTask(int id) => new(Next());

        private async Task<string[]> List() => [await Next().ConfigureAwait(false), null, "milk"];

        [CacheResult("cache", "'all'")]
        [CacheResultItems("cache", "'item-' + #this", TimeToLive = "1m")]
        [CacheResultItems("cache", "'long-' + #this", Condition = "#this != null and #this.Length > 3")]
        public IList<string> All() => List().GetAwaiter().GetResult();

        [CacheResult("cache", "'all'")]
        [CacheResultItems("cache", "'item-' + #this", TimeToLive = "1m")]
        [CacheResultItems("cache", "'long-' + #this", Condition = "#this != null and #this.Length > 3")]
        public async Task<IList<string>> AllTask() => await List().ConfigureAwait(false);

        [CacheResult("cache", "'all'")]
        [CacheResultItems("cache", "'item-' + #this", TimeToLive = "1m")]
        [CacheResultItems("cache", "'long-' + #this", Condition = "#this != null and #this.Length > 3")]
        public ValueTask<string[]> AllValueTask() => new(List());

        [InvalidateCache("cache", Keys = "#id")]
        public string Change(int id) => Next().GetAwaiter().GetResult();

        [InvalidateCache("cache", Keys = "#id")]
        public Task<string> ChangeTask(int id) => Next();

        [InvalidateCache("cache", Keys = "#id")]
        public ValueTask<string> ChangeValueTask(int id) => new(Next());

        [InvalidateCache("cache")]
        public Task Clear() => Next();

        [InvalidateCache("cache", Keys = "#this", Condition = "#this.Length == 3")]
        public Task<string> Forget() => Next();

        private async Task Store(Item item)
        {
            await Next().ConfigureAwait(false);
            item.Id = 7;
        }

        public void Save([CacheParameter("cache", "Id")] Item item) => Store(item).GetAwaiter().GetResult();

        public Task SaveTask([CacheParameter("cache", "Id")] Item item) => Store(item);

        public ValueTask SaveValueTask([CacheParameter("cache", "Id")] Item item) => new(Store(item));

        [CacheResult("cache", "#id", Condition = "#this.Length > 3")]
        public Task<string> FindLong(int id) => Next();

        [CacheResult("cache", "#id")]
        public async Task<T> Generic<T>(int id) => (T) (object) await Next().ConfigureAwait(false);

        [CacheResult("cache", "#id")]
        public object Undeclared(int id) => Next();

        [CacheResult("cache", "#id")]
        public async Task<object> Boxed(int id) => await Next().ConfigureAwait(false);

        [CacheResult("cache", "#id")]
        public CustomTask Custom(int id)
        {
            Next();
            return new CustomTask();
        }

        [CacheResult("cache", "#id")]
        public Task<Task<string>> Nested(int id) => Task.FromResult(Next());

        [CacheResult("cache", "#id")]
        public IAsyncEnumerable<string> Stream(int id)
        {
            Next();
            return Read();

            static async IAsyncEnumerable<string> Read()
            {
                yield return await Task.FromResult("tea").ConfigureAwait(false);
            }
        }

        [CacheResultItems("cache", "'item'")]
        public IList<Task<string>> Tasks() => [Next()];

        [CacheResult("cache", "#id")]
        public Task<string> NoTask(int id)
        {
            Next();
            return null;
        }
    }

    private GenericApplicationContext _context;
    private SerializingCache _cache;
    private Catalog _target;
    private ICatalog _catalog;

    [SetUp]
    public void SetUp()
    {
        _context = new GenericApplicationContext();
        _cache = new SerializingCache();
        _context.ObjectFactory.RegisterSingleton("cache", _cache);
        _target = new Catalog();
        var factory = new ProxyFactory(_target);
        factory.AddAdvisors(new CacheAspect { ApplicationContext = _context });
        _catalog = (ICatalog) factory.GetProxy();
    }

    [TearDown]
    public void TearDown() => _context.Dispose();

    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(60);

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
        }
        ,
        Fails.BeforeTheFirstAwait => () => Task.FromException<string>(new TimeoutException()),
        Fails.WithACancellation => () => Task.FromCanceled<string>(new CancellationToken(true)),
        _ => () => throw new TimeoutException()
    };

    private Task<string> Find(Kind kind, int id) => kind switch
    {
        Kind.Synchronous => Task.FromResult(_catalog.Find(id)),
        Kind.Task => _catalog.FindTask(id),
        _ => _catalog.FindValueTask(id).AsTask()
    };

    private Task<string> FindExisting(Kind kind, int id) => kind switch
    {
        Kind.Synchronous => Task.FromResult(_catalog.FindExisting(id)),
        Kind.Task => _catalog.FindExistingTask(id),
        _ => _catalog.FindExistingValueTask(id).AsTask()
    };

    private Task<int> Count(Kind kind, int id) => kind switch
    {
        Kind.Synchronous => Task.FromResult(_catalog.Count(id)),
        Kind.Task => _catalog.CountTask(id),
        _ => _catalog.CountValueTask(id).AsTask()
    };

    private Task Do(Kind kind, int id)
    {
        switch (kind)
        {
            case Kind.Synchronous:
                _catalog.Do(id);
                return Task.CompletedTask;
            case Kind.Task:
                return _catalog.DoTask(id);
            default:
                return _catalog.DoValueTask(id).AsTask();
        }
    }

    private async Task<IList<string>> All(Kind kind) => kind switch
    {
        Kind.Synchronous => _catalog.All(),
        Kind.Task => await _catalog.AllTask(),
        _ => await _catalog.AllValueTask()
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
    public async Task TheResultIsCachedForMethodsOfEveryKind([Values] Kind first, [Values] Kind second, [Values] bool afterAnAwait)
    {
        _target.Work = Giving("tea", afterAnAwait);

        Assert.That(await Find(first, 1), Is.EqualTo("tea"));
        Assert.That(_cache.Get(1), Is.EqualTo("tea"));
        Assert.That(_cache.TimesToLive[1], Is.EqualTo(TimeSpan.FromMinutes(5)));

        Assert.That(await Find(second, 1), Is.EqualTo("tea"));
        Assert.That(_target.Calls, Is.EqualTo(1));

        await Find(second, 2);
        Assert.That(_target.Calls, Is.EqualTo(2), "another key");
    }

    [Test]
    public async Task ANullResultIsCachedForMethodsOfEveryKind([Values] Kind first, [Values] Kind second, [Values] bool afterAnAwait)
    {
        _target.Work = Giving(null, afterAnAwait);

        Assert.That(await Find(first, 1), Is.Null);
        Assert.That(await Find(second, 1), Is.Null);

        Assert.That(_target.Calls, Is.EqualTo(1));
        Assert.That(_cache.Count, Is.EqualTo(1));
    }

    [Test]
    public async Task ConditionSeesTheResult([Values] Kind kind, [Values] bool afterAnAwait)
    {
        _target.Work = Giving(null, afterAnAwait);
        Assert.That(await FindExisting(kind, 1), Is.Null);
        Assert.That(_cache.Count, Is.Zero);

        _target.Work = Giving("tea", afterAnAwait);
        Assert.That(await FindExisting(kind, 1), Is.EqualTo("tea"));
        Assert.That(_cache.Get(1), Is.EqualTo("tea"));
    }

    [Test]
    public async Task AFailureIsNotCached([Values] Kind kind, [Values] Fails fails)
    {
        _target.Work = Failing(fails);
        await Assert.ThatAsync(async () => await Find(kind, 1),
            fails == Fails.WithACancellation ? Throws.InstanceOf<OperationCanceledException>() : Throws.TypeOf<TimeoutException>());
        Assert.That(_cache.Count, Is.Zero);

        _target.Work = Giving("tea", true);
        Assert.That(await Find(kind, 1), Is.EqualTo("tea"));
        Assert.That(_target.Calls, Is.EqualTo(2));
    }

    [Test]
    public async Task ACancelledTaskStaysCancelled([Values(Kind.Task, Kind.ValueTask)] Kind kind)
    {
        _target.Work = Failing(Fails.WithACancellation);

        Task task = Find(kind, 1);
        await Task.WhenAny(task);

        Assert.That(task.Status, Is.EqualTo(TaskStatus.Canceled));
    }

    [Test]
    public async Task NothingIsCachedWhileTheMethodRuns([Values(Kind.Task, Kind.ValueTask)] Kind kind)
    {
        var first = new TaskCompletionSource<string>();
        var second = new TaskCompletionSource<string>();
        _target.Work = () => (_target.Calls == 1 ? first : second).Task;

        Task<string> firstCall = Find(kind, 1);
        Task<string> secondCall = Find(kind, 1);
        Assert.That(_target.Calls, Is.EqualTo(2), "both compute, as with a synchronous method");
        Assert.That(_cache.Count, Is.Zero);

        second.SetResult("green tea");
        Assert.That(await secondCall, Is.EqualTo("green tea"));
        Assert.That(_cache.Get(1), Is.EqualTo("green tea"));

        first.SetException(new TimeoutException());
        await Assert.ThatAsync(() => firstCall, Throws.TypeOf<TimeoutException>());
        Assert.That(_cache.Get(1), Is.EqualTo("green tea"));
    }

    [Test]
    public async Task AValueOfAnotherTypeIsNotUsed([Values] Kind kind)
    {
        _cache.Insert(1, 42);

        Assert.That(await Find(kind, 1), Is.EqualTo("tea"));

        Assert.That(_cache.Get(1), Is.EqualTo("tea"));
    }

    [Test]
    public async Task ANumberIsCachedAndNullIsNoNumber([Values] Kind first, [Values] Kind second)
    {
        Assert.That(await Count(first, 1), Is.EqualTo(3));
        Assert.That(await Count(second, 1), Is.EqualTo(3));
        Assert.That(_cache.Get(1), Is.EqualTo(3));
        Assert.That(_target.Calls, Is.EqualTo(1));

        _target.Work = Giving(null, true);
        await Find(first, 2);
        _target.Work = Giving("milk", true);
        Assert.That(await Count(second, 2), Is.EqualTo(4), "the null of the other method is not 0");
    }

    [Test]
    public async Task ANullableNumberCanBeNull()
    {
        _target.Work = Giving(null, true);

        Assert.That(await _catalog.CountNullable(1), Is.Null);
        Assert.That(await _catalog.CountNullable(1), Is.Null);
        Assert.That(_target.Calls, Is.EqualTo(1));
        Assert.That(await _catalog.CountNullable(2), Is.Null);

        _cache.Insert(1, 5);
        Assert.That(await _catalog.CountNullable(1), Is.EqualTo(5));
    }

    [Test]
    public async Task AGenericMethodGetsWhatFitsItsTypeArgument()
    {
        Assert.That(await _catalog.Generic<string>(1), Is.EqualTo("tea"));
        Assert.That(await _catalog.Generic<object>(1), Is.EqualTo("tea"));
        Assert.That(_target.Calls, Is.EqualTo(1));

        await Assert.ThatAsync(() => _catalog.Generic<int>(1), Throws.TypeOf<InvalidCastException>());
        Assert.That(_target.Calls, Is.EqualTo(2), "tea is no number");
    }

    [Test]
    public async Task AMethodWithoutAResultRunsOnce([Values] Kind first, [Values] Kind second, [Values] bool afterAnAwait)
    {
        _target.Work = Giving("ignored", afterAnAwait);

        await Do(first, 1);
        await Do(second, 1);
        Assert.That(_target.Calls, Is.EqualTo(1));

        _cache.Insert(2, "tea");
        await Do(first, 2);
        Assert.That(_target.Calls, Is.EqualTo(2));
    }

    [Test]
    public async Task ItemsAreCached([Values] Kind kind, [Values] bool afterAnAwait)
    {
        _target.Work = Giving("tea", afterAnAwait);

        Assert.That(await All(kind), Is.EqualTo(new[] { "tea", null, "milk" }));

        Assert.That(_cache.Keys, Is.EquivalentTo(new[] { "all", "item-tea", "item-", "item-milk", "long-milk" }));
        Assert.That(_cache.Get("all"), Is.EqualTo(new[] { "tea", null, "milk" }));
        Assert.That(_cache.Get("item-tea"), Is.EqualTo("tea"));
        Assert.That(_cache.TimesToLive["item-tea"], Is.EqualTo(TimeSpan.FromMinutes(1)));

        Assert.That(await All(kind), Is.EqualTo(new[] { "tea", null, "milk" }));
        Assert.That(_target.Calls, Is.EqualTo(1));
    }

    [Test]
    public async Task ItemsOfAFailureAreNotCached([Values] Kind kind, [Values] Fails fails)
    {
        _target.Work = Failing(fails);

        await Assert.ThatAsync(async () => await All(kind), Throws.Exception);

        Assert.That(_cache.Count, Is.Zero);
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
        Task clear = _catalog.Clear();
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
        await Assert.ThatAsync(() => clear, Throws.Exception);
        Assert.That(_cache.Get(1), Is.EqualTo("tea"));
    }

    [Test]
    public async Task KeysAndConditionOfAnInvalidationSeeTheResult()
    {
        _cache.Insert("tea", 1);
        _cache.Insert("milk", 2);

        _target.Work = Giving("milk", true);
        await _catalog.Forget();
        Assert.That(_cache.Keys, Is.EquivalentTo(new[] { "tea", "milk" }), "the condition does not hold");

        _target.Work = Giving("tea", true);
        await _catalog.Forget();
        Assert.That(_cache.Keys, Is.EquivalentTo(new[] { "milk" }));

        await _catalog.Clear();
        Assert.That(_cache.Keys, Is.Empty);
    }

    [Test]
    public async Task AParameterIsCachedAsTheMethodHasLeftIt([Values] Kind kind, [Values] bool afterAnAwait)
    {
        _target.Work = Giving("saved", afterAnAwait);

        await Save(kind, new Item());

        Assert.That(((Item) _cache.Get(7)).Id, Is.EqualTo(7));
        Assert.That(_cache.Count, Is.EqualTo(1));
    }

    [Test]
    public async Task AParameterOfAFailureIsNotCached([Values] Kind kind, [Values] Fails fails)
    {
        _target.Work = Failing(fails);

        await Assert.ThatAsync(async () => await Save(kind, new Item()), Throws.Exception);

        Assert.That(_cache.Count, Is.Zero);
    }

    [Test]
    public async Task AnExceptionOfAConditionIsInTheTask()
    {
        _target.Work = Giving(null, false);

        Task<string> task = _catalog.FindLong(1);

        await Assert.ThatAsync(() => task, Throws.Exception);
        Assert.That(_cache.Count, Is.Zero);
    }

    [Test]
    public async Task NoTaskIsEverCached()
    {
        Assert.That(await (Task<string>) _catalog.Undeclared(1), Is.EqualTo("tea"));
        Assert.That(_catalog.Custom(1), Is.Not.Null);
        Assert.That(await await _catalog.Nested(1), Is.EqualTo("tea"));
        Assert.That(await _catalog.Tasks()[0], Is.EqualTo("tea"));
        await foreach (string item in _catalog.Stream(1))
        {
            Assert.That(item, Is.EqualTo("tea"));
        }

        Assert.That(_target.Calls, Is.EqualTo(5));
        Assert.That(_cache.Count, Is.Zero);
    }

    [Test]
    public async Task AStoredTaskIsNotAResult()
    {
        // the attributes stored the task before they waited for it, and a cache can have kept it
        NonExpiringCache cache = new();
        using GenericApplicationContext context = new();
        context.ObjectFactory.RegisterSingleton("cache", cache);
        var factory = new ProxyFactory(_target);
        factory.AddAdvisors(new CacheAspect { ApplicationContext = context });
        cache.Insert(1, Task.FromResult("old"));

        Assert.That(await ((ICatalog) factory.GetProxy()).Boxed(1), Is.EqualTo("tea"));

        Assert.That(cache.Get(1), Is.EqualTo("tea"));
    }

    [Test]
    public void AMethodThatReturnsNoTaskHasNoResultToCache()
    {
        Assert.That(_catalog.NoTask(1), Is.Null);
        Assert.That(_catalog.NoTask(1), Is.Null);
        Assert.That(_target.Calls, Is.EqualTo(2));
        Assert.That(_cache.Count, Is.Zero);
    }

    [Test]
    public async Task ACallerThatBlocksItsContextGetsTheResult([Values(Kind.Task, Kind.ValueTask)] Kind kind)
    {
        var context = new BlockedContext();
        _target.Work = Giving("tea", true);

        bool ended = await Task.Factory.StartNew(() =>
        {
            SynchronizationContext.SetSynchronizationContext(context);
            return Task.WhenAll(Find(kind, 1), Change(kind, 2), Save(kind, new Item())).Wait(s_patience);
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

        Assert.That(ended, Is.True);
        Assert.That(context.Posts, Is.Zero);
    }

    private sealed class BlockedContext : SynchronizationContext
    {
        private int _posts;

        public int Posts => _posts;

        public override void Post(SendOrPostCallback d, object state) => Interlocked.Increment(ref _posts);
    }
}
