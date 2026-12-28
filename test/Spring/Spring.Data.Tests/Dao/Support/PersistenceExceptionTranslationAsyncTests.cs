using NUnit.Framework;
using Spring.Aop.Framework;

namespace Spring.Dao.Support;

/// <summary>
/// For a method that returns a task, <see cref="PersistenceExceptionTranslationInterceptor"/> translates the exception
/// with which that fails.
/// </summary>
[TestFixture]
public class PersistenceExceptionTranslationAsyncTests
{
    public interface IRepository
    {
        Task Do();
        Task<int> Get();
        ValueTask DoValue();
        ValueTask<int> GetValue();
    }

    public class Repository(Func<Task<int>> work) : IRepository
    {
        public Task Do() => work();
        public Task<int> Get() => work();
        public ValueTask DoValue() => new(work());
        public ValueTask<int> GetValue() => new(work());
    }

    public enum Returns
    {
        Task,
        TaskOfInt,
        ValueTask,
        ValueTaskOfInt
    }

    private sealed class Translator : IPersistenceExceptionTranslator
    {
        public List<Exception> Asked { get; } = [];

        public DataAccessException TranslateExceptionIfPossible(Exception ex)
        {
            Asked.Add(ex);
            return ex is TimeoutException ? new DataAccessResourceFailureException("translated", ex) : null;
        }
    }

    private Translator _translator;

    [SetUp]
    public void SetUp() => _translator = new Translator();

    private IRepository Translated(Func<Task<int>> work)
    {
        var factory = new ProxyFactory(new Repository(work));
        factory.AddAdvice(new PersistenceExceptionTranslationInterceptor(_translator));
        return (IRepository) factory.GetProxy();
    }

    private static Task Call(IRepository repository, Returns returns) => returns switch
    {
        Returns.Task => repository.Do(),
        Returns.TaskOfInt => repository.Get(),
        Returns.ValueTask => repository.DoValue().AsTask(),
        _ => repository.GetValue().AsTask()
    };

    [Test]
    public async Task TheExceptionOfTheTaskIsTranslatedOnce([Values] Returns returns, [Values] bool afterAnAwait)
    {
        var failure = new TimeoutException();
        var release = new TaskCompletionSource<int>();
        if (!afterAnAwait)
        {
            release.SetException(failure);
        }

        Task task = Call(Translated(() => release.Task), returns);
        release.TrySetException(failure);

        await Assert.ThatAsync(() => task, Throws.TypeOf<DataAccessResourceFailureException>().With.InnerException.SameAs(failure));
        Assert.That(_translator.Asked, Is.EqualTo(new[] { failure }));
    }

    [Test]
    public async Task AnExceptionThatIsNotTranslatedReachesTheCaller([Values] Returns returns, [Values] bool afterAnAwait)
    {
        var failure = new InvalidOperationException("other");
        var release = new TaskCompletionSource<int>();
        if (!afterAnAwait)
        {
            release.SetException(failure);
        }

        Task task = Call(Translated(() => release.Task), returns);
        release.TrySetException(failure);

        await Assert.ThatAsync(() => task, Throws.Exception.SameAs(failure));
    }

    [Test]
    public async Task ACancelledTaskStaysCancelled([Values] Returns returns)
    {
        var release = new TaskCompletionSource<int>();
        Task task = Call(Translated(() => release.Task), returns);
        release.SetCanceled();

        await Assert.ThatAsync(() => task, Throws.InstanceOf<OperationCanceledException>());

        Assert.That(task.Status, Is.EqualTo(TaskStatus.Canceled));
    }

    [Test]
    public void AnExceptionBeforeTheTaskIsTranslatedAndThrownByTheCall([Values] Returns returns)
    {
        var failure = new TimeoutException();
        IRepository repository = Translated(() => throw failure);

        Assert.That(() => { Call(repository, returns); }, Throws.TypeOf<DataAccessResourceFailureException>().With.InnerException.SameAs(failure));
    }

    [Test]
    public async Task ASucceededTaskIsHandedOnAsItIs()
    {
        Task<int> done = Task.FromResult(42);
        IRepository repository = Translated(() => done);

        Assert.That(repository.Do(), Is.SameAs(done));
        Assert.That(repository.Get(), Is.SameAs(done));
        Assert.That(await repository.GetValue(), Is.EqualTo(42));
        Assert.That(_translator.Asked, Is.Empty);
    }
}
