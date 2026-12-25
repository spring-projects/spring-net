using NUnit.Framework;
using Shop.Tests;
using Spring.Dao;
using Spring.Data.Core;
using Spring.Transaction;
using Spring.Transaction.Interceptor;
using AdoTemplate = Spring.Data.Generic.AdoTemplate;
using IsolationLevel = System.Data.IsolationLevel;

namespace Shop.Settings;

public class MailException : Exception;

public class LostMailExceptionLog : Exception;

public interface IOrderService
{
    void CloseMonth(Action work);
    void LogAttempt(string product);
    void Place(string product, Action sendMail);
}

public class OrderService(AdoTemplate ado) : IOrderService
{
    #region transaction-settings-attribute
    // Sees no change of others while it runs, and has 30 seconds for its commands.
    [Transaction(IsolationLevel.Serializable, Timeout = 30)]
    public void CloseMonth(Action work) => work();

    // Has a transaction of its own: the entry stays when the caller fails.
    [Transaction(TransactionPropagation.RequiresNew)]
    public void LogAttempt(string product) => Write("tried " + product);

    // Keeps the order when only the mail fails.
    [Transaction(NoRollbackFor = [typeof(MailException)])]
    public void Place(string product, Action sendMail)
    {
        Write("ordered " + product);
        sendMail();
    }
    #endregion

    private void Write(string text) => ado.Insert(text);
}

public interface ISettings
{
    void Required(Action action);
    void Supports(Action action);
    void Mandatory(Action action);
    void NotSupported(Action action);
    void Never(Action action);
    void Nested(Action action);
    void Serializable(Action action);
    void OneSecond(Action action);
    void ReadOnly(Action action);
    void RollbackForEvery(Action action);
}

public class Settings : ISettings
{
    [Transaction] public void Required(Action action) => action();
    [Transaction(TransactionPropagation.Supports)] public void Supports(Action action) => action();
    [Transaction(TransactionPropagation.Mandatory)] public void Mandatory(Action action) => action();
    [Transaction(TransactionPropagation.NotSupported)] public void NotSupported(Action action) => action();
    [Transaction(TransactionPropagation.Never)] public void Never(Action action) => action();
    [Transaction(TransactionPropagation.Nested)] public void Nested(Action action) => action();
    [Transaction(IsolationLevel.Serializable)] public void Serializable(Action action) => action();
    [Transaction(Timeout = 1)] public void OneSecond(Action action) => action();
    [Transaction(ReadOnly = true)] public void ReadOnly(Action action) => action();
    [Transaction(NoRollbackFor = [typeof(MailException)], RollbackFor = [typeof(Exception)])] public void RollbackForEvery(Action action) => action();
}

public class TransactionSettingsTests
{
    private AdoTemplate _ado;
    private IOrderService _orders;
    private ISettings _settings;

    [SetUp]
    public void SetUp()
    {
        _ado = SampleTransactions.CreateTable("transaction-settings.db");
        var manager = new AdoPlatformTransactionManager(_ado.DbProvider);
        _orders = SampleTransactions.Proxy<IOrderService>(new OrderService(_ado), manager);
        _settings = SampleTransactions.Proxy<ISettings>(new Settings(), manager);
    }

    private void InsertAndFail()
    {
        _ado.Insert("inserted");
        throw new InvalidOperationException("after the insert");
    }

    [Test]
    public void OwnTransactionStays()
    {
        Assert.That(() => _settings.Required(() =>
        {
            _orders.LogAttempt("tea");
            InsertAndFail();
        }), Throws.InvalidOperationException);

        Assert.That(_ado.Entries(), Is.EqualTo(new[] { "tried tea" }));
    }

    // The two transactions have two connections, and SQLite lets only one of them write.
    [Test]
    public void OwnTransactionCanWaitForItsCaller()
    {
        Assert.That(() => _settings.Required(() =>
        {
            _ado.Insert("inserted");
            _orders.LogAttempt("tea");
        }), Throws.InstanceOf<DeadlockLoserDataAccessException>());
    }

