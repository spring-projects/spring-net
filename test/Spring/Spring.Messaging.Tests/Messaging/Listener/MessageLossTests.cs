using System.Collections;
using System.Messaging;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Transactions;
using FakeItEasy;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using Spring.Context.Support;
using Spring.Messaging.Core;
using Spring.Messaging.Support;
using Spring.Transaction;
using Spring.Transaction.Support;

namespace Spring.Messaging.Listener;

/// <summary>
/// A message that could not be processed stays in a queue. Needs MSMQ; each test uses private queues of its own.
/// </summary>
[TestFixture]
public class MessageLossTests
{
    private readonly List<string> _paths = [];
    private IMessageQueueFactory _queueFactory;
    private MessageQueue _source;

    [SetUp]
    public void SetUp()
    {
        _queueFactory = A.Fake<IMessageQueueFactory>();
        _source = CreateQueue("source", transactional: true);
        // as MessageQueueFactoryObject does; the exception handlers read properties such as CorrelationId
        _source.MessageReadPropertyFilter.SetAll();
        _source.Send("order 1", MessageQueueTransactionType.Single);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var path in _paths)
        {
            MessageQueue.Delete(path);
        }

        _paths.Clear();
        _source.Dispose();
        MessageQueue.ClearConnectionCache();
    }

    [Test]
    public void DatabaseTransactionAndMessageAreCommitted()
    {
        var database = new DatabaseTransactionManager();
        var container = CreateContainer(database, _ => { });

        container.ReceiveOnce(_source);

        Assert.That(database.Commits, Is.EqualTo(1));
        Assert.That(MessageCount(_source), Is.Zero);
    }

    [Test]
    public void MessageStaysInTheQueueWhenTheDatabaseCommitFails()
    {
        var failure = new TransactionSystemException("commit failed");
        var database = new DatabaseTransactionManager { OnCommit = () => throw failure };
        var container = CreateContainer(database, _ => { });

        Assert.That(() => container.ReceiveOnce(_source), Throws.Exception.SameAs(failure));

        Assert.That(MessageCount(_source), Is.EqualTo(1));
    }

    [Test]
    public void ExceptionHandlerDecidesWhenTheDatabaseCommitFails()
    {
        var failure = new TransactionSystemException("commit failed");
        var database = new DatabaseTransactionManager { OnCommit = () => throw failure };
        var exceptionHandler = A.Fake<IMessageTransactionExceptionHandler>();
        A.CallTo(() => exceptionHandler.OnException(failure, A<Message>._, A<MessageQueueTransaction>._)).Returns(TransactionAction.Commit);
        var container = CreateContainer(database, _ => { });
        container.MessageTransactionExceptionHandler = exceptionHandler;

        Assert.That(() => container.ReceiveOnce(_source), Throws.Exception.SameAs(failure));

        Assert.That(MessageCount(_source), Is.Zero);
        A.CallTo(() => exceptionHandler.OnException(failure, A<Message>._, A<MessageQueueTransaction>._)).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void MessageIsDeliveredAgainWhenItCannotBeRemovedAfterTheDatabaseCommit()
    {
        var database = new DatabaseTransactionManager();
        var exceptionHandler = A.Fake<IMessageTransactionExceptionHandler>();
        // the listener ends the transaction of the message, so that it cannot be committed afterwards
        var container = CreateContainer(database, _ => QueueUtils.GetMessageQueueTransaction(null).Abort());
        container.MessageTransactionExceptionHandler = exceptionHandler;

        Assert.That(() => container.ReceiveOnce(_source), Throws.Exception.Not.InstanceOf<Spring.Transaction.TransactionException>());

        Assert.That(database.Commits, Is.EqualTo(1));
        Assert.That(database.Rollbacks, Is.Zero);
        Assert.That(MessageCount(_source), Is.EqualTo(1));
        A.CallTo(exceptionHandler).MustNotHaveHappened();
    }

    [Test]
    public void MessageStaysInTheQueueWhenTheErrorQueueDoesNotExist()
    {
        var container = CreateContainer(new MessageQueueTransactionManager(), _ => throw new InvalidOperationException("listener failed"));
        container.MessageTransactionExceptionHandler = CreateSendToQueueHandler(Path("missing"));

        container.ReceiveOnce(_source);

        Assert.That(MessageCount(_source), Is.EqualTo(1));
    }

    [TestCase(false, TestName = "ErrorQueueDoesNotExist")]
    [TestCase(true, TestName = "ErrorQueueIsNotTransactional")]
    public void SendToQueueHandlerRollsBackWhenTheErrorQueueDoesNotTakeTheMessage(bool exists)
    {
        var path = exists ? CreateQueue("error", transactional: false).Path : Path("missing");
        var handler = CreateSendToQueueHandler(path);

        using var transaction = new MessageQueueTransaction();
        transaction.Begin();
        var message = _source.Receive(TimeSpan.Zero, transaction);

        var first = handler.OnException(new InvalidOperationException(), message, transaction);
        var second = handler.OnException(new InvalidOperationException(), message, transaction);
        transaction.Abort();

        Assert.That(new[] { first, second }, Is.All.EqualTo(TransactionAction.Rollback));
        Assert.That(RecordedLogs.Entries.Where(x => x.Level == LogLevel.Error && x.Message.Contains(path)), Is.Not.Empty);
    }

    [Test]
    public void SendToQueueHandlerMovesTheMessageWhenTheErrorQueueIsBack()
    {
        var path = Path("late");
        var handler = CreateSendToQueueHandler(path);
        var container = CreateContainer(new MessageQueueTransactionManager(), _ => throw new InvalidOperationException("listener failed"));
        container.MessageTransactionExceptionHandler = handler;

        container.ReceiveOnce(_source);
        var errorQueue = CreateQueue("late", transactional: true);
        container.ReceiveOnce(_source);

        Assert.That(MessageCount(_source), Is.Zero);
        Assert.That(MessageCount(errorQueue), Is.EqualTo(1));
    }

    // a participating transaction that fails marks the transaction of the message as rollback-only
    [Test]
    public void ContainerMovesTheMessageWhenAParticipatingTransactionOfTheListenerFailed()
    {
        var errorQueue = CreateQueue("error", transactional: true);
        var container = CreateContainerWhoseListenerFailsInAParticipatingTransaction();
        container.MessageTransactionExceptionHandler = CreateSendToQueueHandler(errorQueue.Path);

        container.ReceiveOnce(_source);

        Assert.That(MessageCount(_source), Is.Zero);
        Assert.That(MessageCount(errorQueue), Is.EqualTo(1));
    }

    [Test]
    public void MessageStaysWhenTheHandlerRollsBackAfterAParticipatingTransactionFailed()
    {
        var exceptionHandler = A.Fake<IMessageTransactionExceptionHandler>();
        A.CallTo(() => exceptionHandler.OnException(A<Exception>._, A<Message>._, A<MessageQueueTransaction>._)).Returns(TransactionAction.Rollback);
        var container = CreateContainerWhoseListenerFailsInAParticipatingTransaction();
        container.MessageTransactionExceptionHandler = exceptionHandler;

        container.ReceiveOnce(_source);

        Assert.That(MessageCount(_source), Is.EqualTo(1));
    }

    [TestCase(false, TransactionAction.Commit, TestName = "ErrorQueueCreatedAgainAsTransactional")]
    [TestCase(true, TransactionAction.Rollback, TestName = "ErrorQueueCreatedAgainAsNonTransactional")]
    public void SendToQueueHandlerSeesThatTheErrorQueueWasCreatedAgain(bool transactionalAtFirst, TransactionAction expected)
    {
        var path = CreateQueue("error", transactionalAtFirst).Path;
        var handler = CreateSendToQueueHandler(path);

        using var transaction = new MessageQueueTransaction();
        transaction.Begin();
        var message = _source.Receive(TimeSpan.Zero, transaction);
        handler.OnException(new InvalidOperationException(), message, transaction);
        transaction.Abort();

        MessageQueue.Delete(path);
        MessageQueue.Create(path, !transactionalAtFirst).Dispose();

        transaction.Begin();
        message = _source.Receive(TimeSpan.Zero, transaction);
        var action = handler.OnException(new InvalidOperationException(), message, transaction);
        transaction.Abort();

        Assert.That(action, Is.EqualTo(expected));
    }

    [Test]
    public void SendToQueueHandlerWarnsWhenItCannotTellWhetherTheErrorQueueIsTransactional()
    {
        var errorQueue = CreateQueue("error", transactional: false);
        errorQueue.SetPermissions(WindowsIdentity.GetCurrent().Name, MessageQueueAccessRights.GetQueueProperties, AccessControlEntryType.Deny);
        MessageQueue.ClearConnectionCache();

        FailOnce(CreateSendToQueueHandler(errorQueue.Path));

        Assert.That(
            RecordedLogs.Entries.Where(x => x.Level == LogLevel.Warning && x.Message.Contains(errorQueue.Path)).Select(x => x.Message),
            Has.Some.Contains("discards").And.Some.Contains("RemoteQueueIsTransactional"));
    }

    // The queue is local here.  Only a declaration that it is transactional is taken for granted: the flag is
    // false by default, so a remote queue without it may well be transactional.
    [TestCase(true, false, TransactionAction.Commit, TestName = "RemoteErrorQueueWithoutTheFlagThatIsTransactional")]
    [TestCase(false, false, TransactionAction.Rollback, TestName = "RemoteErrorQueueWithoutTheFlagThatIsNotTransactional")]
    [TestCase(false, true, TransactionAction.Commit, TestName = "RemoteErrorQueueDeclaredAsTransactionalIsNotAskedAbout")]
    public void SendToQueueHandlerAsksAboutARemoteQueueUnlessItIsDeclaredAsTransactional(
        bool transactional, bool declaredTransactional, TransactionAction expected)
    {
        var path = CreateQueue("error", transactional).Path;
        using var context = new GenericApplicationContext();
        context.ObjectFactory.RegisterSingleton("error",
            new MessageQueueFactoryObject { Path = path, RemoteQueue = true, RemoteQueueIsTransactional = declaredTransactional });
        var handler = CreateSendToQueueHandler(path);
        handler.ApplicationContext = context;

        Assert.That(FailOnce(handler), Is.EqualTo(expected));
    }

    [TestCase("default", null, TestName = "MovedWithTheDefaultReadFilter")]
    [TestCase("default", SenderCorrelationId, TestName = "MovedWithTheDefaultReadFilterAndCorrelationIdOfTheSender")]
    [TestCase("all", null, TestName = "MovedWithEveryPropertyRead")]
    [TestCase("all", SenderCorrelationId, TestName = "MovedWithEveryPropertyReadAndCorrelationIdOfTheSender")]
    [TestCase("none", null, TestName = "MovedWithAnEmptyReadFilter")]
    [TestCase("none", SenderCorrelationId, TestName = "MovedWithAnEmptyReadFilterAndCorrelationIdOfTheSender")]
    public void ContainerMovesTheFailedMessageWithAnyReadFilter(string filter, string correlationId)
    {
        _source.Purge();
        _source.Send(new Message("order 2") { CorrelationId = correlationId ?? NoCorrelationId }, MessageQueueTransactionType.Single);
        var original = Peek(_source.Path);
        SetReadFilter(_source, filter);
        var errorQueue = CreateQueue("error", transactional: true);
        var container = CreateContainer(new MessageQueueTransactionManager(), _ => throw new InvalidOperationException("listener failed"));
        container.MessageTransactionExceptionHandler = CreateSendToQueueHandler(errorQueue.Path);

        container.ReceiveOnce(container.MessageQueue);

        Assert.That(MessageCount(_source), Is.Zero);
        var moved = Peek(errorQueue.Path);
        Assert.That(moved.Body, Is.EqualTo("order 2"));
        Assert.That(moved.CorrelationId, Is.EqualTo(correlationId ?? original.Id));
    }

    // without a container that reads what it needs, for example one of your own
    [TestCase("default", TestName = "HandlerAloneWithTheDefaultReadFilter")]
    [TestCase("all", TestName = "HandlerAloneWithEveryPropertyRead")]
    public void SendToQueueHandlerMovesTheMessageWithTheIdOfTheOriginal(string filter)
    {
        var original = Peek(_source.Path);
        SetReadFilter(_source, filter);
        var errorQueue = CreateQueue("error", transactional: true);

        Assert.That(FailOnce(CreateSendToQueueHandler(errorQueue.Path)), Is.EqualTo(TransactionAction.Commit));

        Assert.That(Peek(errorQueue.Path).CorrelationId, Is.EqualTo(original.Id));
    }

    [Test]
    public void SendToQueueHandlerCountsTheMessagesThatFailedLast()
    {
        var handler = new CountingHandler { MaxRetry = int.MaxValue };

        AssertCountsTheMessagesThatFailedLast(
            message => handler.OnException(new InvalidOperationException(), message, null),
            handler.Counts);
    }

    [Test]
    public void DistributedSendToQueueHandlerCountsTheMessagesThatFailedLast()
    {
        var handler = new CountingDistributedHandler { MaxRetry = int.MaxValue };

        AssertCountsTheMessagesThatFailedLast(
            message => handler.OnException(new InvalidOperationException(), message),
            handler.Counts);
    }

    private void AssertCountsTheMessagesThatFailedLast(Action<Message> fail, Func<ICollection> counts)
    {
        const int limit = 10_000;
        var queue = CreateQueue("ids", transactional: false);
        for (var i = 0; i <= limit; i++)
        {
            queue.Send(i);
        }

        var messages = queue.GetAllMessages();
        foreach (var message in messages.Take(limit))
        {
            fail(message);
        }

        fail(messages[0]);
        fail(messages[limit]);

        var counted = counts().Cast<string>().ToHashSet();
        Assert.That(counted, Has.Count.EqualTo(limit));
        Assert.That(counted, Does.Contain(messages[0].Id), "failed again, so it is not the oldest");
        Assert.That(counted, Does.Not.Contain(messages[1].Id));
        Assert.That(counted, Does.Contain(messages[limit].Id));
    }

    [TestCase(false, TestName = "PoisonMessageAndMissingErrorQueue")]
    [TestCase(true, TestName = "PoisonMessageAndNonTransactionalErrorQueue")]
    public void DistributedSendToQueueHandlerThrowsWhenTheErrorQueueDoesNotTakeTheMessage(bool exists)
    {
        var path = exists ? CreateQueue("error", transactional: false).Path : Path("missing");
        var handler = new SendToQueueDistributedTransactionExceptionHandler
        {
            MessageQueueFactory = _queueFactory,
            MessageQueueObjectName = "error"
        };
        A.CallTo(() => _queueFactory.CreateMessageQueue("error")).Returns(new MessageQueue(path));
        var message = _source.Peek(TimeSpan.Zero);

        // the scope is not completed, as the container rolls back after an exception
        using var scope = new TransactionScope();
        Assert.That(() => handler.HandlePoisonMessage(message), Throws.Exception);

        Assert.That(RecordedLogs.Entries.Where(x => x.Level == LogLevel.Error && x.Message.Contains(path)), Is.Not.Empty);
    }

    // receives the message, lets the handler decide about a failure of it, and does what the handler says
    private TransactionAction FailOnce(IMessageTransactionExceptionHandler handler)
    {
        using var transaction = new MessageQueueTransaction();
        transaction.Begin();
        var message = _source.Receive(TimeSpan.Zero, transaction);
        var action = handler.OnException(new InvalidOperationException(), message, transaction);
        if (action == TransactionAction.Commit)
        {
            transaction.Commit();
        }
        else
        {
            transaction.Abort();
        }

        return action;
    }

    private SendToQueueExceptionHandler CreateSendToQueueHandler(string errorQueuePath)
    {
        A.CallTo(() => _queueFactory.CreateMessageQueue("error")).Returns(new MessageQueue(errorQueuePath));
        return new SendToQueueExceptionHandler
        {
            MessageQueueFactory = _queueFactory,
            MessageQueueObjectName = "error",
            MaxRetry = 0
        };
    }

    private Container CreateContainer(IPlatformTransactionManager transactionManager, Action<Message> listener)
    {
        var messageListener = A.Fake<IMessageListener>();
        A.CallTo(() => messageListener.OnMessage(A<Message>._)).Invokes((Message message) => listener(message));
        A.CallTo(() => _queueFactory.CreateMessageQueue("source")).Returns(_source);

        var container = new Container
        {
            MessageQueueFactory = _queueFactory,
            MessageQueueObjectName = "source",
            MessageListener = messageListener,
            PlatformTransactionManager = transactionManager,
            RecoveryTimeSpan = TimeSpan.Zero,
            AutoStartup = false
        };
        container.AfterPropertiesSet();
        return container;
    }

    private Container CreateContainerWhoseListenerFailsInAParticipatingTransaction()
    {
        var transactionManager = new MessageQueueTransactionManager();
        var participant = new TransactionTemplate(transactionManager);
        return CreateContainer(transactionManager,
            _ => participant.Execute(status => throw new InvalidOperationException("listener failed")));
    }

    // the name is unique, because MSMQ remembers deleted queues for a while
    private readonly string _run = Guid.NewGuid().ToString("N");

    private string Path(string name) => $@".\Private$\spring-net-test-{name}-{_run}-{TestContext.CurrentContext.Test.ID}";

    private MessageQueue CreateQueue(string name, bool transactional)
    {
        var path = Path(name);
        MessageQueue.Create(path, transactional).Dispose();
        _paths.Add(path);
        return new MessageQueue(path);
    }

    private static int MessageCount(MessageQueue queue) => queue.GetAllMessages().Length;

    private const string SenderCorrelationId = @"11111111-1111-1111-1111-111111111111\1";
    private const string NoCorrelationId = @"00000000-0000-0000-0000-000000000000\0";

    private static void SetReadFilter(MessageQueue queue, string filter)
    {
        switch (filter)
        {
            case "default":
                using (var plain = new MessageQueue(queue.Path))
                {
                    queue.MessageReadPropertyFilter = plain.MessageReadPropertyFilter;
                }

                break;
            case "all":
                queue.MessageReadPropertyFilter.SetAll();
                break;
            case "none":
                queue.MessageReadPropertyFilter.ClearAll();
                break;
        }
    }

    // the first message of the queue, with every property
    private static Message Peek(string path)
    {
        using var queue = new MessageQueue(path);
        queue.MessageReadPropertyFilter.SetAll();
        var message = queue.Peek(TimeSpan.FromSeconds(5));
        message.Formatter = new XmlMessageFormatter([typeof(string)]);
        return message;
    }

    private class CountingHandler : SendToQueueExceptionHandler
    {
        public ICollection Counts() => messageMap.Keys;
    }

    private class CountingDistributedHandler : SendToQueueDistributedTransactionExceptionHandler
    {
        public ICollection Counts() => messageMap.Keys;
    }

    private class Container : TransactionalMessageListenerContainer
    {
        public bool ReceiveOnce(MessageQueue queue) => DoReceiveAndExecute(queue);
    }

    private class DatabaseTransactionManager : AbstractPlatformTransactionManager, IResourceTransactionManager
    {
        public Action OnCommit { get; set; }

        public int Commits { get; private set; }

        public int Rollbacks { get; private set; }

        public object ResourceFactory => this;

        protected override object DoGetTransaction() => new();

        protected override void DoBegin(object transaction, ITransactionDefinition definition)
        {
        }

        protected override void DoCommit(DefaultTransactionStatus status)
        {
            OnCommit?.Invoke();
            Commits++;
        }

        protected override void DoRollback(DefaultTransactionStatus status) => Rollbacks++;
    }
}