    [Test]
    public void KeepsTheOrderForSomeExceptions()
    {
        Assert.That(() => _orders.Place("tea", () => throw new MailException()), Throws.InstanceOf<MailException>());
        // A rule compares a part of the name, so it matches this type too.
        Assert.That(() => _orders.Place("coffee", () => throw new LostMailExceptionLog()), Throws.InstanceOf<LostMailExceptionLog>());
        Assert.That(() => _orders.Place("milk", () => throw new TimeoutException()), Throws.InstanceOf<TimeoutException>());

        Assert.That(_ado.Entries(), Is.EqualTo(new[] { "ordered coffee", "ordered tea" }));
    }

    // "Exception" is a part of "MailException", so both rules match directly.
    [Test]
    public void ARuleForExceptionCancelsTheOthers()
    {
        Assert.That(() => _settings.RollbackForEvery(() =>
        {
            _ado.Insert("inserted");
            throw new MailException();
        }), Throws.InstanceOf<MailException>());

        Assert.That(_ado.Entries(), Is.Empty);
    }

    [Test]
    public void RollbackWithoutAnException()
    {
        void InsertAndRollBack()
        {
            _ado.Insert("inserted");
            TransactionInterceptor.CurrentTransactionStatus.SetRollbackOnly();
        }

        Assert.That(() => _settings.Required(InsertAndRollBack), Throws.Nothing);
        Assert.That(() => _settings.Required(() => _settings.Required(InsertAndRollBack)), Throws.InstanceOf<UnexpectedRollbackException>());

        Assert.That(_ado.Entries(), Is.Empty);
    }

    [Test]
    public void Propagation()
    {
        Assert.That(() => _settings.Supports(InsertAndFail), Throws.InvalidOperationException);
        Assert.That(_ado.Entries(), Has.Count.EqualTo(1), "Supports without a transaction");

        Assert.That(() => _settings.Required(() => _settings.Supports(InsertAndFail)), Throws.InvalidOperationException);
        Assert.That(_ado.Entries(), Has.Count.EqualTo(1), "Supports in a transaction");

        Assert.That(() => _settings.Required(() => _settings.NotSupported(InsertAndFail)), Throws.InvalidOperationException);
        Assert.That(_ado.Entries(), Has.Count.EqualTo(2), "NotSupported in a transaction");

        Assert.That(() => _settings.Mandatory(() => { }), Throws.InstanceOf<IllegalTransactionStateException>());
        Assert.That(() => _settings.Required(() => _settings.Never(() => { })), Throws.InstanceOf<IllegalTransactionStateException>());

        Assert.That(() => _settings.Nested(() => { }), Throws.Nothing);
        Assert.That(() => _settings.Required(() => _settings.Nested(() => { })), Throws.InstanceOf<NestedTransactionNotSupportedException>());
    }

    [Test]
    public void AFailureInsideCannotBeCaughtAway()
    {
        Assert.That(() => _settings.Required(() =>
        {
            try
            {
                _settings.Required(InsertAndFail);
            }
            catch (InvalidOperationException)
            {
            }
        }), Throws.InstanceOf<UnexpectedRollbackException>());

        Assert.That(_ado.Entries(), Is.Empty);
    }

    [Test]
    public void TheOuterTransactionDecides()
    {
        _orders.CloseMonth(() => Assert.That(CurrentLevel(), Is.EqualTo(IsolationLevel.Serializable)));
        // Joins the transaction that exists, whose level is another.
        _settings.Required(() => _settings.Serializable(() => Assert.That(CurrentLevel(), Is.EqualTo(IsolationLevel.ReadCommitted))));
    }

    private IsolationLevel CurrentLevel()
    {
        var pair = Spring.Data.Support.ConnectionUtils.GetConnectionTxPair(_ado.DbProvider);
        return pair.Transaction.IsolationLevel;
    }

    [Test]
    public void TimeoutIsCheckedWhenACommandStarts()
    {
        Assert.That(() => _settings.OneSecond(() =>
        {
            _ado.Insert("first");
            Thread.Sleep(1200);
            _ado.Insert("second");
        }), Throws.InstanceOf<TransactionTimedOutException>());
        Assert.That(_ado.Entries(), Is.Empty);

        _settings.OneSecond(() =>
        {
            _ado.Insert("first");
            Thread.Sleep(1200);
        });
        Assert.That(_ado.Entries(), Has.Count.EqualTo(1));
    }

    [Test]
    public void ReadOnlyDoesNotPreventWriting()
    {
        _settings.ReadOnly(() => _ado.Insert("written"));

        Assert.That(_ado.Entries(), Has.Count.EqualTo(1));
    }
}
